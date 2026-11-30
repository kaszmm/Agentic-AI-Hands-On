// Plumbing: turning the model's JSON text into a TicketTriage or a Routing (snake_case names, enums as strings).
using System.Text.Json;
using System.Text.Json.Serialization;

public static class TriageJson
{
    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },

        // Strict: every field of the record must be present and non-null. Without these, .NET quietly fills a
        // missing "summary" with null and the reply would count as "parsed" although the model skipped fields.
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <summary>Step 2: nothing is guaranteed, so return the error instead of throwing.</summary>
    public static (TicketTriage? Result, string? Error) TryParse(string text)
    {
        try
        {
            var triage = JsonSerializer.Deserialize<TicketTriage>(text, Options);
            if (triage is null)
                return (null, "the JSON was empty");
            return (triage, null);
        }
        catch (JsonException ex)
        {
            return (null, ex.Message);
        }
    }

    /// <summary>Step 6: the routing answer. The schema guarantees the shape, so a failure stops the demo.</summary>
    public static Routing ParseRouting(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<Routing>(text, Options)!;
        }
        catch (JsonException ex)
        {
            Show.Stop($"Unexpected: the reply didn't match the schema ({ex.Message}).");
            return null;
        }
    }

    /// <summary>Step 3 onwards: the schema guarantees the shape, so a failure here is a real bug and stops the demo.</summary>
    public static TicketTriage Parse(string text)
    {
        var (triage, error) = TryParse(text);
        if (triage is null)
            Show.Stop($"Unexpected: the reply didn't match the schema ({error}).");
        return triage;
    }
}
