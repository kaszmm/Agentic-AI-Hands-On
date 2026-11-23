# LLMs from .NET: two small demos

Two console projects (.NET 10) that call a large language model with a plain `HttpClient`. No AI SDK, no NuGet packages.

| Folder | What it shows |
|---|---|
| `session-1-http-call/` | An LLM is just an HTTP call: the request JSON, the response JSON, tokens and temperature |
| `session-2-prompts-to-json/` | Prompt engineering for a food delivery support desk: vague prompt → JSON → JSON Schema → a C# record, then predictability, a rulebook test set and prompt injection |

## Setup

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download) (`dotnet --version` should print 10.x).
2. Pick a model:
   - **OpenAI:** copy `.env.example` to `.env` and set `OPENAI_API_KEY`. Both demos find `.env` by searching parent folders. An exported `OPENAI_API_KEY` wins over the file.
   - **Ollama (free, local, no key):** install [Ollama](https://ollama.com), run `ollama serve` and `ollama pull llama3.2`, then run the demos with
     `OPENAI_BASE_URL=http://localhost:11434/v1 OPENAI_MODEL=llama3.2` (or pick an Ollama/llama launch profile).
3. Open `LlmDemos.slnx`, or `cd` into a folder and `dotnet run`.

Each folder has its own README with the steps and what to look for.

Never commit `.env`. It is in `.gitignore`.
