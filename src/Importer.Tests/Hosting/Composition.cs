namespace Importer.Tests.Hosting;

internal static class Composition
{
    internal static bool RunPostgresTests => Environment.GetEnvironmentVariable("RUN_POSTGRES_TESTS") == "1";
}
