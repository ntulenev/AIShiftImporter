using AIShiftImporter.Models;

namespace AIShiftImporter.OpenAI;

/// <summary>Reserves the next request and reconciles each response with reported usage.</summary>
/// <param name="limits">Per-attempt allowances.</param>
internal sealed class SessionBudget(AgentOptions limits)
{
    internal int OutputLimit => Math.Min(PER_RESPONSE, _output);

    internal void Reserve(int serializedBytes, int output)
    {
        long estimate = (long)serializedBytes + FRAMING;
        if (output < MIN_OUTPUT || estimate > _input || estimate + output > _total)
        {
            throw new TokenLimitException(REASON);
        }
    }

    internal bool Charge(TokenCounts tokens)
    {
        if (tokens.Input is not int input || tokens.Output is not int output || tokens.Total is not int total)
        {
            return false;
        }

        _input -= input;
        _output -= output;
        _total -= Math.Max(total, (long)input + output);
        return _input >= 0 && _output >= 0 && _total >= 0;
    }

    internal const string REASON = "Agent token budget exceeded or usage unavailable. Check the original schedule.";
    private const int MIN_OUTPUT = 16;
    private const int PER_RESPONSE = 2048;
    private const int FRAMING = 512;
    private int _input = limits.MaxInputTokens;
    private int _output = limits.MaxOutputTokens;
    private long _total = limits.MaxTotalTokens;
}
