// Plumbing: loading step 6's test set (tickets/testset/rulebook-tests.json) and keeping the score.
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>One test: a ticket and the queue + priority THE RULEBOOK says it must get.</summary>
public sealed record TestCase(string Label, Queue Queue, Priority Priority, string Why, string Ticket)
{
    public Routing Expected => new(Queue, Priority);
}

public static class TestSet
{
    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    public static List<TestCase> Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "tickets", "testset", "rulebook-tests.json");
        return JsonSerializer.Deserialize<List<TestCase>>(File.ReadAllText(path), Options)!;
    }
}

/// <summary>Running totals for one prompt: how many answers matched exactly, and how many input tokens it cost.</summary>
public sealed class Score
{
    public int Correct { get; private set; }
    public int Total { get; private set; }
    readonly List<int> _inputTokens = [];

    public bool Record(TestCase test, Routing answer, int inputTokens)
    {
        Total++;
        _inputTokens.Add(inputTokens);
        var correct = answer == test.Expected;
        if (correct)
            Correct++;
        return correct;
    }

    public double AverageInputTokens => _inputTokens.Average();
}
