using Microsoft.Data.SqlClient;

namespace ElectronicsStore.Api.Tests;

internal sealed class CatalogTestDatabaseGuard
{
    internal const string RequiredDatabaseName = "ElectronicsStore_CatalogTests";
    private const string ConnectionStringEnvironmentVariable = "CATALOG_TEST_CONNECTION_STRING";
    private const string AllowedServerEnvironmentVariable = "CATALOG_TEST_ALLOWED_SERVER";

    private CatalogTestDatabaseGuard(SqlConnectionStringBuilder connectionString, string allowedServer)
    {
        ConnectionString = connectionString;
        AllowedServer = allowedServer;
    }

    internal SqlConnectionStringBuilder ConnectionString { get; }
    internal string AllowedServer { get; }

    internal static CatalogTestDatabaseGuard ReadFromEnvironment()
    {
        var value = Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Catalog SQL tests require a non-empty {ConnectionStringEnvironmentVariable}. " +
                "No application configuration fallback is allowed.");
        }

        return FromConnectionString(value, Environment.GetEnvironmentVariable(AllowedServerEnvironmentVariable));
    }

    internal static CatalogTestDatabaseGuard FromConnectionString(string value, string? allowedServer)
    {
        var normalizedAllowedServer = NormalizeAllowedServer(allowedServer);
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
            throw new InvalidOperationException($"{ConnectionStringEnvironmentVariable} must specify a SQL Server instance.");
        if (!IsAllowedDataSource(builder.DataSource, normalizedAllowedServer))
        {
            throw new InvalidOperationException(
                $"{ConnectionStringEnvironmentVariable} Data Source is not the allow-listed SQL Server instance or an approved local alias. No connection was opened.");
        }
        if (string.IsNullOrWhiteSpace(builder.InitialCatalog))
            throw new InvalidOperationException($"{ConnectionStringEnvironmentVariable} must specify a database.");
        if (string.Equals(builder.InitialCatalog, "master", StringComparison.OrdinalIgnoreCase)
            || string.Equals(builder.InitialCatalog, "model", StringComparison.OrdinalIgnoreCase)
            || string.Equals(builder.InitialCatalog, "msdb", StringComparison.OrdinalIgnoreCase)
            || string.Equals(builder.InitialCatalog, "tempdb", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Catalog SQL tests cannot target a SQL Server system database.");
        }
        if (!string.Equals(builder.InitialCatalog, RequiredDatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Catalog SQL tests are restricted to '{RequiredDatabaseName}'. No connection was opened.");
        }
        if (!builder.IntegratedSecurity)
        {
            throw new InvalidOperationException(
                "Catalog SQL tests require Windows Integrated Authentication.");
        }
        if (!string.IsNullOrWhiteSpace(builder.AttachDBFilename))
            throw new InvalidOperationException("Catalog SQL tests do not allow AttachDbFilename.");
        if (!builder.Encrypt || builder.TrustServerCertificate)
        {
            throw new InvalidOperationException(
                "Catalog SQL tests require Encrypt=true and TrustServerCertificate=false.");
        }

        return new CatalogTestDatabaseGuard(builder, normalizedAllowedServer);
    }

    internal async Task VerifyDatabaseTargetAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(ConnectionString.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT DB_NAME(), @@SERVERNAME;";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException(
                    "SQL Server did not return its active database and instance identity. No test data was written.");
            }

            var actualDatabase = reader.IsDBNull(0) ? null : reader.GetString(0);
            var actualServer = reader.IsDBNull(1) ? null : reader.GetString(1);
            ValidateConnectedTarget(actualDatabase, actualServer, AllowedServer);
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (SqlException exception)
        {
            throw new InvalidOperationException(
                "Could not verify the isolated Catalog SQL test database and server using Microsoft.Data.SqlClient. " +
                $"SQL error number: {exception.Number}. No test data was written.", exception);
        }
    }

    internal static void ValidateConnectedTarget(string? actualDatabase, string? actualServer, string allowedServer)
    {
        var normalizedAllowedServer = NormalizeAllowedServer(allowedServer);
        if (!string.Equals(actualDatabase, RequiredDatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"SQL Server selected '{actualDatabase ?? "<unknown>"}', not '{RequiredDatabaseName}'. No test data was written.");
        }

        if (string.IsNullOrWhiteSpace(actualServer)
            || !string.Equals(NormalizeServerIdentity(actualServer), normalizedAllowedServer, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "SQL Server instance identity did not match CATALOG_TEST_ALLOWED_SERVER. No test data was written.");
        }
    }

    private static string NormalizeAllowedServer(string? allowedServer)
    {
        if (string.IsNullOrWhiteSpace(allowedServer))
        {
            throw new InvalidOperationException(
                $"A non-empty {AllowedServerEnvironmentVariable} is required before opening a Catalog test connection.");
        }

        var normalized = NormalizeServerIdentity(allowedServer);
        if (string.IsNullOrWhiteSpace(normalized)
            || normalized.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || normalized == "."
            || normalized.Contains('*')
            || normalized.Contains('?'))
        {
            throw new InvalidOperationException(
                $"{AllowedServerEnvironmentVariable} must be a canonical SQL Server instance name, not a loopback alias or wildcard.");
        }

        return normalized;
    }

    private static string NormalizeServerIdentity(string serverName)
    {
        var trimmed = serverName.Trim();
        return trimmed == "." ? trimmed : trimmed.TrimEnd('.');
    }

    private static bool IsAllowedDataSource(string dataSource, string allowedServer)
    {
        var normalizedDataSource = NormalizeServerIdentity(dataSource);
        return string.Equals(normalizedDataSource, allowedServer, StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizedDataSource, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizedDataSource, ".", StringComparison.Ordinal);
    }
}
