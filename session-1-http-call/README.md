# Session 1: an LLM is just an HTTP call

A tiny console project with no NuGet packages. `Program.cs` builds the request and makes one HTTP POST;
`Helpers.cs` holds the settings, the raw HTTP call and the printing.

```bash
cd session-1-http-call
dotnet run                     # T=0.8
TEMPERATURE=1.5 dotnet run     # more random
TEMPERATURE=0 dotnet run       # (nearly) the same answer every time
OPENAI_BASE_URL=http://localhost:11434/v1 OPENAI_MODEL=llama3.2 dotnet run   # free, local, no key
```

The question and the system message are in `Program.cs`; change them there.
In Rider or Visual Studio, pick a launch profile: *Default (T=0.8)*, *Creative (T=1.5)*, *Predictable (T=0)*, *Ollama (local, no key)*.

It prints three blocks: the **request** JSON, the raw **response** JSON, and the three fields that matter:

| On screen | What it means |
|---|---|
| `messages` with `system` / `user` roles | the standing instruction, then the actual question |
| `temperature` | how random the next-word pick is |
| `usage.prompt_tokens` / `completion_tokens` | what you pay for; output tokens cost more |
| `finish_reason: "stop"` | the model predicted the end of its answer |

Keep the question open-ended when you try temperature: a narrow question gives the same answer even at 1.5.
