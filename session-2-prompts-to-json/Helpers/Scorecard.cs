// Plumbing: the running scorecard printed after every step, so you can see what each step fixed.
// Every value is measured from the real replies, not typed in.

/// <summary>One row of the scorecard. Parsed = replies that deserialized, e.g. "7/14". null = "not measured in this step".</summary>
public sealed record ScoreLine(string Step, string Parsed, bool ShapeGuaranteed, bool? SameEveryRun, string? Rulebook, double InputTokens);

public sealed class Scorecard
{
    readonly List<ScoreLine> _lines = [];

    /// <summary>Adds this step's row, then prints the whole card.</summary>
    public void Add(ScoreLine line)
    {
        _lines.Add(line);
        Print();
    }

    /// <summary>Steps 5 and 6 compare prompts: add the A, B (and step 6's C) rows together, then print once.</summary>
    public void Add(ScoreLine a, ScoreLine b, ScoreLine? c = null)
    {
        _lines.Add(a);
        _lines.Add(b);
        if (c is not null)
            _lines.Add(c);
        Print();
    }

    /// <summary>Same decision every run? Compares only what code acts on (category, severity, human),
    /// not the free-text summary, which is worded differently every time.</summary>
    public static bool SameDecisionEveryRun(List<TicketTriage> answers) =>
        answers.Select(t => (t.Category, t.Severity, t.NeedsHuman)).Distinct().Count() == 1;

    void Print()
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"  SCORECARD so far    {"Parsed",-10}{"Shape",-12}{"Same answer",-13}{"Follows",-10}{"Input",-7}");
        Console.WriteLine($"  {"",-18}  {"OK",-10}{"guaranteed",-12}{"every run",-13}{"rulebook",-10}{"tokens",-7}");
        Console.ResetColor();
        foreach (var line in _lines)
        {
            Console.Write($"  {line.Step,-20}");
            ParsedCell(line.Parsed, 10);
            Cell(line.ShapeGuaranteed, 12);
            Cell(line.SameEveryRun, 13);
            Console.Write($"{line.Rulebook ?? "–",-10}");
            Console.WriteLine($"{line.InputTokens:0}");
        }
    }

    /// <summary>"14/14" in green, anything less in red.</summary>
    static void ParsedCell(string parsed, int width)
    {
        var parts = parsed.Split('/');
        Console.ForegroundColor = ConsoleColor.Red;
        if (parts[0] == parts[1])
            Console.ForegroundColor = ConsoleColor.Green;
        Console.Write(parsed.PadRight(width));
        Console.ResetColor();
    }

    static void Cell(bool? value, int width)
    {
        if (value is null)
        {
            Console.Write("–".PadRight(width));
            return;
        }
        if (value.Value)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("✅ yes".PadRight(width - 1));
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Write("❌ no".PadRight(width - 1));
        }
        Console.ResetColor();
    }
}
