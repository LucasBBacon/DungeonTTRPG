using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>M1-19c Task 6: <see cref="RunStart.Preview"/> (SK 4.6; CL 7.4), compared field by field, since its lists are arrays.</summary>
public class CreationPreviewTests
{
    private static readonly UnitId H = RunStart.HeroId;
    private static readonly RulesContext R = ClassFixtures.Rules;
    private static readonly HeroInputs Defaults = HeroCreation.Defaults(R, ClassFixtures.VanguardId);

    [Fact]
    public void The_default_Vanguards_preview()
    {
        var p = RunStart.Preview(R, Defaults);
        Assert.Equal((21, 8, 13), (p.MaxHp, p.Recovery, p.AbilityDifficulty));
        Assert.Equal("item.armour.chain_mail", p.Armour);
        Assert.Equal(
            [
                new KitSetLine(WeaponSetId.A, "item.weapon.warhammer", "item.shield.shield", 18, 5),
                new KitSetLine(WeaponSetId.B, "item.weapon.greataxe", null, 16, 5),
            ],
            p.Sets.ToArray());
        Assert.Equal([new KitBeltLine("item.potion.healing", 2)], p.Belt.ToArray());
        Assert.Equal((15, 2), (p.Coin, p.Supply));
    }

    /// <summary>A Strained arrangement shows its cost: speed 3, and the AC it keeps.</summary>
    [Fact]
    public void A_Strained_arrangement_previews_speed_3()
    {
        var p = RunStart.Preview(R, Defaults with { Array = new Abilities(-1, 3, 2, 0, 1, 1) });
        Assert.Equal([(18L, 3L), (16L, 3L)], p.Sets.Select(s => (s.ArmourClass, s.Speed)));
        Assert.Equal((21, 8, 9), (p.MaxHp, p.Recovery, p.AbilityDifficulty));
    }

    /// <summary>The preview is the run: every number again on a started state, with set B after the player's own swap command.</summary>
    [Fact]
    public void The_preview_equals_the_run_start_in_every_arrangement()
    {
        foreach (var array in HeroCreation.Arrangements(R.FindClass(ClassFixtures.VanguardId)!))
        {
            var hero = Defaults with { Array = array };
            var p = RunStart.Preview(R, hero);
            var a = ClassFixtures.Started(hero);
            var b = Engine.Apply(a, new SwapWeaponSetsCommand(H), R).State;
            Assert.Equal(
                (HitPoints.Max(R, a, H), HitPoints.Recovery(R, a, H), Effects.Number(R, a, H, "abilityDifficulty"), a.Coin, a.Supply),
                (p.MaxHp, p.Recovery, p.AbilityDifficulty, p.Coin, p.Supply));
            Assert.Equal(
                new[] { a, b }.Select(s => (Armour.VisibleAC(R, s, H), Effects.Number(R, s, H, "speed"))),
                p.Sets.Select(s => (s.ArmourClass, s.Speed)));
        }
    }

    [Fact]
    public void The_preview_reads_the_kit_and_the_tuning()
    {
        var rules = Rules([.. OtherKit(potions: 3), Swap(InventoryKind.File, "\"supplyStart\": 2", "\"supplyStart\": 1")]);
        var p = RunStart.Preview(rules, HeroCreation.Defaults(rules, ClassFixtures.OtherId));
        Assert.Equal("item.armour.leather", p.Armour);
        Assert.Equal(
            [
                new KitSetLine(WeaponSetId.A, "item.weapon.mace", null, 15, 6),
                new KitSetLine(WeaponSetId.B, "item.weapon.handaxe", "item.weapon.dagger", 15, 6),
            ],
            p.Sets.ToArray());
        Assert.Equal([new KitBeltLine("item.potion.healing", 3)], p.Belt.ToArray());
        Assert.Equal((15, 1), (p.Coin, p.Supply));
    }

    [Fact]
    public void Inputs_that_creation_refuses_have_no_preview() =>
        Assert.StartsWith(
            "The hero cannot be created: ",
            Assert.Throws<ArgumentException>(() => RunStart.Preview(R, Defaults with { Skills = [Skill.Lore] })).Message, StringComparison.Ordinal);
}
