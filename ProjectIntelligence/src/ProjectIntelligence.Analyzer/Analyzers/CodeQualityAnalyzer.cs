using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>Section 21: lightweight, deterministic code-quality signals.</summary>
public static class CodeQualityAnalyzer
{
    private const int LargeClassMethodThreshold = 20;
    private const int LargeClassLineThreshold = 300;
    private const int LongMethodLineThreshold = 50;

    public static List<CodeQualityFinding> Build(SolutionModel solution)
    {
        var findings = new List<CodeQualityFinding>();

        foreach (var c in solution.AllClasses)
        {
            if (c.Methods.Count > LargeClassMethodThreshold || c.LineCount > LargeClassLineThreshold)
            {
                findings.Add(new CodeQualityFinding
                {
                    Category = "LargeClass",
                    Target = c.Name,
                    Description = $"{c.Name} has {c.Methods.Count} methods and ~{c.LineCount} lines - consider splitting responsibilities.",
                    Severity = CodeQualitySeverity.Warning
                });
            }

            foreach (var m in c.Methods.Where(m => m.LineCount > LongMethodLineThreshold))
            {
                findings.Add(new CodeQualityFinding
                {
                    Category = "LongMethod",
                    Target = $"{c.Name}.{m.Name}",
                    Description = $"{c.Name}.{m.Name} is ~{m.LineCount} lines long - consider extracting smaller methods.",
                    Severity = CodeQualitySeverity.Info
                });
            }
        }

        foreach (var cycle in FindProjectCycles(solution.ProjectDependencies))
        {
            findings.Add(new CodeQualityFinding
            {
                Category = "CircularDependency",
                Target = string.Join(" -> ", cycle),
                Description = $"Circular project reference detected: {string.Join(" -> ", cycle)}.",
                Severity = CodeQualitySeverity.Concern
            });
        }

        var implementedInterfaces = solution.AllClasses.SelectMany(c => c.ImplementedInterfaces).ToHashSet();
        foreach (var iface in solution.AllInterfaces.Where(i => !implementedInterfaces.Contains(i.Name)))
        {
            findings.Add(new CodeQualityFinding
            {
                Category = "UnusedInterface",
                Target = iface.Name,
                Description = $"{iface.Name} has no detected implementation within the solution.",
                Severity = CodeQualitySeverity.Info
            });
        }

        return findings;
    }

    private static List<List<string>> FindProjectCycles(IEnumerable<DependencyEdge> edges)
    {
        var graph = edges.GroupBy(e => e.From).ToDictionary(g => g.Key, g => g.Select(e => e.To).ToList());
        var cycles = new List<List<string>>();
        var visited = new HashSet<string>();

        foreach (var start in graph.Keys)
        {
            var path = new List<string> { start };
            var onStack = new HashSet<string> { start };
            Dfs(start, graph, path, onStack, cycles, visited);
        }

        return cycles;
    }

    private static void Dfs(
        string node, Dictionary<string, List<string>> graph, List<string> path,
        HashSet<string> onStack, List<List<string>> cycles, HashSet<string> globallyVisited)
    {
        if (!graph.TryGetValue(node, out var neighbors))
        {
            return;
        }

        foreach (var next in neighbors)
        {
            if (onStack.Contains(next))
            {
                var cycleStart = path.IndexOf(next);
                var cycle = path.Skip(cycleStart).Append(next).ToList();
                if (cycles.All(c => !c.SequenceEqual(cycle)))
                {
                    cycles.Add(cycle);
                }
                continue;
            }

            if (globallyVisited.Contains(next) || path.Count > 20)
            {
                continue;
            }

            path.Add(next);
            onStack.Add(next);
            Dfs(next, graph, path, onStack, cycles, globallyVisited);
            onStack.Remove(next);
            path.RemoveAt(path.Count - 1);
        }

        globallyVisited.Add(node);
    }
}
