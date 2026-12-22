using FinanceTracker.Ai;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Ai.Services;
using FinanceTracker.Contracts;

namespace FinanceTracker.Tests.Unit.Ai;

public class AiModelSettingsServiceTests : AiServiceTestBase
{
    private const string Small = "qwen3:4b";
    private const string Big = "qwen3:8b";
    private const string NoTools = "gemma:2b";

    private readonly FakeAiProvider _provider = new();

    [Before(Test)]
    public void InstallModels()
    {
        _provider.Install(Small);
        _provider.Install(Big);
        _provider.Install(NoTools, tools: false);
    }

    [Test]
    public async Task GetSettingsAsync_NothingSaved_ListsWhatsInstalledWithNoneAllowed()
    {
        // Act
        AiModelSettings settings = await SettingsService().GetSettingsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.ChatEnabled).IsTrue();
            await Assert.That(settings.Reachable).IsTrue();
            await Assert.That(settings.Models.Select(static x => x.Name)).IsEquivalentTo([NoTools, Small, Big]);
            await Assert.That(settings.Models.Any(static x => x.Allowed)).IsFalse();
            await Assert.That(settings.Models.Single(static x => !x.CanUseTools).Name).IsEqualTo(NoTools);
        }
    }

    [Test]
    public async Task GetSettingsAsync_ChatOff_ListsNothing()
    {
        // Act
        AiModelSettings settings = await SettingsService(McpOnly).GetSettingsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.ChatEnabled).IsFalse();
            await Assert.That(settings.Models).IsEmpty();
        }
    }

    [Test]
    public async Task SaveSettingsAsync_ThenAgain_KeepsOnlyTheLatest()
    {
        // Arrange
        await SaveAsync(Small, Small, Big);

        // Act
        await SaveAsync(Big, Big);

        // Assert
        AiModelSettings settings = await SettingsService().GetSettingsAsync(CancellationToken);
        AiModelSetting allowed = settings.Models.Single(static x => x.Allowed);

        using (Assert.Multiple())
        {
            await Assert.That(allowed.Name).IsEqualTo(Big);
            await Assert.That(allowed.IsDefault).IsTrue();
        }
    }

    [Test]
    public async Task SaveSettingsAsync_None_AllowsNone()
    {
        // Arrange
        await SaveAsync(Small, Small);

        // Act
        AiModelSettings settings = await SaveAsync(defaultModel: null);

        // Assert
        await Assert.That(settings.Models.Any(static x => x.Allowed)).IsFalse();
    }

    [Test]
    [Arguments(NoTools)]
    [Arguments("not-installed")]
    public async Task SaveSettingsAsync_ModelThatCantBeUsed_IsRefusedAndNothingSaved(string name)
    {
        // Act
        await Assert.That(async () => await SaveAsync(Small, Small, name)).Throws<NotFoundException>();

        // Assert
        AiModelSettings settings = await SettingsService().GetSettingsAsync(CancellationToken);
        await Assert.That(settings.Models.Any(static x => x.Allowed)).IsFalse();
    }

    [Test]
    public async Task GetSettingsAsync_AllowedModelRemovedSince_IsListedAsNotInstalled()
    {
        // Arrange
        await SaveAsync(Small, Small, Big);
        _provider.Remove(Big);

        // Act
        AiModelSettings settings = await SettingsService().GetSettingsAsync(CancellationToken);

        // Assert
        AiModelSetting removed = settings.Models.Single(static x => x.Name == Big);

        using (Assert.Multiple())
        {
            await Assert.That(removed.Installed).IsFalse();
            await Assert.That(removed.Allowed).IsTrue();
        }
    }

    [Test]
    public async Task GetSettingsAsync_ServerDown_ListsTheModelsAllowed()
    {
        // Arrange
        await SaveAsync(Small, Small);
        _provider.Down = true;

        // Act
        AiModelSettings settings = await SettingsService().GetSettingsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(settings.Reachable).IsFalse();
            await Assert.That(settings.Models.Single().Name).IsEqualTo(Small);
        }
    }

    [Test]
    public async Task SaveSettingsAsync_ServerDown_StillStopsAllowingAModel()
    {
        // Arrange
        await SaveAsync(Small, Small, Big);
        _provider.Down = true;

        // Act
        AiModelSettings settings = await SaveAsync(Big, Big);

        // Assert
        await Assert.That(settings.Models.Single().Name).IsEqualTo(Big);
    }

    [Test]
    public async Task SaveSettingsAsync_ServerDown_CantAllowAnother()
    {
        // Arrange
        _provider.Down = true;

        // Act and assert
        await Assert.That(async () => await SaveAsync(Small, Small)).Throws<AiProviderUnavailableException>();
    }

    private Task<AiModelSettings> SaveAsync(string? defaultModel, params string[] allowed) =>
        SettingsService().SaveSettingsAsync(new SaveAiModelSettings { Allowed = allowed, Default = defaultModel },
            CancellationToken);

    private AiModelSettingsService SettingsService(AiSettings? settings = null) =>
        new(ContextFactory, _provider, settings ?? AllOn);
}
