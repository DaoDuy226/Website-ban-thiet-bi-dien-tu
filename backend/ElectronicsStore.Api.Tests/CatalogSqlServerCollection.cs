using Xunit;

namespace ElectronicsStore.Api.Tests;

[CollectionDefinition(CatalogSeederUnitCollection.Name, DisableParallelization = true)]
public sealed class CatalogSeederUnitCollection
{
    public const string Name = "Catalog Seeder unit tests";
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CatalogSqlServerCollection
{
    public const string Name = "Catalog SQL Server integration tests";
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class CatalogSqlServerFactAttribute : FactAttribute
{
    public CatalogSqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CATALOG_TEST_CONNECTION_STRING")))
        {
            Skip = "Requires an isolated ElectronicsStore_CatalogTests database via CATALOG_TEST_CONNECTION_STRING.";
        }
    }
}
