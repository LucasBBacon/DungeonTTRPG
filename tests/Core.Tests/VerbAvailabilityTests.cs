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
/// M1-16c-1 Task 3 (W 7.2 rule 5, W 10.1, W 10.2, W 13, W 21.1 rule 7, W 15.2): whether a weapon attack's verb is on.
/// <see cref="AttackPlan.Verb"/> is the wielded weapon's verb, whatever its trigger, unless the attack is untrained,
/// Strained, an improvised blow (the haft included), unarmed or natural, delivered outside the verb's modes, or made by a
/// minion with a verb inert on a minion. The preview's <see cref="WeaponAttackPreview.Verb"/> carries the same id.
/// </summary>
public class VerbAvailabilityTests
{
    private static readonly UnitId A = new(1);
    private static readonly UnitId B = new(2);

    private static readonly GridMap Open = GridMap.Parse(
        "................",
        "................",
        "................");

    private static readonly RulesContext R = Rules();

    private static readonly RulesContext Monsters = RulesWith([MonsterStrike, NaturalBite]);

    /// <summary>
    /// The case name, the attack's role and the verb id expected on the plan (and on the preview, for a
    /// <see cref="AttackRole.Primary"/> row). M1-16d-1 Task 2 (W 7.2 rule 3; lead's call 21): on a reaction
    /// (<see cref="AttackRole.Opportunity"/>, <see cref="AttackRole.Receive"/>) Topple (it applies Prone), Aim and Lunge
    /// (<c>ownTurnOnly</c>) and Nick (<c>offHandAttack</c>) are off; Push, Cleave, Skewer and Graze stay on.
    /// </summary>
    public static TheoryData<string, AttackRole, string?> Cases => new()
    {
        { "trained greataxe", AttackRole.Primary, "verb.cleave" },
        { "untrained greataxe", AttackRole.Primary, null },
        { "strained greataxe", AttackRole.Primary, null },
        { "pike haft", AttackRole.Primary, null },
        { "pike reach", AttackRole.Primary, "verb.receive" },
        { "improvised mace", AttackRole.Primary, null },
        { "unarmed", AttackRole.Primary, null },
        { "handaxe thrown", AttackRole.Primary, null },
        { "handaxe melee", AttackRole.Primary, "verb.cleave" },
        { "dagger melee", AttackRole.Primary, "verb.nick" },
        { "longsword melee", AttackRole.Primary, "verb.parry" },
        { "spear thrown", AttackRole.Primary, "verb.skewer" },
        { "light crossbow", AttackRole.Primary, "verb.skewer" },
        { "longbow", AttackRole.Primary, "verb.aim" },
        { "flail", AttackRole.Primary, "verb.pry" },
        { "natural bite", AttackRole.Primary, null },
        { "profile greatsword", AttackRole.Primary, "verb.graze" },
        { "minion mace", AttackRole.Primary, null },
        { "minion warhammer", AttackRole.Primary, "verb.push" },
        { "mace melee", AttackRole.Primary, "verb.topple" },
        { "warhammer melee", AttackRole.Primary, "verb.push" },
        { "spear melee", AttackRole.Primary, "verb.skewer" },
        { "greatsword melee", AttackRole.Primary, "verb.graze" },
        { "rapier melee", AttackRole.Primary, "verb.lunge" },
        { "aim melee", AttackRole.Primary, "verb.aim" },
        { "dagger off hand", AttackRole.Primary, "verb.nick" },
        { "mace melee", AttackRole.Opportunity, null },
        { "rapier melee", AttackRole.Opportunity, null },
        { "aim melee", AttackRole.Opportunity, null },
        { "dagger off hand", AttackRole.Opportunity, null },
        { "warhammer melee", AttackRole.Opportunity, "verb.push" },
        { "trained greataxe", AttackRole.Opportunity, "verb.cleave" },
        { "spear melee", AttackRole.Opportunity, "verb.skewer" },
        { "greatsword melee", AttackRole.Opportunity, "verb.graze" },

        // M1-16d-1 Task 4 (the Task 2 review's carry; pin: passes at HEAD): Parry, Receive and Pry are none of the verbs
        // VerbOf turns off on a reaction (W 7.2 rule 3), so each stays on a reaction plan. Pry stays on per the spec.
        { "longsword melee", AttackRole.Opportunity, "verb.parry" },
        { "pike reach", AttackRole.Opportunity, "verb.receive" },
        { "flail", AttackRole.Opportunity, "verb.pry" },
        { "mace melee", AttackRole.Receive, null },
        { "rapier melee", AttackRole.Receive, null },
        { "aim melee", AttackRole.Receive, null },
        { "dagger off hand", AttackRole.Receive, null },
        { "warhammer melee", AttackRole.Receive, "verb.push" },
        { "trained greataxe", AttackRole.Receive, "verb.cleave" },
        { "spear melee", AttackRole.Receive, "verb.skewer" },
        { "greatsword melee", AttackRole.Receive, "verb.graze" },

        // M1-16d-2 Task 9 (pin: passes at HEAD; VerbOf has no Receive-role branch, and W 7.2 rule 3 turns off only Topple,
        // Aim, Lunge and Nick): a Receive with the pike's reach carries its verb; the haft is an improvised blow, so none.
        // The haft row is a plan-level pin: no legal M1 step reaches a distance-1 Receive (the Task 4 ruling).
        { "pike reach", AttackRole.Receive, "verb.receive" },
        { "pike haft", AttackRole.Receive, null },

        // M1-17d-2 Task 3 (lead's calls 6 and 7; Review Focus 2; pin: passes at HEAD, control "trained bash"): the bash's
        // verb is its shield's Push. Untrained or Strained turns it off (the Strained one with no attack disadvantage); the
        // weapon seam's untrained set does not reach the shield; the reaction filter keeps Push.
        { "trained bash", AttackRole.Primary, "verb.push" },
        { "untrained bash", AttackRole.Primary, null },
        { "strained bash", AttackRole.Primary, null },
        { "weapon-untrained bash", AttackRole.Primary, "verb.push" },
        { "opportunity bash", AttackRole.Opportunity, "verb.push" },
    };

    // The shield strain test: the shield family overlaid to a heavy Strength class (AR 7.1), with the effect records.
    private static readonly RulesContext HeavyShieldR = RulesWith(
        [AbilityFixtures.Opportunity()],
        ItemFixtures.RepositoryWith(ArmourFixtures.HeavyShieldEdit, EffectsEdit([])));

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_verb_is_on_or_off(string name, AttackRole role, string? expected)
    {
        var (rules, s, ability, mode) = name switch
        {
            "trained greataxe" => HeroCase(R, 2, 1, "item.weapon.greataxe", null),
            "untrained greataxe" => HeroCase(R.WithUntrainedUnits([A]), 2, 1, "item.weapon.greataxe", null),
            "strained greataxe" => HeroCase(R, 0, 1, "item.weapon.greataxe", null),
            "pike haft" => HeroCase(R, 2, 1, "item.weapon.pike", null),
            "pike reach" => HeroCase(R, 2, 2, "item.weapon.pike", null),
            "improvised mace" => HeroCase(R, 2, 1, "item.weapon.mace", AttackMode.Improvised),
            "unarmed" => HeroCase(R, 2, 1, null, AttackMode.Unarmed),
            "handaxe thrown" => HeroCase(R, 0, 3, "item.weapon.handaxe", AttackMode.Throw),
            "handaxe melee" => HeroCase(R, 0, 1, "item.weapon.handaxe", null),
            "dagger melee" => HeroCase(R, 2, 1, "item.weapon.dagger", null),
            "longsword melee" => HeroCase(R, 2, 1, "item.weapon.longsword", null),
            "spear thrown" => HeroCase(R, 2, 3, "item.weapon.spear", AttackMode.Throw),
            "light crossbow" => HeroCase(R, 2, 3, "item.weapon.light_crossbow", null),
            "longbow" => HeroCase(R, 0, 3, "item.weapon.longbow", null),
            "flail" => HeroCase(R, 2, 1, "item.weapon.flail", null),
            "natural bite" => NaturalCase(),
            "profile greatsword" => ProfileCase("item.weapon.greatsword", UnitRank.Standard),
            "minion mace" => ProfileCase("item.weapon.mace", UnitRank.Minion),
            "minion warhammer" => ProfileCase("item.weapon.warhammer", UnitRank.Minion),
            "mace melee" => HeroCase(R, 2, 1, "item.weapon.mace", null),
            "warhammer melee" => HeroCase(R, 2, 1, "item.weapon.warhammer", null),
            "spear melee" => HeroCase(R, 2, 1, "item.weapon.spear", null),
            "greatsword melee" => HeroCase(R, 2, 1, "item.weapon.greatsword", null),
            "rapier melee" => LungeCase(),
            "aim melee" => HeroCase(AimRapier, 2, 1, "item.weapon.rapier", null),
            "dagger off hand" => OffHandCase(),
            "trained bash" => HeroCase(R, 2, 1, null, AttackMode.Bash, off: ItemFixtures.Shield),
            "untrained bash" => HeroCase(
                R.WithArmourTraining([new UnitArmourTraining(A, ArmourTraining.Heavy, false)]), 2, 1, null, AttackMode.Bash, off: ItemFixtures.Shield),
            "strained bash" => HeroCase(HeavyShieldR, 0, 1, null, AttackMode.Bash, off: ItemFixtures.Shield),
            "weapon-untrained bash" => HeroCase(R.WithUntrainedUnits([A]), 2, 1, null, AttackMode.Bash, off: ItemFixtures.Shield),
            "opportunity bash" => HeroCase(R, 2, 1, null, AttackMode.Bash, off: ItemFixtures.Shield),
            _ => throw new ArgumentException($"No case {name}.", nameof(name)),
        };

        var plan = WeaponAttack.Plan(rules, Paid(rules, s, ability), A, rules.Ability(ability), mode ?? AttackMode.Melee, B, role: role);
        Assert.Equal(expected, plan.Verb?.Id);
        if (name == "strained bash")
        {
            // Lead's call 7: a Strained shield loses the verb only; W 10.1's attack disadvantage is for weapons.
            Assert.Equal(RollMode.Normal, plan.Setup.Mode);
            Assert.False(plan.Strained);
            Assert.True(plan.Spec.Trained);
        }

        // The own-turn preview has no role; the reaction previews are WeaponPreviewTests' (M1-16d-1 Task 11's
        // Opportunity_preview_equals_resolution, M1-16d-2 Task 9's Receive_preview_equals_resolution).
        if (role != AttackRole.Primary)
        {
            return;
        }

        var preview = AbilityUse.Preview(rules, s, A, ability, new UnitsTarget([B]), mode);
        Assert.Equal(CommandError.None, preview.Error);
        var attack = Assert.Single(preview.Targets).Attack;
        Assert.NotNull(attack);
        Assert.Equal(expected, attack.Verb);
    }

    [Fact]
    public void WeaponAttack_Plan_on_a_reaction_has_no_aim_and_no_topple()
    {
        // Critic 12: Aim is already off on a reaction through AimOf's own-turn read; here the hero is on its own turn,
        // so the plan's Aim and verb are off only through VerbOf's reaction input.
        var (aimRules, aimScene, ability, _) = HeroCase(AimRapier, 2, 1, "item.weapon.rapier", null);
        var paid = Paid(aimRules, aimScene, ability);
        var own = WeaponAttack.Plan(aimRules, paid, A, aimRules.Ability(ability), AttackMode.Melee, B);
        Assert.True(own.Aim);
        Assert.Equal(VerbIds.Aim, own.Verb?.Id);

        var aimed = WeaponAttack.Plan(aimRules, paid, A, aimRules.Ability(ability), AttackMode.Melee, B, role: AttackRole.Opportunity);
        Assert.False(aimed.Aim);
        Assert.Null(aimed.Verb);
        Assert.Equal(AttackRole.Opportunity, aimed.Role);

        var (rules, mace, _, _) = HeroCase(R, 2, 1, "item.weapon.mace", null);
        var toppled = WeaponAttack.Plan(rules, Paid(rules, mace, Attack), A, rules.Ability(Attack), AttackMode.Melee, B, role: AttackRole.Opportunity);
        Assert.Null(toppled.Verb);
    }

    // The hero (1) of Strength `str` at (0,0) holding `main`, the foe (2) at (distance, 0), in a fight; act.attack.
    private static (RulesContext, GameState, string, AttackMode?) HeroCase(
        RulesContext rules, int str, int distance, string? main, AttackMode? mode, string? off = null)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str), Foe(2, distance, 0)], 7);
        s = Arm(rules, s, A, main, off);
        return (rules, InFight(s, A, B), Attack, mode);
    }

    // The rapier's verb is Aim instead of Lunge: a melee weapon with verb.aim, which no M1 record is. M1-16e-1 Task 6: a
    // notable takes this base's block, and the edit would make its property ineligible: Courtier's Rapier holds Quick
    // Lunge, Lunge's signature, so it trades it for Converted (piercing).
    private static readonly RulesContext AimRapier = RulesContext.Create(
        ItemFixtures.RepositoryWith(("items/items.json", t =>
        {
            const string Lunge = "\"finesse\": true, \"reach\": 1, \"verb\": \"verb.lunge\"";
            const string QuickLunge = "\"prop.quick_lunge\"";
            Assert.Contains(Lunge, t, StringComparison.Ordinal);
            Assert.Contains(QuickLunge, t, StringComparison.Ordinal);
            return t.Replace(Lunge, "\"finesse\": true, \"reach\": 1, \"verb\": \"verb.aim\"", StringComparison.Ordinal)
                .Replace(QuickLunge, "\"prop.converted_piercing\"", StringComparison.Ordinal);
        })),
        pools: AbilityFixtures.PoolTable,
        items: [.. ItemFixtures.All, Wand]);

    // The hero (1, Dexterity 3) with a rapier at (0,0), the foe (2) at (3,0); the hero has moved two squares east to
    // (2,0), beside a foe it was not adjacent to at turn start: Lunge's facts are met (LungeTests).
    private static (RulesContext, GameState, string, AttackMode?) LungeCase()
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, dex: 3), Foe(2, 3, 0)], 7);
        s = InFight(Arm(R, s, A, "item.weapon.rapier"), A, B);
        foreach (var step in new[] { Direction.E, Direction.E })
        {
            var r = Engine.Apply(s, new MoveCommand(A, step), R);
            Assert.True(r.Ok, r.Error.ToString());
            s = r.State;
        }

        return (R, s, Attack, null);
    }

    // The hero (1) with a light handaxe in the main hand and a dagger in the off hand, the foe (2) at (1,0); the off-hand
    // trigger met (one action used, and it was the light Attack action, as in OffHandAttackTests); act.offhand.
    private static (RulesContext, GameState, string, AttackMode?) OffHandCase()
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, 2), Foe(2, 1, 0)], 7);
        s = InFight(Arm(R, s, A, "item.weapon.handaxe", "item.weapon.dagger"), A, B);
        s = s with
        {
            Units = [.. s.Units.Select(u => u.Id == A ? u with { Budget = u.Budget with { ActionsUsed = 1, LightAttackAction = 1 } } : u)],
        };
        return (R, s, "act.offhand", null);
    }

    // The monster (1) of `rank` and Strength 2 at (0,0) with MonsterStrike profiled on `item`, the hero (2) at (1,0).
    private static (RulesContext, GameState, string, AttackMode?) ProfileCase(string item, UnitRank rank)
    {
        var rules = Monsters.WithMonsterProfiles(
            [new MonsterAttackProfile(A, MonsterStrike.Id, 0, Monsters.FindItem(item), false, null)]);
        return (rules, MonsterScene(rank), MonsterStrike.Id, AttackMode.Melee);
    }

    // The standard monster (1) with NaturalBite profiled as a piercing bite of reach 1, the hero (2) at (1,0).
    private static (RulesContext, GameState, string, AttackMode?) NaturalCase()
    {
        var rules = Monsters.WithMonsterProfiles(
            [new MonsterAttackProfile(A, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 1))]);
        return (rules, MonsterScene(UnitRank.Standard), NaturalBite.Id, AttackMode.Melee);
    }

    private static GameState MonsterScene(UnitRank rank)
    {
        var monster = Foe(1, 0, 0) with
        {
            Rank = rank,
            Stats = Fixtures.EnemyStats with { Abilities = new Abilities(2, 0, 0, 0, 0, 0) },
            Abilities = [.. new[] { MonsterStrike.Id, NaturalBite.Id }.Order(StringComparer.Ordinal)],
        };
        return InFight(GameState.Create(Open, [monster, Hero(2, 1, 0)], 7), A, B);
    }

    // The paid state the preview reads, built as the preview builds it.
    private static GameState Paid(RulesContext rules, GameState s, string ability)
    {
        var target = new UnitsTarget([B]);
        var view = AbilityUse.View(rules, s, A, ability, target);
        var paid = Resolution.Pay(rules, view, A, rules.Ability(ability)).Next;
        return view.CombatActive ? paid : Resolution.CloseAttack(paid, A);
    }
}
