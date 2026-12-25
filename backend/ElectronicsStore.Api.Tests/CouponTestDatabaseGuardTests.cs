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
    [Fact]
    public void MissingConnectionStringFailsClearlyBeforeOpeningDatabase()
    {
        var previous = Environment.GetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING");
        try
        {
            Environment.SetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING", null);

            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);

            Assert.Contains("COUPON_TEST_CONNECTION_STRING", exception.Message, StringComparison.Ordinal);
            Assert.Contains("No appsettings.json", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING", previous);
        }
    }

    [Fact]
    public void DevelopmentDatabaseNameIsRejectedBeforeOpeningConnection()
    {
        var previous = Environment.GetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING");
        try
        {
            Environment.SetEnvironmentVariable(
                "COUPON_TEST_CONNECTION_STRING",
                new SqlConnectionStringBuilder
                {
                    DataSource = "localhost",
                    InitialCatalog = "ElectronicsStore",
                    IntegratedSecurity = true,
                    Encrypt = true,
                    TrustServerCertificate = false
                }.ConnectionString);

            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);

            Assert.Contains(CouponTestDatabaseGuard.RequiredDatabaseName, exception.Message, StringComparison.Ordinal);
            Assert.Contains("No connection was opened", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING", previous);
        }
    }

    [Fact]
    public void UnencryptedOrUnvalidatedTlsIsRejectedBeforeOpeningConnection()
    {
        var previous = Environment.GetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING");
        try
        {
            Environment.SetEnvironmentVariable(
                "COUPON_TEST_CONNECTION_STRING",
                new SqlConnectionStringBuilder
                {
                    DataSource = "localhost",
                    InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
                    IntegratedSecurity = true,
                    Encrypt = false
                }.ConnectionString);

            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);

            Assert.Contains("Encrypt=true", exception.Message, StringComparison.Ordinal);
            Assert.Contains("No connection was opened", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING", previous);
        }
    }

    [Fact]
    public void TrustingServerCertificateIsRejectedBeforeOpeningConnection()
    {
        WithConnectionString(new SqlConnectionStringBuilder
        {
            DataSource = "localhost",
            InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = true
        }.ConnectionString, () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);
            Assert.Contains("certificate validation", exception.Message, StringComparison.Ordinal);
            Assert.Contains("No connection was opened", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void SystemDatabaseIsRejectedBeforeOpeningConnection()
    {
        WithConnectionString(new SqlConnectionStringBuilder
        {
            DataSource = "localhost",
            InitialCatalog = "master",
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = false
        }.ConnectionString, () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);
            Assert.Contains("system database", exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("No connection was opened", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void AllowListedDatabaseIsAcceptedByConfigurationWithoutOpeningConnection()
    {
        WithConnectionString(new SqlConnectionStringBuilder
        {
            DataSource = "localhost",
            InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = false
        }.ConnectionString, () =>
        {
            var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
            Assert.Equal(CouponTestDatabaseGuard.RequiredDatabaseName, guard.ConnectionString.InitialCatalog);
        });
    }

    [Fact]
    public void MissingDataSourceIsRejectedBeforeOpeningConnection()
    {
        WithConnectionString(new SqlConnectionStringBuilder
        {
            InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = false
        }.ConnectionString, () =>
        {
            var exception = Assert.Throws<InvalidOperationException>(CouponTestDatabaseGuard.ReadFromEnvironment);
            Assert.Contains("Data Source", exception.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void AttachDbFilenameIsRejectedBeforeOpeningConnection()
    {
        WithConnectionString(new SqlConnectionStringBuilder
        {
            DataSource = "localhost",
            InitialCatalog = CouponTestDatabaseGuard.RequiredDatabaseName,
            AttachDBFilename = "coupon-test.mdf",
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = false
        }.ConnectionString, () =>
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

    private static void WithConnectionString(string value, Action assertion)
    {
        var previous = Environment.GetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING");
        try
        {
            Environment.SetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING", value);
            assertion();
        }
        finally
        {
            Environment.SetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING", previous);
        }
    }
}
