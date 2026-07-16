using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>Section 16: logging, tracing and health-check posture.</summary>
public static class LoggingAnalyzer
{
    public static LoggingModel Build(SolutionModel solution)
    {
        var packages = solution.Projects.SelectMany(p => p.PackageReferences).Select(p => p.Name).ToList();
        var methods = solution.AllClasses.SelectMany(c => c.Methods).ToList();

        var model = new LoggingModel
        {
            UsesILogger = methods.Any(m => m.HasLogging) ||
                solution.AllClasses.Any(c => c.Dependencies.Any(d => d.StartsWith("ILogger", StringComparison.Ordinal))),
            UsesSerilog = packages.Any(p => p.Contains("Serilog", StringComparison.OrdinalIgnoreCase)),
            UsesNLog = packages.Any(p => p.Contains("NLog", StringComparison.OrdinalIgnoreCase)),
            UsesOpenTelemetry = packages.Any(p => p.Contains("OpenTelemetry", StringComparison.OrdinalIgnoreCase)),
            HasHealthChecks = solution.Configuration.DependencyInjectionRegistrations
                .Any(r => r.Contains("HealthChecks", StringComparison.OrdinalIgnoreCase))
        };

        model.AuditLoggingReferences.AddRange(solution.AllClasses
            .Where(c => c.Name.Contains("Audit", StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Name)
            .Distinct());

        return model;
    }
}
