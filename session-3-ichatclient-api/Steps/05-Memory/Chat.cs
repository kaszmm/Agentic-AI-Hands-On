// ★ Step 5: memory is the client's job. The model remembers nothing between calls,
// so to "remember" we send the earlier turns every time.
using Microsoft.Extensions.AI;

public static class Step05
{
    public static void MapChat(this WebApplication app) =>
        app.MapPost("/chat", async (ChatRequest body, IChatClient chat) =>
        {
            var response = await chat.GetResponseAsync(Conversation(body), Prompts.SupportOptions());
            return AnswerResponse.From(response);
        });

    // Step 6 (streaming) sends the same conversation.
    internal static List<ChatMessage> Conversation(ChatRequest body)
    {
        List<ChatMessage> messages = [new(ChatRole.System, Prompts.SupportAssistant)];
        foreach (var turn in body.History ?? [])
            messages.Add(turn.ToChatMessage());
        messages.Add(new(ChatRole.User, body.Question));
        return messages;
    }
}
