namespace ProjectIntelligence.Core.Models;

public enum ClassCategory
{
    Controller,
    Service,
    Repository,
    Entity,
    Dto,
    Model,
    Middleware,
    BackgroundService,
    Helper,
    Utility,
    Configuration,
    Extension,
    Other
}

public sealed class ClassModel
{
    public string Name { get; set; } = string.Empty;
    public string Namespace { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string Accessibility { get; set; } = string.Empty;
    public string? BaseClass { get; set; }
    public List<string> ImplementedInterfaces { get; } = new();
    public List<string> Attributes { get; } = new();
    public bool IsAbstract { get; set; }
    public bool IsSealed { get; set; }
    public bool IsStatic { get; set; }

    public List<MethodModel> Constructors { get; } = new();
    public List<PropertyModel> Properties { get; } = new();
    public List<FieldModel> Fields { get; } = new();
    public List<MethodModel> Methods { get; } = new();

    /// <summary>Types this class depends on via constructor/property injection or field usage.</summary>
    public List<string> Dependencies { get; } = new();

    public ClassCategory Category { get; set; } = ClassCategory.Other;
    public string InferredResponsibility { get; set; } = string.Empty;

    public int LineCount { get; set; }
}

public sealed class InterfaceModel
{
    public string Name { get; set; } = string.Empty;
    public string Namespace { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string InferredPurpose { get; set; } = string.Empty;
    public List<MethodModel> Methods { get; } = new();
    public List<string> ImplementedBy { get; } = new();
    public List<string> UsedBy { get; } = new();
}

public sealed class RecordModel
{
    public string Name { get; set; } = string.Empty;
    public string Namespace { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public bool IsPositional { get; set; }
    public List<PropertyModel> Properties { get; } = new();
    public List<MethodModel> Methods { get; } = new();
}

public sealed class EnumModel
{
    public string Name { get; set; } = string.Empty;
    public string Namespace { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public List<string> Members { get; } = new();
}

public enum EntityKind
{
    EfCoreEntity,
    DapperModel,
    Record,
    Dto,
    ValueObject,
    Enum
}

public sealed class EntityModel
{
    public string Name { get; set; } = string.Empty;
    public string Namespace { get; set; } = string.Empty;
    public EntityKind Kind { get; set; }
    public List<string> Properties { get; } = new();
    public List<string> Keys { get; } = new();
    public List<EntityRelationship> Relationships { get; } = new();
    public string? MappedTable { get; set; }
}

public sealed class EntityRelationship
{
    public string TargetEntity { get; set; } = string.Empty;
    public string NavigationPropertyName { get; set; } = string.Empty;
    public string Cardinality { get; set; } = string.Empty; // one-to-one, one-to-many, many-to-many
}
