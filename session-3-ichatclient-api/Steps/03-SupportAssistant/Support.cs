// ★ Step 3: the support assistant. Instructions (a system message) + options (Prompts.cs).
using Microsoft.Extensions.AI;

public static class Step03
{
    public static void MapSupport(this WebApplication app) =>
        app.MapPost("/support", async (QuestionRequest body, IChatClient chat) =>
        {
            List<ChatMessage> messages =
            [
                new(ChatRole.System, Prompts.SupportAssistant),
                new(ChatRole.User, body.Question),
            ];
            var response = await chat.GetResponseAsync(messages, Prompts.SupportOptions());
            return AnswerResponse.From(response);
        });
}
