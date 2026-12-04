// Session 3 live demo, grown every session since: a support API for a food delivery app that talks
// to the model only through IChatClient.
//   Rider: run "support API · appsettings.json" (the file picks OpenAI or Ollama), then open Steps.http
//   and click ▶ next to each step, or use the tabs on the support-desk page at http://localhost:5080
// This file is the table of contents: what gets registered, then one line per step.
// Each step's code is in its own folder under Steps/ (01-Ask … 18-Tracing). Helpers/ is plumbing.
using Microsoft.Extensions.AI;

Env.Load();
var builder = WebApplication.CreateBuilder(args);

builder.AddDemoPlumbing();

// ── Step 18 (Session 14) · OpenTelemetry: traces for requests, model calls, tool calls, agent runs (Steps/18-Tracing) ──
builder.AddTracing();
var sensitive = builder.Configuration.GetValue<bool>("Tracing:SensitiveData");   // prompts + answers in the trace? demo only

// ── Step 2 · register the model once, like any other service (Steps/02-OneInterface/AiProvider.cs) ──
builder.Services.AddChatClient(AiProvider.Create(builder.Configuration))
    .UseOpenTelemetry(sourceName: Step18.Source, configure: o => o.EnableSensitiveData = sensitive)   // step 18
    .Use(inner => new CallLogger(inner));            // step 7: our own middleware logs every real call

// ── Step 7 · a second client for FAQ questions, with a cache in front ──────
builder.Services.AddDistributedMemoryCache();

builder.Services.AddKeyedChatClient("faq", AiProvider.Create(builder.Configuration))
    .UseDistributedCache()                           // same question again → answer from memory, no call
    .Use(inner => new CallLogger(inner));

// ── Step 8 (Session 4) · BOTH providers at once, for the cloud-vs-local comparison ──
// A factory, so a missing OpenAI key only fails the cloud lane, not the whole app.
builder.Services.AddKeyedChatClient("cloud", sp => AiProvider.Create(builder.Configuration, "OpenAI"))
    .UseOpenTelemetry(sourceName: Step18.Source, configure: o => o.EnableSensitiveData = sensitive)   // step 18
    .Use(inner => new CallLogger(inner));
builder.Services.AddKeyedChatClient("local", sp => AiProvider.Create(builder.Configuration, "Ollama"))
    .UseOpenTelemetry(sourceName: Step18.Source, configure: o => o.EnableSensitiveData = sensitive)   // step 18
    .Use(inner => new CallLogger(inner));

// ── Step 9 (Session 5) · an embedding model + a vector store for the help centre ──
builder.AddHelpCentreSearch();

// ── Step 12 (Session 8) · MCP servers from appsettings.json, started once and reused ──
builder.Services.AddSingleton<McpServers>();

// ── Step 13 (Session 9) · the orders table in Postgres (Steps/13-McpTools/OrdersDb.cs) ──
builder.Services.AddSingleton(Npgsql.NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("orders")!));
builder.Services.AddSingleton<OrdersDb>();

var app = builder.Build();
app.UseDemoPlumbing();
await OrdersDb.SeedAsync(app);      // creates the table + 4 orders on first start; only warns if the DB is down

// ── Milestone 1 · Session 3: one interface, any provider ──
app.MapAsk();            // step 1   POST /ask              Steps/01-Ask
app.MapModelInfo();      // step 2   GET  /info             Steps/02-OneInterface
app.MapSupport();        // step 3   POST /support          Steps/03-SupportAssistant
app.MapTriage();         // step 4   POST /triage[/one-line] Steps/04-Triage
app.MapChat();           // step 5   POST /chat             Steps/05-Memory
app.MapChatStream();     // step 6   POST /chat/stream      Steps/06-Streaming
app.MapFaq();            // step 7   POST /faq              Steps/07-Middleware

// ── Milestone 2 · Sessions 4–6: local models and RAG ──
app.MapCompare();        // step 8   POST /compare/{lane}   Steps/08-CloudVsLocal
app.MapVectorSearch();   // step 9   POST /embed /similarity /search   Steps/09-VectorSearch
app.MapRag();            // step 10  POST /rag              Steps/10-Rag

// ── Milestone 3 · Session 7: tools ──
app.MapTools();          // step 11  POST /tools            Steps/11-Tools

// ── Milestone 3 · Sessions 8–9: MCP ──
app.MapNotionPage();     // step 12  POST /mcp/notion/page  Steps/12-McpExplore
app.MapMcpChat();         // step 13  POST /mcp-chat         Steps/13-McpTools

// ── Milestone 4 · Session 10: agents ──
app.MapAgent();          // step 14  POST /agent            Steps/14-Agent
app.MapWriterReviewer();  // step 15  POST /review-reply      Steps/15-WriterReviewer
app.MapApproval();        // step 16  POST /approval, /approval/{id}/decide   Steps/16-HumanApproval
app.MapEvaluation();      // step 17  POST /eval              Steps/17-Evaluation
app.MapOutcomeEvaluation();   // step 17  POST /eval/outcome      Steps/17-Evaluation
app.MapTraces();          // step 18  GET /traces            Steps/18-Tracing

app.Run();
