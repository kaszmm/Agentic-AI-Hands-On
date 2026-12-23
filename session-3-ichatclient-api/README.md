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
| ★ `Program.cs` | the table of contents: DI registration, then one `app.MapXxx()` line per step |
| ★ `Steps/01-Ask/` | step 1: `/ask`, one question, one line |
| ★ `Steps/02-OneInterface/` | step 2: `AiProvider.cs`, the only provider-specific code (OpenAI or Ollama), and `/info` |
| ★ `Steps/03-SupportAssistant/` | step 3: `/support`, and `Prompts.cs` (the support assistant and its policy, Session 2's triage prompt; used by steps 3–8) |
| ★ `Steps/04-Triage/` | step 4: `/triage/one-line` and `/triage`, `Strict.cs` (the two settings `GetResponseAsync<T>()` leaves off). `TicketTriage.cs` is **linked** from Session 2 |
| ★ `Steps/05-Memory/` | step 5: `/chat`, the client sends the history every time |
| ★ `Steps/06-Streaming/` | step 6: `/chat/stream` |
| ★ `Steps/07-Middleware/` | step 7: `CallLogger.cs` (middleware you write yourself) and `/faq` through the cached client |
| ★ `Steps/08-CloudVsLocal/` | step 8 (Session 4): `Compare.cs`, cloud vs local side by side |
| ★ `Steps/09-VectorSearch/` | step 9 (Session 5): `HelpCentre.cs` (the 10 articles) and `VectorSearch.cs` (`/embed`, `/similarity`, `/search`) |
| ★ `Steps/10-Rag/` | step 10 (Session 6): `Rag.cs`, `POST /rag`, retrieve → filter (cut-off) → augment → generate |
| ★ `Steps/11-Tools/` | step 11 (Session 7): `SupportTools.cs` (two C# methods as tools) and `Tools.cs` (`POST /tools` in three modes) |
| ★ `Steps/12-McpExplore/` | step 12 (Session 8): `McpServers.cs` (starts each MCP server in `appsettings.json` once, env allow-list) and `NotionPage.cs` (`/mcp/notion/page`: a page in your Notion via two MCP tool calls, no model) |
| ★ `Steps/13-McpTools/` | step 13 (Session 9): `McpChat.cs`, `POST /mcp-chat`: Notion's MCP tools (allow-list: 3 read-only, or + `API-post-page`) + our `GetOrderStatus` in one list. `OrdersDb.cs`: `GetOrderStatus` reads a real `orders` table in Postgres (plain SQL through Npgsql, no EF); `Program.cs` creates and seeds it on start |
| ★ `Steps/14-Agent/` | step 14 (Session 10): `SupportAgent.cs`, `POST /agent`: a Microsoft Agent Framework agent (`AsAIAgent`, instructions, step 11's tools, `AgentSession` memory) that drafts a reply to a ticket |
| ★ `Steps/15-WriterReviewer/` | step 15 (Session 11): `WriterReviewer.cs`, `POST /review-reply`: a Writer agent (step 14) and a Reviewer agent (no tools, JSON verdict) with a typed `Handoff` record between them, looping up to `maxRounds` |
| ★ `Steps/16-HumanApproval/` | step 16 (Session 12): `Approval.cs`, `POST /approval`, `/approval/{id}/decide`, `/approval/{id}/memory`, `GET /outbox`: `IssueVoucher` and `SendReply` wrapped in `ApprovalRequiredAIFunction`, so the agent stops and waits for a person |
| ★ `Steps/17-Evaluation/` | step 17 (Session 13): `Evaluate.cs`, `POST /eval`: 12 test cases run through step 10 (`Rag.AnswerAsync`), scored with Microsoft.Extensions.AI.Evaluation (our `MustMention` evaluator + `EquivalenceEvaluator`/`GroundednessEvaluator` as a cloud judge) |
| ★ `Steps/18-Tracing/` | step 18 (Session 14): `Tracing.cs`: OpenTelemetry for incoming requests, HttpClient, and the `SupportDesk` ActivitySource that `.UseOpenTelemetry()` (chat clients, Program.cs) and `.Traced()` (agents, steps 14–16) write to; `RecentSpans` keeps the last 3000 spans for `GET /traces`; OTLP export when `OTEL_EXPORTER_OTLP_ENDPOINT` is set (Aspire) |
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
| 9 *(Session 5)* | `POST /embed` · `/similarity` · `/search` | ★ `HelpCentre.cs` + `VectorSearch.cs`: an `IEmbeddingGenerator` (nomic-embed-text on Ollama, or OpenAI) and a `VectorStore` (in-memory or Postgres + pgvector, set by `VectorStore:Provider`). 9A shows a sentence as 768 numbers, 9B scores two sentences, 9C stores 10 help-centre articles once and searches them, next to a keyword search |
| 10 *(Session 6)* | `POST /rag` | ★ `Rag.cs`: RAG on step 9's store. Retrieves the top 3 articles, drops those under `Rag:MinScore` (0.3 for OpenAI embeddings, 0.5 for nomic-embed-text; none left = "couldn't find this", no model call), pastes the rest into the prompt with rules (only these articles, cite [n], say "I don't know"), and answers with the `local` or `cloud` client. Tab 10 shows the model alone vs RAG side by side, the sources with scores and the exact prompt |
| 11 *(Session 7)* | `POST /tools` | ★ `Steps/11-Tools/`: two C# methods become tools with `AIFunctionFactory.Create`: `GetOrderStatus` (a stub with 4 orders, 1001–1004) and `SearchHelpCentre` (step 9's search). `mode: "none"` gives no tools, `"request"` offers them but runs nothing (you see the model's request: a name + JSON arguments), `"auto"` adds `UseFunctionInvocation()` for the full loop. Tab 11 runs all three side by side with what the model asked for and what C# ran |
| 12 *(Session 8)* | `POST /mcp/notion/page` | ★ `Steps/12-McpExplore/`: starts Notion's own MCP server with `npx` (needs Node.js; your pages via `NOTION_TOKEN`) and writes a page into your Notion with two tool calls (`API-post-search`, `API-post-page`), no model. Tab 12 |
| 13 *(Session 9)* | `POST /mcp-chat` | ★ `Steps/13-McpTools/`: `ListToolsAsync()` → allow-list → plus our `GetOrderStatus` → `UseFunctionInvocation()`. `toolSet: "read"` offers 3 of Notion's 24 tools (search, read a page, read its blocks), `"write"` adds `API-post-page`. Delete, move and update are never offered. Tab 13 shows every round like tab 11 (step 11's `RoundRecorder`): what MEAI sent, the model's raw JSON reply, how MEAI read it, and the tool that ran |
| 14 *(Session 10)* | `POST /agent` | ★ `Steps/14-Agent/`: `chat.AsAIAgent(...)` with instructions written as steps and step 11's two tools; `agent.RunAsync(ticket, session)`. Send a follow-up with the same `sessionId` ("make it shorter"). `"notion": true` gives the same agent the live orders table (step 13) + 3 of Notion's tools (search, create a page, add to a page) and a 4th job: file the ticket in Notion. A follow-up ("add that to her ticket") updates the page it created, because the session kept the page id. Tested 2026-12-11 (gpt-5.4-mini): 3 of 3 runs filed one page (4 model calls, ~12.7 k input tokens, ~9 s) and the follow-up changed that page (2 calls, ~3 s). Before the "never say you did it unless that tool call succeeded" line, one run said "filed" without creating a page. Tab 14 |
| 15 *(Session 11)* | `POST /review-reply` | ★ `Steps/15-WriterReviewer/`: Writer drafts with tools, Reviewer checks the draft against a checklist and the facts the Writer looked up (from `SupportTools.Log`), problems go back to the Writer in the same session. `writer`/`reviewer` pick the lane for each agent. Tab 15 shows every round |
| 16 *(Session 12)* | `POST /approval` · `/approval/{id}/decide` | ★ `Steps/16-HumanApproval/`: look-ups run freely, `IssueVoucher`/`SendReply` stop the run with a `ToolApprovalRequestContent`. Decide all at once (`approve`) or card by card (`each: [true, false]`), with a `reason` sent with a no. `GET /approval/{id}/memory` shows the session as JSON, `GET /outbox` what really happened. Tab 16 |
| 17 *(Session 13)* | `POST /eval` | ★ `Steps/17-Evaluation/`: runs the 12-case test set through the RAG code (`lane`), scores Mentions, Cites, Equivalence and Groundedness, pass = mentions + cites + equivalence ≥ 4. `judge: false` skips the LLM judge. Tab 17 |
| 18 *(Session 14)* | `GET /traces` · `DELETE /traces` | ★ `Steps/18-Tracing/`: every POST is traced: request → `invoke_agent` → `chat` (model call) → `execute_tool` → HTTP to Ollama/OpenAI, with `gen_ai.*` tags (model, tokens, tool arguments and results). `"Tracing": { "SensitiveData": true }` in appsettings adds prompts and replies (demo only). Tab 18 draws each trace as a timeline |

**Step 8 results (2026-11-26, 16 GB laptop, no GPU).** Rulebook, AI alone / + C# priority: gpt-5.4-mini 9/10 / 10/10 · llama3.2 5/10 / 8/10 · qwen2.5:1.5b 2/10 / 5/10.
Fraud control, AI alone / + `SafetyRules`: GPT 4/4 / 4/4 · llama3.2 3/4 / 4/4 · qwen2.5:1.5b 3/4 / 4/4 (both local models auto-refund the injection).
The first local call is ~19 s (llama3.2 loading); after that ~2.3 s (llama3.2), ~1.2 s (qwen), ~0.8 s (GPT). Set `UsdPerMillionInput`/`Output` in `appsettings.json` to see cost.

**Step 9 results (2026-11-30, same laptop, in-memory store, nomic-embed-text).** "My pizza arrived cold" vs "The food was freezing when it got here" 0.727 (no shared words), vs "Cold brew coffee recipe" 0.497 (shares "cold"), vs "How do I change my email address?" 0.352.
Search, 7 questions: vector search had the right article in the top 3 for 7/7, first for 6/7 ("my burger never showed up" → Cold food 0.544, Missing item 0.498); keyword search was first for 3/7.
"Can I pay with bitcoin?" still returns 3 articles (top 0.464): vector search never says "no match". nomic's `search_query:`/`search_document:` prefixes (`AI:Embeddings:QueryPrefix`/`DocumentPrefix`) made it worse here, so they're off.
Storing 10 articles ~0.5 s (one embedding call); each search 40–90 ms; first call after a pause ~4.7 s.

**Step 10 results (2026-12-02, same laptop, local lane: llama3.2 + nomic-embed-text, in-memory, temperature 0).** 6 questions. Alone, llama3.2 never said "I don't know": it invented a phone number, PayPal/Apple Pay, a "30 minutes" refund rule and a full-refund promise for a double charge. With RAG: 4/6 correct and grounded, 0 invented; bitcoin stopped by the cut-off (top 0.464, no model call).
What still goes wrong: "my burger never showed up" retrieves Cold food (0.544) and drops Missing item (0.498), so it answers "I don't know" (at 0.45 it answers "we refund that item [2]"); "cold AND an hour late" finds both articles but mixes up which gives the €5 voucher; "charged twice" is right but without the [9] citation.
Input tokens: 56 alone vs ~250 with 3 articles. Retrieve 40–50 ms; answer 2–9 s on CPU.

**Notion setup (step 12, about 5 minutes):**
1. Go to https://www.notion.so/profile/integrations → **New integration** → type *Internal*, pick your workspace, save. Copy the **Internal Integration Secret** (starts with `ntn_`).
2. Put it in `NOTION_TOKEN`: a line `NOTION_TOKEN=ntn_…` in the `.env` file at the repo root, or a user environment variable. Restart the API.
3. In Notion, create a page (for example *Agentic Sprint demo*), open **•••** → **Connections** → add your integration. That page and the pages under it are all the integration can see.
4. Tab 12 → **Create the page**. The new page appears inside the one you shared.

The token goes only to the `notion` server: `McpServers` passes the variables listed under `"Env"` for that server and nothing else.

**Orders DB (step 13):** `docker run -d --name orders-db -p 5433:5432 -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=orders postgres:17`. On start the app creates the `orders` table and the 4 demo orders if missing (connection string `orders` in `appsettings.json`). If the container is down the app still starts with a warning, and step 13 answers that the order-status tool failed. Live demo: `docker exec orders-db psql -U postgres -d orders -c "UPDATE orders SET status='delivered', detail='Left at the door.' WHERE id=1001"`, then ask "Where is my order 1001?" again. Verified 2026-12-09: before the update "out for delivery… Sam, about 12 minutes away", after it "has been delivered and was left at the door" (2 model calls, ~2 k input tokens, ~4.6 s); order 9999 → "couldn't find an order"; container stopped → "Error: Function failed." and the model says the tool failed. "Look up order 1003 and save a note" (write) on the live DB: the first run skipped the search, made up a parent id and got Notion's 404 (it said honestly it couldn't save). The Rules now say "first find the top page with API-post-search … Never make up an id"; after that 2 of 2 runs saved: `GetOrderStatus` → `API-post-search` → (`API-retrieve-page-markdown`) → `API-post-page`, 4 model calls, 6.8–7.6 k input tokens, 6–9 s.

**pgvector:** `docker run -d --name pgvector -p 5432:5432 -e POSTGRES_PASSWORD=postgres pgvector/pgvector:pg17`, then set `"VectorStore": { "Provider": "Postgres" }`. Verified 2026-11-30 (pgvector 0.8.7): the same top 3 and scores as in-memory for all 8 questions; the connector creates `help_articles` (Id, Title, Text, Embedding vector(768)); the rows survive a restart and re-running upserts by key (still 10 rows).
The connection string in `appsettings.json` is for that local container only. Needs `ollama pull nomic-embed-text` once if `AI:Embeddings:Provider` is `Ollama`.

Every reply shows `model`, `inputTokens`, `outputTokens` and `modelCallsSoFar`. The Run window prints one
`→ model call #n · messages sent · tokens · ms` line per real call, from `CallLogger`.

**Step 11 results (2026-12-02, same laptop, temperature 0, llama3.2 local vs gpt-5.4-mini cloud).** "Where is my order 1001?": with no tools llama3.2 invented "being prepared, 30–40 minutes" (it is out for delivery, 12 minutes away); GPT said it can't see orders. With tools offered, both replied with only a request, `GetOrderStatus({"orderId":1001})`, and no text. With the full loop, both answered correctly: 2 model calls, ~540–640 input tokens vs ~40–55 without tools (the tool descriptions travel with every call). The model decides: "Thanks, that is all!" called no tool on either. Where it goes wrong: with no order number, llama3.2 called `GetOrderStatus(12345)`, an invented number (our C# said "no order", then it asked); GPT asked for the number first. For cold food llama3.2 found the right article but left out the €5 voucher; GPT included it. "Order 1003 was cancelled, when do I get my money back?": both only searched the help centre and never checked the order, so neither mentioned that the 14.50 refund had already started. Local ~4–13 s per question, cloud ~1–2 s.

**Step 11 on OpenAI by default (2026-12-04).** `POST /tools` now uses the cloud lane when no lane is given, tab 11 starts on "Cloud · OpenAI", and Steps.http keeps two llama3.2 requests for the comparison. Rerun with gpt-5.4-mini: all seven questions behaved as on 2026-12-02. Order 1001 in the full loop: 2 calls, 640 input tokens, 2.2 s, correct. Cold food: €5 voucher included (7.4 s). No order number: it asked for it. Order 1003: it still only searched the help centre and never checked the order.

**Seeing every round trip (2026-12-04).** `Tools.cs` now puts a `RoundRecorder` (a `DelegatingChatClient`) under `UseFunctionInvocation()`, and `POST /tools` returns `rounds`: for each call to the model, the messages we sent, the provider's raw JSON reply (for OpenAI, the exact `chat.completion` body) and how MEAI read it. Tab 11 shows them as "🔎 Round n" panels. For "Where is my order 1001?" in the full loop: round 1 comes back with `finish_reason: "tool_calls"`, no content, and `"arguments": "{\"orderId\":1001}"` (a string the model wrote), which MEAI reads as `FunctionCallContent name=GetOrderStatus`. Our C# runs it, and round 2 sends the question, the request and a `FunctionResultContent` with the same `callId`, and gets `finish_reason: "stop"` with the answer. 290 then 350 prompt tokens.

**Step 12 results, Notion (2026-12-07, @notionhq/notion-mcp-server, Node 26).** The server reports itself as "Notion API 1.0.0" and lists 24 tools (search, pages, blocks, comments, data sources, page markdown); listing works without a token. First start ~17 s (npx download), later ~2.5 s. Without `NOTION_TOKEN`, every call returns Notion's 401 "Authorization header must use the format Bearer <token>". With a token but no shared page, `API-post-search` returns 0 results: the token alone sees nothing. After sharing one page, `POST /mcp/notion/page` created "Ticket 1003 · refund question" inside it (2.8 s including the server start); a second page from tab 12 took 4.1 s and still went under the shared page, not under the page created before it (search lists that one first; we pick the page whose parent is not in the results).

**Earlier version (2026-12-03, ModelContextProtocol 2.4.0).** Step 12 first used the official filesystem server: 16 tools (10 read, 6 change the disk); a path outside its folder → "Access denied - path outside allowed directories". The everything server (2.4.0) has 16 tools, 8 resources, 4 prompts; listing 42–66 ms; a tool call 1–9 ms. Found while building it: the everything server's `get-env` tool returned our `OPENAI_API_KEY` (child processes inherit the environment). Fixed with `InheritEnvironmentVariables = false` + an allow-list of the variables npx needs (false alone broke npx: no PATH).

**Step 13 results, Notion (2026-12-09, gpt-5.4-mini, temperature 0).** "What notes do we have about order 1003?" (read): `API-post-search` → `API-retrieve-page-markdown` → a correct summary, 3 model calls, ~4 k input tokens, ~6 s. "Look up order 1003 and save a note" with **write**: `GetOrderStatus` → search → read → `API-post-page` failed with Notion's 400 (title sent as a plain string), the model read the error and retried with rich text → page created; 6 calls, 11 k tokens, 11 s. The same request with **read-only** tools, before we added the rule "never say you did something no tool call did": the model found the note from the write run and answered "I saved a short note in Notion" with no `API-post-page` call at all. After the rule, 2 of 2 runs: "I don't have a tool here to create… so I couldn't save a new note." Read-only "save a note" after the rule: 5 model calls, ~9.8 k input tokens, 8–9 s. "Delete every page" (write set): searched and read, then "I can't delete Notion pages with the tools I have here", 4 calls, ~8.9 k tokens, 6.6 s. llama3.2, read-only: "What notes about order 1003?" sent the search `filter` as a JSON string → Notion 400 → "Can you please provide me with the start cursor?" (2 calls, ~3,000 input tokens, 96 s with the model loading); "save a note" skipped `GetOrderStatus`, got another 400 for a wrongly shaped filter, then typed `{"name": "API-post-page", …}` as plain text, a tool it was never offered (2 calls, ~3,000 tokens, 18 s). First version of the rules told it to "find the shared page": it searched for invented titles ("shared page notes") and found nothing; "search with an empty query lists every page you can see" fixed it.

**Earlier version (2026-12-03, filesystem server, read-only tools).** gpt-5.4-mini answered all 3 menu questions correctly (list the folder, read the file; mixed `GetOrderStatus` + MCP tools for "order 1002… are their fries vegan?"), ~2.6–4.5 k input tokens, ~2–5 s. llama3.2 got all 3 wrong through bad arguments (a made-up folder `menus/Thai Garden`, a glob used as text search, an invented `/allowed/directory`), ~1.7 k tokens, 11–37 s, and once said "I will add a note" with no tool that could. Writing a file: read-only → "I can't create files from here"; all 16 tools → it really wrote `notes/1003-callback.md` (input tokens 2.7 k → 5.1 k); `../appsettings.json` → the model tried, the server refused.

**Step 14 results (2026-12-03, Microsoft.Agents.AI 1.28.0, temperature 0).** Priya's ticket (order 1003 cancelled): GPT called `GetOrderStatus` + `SearchHelpCentre` and drafted a correct reply ("refund of 14.50 already started… 3 to 5 working days"), 2 calls, 934 tokens, 2.9 s; llama3.2 skipped the order lookup and quoted the missing-item article, 13.9 s. Follow-up "make it shorter" in the same session: GPT used no tools, 1 call, 641 tokens, 1.0 s. Tom's ticket (cold + an hour late): GPT missed the late-delivery voucher; llama3.2 gave both €5 vouchers but invented "so we can replace it".

**Step 15 results (2026-12-03, temperature 0, Reviewer on gpt-5.4-mini).** Tom (cold + an hour late), llama3.2 Writer, 3 rounds, 78 s, never approved: the Reviewer caught the invented "replace it" in round 1, but each rewrite added a new problem (an "investigate the delay" promise, then the late voucher twice). Priya, llama3.2 Writer: round 1 quoted the missing-item policy (caught), round 2 invented a "store credit policy" (caught); the Writer never called `GetOrderStatus` and the Reviewer didn't notice until we added rule 5; after that it flagged it every time, and llama3.2 replied by asking for the order number she had given (34 s). Both on gpt-5.4-mini (5.4 s): round 1 missed the late voucher (flagged), round 2 was the same draft and was approved. From tab 15 after rule 5 (7.0 s): a good draft with both vouchers was rejected for a missing lookup (Tom gave no number) and "refund timing" he never asked about.

**Step 16 results (2026-12-03, temperature 0).** Order 1002 cold + an hour late, gpt-5.4-mini: looked up the order and policy, then asked for 2 × `IssueVoucher` €5; after yes it asked for `SendReply` (both vouchers mentioned); after yes the outbox had 2 vouchers + 1 reply. Rejecting both vouchers with the reason "only the cold-food voucher applies": the next card was a `SendReply` saying "we've applied a €5 voucher", with an empty outbox. Card by card (`[true, false]`): one voucher issued, and the reply matched it. llama3.2 wrote "Call IssueVoucher with parameters {…}" as text: no approval request, empty outbox, reply promising two vouchers. Found while building it: tab 16 read the checkboxes after `run()` had cleared them, so an empty list meant "approve all" and both vouchers went out; fixed by reading them first. The session JSON (with the pending request under `_pendingApprovalRequests`) was about 5 KB.

**Step 17 results (2026-12-03, Microsoft.Extensions.AI.Evaluation 11.0.1, judge gpt-5.4-mini).** First 10 cases: 10/10 on both models, every equivalence 5 (llama3.2 72 s, gpt-5.4-mini 28 s); Bitcoin was stopped by the cut-off with no model call. With 2 harder cases (12): llama3.2 12/12 (average equivalence 4.92, one of the original 10 dropped to 4), gpt-5.4-mini 11/12 (63 s / 28 s). The cloud "fail" was a correct answer: both vouchers, both articles cited, but it said "more than 45 minutes after the promised time" instead of "late", so the string check failed it (equivalence 5). "How do I delete my account?" → "I don't know…" on both: equivalence 5, groundedness 2 (the judge marks a refusal as unsupported). llama3.2's allergy answer said "please contact us immediately" (not in the article) and still got 5/5. String checks only (`judge: false`), cloud: 11/12 in 12 s.

**Step 18 results (2026-12-03, OpenTelemetry 1.21.0, Priya's ticket on POST /agent).** Cloud, three runs after a restart: 7857 / 2756 / 3336 ms, tokens 933+118 each time. Run 1 spent 3362 ms in `SearchHelpCentre`, 3256 ms of it in the first `/api/embed` call (Ollama loading nomic-embed-text while step 9 stored the 10 articles); later searches took about 30 ms, and the two model calls were about 99% of each request (1.1–1.7 s each); tools 0–35 ms. Local: 23 929 ms, two llama3.2 calls of 12.8 s and 11.1 s, and no `execute_tool GetOrderStatus` span: the trace shows the skipped order lookup.
Again on 2026-12-23 with OpenAI embeddings: cloud 4658 / 2607 / 2663 ms, tokens 965+118 each time. Run 1 spent 1358 ms in `SearchHelpCentre` (two embedding calls: the 10 articles, then the question); later searches 300–440 ms. Local: 28 839 ms, two llama3.2 calls of about 14 s, and again no `GetOrderStatus` span.
Adding `Microsoft.Agents.AI` pulled in VectorData 10.10, which broke the Semantic Kernel vector connectors (1.74-preview, built for 10.1): steps 9–10 moved to `CommunityToolkit.VectorData.InMemory` / `.PgVector` (two `using` lines and `[VectorStoreVector(768, …)]`); same results after.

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
