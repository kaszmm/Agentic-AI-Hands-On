// ★ Step 9 (Session 5): the help centre. Step 3's policy was 6 lines in a prompt; a real help centre has
//   hundreds of articles, far too many to paste into every call. So we store them as vectors and look up
//   only the few that match the customer's question. Here: 10 short articles, the 8–10 the assignment asks for.
using Microsoft.Extensions.VectorData;

/// <summary>One row in the vector store. The attributes tell ANY store (in-memory, Postgres, …) what each property is.</summary>
public sealed class HelpArticle
{
    [VectorStoreKey]
    public int Id { get; set; }

    [VectorStoreData]
    public string Title { get; set; } = "";

    [VectorStoreData]
    public string Text { get; set; } = "";

    // The meaning of Title + Text as 768 numbers. Cosine similarity: same direction = same meaning.
    // 768 = what nomic-embed-text returns; OpenAI's text-embedding-3-small is asked for 768 too (AiProvider.cs).
    [VectorStoreVector(Dimensions: 768, DistanceFunction = DistanceFunction.CosineSimilarity)]
    public ReadOnlyMemory<float> Embedding { get; set; }
}

public static class HelpCentre
{
    // The same facts as step 3's policy (Prompts.cs), plus a few more. Written the way a help centre is written,
    // NOT the way customers talk: "never arrived" here, "my burger never showed up" in the tickets.
    public static readonly HelpArticle[] Articles =
    [
        new() { Id = 1,  Title = "Late delivery",
                         Text = "If your order arrives more than 45 minutes after the promised time, we apologise and add a €5 voucher to your account." },
        new() { Id = 2,  Title = "Missing or wrong item",
                         Text = "If an item is missing from your bag or you received the wrong dish, we refund that item. You don't need to send anything back." },
        new() { Id = 3,  Title = "Cold food",
                         Text = "Food that arrives cold gets an apology and a €5 voucher. Tell us which dish it was." },
        new() { Id = 4,  Title = "When will I get my refund?",
                         Text = "Refunds go back to the card you paid with within 3 to 5 working days. Your bank may take a little longer to show it." },
        new() { Id = 5,  Title = "Delivery hours",
                         Text = "We deliver from 10:00 to 23:00, every day of the week, including public holidays." },
        new() { Id = 6,  Title = "Allergies and food poisoning",
                         Text = "If you had an allergic reaction or feel unwell after eating, a human agent calls you back within 1 hour. Keep the packaging." },
        new() { Id = 7,  Title = "Change your email or password",
                         Text = "Go to Settings, then Account. A verification link is sent to the new email address before the change takes effect." },
        new() { Id = 8,  Title = "Someone else is using my account",
                         Text = "If you see orders you didn't place, log out of all devices in Settings and reset your password. We lock the account until an agent checks it." },
        new() { Id = 9,  Title = "Charged twice",
                         Text = "A second charge is usually a temporary hold that disappears within 48 hours. If it is still there after that, we refund it. Payment error code PAY-402." },
        new() { Id = 10, Title = "Messages asking for card details",
                         Text = "We never ask for your card number, PIN or password by text, email or phone. Don't reply, and report the message to us." },
    ];
}
