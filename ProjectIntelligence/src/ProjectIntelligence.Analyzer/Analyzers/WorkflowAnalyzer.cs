using System.Text;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Section 18: discovers recognizable end-to-end workflows (registration, login, verification,
/// payment, order processing, etc.) by matching controller/service method names against common
/// workflow keywords, then follows one level of outgoing calls to sketch entry -> exit points.
/// </summary>
public static class WorkflowAnalyzer
{
    private static readonly string[] Keywords =
    {
        "Register", "SignUp", "Login", "SignIn", "Logout", "Verify", "Verification",
        "Payment", "Pay", "Checkout", "Order", "Refund", "Cancel", "Approve", "Reject",
        "Upload", "Download", "Reset", "Confirm"
    };

    public static List<WorkflowModel> Discover(SolutionModel solution)
    {
        var workflows = new List<WorkflowModel>();

        var entryPoints = solution.AllClasses
            .Where(c => c.Category is ClassCategory.Controller or ClassCategory.Service)
            .SelectMany(c => c.Methods.Select(m => (Class: c, Method: m)))
            .Where(x => Keywords.Any(k => x.Method.Name.Contains(k, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        foreach (var group in entryPoints.GroupBy(x => NormalizeName(x.Method.Name)))
        {
            var first = group.First();
            var workflow = new WorkflowModel
            {
                Name = group.Key,
                EntryPoint = $"{first.Class.Name}.{first.Method.Name}"
            };

            foreach (var (cls, method) in group)
            {
                workflow.ExecutionSteps.Add($"{cls.Name}.{method.Name} is invoked" +
                    (method.CalledMethods.Count > 0
                        ? $", which calls: {string.Join(", ", method.CalledMethods.Distinct().Take(6))}"
                        : "."));

                if (method.HasConditionalLogic)
                {
                    workflow.Decisions.Add($"{method.Name} branches on business conditions before completing.");
                }

                workflow.Dependencies.AddRange(method.CalledMethods.Distinct().Take(6));
            }

            workflow.ExitPoints.Add($"Returns {first.Method.ReturnType} to the caller.");
            workflow.MermaidFlowchart = BuildFlowchart(workflow);
            workflow.MermaidSequence = BuildSequence(workflow, first.Class.Name);

            workflows.Add(workflow);
        }

        return workflows;
    }

    private static string NormalizeName(string methodName)
    {
        foreach (var k in Keywords)
        {
            if (methodName.Contains(k, StringComparison.OrdinalIgnoreCase))
            {
                return k;
            }
        }
        return methodName;
    }

    private static string BuildFlowchart(WorkflowModel wf)
    {
        var sb = new StringBuilder();
        sb.AppendLine("```mermaid");
        sb.AppendLine("flowchart TD");
        sb.AppendLine($"    Entry([\"{Escape(wf.EntryPoint)}\"])");
        var prev = "Entry";
        for (var i = 0; i < wf.Dependencies.Distinct().Take(8).Count(); i++)
        {
            var dep = wf.Dependencies.Distinct().ElementAt(i);
            var id = $"D{i}";
            sb.AppendLine($"    {id}[\"{Escape(dep)}\"]");
            sb.AppendLine($"    {prev} --> {id}");
            prev = id;
        }
        sb.AppendLine($"    {prev} --> Exit([\"Response\"])");
        sb.AppendLine("```");
        return sb.ToString();
    }

    private static string BuildSequence(WorkflowModel wf, string entryClass)
    {
        var sb = new StringBuilder();
        sb.AppendLine("```mermaid");
        sb.AppendLine("sequenceDiagram");
        sb.AppendLine("    participant Client");
        sb.AppendLine($"    participant {Safe(entryClass)}");
        sb.AppendLine($"    Client->>{Safe(entryClass)}: {wf.Name}");
        foreach (var dep in wf.Dependencies.Distinct().Take(6))
        {
            sb.AppendLine($"    {Safe(entryClass)}->>{Safe(dep)}: call");
        }
        sb.AppendLine($"    {Safe(entryClass)}-->>Client: response");
        sb.AppendLine("```");
        return sb.ToString();
    }

    private static string Escape(string s) => s.Replace("\"", "'");
    private static string Safe(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()) is { Length: > 0 } r ? r : "X";
}
