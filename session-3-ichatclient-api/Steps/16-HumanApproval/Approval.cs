// ★ Step 16 (Session 12): a human approves before anything real happens.
//   POST /approval              { ticket, sessionId?, lane }       the agent works until it wants to DO something
//   POST /approval/{id}/decide  { approve, reason, each? }              you say yes or no, the agent carries on
//   GET  /approval/{id}/memory                                     what the agent remembers: just a JSON document
//   GET  /outbox                                                   what was really sent (the "real world")
// Two kinds of tool:
//   look-ups  GetOrderStatus, SearchHelpCentre (step 11)  → run freely, nothing changes
//   actions   SendReply, IssueVoucher                     → wrapped in ApprovalRequiredAIFunction: the agent may ASK,
//                                                            the run stops, and only your "yes" lets the call through.
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

public static class Step16
{
    // In memory: a restart forgets them. The memory endpoint shows how you'd save one to a file or a database.
    static readonly ConcurrentDictionary<string, Pending> Conversations = new();
    public static readonly List<string> Outbox = [];

    public static void MapApproval(this WebApplication app)
    {
        app.MapPost("/approval", (ApprovalRequest body, VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings,
                                  IServiceProvider services, IConfiguration config) => Begin(body, store, embeddings, services, config));

        app.MapPost("/approval/{id}/decide", async (string id, Decision body) =>
            await Decide(id, body) is { } result ? Results.Ok(result) : Results.BadRequest("Nothing is waiting for approval in this conversation."));

        app.MapGet("/approval/{id}/memory", async (string id) =>
            Conversations.TryGetValue(id, out var convo)
                ? Results.Text((await convo.Agent.SerializeSessionAsync(convo.Session)).GetRawText(), "application/json")
                : Results.NotFound());

        app.MapGet("/outbox", () => Outbox);
    }

    // internal: step 17 (Evaluate.cs) drives the same code as the endpoints, so it tests what really runs
    internal static async Task<ApprovalResult> Begin(ApprovalRequest body, VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings,
                                                     IServiceProvider services, IConfiguration config)
    {
        var id = body.SessionId ?? Guid.NewGuid().ToString("N")[..8];
        if (!Conversations.TryGetValue(id, out var convo))
        {
            var support = new SupportTools(store, embeddings, config);
            IList<AITool> tools =
            [
                .. support.AsTools(),                                                  // look-ups: free to run
                new ApprovalRequiredAIFunction(AIFunctionFactory.Create(SendReply)),   // actions: need a yes
                new ApprovalRequiredAIFunction(AIFunctionFactory.Create(IssueVoucher)),
            ];
            var agent = Step15.Agent(services, config, body.Lane ?? "local", "SupportAgent", Instructions, tools);
            convo = Conversations[id] = new Pending(agent, await agent.CreateSessionAsync(), []);
        }
        return await Run(id, convo, new ChatMessage(ChatRole.User, body.Ticket));
    }

    // null = nothing was waiting
    internal static async Task<ApprovalResult?> Decide(string id, Decision body)
    {
        if (!Conversations.TryGetValue(id, out var convo) || convo.Waiting.Count == 0) return null;

        // Your answers go back as a message: one per waiting request. "each": [true, false] decides card by card,
        // otherwise "approve" applies to all of them.
        List<AIContent> answers = [.. convo.Waiting.Select((request, i) =>
        {
            var yes = body.Each is { } each && i < each.Count ? each[i] : body.Approve;
            return request.CreateResponse(yes, yes ? null : body.Reason);   // the reason goes with a "no"
        })];
        convo.Waiting.Clear();
        return await Run(id, convo, new ChatMessage(ChatRole.User, answers));
    }

    static async Task<ApprovalResult> Run(string id, Pending convo, ChatMessage message)
    {
        var sentBefore = Outbox.Count;
        var response = await convo.Agent.RunAsync(message, convo.Session);

        // Did the agent stop to ask? Those requests are the "please approve" cards.
        var asks = response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();
        convo.Waiting.AddRange(asks);

        var cards = asks.Select(a => a.ToolCall is FunctionCallContent call
            ? new ApprovalCard(call.Name, JsonSerializer.Serialize(call.Arguments))
            : new ApprovalCard(a.ToolCall.GetType().Name, "")).ToList();
        return new ApprovalResult(id, asks.Count > 0 ? "waiting for approval" : "done", response.Text, cards,
                                  Step13.Calls(response.Messages), Outbox.Skip(sentBefore).ToList());
    }

    // ── The two actions. In a real app these would email the customer and credit their account. ──
    [Description("Send the final reply to the customer.")]
    static string SendReply([Description("The customer's name")] string customer, [Description("The full reply text")] string message)
    {
        lock (Outbox) Outbox.Add($"{DateTime.Now:HH:mm:ss} REPLY to {customer}: {message}");
        return "Sent.";
    }

    [Description("Give the customer a voucher, in euros.")]
    static string IssueVoucher([Description("The customer's name")] string customer, [Description("Amount in euros")] decimal amount,
                               [Description("Why, in a few words")] string reason)
    {
        lock (Outbox) Outbox.Add($"{DateTime.Now:HH:mm:ss} VOUCHER €{amount} to {customer}: {reason}");
        return $"Voucher of €{amount} issued.";
    }

    const string Instructions = Step14.Instructions + """

        When the reply is ready:
        - If the policy gives the customer a voucher, call IssueVoucher once per voucher.
        - Then call SendReply with the reply.
        A person approves these actions. If one is rejected, do not try it again: tell the user what you did not do and why.
        """;

    sealed record Pending(AIAgent Agent, AgentSession Session, List<ToolApprovalRequestContent> Waiting);
}

public sealed record ApprovalRequest(string Ticket, string? SessionId, string? Lane);
public sealed record Decision(bool Approve, string? Reason, List<bool>? Each);
public sealed record ApprovalCard(string Tool, string Arguments);
public sealed record ApprovalResult(string SessionId, string Status, string Reply, List<ApprovalCard> Waiting,
                                    List<ToolCallLog> Steps, List<string> Sent);
