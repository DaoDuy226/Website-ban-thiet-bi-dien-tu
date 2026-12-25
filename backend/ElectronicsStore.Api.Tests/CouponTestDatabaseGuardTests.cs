using Microsoft.Data.SqlClient;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CouponTestDatabaseGuardCollection
{
    public const string Name = "CouponTestDatabaseGuard environment tests";
}

[Collection(CouponTestDatabaseGuardCollection.Name)]
public sealed class CouponTestDatabaseGuardTests
{
    private static readonly IReadOnlySet<string> AllowedServers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "test-sql-instance"
    };

    [Fact]
    public void MissingConnectionStringFailsClearlyBeforeOpeningDatabase()
    {
        WithEnvironment(connectionString: null, allowedServer: "test-sql-instance", () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);

            Assert.Contains("COUPON_TEST_CONNECTION_STRING", exception.Message, StringComparison.Ordinal);
            Assert.Contains("No appsettings.json", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void DevelopmentDatabaseNameIsRejectedBeforeOpeningConnection()
    {
        WithValidConnection("ElectronicsStore", () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);

            Assert.Contains("test database allowlist", exception.Message, StringComparison.Ordinal);
            Assert.Contains("No connection was opened", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void UnencryptedOrUnvalidatedTlsIsRejectedBeforeOpeningConnection()
    {
        WithValidEnvironment(new SqlConnectionStringBuilder
        {
            DataSource = "test-sql-instance",
            InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
            IntegratedSecurity = true,
            Encrypt = false
        }.ConnectionString, "test-sql-instance", () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);

            Assert.Contains("Encrypt=true", exception.Message, StringComparison.Ordinal);
            Assert.Contains("No connection was opened", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void TrustingServerCertificateIsRejectedBeforeOpeningConnection()
    {
        WithValidEnvironment(new SqlConnectionStringBuilder
        {
            DataSource = "test-sql-instance",
            InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = true
        }.ConnectionString, "test-sql-instance", () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);
            Assert.Contains("certificate validation", exception.Message, StringComparison.Ordinal);
            Assert.Contains("No connection was opened", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void SystemDatabaseIsRejectedBeforeOpeningConnection()
    {
        WithValidConnection("master", () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);
            Assert.Contains("system database", exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("No connection was opened", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void CorrectDatabaseAndInstanceAreAccepted()
    {
        CouponTestDatabaseGuard.ValidateDatabaseIdentity(CouponTestDatabaseGuard.RequiredDatabaseName, false);
        CouponTestDatabaseGuard.ValidateServerIdentity("test-sql-instance", AllowedServers);
    }

    [Fact]
    public void CorrectDatabaseButWrongInstanceIsRejected()
    {
        CouponTestDatabaseGuard.ValidateDatabaseIdentity(CouponTestDatabaseGuard.RequiredDatabaseName, false);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            CouponTestDatabaseGuard.ValidateServerIdentity("another-sql-instance", AllowedServers));

        Assert.Contains("instance identity", exception.Message, StringComparison.Ordinal);
        Assert.Contains("No test data was written", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingAllowedServerFailsBeforeOpeningConnection()
    {
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = "test-sql-instance",
            InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = false
        }.ConnectionString;

        WithEnvironment(connection, allowedServer: null, () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);

            Assert.Contains(CouponTestDatabaseGuard.AllowedServerEnvironmentVariable, exception.Message, StringComparison.Ordinal);
            Assert.Contains("No database connection was opened", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void MissingServerIdentityIsRejected()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            CouponTestDatabaseGuard.ValidateServerIdentity(null, AllowedServers));

        Assert.Contains("@@SERVERNAME", exception.Message, StringComparison.Ordinal);
        Assert.Contains("could not be verified", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DatabaseNotInTestAllowlistIsRejected()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            CouponTestDatabaseGuard.ValidateDatabaseIdentity("ElectronicsStore", false));

        Assert.Contains("test database allowlist", exception.Message, StringComparison.Ordinal);
        Assert.Contains("No test data was written", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AllowListedDatabaseConfigurationIsAcceptedWithoutOpeningConnection()
    {
        WithValidConnection(CouponTestDatabaseGuard.RequiredDatabaseName, () =>
        {
            var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
            Assert.Equal(CouponTestDatabaseGuard.RequiredDatabaseName, guard.ConnectionString.InitialCatalog);
        });
    }

    [Fact]
    public void MissingDataSourceIsRejectedBeforeOpeningConnection()
    {
        WithValidEnvironment(new SqlConnectionStringBuilder
        {
            InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = false
        }.ConnectionString, "test-sql-instance", () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);
            Assert.Contains("Data Source", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void AttachDbFilenameIsRejectedBeforeOpeningConnection()
    {
        WithValidEnvironment(new SqlConnectionStringBuilder
        {
            DataSource = "test-sql-instance",
            InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
            AttachDBFilename = "coupon-test.mdf",
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = false
        }.ConnectionString, "test-sql-instance", () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);
            Assert.Contains("AttachDbFilename", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void SqlConnectionFailureMessageDoesNotExposeCredentialsAndKeepsOriginalException()
    {
        const string password = "do-not-expose-this-password";
        var inner = new InvalidOperationException($"Provider detail includes Password={password}");

        var failure = CouponTestDatabaseGuard.CreateSqlConnectionFailure(18456, inner);

        Assert.DoesNotContain(password, failure.Message, StringComparison.Ordinal);
        Assert.Contains("18456", failure.Message, StringComparison.Ordinal);
        Assert.Same(inner, failure.InnerException);
    }

    private static void WithValidConnection(string databaseName, Action assertion)
    {
        var connectionString = new SqlConnectionStringBuilder
        {
            DataSource = "test-sql-instance",
            InitialCatalog = databaseName,
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = false
        }.ConnectionString;
        WithValidEnvironment(connectionString, "test-sql-instance", assertion);
    }

    private static void WithValidEnvironment(string connectionString, string allowedServer, Action assertion) =>
        WithEnvironment(connectionString, allowedServer, assertion);

    private static void WithEnvironment(string? connectionString, string? allowedServer, Action assertion)
    {
        var previousConnection = Environment.GetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING");
        var previousServers = Environment.GetEnvironmentVariable(CouponTestDatabaseGuard.AllowedServerEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING", connectionString);
            Environment.SetEnvironmentVariable(CouponTestDatabaseGuard.AllowedServerEnvironmentVariable, allowedServer);
            assertion();
        }
        finally
        {
            Environment.SetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING", previousConnection);
            Environment.SetEnvironmentVariable(CouponTestDatabaseGuard.AllowedServerEnvironmentVariable, previousServers);
        }
    }
}
