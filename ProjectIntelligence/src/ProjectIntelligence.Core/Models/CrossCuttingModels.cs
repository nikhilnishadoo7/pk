namespace ProjectIntelligence.Core.Models;

public sealed class ApiEndpointModel
{
    public string HttpMethod { get; set; } = string.Empty; // GET, POST, PUT, DELETE, PATCH
    public string Route { get; set; } = string.Empty;
    public string Controller { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? RequestModel { get; set; }
    public string? ResponseModel { get; set; }
    public bool RequiresAuthentication { get; set; }
    public List<string> AuthorizationPolicies { get; } = new();
    public List<string> ValidationAttributes { get; } = new();
    public List<int> StatusCodes { get; } = new();
    public string Summary { get; set; } = string.Empty;
}

public sealed class DependencyEdge
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty; // ProjectReference, ConstructorInjection, Implements, etc.
}

public sealed class WorkflowModel
{
    public string Name { get; set; } = string.Empty;
    public string EntryPoint { get; set; } = string.Empty;
    public List<string> ExecutionSteps { get; } = new();
    public List<string> Decisions { get; } = new();
    public List<string> Dependencies { get; } = new();
    public List<string> ExitPoints { get; } = new();
    public string MermaidFlowchart { get; set; } = string.Empty;
    public string MermaidSequence { get; set; } = string.Empty;
}

public sealed class DesignPatternMatch
{
    public string PatternName { get; set; } = string.Empty;
    public List<string> ParticipatingTypes { get; } = new();
    public string Explanation { get; set; } = string.Empty;
}

public sealed class BusinessLogicFlow
{
    public string ServiceOrMethod { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public List<string> Inputs { get; } = new();
    public List<string> Outputs { get; } = new();
    public List<string> Steps { get; } = new();
    public string MermaidFlowchart { get; set; } = string.Empty;
}

public sealed class ConfigurationModel
{
    public List<string> ConfigurationFiles { get; } = new();
    public List<string> OptionsClasses { get; } = new();
    public List<string> EnvironmentVariablesReferenced { get; } = new();
    public List<string> DependencyInjectionRegistrations { get; } = new();
}

public sealed class DatabaseModel
{
    public List<string> DbContexts { get; } = new();
    public List<DbSetInfo> DbSets { get; } = new();
    public List<string> DapperRepositories { get; } = new();
    public List<string> RawSqlQueries { get; } = new();
    public List<string> StoredProcedureCalls { get; } = new();
    public bool UsesTransactions { get; set; }
}

public sealed class DbSetInfo
{
    public string PropertyName { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string DbContextName { get; set; } = string.Empty;
}

public sealed class SecurityModel
{
    public bool UsesJwtAuthentication { get; set; }
    public List<string> AuthorizationPolicies { get; } = new();
    public List<string> Roles { get; } = new();
    public List<string> Claims { get; } = new();
    public bool HasCorsConfiguration { get; set; }
    public List<string> SecurityMiddleware { get; } = new();
    public List<string> SecretManagementReferences { get; } = new();
}

public sealed class LoggingModel
{
    public bool UsesILogger { get; set; }
    public bool UsesSerilog { get; set; }
    public bool UsesNLog { get; set; }
    public bool UsesOpenTelemetry { get; set; }
    public bool HasHealthChecks { get; set; }
    public List<string> AuditLoggingReferences { get; } = new();
}

public enum CodeQualitySeverity { Info, Warning, Concern }

public sealed class CodeQualityFinding
{
    public string Category { get; set; } = string.Empty; // LargeClass, LongMethod, CircularDependency, UnusedPackage...
    public string Target { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public CodeQualitySeverity Severity { get; set; } = CodeQualitySeverity.Info;
}
