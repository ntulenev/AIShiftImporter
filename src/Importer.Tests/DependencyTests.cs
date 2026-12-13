using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using AIShiftImporter.Hosting;
using AIShiftImporter.Logic;
using AIShiftImporter.OpenAI;
using AIShiftImporter.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Importer.Tests;

[Trait("Category", "Component")]
public sealed class DependencyTests
{
    [Theory]
    [InlineData(typeof(IImportHistory), "ListAsync")]
    [InlineData(typeof(IImportDetails), "GetAsync")]
    [InlineData(typeof(IImportSource), "SourceAsync")]
    [InlineData(typeof(IScheduleReader), "WeekAsync")]
    [InlineData(typeof(IImportInbox), "EnqueueAsync")]
    [InlineData(typeof(IJobClaimer), "ClaimAsync")]
    [InlineData(typeof(IPollDelay), "WaitForPollAsync")]
    [InlineData(typeof(IProcessingTimeout), "StartTimeout")]
    [InlineData(typeof(ISheetReply), "ReportSheet")]
    [InlineData(typeof(IEmployeeReply), "ReportEmployees")]
    public void ConsumersHaveAccessOnlyToTheirOwnOperation(Type contract, string operation)
    {
        contract.GetInterfaces().Should().BeEmpty();
        contract.GetMethods().Should().ContainSingle().Which.Name.Should().Be(operation);
    }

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

            descriptor.ServiceType.IsInterface.Should().BeTrue(descriptor.ServiceType.FullName);
            foreach (var constructor in implementation.GetConstructors())
            {
                foreach (var parameter in constructor.GetParameters())
                {
                    parameter.ParameterType.IsInterface.Should().BeTrue(
                        $"{implementation.Name} depends on {parameter.ParameterType}");
                }
            }
        }

        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        provider.GetRequiredService<IJobClaimer>().Should()
            .BeSameAs(provider.GetRequiredService<IImportInbox>());
        provider.GetRequiredService<IImportDetails>().Should()
            .BeSameAs(provider.GetRequiredService<IImportHistory>());
        provider.GetRequiredService<IImportSource>().Should()
            .BeSameAs(provider.GetRequiredService<IImportHistory>());
        provider.GetRequiredService<ICalendarDirectory>().Should()
            .BeSameAs(provider.GetRequiredService<IEmployeeDirectory>());
        provider.GetRequiredService<IPublicationDirectory>().Should()
            .BeSameAs(provider.GetRequiredService<IEmployeeDirectory>());
        provider.GetRequiredService<IProcessingTimeout>().Should()
            .BeSameAs(provider.GetRequiredService<IPollDelay>());
        var reader = provider.GetRequiredService<IRosterReader>();
        reader.Should().BeOfType<RosterReader>();
        provider.GetRequiredService<IRosterReader>().Should().BeSameAs(reader);
        var agent = provider.GetRequiredService<IRosterAgent>();
        agent.Should().BeOfType(enabled ? typeof(RosterAgent) : typeof(ManualFallback));
        await using var next = app.Services.CreateAsyncScope();
        next.ServiceProvider.GetRequiredService<IRosterReader>().Should().NotBeSameAs(reader);
        next.ServiceProvider.GetRequiredService<IPostgresPool>().Should()
            .BeSameAs(provider.GetRequiredService<IPostgresPool>());
    }
}
