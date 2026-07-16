namespace ProjectIntelligence.Core.Models;

/// <summary>
/// Root aggregate representing everything discovered about the analyzed .NET solution.
/// This is the single object passed from the Analyzer pipeline to the Reporting layer.
/// </summary>
public sealed class SolutionModel
{
    public string SolutionName { get; set; } = string.Empty;
    public string SolutionPath { get; set; } = string.Empty;
    public DateTimeOffset AnalyzedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public List<ProjectModel> Projects { get; } = new();

    // Aggregated cross-project results, populated by later pipeline stages.
    public List<ApiEndpointModel> ApiEndpoints { get; } = new();
    public List<DependencyEdge> ProjectDependencies { get; } = new();
    public List<DependencyEdge> ClassDependencies { get; } = new();
    public List<WorkflowModel> Workflows { get; } = new();
    public List<DesignPatternMatch> DesignPatterns { get; } = new();
    public List<BusinessLogicFlow> BusinessLogicFlows { get; } = new();
    public List<CodeQualityFinding> CodeQualityFindings { get; } = new();
    public ArchitectureModel Architecture { get; set; } = new();
    public DatabaseModel Database { get; set; } = new();
    public SecurityModel Security { get; set; } = new();
    public LoggingModel Logging { get; set; } = new();
    public ConfigurationModel Configuration { get; set; } = new();

    // Convenience aggregates used heavily by the Executive Summary section.
    public IEnumerable<ClassModel> AllClasses => Projects.SelectMany(p => p.Classes);
    public IEnumerable<InterfaceModel> AllInterfaces => Projects.SelectMany(p => p.Interfaces);
    public IEnumerable<RecordModel> AllRecords => Projects.SelectMany(p => p.Records);
    public IEnumerable<EnumModel> AllEnums => Projects.SelectMany(p => p.Enums);
    public IEnumerable<MethodModel> AllMethods => AllClasses.SelectMany(c => c.Methods)
        .Concat(Projects.SelectMany(p => p.Records).SelectMany(r => r.Methods));
    public IEnumerable<EntityModel> AllEntities => Projects.SelectMany(p => p.Entities);

    public int TotalFiles => Projects.Sum(p => p.SourceFiles.Count);
}

public sealed class ProjectModel
{
    public string Name { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string TargetFramework { get; set; } = string.Empty;
    public string OutputType { get; set; } = string.Empty; // Exe, Library, WinExe...
    public string InferredLayer { get; set; } = "Unclassified"; // Presentation, Application, Domain, Infrastructure...
    public string InferredPurpose { get; set; } = string.Empty;

    public List<string> SourceFiles { get; } = new();
    public List<string> ReferencedProjectNames { get; } = new();
    public List<PackageReference> PackageReferences { get; } = new();

    public List<ClassModel> Classes { get; } = new();
    public List<InterfaceModel> Interfaces { get; } = new();
    public List<RecordModel> Records { get; } = new();
    public List<EnumModel> Enums { get; } = new();
    public List<EntityModel> Entities { get; } = new();
    public List<NamespaceModel> Namespaces { get; } = new();
}

public sealed class PackageReference
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
}

public sealed class NamespaceModel
{
    public string Name { get; set; } = string.Empty;
    public List<string> ClassNames { get; } = new();
    public List<string> InterfaceNames { get; } = new();
    public string InferredPurpose { get; set; } = string.Empty;
}

public sealed class ArchitectureModel
{
    public string DetectedStyle { get; set; } = "Unknown"; // Clean, Layered, Onion, Vertical Slice, Modular Monolith, Microservice, Other
    public double Confidence { get; set; }
    public List<string> SupportingEvidence { get; } = new();
    public string MermaidDiagram { get; set; } = string.Empty;
}
