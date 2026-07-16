using System.Text;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Infers the solution's architectural style (section 4) from project layering and the
/// direction of project references, then renders a Mermaid layer diagram.
/// This is a heuristic classifier - it explains its evidence so a reader can sanity-check it.
/// </summary>
public static class ArchitectureAnalyzer
{
    public static ArchitectureModel Analyze(SolutionModel solution)
    {
        var model = new ArchitectureModel();
        var projects = solution.Projects;
        var layers = projects.Select(p => p.InferredLayer).Distinct().ToList();

        var hasDomain = layers.Contains("Domain");
        var hasInfrastructure = layers.Contains("Infrastructure");
        var hasApplication = layers.Contains("Application");
        var hasPresentation = layers.Contains("Presentation");

        var infraDependsOnDomain = solution.ProjectDependencies.Any(e =>
            ProjectLayer(projects, e.From) == "Infrastructure" && ProjectLayer(projects, e.To) == "Domain");

        var domainDependsOnInfra = solution.ProjectDependencies.Any(e =>
            ProjectLayer(projects, e.From) == "Domain" && ProjectLayer(projects, e.To) == "Infrastructure");

        if (hasDomain && hasApplication && hasInfrastructure && hasPresentation && infraDependsOnDomain && !domainDependsOnInfra)
        {
            model.DetectedStyle = "Clean Architecture / Onion Architecture";
            model.Confidence = 0.8;
            model.SupportingEvidence.Add("Domain, Application, Infrastructure and Presentation projects are all present.");
            model.SupportingEvidence.Add("Infrastructure references Domain, and Domain has no outgoing reference to Infrastructure - dependencies point inward.");
        }
        else if (hasApplication && hasPresentation && hasInfrastructure)
        {
            model.DetectedStyle = "Layered Architecture";
            model.Confidence = 0.6;
            model.SupportingEvidence.Add("Distinct Presentation, Application and Infrastructure projects were found, referencing each other roughly top-down.");
        }
        else if (projects.Count == 1)
        {
            model.DetectedStyle = "Single-Project / Modular Monolith (folder-based modularity)";
            model.Confidence = 0.5;
            model.SupportingEvidence.Add("The solution contains a single project; any layering is expressed through folders and namespaces rather than project boundaries.");
        }
        else if (projects.Count(p => p.OutputType.Contains("Exe", StringComparison.OrdinalIgnoreCase)) > 1)
        {
            model.DetectedStyle = "Possible Microservice / Multi-host Solution";
            model.Confidence = 0.5;
            model.SupportingEvidence.Add("Multiple independently-executable projects were found in the same solution.");
        }
        else
        {
            model.DetectedStyle = "Modular Monolith / Other";
            model.Confidence = 0.4;
            model.SupportingEvidence.Add("Project layering did not clearly match Clean, Onion or strict Layered conventions - review project references manually.");
        }

        model.MermaidDiagram = BuildLayerDiagram(solution);
        return model;
    }

    private static string ProjectLayer(IEnumerable<ProjectModel> projects, string name) =>
        projects.FirstOrDefault(p => p.Name == name)?.InferredLayer ?? "Unclassified";

    private static string BuildLayerDiagram(SolutionModel solution)
    {
        var sb = new StringBuilder();
        sb.AppendLine("```mermaid");
        sb.AppendLine("graph TD");

        foreach (var group in solution.Projects.GroupBy(p => p.InferredLayer))
        {
            sb.AppendLine($"    subgraph {Safe(group.Key)}[\"{group.Key}\"]");
            foreach (var p in group)
            {
                sb.AppendLine($"        {Safe(p.Name)}[\"{p.Name}\"]");
            }
            sb.AppendLine("    end");
        }

        foreach (var edge in solution.ProjectDependencies.DistinctBy(e => (e.From, e.To)))
        {
            sb.AppendLine($"    {Safe(edge.From)} --> {Safe(edge.To)}");
        }

        sb.AppendLine("```");
        return sb.ToString();
    }

    private static string Safe(string name) => new string(name.Where(char.IsLetterOrDigit).ToArray());
}
