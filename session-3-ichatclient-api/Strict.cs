// ★ Step 4B: the two settings GetResponseAsync<T>() leaves off by default. Both are Session 2 lessons.
using System.Text.Json;
using Microsoft.Extensions.AI;

public static class Strict
{
    /// <summary>Strict schema: ask the API to ENFORCE the shape, not just read it as a hint.
    /// Without it, OpenAI sometimes wraps the answer in {"type":"object","properties":{…}}.
    /// "strict" is OpenAI's setting; Ollama already enforces the schema and ignores it.</summary>
    public static ChatOptions Schema() => new()
    {
        Temperature = 0,
        AdditionalProperties = new() { ["strict"] = true },
    };

    /// <summary>Strict parsing: a missing field or a null where the record says "not null" is an error,
    /// not a silent default (Order / Low / null). Same rules as Session 2's TriageJson.</summary>
    public static readonly JsonSerializerOptions Parsing = new(AIJsonUtilities.DefaultOptions)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };
}
