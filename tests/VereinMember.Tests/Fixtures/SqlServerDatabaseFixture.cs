using System.Net;
using Microsoft.Data.SqlClient;
using VereinMember.Data;

namespace VereinMember.Tests.Fixtures;

public sealed class SqlServerDatabaseFixture : IAsyncLifetime
{
    public const string ConnectionStringEnvironmentVariable =
        "VEREINMEMBER_SQLSERVER_TEST_CONNECTION_STRING";

    private string? _adminConnectionString;
    private string? _databaseName;
    private string? _databaseConnectionString;

    public async Task InitializeAsync()
    {
        var configuredConnectionString =
            Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            return;
        }

        var builder = new SqlConnectionStringBuilder(configuredConnectionString);
        EnsureLoopbackServer(builder.DataSource);
        builder.InitialCatalog = "master";
        builder.ConnectTimeout = 5;
        var adminConnectionString = builder.ConnectionString;
        _adminConnectionString = adminConnectionString;
        _databaseName = $"VereinMemberIntegration_{Guid.NewGuid():N}";

        await WaitForServerAsync(adminConnectionString);

        var migrationsApplied = false;
        try
        {
            await using var adminContext = CreateContext(adminConnectionString);
            await adminContext.Database.ExecuteSqlRawAsync($"CREATE DATABASE [{_databaseName}]");

            builder.InitialCatalog = _databaseName;
            var databaseConnectionString = builder.ConnectionString;
            _databaseConnectionString = databaseConnectionString;

            await using var databaseContext = CreateContext(databaseConnectionString);
            await databaseContext.Database.MigrateAsync();
            migrationsApplied = true;
        }
        finally
        {
            if (!migrationsApplied)
            {
                await DropDatabaseAsync();
            }
        }
    }

    public MembershipDbContext CreateContext()
    {
        var databaseConnectionString = _databaseConnectionString;
        if (string.IsNullOrWhiteSpace(databaseConnectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionStringEnvironmentVariable} to run SQL Server integration tests.");
        }

        return CreateContext(databaseConnectionString);
    }

    public async Task DisposeAsync()
    {
        await DropDatabaseAsync();
    }

    private static MembershipDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<MembershipDbContext>()
            .UseSqlServer(connectionString)
            .Options);

    private static void EnsureLoopbackServer(string dataSource)
    {
        var host = dataSource.Trim();
        if (host.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
        {
            host = host[4..];
        }

        var instanceIndex = host.IndexOf('\\');
        if (instanceIndex >= 0)
        {
            host = host[..instanceIndex];
        }

        var commaIndex = host.IndexOf(',');
        if (commaIndex >= 0)
        {
            host = host[..commaIndex];
        }

        host = host.Trim('[', ']');
        var isLoopback = host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                         || host == "."
                         || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));

        if (!isLoopback)
        {
            throw new InvalidOperationException(
                "SQL Server integration tests may only connect to a loopback SQL Server. " +
                "Use a disposable local SQL Server instance.");
        }
    }

    private async Task WaitForServerAsync(string connectionString)
    {
        const int attempts = 30;

        for (var attempt = 0; attempt < attempts; attempt++)
        {
            await using var context = CreateContext(connectionString);
            if (await context.Database.CanConnectAsync())
            {
                return;
            }

            if (attempt < attempts - 1)
            {
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }

        throw new TimeoutException("The local SQL Server did not become available within 60 seconds.");
    }

    private async Task DropDatabaseAsync()
    {
        var adminConnectionString = _adminConnectionString;
        var databaseName = _databaseName;
        if (string.IsNullOrWhiteSpace(adminConnectionString)
            || string.IsNullOrWhiteSpace(databaseName))
        {
            return;
        }

        await using var adminContext = CreateContext(adminConnectionString);
        await adminContext.Database.ExecuteSqlRawAsync(
            $"IF DB_ID(N'{databaseName}') IS NOT NULL " +
            $"BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
            $"DROP DATABASE [{databaseName}]; END");
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(SqlServerDatabaseFixture.ConnectionStringEnvironmentVariable)))
        {
            Skip = $"Set {SqlServerDatabaseFixture.ConnectionStringEnvironmentVariable} to run this test.";
        }
    }
}
