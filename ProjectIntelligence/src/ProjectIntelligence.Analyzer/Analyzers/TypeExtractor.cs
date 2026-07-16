using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Walks every syntax tree in a project's compilation and, using the semantic model for
/// accurate symbol resolution, extracts classes, interfaces, records and enums plus their
/// members (constructors, properties, fields, methods and parameters).
/// This is the semantic backbone that sections 6-10 and 17 of the report build on.
/// </summary>
public static class TypeExtractor
{
    public static async Task ExtractAsync(Project roslynProject, ProjectModel model, CancellationToken ct)
    {
        var compilation = await roslynProject.GetCompilationAsync(ct);
        if (compilation is null)
        {
            return;
        }

        foreach (var tree in compilation.SyntaxTrees)
        {
            ct.ThrowIfCancellationRequested();

            var semanticModel = compilation.GetSemanticModel(tree);
            var root = await tree.GetRootAsync(ct);

            foreach (var node in root.DescendantNodes())
            {
                switch (node)
                {
                    case ClassDeclarationSyntax classDecl:
                        model.Classes.Add(BuildClass(classDecl, semanticModel, tree.FilePath));
                        break;
                    case InterfaceDeclarationSyntax ifaceDecl:
                        model.Interfaces.Add(BuildInterface(ifaceDecl, semanticModel, tree.FilePath));
                        break;
                    case RecordDeclarationSyntax recordDecl:
                        model.Records.Add(BuildRecord(recordDecl, semanticModel, tree.FilePath));
                        break;
                    case EnumDeclarationSyntax enumDecl:
                        model.Enums.Add(BuildEnum(enumDecl, semanticModel, tree.FilePath));
                        break;
                }
            }
        }

        BuildNamespaceIndex(model);
    }

    private static ClassModel BuildClass(ClassDeclarationSyntax decl, SemanticModel sm, string? filePath)
    {
        var symbol = sm.GetDeclaredSymbol(decl);

        var model = new ClassModel
        {
            Name = decl.Identifier.Text,
            Namespace = symbol?.ContainingNamespace?.ToDisplayString() ?? InferNamespace(decl),
            FilePath = filePath ?? string.Empty,
            Accessibility = symbol?.DeclaredAccessibility.ToString() ?? "Unknown",
            IsAbstract = symbol?.IsAbstract ?? decl.Modifiers.Any(SyntaxKind.AbstractKeyword),
            IsSealed = symbol?.IsSealed ?? decl.Modifiers.Any(SyntaxKind.SealedKeyword),
            IsStatic = symbol?.IsStatic ?? decl.Modifiers.Any(SyntaxKind.StaticKeyword),
            LineCount = decl.GetText().Lines.Count
        };

        if (symbol is not null)
        {
            if (symbol.BaseType is { SpecialType: SpecialType.None } baseType)
            {
                model.BaseClass = baseType.Name;
            }

            foreach (var iface in symbol.Interfaces)
            {
                model.ImplementedInterfaces.Add(iface.Name);
            }
        }

        foreach (var attrList in decl.AttributeLists)
        {
            foreach (var attr in attrList.Attributes)
            {
                model.Attributes.Add(attr.Name.ToString());
            }
        }

        foreach (var member in decl.Members)
        {
            switch (member)
            {
                case ConstructorDeclarationSyntax ctor:
                    var ctorModel = BuildMethod(ctor.Identifier.Text, ctor.ParameterList, ctor.AttributeLists,
                        ctor.Modifiers, "void", ctor.Body ?? (SyntaxNode?)ctor.ExpressionBody, model.Name, sm);
                    model.Constructors.Add(ctorModel);
                    model.Dependencies.AddRange(ctorModel.Parameters.Select(p => p.Type).Distinct());
                    break;

                case MethodDeclarationSyntax methodDecl:
                    model.Methods.Add(BuildMethod(
                        methodDecl.Identifier.Text, methodDecl.ParameterList, methodDecl.AttributeLists,
                        methodDecl.Modifiers, methodDecl.ReturnType.ToString(),
                        methodDecl.Body ?? (SyntaxNode?)methodDecl.ExpressionBody, model.Name, sm,
                        methodDecl.TypeParameterList?.Parameters.Select(p => p.Identifier.Text)));
                    break;

                case PropertyDeclarationSyntax propDecl:
                    model.Properties.Add(BuildProperty(propDecl));
                    break;

                case FieldDeclarationSyntax fieldDecl:
                    foreach (var variable in fieldDecl.Declaration.Variables)
                    {
                        model.Fields.Add(new FieldModel
                        {
                            Name = variable.Identifier.Text,
                            Type = fieldDecl.Declaration.Type.ToString(),
                            Accessibility = AccessibilityFromModifiers(fieldDecl.Modifiers),
                            IsReadonly = fieldDecl.Modifiers.Any(SyntaxKind.ReadOnlyKeyword),
                            IsStatic = fieldDecl.Modifiers.Any(SyntaxKind.StaticKeyword)
                        });
                    }
                    break;
            }
        }

        return model;
    }

    private static InterfaceModel BuildInterface(InterfaceDeclarationSyntax decl, SemanticModel sm, string? filePath)
    {
        var symbol = sm.GetDeclaredSymbol(decl);

        var model = new InterfaceModel
        {
            Name = decl.Identifier.Text,
            Namespace = symbol?.ContainingNamespace?.ToDisplayString() ?? InferNamespace(decl),
            FilePath = filePath ?? string.Empty
        };

        foreach (var member in decl.Members.OfType<MethodDeclarationSyntax>())
        {
            model.Methods.Add(BuildMethod(
                member.Identifier.Text, member.ParameterList, member.AttributeLists,
                member.Modifiers, member.ReturnType.ToString(), null, model.Name, sm));
        }

        return model;
    }

    private static RecordModel BuildRecord(RecordDeclarationSyntax decl, SemanticModel sm, string? filePath)
    {
        var symbol = sm.GetDeclaredSymbol(decl);

        var model = new RecordModel
        {
            Name = decl.Identifier.Text,
            Namespace = symbol?.ContainingNamespace?.ToDisplayString() ?? InferNamespace(decl),
            FilePath = filePath ?? string.Empty,
            IsPositional = decl.ParameterList is not null
        };

        if (decl.ParameterList is not null)
        {
            foreach (var p in decl.ParameterList.Parameters)
            {
                model.Properties.Add(new PropertyModel
                {
                    Name = p.Identifier.Text,
                    Type = p.Type?.ToString() ?? "var",
                    Accessibility = "public",
                    HasGetter = true,
                    HasSetter = false
                });
            }
        }

        foreach (var member in decl.Members)
        {
            if (member is PropertyDeclarationSyntax propDecl)
            {
                model.Properties.Add(BuildProperty(propDecl));
            }
            else if (member is MethodDeclarationSyntax methodDecl)
            {
                model.Methods.Add(BuildMethod(
                    methodDecl.Identifier.Text, methodDecl.ParameterList, methodDecl.AttributeLists,
                    methodDecl.Modifiers, methodDecl.ReturnType.ToString(),
                    methodDecl.Body ?? (SyntaxNode?)methodDecl.ExpressionBody, model.Name, sm));
            }
        }

        return model;
    }

    private static EnumModel BuildEnum(EnumDeclarationSyntax decl, SemanticModel sm, string? filePath)
    {
        var symbol = sm.GetDeclaredSymbol(decl);

        var model = new EnumModel
        {
            Name = decl.Identifier.Text,
            Namespace = symbol?.ContainingNamespace?.ToDisplayString() ?? InferNamespace(decl),
            FilePath = filePath ?? string.Empty
        };

        model.Members.AddRange(decl.Members.Select(m => m.Identifier.Text));
        return model;
    }

    private static PropertyModel BuildProperty(PropertyDeclarationSyntax propDecl)
    {
        var accessors = propDecl.AccessorList?.Accessors ?? default;

        return new PropertyModel
        {
            Name = propDecl.Identifier.Text,
            Type = propDecl.Type.ToString(),
            Accessibility = AccessibilityFromModifiers(propDecl.Modifiers),
            HasGetter = accessors.Any(a => a.IsKind(SyntaxKind.GetAccessorDeclaration)),
            HasSetter = accessors.Any(a => a.IsKind(SyntaxKind.SetAccessorDeclaration) || a.IsKind(SyntaxKind.InitAccessorDeclaration)),
            IsRequired = propDecl.Modifiers.Any(SyntaxKind.RequiredKeyword)
        };
    }

    private static MethodModel BuildMethod(
        string name,
        ParameterListSyntax parameterList,
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxTokenList modifiers,
        string returnType,
        SyntaxNode? body,
        string containingType,
        SemanticModel sm,
        IEnumerable<string>? genericParams = null)
    {
        var model = new MethodModel
        {
            Name = name,
            ContainingType = containingType,
            ReturnType = returnType,
            Accessibility = AccessibilityFromModifiers(modifiers),
            IsAsync = modifiers.Any(SyntaxKind.AsyncKeyword),
            IsStatic = modifiers.Any(SyntaxKind.StaticKeyword),
            IsOverride = modifiers.Any(SyntaxKind.OverrideKeyword),
            LineCount = body?.GetText().Lines.Count ?? 0
        };

        if (genericParams is not null)
        {
            model.GenericTypeParameters.AddRange(genericParams);
        }

        foreach (var p in parameterList.Parameters)
        {
            model.Parameters.Add(new ParameterModel
            {
                Name = p.Identifier.Text,
                Type = p.Type?.ToString() ?? "var",
                HasDefaultValue = p.Default is not null
            });
        }

        foreach (var attrList in attributeLists)
        {
            foreach (var attr in attrList.Attributes)
            {
                model.Attributes.Add(attr.Name.ToString());
            }
        }

        if (body is not null)
        {
            // Outgoing calls: every InvocationExpression's target member name (unresolved to a
            // full symbol here for performance across large solutions - resolved/linked into a
            // full call graph in CallGraphBuilder using these names plus containing-type context).
            foreach (var invocation in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var calledName = invocation.Expression switch
                {
                    MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
                    IdentifierNameSyntax id => id.Identifier.Text,
                    _ => null
                };

                if (calledName is not null)
                {
                    model.CalledMethods.Add(calledName);
                }
            }

            foreach (var throwStmt in body.DescendantNodes().OfType<ThrowStatementSyntax>())
            {
                if (throwStmt.Expression is ObjectCreationExpressionSyntax creation)
                {
                    model.ExceptionsThrown.Add(creation.Type.ToString());
                }
            }

            ApplyBusinessLogicSignals(model, body);
        }

        return model;
    }

    /// <summary>
    /// Cheap, syntax-level heuristics that flag a method as containing validation, branching,
    /// loops, transactions, caching, repository/external calls, logging or error handling.
    /// Used by BusinessLogicAnalyzer to decide which methods are "important" enough to explain
    /// step-by-step and diagram, without re-walking every method body a second time.
    /// </summary>
    private static void ApplyBusinessLogicSignals(MethodModel model, SyntaxNode body)
    {
        model.HasConditionalLogic = body.DescendantNodes().Any(n => n is IfStatementSyntax or SwitchStatementSyntax or ConditionalExpressionSyntax);
        model.HasLoop = body.DescendantNodes().Any(n => n is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax);
        model.HasErrorHandling = body.DescendantNodes().Any(n => n is TryStatementSyntax);

        var text = body.ToString();

        model.HasValidation = text.Contains("ModelState") || text.Contains("Validate") ||
            text.Contains("ArgumentException") || text.Contains("ArgumentNullException") ||
            text.Contains("FluentValidation") || text.Contains("IValidator");

        model.HasTransaction = text.Contains("BeginTransaction") || text.Contains("UseTransaction") ||
            text.Contains("TransactionScope");

        model.UsesCache = text.Contains("IMemoryCache") || text.Contains("IDistributedCache") ||
            text.Contains("Cache.Get") || text.Contains("Cache.Set");

        model.CallsRepository = model.CalledMethods.Any(m =>
                m.Contains("Repository", StringComparison.OrdinalIgnoreCase)) ||
            text.Contains("Repository") || text.Contains("DbSet") || text.Contains("_context.") || text.Contains("_dbContext.");

        model.CallsExternalApi = text.Contains("HttpClient") || text.Contains("SendAsync") ||
            text.Contains("GetAsync(") || text.Contains("PostAsync(") || text.Contains("RestClient");

        model.HasLogging = text.Contains("_logger.") || text.Contains("Log.") || text.Contains("ILogger");
    }

    private static string AccessibilityFromModifiers(SyntaxTokenList modifiers)
    {
        if (modifiers.Any(SyntaxKind.PublicKeyword)) return "public";
        if (modifiers.Any(SyntaxKind.PrivateKeyword)) return "private";
        if (modifiers.Any(SyntaxKind.ProtectedKeyword)) return "protected";
        if (modifiers.Any(SyntaxKind.InternalKeyword)) return "internal";
        return "private"; // C# default for class members
    }

    private static string InferNamespace(SyntaxNode node)
    {
        var nsDecl = node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault();
        return nsDecl?.Name.ToString() ?? "(global)";
    }

    private static void BuildNamespaceIndex(ProjectModel model)
    {
        var byNamespace = new Dictionary<string, NamespaceModel>();

        NamespaceModel Get(string ns)
        {
            if (!byNamespace.TryGetValue(ns, out var nsModel))
            {
                nsModel = new NamespaceModel { Name = ns };
                byNamespace[ns] = nsModel;
                model.Namespaces.Add(nsModel);
            }
            return nsModel;
        }

        foreach (var c in model.Classes) Get(c.Namespace).ClassNames.Add(c.Name);
        foreach (var i in model.Interfaces) Get(i.Namespace).InterfaceNames.Add(i.Name);
    }
}
