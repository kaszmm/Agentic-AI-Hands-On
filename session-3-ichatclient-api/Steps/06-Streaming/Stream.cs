// ★ Step 6: streaming. Send each piece to the browser the moment it arrives.
using Microsoft.Extensions.AI;

public static class Step06
{
    public static void MapChatStream(this WebApplication app) =>
        app.MapPost("/chat/stream", async (ChatRequest body, IChatClient chat, HttpResponse http) =>
        {
            http.ContentType = "text/plain; charset=utf-8";
            await foreach (var update in chat.GetStreamingResponseAsync(Step05.Conversation(body), Prompts.SupportOptions()))
            {
                await http.WriteAsync(update.Text);
                await http.Body.FlushAsync();
            }
        });
}
