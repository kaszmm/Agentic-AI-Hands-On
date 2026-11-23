// Plumbing: "it worked once, does it work every time?" Sends the same prompt for every ticket we have
// and counts how many replies deserialize into a TicketTriage.

public sealed record ReliabilityResult(int Parsed, int Total, double InputTokens)
{
    public string Score => $"{Parsed}/{Total}";
}

public static class Reliability
{
    /// <summary>All 14 tickets: the 4 samples plus the 10 test-set tickets (or only the chosen one with --only-this-ticket).</summary>
    public static List<string> AllTickets(Settings settings)
    {
        if (settings.OnlyThisTicket)
            return [settings.ReadChosenTicket()];
        return
        [
            .. settings.TicketFiles.Select(f => File.ReadAllText(f).Trim()),
            .. TestSet.Load().Select(t => t.Ticket),
        ];
    }

    /// <summary>Runs one call per ticket, prints ✅ or ❌ as each reply comes back, then the total and the first failure.</summary>
    public static async Task<ReliabilityResult> CheckAsync(ChatApi chat, List<string> tickets, Func<string, Message[]> buildMessages, System.Text.Json.Nodes.JsonNode? schema, bool showRaw)
    {
        Console.WriteLine();
        var which = $"all {tickets.Count} tickets";
        if (tickets.Count == 1)
            which = "the chosen ticket";
        Console.Write($"  Same prompt on {which}:  ");
        var parsed = 0;
        string? firstFailure = null;
        List<int> tokens = [];
        List<string> rawReplies = [];
        foreach (var ticket in tickets)
        {
            var reply = await chat.SendAsync(buildMessages(ticket), temperature: 0.2, schema);
            tokens.Add(reply.InputTokens);
            rawReplies.Add(reply.Content);
            var (triage, _) = TriageJson.TryParse(reply.Content);
            if (triage is not null)
            {
                parsed++;
                Console.Write("✅");
            }
            else
            {
                firstFailure ??= reply.Content;
                Console.Write("❌");
            }
        }
        Console.WriteLine($"   {parsed}/{tickets.Count} parsed");

        if (showRaw)
        {
            for (var i = 0; i < rawReplies.Count; i++)
                Show.Raw($"ticket {i + 1,2} sent", rawReplies[i]);
        }
        else if (firstFailure is not null)
            Show.Dim($"  First failure, as the model sent it:\n  {Shorten(firstFailure)}");

        return new ReliabilityResult(parsed, tickets.Count, tokens.Average());
    }

    static string Shorten(string reply)
    {
        var oneLine = reply.Replace("\n", " ⏎ ");
        if (oneLine.Length <= 90)
            return oneLine;
        return oneLine[..90] + " …";
    }
}
