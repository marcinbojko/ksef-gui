using KSeFCli;

using Xunit;

namespace KSeFCli.Tests;

public class DescriptionRulesTests
{
    private static readonly List<(string, string)> Vin = [("VIN", "XP7YGCEK1RB526094")];

    [Fact]
    public void Resolve_MatchingKeyAndValue_ReturnsLabel()
    {
        List<DescriptionRule> rules = [new("VIN", "XP7YGCEK1RB526094", "WT191H")];
        Assert.Equal("WT191H", DescriptionRules.Resolve(Vin, rules));
    }

    [Fact]
    public void Resolve_IgnoresCaseAndWhitespace()
    {
        List<DescriptionRule> rules = [new(" vin ", "  xp7ygcek1rb526094", " WT191H ")];
        Assert.Equal("WT191H", DescriptionRules.Resolve(Vin, rules));
    }

    [Fact]
    public void Resolve_NoMatch_ReturnsEmpty()
    {
        List<DescriptionRule> rules = [new("VIN", "OTHER", "ZZ000")];
        Assert.Equal("", DescriptionRules.Resolve(Vin, rules));
    }

    [Fact]
    public void Resolve_WrongKey_DoesNotMatch()
    {
        List<DescriptionRule> rules = [new("Umowa", "XP7YGCEK1RB526094", "WT191H")];
        Assert.Equal("", DescriptionRules.Resolve(Vin, rules));
    }

    [Fact]
    public void Resolve_EmptyField_MatchesAnyKey()
    {
        List<(string, string)> info = [("Umowa", "5480322022/LU/571794 22/02/02")];
        List<DescriptionRule> rules = [new("", "5480322022/LU/571794 22/02/02", "LU329NE")];
        Assert.Equal("LU329NE", DescriptionRules.Resolve(info, rules));
    }

    [Fact]
    public void Resolve_EmptyValueRule_IsIgnored()
    {
        List<(string, string)> info = [("VIN", "")];
        List<DescriptionRule> rules = [new("VIN", "", "BAD")];
        Assert.Equal("", DescriptionRules.Resolve(info, rules));
    }

    [Fact]
    public void Resolve_FirstMatchingRuleWins()
    {
        List<DescriptionRule> rules =
        [
            new("VIN", "XP7YGCEK1RB526094", "FIRST"),
            new("VIN", "XP7YGCEK1RB526094", "SECOND"),
        ];
        Assert.Equal("FIRST", DescriptionRules.Resolve(Vin, rules));
    }

    [Fact]
    public void Resolve_NullRules_ReturnsEmpty() =>
        Assert.Equal("", DescriptionRules.Resolve(Vin, null));

    [Fact]
    public void BuildList_UnlabelledInvoice_KeepsSeparator()
    {
        string text = DescriptionRules.BuildList([("RL/35377/11/26", "LU329NE"), ("FV/1/11/26", "")]);
        Assert.Equal("- RL/35377/11/26 - LU329NE\r\n- FV/1/11/26 - \r\n", text);
    }

    [Fact]
    public void BuildList_NewlinesInValues_AreFlattened()
    {
        string text = DescriptionRules.BuildList([("A\nB", "x\r\ny")]);
        Assert.Equal("- A B - x  y\r\n", text);
    }

    private static readonly List<(string, string)> NoInfo = [];

    [Fact]
    public void Evaluate_SellerRule_LabelsBySellerName()
    {
        List<DescriptionRule> rules = [new("Sprzedawca", "ORLEN S.A.", "paliwo")];
        (bool ignored, string label) = DescriptionRules.Evaluate("orlen s.a. ", NoInfo, rules);
        Assert.False(ignored);
        Assert.Equal("paliwo", label);
    }

    [Fact]
    public void Evaluate_SellerRule_OtherSeller_NoLabel()
    {
        List<DescriptionRule> rules = [new("Sprzedawca", "ORLEN S.A.", "paliwo")];
        Assert.Equal((false, ""), DescriptionRules.Evaluate("Inna firma", NoInfo, rules));
    }

    [Fact]
    public void Evaluate_IgnoreBySeller_MarksIgnored()
    {
        List<DescriptionRule> rules = [new("Sprzedawca", "Spam Sp. z o.o.", "", true)];
        Assert.True(DescriptionRules.Evaluate("Spam Sp. z o.o.", NoInfo, rules).Ignored);
    }

    [Fact]
    public void Evaluate_IgnoreByAdditionalInfo_MarksIgnored()
    {
        List<DescriptionRule> rules = [new("VIN", "XP7YGCEK1RB526094", "", true)];
        Assert.True(DescriptionRules.Evaluate("X", Vin, rules).Ignored);
    }

    [Fact]
    public void Evaluate_IgnoreWinsRegardlessOfOrder()
    {
        List<DescriptionRule> rules =
        [
            new("VIN", "XP7YGCEK1RB526094", "WT191H"),
            new("Sprzedawca", "Spam", "", true),
        ];
        Assert.True(DescriptionRules.Evaluate("Spam", Vin, rules).Ignored);
    }

    [Fact]
    public void Evaluate_IgnoreByLabel_UsesTheAssignedDescription()
    {
        List<DescriptionRule> rules =
        [
            new("VIN", "XP7YGCEK1RB526094", "WT191H"),
            new("Opis", "wt191h", "", true),
        ];
        (bool ignored, string label) = DescriptionRules.Evaluate("X", Vin, rules);
        Assert.True(ignored);
        Assert.Equal("WT191H", label);
    }

    [Fact]
    public void Evaluate_IgnoreByLabel_WithoutLabel_DoesNotIgnore()
    {
        List<DescriptionRule> rules = [new("Opis", "WT191H", "", true)];
        Assert.False(DescriptionRules.Evaluate("X", Vin, rules).Ignored);
    }

    [Fact]
    public void Evaluate_IgnoreRuleNeverGivesALabel()
    {
        List<DescriptionRule> rules = [new("Sprzedawca", "Spam", "LABEL", true)];
        Assert.Equal("", DescriptionRules.Evaluate("Spam", NoInfo, rules).Label);
    }

    [Fact]
    public void NeedsXml_OnlyForAdditionalInfoRules()
    {
        Assert.False(DescriptionRules.NeedsXml([new("Sprzedawca", "A", "x"), new("Opis", "x", "", true)]));
        Assert.True(DescriptionRules.NeedsXml([new("VIN", "A", "x")]));
        Assert.True(DescriptionRules.NeedsXml([new("", "A", "x")]));
    }

    [Fact]
    public void Clean_IgnoreRule_DropsLabel()
    {
        DescriptionRule only = Assert.Single(DescriptionRules.Clean([new("Sprzedawca", "A", "stale", true)]));
        Assert.Equal(new DescriptionRule("Sprzedawca", "A", "", true), only);
    }

    [Fact]
    public void Clean_DropsRulesWithoutValueAndTrims()
    {
        List<DescriptionRule> cleaned = DescriptionRules.Clean(
            [new(" VIN ", " X ", " L "), new("VIN", "  ", "drop")]);
        DescriptionRule only = Assert.Single(cleaned);
        Assert.Equal(new DescriptionRule("VIN", "X", "L"), only);
    }
}
