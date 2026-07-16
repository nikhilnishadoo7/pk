using System.Text;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Reporting;

public sealed partial class MarkdownReportGenerator
{
    private static void AppendEntityDocumentation(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 8. Entity Documentation");
        sb.AppendLine();
        foreach (var kind in Enum.GetValues<EntityKind>())
        {
            var entities = s.AllEntities.Where(e => e.Kind == kind).ToList();
            if (entities.Count == 0) continue;

            sb.AppendLine($"### {kind}");
            sb.AppendLine();
            foreach (var e in entities.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase))
            {
                sb.AppendLine($"#### {e.Name}");
                if (e.MappedTable is not null) sb.AppendLine($"- **Mapped Table:** {e.MappedTable}");
                if (e.Keys.Count > 0) sb.AppendLine($"- **Key(s):** {string.Join(", ", e.Keys)}");
                if (e.Properties.Count > 0) sb.AppendLine($"- **Properties:** {string.Join(", ", e.Properties)}");
                if (e.Relationships.Count > 0)
                {
                    sb.AppendLine($"- **Relationships:** {string.Join(", ", e.Relationships.Select(r => $"{r.NavigationPropertyName} -> {r.TargetEntity} ({r.Cardinality})"))}");
                }
                sb.AppendLine();
            }
        }
    }

    private static void AppendApiDocumentation(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 9. API Documentation");
        sb.AppendLine();
        if (s.ApiEndpoints.Count == 0)
        {
            sb.AppendLine("_No controller-based HTTP endpoints were detected. If this solution uses Minimal APIs (`app.MapGet`, etc.), those are not yet extracted by this analyzer version._");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("| Method | Route | Controller.Action | Auth | Request | Response |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var e in s.ApiEndpoints.OrderBy(e => e.Route, StringComparer.OrdinalIgnoreCase))
        {
            sb.AppendLine($"| {e.HttpMethod} | `{e.Route}` | {e.Controller}.{e.Action} | {(e.RequiresAuthentication ? "Yes" : "No")} | {e.RequestModel ?? "-"} | {e.ResponseModel ?? "-"} |");
        }
        sb.AppendLine();
    }

    private static void AppendMethodDocumentation(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 10. Method Documentation");
        sb.AppendLine();
        sb.AppendLine("_Full detail is provided for methods on Service, Repository and Controller classes; getters/setters and trivial methods on other categories are omitted for readability._");
        sb.AppendLine();

        var interesting = s.AllClasses.Where(c => c.Category is ClassCategory.Service or ClassCategory.Repository or ClassCategory.Controller);
        foreach (var c in interesting.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (c.Methods.Count == 0) continue;
            sb.AppendLine($"### {c.Name}");
            foreach (var m in c.Methods)
            {
                sb.AppendLine($"- **{m.Name}**({string.Join(", ", m.Parameters.Select(p => $"{p.Type} {p.Name}"))}) : {m.ReturnType}" +
                    $"{(m.IsAsync ? " [async]" : "")}{(m.IsStatic ? " [static]" : "")} - {m.Accessibility}");
                if (m.CalledMethods.Count > 0)
                {
                    sb.AppendLine($"  - Calls: {string.Join(", ", m.CalledMethods.Distinct().Take(10))}");
                }
                if (m.CalledBy.Count > 0)
                {
                    sb.AppendLine($"  - Called By: {string.Join(", ", m.CalledBy.Distinct().Take(10))}");
                }
                if (m.ExceptionsThrown.Count > 0)
                {
                    sb.AppendLine($"  - Throws: {string.Join(", ", m.ExceptionsThrown.Distinct())}");
                }
            }
            sb.AppendLine();
        }
    }

    private static void AppendDependencyAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 11. Dependency Analysis");
        sb.AppendLine();
        sb.AppendLine("### Project Dependency Graph");
        sb.AppendLine();
        sb.AppendLine(MermaidDiagramBuilder.ToProjectMermaid(s.ProjectDependencies));
        sb.AppendLine();
        sb.AppendLine("### Class Dependency Graph");
        sb.AppendLine();
        sb.AppendLine("_Constructor-injection, inheritance and interface-implementation edges. Diagram is truncated for very large solutions; see the class documentation section for the complete per-class dependency list._");
        sb.AppendLine();
        sb.AppendLine(MermaidDiagramBuilder.ToClassMermaid(s.ClassDependencies));
        sb.AppendLine();
    }

    private static void AppendCallGraphAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 12. Call Graph Analysis");
        sb.AppendLine();
        sb.AppendLine("_Call graph edges are resolved by member name across the whole solution; overloaded or " +
            "identically-named methods on unrelated types may appear as extra edges. See section 10 for full per-method call lists._");
        sb.AppendLine();

        var recursive = s.AllMethods.Where(m => m.CalledMethods.Contains(m.Name)).ToList();
        if (recursive.Count > 0)
        {
            sb.AppendLine("**Recursive methods detected:**");
            foreach (var m in recursive)
            {
                sb.AppendLine($"- {m.ContainingType}.{m.Name}");
            }
            sb.AppendLine();
        }

        var mostCalled = s.AllMethods.OrderByDescending(m => m.CalledBy.Count).Take(10).Where(m => m.CalledBy.Count > 0).ToList();
        if (mostCalled.Count > 0)
        {
            sb.AppendLine("**Most-called methods:**");
            foreach (var m in mostCalled)
            {
                sb.AppendLine($"- {m.ContainingType}.{m.Name} - called by {m.CalledBy.Count} method(s)");
            }
            sb.AppendLine();
        }
    }

    private static void AppendDatabaseAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 13. Database Analysis");
        sb.AppendLine();
        var db = s.Database;
        sb.AppendLine($"- **DbContext(s):** {(db.DbContexts.Count > 0 ? string.Join(", ", db.DbContexts) : "_none detected_")}");
        sb.AppendLine($"- **Uses Transactions:** {(db.UsesTransactions ? "Yes" : "No")}");
        sb.AppendLine($"- **Dapper Repositories:** {(db.DapperRepositories.Count > 0 ? string.Join(", ", db.DapperRepositories) : "_none detected_")}");
        sb.AppendLine($"- **Raw SQL Usage:** {(db.RawSqlQueries.Count > 0 ? string.Join(", ", db.RawSqlQueries) : "_none detected_")}");
        sb.AppendLine($"- **Stored Procedure Calls:** {(db.StoredProcedureCalls.Count > 0 ? string.Join(", ", db.StoredProcedureCalls) : "_none detected_")}");
        sb.AppendLine();

        if (db.DbSets.Count > 0)
        {
            sb.AppendLine("| DbContext | DbSet Property | Entity Type |");
            sb.AppendLine("|---|---|---|");
            foreach (var set in db.DbSets)
            {
                sb.AppendLine($"| {set.DbContextName} | {set.PropertyName} | {set.EntityType} |");
            }
            sb.AppendLine();
        }
    }

    private static void AppendConfigurationAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 14. Configuration Analysis");
        sb.AppendLine();
        var cfg = s.Configuration;
        sb.AppendLine($"- **Configuration Files:** {(cfg.ConfigurationFiles.Count > 0 ? string.Join(", ", cfg.ConfigurationFiles.Select(Path.GetFileName)) : "_none found_")}");
        sb.AppendLine($"- **Options-Pattern Classes:** {(cfg.OptionsClasses.Count > 0 ? string.Join(", ", cfg.OptionsClasses) : "_none detected_")}");
        sb.AppendLine($"- **Environment Variables Referenced:** {(cfg.EnvironmentVariablesReferenced.Count > 0 ? string.Join(", ", cfg.EnvironmentVariablesReferenced.Distinct()) : "_none detected_")}");
        sb.AppendLine();
        if (cfg.DependencyInjectionRegistrations.Count > 0)
        {
            sb.AppendLine("**Dependency Injection Registrations (from Program.cs/Startup.cs):**");
            foreach (var reg in cfg.DependencyInjectionRegistrations.Distinct())
            {
                sb.AppendLine($"- `services.{reg}(...)`");
            }
            sb.AppendLine();
        }
    }

    private static void AppendSecurityAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 15. Security Analysis");
        sb.AppendLine();
        var sec = s.Security;
        sb.AppendLine($"- **JWT Authentication:** {(sec.UsesJwtAuthentication ? "Yes" : "No")}");
        sb.AppendLine($"- **CORS Configured:** {(sec.HasCorsConfiguration ? "Yes" : "No")}");
        sb.AppendLine($"- **Security Middleware:** {(sec.SecurityMiddleware.Count > 0 ? string.Join(", ", sec.SecurityMiddleware) : "_none detected_")}");
        sb.AppendLine($"- **Authorization Policy/Role Attributes:** {sec.AuthorizationPolicies.Count + sec.Roles.Count} occurrence(s)");
        sb.AppendLine($"- **Secret Management:** {(sec.SecretManagementReferences.Count > 0 ? string.Join(", ", sec.SecretManagementReferences) : "_none detected_")}");
        sb.AppendLine();
    }

    private static void AppendLoggingAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 16. Logging & Observability");
        sb.AppendLine();
        var log = s.Logging;
        sb.AppendLine($"- **ILogger Usage:** {(log.UsesILogger ? "Yes" : "No")}");
        sb.AppendLine($"- **Serilog:** {(log.UsesSerilog ? "Yes" : "No")}");
        sb.AppendLine($"- **NLog:** {(log.UsesNLog ? "Yes" : "No")}");
        sb.AppendLine($"- **OpenTelemetry:** {(log.UsesOpenTelemetry ? "Yes" : "No")}");
        sb.AppendLine($"- **Health Checks Configured:** {(log.HasHealthChecks ? "Yes" : "No")}");
        sb.AppendLine($"- **Audit-Logging-Related Types:** {(log.AuditLoggingReferences.Count > 0 ? string.Join(", ", log.AuditLoggingReferences) : "_none detected_")}");
        sb.AppendLine();
    }

    private static void AppendBusinessLogicAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 17. Business Logic Analysis");
        sb.AppendLine();
        if (s.BusinessLogicFlows.Count == 0)
        {
            sb.AppendLine("_No methods with significant business-logic signals (validation, branching, transactions, repository/external calls, etc.) were detected._");
            sb.AppendLine();
            return;
        }

        foreach (var flow in s.BusinessLogicFlows)
        {
            sb.AppendLine($"### {flow.ServiceOrMethod}");
            sb.AppendLine($"- **Purpose:** {flow.Purpose}");
            sb.AppendLine($"- **Inputs:** {(flow.Inputs.Count > 0 ? string.Join(", ", flow.Inputs) : "_none_")}");
            sb.AppendLine($"- **Outputs:** {string.Join(", ", flow.Outputs)}");
            sb.AppendLine();
            sb.AppendLine("**Step-by-step:**");
            sb.AppendLine();
            sb.AppendLine("```text");
            sb.AppendLine(string.Join("\n\n    ↓\n\n", flow.Steps));
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine(flow.MermaidFlowchart);
            sb.AppendLine();
        }
    }

    private static void AppendWorkflowAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 18. Workflow Analysis");
        sb.AppendLine();
        if (s.Workflows.Count == 0)
        {
            sb.AppendLine("_No workflows matching common naming conventions (registration, login, verification, payment, order, etc.) were discovered. Extend `WorkflowAnalyzer.Keywords` for domain-specific terminology._");
            sb.AppendLine();
            return;
        }

        foreach (var wf in s.Workflows)
        {
            sb.AppendLine($"### {wf.Name}");
            sb.AppendLine($"- **Entry Point:** {wf.EntryPoint}");
            foreach (var step in wf.ExecutionSteps)
            {
                sb.AppendLine($"  - {step}");
            }
            foreach (var d in wf.Decisions)
            {
                sb.AppendLine($"  - Decision: {d}");
            }
            foreach (var e in wf.ExitPoints)
            {
                sb.AppendLine($"  - Exit: {e}");
            }
            sb.AppendLine();
            sb.AppendLine(wf.MermaidFlowchart);
            sb.AppendLine();
            sb.AppendLine(wf.MermaidSequence);
            sb.AppendLine();
        }
    }

    private static void AppendDesignPatternAnalysis(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 19. Design Pattern Detection");
        sb.AppendLine();
        if (s.DesignPatterns.Count == 0)
        {
            sb.AppendLine("_No common design patterns were confidently detected by the current heuristics._");
            sb.AppendLine();
            return;
        }

        foreach (var p in s.DesignPatterns)
        {
            sb.AppendLine($"### {p.PatternName}");
            sb.AppendLine(p.Explanation);
            if (p.ParticipatingTypes.Count > 0)
            {
                sb.AppendLine($"- Participating types: {string.Join(", ", p.ParticipatingTypes)}");
            }
            sb.AppendLine();
        }
    }

    private static void AppendClassDiagram(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 20. Class Diagram");
        sb.AppendLine();
        sb.AppendLine("```mermaid");
        sb.AppendLine("classDiagram");
        foreach (var c in s.AllClasses.Take(120))
        {
            sb.AppendLine($"    class {Safe(c.Name)} {{");
            foreach (var p in c.Properties.Take(10))
            {
                sb.AppendLine($"        +{p.Type} {p.Name}");
            }
            foreach (var m in c.Methods.Take(10))
            {
                sb.AppendLine($"        +{m.ReturnType} {m.Name}()");
            }
            sb.AppendLine("    }");
            if (c.BaseClass is not null)
            {
                sb.AppendLine($"    {Safe(c.BaseClass)} <|-- {Safe(c.Name)}");
            }
            foreach (var iface in c.ImplementedInterfaces)
            {
                sb.AppendLine($"    {Safe(iface)} <|.. {Safe(c.Name)}");
            }
        }
        if (s.AllClasses.Count() > 120)
        {
            sb.AppendLine($"    %% ... truncated, {s.AllClasses.Count() - 120} additional classes omitted for readability");
        }
        sb.AppendLine("```");
        sb.AppendLine();
    }

    private static void AppendCodeQualitySummary(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 21. Code Quality Summary");
        sb.AppendLine();
        if (s.CodeQualityFindings.Count == 0)
        {
            sb.AppendLine("_No notable code-quality findings surfaced by the current heuristics._");
            sb.AppendLine();
            return;
        }

        foreach (var group in s.CodeQualityFindings.GroupBy(f => f.Category))
        {
            sb.AppendLine($"### {group.Key}");
            foreach (var f in group)
            {
                sb.AppendLine($"- **[{f.Severity}]** {f.Description}");
            }
            sb.AppendLine();
        }
    }

    private static void AppendFinalSummary(StringBuilder sb, SolutionModel s)
    {
        sb.AppendLine("## 22. Final Project Summary");
        sb.AppendLine();
        sb.AppendLine(
            $"**{s.SolutionName}** is organized as {s.Projects.Count} project(s) following a " +
            $"**{s.Architecture.DetectedStyle}** style. A typical request enters through " +
            $"{(s.ApiEndpoints.Count > 0 ? $"one of {s.ApiEndpoints.Count} documented HTTP endpoint(s) (section 9)" : "the application's entry point")}, " +
            $"is handled by {s.AllClasses.Count(c => c.Category == ClassCategory.Controller)} controller(s) which delegate to " +
            $"{s.AllClasses.Count(c => c.Category == ClassCategory.Service)} service(s), which in turn coordinate " +
            $"{s.AllClasses.Count(c => c.Category == ClassCategory.Repository)} repository/repositories" +
            $"{(s.Database.DbContexts.Count > 0 ? $" backed by {string.Join(", ", s.Database.DbContexts)}" : "")}. " +
            $"{(s.Security.UsesJwtAuthentication ? "JWT-based authentication" : "No JWT authentication was detected")}, and " +
            $"{(s.Logging.UsesSerilog ? "Serilog" : s.Logging.UsesILogger ? "the built-in ILogger abstraction" : "no consistent logging strategy")} " +
            $"is used for observability.");
        sb.AppendLine();
        sb.AppendLine("**Key domains/business flows identified:** " +
            (s.Workflows.Count > 0 ? string.Join(", ", s.Workflows.Select(w => w.Name)) : "none confidently identified - see section 17 for individual method-level business logic."));
        sb.AppendLine();
        sb.AppendLine("**Design patterns in use:** " +
            (s.DesignPatterns.Count > 0 ? string.Join(", ", s.DesignPatterns.Select(p => p.PatternName)) : "none confidently detected."));
        sb.AppendLine();
        sb.AppendLine("**Notable code-quality observations:** " +
            (s.CodeQualityFindings.Count > 0
                ? $"{s.CodeQualityFindings.Count} finding(s) across {s.CodeQualityFindings.Select(f => f.Category).Distinct().Count()} categories - see section 21."
                : "none of note."));
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("_This report was generated automatically from static analysis of the source code using Roslyn. " +
            "Heuristic sections (architecture style, design patterns, business-logic step lists, workflow discovery, " +
            "class categorization) are best-effort inferences intended to accelerate — not replace — human review._");
    }

    private static string Safe(string name) => new string(name.Where(char.IsLetterOrDigit).ToArray()) is { Length: > 0 } r ? r : "X";
}
