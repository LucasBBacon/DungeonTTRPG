using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The step-7 choice of a Vanguard as its class makes it (M1-20d Task 3, M1-20e Task 8; VG 6.4, W 7.5 step 7): the weapon's own
/// charge if it has one, then Empower where a line fires, then Hew, then Press, at most one <c>onHit</c> charge of any kind for
/// one hit, each Technique paid from the two of a rest.
/// </summary>
public class TechniqueChoiceTests
{
    private static readonly Unit Granted = ClassFixtures.Created(1, 1, 1);

    // The candidates the hit asks about, in order, each declined.
    private static List<string> Offers(StepResult r)
    {
        var offers = new List<string>();
        while (r.State.Pending is { Kind: DecisionKind.OnHit } pending)
        {
            offers.Add(r.State.Resolution!.Candidate);
            r = Engine.Apply(r.State, new AnswerDecisionCommand(pending.Id, Resolution.Decline), R);
        }

        return offers;
    }

    [Fact]
    public void A_created_Vanguard_is_asked_about_Hew_and_then_Press()
    {
        var asked = Attack(Hitting(seed => Scene(seed, Granted)));
        Assert.Equal([Hew, Press], Offers(asked));

        // Taking one ends the hit's choice.
        Assert.Equal(["act.attack", Hew], Paid(Landed(R, asked, Hew, Press)));
        Assert.Equal(["act.attack", Press], Paid(Landed(R, asked, Press)));
    }

    /// <summary>
    /// Since M1-20e a weapon whose Empower line would act asks about Empower before Hew and Press (VG 6.5). The pool, and the place of the hit's one
    /// charge, are the others': Empower and Press never join one hit, so a weapon that pushes goes 2 squares and never 3.
    /// </summary>
    [Fact]
    public void A_weapon_with_a_line_that_acts_is_asked_about_Empower_first()
    {
        var asked = Attack(Hitting(seed => Scene(seed, Granted, "item.weapon.warhammer")));
        Assert.Equal([Empower, Hew, Press], Offers(asked));

        var r = Landed(R, asked, Empower, Hew, Press);
        Assert.Equal(["act.attack", Empower], Paid(r));
        Assert.Equal((1, 2), (Left(r.State), Assert.Single(r.Events.OfType<ForcedMoved>()).Squares));
        Assert.Equal(["act.attack", Hew], Paid(Landed(R, asked, Hew, Press)));
    }

    /// <summary>
    /// A weapon's own charge is an <c>onHit</c> charge like any other, and the first asked about: it takes the hit's one place (M1-16b owner answer 7, kept
    /// at the M1-20d reread; VG 6.4 rule 2 caps Techniques only).
    /// </summary>
    [Fact]
    public void A_gear_charge_and_a_Technique_never_join_one_hit()
    {
        const string Thunderous = "ability.item.thunderous";
        var asked = Attack(Hitting(seed => Scene(seed, Granted, "item.weapon.thudding_greatclub")));
        Assert.Equal([Thunderous, Empower, Hew, Press], Offers(asked));

        var gear = Landed(R, asked, Thunderous, Empower, Hew, Press);
        Assert.Equal(["act.attack", Thunderous], Paid(gear));
        Assert.Single(gear.Events.OfType<ItemChargeSpent>());
        Assert.Equal(2, Left(gear.State));

        var hew = Landed(R, asked, Hew);
        Assert.Equal(["act.attack", Hew], Paid(hew));
        Assert.Empty(hew.Events.OfType<ItemChargeSpent>());

        // Empower on the item's hit pays a Technique, not the item's charge, and applies the verb's line alone.
        var empower = Landed(R, asked, Empower);
        Assert.Equal(["act.attack", Empower], Paid(empower));
        Assert.Empty(empower.Events.OfType<ItemChargeSpent>());
        Assert.Equal("verb.topple", Assert.Single(empower.Events.OfType<EmpowerApplied>()).VerbId);
    }

    [Fact]
    public void Two_Techniques_last_two_hits()
    {
        var s = Hitting(seed => Pools.Spend(R, Scene(seed, Granted), H, Pool, 1).Next);
        var last = Landed(R, Attack(s), Hew);
        Assert.Equal(0, Left(last.State));

        Assert.Empty(Offers(Attack(Hitting(seed => Pools.Spend(R, Scene(seed, Granted), H, Pool, 2).Next))));
    }

    /// <summary>
    /// Under <c>always</c> the first charge in the walk is paid: Empower where its line fires, else Hew, which goes before Press.
    /// Under <c>ifKills</c> a charge without damage is never paid, so Empower is not, and Hew goes only where it may kill.
    /// </summary>
    [Theory]
    [InlineData(Longsword, OnHitPolicy.Always, 60, Hew)]
    [InlineData("item.weapon.warhammer", OnHitPolicy.Always, 60, Empower)]
    [InlineData("item.weapon.warhammer", OnHitPolicy.IfKills, 60, null)]
    [InlineData("item.weapon.warhammer", OnHitPolicy.IfKills, 12, Hew)]
    public void An_opportunity_attack_takes_the_first_charge_its_policy_allows(string weapon, OnHitPolicy policy, int hp, string? paid)
    {
        GameState Make(ulong seed) => InFight(Scene(seed, Granted with { OffTurnOnHit = policy }, weapon, ToughFoe(2, 2, 1) with { Hp = hp }), F, H);
        static StepResult Leave(GameState x) => Step(R, x, F, Direction.E);
        Assert.Equal(paid is null ? [] : [paid], Paid(Leave(Make(SeedWhere(Make, Leave, PlainHit)))));
    }

    /// <summary>The line of a Technique repeats the figure of its record, so the two are held together.</summary>
    [Fact]
    public void The_lines_of_Hew_and_Press_state_their_records_figures()
    {
        string strings = ItemFixtures.RepositoryFiles.Single(f => f.Name == "strings/en.json").Text;
        var (hew, press) = (R.Ability(Hew).Damage.Single(), R.Ability(Press).ForcedMovement.Single());
        Assert.Contains($"\"option.vanguard.hew.rank1.text\", \"text\": \"The hit deals {hew.Dice}d{hew.Sides} more damage", strings, StringComparison.Ordinal);
        Assert.Contains($"\"option.vanguard.press.rank1.text\", \"text\": \"Push the target {press.Squares} square.\"", strings, StringComparison.Ordinal);
    }
}
