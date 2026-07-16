using System.Text;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Reporting;

/// <summary>
/// Turns dependency-edge data (from ProjectIntelligence.Core.Models) into Mermaid diagram
/// fences for embedding directly in the Markdown report. Pure presentation - no analysis.
/// </summary>
internal static class MermaidDiagramBuilder
{
    public static string ToProjectMermaid(IEnumerable<DependencyEdge> edges)
    {
        var sb = new StringBuilder();
        sb.AppendLine("```mermaid");
        sb.AppendLine("graph LR");
        foreach (var e in edges.DistinctBy(e => (e.From, e.To)))
        {
            sb.AppendLine($"    {Safe(e.From)}[\"{e.From}\"] --> {Safe(e.To)}[\"{e.To}\"]");
        }
        sb.AppendLine("```");
        return sb.ToString();
    }

    public static string ToClassMermaid(IEnumerable<DependencyEdge> edges, int maxEdges = 150)
    {
        var edgeList = edges.DistinctBy(e => (e.From, e.To, e.Kind)).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("```mermaid");
        sb.AppendLine("graph LR");
        foreach (var e in edgeList.Take(maxEdges))
        {
            var arrow = e.Kind switch
            {
                "Implements" => "-.->|implements|",
                "Inherits" => "==>|inherits|",
                _ => "-->|uses|"
            };
            sb.AppendLine($"    {Safe(e.From)}[\"{e.From}\"] {arrow} {Safe(e.To)}[\"{e.To}\"]");
        }
        if (edgeList.Count > maxEdges)
        {
            sb.AppendLine($"    %% ... truncated, {edgeList.Count - maxEdges} additional edges omitted for readability");
        }
        sb.AppendLine("```");
        return sb.ToString();
    }

    private static string Safe(string name) => new string(name.Where(char.IsLetterOrDigit).ToArray());
}
