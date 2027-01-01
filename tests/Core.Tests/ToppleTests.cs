using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-16c-2 Task 6 (W 7.1 :661, W 7.2 rules 1-3, W 7.5 step 9, W 19 :1943-1945; RM N2; owner answer 6; lead's call 12):
/// on a mace or greatclub hit whose verb is on and not declined, a target that still stands, is not Prone and holds no
/// live Topple round mark (from any attacker) is marked, then makes a Fortitude save against the wielder's
/// <c>abilityDifficulty</c> or falls Prone (<see cref="Dungeon.Core.Conditions.ConditionEntry"/> Verb). The attack's
/// <see cref="VerbFired"/> is Applied or Resisted, at step 15. The hero (1, Strength 2) at (0,1) with a mace; the
/// exposed tough foe (2) at (1,1); an ally (3, Strength 2, a mace) at (1,0) when asked. In a fight on the hero's turn
/// unless calm.
/// </summary>
public class ToppleTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId A2 = new(3);

    private const string Mace = "item.weapon.mace";
    private const string Greatclub = "item.weapon.greatclub";

    private const string FumblingId = "test.topple.fumbling";
    private const string MightyId = "test.topple.mighty";

    /// <summary><see cref="FumblingId"/>: the holder's Fortitude saves fail undrawn (<c>autoFail.fortitude</c>).</summary>
    private static readonly string Fumbling =
        ContestKit.Def(FumblingId, "trait", """{"target": "unit", "flag": "autoFail.fortitude"}""");

    /// <summary><see cref="MightyId"/>: Athletics +100, so a shove beats even a <see cref="Sturdy"/> Fortitude defence.</summary>
    private static readonly string Mighty = ContestKit.Def(MightyId, "condition", ContestKit.Add(StatIds.Number(Skill.Athletics), 100));

    private static readonly RulesContext R = RulesWith(
        [MonsterStrike, OnHitFixture], ItemFixtures.Repository([.. EffectRecords(Fumbling, Mighty)]));

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // The hero armed with `weapon`, the foe (or `foe`) exposed and given `fortitude` when named, the ally when asked. In a
    // fight in `order` (default the hero, the ally when present, then the foe) unless calm.
    private static GameState Scene(
        RulesContext rules, ulong seed, string weapon = Mace, string? fortitude = null, Unit? foe = null, bool ally = false,
        UnitId[]? order = null, bool calm = false, Unit? hero = null)
    {
        var h = hero ?? Hero(1, 0, 1, str: 2);
        var f = foe ?? ToughFoe(2, 1, 1);
        Unit[] units = ally ? [h, f, Hero(3, 1, 0, str: 2)] : [h, f];
        var s = GameState.Create(Open, units, seed);
        s = Arm(rules, s, H, weapon);
        if (ally)
        {
            s = Arm(rules, s, A2, Mace);
        }

        s = Give(s, F, AbilityFixtures.Exposed);
        if (fortitude is not null)
        {
            s = Give(s, F, fortitude);
        }

        return calm ? s : InFight(s, order ?? (ally ? [H, A2, F] : [H, F]));
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    // The first seeded Scene (through `make`) on which `act` gives a result that is `wanted` (default a plain hit), and
    // that step.
    private static (GameState State, StepResult Step) Hitting(
        Func<ulong, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool>? wanted = null)
    {
        var s = make(SeedWhere(make, act, wanted ?? PlainHit));
        var r = act(s);
        Assert.True((wanted ?? PlainHit)(r));
        return (s, r);
    }

    private static AttackPlan PlanOf(RulesContext rules, GameState s, string ability = Attack, UnitId? user = null, UnitId? target = null) =>
        WeaponAttack.Plan(rules, s, user ?? H, rules.Ability(ability), AttackMode.Melee, target ?? F);

    // `s` with turns ended until `unit` next holds the turn.
    private static GameState TurnOf(RulesContext rules, GameState s, UnitId unit)
    {
        do
        {
            s = Ok(rules, s, new EndTurnCommand(s.Combat!.CurrentUnit)).State;
        }
        while (s.Combat!.CurrentUnit != unit);

        return s;
    }

    private static bool Toppling(StepResult r) => r.Events.OfType<VerbFired>().Any(v => v.Verb == VerbIds.Topple);

    private static bool Saved(StepResult r, UnitId unit) => r.Events.Any(e => e is SaveRolled x && x.Target == unit);

    private static bool Prone(GameState s, UnitId unit) => s.Effects.Any(e => e.EffectId == Conditions.ProneId && e.Holder == unit);

    private static long Difficulty(GameState s, UnitId user) => Effects.Number(R, s, user, "abilityDifficulty");

    private static void AssertMarked(GameState s, UnitId unit) =>
        Assert.Equal(new[] { new RoundKeyUse(RoundKeys.Topple, s.Combat!.Round) }, s.FindUnit(unit)!.RoundMarks.ToArray());

    private static void AssertVerb(StepResult r, UnitId source, UnitId target, VerbResult result)
    {
        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((VerbIds.Topple, source, result), (v.Verb, v.Source, v.Result));
        Assert.Equal(new[] { target }, v.Targets.ToArray());
        Assert.IsType<AbilityResolved>(r.Events[^1]);
        Assert.Same(v, r.Events[^2]);
    }

    // No Topple on `unit`: no save, no Prone application, no Topple VerbFired and no mark.
    private static void AssertNoTopple(StepResult r, UnitId unit)
    {
        Assert.False(Saved(r, unit));
        Assert.DoesNotContain(r.Events, e => e is SaveAutoFailed or ConditionApplied or ConditionResisted);
        Assert.False(Toppling(r));
        Assert.True(r.State.FindUnit(unit) is not { } u || u.RoundMarks.IsEmpty);
    }

    // --- Attempts ---

    [Theory]
    [InlineData(Mace)]
    [InlineData(Greatclub)]
    public void A_hit_topples_a_target_that_fails_its_save(string weapon)
    {
        var (s, r) = Hitting(x => Scene(R, x, weapon, FrailId), x => Use(R, x, H, F));
        Assert.Equal(VerbIds.Topple, PlanOf(R, s).Verb?.Id);

        // Step 8's DamageDealt, then step 9's save and Prone, then (step 15) VerbFired just before AbilityResolved.
        int dealt = r.Events.IndexOf(r.Events.OfType<DamageDealt>().Single(d => d.Target == F));
        var save = Assert.Single(r.Events.OfType<SaveRolled>());
        Assert.Equal(F, save.Target);
        Assert.Equal(Difficulty(s, H), save.Result.Target);
        Assert.Equal(Effects.Number(R, s, F, "fortitude"), save.Result.Total - save.Result.Roll.Kept);
        Assert.False(save.Result.Success);
        var applied = Assert.Single(r.Events.OfType<ConditionApplied>());
        Assert.Equal((Conditions.ProneId, F, H), (applied.ConditionId, applied.Holder, applied.Source.Unit));
        Assert.True(dealt < r.Events.IndexOf(save));
        Assert.True(r.Events.IndexOf(save) < r.Events.IndexOf(applied));
        AssertVerb(r, H, F, VerbResult.Applied);
        Assert.True(Prone(r.State, F));
        AssertMarked(r.State, F);
    }

    [Theory]
    [InlineData(Mace)]
    [InlineData(Greatclub)]
    public void A_passed_save_resists_and_still_marks(string weapon)
    {
        var (_, r) = Hitting(x => Scene(R, x, weapon, SturdyId), x => Use(R, x, H, F));
        var save = Assert.Single(r.Events.OfType<SaveRolled>());
        Assert.True(save.Result.Success);
        var resisted = Assert.Single(r.Events.OfType<ConditionResisted>());
        Assert.Equal((Conditions.ProneId, F), (resisted.ConditionId, resisted.Holder));
        Assert.True(r.Events.IndexOf(save) < r.Events.IndexOf(resisted));
        Assert.DoesNotContain(r.Events, e => e is ConditionApplied);
        AssertVerb(r, H, F, VerbResult.Resisted);
        Assert.False(Prone(r.State, F));
        AssertMarked(r.State, F);
    }

    [Fact]
    public void An_auto_failed_save_topples()
    {
        GameState Make(ulong seed) => Give(Scene(R, seed, fortitude: SturdyId), F, FumblingId);
        var (s, r) = Hitting(Make, x => Use(R, x, H, F));
        Assert.True(Conditions.AutoFails(R, s, F, Save.Fortitude));

        Assert.Equal(new SaveAutoFailed(F, Save.Fortitude), Assert.Single(r.Events.OfType<SaveAutoFailed>()));
        Assert.DoesNotContain(r.Events, e => e is SaveRolled);
        Assert.Contains(r.Events, e => e is ConditionApplied { ConditionId: Conditions.ProneId, Holder.Value: 2 });
        AssertVerb(r, H, F, VerbResult.Applied);
        AssertMarked(r.State, F);
    }

    // --- Once per round, from any attacker ---

    [Fact]
    public void A_second_attacker_in_the_same_round_does_not_topple()
    {
        // The save passes, so F is never Prone: only the mark stops A2's attempt.
        StepResult Then(GameState x)
        {
            var first = Use(R, x, H, F);
            return !PlainHit(first) ? first : Use(R, TurnOf(R, first.State, A2), A2, F);
        }

        GameState Make(ulong seed) => Scene(R, seed, fortitude: SturdyId, ally: true);
        var s = Make(SeedWhere(Make, Then, PlainHit));

        var first = Use(R, s, H, F);
        Assert.True(PlainHit(first));
        Assert.True(Saved(first, F));
        AssertMarked(first.State, F);

        var t = TurnOf(R, first.State, A2);
        Assert.Equal(first.State.Combat!.Round, t.Combat!.Round);
        Assert.Equal(VerbIds.Topple, PlanOf(R, t, user: A2).Verb?.Id);
        var second = Use(R, t, A2, F);
        Assert.True(PlainHit(second));
        Assert.False(Saved(second, F));
        Assert.False(Toppling(second));
        AssertMarked(second.State, F);
    }

    /// <summary>
    /// VG 6.4 rule 6 (M1-21a): the count belongs to the verbs that share it, by their records, and not to one verb's id.
    /// Without <c>sharesToppleCount</c> an attempt adds nothing to it and does not read it.
    /// </summary>
    [Fact]
    public void A_verb_that_does_not_share_the_count_neither_adds_to_it_nor_reads_it()
    {
        var rules = RulesWith([MonsterStrike, OnHitFixture], ContentLoader.Load(ItemFixtures.EditedRepository(
            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords(Fumbling, Mighty)) + "]}"),
            ClassRecordKit.Swap(VerbsKind.File, "\"sharesToppleCount\": true, ", ""))));
        StepResult Then(GameState x)
        {
            var first = Use(rules, x, H, F);
            return !PlainHit(first) ? first : Use(rules, TurnOf(rules, first.State, A2), A2, F);
        }

        GameState Make(ulong seed) => Scene(rules, seed, fortitude: SturdyId, ally: true);
        var s = Make(SeedWhere(Make, Then, PlainHit));

        var first = Use(rules, s, H, F);
        Assert.True(Saved(first, F));
        Assert.False(GameState.RoundMarked(first.State, F, RoundKeys.Topple));

        var second = Use(rules, GameState.MarkRound(TurnOf(rules, first.State, A2), F, RoundKeys.Topple), A2, F);
        Assert.True(PlainHit(second));
        Assert.True(Saved(second, F));
    }

    [Fact]
    public void The_next_round_topples_again()
    {
        StepResult Then(GameState x)
        {
            var first = Use(R, x, H, F);
            return !PlainHit(first) ? first : Use(R, TurnOf(R, first.State, H), H, F);
        }

        GameState Make(ulong seed) => Scene(R, seed, fortitude: SturdyId);
        var s = Make(SeedWhere(Make, Then, PlainHit));

        var first = Use(R, s, H, F);
        Assert.True(Saved(first, F));

        var t = TurnOf(R, first.State, H);
        Assert.Equal(first.State.Combat!.Round + 1, t.Combat!.Round);
        var second = Use(R, t, H, F);
        Assert.True(PlainHit(second));
        Assert.True(Saved(second, F));
        AssertVerb(second, H, F, VerbResult.Resisted);
        AssertMarked(second.State, F);
    }

    [Fact]
    public void An_opener_Topple_does_not_block_round_ones_Topple()
    {
        // The opener is charged to the hero's round-1 turn (its one action), so a second action is the seam's.
        var rules = R.WithActionsPerTurn(2);
        StepResult Then(GameState x)
        {
            var opener = Use(rules, x, H, F);
            if (!PlainHit(opener))
            {
                return opener;
            }

            var t = opener.State;
            while (t.Combat!.CurrentUnit != H)
            {
                t = Ok(rules, t, new EndTurnCommand(t.Combat.CurrentUnit)).State;
            }

            return Use(rules, t, H, F);
        }

        GameState Make(ulong seed) => Scene(rules, seed, fortitude: SturdyId, calm: true);
        var s = Make(SeedWhere(Make, Then, PlainHit));

        var opener = Use(rules, s, H, F);
        Assert.True(PlainHit(opener));
        Assert.True(Saved(opener, F));
        Assert.True(Toppling(opener));

        // The opener's step settles into round 1, so its own state is already cleared. Its resolution, rebuilt from the
        // calls the engine's opener path makes (combat start, then the opener's use, before the settle loop), wrote the
        // mark under the before-round-1 marker: round 1's start is what clears it.
        var (used, held) = Resolution.Use(
            rules, Turns.BeginCombat(rules, s).Next, H, rules.Ability(Attack), new UnitsTarget([F]), opener: true, mode: AttackMode.Melee);
        Assert.True(held.Combat!.BeforeRound1);
        Assert.Equal(opener.Events.OfType<SaveRolled>().Single(), used.OfType<SaveRolled>().Single());
        AssertMarked(held, F);

        var after = opener.State;
        while (after.Combat!.CurrentUnit != H)
        {
            after = Ok(rules, after, new EndTurnCommand(after.Combat.CurrentUnit)).State;
        }

        Assert.Equal(1, after.Combat.Round);
        Assert.Empty(after.FindUnit(F)!.RoundMarks);
        var first = Use(rules, after, H, F);
        Assert.True(PlainHit(first));
        Assert.True(Saved(first, F));
        AssertMarked(first.State, F);
    }

    // --- No attempt ---

    [Fact]
    public void A_prone_target_is_not_attempted()
    {
        GameState Make(ulong seed) =>
            Conditions.Insert(R, Scene(R, seed, fortitude: FrailId), Conditions.ProneId, F, new EffectSource(F), ConditionInsert.None).Next;
        var (s, r) = Hitting(Make, x => Use(R, x, H, F));
        Assert.True(Conditions.HoldsProne(s, F));
        Assert.Equal(VerbIds.Topple, PlanOf(R, s).Verb?.Id);
        AssertNoTopple(r, F);
    }

    [Fact]
    public void A_declined_Topple_is_not_attempted()
    {
        StepResult Declined(GameState x) => Engine.Apply(x, Command(H, F) with { DeclineVerb = true }, R);
        var (s, r) = Hitting(x => Scene(R, x, fortitude: FrailId), Declined);
        Assert.Equal(VerbIds.Topple, PlanOf(R, s).Verb?.Id);
        AssertNoTopple(r, F);
    }

    [Fact]
    public void A_killing_hit_does_not_topple()
    {
        GameState Make(ulong seed) => Scene(R, seed, fortitude: FrailId, foe: Foe(2, 1, 1) with { Hp = 1 });
        var (_, r) = Hitting(Make, x => Use(R, x, H, F));
        Assert.Contains(r.Events, e => e is UnitDied d && d.Unit == F);
        AssertNoTopple(r, F);
    }

    public static TheoryData<string> OffRows => ["untrained", "minion profile"];

    [Theory]
    [MemberData(nameof(OffRows))]
    public void An_off_Topple_is_not_attempted(string row)
    {
        // Strained cannot occur: the mace and the greatclub have strengthClass none.
        if (row == "untrained")
        {
            var rules = R.WithUntrainedUnits([H]);
            var (s, r) = Hitting(x => Scene(rules, x, fortitude: FrailId), x => Use(rules, x, H, F));
            Assert.Null(PlanOf(rules, s).Verb);
            AssertNoTopple(r, F);
            return;
        }

        // A minion (1) with a profile mace attacks the frail, exposed run hero (2): Topple is inert on a minion.
        var m = new UnitId(1);
        var t = new UnitId(2);
        var profiled = R.WithMonsterProfiles([new MonsterAttackProfile(m, MonsterStrike.Id, 0, R.FindItem(Mace), false, null)]);
        var monster = Foe(1, 0, 1) with
        {
            Rank = UnitRank.Minion,
            Stats = Fixtures.EnemyStats with { Level = 4, Abilities = new Abilities(2, 0, 0, 0, 0, 0) },
            Abilities = [MonsterStrike.Id],
        };
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [monster, Hero(2, 1, 1)], seed, hero: t);
            return InFight(Give(Give(s, t, AbilityFixtures.Exposed), t, FrailId), m, t);
        }

        StepResult Strike(GameState s) => Engine.Apply(s, new UseAbilityCommand(m, MonsterStrike.Id, new UnitsTarget([t]), null), profiled);
        var (before, hit) = Hitting(Make, Strike);
        Assert.Null(PlanOf(profiled, before, MonsterStrike.Id, m, t).Verb);
        AssertNoTopple(hit, t);
    }

    // --- Shove prone's count is separate (RM N2) ---

    [Fact]
    public void Shove_prone_after_a_Topple_attempt_lands()
    {
        // Two attacks in the Attack action: the mace attempt (resisted, marked), then Shove prone on the same target. The
        // hero is Mighty, so the shove beats F's Sturdy Fortitude defence.
        var rules = R.WithAttacksPerAction(2);
        var shove = new UseAbilityCommand(H, "act.shove_prone", new UnitsTarget([F]));
        GameState Make(ulong seed) => Give(Scene(rules, seed, fortitude: SturdyId), H, MightyId);
        var (_, hit) = Hitting(Make, x => Use(rules, x, H, F));
        AssertVerb(hit, H, F, VerbResult.Resisted);
        AssertMarked(hit.State, F);

        var shoved = Ok(rules, hit.State, shove);
        Assert.True(shoved.Events.OfType<SkillContested>().Single().Success);
        Assert.Contains(shoved.Events, e => e is ConditionApplied { ConditionId: Conditions.ProneId, Holder.Value: 2 });
        Assert.True(Prone(shoved.State, F));
    }

    [Fact]
    public void Topple_after_shove_prone_and_Stand_is_attempted()
    {
        // H shoves F prone; F stands on its turn; A2's mace hit on F in the same round still rolls Topple's save.
        var shove = new UseAbilityCommand(H, "act.shove_prone", new UnitsTarget([F]));
        StepResult Then(GameState x)
        {
            var shoved = Ok(R, x, shove);
            var t = TurnOf(R, shoved.State, F);
            t = Ok(R, t, new StandCommand(F)).State;
            return Use(R, TurnOf(R, t, A2), A2, F);
        }

        GameState Make(ulong seed) => Give(Scene(R, seed, ally: true, order: [H, F, A2]), H, MightyId);
        var s = Make(SeedWhere(Make, Then, PlainHit));

        var shoved = Ok(R, s, shove);
        Assert.True(Prone(shoved.State, F));
        var stood = Ok(R, TurnOf(R, shoved.State, F), new StandCommand(F)).State;
        Assert.False(Prone(stood, F));
        var t = TurnOf(R, stood, A2);
        Assert.Equal(s.Combat!.Round, t.Combat!.Round);

        var r = Use(R, t, A2, F);
        Assert.True(PlainHit(r));
        Assert.True(Saved(r, F));
        Assert.True(Toppling(r));
    }

    // --- Resume (Review Focus 2) ---

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_resumed_declined_attack_does_not_topple(bool take)
    {
        var plain = Hero(1, 0, 1, str: 2);
        var hero = plain with { Abilities = [.. plain.Abilities.Append(OnHitId).Order(StringComparer.Ordinal)] };
        StepResult Declined(GameState x) => Engine.Apply(x, Command(H, F) with { DeclineVerb = true }, R);
        GameState Make(ulong seed) => Scene(R, seed, fortitude: FrailId, hero: hero);

        var (s, asked) = Hitting(Make, Declined, x => PlainHit(x) && x.State.Pending is { Kind: DecisionKind.OnHit });
        Assert.Equal(VerbIds.Topple, PlanOf(R, s).Verb?.Id);
        Assert.True(asked.State.Resolution!.DeclineVerb);

        var answered = Ok(R, asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, take ? Resolution.Take : Resolution.Decline));
        Assert.Contains(answered.Events, e => e is DamageDealt d && d.Target == F);
        AssertNoTopple(answered, F);
        Assert.False(Prone(answered.State, F));

        // Undeclined, the same suspended hit topples on resume.
        var undeclined = Ok(R, s, Command(H, F));
        Assert.Equal(DecisionKind.OnHit, undeclined.State.Pending!.Kind);
        var resumed = Ok(R, undeclined.State, new AnswerDecisionCommand(undeclined.State.Pending!.Id, take ? Resolution.Take : Resolution.Decline));
        Assert.True(Saved(resumed, F));
    }
}
