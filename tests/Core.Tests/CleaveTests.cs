using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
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
/// M1-16c-2 Task 10 (W 7.1 :662, W 7.5 step 12, W 7.6 :969-972, W 19 :1946-1948; owner answers 3 and 4; lead's call 7):
/// on a hit with a greataxe or handaxe whose verb is on, a kill included, the wielder makes a second attack against the
/// first unit in row-major order around the primary's anchor (its square after step 10, or the square it fell on) that is
/// of another faction, not Hidden, seen, in reach and a participant. The second attack is declared with
/// <see cref="AttackRole.Cleave"/>, rolls its own d20 through its own reaction window, deals the weapon's dice plus
/// min(0, Strength), asks its own step 7 (<see cref="CleaveChoiceTests"/>), and spends <see cref="TurnKeys.Cleave"/> once per turn. The hero (1, Strength 2) at
/// (1,1) unless named; the primary (2) at (2,1), exposed, on 1 HP unless named (a hit kills it); the candidate (3) at
/// (2,0), an exposed tough foe, unless named. In a fight on the hero's turn, the candidate in the order.
/// </summary>
public class CleaveTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);
    private static readonly UnitId Y = new(4);

    private const string Greataxe = "item.weapon.greataxe";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Dagger = "item.weapon.dagger";
    private const string OffHand = "act.offhand";

    /// <summary>The action-cost weapon attack (<c>WeaponResolutionTests.An_action_cost_weapon_attack_closes_and_never_opens</c>).</summary>
    private const string ActionId = "test.weapon_action";

    /// <summary>A weapon attack record with its own damage part, which a Cleave never deals.</summary>
    private const string ExtraId = "test.cleave.extra";

    private static readonly AbilityDefinition AttackRecord = ItemFixtures.Repository().All<AbilityDefinition>().Single(a => a.Id == Attack);

    private static readonly RulesContext R = RulesWith(
        [
            MonsterStrike, MonsterShot, OnHitFixture, PushOne,
            AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null),
            AttackRecord with { Id = ActionId, Cost = new AbilityCost(CostKind.Action) },
            AttackRecord with { Id = ExtraId, Damage = [new DamagePart(DamageType.Fire, 1, 4, 1)] },
        ]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........",
        "........");

    // The hero (default Strength 2 at (1,1)) armed with `weapon`; the primary (default a 1-HP foe at (2,1)), exposed; the
    // candidate (default an exposed tough foe at (2,0)) given `secondAc` and Hidden when asked, or none; `extra` units
    // after it. In a fight on the hero's turn (the candidate in the order unless `inOrder` is false) unless calm.
    private static GameState Scene(
        RulesContext rules, ulong seed, string weapon = Greataxe, Unit? hero = null, Unit? primary = null, Unit? second = null,
        bool noSecond = false, string? secondAc = AbilityFixtures.Exposed, bool hidden = false, bool inOrder = true,
        bool calm = false, Unit? extra = null)
    {
        var h = hero ?? Hero(1, 1, 1, str: 2);
        var f = primary ?? Foe(2, 2, 1) with { Hp = 1 };
        var x = noSecond ? null : second ?? ToughFoe(3, 2, 0);
        Unit[] units = x is null ? [h, f] : [h, f, x];
        if (extra is not null)
        {
            units = [.. units, extra];
        }

        var s = GameState.Create(Open, units, seed);
        s = Give(Arm(rules, s, H, weapon), F, AbilityFixtures.Exposed);
        if (x is not null && secondAc is not null)
        {
            s = Give(s, X, secondAc);
        }

        if (extra is not null)
        {
            s = Give(s, extra.Id, AbilityFixtures.Exposed);
        }

        if (hidden)
        {
            s = Conditions.Insert(rules, s, Conditions.HiddenId, X, new EffectSource(X), ConditionInsert.None).Next;
        }

        if (calm)
        {
            return s;
        }

        UnitId[] order = x is not null && inOrder ? [H, F, X] : [H, F];
        return InFight(s, extra is null ? order : [.. order, extra.Id]);
    }

    private static Unit Holding(Unit unit, string ability) =>
        unit with { Abilities = [.. unit.Abilities.Append(ability).Order(StringComparer.Ordinal)] };

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static StepResult With(RulesContext rules, GameState s, string ability, UnitId target, AttackMode? mode = null) =>
        Engine.Apply(s, new UseAbilityCommand(H, ability, new UnitsTarget([target]), mode), rules);

    // The attack roll on `target`, if any.
    private static AttackResult? RollOn(StepResult r, UnitId target) =>
        r.Events.OfType<AttackRolled>().SingleOrDefault(a => a.Target == target)?.Result;

    // Accepted, and the roll on the primary hit without a crit.
    private static bool PrimaryHit(StepResult r) => r.Ok && RollOn(r, F) is { Hit: true, Crit: false };

    // PrimaryHit, and the Cleave roll on `second` hit without a crit.
    private static bool BothHit(StepResult r, UnitId second) => PrimaryHit(r) && RollOn(r, second) is { Hit: true, Crit: false };

    private static bool BothHit(StepResult r) => BothHit(r, X);

    private static bool Cleaved(StepResult r) => r.Events.OfType<VerbFired>().Any(v => v.Verb == TurnKeys.Cleave);

    private static bool HasKey(GameState s, UnitId unit) => s.FindUnit(unit)!.LastUsed.Any(u => u.Key == TurnKeys.Cleave);

    // The first seeded Scene (through `make`) whose step `act` is `wanted`, and that step.
    private static (GameState State, StepResult Step) Seeded(
        Func<ulong, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool> wanted)
    {
        var s = make(SeedWhere(make, act, wanted));
        var r = act(s);
        Assert.True(wanted(r));
        return (s, r);
    }

    // The events after the primary's AttackRolled, as types.
    private static Type[] After(StepResult r)
    {
        var types = Types(r);
        return types[(Array.IndexOf(types, typeof(AttackRolled)) + 1)..];
    }

    private static void AssertVerb(StepResult r, UnitId source, UnitId second, VerbResult result)
    {
        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((TurnKeys.Cleave, source, result), (v.Verb, v.Source, v.Result));
        Assert.Equal(new[] { second }, v.Targets.ToArray());
    }

    private static void AssertNoCleave(StepResult r, UnitId user)
    {
        Assert.DoesNotContain(r.Events, e => e is AttackDeclared d && d.Role == AttackRole.Cleave);
        Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.Single(r.Events.OfType<AttackRolled>());
        Assert.False(Cleaved(r));
        Assert.False(HasKey(r.State, user));
    }

    // The Cleave plan of the hero's `ability` on `second`, on `s`.
    private static AttackPlan CleavePlan(GameState s, UnitId second, string ability = Attack) =>
        WeaponAttack.Plan(R, s, H, R.Ability(ability), AttackMode.Melee, second, role: AttackRole.Cleave);

    // --- The second attack ---

    // The greataxe rolls Strength only; the light handaxe may roll either, and against the exposed X both hit on every
    // face but 1 with the same flat (min(0, Strength) is 0 for both), so the tie goes to Dexterity (W 6.2).
    [Theory]
    [InlineData(Greataxe, 12, Ability.Strength)]
    [InlineData(Handaxe, 6, Ability.Dexterity)]
    public void A_kill_cleaves_a_foe_beside_the_fallen_target(string weapon, int sides, Ability ability)
    {
        GameState Make(ulong seed) => Scene(R, seed, weapon);
        var (s, r) = Seeded(Make, x => Use(R, x, H, F), BothHit);
        Assert.Equal(TurnKeys.Cleave, WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F).Verb?.Id);

        Assert.Equal(
            [
                typeof(DamageRolled), typeof(DamageDealt), typeof(UnitDied), typeof(AttackDeclared), typeof(AttackRolled),
                typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(AbilityResolved),
            ],
            After(r));
        Assert.Null(r.State.FindUnit(F));
        var declared = r.Events.OfType<AttackDeclared>().Single(d => d.Target == X);
        Assert.Equal(new AttackDeclared(H, X, AttackKind.Melee, RollMode.Normal, false, ability, weapon, AttackRole.Cleave), declared);

        var rolled = Assert.Single(r.Events.OfType<DamageRolled>(), d => d.Target == X);
        Assert.False(rolled.Roll.Crit);
        var part = Assert.Single(rolled.Roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Slashing, 1, sides, 0), part.Part);
        var dealt = r.Events.OfType<DamageDealt>().Single(d => d.Target == X);
        Assert.Equal(dealt.HpAfter, r.State.FindUnit(X)!.Hp);
        Assert.True(dealt.Total > 0);

        AssertVerb(r, H, X, VerbResult.Applied);
        Assert.Contains(new TurnKeyUse(TurnKeys.Cleave, s.TurnId), r.State.FindUnit(H)!.LastUsed);

        // Lead's call 8: the follow-up is an own-turn weapon AttackDeclared, so it counts.
        Assert.Equal(2, r.State.FindUnit(H)!.Budget.AttacksDeclared);
    }

    [Fact]
    public void A_Cleave_miss_spends_the_key()
    {
        GameState Make(ulong seed) => Scene(R, seed, secondAc: AbilityFixtures.Guarded);
        var (s, r) = Seeded(Make, x => Use(R, x, H, F), x => PrimaryHit(x) && RollOn(x, X) is { Hit: false });

        Assert.Equal(
            [typeof(DamageRolled), typeof(DamageDealt), typeof(UnitDied), typeof(AttackDeclared), typeof(AttackRolled), typeof(VerbFired), typeof(AbilityResolved)],
            After(r));
        Assert.DoesNotContain(r.Events, e => e is DamageRolled d && d.Target == X);
        AssertVerb(r, H, X, VerbResult.Missed);
        Assert.Equal(60, r.State.FindUnit(X)!.Hp);
        Assert.Contains(new TurnKeyUse(TurnKeys.Cleave, s.TurnId), r.State.FindUnit(H)!.LastUsed);
    }

    // Test 18 (owner answer 4): the record's push moves the standing primary at step 10, so step 12's candidates are
    // around its new square. F, a tough foe at (2,1), is pushed to (3,1).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_anchor_follows_the_push(bool besideNewSquare)
    {
        var hero = Holding(Hero(1, 1, 1, str: 2), PushOneId);
        var second = besideNewSquare ? ToughFoe(3, 2, 0) : ToughFoe(3, 1, 0);
        StepResult Pushed(GameState x) => With(R, x, PushOneId, F);
        GameState Make(ulong seed) => Scene(R, seed, hero: hero, primary: ToughFoe(2, 2, 1), second: second);

        var (s, r) = Seeded(Make, Pushed, x => PrimaryHit(x) && (!besideNewSquare || RollOn(x, X) is { Hit: true }));
        Assert.Equal(TurnKeys.Cleave, WeaponAttack.Plan(R, s, H, R.Ability(PushOneId), AttackMode.Melee, F).Verb?.Id);
        var moved = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal((new GridPos(2, 1), new GridPos(3, 1)), (moved.From, moved.To));
        Assert.Equal(new GridPos(3, 1), r.State.FindUnit(F)!.Pos);

        if (!besideNewSquare)
        {
            // X at (1,0) is beside F's old square only: a candidate there, none at the new square.
            Assert.Equal(X, WeaponAttack.CleaveCandidate(R, s, H, R.Ability(PushOneId), F, new GridPos(2, 1), null, null));
            Assert.Null(WeaponAttack.CleaveCandidate(R, r.State, H, R.Ability(PushOneId), F, new GridPos(3, 1), null, null));
            AssertNoCleave(r, H);

            // act.attack on the same seed pushes nothing, so X beside F's square is cleaved.
            var plain = Use(R, s, H, F);
            Assert.True(PrimaryHit(plain));
            Assert.DoesNotContain(plain.Events, e => e is ForcedMoved);
            Assert.True(Cleaved(plain));
            return;
        }

        AssertVerb(r, H, X, VerbResult.Applied);
        var declared = r.Events.OfType<AttackDeclared>().Single(d => d.Role == AttackRole.Cleave);
        Assert.Equal(X, declared.Target);
        Assert.True(r.Events.IndexOf(moved) < r.Events.IndexOf(declared));
    }

    [Fact]
    public void A_thrown_handaxe_does_not_cleave()
    {
        GameState Make(ulong seed) => Scene(R, seed, Handaxe);
        var (s, r) = Seeded(Make, x => Use(R, x, H, F, AttackMode.Throw), PrimaryHit);
        Assert.Null(WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Throw, F).Verb);
        Assert.Equal(X, WeaponAttack.CleaveCandidate(R, s, H, R.Ability(Attack), F, new GridPos(2, 1), null, null));
        Assert.Null(r.State.FindUnit(F));
        AssertNoCleave(r, H);
    }

    [Fact]
    public void A_declined_Cleave_spends_nothing()
    {
        StepResult Declined(GameState x) => Engine.Apply(x, new UseAbilityCommand(H, Attack, new UnitsTarget([F]), null, DeclineVerb: true), R);
        GameState Make(ulong seed) => Scene(R, seed);
        var (s, r) = Seeded(Make, Declined, PrimaryHit);
        Assert.Equal(X, WeaponAttack.CleaveCandidate(R, s, H, R.Ability(Attack), F, new GridPos(2, 1), null, null));
        Assert.Null(WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F, declineVerb: true).Verb);
        Assert.Null(r.State.FindUnit(F));
        AssertNoCleave(r, H);
        Assert.Equal(1, r.State.FindUnit(H)!.Budget.AttacksDeclared);
    }

    // --- Once per turn (W 7.2 rule 10; W 20.3) ---

    [Fact]
    public void A_second_Cleave_in_the_same_turn_does_nothing()
    {
        var rules = R.WithAttacksPerAction(2);
        GameState Make(ulong seed) => Scene(rules, seed, primary: ToughFoe(2, 2, 1));
        StepResult Both(GameState x)
        {
            var first = Use(rules, x, H, F);
            return BothHit(first) ? Use(rules, first.State, H, F) : first;
        }

        var s = Make(SeedWhere(Make, Both, PrimaryHit));
        var first = Use(rules, s, H, F);
        Assert.True(BothHit(first));
        AssertVerb(first, H, X, VerbResult.Applied);
        int hp = first.State.FindUnit(X)!.Hp;

        var second = Use(rules, first.State, H, F);
        Assert.True(PrimaryHit(second));
        Assert.Equal(X, WeaponAttack.CleaveCandidate(rules, second.State, H, rules.Ability(Attack), F, new GridPos(2, 1), null, null));
        Assert.Single(second.Events.OfType<AttackDeclared>());
        Assert.False(Cleaved(second));
        Assert.Equal(hp, second.State.FindUnit(X)!.Hp);
    }

    [Fact]
    public void The_next_own_turn_cleaves_again()
    {
        GameState Make(ulong seed) => Scene(R, seed, primary: ToughFoe(2, 2, 1));
        GameState EndRound(GameState t)
        {
            foreach (var who in new[] { H, F, X })
            {
                t = Ok(R, t, new EndTurnCommand(who)).State;
            }

            return t;
        }

        StepResult Next(GameState x)
        {
            var first = Use(R, x, H, F);
            return BothHit(first) ? Use(R, EndRound(first.State), H, F) : first;
        }

        var s = Make(SeedWhere(Make, Next, BothHit));
        var r1 = Use(R, s, H, F);
        Assert.True(BothHit(r1));
        Assert.True(Cleaved(r1));

        var t = EndRound(r1.State);
        Assert.Equal(H, t.Combat!.CurrentUnit);
        Assert.True(t.TurnId > s.TurnId);
        var r2 = Use(R, t, H, F);
        Assert.True(BothHit(r2));
        AssertVerb(r2, H, X, VerbResult.Applied);
        Assert.Contains(new TurnKeyUse(TurnKeys.Cleave, t.TurnId), r2.State.FindUnit(H)!.LastUsed);
    }

    [Fact]
    public void An_opener_Cleave_does_not_block_the_first_turn_Cleave()
    {
        // The opener is charged to the striker's round-1 turn (its one action), so a second action is the seam's.
        var rules = R.WithActionsPerTurn(2);
        GameState Make(ulong seed) => Scene(rules, seed, primary: ToughFoe(2, 2, 1), calm: true);
        GameState ToHero(GameState t)
        {
            while (t.Combat!.CurrentUnit != H)
            {
                t = Ok(rules, t, new EndTurnCommand(t.Combat.CurrentUnit)).State;
            }

            return t;
        }

        StepResult Then(GameState x)
        {
            var opener = Use(rules, x, H, F);
            return BothHit(opener) ? Use(rules, ToHero(opener.State), H, F) : opener;
        }

        var s = Make(SeedWhere(Make, Then, BothHit));
        long declaration = Turns.CombatStartView(rules, s).TurnId;

        // The opener cleaves, and spends the key at the declaration's turn id, before round 1.
        var opener = Use(rules, s, H, F);
        Assert.True(BothHit(opener));
        AssertVerb(opener, H, X, VerbResult.Applied);
        Assert.Contains(new TurnKeyUse(TurnKeys.Cleave, declaration), opener.State.FindUnit(H)!.LastUsed);

        var t = ToHero(opener.State);
        Assert.True(t.TurnId > declaration);
        Assert.False(WeaponAttack.Spent(t, H, TurnKeys.Cleave));
        var first = Use(rules, t, H, F);
        Assert.True(BothHit(first));
        AssertVerb(first, H, X, VerbResult.Applied);
        Assert.Contains(new TurnKeyUse(TurnKeys.Cleave, t.TurnId), first.State.FindUnit(H)!.LastUsed);
    }

    // --- The candidate (owner answer 3; lead's call 7) ---

    public static TheoryData<string> NotCandidates => ["ally", "hidden", "non-participant", "out of reach"];

    [Theory]
    [MemberData(nameof(NotCandidates))]
    public void Only_a_seen_hostile_participant_in_reach_is_a_candidate(string row)
    {
        GameState Make(ulong seed) => row switch
        {
            "ally" => Scene(R, seed, second: Hero(3, 2, 0)),
            "hidden" => Scene(R, seed, hidden: true),
            "non-participant" => Scene(R, seed, inOrder: false),
            _ => Scene(R, seed, second: ToughFoe(3, 3, 0)),
        };

        var (s, r) = Seeded(Make, x => Use(R, x, H, F), PrimaryHit);
        switch (row)
        {
            case "ally":
                Assert.Equal(s.FindUnit(H)!.Faction, s.FindUnit(X)!.Faction);
                break;
            case "hidden":
                Assert.True(Conditions.HoldsHidden(s, X));
                break;
            case "non-participant":
                Assert.DoesNotContain(X, s.Combat!.Order);
                break;
            default:
                Assert.Equal(1, GridPos.Distance(s.FindUnit(X)!.Pos, new GridPos(2, 1)));
                Assert.Equal(2, GridPos.Distance(s.FindUnit(X)!.Pos, s.FindUnit(H)!.Pos));
                break;
        }

        Assert.Equal(TurnKeys.Cleave, WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F).Verb?.Id);
        Assert.Null(WeaponAttack.CleaveCandidate(R, s, H, R.Ability(Attack), F, new GridPos(2, 1), null, null));
        Assert.Null(r.State.FindUnit(F));
        AssertNoCleave(r, H);
    }

    [Fact]
    public void Two_candidates_take_the_row_major_first()
    {
        // Y (4) at (1,0) is upper-left of X (3) at (2,2) around F's square (2,1): Y comes first, though its id is larger.
        GameState Make(ulong seed) => Scene(R, seed, second: ToughFoe(3, 2, 2), extra: ToughFoe(4, 1, 0));
        var (s, r) = Seeded(Make, x => Use(R, x, H, F), x => BothHit(x, Y));
        Assert.Equal(Y, WeaponAttack.CleaveCandidate(R, s, H, R.Ability(Attack), F, new GridPos(2, 1), null, null));

        AssertVerb(r, H, Y, VerbResult.Applied);
        Assert.Equal(Y, r.Events.OfType<AttackDeclared>().Single(d => d.Role == AttackRole.Cleave).Target);
        Assert.DoesNotContain(r.Events, e => e is AttackRolled a && a.Target == X);
        Assert.Equal(60, r.State.FindUnit(X)!.Hp);
    }

    // --- The second attack's roll and damage (W 7.6 :969-972; W 19 :1946-1948) ---

    [Theory]
    [InlineData(Handaxe, -1, 3, Ability.Dexterity, 6, -1)]
    [InlineData(Greataxe, 2, 0, Ability.Strength, 12, 0)]
    public void Cleave_adds_only_a_negative_Strength(string weapon, int str, int dex, Ability ability, int sides, int flat)
    {
        GameState Make(ulong seed) => Scene(R, seed, weapon, hero: Holding(Hero(1, 1, 1, str, dex), ExtraId));
        var (s, r) = Seeded(Make, x => With(R, x, ExtraId, F), BothHit);

        var plan = CleavePlan(s, X, ExtraId);
        var part = new DamagePart(DamageType.Slashing, 1, sides, flat);
        Assert.Equal((ability, AttackRole.Cleave, 0), (plan.Spec.Ability, plan.Role, plan.ExploitDice));
        Assert.Equal(new[] { part }, plan.Parts.ToArray());
        Assert.Null(plan.Verb);
        Assert.False(plan.Aim || plan.Lunge);

        // The primary deals the record's own part too; the Cleave never does.
        Assert.Contains(R.Ability(ExtraId).Damage[0], r.Events.OfType<DamageRolled>().Single(d => d.Target == F).Roll.Parts.Select(p => p.Part));
        Assert.Equal(ability, r.Events.OfType<AttackDeclared>().Single(d => d.Target == X).Ability);
        var rolled = r.Events.OfType<DamageRolled>().Single(d => d.Target == X);
        Assert.Equal(new[] { part }, rolled.Roll.Parts.Select(p => p.Part).ToArray());
    }

    [Fact]
    public void A_natural_20_Cleave_crits()
    {
        GameState Make(ulong seed) => Scene(R, seed);
        var (_, r) = Seeded(Make, x => Use(R, x, H, F), x => PrimaryHit(x) && RollOn(x, X) is { Roll.Kept: 20 });
        Assert.True(RollOn(r, X)!.Value.Crit);
        var rolled = r.Events.OfType<DamageRolled>().Single(d => d.Target == X);
        Assert.True(rolled.Roll.Crit);
        var part = Assert.Single(rolled.Roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Slashing, 1, 12, 0), part.Part);
        Assert.Equal(2, part.Faces.Length);
        AssertVerb(r, H, X, VerbResult.Applied);
    }

    [Fact]
    public void An_automatic_reaction_to_the_Cleave_roll_applies()
    {
        // X holds the shield ward (+2 to the attack's target, always): it fires on the Cleave's roll.
        GameState Make(ulong seed) => Scene(R, seed, second: Holding(ToughFoe(3, 2, 0), AbilityFixtures.ShieldWard));
        var (s, r) = Seeded(Make, x => Use(R, x, H, F), x => PrimaryHit(x) && RollOn(x, X) is not null);

        var taken = Assert.Single(r.Events.OfType<ReactionTaken>());
        Assert.Equal(new ReactionTaken(X, AbilityFixtures.ShieldWard), taken);
        var declared = r.Events.OfType<AttackDeclared>().Single(d => d.Target == X);
        var rolled = r.Events.OfType<AttackRolled>().Single(a => a.Target == X);
        Assert.InRange(r.Events.IndexOf(taken), r.Events.IndexOf(declared) + 1, r.Events.IndexOf(rolled) - 1);

        var setup = CleavePlan(s, X).Setup;
        Assert.Equal(setup.Target + 2, rolled.Result.Target);
        Assert.True(r.State.FindUnit(X)!.Budget.ReactionUsed);
    }

    [Fact]
    public void A_Cleave_hit_offers_its_own_step_7()
    {
        // The hero holds the onHit fixture: the primary's hit asks; declined, the Cleave hits and asks again (M1-20d;
        // CleaveChoiceTests has the rest). Declined too, the attack closes as a Cleave does.
        GameState Make(ulong seed) => Scene(R, seed, hero: Holding(Hero(1, 1, 1, str: 2), OnHitId), primary: ToughFoe(2, 2, 1));
        StepResult Both(GameState x)
        {
            var asked = Use(R, x, H, F);
            return asked.State.Pending is { Kind: DecisionKind.OnHit }
                ? Engine.Apply(asked.State, new AnswerDecisionCommand(asked.State.Pending.Id, Resolution.Decline), R)
                : asked;
        }

        var s = Make(SeedWhere(Make, Both, x => x.Ok && RollOn(x, X) is { Hit: true }));
        var asked = Use(R, s, H, F);
        Assert.True(PrimaryHit(asked));
        Assert.Single(asked.Events.OfType<DecisionRequested>());
        Assert.Equal(DecisionKind.OnHit, asked.State.Pending!.Kind);

        var answered = Ok(R, asked.State, new AnswerDecisionCommand(asked.State.Pending.Id, Resolution.Decline));
        Assert.True(RollOn(answered, X) is { Hit: true });
        Assert.Equal(DecisionKind.OnHit, answered.State.Pending!.Kind);
        Assert.Equal((X, F), (answered.State.Resolution!.Secondary, answered.State.Resolution.Locked[0]));
        Assert.DoesNotContain(answered.Events, e => e is VerbFired);

        var closed = Ok(R, answered.State, new AnswerDecisionCommand(answered.State.Pending.Id, Resolution.Decline));
        Assert.Null(closed.State.Pending);
        AssertVerb(closed, H, X, VerbResult.Applied);
    }

    // --- The off hand (M1-16c-2 Task 13; lead's call 7) ---

    [Fact]
    public void An_off_hand_handaxe_cleaves_with_the_off_hand()
    {
        // A dagger in the main hand, a handaxe in the off hand. The dagger attacks the candidate first (any result), which
        // unlocks the off hand; the off-hand handaxe then kills the primary and cleaves the candidate with the off hand.
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Hero(1, 1, 1, str: 2), Foe(2, 2, 1) with { Hp = 1 }, ToughFoe(3, 2, 0)], seed);
            s = Give(Give(Arm(R, s, H, Dagger, Handaxe), F, AbilityFixtures.Exposed), X, AbilityFixtures.Exposed);
            return InFight(s, H, F, X);
        }

        StepResult Both(GameState x)
        {
            var main = Use(R, x, H, X);
            return main.Ok ? With(R, main.State, OffHand, F) : main;
        }

        var (s, r) = Seeded(Make, Both, BothHit);
        Assert.Equal(Dagger, Weapons.Held(R, s, H, Hand.Main)!.Id);
        var cleave = r.Events.OfType<AttackDeclared>().Single(d => d.Role == AttackRole.Cleave);
        Assert.Equal((X, Handaxe), (cleave.Target, cleave.Weapon));
        var dealt = r.Events.OfType<DamageRolled>().Single(d => d.Target == X);
        Assert.Equal(new DamagePart(DamageType.Slashing, 1, 6, 0), dealt.Roll.Parts[0].Part);
        AssertVerb(r, H, X, VerbResult.Applied);
        Assert.True(HasKey(r.State, H));
    }

    [Fact]
    public void A_paired_handaxe_cleaves_once_per_turn()
    {
        // Lead's call 7: one verb.cleave key per wielder, not per hand. A handaxe in each hand. The main-hand kill on the
        // primary (2,1) cleaves X (2,0); then the off-hand kill on Y (0,2), whose burst holds the tough Z (1,2), cleaves
        // nothing.
        var y = new UnitId(5);
        var z = Y;
        GameState Make(ulong seed)
        {
            var s = GameState.Create(
                Open,
                [Hero(1, 1, 1, str: 2), Foe(2, 2, 1) with { Hp = 1 }, ToughFoe(3, 2, 0), ToughFoe(4, 1, 2), Foe(5, 0, 2) with { Hp = 1 }],
                seed);
            s = Arm(R, s, H, Handaxe, Handaxe);
            foreach (var unit in new[] { F, X, z, y })
            {
                s = Give(s, unit, AbilityFixtures.Exposed);
            }

            return InFight(s, H, F, X, z, y);
        }

        StepResult Main(GameState x) => Use(R, x, H, F);
        StepResult Both(GameState x)
        {
            var main = Main(x);
            return BothHit(main) ? With(R, main.State, OffHand, y) : main;
        }

        var (s, r) = Seeded(Make, Both, b => b.Ok && RollOn(b, y) is { Hit: true });
        var main = Main(s);
        Assert.True(BothHit(main));
        AssertVerb(main, H, X, VerbResult.Applied);
        Assert.Contains(new TurnKeyUse(TurnKeys.Cleave, s.TurnId), main.State.FindUnit(H)!.LastUsed);

        Assert.Null(r.State.FindUnit(y));
        Assert.Equal(AttackRole.OffHand, r.Events.OfType<AttackDeclared>().Single().Role);
        Assert.Single(r.Events.OfType<AttackRolled>());
        Assert.False(Cleaved(r));
        Assert.Null(RollOn(r, z));
        Assert.Contains(new TurnKeyUse(TurnKeys.Cleave, s.TurnId), r.State.FindUnit(H)!.LastUsed);

        // Not vacuous: with the key cleared, the same off-hand kill cleaves Z with the off hand.
        var hero = main.State.FindUnit(H)!;
        var cleared = main.State with
        {
            Units = main.State.Units.SetItem(
                main.State.Units.IndexOf(hero), hero with { LastUsed = [.. hero.LastUsed.Where(u => u.Key != TurnKeys.Cleave)] }),
        };
        var again = With(R, cleared, OffHand, y);
        Assert.True(Cleaved(again));
        Assert.Equal(Handaxe, again.Events.OfType<AttackDeclared>().Single(d => d.Role == AttackRole.Cleave).Weapon);
        Assert.NotNull(RollOn(again, z));
    }

    // --- The counters (lead's call 8; Review Focus 6) ---

    [Fact]
    public void A_Cleave_counts_as_an_attack_but_not_an_Attack_action_attack()
    {
        var hero = Holding(Hero(1, 1, 1, str: 2), ActionId);
        GameState Make(ulong seed) => Scene(R, seed, Handaxe, hero: hero);
        // The baseline's X stands out of reach, so the fight goes on after F falls but nothing is cleaved.
        GameState Alone(ulong seed) => Scene(R, seed, Handaxe, hero: hero, second: ToughFoe(3, 5, 0));
        StepResult Strike(GameState x) => With(R, x, ActionId, F);

        var (s, r) = Seeded(Make, Strike, BothHit);
        AssertVerb(r, H, X, VerbResult.Applied);
        var baseline = Strike(Alone(SeedWhere(Make, Strike, BothHit)));
        Assert.True(PrimaryHit(baseline));
        Assert.Single(baseline.Events.OfType<AttackDeclared>());

        var with = r.State.FindUnit(H)!.Budget;
        var without = baseline.State.FindUnit(H)!.Budget;
        Assert.Equal(without.AttacksUsed, with.AttacksUsed);
        Assert.Equal((1, 2), (without.AttacksDeclared, with.AttacksDeclared));
        Assert.Equal((0, 0), (without.LightAttackAction, with.LightAttackAction));
        Assert.Equal(s.FindUnit(H)!.Budget.AttacksUsed, with.AttacksUsed);
    }

    // --- The run (Global Constraints: nothing after s.Ended) ---

    [Fact]
    public void A_Cleave_that_ends_the_run_raises_nothing_after()
    {
        // The monster (1, Strength 2) at (1,1) with a greataxe profile; a party unit (2) at (2,1), exposed, its primary;
        // the run's hero (3) at (2,0) on 1 HP, exposed, its Cleave candidate.
        var m = H;
        var a = F;
        var t = X;
        var rules = R.WithMonsterProfiles([new MonsterAttackProfile(m, MonsterStrike.Id, 0, R.FindItem(Greataxe), false, null)]);
        var monster = Foe(1, 1, 1) with
        {
            Stats = Fixtures.EnemyStats with { Level = 4, Abilities = new Abilities(2, 0, 0, 0, 0, 0) },
            Abilities = [MonsterStrike.Id],
        };
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [monster, Hero(2, 2, 1), Hero(3, 2, 0) with { Hp = 1 }], seed, hero: t);
            return InFight(Give(Give(s, a, AbilityFixtures.Exposed), t, AbilityFixtures.Exposed), m, a, t);
        }

        StepResult Strike(GameState s) => Engine.Apply(s, new UseAbilityCommand(m, MonsterStrike.Id, new UnitsTarget([a])), rules);
        var (s, r) = Seeded(Make, Strike, x => x.Ok && RollOn(x, a) is { Hit: true } && x.State.Ended is not null);
        Assert.Equal(TurnKeys.Cleave, WeaponAttack.Plan(rules, s, m, rules.Ability(MonsterStrike.Id), AttackMode.Melee, a).Verb?.Id);
        Assert.Equal(t, WeaponAttack.CleaveCandidate(rules, s, m, rules.Ability(MonsterStrike.Id), a, new GridPos(2, 1), null, null));

        Assert.NotNull(r.Events.OfType<AttackDeclared>().SingleOrDefault(d => d.Target == t && d.Role == AttackRole.Cleave));
        Assert.True(RollOn(r, t) is { Hit: true });
        Assert.Equal(0, r.Events.OfType<DamageDealt>().Single(d => d.Target == t).HpAfter);
        Assert.Equal(typeof(RunEnded), Types(r)[^1]);
        Assert.DoesNotContain(r.Events, e => e is VerbFired or ExploitApplied or AbilityResolved);
    }

    // --- The ask-me window (M1-16c-2 Task 11; W 7.6 :969-972; owner answer 3; Review Focus 2) ---

    // The monster (1) at (1,1) with a greataxe profile (Strength 2), or with `shot` a Dexterity handaxe profile
    // (Dexterity 3, Keen, so Exploit); the party unit F (2) at (2,1) on 1 HP, exposed, its primary; the run's hero X (3)
    // at (2,0), exposed, on `xHp`, holding the shield ward on "ask me" when `ward`, its Cleave candidate. In a fight on the
    // monster's turn.
    private static RulesContext WardRules(bool shot) =>
        R.WithMonsterProfiles(
            [new MonsterAttackProfile(H, shot ? MonsterShot.Id : MonsterStrike.Id, 0, R.FindItem(shot ? Handaxe : Greataxe), false, null)]);

    private static readonly RulesContext AxeRules = WardRules(shot: false);
    private static readonly RulesContext ShotRules = WardRules(shot: true);

    private static GameState WardScene(ulong seed, bool ward, bool shot = false, int xHp = Fixtures.FullHp)
    {
        var monster = Foe(1, 1, 1) with
        {
            Stats = Fixtures.EnemyStats with { Level = 4, Abilities = shot ? new Abilities(0, 3, 0, 0, 0, 0) : new Abilities(2, 0, 0, 0, 0, 0) },
            Abilities = [shot ? MonsterShot.Id : MonsterStrike.Id],
        };
        var plain = Hero(3, 2, 0) with { Hp = xHp };
        var x = ward
            ? Holding(plain, AbilityFixtures.ShieldWard) with { Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)] }
            : plain;
        var s = GameState.Create(Open, [monster, Hero(2, 2, 1) with { Hp = 1 }, x], seed, hero: X);
        s = Give(Give(s, F, AbilityFixtures.Exposed), X, AbilityFixtures.Exposed);
        if (shot)
        {
            s = Give(s, H, KeenId);
        }

        return InFight(s, H, F, X);
    }

    // The monster's attack on F under `rules` (ShotRules for the handaxe profile).
    private static StepResult Strike(RulesContext rules, GameState s, bool decline = false) =>
        Engine.Apply(
            s,
            new UseAbilityCommand(H, ReferenceEquals(rules, ShotRules) ? MonsterShot.Id : MonsterStrike.Id, new UnitsTarget([F]), null, DeclineVerb: decline),
            rules);

    private static StepResult AnswerWard(RulesContext rules, GameState asked, bool take) =>
        Ok(rules, asked, new AnswerDecisionCommand(asked.Pending!.Id, take ? Resolution.Take : Resolution.Decline));

    // Suspended on X's ward, asked about the Cleave's roll after the primary's kill.
    private static bool AskedOnX(StepResult r) =>
        r.Ok && RollOn(r, F) is { Hit: true, Crit: false } && r.State.Pending is { Kind: DecisionKind.Reaction } p && p.Unit == X;

    // SkewerTests' Describe, with VerbFired's targets written out.
    private static string Describe(GameEvent e) => e switch
    {
        DamageRolled d => $"DamageRolled {d.Target} {d.Roll.Crit} "
            + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}")),
        VerbFired v => $"VerbFired {v.Verb} {v.Source} [{string.Join(",", v.Targets)}] {v.Result}",
        _ => e.ToString(),
    };

    [Fact]
    public void A_warded_Cleave_suspends_and_resumes_as_an_unsuspended_one()
    {
        var rules = AxeRules;
        GameState Make(ulong seed) => WardScene(seed, ward: true);
        StepResult Resumed(GameState x)
        {
            var asked = Strike(rules, x);
            return AskedOnX(asked) ? AnswerWard(rules, asked.State, take: false) : asked;
        }

        ulong seed = SeedWhere(Make, Resumed, x => x.Ok && RollOn(x, X) is { Hit: true, Crit: false });
        var asked = Strike(rules, Make(seed));
        Assert.True(AskedOnX(asked));

        // The frame: the dead primary stays Locked[Index]; the reactor is the secondary target; the primary took no Exploit.
        var frame = asked.State.Resolution!;
        Assert.Null(asked.State.FindUnit(F));
        Assert.Equal(F, frame.Locked[frame.Index]);
        Assert.Equal((X, 0), (frame.Secondary, frame.PrimaryExploit));
        Assert.Equal(Ability.Strength, frame.AttackAbility);
        Assert.Equal(typeof(DecisionRequested), Types(asked)[^1]);
        Assert.Single(asked.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave && d.Target == X);
        Assert.Contains(frame.Held, e => e is UnitDied d && d.Unit == F);

        // Lead's call 8: the Cleave counted when it was declared, before the suspension.
        Assert.Equal(2, asked.State.FindUnit(H)!.Budget.AttacksDeclared);

        // The save round-trips byte for byte, the held UnitDied and the Cleave fields included.
        string json = Snapshot.Save(asked.State);
        Assert.Contains("\"secondary\":3,", json);
        Assert.Contains("\"primaryExploit\":0", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Contains(loaded.Resolution!.Held, e => e is UnitDied d && d.Unit == F);

        var answered = AnswerWard(rules, asked.State, take: false);
        var fromLoaded = AnswerWard(rules, loaded, take: false);
        Assert.Equal(Snapshot.Save(answered.State), Snapshot.Save(fromLoaded.State));
        Assert.Equal(answered.Events.Select(Describe), fromLoaded.Events.Select(Describe));

        // P1's definition: the resume, less the window's events, is the unsuspended run (X without the ward).
        var baseline = Strike(rules, WardScene(seed, ward: false));
        Assert.True(RollOn(baseline, X) is { Hit: true });
        Type[] window = [typeof(DecisionRequested), typeof(DecisionResolved), typeof(ReactionTaken)];
        var resumed = asked.Events.Concat(answered.Events).Where(e => !window.Contains(e.GetType()));
        Assert.Equal(baseline.Events.Select(Describe), resumed.Select(Describe));
        Assert.Equal(baseline.State.Units.Select(u => (u.Id, u.Hp)), answered.State.Units.Select(u => (u.Id, u.Hp)));
        Assert.Equal(baseline.State.FindUnit(H)!.LastUsed.ToArray(), answered.State.FindUnit(H)!.LastUsed.ToArray());
        AssertVerb(answered, H, X, VerbResult.Applied);
        Assert.Equal([typeof(VerbFired), typeof(AbilityResolved)], Types(answered)[^2..]);

        // Lead's call 8: counted once across the suspension and the resume.
        Assert.Equal(2, answered.State.FindUnit(H)!.Budget.AttacksDeclared);
        Assert.Equal(baseline.State.FindUnit(H)!.Budget, answered.State.FindUnit(H)!.Budget);
    }

    [Fact]
    public void A_warded_Cleave_keeps_the_primarys_Exploit()
    {
        var rules = ShotRules;
        GameState Make(ulong seed) => WardScene(seed, ward: true, shot: true);
        StepResult Resumed(GameState x)
        {
            var asked = Strike(rules, x);
            return AskedOnX(asked) ? AnswerWard(rules, asked.State, take: true) : asked;
        }

        ulong seed = SeedWhere(Make, Resumed, x => x.Ok && RollOn(x, X) is not null);
        var s = Make(seed);
        var plan = WeaponAttack.Plan(rules, s, H, rules.Ability(MonsterShot.Id), AttackMode.Melee, F);
        Assert.Equal((TurnKeys.Cleave, Ability.Dexterity, 1, 6), (plan.Verb?.Id, plan.Spec.Ability, plan.ExploitDice, plan.Source.Die.Sides));

        var asked = Strike(rules, s);
        Assert.True(AskedOnX(asked));
        Assert.DoesNotContain(asked.Events, e => e is ExploitApplied or VerbFired);
        Assert.Equal((X, 1), (asked.State.Resolution!.Secondary, asked.State.Resolution.PrimaryExploit));
        string json = Snapshot.Save(asked.State);
        Assert.Contains("\"primaryExploit\":1", json);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));

        var answered = AnswerWard(rules, asked.State, take: true);
        Assert.Equal(new ReactionTaken(X, AbilityFixtures.ShieldWard), Assert.Single(answered.Events.OfType<ReactionTaken>()));
        var tail = answered.Events.TakeLast(3).ToArray();
        var fired = Assert.IsType<VerbFired>(tail[0]);
        Assert.Equal((TurnKeys.Cleave, H), (fired.Verb, fired.Source));
        Assert.Equal(new[] { X }, fired.Targets.ToArray());
        Assert.Equal(new ExploitApplied(H, 1, 6, false), tail[1]);
        Assert.Equal(new AbilityResolved(H, MonsterShot.Id), tail[2]);
        Assert.Single(answered.Events.OfType<ExploitApplied>());
    }

    /// <summary>
    /// The Cleave's own step 7 keeps the primary's Exploit too (M1-20d): the attacker is a party unit with the shot's profile,
    /// holding the onHit fixture; both questions are declined, and the attack closes once, with the dice the frame carried. A save
    /// at the question holds the dice, and either answer goes on from it as without the save.
    /// </summary>
    [Fact]
    public void A_Cleaves_step_7_keeps_the_primarys_Exploit()
    {
        var hero = Hero(1, 1, 1, dex: 3, level: 4);
        GameState Make(ulong seed) => Give(
            Scene(ShotRules, seed, weapon: Handaxe, hero: Holding(Holding(hero, MonsterShot.Id), OnHitId), primary: ToughFoe(2, 2, 1)), H, KeenId);
        StepResult Declined(StepResult r) =>
            r.State.Pending is { Kind: DecisionKind.OnHit } p
                ? Engine.Apply(r.State, new AnswerDecisionCommand(p.Id, Resolution.Decline), ShotRules)
                : r;

        var s = Make(SeedWhere(Make, x => Declined(Strike(ShotRules, x)), r => r.Ok && r.State.Resolution?.Secondary == X));
        var asked = Declined(Strike(ShotRules, s));
        Assert.Equal(1, asked.State.Resolution!.PrimaryExploit);
        Assert.DoesNotContain(asked.Events, e => e is ExploitApplied or VerbFired);

        var closed = Declined(asked);
        Assert.Equal([typeof(VerbFired), typeof(ExploitApplied), typeof(AbilityResolved)], Types(closed)[^3..]);
        Assert.Equal(new ExploitApplied(H, 1, 6, false), closed.Events[^2]);

        string json = Snapshot.Save(asked.State);
        Assert.Contains("\"secondary\":3,\"primaryExploit\":1,\"taken\":null,\"payer\":null}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        foreach (int option in new[] { Resolution.Take, Resolution.Decline })
        {
            var answer = new AnswerDecisionCommand(asked.State.Pending!.Id, option);
            var (kept, again) = (Engine.Apply(asked.State, answer, ShotRules), Engine.Apply(loaded, answer, ShotRules));
            Assert.True(kept.Ok && again.Ok, $"{kept.Error} {again.Error}");
            Assert.Equal(new ExploitApplied(H, 1, 6, false), Assert.Single(again.Events.OfType<ExploitApplied>()));
            Assert.Equal(kept.Events.Select(Describe), again.Events.Select(Describe));
            Assert.Equal(Snapshot.Save(kept.State), Snapshot.Save(again.State));
        }
    }

    [Fact]
    public void A_resumed_Cleave_that_ends_the_run_raises_nothing_after()
    {
        var rules = AxeRules;
        GameState Make(ulong seed) => WardScene(seed, ward: true, xHp: 1);
        StepResult Resumed(GameState x)
        {
            var asked = Strike(rules, x);
            return AskedOnX(asked) ? AnswerWard(rules, asked.State, take: false) : asked;
        }

        ulong seed = SeedWhere(Make, Resumed, x => x.Ok && RollOn(x, X) is { Hit: true } && x.State.Ended is not null);
        var asked = Strike(rules, Make(seed));
        Assert.True(AskedOnX(asked));
        Assert.Null(asked.State.Ended);

        var answered = AnswerWard(rules, asked.State, take: false);
        Assert.NotNull(answered.State.Ended);
        Assert.Equal(0, answered.Events.OfType<DamageDealt>().Single(d => d.Target == X).HpAfter);
        Assert.Equal(typeof(RunEnded), Types(answered)[^1]);
        Assert.DoesNotContain(answered.Events, e => e is VerbFired or ExploitApplied or AbilityResolved);
    }

    [Fact]
    public void A_declined_attack_never_suspends_for_a_Cleave()
    {
        var rules = AxeRules;
        GameState Make(ulong seed) => WardScene(seed, ward: true);
        var (s, r) = Seeded(Make, x => Strike(rules, x, decline: true), x => x.Ok && RollOn(x, F) is { Hit: true });
        Assert.Equal(X, WeaponAttack.CleaveCandidate(rules, s, H, rules.Ability(MonsterStrike.Id), F, new GridPos(2, 1), null, null));
        Assert.True(WeaponAttack.Declinable(rules, s, H, rules.Ability(MonsterStrike.Id), AttackMode.Melee));

        Assert.Null(r.State.FindUnit(F));
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        AssertNoCleave(r, H);
        Assert.Equal(typeof(AbilityResolved), Types(r)[^1]);
    }

    // --- M1-16d-1 Task 4: W 21.2 test 31, the reactions half (Cleave keyed on the global turn id) ---

    [Fact]
    public void A_Cleave_on_the_own_turn_does_not_block_a_Cleave_on_an_opportunity_attack()
    {
        // The hero (greataxe, holding the OA) at (1,1); F (1 HP) at (2,1) and X at (2,0) as in Scene; Y (1 HP) at (1,2) and
        // Z (a tough foe) at (2,2), all exposed. On its turn the hero kills F and cleaves X (row-major before Y and Z). On
        // Y's turn Y steps S to (1,3), leaving the zone; the OA kills Y and cleaves Z, the one candidate beside (1,2).
        var rules = RulesWith([AbilityFixtures.Opportunity()]);
        var z = new UnitId(5);
        GameState Make(ulong seed)
        {
            var s = GameState.Create(
                Open,
                [Reacting(Hero(1, 1, 1, str: 2)), Foe(2, 2, 1) with { Hp = 1 }, ToughFoe(3, 2, 0), Foe(4, 1, 2) with { Hp = 1 }, ToughFoe(5, 2, 2)],
                seed);
            s = Arm(rules, s, H, Greataxe);
            foreach (var unit in new[] { F, X, Y, z })
            {
                s = Give(s, unit, AbilityFixtures.Exposed);
            }

            return InFight(s, H, Y, F, X, z);
        }

        StepResult Away(GameState x) => Engine.Apply(x, new MoveCommand(Y, Direction.S), rules);
        StepResult Both(GameState x)
        {
            var own = Use(rules, x, H, F);
            return PrimaryHit(own) ? Away(Ok(rules, own.State, new EndTurnCommand(H)).State) : own;
        }

        var s = Make(SeedWhere(Make, Both, r => r.Ok && RollOn(r, Y) is { Hit: true, Crit: false }));
        var own = Use(rules, s, H, F);
        Assert.True(PrimaryHit(own));
        Assert.Null(own.State.FindUnit(F));
        Assert.Equal(X, Assert.Single(own.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave).Target);
        Assert.Contains(new TurnKeyUse(TurnKeys.Cleave, s.TurnId), own.State.FindUnit(H)!.LastUsed);

        var t = Ok(rules, own.State, new EndTurnCommand(H)).State;
        Assert.Equal(Y, t.Combat!.CurrentUnit);
        Assert.True(t.TurnId > s.TurnId);
        var r = Ok(rules, t, new MoveCommand(Y, Direction.S));
        Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
        Assert.Null(r.State.FindUnit(Y));
        Assert.Equal(z, Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave).Target);
        Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == TurnKeys.Cleave);
        Assert.Contains(new TurnKeyUse(TurnKeys.Cleave, t.TurnId), r.State.FindUnit(H)!.LastUsed);
    }

    // --- M1-16d-1 Task 8: Parry in Cleave's window (lead's calls 12 and 13; owner answer 10) ---

    private const string Longsword = "item.weapon.longsword";

    // Whether the Cleave roll on `second` hits the plain target `plain` by 0 or 1 (a roll Parry's +2 would change).
    private static bool CleaveChangeable(StepResult r, UnitId second, long plain) =>
        PrimaryHit(r) && RollOn(r, second) is { Roll.Kept: > 1 and < 20 } a && a.Total - plain is 0 or 1;

    [Fact]
    public void A_Parry_on_the_Cleave_roll_turns_a_hit_into_a_miss()
    {
        // X (a tough foe at its plain armour class) holds a longsword: its Parry answers the Cleave roll.
        GameState Make(ulong seed) => Arm(R, Scene(R, seed, secondAc: null), X, Longsword);
        long plain = CleavePlan(Make(1), X).Setup.Target;
        var (_, r) = Seeded(Make, x => Use(R, x, H, F), x => CleaveChangeable(x, X, plain));

        var taken = Assert.Single(r.Events.OfType<ReactionTaken>());
        Assert.Equal(new ReactionTaken(X, VerbIds.Parry), taken);
        var declared = r.Events.OfType<AttackDeclared>().Single(d => d.Target == X);
        var rolled = r.Events.OfType<AttackRolled>().Single(a => a.Target == X);
        Assert.InRange(r.Events.IndexOf(taken), r.Events.IndexOf(declared) + 1, r.Events.IndexOf(rolled) - 1);
        Assert.False(rolled.Result.Hit);
        Assert.Equal(plain + WeaponAttack.ParryBonus, rolled.Result.Target);
        Assert.DoesNotContain(r.Events, e => e is DamageRolled d && d.Target == X);
        AssertVerb(r, H, X, VerbResult.Missed);
        Assert.True(r.State.FindUnit(X)!.Budget.ReactionUsed);
    }

    [Fact]
    public void A_minion_Cleave_follow_up_is_not_parried()
    {
        // Owner answer 10: the filter is on the attacker. A minion foe M (Strength 2, a greataxe) at (1,1) hits the exposed
        // party unit P at (2,1) and cleaves the longsword hero X at (2,0). Pin: passes at HEAD;
        // A_Parry_on_the_Cleave_roll_turns_a_hit_into_a_miss is the control.
        var m = new UnitId(1);
        var p = new UnitId(2);
        var minion = Foe(1, 1, 1) with
        {
            Rank = UnitRank.Minion,
            Stats = Fixtures.EnemyStats with { Abilities = new Abilities(2, 0, 0, 0, 0, 0) },
            Abilities = [Attack],
        };
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [minion, Hero(2, 2, 1), Hero(3, 2, 0)], seed, hero: X);
            s = Arm(R, Arm(R, s, m, Greataxe), X, Longsword);
            return InFight(Give(s, p, AbilityFixtures.Exposed), m, p, X);
        }

        StepResult Act(GameState x) => Engine.Apply(x, new UseAbilityCommand(m, Attack, new UnitsTarget([p])), R);
        long plain = WeaponAttack.Plan(R, Make(1), m, R.Ability(Attack), AttackMode.Melee, X, role: AttackRole.Cleave).Setup.Target;
        bool Wanted(StepResult r) =>
            r.Ok && RollOn(r, p) is { Hit: true, Crit: false }
            && RollOn(r, X) is { Roll.Kept: > 1 and < 20 } a && a.Total - plain is 0 or 1;
        var (_, r) = Seeded(Make, Act, Wanted);

        Assert.Equal(X, Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave).Target);
        var rolled = r.Events.OfType<AttackRolled>().Single(a => a.Target == X);
        Assert.True(rolled.Result.Hit);
        Assert.Equal(plain, rolled.Result.Target);
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
        Assert.False(r.State.FindUnit(X)!.Budget.ReactionUsed);
        AssertVerb(r, m, X, VerbResult.Applied);
    }

    // --- M1-16d-1 Task 9: ask-me Parry in Cleave's window (lead's calls 2 and 22) ---

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_ask_me_Parry_suspends_the_Cleave_and_resumes_as_an_unsuspended_one(bool take)
    {
        // WardScene's monster and F, with X (not exposed, so its plain armour class) holding a longsword, its Parry on
        // `mode`. The monster kills F and cleaves X; X is asked about "verb.parry". Seeded on the Never run with a Cleave
        // roll Parry would change.
        var rules = AxeRules;
        GameState Make(ulong seed, ReactionMode mode)
        {
            var monster = Foe(1, 1, 1) with
            {
                Stats = Fixtures.EnemyStats with { Level = 4, Abilities = new Abilities(2, 0, 0, 0, 0, 0) },
                Abilities = [MonsterStrike.Id],
            };
            var x = Hero(3, 2, 0) with { Reactions = [new ReactionSetting(VerbIds.Parry, mode)] };
            var s = GameState.Create(Open, [monster, Hero(2, 2, 1) with { Hp = 1 }, x], seed, hero: X);
            s = Arm(rules, Give(s, F, AbilityFixtures.Exposed), X, Longsword);
            return InFight(s, H, F, X);
        }

        long plain = WeaponAttack.Plan(rules, Make(1, ReactionMode.Never), H, rules.Ability(MonsterStrike.Id), AttackMode.Melee, X, role: AttackRole.Cleave)
            .Setup.Target;
        ulong seed = SeedWhere(
            x => Make(x, ReactionMode.Never), x => Strike(rules, x),
            r => r.Ok && RollOn(r, F) is { Hit: true, Crit: false } && RollOn(r, X) is { Roll.Kept: > 1 and < 20 } a && a.Total - plain is 0 or 1);

        var asked = Strike(rules, Make(seed, ReactionMode.AskMe));
        Assert.True(AskedOnX(asked));
        var frame = asked.State.Resolution!;
        Assert.Equal(VerbIds.Parry, frame.Candidate);
        Assert.Equal((X, F), (frame.Secondary, frame.Locked[frame.Index]));
        Assert.Equal(plain, frame.Setup.Target);
        Assert.Equal(typeof(DecisionRequested), Types(asked)[^1]);
        Assert.DoesNotContain(asked.Events, e => e is ReactionTaken);

        string json = Snapshot.Save(asked.State);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));

        var answered = AnswerWard(rules, asked.State, take);
        var fromLoaded = AnswerWard(rules, loaded, take);
        Assert.Equal(Snapshot.Save(answered.State), Snapshot.Save(fromLoaded.State));
        Assert.Equal(answered.Events.Select(Describe), fromLoaded.Events.Select(Describe));

        var rolled = answered.Events.OfType<AttackRolled>().Single(a => a.Target == X);
        Assert.Equal(plain + (take ? WeaponAttack.ParryBonus : 0), rolled.Result.Target);
        Assert.Equal(!take, rolled.Result.Hit);
        Assert.Equal(take, answered.State.FindUnit(X)!.Budget.ReactionUsed);
        AssertVerb(answered, H, X, take ? VerbResult.Missed : VerbResult.Applied);

        // The resume, less the decision events, is the unsuspended run: take as Always, decline as Never.
        var baseline = Strike(rules, Make(seed, take ? ReactionMode.Always : ReactionMode.Never));
        Type[] window = [typeof(DecisionRequested), typeof(DecisionResolved)];
        var resumed = asked.Events.Concat(answered.Events).Where(e => !window.Contains(e.GetType()));
        Assert.Equal(baseline.Events.Select(Describe), resumed.Select(Describe));
        Assert.Equal(
            baseline.State.Units.Select(u => (u.Id, u.Hp, u.Budget)), answered.State.Units.Select(u => (u.Id, u.Hp, u.Budget)));
        Assert.Equal(baseline.State.FindUnit(H)!.LastUsed.ToArray(), answered.State.FindUnit(H)!.LastUsed.ToArray());
    }

    // --- M1-16d-1 Task 10: a Cleave after an OA opens a Parry-only automatic window (lead's calls 16 and 17) ---

    public static TheoryData<string> OaCleaveRows => ["wards", "Parry on ifItChangesOutcome", "Parry on ask me"];

    [Theory]
    [MemberData(nameof(OaCleaveRows))]
    public void An_opportunity_attack_cleaves_with_a_Parry_only_window(string row)
    {
        // The enemy M (Strength 2, a greataxe, holding the OA) at (1,1); the party mover P at (1,2) steps S to (1,3), out of
        // M's zone; the party hero Z at (2,2) is the one candidate beside P's square. M's OA hits P and cleaves Z, on a
        // Cleave roll a +2 would change. "wards": Z holds an always ward.shield and an ask-me ward.ask, and neither is
        // walked (no ReactionTaken, no decision). The Parry rows: Z holds a longsword, and its Parry answers the Cleave
        // roll automatically, an "ask me" one as ifItChangesOutcome (owner answer 11). The Parry rows replace the window
        // check An_opportunity_attack_cleaves (OpportunityWeaponTests) cannot make.
        var rules = RulesWith(
            [
                AbilityFixtures.Opportunity(),
                AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null),
                AbilityFixtures.Reaction(AbilityFixtures.AskWard, ReactionTrigger.AttackRoll, null),
            ]);
        var m = new UnitId(1);
        var p = new UnitId(2);
        var z = new UnitId(3);
        bool wards = row == "wards";
        // `probe`: Z's Parry set to never, so the Cleave roll is against the plain target (the seed search).
        GameState Make(ulong seed, bool ownTurn, bool probe = false)
        {
            var foe = Reacting(Foe(1, 1, 1) with
            {
                Stats = Fixtures.EnemyStats with { Abilities = new Abilities(2, 0, 0, 0, 0, 0) },
                Abilities = [Attack],
            });
            var second = wards
                ? Holding(Holding(Hero(3, 2, 2), AbilityFixtures.ShieldWard), AbilityFixtures.AskWard) with
                {
                    Reactions = [new ReactionSetting(AbilityFixtures.AskWard, ReactionMode.AskMe)],
                }
                : Hero(3, 2, 2) with
                {
                    Reactions = probe ? [new ReactionSetting(VerbIds.Parry, ReactionMode.Never)]
                        : row == "Parry on ask me" ? [new ReactionSetting(VerbIds.Parry, ReactionMode.AskMe)] : [],
                };
            var s = GameState.Create(Open, [foe, Hero(2, 1, 2), second], seed, hero: z);
            s = Arm(rules, s, m, Greataxe);
            s = wards ? s : Arm(rules, s, z, Longsword);
            return ownTurn ? InFight(s, m, p, z) : InFight(s, p, m, z);
        }

        StepResult Away(GameState x) => Engine.Apply(x, new MoveCommand(p, Direction.S), rules);
        long plain = WeaponAttack.Plan(rules, Make(1, false), m, rules.Ability(Attack), AttackMode.Melee, z, role: AttackRole.Cleave)
            .Setup.Target;
        bool Wanted(StepResult r) =>
            r.Ok && RollOn(r, p) is { Hit: true, Crit: false }
            && RollOn(r, z) is { Roll.Kept: > 1 and < 20 } a && a.Total - a.Target is 0 or 1 && a.Target == plain;

        ulong seed = SeedWhere(x => Make(x, false, probe: true), Away, Wanted);
        var r = Away(Make(seed, false));

        Assert.Equal(AttackRole.Opportunity, Opportunity(r, m).Role);
        var declared = Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave);
        Assert.Equal(z, declared.Target);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        Assert.Null(r.State.Resolution);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Moving);
        var rolled = r.Events.OfType<AttackRolled>().Single(a => a.Target == z);
        if (wards)
        {
            // Pin: passes at HEAD (no window on a Cleave after an OA). The own-turn control below asks Z about ward.ask.
            Assert.Equal(new[] { new ReactionTaken(m, AbilityFixtures.OpportunityAttack) }, r.Events.OfType<ReactionTaken>());
            Assert.Equal(plain, rolled.Result.Target);
            Assert.True(rolled.Result.Hit);
            Assert.False(r.State.FindUnit(z)!.Budget.ReactionUsed);
            AssertVerb(r, m, z, VerbResult.Applied);

            var ownSeed = SeedWhere(
                x => Make(x, true), x => Use(rules, x, m, p), x => x.Ok && RollOn(x, p) is { Hit: true, Crit: false });
            var own = Use(rules, Make(ownSeed, true), m, p);
            Assert.Equal(AbilityFixtures.AskWard, own.State.Resolution!.Candidate);
            Assert.Equal(z, own.State.Resolution.Secondary);
            Assert.Equal(typeof(DecisionRequested), Types(own)[^1]);
            return;
        }

        var taken = Assert.Single(r.Events.OfType<ReactionTaken>(), t => t.Reactor == z);
        Assert.Equal(new ReactionTaken(z, VerbIds.Parry), taken);
        Assert.InRange(r.Events.IndexOf(taken), r.Events.IndexOf(declared) + 1, r.Events.IndexOf(rolled) - 1);
        Assert.Equal(plain + WeaponAttack.ParryBonus, rolled.Result.Target);
        Assert.False(rolled.Result.Hit);
        Assert.True(r.State.FindUnit(z)!.Budget.ReactionUsed);
        Assert.DoesNotContain(r.Events, e => e is DamageRolled d && d.Target == z);
        AssertVerb(r, m, z, VerbResult.Missed);
    }
}
