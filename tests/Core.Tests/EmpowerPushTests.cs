using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Empower and its Push line (M1-20e Task 2; VG 6.5, 6.6): one Technique makes the weapon's push 2 squares. The line is the
/// verb's, so its movement is verb-sourced, and Empower is not offered on a hit that the line would not change.
/// </summary>
public class EmpowerPushTests
{
    private const string Warhammer = "item.weapon.warhammer";
    private const string Gatebreaker = "item.weapon.gatebreaker";

    private static ForcedMoved Moved(StepResult r) => Assert.Single(r.Events.OfType<ForcedMoved>());

    private static EmpowerApplied[] Applied(StepResult r) => [.. r.Events.OfType<EmpowerApplied>()];

    [Fact]
    public void Empower_makes_the_weapons_push_two_squares()
    {
        var asked = Attack(Hitting(seed => Scene(seed, Vanguard(Empower), Warhammer)));
        Assert.Equal(Empower, Offered(asked));
        Assert.Equal((1, 0), (Moved(Landed(R, asked)).Squares, Applied(Landed(R, asked)).Length));

        var r = Landed(R, asked, Empower);

        Assert.Equal((ForcedKind.Push, 2, ForcedStop.Full), (Moved(r).Kind, Moved(r).Squares, Moved(r).Stop));
        Assert.Equal(new GridPos(4, 1), r.State.FindUnit(F)!.Pos);
        Assert.Equal(["act.attack", Empower], Paid(r));
        Assert.Equal(1, Left(r.State));
        Assert.Equal([new EmpowerApplied(H, F, "verb.push")], Applied(r));

        // After what the hit does to its target, before the verb's closing event (W 7.5 steps 10 and 15).
        var types = Types(r);
        int line = Array.IndexOf(types, typeof(EmpowerApplied));
        Assert.True(Array.IndexOf(types, typeof(ForcedMoved)) < line && line < Array.IndexOf(types, typeof(VerbFired)));
    }

    /// <summary>The line is the verb's (VG 6.6): it marks the target moved for the round (W 7.2 rule 4), so no second push follows.</summary>
    [Fact]
    public void The_lines_push_is_verb_sourced()
    {
        var r = Landed(R, Attack(Hitting(seed => Scene(seed, Vanguard(Empower), Warhammer))), Empower);
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.VerbMoved));
    }

    /// <summary>
    /// Not offered (VG 6.5, "greyed when no line fires"): a weapon that already pushes 2 (Heavy Push), a verb whose line does not
    /// act (Parry), one with no line (Graze), and no weapon.
    /// </summary>
    [Theory]
    [InlineData(Warhammer, true)]
    [InlineData(Gatebreaker, false)]
    [InlineData("item.weapon.longsword", false)]
    [InlineData("item.weapon.greatsword", false)]
    [InlineData(null, false)]
    public void Empower_is_offered_where_the_line_adds_something(string? weapon, bool offered) =>
        Assert.Equal(offered ? Empower : null, Offered(Attack(Hitting(seed => Scene(seed, Vanguard(Empower), weapon)))));

    /// <summary>
    /// Not offered either where the push would end on the same square: the map's edge or a unit after one square, a target too
    /// large, one that a verb has moved this round, and a verb the attacker declined.
    /// </summary>
    [Fact]
    public void Empower_is_not_offered_when_the_target_goes_no_farther()
    {
        string? Offer(Unit? foe = null, Unit? third = null, Func<GameState, GameState>? change = null) =>
            Offered(Attack(Hitting(seed => (change ?? (s => s))(Scene(seed, Vanguard(Empower) with { Pos = Behind(foe) }, Warhammer, foe, third)))));

        Assert.Equal(Empower, Offer());
        Assert.Equal(Empower, Offer(ToughFoe(2, 4, 1)));
        Assert.Null(Offer(ToughFoe(2, 5, 1)));
        Assert.Null(Offer(third: ToughFoe(3, 4, 1)));
        Assert.Null(Offer(ToughFoe(2, 2, 1) with { Size = UnitSize.Huge }));
        Assert.Equal(Empower, Offer(ToughFoe(2, 2, 1) with { Size = UnitSize.Large }));
        Assert.Null(Offer(change: s => GameState.MarkRound(s, F, RoundKeys.VerbMoved)));

        GameState Make(ulong seed) => Scene(seed, Vanguard(Empower), Warhammer);
        static StepResult Declining(GameState s) => Engine.Apply(s, Command(H, F) with { DeclineVerb = true }, R);
        Assert.Null(Offered(Declining(Make(SeedWhere(Make, Declining, PlainHit)))));

        // A push stops before a stop-short square (CO 20.2), and one square is what the weapon gives.
        string? Before(int x)
        {
            var rules = R.WithStopShortSquares([new GridPos(x, 1)]);
            StepResult Strike(GameState s) => Use(rules, s, H, F);
            return Offered(Strike(Make(SeedWhere(Make, Strike, PlainHit))));
        }

        Assert.Equal((null, null, Empower), (Before(3), Before(4), Before(5)));
    }

    // The square west of the foe, where the hero stands.
    private static GridPos Behind(Unit? foe) => foe is null ? new GridPos(1, 1) : new GridPos(foe.Pos.X - 1, foe.Pos.Y);

    /// <summary>
    /// All of a hit's movement sums to 3 squares (W 7.2 rule 4; VG 6.4 rule 6): beside an attack that pushes 1 of its own the line
    /// makes 3, beside one that pushes 3 it adds nothing. A square more may also turn the move into a collision, which counts.
    /// </summary>
    [Fact]
    public void The_line_shares_the_three_squares_of_the_hit()
    {
        static StepResult With(GameState s, string id) => Engine.Apply(s, new UseAbilityCommand(H, id, new UnitsTarget([F])), R);
        StepResult Hit(string id, int x)
        {
            var made = Vanguard(Empower) with { Pos = new GridPos(x - 1, 1) };
            var hero = made with { Abilities = [.. made.Abilities.Append(id).Order(StringComparer.Ordinal)] };
            GameState Make(ulong seed) => Scene(seed, hero, Warhammer, ToughFoe(2, x, 1));
            return With(Make(SeedWhere(Make, s => With(s, id), PlainHit)), id);
        }

        var three = Hit(Shoving.Id, 2);
        Assert.Equal((3, 2), (Moved(Landed(R, three, Empower)).Squares, Moved(Landed(R, three)).Squares));

        Assert.Null(Offered(Hit(Sweep.Id, 2)));

        var wall = Hit(Shoving.Id, 4);
        Assert.Equal((2, 0), (Moved(Landed(R, wall)).Squares, Landed(R, wall).Events.OfType<Collided>().Count()));
        Assert.Equal((2, 1), (Moved(Landed(R, wall, Empower)).Squares, Landed(R, wall, Empower).Events.OfType<Collided>().Count()));
        Assert.Null(Offered(Hit(Shoving.Id, 5)));
    }

    /// <summary>VG 6.6: "Push (and the bash's Push)". A shield that bashes 2 squares by itself (Heavy Push) needs no line.</summary>
    [Theory]
    [InlineData("item.shield.shield", true)]
    [InlineData("item.shield.wicket_shield", false)]
    public void The_shield_bash_takes_the_push_line(string shield, bool offered)
    {
        static StepResult Bash(GameState s) => Use(R, s, H, F, AttackMode.Bash);
        GameState Make(ulong seed) => Scene(seed, Vanguard(Empower), null) is var s
            ? InFight(Arm(R, s with { Combat = null }, H, Longsword, shield), H, F) : s;

        var r = Bash(Make(SeedWhere(Make, Bash, PlainHit)));

        Assert.Equal(offered ? Empower : null, Offered(r));
        Assert.Equal(2, Moved(Landed(R, r, Empower)).Squares);
    }

    /// <summary>A hit that kills leaves the line nobody to push; the Technique stays spent, and no line is reported.</summary>
    [Fact]
    public void Empower_on_a_killing_hit_is_spent_and_reports_no_line()
    {
        var r = Landed(R, Attack(Hitting(seed => Scene(seed, Vanguard(Empower), Warhammer, ToughFoe(2, 2, 1) with { Hp = 1 }))), Empower);
        Assert.Single(r.Events.OfType<UnitDied>());
        Assert.Empty(Applied(r));
        Assert.Equal(1, Left(r.State));
    }

    /// <summary>
    /// Off the hero's turn the policy pays (VG 6.4 rule 5): <c>always</c> takes Empower on an opportunity attack, and
    /// <c>ifKills</c> never does, since the line deals no damage, on a foe that any hit may kill either.
    /// </summary>
    [Theory]
    [InlineData(OnHitPolicy.Always, 60, 2)]
    [InlineData(OnHitPolicy.IfKills, 60, 1)]
    [InlineData(OnHitPolicy.IfKills, 9, 1)]
    [InlineData(OnHitPolicy.Never, 60, 1)]
    public void An_opportunity_attack_pays_Empower_under_always_alone(OnHitPolicy policy, int hp, int squares)
    {
        GameState Make(ulong seed) =>
            InFight(Scene(seed, Vanguard(Empower) with { OffTurnOnHit = policy }, Warhammer, ToughFoe(2, 2, 1) with { Hp = hp }), F, H);
        static StepResult Leave(GameState x) => Step(R, x, F, Direction.E);

        var r = Leave(Make(SeedWhere(Make, Leave, x => PlainHit(x) && x.State.FindUnit(F) is not null)));

        Assert.Equal(squares, Moved(r).Squares);
        Assert.Equal(policy == OnHitPolicy.Always ? [Empower] : [], Paid(r));
        Assert.Equal(policy == OnHitPolicy.Always ? 1 : 0, Applied(r).Length);
    }

    /// <summary>
    /// What Empower is comes from the content: the ability of an option that names <c>verb.empower</c>, and the line at the rank
    /// the unit's level has reached. Neither the ability's id nor the class's is in the code.
    /// </summary>
    [Fact]
    public void Empower_and_its_line_come_from_the_content()
    {
        Assert.True(R.IsEmpower(Empower));
        Assert.False(R.IsEmpower(Hew) || R.IsEmpower(Press) || RulesContext.Empty.IsEmpower(Empower));
        Assert.Null(R.FindEmpowerLine("verb.graze"));

        string? Offer(RulesContext rules)
        {
            StepResult Strike(GameState s) => Use(rules, s, H, F);
            GameState Make(ulong seed) => Scene(seed, Vanguard(Empower), Warhammer);
            return Offered(Strike(Make(SeedWhere(Make, Strike, PlainHit))));
        }

        RulesContext With(string file, string from, string to) =>
            RulesContext.Create(ItemFixtures.RepositoryWith(EffectsEdit([]), ClassRecordKit.Swap(file, from, to)), items: ItemFixtures.All);
        const string Rank = "\"pushSquares\": [2],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": ";
        Assert.Null(Offer(With(EmpowerKind.File, Rank + "1", Rank + "2")));
        Assert.Equal(Empower, Offer(With(EmpowerKind.File, "\"pushSquares\": [2]", "\"pushSquares\": [3]")));
        Assert.Null(Offer(With(EmpowerKind.File, "\"pushSquares\": [2]", "\"pushSquares\": [1]")));
    }

    /// <summary>
    /// A line of two ranks, of 2 and 3 squares, the second from class level 2: the highest rank the level has reached gives the
    /// figure.
    /// </summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    public void The_highest_rank_reached_gives_the_figure(int level, int squares)
    {
        const string First = "\"pushSquares\": [2],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"forcedMovement.push\"]}";
        var rules = RulesContext.Create(
            ItemFixtures.RepositoryWith(
                EffectsEdit([]),
                ClassRecordKit.Swap(
                    EmpowerKind.File, First,
                    First.Replace("[2]", "[2, 3]", StringComparison.Ordinal) + ", {\"rank\": 2, \"minClassLevel\": 2, \"effectKinds\": [\"forcedMovement.push\"]}"),
                ClassRecordKit.Append("strings/en.json", ClassRecordKit.Row("empower.push.rank2.text", "Fixture.", "line"))),
            items: ItemFixtures.All);
        var made = Vanguard(Empower);
        var hero = made with { Stats = made.Stats with { Level = level } };
        StepResult Strike(GameState s) => Use(rules, s, H, F);
        GameState Make(ulong seed) => Scene(seed, hero, Warhammer);

        var asked = Strike(Make(SeedWhere(Make, Strike, PlainHit)));

        Assert.Equal(Empower, Offered(asked));
        Assert.Equal(squares, Moved(Landed(rules, asked, Empower)).Squares);
    }

    /// <summary>
    /// The larger figure counts (lead's call 6): a weapon that pushes 3 by itself is not cut to the line's 2, so the line adds
    /// nothing to it and is not offered; nor to a weapon of 2 squares when the line has 1.
    /// </summary>
    [Fact]
    public void A_weapon_that_pushes_farther_than_the_line_keeps_its_own_figure()
    {
        const string Rammer = "item.weapon.test_rammer";
        const string Ram = "{\"id\": \"prop.test_ram\", \"table\": \"verb\", \"verb\": \"verb.push\", \"value\": 1, \"wave\": \"M1\", "
            + "\"test\": [\"targeting\"], \"effectKinds\": [], \"pushSquares\": 3}";
        StepResult Hit(string weapon, params (string File, Func<string, string> Edit)[] edits)
        {
            var rules = RulesContext.Create(ItemFixtures.RepositoryWith([EffectsEdit([]), .. edits]), items: ItemFixtures.All);
            StepResult Strike(GameState s) => Use(rules, s, H, F);
            GameState Make(ulong seed) =>
                InFight(Arm(rules, Scene(seed, Vanguard(Empower), null) with { Combat = null }, H, weapon), H, F);
            return Strike(Make(SeedWhere(Make, Strike, PlainHit)));
        }

        var three = Hit(Rammer, [.. PropertyFixtures.Property(Ram, "Test Ram"), .. PropertyFixtures.Notable(Rammer, Warhammer, "common", "prop.test_ram")]);
        Assert.Null(Offered(three));
        Assert.Equal(3, Moved(three).Squares);

        var two = Hit(Gatebreaker, ClassRecordKit.Swap(EmpowerKind.File, "\"pushSquares\": [2]", "\"pushSquares\": [1]"));
        Assert.Null(Offered(two));
        Assert.Equal(2, Moved(two).Squares);
    }

    /// <summary>The text of a line that pushes states the figure its record holds, so the two are held together.</summary>
    [Fact]
    public void The_lines_that_push_state_their_records_figures()
    {
        string strings = ItemFixtures.RepositoryFiles.Single(f => f.Name == "strings/en.json").Text;
        int Squares(string verb) => Assert.Single(R.FindEmpowerLine(verb)!.PushSquares);
        Assert.Contains($"\"empower.push.rank1.text\", \"text\": \"Push the target up to {Squares("verb.push")} squares.\"", strings, StringComparison.Ordinal);
        Assert.Contains($"\"empower.receive.rank1.text\", \"text\": \"Push the mover {Squares("verb.receive")} square out of your zone.\"", strings, StringComparison.Ordinal);
    }
}
