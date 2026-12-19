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
/// positive control showing the channel it will feed does bite. Forewarned and Ghost Step went live in M1-17f-2 Task 2,
/// inside the roll-mode cap (Forewarned_gives_disadvantage_until_the_first_turn; ForewarnedTests, RollModeCapTests);
/// Hailguard went live in M1-17f-2 Task 4, in the cap's charges tier (Hailguard_gives_a_ranged_shot_disadvantage;
/// HailguardTests). Every M1-17f record is live; Double Ring went live in M1-17g-1 Task 3, as Ringed's signature at the gear step
/// (RingedTests), and Unbowed in M1-17g-1 Task 4, at the gear step with its automatic policy
/// (Unbowed_stops_Prone_and_spends_a_charge; UnbowedTests). Raise and Shadowed went live in M1-17f-1 (RaiseTests,
/// ShadowedTests); their grants are read through their records (The_gear_grants_are_read_through_their_records). Low
/// Stance went live in M1-17f-1 too, read through <c>Armour.SignatureOn</c> (Low_Stance_stops_the_Shove_push). Where no M1 path reaches a record cheaply, a
/// source scan stands in for the outcome pin. The live ones (Fitted, Muffled, element-proof, Quickdraw on a shield; Spiked
/// Boss, Heavy Push and Driving on a shield, M1-17d-2) are pinned by outcome-change tests elsewhere (ArmourCostsTests,
/// ArmourProofTests, QuickdrawTests, ShieldBashPropertyTests). Adamant went live in M1-17g-2
/// (Adamant_turns_a_crit_into_a_hit_and_spends_a_charge; AdamantTests): no gear record is inert.
/// <para>
/// Fixtures: <see cref="Rules"/> is the repository content plus the fixture items and <c>test.averb.dis</c> (a condition
/// giving disadvantage on attacks against its holder, as <see cref="ArmourVerbTests"/>).
/// </para>
/// </summary>
public class ArmourPropertyInertTests
{
    private const string AttacksAgainstDis = "test.averb.dis";
    private const string Longsword = "item.weapon.longsword";
    private const string Longbow = "item.weapon.longbow";
    private const string IronwoodVest = "item.armour.ironwood_vest";
    private const string HailstruckShield = "item.shield.hailstruck_shield";
    private const string KneeguardMail = "item.armour.kneeguard_mail";
    private const string BoarHideCoat = "item.armour.boar_hide_coat";
    private const string Hide = "item.armour.hide";
    private const string Shove = "act.shove";

    private static readonly RulesContext Rules = RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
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

    // Flipped (M1-17f-2 Task 2; was Forewarned_is_inert_until_M1_17f): Forewarned is live inside the roll-mode cap, so a
    // primary attack on F before its first turn has disadvantage. The discriminating controls are in the same fact: F
    // holding the turn (its window closed), and plain hide (no Forewarned) in the same slot.
    [Fact]
    public void Forewarned_gives_disadvantage_until_the_first_turn()
    {
        // As ArmourVerbTests' Supple scene: H a party hero at Str 2 with a longsword (not Strained); F an enemy at (1,0) in
        // the Ironwood Vest (Adamant, Forewarned), in slot 1 (H holds the turn): Forewarned's window is open.
        GameState Scene(string armour, params UnitId[] order)
        {
            var s = GameState.Create(
                GridMap.Parse("......", "......", "......"),
                [WeaponFixtures.Hero(1, 0, 0, str: 2), WeaponFixtures.ToughFoe(2, 1, 0) with { Abilities = [WeaponFixtures.Attack] }],
                7);
            s = WeaponFixtures.Arm(Rules, s, H, Longsword);
            s = ItemFixtures.Seed(Rules, s, (armour, new ArmourSlot(F), 1)).State;
            return WeaponFixtures.InFight(s, order);
        }

        Assert.Contains(Record(IronwoodVest).Properties, p => p == "prop.forewarned");

        var plan = Plan(Scene(IronwoodVest, H, F), AttackRole.Primary);
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        Assert.Equal(PropertyRules.ForewarnedId, plan.Gear?.Id);

        // The controls: F holds the turn (slot 0); plain hide in slot 1.
        Assert.Equal(RollMode.Normal, Plan(Scene(IronwoodVest, F, H), AttackRole.Primary).Setup.Mode);
        Assert.Equal(RollMode.Normal, Plan(Scene(Hide, H, F), AttackRole.Primary).Setup.Mode);
    }

    // Flipped (M1-17f-2 Task 4; was Hailguard_is_inert_until_M1_17f): Hailguard is live inside the roll-mode cap's charges
    // tier, so a ranged shot by a non-minion at F has disadvantage and spends one shield charge on resolution. The
    // discriminating controls are in the same fact: a minion archer (the nonMinion filter), and a base already at
    // Disadvantage (lead's call 3: Hailguard changes nothing, so it is not spent).
    [Fact]
    public void Hailguard_gives_a_ranged_shot_disadvantage()
    {
        // As AimTests' scene: H a party hero at Dex 3 with a longbow at (0,1); F an enemy three squares away at (3,1),
        // holding Hailstruck Shield (Hailguard, Spiked Boss) in set A's off hand and nothing in the main hand; F in slot 1,
        // wearing nothing (no Forewarned).
        GameState Scene(Func<Unit, Unit>? h = null)
        {
            var hero = WeaponFixtures.Hero(1, 0, 1, dex: 3);
            var s = GameState.Create(
                GridMap.Parse("..........", "..........", ".........."),
                [h is null ? hero : h(hero), WeaponFixtures.ToughFoe(2, 3, 1)],
                7);
            s = WeaponFixtures.Arm(Rules, s, H, Longbow);
            s = WeaponFixtures.Arm(Rules, s, F, null, HailstruckShield);
            return WeaponFixtures.InFight(s, H, F);
        }

        static int? Pool(GameState s) =>
            ItemPools.Current(Rules, s, s.Items.Single(i => i.Record == HailstruckShield), PropertyRules.HailguardId);

        StepResult Shoot(GameState s)
        {
            var r = Engine.Apply(s, WeaponFixtures.Command(H, F), Rules);
            Assert.True(r.Ok, r.Error.ToString());
            return r;
        }

        var s = Scene();
        var shield = s.Items.Single(i => i.Record == HailstruckShield);
        Assert.Equal(new WeaponSetSlot(F, WeaponSetId.A, Hand.Off), shield.Location);
        Assert.Equal(1, Pool(s));

        var plan = Plan(s);
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        Assert.Equal(new GearMode(PropertyRules.HailguardId, shield.Id, RollMode.Normal), plan.Gear);
        Assert.Equal(1, Pool(s));

        var r = Shoot(s);
        Assert.Equal([new ItemChargeSpent(F, shield.Id, PropertyRules.HailguardId)], r.Events.OfType<ItemChargeSpent>().ToArray());
        Assert.Equal(0, Pool(r.State));

        // The controls: a minion archer (filtered), and a base already at Disadvantage (not spent).
        var minion = Shoot(Scene(u => u with { Rank = UnitRank.Minion }));
        Assert.Equal(RollMode.Normal, minion.Events.OfType<AttackDeclared>().Single().RollMode);
        Assert.Equal(1, Pool(minion.State));

        var marked = Effects.Apply(s, AttacksAgainstDis, F, new EffectSource(F));
        var markedPlan = Plan(marked);
        Assert.Equal(RollMode.Disadvantage, markedPlan.Setup.Mode);
        Assert.Null(markedPlan.Gear);
        var markedShot = Shoot(marked);
        Assert.Empty(markedShot.Events.OfType<ItemChargeSpent>());
        Assert.Equal(1, Pool(markedShot.State));
    }

    // Flipped (M1-17f-1 Task 7; was Low_Stance_is_inert_until_M1_17f): Low Stance is live, so a Shove that beats the coat
    // wearer pushes it nowhere (lead's call 19). The discriminating control is plain hide: Sure-Footed is on for both
    // (M1-17f-1 Task 6), so both Shoves roll with disadvantage and Low Stance is the only difference.
    // As built: seed 9, the first seed (from 1) on which P1's Shove, rolled with disadvantage, succeeds against E3 in the
    // Boar-Hide Coat; E3 stays at (2,3). Against plain hide the first winning seed is also searched, and E3 goes to (2,4).
    [Fact]
    public void Low_Stance_stops_the_Shove_push()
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

        (ulong Seed, StepResult Result) FirstWin(string armour)
        {
            for (ulong x = 1; x < 2000; x++)
            {
                var r = Engine.Apply(Scene(x, armour), shove, Rules);
                Assert.True(r.Ok, r.Error.ToString());
                if (Won(r))
                {
                    return (x, r);
                }
            }

            return (0, default!);
        }

        // The coat: the Shove rolls (with Sure-Footed's disadvantage) and wins, and E3 stays where it stood.
        var (seed, coat) = FirstWin(BoarHideCoat);
        Assert.NotEqual(0UL, seed);
        Assert.Contains(Record(BoarHideCoat).Properties, p => p == "prop.low_stance");
        var coatContest = coat.Events.OfType<SkillContested>().Single();
        Assert.True(coatContest.Success);
        Assert.Equal(RollMode.Disadvantage, coatContest.Mode);
        Assert.Equal(new GridPos(2, 3), coat.State.FindUnit(e3)!.Pos);
        Assert.DoesNotContain(coat.Events, e => e is ForcedMoved);

        // The discriminating control: plain hide (Sure-Footed without Low Stance), its first winning seed searched from 1.
        var (hideSeed, hide) = FirstWin(Hide);
        Assert.NotEqual(0UL, hideSeed);
        Assert.Equal(RollMode.Disadvantage, hide.Events.OfType<SkillContested>().Single().Mode);
        Assert.Equal(new GridPos(2, 4), hide.State.FindUnit(e3)!.Pos);
        Assert.Single(hide.Events.OfType<ForcedMoved>());

        // The plan read AbilityUse.Opens makes: none against the coat, one against plain hide.
        Assert.Null(Resolution.ForcedPlanOf(Rules, Scene(seed, BoarHideCoat), p1, Rules.Ability(Shove), e3));
        Assert.NotNull(Resolution.ForcedPlanOf(Rules, Scene(hideSeed, Hide), p1, Rules.Ability(Shove), e3));
    }

    // --- Unbowed is live (M1-17g-1 Task 4) ---

    // Flipped in M1-17g-1 Task 4 (was Unbowed_is_inert_until_M1_17g): Unbowed stops the Prone at the gear step and
    // spends one charge; its scene is unchanged.
    [Fact]
    public void Unbowed_stops_Prone_and_spends_a_charge()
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
        int mail = s.NextItemId;
        s = ItemFixtures.Seed(Rules, s, (KneeguardMail, new ArmourSlot(w), 1)).State;
        Assert.Contains(Record(KneeguardMail).Properties, p => p == PropertyRules.UnbowedId);

        // TriggerAction enters at Blocks and skips only the contest, so nothing is drawn and the Gear step runs.
        var app = new ConditionApplication(Conditions.ProneId, w, new EffectSource(new UnitId(3)), ConditionEntry.TriggerAction);
        var (events, next, outcome, ran) = Conditions.Run(Rules, s, app);
        Assert.Contains(PipelineStep.Gear, ran);
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.Reason));
        Assert.Equal(
            new GameEvent[]
            {
                new ItemChargeSpent(w, mail, PropertyRules.UnbowedId),
                new ArmourVerbFired(w, PropertyRules.UnbowedId, Conditions.ProneId),
                new ConditionResisted(Conditions.ProneId, w, new EffectSource(new UnitId(3)), ConditionResistReason.ArmourVerb),
            },
            events.ToArray());
        Assert.Equal(0, ItemPools.Current(Rules, next, Inventory.Find(next, mail)!, PropertyRules.UnbowedId));

        // Band 1 holds one use: a second Prone lands.
        Assert.Equal(ConditionOutcomeKind.Applied, Conditions.Run(Rules, next, app).Outcome.Kind);
    }

    // --- Adamant is live (M1-17g-2 Task 2) ---

    // The 17g-1 flip analogue: Adamant turns a natural 20 into a normal hit and spends one charge. The discriminating
    // controls are in the same fact: plain hide (no Adamant) and a minion attacker (OQ3 (b)), each doubled on the same
    // seed.
    [Fact]
    public void Adamant_turns_a_crit_into_a_hit_and_spends_a_charge()
    {
        // H a party hero at Str 2 with a longsword; F an enemy at (1,0) in `armour`, Guarded (+50 AC: a hit is a natural
        // 20), in round 2 (Forewarned closed, so H rolls at Normal).
        GameState Scene(ulong seed, string armour, bool minion = false)
        {
            var hero = WeaponFixtures.Hero(1, 0, 0, str: 2);
            var s = GameState.Create(
                GridMap.Parse("....."), [minion ? hero with { Rank = UnitRank.Minion } : hero, WeaponFixtures.ToughFoe(2, 1, 0)], seed);
            s = WeaponFixtures.Give(WeaponFixtures.Arm(Rules, s, H, Longsword), F, AbilityFixtures.Guarded);
            s = ItemFixtures.Seed(Rules, s, (armour, new ArmourSlot(F), 1)).State;
            s = WeaponFixtures.InFight(s, H, F);
            return s with { Combat = s.Combat! with { Round = 2 } };
        }

        StepResult Strike(GameState s) => Engine.Apply(s, WeaponFixtures.Command(H, F, AttackMode.Melee), Rules);

        ulong seed = WeaponFixtures.SeedWhere(x => Scene(x, IronwoodVest), Strike, r => r.Ok && WeaponFixtures.Rolled(r).Hit);
        Assert.NotEqual(0UL, seed);
        var vested = Scene(seed, IronwoodVest);
        int vest = Inventory.At(vested, new ArmourSlot(F))!.Id;
        Assert.Equal(new CritGuard(vest, PropertyRules.AdamantId), Plan(vested).CritGuard);
        var r = Strike(vested);
        Assert.Equal(20, WeaponFixtures.Rolled(r).Roll.Kept);
        Assert.True(WeaponFixtures.Rolled(r) is { Hit: true, Crit: false });
        Assert.False(r.Events.OfType<DamageRolled>().Single().Roll.Crit);
        Assert.Equal([new ItemChargeSpent(F, vest, PropertyRules.AdamantId)], r.Events.OfType<ItemChargeSpent>().ToArray());
        Assert.Equal(0, ItemPools.Current(Rules, r.State, Inventory.Find(r.State, vest)!, PropertyRules.AdamantId));

        // Controls: plain hide, and a minion attacker against the vest, each doubled with nothing spent.
        foreach (var control in new[] { Strike(Scene(seed, Hide)), Strike(Scene(seed, IronwoodVest, minion: true)) })
        {
            Assert.Equal(20, WeaponFixtures.Rolled(control).Roll.Kept);
            Assert.True(WeaponFixtures.Rolled(control) is { Hit: true, Crit: true });
            Assert.True(control.Events.OfType<DamageRolled>().Single().Roll.Crit);
            Assert.Empty(control.Events.OfType<ItemChargeSpent>());
        }
    }

    // --- The source scan ---

    [Fact]
    public void The_source_scan_finds_the_live_readers()
    {
        // The scan's positive controls: Fitted and Muffled are live through PropertyRules' ids (Armour.Threshold and
        // Armour.ClatterOf), and AR171Checks names Adamant.
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.fitted"));
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.muffled"));
        Assert.Contains("Core/Validation/Checks/AR171Checks.cs", SourcesNaming("prop.adamant"));

        // M1-17f-2 Task 2: Forewarned and Ghost Step went live through PropertyRules' ids (Armour.GearRollMode and
        // Armour.GhostStepOn).
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.forewarned"));
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.ghost_step"));

        // M1-17f-2 Task 4: Hailguard went live through PropertyRules' id (Armour.HailguardOf and the spend in
        // Resolution.RecordAttackFacts).
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.hailguard"));

        // M1-17g-1 Task 3: Double Ring went live through PropertyRules' id (Armour.GearPreventionOf's Ringed key line).
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.double_ring"));

        // M1-17g-1 Task 4: Unbowed went live through PropertyRules' id (Armour.GearPreventionOf's Unbowed candidate).
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.unbowed"));

        // M1-17g-2 Task 2: Adamant went live through PropertyRules' id (Armour.CritDowngraders, read by Armour.CritGuardOf).
        Assert.Contains("Core/Items/PropertyRules.cs", SourcesNaming("prop.adamant"));
    }

    // M1-17f-1 Tasks 3 and 4: the positive control that replaces Raise's and Shadowed's Unread rows. Neither needs an id in
    // src: each grant is data, and ItemPools.GearGrants reads it through the shield's or the armour's record.
    [Fact]
    public void The_gear_grants_are_read_through_their_records()
    {
        var s = GameState.Create(
            GridMap.Parse("......"), [WeaponFixtures.Hero(1, 0, 0), WeaponFixtures.ToughFoe(2, 4, 0)], 7);
        s = WeaponFixtures.Arm(Rules, s, H, null, RaiseTests.TollTakers);
        int shield = s.Items.Single(i => i.Record == RaiseTests.TollTakers).Id;

        Assert.Equal([new GearGrant(RaiseTests.Raise, shield, "prop.raise")], ItemPools.GearGrants(Rules, s, H).ToArray());

        // M1-17f-1 Task 4: Shadowed, the armour source, likewise through the jerkin's record.
        s = ItemFixtures.Seed(Rules, s, ("item.armour.duskleather_jerkin", new ArmourSlot(F), 1)).State;
        int jerkin = s.Items.Single(i => i.Record == "item.armour.duskleather_jerkin").Id;
        Assert.Equal([new GearGrant(ShadowedTests.Shadowed, jerkin, "prop.shadowed")], ItemPools.GearGrants(Rules, s, F).ToArray());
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
}
