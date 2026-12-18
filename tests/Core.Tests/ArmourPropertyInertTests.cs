using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The inertness pins (M1-17d-1 Task 8; lead's calls 10, 14 and 15; critic B3 and live-props F3): every armour and shield
/// property record 17d-1 ships that is not live yet holds no outcome until its live PR, and each pin names that PR and a
/// positive control showing the channel it will feed does bite. Spiked Boss, Heavy Push and Driving on a shield go live
/// with the bash (M1-17d-2); Forewarned, Ghost Step, Low Stance, Raise, Hailguard and Shadowed with M1-17f; Unbowed,
/// Adamant and Double Ring with M1-17g. Where no M1 path reaches a record cheaply, a source scan stands in for the
/// outcome pin. The live ones (Fitted, Muffled, element-proof, Quickdraw on a shield) are pinned by outcome-change tests
/// elsewhere (ArmourCostsTests, ArmourProofTests, QuickdrawTests).
/// <para>
/// Fixtures: <see cref="Rules"/> is the repository content plus the fixture items, <c>test.averb.dis</c> (a condition
/// giving disadvantage on attacks against its holder, as <see cref="ArmourVerbTests"/>) and the fixture notable
/// <see cref="DrivingShield"/> (a common shield holding <c>prop.driving</c>).
/// </para>
/// </summary>
public class ArmourPropertyInertTests
{
    private const string AttacksAgainstDis = "test.averb.dis";
    private const string DrivingShield = "item.shield.test_driving_shield";
    private const string Longsword = "item.weapon.longsword";
    private const string Longbow = "item.weapon.longbow";
    private const string Gatebreaker = "item.weapon.gatebreaker";
    private const string IronwoodVest = "item.armour.ironwood_vest";
    private const string HailstruckShield = "item.shield.hailstruck_shield";
    private const string WicketShield = "item.shield.wicket_shield";
    private const string KneeguardMail = "item.armour.kneeguard_mail";
    private const string BoarHideCoat = "item.armour.boar_hide_coat";
    private const string Hide = "item.armour.hide";
    private const string Shove = "act.shove";

    private static readonly RulesContext Rules = RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
            .. PropertyFixtures.Notable(DrivingShield, ItemFixtures.Shield, "common", "prop.driving"),
            WeaponFixtures.EffectsEdit([Def(AttacksAgainstDis, "condition", Roll("attacksAgainst", "disadvantage"))]),
        ]),
        pools: AbilityFixtures.PoolTable,
        items: [.. ItemFixtures.All]);

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private static ItemDefinition Record(string id) =>
        Rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    private static AttackPlan Plan(GameState s, AttackRole? role = null) =>
        WeaponAttack.Plan(Rules, s, H, Rules.Ability(WeaponFixtures.Attack), AttackMode.Melee, F, role: role);

    // --- Outcome pins (M1-17f) ---

    // pin: passes at HEAD behaviourally; positive control named (the attacksAgainst channel bites); M1-17f flips it into
    // an outcome-change test.
    [Fact]
    public void Forewarned_is_inert_until_M1_17f()
    {
        // As ArmourVerbTests' Supple pin: H a party hero at Str 2 with a longsword (not Strained); F an enemy at (1,0) in
        // the Ironwood Vest (Adamant, Forewarned), in a fight before F's first turn (H holds the turn): Forewarned's window.
        var s = GameState.Create(
            GridMap.Parse("......", "......", "......"),
            [WeaponFixtures.Hero(1, 0, 0, str: 2), WeaponFixtures.ToughFoe(2, 1, 0) with { Abilities = [WeaponFixtures.Attack] }],
            7);
        s = WeaponFixtures.Arm(Rules, s, H, Longsword);
        s = ItemFixtures.Seed(Rules, s, (IronwoodVest, new ArmourSlot(F), 1)).State;
        s = WeaponFixtures.InFight(s, H, F);
        Assert.Contains(Record(IronwoodVest).Properties, p => p == "prop.forewarned");

        Assert.Equal(RollMode.Normal, Plan(s, AttackRole.Opportunity).Setup.Mode);

        // The control: attacks against F with disadvantage do bite.
        var marked = Effects.Apply(s, AttacksAgainstDis, F, new EffectSource(F));
        Assert.Equal(RollMode.Disadvantage, Plan(marked, AttackRole.Opportunity).Setup.Mode);
    }

    // pin: passes at HEAD behaviourally; positive control named (the attacksAgainst channel bites on the same shot);
    // M1-17f flips it into an outcome-change test.
    [Fact]
    public void Hailguard_is_inert_until_M1_17f()
    {
        // As AimTests' scene: H a party hero at Dex 3 with a longbow at (0,1); F an enemy three squares away at (3,1),
        // holding Hailstruck Shield (Hailguard, Spiked Boss) in set A's off hand and nothing in the main hand.
        var s = GameState.Create(
            GridMap.Parse("..........", "..........", ".........."),
            [WeaponFixtures.Hero(1, 0, 1, dex: 3), WeaponFixtures.ToughFoe(2, 3, 1)],
            7);
        s = WeaponFixtures.Arm(Rules, s, H, Longbow);
        s = WeaponFixtures.Arm(Rules, s, F, null, HailstruckShield);
        s = WeaponFixtures.InFight(s, H, F);
        var shield = s.Items.Single(i => i.Record == HailstruckShield);
        Assert.Equal(new WeaponSetSlot(F, WeaponSetId.A, Hand.Off), shield.Location);
        Assert.Equal(1, ItemPools.Current(Rules, s, shield, "prop.hailguard"));

        Assert.Equal(RollMode.Normal, Plan(s).Setup.Mode);
        Assert.Equal(1, ItemPools.Current(Rules, s, s.Items.Single(i => i.Record == HailstruckShield), "prop.hailguard"));

        // The control: attacks against F with disadvantage do bite on the same longbow shot.
        var marked = Effects.Apply(s, AttacksAgainstDis, F, new EffectSource(F));
        Assert.Equal(RollMode.Disadvantage, Plan(marked).Setup.Mode);
    }

    // pin: passes at HEAD behaviourally; positive control named (E3 in plain hide, the Sure-Footed family without Low
    // Stance, is pushed the same on the same seed); M1-17f flips it into an outcome-change test.
    // As built: seed 3, the first seed (from 1) on which P1's Shove succeeds against E3 in the Boar-Hide Coat; E3 goes
    // from (2,3) to (2,4).
    [Fact]
    public void Low_Stance_is_inert_until_M1_17f()
    {
        var p1 = new UnitId(1);
        var e3 = new UnitId(3);
        var shove = new UseAbilityCommand(p1, Shove, new UnitsTarget([e3]));

        // ShoveGrappleTests' scene: P1 (party) at (2,2), E3 (enemy) at (2,3) wearing `armour`, in a fight, P1 first.
        GameState Scene(ulong seed, string armour)
        {
            var s = GameState.Create(
                GridMap.Parse(".......", ".......", ".......", ".......", "......."),
                [
                    Fixtures.U(1, 2, 2) with { Abilities = [Shove] },
                    new Unit(e3, new GridPos(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Abilities = [Shove] },
                ],
                seed,
                hero: p1);
            s = ItemFixtures.Seed(Rules, s, (armour, new ArmourSlot(e3), 1)).State;
            return AbilityFixtures.InCombat(s, 1, 3);
        }

        static bool Won(StepResult r) => r.Ok && r.Events.OfType<SkillContested>().Single().Success;

        ulong seed = 0;
        StepResult coat = default!;
        for (ulong x = 1; x < 2000; x++)
        {
            var r = Engine.Apply(Scene(x, BoarHideCoat), shove, Rules);
            Assert.True(r.Ok, r.Error.ToString());
            if (Won(r))
            {
                (seed, coat) = (x, r);
                break;
            }
        }

        Assert.Equal(3UL, seed);
        Assert.Contains(Record(BoarHideCoat).Properties, p => p == "prop.low_stance");
        Assert.Equal(new GridPos(2, 4), coat.State.FindUnit(e3)!.Pos);

        // The control: plain hide on the same seed. Whatever Sure-Footed does at HEAD, Low Stance adds nothing.
        var hide = Engine.Apply(Scene(seed, Hide), shove, Rules);
        Assert.True(Won(hide));
        Assert.Equal(hide.State.FindUnit(e3)!.Pos, coat.State.FindUnit(e3)!.Pos);
        Assert.Equal(hide.Events.OfType<ForcedMoved>().ToArray(), coat.Events.OfType<ForcedMoved>().ToArray());
        Assert.Equal(hide.Events.OfType<SkillContested>().ToArray(), coat.Events.OfType<SkillContested>().ToArray());
    }

    // --- Outcome pin (M1-17g) ---

    // pin: passes at HEAD behaviourally; positive control named (the Gear step ran); M1-17g flips it into an
    // outcome-change test.
    [Fact]
    public void Unbowed_is_inert_until_M1_17g()
    {
        // W a party unit at Str 1 (chain mail's threshold, so not Strained) wearing the Kneeguard Mail (Unbowed).
        var w = Fixtures.Hero;
        var hero = Fixtures.Stats with { Abilities = Fixtures.Stats.Abilities.With(Ability.Strength, 1) };
        var s = GameState.Create(
            GridMap.Parse("....."),
            [
                new Unit(w, new GridPos(0, 0), Faction.Party, [], hero, Fixtures.FullHp),
                new Unit(new UnitId(3), new GridPos(4, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            7,
            hero: w);
        s = ItemFixtures.Seed(Rules, s, (KneeguardMail, new ArmourSlot(w), 1)).State;
        Assert.Contains(Record(KneeguardMail).Properties, p => p == "prop.unbowed");

        // TriggerAction enters at Blocks and skips only the contest, so nothing is drawn and the Gear step runs.
        var (events, _, outcome, ran) = Conditions.Run(
            Rules, s, new ConditionApplication("cond.prone", w, new EffectSource(new UnitId(3)), ConditionEntry.TriggerAction));
        Assert.Contains(PipelineStep.Gear, ran);
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.DoesNotContain(events, e => e is ConditionResisted);
    }

    // --- The source scan (no reader until the live PR) ---

    public static TheoryData<string, string> Unread => new()
    {
        { "prop.forewarned", "M1-17f" },
        { "prop.ghost_step", "M1-17f" },
        { "prop.low_stance", "M1-17f" },
        { "prop.raise", "M1-17f" },
        { "prop.hailguard", "M1-17f" },
        { "prop.shadowed", "M1-17f" },
        { "prop.unbowed", "M1-17g" },
        { "prop.adamant", "M1-17g" },
        { "prop.double_ring", "M1-17g" },
    };

    // pin: passes at HEAD behaviourally; positive control named (The_source_scan_finds_the_live_readers); the named live
    // PR flips it into an outcome-change test. The scan stands in for an outcome pin where no M1 path reaches the record
    // cheaply (Ghost Step, Raise, Shadowed, Adamant, Double Ring); for the others it backs the outcome pins above. A text
    // scan, as ArchitectureTests' armour-verb scan: a reader that builds the id from parts escapes it.
    [Theory]
    [MemberData(nameof(Unread))]
    public void Gear_records_have_no_reader_until_their_live_PR(string id, string livePr)
    {
        Assert.StartsWith("M1-17", livePr, StringComparison.Ordinal);
        var record = Rules.FindProperty(id) ?? throw new ArgumentException($"No property {id}.", nameof(id));
        Assert.Equal("hook." + id, record.Hook);

        // AR171Checks names prop.adamant (and prop.fitted) in SrdProperties and AdaptedProperties: a static check, not a
        // reader.
        Assert.DoesNotContain(SourcesNaming(id), f => f != "Core/Validation/Checks/AR171Checks.cs");

        // The hook id appears only in the PropertyHooks table.
        Assert.Equal(["Core/Items/PropertyDefinition.cs"], SourcesNaming(record.Hook!));
    }

    [Fact]
    public void The_source_scan_finds_the_live_readers()
    {
        // The scan's positive controls: Fitted and Muffled are live through PropertyRules' ids (Armour.Threshold and
        // Armour.ClatterOf), and AR171Checks names Adamant.
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.fitted"));
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.muffled"));
        Assert.Contains("Core/Validation/Checks/AR171Checks.cs", SourcesNaming("prop.adamant"));
    }

    // The src files (*.cs, skipping bin and obj, as ArchitectureTests' scans) that contain the quoted `id`.
    private static List<string> SourcesNaming(string id)
    {
        var root = Path.Combine(RepoRoot.Find(), "src");
        var sep = Path.DirectorySeparatorChar;
        string quoted = "\"" + id + "\"";
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal)
                && !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f).Contains(quoted, StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    // --- The bash properties (M1-17d-2; critic B3) ---

    public static TheoryData<string> BashShields => new() { WicketShield, HailstruckShield, DrivingShield };

    // pin: passes at HEAD behaviourally; positive control named (Gatebreaker's Heavy Push is live on a weapon); M1-17d-2
    // flips it into an outcome-change test.
    [Theory]
    [MemberData(nameof(BashShields))]
    public void The_bash_properties_are_inert_until_M1_17d_2(string shield)
    {
        Assert.Equal(ItemCategory.Shield, Record(shield).Category);

        // A hero holding only the shield in set A's off hand: no bash, so the opportunity pick falls to the unarmed strike,
        // as OpportunityWeaponTests.An_empty_hand_picks_the_unarmed_strike.
        var alone = GameState.Create(GridMap.Parse(".......", ".......", "......."), [WeaponFixtures.Hero(1, 0, 0)], 7);
        var s = WeaponFixtures.Arm(Rules, alone, H, null, shield);
        var pick = WeaponAttack.OpportunityWeapon(Rules, s, H, 1)!.Value;
        Assert.Equal((WeaponFixtures.Attack, AttackMode.Unarmed), (pick.Ability.Id, pick.Mode));
        var (error, source) = WeaponAttack.Source(Rules, s, H, pick.Ability, pick.Mode, 1, loading: false);
        Assert.Equal(CommandError.None, error);
        Assert.Equal(AttackKind.Unarmed, source!.Kind);
        // M1-17d-2 Task 2: AttackMode.Bash exists; the OA pick stays unarmed until Task 6, which deletes this test.

        // The control: Heavy Push on a weapon (Gatebreaker) is live.
        Assert.Equal(2, WeaponAttack.PushSquaresFor(Rules, Record(Gatebreaker), Rules.FindVerb(VerbIds.Push)));
    }
}
