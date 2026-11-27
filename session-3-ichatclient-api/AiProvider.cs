// ★ Step 2: the ONLY provider-specific code in the app. Everything else talks to IChatClient.
// appsettings.json picks the provider ("AI:Provider"); the Rider profiles override it with AI__Provider.
using Microsoft.Extensions.AI;
using OllamaSharp;
using OpenAI;

public static class AiProvider
{
    // Step 8 (Session 4) passes the provider by name to get both clients at once; everything else uses the config.
    public static IChatClient Create(IConfiguration config, string? provider = null)
    {
        provider ??= config["AI:Provider"];

        if (provider == "OpenAI")
        {
            var key = config["OPENAI_API_KEY"];   // from the .env file at the repo root (or your own environment), never from code
            if (string.IsNullOrWhiteSpace(key))
                throw new InvalidOperationException("No OPENAI_API_KEY: put it in the .env file at the repo root, or run the llama profile.");
            return new OpenAIClient(key).GetChatClient(config["AI:OpenAI:Model"]).AsIChatClient();
        }

        if (provider == "Ollama")
            return new OllamaApiClient(new Uri(config["AI:Ollama:Endpoint"]!), config["AI:Ollama:Model"]!);

        throw new InvalidOperationException($"Unknown AI:Provider '{provider}'. Use OpenAI or Ollama.");
    }
}
