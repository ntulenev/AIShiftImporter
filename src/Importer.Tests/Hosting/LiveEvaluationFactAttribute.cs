using Xunit;

namespace Importer.Tests.Hosting;

internal sealed class LiveEvaluationFactAttribute : FactAttribute
{
    public LiveEvaluationFactAttribute()
    {
        if (!Composition.LiveEvaluation)
        {
            Skip = "Live provider evaluation requires explicit opt-in and spending limits.";
        }
    }
}
