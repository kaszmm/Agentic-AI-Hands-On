// ★ Step 1: one question, one line. All of Session 1's HttpClient code becomes GetResponseAsync.
using Microsoft.Extensions.AI;

public static class Step01
{
    public static void MapAsk(this WebApplication app) =>
        app.MapPost("/ask", async (QuestionRequest body, IChatClient chat) =>
        {
            var response = await chat.GetResponseAsync(body.Question);   // ← all of Session 1's HttpClient code
            return AnswerResponse.From(response);
        });
}
