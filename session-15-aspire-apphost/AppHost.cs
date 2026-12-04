// ★ Session 15: the whole support desk with one command.
//   dotnet run --project session-15-aspire-apphost      (or run "SupportDesk.AppHost: http" in Rider)
// Needs Docker running (for Postgres) and Ollama running (ollama serve), as in Sessions 4–5.
// The AppHost is a small C# program that DESCRIBES the app: which pieces exist, how they connect, what starts first.
// Aspire then starts them, hands each one its connection details, and opens a dashboard with logs and traces.
var builder = DistributedApplication.CreateBuilder(args);

// 1 · The vector store: Postgres with the pgvector extension, in a container.
//     Session 5 did this by hand: docker run -e POSTGRES_PASSWORD=… -p 5432:5432 pgvector/pgvector:pg17
var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector", "pg17")   // the same image as Session 5: Postgres 17 + the vector extension
    .WithDataVolume();                        // keep the table between runs (a Docker volume)
var pgvector = postgres.AddDatabase("pgvector");

// 2 · Ollama: already installed and running on this machine (Session 4). Aspire doesn't start it,
//     it only knows it exists, so the dashboard can show it and the API can be pointed at it.
var ollama = builder.AddExternalService("ollama", "http://localhost:11434/");

// 3 · Our API (session-3-ichatclient-api), unchanged except for one setting.
builder.AddProject<Projects.ChatApi>("api")
    .WithReference(pgvector)                          // → ConnectionStrings__pgvector, read by step 9
    .WaitFor(pgvector)                                // don't start the API until the database is ready
    .WithReference(ollama)
    .WithEnvironment("VectorStore__Provider", "Postgres")    // appsettings.json says InMemory; here we use the real store
    .WithEndpoint("http", e => e.IsProxied = false);         // the API pins http://localhost:5080 in appsettings.json:
                                                             // let it keep that port instead of Aspire's proxy taking it

builder.Build().Run();
