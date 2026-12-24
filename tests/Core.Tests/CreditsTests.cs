using System.Text.RegularExpressions;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// W 19 and W-14: the credits carry the SRD 5.2.1 statement word for word (M1-16a plan call 9). SRD 5.2.1 asks
/// that no other attribution to Wizards be added, so no SRD 5.1 statement ships, and the second test pins the
/// ruled state (D-27, ruled 2026-12-09).
/// </summary>
public class CreditsTests
{
    private const string Srd521Statement =
        "This work includes material from the System Reference Document 5.2.1 (\"SRD 5.2.1\") by Wizards of the "
        + "Coast LLC, available at https://www.dndbeyond.com/srd. The SRD 5.2.1 is licensed under the Creative "
        + "Commons Attribution 4.0 International License, available at "
        + "https://creativecommons.org/licenses/by/4.0/legalcode.";

    private static string Credits() => File.ReadAllText(Path.Combine(RepoRoot.Find(), "CREDITS.md"));

    private static string Collapse(string text) => Regex.Replace(text, @"\s+", " ");

    [Fact]
    public void The_credits_carry_the_SRD_5_2_1_statement_word_for_word()
    {
        Assert.Contains(Srd521Statement, Collapse(Credits()), StringComparison.Ordinal);
    }

    [Fact]
    public void The_credits_add_no_other_Wizards_attribution()
    {
        Assert.Single(Regex.Matches(Credits(), "Wizards"));
    }

    [Fact]
    public void The_credits_name_the_armour_table()
    {
        Assert.Contains(
            "the armour table (the `srd` armour and shield families)",
            Collapse(Credits()),
            StringComparison.Ordinal);
    }

    // AR-45 (AR 15; M1-17d-1): Fitted adapts Mithral Armor and Adamant adapts Adamantine Armor (SRD 5.2.1, Magic Items).
    [Fact]
    public void The_credits_name_the_magic_item_mechanisms()
    {
        Assert.Contains(
            "the magic-item mechanisms of the Fitted (Mithral Armor) and Adamant (Adamantine Armor) properties",
            Collapse(Credits()),
            StringComparison.Ordinal);
    }

    // CN 17 (M1-18a): the Healing Potion adapts the Potion of Healing (SRD 5.2.1, Adventuring Gear, p. 99).
    [Fact]
    public void The_credits_name_the_Healing_Potion()
    {
        Assert.Contains(
            "properties, the Healing Potion (Potion of Healing),",
            Collapse(Credits()),
            StringComparison.Ordinal);
    }

    // D-02 (M1-19a, M1-19b): the Shove and the Grapple adapt two options of the Unarmed Strike (SRD 5.2.1, Rules Glossary,
    // p. 190).
    [Fact]
    public void The_credits_name_the_Shove_and_the_Grapple()
    {
        Assert.Contains(
            "the Shove and the Grapple (Unarmed Strike)",
            Collapse(Credits()),
            StringComparison.Ordinal);
    }

    // VG 18.1 (M1-20a-1): Patch Up adapts Second Wind and Onslaught adapts Action Surge (SRD 5.2.1, Fighter, p. 48).
    [Fact]
    public void The_credits_name_Patch_Up_and_Onslaught()
    {
        Assert.Contains(
            "Patch Up (Second Wind), Onslaught (Action Surge),",
            Collapse(Credits()),
            StringComparison.Ordinal);
    }

    // The SRD 5.2.1 check of the universal actions (M1-19b; Vanguard design 18.1). Frighten and Rally are not SRD actions;
    // the off-hand attack is the Light property, inside "the weapon table".
    [Fact]
    public void The_credits_name_the_universal_actions()
    {
        string credits = Collapse(Credits());
        Assert.Contains(
            "the universal actions (Attack, Dash, Disengage, Dodge, Drop prone, Hide, Search and the opportunity attack)",
            credits,
            StringComparison.Ordinal);
        Assert.Contains(" are adapted from SRD 5.2.1.", credits, StringComparison.Ordinal);
    }
}
