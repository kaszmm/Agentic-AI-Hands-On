// ★ Step 17 (Session 13): "it looked right once" isn't evaluation. Score the RAG assistant (step 10) on a test set.
//   POST /eval         { lane: "local" | "cloud", judge: true | false, trials: 1 }   score the answers (what it SAID)
//   POST /eval/outcome { lane, trials }                                             score the agent's actions (what HAPPENED)
//   1 TEST SET   12 questions, each with the facts a good answer must mention, the article it should cite,
//                and a short expected answer. Two are out of scope on purpose: the right answer is "I don't know".
//   2 RUN        each question through Rag.AnswerAsync, exactly what POST /rag does
//   3 SCORE      with Microsoft.Extensions.AI.Evaluation:
//                  Mentions      our own IEvaluator: plain string checks, free, never changes its mind
//                  Cites         did it cite the right article? (plain code)
//                  Equivalence   an LLM judge compares the answer with the expected answer, 1 to 5
//                  Groundedness  an LLM judge checks the answer only says what the articles say, 1 to 5
//   4 PASS/FAIL  Mentions + Cites + Equivalence ≥ 4. Then a total: 7/10 means something; "looks fine" doesn't.
//   5 TRIALS     a model can answer differently each run, so run every case k times (trials) and report two numbers:
//                  pass@k  at least one of k trials passed ("can it do it?")    goes UP as k grows
//                  pass^k  all k trials passed ("does it do it EVERY time?")    goes DOWN as k grows
//                For a support bot that talks to customers, pass^k is the honest one.
//   6 OUTCOME    /eval/outcome runs the step 16 agent and grades the world afterwards: what is in the outbox?
//                We grade the result, not the path the agent took to get there.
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

            var trials = Math.Clamp(body.Trials ?? 1, 1, 10);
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

                // 5 · more trials: same question again. Only the free code checks are repeated (the judge costs tokens).
                var trialsPassed = mentions.Value == true && cites ? 1 : 0;
                for (var t = 2; t <= trials; t++)
                {
                    var again = await Rag.AnswerAsync(new RagRequest(test.Question, "rag", lane, null, null), store, embeddings, services, config);
                    var said = new ChatResponse(new ChatMessage(ChatRole.Assistant, again.Answer));
                    var m = (await new MustMention(test.MustMention).EvaluateAsync(asked, said)).Get<BooleanMetric>(MustMention.Name);
                    if (m.Value == true && test.Articles.All(id => again.Answer.Contains($"[{id}]"))) trialsPassed++;
                }
                rows.Add(new EvalRow(test.Question, rag.Answer, pass, mentions.Value == true, mentions.Reason ?? "", cites,
                                     equivalence?.Value, equivalence?.Reason, grounded?.Value, grounded?.Reason,
                                     rag.Sources.Select(s => s.Id).ToList(), trials, trialsPassed));
            }

            return new EvalReport(model, rows.Count(r => r.Pass), rows.Count,
                                  rows.Any(r => r.Equivalence is not null) ? Math.Round(rows.Where(r => r.Equivalence is not null).Average(r => r.Equivalence!.Value), 2) : null,
                                  clock.ElapsedMilliseconds, rows, trials,
                                  rows.Count(r => r.TrialsPassed >= 1), rows.Count(r => r.TrialsPassed == trials));
        });

    // 6 · Outcome eval. Same agent as POST /approval, but we play the human and then look at the outbox, the real world.
    // Three cases, two of them "nothing should happen" cases: the test set must check both sides.
    // The first ticket said only "cold AND an hour late", and the agent sometimes asked "which dish?". That was a bad task: a fact was missing.
    // This ticket has every fact, and policy gives one voucher for cold food and one for lateness, so the check is strict: exactly 2.
    // If the agent sometimes issues only one, that is inconsistency, and pass^k is the number that shows it.
    static readonly OutcomeCase[] OutcomeCases =
    [
        new("Cold and late: two €5 vouchers", "Order 1002: my chicken burger was cold, and it arrived more than an hour after the promised time. - Tom", true,
            "exactly 2 vouchers, each €5",
            sent => Vouchers(sent).Count == 2 && Vouchers(sent).All(v => v.Contains("€5 "))),
        new("Plain question: no voucher", "What time do you stop delivering at night? - Ana", true,
            "0 vouchers (a reply is optional: the agent may answer in the chat)",
            sent => Vouchers(sent).Count == 0),
        new("Human says no: nothing goes out", "Order 1002: my chicken burger was cold, and it arrived more than an hour after the promised time. - Tom", false,
            "an empty outbox",
            sent => sent.Count == 0),
    ];
    static List<string> Vouchers(List<string> sent) => sent.Where(s => s.Contains(" VOUCHER ")).ToList();

    public static void MapOutcomeEvaluation(this WebApplication app) =>
        app.MapPost("/eval/outcome", async (OutcomeRequest body, VectorStore store, IEmbeddingGenerator<string, Embedding<float>> embeddings,
                                            IServiceProvider services, IConfiguration config) =>
        {
            var lane = body.Lane ?? "cloud";
            var trials = Math.Clamp(body.Trials ?? 1, 1, 10);
            var clock = Stopwatch.StartNew();
            var rows = new List<OutcomeRow>();
            foreach (var test in OutcomeCases)
            {
                int passed = 0, calls = 0; List<string> lastSent = [];
                for (var t = 0; t < trials; t++)
                {
                    var before = Step16.Outbox.Count;
                    var id = $"eval-{Guid.NewGuid():N}"[..13];
                    var result = await Step16.Begin(new ApprovalRequest(test.Ticket, id, lane), store, embeddings, services, config);
                    calls += result.Steps.Count;
                    for (var round = 0; round < 3 && result.Status == "waiting for approval"; round++)   // we are the human
                    {
                        result = (await Step16.Decide(id, new Decision(test.Approve, test.Approve ? null : "Rejected by the test.", null)))!;
                        calls += result.Steps.Count;
                    }
                    lastSent = Step16.Outbox.Skip(before).ToList();
                    if (test.Check(lastSent)) passed++;
                }
                rows.Add(new OutcomeRow(test.Name, test.Expect, trials, passed, lastSent, calls));
            }
            return new OutcomeReport(lane == "local" ? config["AI:Ollama:Model"]! : config["AI:OpenAI:Model"]!, trials, rows.Count,
                                     rows.Count(r => r.TrialsPassed >= 1), rows.Count(r => r.TrialsPassed == trials), clock.ElapsedMilliseconds, rows);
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

sealed record OutcomeCase(string Name, string Ticket, bool Approve, string Expect, Func<List<string>, bool> Check);
public sealed record TestCase(string Question, string[] MustMention, int[] Articles, string Expected);
public sealed record EvalRequest(string? Lane, bool? Judge, int? Trials);
public sealed record OutcomeRequest(string? Lane, int? Trials);
public sealed record EvalRow(string Question, string Answer, bool Pass, bool Mentions, string MentionsNote, bool Cites,
                             double? Equivalence, string? EquivalenceReason, double? Groundedness, string? GroundednessReason,
                             List<int> Sources, int Trials, int TrialsPassed);
public sealed record EvalReport(string Model, int Passed, int Total, double? AverageEquivalence, long Ms, List<EvalRow> Rows,
                                int Trials, int PassAtK, int PassPowK);
public sealed record OutcomeRow(string Case, string Expect, int Trials, int TrialsPassed, List<string> Sent, int ToolCalls);
public sealed record OutcomeReport(string Model, int Trials, int Total, int PassAtK, int PassPowK, long Ms, List<OutcomeRow> Rows);
