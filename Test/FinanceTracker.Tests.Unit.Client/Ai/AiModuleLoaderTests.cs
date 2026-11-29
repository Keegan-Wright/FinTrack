#if FINTRACK_AI
using FinanceTracker.Client.Ai;

namespace FinanceTracker.Tests.Unit.Client.Ai;

public class AiModuleLoaderTests
{
    [Test]
    [TUnit.Core.Category("AiModule")]
    [Arguments("Ai", true)]
    [Arguments("ai", true)]
    [Arguments("Ai?chat=1", true)]
    [Arguments("Ai#end", true)]
    [Arguments("Ai/Settings", true)]
    [Arguments("", false)]
    [Arguments("Aims", false)]
    [Arguments("Accounts?from=Ai", false)]
    public async Task IsModulePage_GoesByThePathAlone(string path, bool expected)
    {
        // Act and assert
        await Assert.That(AiModuleLoader.IsModulePage(path)).IsEqualTo(expected);
    }
}
#endif
