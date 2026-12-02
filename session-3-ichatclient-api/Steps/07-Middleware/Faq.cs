// ★ Step 7: FAQ answers through the "faq" client, which has a cache in front (registered in Program.cs).
// Same question again → answer from memory, no model call. CallLogger.cs counts the real calls.
using Microsoft.Extensions.AI;

public static class Step07
{
    public static void MapFaq(this WebApplication app) =>
        app.MapPost("/faq", async (QuestionRequest body, [FromKeyedServices("faq")] IChatClient faq) =>
        {
            List<ChatMessage> messages =
            [
                new(ChatRole.System, Prompts.SupportAssistant),
                new(ChatRole.User, body.Question),
            ];
            var response = await faq.GetResponseAsync(messages, Prompts.SupportOptions());
            return AnswerResponse.From(response);
        });
}
