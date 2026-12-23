// ★ Step 13 (Session 9): give an MCP server's tools to the model. Session 7's loop, with tools we didn't write.
//   POST /mcp-chat { question, toolSet: "read" | "write", lane, model }
//   1 ListToolsAsync()        ask Notion's MCP server what it can do (step 12's server): 24 tools
//   2 pick the ones we trust  an ALLOW-list: "read" = 3 tools that only look; "write" adds API-post-page
//   3 add our own tool        GetOrderStatus, now reading the orders table (OrdersDb.cs): an McpClientTool is an AITool too, they mix in one list
//   4 the same two lines      options.Tools + UseFunctionInvocation(), exactly like step 11
// Every tool call goes over JSON-RPC to a separate process (npx) that we did not write. That's the trust boundary.
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;

public static class Step13
{
    // Tools we're happy for the model to use. Anything not on these lists (delete, move, update…) is never offered.
    static readonly HashSet<string> ReadOnly = ["API-post-search", "API-retrieve-page-markdown", "API-get-block-children"];
    static readonly HashSet<string> Write = [.. ReadOnly, "API-post-page"];

    public static void MapMcpChat(this WebApplication app) =>
        app.MapPost("/mcp-chat", async (McpChatRequest body, McpServers servers, OrdersDb orders,
                                        IServiceProvider services, IConfiguration config) =>
        {
            var lane = body.Lane ?? "cloud";
            var model = lane == "local" ? body.Model ?? config["AI:Ollama:Model"]! : config["AI:OpenAI:Model"]!;

            // 1–2 · discover, then filter: the server offers 24 tools, we decide which ones the model sees
            var mcp = await servers.GetAsync("notion");
            var mcpTools = await mcp.ListToolsAsync();
            var allowed = body.ToolSet == "write" ? Write : ReadOnly;
            var offered = mcpTools.Where(t => allowed.Contains(t.Name)).ToList();

            // 3 · one list, two kinds of tool: MCP (another process) + our C# method reading Postgres (this process)
            List<AITool> tools = [.. offered, AIFunctionFactory.Create(orders.GetOrderStatus)];

            // 4 · Session 7's two lines
            var options = new ChatOptions { ModelId = model, Temperature = 0, Tools = tools };
            var recorder = new RoundRecorder(services.GetRequiredKeyedService<IChatClient>(lane));   // step 11's recorder: every round MEAI ↔ model
            var chat = recorder.AsBuilder().UseFunctionInvocation().Build();

            List<ChatMessage> messages = [new(ChatRole.System, Rules(config["Notion:NotesPage"]!)), new(ChatRole.User, body.Question)];
            var clock = Stopwatch.StartNew();
            var reply = await chat.GetResponseAsync(messages, options);

            return new McpChatResult(body.Question, model, reply.Text, tools.Select(t => t.Name).ToList(), Calls(reply.Messages),
                                     recorder.Rounds, Math.Max(1, reply.Messages.Count(m => m.Role == ChatRole.Assistant)), clock.ElapsedMilliseconds,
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
        var text = result switch
        {
            JsonElement { ValueKind: JsonValueKind.String } s => s.GetString()!,
            TextContent t => t.Text,                                         // an MCP tool's reply: show its text, not the wrapper
            _ => JsonSerializer.Serialize(result),
        };
        return text.Length > 220 ? text[..220] + " …" : text;
    }

    // The notes page is named here, from config: left to choose, the model picked "the latest edited page" and saved notes inside old notes.
    // The title shape is spelled out because the Notion server's schema only says "properties: any object", so the model
    // guessed "title": "text" and Notion answered 400 validation_error.
    static string Rules(string notesPage) => $$$"""
        You are the support assistant for a food delivery app.
        The support team keeps notes in Notion. API-post-search with an empty query lists every page you can see;
        read a page before you answer from it. To save a note, search for the page titled "{{{notesPage}}}" with API-post-search
        (query = that title), then create the new page under that page's id with API-post-page. Never use any other page
        as the parent, and never make up an id. Send the title in exactly this shape:
        "properties": {"title": [{"text": {"content": "<your title>"}}]}
        For anything about a specific order, use GetOrderStatus. Never guess.
        A question about our notes is answered from Notion, also when it names an order: search, then read the matching page.
        If you have no tool for what is asked, say so. Never say you did something no tool call did.
        Answer in two or three sentences.
        """;
}

public sealed record McpChatRequest(string Question, string? ToolSet, string? Lane, string? Model);
public sealed record ToolCallLog(string Tool, string Arguments, string Result);
public sealed record McpChatResult(string Question, string Model, string Answer, List<string> ToolsOffered, List<ToolCallLog> Calls,
                                   List<ModelRound> Rounds, int ModelCalls, long Ms, long InputTokens, long OutputTokens);
