using System.Text.RegularExpressions;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Section 14: locates appsettings*.json / launchSettings.json files on disk next to each
/// project, lists Options-pattern classes already classified during type extraction, and scans
/// Program.cs / Startup.cs style files for DI registrations and environment-variable reads.
/// </summary>
public static partial class ConfigurationAnalyzer
{
    [GeneratedRegex(@"services\.(Add[A-Za-z0-9_<>,\.\s]+)\(")]
    private static partial Regex DiRegistrationRegex();

    [GeneratedRegex(@"Environment\.GetEnvironmentVariable\(\s*""([^""]+)""")]
    private static partial Regex EnvVarRegex();

    public static ConfigurationModel Build(SolutionModel solution)
    {
        var model = new ConfigurationModel();

        foreach (var project in solution.Projects)
        {
            var projectDir = Path.GetDirectoryName(project.FilePath);
            if (projectDir is null || !Directory.Exists(projectDir))
            {
                continue;
            }

            foreach (var pattern in new[] { "appsettings*.json", "launchSettings.json" })
            {
                foreach (var file in Directory.EnumerateFiles(projectDir, pattern, SearchOption.AllDirectories))
                {
                    if (!file.Contains("bin" + Path.DirectorySeparatorChar) && !file.Contains("obj" + Path.DirectorySeparatorChar))
                    {
                        model.ConfigurationFiles.Add(file);
                    }
                }
            }

            foreach (var file in project.SourceFiles.Where(f =>
                Path.GetFileName(f) is "Program.cs" or "Startup.cs" ||
                f.Contains("DependencyInjection", StringComparison.OrdinalIgnoreCase)))
            {
                if (!File.Exists(file)) continue;
                var text = File.ReadAllText(file);

                foreach (Match m in DiRegistrationRegex().Matches(text))
                {
                    model.DependencyInjectionRegistrations.Add(m.Groups[1].Value.Trim());
                }

                foreach (Match m in EnvVarRegex().Matches(text))
                {
                    model.EnvironmentVariablesReferenced.Add(m.Groups[1].Value);
                }
            }
        }

        model.OptionsClasses.AddRange(solution.AllClasses
            .Where(c => c.Category == ClassCategory.Configuration)
            .Select(c => c.Name)
            .Distinct());

        model.ConfigurationFiles.Sort(StringComparer.OrdinalIgnoreCase);
        model.DependencyInjectionRegistrations.Sort(StringComparer.OrdinalIgnoreCase);

        return model;
    }
}
