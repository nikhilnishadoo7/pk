namespace ProjectIntelligence.Core.Models;

public sealed class MethodModel
{
    public string Name { get; set; } = string.Empty;
    public string ContainingType { get; set; } = string.Empty;
    public string ReturnType { get; set; } = string.Empty;
    public List<string> GenericTypeParameters { get; } = new();
    public string Accessibility { get; set; } = string.Empty;
    public bool IsAsync { get; set; }
    public bool IsStatic { get; set; }
    public bool IsOverride { get; set; }
    public List<ParameterModel> Parameters { get; } = new();
    public List<string> Attributes { get; } = new();
    public List<string> ExceptionsThrown { get; } = new();
    public List<string> CalledMethods { get; } = new(); // "Type.Method" identifiers, outgoing calls
    public List<string> CalledBy { get; } = new();       // populated by call-graph stage
    public string InferredPurpose { get; set; } = string.Empty;

    // Business-logic signal flags, filled in by BusinessLogicAnalyzer.
    public bool HasValidation { get; set; }
    public bool HasConditionalLogic { get; set; }
    public bool HasLoop { get; set; }
    public bool HasTransaction { get; set; }
    public bool UsesCache { get; set; }
    public bool CallsRepository { get; set; }
    public bool CallsExternalApi { get; set; }
    public bool HasLogging { get; set; }
    public bool HasErrorHandling { get; set; }

    public int LineCount { get; set; }
}

public sealed class ParameterModel
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public bool HasDefaultValue { get; set; }
    public List<string> Attributes { get; } = new();
}

public sealed class PropertyModel
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Accessibility { get; set; } = string.Empty;
    public bool HasGetter { get; set; }
    public bool HasSetter { get; set; }
    public bool IsRequired { get; set; }
    public List<string> Attributes { get; } = new();
}

public sealed class FieldModel
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Accessibility { get; set; } = string.Empty;
    public bool IsReadonly { get; set; }
    public bool IsStatic { get; set; }
}
