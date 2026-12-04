// ★ Step 9 (Session 5): vector search over the help centre (HelpCentre.cs).
//   9A  POST /embed       text → numbers: what an embedding looks like
//   9B  POST /similarity  two sentences → one score: close in meaning = close in numbers
//   9C  POST /search      store the 10 articles once, then find the closest ones to a question,
//                         next to a plain keyword search so you can see what each one misses
// The store is Microsoft.Extensions.VectorData's VectorStore: in-memory or Postgres + pgvector, picked in
// appsettings.json ("VectorStore:Provider"). Same idea as step 2: the endpoints never know which one it is.
using System.Diagnostics;
using System.Numerics.Tensors;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using CommunityToolkit.VectorData.InMemory;
using CommunityToolkit.VectorData.PgVector;   // these two moved here from Microsoft.SemanticKernel.Connectors.* (Session 10)

public static class VectorSearch
{
    // ── Registration: an embedding generator and a vector store, each picked by configuration ──
    public static void AddHelpCentreSearch(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration;

        builder.Services.AddEmbeddingGenerator(_ => AiProvider.CreateEmbeddings(config));

        builder.Services.AddSingleton<VectorStore>(_ => config["VectorStore:Provider"] switch
        {
            "InMemory" => new InMemoryVectorStore(),                                        // lives in this process, gone on restart
            "Postgres" => new PostgresVectorStore(config.GetConnectionString("pgvector")!),  // a real table, survives restarts
            var other => throw new InvalidOperationException($"Unknown VectorStore:Provider '{other}'. Use InMemory or Postgres."),
        });
    }

    public static void MapVectorSearch(this WebApplication app)
    {
        // ── 9A · what an embedding looks like: a fixed-length list of numbers ──
        app.MapPost("/embed", async (TextRequest body, IEmbeddingGenerator<string, Embedding<float>> embeddings) =>
        {
            var clock = Stopwatch.StartNew();
            var vector = await embeddings.GenerateVectorAsync(body.Text);
            return new EmbedResult(body.Text, ModelOf(embeddings), vector.Length,
                vector.Span[..8].ToArray().Select(x => MathF.Round(x, 4)).ToArray(), clock.ElapsedMilliseconds);
        });

        // ── 9B · similarity: 1 = same direction (same meaning), around 0 = unrelated ──
        app.MapPost("/similarity", async (PairRequest body, IEmbeddingGenerator<string, Embedding<float>> embeddings) =>
        {
            var clock = Stopwatch.StartNew();
            var both = await embeddings.GenerateAsync([body.A, body.B]);                 // one call, two vectors
            var score = TensorPrimitives.CosineSimilarity(both[0].Vector.Span, both[1].Vector.Span);
            return new SimilarityResult(body.A, body.B, MathF.Round(score, 3),
                Words(body.A).Intersect(Words(body.B)).ToArray(), clock.ElapsedMilliseconds);
        });

        // ── 9C · search the help centre: vectors vs keywords, side by side ──
        app.MapPost("/search", async (SearchRequest body, VectorStore store,
                                      IEmbeddingGenerator<string, Embedding<float>> embeddings, IConfiguration config) =>
        {
            var collection = store.GetCollection<int, HelpArticle>("help_articles");
            var (storedNow, storeMs) = await StoreOnce(collection, embeddings, config["AI:Embeddings:DocumentPrefix"]);

            var clock = Stopwatch.StartNew();
            var queryVector = await embeddings.GenerateVectorAsync(config["AI:Embeddings:QueryPrefix"] + body.Query);         // the question becomes numbers too
            List<VectorHit> hits = [];
            await foreach (var hit in collection.SearchAsync(queryVector, top: body.Top ?? 3))   // nearest vectors first
                hits.Add(new(hit.Record.Id, hit.Record.Title, hit.Record.Text, Math.Round(hit.Score ?? 0, 3)));
            var searchMs = clock.ElapsedMilliseconds;

            return new SearchResult(body.Query, config["VectorStore:Provider"]!, ModelOf(embeddings),
                storedNow, storeMs, searchMs, hits, KeywordSearch(body.Query, body.Top ?? 3));
        });
    }

    // ── Ingest: embed every article and upsert it, once per app run ──
    // Upsert = insert or replace by key, so running it again (or restarting with Postgres) never makes duplicates.
    static readonly SemaphoreSlim Gate = new(1, 1);
    static bool stored;

    // internal: step 10 (Rag.cs) reuses it
    internal static async Task<(bool StoredNow, long Ms)> StoreOnce(VectorStoreCollection<int, HelpArticle> collection,
                                                           IEmbeddingGenerator<string, Embedding<float>> embeddings, string? prefix)
    {
        if (stored) return (false, 0);
        await Gate.WaitAsync();
        try
        {
            if (stored) return (false, 0);
            var clock = Stopwatch.StartNew();
            await collection.EnsureCollectionExistsAsync();                              // the table / index

            var vectors = await embeddings.GenerateAsync(HelpCentre.Articles.Select(a => $"{prefix}{a.Title}. {a.Text}"));
            for (var i = 0; i < HelpCentre.Articles.Length; i++)
                HelpCentre.Articles[i].Embedding = vectors[i].Vector;

            await collection.UpsertAsync(HelpCentre.Articles);
            stored = true;
            return (true, clock.ElapsedMilliseconds);
        }
        finally { Gate.Release(); }
    }

    // ── The old way, for comparison: count the question's words that appear in the article ──
    static List<KeywordHit> KeywordSearch(string query, int top)
    {
        var asked = Words(query);
        return HelpCentre.Articles
            .Select(a => new KeywordHit(a.Id, a.Title, asked.Intersect(Words($"{a.Title} {a.Text}")).ToArray()))
            .Where(h => h.MatchedWords.Length > 0)
            .OrderByDescending(h => h.MatchedWords.Length)
            .Take(top)
            .ToList();
    }

    static readonly HashSet<string> Stop =
        ["the", "and", "for", "you", "your", "my", "our", "are", "was", "with", "that", "this", "have", "has", "but", "not", "from", "can", "what", "how", "did", "does", "its", "it's", "any", "all", "get", "got"];

    static HashSet<string> Words(string text) =>
        text.ToLowerInvariant()
            .Split(text.Where(c => !char.IsLetterOrDigit(c) && c != '-' && c != '\'').Distinct().ToArray(), StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2 && !Stop.Contains(w))
            .ToHashSet();

    static string ModelOf(IEmbeddingGenerator<string, Embedding<float>> embeddings)
    {
        var info = embeddings.GetService<EmbeddingGeneratorMetadata>();
        return $"{info?.ProviderName} · {info?.DefaultModelId}";
    }
}

public sealed record TextRequest(string Text);
public sealed record PairRequest(string A, string B);
public sealed record SearchRequest(string Query, int? Top);

public sealed record EmbedResult(string Text, string Model, int Dimensions, float[] First8, long Ms);
public sealed record SimilarityResult(string A, string B, float Score, string[] SharedWords, long Ms);
public sealed record VectorHit(int Id, string Title, string Text, double Score);
public sealed record KeywordHit(int Id, string Title, string[] MatchedWords);
public sealed record SearchResult(string Query, string Store, string EmbeddingModel, bool StoredNow, long StoreMs, long SearchMs,
                                  List<VectorHit> Vector, List<KeywordHit> Keyword);
