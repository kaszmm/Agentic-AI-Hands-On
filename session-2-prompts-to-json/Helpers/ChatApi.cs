// Plumbing: the same raw HttpClient call as Session 1, wrapped so each demo step is one line.
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

public sealed record Message(string Role, string Content);

public sealed record ChatReply(string Content, int InputTokens, int OutputTokens);

public sealed class ChatApi(Settings settings)
{
    readonly HttpClient _http = CreateHttpClientWithApiKey(settings.ApiKey);

    /// <summary>POSTs the messages to /chat/completions. With a JSON Schema, the API must reply in exactly that shape.</summary>
    public async Task<ChatReply> SendAsync(IEnumerable<Message> messages, double temperature, JsonNode? jsonSchema = null)
    {
        var request = new Dictionary<string, object?>
        {
            ["model"] = settings.Model,
            ["temperature"] = temperature,
            ["messages"] = messages,
        };
        if (jsonSchema is not null)
            request["response_format"] = StructuredOutputFormat(jsonSchema);

        var response = await _http.PostAsJsonAsync($"{settings.BaseUrl}/chat/completions", request);
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
            Show.Stop($"The call failed: {(int)response.StatusCode} {response.StatusCode}\n{body}");

        return ReadReply(body);
    }

    /// <summary>The "structured outputs" switch: name the schema and ask the API to enforce it strictly.</summary>
    static object StructuredOutputFormat(JsonNode jsonSchema) => new
    {
        type = "json_schema",
        json_schema = new { name = "ticket_triage", strict = true, schema = jsonSchema },
    };

    static ChatReply ReadReply(string body)
    {
        var json = JsonNode.Parse(body)!;
        var content = json["choices"]![0]!["message"]!["content"]!.GetValue<string>();
        var usage = json["usage"]!;
        return new ChatReply(content, usage["prompt_tokens"]!.GetValue<int>(), usage["completion_tokens"]!.GetValue<int>());
    }

    static HttpClient CreateHttpClientWithApiKey(string? apiKey)
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return http;
    }
}
