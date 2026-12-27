using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OhmKitten.AssemblerCore.Application;

namespace OhmKitten.Mcp;

internal sealed class Interaction(McpServer? server, CancellationToken cancellation) : IInteractivePort
{
    public List<object> Pending { get; } = [];

    public bool Request(InteractivePrompt prompt)
    {
        // An empty elicitation capability also means form support (legacy clients).
        if (server?.ClientCapabilities?.Elicitation is { } capability &&
            (capability.Form != null || capability.Url == null))
        {
            var request = new ElicitRequestParams
            {
                Message = prompt.Message,
                RequestedSchema = new()
                {
                    Properties = new Dictionary<string, ElicitRequestParams.PrimitiveSchemaDefinition>
                    {
                        ["answer"] = new ElicitRequestParams.BooleanSchema { Default = prompt.DefaultAnswer }
                    },
                    Required = ["answer"]
                }
            };
            // The session port is synchronous. The SDK dispatches replies independently.
            var reply = server.ElicitAsync(request, cancellation).GetAwaiter().GetResult();
            if (reply.IsAccepted && reply.Content?.TryGetValue("answer", out var answer) == true)
                return answer.GetBoolean();
        }

        Pending.Add(new { kind = prompt.Kind.ToString(), prompt.Message, prompt.DefaultAnswer, prompt.Location });
        return prompt.DefaultAnswer;
    }
}
