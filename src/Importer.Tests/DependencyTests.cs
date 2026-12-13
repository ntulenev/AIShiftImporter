using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using AIShiftImporter.Hosting;
using AIShiftImporter.Logic;
using AIShiftImporter.OpenAI;
using AIShiftImporter.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Importer.Tests;

public sealed class DependencyTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ImporterServicesUseInterfacesAndResolveWithinTheirScopeAsync(bool enabled)
    {
        var builder = WebApplication.CreateBuilder();
        var services = builder.Services;
        builder.AddImporter();
        services.AddSingleton<IOptions<AgentOptions>>(Options.Create(new AgentOptions
        {
            Enabled = enabled,
            ApiKey = "test"
        }));
        services.AddSingleton<IOptions<DatabaseOptions>>(Options.Create(new DatabaseOptions
        {
            ConnectionString = "Host=localhost;Database=offline"
        }));

        foreach (var descriptor in services)
        {
            var implementation = descriptor.IsKeyedService
                ? descriptor.KeyedImplementationType : descriptor.ImplementationType;
            if (implementation?.Namespace?.StartsWith("AIShiftImporter.", StringComparison.Ordinal) != true)
            {
                continue;
            }

            Assert.True(descriptor.ServiceType.IsInterface, descriptor.ServiceType.FullName);
            foreach (var constructor in implementation.GetConstructors())
            {
                Assert.All(constructor.GetParameters(), p =>
                    Assert.True(p.ParameterType.IsInterface, $"{implementation.Name} depends on {p.ParameterType}"));
            }
        }

        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var reader = provider.GetRequiredService<IRosterReader>();
        Assert.IsType<RosterReader>(reader);
        Assert.Same(reader, provider.GetRequiredService<IRosterReader>());
        var agent = provider.GetRequiredService<IRosterAgent>();
        Assert.IsType(enabled ? typeof(RosterAgent) : typeof(ManualFallback), agent);
        await using var next = app.Services.CreateAsyncScope();
        Assert.NotSame(reader, next.ServiceProvider.GetRequiredService<IRosterReader>());
        Assert.Same(provider.GetRequiredService<IPostgresPool>(),
            next.ServiceProvider.GetRequiredService<IPostgresPool>());
    }
}
