using Microsoft.CodeAnalysis;
using ProjectIntelligence.Analyzer.Analyzers;
using ProjectIntelligence.Analyzer.Classification;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Pipeline;

/// <summary>
/// Runs the full pipeline from the spec:
///   Locate Solution -> Load Workspace -> Load Solution -> Compilation -> Syntax Analysis ->
///   Semantic Analysis -> Symbol Resolution -> Dependency Analysis -> Business Logic Analysis ->
///   (Documentation Generator lives in ProjectIntelligence.Reporting)
/// Each stage is a static analyzer so it stays independently testable; this class is purely
/// orchestration and aggregation into the single SolutionModel returned to the caller.
/// </summary>
public sealed class AnalysisPipeline
{
    private readonly SolutionLoader _loader = new();

    public async Task<SolutionModel> RunAsync(
        string inputPath,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        progress?.Report("Locating and loading solution/projects...");
        var (roslynSolution, workspace, displayName) = await _loader.LoadFromInputAsync(inputPath, cancellationToken: ct);

        using var _ = workspace;

        var solution = new SolutionModel
        {
            SolutionName = displayName,
            SolutionPath = inputPath
        };

        // --- Syntax + Semantic Analysis + Symbol Resolution, per project ---
        foreach (var roslynProject in roslynSolution.Projects.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"Analyzing project {roslynProject.Name}...");

            var projectModel = ProjectStructureAnalyzer.Build(roslynProject);
            await TypeExtractor.ExtractAsync(roslynProject, projectModel, ct);

            foreach (var c in projectModel.Classes)
            {
                c.Category = ClassCategorizer.Categorize(c);
                c.InferredResponsibility = InferResponsibility(c);
            }

            solution.Projects.Add(projectModel);
        }

        // --- Dependency Analysis ---
        progress?.Report("Analyzing dependencies...");
        solution.ProjectDependencies.AddRange(DependencyAnalyzer.BuildProjectDependencies(solution.Projects));
        solution.ClassDependencies.AddRange(DependencyAnalyzer.BuildClassDependencies(solution.AllClasses));

        // --- Call graph ---
        progress?.Report("Building call graph...");
        CallGraphBuilder.Link(solution);

        // --- Entities (needs DbSet index across the whole solution first) ---
        progress?.Report("Detecting entities...");
        var dbSetEntityNames = EntityAnalyzer.CollectDbSetEntityTypeNames(solution.Projects);
        foreach (var project in solution.Projects)
        {
            project.Entities.AddRange(EntityAnalyzer.Build(project, dbSetEntityNames));
        }

        // --- API surface ---
        progress?.Report("Documenting API surface...");
        solution.ApiEndpoints.AddRange(ApiAnalyzer.Build(solution.AllClasses));

        // --- Architecture ---
        progress?.Report("Inferring architecture...");
        solution.Architecture = ArchitectureAnalyzer.Analyze(solution);

        // --- Configuration, Database, Security, Logging ---
        progress?.Report("Analyzing configuration, database, security and logging...");
        solution.Configuration = ConfigurationAnalyzer.Build(solution);
        solution.Database = DatabaseAnalyzer.Build(solution);
        solution.Security = SecurityAnalyzer.Build(solution);
        solution.Logging = LoggingAnalyzer.Build(solution);

        // --- Design patterns ---
        progress?.Report("Detecting design patterns...");
        solution.DesignPatterns.AddRange(DesignPatternAnalyzer.Detect(solution));

        // --- Business Logic Analysis ---
        progress?.Report("Analyzing business logic...");
        solution.BusinessLogicFlows.AddRange(BusinessLogicAnalyzer.Build(solution));

        // --- Workflow discovery ---
        progress?.Report("Discovering workflows...");
        solution.Workflows.AddRange(WorkflowAnalyzer.Discover(solution));

        // --- Code quality ---
        progress?.Report("Summarizing code quality...");
        solution.CodeQualityFindings.AddRange(CodeQualityAnalyzer.Build(solution));

        progress?.Report("Analysis complete.");
        return solution;
    }

    private static string InferResponsibility(ClassModel c) => c.Category switch
    {
        ClassCategory.Controller => "Receives HTTP requests, delegates to application/service logic, and shapes the HTTP response.",
        ClassCategory.Service => "Implements application/business logic, coordinating repositories and other services.",
        ClassCategory.Repository => "Encapsulates data access for a specific aggregate or entity.",
        ClassCategory.Entity => "Represents a persisted domain entity.",
        ClassCategory.Dto => "Carries data across a boundary (API request/response or inter-layer transfer).",
        ClassCategory.Middleware => "Participates in the HTTP request pipeline, running cross-cutting logic per request.",
        ClassCategory.BackgroundService => "Runs long-lived or scheduled work outside the HTTP request lifecycle.",
        ClassCategory.Configuration => "Binds strongly-typed configuration from appsettings/environment via the Options pattern.",
        ClassCategory.Extension => "Provides static extension methods, typically for DI registration or type augmentation.",
        ClassCategory.Helper or ClassCategory.Utility => "Provides reusable, stateless helper logic used across the codebase.",
        ClassCategory.Model => "Represents an in-memory data shape not directly mapped to persistence.",
        _ => "Responsibility not conclusively inferred - review manually."
    };
}
