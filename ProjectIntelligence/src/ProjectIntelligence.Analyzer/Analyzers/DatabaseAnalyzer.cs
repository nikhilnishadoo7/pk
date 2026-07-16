using ProjectIntelligence.Core.Models;

namespace ProjectIntelligence.Analyzer.Analyzers;

/// <summary>Section 13: how the application talks to the database.</summary>
public static class DatabaseAnalyzer
{
    public static DatabaseModel Build(SolutionModel solution)
    {
        var model = new DatabaseModel();
        var classes = solution.AllClasses.ToList();

        var dbContexts = classes.Where(c => c.BaseClass is "DbContext" or "IdentityDbContext").ToList();
        model.DbContexts.AddRange(dbContexts.Select(c => c.Name));

        foreach (var ctx in dbContexts)
        {
            foreach (var prop in ctx.Properties.Where(p => p.Type.StartsWith("DbSet<", StringComparison.Ordinal)))
            {
                model.DbSets.Add(new DbSetInfo
                {
                    PropertyName = prop.Name,
                    EntityType = prop.Type["DbSet<".Length..^1],
                    DbContextName = ctx.Name
                });
            }
        }

        model.DapperRepositories.AddRange(classes
            .Where(c => c.Methods.Any(m => m.CalledMethods.Any(call =>
                call is "QueryAsync" or "QueryFirstOrDefaultAsync" or "ExecuteAsync" or "QuerySingleAsync")))
            .Select(c => c.Name)
            .Distinct());

        foreach (var method in classes.SelectMany(c => c.Methods))
        {
            if (method.CalledMethods.Any(m => m is "FromSqlRaw" or "FromSqlInterpolated" or "ExecuteSqlRaw" or "ExecuteSqlInterpolated"))
            {
                model.RawSqlQueries.Add($"{method.ContainingType}.{method.Name}");
            }

            if (method.CalledMethods.Any(m => m.Contains("StoredProc", StringComparison.OrdinalIgnoreCase)) ||
                method.CalledMethods.Any(m => m is "ExecuteSqlRaw" && method.Name.Contains("Proc", StringComparison.OrdinalIgnoreCase)))
            {
                model.StoredProcedureCalls.Add($"{method.ContainingType}.{method.Name}");
            }

            if (method.HasTransaction)
            {
                model.UsesTransactions = true;
            }
        }

        return model;
    }
}
