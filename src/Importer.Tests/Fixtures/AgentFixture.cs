using AIShiftImporter.Abstractions;
using AIShiftImporter.Agent;
using Microsoft.Extensions.Options;

namespace Importer.Tests;

internal static class AgentFixture
{
    internal static IRosterAgent Create(IRosterDocumentReader documents, IRosterModel model,
        IOptions<AgentLoopOptions> options, IEmployeeDirectory directory, ITokenLedger ledger)
    {
        var tools = new RosterToolDispatcher(new ReadSheetTool(), new LookupEmployeesTool(directory),
            new SubmitRosterTool());
        return new RosterAgent(documents, new RosterSessionFactory(model), options, tools,
            new ModelUsageRecorder(ledger, options), new ModelGuard());
    }
}
