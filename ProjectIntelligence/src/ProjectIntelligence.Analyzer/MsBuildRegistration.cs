using Microsoft.Build.Locator;

namespace ProjectIntelligence.Analyzer;

/// <summary>
/// MUST be called before any type from Microsoft.CodeAnalysis.MSBuild (e.g. MSBuildWorkspace)
/// is loaded by the JIT - i.e. as close to the very top of Main as possible, before any other
/// analyzer/reporting code runs.
///
/// KNOWN GOTCHA: `dotnet run` sometimes fails SDK auto-detection with "No instances of MSBuild
/// could be detected" even though the SDK is installed, because the `dotnet` muxer has already
/// partially loaded MSBuild-related assemblies into the process before Main runs. Running the
/// built executable directly (or `dotnet path\to\app.dll`) usually avoids it. On top of that,
/// MSBuildLocator.QueryVisualStudioInstances() can come back completely empty on some Windows
/// setups even with a perfectly valid SDK install - RegisterOrThrow() falls back to asking the
/// `dotnet` CLI itself where its SDKs live as a last resort.
/// </summary>
public static class MsBuildRegistration
{
    /// <summary>
    /// Ensures MSBuildLocator is registered, trying (in order): RegisterDefaults(),
    /// QueryVisualStudioInstances(), and finally shelling out to `dotnet --list-sdks`.
    /// Throws InvalidOperationException with a user-facing diagnostic message if all three fail.
    /// </summary>
    public static void RegisterOrThrow(Action<string>? log = null)
    {
        if (MSBuildLocator.IsRegistered)
        {
            return;
        }

        try
        {
            MSBuildLocator.RegisterDefaults();
            return;
        }
        catch (InvalidOperationException)
        {
            // Fall through to manual instance discovery below.
        }

        var instances = MSBuildLocator.QueryVisualStudioInstances().ToList();
        if (instances.Count > 0)
        {
            var chosen = instances.OrderByDescending(i => i.Version).First();
            log?.Invoke($"[msbuild] Manually registering SDK instance: {chosen.Name} {chosen.Version} at {chosen.MSBuildPath}");
            MSBuildLocator.RegisterInstance(chosen);
            return;
        }

        // QueryVisualStudioInstances() can come back empty even with a perfectly valid SDK
        // install (a known rough edge on some Windows setups). As a last resort, ask the
        // `dotnet` CLI itself where its SDKs live and register that path directly.
        var sdkPath = TryFindMsBuildViaDotnetCli();
        if (sdkPath is not null)
        {
            log?.Invoke($"[msbuild] Registering MSBuild path discovered via `dotnet --list-sdks`: {sdkPath}");
            MSBuildLocator.RegisterMSBuildPath(sdkPath);
            return;
        }

        throw new InvalidOperationException("""
            Could not find any .NET SDK / MSBuild instance to use for analysis.

            This usually means one of:
              - The .NET SDK isn't installed (the runtime alone isn't enough - MSBuildWorkspace needs the SDK).
              - You're running via `dotnet run`, which can confuse SDK auto-detection.
                Try running the built executable directly instead.
              - A pinned SDK version in a global.json doesn't match what's installed.

            You can also set the MSBUILD_EXE_PATH environment variable to the msbuild.dll
            of a specific SDK (find candidates with `dotnet --list-sdks`) and re-run.
            """);
    }

    /// <summary>
    /// Shells out to `dotnet --list-sdks`, picks the highest-versioned SDK, and returns its
    /// directory if it actually contains MSBuild.dll. Returns null if the CLI call fails or
    /// no SDK directory with MSBuild.dll can be found.
    /// </summary>
    private static string? TryFindMsBuildViaDotnetCli()
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("dotnet", "--list-sdks")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = System.Diagnostics.Process.Start(psi);
            if (process is null) return null;

            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(5000);

            // Each line looks like: 8.0.404 [C:\Program Files\dotnet\sdk]
            var candidates = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select((string line) =>
                {
                    var start = line.IndexOf('[');
                    var end = line.IndexOf(']');
                    if (start < 0 || end < 0 || end <= start)
                    {
                        return ((string Version, string SdkDir)?)null;
                    }

                    var version = line[..start].Trim();
                    var basePath = line[(start + 1)..end].Trim();
                    var sdkDir = Path.Combine(basePath, version);
                    return ((string Version, string SdkDir)?)(version, sdkDir);
                })
                .Where(x => x is not null)
                .Select(x => x!.Value)
                .Where(x => File.Exists(Path.Combine(x.SdkDir, "MSBuild.dll")))
                .OrderByDescending(x => x.Version)
                .ToList();

            return candidates.Count > 0 ? candidates[0].SdkDir : null;
        }
        catch
        {
            return null;
        }
    }
}
