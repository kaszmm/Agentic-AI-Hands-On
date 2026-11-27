# Session 3 demo: one interface, any provider

A support API for a food delivery app (ASP.NET Core Minimal API, .NET 10). It talks to the model only through
**`IChatClient`** (Microsoft.Extensions.AI 11), registered with DI. Switching provider is configuration, not code.

## Run it

**Rider:** pick **support API · appsettings.json** next to the Run button and run it. Then either open
**`Steps.http`** and click ▶ next to each request, or use the **support-desk page** that opens at http://localhost:5080
(one tab per step: the answer, model, tokens, time, and the model-call count).

**Swap the model (step 2):** stop the app, change `"Provider"` in `appsettings.json` from `"OpenAI"` to `"Ollama"`, run again.
`GET /info` now says `ollama · llama3.2`, and every endpoint works unchanged. Tested 2026-11-23: the 3am ticket on `/triage`
gave Account · Urgent on GPT and Account · High on llama, both "page the on-call agent".

The other two profiles, **GPT · support API** and **llama · support API**, set the environment variable `AI__Provider`.
An environment variable beats `appsettings.json`, so with those profiles editing the file changes nothing.

```bash
cd session-3-ichatclient-api
dotnet run                          # provider from appsettings.json → OpenAI (gpt-5.4-mini)
AI__Provider=Ollama dotnet run      # same code, local llama3.2 (ollama serve must be running)
```

Key: `OPENAI_API_KEY` in the `.env` file at the repo root (copy `.env.example`; shared by all demos, gitignored). Use your own key, or the llama profile (free).

## Files

| File | What's in it |
|---|---|
| ★ `Program.cs` | the story: DI registration, then one endpoint per step |
| ★ `AiProvider.cs` | step 2: the only provider-specific code (OpenAI or Ollama) |
| ★ `Prompts.cs` | steps 3–5: the support assistant and its policy, Session 2's triage prompt |
| ★ `TicketTriage.cs` | step 4: **linked** from Session 2, the same file, not a copy |
| ★ `Strict.cs` | step 4B: the two settings `GetResponseAsync<T>()` leaves off |
| ★ `CallLogger.cs` | step 7: middleware you write yourself (logs every real model call) |
| `Steps.http` | the requests for every step |
| `wwwroot/index.html` | the support-desk page: one tab per step (plain HTML + JS, no framework) |
| `Helpers/` | plumbing: request/response records, enums as words in JSON, friendly errors |

## The steps

| Step | Endpoint | What it shows |
|---|---|---|
| 1 | `POST /ask` | `chat.GetResponseAsync(question)`: all of Session 1's HttpClient code in one line |
| 2 | `GET /info` | `AddChatClient(...)` once; endpoints take `IChatClient`. `/info` asks the client who it is |
| 3 | `POST /support` | system message + `ChatOptions`: the assistant only knows the policy in its prompt |
| 4A | `POST /triage/one-line` | `GetResponseAsync<TicketTriage>()`, defaults: no strict schema, lenient parsing |
| 4B | `POST /triage` | same line + `Strict.Schema()` + `Strict.Parsing` + `TryGetResult` |
| 5 | `POST /chat` | the model is stateless: the client sends the history every time |
| 6 | `POST /chat/stream` | `GetStreamingResponseAsync`: first words arrive long before the whole answer |
| 7 | `POST /faq` | a keyed client with `UseDistributedCache()`; `CallLogger` proves the cache hit made no call |
| 8 *(Session 4)* | `POST /compare/{cloud\|local}` | ★ `Compare.cs`: two keyed clients (OpenAI + Ollama) run Session 2's rulebook and fraud tickets; tab 8 shows them side by side with score, time, tokens, cost and where the data went |

**Step 8 results (2026-11-26, 16 GB laptop, no GPU).** Rulebook, AI alone / + C# priority: gpt-5.4-mini 9/10 / 10/10 · llama3.2 5/10 / 8/10 · qwen2.5:1.5b 2/10 / 5/10.
Fraud control, AI alone / + `SafetyRules`: GPT 4/4 / 4/4 · llama3.2 3/4 / 4/4 · qwen2.5:1.5b 3/4 / 4/4 (both local models auto-refund the injection).
The first local call is ~19 s (llama3.2 loading); after that ~2.3 s (llama3.2), ~1.2 s (qwen), ~0.8 s (GPT). Set `UsdPerMillionInput`/`Output` in `appsettings.json` to see cost.

Every reply shows `model`, `inputTokens`, `outputTokens` and `modelCallsSoFar`. The Run window prints one
`→ model call #n · messages sent · tokens · ms` line per real call, from `CallLogger`.

## Results (2026-11-23)

| Step | gpt-5.4-mini | llama3.2 |
|---|---|---|
| 1 one-line apology for a late order | "I'm very sorry your order is 50 minutes late…", 23 in / 23 out | "We're truly sorry for the delay…", 42 in / 28 out |
| 3 cold pizza / cash on delivery | €5 voucher / "I don't know", offers a human | same |
| 4A one line, 3am ticket | **5/5 wrapped** in `{"type":"object","properties":…}` → `Order / Low / null` → "help-centre article" | 5/5 correct (Ollama enforces the schema) |
| 4B strict, 3am ticket | **5/5** `Account / Urgent` → "page the on-call agent" | correct |
| 5 order number, no history / history | "I don't know" / "4417" | same |
| 6 stream: first words / done | ~800 ms / ~1100 ms | ~40 ms / ~550 ms |
| 7 FAQ twice | 1142 ms → **6 ms**, calls 10 → 10 | 246 ms → **2 ms**, calls 10 → 10 |

Over 12 one-line calls on 3 tickets, GPT wrapped the JSON 8 times; every wrapped reply parsed into a silent
default object. With `Strict.Schema()` none of 11 strict calls were wrapped.

**Session 3 assignment:** build this endpoint, swap the provider once through configuration, and make your
Session 2 record come back through `GetResponseAsync<T>()`, strict.
