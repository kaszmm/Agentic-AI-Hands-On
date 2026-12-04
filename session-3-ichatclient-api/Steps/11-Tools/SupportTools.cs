// ★ Step 11 (Session 7): the C# methods the model may call. Plain C#, nothing AI about them.
// The [Description] text is what the model reads to decide WHEN to call a tool and WHAT to pass.
using System.ComponentModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

public sealed class SupportTools(VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings, IConfiguration config)
{
    // Every call our C# actually ran, in order. The endpoint shows it as the "tool log".
    public List<ToolRun> Log { get; } = [];

    // ── Tool 1 · a stub: four fake orders. Swap the dictionary for your real database later ──
    [Description("Gets the live status of ONE customer order: where it is, the rider, and the time it will arrive. Needs the order number.")]
    public string GetOrderStatus([Description("The order number, for example 1001")] int orderId)
    {
        var result = Orders.TryGetValue(orderId, out var status) ? status : $"No order with number {orderId}.";
        Log.Add(new(nameof(GetOrderStatus), $"orderId: {orderId}", result));
        return result;
    }

    // ── Tool 2 · real: step 9's vector search, now something the model can choose to use ──
    [Description("Searches the help centre for our policies: refunds, missing items, late or cold food, vouchers, payments, accounts.")]
    public async Task<string> SearchHelpCentre([Description("What to look up, in a few words")] string query)
    {
        var collection = store.GetCollection<int, HelpArticle>("help_articles");
        await VectorSearch.StoreOnce(collection, embeddings, config["AI:Embeddings:DocumentPrefix"]);
        var vector = await embeddings.GenerateVectorAsync(config["AI:Embeddings:QueryPrefix"] + query);

        var minScore = config.GetValue<double>("Rag:MinScore");                      // step 10's cut-off
        List<string> found = [];
        await foreach (var hit in collection.SearchAsync(vector, top: 2))
            if (hit.Score >= minScore)
                found.Add($"[{hit.Record.Id}] {hit.Record.Title}: {hit.Record.Text}");

        var result = found.Count > 0 ? string.Join("\n", found) : "No help-centre article matches that.";
        Log.Add(new(nameof(SearchHelpCentre), $"query: \"{query}\"", result));
        return result;
    }

    // C# method → AITool. AIFunctionFactory reads the name, the [Description]s and the parameter types,
    // and builds the JSON schema the model sees.
    public IList<AITool> AsTools() =>
    [
        AIFunctionFactory.Create(GetOrderStatus),
        AIFunctionFactory.Create(SearchHelpCentre),
    ];

    static readonly Dictionary<int, string> Orders = new()
    {
        [1001] = "Order 1001 (2 x Margherita, Pizza Roma): out for delivery. Rider Sam, about 12 minutes away.",
        [1002] = "Order 1002 (Chicken burger meal, Burger Barn): delivered at 19:42, left at the door.",
        [1003] = "Order 1003 (Pad thai, Thai Garden): cancelled by the restaurant at 18:05. Refund of 14.50 started.",
        [1004] = "Order 1004 (Sushi set, Tokyo Bites): the restaurant is preparing it. Arrives 20:30 to 20:45.",
    };
}

public sealed record ToolRun(string Tool, string Arguments, string Result);
