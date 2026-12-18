using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Sure-Footed (M1-17f-1 Task 6; AR 13.1, the Hide row; AR 8.1 rule 6, off the roll-mode cap; lead's calls 18 and 20):
/// while a wearer's <c>averb.sure_footed</c> is on (<see cref="Armour.VerbOn"/>: trained, not Strained, not a minion), a
/// Shove against it (<c>act.shove</c> or <c>act.shove_prone</c>) rolls with disadvantage (<c>Resolution.SkillSetup</c>,
/// <see cref="Armour.ShoveDisadvantage"/>), and Topple's save against falling Prone rolls with advantage
/// (<see cref="WeaponAttack.ToppleSave"/>, <see cref="Armour.SaveAdvantageAgainst"/>). The preview reads both. Repository
/// content. The Shove scene, as <c>ArmourPropertyInertTests</c>' Low Stance pin: P1 (party) at (2,2) holding Grapple and
/// both Shoves, E3 (enemy) at (2,3) wearing the named armour, in a fight, P1 first. The Topple scene, as
/// <see cref="ToppleTests"/>: the hero (1, Strength 2) at (0,1) with a mace, the tough foe (2) at (1,1), optionally in hide.
/// </summary>
public class SureFootedTests
{
    private const string Hide = "item.armour.hide";
    private const string Leather = "item.armour.leather";
    private const string Mace = "item.weapon.mace";
    private const string Shove = "act.shove";
    private const string ShoveProne = "act.shove_prone";
    private const string Grapple = "act.grapple";

    private static readonly RulesContext Rules = RulesContext.Create(Catalogue.Content);

    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private static GameState ShoveScene(RulesContext rules, string? armour, UnitRank rank = UnitRank.Standard)
    {
        var s = GameState.Create(
            GridMap.Parse(".......", ".......", ".......", ".......", "......."),
            [
                Fixtures.U(1, 2, 2) with { Abilities = [Grapple, Shove, ShoveProne] },
                new Unit(E3, new GridPos(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Rank = rank },
            ],
            7,
            hero: P1);
        if (armour is not null)
        {
            s = ItemFixtures.Seed(rules, s, (armour, new ArmourSlot(E3), 1)).State;
        }

        return AbilityFixtures.InCombat(s, 1, 3);
    }

    private static RollMode Rolled(RulesContext rules, GameState s, string ability)
    {
        var r = Engine.Apply(s, new UseAbilityCommand(P1, ability, new UnitsTarget([E3])), rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r.Events.OfType<SkillContested>().Single().Mode;
    }

    [Theory]
    [InlineData(Shove)]
    [InlineData(ShoveProne)]
    public void A_Shove_against_Sure_Footed_hide_has_disadvantage(string ability)
    {
        Assert.Equal(RollMode.Disadvantage, Rolled(Rules, ShoveScene(Rules, Hide), ability));

        // The control: leather's verb is Supple, not Sure-Footed.
        Assert.Equal(RollMode.Normal, Rolled(Rules, ShoveScene(Rules, Leather), ability));
    }

    public static TheoryData<ArmourVerbOff> Offs => new() { ArmourVerbOff.Untrained, ArmourVerbOff.Minion };

    [Theory]
    [MemberData(nameof(Offs))]
    public void Sure_Footed_off_gives_a_normal_Shove(ArmourVerbOff off)
    {
        var (rules, s) = off switch
        {
            ArmourVerbOff.Untrained => (
                Rules.WithArmourTraining([new UnitArmourTraining(E3, ArmourTraining.Light, true)]), (GameState?)null),
            ArmourVerbOff.Minion => (Rules, ShoveScene(Rules, Hide, UnitRank.Minion)),
            _ => throw new ArgumentOutOfRangeException(nameof(off)),
        };
        var state = s ?? ShoveScene(rules, Hide);

        Assert.Equal(off, Armour.VerbStatus(rules, state, E3).Off);
        Assert.Equal(RollMode.Normal, Rolled(rules, state, Shove));
    }

    [Fact]
    public void Grapple_is_not_a_Shove()
    {
        var s = ShoveScene(Rules, Hide);
        Assert.True(Armour.VerbOn(Rules, s, E3, ArmourVerbIds.SureFooted));
        Assert.Equal(RollMode.Normal, Rolled(Rules, s, Grapple));
    }

    [Fact]
    public void The_shove_preview_reads_the_disadvantage()
    {
        var s = ShoveScene(Rules, Hide);
        var preview = AbilityUse.Preview(Rules, s, P1, Shove, new UnitsTarget([E3]));
        Assert.Equal(CommandError.None, preview.Error);
        var setup = Assert.Single(preview.Targets).Setup;
        Assert.NotNull(setup);
        Assert.Equal(RollMode.Disadvantage, setup!.Value.Mode);

        var r = Engine.Apply(s, new UseAbilityCommand(P1, Shove, new UnitsTarget([E3])), Rules);
        Assert.True(r.Ok, r.Error.ToString());
        var rolled = r.Events.OfType<SkillContested>().Single();
        Assert.Equal((setup.Value.Mode, setup.Value.Target), (rolled.Mode, rolled.Target));
    }

    // --- Topple's save against falling Prone ---

    // The hero with a mace and the tough foe, F in `armour` when given, in a fight on the hero's turn.
    private static GameState ToppleScene(ulong seed, string? armour)
    {
        var s = GameState.Create(
            GridMap.Parse("......", "......", "......"),
            [WeaponFixtures.Hero(1, 0, 1, str: 2), WeaponFixtures.ToughFoe(2, 1, 1)],
            seed);
        s = WeaponFixtures.Arm(Rules, s, H, Mace);
        if (armour is not null)
        {
            s = ItemFixtures.Seed(Rules, s, (armour, new ArmourSlot(F), 1)).State;
        }

        return WeaponFixtures.InFight(s, H, F);
    }

    private static ContestSetup? ToppleSaveOf(GameState s) =>
        WeaponAttack.ToppleSave(
            Rules, s, H, F, WeaponAttack.Plan(Rules, s, H, Rules.Ability(WeaponFixtures.Attack), AttackMode.Melee, F));

    private static bool SavedPlainHit(StepResult r) => WeaponFixtures.PlainHit(r) && r.Events.OfType<SaveRolled>().Any();

    [Theory]
    [InlineData(Hide, RollMode.Advantage)]
    [InlineData(null, RollMode.Normal)]
    public void Topple_save_against_falling_Prone_has_advantage(string? armour, RollMode expected)
    {
        GameState Make(ulong seed) => ToppleScene(seed, armour);
        ulong seed = WeaponFixtures.SeedWhere(Make, x => WeaponFixtures.Use(Rules, x, H, F), SavedPlainHit);
        Assert.NotEqual(0UL, seed);
        var s = Make(seed);
        var r = WeaponFixtures.Use(Rules, s, H, F);

        var save = r.Events.OfType<SaveRolled>().Single();
        Assert.Equal(F, save.Target);
        Assert.Equal(expected, save.Result.Roll.Mode);
        Assert.Equal(expected, ToppleSaveOf(s)!.Value.Mode);
    }

    [Fact]
    public void The_topple_preview_reads_the_save_advantage()
    {
        var s = ToppleScene(7, Hide);
        var verbs = AbilityUse.Preview(Rules, s, H, WeaponFixtures.Attack, new UnitsTarget([F])).Targets[0].Attack!.Verbs;
        var topple = verbs.Single(v => v.Verb == VerbIds.Topple);

        Assert.Equal(ToppleSaveOf(s), topple.Setup);
        Assert.Equal(RollMode.Advantage, topple.Setup!.Value.Mode);
    }
}
