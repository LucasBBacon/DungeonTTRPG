using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Onslaught and Patch Up in play (M1-20b Task 5; VG 7.2, 7.3; AB 6.4): a Vanguard as a run starts it, kit in hand, with a
/// tough foe on its east side. Onslaught shares a turn with no other camp spend (roadmap M1-20 Done-when), is had once per
/// camp, and the two replay and survive a save at every command.
/// </summary>
public class VanguardKitTests
{
    private const string Onslaught = "ability.vanguard.onslaught";
    private const string PatchUp = "ability.vanguard.patch_up";
    private const string Rite = "test.rite";
    private const string RitePool = "pool.test_rite";
    private const string Bolt = "test.bolt";

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    // The shipped rules, and two more abilities that spend one more camp pool: M1's content has Onslaught's alone.
    private static readonly RulesContext R = RulesOn(ItemFixtures.Repository());

    // As R, with the Toll-Taker's Shield granting a second onslaught record in place of Raise. No shipped property does.
    private static readonly RulesContext Gear = RulesOn(ItemFixtures.RepositoryWith(ClassRecordKit.Swap(
        "abilities/abilities.json",
        "\"cost\": \"bonus\", \"target\": {\"shape\": \"self\"}, \"hook\": \"raise\"",
        "\"cost\": \"none\", \"pool\": {\"id\": \"pool.surge\", \"count\": 1}, \"target\": {\"shape\": \"self\"}, "
            + "\"hook\": \"onslaught\"")));

    private static RulesContext RulesOn(ContentSet content) => RulesContext.Create(
        content,
        pools: [new(RitePool, RefillTag.Camp, _ => 1)],
        abilities:
        [
            new AbilityDefinition(
                AbilityFixtures.File, Rite, AbilityKind.Limited, new AbilityCost(CostKind.Bonus), new PoolUse(RitePool, 1),
                new TargetSpec(TargetShape.Self, 0, 0, 0, false), null, [], [], null),
            new AbilityDefinition(
                AbilityFixtures.File, Bolt, AbilityKind.Limited, new AbilityCost(CostKind.Action), new PoolUse(RitePool, 1),
                new TargetSpec(TargetShape.Single, 1, 1, 0, false), null, [new DamagePart(DamageType.Fire, 0, 0, 1)], [], null),
        ]);

    private static UseAbilityCommand Self(string id) => new(H, id, new SelfTarget());

    private static GameState Fight(int hp = 21)
    {
        var s = ClassFixtures.Started(null, ToughFoe(2, 2, 1));
        var u = s.FindUnit(H)!;
        return InFight(
            s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Hp = hp, Abilities = [.. u.Abilities, Rite] }) }, H, F);
    }

    private static GameState Ok(GameState s, Command c, RulesContext? rules = null)
    {
        var r = Engine.Apply(s, c, rules ?? R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static (long Surge, long SecondWind) Left(GameState s) =>
        (Pools.Current(R, s, H, "pool.surge"), Pools.Current(R, s, H, "pool.second_wind"));

    /// <summary>
    /// The roadmap's box: Onslaught cannot be combined with another camp spend, whichever comes first (AB 6.4). The refused use
    /// keeps its pool, and the next turn allows it.
    /// </summary>
    [Theory]
    [InlineData(Onslaught, Rite, RitePool)]
    [InlineData(Rite, Onslaught, "pool.surge")]
    public void Onslaught_and_another_camp_spend_share_no_turn(string first, string second, string pool)
    {
        var s = Fight();
        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, s, H, second));

        s = Ok(s, Self(first));

        Assert.Equal(CommandError.CampSpendUsed, AbilityUse.CheckUsable(R, s, H, second));
        AssertRefused(R, s, Self(second), CommandError.CampSpendUsed);
        Assert.Equal(1, Pools.Current(R, s, H, pool));

        s = Ok(Ok(Ok(s, new EndTurnCommand(H)), new EndTurnCommand(F)), Self(second));
        Assert.Equal(0, Pools.Current(R, s, H, pool));
    }

    /// <summary>
    /// An item's Onslaught is a camp spend too: the item's charge is paid on top of the unit's camp pool, not in its place. So
    /// it shares a turn with no other camp spend, in either order, and gives a Vanguard no second Onslaught: both spend
    /// <c>pool.surge</c>, which holds 1 (M1-20b final review, HOOK-1).
    /// </summary>
    [Theory]
    [InlineData(RaiseTests.Raise, Rite, CommandError.CampSpendUsed)]
    [InlineData(Rite, RaiseTests.Raise, CommandError.CampSpendUsed)]
    [InlineData(RaiseTests.Raise, Onslaught, CommandError.NoUsesLeft)]
    [InlineData(Onslaught, RaiseTests.Raise, CommandError.NoUsesLeft)]
    public void A_gear_granted_onslaught_is_a_camp_spend(string first, string second, CommandError error)
    {
        var hero = ClassFixtures.Created(1, 1, 1);
        hero = hero with { Abilities = [.. hero.Abilities, Rite] };
        var s = GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H);
        s = InFight(Arm(Gear, s, H, null, RaiseTests.TollTakers), H, F);
        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(Gear, s, H, second));

        var r = Engine.Apply(s, Self(first), Gear);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(first == RaiseTests.Raise ? 1 : 0, r.Events.OfType<ItemChargeSpent>().Count());
        var budget = r.State.FindUnit(H)!.Budget;
        Assert.Equal((true, first == Rite ? 0 : 1), (budget.CampSpent, budget.ExtraActions));
        Assert.Equal(first == Rite ? 1 : 0, Pools.Current(Gear, r.State, H, "pool.surge"));
        Assert.Equal(error, AbilityUse.CheckUsable(Gear, r.State, H, second));
        AssertRefused(Gear, r.State, Self(second), error);
    }

    // pin (AB 6.4; M1-10 rulings 5, step 9): an opener's camp spend is made before round 1, so its flag is clear on the
    // striker's round-1 turn, though its action is charged to that turn, and Onslaught is usable on it. M1's content cannot
    // reach this: its one camp spender is a self ability in combat only. M2-03 and M2-04 decide it for scrolls, slots and
    // Arts.
    [Fact]
    public void A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn()
    {
        var hero = ClassFixtures.Created(1, 1, 1);
        hero = hero with { Abilities = [.. hero.Abilities, Bolt] };
        GameState Calm(ulong seed) => GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 2, 1)], seed, hero: H);
        var opener = new UseAbilityCommand(H, Bolt, new UnitsTarget([F]));
        ulong seed = SeedWhere(Calm, x => Engine.Apply(x, opener, R), r => r.Ok && r.State.Combat?.HoldsTurn(H) == true);

        var s = Ok(Calm(seed), opener);
        var budget = s.FindUnit(H)!.Budget;
        Assert.Equal((1, false, 0L), (budget.ActionsUsed, budget.CampSpent, Pools.Current(R, s, H, RitePool)));

        s = Ok(Ok(s, Self(Onslaught)), Command(H, F, AttackMode.Unarmed));
        Assert.Equal((2, 0L), (s.FindUnit(H)!.Budget.ActionsUsed, Pools.Current(R, s, H, "pool.surge")));
    }

    // Plan call 7: Dazed gives the action or the bonus action. A bonus action after Onslaught takes the turn, so every action
    // is denied, Onslaught's too, and the camp's one use is lost.
    [Fact]
    public void A_Dazed_hero_that_then_uses_Patch_Up_loses_Onslaughts_action()
    {
        var s = Conditions.Conditions.Insert(R, Fight(9), "cond.dazed", H, new EffectSource(F), new ConditionInsert()).Next;

        s = Ok(Ok(s, Self(Onslaught)), Self(PatchUp));

        Assert.Equal((0, 0), Left(s));
        Assert.Equal(1, s.FindUnit(H)!.Budget.ExtraActions);
        AssertRefused(R, s, Command(H, F, AttackMode.Unarmed), CommandError.ActionDenied);
        AssertRefused(R, s, Self("act.dodge"), CommandError.ActionDenied);
    }

    // Patch Up's pool is a rest pool, so it is no camp spend and shares the turn.
    [Theory]
    [InlineData(Onslaught, PatchUp)]
    [InlineData(PatchUp, Onslaught)]
    public void Onslaught_and_Patch_Up_share_a_turn(string first, string second) =>
        Assert.Equal((0, 0), Left(Ok(Ok(Fight(9), Self(first)), Self(second))));

    // Nothing in play refills a camp pool yet, so a run has one Onslaught; a completed short rest gives back Patch Up.
    [Fact]
    public void A_short_rest_gives_back_Patch_Up_and_not_Onslaught()
    {
        // The real pool holds 1, so a second use in the same turn is NoUsesLeft and not CampSpendUsed.
        var s = Ok(Ok(Fight(9), Self(Onslaught)), Self(PatchUp));
        AssertRefused(R, s, Self(Onslaught), CommandError.NoUsesLeft);
        s = Ok(Ok(s, new EndTurnCommand(H)), new EndTurnCommand(F));
        AssertRefused(R, s, Self(Onslaught), CommandError.NoUsesLeft);
        AssertRefused(R, s, Self(PatchUp), CommandError.NoUsesLeft);

        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 90), [], 90)], false);
        s = CombatEnd.EndIfWon(R, Harm.Deal(R, s, F, lethal).Next).Next;
        Assert.Null(s.Combat);
        s = Ok(s, new ShortRestCommand());

        Assert.Equal((0, 1), Left(s));
    }

    // Attack, Onslaught, attack again and Patch Up, in one turn; then one attack in the next turn, which has one action again.
    // Unarmed, since the kit's weapon pushes the foe out of reach. The first two attacks hit and take Hew, which empties the pool.
    private static readonly Command[] Script =
    [
        Command(H, F, AttackMode.Unarmed),
        new AnswerDecisionCommand(new DecisionId(1), Resolution.Take),
        Self(Onslaught),
        Command(H, F, AttackMode.Unarmed),
        new AnswerDecisionCommand(new DecisionId(2), Resolution.Take),
        Self(PatchUp),
        new EndTurnCommand(H),
        new EndTurnCommand(F),
        Command(H, F, AttackMode.Unarmed),
        new EndTurnCommand(H),
    ];

    // The script from a hurt hero, saved and loaded before command `cut`.
    private static (GameState Final, List<GameEvent> Events) Play(int? cut = null)
    {
        var (s, events) = (Fight(9), new List<GameEvent>());
        for (int i = 0; i < Script.Length; i++)
        {
            s = i == cut ? Snapshot.Load(Snapshot.Save(s)) : s;
            var r = Engine.Apply(s, Script[i], R);
            Assert.True(r.Ok, $"command {i}: {r.Error}");
            events.AddRange(r.Events);
            s = r.State;
        }

        return (s, events);
    }

    [Fact]
    public void The_kit_replays_from_its_log()
    {
        var (final, events) = Play();
        Assert.Equal(3, events.OfType<AttackRolled>().Count(e => e.Attacker == H));
        Assert.Equal(2, events.OfType<AbilityCostPaid>().Count(e => e.AbilityId == TechniqueKit.Hew));
        Assert.Equal(new HealApplied(H, HealSource.Ability, 8, 8, 0, 17), Assert.Single(events.OfType<HealApplied>()));

        // The next turn's one attack is its last action: Onslaught's is gone.
        AssertRefused(
            R, Script[..9].Aggregate(Fight(9), (s, c) => Ok(s, c)), Command(H, F, AttackMode.Unarmed), CommandError.NoActionLeft);

        string text = new CommandLog(ClassFixtures.FieldSeed, [.. Script]).Save();
        var log = CommandLog.Load(text);
        Assert.Equal(text, log.Save());
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(Fight(9))), log.Commands, R);
        Assert.Equal(StateDigest.Bytes(final), StateDigest.Bytes(replayed));
    }

    // One cut is after Onslaught and before its action: the save keeps the action still to come.
    [Fact]
    public void The_kit_continues_identically_after_a_save_at_every_command()
    {
        var (final, events) = Play();
        for (int cut = 0; cut < Script.Length; cut++)
        {
            var again = Play(cut);
            Assert.Equal(HeroReplayTests.Canon(events), HeroReplayTests.Canon(again.Events));
            Assert.Equal(Snapshot.Save(final), Snapshot.Save(again.Final));
        }
    }
}
