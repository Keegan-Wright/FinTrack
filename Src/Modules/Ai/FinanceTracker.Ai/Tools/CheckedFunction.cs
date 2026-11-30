using System.Text.Json;
using Microsoft.Extensions.AI;

namespace FinanceTracker.Ai.Tools;

/// <summary>
/// A tool that refuses arguments it doesn't take, see <see cref="ArgumentCheck"/>.
/// </summary>
/// <param name="innerFunction">The tool.</param>
internal sealed class CheckedFunction(AIFunction innerFunction) : DelegatingAIFunction(innerFunction)
{
    /// <inheritdoc/>
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        if (ArgumentCheck.Refuse(Name, JsonSchema, arguments) is { } refusal)
        {
            return JsonSerializer.SerializeToElement(refusal, AiTools.SerializerOptions);
        }

        return await base.InvokeCoreAsync(arguments, cancellationToken);
    }
}
