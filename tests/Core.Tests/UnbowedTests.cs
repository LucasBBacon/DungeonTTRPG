using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-17g-1 Task 4: Unbowed (<c>prop.unbowed</c>; Kneeguard Mail, Linkmender's Shirt, Hound-Collar Mail), Prone that would
/// land on the wearer does not, spending one per-rest charge, at the CO 9.2 gear step (AR 14.2, AR-51). Its automatic
/// policy is <c>{always, nonMinion}</c>: "ask me" is decided as always with no prompt (owner answer OQ2 (a)), and a
/// minion's application neither triggers nor spends it (OQ3 (b)). A property, so it survives the verb switch-off (lead's
/// call 15).
/// <para>
/// The scene (critic B2; correction 6): W a party hero (2) at (1,1), Strength 1 (chain mail's threshold, so not
/// Strained), wearing <see cref="KneeguardMail"/>, exposed; M a standard enemy (1) at (0,1) at level 4 and Strength 2,
/// holding <see cref="MonsterStrike"/> (profiled with a mace, so it offers Topple) and <c>act.shove_prone</c>; in a fight
/// on M's turn unless a test says otherwise. A Prone by trigger is a <see cref="ConditionEntry.TriggerAction"/>
/// application from M.
/// </para>
/// </summary>
public sealed class UnbowedTests
{
    internal const string KneeguardMail = "item.armour.kneeguard_mail";

    private const string Mace = "item.weapon.mace";
    private const string ShoveProne = "act.shove_prone";
    private const string DropProne = "act.drop_prone";
    private const string FumblingId = "test.unbowed.fumbling";
    private const string MightyId = "test.unbowed.mighty";

    /// <summary><see cref="FumblingId"/>: the holder's Fortitude saves fail undrawn (as ToppleTests' Fumbling).</summary>
    private static readonly string Fumbling =
        ContestKit.Def(FumblingId, "trait", """{"target": "unit", "flag": "autoFail.fortitude"}""");

    /// <summary><see cref="MightyId"/>: Athletics +100, so a shove beats any Fortitude defence (as ToppleTests' Mighty).</summary>
    private static readonly string Mighty = ContestKit.Def(MightyId, "condition", ContestKit.Add(StatIds.Number(Skill.Athletics), 100));

    private static readonly UnitId M = new(1);
    private static readonly UnitId W = new(2);
    private static readonly UnitId A = new(3);

    private static readonly RulesContext Base = RulesWith([MonsterStrike], ItemFixtures.Repository([.. EffectRecords(Fumbling, Mighty)]));

    private static readonly RulesContext R =
        Base.WithMonsterProfiles([new MonsterAttackProfile(M, MonsterStrike.Id, 0, Base.FindItem(Mace), false, null)]);

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // The scene: W (Strength `str`, level `level`, rank `wearerRank`) wearing `armour` and exposed, given `fortitude` when
    // named; M (rank `foeRank`); the party ally A at (2,1) when asked. In a fight in `order` (default M, W, then A).
    private static (GameState State, int Mail) Scene(
        ulong seed = 7,
        string armour = KneeguardMail,
        int str = 1,
        int level = 1,
        UnitRank wearerRank = UnitRank.Standard,
        UnitRank foeRank = UnitRank.Standard,
        string? fortitude = null,
        bool ally = false,
        UnitId[]? order = null)
    {
        var w = Hero(2, 1, 1, str: str, level: level) with { Rank = wearerRank };
        var m = Foe(1, 0, 1) with
        {
            Rank = foeRank,
            Stats = Fixtures.EnemyStats with { Level = 4, Abilities = new Abilities(2, 0, 0, 0, 0, 0) },
            Abilities = [ShoveProne, MonsterStrike.Id],
        };
        ImmutableArray<Unit> units = ally ? [m, w, Hero(3, 2, 1)] : [m, w];
        var s = GameState.Create(Open, units, seed, hero: W);
        int mail = s.NextItemId;
        s = ItemFixtures.Seed(R, s, (armour, new ArmourSlot(W), 1)).State;
        s = Give(s, W, AbilityFixtures.Exposed);
        if (fortitude is not null)
        {
            s = Give(s, W, fortitude);
        }

        return (InFight(s, order ?? (ally ? [M, W, A] : [M, W])), mail);
    }

    private static StepResult Strike(GameState s) =>
        Engine.Apply(s, new UseAbilityCommand(M, MonsterStrike.Id, new UnitsTarget([W]), null), R);

    private static StepResult Shove(GameState s, UnitId by) =>
        Engine.Apply(s, new UseAbilityCommand(by, ShoveProne, new UnitsTarget([W])), R);

    // The first seeded Scene (through `make`) on which M's strike on W is a plain hit, and that step.
    private static (GameState State, StepResult Step) Hitting(Func<ulong, GameState> make)
    {
        ulong seed = SeedWhere(make, Strike, PlainHit);
        Assert.NotEqual(0UL, seed);
        var s = make(seed);
        var r = Strike(s);
        Assert.True(PlainHit(r));
        return (s, r);
    }

    private static ConditionApplication Trigger(string condition = Conditions.ProneId, UnitId? source = null, UnitId? target = null) =>
        new(condition, target ?? W, new EffectSource(source ?? M), ConditionEntry.TriggerAction);

    private static int? Left(RulesContext rules, GameState s, int mail) =>
        ItemPools.Current(rules, s, Inventory.Find(s, mail)!, PropertyRules.UnbowedId);

    private static int Spent(GameState s, int mail, string pool = PropertyRules.UnbowedId) =>
        ItemPools.Spent(Inventory.Find(s, mail)!, pool);

    private static bool Prone(GameState s, UnitId unit) =>
        s.Effects.Any(e => e.EffectId == Conditions.ProneId && e.Holder == unit);

    private static GameState Setting(GameState s, UnitId unit, ReactionMode mode)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Reactions = Reactions.With(u.Reactions, PropertyRules.UnbowedId, mode) }) };
    }

    // The stop's three events, in order, from `events`: the spend, the fire, and the driver's resist from `source`.
    private static void AssertStopped(ImmutableArray<GameEvent> events, int mail, UnitId source)
    {
        int at = events.IndexOf(new ItemChargeSpent(W, mail, PropertyRules.UnbowedId));
        Assert.True(at >= 0, string.Join(", ", events.Select(e => e.GetType().Name)));
        Assert.Equal(new ArmourVerbFired(W, PropertyRules.UnbowedId, Conditions.ProneId), events[at + 1]);
        Assert.Equal(
            new ConditionResisted(Conditions.ProneId, W, new EffectSource(source), ConditionResistReason.ArmourVerb), events[at + 2]);
    }

    private static void AssertNotSpent(ImmutableArray<GameEvent> events) =>
        Assert.DoesNotContain(events, e => e is ItemChargeSpent or ArmourVerbFired);

    // --- Topple (a profiled mace; AR 17.2 "no use spent on a successful save") ---

    [Fact]
    public void A_failed_Topple_save_spends_Unbowed()
    {
        var (s, r) = Hitting(x => Scene(x, fortitude: FrailId).State);
        int mail = Scene().Mail;

        // The positive control: the profiled mace offers Topple against W.
        Assert.Equal(VerbIds.Topple, WeaponAttack.Plan(R, s, M, R.Ability(MonsterStrike.Id), AttackMode.Melee, W).Verb?.Id);

        Assert.False(Assert.Single(r.Events.OfType<SaveRolled>(), e => e.Target == W).Result.Success);
        var gear = r.Events.Where(e => e is ItemChargeSpent or ArmourVerbFired or ConditionResisted or VerbFired).ToArray();
        Assert.Equal(
            new GameEvent[]
            {
                new ItemChargeSpent(W, mail, PropertyRules.UnbowedId),
                new ArmourVerbFired(W, PropertyRules.UnbowedId, Conditions.ProneId),
                new ConditionResisted(Conditions.ProneId, W, new EffectSource(M), ConditionResistReason.ArmourVerb),
            },
            gear.Take(3).ToArray());
        var verb = Assert.IsType<VerbFired>(gear[3]);
        Assert.Equal((VerbIds.Topple, M, VerbResult.Resisted), (verb.Verb, verb.Source, verb.Result));
        Assert.Equal([W], verb.Targets.ToArray());
        Assert.Equal(4, gear.Length);

        Assert.False(Prone(r.State, W));
        Assert.Equal(new[] { new RoundKeyUse(RoundKeys.Topple, r.State.Combat!.Round) }, r.State.FindUnit(W)!.RoundMarks.ToArray());
        Assert.Equal(0, Left(R, r.State, mail));
    }

    [Fact]
    public void A_passed_Topple_save_keeps_Unbowed()
    {
        var (_, r) = Hitting(x => Scene(x, fortitude: SturdyId).State);
        int mail = Scene().Mail;

        Assert.True(Assert.Single(r.Events.OfType<SaveRolled>(), e => e.Target == W).Result.Success);
        Assert.Equal(ConditionResistReason.SavePassed, Assert.Single(r.Events.OfType<ConditionResisted>()).Reason);
        AssertNotSpent(r.Events);
        Assert.False(Prone(r.State, W));
        Assert.Equal(1, Left(R, r.State, mail));
    }

    [Fact]
    public void An_auto_failed_Topple_save_spends_Unbowed()
    {
        var (_, r) = Hitting(x => Scene(x, fortitude: FumblingId).State);
        int mail = Scene().Mail;

        Assert.Contains(r.Events, e => e is SaveAutoFailed { Unit: var u } && u == W);
        AssertStopped(r.Events, mail, M);
        Assert.False(Prone(r.State, W));
        Assert.Equal(0, Left(R, r.State, mail));
    }

    [Theory]
    [InlineData(ReactionMode.Never)]
    [InlineData(ReactionMode.Always)]
    [InlineData(ReactionMode.AskMe)]
    [InlineData(ReactionMode.WhilePoolAtLeastHalf)]
    public void Unbowed_policy_rows(ReactionMode mode)
    {
        var (_, r) = Hitting(x => Setting(Scene(x, fortitude: FrailId).State, W, mode));
        int mail = Scene().Mail;
        Assert.Equal(mode, Reactions.Mode(R, r.State, W, PropertyRules.UnbowedId));

        if (mode == ReactionMode.Never)
        {
            AssertNotSpent(r.Events);
            Assert.True(Prone(r.State, W));
            Assert.Equal(1, Left(R, r.State, mail));
            return;
        }

        // Owner answer OQ2 (a): "ask me" is decided as always, with no prompt.
        AssertStopped(r.Events, mail, M);
        Assert.False(Prone(r.State, W));
        Assert.Equal(0, Left(R, r.State, mail));
        Assert.Null(r.State.Pending);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
    }

    // --- The pool (rest refill, bands) ---

    [Fact]
    public void An_empty_pool_has_no_Unbowed()
    {
        var (s, mail) = Scene();
        s = ItemPools.Spend(s, W, mail, PropertyRules.UnbowedId).Next;
        Assert.Equal(0, Left(R, s, mail));

        var (events, next, outcome, _) = Conditions.Run(R, s, Trigger());
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        AssertNotSpent(events);
        Assert.Equal(1, Spent(next, mail));
    }

    [Fact]
    public void Unbowed_refills_at_rest_not_at_fight_start()
    {
        // Critique records/T4: Unbowed's pool is per rest (AR 14.2), unlike Ringed's fight key.
        var (s, mail) = Scene();
        var (_, spent, first, _) = Conditions.Run(R, s, Trigger());
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (first.Kind, first.Reason));
        Assert.Equal(1, Spent(spent, mail));

        var fight = Turns.BeginCombat(R, spent with { Combat = null }).Next;
        Assert.Equal(1, Spent(fight, mail));
        var (events, _, again, _) = Conditions.Run(R, fight, Trigger());
        Assert.Equal(ConditionOutcomeKind.Applied, again.Kind);
        AssertNotSpent(events);

        var rested = ItemPools.Refilled(R, spent, RefillTag.Rest);
        Assert.DoesNotContain(Inventory.Find(rested, mail)!.Pools, p => p.PoolId == PropertyRules.UnbowedId);
    }

    [Fact]
    public void Band_3_stops_two_Prones()
    {
        var (s, mail) = Scene(level: 9);
        Assert.Equal(2, Left(R, s, mail));
        for (int i = 0; i < 2; i++)
        {
            var (events, next, outcome, _) = Conditions.Run(R, s, Trigger());
            Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.Reason));
            AssertStopped(events, mail, M);
            s = next;
        }

        var third = Conditions.Run(R, s, Trigger());
        Assert.Equal(ConditionOutcomeKind.Applied, third.Outcome.Kind);
        AssertNotSpent(third.Events);
        Assert.Equal(2, Spent(third.Next, mail));
    }

    // --- A property, not a verb (lead's call 15) ---

    [Theory]
    [InlineData("untrained")]
    [InlineData("strained")]
    [InlineData("minion")]
    public void Unbowed_survives_the_verb_switch_off(string row)
    {
        var (rules, (s, mail)) = row switch
        {
            "untrained" => (R.WithArmourTraining([new UnitArmourTraining(W, ArmourTraining.None, false)]), Scene()),
            "strained" => (R, Scene(str: 0)),
            "minion" => (R, Scene(wearerRank: UnitRank.Minion)),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, null),
        };

        // The verb (and so Ringed) is off; Unbowed is a property, so it stays.
        Assert.False(Armour.VerbOn(rules, s, W, ArmourVerbIds.Ringed));
        var (events, next, outcome, _) = Conditions.Run(rules, s, Trigger());
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.Reason));
        AssertStopped(events, mail, M);
        Assert.Equal(0, Left(rules, next, mail));
    }

    // --- Shove-to-Prone (OQ3 (b): the nonMinion filter; lead's calls 3, 4 and 5) ---

    [Fact]
    public void A_Shove_to_Prone_spends_Unbowed()
    {
        var (s, mail) = Scene();
        var r = Shove(Give(s, M, MightyId), M);
        Assert.True(r.Ok, r.Error.ToString());

        Assert.True(Assert.Single(r.Events.OfType<SkillContested>()).Success);
        AssertStopped(r.Events, mail, M);
        Assert.False(Prone(r.State, W));
        Assert.Equal(0, Left(R, r.State, mail));
    }

    [Fact]
    public void A_minions_Shove_to_Prone_spends_nothing()
    {
        // OQ3 (b): a minion's application neither triggers nor spends Unbowed. Control: A_Shove_to_Prone_spends_Unbowed.
        var (s, mail) = Scene(foeRank: UnitRank.Minion);
        var r = Shove(Give(s, M, MightyId), M);
        Assert.True(r.Ok, r.Error.ToString());

        Assert.True(Assert.Single(r.Events.OfType<SkillContested>()).Success);
        AssertNotSpent(r.Events);
        Assert.True(Prone(r.State, W));
        Assert.Equal(1, Left(R, r.State, mail));
    }

    [Fact]
    public void Dropping_prone_spends_nothing()
    {
        // Lead's call 3: the wearer's own ability on itself never meets gear.
        var (s, mail) = Scene(order: [W, M]);
        var r = Engine.Apply(s, new UseAbilityCommand(W, DropProne, new SelfTarget()), R);
        Assert.True(r.Ok, r.Error.ToString());

        AssertNotSpent(r.Events);
        Assert.True(Prone(r.State, W));
        Assert.Equal(1, Left(R, r.State, mail));
    }

    [Fact]
    public void A_Shove_on_a_Prone_wearer_spends_nothing()
    {
        // Lead's call 4: gear prevents only a new instance. W already Prone (reachable in play by W's own Drop prone,
        // lead's call 3).
        var (s, mail) = Scene();
        s = Conditions.Insert(R, s, Conditions.ProneId, W, new EffectSource(W), ConditionInsert.None).Next;
        var r = Shove(Give(s, M, MightyId), M);
        Assert.True(r.Ok, r.Error.ToString());

        Assert.True(Assert.Single(r.Events.OfType<SkillContested>()).Success);
        AssertNotSpent(r.Events);
        Assert.True(Prone(r.State, W));
        Assert.Equal(1, Left(R, r.State, mail));
    }

    [Fact]
    public void An_allys_Shove_spends_Unbowed()
    {
        // Lead's call 5: no faction gate; the remedy is never.
        var (s, mail) = Scene(ally: true, order: [A, M, W]);
        var r = Shove(Give(s, A, MightyId), A);
        Assert.True(r.Ok, r.Error.ToString());

        Assert.True(Assert.Single(r.Events.OfType<SkillContested>()).Success);
        AssertStopped(r.Events, mail, A);
        Assert.False(Prone(r.State, W));
        Assert.Equal(0, Left(R, r.State, mail));
    }

    [Fact]
    public void A_self_sourced_trigger_still_meets_Unbowed()
    {
        // Lead's call 3 (critic SF7): a trigger action is sourced from the trigger's holder, so a wearer's own held trigger
        // still meets gear.
        var (s, mail) = Scene();
        var (events, next, outcome, _) = Conditions.Run(R, s, Trigger(source: W));
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.Reason));
        AssertStopped(events, mail, W);
        Assert.Equal(0, Left(R, next, mail));

        // Control: the wearer's own ability on itself (AbilityUse, the same source) is Applied.
        var own = Conditions.Run(R, s, new ConditionApplication(Conditions.ProneId, W, new EffectSource(W), ConditionEntry.AbilityUse));
        Assert.Equal(ConditionOutcomeKind.Applied, own.Outcome.Kind);
        AssertNotSpent(own.Events);
    }

    // --- Linkmender's Shirt and the seam (lead's calls 14 and 8) ---

    [Fact]
    public void Linkmenders_Shirt_holds_both_preventions()
    {
        var (s, shirt) = Scene(armour: RingedTests.LinkmendersShirt);
        Assert.True(Armour.VerbOn(R, s, W, ArmourVerbIds.Ringed));

        var bleed = Conditions.Run(R, s, Trigger("cond.bleeding"));
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (bleed.Outcome.Kind, bleed.Outcome.Reason));
        Assert.Contains(new ArmourVerbFired(W, "prop.double_ring", "cond.bleeding"), bleed.Events);
        Assert.Equal((1, 0), (Spent(bleed.Next, shirt, "prop.double_ring"), Spent(bleed.Next, shirt)));

        var prone = Conditions.Run(R, bleed.Next, Trigger());
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (prone.Outcome.Kind, prone.Outcome.Reason));
        AssertStopped(prone.Events, shirt, M);
        Assert.Equal((1, 1), (Spent(prone.Next, shirt, "prop.double_ring"), Spent(prone.Next, shirt)));
    }

    // pin: passes once it compiles (a seam unit has no instance). Positive control: the WornOf assert below (the seam
    // gives M an Unbowed record).
    [Fact]
    public void Unbowed_is_off_for_a_seam_unit()
    {
        var r2 = R.WithMonsterArmour([new MonsterArmour(M, R.FindItem(KneeguardMail), null, null)]);
        var (s, _) = Scene();
        Assert.Contains(PropertyRules.UnbowedId, Armour.WornOf(r2, s, s.FindUnit(M)!)!.Properties);

        var (events, _, outcome, _) = Conditions.Run(r2, s, Trigger(source: W, target: M));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        AssertNotSpent(events);
    }

    // --- The Topple preview (M1-17g-1 Task 5; lead's call 12) ---

    [Fact]
    public void A_Topple_preview_against_Unbowed_shows_the_spend_chance()
    {
        // W is Frail, so its save always fails and the spend chance is P(hit). Against W with its charge, the Topple line is
        // 0 and the Unbowed line follows it at the chance the Topple line shows once W's charge is spent.
        var (s, mail) = Scene(fortitude: FrailId);
        var spent = ItemPools.Spend(s, W, mail, PropertyRules.UnbowedId).Next;

        VerbPreview Line(GameState state, string verb) =>
            Assert.Single(Assert.Single(AbilityUse.Preview(R, state, M, MonsterStrike.Id, new UnitsTarget([W])).Targets).Attack!.Verbs, v => v.Verb == verb);

        var open = Line(spent, VerbIds.Topple).Chance;
        Assert.NotEqual(Rational.Of(0, 1), open);
        Assert.Equal(Rational.Of(0, 1), Line(s, VerbIds.Topple).Chance);
        Assert.Equal(open, Line(s, PropertyRules.UnbowedId).Chance);
        Assert.DoesNotContain(
            Assert.Single(AbilityUse.Preview(R, spent, M, MonsterStrike.Id, new UnitsTarget([W])).Targets).Attack!.Verbs,
            v => v.Verb == PropertyRules.UnbowedId);
    }
}
