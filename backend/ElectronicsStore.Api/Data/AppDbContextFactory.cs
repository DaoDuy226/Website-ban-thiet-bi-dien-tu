using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace ElectronicsStore.Api.Data;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var environmentName = ResolveEnvironmentName(args);
        var assemblyDirectory = Path.GetDirectoryName(typeof(AppDbContextFactory).Assembly.Location)
            ?? string.Empty;
        var contentRoot = ResolveContentRoot(assemblyDirectory, Directory.GetCurrentDirectory());
        var configuration = BuildConfiguration(contentRoot, environmentName, typeof(AppDbContextFactory).Assembly);
        var connectionString = GetRequiredConnectionString(configuration, environmentName);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new AppDbContext(options);
    }

    internal static string GetRequiredConnectionString(IConfiguration configuration, string? environmentName)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connectionString))
            return connectionString;

        var environmentSource = environmentName is null
            ? "the environment-specific appsettings file was not selected because no environment was configured"
            : $"appsettings.{environmentName}.json";
        throw new InvalidOperationException(
            "Connection string 'DefaultConnection' is missing. Configure it in appsettings.json, " +
            $"{environmentSource}, the API project's User Secrets when running in Development, or the " +
            "ConnectionStrings__DefaultConnection environment variable. " +
            "Set DOTNET_ENVIRONMENT/ASPNETCORE_ENVIRONMENT or pass --environment; no Production fallback is used.");
    }
    internal static string? ResolveEnvironmentName(string[] args)
    {
        for (var index = 0; index < args.Length; index++)
        {
            if (string.Equals(args[index], "--environment", StringComparison.OrdinalIgnoreCase))
            {
                if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
                    throw new InvalidOperationException("The --environment option requires a non-empty environment name.");
                return args[index + 1];
            }

            const string prefix = "--environment=";
            if (args[index].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var value = args[index][prefix.Length..];
                if (string.IsNullOrWhiteSpace(value))
                    throw new InvalidOperationException("The --environment option requires a non-empty environment name.");
                return value;
            }
        }

        var dotnetEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        if (!string.IsNullOrWhiteSpace(dotnetEnvironment))
            return dotnetEnvironment;

        var aspnetcoreEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        return string.IsNullOrWhiteSpace(aspnetcoreEnvironment) ? "Development" : aspnetcoreEnvironment;
    }

    internal static string ResolveContentRoot(string assemblyDirectory, string currentDirectory)
    {
        var fromCurrentDirectory = FindApiProjectDirectory(currentDirectory);
        if (fromCurrentDirectory is not null)
            return fromCurrentDirectory;

        var fromAssembly = FindApiProjectDirectory(assemblyDirectory);
        if (fromAssembly is not null)
            return fromAssembly;

        throw new InvalidOperationException(
            "Could not locate ElectronicsStore.Api.csproj from the API assembly directory or current directory. " +
            "Run dotnet ef with the API project available and specify --project when invoking it from another directory.");
    }

    internal static IConfigurationRoot BuildConfiguration(
        string contentRoot, string? environmentName, Assembly apiAssembly)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(contentRoot)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false);

        if (!string.IsNullOrWhiteSpace(environmentName))
        {
            configuration.AddJsonFile($"appsettings.{environmentName}.json", optional: true, reloadOnChange: false);
            if (string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase))
                configuration.AddUserSecrets(apiAssembly, optional: true);
        }

        return configuration
            .AddEnvironmentVariables()
            .Build();
    }

    private static string? FindApiProjectDirectory(string startDirectory)
    {
        if (string.IsNullOrWhiteSpace(startDirectory) || !Directory.Exists(startDirectory))
            return null;

        var current = new DirectoryInfo(Path.GetFullPath(startDirectory));
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "ElectronicsStore.Api.csproj"))
                && File.Exists(Path.Combine(current.FullName, "appsettings.json")))
            {
                return current.FullName;
            }

            var backendProjectDirectory = Path.Combine(current.FullName, "backend", "ElectronicsStore.Api");
            if (File.Exists(Path.Combine(backendProjectDirectory, "ElectronicsStore.Api.csproj"))
                && File.Exists(Path.Combine(backendProjectDirectory, "appsettings.json")))
            {
                return backendProjectDirectory;
            }

            current = current.Parent;
        }

        return null;
    }
}
