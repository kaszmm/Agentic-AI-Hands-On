// ★ Step 12 (Session 8): start an existing MCP server and keep one connection to it.
// The servers are listed in appsettings.json ("Mcp:Servers"): a command line, nothing else.
//   notion      Notion's own MCP server: your Notion pages, through an integration token (NOTION_TOKEN)
//   everything  the official test server: a bit of every MCP feature (tools, resources, prompts)
// "stdio" transport: we start the server as a child process and talk JSON-RPC over its stdin/stdout.
using ModelContextProtocol.Client;

public sealed class McpServers(IConfiguration config, IHostEnvironment env) : IAsyncDisposable
{
    readonly Dictionary<string, Task<McpClient>> clients = [];
    readonly Lock gate = new();

    static readonly string[] SafeVariables =
        ["PATH", "PATHEXT", "SystemRoot", "ComSpec", "TEMP", "TMP", "APPDATA", "LOCALAPPDATA", "USERPROFILE", "HOME", "HOMEDRIVE", "HOMEPATH"];

    public IEnumerable<string> Names => config.GetSection("Mcp:Servers").GetChildren().Select(s => s.Key);

    // First call starts the server (npx downloads it once, ~10–30 s); after that the same connection is reused.
    public Task<McpClient> GetAsync(string name)
    {
        lock (gate)
        {
            if (!clients.TryGetValue(name, out var client) || client.IsFaulted)   // failed last time? try again
                clients[name] = client = ConnectAsync(name);
            return client;
        }
    }

    async Task<McpClient> ConnectAsync(string name)
    {
        var section = config.GetSection($"Mcp:Servers:{name}");
        if (!section.Exists())
            throw new InvalidOperationException($"No MCP server '{name}' in appsettings.json. Try: {string.Join(", ", Names)}.");

        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = name,
            Command = section["Command"]!,                                 // "npx": the server is someone else's program
            Arguments = section.GetSection("Arguments").Get<string[]>() ?? [],
            WorkingDirectory = env.ContentRootPath,
            // A child process inherits ALL our environment variables, including OPENAI_API_KEY from .env.
            // The "everything" server has a get-env tool that returns them. Measured: it showed our key.
            // So: inherit nothing, then pass an ALLOW-list of the few variables npx needs to run,
            // plus the secrets THIS server needs ("Env" in appsettings.json): NOTION_TOKEN goes to notion only.
            InheritEnvironmentVariables = false,
            EnvironmentVariables = SafeVariables.Concat(section.GetSection("Env").Get<string[]>() ?? [])
                                                .ToDictionary(v => v, Environment.GetEnvironmentVariable),
        });
        return await McpClient.CreateAsync(transport);                      // starts it + the "initialize" handshake
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients.Values)
            if (client.IsCompletedSuccessfully)
                await client.Result.DisposeAsync();                         // stops the child process
    }
}
