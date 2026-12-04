// ★ Step 13 (Session 9): give an MCP server's tools to the model. Session 7's loop, with tools we didn't write.
//   POST /mcp-chat { question, toolSet: "read" | "all", lane, model }
//   1 ListToolsAsync()        ask the filesystem server what it can do (step 12)
//   2 pick the ones we trust  an ALLOW-list: "read" = 6 read-only tools; "all" = all 16, including write/move
//   3 add our own tool        GetOrderStatus from step 11: an McpClientTool is an AITool too, they mix in one list
//   4 the same two lines      options.Tools + UseFunctionInvocation(), exactly like step 11
// Every tool call goes over JSON-RPC to a separate process (npx) that we did not write. That's the trust boundary.
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

public static class Step13
{
    // Read-only tools we're happy for the model to use. Anything not on this list is never offered.
    static readonly HashSet<string> ReadOnly =
        ["list_directory", "directory_tree", "read_text_file", "read_multiple_files", "search_files", "get_file_info"];

    public static void MapMcpChat(this WebApplication app) =>
        app.MapPost("/mcp-chat", async (McpChatRequest body, McpServers servers, VectorStore store,
                                        IEmbeddingGenerator<string, Embedding<float>> embeddings,
                                        IServiceProvider services, IConfiguration config) =>
        {
            var lane = body.Lane ?? "local";
            var model = lane == "local" ? body.Model ?? config["AI:Ollama:Model"]! : config["AI:OpenAI:Model"]!;

            // 1–2 · discover, then filter: the server offers 16 tools, we decide which ones the model sees
            var mcp = await servers.GetAsync("files");
            var mcpTools = await mcp.ListToolsAsync();
            var offered = body.ToolSet == "all" ? mcpTools.ToList() : mcpTools.Where(t => ReadOnly.Contains(t.Name)).ToList();

            // 3 · one list, two kinds of tool: MCP (another process) + our C# method (this process)
            var support = new SupportTools(store, embeddings, config);
            List<AITool> tools = [.. offered, AIFunctionFactory.Create(support.GetOrderStatus)];

            // 4 · Session 7's two lines
            var options = new ChatOptions { ModelId = model, Temperature = 0, Tools = tools };
            var chat = services.GetRequiredKeyedService<IChatClient>(lane).AsBuilder().UseFunctionInvocation().Build();

            List<ChatMessage> messages = [new(ChatRole.System, Rules), new(ChatRole.User, body.Question)];
            var clock = Stopwatch.StartNew();
            var reply = await chat.GetResponseAsync(messages, options);

            return new McpChatResult(body.Question, model, reply.Text, tools.Select(t => t.Name).ToList(), Calls(reply.Messages),
                                     Math.Max(1, reply.Messages.Count(m => m.Role == ChatRole.Assistant)), clock.ElapsedMilliseconds,
                                     reply.Usage?.InputTokenCount ?? 0, reply.Usage?.OutputTokenCount ?? 0);
        });

    // Pair each request (FunctionCallContent) with its result (FunctionResultContent) by CallId.
    // Step 14 reuses it for the agent's messages.
    internal static List<ToolCallLog> Calls(IEnumerable<ChatMessage> messages)
    {
        var contents = messages.SelectMany(m => m.Contents).ToList();
        var results = contents.OfType<FunctionResultContent>().ToDictionary(r => r.CallId, r => r.Result);
        return contents.OfType<FunctionCallContent>().Select(c => new ToolCallLog(c.Name, JsonSerializer.Serialize(c.Arguments),
            Short(results.GetValueOrDefault(c.CallId)))).ToList();
    }

    static string Short(object? result)
    {
        var text = result is JsonElement { ValueKind: JsonValueKind.String } s ? s.GetString()! : JsonSerializer.Serialize(result);
        return text.Length > 220 ? text[..220] + " …" : text;
    }

    const string Rules = """
        You are the support assistant for a food delivery app.
        Restaurant menus are files in the "menus" folder: list it, then read the right file. Never guess a dish, price or allergen.
        For anything about a specific order, use GetOrderStatus.
        Answer in two or three sentences.
        """;
}

public sealed record McpChatRequest(string Question, string? ToolSet, string? Lane, string? Model);
public sealed record ToolCallLog(string Tool, string Arguments, string Result);
public sealed record McpChatResult(string Question, string Model, string Answer, List<string> ToolsOffered, List<ToolCallLog> Calls,
                                   int ModelCalls, long Ms, long InputTokens, long OutputTokens);
