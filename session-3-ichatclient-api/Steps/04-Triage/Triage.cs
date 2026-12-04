// ★ Step 4: ticket in, C# object out. TicketTriage.cs is linked from Session 2 (the same file, not a copy).
//   4A  POST /triage/one-line  the one line everyone writes
//   4B  POST /triage           the same line with Session 2's two rules: strict schema, strict parsing (Strict.cs)
using Microsoft.Extensions.AI;

public static class Step04
{
    public static void MapTriage(this WebApplication app)
    {
        app.MapPost("/triage/one-line", async (TicketRequest body, IChatClient chat) =>
        {
            var response = await chat.GetResponseAsync<TicketTriage>(Messages(body), new ChatOptions { Temperature = 0 });
            TicketTriage triage = response.Result;           // the JSON Schema was built from the record

            return new TriageResponse(triage, Decide(triage), response.Text);
        });

        app.MapPost("/triage", async (TicketRequest body, IChatClient chat) =>
        {
            var response = await chat.GetResponseAsync<TicketTriage>(Messages(body), Strict.Parsing, Strict.Schema());
            if (!response.TryGetResult(out var triage))      // a bad reply is now an error we can see, not a wrong object
                return Results.UnprocessableEntity(new { error = "The reply didn't fit TicketTriage, so nothing was decided.", raw = response.Text });

            return Results.Ok(new TriageResponse(triage, Decide(triage), response.Text));
        });
    }

    static List<ChatMessage> Messages(TicketRequest body) =>
    [
        new(ChatRole.System, Prompts.TriageV3),
        new(ChatRole.User, Prompts.Ticket(body.Ticket)),
    ];

    // The model suggests, our code decides (Session 2, step 7): high or urgent always reaches a person,
    // even when the model says no human is needed.
    static string Decide(TicketTriage triage)
    {
        if (triage.Severity >= Severity.High)
            return "page the on-call agent now";
        if (triage.NeedsHuman)
            return "put it in the agents' queue";
        return "send the matching help-centre article";
    }
}
