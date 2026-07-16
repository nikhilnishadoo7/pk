using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace ProjectIntelligence.Analyzer;

/// <summary>
/// Locates and loads a .NET solution from an input path, in three fallback tiers:
///   1. A .sln or .slnx file found directly or searched for under the input path.
///   2. If neither exists, loose .csproj files found under the input path (no solution
///      file at all - common for a plain folder/zip that's just source, or a repo export
///      that dropped the solution file).
/// IMPORTANT: Microsoft.Build.Locator.MSBuildLocator.RegisterDefaults() must have
/// already been called once, before this type (or anything in Microsoft.CodeAnalysis.MSBuild)
/// is first touched by the JIT. That call lives in Cli/Program.cs and Api/Program.cs, as early
/// as possible (via ProjectIntelligence.Analyzer.MsBuildRegistration.RegisterOrThrow()).
/// </summary>
public sealed class SolutionLoader
{
    /// <summary>
    /// Resolves an input path (a .sln/.slnx file, a .csproj file, or a folder containing any
    /// of those) into a loaded Roslyn Solution, trying solution files first and falling back to
    /// discovering loose .csproj files if no .sln/.slnx exists anywhere under the input path.
    /// </summary>
    public async Task<(Solution Solution, MSBuildWorkspace Workspace, string DisplayName)> LoadFromInputAsync(
        string inputPath,
        IProgress<ProjectLoadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var workspace = MSBuildWorkspace.Create();

        workspace.WorkspaceFailed += (_, e) =>
        {
            // Non-fatal issues (e.g. an unsupported project type) are surfaced but do not abort
            // the whole analysis - partial results are still valuable.
            Console.Error.WriteLine($"[workspace] {e.Diagnostic.Kind}: {e.Diagnostic.Message}");
        };

        var internalProgress = new Progress<ProjectLoadProgress>(p => progress?.Report(p));

        var solutionFile = TryLocateSolutionFile(inputPath);
        if (solutionFile is not null)
        {
            Solution solution = solutionFile.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase)
                // MSBuildWorkspace.OpenSolutionAsync only gained native .slnx parsing in the 5.0
                // Roslyn workspace packages; this project targets the more widely-available 4.11.x
                // line, so .slnx is handled here by parsing the (simple) XML ourselves and loading
                // each referenced project directly - which MSBuildWorkspace has always supported.
                ? await LoadProjectsFromPathsAsync(
                    ParseSlnxProjectPaths(solutionFile), workspace, internalProgress, cancellationToken, sourceDescription: Path.GetFileName(solutionFile))
                : await workspace.OpenSolutionAsync(solutionFile, progress: internalProgress, cancellationToken: cancellationToken);

            return (solution, workspace, Path.GetFileNameWithoutExtension(solutionFile));
        }

        // No .sln/.slnx anywhere - fall back to loose .csproj discovery.
        var csprojPaths = LocateLooseCsprojFiles(inputPath);
        if (csprojPaths.Count == 0)
        {
            throw new FileNotFoundException(
                $"No .sln, .slnx, or .csproj file found under '{inputPath}'. " +
                "Make sure the uploaded zip/folder actually contains the project source, not just a " +
                "docs/README-only export, and that project files aren't excluded by .gitignore before zipping.");
        }

        Console.WriteLine($"[loader] No .sln/.slnx found; loading {csprojPaths.Count} loose .csproj file(s) directly.");
        var looseSolution = await LoadProjectsFromPathsAsync(
            csprojPaths, workspace, internalProgress, cancellationToken, sourceDescription: "loose .csproj discovery");

        var displayName = File.Exists(inputPath) ? Path.GetFileNameWithoutExtension(inputPath) : new DirectoryInfo(inputPath).Name;
        return (looseSolution, workspace, displayName);
    }

    /// <summary>
    /// Searches for a .sln or .slnx file. Returns null (rather than throwing) if none exists, so
    /// callers can fall back to loose .csproj discovery. If multiple are found, prefers one whose
    /// name matches the containing folder, otherwise the first found (deterministically, by
    /// sorting the candidate paths); classic .sln is preferred over .slnx when both exist.
    /// </summary>
    private static string? TryLocateSolutionFile(string inputPath)
    {
        if (File.Exists(inputPath) && IsSolutionFile(inputPath))
        {
            return Path.GetFullPath(inputPath);
        }

        if (!Directory.Exists(inputPath))
        {
            return null;
        }

        var candidates = Directory.EnumerateFiles(inputPath, "*.sln", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(inputPath, "*.slnx", SearchOption.AllDirectories))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => Path.GetExtension(p), StringComparer.OrdinalIgnoreCase) // .sln sorts before .slnx
            .ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        var folderName = new DirectoryInfo(inputPath).Name;
        var preferred = candidates.FirstOrDefault(c =>
            string.Equals(Path.GetFileNameWithoutExtension(c), folderName, StringComparison.OrdinalIgnoreCase));

        return Path.GetFullPath(preferred ?? candidates[0]);
    }

    /// <summary>
    /// Searches for .csproj files directly (a single file input, or recursively under a folder),
    /// skipping build output directories so we don't pick up copies under bin/obj.
    /// </summary>
    private static List<string> LocateLooseCsprojFiles(string inputPath)
    {
        if (File.Exists(inputPath) && inputPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
        {
            return new List<string> { Path.GetFullPath(inputPath) };
        }

        if (!Directory.Exists(inputPath))
        {
            return new List<string>();
        }

        return Directory.EnumerateFiles(inputPath, "*.csproj", SearchOption.AllDirectories)
            .Where(p => !ContainsBuildOutputSegment(p))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool ContainsBuildOutputSegment(string path)
    {
        var segments = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return segments.Any(s => s is "bin" or "obj");
    }

    private static bool IsSolutionFile(string path) =>
        path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Parses a .slnx file's &lt;Project Path="..."/&gt; entries (including ones nested under
    /// &lt;Folder&gt; elements) into absolute paths.
    /// </summary>
    private static List<string> ParseSlnxProjectPaths(string slnxPath)
    {
        var baseDir = Path.GetDirectoryName(Path.GetFullPath(slnxPath))
            ?? throw new InvalidOperationException($"Could not determine directory of '{slnxPath}'.");

        var doc = XDocument.Load(slnxPath);

        var projectPaths = doc.Descendants("Project")
            .Select(e => e.Attribute("Path")?.Value)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => Path.GetFullPath(Path.Combine(baseDir, p!.Replace('\\', Path.DirectorySeparatorChar))))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (projectPaths.Count == 0)
        {
            throw new InvalidOperationException($"No <Project Path=\"...\"/> entries found in '{slnxPath}'.");
        }

        return projectPaths;
    }

    /// <summary>
    /// Opens each given .csproj path directly via MSBuildWorkspace.OpenProjectAsync, accumulating
    /// them into a single Solution. Missing or unloadable projects are skipped with a warning
    /// rather than failing the whole analysis - partial results are still valuable.
    /// </summary>
    private static async Task<Solution> LoadProjectsFromPathsAsync(
        List<string> projectPaths,
        MSBuildWorkspace workspace,
        IProgress<ProjectLoadProgress> progress,
        CancellationToken cancellationToken,
        string sourceDescription)
    {
        foreach (var projectPath in projectPaths)
        {
            if (!File.Exists(projectPath))
            {
                Console.Error.WriteLine($"[loader] Skipping missing project referenced by {sourceDescription}: {projectPath}");
                continue;
            }

            try
            {
                await workspace.OpenProjectAsync(projectPath, progress, cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                // Keep going - one bad/unsupported project shouldn't sink the whole analysis.
                Console.Error.WriteLine($"[loader] Failed to load project '{projectPath}': {ex.Message}");
            }
        }

        return workspace.CurrentSolution;
    }
}
