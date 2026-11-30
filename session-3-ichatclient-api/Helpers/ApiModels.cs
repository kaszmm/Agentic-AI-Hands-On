// Plumbing: what goes in and out of the endpoints as JSON.
using Microsoft.Extensions.AI;

public sealed record QuestionRequest(string Question);

public sealed record TicketRequest(string Ticket);

/// <summary>Steps 5–6: the new question plus the conversation so far. The CLIENT keeps the history, not the model.</summary>
public sealed record ChatRequest(string Question, List<Turn>? History);

public sealed record Turn(string Role, string Content)
{
    public ChatMessage ToChatMessage()
    {
        if (Role == "assistant")
            return new ChatMessage(ChatRole.Assistant, Content);
        return new ChatMessage(ChatRole.User, Content);
    }
}

/// <summary>Every answer, plus the proof: which model, how many tokens, and how many real model calls so far (step 7).</summary>
public sealed record AnswerResponse(string Answer, string? Model, long? InputTokens, long? OutputTokens, int ModelCallsSoFar)
{
    public static AnswerResponse From(ChatResponse response) => new(
        response.Text,
        response.ModelId,
        response.Usage?.InputTokenCount,
        response.Usage?.OutputTokenCount,
        CallLogger.Calls);
}

/// <summary>Step 4: the C# object, what our code decides with it, and the raw JSON the model sent (the proof line).</summary>
public sealed record TriageResponse(TicketTriage Triage, string Decision, string Raw)
{
    public int ModelCallsSoFar => CallLogger.Calls;
}
