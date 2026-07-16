using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Classifies classes/records as entities (section 8): EF Core entities (referenced by a DbSet
/// or carrying a [Table] attribute), Dapper models, DTOs, value objects and enums.
/// </summary>
public static class EntityAnalyzer
{
    public static List<EntityModel> Build(ProjectModel project, IReadOnlySet<string> efCoreEntityTypeNames)
    {
        var entities = new List<EntityModel>();

        foreach (var c in project.Classes)
        {
            EntityKind? kind = c.Category switch
            {
                ClassCategory.Entity => EntityKind.EfCoreEntity,
                ClassCategory.Dto => EntityKind.Dto,
                _ when efCoreEntityTypeNames.Contains(c.Name) => EntityKind.EfCoreEntity,
                _ when c.Name.EndsWith("Model", StringComparison.Ordinal) && c.FilePath.Contains("Dapper", StringComparison.OrdinalIgnoreCase) => EntityKind.DapperModel,
                _ => null
            };

            if (kind is null)
            {
                continue;
            }

            var entity = new EntityModel
            {
                Name = c.Name,
                Namespace = c.Namespace,
                Kind = kind.Value,
                MappedTable = c.Attributes.FirstOrDefault(a => a.Contains("Table")) is not null
                    ? c.Name
                    : null
            };

            entity.Properties.AddRange(c.Properties.Select(p => $"{p.Type} {p.Name}"));
            entity.Keys.AddRange(c.Properties.Where(p => p.Attributes.Any(a => a.Contains("Key")) || p.Name is "Id" or "ID")
                .Select(p => p.Name));

            foreach (var p in c.Properties)
            {
                if (IsNavigationCollection(p.Type, out var targetType))
                {
                    entity.Relationships.Add(new EntityRelationship
                    {
                        TargetEntity = targetType,
                        NavigationPropertyName = p.Name,
                        Cardinality = "one-to-many"
                    });
                }
                else if (project.Classes.Any(other => other.Name == p.Type) && p.Type != c.Name)
                {
                    entity.Relationships.Add(new EntityRelationship
                    {
                        TargetEntity = p.Type,
                        NavigationPropertyName = p.Name,
                        Cardinality = "one-to-one / many-to-one"
                    });
                }
            }

            entities.Add(entity);
        }

        foreach (var r in project.Records)
        {
            entities.Add(new EntityModel
            {
                Name = r.Name,
                Namespace = r.Namespace,
                Kind = EntityKind.ValueObject,
                Properties = { }
            });
        }

        return entities;
    }

    private static bool IsNavigationCollection(string type, out string targetType)
    {
        foreach (var wrapper in new[] { "ICollection<", "List<", "IEnumerable<", "IList<", "HashSet<" })
        {
            if (type.StartsWith(wrapper, StringComparison.Ordinal) && type.EndsWith(">"))
            {
                targetType = type[wrapper.Length..^1];
                return true;
            }
        }
        targetType = string.Empty;
        return false;
    }

    /// <summary>Scans DbContext classes across the solution for DbSet&lt;T&gt; property types.</summary>
    public static HashSet<string> CollectDbSetEntityTypeNames(IEnumerable<ProjectModel> projects)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var c in projects.SelectMany(p => p.Classes).Where(c => c.BaseClass is "DbContext" or "IdentityDbContext"))
        {
            foreach (var prop in c.Properties.Where(p => p.Type.StartsWith("DbSet<", StringComparison.Ordinal)))
            {
                names.Add(prop.Type["DbSet<".Length..^1]);
            }
        }

        return names;
    }
}
