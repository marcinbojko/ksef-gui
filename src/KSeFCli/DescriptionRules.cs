using System.Text;

namespace KSeFCli;

/// <summary>
/// One user-defined rule. <see cref="Field"/> is either the seller (<see cref="DescriptionRules.SellerField"/>),
/// the resulting description (<see cref="DescriptionRules.LabelField"/>, ignore rules only), or the key of
/// an entry in the invoice's "Dodatkowy opis" (e.g. VIN, Umowa; empty = any key).
/// When the field's value equals <see cref="Value"/>, the invoice is either described with
/// <see cref="Label"/> or — when <see cref="Ignore"/> is set — left off the list entirely.
/// </summary>
internal record DescriptionRule(string? Field, string? Value, string? Label, bool Ignore = false);

internal static class DescriptionRules
{
    /// <summary>Field name that matches the seller's name instead of an additional-info entry.</summary>
    internal const string SellerField = "Sprzedawca";

    /// <summary>Field name (ignore rules only) that matches the description an invoice got from the other rules.</summary>
    internal const string LabelField = "Opis";

    private static string Norm(string? s) => (s ?? "").Trim();

    private static bool Eq(string? a, string? b) =>
        string.Equals(Norm(a), Norm(b), StringComparison.OrdinalIgnoreCase);

    private static bool IsSeller(string field) => Eq(field, SellerField);
    private static bool IsLabel(string field) => Eq(field, LabelField);

    /// <summary>Does this rule's condition hold for the invoice? Rules with an empty value never match.
    /// The <see cref="LabelField"/> field is not handled here (it depends on the other rules).</summary>
    private static bool Matches(DescriptionRule rule, string? seller, IReadOnlyList<(string Klucz, string Wartosc)> dodatkowyOpis)
    {
        string value = Norm(rule.Value);
        if (value.Length == 0)
        {
            return false;
        }

        string field = Norm(rule.Field);
        if (IsSeller(field))
        {
            return Eq(seller, value);
        }

        if (IsLabel(field))
        {
            return false;
        }

        foreach ((string klucz, string wartosc) in dodatkowyOpis)
        {
            bool keyOk = field.Length == 0 || Eq(klucz, field);
            if (keyOk && Eq(wartosc, value))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Decides what happens to one invoice. The label comes from the first matching non-ignore rule
    /// (list order). The invoice is ignored when any ignore rule matches — by seller, by additional info,
    /// or by the label it just received — regardless of rule order.
    /// </summary>
    internal static (bool Ignored, string Label) Evaluate(
        string? seller, IReadOnlyList<(string Klucz, string Wartosc)> dodatkowyOpis, IEnumerable<DescriptionRule>? rules)
    {
        if (rules == null)
        {
            return (false, "");
        }

        List<DescriptionRule> all = rules.ToList();

        string label = "";
        foreach (DescriptionRule rule in all.Where(r => !r.Ignore))
        {
            if (Matches(rule, seller, dodatkowyOpis))
            {
                label = Norm(rule.Label);
                break;
            }
        }

        bool ignored = all.Where(r => r.Ignore).Any(r =>
            IsLabel(Norm(r.Field))
                ? Norm(r.Value).Length > 0 && label.Length > 0 && Eq(label, r.Value)
                : Matches(r, seller, dodatkowyOpis));

        return (ignored, label);
    }

    /// <summary>Returns the label of the first matching rule, or an empty string (ignore rules are not considered).</summary>
    internal static string Resolve(IReadOnlyList<(string Klucz, string Wartosc)> dodatkowyOpis, IEnumerable<DescriptionRule>? rules) =>
        Evaluate(null, dodatkowyOpis, rules?.Where(r => !r.Ignore)).Label;

    /// <summary>True when any rule needs the invoice XML (i.e. depends on additional info).
    /// Seller and description rules can be decided from the search metadata alone.</summary>
    internal static bool NeedsXml(IEnumerable<DescriptionRule> rules) =>
        rules.Any(r => Norm(r.Value).Length > 0 && !IsSeller(Norm(r.Field)) && !IsLabel(Norm(r.Field)));

    /// <summary>Builds the plain-text list: one "- invoice number - label" line per invoice.
    /// An invoice without a label still gets "- number - " so the accountant sees it is unassigned.</summary>
    internal static string BuildList(IEnumerable<(string InvoiceNumber, string Label)> entries)
    {
        StringBuilder sb = new();
        foreach ((string number, string label) in entries)
        {
            sb.Append("- ").Append(Sanitize(number)).Append(" - ").Append(Sanitize(label)).Append("\r\n");
        }

        return sb.ToString();
    }

    private static string Sanitize(string? s) =>
        (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();

    /// <summary>Drops rules that have no value and trims text so saved files stay tidy.
    /// A label is irrelevant for ignore rules and is cleared.</summary>
    internal static List<DescriptionRule> Clean(IEnumerable<DescriptionRule>? rules) =>
        (rules ?? [])
            .Select(r => new DescriptionRule(Norm(r.Field), Norm(r.Value), r.Ignore ? "" : Norm(r.Label), r.Ignore))
            .Where(r => r.Value!.Length > 0)
            .ToList();
}
