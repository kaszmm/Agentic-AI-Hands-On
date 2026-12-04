// ★ Step 2: which model is behind the interface? The endpoint doesn't know or care.
// The provider is picked in one place, AiProvider.cs, from appsettings.json.
using Microsoft.Extensions.AI;

public static class Step02
{
    public static void MapModelInfo(this WebApplication app) =>
        app.MapGet("/info", (IChatClient chat) => chat.GetService<ChatClientMetadata>());
}
