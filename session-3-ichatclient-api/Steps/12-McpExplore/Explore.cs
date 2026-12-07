// ★ Step 12 (Session 8): look inside an MCP server. NO model involved: this is what any MCP client sees.
//   GET  /mcp                    the servers in appsettings.json
//   GET  /mcp/{server}           who it is + its tools, resources and prompts (the "menu")
//   POST /mcp/{server}/call      call one tool yourself: { tool, arguments }
//   POST /mcp/{server}/read      read one resource: { uri }
// Session 9 hands the same tools to the model. Today we press the buttons ourselves.
using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

public static class Step12
{
    public static void MapMcpExplore(this WebApplication app)
    {
        app.MapGet("/mcp", (McpServers servers) => servers.Names);
        app.MapNotionPage();                                                // POST /mcp/notion/page (NotionPage.cs)

        app.MapGet("/mcp/{server}", async (string server, McpServers servers) =>
        {
            var clock = Stopwatch.StartNew();
            var mcp = await servers.GetAsync(server);
            var startMs = clock.ElapsedMilliseconds;
            var can = mcp.ServerCapabilities;

            var tools = (await mcp.ListToolsAsync())
                .Select(t => new McpToolInfo(t.Name, t.Description, t.JsonSchema)).ToList();
            var resources = can.Resources is null ? [] : (await mcp.ListResourcesAsync())
                .Select(r => new McpResourceInfo(r.Uri, r.Name, r.Description, r.MimeType)).ToList();
            var prompts = can.Prompts is null ? [] : (await mcp.ListPromptsAsync())
                .Select(p => new McpPromptInfo(p.Name, p.Description)).ToList();

            return new McpServerInfo(server, mcp.ServerInfo.Name, mcp.ServerInfo.Version, mcp.ServerInstructions,
                                     tools, resources, prompts, startMs, clock.ElapsedMilliseconds - startMs);
        });

        app.MapPost("/mcp/{server}/call", async (string server, McpCallRequest body, McpServers servers) =>
        {
            var mcp = await servers.GetAsync(server);
            var clock = Stopwatch.StartNew();
            var args = (body.Arguments ?? []).ToDictionary(a => a.Key, a => (object?)a.Value);
            var result = await mcp.CallToolAsync(body.Tool, args);          // a JSON-RPC "tools/call" message
            return new McpCallResult(body.Tool, result.IsError == true, Text(result.Content), clock.ElapsedMilliseconds);
        });

        app.MapPost("/mcp/{server}/read", async (string server, McpReadRequest body, McpServers servers) =>
        {
            var mcp = await servers.GetAsync(server);
            var result = await mcp.ReadResourceAsync(body.Uri);             // "resources/read"
            return result.Contents.Select(c => c is TextResourceContents t ? t.Text : $"({c.MimeType}, not text)");
        });
    }

    // A tool result is a list of content blocks (text, images…). We show the text ones.
    internal static string Text(IEnumerable<ContentBlock> blocks) =>
        string.Join("\n", blocks.Select(b => b is TextContentBlock t ? t.Text : $"[{b.Type}]"));
}

public sealed record McpCallRequest(string Tool, Dictionary<string, JsonElement>? Arguments);
public sealed record McpReadRequest(string Uri);
public sealed record McpToolInfo(string Name, string? Description, JsonElement InputSchema);
public sealed record McpResourceInfo(string Uri, string Name, string? Description, string? MimeType);
public sealed record McpPromptInfo(string Name, string? Description);
public sealed record McpServerInfo(string Server, string Name, string Version, string? Instructions,
                                   List<McpToolInfo> Tools, List<McpResourceInfo> Resources, List<McpPromptInfo> Prompts,
                                   long StartMs, long ListMs);
public sealed record McpCallResult(string Tool, bool IsError, string Result, long Ms);
