// Plumbing for the Session 1 demo: settings, the raw HTTP call, and printing.
// Program.cs reads like a story; open this file to see exactly what each step does.
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>Demo settings from environment variables (or the .env file at the repo root), with sensible defaults.</summary>
public sealed record Settings(string Url, string? ApiKey, string Model, double Temperature, string Question)
{
    const string OpenAiBaseUrl = "https://api.openai.com/v1";
    const string DefaultQuestion = "Suggest one catchy name for a new food delivery feature that tells customers their order is two minutes away.";

    public static Settings Load(string[] args)
    {
        var baseUrl = Read("OPENAI_BASE_URL", OpenAiBaseUrl).TrimEnd('/');
        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");

        // OpenAI needs a key; a local server like Ollama doesn't.
        if (baseUrl == OpenAiBaseUrl && string.IsNullOrWhiteSpace(apiKey))
            Show.Stop("Set OPENAI_API_KEY first (in the .env file at the repo root), or use the Ollama profile.");

        var model = Read("OPENAI_MODEL", "gpt-5.4-mini");
        var temperature = double.Parse(Read("TEMPERATURE", "0.8"), CultureInfo.InvariantCulture);

        var question = DefaultQuestion;
        if (args.Length > 0)
            question = string.Join(' ', args);

        return new Settings($"{baseUrl}/chat/completions", apiKey, model, temperature, question);
    }

    static string Read(string name, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
            return fallback;
        return value;
    }
}

/// <summary>The only "AI" code in this demo: a normal HTTP client and one POST.</summary>
public static class LlmHttp
{
    /// <summary>An HttpClient that sends "Authorization: Bearer &lt;key&gt;" with every request.
    /// Local servers like Ollama ignore it, so a missing key is fine there.</summary>
    public static HttpClient CreateHttpClientWithApiKey(string? apiKey)
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return http;
    }

    /// <summary>Sends the request object as JSON to the chat endpoint and returns the response plus its raw JSON text.</summary>
    public static async Task<(HttpResponseMessage Response, string Body)> PostRequestAsJsonAndReadReply(HttpClient http, string url, object request)
    {
        var response = await http.PostAsJsonAsync(url, request);
        var body = await response.Content.ReadAsStringAsync();
        return (response, body);
    }
}

/// <summary>Console output for the demo: request, raw response, and the three fields that matter.</summary>
public static class Show
{
    static readonly JsonSerializerOptions Pretty = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep ' and é readable
    };

    /// <summary>Turns crashes (e.g. Ollama not running) into one readable line instead of a stack trace.</summary>
    public static void FriendlyErrors() =>
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Stop($"Something went wrong: {(e.ExceptionObject as Exception)?.Message}");

    public static void Request(string url, object request)
    {
        Console.WriteLine($"── REQUEST  POST {url} ──");
        Console.WriteLine(JsonSerializer.Serialize(request, Pretty));
    }

    /// <summary>Prints the raw response and returns it as JSON. Stops the demo if the call failed.</summary>
    public static JsonNode Response(HttpResponseMessage response, string body)
    {
        Console.WriteLine($"\n── RESPONSE  {(int)response.StatusCode} {response.StatusCode} ──");

        JsonNode? json;
        try
        {
            json = JsonNode.Parse(body);
        }
        catch (JsonException)
        {
            json = null;
        }

        if (json is null)
        {
            Console.WriteLine(body);
            Stop("The server didn't send JSON back.");
        }

        Console.WriteLine(json.ToJsonString(Pretty));
        if (!response.IsSuccessStatusCode)
            Stop("The call failed; the error is in the JSON above.");

        return json;
    }

    public static void WhatWeNeeded(JsonNode json)
    {
        var choice = json["choices"]![0]!;
        var usage = json["usage"]!;

        Console.WriteLine("\n── WHAT WE ACTUALLY NEEDED ──");
        Console.WriteLine($"answer:        {choice["message"]!["content"]}");
        Console.WriteLine($"finish_reason: {choice["finish_reason"]}   (\"stop\" = the model predicted the end token)");
        Console.WriteLine($"tokens:        {usage["prompt_tokens"]} in + {usage["completion_tokens"]} out = {usage["total_tokens"]}   (what you're billed for)");
    }

    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    public static void Stop(string message)
    {
        Console.Error.WriteLine($"\n{message}");
        Environment.Exit(1);
    }
}
