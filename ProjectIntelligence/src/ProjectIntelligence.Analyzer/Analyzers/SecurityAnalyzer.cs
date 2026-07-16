using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>Section 15: authentication/authorization posture of the solution.</summary>
public static class SecurityAnalyzer
{
    public static SecurityModel Build(SolutionModel solution)
    {
        var model = new SecurityModel();

        model.UsesJwtAuthentication = solution.Projects
            .SelectMany(p => p.PackageReferences)
            .Any(r => r.Name.Contains("JwtBearer", StringComparison.OrdinalIgnoreCase) ||
                      r.Name.Contains("IdentityModel.Tokens", StringComparison.OrdinalIgnoreCase));

        var authorizeAttrs = solution.AllClasses.SelectMany(c => c.Attributes)
            .Concat(solution.AllClasses.SelectMany(c => c.Methods).SelectMany(m => m.Attributes))
            .Where(a => a.Contains("Authorize"))
            .ToList();

        foreach (var attr in authorizeAttrs)
        {
            var policyIdx = attr.IndexOf("Policy", StringComparison.OrdinalIgnoreCase);
            if (policyIdx >= 0)
            {
                model.AuthorizationPolicies.Add(attr);
            }
            var roleIdx = attr.IndexOf("Roles", StringComparison.OrdinalIgnoreCase);
            if (roleIdx >= 0)
            {
                model.Roles.Add(attr);
            }
        }

        model.Claims.AddRange(solution.AllClasses.SelectMany(c => c.Methods)
            .SelectMany(m => m.CalledMethods)
            .Where(call => call is "HasClaim" or "FindFirst" or "Claims")
            .Distinct());

        model.HasCorsConfiguration = solution.Configuration.DependencyInjectionRegistrations
            .Any(r => r.Contains("Cors", StringComparison.OrdinalIgnoreCase));

        model.SecurityMiddleware.AddRange(new[] { "UseAuthentication", "UseAuthorization", "UseCors", "UseHsts" }
            .Where(mw => solution.AllClasses.SelectMany(c => c.Methods).SelectMany(m => m.CalledMethods).Contains(mw)));

        model.SecretManagementReferences.AddRange(solution.Projects
            .SelectMany(p => p.PackageReferences)
            .Where(r => r.Name.Contains("KeyVault", StringComparison.OrdinalIgnoreCase) ||
                        r.Name.Contains("SecretManager", StringComparison.OrdinalIgnoreCase) ||
                        r.Name.Contains("UserSecrets", StringComparison.OrdinalIgnoreCase))
            .Select(r => r.Name)
            .Distinct());

        return model;
    }
}
