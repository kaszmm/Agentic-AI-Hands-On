// ★ Step 14 (Session 10): your first agent, with the Microsoft Agent Framework (package Microsoft.Agents.AI).
//   POST /agent { ticket, sessionId?, lane, model }
// An agent = a chat client + instructions + tools + memory (a session), with the tool loop built in.
// Compare with step 11, where we did each of those by hand:
//   step 11: messages list + options.Tools + UseFunctionInvocation() + (we'd have to keep the history ourselves)
//   step 14: chat.AsAIAgent(instructions, tools) → agent.RunAsync(ticket, session)
// The task (from the syllabus): read a support ticket, look up the order and the policy, draft a reply.
// Send a follow-up with the same sessionId ("make it shorter") and it remembers the ticket and its draft.
// notion: true gives the same agent a bigger job: live orders (step 13's OrdersDb) + Notion's MCP tools, and it files
// the ticket in Notion itself. A follow-up ("add a callback note to the ticket") updates THAT page: the session
// remembers the page id the agent created, so we write no code for it.
using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

public static class Step14
{
    // One session per conversation. In memory, so a restart forgets them (fine for a demo).
    static readonly ConcurrentDictionary<string, AgentSession> Sessions = new();

    public static void MapAgent(this WebApplication app) =>
        app.MapPost("/agent", async (AgentRequest body, VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings,
                                     McpServers servers, OrdersDb orders, IServiceProvider services, IConfiguration config) =>
        {
            var lane = body.Lane ?? "local";
            var model = lane == "local" ? body.Model ?? config["AI:Ollama:Model"]! : config["AI:OpenAI:Model"]!;
            var support = new SupportTools(store, embeddings, config);              // step 11's two C# tools
            IList<AITool> tools = support.AsTools();
            var instructions = Instructions;
            if (body.Notion)
            {
                // Same agent, bigger job: the live orders table + 3 of Notion's tools (allow-listed, like step 13)
                var notion = (await (await servers.GetAsync("notion")).ListToolsAsync()).Where(t => NotionTools.Contains(t.Name));
                tools = [AIFunctionFactory.Create(orders.GetOrderStatus), AIFunctionFactory.Create(support.SearchHelpCentre), .. notion];
                instructions += NotionJob(config["Notion:NotesPage"]!);
            }

            // ── The agent: name + instructions + tools, on top of the same IChatClient as every other step ──
            AIAgent agent = services.GetRequiredKeyedService<IChatClient>(lane).AsAIAgent(new ChatClientAgentOptions
            {
                Name = "SupportAgent",
                ChatOptions = new ChatOptions
                {
                    Instructions = instructions,
                    Tools = tools,
                    ModelId = model,
                    Temperature = 0,
                },
            }).Traced(config);                                                     // step 18: one "invoke_agent" span per run

            // ── Memory: a session holds the conversation, so a follow-up can say "make it shorter" ──
            var sessionId = body.SessionId ?? Guid.NewGuid().ToString("N")[..8];
            if (!Sessions.TryGetValue(sessionId, out var session))
                Sessions[sessionId] = session = await agent.CreateSessionAsync();

            var clock = Stopwatch.StartNew();
            AgentResponse response = await agent.RunAsync(body.Ticket, session);    // the whole loop: think → tool → … → answer

            return new AgentResult(sessionId, model, response.Text, Step13.Calls(response.Messages), support.Log,
                                   Math.Max(1, response.Messages.Count(m => m.Role == ChatRole.Assistant)), clock.ElapsedMilliseconds,
                                   response.Usage?.InputTokenCount ?? 0, response.Usage?.OutputTokenCount ?? 0);
        });

    // A small job description, written as steps. The agent decides how to do each one.
    internal const string Instructions = """
        You are a support agent for a food delivery app. You receive a customer's ticket and write the reply an agent will send.
        1. If the ticket mentions an order number, look it up with GetOrderStatus.
        2. Look up the policy that applies with SearchHelpCentre.
        3. Write the reply: greet the customer by name if they gave one, say what happened to their order,
           what we will do (only what the policy says), and sign it "Support team". At most 5 sentences.
        Never promise anything the policy doesn't say. If you need an order number and don't have one, the reply asks for it.
        If the user asks you to change the draft, rewrite it. If they just ask you something, answer briefly; use the tools for facts.
        """;

    // notion: true · search, create a page, add to a page. Nothing that deletes, moves or edits other pages.
    static readonly HashSet<string> NotionTools = ["API-post-search", "API-post-page", "API-patch-block-children"];

    // The extra job. The JSON shapes are spelled out because Notion's tool schemas only say "any object" (see step 13).
    static string NotionJob(string notesPage) => $$$"""

        4. File the ticket in Notion: find the page titled "{{{notesPage}}}" with API-post-search, then create ONE page under
           its id with API-post-page. Title: "Ticket: <customer> · order <number> · <the problem in a few words>".
           Body: one paragraph each for what the customer said, what the order lookup showed, the severity
           (Critical if money is owed or the food never arrived, otherwise Normal) and the reply you drafted.
           Shape: {"parent": {"page_id": "<id>"}, "properties": {"title": [{"text": {"content": "<title>"}}]}, "children": [<paragraphs>]}
           ("children" sits next to "properties", not inside it.) One paragraph:
           {"type": "paragraph", "paragraph": {"rich_text": [{"type": "text", "text": {"content": "<text>"}}]}}
        If the user later asks to add something to the ticket, add a paragraph to the page YOU created, with
        API-patch-block-children (block_id = that page's id). Never create a second page for the same ticket. Never make up an id.
        A new ticket always gets a new page, even if the search shows an older page with a similar title.
        Say which Notion page you created or changed, and never say you did it unless that tool call succeeded.
        """;
}

public sealed record AgentRequest(string Ticket, string? SessionId, string? Lane, string? Model, bool Notion = false);
public sealed record AgentResult(string SessionId, string Model, string Reply, List<ToolCallLog> Steps, List<ToolRun> ToolsRun,
                                 int ModelCalls, long Ms, long InputTokens, long OutputTokens);
