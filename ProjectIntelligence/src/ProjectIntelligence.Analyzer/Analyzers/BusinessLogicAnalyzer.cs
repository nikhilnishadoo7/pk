using System.Text;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Section 17 - the most important section per the spec. Selects methods on Service-category
/// classes (and any method with 3+ business-logic signals) as "important", then turns the
/// signals captured during type extraction into an ordered, human-readable step list and a
/// Mermaid flowchart, in the same spirit as the pipeline diagram in the spec itself.
/// </summary>
public static class BusinessLogicAnalyzer
{
    public static List<BusinessLogicFlow> Build(SolutionModel solution)
    {
        var flows = new List<BusinessLogicFlow>();

        var candidates = solution.AllClasses
            .Where(c => c.Category is ClassCategory.Service or ClassCategory.Controller)
            .SelectMany(c => c.Methods.Select(m => (Class: c, Method: m)))
            .Where(x => SignalCount(x.Method) >= 2)
            .ToList();

        foreach (var (cls, method) in candidates)
        {
            var flow = new BusinessLogicFlow
            {
                ServiceOrMethod = $"{cls.Name}.{method.Name}",
                Purpose = InferPurpose(cls, method)
            };

            flow.Inputs.AddRange(method.Parameters.Select(p => $"{p.Type} {p.Name}"));
            flow.Outputs.Add(method.ReturnType);

            var steps = BuildSteps(method);
            flow.Steps.AddRange(steps);
            flow.MermaidFlowchart = BuildMermaid(flow.ServiceOrMethod, steps);

            flows.Add(flow);
        }

        return flows;
    }

    private static int SignalCount(MethodModel m) =>
        new[] { m.HasValidation, m.HasConditionalLogic, m.HasLoop, m.HasTransaction, m.UsesCache,
                 m.CallsRepository, m.CallsExternalApi, m.HasLogging, m.HasErrorHandling }
        .Count(b => b);

    private static string InferPurpose(ClassModel cls, MethodModel m) =>
        $"{m.Name} on {cls.Name} ({(m.IsAsync ? "asynchronous" : "synchronous")}) - " +
        $"{(cls.Category == ClassCategory.Controller ? "handles an incoming API request" : "implements a business operation")}.";

    private static List<string> BuildSteps(MethodModel m)
    {
        var steps = new List<string>();

        if (m.HasValidation) steps.Add("Validate input");
        if (m.UsesCache) steps.Add("Check cache");
        if (m.CallsRepository) steps.Add("Read/write via repository or DbContext");
        if (m.CallsExternalApi) steps.Add("Call external API/service");
        if (m.HasConditionalLogic) steps.Add("Evaluate conditional business rules");
        if (m.HasLoop) steps.Add("Iterate over a collection of items");
        if (m.HasTransaction) steps.Add("Execute within a transaction");
        if (m.HasLogging) steps.Add("Log operation outcome");
        if (m.HasErrorHandling) steps.Add("Handle and/or translate exceptions");
        steps.Add($"Return {m.ReturnType}");

        return steps;
    }

    private static string BuildMermaid(string title, List<string> steps)
    {
        var sb = new StringBuilder();
        sb.AppendLine("```mermaid");
        sb.AppendLine("flowchart TD");
        sb.AppendLine($"    Start([\"{Escape(title)}\"])");

        var prevId = "Start";
        for (var i = 0; i < steps.Count; i++)
        {
            var id = $"S{i}";
            sb.AppendLine($"    {id}[\"{Escape(steps[i])}\"]");
            sb.AppendLine($"    {prevId} --> {id}");
            prevId = id;
        }

        sb.AppendLine("```");
        return sb.ToString();
    }

    private static string Escape(string s) => s.Replace("\"", "'");
}
