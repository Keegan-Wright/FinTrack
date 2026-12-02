using System.Text.Json;
using System.Text.Json.Serialization;
using FinanceTracker.Ai.Contracts.Chat;

namespace FinanceTracker.Ai.Contracts;

/// <summary>
/// What the AI module's API sends and receives, Used through <see cref="AiJson"/>.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(AiStatus))]
[JsonSerializable(typeof(ChangeAiOptIn))]
[JsonSerializable(typeof(AiModels))]
[JsonSerializable(typeof(ChangeAiModel))]
[JsonSerializable(typeof(AiModelSettings))]
[JsonSerializable(typeof(SaveAiModelSettings))]
[JsonSerializable(typeof(List<AiConversationSummary>))]
[JsonSerializable(typeof(AiConversation))]
[JsonSerializable(typeof(RenameAiConversation))]
[JsonSerializable(typeof(AskAi))]
[JsonSerializable(typeof(AiChatUpdate))]
public sealed partial class AiJsonContext : JsonSerializerContext;
