using Xunit;

namespace ElectronicsStore.Api.Tests;

[Collection(CatalogSeederUnitCollection.Name)]
public sealed class CatalogTestDatabaseGuardTests
{
    private const string ExpectedServer = "LAPTOP-QNNPUND0";

    [Fact]
    public void AcceptsAllowListedDatabaseAndServerWithValidatedTls()
    {
        var guard = CatalogTestDatabaseGuard.FromConnectionString(Connection(), ExpectedServer);

        Assert.Equal(CatalogTestDatabaseGuard.RequiredDatabaseName, guard.ConnectionString.InitialCatalog);
        Assert.Equal(ExpectedServer, guard.AllowedServer);
        Assert.True(guard.ConnectionString.Encrypt);
        Assert.False(guard.ConnectionString.TrustServerCertificate);
        CatalogTestDatabaseGuard.ValidateConnectedTarget(
            "ElectronicsStore_CatalogTests", "LAPTOP-QNNPUND0", ExpectedServer);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData(".")]
    [InlineData("LAPTOP-QNNPUND0")]
    [InlineData("laptop-qnnpund0.")]
    public void AllowsOnlyCanonicalServerOrExplicitLocalDataSourceAliases(string dataSource)
    {
        var guard = CatalogTestDatabaseGuard.FromConnectionString(Connection(dataSource), ExpectedServer);

        Assert.Equal(CatalogTestDatabaseGuard.RequiredDatabaseName, guard.ConnectionString.InitialCatalog);
    }

    [Fact]
    public void MissingAllowedServerEnvironmentVariableFailsClosed()
    {
        WithEnvironment(Connection(), null, () =>
            Assert.Throws<InvalidOperationException>(CatalogTestDatabaseGuard.ReadFromEnvironment));
    }

    [Fact]
    public void EmptyAllowedServerEnvironmentVariableFailsClosed()
    {
        WithEnvironment(Connection(), "  ", () =>
            Assert.Throws<InvalidOperationException>(CatalogTestDatabaseGuard.ReadFromEnvironment));
    }

    [Fact]
    public void RejectsDataSourceOutsideServerAllowlistBeforeConnecting()
    {
        Assert.Throws<InvalidOperationException>(() =>
            CatalogTestDatabaseGuard.FromConnectionString(Connection("OTHER-SQL-SERVER"), ExpectedServer));
    }

    [Fact]
    public void CorrectDataSourceButWrongConnectedServerIdentityIsRejected()
    {
        var guard = CatalogTestDatabaseGuard.FromConnectionString(Connection("localhost"), ExpectedServer);

        Assert.Throws<InvalidOperationException>(() =>
            CatalogTestDatabaseGuard.ValidateConnectedTarget(
                CatalogTestDatabaseGuard.RequiredDatabaseName, "OTHER-SQL-SERVER", guard.AllowedServer));
    }

    [Fact]
    public void CorrectDatabaseNameOnWrongSqlServerInstanceIsRejected()
    {
        Assert.Throws<InvalidOperationException>(() =>
            CatalogTestDatabaseGuard.ValidateConnectedTarget(
                CatalogTestDatabaseGuard.RequiredDatabaseName, "OTHER-SQL-SERVER", ExpectedServer));
    }

    [Fact]
    public void CorrectServerWithWrongDatabaseNameIsRejected()
    {
        Assert.Throws<InvalidOperationException>(() =>
            CatalogTestDatabaseGuard.ValidateConnectedTarget("ElectronicsStore_CouponTests", ExpectedServer, ExpectedServer));
    }

    [Fact]
    public void RejectsWildcardAndLoopbackServerAllowlistValues()
    {
        Assert.Throws<InvalidOperationException>(() =>
            CatalogTestDatabaseGuard.FromConnectionString(Connection(), "*"));
        Assert.Throws<InvalidOperationException>(() =>
            CatalogTestDatabaseGuard.FromConnectionString(Connection(), "localhost"));
        Assert.Throws<InvalidOperationException>(() =>
            CatalogTestDatabaseGuard.FromConnectionString(Connection(), "."));
    }

    [Theory]
    [InlineData("Server=localhost;Database=ElectronicsStore_CatalogTests;Integrated Security=True;Encrypt=False;TrustServerCertificate=False;")]
    [InlineData("Server=localhost;Database=ElectronicsStore_CatalogTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;")]
    [InlineData("Server=localhost;Database=ElectronicsStore_CatalogTests;User ID=test-user;Encrypt=True;TrustServerCertificate=False;")]
    [InlineData("Server=localhost;Database=ElectronicsStore_CatalogTests;AttachDbFilename=catalog.mdf;Integrated Security=True;Encrypt=True;TrustServerCertificate=False;")]
    [InlineData("Server=localhost;Database=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=False;")]
    [InlineData("Server=localhost;Database=ElectronicsStore_CouponTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=False;")]
    public void RejectsUnsafeOrNonAllowListedConnectionStrings(string connectionString)
    {
        Assert.Throws<InvalidOperationException>(() =>
            CatalogTestDatabaseGuard.FromConnectionString(connectionString, ExpectedServer));
    }

    private static string Connection(string dataSource = "localhost") =>
        $"Server={dataSource};Database=ElectronicsStore_CatalogTests;Integrated Security=True;Encrypt=True;TrustServerCertificate=False;";

    private static void WithEnvironment(string? connectionString, string? allowedServer, Action action)
    {
        var previousConnectionString = Environment.GetEnvironmentVariable("CATALOG_TEST_CONNECTION_STRING");
        var previousAllowedServer = Environment.GetEnvironmentVariable("CATALOG_TEST_ALLOWED_SERVER");
        try
        {
            Environment.SetEnvironmentVariable("CATALOG_TEST_CONNECTION_STRING", connectionString);
            Environment.SetEnvironmentVariable("CATALOG_TEST_ALLOWED_SERVER", allowedServer);
            action();
        }
        finally
        {
            Environment.SetEnvironmentVariable("CATALOG_TEST_CONNECTION_STRING", previousConnectionString);
            Environment.SetEnvironmentVariable("CATALOG_TEST_ALLOWED_SERVER", previousAllowedServer);
        }
    }
}
