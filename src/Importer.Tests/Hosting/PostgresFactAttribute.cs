using Xunit;

namespace Importer.Tests.Hosting;

internal sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (!Composition.RunPostgresTests)
        {
            Skip = "Start the Compose database and set RUN_POSTGRES_TESTS=1 to run this test.";
        }
    }
}
