using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Section 12: builds the "called by" side of the call graph. MethodModel.CalledMethods is
/// populated during syntax extraction with the *simple names* of invoked members (fast, but not
/// symbol-resolved). This stage does a best-effort name match against every known method in the
/// solution to populate CalledBy; ambiguous names (overloads, same method name in multiple
/// unrelated types) will fan out to all matches, which is called out in the generated report.
/// </summary>
public static class CallGraphBuilder
{
    public static void Link(SolutionModel solution)
    {
        var allMethods = solution.AllClasses.SelectMany(c => c.Methods)
            .Concat(solution.AllClasses.SelectMany(c => c.Constructors))
            .Concat(solution.AllRecords.SelectMany(r => r.Methods))
            .ToList();

        var byName = allMethods.GroupBy(m => m.Name).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var caller in allMethods)
        {
            foreach (var calledName in caller.CalledMethods.Distinct())
            {
                if (!byName.TryGetValue(calledName, out var callees))
                {
                    continue;
                }

                foreach (var callee in callees)
                {
                    if (ReferenceEquals(callee, caller))
                    {
                        continue; // don't self-link (recursive calls are still visible via CalledMethods)
                    }

                    var label = $"{caller.ContainingType}.{caller.Name}";
                    if (!callee.CalledBy.Contains(label))
                    {
                        callee.CalledBy.Add(label);
                    }
                }
            }
        }
    }
}
