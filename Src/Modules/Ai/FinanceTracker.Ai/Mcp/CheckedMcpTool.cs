using System.Text.Json;
using FinanceTracker.Ai.Tools;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace FinanceTracker.Ai.Mcp;

/// <summary>
/// An MCP tool that refuses arguments it doesn't take, see <see cref="ArgumentCheck"/>.
/// </summary>
/// <param name="innerTool">The tool.</param>
internal sealed class CheckedMcpTool(McpServerTool innerTool) : DelegatingMcpServerTool(innerTool)
{
    /// <inheritdoc/>
    public override async ValueTask<CallToolResult> InvokeAsync(RequestContext<CallToolRequestParams> request,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<KeyValuePair<string,
            object?>> arguments = (request.Params?.Arguments ?? new Dictionary<string, JsonElement>())
            .Select(static x => KeyValuePair.Create(x.Key, (object?)x.Value));

        if (ArgumentCheck.Refuse(ProtocolTool.Name, ProtocolTool.InputSchema, arguments) is { } refusal)
        {
            return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = refusal.Problem }] };
        }

        return await base.InvokeAsync(request, cancellationToken);
    }
}
