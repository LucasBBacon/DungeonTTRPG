using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-17g-1: Ringed (<c>averb.ringed</c>, chain shirt and chain mail), the first Bleeding each fight that would land on the
/// wearer is stopped at the CO 9.2 gear step (AR 14.1, AR-51). Task 1 lands <see cref="ArmourVerbFired"/> and the Ringed
/// id; Task 2 the gear step (<c>Armour.GearPreventionOf</c>), its re-check call, the spend and the fight key's refill.
/// <para>
/// The scene: H a party hero at (0,0) at Strength 0 wearing <see cref="ChainShirt"/>, E an enemy at (1,0) holding
/// <see cref="BleedId"/> and <see cref="BleedSaveId"/>, on a 5×1 floor, in a fight (E, then H) unless a test says out of
/// combat. A Bleeding by trigger is a <see cref="ConditionEntry.TriggerAction"/> application from E.
/// </para>
/// <para>
/// Task 3: Double Ring (<c>prop.double_ring</c>, Linkmender's Shirt) is Ringed twice per fight (three times at band 3),
/// keyed on its own <c>fight</c> pool instead of Ringed's (lead's call 7).
/// </para>
/// </summary>
public sealed class RingedTests
{
    internal const string ChainShirt = "item.armour.chain_shirt";
    internal const string LinkmendersShirt = "item.armour.linkmenders_shirt";
    internal const string BleedId = "test.ringed.bleed";
    internal const string BleedSaveId = "test.ringed.bleed_save";

    private const string Bleeding = "cond.bleeding";
    private const string Leather = "item.armour.leather";
    private const string Nick = "test.ringed.nick";
    private const string Gash = "test.ringed.gash";

    /// <summary>A fixture ability that lands Bleeding on its one target automatically (no roll).</summary>
    internal static readonly AbilityDefinition Bleed = new(
        AbilityFixtures.File, BleedId, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
        new TargetSpec(TargetShape.Single, 1, 1, 0, false), null, [], [new AbilityEffect(Bleeding)], null);

    /// <summary>As <see cref="Bleed"/>, behind a Fortitude save: a failed save lands it, a passed one resists it.</summary>
    internal static readonly AbilityDefinition BleedSave = Bleed with { Id = BleedSaveId, Resolve = new SaveResolve(Save.Fortitude) };

    private static readonly RulesContext R = WeaponFixtures.RulesWith([Bleed, BleedSave]);

    private static readonly UnitId H = Fixtures.Hero;
    private static readonly UnitId E = new(3);
    private static readonly UnitId Ally = new(4);

    // The Gash/Nick fixture: Gash transforms an incoming Nick into Bleeding (the PipelineOrderTests.Damp shape).
    private const string NickRecord =
        """{"id": "test.ringed.nick", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""";

    private const string GashRecord =
        """{"id": "test.ringed.gash", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}], "relations": [{"kind": "transform", "by": {"condition": "test.ringed.nick"}, "into": "cond.bleeding", "fallback": "none"}]}""";

    private static readonly RulesContext TransformR = RulesContext.Create(
        ItemFixtures.RepositoryWith(
            ("conditions/conditions.json", t => t.Replace(
                "\"conditions\": [", "\"conditions\": [" + GashRecord + ", " + NickRecord + ", ", StringComparison.Ordinal)),
            ConditionFixtures.EquivalenceRows("test.ringed.nick", "test.ringed.gash")),
        items: ItemFixtures.All);

    // The scene: H (party, Strength 0, level `level`, rank `heroRank`) wearing `armour`, E (enemy, rank `enemyRank`) holding the two
    // fixture abilities, and the party ally when asked; in a fight (E, H, then the ally) unless `fight` is false.
    private static (GameState State, int Armour) Scene(
        RulesContext rules,
        string armour = ChainShirt,
        bool fight = true,
        UnitRank heroRank = UnitRank.Standard,
        UnitRank enemyRank = UnitRank.Standard,
        bool ally = false,
        int level = 1)
    {
        var hero = Fixtures.Stats with { Level = level, Abilities = Fixtures.Stats.Abilities.With(Ability.Strength, 0) };
        ImmutableArray<Unit> units =
        [
            new Unit(H, new GridPos(0, 0), Faction.Party, [], hero, Fixtures.FullHp) { Rank = heroRank },
            new Unit(E, new GridPos(1, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12)
            {
                Rank = enemyRank,
                Abilities = [BleedId, BleedSaveId],
            },
        ];
        if (ally)
        {
            units = units.Add(new Unit(Ally, new GridPos(2, 0), Faction.Party, [], Fixtures.Stats, Fixtures.FullHp));
        }

        var s = GameState.Create(GridMap.Parse("....."), units, 7, hero: H);
        int id = s.NextItemId;
        s = ItemFixtures.Seed(rules, s, (armour, new ArmourSlot(H), 1)).State;
        if (fight)
        {
            s = ally ? WeaponFixtures.InFight(s, E, H, Ally) : WeaponFixtures.InFight(s, E, H);
        }

        return (s, id);
    }

    private static ConditionApplication Trigger(string condition = Bleeding, UnitId? source = null, UnitId? target = null) =>
        new(condition, target ?? H, new EffectSource(source ?? E), ConditionEntry.TriggerAction);

    private static int RingedSpent(GameState s, int armour) => ItemPools.Spent(Inventory.Find(s, armour)!, ArmourVerbIds.Ringed);

    private static bool Holds(GameState s, string id, UnitId holder) =>
        s.Effects.Any(e => e.Condition is not null && e.EffectId == id && e.Holder == holder);

    // pin: passes once it compiles. Positive control: a registered rule event (ConditionApplied) raises one.
    [Fact]
    public void ArmourVerbFired_raises_no_rule_event()
    {
        Assert.True(R.EventsRaisedBy(new ArmourVerbFired(new UnitId(1), ArmourVerbIds.Ringed, "cond.bleeding")).IsEmpty);
        Assert.False(R.EventsRaisedBy(new ConditionApplied(1, "cond.bleeding", new UnitId(1), new EffectSource(new UnitId(2)), 1, true)).IsEmpty);
    }

    [Theory]
    [InlineData("untrained")]
    [InlineData("strained")]
    [InlineData("minion")]
    public void Ringed_is_off_with_its_verb(string row)
    {
        var (rules, (s, shirt)) = row switch
        {
            "untrained" => (R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.None, false)]), Scene(R)),
            "strained" => (R, Scene(R, ItemFixtures.ChainMail)),
            "minion" => (R, Scene(R, heroRank: UnitRank.Minion)),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, null),
        };

        Assert.False(Armour.VerbOn(rules, s, H, ArmourVerbIds.Ringed));
        var (events, next, outcome, _) = Conditions.Run(rules, s, Trigger());
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.DoesNotContain(events, e => e is ItemChargeSpent);
        Assert.Equal(0, RingedSpent(next, shirt));
    }

    [Fact]
    public void Ringed_is_off_for_a_seam_unit()
    {
        // Lead's call 8: a MonsterArmours unit has no instance, so no pool and no prevention, though its verb is on.
        var rules = R.WithMonsterArmour([new MonsterArmour(E, R.FindItem(ChainShirt), null, null)]);
        var (s, _) = Scene(rules);
        Assert.True(Armour.VerbOn(rules, s, E, ArmourVerbIds.Ringed));

        var (events, _, outcome, _) = Conditions.Run(rules, s, Trigger(source: H, target: E));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.DoesNotContain(events, e => e is ItemChargeSpent or ArmourVerbFired);
    }

    [Fact]
    public void A_passed_save_leaves_Ringed_unspent()
    {
        // AR 17.2's row: no use is spent on a successful save. Control: a failed save is stopped by Ringed.
        var (s, shirt) = Scene(R);
        var passed = Engine.Apply(WeaponFixtures.Give(s, H, WeaponFixtures.SturdyId), new UseAbilityCommand(E, BleedSaveId, new UnitsTarget([H])), R);
        Assert.Equal(CommandError.None, passed.Error);
        var resisted = Assert.Single(passed.Events.OfType<ConditionResisted>());
        Assert.Equal(ConditionResistReason.SavePassed, resisted.Reason);
        Assert.DoesNotContain(passed.Events, e => e is ItemChargeSpent or ArmourVerbFired);
        Assert.Equal(0, RingedSpent(passed.State, shirt));

        var failed = Engine.Apply(WeaponFixtures.Give(s, H, WeaponFixtures.FrailId), new UseAbilityCommand(E, BleedSaveId, new UnitsTarget([H])), R);
        Assert.Equal(CommandError.None, failed.Error);
        Assert.Equal(ConditionResistReason.ArmourVerb, Assert.Single(failed.Events.OfType<ConditionResisted>()).Reason);
        Assert.Equal(1, RingedSpent(failed.State, shirt));
    }

    [Fact]
    public void Ringed_refills_at_fight_start()
    {
        var (s, shirt) = Scene(R);
        var (_, spent, first, _) = Conditions.Run(R, s, Trigger());
        Assert.Equal(ConditionResistReason.ArmourVerb, first.Reason);
        Assert.Equal(1, RingedSpent(spent, shirt));

        var next = Turns.BeginCombat(R, spent with { Combat = null }).Next;
        Assert.DoesNotContain(Inventory.Find(next, shirt)!.Pools, p => p.PoolId == ArmourVerbIds.Ringed);

        var again = Conditions.Run(R, next, Trigger());
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (again.Outcome.Kind, again.Outcome.Reason));
        Assert.Equal(1, RingedSpent(again.Next, shirt));
    }

    [Fact]
    public void A_use_spent_out_of_combat_refills_at_the_next_fight()
    {
        // Lead's call 9: no combat gate; the spend stays until the next fight start.
        var (s, shirt) = Scene(R, fight: false);
        var (events, spent, outcome, _) = Conditions.Run(R, s, Trigger());
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.Reason));
        Assert.Contains(events, e => e is ItemChargeSpent);
        Assert.Equal(1, RingedSpent(spent, shirt));

        var next = Turns.BeginCombat(R, spent).Next;
        Assert.Equal(0, RingedSpent(next, shirt));
    }

    [Fact]
    public void The_gear_step_runs_between_the_contest_and_the_ward()
    {
        var app = new ConditionApplication(Bleeding, H, new EffectSource(E), ConditionEntry.AbilityUse);
        var (s, _) = Scene(R);
        var (_, _, outcome, ran) = Conditions.Run(R, s, app);
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.Reason));
        Assert.Equal([PipelineStep.RiderGate, PipelineStep.Blocks, PipelineStep.Contest, PipelineStep.Gear], ran.ToArray());

        // Control: plain leather (Supple, no prevention) lets it through the gear step to the ward and on.
        var (leather, _) = Scene(R, Leather);
        var (_, _, applied, through) = Conditions.Run(R, leather, app);
        Assert.Equal(ConditionOutcomeKind.Applied, applied.Kind);
        int contest = through.IndexOf(PipelineStep.Contest);
        int gear = through.IndexOf(PipelineStep.Gear);
        int ward = through.IndexOf(PipelineStep.Ward);
        Assert.True(contest >= 0 && contest < gear && gear < ward, string.Join(", ", through));
    }

    [Fact]
    public void A_transform_into_Bleeding_is_stopped_at_the_recheck()
    {
        // Lead's call 2: CO 9.2 step 7 runs the gear step once more against the changed condition. Unreachable on M1
        // data (the only downgrade is boss.downgrade → cond.dazed), so a fixture transform turns a Nick into Bleeding.
        var (s, shirt) = Scene(TransformR);
        s = Conditions.Insert(TransformR, s, Gash, H, new EffectSource(E), ConditionInsert.None).Next;
        var (events, next, outcome, ran) = Conditions.Run(TransformR, s, Trigger(Nick));

        Assert.Equal((ConditionOutcomeKind.Resisted, Bleeding, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.ConditionId, outcome.Reason));
        int gear = ran.IndexOf(PipelineStep.Gear);
        int transform = ran.IndexOf(PipelineStep.Transform);
        int recheck = ran.IndexOf(PipelineStep.Recheck);
        Assert.True(gear >= 0 && gear < transform && transform < recheck, string.Join(", ", ran));
        Assert.Contains(events, e => e is ArmourVerbFired { ConditionId: Bleeding });
        Assert.Equal(1, RingedSpent(next, shirt));

        // Nothing is consumed before step 9: Gash stays.
        Assert.True(Holds(next, Gash, H));

        // Control: plain leather lets the transform land as Bleeding.
        var (leather, _) = Scene(TransformR, Leather);
        leather = Conditions.Insert(TransformR, leather, Gash, H, new EffectSource(E), ConditionInsert.None).Next;
        var applied = Conditions.Run(TransformR, leather, Trigger(Nick)).Outcome;
        Assert.Equal((ConditionOutcomeKind.Applied, Bleeding), (applied.Kind, applied.ConditionId));
    }

    [Fact]
    public void A_relation_transformed_into_Bleeding_meets_no_gear()
    {
        // Lead's call 2 (critique pipeline/F1): a relation skips the gear step (CO 9.2's entry table), at the re-check too.
        // Control: the trigger row above, which is stopped.
        var (s, shirt) = Scene(TransformR);
        s = Conditions.Insert(TransformR, s, Gash, H, new EffectSource(E), ConditionInsert.None).Next;
        var app = new ConditionApplication(Nick, H, new EffectSource(E), ConditionEntry.Relation);
        var (events, next, outcome, ran) = Conditions.Run(TransformR, s, app);

        Assert.Equal((ConditionOutcomeKind.Applied, Bleeding), (outcome.Kind, outcome.ConditionId));
        Assert.Contains(PipelineStep.Transform, ran);
        Assert.Contains(PipelineStep.Recheck, ran);
        Assert.DoesNotContain(PipelineStep.Gear, ran);
        Assert.DoesNotContain(events, e => e is ItemChargeSpent or ArmourVerbFired);
        Assert.Empty(Inventory.Find(next, shirt)!.Pools);
    }

    [Fact]
    public void An_already_held_Bleeding_is_not_prevented()
    {
        // Lead's call 4: gear prevents only a new instance; a held Bleeding is raised or replaced (CO 6.3), and no use is spent.
        var (s, shirt) = Scene(R);
        s = Conditions.Insert(R, s, Bleeding, H, new EffectSource(E), ConditionInsert.None).Next;
        var (events, next, outcome, _) = Conditions.Run(R, s, Trigger());

        Assert.NotEqual(ConditionResistReason.ArmourVerb, outcome.Reason);
        Assert.DoesNotContain(events, e => e is ItemChargeSpent or ArmourVerbFired);
        Assert.Equal(0, RingedSpent(next, shirt));
    }

    [Fact]
    public void Would_reports_ArmourVerb_and_spends_nothing()
    {
        // Review Focus 3: the dry run is the same Run, so it reports the stop, and the state it was given is untouched.
        var (s, shirt) = Scene(R);
        var outcome = Conditions.Would(R, s, Trigger());
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.Reason));
        Assert.Empty(Inventory.Find(s, shirt)!.Pools);
    }

    [Theory]
    [InlineData("a minion enemy")]
    [InlineData("a party ally")]
    public void Ringed_has_no_filter_or_faction_gate(string row)
    {
        // Lead's call 5: Ringed has no policy and no filter (AR 14.1: fight uses always fire), and no faction gate.
        bool minion = row == "a minion enemy";
        var (s, shirt) = minion ? Scene(R, enemyRank: UnitRank.Minion) : Scene(R, ally: true);
        var source = minion ? E : Ally;

        var (_, next, outcome, _) = Conditions.Run(R, s, Trigger(source: source));
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.Reason));
        Assert.Equal(1, RingedSpent(next, shirt));
    }

    // --- Double Ring (Task 3; lead's call 7) ---

    private const string DoubleRing = "prop.double_ring";

    private static int DoubleRingSpent(GameState s, int armour) => ItemPools.Spent(Inventory.Find(s, armour)!, DoubleRing);

    // Runs `count` trigger Bleedings on H in turn, each on the state the last left, and returns the outcomes, events and
    // the final state.
    private static (List<ConditionOutcome> Outcomes, List<ImmutableArray<GameEvent>> Events, GameState Next) Bleedings(
        RulesContext rules, GameState s, int count)
    {
        var outcomes = new List<ConditionOutcome>();
        var events = new List<ImmutableArray<GameEvent>>();
        for (int i = 0; i < count; i++)
        {
            var (ev, next, outcome, _) = Conditions.Run(rules, s, Trigger());
            outcomes.Add(outcome);
            events.Add(ev);
            s = next;
        }

        return (outcomes, events, s);
    }

    [Fact]
    public void Double_Ring_stops_two_Bleedings_a_fight()
    {
        var (s, shirt) = Scene(R, LinkmendersShirt);
        Assert.True(Armour.VerbOn(R, s, H, ArmourVerbIds.Ringed));

        var (outcomes, events, next) = Bleedings(R, s, 3);
        for (int i = 0; i < 2; i++)
        {
            Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcomes[i].Kind, outcomes[i].Reason));
            Assert.Contains(new ItemChargeSpent(H, shirt, DoubleRing), events[i]);
            Assert.Contains(new ArmourVerbFired(H, DoubleRing, Bleeding), events[i]);
        }

        Assert.Equal(ConditionOutcomeKind.Applied, outcomes[2].Kind);
        Assert.DoesNotContain(events[2], e => e is ItemChargeSpent or ArmourVerbFired);
        Assert.Equal(2, DoubleRingSpent(next, shirt));

        // Lead's call 7: Double Ring replaces Ringed's key; it does not add to it.
        Assert.DoesNotContain(Inventory.Find(next, shirt)!.Pools, p => p.PoolId == ArmourVerbIds.Ringed);
    }

    [Fact]
    public void Double_Ring_stops_three_at_band_3()
    {
        var (s, shirt) = Scene(R, LinkmendersShirt, level: 9);
        Assert.True(Armour.VerbOn(R, s, H, ArmourVerbIds.Ringed));

        var (outcomes, _, next) = Bleedings(R, s, 4);
        Assert.All(
            outcomes.Take(3),
            o => Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (o.Kind, o.Reason)));
        Assert.Equal(ConditionOutcomeKind.Applied, outcomes[3].Kind);
        Assert.Equal(3, DoubleRingSpent(next, shirt));
    }

    [Fact]
    public void Double_Ring_is_off_with_Ringed()
    {
        // Lead's call 15: Double Ring is Ringed's signature, so it goes off with the verb. Control: the two rows above.
        var rules = R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.None, false)]);
        var (s, shirt) = Scene(rules, LinkmendersShirt);
        Assert.False(Armour.VerbOn(rules, s, H, ArmourVerbIds.Ringed));

        var (events, next, outcome, _) = Conditions.Run(rules, s, Trigger());
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.DoesNotContain(events, e => e is ItemChargeSpent or ArmourVerbFired);
        Assert.Empty(Inventory.Find(next, shirt)!.Pools);
    }

    [Fact]
    public void Double_Ring_refills_at_fight_start()
    {
        var (s, shirt) = Scene(R, LinkmendersShirt);
        Assert.True(Armour.VerbOn(R, s, H, ArmourVerbIds.Ringed));
        var (_, _, spent) = Bleedings(R, s, 2);
        Assert.Equal(2, DoubleRingSpent(spent, shirt));

        var next = Turns.BeginCombat(R, spent with { Combat = null }).Next;
        Assert.DoesNotContain(Inventory.Find(next, shirt)!.Pools, p => p.PoolId == DoubleRing);
    }
}
