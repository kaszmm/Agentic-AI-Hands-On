# LLMs from .NET: three small demos

Sessions 1 and 2 are console projects (.NET 10) that call a large language model with a plain `HttpClient`, no AI SDK.
Session 3 is a Minimal API built on `IChatClient` (Microsoft.Extensions.AI).

| Folder | What it shows |
|---|---|
| `session-1-http-call/` | An LLM is just an HTTP call: the request JSON, the response JSON, tokens and temperature |
| `session-2-prompts-to-json/` | Prompt engineering for a food delivery support desk: vague prompt → JSON → JSON Schema → a C# record, then predictability, a rulebook test set and prompt injection |
| `session-3-ichatclient-api/` | The same support desk as a Minimal API on `IChatClient`: swap OpenAI ↔ Ollama in `appsettings.json`, strict structured output, chat memory, streaming, and a cache/logging middleware pipeline. Has a small page at http://localhost:5080 with one tab per step. Session 4 adds step 8 (cloud vs local side by side); Session 5 adds step 9 (embeddings and vector search over 10 help-centre articles, in-memory or pgvector); Session 6 adds step 10 (a RAG endpoint on that store); Session 7 adds step 11 (tool calling: the model asks for C# methods to run); Sessions 8–9 add steps 12–13 (MCP: use Notion's MCP server from C#, then give its tools to the model; needs Node.js and a Notion token); Session 10 adds step 14 (a first agent with the Microsoft Agent Framework); Sessions 11–12 add steps 15–16 (a Writer → Reviewer pair of agents, then a person approving vouchers and replies before they happen); Session 13 adds step 17 (a 12-case test set scored with Microsoft.Extensions.AI.Evaluation); Session 14 adds step 18 (OpenTelemetry traces for requests, agents, model calls and tool calls). Each step has its own folder under `Steps/`. |
| `session-15-aspire-apphost/` | Session 15: a .NET Aspire AppHost that starts the whole desk with one command: Postgres + pgvector in Docker, the Session 3 API wired to it (and to the local Ollama), and the Aspire dashboard with logs and the step 18 traces. Needs Docker. |

## Setup

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download) (`dotnet --version` should print 10.x).
2. Pick a model:
   - **OpenAI:** copy `.env.example` to `.env` and set `OPENAI_API_KEY`. All demos find `.env` by searching parent folders. An exported `OPENAI_API_KEY` wins over the file.
   - **Ollama (free, local, no key):** install [Ollama](https://ollama.com), run `ollama serve` and `ollama pull llama3.2`, then run sessions 1–2 with
     `OPENAI_BASE_URL=http://localhost:11434/v1 OPENAI_MODEL=llama3.2` (or pick an Ollama/llama launch profile).
     For session 3, set `"Provider": "Ollama"` in its `appsettings.json`.
3. Open `LlmDemos.slnx`, or `cd` into a folder and `dotnet run`.

Each folder has its own README with the steps and what to look for.

Never commit `.env`. It is in `.gitignore`.
