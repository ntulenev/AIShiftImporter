namespace Importer.Tests.Benchmark;

internal sealed class BenchmarkBudget
{
    internal static decimal Price(int input, int cached, int output) =>
        ((input - cached) * INPUT_RATE + cached * CACHED_RATE + output * OUTPUT_RATE) / PER_MILLION;

    internal void Check(int bytes, int output)
    {
        var input = checked(bytes + FRAMING);
        if ((long)_spent + input + output > TOKEN_LIMIT || _cost + Price(input, 0, output) > USD_LIMIT)
        {
            throw new InvalidOperationException("Insufficient benchmark allowance for the next request.");
        }
    }

    internal void Reconcile(BenchmarkTurn turn)
    {
        if (turn.Input < 0 || turn.Output < 0 || turn.Cached < 0 || turn.Cached > turn.Input
            || turn.Total != checked(turn.Input + turn.Output))
        {
            throw new InvalidDataException("Inconsistent provider usage.");
        }

        _spent = checked(_spent + turn.Total);
        _cost += turn.CostUsd;
        if (_spent > TOKEN_LIMIT || _cost > USD_LIMIT)
        {
            throw new InvalidOperationException("Provider usage exceeded the estimate. Stopping benchmark.");
        }
    }

    internal const int TOKEN_LIMIT = 100000;
    internal const decimal USD_LIMIT = 0.50m;
    private const int FRAMING = 1024;
    private const decimal INPUT_RATE = 0.75m;
    private const decimal CACHED_RATE = 0.075m;
    private const decimal OUTPUT_RATE = 4.50m;
    private const decimal PER_MILLION = 1000000m;
    private int _spent;
    private decimal _cost;
}
