using AIShiftImporter.Abstractions;
using AIShiftImporter.Models;
using Microsoft.Extensions.Options;

namespace AIShiftImporter.Agent;

/// <summary>Records a completed call independently of the import deadline.</summary>
public sealed class ModelUsageRecorder : IModelUsageRecorder
{
    /// <summary>Creates the usage recorder.</summary>
    /// <param name="ledger">Durable token accounting.</param>
    /// <param name="options">Configured model name for usage reporting.</param>
    public ModelUsageRecorder(ITokenLedger ledger, IOptions<AgentLoopOptions> options)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(options);
        _model = options.Value.Model;
        _ledger = ledger;
    }

    /// <inheritdoc />
    public async Task RecordAsync(IProcessingAttempt job, TurnNumber turn, ModelStep step)
    {
        using var span = ImportTelemetry.Traces.StartActivity("billing.record");
        if (step.Tokens.Total is int total)
        {
            ImportTelemetry.Tokens.Add(total);
        }

        var usage = new TokenUsage(job.Id, job.Attempt, turn, _model, step.Tokens);
        using var write = new CancellationTokenSource(_writeTimeout);
        try
        {
            await _ledger.RecordAsync(usage, write.Token);
        }
        catch (Exception error)
        {
            throw new ProcessingException(ProcessingFault.Accounting, error);
        }

        string tokens = usage.Tokens.Total?.ToString() ?? "Unreported";
        job.Trace.Append(new($"Step {turn.Value} · {_model}", $"{step.Label} · {tokens} tokens"));
    }

    private static readonly TimeSpan _writeTimeout = TimeSpan.FromSeconds(10);
    private readonly string _model;
    private readonly ITokenLedger _ledger;
}
