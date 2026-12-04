# Session 15 · the support desk with .NET Aspire

One command starts everything the Session 3 API needs:

```
dotnet run --project session-15-aspire-apphost
```

or run **SupportDesk.AppHost: https** in Rider. Open the dashboard link it prints (it carries a login token), then the API at http://localhost:5080 as before.

## What it starts

| Resource | What it is |
|---|---|
| `postgres` | Postgres 17 with pgvector (`pgvector/pgvector:pg17`) in Docker, data kept in a Docker volume |
| `pgvector` | the database inside it; the API gets `ConnectionStrings__pgvector` |
| `ollama` | an external service: the Ollama already running on this machine (`ollama serve`) |
| `api` | `session-3-ichatclient-api`, with `VectorStore__Provider=Postgres` |

Everything is in [AppHost.cs](AppHost.cs). The API has no Aspire package; it only reads the environment variables Aspire sets. Because Aspire also sets `OTEL_EXPORTER_OTLP_ENDPOINT`, step 18's traces show up in the dashboard.

## Before you run it

- Docker Desktop running, and `ollama serve` running.
- Nothing else on port 5080 (stop the API in Rider first).
- First run only: Windows asks to trust the ASP.NET development certificate. Say yes, or run `dotnet dev-certs https --trust` once.

## Problems we hit (2026-12-03, Aspire 17.0.0)

- `Projects.ChatApi` didn't exist: the project reference needs `IsAspireProjectResource="true"`.
- The `http` launch profile is refused ("applicationUrl must be an https address…") unless `ASPIRE_ALLOW_UNSECURED_TRANSPORT` is set. Use the `https` profile.
- Every request to 5080 timed out and the API ended as *Finished*: the API's `appsettings.json` pins `"Urls": "http://localhost:5080"`, which clashed with the proxy Aspire put on 5080. Fixed with `.WithEndpoint("http", e => e.IsProxied = false)`.

## Results (2026-12-03)

4 of 4 resources running. Second start: the API answered 9.4 s after `dotnet run` (image already on the laptop). First search stored the 10 articles in Postgres in 3.5 s and searched in 56 ms; top hit for "my refund has not arrived": [4] When will I get my refund? (0.719). Priya's ticket on `POST /agent`, cloud lane: 4.8 s, correct reply. In the dashboard, the `/agent` trace had 10 spans (invoke_agent, two chat calls, two tools, HTTP), with the calls to Ollama attributed to the `ollama` resource.
