// ★ Step 15 (Session 11): two agents, one job. The Writer drafts the reply, the Reviewer checks it.
//   POST /review-reply { ticket, writer: "local"|"cloud", reviewer: "local"|"cloud", maxRounds }
// Why two? The Writer is busy doing the work (tools, policy, tone). The Reviewer has one narrow question:
// "does every claim in this draft match the facts?" A narrow question is easier to answer well.
//   1 Writer     = step 14's agent (same instructions, same two tools)
//   2 Handoff    = a small record: ticket + facts the Writer found + the draft. NOT the Writer's whole chat.
//   3 Reviewer   = an agent with no tools, answers in JSON: { approved, problems[] }
//   4 Loop       = rejected? send the problems back to the Writer (same session, so it remembers its draft)
//                  and review again, up to maxRounds.
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

public static class Step15
{
    public static void MapWriterReviewer(this WebApplication app) =>
        app.MapPost("/review-reply", async (ReviewRequest body, VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings,
                                            IServiceProvider services, IConfiguration config) =>
        {
            var support = new SupportTools(store, embeddings, config);

            // 1 · Writer: step 14's agent, unchanged
            AIAgent writer = Agent(services, config, body.Writer ?? "local", "Writer", Step14.Instructions, support.AsTools());
            // 3 · Reviewer: no tools, so it can't go and fetch its own facts. It judges only what it is handed.
            AIAgent reviewer = Agent(services, config, body.Reviewer ?? "cloud", "Reviewer", ReviewerInstructions, null,
                                     ChatResponseFormat.ForJsonSchema<Review>());

            var session = await writer.CreateSessionAsync();
            var rounds = new List<Round>();
            var clock = Stopwatch.StartNew();

            var draft = (await writer.RunAsync(body.Ticket, session)).Text;
            var maxRounds = Math.Clamp(body.MaxRounds ?? 2, 1, 4);
            for (var round = 1; ; round++)
            {
                // 2 · the handoff: only what the Reviewer needs, written out plainly
                var handoff = new Handoff(body.Ticket, support.Log.Select(t => $"{t.Tool}({t.Arguments}) → {t.Result}").ToList(), draft);
                var review = Read((await reviewer.RunAsync(handoff.ToPrompt())).Text);
                rounds.Add(new Round(round, draft, review.Approved, review.Problems));
                if (review.Approved || round == maxRounds) break;   // out of rounds: a human takes it from here (Session 12)

                // 4 · back to the Writer, in the same session: it still has the ticket, its tool results and its draft
                draft = (await writer.RunAsync(
                    "A reviewer checked your draft against the facts and found these problems:\n- " +
                    string.Join("\n- ", review.Problems) + "\nRewrite the reply. Reply with the new draft only.", session)).Text;
            }

            var last = rounds[^1];
            return new ReviewResult(last.Draft, last.Approved, rounds, support.Log, clock.ElapsedMilliseconds);
        });

    internal static AIAgent Agent(IServiceProvider services, IConfiguration config, string lane, string name, string instructions,
                                  IList<AITool>? tools, ChatResponseFormat? format = null) =>
        services.GetRequiredKeyedService<IChatClient>(lane).AsAIAgent(new ChatClientAgentOptions
        {
            Name = name,
            ChatOptions = new ChatOptions
            {
                Instructions = instructions,
                Tools = tools,
                ResponseFormat = format,
                ModelId = lane == "local" ? config["AI:Ollama:Model"] : config["AI:OpenAI:Model"],
                Temperature = 0,
            },
        }).Traced(config);   // step 18: one "invoke_agent" span per run

    // A small model sometimes wraps the JSON in text. If it can't be read, treat that as "not approved".
    static Review Read(string text)
    {
        var start = text.IndexOf('{'); var end = text.LastIndexOf('}');
        try { return JsonSerializer.Deserialize<Review>(text[start..(end + 1)], JsonSerializerOptions.Web)!; }
        catch { return new Review(false, ["The reviewer's answer was not valid JSON: " + text]); }
    }

    const string ReviewerInstructions = """
        You review a draft reply to a food delivery customer before it is sent. You are given the ticket,
        the facts the writer looked up (order status and help-centre policy), and the draft.
        Approve the draft only if ALL of these hold:
        1. Every statement about the order matches the order facts.
        2. Every promise (refund, voucher, redelivery, amount, time) is allowed by the policy facts. Nothing extra.
        3. It answers what the customer actually asked.
        4. It is polite, at most 5 sentences, and signed "Support team".
        5. If the ticket gives an order number, the facts include a GetOrderStatus lookup for it. If not, say the writer must look it up.
        If something fails, list each problem as one short, specific sentence the writer can fix.
        Answer only with JSON: {"approved": true|false, "problems": ["..."]}. When approved, problems is [].
        """;
}

// The handoff between agents: a typed record, not a chat transcript.
public sealed record Handoff(string Ticket, List<string> Facts, string Draft)
{
    public string ToPrompt() => $"""
        TICKET:
        {Ticket}

        FACTS THE WRITER LOOKED UP:
        {(Facts.Count == 0 ? "(none: the writer looked nothing up)" : "- " + string.Join("\n- ", Facts))}

        DRAFT:
        {Draft}
        """;
}

public sealed record Review(bool Approved, List<string> Problems);
public sealed record ReviewRequest(string Ticket, string? Writer, string? Reviewer, int? MaxRounds);
public sealed record Round(int Number, string Draft, bool Approved, List<string> Problems);
public sealed record ReviewResult(string FinalReply, bool Approved, List<Round> Rounds, List<ToolRun> Facts, long Ms);
