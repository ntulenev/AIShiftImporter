using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Xunit;

namespace Importer.Tests.Hosting;

internal sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("RUN_POSTGRES_TESTS") != "1")
        {
            Skip = "Start the Compose database and set RUN_POSTGRES_TESTS=1 to run this test.";
        }
    }
}

internal sealed class TestHost : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Agent:Enabled", "false");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<NpgsqlDataSource>();
            services.AddSingleton(_ => NpgsqlDataSource.Create(CONNECTION + ";Search Path=" + Schema));
        });
    }

    internal async Task InitializeSchemaAsync()
    {
        await using var db = NpgsqlDataSource.Create(CONNECTION);
        await using var create = db.CreateCommand($"CREATE SCHEMA {Schema}");
        await create.ExecuteNonQueryAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await using var db = NpgsqlDataSource.Create(CONNECTION);
        await using var drop = db.CreateCommand($"DROP SCHEMA IF EXISTS {Schema} CASCADE");
        await drop.ExecuteNonQueryAsync();
    }

    private string Schema { get; } = $"test_{Guid.NewGuid():N}";
    private const string CONNECTION =
        "Host=localhost;Port=55436;Database=importer_demo;Username=importer;Password=local-demo";
}
