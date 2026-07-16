using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Produces the dependency edges (section 11): project references, constructor-injection edges
/// between classes, and interface implementation edges. Rendering these edges as Mermaid
/// diagrams is a presentation concern and lives in ProjectIntelligence.Reporting instead, so the
/// analyzer stays focused purely on discovery/analysis per the pipeline's module boundaries.
/// </summary>
public static class DependencyAnalyzer
{
    public static List<DependencyEdge> BuildProjectDependencies(IEnumerable<ProjectModel> projects)
    {
        var edges = new List<DependencyEdge>();
        foreach (var project in projects)
        {
            foreach (var referenced in project.ReferencedProjectNames)
            {
                edges.Add(new DependencyEdge { From = project.Name, To = referenced, Kind = "ProjectReference" });
            }
        }
        return edges;
    }

    public static List<DependencyEdge> BuildClassDependencies(IEnumerable<ClassModel> classes)
    {
        var knownTypes = classes.Select(c => c.Name).ToHashSet();
        var edges = new List<DependencyEdge>();

        foreach (var c in classes)
        {
            foreach (var dep in c.Dependencies.Distinct())
            {
                var simplified = SimplifyType(dep);
                if (knownTypes.Contains(simplified) && simplified != c.Name)
                {
                    edges.Add(new DependencyEdge { From = c.Name, To = simplified, Kind = "ConstructorInjection" });
                }
            }

            foreach (var iface in c.ImplementedInterfaces)
            {
                edges.Add(new DependencyEdge { From = c.Name, To = iface, Kind = "Implements" });
            }

            if (c.BaseClass is not null && knownTypes.Contains(c.BaseClass))
            {
                edges.Add(new DependencyEdge { From = c.Name, To = c.BaseClass, Kind = "Inherits" });
            }
        }

        return edges;
    }

    private static string SimplifyType(string type)
    {
        var t = type.TrimEnd('?');
        var genericStart = t.IndexOf('<');
        return genericStart > 0 ? t[(genericStart + 1)..^1] : t;
    }
}
