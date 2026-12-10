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
        NaturalBite,
    ];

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
        string? foeWeapon = null)
    {
        var s = GameState.Create(Open, [hero ?? Hero(1, 0, 0), foe ?? Attacker(2, 1, 0)], seed);
        s = Arm(rules, s, H, weapon, off);
        s = foeWeapon is null ? s : Arm(rules, s, F, foeWeapon);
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

    public static TheoryData<string> CloseRows => ["a pike at reach 2", "a haft strike", "an improvised blow", "an unarmed strike", "a natural claw"];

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
            _ => throw new ArgumentException(row),
        };
        GameState Make(ulong seed) => Scene(rules, seed, foe: foe, foeWeapon: weapon);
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
}
