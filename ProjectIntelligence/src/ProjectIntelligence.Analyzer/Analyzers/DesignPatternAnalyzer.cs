using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Detects common design/architectural patterns (section 19) from naming conventions and
/// structural shape. Each match records the participating types and a plain-language explanation.
/// </summary>
public static class DesignPatternAnalyzer
{
    public static List<DesignPatternMatch> Detect(SolutionModel solution)
    {
        var matches = new List<DesignPatternMatch>();
        var classes = solution.AllClasses.ToList();
        var interfaces = solution.AllInterfaces.ToList();

        AddIfAny(matches, "Repository",
            classes.Where(c => c.Category == ClassCategory.Repository),
            c => $"{c.Name} encapsulates data access behind a repository abstraction.");

        AddIfAny(matches, "Unit of Work",
            classes.Where(c => c.Name.Contains("UnitOfWork")),
            c => $"{c.Name} coordinates multiple repositories/DbContext operations as a single transaction boundary.");

        AddIfAny(matches, "Factory",
            classes.Where(c => c.Name.EndsWith("Factory")),
            c => $"{c.Name} centralizes construction logic for a family of related objects.");

        AddIfAny(matches, "Builder",
            classes.Where(c => c.Name.EndsWith("Builder")),
            c => $"{c.Name} incrementally constructs a complex object via chained configuration.");

        AddIfAny(matches, "Strategy",
            interfaces.Where(i => i.ImplementedBy.Count >= 2),
            i => $"{i.Name} has {i.ImplementedBy.Count} interchangeable implementations, indicating a Strategy-style abstraction.");

        AddIfAny(matches, "Adapter",
            classes.Where(c => c.Name.EndsWith("Adapter")),
            c => $"{c.Name} adapts an external/incompatible API to a shape the application expects.");

        AddIfAny(matches, "Decorator",
            classes.Where(c => c.Name.EndsWith("Decorator")),
            c => $"{c.Name} wraps another implementation to add behaviour transparently.");

        AddIfAny(matches, "CQRS",
            classes.Where(c => c.Name.EndsWith("Command") || c.Name.EndsWith("Query") ||
                                c.Name.EndsWith("CommandHandler") || c.Name.EndsWith("QueryHandler")),
            c => $"{c.Name} separates a read or write concern, consistent with a CQRS-style split.");

        var usesMediator = classes.SelectMany(c => c.Dependencies).Any(d => d is "IMediator" or "ISender");
        if (usesMediator)
        {
            matches.Add(new DesignPatternMatch
            {
                PatternName = "Mediator",
                Explanation = "IMediator/ISender is used to decouple request senders from their handlers (MediatR-style Mediator pattern)."
            });
        }

        AddIfAny(matches, "Dependency Injection",
            classes.Where(c => c.Constructors.Any(ctor => ctor.Parameters.Count > 0)),
            c => null,
            summarizeInstead: $"{classes.Count(c => c.Constructors.Any(ctor => ctor.Parameters.Count > 0))} classes receive collaborators via constructor injection, the dominant pattern for wiring dependencies in this solution.");

        AddIfAny(matches, "Singleton",
            classes.Where(c => c.Fields.Any(f => f.IsStatic && f.Type == c.Name)),
            c => $"{c.Name} exposes a static self-typed field, a classic (non-DI) Singleton implementation.");

        return matches;
    }

    private static void AddIfAny<T>(
        List<DesignPatternMatch> matches, string patternName, IEnumerable<T> candidates,
        Func<T, string?> explain, string? summarizeInstead = null)
        where T : class
    {
        var list = candidates.ToList();
        if (list.Count == 0)
        {
            return;
        }

        var match = new DesignPatternMatch { PatternName = patternName };

        if (summarizeInstead is not null)
        {
            match.Explanation = summarizeInstead;
        }
        else
        {
            foreach (var item in list)
            {
                var name = item switch
                {
                    ClassModel c => c.Name,
                    InterfaceModel i => i.Name,
                    _ => item.ToString() ?? "?"
                };
                match.ParticipatingTypes.Add(name!);
            }
            match.Explanation = explain(list[0]) ?? string.Empty;
        }

        matches.Add(match);
    }
}
