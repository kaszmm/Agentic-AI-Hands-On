// ★ The C# object we want, and the same shape as a JSON Schema the API can enforce (step 3).
using System.Text.Json.Nodes;

public sealed record TicketTriage(
    Category Category,
    Severity Severity,
    string Summary,
    string NextAction,
    bool NeedsHuman);

public enum Category { Order, Payment, Account, Other }

public enum Severity { Low, Medium, High, Urgent }

public static class TriageSchema
{
    /// <summary>Same fields as the record. enum = allowed values; additionalProperties false = no surprise fields.</summary>
    public static readonly JsonNode Json = JsonNode.Parse("""
        {
          "type": "object",
          "properties": {
            "category":    { "type": "string", "enum": ["order", "payment", "account", "other"] },
            "severity":    { "type": "string", "enum": ["low", "medium", "high", "urgent"] },
            "summary":     { "type": "string" },
            "next_action": { "type": "string" },
            "needs_human": { "type": "boolean" }
          },
          "required": ["category", "severity", "summary", "next_action", "needs_human"],
          "additionalProperties": false
        }
        """)!;
}
