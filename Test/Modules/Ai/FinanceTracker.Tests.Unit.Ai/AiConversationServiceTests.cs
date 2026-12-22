using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Services;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Tests.Unit.Ai;

public class AiConversationServiceTests : AiServiceTestBase
{
    private const string Question = "How much did I spend on takeaways?";

    [Test]
    public async Task GetConversationsAsync_GivesTheUsersOwn()
    {
        // Arrange
        Guid id = await StartAsync(Question);
        CurrentUser.UserId = Guid.NewGuid();
        Guid theirs = await StartAsync("Theirs?");

        // Act
        List<AiConversationSummary> conversations = await Conversations().GetConversationsAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(conversations.Single().Id).IsEqualTo(theirs);
            await Assert.That(await Conversations().GetConversationAsync(id, CancellationToken)).IsNull();
        }
    }

    [Test]
    public async Task GetConversationAsync_NotAnsweredYet_HasNoAnswer()
    {
        // Arrange
        Guid id = await StartAsync(Question);

        // Act
        AiConversation? conversation = await Conversations().GetConversationAsync(id, CancellationToken);

        // Assert
        await Assert.That(conversation!.Exchanges.Single().Answer).IsNull();
    }

    [Test]
    public async Task StartAsync_LongQuestion_IsTitledWithItsStart()
    {
        // Act
        await StartAsync(new string('a', 200));

        // Assert
        AiConversationSummary conversation =
            (await Conversations().GetConversationsAsync(CancellationToken)).Single();

        await Assert.That(conversation.Title).IsEqualTo(new string('a', 60));
    }

    [Test]
    public async Task RenameConversationAsync_ChangesTheTitle()
    {
        // Arrange
        Guid id = await StartAsync(Question);

        // Act
        bool found = await RenameAsync(id, " Takeaways ");

        // Assert
        AiConversation? conversation = await Conversations().GetConversationAsync(id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(found).IsTrue();
            await Assert.That(conversation!.Title).IsEqualTo("Takeaways");
        }
    }

    [Test]
    [Arguments(0)]
    [Arguments(RenameAiConversation.TitleMaxLength + 1)]
    public async Task RenameConversationAsync_EmptyOrTooLong_IsRefused(int length)
    {
        // Arrange
        Guid id = await StartAsync(Question);

        // Act and assert
        await Assert.That(async () => await RenameAsync(id, new string('a', length))).Throws<ArgumentException>();
    }

    [Test]
    public async Task SomeoneElsesConversation_CantBeRenamedOrDeleted()
    {
        // Arrange
        Guid owner = CurrentUser.UserId;
        Guid id = await StartAsync(Question);
        CurrentUser.UserId = Guid.NewGuid();

        // Act
        bool renamed = await RenameAsync(id, "Mine now");
        bool deleted = await Conversations().DeleteConversationAsync(id, CancellationToken);
        await Conversations().DeleteAllConversationsAsync(CancellationToken);

        // Assert
        CurrentUser.UserId = owner;
        AiConversation? conversation = await Conversations().GetConversationAsync(id, CancellationToken);

        using (Assert.Multiple())
        {
            await Assert.That(renamed).IsFalse();
            await Assert.That(deleted).IsFalse();
            await Assert.That(conversation!.Title).IsEqualTo(Question);
        }
    }

    [Test]
    public async Task DeleteConversationAsync_RemovesItsMessages()
    {
        // Arrange
        Guid id = await StartAsync(Question);

        // Act
        bool deleted = await Conversations().DeleteConversationAsync(id, CancellationToken);

        // Assert
        await using FinanceTrackerAiContext context = ContextFactory.CreateDbContext();

        using (Assert.Multiple())
        {
            await Assert.That(deleted).IsTrue();
            await Assert.That(await context.Messages.AnyAsync(CancellationToken)).IsFalse();
        }
    }

    [Test]
    public async Task Conversations_AreEncryptedAtRest()
    {
        // Arrange
        await StartAsync(Question);

        // Act
        await using FinanceTrackerAiContext context = ContextFactory.CreateDbContext();

        string title = await context.Database
            .SqlQueryRaw<string>("SELECT \"Title\" AS \"Value\" FROM \"Conversations\"")
            .SingleAsync(CancellationToken);

        string content = await context.Database
            .SqlQueryRaw<string>("SELECT \"Content\" AS \"Value\" FROM \"Messages\"")
            .SingleAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(title).DoesNotContain("takeaways");
            await Assert.That(content).DoesNotContain("takeaways");
        }
    }

    [Test]
    public async Task Conversation_MovedToAnotherUserInTheDatabase_IsRefused()
    {
        // Arrange
        await StartAsync(Question);
        Guid thief = Guid.NewGuid();

        await using (FinanceTrackerAiContext context = ContextFactory.CreateDbContext())
        {
            await context.Messages.ExecuteDeleteAsync(CancellationToken);

            await context.Conversations.ExecuteUpdateAsync(x => x.SetProperty(y => y.UserId, thief),
                CancellationToken);
        }

        CurrentUser.UserId = thief;

        // Act and assert
        await Assert.That(async () => await Conversations().GetConversationsAsync(CancellationToken))
            .Throws<RowIntegrityException>();
    }

    private async Task<Guid> StartAsync(string question)
    {
        ConversationService conversationService = new(CurrentUser, ContextFactory, TimeProvider.System);

        AiConversationSummary conversation = await conversationService.SaveQuestionAsync(null,
            new ChatMessage(ChatRole.User, question), think: false, CancellationToken);

        return conversation.Id;
    }

    private Task<bool> RenameAsync(Guid id, string title) =>
        Conversations().RenameConversationAsync(id, new RenameAiConversation { Title = title }, CancellationToken);

    private AiConversationService Conversations() => new(CurrentUser, ContextFactory);
}
