using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Services;
using FinanceTracker.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Tests.Unit.Ai;

public class AiModelServiceTests : AiServiceTestBase
{
    private const string Small = "qwen3:4b";
    private const string Big = "qwen3:8b";
    private const string NotAllowed = "mistral:7b";

    private readonly FakeAiProvider _provider = new();

    [Before(Test)]
    public void InstallModels()
    {
        _provider.Install(Small);
        _provider.Install(Big);
        _provider.Install(NotAllowed);
    }

    [Test]
    public async Task GetModelsAsync_NoneAllowed_HasNone()
    {
        // Act
        AiModels models = await ModelService().GetModelsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(models.Models).IsEmpty();
            await Assert.That(models.Current).IsNull();
        }
    }

    [Test]
    public async Task GetModelsAsync_GivesTheAllowedOnesAndTheAdminsDefault()
    {
        // Arrange
        await AllowAsync(Big, Small, Big);

        // Act
        AiModels models = await ModelService().GetModelsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(models.Models.Select(static x => x.Name)).IsEquivalentTo([Small, Big]);
            await Assert.That(models.Default).IsEqualTo(Big);
            await Assert.That(models.Chosen).IsNull();
            await Assert.That(models.Current).IsEqualTo(Big);
        }
    }

    [Test]
    public async Task GetModelsAsync_SaysWhichCanThink()
    {
        // Arrange
        _provider.Install(Big, thinking: true);
        await AllowAsync(Big, Small, Big);

        // Act
        AiModels models = await ModelService().GetModelsAsync(CancellationToken);

        // Assert
        await Assert.That(models.Models.Single(static x => x.CanThink).Name).IsEqualTo(Big);
    }

    [Test]
    public async Task ChangeModelAsync_IsForThatUserOnly()
    {
        // Arrange
        await AllowAsync(Big, Small, Big);

        // Act
        AiModels models = await ChooseAsync(Small);

        // Assert
        CurrentUser.UserId = Guid.NewGuid();
        AiModels others = await ModelService().GetModelsAsync(CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(models.Current).IsEqualTo(Small);
            await Assert.That(others.Current).IsEqualTo(Big);
        }
    }

    [Test]
    public async Task ChangeModelAsync_DoesntTurnAiOn()
    {
        // Arrange
        await AllowAsync(Big, Big);

        // Act
        await ChooseAsync(Big);

        // Assert
        await using FinanceTrackerAiContext context = ContextFactory.CreateDbContext();
        AiUserSetting setting = await context.UserSettings.SingleAsync(CancellationToken);
        await Assert.That(setting.OptedIn).IsFalse();
    }

    [Test]
    public async Task ChangeModelAsync_BackToNull_UsesTheDefault()
    {
        // Arrange
        await AllowAsync(Big, Small, Big);
        await ChooseAsync(Small);

        // Act
        AiModels models = await ChooseAsync(null);

        // Assert
        await Assert.That(models.Current).IsEqualTo(Big);
    }

    [Test]
    public async Task ChangeModelAsync_NotAllowed_IsRefused()
    {
        // Arrange
        await AllowAsync(Big, Big);

        // Act and assert
        await Assert.That(async () => await ChooseAsync(NotAllowed)).Throws<NotFoundException>();
    }

    [Test]
    public async Task GetModelsAsync_ChosenModelRemovedSince_UsesTheDefault()
    {
        // Arrange
        await AllowAsync(Big, Small, Big);
        await ChooseAsync(Small);
        _provider.Remove(Small);

        // Act
        AiModels models = await ModelService().GetModelsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(models.Chosen).IsNull();
            await Assert.That(models.Current).IsEqualTo(Big);
        }
    }

    [Test]
    public async Task GetModelsAsync_DefaultRemovedSince_UsesTheFirst()
    {
        // Arrange
        await AllowAsync(Big, Small, Big);
        _provider.Remove(Big);

        // Act
        AiModels models = await ModelService().GetModelsAsync(CancellationToken);

        // Assert
        await Assert.That(models.Current).IsEqualTo(Small);
    }

    [Test]
    public async Task GetModelsAsync_ServerDown_SaysSo()
    {
        // Arrange
        await AllowAsync(Big, Big);
        _provider.Down = true;

        // Act
        AiModels models = await ModelService().GetModelsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(models.Reachable).IsFalse();
            await Assert.That(models.Models).IsEmpty();
        }
    }

    private async Task AllowAsync(string defaultModel, params string[] names)
    {
        await using FinanceTrackerAiContext context = ContextFactory.CreateDbContext();

        context.AllowedModels.AddRange(names.Select(x =>
            new AiAllowedModel { Name = x, IsDefault = x == defaultModel }));

        await context.SaveChangesAsync(CancellationToken);
    }

    private Task<AiModels> ChooseAsync(string? name) =>
        ModelService().ChangeModelAsync(new ChangeAiModel { Name = name }, CancellationToken);

    private AiModelService ModelService() => new(CurrentUser, ContextFactory, _provider);
}
