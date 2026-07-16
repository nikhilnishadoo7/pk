using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Classification;

/// <summary>
/// Assigns a ClassCategory using name conventions, base types, attributes and folder location.
/// Heuristic by design - Roslyn gives us structure, not intent, so this is a best-effort guess
/// that a human reviewer can override.
/// </summary>
public static class ClassCategorizer
{
    public static ClassCategory Categorize(ClassModel c)
    {
        var name = c.Name;
        var baseType = c.BaseClass ?? string.Empty;
        var attrs = c.Attributes;
        var path = c.FilePath.Replace('\\', '/');

        if (name.EndsWith("Controller", StringComparison.Ordinal) ||
            baseType is "ControllerBase" or "Controller" ||
            attrs.Any(a => a.Contains("ApiController")))
        {
            return ClassCategory.Controller;
        }

        if (baseType is "BackgroundService" || c.ImplementedInterfaces.Contains("IHostedService"))
        {
            return ClassCategory.BackgroundService;
        }

        if (c.ImplementedInterfaces.Any(i => i is "IMiddleware") ||
            name.EndsWith("Middleware", StringComparison.Ordinal))
        {
            return ClassCategory.Middleware;
        }

        if (name.EndsWith("Repository", StringComparison.Ordinal) ||
            c.ImplementedInterfaces.Any(i => i.EndsWith("Repository", StringComparison.Ordinal)))
        {
            return ClassCategory.Repository;
        }

        if (name.EndsWith("Service", StringComparison.Ordinal) ||
            c.ImplementedInterfaces.Any(i => i.EndsWith("Service", StringComparison.Ordinal)))
        {
            return ClassCategory.Service;
        }

        if (name.EndsWith("Dto", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("Request", StringComparison.Ordinal) ||
            name.EndsWith("Response", StringComparison.Ordinal) ||
            path.Contains("/Dtos/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/Contracts/", StringComparison.OrdinalIgnoreCase))
        {
            return ClassCategory.Dto;
        }

        if (attrs.Any(a => a.Contains("Table")) ||
            path.Contains("/Entities/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/Domain/", StringComparison.OrdinalIgnoreCase))
        {
            return ClassCategory.Entity;
        }

        if (name.EndsWith("Options", StringComparison.Ordinal) ||
            name.EndsWith("Settings", StringComparison.Ordinal) ||
            name.EndsWith("Configuration", StringComparison.Ordinal))
        {
            return ClassCategory.Configuration;
        }

        if (c.IsStatic && name.EndsWith("Extensions", StringComparison.Ordinal))
        {
            return ClassCategory.Extension;
        }

        if (name.EndsWith("Helper", StringComparison.Ordinal))
        {
            return ClassCategory.Helper;
        }

        if (name.EndsWith("Utility", StringComparison.Ordinal) || name.EndsWith("Utils", StringComparison.Ordinal))
        {
            return ClassCategory.Utility;
        }

        if (path.Contains("/Models/", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("Model", StringComparison.Ordinal) ||
            name.EndsWith("ViewModel", StringComparison.Ordinal))
        {
            return ClassCategory.Model;
        }

        return ClassCategory.Other;
    }
}
