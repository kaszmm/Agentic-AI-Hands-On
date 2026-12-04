// ★ Step 7: middleware you write yourself. It sits between your code and the model,
// like ASP.NET middleware sits between the browser and your endpoint.
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

public sealed class CallLogger(IChatClient inner) : DelegatingChatClient(inner)
{
    static int _calls;

    /// <summary>How many times the app has really called the model since it started. A cache hit doesn't count.</summary>
    public static int Calls => _calls;

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var timer = Stopwatch.StartNew();
        var response = await base.GetResponseAsync(messages, options, cancellationToken);   // ← the real call

        var call = Interlocked.Increment(ref _calls);
        Console.WriteLine($"→ model call #{call} · {messages.Count()} messages sent · " +
                          $"{response.Usage?.InputTokenCount} tokens in + {response.Usage?.OutputTokenCount} out · {timer.ElapsedMilliseconds} ms");
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var timer = Stopwatch.StartNew();
        long? firstWords = null;
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            firstWords ??= timer.ElapsedMilliseconds;
            yield return update;
        }

        var call = Interlocked.Increment(ref _calls);
        Console.WriteLine($"→ model call #{call} · {messages.Count()} messages sent · streamed: " +
                          $"first words after {firstWords} ms, done after {timer.ElapsedMilliseconds} ms");
    }
}
