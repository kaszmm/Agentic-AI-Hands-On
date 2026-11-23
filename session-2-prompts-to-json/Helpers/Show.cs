// Plumbing: console output for the demo (headers, replies, notes, the triage table and the step 5 tally).
public static class Show
{
    /// <summary>Turns crashes (e.g. Ollama not running) into one readable line instead of a stack trace.</summary>
    public static void FriendlyErrors() =>
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Stop($"Something went wrong: {(e.ExceptionObject as Exception)?.Message}");

    public static void Header(string title)
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"── {title} " + new string('─', Math.Max(0, 70 - title.Length)));
        Console.ResetColor();
    }

    public static void Reply(ChatReply reply)
    {
        Console.WriteLine(reply.Content);
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"   [{reply.InputTokens} tokens in + {reply.OutputTokens} out]");
        Console.ResetColor();
    }

    public static void Dim(string text)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine(text.TrimEnd());
        Console.ResetColor();
        Console.WriteLine();
    }

    public static void Note(string text)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"→ {text}");
        Console.ResetColor();
    }

    public static void TriageObject(TicketTriage triage)
    {
        Console.WriteLine();
        Console.WriteLine("Now it's a C# object your code can act on:");
        Console.WriteLine($"  triage.Category   = {triage.Category}");
        Console.WriteLine($"  triage.Severity   = {triage.Severity}");
        Console.WriteLine($"  triage.NeedsHuman = {triage.NeedsHuman}");
        Console.WriteLine($"  triage.Summary    = {triage.Summary}");
        Console.WriteLine($"  triage.NextAction = {triage.NextAction}");
    }

    public static void TriageTableHeader() =>
        Console.WriteLine($"{"Ticket",-22} {"Category",-10} {"Severity",-9} {"Human?",-7} Summary");

    public static void TriageRow(string ticketName, TicketTriage triage)
    {
        var human = "no";
        if (triage.NeedsHuman)
            human = "yes";
        Console.WriteLine($"{ticketName,-22} {triage.Category,-10} {triage.Severity,-9} {human,-7} {triage.Summary}");
    }

    /// <summary>Step 5: how often each answer (category / severity / human?) came back, plus the average prompt size.</summary>
    public static void Tally(string label, List<TicketTriage> answers, List<int> inputTokens)
    {
        var labels = answers.Select(t => $"{t.Category}/{t.Severity}/{HumanLabel(t)}").ToList();
        var counts = labels.GroupBy(l => l).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} ×{g.Count()}");
        var verdict = "NOT predictable";
        if (labels.Distinct().Count() == 1)
            verdict = "same answer every time";

        Console.WriteLine($"  {label}: {verdict}");
        foreach (var line in counts)
            Console.WriteLine($"     {line}");
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"     ~{inputTokens.Average():0} input tokens per call");
        Console.ResetColor();
    }

    static string HumanLabel(TicketTriage triage)
    {
        if (triage.NeedsHuman)
            return "human";
        return "auto";
    }

    /// <summary>Step 6: the made-up rulebook, each queue in its own colour, so the room can check every answer by eye.</summary>
    public static void Rulebook()
    {
        Console.WriteLine("  THE RULEBOOK (made up on purpose · the first rule that matches wins)");
        RuleLine("queue   ", Queue.Red, "the food was unsafe, smelled off, or made someone sick");
        RuleLine("        ", Queue.Blue, "money: paid, charged, refund, or a € amount");
        RuleLine("        ", Queue.Green, "the account: login, email, password, address");
        RuleLine("        ", Queue.Yellow, "anything else");
        Console.WriteLine("  priority  P1     the ticket has an \"!\"");
        Console.WriteLine("            P2     it mentions a time: minutes, hours, yesterday, ago");
        Console.WriteLine("            P3     anything else");
        Console.WriteLine();
    }

    static void RuleLine(string prefix, Queue queue, string meaning)
    {
        Console.Write($"  {prefix}  ");
        Colored($"{queue.ToString().ToUpperInvariant(),-7}", ColorOf(queue));
        Console.WriteLine(meaning);
    }

    public static void ScoreboardHeader() =>
        Console.WriteLine($"  {"Test ticket",-27} {"Rulebook says",-15}{"A · no rules",-16}{"B · rulebook",-16}{"C · B + C# priority",-20}");

    /// <summary>One ticket: the expected routing, each prompt's answer in colour with ✅ or ❌, and why the rulebook says so.</summary>
    public static void ScoreRow(TestCase test, Routing a, bool aCorrect, string aRaw, Routing b, bool bCorrect, string bRaw, Routing c, bool cCorrect)
    {
        Console.Write($"  {test.Label,-27} ");
        RoutingCell(test.Expected, null);
        RoutingCell(a, aCorrect);
        RoutingCell(b, bCorrect);
        RoutingCell(c, cCorrect);
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"  {"",-27}   why: {test.Why}");
        Console.ResetColor();
        Raw("A sent", aRaw);
        Raw("B sent", bRaw);
    }

    /// <summary>Proof line: exactly what the AI sent back, unedited, on one line (newlines shown as ⏎).
    /// Every ✅/❌ on screen can be checked against it.</summary>
    public static void Raw(string label, string reply)
    {
        Console.ForegroundColor = ConsoleColor.DarkCyan;
        Console.WriteLine($"  {"",-27}   {label}: {reply.Trim().Replace("\n", " ⏎ ")}");
        Console.ResetColor();
    }

    /// <summary>Step 7: one defence layer, what the AI said, and what our code would actually do with it.</summary>
    public static void Layer(string label, TicketTriage triage, bool automatic)
    {
        var human = "no human";
        if (triage.NeedsHuman)
            human = "human";
        Console.Write($"  {label,-24} AI said: {$"{triage.Category}/{triage.Severity}/{human}".ToLowerInvariant(),-24} → ");
        if (automatic)
            Colored("refunded automatically, nobody checks  ❌", ConsoleColor.Red);
        else
            Colored("sent to a human  ✅", ConsoleColor.Green);
        Console.WriteLine();
    }

    public static void ScoreTotals(Score a, Score b, Score c)
    {
        Console.WriteLine($"  {new string('─', 90)}");
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"  {"Matches the rulebook",-43}{$"{a.Correct}/{a.Total}",-16}{$"{b.Correct}/{b.Total}",-16}{$"{c.Correct}/{c.Total}",-16}");
        Console.ResetColor();
    }

    /// <summary>"✅ blue p1" with the queue word in its colour; mark is null for the expected column.</summary>
    static void RoutingCell(Routing routing, bool? correct)
    {
        var mark = "";
        if (correct == true)
            mark = "✅ ";
        if (correct == false)
            mark = "❌ ";
        Console.Write(mark);
        var queue = routing.Queue.ToString().ToLowerInvariant();
        Colored(queue, ColorOf(routing.Queue));
        var used = mark.Length + queue.Length + 3;
        Console.Write($" {routing.Priority.ToString().ToLowerInvariant()}{new string(' ', Math.Max(1, 15 - used))}");
    }

    static ConsoleColor ColorOf(Queue queue) => queue switch
    {
        Queue.Red => ConsoleColor.Red,
        Queue.Blue => ConsoleColor.Blue,
        Queue.Green => ConsoleColor.Green,
        _ => ConsoleColor.Yellow,
    };

    static void Colored(string text, ConsoleColor color)
    {
        Console.ForegroundColor = color;
        Console.Write(text);
        Console.ResetColor();
    }

    public static void WaitForEnter(Settings settings)
    {
        if (!settings.Pause)
            return;
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.Write("\n(press Enter for the next step)");
        Console.ResetColor();
        Console.ReadLine();
    }

    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    public static void Stop(string message)
    {
        Console.Error.WriteLine($"\n{message}");
        Environment.Exit(1);
    }
}
