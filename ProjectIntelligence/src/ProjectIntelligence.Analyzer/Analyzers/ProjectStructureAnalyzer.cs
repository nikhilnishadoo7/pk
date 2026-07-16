using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Populates the structural (non-code) facts about each project: target framework,
/// output type, package references and project references. Reads the .csproj XML directly
/// because these SDK-style properties are more reliably obtained from the file itself than
/// from Roslyn's ParseOptions/CompilationOptions.
/// </summary>
public static class ProjectStructureAnalyzer
{
    public static ProjectModel Build(Project roslynProject)
    {
        var model = new ProjectModel
        {
            Name = roslynProject.Name,
            FilePath = roslynProject.FilePath ?? string.Empty,
            OutputType = roslynProject.CompilationOptions?.OutputKind.ToString() ?? "Unknown"
        };

        foreach (var doc in roslynProject.Documents)
        {
            if (doc.FilePath is not null)
            {
                model.SourceFiles.Add(doc.FilePath);
            }
        }

        foreach (var reference in roslynProject.ProjectReferences)
        {
            var referenced = roslynProject.Solution.GetProject(reference.ProjectId);
            if (referenced is not null)
            {
                model.ReferencedProjectNames.Add(referenced.Name);
            }
        }

        if (model.FilePath.Length > 0 && File.Exists(model.FilePath))
        {
            EnrichFromCsproj(model);
        }

        return model;
    }

    private static void EnrichFromCsproj(ProjectModel model)
    {
        XDocument doc;
        try
        {
            doc = XDocument.Load(model.FilePath);
        }
        catch
        {
            return;
        }

        var ns = doc.Root?.Name.Namespace ?? XNamespace.None;

        model.TargetFramework = doc.Descendants(ns + "TargetFramework").FirstOrDefault()?.Value
            ?? doc.Descendants(ns + "TargetFrameworks").FirstOrDefault()?.Value
            ?? "Unknown";

        var outputType = doc.Descendants(ns + "OutputType").FirstOrDefault()?.Value;
        if (!string.IsNullOrWhiteSpace(outputType))
        {
            model.OutputType = outputType;
        }

        foreach (var pkg in doc.Descendants(ns + "PackageReference"))
        {
            var name = pkg.Attribute("Include")?.Value;
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var version = pkg.Attribute("Version")?.Value
                ?? pkg.Element(ns + "Version")?.Value
                ?? "unspecified";

            model.PackageReferences.Add(new PackageReference { Name = name, Version = version });
        }

        model.InferredLayer = InferLayer(model);
        model.InferredPurpose = InferPurpose(model);
    }

    private static string InferLayer(ProjectModel model)
    {
        var name = model.Name.ToLowerInvariant();

        if (name.Contains("api") || name.Contains("web") || name.Contains("presentation") || name.Contains("host"))
            return "Presentation";
        if (name.Contains("application") || name.Contains("service") || name.Contains("business") || name.Contains("core"))
            return "Application";
        if (name.Contains("domain") || name.Contains("model"))
            return "Domain";
        if (name.Contains("infrastructure") || name.Contains("data") || name.Contains("persistence") || name.Contains("repository"))
            return "Infrastructure";
        if (name.Contains("test"))
            return "Test";
        if (name.Contains("shared") || name.Contains("common") || name.Contains("contracts"))
            return "Shared";

        return "Unclassified";
    }

    private static string InferPurpose(ProjectModel model) => model.InferredLayer switch
    {
        "Presentation" => "Exposes the application's HTTP surface (controllers, endpoints, middleware).",
        "Application" => "Implements application/business logic and orchestrates domain and infrastructure.",
        "Domain" => "Defines core domain entities, value objects and business rules.",
        "Infrastructure" => "Implements data access, external integrations and other infrastructure concerns.",
        "Shared" => "Provides cross-cutting types shared by other projects (DTOs, contracts, utilities).",
        "Test" => "Contains automated tests for the solution.",
        _ => "Purpose not conclusively inferred from naming conventions - review manually."
    };
}
