// ★ Step 11 (Session 7): tool calling. The model can now ASK for a C# method to run.
//   POST /tools  { question, mode, lane, model }
//   mode "none"     no tools. The model can only talk, so it guesses (or admits it can't know)
//   mode "request"  tools offered, but nobody runs them: you see the model's request, a name + JSON arguments
//   mode "auto"     UseFunctionInvocation(): run the tool, send the result back, let the model answer. The full loop
// The model never runs anything itself. It writes "please call GetOrderStatus with {orderId: 1001}" and our code decides.
using System.ClientModel.Primitives;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

public static class Step11
{
    public static void MapTools(this WebApplication app) =>
        app.MapPost("/tools", async (ToolsRequest body, VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings,
                                     IServiceProvider services, IConfiguration config) =>
        {
            var lane = body.Lane ?? "cloud";                                            // OpenAI by default: steadier for a live demo
            var recorder = new RoundRecorder(services.GetRequiredKeyedService<IChatClient>(lane));   // step 8's two clients
            IChatClient chat = recorder;                                                 // + a recorder, so the page can show every round trip
            var model = lane == "local" ? body.Model ?? config["AI:Ollama:Model"]! : config["AI:OpenAI:Model"]!;
            var mode = body.Mode ?? "auto";

            var tools = new SupportTools(store, embeddings, config);
            var options = new ChatOptions { ModelId = model, Temperature = 0 };
            if (mode != "none")
                options.Tools = tools.AsTools();                                        // ← the only new line to OFFER tools

            if (mode == "auto")
                chat = chat.AsBuilder().UseFunctionInvocation().Build();                // ← the only new line to RUN them

            List<ChatMessage> messages = [new(ChatRole.System, mode == "none" ? NoToolRules : ToolRules), new(ChatRole.User, body.Question)];
            var clock = Stopwatch.StartNew();
            var reply = await chat.GetResponseAsync(messages, options);

            return new ToolsResult(body.Question, mode, model, reply.Text, Requests(reply), tools.Log, recorder.Rounds,
                                   ModelCalls(reply), clock.ElapsedMilliseconds,
                                   reply.Usage?.InputTokenCount ?? 0, reply.Usage?.OutputTokenCount ?? 0);
        });

    // One assistant message per model call: request → (tool result) → answer. Counted per reply, so parallel requests don't mix.
    static int ModelCalls(ChatResponse reply) => Math.Max(1, reply.Messages.Count(m => m.Role == ChatRole.Assistant));

    // What the model asked for, read from the reply's messages: FunctionCallContent = "please run this".
    static List<string> Requests(ChatResponse reply) =>
        reply.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>()
             .Select(c => $"{c.Name}({JsonSerializer.Serialize(c.Arguments)})").ToList();

    const string ToolRules = """
        You are the support assistant for a food delivery app.
        Use GetOrderStatus for anything about a specific order, and SearchHelpCentre for our policies.
        Never guess an order's status or a policy. If you need an order number and don't have one, ask for it.
        If the message needs neither tool, just reply. Two or three sentences.
        """;

    const string NoToolRules = """
        You are the support assistant for a food delivery app. Answer the customer's question. Two or three sentences.
        """;
}

public sealed record ToolsRequest(string Question, string? Mode, string? Lane, string? Model);

public sealed record ToolsResult(string Question, string Mode, string Model, string Answer,
                                 List<string> ModelAskedFor, List<ToolRun> ToolsRun, List<ModelRound> Rounds, int ModelCalls, long Ms,
                                 long InputTokens, long OutputTokens);

// One round trip to the model: what we sent, the provider's raw JSON reply, and how Microsoft.Extensions.AI read it.
public sealed record ModelRound(int N, List<string> Sent, List<string> ToolsOffered, string RawReply, List<string> ReadAs, string? FinishReason);

// Sits UNDER UseFunctionInvocation(), right next to the model, so it sees each round as it really happens:
// round 1 = question → tool request, round 2 = question + request + tool result → answer.
sealed class RoundRecorder(IChatClient inner) : DelegatingChatClient(inner)
{
    public List<ModelRound> Rounds { get; } = [];

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
                                                              CancellationToken cancellationToken = default)
    {
        var sent = messages.Select(Describe).ToList();
        var response = await base.GetResponseAsync(messages, options, cancellationToken);
        Rounds.Add(new ModelRound(Rounds.Count + 1, sent, options?.Tools?.Select(t => t.Name).ToList() ?? [],
                             Raw(response.RawRepresentation), response.Messages.Select(Describe).ToList(),
                             response.FinishReason?.ToString()));
        return response;
    }

    // A message as MEAI types: TextContent, FunctionCallContent (the model's request), FunctionResultContent (our C#'s answer).
    static string Describe(ChatMessage m) => $"{m.Role}: " + string.Join(" + ", m.Contents.Select(c => c switch
    {
        TextContent t => $"TextContent \"{Cut(t.Text, 160)}\"",
        FunctionCallContent f => $"FunctionCallContent name={f.Name} arguments={JsonSerializer.Serialize(f.Arguments)} callId={f.CallId}",
        FunctionResultContent r => $"FunctionResultContent callId={r.CallId} result={Cut(JsonSerializer.Serialize(r.Result), 160)}",
        _ => c.GetType().Name
    }));

    // The provider's own reply object. For OpenAI this is the exact JSON that came back over HTTP.
    static string Raw(object? raw)
    {
        try
        {
            var json = raw switch
            {
                null => null,
                OpenAI.Chat.ChatCompletion c => ModelReaderWriter.Write(c).ToString(),
                _ => JsonSerializer.Serialize(raw, raw.GetType())
            };
            return json is null ? "(no raw reply from this provider)"
                                : JsonNode.Parse(json)!.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }
        catch (Exception e) { return $"({raw!.GetType().Name}: could not show it as JSON: {e.Message})"; }
    }

    static string Cut(string? s, int max) => s is null ? "" : s.Length <= max ? s : s[..max] + "…";
}
