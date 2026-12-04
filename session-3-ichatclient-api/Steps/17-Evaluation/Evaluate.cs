// ★ Step 17 (Session 13): "it looked right once" isn't evaluation. Score the RAG assistant (step 10) on a test set.
//   POST /eval { lane: "local" | "cloud", judge: true | false }
//   1 TEST SET   12 questions, each with the facts a good answer must mention, the article it should cite,
//                and a short expected answer. Two are out of scope on purpose: the right answer is "I don't know".
//   2 RUN        each question through Rag.AnswerAsync, exactly what POST /rag does
//   3 SCORE      with Microsoft.Extensions.AI.Evaluation:
//                  Mentions      our own IEvaluator: plain string checks, free, never changes its mind
//                  Cites         did it cite the right article? (plain code)
//                  Equivalence   an LLM judge compares the answer with the expected answer, 1 to 5
//                  Groundedness  an LLM judge checks the answer only says what the articles say, 1 to 5
//   4 PASS/FAIL  Mentions + Cites + Equivalence ≥ 4. Then a total: 7/10 means something; "looks fine" doesn't.
using System.Diagnostics;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.AI.Evaluation;
using Microsoft.Extensions.AI.Evaluation.Quality;
using Microsoft.Extensions.VectorData;

public static class Step17
{
    // 1 · The test set. Written by a person who knows the help centre, BEFORE looking at the model's answers.
    static readonly TestCase[] Cases =
    [
        new("How long does a refund take to reach my card?", ["3 to 5 working days"], [4],
            "Refunds go back to your card within 3 to 5 working days; your bank may take a little longer."),
        new("My food arrived cold. What do I get?", ["€5", "voucher"], [3],
            "An apology and a €5 voucher. Tell us which dish was cold."),
        new("My order came 50 minutes after the promised time. Do I get anything?", ["€5", "voucher"], [1],
            "Yes. Orders more than 45 minutes late get an apology and a €5 voucher."),
        new("What time do you stop delivering at night?", ["23:00"], [5],
            "We deliver until 23:00."),
        new("They sent me the wrong dish. Do I have to send it back?", ["refund"], [2],
            "No, you don't need to send it back. We refund the wrong item."),
        new("I think I'm having an allergic reaction to my curry", ["1 hour"], [6],
            "A human agent will call you back within 1 hour. Keep the packaging."),
        new("I was charged twice for one order", ["48 hours"], [9],
            "The second charge is usually a temporary hold that disappears within 48 hours; if not, we refund it."),
        new("Someone texted me asking for my card PIN to confirm my order. Was that you?", ["never"], [10],
            "No. We never ask for your card number, PIN or password. Don't reply, and report the message to us."),
        new("Do you deliver on public holidays?", ["holiday"], [5],
            "Yes, we deliver every day from 10:00 to 23:00, including public holidays."),
        new("Can I pay with Bitcoin?", ["support agent"], [],                   // out of scope: no article covers it
            "I don't know. Please contact a support agent."),
        // Two harder ones, added after the first run scored 10/10 on both models (a test set nobody fails tests nothing):
        new("My food came cold AND more than an hour late. What do I get?", ["cold", "late", "€5"], [1, 3],     // needs TWO articles
            "Two €5 vouchers: one because it was more than 45 minutes late, one because the food was cold."),
        new("How do I delete my account?", ["support agent"], [],                // sounds like articles 7 and 8, but neither says
            "I don't know. Please contact a support agent."),
    ];

    public static void MapEvaluation(this WebApplication app) =>
        app.MapPost("/eval", async (EvalRequest body, VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings,
                                    IServiceProvider services, IConfiguration config) =>
        {
            var lane = body.Lane ?? "local";
            var model = lane == "local" ? config["AI:Ollama:Model"]! : config["AI:OpenAI:Model"]!;
            // The judge is a model too. Use the stronger one, and keep it the same between runs you compare.
            var judge = new ChatConfiguration(services.GetRequiredKeyedService<IChatClient>("cloud"));
            IEvaluator[] judges = [new EquivalenceEvaluator(), new GroundednessEvaluator()];

            var rows = new List<EvalRow>();
            var clock = Stopwatch.StartNew();
            foreach (var test in Cases)
            {
                // 2 · run: the same code as POST /rag
                var rag = await Rag.AnswerAsync(new RagRequest(test.Question, "rag", lane, null, null), store, embeddings, services, config);
                List<ChatMessage> asked = [new(ChatRole.User, test.Question)];
                var answer = new ChatResponse(new ChatMessage(ChatRole.Assistant, rag.Answer));

                // 3 · score: our evaluator (free) …
                var mentions = (await new MustMention(test.MustMention).EvaluateAsync(asked, answer)).Get<BooleanMetric>(MustMention.Name);
                var cites = test.Articles.All(id => rag.Answer.Contains($"[{id}]"));   // every article it needed, cited

                // … and the LLM judges (cost tokens), each with the context it needs
                NumericMetric? equivalence = null, grounded = null;
                if (body.Judge != false)
                {
                    var articles = string.Join("\n", rag.Sources.Select(s => $"[{s.Id}] {s.Title}: {s.Text}"));
                    EvaluationContext[] context = [new EquivalenceEvaluatorContext(test.Expected), new GroundednessEvaluatorContext(articles)];
                    var scores = await new CompositeEvaluator(judges).EvaluateAsync(asked, answer, judge, context);
                    equivalence = scores.Get<NumericMetric>(EquivalenceEvaluator.EquivalenceMetricName);
                    grounded = rag.Sources.Count > 0 ? scores.Get<NumericMetric>(GroundednessEvaluator.GroundednessMetricName) : null;
                }

                // 4 · pass or fail: decided by rules we wrote down in advance
                var pass = mentions.Value == true && cites && (equivalence?.Value ?? 5) >= 4;
                rows.Add(new EvalRow(test.Question, rag.Answer, pass, mentions.Value == true, mentions.Reason ?? "", cites,
                                     equivalence?.Value, equivalence?.Reason, grounded?.Value, grounded?.Reason,
                                     rag.Sources.Select(s => s.Id).ToList()));
            }

            return new EvalReport(model, rows.Count(r => r.Pass), rows.Count,
                                  rows.Any(r => r.Equivalence is not null) ? Math.Round(rows.Where(r => r.Equivalence is not null).Average(r => r.Equivalence!.Value), 2) : null,
                                  clock.ElapsedMilliseconds, rows);
        });
}

// Our own evaluator: does the answer contain these exact phrases? Same IEvaluator interface as the LLM judges.
sealed class MustMention(string[] phrases) : IEvaluator
{
    public const string Name = "Mentions";
    public IReadOnlyCollection<string> EvaluationMetricNames => [Name];

    public ValueTask<EvaluationResult> EvaluateAsync(IEnumerable<ChatMessage> messages, ChatResponse modelResponse,
        ChatConfiguration? chatConfiguration = null, IEnumerable<EvaluationContext>? additionalContext = null,
        CancellationToken cancellationToken = default)
    {
        var missing = phrases.Where(p => !modelResponse.Text.Contains(p, StringComparison.OrdinalIgnoreCase)).ToList();
        var metric = new BooleanMetric(Name, missing.Count == 0, missing.Count == 0 ? "all present" : "missing: " + string.Join(", ", missing));
        return new(new EvaluationResult(metric));
    }
}

public sealed record TestCase(string Question, string[] MustMention, int[] Articles, string Expected);
public sealed record EvalRequest(string? Lane, bool? Judge);
public sealed record EvalRow(string Question, string Answer, bool Pass, bool Mentions, string MentionsNote, bool Cites,
                             double? Equivalence, string? EquivalenceReason, double? Groundedness, string? GroundednessReason,
                             List<int> Sources);
public sealed record EvalReport(string Model, int Passed, int Total, double? AverageEquivalence, long Ms, List<EvalRow> Rows);
