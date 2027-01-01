using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The weapon-attack fixtures shared by the M1-16b-2 tests (Tasks 10 to 19): rules on the repository content (so the
/// weapons are the real <c>item.weapon.*</c> records and the unit holds the real <c>act.attack</c>), with the fixture
/// effects of <see cref="EffectRecords"/> as the effects file; units; arming; and the use helpers.
/// </summary>
internal static class WeaponFixtures
{
    /// <summary>The derived Attack ability.</summary>
    public const string Attack = "act.attack";

    /// <summary>A main-hand focus (no M1 focus item exists): <see cref="Weapons.Held"/> reads null for it.</summary>
    public static readonly ItemDefinition Wand = ItemFixtures.Gear("item.test.wand", ItemCategory.Focus, EquipSlot.MainHand, 1);

    /// <summary>The id of <see cref="Keen"/>.</summary>
    public const string KeenId = "test.keen";

    /// <summary>The id of <see cref="Shaky"/>.</summary>
    public const string ShakyId = "test.shaky";

    /// <summary>The id of <see cref="Open"/>.</summary>
    public const string OpenId = "test.open";

    /// <summary><see cref="AbilityFixtures.Exposed"/>: armour class −50, so every attack hits but a natural 1.</summary>
    public static readonly string Exposed = ContestKit.Def(AbilityFixtures.Exposed, "condition", ContestKit.Add("armourClass", -50));

    /// <summary><see cref="AbilityFixtures.Guarded"/>: armour class +50, so every attack misses but a natural 20.</summary>
    public static readonly string Guarded = ContestKit.Def(AbilityFixtures.Guarded, "condition", ContestKit.Add("armourClass", 50));

    /// <summary><see cref="KeenId"/>: the holder's attack rolls have advantage.</summary>
    public static readonly string Keen = ContestKit.Def(KeenId, "condition", ContestKit.Roll("attackRoll", "advantage"));

    /// <summary><see cref="ShakyId"/>: the holder's attack rolls have disadvantage.</summary>
    public static readonly string Shaky = ContestKit.Def(ShakyId, "condition", ContestKit.Roll("attackRoll", "disadvantage"));

    /// <summary><see cref="OpenId"/>: attacks against the holder have advantage.</summary>
    public static readonly string Open = ContestKit.Def(OpenId, "condition", ContestKit.Roll("attacksAgainst", "advantage"));

    /// <summary>
    /// <see cref="AbilityFixtures.Clumsy"/>: reflex −50. An effect definition, not a condition record, so applying it
    /// raises <c>EffectApplied</c>, never <c>ConditionApplied</c>.
    /// </summary>
    public static readonly string Clumsy = ContestKit.Def(AbilityFixtures.Clumsy, "condition", ContestKit.Add("reflex", -50));

    /// <summary>The id of <see cref="Sturdy"/>.</summary>
    public const string SturdyId = "test.sturdy";

    /// <summary>The id of <see cref="Frail"/>.</summary>
    public const string FrailId = "test.frail";

    /// <summary><see cref="SturdyId"/>: Fortitude +50, so every Fortitude save passes (M1-16c-2 Task 6).</summary>
    public static readonly string Sturdy = ContestKit.Def(SturdyId, "condition", ContestKit.Add("fortitude", 50));

    /// <summary><see cref="FrailId"/>: Fortitude −50, so every Fortitude save fails (M1-16c-2 Task 6).</summary>
    public static readonly string Frail = ContestKit.Def(FrailId, "condition", ContestKit.Add("fortitude", -50));

    /// <summary>The id of <see cref="TraitMark"/>.</summary>
    public const string TraitMarkId = "test.trait_mark";

    /// <summary>
    /// <see cref="TraitMarkId"/>: a <c>trait</c>-kind mark with no modifier (M1-16d-2 Task 3), so an <c>onHit</c> charge
    /// applying it is not condition-applying and may fire on a reaction attack (VG 6.4 rule 5; lead's call 22).
    /// </summary>
    public static readonly string TraitMark = ContestKit.Def(TraitMarkId, "trait");

    /// <summary>The id of <see cref="OnHitFixture"/>.</summary>
    public const string OnHitId = "test.onhit";

    /// <summary>
    /// The fixture <c>onHit</c> ability (Task 8's shape): cost <c>onHit</c>, one use of <c>pool.fight</c>, one effect
    /// applying <see cref="AbilityFixtures.Clumsy"/> (held by <see cref="EffectRecords"/>). Register it through
    /// <see cref="RulesWith"/>.
    /// </summary>
    public static readonly AbilityDefinition OnHitFixture = new(
        AbilityFixtures.File, OnHitId, AbilityKind.Limited, new AbilityCost(CostKind.OnHit), new PoolUse("pool.fight", 1), null, null,
        [], [new AbilityEffect(AbilityFixtures.Clumsy)], null);

    /// <summary>The id of <see cref="TraitCharge"/>.</summary>
    public const string TraitChargeId = "test.onhit.trait";

    /// <summary>
    /// As <see cref="OnHitFixture"/>, applying <see cref="TraitMarkId"/> (a trait, not a condition): the off-turn charge a
    /// reaction attack may take (M1-16d-2 Task 3; lead's call 22). One use of <c>pool.fight</c> (refill fight).
    /// </summary>
    public static readonly AbilityDefinition TraitCharge = OnHitFixture with { Id = TraitChargeId, Effects = [new AbilityEffect(TraitMarkId)] };

    /// <summary>As <see cref="TraitCharge"/>, spending one use of <c>pool.turn</c> (refill turn; lead's call 29).</summary>
    public static readonly AbilityDefinition TurnCharge = TraitCharge with { Id = "test.onhit.turn", Pool = new PoolUse("pool.turn", 1) };

    /// <summary>
    /// A monster's item attack record (M1-16b-2 Task 18, lead's call 13): <c>weaponAttack</c>, cost <c>attack</c>, declares
    /// Strength. Usable only with a <see cref="MonsterAttackProfile"/> (<see cref="RulesContext.WithMonsterProfiles"/>).
    /// </summary>
    public static readonly AbilityDefinition MonsterStrike = MonsterAttack("test.monster.strike", Ability.Strength);

    /// <summary>The id of <see cref="MonsterPike"/>.</summary>
    public const string MonsterPikeId = "test.monster.pike";

    /// <summary>
    /// The pike soldier's at-will attack (M1-16d-1 owner answer 15): <see cref="MonsterStrike"/> under its own id, used with
    /// an item pike <see cref="MonsterAttackProfile"/>.
    /// </summary>
    public static readonly AbilityDefinition MonsterPike = MonsterStrike with { Id = MonsterPikeId };

    /// <summary>As <see cref="MonsterStrike"/>, declaring Dexterity.</summary>
    public static readonly AbilityDefinition MonsterShot = MonsterAttack("test.monster.shot", Ability.Dexterity);

    /// <summary>A natural attack record (ruling 1): <c>natural.test_bite</c>, no declared ability, so Strength.</summary>
    public static readonly AbilityDefinition NaturalBite = MonsterAttack("natural.test_bite", null);

    /// <summary>A natural attack record declaring Dexterity (owner answer 4: it still never takes Exploit).</summary>
    public static readonly AbilityDefinition NaturalDexBite = MonsterAttack("natural.test_dex_bite", Ability.Dexterity);

    /// <summary>The id of <see cref="PushOne"/>.</summary>
    public const string PushOneId = "test.wa.push1";

    /// <summary>The id of <see cref="PushThree"/>.</summary>
    public const string PushThreeId = "test.wa.push3";

    /// <summary>
    /// A weapon attack record with the record's own forced movement (M1-16c-2 Task 7): shaped as <see cref="MonsterStrike"/>
    /// (no declared ability, so a hero makes it with the held weapon), pushing the target 1 square, not verb-sourced.
    /// Register it through <see cref="RulesWith"/>.
    /// </summary>
    public static readonly AbilityDefinition PushOne = MonsterAttack(PushOneId, null) with
    {
        ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false)],
    };

    /// <summary>The id of <see cref="PushTwo"/>.</summary>
    public const string PushTwoId = "test.wa.push2";

    /// <summary>
    /// As <see cref="PushOne"/>, pushing 2 squares (M1-16e-2 Task 3): with Heavy Push's 2-square verb part the sum, 4, is
    /// cut to 3 from the last part, so the verb part keeps 1 and contributes.
    /// </summary>
    public static readonly AbilityDefinition PushTwo = MonsterAttack(PushTwoId, null) with
    {
        ForcedMovement = [new ForcedPart(ForcedKind.Push, 2, false)],
    };

    /// <summary>As <see cref="PushOne"/>, pushing 3 squares: the cut to 3 leaves no room for a verb part.</summary>
    public static readonly AbilityDefinition PushThree = MonsterAttack(PushThreeId, null) with
    {
        ForcedMovement = [new ForcedPart(ForcedKind.Push, 3, false)],
    };

    // The repository's action ids (act.attack among them), ordinal: what a Hero holds.
    private static readonly ImmutableArray<string> ActionIds =
        [.. ItemFixtures.Repository().All<AbilityDefinition>().Select(a => a.Id)
            .Where(id => id.StartsWith("act.", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

    /// <summary>
    /// The fixture effect records, then <paramref name="extraEffects"/>. <see cref="ItemFixtures.Repository"/> replaces
    /// the whole effects file, so every fixture effect a weapon test applies must be in this list.
    /// </summary>
    public static string[] EffectRecords(params string[] extraEffects) =>
        [Exposed, Guarded, Keen, Shaky, Open, Clumsy, Sturdy, Frail, TraitMark, .. extraEffects];

    /// <summary>
    /// The repository content with <see cref="EffectRecords"/> as its effects file, <see cref="AbilityFixtures.PoolTable"/>,
    /// and <see cref="ItemFixtures.All"/> and <see cref="Wand"/> as fixture items.
    /// </summary>
    public static RulesContext Rules(params string[] extraEffects) =>
        RulesContext.Create(
            ItemFixtures.Repository([.. EffectRecords(extraEffects)]),
            pools: AbilityFixtures.PoolTable,
            items: [.. ItemFixtures.All, Wand]);

    /// <summary>
    /// As <see cref="Rules"/>, with <paramref name="extra"/> abilities, on <paramref name="content"/> when given (else
    /// the repository with <see cref="EffectRecords"/>).
    /// </summary>
    public static RulesContext RulesWith(ImmutableArray<AbilityDefinition> extra, ContentSet? content = null) =>
        RulesContext.Create(
            content ?? ItemFixtures.Repository([.. EffectRecords()]),
            pools: AbilityFixtures.PoolTable,
            abilities: extra,
            items: [.. ItemFixtures.All, Wand]);

    /// <summary>
    /// As <see cref="Rules"/>, with the pike's family stripped of <c>haftStrike</c>: a <c>minReach</c> 2 weapon with no
    /// haft strike, which no M1 record is (the <see cref="CommandError.TooClose"/> fixture).
    /// </summary>
    public static RulesContext HaftlessPikeRules(params string[] extraEffects) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith(HaftlessPikeEdit, EffectsEdit(extraEffects)),
            pools: AbilityFixtures.PoolTable,
            items: [.. ItemFixtures.All, Wand]);

    /// <summary>
    /// As <see cref="HaftlessPikeRules"/>, with <paramref name="extra"/> abilities and the further content
    /// <paramref name="edits"/> (M1-16d-1: the pike soldier's haftless profile).
    /// </summary>
    public static RulesContext HaftlessPikeRulesWith(
        ImmutableArray<AbilityDefinition> extra, params (string File, Func<string, string> Edit)[] edits) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith([HaftlessPikeEdit, EffectsEdit([]), .. edits]),
            pools: AbilityFixtures.PoolTable,
            abilities: extra,
            items: [.. ItemFixtures.All, Wand]);

    /// <summary>
    /// As <see cref="Rules"/>, with the pike made finesse (M1-16d-2 lead's call 25): a Receive weapon a Dexterity wielder
    /// can Exploit with, which no M1 record is. The loader makes no finesse check, and W 21.1 rule 13 compares only
    /// families of one verb (the pike's is the only <c>verb.receive</c> family).
    /// </summary>
    public static RulesContext FinessePikeRules(params string[] extraEffects) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith(FinessePikeEdit, EffectsEdit(extraEffects)),
            pools: AbilityFixtures.PoolTable,
            items: [.. ItemFixtures.All, Wand]);

    /// <summary>
    /// As <see cref="FinessePikeRules"/>, with <paramref name="extra"/> abilities and the further content
    /// <paramref name="edits"/>.
    /// </summary>
    public static RulesContext FinessePikeRulesWith(
        ImmutableArray<AbilityDefinition> extra, params (string File, Func<string, string> Edit)[] edits) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith([FinessePikeEdit, EffectsEdit([]), .. edits]),
            pools: AbilityFixtures.PoolTable,
            abilities: extra,
            items: [.. ItemFixtures.All, Wand]);

    // The pike made finesse.
    private static (string, Func<string, string>) FinessePikeEdit =>
        ("items/items.json", t => t.Replace(
            "\"hands\": \"twoHanded\", \"reach\": 2, \"minReach\": 2, \"verb\": \"verb.receive\"",
            "\"hands\": \"twoHanded\", \"finesse\": true, \"reach\": 2, \"minReach\": 2, \"verb\": \"verb.receive\"",
            StringComparison.Ordinal));

    // The pike's family stripped of haftStrike.
    private static (string, Func<string, string>) HaftlessPikeEdit =>
        ("items/families.json", t => t.Replace(
            "\"improvised\": {\"dice\": [\"1d6\"], \"haftStrike\": true}", "\"improvised\": {\"dice\": [\"1d6\"]}"));

    /// <summary>
    /// As <see cref="Rules"/>, with the rapier given a thrown range of 5: a thrown, finesse, non-light weapon, which no M1
    /// record is (WA-54).
    /// </summary>
    public static RulesContext ThrownRapierRules(params string[] extraEffects) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith(
                ("items/items.json", t => t.Replace(
                    "\"finesse\": true, \"reach\": 1, \"verb\": \"verb.lunge\"",
                    "\"finesse\": true, \"reach\": 1, \"thrown\": {\"range\": 5}, \"verb\": \"verb.lunge\"")),
                EffectsEdit(extraEffects)),
            pools: AbilityFixtures.PoolTable,
            items: [.. ItemFixtures.All, Wand]);

    /// <summary>A common spear notable holding Long Haft (<see cref="LongHaftSpearRules"/>), which no M1 record is.</summary>
    public const string LongHaftSpear = "item.weapon.test_long_spear";

    /// <summary>
    /// As <see cref="Rules"/>, with <see cref="LongHaftSpear"/> (M1-16e-1 Task 7): a <c>minReach</c> 1 weapon whose
    /// Long Haft raises its reach to 2.
    /// </summary>
    public static RulesContext LongHaftSpearRules(params string[] extraEffects) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith(
            [
                .. PropertyFixtures.Notable(LongHaftSpear, "item.weapon.spear", "common", "prop.long_haft"),
                EffectsEdit(extraEffects),
            ]),
            pools: AbilityFixtures.PoolTable,
            items: [.. ItemFixtures.All, Wand]);

    /// <summary>
    /// A party unit with stats from <see cref="ContestKit.Block"/> (Strength <paramref name="str"/>, Dexterity
    /// <paramref name="dex"/>, the rest 0), full HP, holding <c>act.attack</c> and every other <c>act.*</c> record.
    /// </summary>
    public static Unit Hero(int id, int x, int y, int str = 0, int dex = 0, int level = 1) =>
        new(new UnitId(id), new GridPos(x, y), Faction.Party, [], ContestKit.Block(new Abilities(str, dex, 0, 0, 0, 0), level),
            Fixtures.FullHp)
        { Abilities = ActionIds };

    /// <summary>An enemy on <see cref="Fixtures.EnemyStats"/> with table HP 60, holding nothing: it outlasts several hits.</summary>
    public static Unit ToughFoe(int id, int x, int y) =>
        new(new UnitId(id), new GridPos(x, y), Faction.Enemy, [], Fixtures.EnemyStats with { TableHp = 60 }, 60);

    /// <summary><paramref name="s"/> with <paramref name="effect"/> applied to <paramref name="unit"/>, from itself.</summary>
    public static GameState Give(GameState s, UnitId unit, string effect) =>
        Effects.Effects.Apply(s, effect, unit, new EffectSource(unit));

    /// <summary>
    /// The first seed from 1 on whose state (<paramref name="make"/>) the step <paramref name="act"/> gives a result that
    /// is <paramref name="wanted"/> (the <c>SeedWhere</c> pattern of <c>AskMeTests</c>, judged on the step itself).
    /// </summary>
    public static ulong SeedWhere(Func<ulong, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool> wanted)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            if (wanted(act(make(seed))))
            {
                return seed;
            }
        }

        throw new InvalidOperationException("No seed from 1 to 1999 gives the wanted step; the scene, or a rule it rests on, has changed.");
    }

    /// <summary>The one attack roll of <paramref name="r"/>.</summary>
    public static AttackResult Rolled(StepResult r) => r.Events.OfType<AttackRolled>().Single().Result;

    /// <summary>Whether <paramref name="r"/> was accepted and its one attack roll hit without a crit.</summary>
    public static bool PlainHit(StepResult r) => r.Ok && Rolled(r) is { Hit: true, Crit: false };

    /// <summary>Whether <paramref name="r"/> was accepted and its one attack roll missed.</summary>
    public static bool Missed(StepResult r) => r.Ok && !Rolled(r).Hit;

    /// <summary>The event types of <paramref name="r"/>, in order.</summary>
    public static Type[] Types(StepResult r) => r.Events.Select(e => e.GetType()).ToArray();

    /// <summary>An enemy on <see cref="Fixtures.EnemyStats"/> (table HP 12), holding nothing.</summary>
    public static Unit Foe(int id, int x, int y) =>
        new(new UnitId(id), new GridPos(x, y), Faction.Enemy, [], Fixtures.EnemyStats, 12);

    /// <summary>
    /// <paramref name="s"/> with <paramref name="main"/> in <paramref name="unit"/>'s main hand and <paramref name="off"/>
    /// in its off hand of <paramref name="set"/> (each when given), seeded through <see cref="ItemFixtures.Seed"/>.
    /// </summary>
    public static GameState Arm(
        RulesContext rules, GameState s, UnitId unit, string? main, string? off = null, WeaponSetId set = WeaponSetId.A)
    {
        var items = new List<(string, ItemLocation, int)>();
        if (main is not null)
        {
            items.Add((main, new WeaponSetSlot(unit, set, Hand.Main), 1));
        }

        if (off is not null)
        {
            items.Add((off, new WeaponSetSlot(unit, set, Hand.Off), 1));
        }

        return ItemFixtures.Seed(rules, s, [.. items]).State;
    }

    /// <summary><paramref name="s"/> in a new fight in <paramref name="order"/> (<see cref="ItemFixtures.Fight"/>).</summary>
    public static GameState InFight(GameState s, params UnitId[] order) => ItemFixtures.Fight(s, order);

    /// <summary>The command <paramref name="user"/> attacking <paramref name="target"/> with <c>act.attack</c>.</summary>
    public static UseAbilityCommand Command(UnitId user, UnitId target, AttackMode? mode = null) =>
        new(user, Attack, new UnitsTarget([target]), mode);

    /// <summary><see cref="Command"/> through <see cref="Engine.Apply(GameState, Command, RulesContext)"/>.</summary>
    public static StepResult Use(RulesContext rules, GameState s, UnitId user, UnitId target, AttackMode? mode = null) =>
        Engine.Apply(s, Command(user, target, mode), rules);

    /// <summary>
    /// Asserts <see cref="AbilityUse.CheckTarget"/> accepts the attack (validation only; <see cref="Use"/> resolves it).
    /// </summary>
    public static void Ok(RulesContext rules, GameState s, UnitId user, UnitId target, AttackMode? mode = null) =>
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(rules, s, user, Attack, new UnitsTarget([target]), mode));

    /// <summary>
    /// Asserts <paramref name="command"/> is refused with <paramref name="error"/> through
    /// <see cref="Engine.Apply(GameState, Command, RulesContext)"/>: no events, and the state unchanged.
    /// </summary>
    public static void AssertRefused(RulesContext rules, GameState s, UseAbilityCommand command, CommandError error)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.Equal(error, r.Error);
        Assert.Empty(r.Events);
        Assert.Same(s, r.State);
    }

    /// <summary>
    /// M1-16d-1 (Global Constraints, the OA test rules): <paramref name="unit"/> also holding the fixture opportunity
    /// attack <see cref="AbilityFixtures.OpportunityAttack"/> (policy always), its abilities kept ordinal-sorted. The rules
    /// must hold <see cref="AbilityFixtures.Opportunity"/>'s record.
    /// </summary>
    public static Unit Reacting(Unit unit) =>
        unit with { Abilities = [.. unit.Abilities.Append(AbilityFixtures.OpportunityAttack).Order(StringComparer.Ordinal)] };

    /// <summary><paramref name="s"/> with <paramref name="unit"/> made <see cref="Reacting(Unit)"/>.</summary>
    public static GameState Reacting(GameState s, UnitId unit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), Reacting(u)) };
    }

    /// <summary>
    /// <paramref name="mover"/>'s own step <paramref name="dir"/> through <see cref="Engine.Apply(GameState, Command, RulesContext)"/>,
    /// asserted accepted (an opportunity attack it provokes resolves inside it).
    /// </summary>
    public static StepResult Step(RulesContext rules, GameState s, UnitId mover, Direction dir)
    {
        var r = Engine.Apply(s, new MoveCommand(mover, dir), rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    /// <summary>The opportunity attack <paramref name="reactor"/> declared in <paramref name="r"/>.</summary>
    public static AttackDeclared Opportunity(StepResult r, UnitId reactor) =>
        Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Source == reactor && d.Role == AttackRole.Opportunity);

    // A single-target weaponAttack record of cost attack, as act.attack is, declaring `declared` when given.
    private static AbilityDefinition MonsterAttack(string id, Ability? declared) =>
        new(AbilityFixtures.File, id, AbilityKind.AtWill, new AbilityCost(CostKind.Attack), null,
            new TargetSpec(TargetShape.Single, 0, 1, 0, false), null, [], [], null,
            CombatOnly: true, WeaponAttack: true, DeclaredAbility: declared);

    /// <summary>
    /// The effects file as <see cref="EffectRecords"/> with <paramref name="extraEffects"/>, as an edit, so
    /// <see cref="ItemFixtures.RepositoryWith"/>'s changed-text check holds.
    /// </summary>
    internal static (string File, Func<string, string> Edit) EffectsEdit(string[] extraEffects) =>
        ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords(extraEffects)) + "]}");
}
