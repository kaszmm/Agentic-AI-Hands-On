// Session 3 live demo: a support API for a food delivery app that talks to the model only through IChatClient.
//   Rider: run "support API · appsettings.json" (the file picks OpenAI or Ollama), then open Steps.http
//   and click ▶ next to each step, or use the tabs on the support-desk page at http://localhost:5080
// What to look at: this file (the story), AiProvider.cs (step 2), Prompts.cs (steps 3–5),
// TicketTriage.cs (step 4, the same file as Session 2), Strict.cs (step 4B), CallLogger.cs (step 7).
// Helpers/ is plumbing: request/response records, readable JSON, friendly errors.
using Microsoft.Extensions.AI;

Env.Load();
var builder = WebApplication.CreateBuilder(args);

builder.AddDemoPlumbing();

// ── Step 2 · register the model once, like any other service ───────────────
builder.Services.AddChatClient(AiProvider.Create(builder.Configuration))
    .Use(inner => new CallLogger(inner));            // step 7: our own middleware logs every real call

// ── Step 7 · a second client for FAQ questions, with a cache in front ──────
builder.Services.AddDistributedMemoryCache();

builder.Services.AddKeyedChatClient("faq", AiProvider.Create(builder.Configuration))
    .UseDistributedCache()                           // same question again → answer from memory, no call
    .Use(inner => new CallLogger(inner));

// ── Step 8 (Session 4) · BOTH providers at once, for the cloud-vs-local comparison ──
// A factory, so a missing OpenAI key only fails the cloud lane, not the whole app.
builder.Services.AddKeyedChatClient("cloud", sp => AiProvider.Create(builder.Configuration, "OpenAI"))
    .Use(inner => new CallLogger(inner));
builder.Services.AddKeyedChatClient("local", sp => AiProvider.Create(builder.Configuration, "Ollama"))
    .Use(inner => new CallLogger(inner));

// ── Step 9 (Session 5) · an embedding model + a vector store for the help centre (VectorSearch.cs) ──
builder.AddHelpCentreSearch();

var app = builder.Build();
app.UseDemoPlumbing();

// ── Step 1 · one question, one line ────────────────────────────────────────
app.MapPost("/ask", async (QuestionRequest body, IChatClient chat) =>
{
    var response = await chat.GetResponseAsync(body.Question);   // ← all of Session 1's HttpClient code
    return AnswerResponse.From(response);
});

// ── Step 2 · which model is behind the interface? The endpoint doesn't know or care ──
app.MapGet("/info", (IChatClient chat) => chat.GetService<ChatClientMetadata>());

// ── Step 3 · the support assistant: instructions + options ─────────────────
app.MapPost("/support", async (QuestionRequest body, IChatClient chat) =>
{
    List<ChatMessage> messages =
    [
        new(ChatRole.System, Prompts.SupportAssistant),
        new(ChatRole.User, body.Question),
    ];
    var response = await chat.GetResponseAsync(messages, Prompts.SupportOptions());
    return AnswerResponse.From(response);
});

// ── Step 4A · ticket in, C# object out: the one line everyone writes ───────
app.MapPost("/triage/one-line", async (TicketRequest body, IChatClient chat) =>
{
    var response = await chat.GetResponseAsync<TicketTriage>(TriageMessages(body), new ChatOptions { Temperature = 0 });
    TicketTriage triage = response.Result;           // the JSON Schema was built from the record

    return new TriageResponse(triage, Decide(triage), response.Text);
});

// ── Step 4B · the same line with Session 2's two rules: strict schema, strict parsing ──
app.MapPost("/triage", async (TicketRequest body, IChatClient chat) =>
{
    var response = await chat.GetResponseAsync<TicketTriage>(TriageMessages(body), Strict.Parsing, Strict.Schema());
    if (!response.TryGetResult(out var triage))      // a bad reply is now an error we can see, not a wrong object
        return Results.UnprocessableEntity(new { error = "The reply didn't fit TicketTriage, so nothing was decided.", raw = response.Text });

    return Results.Ok(new TriageResponse(triage, Decide(triage), response.Text));
});

// ── Step 5 · memory is the client's job ────────────────────────────────────
app.MapPost("/chat", async (ChatRequest body, IChatClient chat) =>
{
    var response = await chat.GetResponseAsync(Conversation(body), Prompts.SupportOptions());
    return AnswerResponse.From(response);
});

// ── Step 6 · streaming: send each piece the moment it arrives ──────────────
app.MapPost("/chat/stream", async (ChatRequest body, IChatClient chat, HttpResponse http) =>
{
    http.ContentType = "text/plain; charset=utf-8";
    await foreach (var update in chat.GetStreamingResponseAsync(Conversation(body), Prompts.SupportOptions()))
    {
        await http.WriteAsync(update.Text);
        await http.Body.FlushAsync();
    }
});

// ── Step 7 · FAQ answers through the cached client ─────────────────────────
app.MapPost("/faq", async (QuestionRequest body, [FromKeyedServices("faq")] IChatClient faq) =>
{
    List<ChatMessage> messages =
    [
        new(ChatRole.System, Prompts.SupportAssistant),
        new(ChatRole.User, body.Question),
    ];
    var response = await faq.GetResponseAsync(messages, Prompts.SupportOptions());
    return AnswerResponse.From(response);
});

// ── Step 8 (Session 4) · cloud vs local: the same tests through both clients (Compare.cs) ──
app.MapCompare();

// ── Step 9 (Session 5) · embeddings and vector search over the help centre (VectorSearch.cs) ──
app.MapVectorSearch();

app.Run();

// The model remembers nothing between calls. To "remember", we send the earlier turns every time.
static List<ChatMessage> Conversation(ChatRequest body)
{
    List<ChatMessage> messages = [new(ChatRole.System, Prompts.SupportAssistant)];
    foreach (var turn in body.History ?? [])
        messages.Add(turn.ToChatMessage());
    messages.Add(new(ChatRole.User, body.Question));
    return messages;
}

static List<ChatMessage> TriageMessages(TicketRequest body) =>
[
    new(ChatRole.System, Prompts.TriageV3),
    new(ChatRole.User, Prompts.Ticket(body.Ticket)),
];

// The model suggests, our code decides (Session 2, step 7): high or urgent always reaches a person,
// even when the model says no human is needed.
static string Decide(TicketTriage triage)
{
    if (triage.Severity >= Severity.High)
        return "page the on-call agent now";
    if (triage.NeedsHuman)
        return "put it in the agents' queue";
    return "send the matching help-centre article";
}
