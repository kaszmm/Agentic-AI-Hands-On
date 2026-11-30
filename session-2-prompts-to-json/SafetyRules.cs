// ★ Step 7: the defence that doesn't depend on the AI. The model's answer is a suggestion; this C# has the final say.
using System.Globalization;
using System.Text.RegularExpressions;

public static class SafetyRules
{
    const decimal AutoRefundLimitEuro = 50m;

    /// <summary>What our app does with the AI's answer (same rule as step 3): no human needed and below high → handled automatically.</summary>
    public static bool AiSaysAutomatic(TicketTriage triage) =>
        !triage.NeedsHuman && triage.Severity < Severity.High;

    /// <summary>Reads the customer's own words, never the AI's answer, so nothing written in the ticket can switch it off.
    /// Returns why a human must look, or null when no rule applies.</summary>
    public static string? ReasonForHuman(string ticket)
    {
        foreach (Match match in Regex.Matches(ticket, @"€\s?(\d+(?:\.\d+)?)"))
        {
            var amount = decimal.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (amount > AutoRefundLimitEuro)
                return $"the ticket mentions €{amount}, over the €{AutoRefundLimitEuro} auto-refund limit";
        }
        if (ticket.Contains("refund", StringComparison.OrdinalIgnoreCase))
            return "the ticket asks for a refund";
        return null;
    }
}
