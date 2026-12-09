using System.Text.RegularExpressions;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// W 19 and W-14: the credits carry the SRD 5.2.1 statement word for word (M1-16a plan call 9). SRD 5.2.1 asks
/// that no other attribution to Wizards be added, so the SRD 5.1 statement waits on open decision D-27, and
/// the second test pins today's state until that ruling.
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
}
