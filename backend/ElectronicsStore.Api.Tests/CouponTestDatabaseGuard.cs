using Microsoft.Data.SqlClient;

namespace ElectronicsStore.Api.Tests;

/// <summary>Loads and verifies the explicitly isolated SQL Server database used by Coupon integration tests.</summary>
internal sealed class CouponTestDatabaseGuard
{
    internal const string RequiredDatabaseName = "ElectronicsStore_CouponTests";
    internal const string AllowedServerEnvironmentVariable = "COUPON_TEST_ALLOWED_SERVER";
    private const string ConnectionStringEnvironmentVariable = "COUPON_TEST_CONNECTION_STRING";
    private static readonly HashSet<string> AllowedDatabaseNames = new(StringComparer.OrdinalIgnoreCase)
    {
        RequiredDatabaseName
    };
    private static readonly HashSet<string> SystemDatabaseNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "master", "model", "msdb", "tempdb"
    };

    private CouponTestDatabaseGuard(SqlConnectionStringBuilder connectionString, HashSet<string> allowedServers)
    {
        ConnectionString = connectionString;
        AllowedServers = allowedServers;
    }

    internal SqlConnectionStringBuilder ConnectionString { get; }
    private IReadOnlySet<string> AllowedServers { get; }

    /// <summary>Reads only the explicit test connection and SQL Server instance allowlist environment variables.</summary>
    internal static CouponTestDatabaseGuard ReadFromEnvironment()
    {
        var allowedServers = ParseAllowedServers(
            Environment.GetEnvironmentVariable(AllowedServerEnvironmentVariable));
        if (allowedServers.Count == 0)
        {
            throw new InvalidOperationException(
                $"Coupon integration tests require a non-empty {AllowedServerEnvironmentVariable} allowlist. " +
                "No database connection was opened.");
        }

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
        if (!AllowedDatabaseNames.Contains(builder.InitialCatalog))
        {
            throw new InvalidOperationException(
                $"Coupon tests are restricted to the configured test database allowlist. " +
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

        return new CouponTestDatabaseGuard(builder, allowedServers);
    }

    /// <summary>Opens a preflight connection and verifies SQL Server selected an allow-listed database and instance.</summary>
    internal async Task VerifyDatabaseTargetAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(ConnectionString.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT DB_NAME(), CASE WHEN DB_ID() <= 4 THEN 1 ELSE 0 END, @@SERVERNAME;";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException("SQL Server did not return the active database and instance identity. No test data was written.");
            }

            var actualDatabase = reader.IsDBNull(0) ? null : reader.GetString(0);
            var isSystemDatabase = reader.GetInt32(1) == 1;
            var actualServer = reader.IsDBNull(2) ? null : reader.GetString(2);
            ValidateDatabaseIdentity(actualDatabase, isSystemDatabase);
            ValidateServerIdentity(actualServer, AllowedServers);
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

    internal static void ValidateDatabaseIdentity(string? actualDatabase, bool isSystemDatabase)
    {
        if (isSystemDatabase || (actualDatabase is not null && SystemDatabaseNames.Contains(actualDatabase)))
        {
            throw new InvalidOperationException("SQL Server connected to a system database. No test data was written.");
        }
        if (string.IsNullOrWhiteSpace(actualDatabase) || !AllowedDatabaseNames.Contains(actualDatabase))
        {
            throw new InvalidOperationException(
                "SQL Server did not select a database in the configured test database allowlist. No test data was written.");
        }
    }

    internal static void ValidateServerIdentity(string? actualServer, IReadOnlySet<string> allowedServers)
    {
        if (string.IsNullOrWhiteSpace(actualServer))
        {
            throw new InvalidOperationException("SQL Server did not return @@SERVERNAME. Instance identity could not be verified; no test data was written.");
        }
        if (allowedServers.Count == 0)
        {
            throw new InvalidOperationException(
                $"Coupon integration tests require a non-empty {AllowedServerEnvironmentVariable} allowlist. " +
                "No test data was written.");
        }
        if (!allowedServers.Contains(actualServer.Trim()))
        {
            throw new InvalidOperationException(
                "SQL Server instance identity did not match the configured test instance allowlist. No test data was written.");
        }
    }

    private static HashSet<string> ParseAllowedServers(string? value) =>
        (value ?? string.Empty)
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(server => !string.IsNullOrWhiteSpace(server))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    internal static InvalidOperationException CreateSqlConnectionFailure(int sqlErrorNumber, Exception exception) =>
        new(
            "Could not verify the Coupon test database using Microsoft.Data.SqlClient. " +
            "No test data was written. Review the SQL Server provider, network, credentials, and TLS/certificate " +
            $"settings. SQL error number: {sqlErrorNumber}.",
            exception);
}
