using Microsoft.Data.SqlClient;

namespace ElectronicsStore.Api.Tests;

/// <summary>Loads and verifies the explicitly isolated SQL Server database used by Coupon integration tests.</summary>
internal sealed class CouponTestDatabaseGuard
{
    internal const string RequiredDatabaseName = "ElectronicsStore_CouponTests";
    private const string ConnectionStringEnvironmentVariable = "COUPON_TEST_CONNECTION_STRING";
    private static readonly HashSet<string> SystemDatabaseNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "master", "model", "msdb", "tempdb"
    };

    private CouponTestDatabaseGuard(SqlConnectionStringBuilder connectionString)
    {
        ConnectionString = connectionString;
    }

    internal SqlConnectionStringBuilder ConnectionString { get; }

    /// <summary>Reads only COUPON_TEST_CONNECTION_STRING. No application configuration is consulted.</summary>
    internal static CouponTestDatabaseGuard ReadFromEnvironment()
    {
        var value = Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Coupon integration tests require a non-empty {ConnectionStringEnvironmentVariable}. " +
                "No appsettings.json, User Secrets, or API configuration fallback is allowed.");
        }

        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(value);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException(
                $"{ConnectionStringEnvironmentVariable} is not a valid SQL Server connection string.", exception);
        }

        if (string.IsNullOrWhiteSpace(builder.DataSource))
        {
            throw new InvalidOperationException($"{ConnectionStringEnvironmentVariable} must specify a SQL Server Data Source.");
        }
        if (SystemDatabaseNames.Contains(builder.InitialCatalog))
        {
            throw new InvalidOperationException("Coupon tests cannot target a SQL Server system database. No connection was opened.");
        }
        if (!string.Equals(builder.InitialCatalog, RequiredDatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Coupon tests are restricted to database '{RequiredDatabaseName}'. " +
                $"The configured Initial Catalog is '{builder.InitialCatalog}'. No connection was opened.");
        }
        if (!string.IsNullOrWhiteSpace(builder.AttachDBFilename))
        {
            throw new InvalidOperationException("Coupon tests do not allow AttachDbFilename. No connection was opened.");
        }
        if (!builder.Encrypt || builder.TrustServerCertificate)
        {
            throw new InvalidOperationException(
                "Coupon tests require SQL connection encryption with certificate validation enabled " +
                "(Encrypt=true;TrustServerCertificate=false). No connection was opened.");
        }

        return new CouponTestDatabaseGuard(builder);
    }

    /// <summary>Opens a read-only preflight connection and verifies SQL Server selected the allow-listed database.</summary>
    internal async Task VerifyDatabaseTargetAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(ConnectionString.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT DB_NAME(), CASE WHEN DB_ID() <= 4 THEN 1 ELSE 0 END;";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException("SQL Server did not return the active database name. No test data was written.");
            }

            var actualDatabase = reader.IsDBNull(0) ? null : reader.GetString(0);
            var isSystemDatabase = reader.GetInt32(1) == 1;
            if (isSystemDatabase)
            {
                throw new InvalidOperationException("SQL Server connected to a system database. No test data was written.");
            }
            if (!string.Equals(actualDatabase, RequiredDatabaseName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"SQL Server connected to '{actualDatabase ?? "<unknown>"}', not the required " +
                    $"'{RequiredDatabaseName}' database. No test data was written.");
            }
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (SqlException exception)
        {
            throw CreateSqlConnectionFailure(exception.Number, exception);
        }
    }

    internal static InvalidOperationException CreateSqlConnectionFailure(int sqlErrorNumber, Exception exception) =>
        new(
            "Could not verify the Coupon test database using Microsoft.Data.SqlClient. " +
            "No test data was written. Review the SQL Server provider, network, credentials, and TLS/certificate " +
            $"settings. SQL error number: {sqlErrorNumber}.",
            exception);
}
