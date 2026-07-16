// IMPORTANT: MsBuildRegistration.RegisterOrThrow() MUST run before any type from
// Microsoft.CodeAnalysis.MSBuild (e.g. MSBuildWorkspace) is loaded by the JIT.
// That is why this call is the very first statement in Main, ahead of any other
// `using` of analyzer/reporting types that could transitively touch those APIs.
// See ProjectIntelligence.Analyzer/MsBuildRegistration.cs for the known gotchas
// (dotnet run vs. the built exe, QueryVisualStudioInstances() coming back empty, etc.)
// and the fallback strategy used here.
using ProjectIntelligence.Analyzer;

try
{
    MsBuildRegistration.RegisterOrThrow(msg => Console.WriteLine(msg));
}
catch (InvalidOperationException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

return await RunAsync(args);

// Everything below runs only after MSBuildLocator registration above has completed.
static async Task<int> RunAsync(string[] args)
{
    if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
    {
        PrintUsage();
        return args.Length == 0 ? 1 : 0;
    }

    var inputPath = args[0];
    var outputDir = GetOption(args, "--output") ?? Path.Combine(Directory.GetCurrentDirectory(), "analysis");

    string resolvedInputPath;
    string? tempExtractDir = null;

    try
    {
        if (inputPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            tempExtractDir = Path.Combine(Path.GetTempPath(), "project-intelligence-" + Guid.NewGuid().ToString("N"));
            Console.WriteLine($"Extracting {inputPath} -> {tempExtractDir}");
            System.IO.Compression.ZipFile.ExtractToDirectory(inputPath, tempExtractDir);
            resolvedInputPath = tempExtractDir;
        }
        else
        {
            resolvedInputPath = inputPath;
        }

        var pipeline = new ProjectIntelligence.Analyzer.Pipeline.AnalysisPipeline();
        var progress = new Progress<string>(msg => Console.WriteLine($"[analyze] {msg}"));

        var solutionModel = await pipeline.RunAsync(resolvedInputPath, progress);

        var generator = new ProjectIntelligence.Reporting.MarkdownReportGenerator();
        var markdown = generator.Generate(solutionModel);

        Directory.CreateDirectory(outputDir);
        var outputPath = Path.Combine(outputDir, "SOFTWARE_ANALYSIS_REPORT.md");
        await File.WriteAllTextAsync(outputPath, markdown);

        Console.WriteLine();
        Console.WriteLine($"Report written to: {outputPath}");
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Analysis failed: {ex.Message}");
        Console.Error.WriteLine(ex.StackTrace);
        return 1;
    }
    finally
    {
        if (tempExtractDir is not null && Directory.Exists(tempExtractDir))
        {
            try { Directory.Delete(tempExtractDir, recursive: true); } catch { /* best effort cleanup */ }
        }
    }
}

static string? GetOption(string[] args, string name)
{
    var idx = Array.IndexOf(args, name);
    return idx >= 0 && idx + 1 < args.Length ? args[idx + 1] : null;
}

static void PrintUsage()
{
    Console.WriteLine("""
    .NET Project Intelligence Platform

    Usage:
      project-intelligence <path-to-solution-folder-or-.sln-or-.slnx-or-.zip> [--output <output-directory>]

    Examples:
      project-intelligence ./MySolution
      project-intelligence ./MySolution/MySolution.sln
      project-intelligence ./MySolution.zip --output ./analysis

    Output:
      Writes a single SOFTWARE_ANALYSIS_REPORT.md into the output directory
      (defaults to ./analysis).
    """);
}
