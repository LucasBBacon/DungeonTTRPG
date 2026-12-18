using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Damage;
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
/// M1-16c-1 Task 6 (W 7.1 Skewer, W 7.5 step 12, W 7.6 "Skewer's line"; owner answer 4): on a hit with a Skewer weapon
/// whose verb is on, the unit on the next square beyond the primary target along the attacker's line takes the weapon's
/// dice if the same roll meets its AC, once per turn (<see cref="TurnKeys.Skewer"/>, spent when the line reaches an
/// eligible unit, hit or miss). The hero (1, Strength 2, Dexterity 3) at (0,1) unless named; the primary (2) is an exposed
/// <see cref="ToughFoe"/> so the roll hits; the second unit (3) stands behind it, exposed (its AC met) unless named.
/// </summary>
public class SkewerTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId G = new(3);

    private const string Spear = "item.weapon.spear";
    private const string LightCrossbow = "item.weapon.light_crossbow";
    private const int WardAc = 15;

    private static string AcId(int delta) => $"test.skewer.ac.{delta}";

    private static readonly string[] AcEffects =
        [.. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(AcId(n), "gear", ContestKit.Add("armourClass", n)))];

    private static readonly RulesContext R = RulesWith(
        [MonsterShot, OnHitFixture, PushOne, AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null)],
        ItemFixtures.Repository([.. EffectRecords(AcEffects)]));

    // M1-16d-1 Task 4: R with the fixture opportunity attack's record (the OA test rules of the Global Constraints).
    private static readonly RulesContext OaR = RulesWith(
        [
            MonsterShot, OnHitFixture, PushOne, AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null),
            AbilityFixtures.Opportunity(),
        ],
        ItemFixtures.Repository([.. EffectRecords(AcEffects)]));

    private static readonly GridMap Open = GridMap.Parse(
        "..........",
        "..........",
        "..........");

    // The hero at `at` (default (0,1)) armed with `weapon`; the primary `primary` (default a tough foe `distance` squares
    // east of the hero) given `primaryAc`; the second `second` (default a tough foe one square east of the primary)
    // given `secondAc` and Hidden when asked, or no second at all. In a fight on the hero's turn (the second in the
    // order unless `inOrder` is false) unless calm.
    private static GameState Scene(
        RulesContext rules, ulong seed, string weapon = Spear, int distance = 1, GridMap? map = null, GridPos? at = null,
        Unit? hero = null, Unit? primary = null, Unit? second = null, bool noSecond = false,
        string primaryAc = AbilityFixtures.Exposed, string? secondAc = AbilityFixtures.Exposed, bool hidden = false,
        bool inOrder = true, bool calm = false)
    {
        var pos = at ?? new GridPos(0, 1);
        var h = hero ?? Hero(1, pos.X, pos.Y, str: 2, dex: 3);
        var f = primary ?? ToughFoe(2, h.Pos.X + distance, h.Pos.Y);
        var g = noSecond ? null : second ?? ToughFoe(3, f.Pos.X + 1, f.Pos.Y);
        var s = GameState.Create(map ?? Open, g is null ? [h, f] : [h, f, g], seed);
        s = Give(Arm(rules, s, H, weapon), F, primaryAc);
        if (g is not null && secondAc is not null)
        {
            s = Give(s, G, secondAc);
        }

        if (hidden)
        {
            s = Conditions.Insert(rules, s, Conditions.HiddenId, G, new EffectSource(G), ConditionInsert.None).Next;
        }

        return calm ? s : g is not null && inOrder ? InFight(s, H, F, G) : InFight(s, H, F);
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static AttackMode? ModeOf(string weapon, int distance) =>
        string.Equals(weapon, Spear, StringComparison.Ordinal) && distance > 1 ? AttackMode.Throw : null;

    // The first seeded Scene (through `make`) on which the hero's attack on the primary is a plain hit, and that step.
    private static (GameState State, StepResult Step) Hitting(
        RulesContext rules, Func<ulong, GameState> make, AttackMode? mode = null, Func<StepResult, bool>? wanted = null)
    {
        var s = make(SeedWhere(make, x => Use(rules, x, H, F, mode), wanted ?? PlainHit));
        var r = Use(rules, s, H, F, mode);
        Assert.True((wanted ?? PlainHit)(r));
        return (s, r);
    }

    private static AttackPlan PlanOf(RulesContext rules, GameState s, AttackMode mode = AttackMode.Melee) =>
        WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), mode, F);

    private static bool Skewered(StepResult r) => r.Events.OfType<VerbFired>().Any(v => v.Verb == TurnKeys.Skewer);

    private static bool HasKey(GameState s, UnitId unit) => s.FindUnit(unit)!.LastUsed.Any(u => u.Key == TurnKeys.Skewer);

    // The events after the AttackRolled, as types.
    private static Type[] After(StepResult r) => After(Types(r));

    private static Type[] After(Type[] types) => types[(Array.IndexOf(types, typeof(AttackRolled)) + 1)..];

    // Skewer's damage on `second`: one part, the weapon's dice with flat 0, never a crit.
    private static void AssertSkewerDamage(StepResult r, UnitId second, AttackSource source)
    {
        var rolled = Assert.Single(r.Events.OfType<DamageRolled>(), d => d.Target == second);
        Assert.False(rolled.Roll.Crit);
        var part = Assert.Single(rolled.Roll.Parts);
        Assert.Equal(new DamagePart(source.Type, source.Die.Count, source.Die.Sides, 0), part.Part);
        Assert.Equal(source.Die.Count, part.Faces.Length);
        Assert.Equal(part.Faces.Sum(), part.Raw);
    }

    private static void AssertVerb(StepResult r, UnitId source, UnitId second, VerbResult result)
    {
        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((TurnKeys.Skewer, source, result), (v.Verb, v.Source, v.Result));
        Assert.Equal(new[] { second }, v.Targets.ToArray());
    }

    private static void AssertNoSkewer(StepResult r, UnitId user, UnitId second)
    {
        Assert.DoesNotContain(r.Events, e => e is DamageRolled d && d.Target == second);
        Assert.DoesNotContain(r.Events, e => e is DamageDealt d && d.Target == second);
        Assert.False(Skewered(r));
        Assert.False(HasKey(r.State, user));
    }

    // --- The second unit ---

    [Theory]
    [InlineData(Spear, 1)]
    [InlineData(Spear, 3)]
    [InlineData(LightCrossbow, 4)]
    public void A_foe_behind_the_target_whose_AC_the_roll_meets_is_skewered(string weapon, int distance)
    {
        var mode = ModeOf(weapon, distance);
        GameState Make(ulong seed) => Scene(R, seed, weapon, distance);
        var (s, r) = Hitting(R, Make, mode);
        var plan = PlanOf(R, s, mode ?? AttackMode.Melee);
        Assert.Equal(TurnKeys.Skewer, plan.Verb?.Id);

        Assert.Equal(
            [typeof(DamageRolled), typeof(DamageDealt), typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(AbilityResolved)],
            After(r));
        var rolled = r.Events.OfType<DamageRolled>().ToArray();
        Assert.Equal(new[] { F, G }, rolled.Select(d => d.Target).ToArray());
        Assert.Equal(new[] { F, G }, r.Events.OfType<DamageDealt>().Select(d => d.Target).ToArray());
        AssertSkewerDamage(r, G, plan.Source);
        AssertVerb(r, H, G, VerbResult.Applied);
        var dealt = r.Events.OfType<DamageDealt>().Single(d => d.Target == G);
        Assert.True(dealt.Total > 0);
        Assert.Equal((int)(60 - dealt.Total), dealt.HpAfter);
        Assert.Equal(dealt.HpAfter, r.State.FindUnit(G)!.Hp);
        Assert.Contains(new TurnKeyUse(TurnKeys.Skewer, s.TurnId), r.State.FindUnit(H)!.LastUsed);
    }

    [Theory]
    [InlineData(Spear, 1)]
    [InlineData(Spear, 3)]
    [InlineData(LightCrossbow, 4)]
    public void A_foe_behind_whose_AC_the_roll_does_not_meet_is_missed_and_the_key_is_spent(string weapon, int distance)
    {
        var mode = ModeOf(weapon, distance);
        GameState Make(ulong seed) => Scene(R, seed, weapon, distance, secondAc: AbilityFixtures.Guarded);
        var (s, r) = Hitting(R, Make, mode);

        Assert.Equal([typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(AbilityResolved)], After(r));
        Assert.DoesNotContain(r.Events, e => e is DamageRolled d && d.Target == G);
        AssertVerb(r, H, G, VerbResult.Missed);
        Assert.Equal(60, r.State.FindUnit(G)!.Hp);
        Assert.Contains(new TurnKeyUse(TurnKeys.Skewer, s.TurnId), r.State.FindUnit(H)!.LastUsed);
    }

    [Fact]
    public void A_natural_20_hits_the_second_beyond_its_AC_without_a_crit()
    {
        GameState Make(ulong seed) => Scene(R, seed, secondAc: AbilityFixtures.Guarded);
        var (s, r) = Hitting(R, Make, wanted: x => x.Ok && Rolled(x).Roll.Kept == 20);
        var plan = PlanOf(R, s);
        Assert.True(Rolled(r).Crit);
        Assert.True(Rolled(r).Total < Effects.Number(R, s, G, "armourClass"));

        AssertSkewerDamage(r, G, plan.Source);
        AssertVerb(r, H, G, VerbResult.Applied);
        Assert.True(r.Events.OfType<DamageRolled>().Single(d => d.Target == F).Roll.Crit);
    }

    // --- Where the line stops (W 7.6): no second events, no VerbFired, no key ---

    private static readonly GridMap Walled = GridMap.Parse(
        "..........",
        "..#.......",
        "..........");

    public static TheoryData<string> Stops => ["empty", "wall", "edge", "ally", "hidden", "non-participant"];

    [Theory]
    [MemberData(nameof(Stops))]
    public void The_line_stops_without_a_key(string stop)
    {
        GameState Make(ulong seed) => stop switch
        {
            "empty" => Scene(R, seed, second: ToughFoe(3, 3, 1)),
            "wall" => Scene(R, seed, map: Walled, second: ToughFoe(3, 3, 1)),
            "edge" => Scene(R, seed, at: new GridPos(8, 1), noSecond: true),
            "ally" => Scene(R, seed, second: Hero(3, 2, 1)),
            "hidden" => Scene(R, seed, hidden: true),
            _ => Scene(R, seed, inOrder: false),
        };

        var (s, r) = Hitting(R, Make);
        switch (stop)
        {
            case "empty":
                Assert.Null(s.UnitAt(new GridPos(2, 1)));
                break;
            case "wall":
                Assert.False(s.Map.IsWalkable(new GridPos(2, 1)));
                break;
            case "edge":
                Assert.False(s.Map.InBounds(Skewer.NextSquare(new GridPos(8, 1), new GridPos(9, 1))));
                break;
            case "hidden":
                Assert.True(Conditions.HoldsHidden(s, G));
                break;
            case "non-participant":
                Assert.DoesNotContain(G, s.Combat!.Order);
                break;
        }

        Assert.Equal(TurnKeys.Skewer, PlanOf(R, s).Verb?.Id);
        Assert.Equal([typeof(DamageRolled), typeof(DamageDealt), typeof(AbilityResolved)], After(r));
        AssertNoSkewer(r, H, G);
    }

    [Fact]
    public void A_knights_offset_past_a_wall_corner_stops_the_line()
    {
        var map = GridMap.Parse(
            ".#........",
            "..........",
            "..........");
        var hero = new GridPos(0, 0);
        var target = new GridPos(2, 1);
        var next = Skewer.NextSquare(hero, target);
        Assert.Equal(new GridPos(3, 1), next);
        Assert.True(Sight.CanSee(map, hero, target));
        Assert.False(Sight.CanSee(map, hero, next));

        GameState Make(ulong seed) => Scene(
            R, seed, LightCrossbow, map: map, at: hero, primary: ToughFoe(2, 2, 1), second: ToughFoe(3, 3, 1));
        var (_, r) = Hitting(R, Make);
        AssertNoSkewer(r, H, G);
    }

    // --- Once per turn (W 7.2 rule 10; W 20.3) ---

    [Fact]
    public void A_second_Skewer_in_the_same_turn_does_nothing()
    {
        var rules = R.WithAttacksPerAction(2);
        GameState Make(ulong seed) => Scene(rules, seed);
        StepResult Both(GameState x)
        {
            var first = Use(rules, x, H, F);
            return PlainHit(first) ? Use(rules, first.State, H, F) : first;
        }

        var s = Make(SeedWhere(Make, Both, PlainHit));
        var first = Use(rules, s, H, F);
        Assert.True(PlainHit(first));
        AssertVerb(first, H, G, VerbResult.Applied);
        int hp = first.State.FindUnit(G)!.Hp;

        var second = Use(rules, first.State, H, F);
        Assert.True(PlainHit(second));
        Assert.DoesNotContain(second.Events, e => e is DamageRolled d && d.Target == G);
        Assert.False(Skewered(second));
        Assert.Equal(hp, second.State.FindUnit(G)!.Hp);
    }

    [Fact]
    public void The_next_own_turn_skewers_again()
    {
        GameState Make(ulong seed) => Scene(R, seed);
        GameState EndRound(GameState t)
        {
            foreach (var who in new[] { H, F, G })
            {
                t = Ok(R, t, new EndTurnCommand(who)).State;
            }

            return t;
        }

        StepResult Next(GameState x)
        {
            var first = Use(R, x, H, F);
            return PlainHit(first) ? Use(R, EndRound(first.State), H, F) : first;
        }

        var s = Make(SeedWhere(Make, Next, PlainHit));
        var r1 = Use(R, s, H, F);
        Assert.True(PlainHit(r1));
        Assert.True(Skewered(r1));

        var t = EndRound(r1.State);
        Assert.Equal(H, t.Combat!.CurrentUnit);
        Assert.True(t.TurnId > s.TurnId);
        var r2 = Use(R, t, H, F);
        Assert.True(PlainHit(r2));
        AssertVerb(r2, H, G, VerbResult.Applied);
        Assert.Contains(new TurnKeyUse(TurnKeys.Skewer, t.TurnId), r2.State.FindUnit(H)!.LastUsed);
    }

    [Fact]
    public void An_opener_Skewer_does_not_block_the_first_turn_Skewer()
    {
        // The opener is charged to the striker's round-1 turn (its one action), so a second action is the seam's.
        var rules = R.WithActionsPerTurn(2);
        GameState Make(ulong seed) => Scene(rules, seed, calm: true);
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
            return PlainHit(opener) ? Use(rules, ToHero(opener.State), H, F) : opener;
        }

        var s = Make(SeedWhere(Make, Then, PlainHit));
        long declaration = Turns.CombatStartView(rules, s).TurnId;

        var opener = Use(rules, s, H, F);
        Assert.True(PlainHit(opener));
        AssertVerb(opener, H, G, VerbResult.Applied);
        Assert.Contains(new TurnKeyUse(TurnKeys.Skewer, declaration), opener.State.FindUnit(H)!.LastUsed);

        var t = ToHero(opener.State);
        Assert.True(t.TurnId > declaration);
        var first = Use(rules, t, H, F);
        Assert.True(PlainHit(first));
        AssertVerb(first, H, G, VerbResult.Applied);
    }

    // --- The anchor and the run (owner answer 4; Global Constraints "Run end") ---

    [Fact]
    public void A_killing_hit_skewers_from_the_square_the_primary_died_on()
    {
        GameState Make(ulong seed) => Scene(R, seed, primary: Foe(2, 1, 1) with { Hp = 1 });
        var (s, r) = Hitting(R, Make);

        Assert.Equal(
            [typeof(DamageRolled), typeof(DamageDealt), typeof(UnitDied), typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(AbilityResolved)],
            After(r)[..7]);
        Assert.Equal(new GridPos(1, 1), r.Events.OfType<UnitDied>().Single().At);
        Assert.Null(r.State.FindUnit(F));
        AssertSkewerDamage(r, G, PlanOf(R, s).Source);
        AssertVerb(r, H, G, VerbResult.Applied);
    }

    // M1-16c-2 Task 7 (test 18; RM's M1-16c-2 carry; owner answer 4): the record's push moves the primary at step 10, so
    // step 12's line runs from its new square. A regression pin: Land already resolved a record's forced movement before
    // Skewered.
    [Fact]
    public void A_pushed_primary_is_skewered_from_its_new_square()
    {
        var map = GridMap.Parse(
            "......",
            "......",
            "......");
        var plain = Hero(1, 0, 1, str: 2, dex: 3);
        var hero = plain with { Abilities = [.. plain.Abilities.Append(PushOneId).Order(StringComparer.Ordinal)] };
        StepResult Pushed(GameState x) => Engine.Apply(x, new UseAbilityCommand(H, PushOneId, new UnitsTarget([F])), R);
        GameState Make(ulong seed, Unit? primary = null) =>
            Scene(R, seed, map: map, hero: hero, primary: primary, second: ToughFoe(3, 3, 1));

        var s = Make(SeedWhere(x => Make(x), Pushed, PlainHit));
        Assert.Equal(TurnKeys.Skewer, WeaponAttack.Plan(R, s, H, R.Ability(PushOneId), AttackMode.Melee, F).Verb?.Id);
        Assert.Null(Skewer.SecondOf(R, s, H, new GridPos(1, 1), 0));

        var r = Pushed(s);
        Assert.True(PlainHit(r));
        var moved = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Push, new GridPos(1, 1), new GridPos(2, 1), 1, ForcedStop.Full, null), moved);
        Assert.Equal(new GridPos(2, 1), r.State.FindUnit(F)!.Pos);
        AssertVerb(r, H, G, VerbResult.Applied);
        Assert.True(r.Events.IndexOf(moved) < r.Events.IndexOf(r.Events.OfType<VerbFired>().Single()));
        AssertSkewerDamage(r, G, WeaponAttack.Plan(R, s, H, R.Ability(PushOneId), AttackMode.Melee, F).Source);

        // act.attack on the same seed: F stays at (1,1), the square beyond it is empty, so no Skewer.
        var plainAttack = Use(R, s, H, F);
        Assert.True(PlainHit(plainAttack));
        Assert.DoesNotContain(plainAttack.Events, e => e is ForcedMoved);
        AssertNoSkewer(plainAttack, H, G);

        // A killing push hit: F falls on (1,1), the anchor, so the line stops on the empty (2,1).
        GameState Killing(ulong seed) => Make(seed, Foe(2, 1, 1) with { Hp = 1 });
        var k = Killing(SeedWhere(Killing, Pushed, PlainHit));
        var killed = Pushed(k);
        Assert.True(PlainHit(killed));
        Assert.Equal(new GridPos(1, 1), killed.Events.OfType<UnitDied>().Single(d => d.Unit == F).At);
        Assert.DoesNotContain(killed.Events, e => e is ForcedMoved);
        AssertNoSkewer(killed, H, G);
    }

    [Fact]
    public void A_monster_Skewer_hit_that_kills_the_hero_ends_the_run_before_step_12()
    {
        // The monster (1, Dexterity 3) at (0,1) with a light crossbow profile; the run's hero (2) at (4,1) on 1 HP, and a
        // party unit (3) behind it, both exposed.
        var m = new UnitId(1);
        var t = new UnitId(2);
        var p = new UnitId(3);
        var rules = R.WithMonsterProfiles([new MonsterAttackProfile(m, MonsterShot.Id, 0, R.FindItem(LightCrossbow), false, null)]);
        var monster = Foe(1, 0, 1) with
        {
            Stats = Fixtures.EnemyStats with { Level = 4, Abilities = new Abilities(0, 3, 0, 0, 0, 0) },
            Abilities = [MonsterShot.Id],
        };
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [monster, Hero(2, 4, 1) with { Hp = 1 }, Hero(3, 5, 1)], seed, hero: t);
            return InFight(Give(Give(s, t, AbilityFixtures.Exposed), p, AbilityFixtures.Exposed), m, t, p);
        }

        StepResult Shoot(GameState s) => Engine.Apply(s, new UseAbilityCommand(m, MonsterShot.Id, new UnitsTarget([t]), null), rules);
        var s = Make(SeedWhere(Make, Shoot, PlainHit));
        Assert.Equal(TurnKeys.Skewer, WeaponAttack.Plan(rules, s, m, rules.Ability(MonsterShot.Id), AttackMode.Melee, t).Verb?.Id);
        Assert.Equal(p, Skewer.SecondOf(rules, s, m, new GridPos(4, 1), 0));

        var r = Shoot(s);
        Assert.True(PlainHit(r));
        Assert.NotNull(r.State.Ended);
        Assert.Equal(typeof(RunEnded), Types(r)[^1]);
        Assert.DoesNotContain(r.Events, e => e is VerbFired or AbilityResolved);
        Assert.DoesNotContain(r.Events, e => e is DamageRolled d && d.Target == p);
        Assert.False(HasKey(r.State, m));
    }

    [Fact]
    public void A_miss_does_not_skewer()
    {
        GameState Make(ulong seed) => Scene(R, seed, primaryAc: AbilityFixtures.Guarded);
        var (_, r) = Hitting(R, Make, wanted: Missed);
        Assert.Equal([typeof(AbilityResolved)], After(r));
        AssertNoSkewer(r, H, G);
    }

    // --- Step 15 (W 7.5; W 20.3) ---

    [Fact]
    public void Skewers_VerbFired_comes_before_ExploitApplied()
    {
        GameState Make(ulong seed) => Give(Scene(R, seed, LightCrossbow, distance: 4), H, KeenId);
        var (s, r) = Hitting(R, Make);
        var plan = PlanOf(R, s);
        Assert.True(plan.ExploitDice > 0);

        Assert.Equal(
            [typeof(DamageRolled), typeof(DamageDealt), typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(ExploitApplied), typeof(AbilityResolved)],
            After(r));
        Assert.Equal(new[] { F, G }, r.Events.OfType<DamageRolled>().Select(d => d.Target).ToArray());
        AssertSkewerDamage(r, G, plan.Source);
        AssertVerb(r, H, G, VerbResult.Applied);
    }

    // --- A verb that is off ---

    [Fact]
    public void An_untrained_wielder_does_not_skewer()
    {
        var rules = R.WithUntrainedUnits([H]);
        GameState Make(ulong seed) => Scene(rules, seed);
        var (s, r) = Hitting(rules, Make);
        Assert.Null(PlanOf(rules, s).Verb);
        AssertNoSkewer(r, H, G);
    }

    // --- Suspensions ---

    private static readonly UnitId A = new(2);

    // The hero at (0,0) with a spear, the ally A at (1,0) at AC WardAc holding the shield ward on "ask me" when `ward`,
    // and the exposed tough foe G at (2,0) behind it; in a fight, the hero's turn.
    private static GameState WardScene(ulong seed, bool ward)
    {
        var plain = Hero(2, 1, 0);
        var ally = ward
            ? plain with
            {
                Abilities = [.. plain.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
                Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
            }
            : plain;
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 2), ally, ToughFoe(3, 2, 0)], seed);
        s = Give(Arm(R, s, H, Spear), G, AbilityFixtures.Exposed);
        long delta = WardAc - Effects.Number(R, s, A, "armourClass");
        s = delta == 0 ? s : Give(s, A, AcId((int)delta));
        return InFight(s, H, A, G);
    }

    private static StepResult Asked(GameState s, UnitId target)
    {
        var r = Ok(R, s, Command(H, target));
        Assert.NotNull(r.State.Pending);
        return r;
    }

    private static StepResult Answer(StepResult asked, bool take) =>
        Ok(R, asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, take ? Resolution.Take : Resolution.Decline));

    [Fact]
    public void A_suspended_and_resumed_hit_skewers_as_an_unsuspended_one()
    {
        GameState Make(ulong seed) => WardScene(seed, ward: true);
        ulong seed = SeedWhere(Make, x => Answer(Asked(x, A), take: false), PlainHit);

        var asked = Asked(Make(seed), A);
        var answered = Answer(asked, take: false);
        var baseline = Use(R, WardScene(seed, ward: false), H, A);
        Assert.True(PlainHit(baseline));
        AssertVerb(baseline, H, G, VerbResult.Applied);

        Type[] window = [typeof(DecisionRequested), typeof(DecisionResolved), typeof(ReactionTaken)];
        var resumed = asked.Events.Concat(answered.Events).Where(e => !window.Contains(e.GetType()));
        Assert.Equal(baseline.Events.Select(Describe), resumed.Select(Describe));
        Assert.Equal(baseline.State.Units.Select(u => (u.Id, u.Hp)), answered.State.Units.Select(u => (u.Id, u.Hp)));
        Assert.Equal(baseline.State.FindUnit(H)!.LastUsed.ToArray(), answered.State.FindUnit(H)!.LastUsed.ToArray());
    }

    // The keen hero with a light crossbow (holding the onHit fixture when `onHit`), the primary at (4,1), the second at (5,1).
    private static GameState OnHitScene(ulong seed, bool onHit)
    {
        var plain = Hero(1, 0, 1, str: 2, dex: 3);
        var hero = onHit ? plain with { Abilities = [.. plain.Abilities.Append(OnHitId).Order(StringComparer.Ordinal)] } : plain;
        return Give(Scene(R, seed, LightCrossbow, distance: 4, hero: hero), H, KeenId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_hit_suspended_at_step_7_skewers_with_the_frames_roll(bool take)
    {
        GameState Make(ulong seed) => OnHitScene(seed, onHit: true);
        ulong seed = SeedWhere(Make, x => Use(R, x, H, F), x => PlainHit(x) && x.State.Pending is { Kind: DecisionKind.OnHit });

        var asked = Asked(Make(seed), F);
        var answered = Answer(asked, take);
        var baseline = Use(R, OnHitScene(seed, onHit: false), H, F);
        Assert.True(PlainHit(baseline));
        AssertVerb(baseline, H, G, VerbResult.Applied);
        AssertVerb(answered, H, G, VerbResult.Applied);

        Type[] decision = [typeof(DecisionRequested), typeof(DecisionResolved)];
        var resumed = asked.Events.Concat(answered.Events).Where(e => !decision.Contains(e.GetType())).ToArray();
        if (!take)
        {
            Assert.Equal(baseline.Events.Select(Describe), resumed.Select(Describe));
            Assert.Equal(baseline.State.Units.Select(u => (u.Id, u.Hp)), answered.State.Units.Select(u => (u.Id, u.Hp)));
            return;
        }

        // Taken: the onHit effects land on the primary (step 11) before Skewer (step 12), then ExploitApplied.
        var after = After(resumed.Select(e => e.GetType()).ToArray());
        int verb = Array.IndexOf(after, typeof(VerbFired));
        Assert.Equal([typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(ExploitApplied), typeof(AbilityResolved)], after[(verb - 2)..]);
        int applied = Array.FindIndex(resumed, e => e is EffectApplied a && a.EffectId == AbilityFixtures.Clumsy);
        int secondRolled = Array.FindIndex(resumed, e => e is DamageRolled d && d.Target == G);
        Assert.InRange(applied, 0, secondRolled - 1);
        Assert.Equal(
            baseline.Events.OfType<DamageRolled>().Select(Describe),
            resumed.OfType<DamageRolled>().Select(Describe));
    }

    // --- M1-16d-1 Task 4: W 21.2 test 31, the reactions half (Skewer keyed on the global turn id) ---

    [Fact]
    public void A_Skewer_on_the_own_turn_does_not_block_a_Skewer_on_an_opportunity_attack()
    {
        // The hero skewers G through F on its turn; on F's turn F steps NE from (1,1) to (2,0), leaving the spear's zone,
        // and the OA (on F's old square, G still behind it) skewers G again.
        GameState Make(ulong seed) => Reacting(Scene(OaR, seed), H);
        StepResult Away(GameState x) => Step(OaR, x, F, Direction.NE);
        StepResult Both(GameState x)
        {
            var own = Use(OaR, x, H, F);
            return PlainHit(own) ? Away(Ok(OaR, own.State, new EndTurnCommand(H)).State) : own;
        }

        var s = Make(SeedWhere(Make, Both, PlainHit));
        var own = Use(OaR, s, H, F);
        Assert.True(PlainHit(own));
        AssertVerb(own, H, G, VerbResult.Applied);
        Assert.Contains(new TurnKeyUse(TurnKeys.Skewer, s.TurnId), own.State.FindUnit(H)!.LastUsed);

        var t = Ok(OaR, own.State, new EndTurnCommand(H)).State;
        Assert.Equal(F, t.Combat!.CurrentUnit);
        Assert.True(t.TurnId > s.TurnId);
        var r = Away(t);
        Assert.True(PlainHit(r));
        Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
        AssertVerb(r, H, G, VerbResult.Applied);
        Assert.Contains(new TurnKeyUse(TurnKeys.Skewer, t.TurnId), r.State.FindUnit(H)!.LastUsed);
    }

    // --- M1-16e-2 Task 5: Long Skewer b1 (W 18.4; lead's call 12) ---

    private const string CorridorCrossbow = "item.weapon.corridor_crossbow";
    private static readonly UnitId Ally = new(4);
    private static readonly UnitId Ally2 = new(5);

    // The hero (1, Strength 2, Dexterity 3) at `at` (default (0,1)) with `weapon` (default Corridor Crossbow); the primary
    // F (default an exposed tough foe at `primaryAt`, default (2,1)); `others` beside them, every foe exposed. In a fight on
    // the hero's turn, every unit in the order but `outOfOrder`; `hidden` holds cond.hidden.
    private static GameState LongScene(
        RulesContext rules, ulong seed, Unit[] others, string weapon = CorridorCrossbow, GridPos? at = null, Unit? primary = null,
        GridMap? map = null, UnitId? outOfOrder = null, UnitId? hidden = null)
    {
        var pos = at ?? new GridPos(0, 1);
        Unit[] units = [Hero(1, pos.X, pos.Y, str: 2, dex: 3), primary ?? ToughFoe(2, 2, pos.Y), .. others];
        var s = GameState.Create(map ?? Open, units, seed);
        s = Arm(rules, s, H, weapon);
        foreach (var unit in units.Where(u => u.Faction == Faction.Enemy))
        {
            s = Give(s, unit.Id, AbilityFixtures.Exposed);
        }

        if (hidden is { } h)
        {
            s = Conditions.Insert(rules, s, Conditions.HiddenId, h, new EffectSource(h), ConditionInsert.None).Next;
        }

        return InFight(s, [.. units.Select(u => u.Id).Where(id => id != outOfOrder)]);
    }

    // The first seeded LongScene (through `make`) whose attack on F is a plain hit, and that step; the hero is not
    // Strained with `weapon`.
    private static (GameState State, StepResult Step) LongHitting(
        RulesContext rules, Func<ulong, GameState> make, string weapon = CorridorCrossbow)
    {
        var (s, r) = Hitting(rules, make);
        Assert.False(Weapons.IsStrained(rules, s, H, rules.FindItem(weapon)!));
        return (s, r);
    }

    // No event of `r` names `unit`: the skipped ally takes nothing and is named nowhere.
    private static void AssertUnnamed(StepResult r, UnitId unit)
    {
        Assert.DoesNotContain(r.Events, e => e.ToString()!.Contains($"UnitId {{ Value = {unit.Value} }}", StringComparison.Ordinal));
        Assert.DoesNotContain(r.Events, e => e is VerbFired v && v.Targets.Contains(unit));
    }

    [Fact]
    public void A_Corridor_Crossbow_skewers_past_one_ally()
    {
        GameState Make(ulong seed) => LongScene(R, seed, [Hero(4, 3, 1), ToughFoe(3, 4, 1)]);
        var (s, r) = LongHitting(R, Make);
        var plan = PlanOf(R, s);
        Assert.Equal(TurnKeys.Skewer, plan.Verb?.Id);
        Assert.Equal(1, WeaponAttack.SkewerAllySkipsFor(R, plan.Source.Item, plan.Verb));
        Assert.Equal(Faction.Party, s.FindUnit(Ally)!.Faction);

        AssertVerb(r, H, G, VerbResult.Applied);
        AssertSkewerDamage(r, G, plan.Source);
        AssertUnnamed(r, Ally);
        Assert.Equal(s.FindUnit(Ally)!.Hp, r.State.FindUnit(Ally)!.Hp);
        Assert.Contains(new TurnKeyUse(TurnKeys.Skewer, s.TurnId), r.State.FindUnit(H)!.LastUsed);

        // The skip is read on the plan's item and verb: zero skips stop on the ally, as before.
        Assert.Null(Skewer.SecondOf(R, s, H, new GridPos(2, 1), 0));
        Assert.Equal(G, Skewer.SecondOf(R, s, H, new GridPos(2, 1), 1));
    }

    [Theory]
    [InlineData(3, 2, true)]
    [InlineData(4, 1, false)]
    public void Off_axis_skip_hits_the_true_line_square(int foeX, int foeY, bool skewered)
    {
        GameState Make(ulong seed) => LongScene(
            R, seed, [Hero(4, 3, 1), ToughFoe(3, foeX, foeY)], at: new GridPos(0, 0), primary: ToughFoe(2, 2, 1));
        var (_, r) = LongHitting(R, Make);
        if (skewered)
        {
            AssertVerb(r, H, G, VerbResult.Applied);
            AssertUnnamed(r, Ally);
        }
        else
        {
            AssertNoSkewer(r, H, G);
        }
    }

    [Fact]
    public void A_kill_skewers_past_an_ally()
    {
        GameState Make(ulong seed) => LongScene(R, seed, [Hero(4, 3, 1), ToughFoe(3, 4, 1)], primary: Foe(2, 2, 1) with { Hp = 1 });
        var (_, r) = LongHitting(R, Make);
        Assert.Equal(new GridPos(2, 1), r.Events.OfType<UnitDied>().Single().At);
        Assert.Null(r.State.FindUnit(F));
        AssertVerb(r, H, G, VerbResult.Applied);
        AssertUnnamed(r, Ally);
    }

    // pin: passes at HEAD; the positive control is A_Corridor_Crossbow_skewers_past_one_ally.
    [Fact]
    public void Two_allies_stop_the_line()
    {
        GameState Make(ulong seed) => LongScene(R, seed, [Hero(4, 3, 1), Hero(5, 4, 1), ToughFoe(3, 5, 1)]);
        var (_, r) = LongHitting(R, Make);
        AssertNoSkewer(r, H, G);
        AssertUnnamed(r, Ally);
        AssertUnnamed(r, Ally2);
    }

    public static TheoryData<string> AllyStops => ["empty", "wall", "unseen", "hidden", "nonParticipant"];

    // pin: passes at HEAD; the positive control is A_Corridor_Crossbow_skewers_past_one_ally.
    [Theory]
    [MemberData(nameof(AllyStops))]
    public void Ally_then_a_stop_square_stops(string stop)
    {
        var walled = GridMap.Parse(
            "..........",
            "....#.....",
            "..........");

        // Hero (0,0), F (2,1): the line enters (3,1), then (3,2). One wall at (1,1) hides (3,2) but not (3,1).
        var shadowed = GridMap.Parse(
            "..........",
            ".#........",
            "..........");
        GameState Make(ulong seed) => stop switch
        {
            "empty" => LongScene(R, seed, [Hero(4, 3, 1), ToughFoe(3, 5, 1)]),
            "wall" => LongScene(R, seed, [Hero(4, 3, 1), ToughFoe(3, 5, 1)], map: walled),
            "unseen" => LongScene(
                R, seed, [Hero(4, 3, 1), ToughFoe(3, 3, 2)], at: new GridPos(0, 0), primary: ToughFoe(2, 2, 1), map: shadowed),
            "hidden" => LongScene(R, seed, [Hero(4, 3, 1), ToughFoe(3, 4, 1)], hidden: G),
            _ => LongScene(R, seed, [Hero(4, 3, 1), ToughFoe(3, 4, 1)], outOfOrder: G),
        };

        var (s, r) = LongHitting(R, Make);
        switch (stop)
        {
            case "empty":
                Assert.Null(s.UnitAt(new GridPos(4, 1)));
                break;
            case "wall":
                Assert.False(s.Map.IsWalkable(new GridPos(4, 1)));
                break;
            case "unseen":
                Assert.Equal(
                    new[] { new GridPos(3, 1), new GridPos(3, 2) }, Skewer.Line(new GridPos(0, 0), new GridPos(2, 1)).Take(2).ToArray());
                Assert.True(Sight.CanSee(s.Map, new GridPos(0, 0), new GridPos(2, 1)));
                Assert.True(Sight.CanSee(s.Map, new GridPos(0, 0), new GridPos(3, 1)));
                Assert.False(Sight.CanSee(s.Map, new GridPos(0, 0), new GridPos(3, 2)));
                break;
            case "hidden":
                Assert.True(Conditions.HoldsHidden(s, G));
                break;
            default:
                Assert.DoesNotContain(G, s.Combat!.Order);
                break;
        }

        Assert.Equal(TurnKeys.Skewer, PlanOf(R, s).Verb?.Id);
        AssertNoSkewer(r, H, G);
        AssertUnnamed(r, Ally);
    }

    // pin: passes at HEAD (the :495 pattern): untrained, the verb is off, so Long Skewer is too.
    [Fact]
    public void An_untrained_Corridor_Crossbow_does_not_skip()
    {
        var rules = R.WithUntrainedUnits([H]);
        GameState Make(ulong seed) => LongScene(rules, seed, [Hero(4, 3, 1), ToughFoe(3, 4, 1)]);
        var (s, r) = LongHitting(rules, Make);
        var plan = PlanOf(rules, s);
        Assert.Null(plan.Verb);
        Assert.Equal(0, WeaponAttack.SkewerAllySkipsFor(rules, plan.Source.Item, plan.Verb));
        AssertNoSkewer(r, H, G);
    }

    // pin: passes at HEAD (the "ally" row of The_line_stops_without_a_key): a plain light crossbow skips no ally.
    [Fact]
    public void A_plain_light_crossbow_still_stops_at_an_ally()
    {
        GameState Make(ulong seed) => LongScene(R, seed, [Hero(4, 3, 1), ToughFoe(3, 4, 1)], weapon: LightCrossbow);
        var (s, r) = LongHitting(R, Make, LightCrossbow);
        var plan = PlanOf(R, s);
        Assert.Equal(TurnKeys.Skewer, plan.Verb?.Id);
        Assert.Equal(0, WeaponAttack.SkewerAllySkipsFor(R, plan.Source.Item, plan.Verb));
        AssertNoSkewer(r, H, G);
    }

    // M1-17b Task 6 (lead's call 14): Skewer's second unit meets WeaponAttack.SecondAc, Armour.AC of the plan's Ac, so
    // Pry drops the second unit's shield part as it drops the primary's. Unreachable in M1: a weapon has one verb, and
    // the flail (Pry) has no Skewer (lead's call 14). G holds a trained shield in set A's off hand.
    [Fact]
    public void SecondAc_drops_the_second_units_shield_part_under_Pry()
    {
        var s = Scene(R, seed: 1);
        s = ItemFixtures.Seed(R, s, [(ItemFixtures.Shield, new WeaponSetSlot(G, WeaponSetId.A, Hand.Off), 1)]).State;
        var visible = Armour.VisibleAC(R, s, G);
        Assert.Equal(2, Armour.ShieldPart(R, s, G));
        var plan = PlanOf(R, s);
        Assert.Equal(visible - 2, WeaponAttack.SecondAc(R, s, G, plan with { Ac = new AcAttack(true) }));
        Assert.Equal(visible, WeaponAttack.SecondAc(R, s, G, plan with { Ac = AcAttack.Plain }));
    }

    // M1-17f-1 Task 3 (critic S9; lead's call 10): Raise is part of the shield part, so a raised second unit meets its +2
    // on a plain attack and loses it with the shield part under Pry. G holds a trained shield in set A's off hand and has
    // Raised set by hand after the fight helper (which writes fresh budgets).
    [Fact]
    public void SecondAc_gives_a_raised_second_unit_its_Raise()
    {
        var s = Scene(R, seed: 1);
        s = ItemFixtures.Seed(R, s, [(ItemFixtures.Shield, new WeaponSetSlot(G, WeaponSetId.A, Hand.Off), 1)]).State;
        long unraised = Armour.VisibleAC(R, s, G);
        s = s with { Units = [.. s.Units.Select(u => u.Id == G ? u with { Budget = u.Budget with { Raised = true } } : u)] };
        var visible = Armour.VisibleAC(R, s, G);
        Assert.Equal(unraised + Armour.RaiseBonus, visible);
        Assert.Equal(4, Armour.ShieldPart(R, s, G));
        var plan = PlanOf(R, s);
        Assert.Equal(visible, WeaponAttack.SecondAc(R, s, G, plan with { Ac = AcAttack.Plain }));
        Assert.Equal(visible - 4, WeaponAttack.SecondAc(R, s, G, plan with { Ac = new AcAttack(true) }));
    }

    // MonsterAttackTests' Describe, with VerbFired's targets written out.
    private static string Describe(GameEvent e) => e switch
    {
        DamageRolled d => $"DamageRolled {d.Target} {d.Roll.Crit} "
            + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}")),
        VerbFired v => $"VerbFired {v.Verb} {v.Source} [{string.Join(",", v.Targets)}] {v.Result}",
        _ => e.ToString(),
    };
}
