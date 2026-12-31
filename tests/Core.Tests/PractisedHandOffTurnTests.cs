using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.HandKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Practised Hand off the hero's turn (M1-21e Task 4; VG 7.12): on a Receive's hit it applies the line by itself, on a target that is no
/// minion; on an opportunity attack never. The hero (unit 1) stands at (1,1). With a pike it Receives the foe (unit 2) that steps from (4,1)
/// to (3,1), and the line pushes the foe back out.
/// </summary>
public class PractisedHandOffTurnTests
{
    private static GameState Entering(
        ulong seed, OnHitPolicy policy = OnHitPolicy.Never, string[]? charges = null, Unit? foe = null, string? talent = null, Unit? hero = null) =>
        InFight(Scene(seed, (hero ?? Weaponmaster(charges ?? [Empower], talent)) with { OffTurnOnHit = policy }, Pike, foe ?? ToughFoe(2, 4, 1)), F, H);

    private static StepResult Enter(GameState s) => Enter(D, s);

    private static StepResult Enter(RulesContext rules, GameState s) => Step(rules, s, F, Direction.W);

    private static bool Struck(StepResult r) => r.Events.OfType<AttackRolled>().Any() && PlainHit(r);

    // The first Receive of the scenes `make` builds that is a plain hit, or what `wanted` says.
    private static StepResult Received(Func<ulong, GameState> make, RulesContext? rules = null, Func<StepResult, bool>? wanted = null)
    {
        var r = Enter(rules ?? D, make(SeedWhere(make, s => Enter(rules ?? D, s), wanted ?? Struck)));
        Assert.Equal(AttackRole.Receive, r.Events.OfType<AttackDeclared>().Single().Role);
        Assert.Null(r.State.Pending);
        return r;
    }

    /// <summary>Under every policy for Techniques the Receive's hit takes it: no question, no Technique, no Momentum, and one that is held stays.</summary>
    [Theory]
    [InlineData(OnHitPolicy.Never)]
    [InlineData(OnHitPolicy.IfKills)]
    [InlineData(OnHitPolicy.Always)]
    public void A_Receive_takes_it_by_itself(OnHitPolicy policy)
    {
        var r = Received(seed => Entering(seed, policy, [Empower, Hew, Press]));
        Assert.Equal(
            [
                typeof(UnitMoved), typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled), typeof(TurnAllowanceSpent), typeof(DamageRolled),
                typeof(DamageDealt), typeof(UnitMoved), typeof(ForcedMoved), typeof(EmpowerApplied),
            ],
            Types(r));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Contains(new EmpowerApplied(H, F, VerbIds.Receive), r.Events);
        Assert.Equal((1, new GridPos(4, 1)), (Moved(r).Squares, r.State.FindUnit(F)!.Pos));
        Assert.Equal((2, null, 0), Purse(r.State));

        var held = Received(seed => WithMomentum(Entering(seed, policy), F));
        Assert.Equal((2, new Momentum(F, 1), 0), Purse(held.State));
    }

    /// <summary>Once it is spent, on the hero's own turn before, the Receive is the policy's again: a Technique under always, nothing under never.</summary>
    [Theory]
    [InlineData(OnHitPolicy.Never, 2)]
    [InlineData(OnHitPolicy.Always, 1)]
    public void Spent_it_leaves_the_hit_to_the_policy(OnHitPolicy policy, long techniques)
    {
        var r = Received(seed => HandSpent(Entering(seed, policy)));
        Assert.Equal((techniques, null, 0), Purse(r.State));
        Assert.Empty(r.Events.OfType<TurnAllowanceSpent>());
        Assert.Equal(policy == OnHitPolicy.Always ? 1 : 0, r.Events.OfType<ForcedMoved>().Count());
    }

    /// <summary>It needs no Technique: with none left the Receive's hit takes it, under always too, whose own charge cannot be paid.</summary>
    [Fact]
    public void With_no_Technique_left_a_Receive_takes_it()
    {
        var r = Received(seed => Spent(Entering(seed, OnHitPolicy.Always), 2));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Equal((0, null, 0), Purse(r.State));
    }

    /// <summary>A crit takes it as any hit does.</summary>
    [Fact]
    public void A_Receive_that_crits_takes_it()
    {
        var r = Received(seed => Entering(seed), wanted: r => r.Events.OfType<AttackRolled>().Any() && Rolled(r).Crit);
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Contains(new EmpowerApplied(H, F, VerbIds.Receive), r.Events);
    }

    /// <summary>
    /// Under ifKills a charge whose damage could make the kill goes first, and the allowance stays; where none could, Practised Hand takes
    /// the hit. Under always it goes before every charge, the killing one too: the free one first.
    /// </summary>
    [Fact]
    public void Only_a_charge_that_could_kill_goes_before_it()
    {
        // The pike deals 1d10 and 3, so at least 4; 15 HP is past its greatest and within that of Hew's die more.
        static Unit Weak() => ToughFoe(2, 4, 1) with { Hp = 15 };
        var kills = Received(seed => Entering(seed, OnHitPolicy.IfKills, [Empower, Hew], Weak()));
        Assert.Equal([typeof(AbilityCostPaid)], Payments(kills).Select(e => e.GetType()));
        Assert.Contains(Hew, Paid(kills));
        Assert.Equal((1, 1), (Left(kills.State), HandLeft(kills.State)));

        var cannot = Received(seed => Entering(seed, OnHitPolicy.IfKills, [Empower, Hew]));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(cannot));

        var always = Received(seed => Entering(seed, OnHitPolicy.Always, [Empower, Hew], Weak()));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(always));
        Assert.Equal(2, Left(always.State));
    }

    /// <summary>A weapon's own charge, which always would pay before Empower, stays too.</summary>
    [Fact]
    public void It_goes_before_a_weapons_own_charge()
    {
        const string KeepBackPike = "item.weapon.test_keep_back_pike";
        var rules = RulesContext.Create(
            ItemFixtures.RepositoryWith([EffectsEdit([]), .. PropertyFixtures.Notable(KeepBackPike, Pike, "common", "prop.keep_back")]),
            items: ItemFixtures.All);
        GameState Make(ulong seed)
        {
            var hero = Weaponmaster([Empower]) with { OffTurnOnHit = OnHitPolicy.Always };
            var s = Arm(rules, GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 4, 1)], seed, hero: H), H, KeepBackPike);
            return InFight(Give(s, F, AbilityFixtures.Exposed), F, H);
        }

        var r = Received(Make, rules);
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
        var spent = Received(seed => HandSpent(Make(seed)), rules);
        Assert.Single(spent.Events.OfType<ItemChargeSpent>());
    }

    /// <summary>
    /// An opportunity attack never takes it, whatever the line and the policy; the policy's Technique is paid as before. A foe that leaves
    /// is stopped where the weapon's own push puts it: one square on with the warhammer, two where the policy paid for its line, and with
    /// the greataxe, which pushes nothing, where it stood.
    /// </summary>
    [Theory]
    [InlineData(Warhammer, OnHitPolicy.Never, 2, 3)]
    [InlineData(Warhammer, OnHitPolicy.IfKills, 2, 3)]
    [InlineData(Warhammer, OnHitPolicy.Always, 1, 4)]
    [InlineData(Greataxe, OnHitPolicy.Never, 2, 2)]
    [InlineData(Greataxe, OnHitPolicy.Always, 1, 2)]
    public void An_opportunity_attack_never_takes_it(string weapon, OnHitPolicy policy, long techniques, int column)
    {
        // For the greataxe unit 3 stands at (0,1), where only Cleave's line reaches it.
        GameState Leaving(ulong seed) => InFight(
            Scene(seed, Weaponmaster([Empower]) with { OffTurnOnHit = policy }, weapon, third: weapon == Greataxe ? ToughFoe(3, 0, 1) : ToughFoe(3, 6, 2)), F, H, X);
        static StepResult Leave(GameState s) => Step(D, s, F, Direction.E);
        static bool First(StepResult r) => r.Events.OfType<AttackRolled>().FirstOrDefault()?.Result is { Hit: true, Crit: false };

        var r = Leave(Leaving(SeedWhere(Leaving, Leave, First)));
        Assert.Equal(AttackRole.Opportunity, r.Events.OfType<AttackDeclared>().First().Role);
        Assert.Equal((techniques, null, 1), Purse(r.State));
        Assert.Equal(policy == OnHitPolicy.Always ? 1 : 0, r.Events.OfType<EmpowerApplied>().Count());
        Assert.Single(r.Events.OfType<MovementStopped>());
        Assert.Equal(new GridPos(column, 1), r.State.FindUnit(F)!.Pos);
    }

    /// <summary>
    /// Not on a minion (VG 7.12, nonMinion). The shipped Receive never answers one, so the verb's own filter is lifted here.
    /// </summary>
    [Theory]
    [InlineData(UnitRank.Minion, 1)]
    [InlineData(UnitRank.Standard, 0)]
    [InlineData(UnitRank.Elite, 0)]
    [InlineData(UnitRank.Boss, 0)]
    public void A_minion_is_not_worth_it(UnitRank rank, long left)
    {
        var rules = RulesOn(("items/verbs.json", UnfilteredReceive));
        var r = Received(seed => Entering(seed, foe: ToughFoe(2, 4, 1) with { Rank = rank }), rules);
        Assert.Equal(left, HandLeft(r.State));
        Assert.Equal(1 - left, r.Events.OfType<EmpowerApplied>().Count());
    }

    // The verbs with the filter of verb.receive's policy taken off.
    private static string UnfilteredReceive(string text)
    {
        int at = text.IndexOf("\"nonMinion\"", text.IndexOf("\"verb.receive\"", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.True(at > 0);
        return text[..at] + "\"none\"" + text[(at + "\"nonMinion\"".Length)..];
    }

    /// <summary>
    /// It is not spent where the line would not act (the entrant has been moved by a verb this round), where the line is not payable, by a
    /// hero without the subclass, or by one that holds no Empower.
    /// </summary>
    [Fact]
    public void Where_it_may_not_pay_it_is_kept()
    {
        void Kept(Func<ulong, GameState> make, RulesContext? rules = null)
        {
            var r = Received(make, rules);
            Assert.Empty(Payments(r));
            Assert.Empty(r.Events.OfType<ForcedMoved>());
        }

        const string ReceiveLine = "\"payable\": true, \"pushSquares\": [1]";
        Kept(seed => GameState.MarkRound(Entering(seed), F, RoundKeys.VerbMoved));
        Kept(seed => Entering(seed), RulesOn(Swap("classes/empower.json", ReceiveLine, ReceiveLine.Replace("true", "false", StringComparison.Ordinal))));
        Kept(seed => Entering(seed, hero: Weaponmaster([Empower], subclass: null)));
        Kept(seed => Entering(seed, charges: [Hew, Press]));
    }

    /// <summary>An entrant that falls is pushed nowhere, and the allowance is used up, as a Technique would be.</summary>
    [Fact]
    public void An_entrant_that_falls_uses_it_up()
    {
        var r = Received(seed => Entering(seed, foe: ToughFoe(2, 4, 1) with { Hp = 1 }));
        Assert.Null(r.State.FindUnit(F));
        Assert.Equal((2, null, 0), Purse(r.State));
        Assert.Empty(r.Events.OfType<EmpowerApplied>());
    }

    /// <summary>With Drive Through beside it, the Receive's push gets no Shove, and that allowance stays (VG 7.6: a Receive hits past its reach).</summary>
    [Fact]
    public void Drive_Through_does_not_follow_a_Receive()
    {
        var r = Received(seed => Entering(seed, talent: Drive));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Equal((1, 0), (Allowance(r.State), HandLeft(r.State)));
        Assert.Empty(r.Events.OfType<SkillContested>());
    }

    /// <summary>What the Receive spends is back at the hero's turn, so a round may see it once off the turn and once on the next.</summary>
    [Fact]
    public void The_next_own_turn_gives_it_back()
    {
        var s = Received(seed => Entering(seed)).State;
        Assert.Equal(0, HandLeft(s));
        s = Engine.Apply(s, new EndTurnCommand(F), D).State;
        Assert.Equal((H, 1), (s.Combat!.CurrentUnit, HandLeft(s)));
    }
}
