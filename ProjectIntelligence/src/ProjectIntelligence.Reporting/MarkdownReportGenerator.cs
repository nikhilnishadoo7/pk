using System.Text;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Reporting;

/// <summary>
/// Renders a SolutionModel into the single SOFTWARE_ANALYSIS_REPORT.md deliverable described
/// in the spec (sections 1-22 plus a table of contents). Deterministic: same SolutionModel in,
/// same Markdown out, so output can be diffed across analysis runs.
/// </summary>
public sealed partial class MarkdownReportGenerator
{
    public string Generate(SolutionModel s)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"# Software Analysis Report - {s.SolutionName}");
        sb.AppendLine();
        sb.AppendLine($"_Generated {s.AnalyzedAtUtc:yyyy-MM-dd HH:mm} UTC by the .NET Project Intelligence Platform_");
        sb.AppendLine();

        AppendTableOfContents(sb);

        AppendExecutiveSummary(sb, s);
        AppendSolutionStructure(sb, s);
        AppendProjectAnalysis(sb, s);
        AppendArchitectureAnalysis(sb, s);
        AppendNamespaceAnalysis(sb, s);
        AppendClassDocumentation(sb, s);
        AppendInterfaceDocumentation(sb, s);
        AppendEntityDocumentation(sb, s);
        AppendApiDocumentation(sb, s);
        AppendMethodDocumentation(sb, s);
        AppendDependencyAnalysis(sb, s);
        AppendCallGraphAnalysis(sb, s);
        AppendDatabaseAnalysis(sb, s);
        AppendConfigurationAnalysis(sb, s);
        AppendSecurityAnalysis(sb, s);
        AppendLoggingAnalysis(sb, s);
        AppendBusinessLogicAnalysis(sb, s);
        AppendWorkflowAnalysis(sb, s);
        AppendDesignPatternAnalysis(sb, s);
        AppendClassDiagram(sb, s);
        AppendCodeQualitySummary(sb, s);
        AppendFinalSummary(sb, s);

        return sb.ToString();
    }

    private static void AppendTableOfContents(StringBuilder sb)
    {
        sb.AppendLine("## Table of Contents");
        sb.AppendLine();
        string[] sections =
        {
            "1. Executive Summary", "2. Solution Structure", "3. Project Analysis",
            "4. Architecture Analysis", "5. Namespace Analysis", "6. Class Documentation",
            "7. Interface Documentation", "8. Entity Documentation", "9. API Documentation",
            "10. Method Documentation", "11. Dependency Analysis", "12. Call Graph Analysis",
            "13. Database Analysis", "14. Configuration Analysis", "15. Security Analysis",
            "16. Logging & Observability", "17. Business Logic Analysis", "18. Workflow Analysis",
            "19. Design Pattern Detection", "20. Class Diagram", "21. Code Quality Summary",
            "22. Final Project Summary"
        };
        foreach (var section in sections)
        {
            var anchor = section[(section.IndexOf(' ') + 1)..].ToLowerInvariant().Replace(' ', '-').Replace("&", "").Replace("--", "-");
            sb.AppendLine($"- [{section}](#{anchor})");
        }
        sb.AppendLine();
    }

    private static void AppendExecutiveSummary(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 1. Executive Summary");
        sb.AppendLine();
        sb.AppendLine($"- **Solution Name:** {s.SolutionName}");
        sb.AppendLine($"- **Total Projects:** {s.Projects.Count}");
        sb.AppendLine($"- **Total Files:** {s.TotalFiles}");
        sb.AppendLine($"- **Total Classes:** {s.AllClasses.Count()}");
        sb.AppendLine($"- **Total Interfaces:** {s.AllInterfaces.Count()}");
        sb.AppendLine($"- **Total Records:** {s.AllRecords.Count()}");
        sb.AppendLine($"- **Total Enums:** {s.AllEnums.Count()}");
        sb.AppendLine($"- **Total APIs:** {s.ApiEndpoints.Count}");
        sb.AppendLine($"- **Total Entities:** {s.AllEntities.Count()}");
        sb.AppendLine($"- **Total Services:** {s.AllClasses.Count(c => c.Category == ClassCategory.Service)}");
        sb.AppendLine($"- **Total Repositories:** {s.AllClasses.Count(c => c.Category == ClassCategory.Repository)}");
        sb.AppendLine($"- **Total Methods:** {s.AllMethods.Count()}");
        sb.AppendLine($"- **Target Frameworks:** {string.Join(", ", s.Projects.Select(p => p.TargetFramework).Distinct())}");
        sb.AppendLine($"- **Overall Architecture:** {s.Architecture.DetectedStyle}");
        sb.AppendLine();

        var techStack = s.Projects.SelectMany(p => p.PackageReferences).Select(p => p.Name)
            .Distinct().OrderBy(n => n).Take(25).ToList();
        if (techStack.Count > 0)
        {
            sb.AppendLine("**Technology Stack (top packages):** " + string.Join(", ", techStack));
            sb.AppendLine();
        }
    }

    private static void AppendSolutionStructure(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 2. Solution Structure");
        sb.AppendLine();
        sb.AppendLine("```text");
        sb.AppendLine($"{s.SolutionName}.sln");
        foreach (var project in s.Projects)
        {
            sb.AppendLine($"└── {project.Name} ({project.TargetFramework}, {project.OutputType})");
            foreach (var file in project.SourceFiles.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(500))
            {
                var rel = RelativeToProject(project.FilePath, file);
                sb.AppendLine($"    ├── {rel}");
            }
            if (project.SourceFiles.Count > 500)
            {
                sb.AppendLine($"    └── ... {project.SourceFiles.Count - 500} more files");
            }
        }
        sb.AppendLine("```");
        sb.AppendLine();

        if (s.Configuration.ConfigurationFiles.Count > 0)
        {
            sb.AppendLine("**Configuration files discovered:**");
            foreach (var f in s.Configuration.ConfigurationFiles)
            {
                sb.AppendLine($"- `{f}`");
            }
            sb.AppendLine();
        }
    }

    private static string RelativeToProject(string projectFilePath, string filePath)
    {
        var dir = Path.GetDirectoryName(projectFilePath);
        if (dir is null) return filePath;
        try { return Path.GetRelativePath(dir, filePath); } catch { return filePath; }
    }

    private static void AppendProjectAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 3. Project Analysis");
        sb.AppendLine();
        foreach (var p in s.Projects)
        {
            sb.AppendLine($"### {p.Name}");
            sb.AppendLine();
            sb.AppendLine($"- **Layer:** {p.InferredLayer}");
            sb.AppendLine($"- **Purpose:** {p.InferredPurpose}");
            sb.AppendLine($"- **Target Framework:** {p.TargetFramework}");
            sb.AppendLine($"- **Output Type:** {p.OutputType}");
            sb.AppendLine($"- **Referenced Projects:** {(p.ReferencedProjectNames.Count > 0 ? string.Join(", ", p.ReferencedProjectNames) : "_none_")}");

            if (p.PackageReferences.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("| Package | Version |");
                sb.AppendLine("|---|---|");
                foreach (var pkg in p.PackageReferences.OrderBy(x => x.Name))
                {
                    sb.AppendLine($"| {pkg.Name} | {pkg.Version} |");
                }
            }
            sb.AppendLine();
        }
    }

    private static void AppendArchitectureAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 4. Architecture Analysis");
        sb.AppendLine();
        sb.AppendLine($"**Detected Style:** {s.Architecture.DetectedStyle} (confidence: {s.Architecture.Confidence:P0})");
        sb.AppendLine();
        foreach (var evidence in s.Architecture.SupportingEvidence)
        {
            sb.AppendLine($"- {evidence}");
        }
        sb.AppendLine();
        sb.AppendLine(s.Architecture.MermaidDiagram);
        sb.AppendLine();
    }

    private static void AppendNamespaceAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 5. Namespace Analysis");
        sb.AppendLine();
        foreach (var project in s.Projects)
        {
            foreach (var ns in project.Namespaces.OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase))
            {
                sb.AppendLine($"### `{ns.Name}`");
                sb.AppendLine($"- Classes: {(ns.ClassNames.Count > 0 ? string.Join(", ", ns.ClassNames) : "_none_")}");
                sb.AppendLine($"- Interfaces: {(ns.InterfaceNames.Count > 0 ? string.Join(", ", ns.InterfaceNames) : "_none_")}");
                sb.AppendLine();
            }
        }
    }

    private static void AppendClassDocumentation(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 6. Class Documentation");
        sb.AppendLine();
        foreach (var category in Enum.GetValues<ClassCategory>())
        {
            var classes = s.AllClasses.Where(c => c.Category == category).ToList();
            if (classes.Count == 0) continue;

            sb.AppendLine($"### {category}");
            sb.AppendLine();
            foreach (var c in classes.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
            {
                sb.AppendLine($"#### {c.Name}");
                sb.AppendLine($"- **Namespace:** `{c.Namespace}`");
                sb.AppendLine($"- **File:** `{c.FilePath}`");
                sb.AppendLine($"- **Accessibility:** {c.Accessibility}");
                if (c.BaseClass is not null) sb.AppendLine($"- **Base Class:** {c.BaseClass}");
                if (c.ImplementedInterfaces.Count > 0) sb.AppendLine($"- **Implements:** {string.Join(", ", c.ImplementedInterfaces)}");
                if (c.Attributes.Count > 0) sb.AppendLine($"- **Attributes:** {string.Join(", ", c.Attributes)}");
                sb.AppendLine($"- **Responsibility:** {c.InferredResponsibility}");
                if (c.Dependencies.Count > 0) sb.AppendLine($"- **Dependencies:** {string.Join(", ", c.Dependencies.Distinct())}");
                if (c.Properties.Count > 0)
                {
                    sb.AppendLine($"- **Properties:** {string.Join(", ", c.Properties.Select(p => $"{p.Type} {p.Name}"))}");
                }
                if (c.Methods.Count > 0)
                {
                    sb.AppendLine($"- **Methods:** {string.Join(", ", c.Methods.Select(m => $"{m.Name}({m.Parameters.Count})"))}");
                }
                sb.AppendLine();
            }
        }
    }

    private static void AppendInterfaceDocumentation(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 7. Interface Documentation");
        sb.AppendLine();

        var implementorsByInterface = s.AllClasses
            .SelectMany(c => c.ImplementedInterfaces.Select(i => (Interface: i, Class: c.Name)))
            .GroupBy(x => x.Interface)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Class).ToList());

        foreach (var i in s.AllInterfaces.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase))
        {
            var implementors = implementorsByInterface.TryGetValue(i.Name, out var list) ? list : new List<string>();
            sb.AppendLine($"### {i.Name}");
            sb.AppendLine($"- **Namespace:** `{i.Namespace}`");
            sb.AppendLine($"- **Methods:** {(i.Methods.Count > 0 ? string.Join(", ", i.Methods.Select(m => m.Name)) : "_none_")}");
            sb.AppendLine($"- **Implemented By:** {(implementors.Count > 0 ? string.Join(", ", implementors) : "_no implementation found in solution_")}");
            sb.AppendLine();
        }
    }
}
