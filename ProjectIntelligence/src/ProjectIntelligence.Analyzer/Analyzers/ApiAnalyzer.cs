using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>
/// Builds the API surface documentation (section 9) from classes categorized as Controller.
/// Reads HTTP-verb and route attributes ([HttpGet], [Route], etc.) plus [Authorize]/validation
/// attributes already captured on the MethodModel/ClassModel during type extraction.
/// </summary>
public static class ApiAnalyzer
{
    private static readonly Dictionary<string, string> VerbAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HttpGet"] = "GET",
        ["HttpPost"] = "POST",
        ["HttpPut"] = "PUT",
        ["HttpDelete"] = "DELETE",
        ["HttpPatch"] = "PATCH",
        ["HttpHead"] = "HEAD",
        ["HttpOptions"] = "OPTIONS"
    };

    public static List<ApiEndpointModel> Build(IEnumerable<ClassModel> classes)
    {
        var endpoints = new List<ApiEndpointModel>();

        foreach (var controller in classes.Where(c => c.Category == ClassCategory.Controller))
        {
            var controllerRoute = FindRouteAttribute(controller.Attributes) ?? $"[controller]";
            var controllerRequiresAuth = controller.Attributes.Any(a => a.Contains("Authorize"));

            foreach (var action in controller.Methods)
            {
                var verb = action.Attributes.FirstOrDefault(a => VerbAttributes.ContainsKey(Strip(a)));
                if (verb is null && !action.Attributes.Any(a => Strip(a) == "Route"))
                {
                    continue; // not an HTTP action
                }

                var httpMethod = verb is not null ? VerbAttributes[Strip(verb)] : "GET";
                var actionRoute = FindRouteAttribute(action.Attributes);

                var endpoint = new ApiEndpointModel
                {
                    HttpMethod = httpMethod,
                    Route = CombineRoutes(controllerRoute, actionRoute, controller.Name, action.Name),
                    Controller = controller.Name,
                    Action = action.Name,
                    RequiresAuthentication = controllerRequiresAuth || action.Attributes.Any(a => Strip(a) == "Authorize"),
                    RequestModel = action.Parameters.FirstOrDefault(p =>
                        !IsPrimitiveOrRouteType(p.Type))?.Type,
                    ResponseModel = ExtractResponseType(action.ReturnType),
                    Summary = $"{httpMethod} action on {controller.Name}."
                };

                endpoint.AuthorizationPolicies.AddRange(
                    action.Attributes.Concat(controller.Attributes)
                        .Where(a => a.Contains("Authorize"))
                        .Select(a => a));

                endpoint.ValidationAttributes.AddRange(
                    action.Parameters.SelectMany(p => p.Attributes).Where(a => a.Contains("Validate") || a.Contains("Required")));

                endpoints.Add(endpoint);
            }
        }

        return endpoints;
    }

    private static string Strip(string attr) => attr.Replace("Attribute", string.Empty).Trim();

    private static string? FindRouteAttribute(IEnumerable<string> attributes) =>
        attributes.FirstOrDefault(a => Strip(a) is "Route" or "HttpGet" or "HttpPost" or "HttpPut" or "HttpDelete" or "HttpPatch");

    private static string CombineRoutes(string controllerRoute, string? actionRoute, string controllerName, string actionName)
    {
        var baseName = controllerName.EndsWith("Controller") ? controllerName[..^"Controller".Length] : controllerName;
        var basePart = controllerRoute.Replace("[controller]", baseName, StringComparison.OrdinalIgnoreCase);
        return actionRoute is null ? $"/{basePart.Trim('/')}" : $"/{basePart.Trim('/')}/{actionRoute.Trim('/')}";
    }

    private static bool IsPrimitiveOrRouteType(string type) =>
        type is "int" or "long" or "string" or "Guid" or "bool" or "CancellationToken" or "double" or "decimal";

    private static string? ExtractResponseType(string returnType)
    {
        var cleaned = returnType
            .Replace("Task<", "").Replace("ActionResult<", "").Replace(">", "")
            .Replace("IActionResult", "object").Trim();
        return string.IsNullOrWhiteSpace(cleaned) || cleaned == "object" ? null : cleaned;
    }
}
