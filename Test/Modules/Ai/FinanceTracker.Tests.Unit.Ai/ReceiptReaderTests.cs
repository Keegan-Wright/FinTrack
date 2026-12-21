using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Ai.Receipts;
using FinanceTracker.Ai.Services;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// Reads the text of a user's receipts, PDFs without a model and photos with theirs when it can see.
/// </summary>
[Category("AiModule")]
public class ReceiptReaderTests : AiChatTestBase
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];

    private readonly FakeReceiptTextStore _store = new();

    private readonly ScriptedChatClient _scriptedChatClient =
        new(new ChatResponse(new ChatMessage(ChatRole.Assistant, "  CORNER SHOP\nMilk 1.20\nTotal 1.20  ")));

    [Before(Test)]
    public void SetUp() => Provider.Client = _scriptedChatClient;

    [Test]
    public async Task ReadUnread_PhotoAndAModelThatSees_KeepsWhatItSays()
    {
        // Arrange
        Provider.Install(Model, vision: true);
        Guid photo = _store.Add("image/jpeg", Jpeg);

        // Act
        int read = await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        List<ChatMessage> sent = _scriptedChatClient.Requests.Single();

        using (Assert.Multiple())
        {
            await Assert.That(read).IsEqualTo(1);
            await Assert.That(_store.Saved[photo]).IsEqualTo("CORNER SHOP\nMilk 1.20\nTotal 1.20");
            await Assert.That(sent[0].Role).IsEqualTo(ChatRole.System);
            await Assert.That(sent[0].Text).IsEqualTo(ReceiptReader.Instructions);
            await Assert.That(sent[1].Contents.OfType<DataContent>().Single().MediaType).IsEqualTo("image/jpeg");
            await Assert.That(sent[1].Contents.OfType<DataContent>().Single().Data.ToArray()).IsEquivalentTo(Jpeg);
        }
    }

    [Test]
    public async Task ReadUnread_ModelThatThinks_IsToldNotTo()
    {
        // Arrange
        Provider.Install(Model, thinking: true, vision: true);
        _store.Add("image/jpeg", Jpeg);

        // Act
        await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        await Assert.That(Provider.ToldToThink).IsFalse();
    }

    [Test]
    public async Task ReadUnread_PhotoAndAModelThatCantSee_LeavesItForLater()
    {
        // Arrange
        Guid photo = _store.Add("image/jpeg", Jpeg);

        // Act
        int read = await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read).IsEqualTo(0);
            await Assert.That(_store.Saved.ContainsKey(photo)).IsFalse();
            await Assert.That(_scriptedChatClient.Requests).IsEmpty();
        }
    }

    [Test]
    public async Task ReadUnread_PdfWithText_TakesItOutWithoutAModel()
    {
        // Arrange
        Guid pdf = _store.Add("application/pdf", PdfSaying("ONLINE ORDER", "Desk lamp 24.99"));

        // Act
        int read = await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read).IsEqualTo(1);
            await Assert.That(_store.Saved[pdf]).Contains("ONLINE ORDER");
            await Assert.That(_store.Saved[pdf]).Contains("Desk lamp 24.99");
            await Assert.That(_scriptedChatClient.Requests).IsEmpty();
        }
    }

    [Test]
    public async Task ReadUnread_PdfThatCantBeRead_IsKeptAsReadWithoutText()
    {
        // Arrange
        Guid pdf = _store.Add("application/pdf", "%PDF-1.7\nnot really"u8.ToArray());

        // Act
        await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_store.Saved.ContainsKey(pdf)).IsTrue();
            await Assert.That(_store.Saved[pdf]).IsNull();
        }
    }

    [Test]
    public async Task ReadUnread_Heic_IsKeptAsReadWithoutText()
    {
        // Arrange
        Provider.Install(Model, vision: true);
        Guid heic = _store.Add("image/heic", [0x00, 0x00, 0x00, 0x18]);

        // Act
        await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_store.Saved[heic]).IsNull();
            await Assert.That(_scriptedChatClient.Requests).IsEmpty();
        }
    }

    [Test]
    [Arguments("NO TEXT")]
    [Arguments(" no text ")]
    [Arguments("")]
    public async Task ReadUnread_ModelReadsNothing_IsKeptAsReadWithoutText(string answer)
    {
        // Arrange
        Provider.Install(Model, vision: true);
        Provider.Client = new ScriptedChatClient(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)));
        Guid photo = _store.Add("image/png", Jpeg);

        // Act
        await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_store.Saved.ContainsKey(photo)).IsTrue();
            await Assert.That(_store.Saved[photo]).IsNull();
        }
    }

    [Test]
    public async Task ReadUnread_ChatOff_ReadsNothing()
    {
        // Arrange
        Settings = McpOnly;
        Guid pdf = _store.Add("application/pdf", PdfSaying("ONLINE ORDER"));

        // Act
        int read = await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read).IsEqualTo(0);
            await Assert.That(_store.Saved.ContainsKey(pdf)).IsFalse();
        }
    }

    [Test]
    public async Task ReadUnread_AiTurnedOffByTheUser_ReadsNothing()
    {
        // Arrange
        await Ai().ChangeOptInAsync(new FinanceTracker.Ai.Contracts.ChangeAiOptIn { OptedIn = false },
            CancellationToken);

        Guid pdf = _store.Add("application/pdf", PdfSaying("ONLINE ORDER"));

        // Act
        await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        await Assert.That(_store.Saved.ContainsKey(pdf)).IsFalse();
    }

    [Test]
    public async Task ReadUnread_AnswerOnItsWay_WaitsForLater()
    {
        // Arrange
        Provider.Install(Model, vision: true);
        Guid photo = _store.Add("image/jpeg", Jpeg);
        using IDisposable answer = AnswersInProgress.Start(CurrentUser.UserId);

        // Act and assert
        await Assert.That(async () => await Subject().ReadUnreadAsync(CancellationToken)).Throws<AiBusyException>();
        await Assert.That(_store.Saved.ContainsKey(photo)).IsFalse();
    }

    [Test]
    public async Task ReadUnread_AiServerDown_LeavesThemForLater()
    {
        // Arrange
        Provider.Install(Model, vision: true);
        Provider.Down = true;
        Guid photo = _store.Add("image/jpeg", Jpeg);

        // Act and assert
        await Assert.That(async () => await Subject().ReadUnreadAsync(CancellationToken))
            .Throws<AiProviderUnavailableException>();

        await Assert.That(_store.Saved.ContainsKey(photo)).IsFalse();
    }

    [Test]
    public async Task ReadUnread_AiServerGoesDownWhileReading_LeavesItForLater()
    {
        // Arrange
        Provider.Install(Model, vision: true);
        IChatClient failing = Substitute.For<IChatClient>();

        failing.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Connection refused"));

        Provider.Client = failing;
        Guid photo = _store.Add("image/jpeg", Jpeg);

        // Act and assert
        await Assert.That(async () => await Subject().ReadUnreadAsync(CancellationToken))
            .Throws<AiProviderUnavailableException>();

        await Assert.That(_store.Saved.ContainsKey(photo)).IsFalse();
    }

    [Test]
    public async Task ReadUnread_ModelFailsOnOne_KeepsItAsReadWithoutText()
    {
        // Arrange
        Provider.Install(Model, vision: true);
        IChatClient failing = Substitute.For<IChatClient>();

        failing.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The image couldn't be decoded"));

        Provider.Client = failing;
        Guid photo = _store.Add("image/jpeg", Jpeg);

        // Act
        await Subject().ReadUnreadAsync(CancellationToken);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_store.Saved.ContainsKey(photo)).IsTrue();
            await Assert.That(_store.Saved[photo]).IsNull();
        }
    }

    private ReceiptReader Subject() =>
        new(CurrentUser, Ai(), new AiModelService(CurrentUser, ContextFactory, Provider), _store, Provider,
            AnswersInProgress, NullLogger<ReceiptReader>.Instance);

    /// <summary>
    /// A one page PDF with <paramref name="lines"/> on it.
    /// </summary>
    private static byte[] PdfSaying(params string[] lines)
    {
        PdfDocumentBuilder builder = new();
        PdfDocumentBuilder.AddedFont font = builder.AddStandard14Font(Standard14Font.Helvetica);
        PdfPageBuilder page = builder.AddPage(PageSize.A4);
        double top = 700;

        foreach (string line in lines)
        {
            page.AddText(line, 12, new UglyToad.PdfPig.Core.PdfPoint(50, top), font);
            top -= 20;
        }

        return builder.Build();
    }
}
