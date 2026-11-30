// Plumbing: readable JSON (enums as words), friendly one-line errors, and the chat page in wwwroot/.
using System.ClientModel;
using System.Net.Sockets;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;

public static class DemoSetup
{
    public static void AddDemoPlumbing(this WebApplicationBuilder builder) =>
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

    public static void UseDemoPlumbing(this WebApplication app)
    {
        app.UseExceptionHandler(errors => errors.Run(async context =>
        {
            var message = Friendly(context.Features.Get<IExceptionHandlerFeature>()?.Error);
            Console.WriteLine($"✖ {message}");
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new { error = message });
        }));

        // The chat page (wwwroot/index.html) is served at "/".
        app.UseDefaultFiles();
        app.UseStaticFiles();
    }

    /// <summary>Turns the usual setup mistakes into one readable line instead of a stack trace.</summary>
    static string Friendly(Exception? error)
    {
        if (error is HttpRequestException { InnerException: SocketException })
            return "Can't reach the model server. For the llama profile: is Ollama running (ollama serve)?";
        if (error is ClientResultException { Status: 401 })
            return "OpenAI rejected the key (401). Check OPENAI_API_KEY in the .env file at the repo root.";
        if (error?.Message.Contains("not found", StringComparison.OrdinalIgnoreCase) == true)
            return $"{error.Message} For llama: run `ollama pull llama3.2` once.";
        return error?.Message ?? "Unknown error.";
    }
}
