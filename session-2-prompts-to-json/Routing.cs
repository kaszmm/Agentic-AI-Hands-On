// ★ Step 6's made-up task: route a ticket to a coloured queue with a priority, following THE RULEBOOK.
// The rules are invented on purpose: nobody (and no model) can guess them from common sense.
using System.Text.RegularExpressions;
using System.Text.Json.Nodes;

public sealed record Routing(Queue Queue, Priority Priority);

public enum Queue { Red, Blue, Green, Yellow }
public enum Priority { P1, P2, P3 }

public static class RoutingSchema
{
    public static readonly JsonNode Json = JsonNode.Parse("""
        {
          "type": "object",
          "properties": {
            "queue":    { "type": "string", "enum": ["red", "blue", "green", "yellow"] },
            "priority": { "type": "string", "enum": ["p1", "p2", "p3"] }
          },
          "required": ["queue", "priority"],
          "additionalProperties": false
        }
        """)!;
}

/// <summary>Step 6C: the priority rules are exact checks ("has an !", "mentions a time"), so C# does them, not the model.
/// Same rules as the rulebook in Prompts.cs, in the same order (the first one that matches wins).</summary>
public static class PriorityRule
{
    public static Priority Of(string ticket)
    {
        if (ticket.Contains('!'))
            return Priority.P1;
        if (Regex.IsMatch(ticket, @"\b(minutes?|hours?|yesterday|tonight|ago)\b", RegexOptions.IgnoreCase))
            return Priority.P2;
        return Priority.P3;
    }
}
