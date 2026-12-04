// ★ Step 18 (Session 14): see what the app is actually doing, not just its final answer. OpenTelemetry traces.
//   GET /traces          the last 15 traces (one per request), newest first, each a tree of spans
//   DELETE /traces       forget them
// A TRACE is one request from start to end. A SPAN is one timed piece of work inside it (an HTTP request, a model call,
// a tool call, an agent run), with a parent, a start, a duration and tags (model, tokens, status…).
// Three places produce spans, we only switch them on:
//   ASP.NET Core      "POST /agent" (the incoming request)
//   Microsoft.Extensions.AI  "chat gpt-5.4-mini" (each model call) and "execute_tool GetOrderStatus" (each tool call)
//                            → .UseOpenTelemetry() on the chat clients in Program.cs
//   Agent Framework   "invoke_agent SupportAgent" → agent.AsBuilder().UseOpenTelemetry() in steps 14–16
//   HttpClient        "POST" to Ollama / OpenAI underneath every model call
// Where they go: kept in memory for GET /traces (tab 18), and, if OTEL_EXPORTER_OTLP_ENDPOINT is set (Aspire sets it,
// step 19), also sent to a dashboard over OTLP, the standard OpenTelemetry protocol.
using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Agents.AI;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

public static class Step18
{
    // Our ActivitySource name. Every AI span in this app is created under it.
    public const string Source = "SupportDesk";

    static readonly RecentSpans Recent = new();

    public static void AddTracing(this WebApplicationBuilder builder)
    {
        var otel = builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("support-desk-api"))
            .WithTracing(t => t
                .AddSource(Source)                                             // chat, execute_tool, invoke_agent
                .AddAspNetCoreInstrumentation(o => o.Filter = Worth)           // incoming requests
                .AddHttpClientInstrumentation()                                // outgoing calls to Ollama / OpenAI
                .AddProcessor(Recent))                                         // keep the last spans for GET /traces
            .WithMetrics(m => m
                .AddMeter(Source)                                              // gen_ai.client.token.usage, operation duration
                .AddAspNetCoreInstrumentation());

        if (!string.IsNullOrEmpty(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            otel.UseOtlpExporter();                                            // to the Aspire dashboard (Session 15)
    }

    // Trace the API calls that do work (POST, plus GET /mcp which starts servers), not the page loading itself.
    static bool Worth(HttpContext c) => c.Request.Method != "GET" || c.Request.Path.StartsWithSegments("/mcp");

    public static void MapTraces(this WebApplication app)
    {
        app.MapGet("/traces", () => Recent.All()
            .GroupBy(s => s.TraceId)
            .Select(Trace)
            .OrderByDescending(t => t.Started)
            .Take(15));

        app.MapDelete("/traces", () => { Recent.Clear(); return Results.NoContent(); });
    }

    static TraceView Trace(IGrouping<ActivityTraceId, Activity> spans)
    {
        var all = spans.OrderBy(s => s.StartTimeUtc).ToList();
        var root = all.FirstOrDefault(s => all.All(p => p.SpanId != s.ParentSpanId)) ?? all[0];
        var t0 = all[0].StartTimeUtc;
        var rows = all.Select(s => new SpanView(
            s.SpanId.ToString(), all.Any(p => p.SpanId == s.ParentSpanId) ? s.ParentSpanId.ToString() : null,
            s.DisplayName, Math.Round((s.StartTimeUtc - t0).TotalMilliseconds), Math.Round(s.Duration.TotalMilliseconds),
            s.Status == ActivityStatusCode.Error ? "error" : "ok",
            s.TagObjects.Where(t => Shown(t.Key)).ToDictionary(t => t.Key, t => Short(t.Value)))).ToList();

        // tokens: add up the model calls only (an agent span repeats its calls' totals)
        long Sum(string tag) => all.Where(s => s.GetTagItem("gen_ai.operation.name") as string == "chat")
                                   .Sum(s => Convert.ToInt64(s.GetTagItem(tag) ?? 0));
        return new TraceView(spans.Key.ToString(), root.DisplayName, t0, Math.Round(root.Duration.TotalMilliseconds),
                             rows.Count, Sum("gen_ai.usage.input_tokens"), Sum("gen_ai.usage.output_tokens"), rows);
    }

    // The tags worth showing on the page. The full set goes to the dashboard.
    static bool Shown(string key) => key.StartsWith("gen_ai.") || key is "http.route" or "http.response.status_code"
        or "server.address" or "url.full" or "error.type";

    // Wrap an agent so each run is an "invoke_agent" span (used by steps 14–16).
    public static AIAgent Traced(this AIAgent agent, IConfiguration config) =>
        agent.AsBuilder().UseOpenTelemetry(Source, a => a.EnableSensitiveData = config.GetValue<bool>("Tracing:SensitiveData")).Build();

    static string? Short(object? value) => value?.ToString() is { Length: > 600 } s ? s[..600] + " …" : value?.ToString();
}

// A processor runs for every finished span. This one remembers the last 3000.
sealed class RecentSpans : BaseProcessor<Activity>
{
    readonly ConcurrentQueue<Activity> spans = new();
    public override void OnEnd(Activity span)
    {
        spans.Enqueue(span);
        while (spans.Count > 3000) spans.TryDequeue(out _);
    }
    public IEnumerable<Activity> All() => spans.ToArray();
    public void Clear() => spans.Clear();
}

public sealed record SpanView(string Id, string? Parent, string Name, double StartMs, double Ms, string Status,
                              Dictionary<string, string?> Tags);
public sealed record TraceView(string TraceId, string Name, DateTime Started, double Ms, int Spans,
                               long InputTokens, long OutputTokens, List<SpanView> Rows);
