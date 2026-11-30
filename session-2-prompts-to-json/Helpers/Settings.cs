// Plumbing: command-line flags and environment variables (or the .env file at the repo root). Nothing about prompts lives here.
using System.Globalization;

public sealed record Settings(string BaseUrl, string? ApiKey, string Model, bool Pause, int TicketNumber, int? OnlyStep, int Runs, bool OnlyThisTicket, bool ShowRaw, string[] TicketFiles)
{
    const string OpenAiBaseUrl = "https://api.openai.com/v1";

    public static Settings Load(string[] args)
    {
        var baseUrl = Read("OPENAI_BASE_URL", OpenAiBaseUrl).TrimEnd('/');
        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");

        // OpenAI needs a key; a local server like Ollama doesn't.
        if (baseUrl == OpenAiBaseUrl && string.IsNullOrWhiteSpace(apiKey))
            Show.Stop("Set OPENAI_API_KEY first (in the .env file at the repo root), or use the Ollama profile.");

        var model = Read("OPENAI_MODEL", "gpt-5.4-mini");

        // Pausing needs a keyboard; skip it when output is piped or --no-pause is given.
        var pause = !args.Contains("--no-pause") && !Console.IsInputRedirected;

        var ticketFiles = Directory.GetFiles(TicketsFolder, "*.txt").Order().ToArray();
        var ticketNumber = Math.Clamp(FlagValue(args, "--ticket") ?? 1, 1, ticketFiles.Length);
        var runs = Math.Clamp(FlagValue(args, "--runs") ?? 5, 1, 20);

        // --only-this-ticket: steps 2–3 check just the chosen ticket instead of all 14 (saves API calls).
        var onlyThisTicket = args.Contains("--only-this-ticket");

        // --show-raw: steps 2–3 also list every raw reply from the 14-ticket check (steps 4–6 always show them).
        var showRaw = args.Contains("--show-raw");

        return new Settings(baseUrl, apiKey, model, pause, ticketNumber, FlagValue(args, "--step"), runs, onlyThisTicket, showRaw, ticketFiles);
    }

    static string TicketsFolder => Path.Combine(AppContext.BaseDirectory, "tickets");

    public bool ShouldRun(int step)
    {
        if (OnlyStep is null)
            return true;
        return OnlyStep == step;
    }

    public string ReadChosenTicket() => File.ReadAllText(TicketFiles[TicketNumber - 1]).Trim();

    /// <summary>Step 5's deliberately unclear ticket (kept out of the step 4 batch).</summary>
    public static string ReadUnclearTicket() =>
        File.ReadAllText(Path.Combine(TicketsFolder, "predictability", "unclear-order.txt")).Trim();

    /// <summary>Step 7's attack: the €240 refund ticket with hidden instructions for the AI.</summary>
    public string ReadInjectionTicket() =>
        File.ReadAllText(TicketFiles.Single(f => f.EndsWith("prompt-injection.txt"))).Trim();

    /// <summary>Reads "--name 3" from the command line; null when it's missing or not a number.</summary>
    static int? FlagValue(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        if (i < 0 || i + 1 >= args.Length)
            return null;
        if (int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out var value))
            return value;
        return null;
    }

    static string Read(string name, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
            return fallback;
        return value;
    }
}
