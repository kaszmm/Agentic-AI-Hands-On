// Session 1 live demo: an LLM is just an HTTP call.
//   dotnet run                       default question (T=0.8)
//   TEMPERATURE=1.5 dotnet run       run 3 times: different names
//   TEMPERATURE=0 dotnet run         nearly the same answer every time
//   dotnet run -- "your question"    ask your own question
// In Rider: pick a profile (Default / Creative / Predictable / Ollama).
// Settings, the raw HTTP plumbing and printing live in Helpers.cs; the key comes from the .env file at the repo root.
Env.Load();
Show.FriendlyErrors();
var settings = Settings.Load(args);

// The "torn-off script": a system instruction plus the user's message.
var request = new
{
    model = settings.Model,
    temperature = settings.Temperature,
    messages = new[]
    {
        new { role = "system", content = "You are a helpful assistant for a food delivery app. Answer in one short sentence, plain text, no markdown." },
        new { role = "user", content = "What is the capital of India?" },
    },
};
Show.Request(settings.Url, request);

// ╔══════════════════════════════════════════════════════════════════╗
// ║  THE WHOLE TRICK: one HTTP POST. JSON goes in, JSON comes out.   ║
// ╚══════════════════════════════════════════════════════════════════╝
using var http = LlmHttp.CreateHttpClientWithApiKey(settings.ApiKey);
var (response, body) = await LlmHttp.PostRequestAsJsonAndReadReply(http, settings.Url, request);
// ════════════════════════════════════════════════════════════════════

var json = Show.Response(response, body);
Show.WhatWeNeeded(json);