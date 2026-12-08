// ★ Step 12 (Session 8): write a page into YOUR Notion, through Notion's MCP server. Still no model.
//   POST /mcp/notion/page   { title, text }
// Two ordinary MCP tool calls ("tools/call" messages), through the connection McpServers.cs keeps open:
//   1 API-post-search   which pages may we see? Only the ones you shared with the integration
//   2 API-post-page     a new page under that page: your title, one paragraph per line of text
// Setup (once): notion.so/my-integrations → New integration → copy the token into NOTION_TOKEN,
// then in Notion open one page → ••• → Connections → add the integration. That page is all it can see.
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

public static class Step12Notion
{
    public static void MapNotionPage(this WebApplication app) =>
        app.MapPost("/mcp/notion/page", async (NotionPageRequest body, McpServers servers) =>
        {
            var notion = await servers.GetAsync("notion");
            List<NotionStep> steps = [];

            // ── 1 · Where may we write? Search returns only the pages shared with our integration ──
            var search = await Call(notion, "API-post-search", new JsonObject
            {
                ["filter"] = new JsonObject { ["property"] = "object", ["value"] = "page" },
            }, steps);
            if (search is null)
                return Failed(steps);

            var pages = search["results"]?.AsArray().OfType<JsonObject>().ToList() ?? [];
            var ids = pages.Select(p => (string?)p["id"]).ToHashSet();
            // The page you shared, not one we created under it earlier (those show up in search too)
            var parent = pages.FirstOrDefault(p => !ids.Contains((string?)p["parent"]?["page_id"]));
            if (parent is null)
                return Failed(steps, "No page is shared with the integration yet. In Notion: open a page → ••• → Connections → add your integration.");

            // ── 2 · Create the page: a title, and one paragraph block per line of text ──
            var paragraphs = new JsonArray();
            foreach (var line in body.Text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                paragraphs.Add(new JsonObject { ["paragraph"] = new JsonObject { ["rich_text"] = RichText(line) } });

            var created = await Call(notion, "API-post-page", new JsonObject
            {
                ["parent"] = new JsonObject { ["page_id"] = (string?)parent["id"] },
                ["properties"] = new JsonObject { ["title"] = RichText(body.Title) },
                ["children"] = paragraphs,
            }, steps);
            if (created is null)
                return Failed(steps);

            return Results.Ok(new NotionPageResult(true, $"Created \"{body.Title}\" inside \"{TitleOf(parent)}\".",
                                                   (string?)created["url"], steps));
        });

    // One MCP tool call. Notion's server answers with the Notion API's JSON as text.
    static async Task<JsonObject?> Call(McpClient notion, string tool, JsonObject arguments, List<NotionStep> steps)
    {
        var args = arguments.ToDictionary(a => a.Key, a => (object?)JsonSerializer.Deserialize<JsonElement>(a.Value!.ToJsonString()));
        var result = await notion.CallToolAsync(tool, args);                // the JSON-RPC "tools/call" message
        var text = Text(result.Content);
        var json = TryParse(text);
        var failed = result.IsError == true || (string?)json?["object"] == "error";
        steps.Add(new(tool, arguments.ToJsonString(Readable), failed ? text : Cut(text, 600), failed));
        return failed ? null : json;
    }

    static IResult Failed(List<NotionStep> steps, string? message = null)
    {
        var last = steps.LastOrDefault()?.Result ?? "";
        message ??= last.Contains("401") || last.Contains("unauthorized", StringComparison.OrdinalIgnoreCase)
            ? "Notion said the token is missing or wrong. Set NOTION_TOKEN (see the README), then restart the API."
            : "Notion refused the call: see the step below.";
        return Results.BadRequest(new NotionPageResult(false, message, null, steps));
    }

    // A tool's reply is a list of content blocks (text, images…). Notion puts its API's JSON in one text block.
    static string Text(IEnumerable<ContentBlock> blocks) =>
        string.Join("\n", blocks.Select(b => b is TextContentBlock t ? t.Text : $"[{b.Type}]"));

    static JsonArray RichText(string text) => [new JsonObject { ["text"] = new JsonObject { ["content"] = text } }];

    static string TitleOf(JsonObject page) =>
        page["properties"]?["title"]?["title"]?.AsArray().FirstOrDefault()?["plain_text"]?.GetValue<string>() ?? "(untitled)";

    static JsonObject? TryParse(string text) { try { return JsonNode.Parse(text) as JsonObject; } catch (JsonException) { return null; } }

    static string Cut(string s, int max) => s.Length <= max ? s : s[..max] + "…";

    static readonly JsonSerializerOptions Readable = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}

public sealed record NotionPageRequest(string Title, string Text);
public sealed record NotionStep(string Tool, string Arguments, string Result, bool Failed);
public sealed record NotionPageResult(bool Ok, string Message, string? Url, List<NotionStep> Steps);
