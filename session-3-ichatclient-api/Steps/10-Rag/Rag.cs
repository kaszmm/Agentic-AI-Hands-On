// ★ Step 10 (Session 6): your first RAG assistant. "Look it up, then answer with what you found."
//   POST /rag   { question, mode: "rag" | "alone", lane: "local" | "cloud", minScore }
//   1 RETRIEVE  the question → a vector → the 3 closest help-centre articles (step 9's store, unchanged)
//   2 FILTER    drop articles below the cut-off. Nothing left? Say "I don't know" without calling the model
//   3 AUGMENT   paste the articles that are left into the prompt, numbered, with strict rules
//   4 GENERATE  the chat model answers from those articles only, and cites them like [4]
// mode "alone" skips 1–3: the same model, the same question, no articles. Run both and compare.
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

public static class Rag
{
    public static void MapRag(this WebApplication app) =>
        app.MapPost("/rag", (RagRequest body, VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings,
                             IServiceProvider services, IConfiguration config) => AnswerAsync(body, store, embeddings, services, config));

    // Step 17 (Session 13) calls this directly to score the assistant on a test set.
    public static async Task<RagResult> AnswerAsync(RagRequest body, VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings,
                                                    IServiceProvider services, IConfiguration config)
    {
        var lane = body.Lane ?? "local";
        var chat = services.GetRequiredKeyedService<IChatClient>(lane);              // step 8's two clients
        var model = lane == "local" ? body.Model ?? config["AI:Ollama:Model"]! : config["AI:OpenAI:Model"]!;
        var options = new ChatOptions { ModelId = model, Temperature = 0 };

        // ── mode "alone": no retrieval. Whatever the model says comes from its training data (or nowhere) ──
        if (body.Mode == "alone")
        {
            List<ChatMessage> plain = [new(ChatRole.System, AloneRules), new(ChatRole.User, body.Question)];
            var clock0 = Stopwatch.StartNew();
            var reply0 = await chat.GetResponseAsync(plain, options);
            return new RagResult(body.Question, "alone", model, reply0.Text, [], [], true, 0, clock0.ElapsedMilliseconds,
                                 reply0.Usage?.InputTokenCount ?? 0, reply0.Usage?.OutputTokenCount ?? 0, Show(plain));
        }

        // ── 1 · RETRIEVE: exactly what /search does ──
        var clock = Stopwatch.StartNew();
        var collection = store.GetCollection<int, HelpArticle>("help_articles");
        await VectorSearch.StoreOnce(collection, embeddings, config["AI:Embeddings:DocumentPrefix"]);
        var queryVector = await embeddings.GenerateVectorAsync(body.Question);
        List<VectorHit> found = [];
        await foreach (var hit in collection.SearchAsync(queryVector, top: 3))
            found.Add(new(hit.Record.Id, hit.Record.Title, hit.Record.Text, Math.Round(hit.Score ?? 0, 3)));
        var retrieveMs = clock.ElapsedMilliseconds;

        // ── 2 · FILTER: vector search always returns 3 rows, even for nonsense. The cut-off is our "no match" ──
        var minScore = body.MinScore ?? config.GetValue<double>("Rag:MinScore");
        var used = found.Where(h => h.Score >= minScore).ToList();
        var dropped = found.Except(used).ToList();
        if (used.Count == 0)
            return new RagResult(body.Question, "rag", model, NotFound, used, dropped, false, retrieveMs, 0, 0, 0, "");

        // ── 3 · AUGMENT: the articles go INTO the prompt. The model never sees the database ──
        var context = new StringBuilder();
        foreach (var a in used)
            context.AppendLine($"[{a.Id}] {a.Title}: {a.Text}");
        List<ChatMessage> messages =
        [
            new(ChatRole.System, RagRules),
            new(ChatRole.User, $"Help-centre articles:\n{context}\nCustomer question: {body.Question}"),
        ];

        // ── 4 · GENERATE: an ordinary chat call, like step 3 ──
        clock.Restart();
        var reply = await chat.GetResponseAsync(messages, options);
        return new RagResult(body.Question, "rag", model, reply.Text, used, dropped, true, retrieveMs, clock.ElapsedMilliseconds,
                             reply.Usage?.InputTokenCount ?? 0, reply.Usage?.OutputTokenCount ?? 0, Show(messages));
    }

    // The rules that make it "grounded": only these articles, cite them, admit when they don't say.
    const string RagRules = """
        You are the support assistant for a food delivery app.
        Answer the customer's question using ONLY the help-centre articles in the message.
        After each fact, cite the article number in square brackets, like [4].
        If the articles do not contain the answer, reply exactly: "I don't know. Please contact a support agent."
        Do not use any other knowledge. Do not promise anything the articles don't say. Two or three sentences.
        """;

    const string AloneRules = """
        You are the support assistant for a food delivery app. Answer the customer's question. Two or three sentences.
        """;

    const string NotFound = "I couldn't find this in our help centre. Please contact a support agent.";

    static string Show(List<ChatMessage> messages) =>
        string.Join("\n\n", messages.Select(m => $"── {m.Role} ──\n{m.Text}"));
}

public sealed record RagRequest(string Question, string? Mode, string? Lane, string? Model, double? MinScore);

public sealed record RagResult(string Question, string Mode, string Model, string Answer,
                               List<VectorHit> Sources, List<VectorHit> Dropped, bool ModelCalled,
                               long RetrieveMs, long AnswerMs, long InputTokens, long OutputTokens, string PromptSent);
