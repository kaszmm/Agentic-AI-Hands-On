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

    // ★ Step 9 (Session 5): an EMBEDDING model, the third kind from Session 1 (chat · completion · embedding).
    // Text in, a list of numbers out. Same idea as IChatClient: one interface, the provider is configuration.
    // It has its own setting ("AI:Embeddings:Provider"), so the chat can be OpenAI while embeddings stay free and local.
    public static IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddings(IConfiguration config)
    {
        var provider = config["AI:Embeddings:Provider"];

        if (provider == "Ollama")
            return new OllamaApiClient(new Uri(config["AI:Ollama:Endpoint"]!), config["AI:Embeddings:OllamaModel"]!);

        if (provider == "OpenAI")
        {
            var key = config["OPENAI_API_KEY"];
            if (string.IsNullOrWhiteSpace(key))
                throw new InvalidOperationException("No OPENAI_API_KEY for OpenAI embeddings: add it to .env, or set AI:Embeddings:Provider to Ollama.");
            // text-embedding-3-small returns 1536 numbers by default; we ask for 768 so both providers fit the same store.
            return new OpenAIClient(key).GetEmbeddingClient(config["AI:Embeddings:OpenAIModel"])
                .AsIEmbeddingGenerator(defaultModelDimensions: 768);
        }

        throw new InvalidOperationException($"Unknown AI:Embeddings:Provider '{provider}'. Use Ollama or OpenAI.");
    }
}
