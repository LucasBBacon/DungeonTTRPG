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

/// <summary>
/// M1-16d-1 Task 8 (W 7.1 :669, W 7.5 step 5, W 11.2, W 21.1 rule 7; AR 10.4; lead's calls 9, 11 to 14; owner answers 10
/// and 14): automatic Parry on own-turn attacks. A unit holding a trained, unstrained Parry weapon in its active set
/// (main hand, then off hand) adds <see cref="WeaponAttack.ParryBonus"/> to its armour class against one close attack
/// (<see cref="WeaponAttack.IsMeleeRoll"/>) from another faction, by its policy (default <c>ifItChangesOutcome</c>),
/// first in the attack-roll window. It raises <see cref="ReactionTaken"/> with <c>"verb.parry"</c> and no
/// <see cref="VerbFired"/>. The hero (1) at (0,0) holds a longsword; the foe (2) at (1,0) is an itemless tough foe
/// holding <c>act.attack</c> (an unarmed strike), unless a row says otherwise. In a fight on the foe's turn.
/// </summary>
public class ParryTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Longsword = "item.weapon.longsword";
    private const string Rapier = "item.weapon.rapier";
    private const string Pike = "item.weapon.pike";
    private const string Mace = "item.weapon.mace";
    private const string Dagger = "item.weapon.dagger";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Sling = "item.weapon.sling";
    private const string Parry = "verb.parry";
    private const string NoReactId = "test.parry.no_reaction";

    private static string AcId(int delta) => $"test.parry.ac.{delta}";

    private static readonly string[] Extra =
    [
        ContestKit.Def(NoReactId, "trait", """{"target": "unit", "flag": "noReaction"}"""),
        .. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(AcId(n), "gear", ContestKit.Add("armourClass", n))),
    ];

    private static readonly ImmutableArray<AbilityDefinition> Abilities =
    [
        AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null),
        AbilityFixtures.Reaction(AbilityFixtures.AskWard, ReactionTrigger.AttackRoll, null),
        AbilityFixtures.Reaction(EarlyWard, ReactionTrigger.AttackRoll, null),
        NaturalBite,
        AbilityFixtures.Opportunity(),
    ];

    // M1-16d-1 Task 10: an always attack-roll ward whose id sorts before "verb.parry" ('t' < 'v'), so a ward walk that
    // wrongly resumed after "verb.parry" would skip it.
    private const string EarlyWard = "test.parry.ward";

    private static readonly (string, Func<string, string>) EffectsEdit =
        ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords(Extra)) + "]}");

    private static readonly RulesContext R = RulesWith(Abilities, ItemFixtures.Repository([.. EffectRecords(Extra)]));

    // The longsword's family made heavy (threshold 1): a Strength 0 wielder is Strained.
    private static readonly RulesContext StrainedR = RulesWith(
        Abilities,
        ItemFixtures.RepositoryWith(
            ("items/families.json", t => t.Replace(
                "\"id\": \"family.longsword\", \"category\": \"weapon\", \"tags\": [\"blade\"], \"wave\": \"M1\", \"training\": \"martial\", \"strengthClass\": \"none\"",
                "\"id\": \"family.longsword\", \"category\": \"weapon\", \"tags\": [\"blade\"], \"wave\": \"M1\", \"training\": \"martial\", \"strengthClass\": \"heavy\"")),
            EffectsEdit));

    // The dagger made a light Parry weapon (W 11.2), its family with it, so FamilyOf resolves.
    private static readonly RulesContext ParryDaggerR = RulesWith(
        Abilities,
        ItemFixtures.RepositoryWith(
            ("items/families.json", t => t.Replace(
                "\"id\": \"family.dagger\", \"category\": \"weapon\", \"tags\": [\"blade\", \"thrown\"], \"wave\": \"M1\", \"training\": \"simple\", \"strengthClass\": \"none\", \"verb\": \"verb.nick\"",
                "\"id\": \"family.dagger\", \"category\": \"weapon\", \"tags\": [\"blade\", \"thrown\"], \"wave\": \"M1\", \"training\": \"simple\", \"strengthClass\": \"none\", \"verb\": \"verb.parry\"")),
            ("items/items.json", t => t.Replace(
                "\"light\": true, \"reach\": 1, \"thrown\": {\"range\": 5}, \"verb\": \"verb.nick\"",
                "\"light\": true, \"reach\": 1, \"thrown\": {\"range\": 5}, \"verb\": \"verb.parry\"")),
            EffectsEdit));

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // An itemless tough foe holding act.attack.
    private static Unit Attacker(int id, int x, int y) => ToughFoe(id, x, y) with { Abilities = [Attack] };

    // The hero (default Hero(1, 0, 0)) with `weapon` (and `off`), the foe (default Attacker(2, 1, 0)) with `foeWeapon`;
    // in a fight on the foe's turn.
    private static GameState Scene(
        RulesContext rules, ulong seed, Unit? hero = null, string? weapon = Longsword, string? off = null, Unit? foe = null,
        string? foeWeapon = null, string? foeOff = null)
    {
        var s = GameState.Create(Open, [hero ?? Hero(1, 0, 0), foe ?? Attacker(2, 1, 0)], seed);
        s = Arm(rules, s, H, weapon, off);
        s = foeWeapon is null && foeOff is null ? s : Arm(rules, s, F, foeWeapon, foeOff);
        return InFight(s, F, H);
    }

    private static StepResult Strike(RulesContext rules, GameState s, string ability = Attack, AttackMode? mode = AttackMode.Unarmed) =>
        Engine.Apply(s, new UseAbilityCommand(F, ability, new UnitsTarget([H]), mode), rules);

    private static AttackPlan PlanOf(RulesContext rules, GameState s, string ability = Attack, AttackMode mode = AttackMode.Unarmed) =>
        WeaponAttack.Plan(rules, s, F, rules.Ability(ability), mode, H);

    // A roll that hits the plain target by `from` to `to` (inclusive), on a face that is neither 1 nor 20.
    private static Func<StepResult, bool> HitBy(long plain, long from, long to) =>
        r => r.Ok && Rolled(r) is { Roll.Kept: > 1 and < 20 } a && a.Total - plain >= from && a.Total - plain <= to;

    // A roll Parry's +2 would turn from a hit into a miss.
    private static Func<StepResult, bool> Changeable(long plain) => HitBy(plain, 0, 1);

    private static (GameState State, StepResult Step) Seeded(
        Func<ulong, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool> wanted)
    {
        var s = make(SeedWhere(make, act, wanted));
        var r = act(s);
        Assert.True(wanted(r));
        return (s, r);
    }

    private static bool ReactionUsed(StepResult r, UnitId unit) => r.State.FindUnit(unit)!.Budget.ReactionUsed;

    // Parry fired: one ReactionTaken(H, verb.parry) between the AttackDeclared and the AttackRolled, the roll against the
    // plain target + 2, the reaction spent, and no VerbFired.
    private static void AssertParried(StepResult r, long plain)
    {
        var taken = Assert.Single(r.Events.OfType<ReactionTaken>());
        Assert.Equal(new ReactionTaken(H, Parry), taken);
        var declared = r.Events.OfType<AttackDeclared>().Single();
        var rolled = r.Events.OfType<AttackRolled>().Single();
        Assert.InRange(r.Events.IndexOf(taken), r.Events.IndexOf(declared) + 1, r.Events.IndexOf(rolled) - 1);
        Assert.Equal(plain + WeaponAttack.ParryBonus, rolled.Result.Target);
        Assert.True(ReactionUsed(r, H));
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
    }

    // Parry did not fire: no ReactionTaken, the roll against the plain target.
    private static void AssertNotParried(StepResult r, long plain)
    {
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
        Assert.Equal(plain, Rolled(r).Target);
    }

    // --- The fire test ---

    [Fact]
    public void Parry_turns_a_hit_into_a_miss()
    {
        GameState Make(ulong seed) => Scene(R, seed);
        long plain = PlanOf(R, Make(1)).Setup.Target;
        var (_, r) = Seeded(Make, x => Strike(R, x), Changeable(plain));

        AssertParried(r, plain);
        Assert.False(Rolled(r).Hit);
        Assert.Equal(Fixtures.FullHp, r.State.FindUnit(H)!.Hp);
        Assert.DoesNotContain(r.Events, e => e is DamageRolled);
    }

    public static TheoryData<string> Unchangeable => ["a hit by 2", "a hit by 3", "a miss", "a natural 20"];

    [Theory]
    [MemberData(nameof(Unchangeable))]
    public void Parry_stays_unspent_on_a_roll_it_cannot_change(string row)
    {
        // Pin: passes at HEAD; Parry_turns_a_hit_into_a_miss is the control.
        GameState Plain(ulong seed) => Scene(R, seed);
        var plan = PlanOf(R, Plain(1));
        // The natural 20 row: the hero's armour class raised so the 20 hits by 0, which the +2 would otherwise beat.
        int delta = checked((int)(20 + plan.Setup.Bonus - plan.Setup.Target));
        GameState Make(ulong seed) => row == "a natural 20" && delta != 0 ? Give(Plain(seed), H, AcId(delta)) : Plain(seed);
        long plain = PlanOf(R, Make(1)).Setup.Target;
        Func<StepResult, bool> wanted = row switch
        {
            "a hit by 2" => HitBy(plain, 2, 2),
            "a hit by 3" => HitBy(plain, 3, 3),
            "a miss" => HitBy(plain, -1, -1),
            "a natural 20" => r => r.Ok && Rolled(r) is { Roll.Kept: 20 } a && a.Total - plain is 0 or 1,
            _ => throw new ArgumentException(row),
        };
        var (_, r) = Seeded(Make, x => Strike(R, x), wanted);

        AssertNotParried(r, plain);
        Assert.Equal(row != "a miss", Rolled(r).Hit);
        Assert.False(ReactionUsed(r, H));
    }

    [Fact]
    public void Parry_set_to_always_spends_on_a_sure_hit()
    {
        var hero = Hero(1, 0, 0) with { Reactions = [new ReactionSetting(Parry, ReactionMode.Always)] };
        GameState Make(ulong seed) => Give(Scene(R, seed, hero: hero), H, AbilityFixtures.Exposed);
        long plain = PlanOf(R, Make(1)).Setup.Target;
        var (_, r) = Seeded(Make, x => Strike(R, x), HitBy(plain, 10, long.MaxValue));

        AssertParried(r, plain);
        Assert.True(Rolled(r).Hit);
    }

    [Fact]
    public void Parry_set_to_never_does_nothing()
    {
        // Pin: passes at HEAD; Parry_turns_a_hit_into_a_miss is the control.
        var hero = Hero(1, 0, 0) with { Reactions = [new ReactionSetting(Parry, ReactionMode.Never)] };
        GameState Make(ulong seed) => Scene(R, seed, hero: hero);
        long plain = PlanOf(R, Make(1)).Setup.Target;
        var (_, r) = Seeded(Make, x => Strike(R, x), Changeable(plain));

        AssertNotParried(r, plain);
        Assert.True(Rolled(r).Hit);
        Assert.False(ReactionUsed(r, H));
    }

    // --- When Parry is off ---

    public static TheoryData<string> OffRows =>
    [
        "untrained", "Strained", "a minion wielder", "no Parry weapon", "reaction used", "noReaction",
        "an attacker of the same faction", "a defender with a monster profile",
    ];

    [Theory]
    [MemberData(nameof(OffRows))]
    public void Parry_is_off_when(string row)
    {
        // Pin: passes at HEAD; Parry_turns_a_hit_into_a_miss is the control (the same scene with none of these).
        var rules = row switch
        {
            "untrained" => R.WithUntrainedUnits([H]),
            "Strained" => StrainedR,
            "a defender with a monster profile" => R.WithMonsterProfiles(
                [new MonsterAttackProfile(H, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 1))]),
            _ => R,
        };
        var plainHero = Hero(1, 0, 0);
        var hero = row switch
        {
            "a minion wielder" => plainHero with { Rank = UnitRank.Minion },
            "reaction used" => plainHero with { Budget = plainHero.Budget with { ReactionUsed = true } },
            _ => plainHero,
        };
        var foe = row == "an attacker of the same faction" ? Hero(2, 1, 0) : Attacker(2, 1, 0);
        string weapon = row == "no Parry weapon" ? Rapier : Longsword;
        GameState Make(ulong seed)
        {
            var s = Scene(rules, seed, hero: hero, weapon: weapon, foe: foe);
            return row == "noReaction" ? Give(s, H, NoReactId) : s;
        }

        var start = Make(1);
        if (row == "Strained")
        {
            Assert.True(Weapons.IsStrained(rules, start, H, Weapons.Held(rules, start, H, Hand.Main)!));
        }

        if (row == "an attacker of the same faction")
        {
            Assert.Equal(start.FindUnit(H)!.Faction, start.FindUnit(F)!.Faction);
        }

        long plain = PlanOf(rules, start).Setup.Target;
        var (_, r) = Seeded(Make, x => Strike(rules, x), Changeable(plain));

        AssertNotParried(r, plain);
        Assert.True(Rolled(r).Hit);
        Assert.Equal(row == "reaction used", ReactionUsed(r, H));
    }

    [Fact]
    public void An_off_hand_light_parry_weapon_parries()
    {
        GameState Make(ulong seed) => Scene(ParryDaggerR, seed, weapon: Handaxe, off: Dagger);
        var start = Make(1);
        Assert.Equal("verb.cleave", Weapons.Held(ParryDaggerR, start, H, Hand.Main)!.Weapon!.Verb);
        Assert.Equal(Parry, Weapons.Held(ParryDaggerR, start, H, Hand.Off)!.Weapon!.Verb);

        long plain = PlanOf(ParryDaggerR, start).Setup.Target;
        var (_, r) = Seeded(Make, x => Strike(ParryDaggerR, x), Changeable(plain));

        AssertParried(r, plain);
        Assert.False(Rolled(r).Hit);
    }

    public static TheoryData<string> RangedRows => ["a thrown dagger", "a sling"];

    [Theory]
    [MemberData(nameof(RangedRows))]
    public void Parry_does_not_answer_a_thrown_or_launcher_attack(string row)
    {
        // Pin: passes at HEAD; Parry_answers_every_close_attack is the control.
        var (foe, weapon, mode, kind) = row switch
        {
            "a thrown dagger" => (Attacker(2, 2, 0), Dagger, AttackMode.Throw, AttackKind.Throw),
            "a sling" => (Attacker(2, 3, 0), Sling, AttackMode.Melee, AttackKind.Launcher),
            _ => throw new ArgumentException(row),
        };
        GameState Make(ulong seed) => Scene(R, seed, foe: foe, foeWeapon: weapon);
        var plan = PlanOf(R, Make(1), mode: mode);
        Assert.Equal(kind, plan.Source.Kind);
        Assert.False(WeaponAttack.IsMeleeRoll(plan.Source));

        var (_, r) = Seeded(Make, x => Strike(R, x, mode: mode), Changeable(plan.Setup.Target));

        AssertNotParried(r, plan.Setup.Target);
        Assert.True(Rolled(r).Hit);
        Assert.False(ReactionUsed(r, H));
    }

    public static TheoryData<string> CloseRows => ["a pike at reach 2", "a haft strike", "an improvised blow", "an unarmed strike", "a natural claw", "a shield bash"];

    [Theory]
    [MemberData(nameof(CloseRows))]
    public void Parry_answers_every_close_attack(string row)
    {
        // Owner answer 14: Parry's "melee" is every close attack against the parrier.
        var claw = new MonsterAttackProfile(F, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Slashing, 1));
        var rules = row == "a natural claw" ? R.WithMonsterProfiles([claw]) : R;
        var (foe, weapon, ability, mode, kind) = row switch
        {
            "a pike at reach 2" => (Attacker(2, 2, 0), Pike, Attack, AttackMode.Melee, AttackKind.Reach),
            "a haft strike" => (Attacker(2, 1, 0), Pike, Attack, AttackMode.Melee, AttackKind.Improvised),
            "an improvised blow" => (Attacker(2, 1, 0), Mace, Attack, AttackMode.Improvised, AttackKind.Improvised),
            "an unarmed strike" => (Attacker(2, 1, 0), (string?)null, Attack, AttackMode.Unarmed, AttackKind.Unarmed),
            "a natural claw" => (ToughFoe(2, 1, 0) with { Abilities = [NaturalBite.Id] }, null, NaturalBite.Id, AttackMode.Melee, AttackKind.Melee),
            "a shield bash" => (Attacker(2, 1, 0), (string?)null, Attack, AttackMode.Bash, AttackKind.Bash),
            _ => throw new ArgumentException(row),
        };
        // M1-17d-2 Task 3 (lead's call 10): the bash's shield is in the foe's off hand; the unprofiled foe bashes (call 3).
        string? foeOff = row == "a shield bash" ? ItemFixtures.Shield : null;
        GameState Make(ulong seed) => Scene(rules, seed, foe: foe, foeWeapon: weapon, foeOff: foeOff);
        var plan = PlanOf(rules, Make(1), ability, mode);
        Assert.Equal(kind, plan.Source.Kind);
        Assert.Equal(row == "a haft strike", plan.Source.Haft);
        Assert.True(WeaponAttack.IsMeleeRoll(plan.Source));

        var (_, r) = Seeded(Make, x => Strike(rules, x, ability, mode), Changeable(plan.Setup.Target));

        AssertParried(r, plan.Setup.Target);
        Assert.False(Rolled(r).Hit);
    }

    [Fact]
    public void A_minion_attack_is_not_parried()
    {
        // Owner answer 10 (Parry's nonMinion filter). Pin: passes at HEAD; Parry_turns_a_hit_into_a_miss is the control.
        GameState Make(ulong seed) => Scene(R, seed, foe: Attacker(2, 1, 0) with { Rank = UnitRank.Minion });
        long plain = PlanOf(R, Make(1)).Setup.Target;
        var (_, r) = Seeded(Make, x => Strike(R, x), Changeable(plain));

        AssertNotParried(r, plain);
        Assert.True(Rolled(r).Hit);
        Assert.False(ReactionUsed(r, H));
    }

    [Fact]
    public void Parry_comes_before_a_pool_free_ward()
    {
        // AR 10.4 tier 1 (lead's call 12): Parry is walked first, and firing closes the window, so the shield ward
        // (always) does not fire.
        var plainHero = Hero(1, 0, 0);
        var hero = plainHero with
        {
            Abilities = [.. plainHero.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
        };
        GameState Make(ulong seed) => Scene(R, seed, hero: hero);
        long plain = PlanOf(R, Make(1)).Setup.Target;
        var (_, r) = Seeded(Make, x => Strike(R, x), Changeable(plain));

        AssertParried(r, plain);
        Assert.False(Rolled(r).Hit);
    }

    // --- M1-16d-1 Task 9: ask-me Parry (lead's calls 2 and 22; Review Focus 3 and 6) ---

    private static Unit HeroSet(params (string Id, ReactionMode Mode)[] settings)
    {
        var plain = Hero(1, 0, 0);
        return plain with { Reactions = [.. settings.OrderBy(x => x.Id, StringComparer.Ordinal).Select(x => new ReactionSetting(x.Id, x.Mode))] };
    }

    private static AnswerDecisionCommand Answer(GameState s, bool take) =>
        new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    // An event as text, a damage roll's parts written out (the record compares its arrays by reference).
    private static string Describe(GameEvent e) => e is DamageRolled d
        ? $"DamageRolled {d.Target} {d.Roll.Crit} " + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}"))
        : e.ToString();

    // The foe's strike on an ask-me Parry hero, suspended on the hero's decision about "verb.parry".
    private static StepResult AskedParry(RulesContext rules, GameState s)
    {
        var r = Ok(rules, s, new UseAbilityCommand(F, Attack, new UnitsTarget([H]), AttackMode.Unarmed));
        Assert.Equal(Parry, r.State.Resolution!.Candidate);
        Assert.Equal((DecisionKind.Reaction, H), (r.State.Pending!.Kind, r.State.Pending.Unit));
        return r;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_ask_me_parry_suspends_and_both_answers_finish(bool take)
    {
        // The roll is one Parry would change (seeded on the Never run; the d20 is drawn before the window, so the
        // AskMe run draws the same). Take is the Always run, decline the Never run, less the decision events.
        GameState Make(ulong seed, ReactionMode mode) => Scene(R, seed, hero: HeroSet((Parry, mode)));
        long plain = PlanOf(R, Make(1, ReactionMode.Never)).Setup.Target;
        ulong seed = SeedWhere(x => Make(x, ReactionMode.Never), x => Strike(R, x), Changeable(plain));

        var asked = AskedParry(R, Make(seed, ReactionMode.AskMe));
        Assert.Equal([typeof(AttackDeclared), typeof(DecisionRequested)], Types(asked)[^2..]);
        Assert.DoesNotContain(asked.Events, e => e is AttackRolled or ReactionTaken);
        var frame = asked.State.Resolution!;
        Assert.Equal((ReactionTrigger.AttackRoll, AttackMode.Unarmed, (UnitId?)null), (frame.Window!.Value, frame.Mode!.Value, frame.Secondary));
        Assert.Equal(plain, frame.Setup.Target);
        Assert.False(ReactionUsed(asked, H));

        var answered = Ok(R, asked.State, Answer(asked.State, take));
        Assert.Null(answered.State.Resolution);
        Assert.Null(answered.State.Pending);
        Assert.Equal(take, ReactionUsed(answered, H));
        Assert.Equal(!take, Rolled(answered).Hit);
        Assert.Equal(plain + (take ? WeaponAttack.ParryBonus : 0), Rolled(answered).Target);
        Assert.Equal(take ? [new ReactionTaken(H, Parry)] : Array.Empty<ReactionTaken>(), answered.Events.OfType<ReactionTaken>().ToArray());
        Assert.DoesNotContain(answered.Events, e => e is VerbFired or AttackDeclared);

        // The unsuspended run with the same roll.
        var baseline = Strike(R, Make(seed, take ? ReactionMode.Always : ReactionMode.Never));
        Type[] window = [typeof(DecisionRequested), typeof(DecisionResolved)];
        var resumed = asked.Events.Concat(answered.Events).Where(e => !window.Contains(e.GetType()));
        Assert.Equal(baseline.Events.Select(Describe), resumed.Select(Describe));
        Assert.Equal(
            baseline.State.Units.Select(u => (u.Id, u.Hp, u.Budget)), answered.State.Units.Select(u => (u.Id, u.Hp, u.Budget)));

        // Across a save and load.
        string json = Snapshot.Save(asked.State);
        Assert.Contains("\"candidate\":\"verb.parry\"", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        var fromLoaded = Ok(R, loaded, Answer(loaded, take));
        Assert.Equal(Snapshot.Save(answered.State), Snapshot.Save(fromLoaded.State));
        Assert.Equal(answered.Events.Select(Describe), fromLoaded.Events.Select(Describe));
    }

    [Fact]
    public void A_declined_parry_walks_on_to_the_wards()
    {
        // Lead's call 12: Parry first, then the pool-free wards from the start of the id order (Review Focus 6: none
        // skipped, Parry not re-offered).
        var plainHero = HeroSet((Parry, ReactionMode.AskMe), (AbilityFixtures.AskWard, ReactionMode.AskMe));
        var hero = plainHero with
        {
            Abilities = [.. plainHero.Abilities.Append(AbilityFixtures.AskWard).Order(StringComparer.Ordinal)],
        };
        var asked = AskedParry(R, Scene(R, 7, hero: hero));

        var again = Ok(R, asked.State, Answer(asked.State, take: false));
        Assert.Equal(AbilityFixtures.AskWard, again.State.Resolution!.Candidate);
        Assert.Equal((DecisionKind.Reaction, H), (again.State.Pending!.Kind, again.State.Pending.Unit));
        Assert.Equal(typeof(DecisionRequested), Types(again)[^1]);
        Assert.DoesNotContain(again.Events, e => e is AttackRolled or ReactionTaken);

        // Taking the ward fires it, not Parry; declining it too ends the window with nothing taken.
        var took = Ok(R, again.State, Answer(again.State, take: true));
        Assert.Equal(new ReactionTaken(H, AbilityFixtures.AskWard), Assert.Single(took.Events.OfType<ReactionTaken>()));
        Assert.Null(took.State.Resolution);
        var declined = Ok(R, again.State, Answer(again.State, take: false));
        Assert.DoesNotContain(declined.Events, e => e is ReactionTaken or DecisionRequested);
        Assert.Null(declined.State.Resolution);
        Assert.False(ReactionUsed(declined, H));
    }

    [Fact]
    public void A_resumed_parry_frame_is_checked()
    {
        var asked = AskedParry(R, Scene(R, 7, hero: HeroSet((Parry, ReactionMode.AskMe)))).State;

        // Load: "verb.parry" is a candidate only on a weapon frame (an attack mode held) of an attack roll. The weapon frame
        // loads (the control); the same frame with its weapon fields cleared is refused.
        string json = Snapshot.Save(asked);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));
        var record = asked with { Resolution = asked.Resolution! with { Mode = null, Weapon = null, AttackAbility = null } };
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(record)));
        Assert.Contains("verb.parry", ex.Message);

        // Resume: the hero swapped to its empty set holds no Parry weapon now, so either answer throws.
        var hero = asked.FindUnit(H)!;
        var swapped = asked with { Units = asked.Units.SetItem(asked.Units.IndexOf(hero), hero with { ActiveSet = WeaponSetId.B }) };
        Assert.Null(WeaponAttack.GuardVerb(R, swapped, H, Parry));
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(swapped, Answer(swapped, take: true), R));
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(swapped, Answer(swapped, take: false), R));

        // The control: unswapped, both answers resume.
        Assert.True(Engine.Apply(asked, Answer(asked, take: true), R).Ok);
        Assert.True(Engine.Apply(asked, Answer(asked, take: false), R).Ok);
    }

    public static TheoryData<string> NonPartyRows => ["a hit by 0 or 1", "a hit by 3"];

    [Theory]
    [MemberData(nameof(NonPartyRows))]
    public void A_non_party_ask_me_parry_is_decided_as_ifItChangesOutcome(string row)
    {
        // Lead's call 22 (the Task 8 review's carry-in): an "ask me" Parry on a unit with no prompt (set directly; the
        // command refuses it) never asks; it fires exactly where ifItChangesOutcome would. The hero (1, unarmed) strikes
        // the longsword foe (2) on the hero's turn. Pin: passes at HEAD (Task 8's one-line fallback); the control is
        // An_ask_me_parry_suspends_and_both_answers_finish (the same ask-me setting on a party unit asks).
        GameState Make(ulong seed)
        {
            var s = InFight(Arm(R, GameState.Create(Open, [Hero(1, 0, 0), ToughFoe(2, 1, 0) with { Abilities = [Attack] }], seed), F, Longsword), H, F);
            var foe = s.FindUnit(F)!;
            return s with
            {
                Units = s.Units.SetItem(s.Units.IndexOf(foe), foe with { Reactions = [new ReactionSetting(Parry, ReactionMode.AskMe)] }),
            };
        }

        StepResult Hit(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, Attack, new UnitsTarget([F]), AttackMode.Unarmed), R);
        long plain = WeaponAttack.Plan(R, Make(1), H, R.Ability(Attack), AttackMode.Unarmed, F).Setup.Target;
        var wanted = row == "a hit by 3" ? HitBy(plain, 3, 3) : Changeable(plain);
        var (_, r) = Seeded(Make, Hit, wanted);

        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        bool fires = row != "a hit by 3";
        Assert.Equal(fires ? [new ReactionTaken(F, Parry)] : Array.Empty<ReactionTaken>(), r.Events.OfType<ReactionTaken>().ToArray());
        Assert.Equal(plain + (fires ? WeaponAttack.ParryBonus : 0), Rolled(r).Target);
        Assert.Equal(!fires, Rolled(r).Hit);
        Assert.Equal(fires, ReactionUsed(r, F));
    }

    // --- M1-16d-1 Task 9 review carry-ins: the ward walk after "verb.parry" and the Parry take's throws ---

    [Fact]
    public void A_declined_parry_walks_on_to_a_ward_that_sorts_before_it()
    {
        // Lead's call 12 (the Task 9 review's carry-in): after a declined Parry the wards are walked from the start of the
        // id order, so the always ward test.parry.ward (before "verb.parry" by id) is walked and fires. Pin: passes at
        // HEAD; a walk resumed after "verb.parry" (from = after) would skip the ward and fail it.
        var plainHero = HeroSet((Parry, ReactionMode.AskMe));
        var hero = plainHero with { Abilities = [.. plainHero.Abilities.Append(EarlyWard).Order(StringComparer.Ordinal)] };
        Assert.True(string.CompareOrdinal(EarlyWard, Parry) < 0);
        var start = Scene(R, 7, hero: hero);
        long plain = PlanOf(R, start).Setup.Target;
        var asked = AskedParry(R, start);

        var declined = Ok(R, asked.State, Answer(asked.State, take: false));
        Assert.Equal(new ReactionTaken(H, EarlyWard), Assert.Single(declined.Events.OfType<ReactionTaken>()));
        Assert.DoesNotContain(declined.Events, e => e is DecisionRequested);
        Assert.Null(declined.State.Resolution);
        Assert.Equal(plain + 2, Rolled(declined).Target);
        Assert.True(ReactionUsed(declined, H));
    }

    [Fact]
    public void The_Parry_take_throws_when_it_cannot_be_taken()
    {
        // The Task 8 review's carry-in. Reachable through a resume (Continue checks the frame and the weapon, not the
        // reaction): an asked Parry whose hero has since spent its reaction, or holds noReaction, throws on take.
        var asked = AskedParry(R, Scene(R, 7, hero: HeroSet((Parry, ReactionMode.AskMe)))).State;
        var hero = asked.FindUnit(H)!;
        var spent = asked with
        {
            Units = asked.Units.SetItem(asked.Units.IndexOf(hero), hero with { Budget = hero.Budget with { ReactionUsed = true } }),
        };
        var denied = Give(asked, H, NoReactId);
        foreach (var s in new[] { spent, denied })
        {
            var ex = Assert.Throws<InvalidOperationException>(() => Engine.Apply(s, Answer(s, take: true), R));
            Assert.Contains("its reaction is used or denied", ex.Message);
        }

        // The control: the unedited frame takes.
        Assert.True(Engine.Apply(asked, Answer(asked, take: true), R).Ok);

        // The guards Continue's own checks shadow, called directly: a window that is not an attack roll's, a defender not
        // in the state, and a defender with no usable Parry weapon (a rapier).
        var setup = asked.Resolution!.Setup;
        var wrongWindow = Assert.Throws<InvalidOperationException>(
            () => Reactions.Take(R, asked, H, Parry, ReactionTrigger.OwnSave, setup));
        Assert.Contains("cannot Parry on a OwnSave window", wrongWindow.Message);
        var gone = Assert.Throws<InvalidOperationException>(
            () => Reactions.Take(R, asked, new UnitId(9), Parry, ReactionTrigger.AttackRoll, setup));
        Assert.Contains("is not in the state", gone.Message);
        var rapier = Scene(R, 7, weapon: Rapier);
        Assert.Null(WeaponAttack.GuardVerb(R, rapier, H, Parry));
        var unarmed = Assert.Throws<InvalidOperationException>(
            () => Reactions.Take(R, rapier, H, Parry, ReactionTrigger.AttackRoll, setup));
        Assert.Contains("cannot Parry on a AttackRoll window", unarmed.Message);
        Assert.True(Reactions.Take(R, asked, H, Parry, ReactionTrigger.AttackRoll, setup).Next.FindUnit(H)!.Budget.ReactionUsed);
    }

    // --- M1-16d-1 Task 10: Parry on reaction attacks (owner answer 11; lead's calls 16 and 17; Review Focus 3) ---

    // The hero (default Hero(1, 1, 1)) with a longsword, on its turn, beside the itemless foe (2) at (2,1), which holds
    // the fixture opportunity attack (always). The hero steps W to (0,1), out of the foe's zone; the foe's OA is its
    // unarmed strike (lead's call 19), or with `foeOff` (a shield) its shield bash (M1-17d-2, owner answer Q6 (b)).
    private static GameState OaScene(ulong seed, Unit? hero = null, string? foeOff = null)
    {
        var s = GameState.Create(Open, [hero ?? Hero(1, 1, 1), Reacting(Attacker(2, 2, 1))], seed);
        s = Arm(R, s, H, Longsword);
        if (foeOff is not null)
        {
            s = Arm(R, s, F, null, foeOff);
        }

        return InFight(s, H, F);
    }

    private static Unit OaHero(params (string Id, ReactionMode Mode)[] settings) => HeroSet(settings) with { Pos = new GridPos(1, 1) };

    private static StepResult Away(GameState s) => Engine.Apply(s, new MoveCommand(H, Direction.W), R);

    // The OA's plain target: the foe's unarmed strike planned with the Opportunity role.
    private static long OaTarget(GameState s, AttackMode mode = AttackMode.Unarmed) =>
        WeaponAttack.Plan(R, s, F, R.Ability(Attack), mode, H, role: AttackRole.Opportunity).Setup.Target;

    [Fact]
    public void Parry_answers_an_opportunity_attack()
    {
        // Owner answer 11: the one named exception to "reactions do not nest" (AB 7.3). The OA (the foe's reaction) and
        // the Parry (the hero's) each spend their own unit's reaction.
        long plain = OaTarget(OaScene(1));
        var (_, r) = Seeded(x => OaScene(x), Away, Changeable(plain));

        Assert.Equal(
            [
                typeof(OpportunityAttacked), typeof(ReactionTaken), typeof(AttackDeclared), typeof(ReactionTaken), typeof(AttackRolled),
                typeof(UnitMoved),
            ],
            Types(r));
        Assert.Equal(
            new[] { new ReactionTaken(F, AbilityFixtures.OpportunityAttack), new ReactionTaken(H, Parry) }, r.Events.OfType<ReactionTaken>());
        var declared = Opportunity(r, F);
        Assert.Equal(AttackKind.Unarmed, declared.AttackMode);
        Assert.Equal(plain + WeaponAttack.ParryBonus, Rolled(r).Target);
        Assert.False(Rolled(r).Hit);
        Assert.True(ReactionUsed(r, F));
        Assert.True(ReactionUsed(r, H));
        Assert.Equal(Fixtures.FullHp, r.State.FindUnit(H)!.Hp);
        Assert.Equal(new GridPos(0, 1), r.State.FindUnit(H)!.Pos);
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
    }

    [Fact]
    public void Parry_answers_a_shield_bash_opportunity_attack()
    {
        // M1-17d-2 lead's call 10: the foe's OA is its shield bash (owner answer Q6 (b)), a close attack Parry answers.
        long plain = OaTarget(OaScene(1, foeOff: ItemFixtures.Shield), AttackMode.Bash);
        var (_, r) = Seeded(x => OaScene(x, foeOff: ItemFixtures.Shield), Away, Changeable(plain));

        Assert.Equal(
            [
                typeof(OpportunityAttacked), typeof(ReactionTaken), typeof(AttackDeclared), typeof(ReactionTaken), typeof(AttackRolled),
                typeof(UnitMoved),
            ],
            Types(r));
        Assert.Equal(
            new[] { new ReactionTaken(F, AbilityFixtures.OpportunityAttack), new ReactionTaken(H, Parry) }, r.Events.OfType<ReactionTaken>());
        var declared = Opportunity(r, F);
        Assert.Equal(AttackKind.Bash, declared.AttackMode);
        Assert.Equal(plain + WeaponAttack.ParryBonus, Rolled(r).Target);
        Assert.False(Rolled(r).Hit);
        Assert.True(ReactionUsed(r, F));
        Assert.True(ReactionUsed(r, H));
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
    }

    [Fact]
    public void Only_Parry_answers_an_OA_roll()
    {
        // Lead's call 16: on a reaction attack the window walks Parry only. The hero holds a longsword and two always
        // wards (ward.shield, and test.parry.ward before "verb.parry" by id), on a roll each could change.
        var plainHero = Hero(1, 1, 1);
        Unit Warded(ReactionMode parry) => plainHero with
        {
            Abilities = [.. plainHero.Abilities.Append(AbilityFixtures.ShieldWard).Append(EarlyWard).Order(StringComparer.Ordinal)],
            Reactions = [new ReactionSetting(Parry, parry)],
        };

        long plain = OaTarget(OaScene(1));
        var seed = SeedWhere(x => OaScene(x, Warded(ReactionMode.Never)), Away, Changeable(plain));

        var parried = Away(OaScene(seed, Warded(ReactionMode.IfItChangesOutcome)));
        Assert.Equal(
            new[] { new ReactionTaken(F, AbilityFixtures.OpportunityAttack), new ReactionTaken(H, Parry) },
            parried.Events.OfType<ReactionTaken>());
        Assert.False(Rolled(parried).Hit);

        // Review Focus 3 (the Task 9 review's carry-in): with Parry off, no ward is walked on the OA roll, though each
        // could change it. Pin: passes at HEAD (no window on an OA roll); a window opened without reactionAttack would
        // fire test.parry.ward, as the own-turn control below shows.
        var never = Away(OaScene(seed, Warded(ReactionMode.Never)));
        Assert.Equal(new[] { new ReactionTaken(F, AbilityFixtures.OpportunityAttack) }, never.Events.OfType<ReactionTaken>());
        Assert.Equal(plain, Rolled(never).Target);
        Assert.True(Rolled(never).Hit);
        Assert.False(ReactionUsed(never, H));

        // The control: the same hero struck on the foe's own turn walks the wards (the first by id fires).
        var own = Strike(R, Scene(R, 7, hero: Warded(ReactionMode.Never) with { Pos = new GridPos(0, 0) }));
        Assert.Equal(new ReactionTaken(H, EarlyWard), Assert.Single(own.Events.OfType<ReactionTaken>()));
    }

    public static TheoryData<string> AskMeOaRows => ["a hit by 0 or 1", "a hit by 3"];

    [Theory]
    [MemberData(nameof(AskMeOaRows))]
    public void An_ask_me_Parry_on_an_OA_resolves_as_if_it_changes_outcome(string row)
    {
        // Owner answer 11 (lead's call 22): on a reaction attack an "ask me" Parry is decided automatically, as
        // ifItChangesOutcome: no decision, the move frame and the resolution stay empty, and the step is the
        // ifItChangesOutcome run's. Seeded on the Never run (the d20 is drawn before the window).
        GameState Make(ulong seed, ReactionMode mode) => OaScene(seed, OaHero((Parry, mode)));
        long plain = OaTarget(Make(1, ReactionMode.Never));
        var wanted = row == "a hit by 3" ? HitBy(plain, 3, 3) : Changeable(plain);
        ulong seed = SeedWhere(x => Make(x, ReactionMode.Never), Away, wanted);

        var asked = Away(Make(seed, ReactionMode.AskMe));
        Assert.True(asked.Ok);
        Assert.DoesNotContain(asked.Events, e => e is DecisionRequested);
        Assert.Null(asked.State.Moving);
        Assert.Null(asked.State.Resolution);
        Assert.Null(asked.State.Pending);
        Assert.Equal(new GridPos(0, 1), asked.State.FindUnit(H)!.Pos);

        var baseline = Away(Make(seed, ReactionMode.IfItChangesOutcome));
        Assert.Equal(baseline.Events.Select(Describe), asked.Events.Select(Describe));
        Assert.Equal(
            baseline.State.Units.Select(u => (u.Id, u.Pos, u.Hp, u.Budget)),
            asked.State.Units.Select(u => (u.Id, u.Pos, u.Hp, u.Budget)));

        bool fires = row != "a hit by 3";
        Assert.Equal(fires, asked.Events.Contains(new ReactionTaken(H, Parry)));
        Assert.Equal(fires, ReactionUsed(asked, H));
        Assert.Equal(!fires, Rolled(asked).Hit);
        Assert.Equal(plain + (fires ? WeaponAttack.ParryBonus : 0), Rolled(asked).Target);
    }

    // --- M1-16d-2 Task 5: Parry answers a Receive (owner answer 11) ---

    // The hero (the mover, a longsword, Parry on `parry`) has stepped to (0,1) on its turn, entering the zone of the pike
    // foe (2, an enemy on the hero block, Strength 1 so the heavy pike is not Strained) at (2,1), distance 2.
    private static GameState ReceiveScene(ulong seed, ReactionMode parry)
    {
        var pikeFoe = Hero(2, 2, 1, str: 1);
        pikeFoe = pikeFoe with { Faction = Faction.Enemy, Stats = pikeFoe.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
        var s = GameState.Create(Open, [HeroSet((Parry, parry)) with { Pos = new GridPos(0, 1) }, pikeFoe], seed);
        return InFight(Arm(R, Arm(R, s, H, Longsword), F, Pike), H, F);
    }

    // The foe's Receive on the hero, called directly (no engine hook yet), as a step result.
    private static StepResult Received(GameState s)
    {
        var (events, next) = Resolution.Receive(R, s, F, H);
        return new StepResult(next, events, CommandError.None);
    }

    // The Receive's plain target: the pike planned with the Receive role.
    private static long ReceiveTarget(GameState s)
    {
        var pick = WeaponAttack.ReceiveWeapon(R, s, F, 2)!.Value;
        return WeaponAttack.Plan(R, s, F, Resolution.Surrogate(pick), pick.Mode, H, role: AttackRole.Receive).Setup.Target;
    }

    [Fact]
    public void Parry_answers_a_Receive()
    {
        // Owner answer 11: Parry answers a Receive as it answers an OA, decided automatically; the party mover's "ask me"
        // Parry acts as ifItChangesOutcome, so nothing asks. Seeded on the Never run (the d20 is drawn before the window).
        long plain = ReceiveTarget(ReceiveScene(1, ReactionMode.Never));
        ulong seed = SeedWhere(x => ReceiveScene(x, ReactionMode.Never), Received, Changeable(plain));

        var r = Received(ReceiveScene(seed, ReactionMode.AskMe));

        Assert.Equal(
            [typeof(ReactionTaken), typeof(AttackDeclared), typeof(ReactionTaken), typeof(AttackRolled)],
            Types(r).Take(4).ToArray());
        Assert.Equal(new[] { new ReactionTaken(F, "verb.receive"), new ReactionTaken(H, Parry) }, r.Events.OfType<ReactionTaken>());
        var declared = Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.Equal((F, AttackRole.Receive, Pike), (declared.Source, declared.Role, declared.Weapon));
        Assert.Equal(plain + WeaponAttack.ParryBonus, Rolled(r).Target);
        Assert.False(Rolled(r).Hit);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested or VerbFired);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
        Assert.True(ReactionUsed(r, F));
        Assert.True(ReactionUsed(r, H));
        Assert.Equal(Fixtures.FullHp, r.State.FindUnit(H)!.Hp);

        // The control: the same roll under Never hits, unparried.
        var never = Received(ReceiveScene(seed, ReactionMode.Never));
        Assert.Equal(new[] { new ReactionTaken(F, "verb.receive") }, never.Events.OfType<ReactionTaken>());
        Assert.True(Rolled(never).Hit);
        Assert.False(ReactionUsed(never, H));
    }

    // --- M1-17f-2 Task 5: the gear skip (owner answer OQ2 (b); AR 8.1 rule 6) ---

    // The scene with the foe's longsword and H's Parry on `mode`, H in the Ironwood Vest in slot 1 (pending: Forewarned is
    // open), so the foe's longsword strike rolls at Disadvantage by gear and the window is shut. `round` 2 closes it.
    private static GameState GearShutScene(ReactionMode mode, int round = 1)
    {
        var s = Scene(R, 7, hero: HeroSet((Parry, mode)), foeWeapon: Longsword);
        s = ItemFixtures.Seed(R, s, (ForewarnedTests.IronwoodVest, new ArmourSlot(H), 1)).State;
        return round == 1 ? s : s with { Combat = s.Combat! with { Round = round } };
    }

    private static StepResult Swing(GameState s) => Ok(R, s, new UseAbilityCommand(F, Attack, new UnitsTarget([H]), AttackMode.Melee));

    [Fact]
    public void A_gear_shut_window_does_not_ask_an_ask_me_Parry()
    {
        var s = GearShutScene(ReactionMode.AskMe);
        Assert.True(PlanOf(R, s, mode: AttackMode.Melee).WindowShut);

        var r = Swing(s);

        Assert.Equal(RollMode.Disadvantage, r.Events.OfType<AttackDeclared>().Single().RollMode);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
        Assert.False(ReactionUsed(r, H));

        // Control: in round 2 H has had its turn, Forewarned is closed, and the Parry is asked.
        var control = Swing(GearShutScene(ReactionMode.AskMe, round: 2));
        Assert.Equal(DecisionKind.Reaction, control.State.Pending!.Kind);
    }

    [Fact]
    public void A_gear_shut_window_does_not_take_an_always_Parry()
    {
        var r = Swing(GearShutScene(ReactionMode.Always));

        Assert.DoesNotContain(new ReactionTaken(H, Parry), r.Events);
        Assert.False(ReactionUsed(r, H));

        // Control: in round 2 the always Parry is taken.
        var control = Swing(GearShutScene(ReactionMode.Always, round: 2));
        Assert.Contains(new ReactionTaken(H, Parry), control.Events);
    }
}
