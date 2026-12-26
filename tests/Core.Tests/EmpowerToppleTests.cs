using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// Empower's Topple line (M1-20e Task 3; VG 6.6): the target's Fortitude save against Prone has disadvantage. It is one more
/// source of the save's roll mode, so an advantage cancels it, and the once-per-round limit of Topple stands.
/// </summary>
public class EmpowerToppleTests
{
    private const string Mace = "item.weapon.mace";
    private const string Hide = "item.armour.hide";
    private const string KneeguardMail = "item.armour.kneeguard_mail";
    private const string Fumbling = "test.empower.fumbling";
    private const string Shaky = "test.empower.shaky";
    private const string Steady = "test.empower.steady";
    private const string Rooted = "test.empower.rooted";

    private static readonly RulesContext Rules = RulesContext.Create(
        ItemFixtures.RepositoryWith(
            EffectsEdit(
            [
                ContestKit.Def(Fumbling, "trait", """{"target": "unit", "flag": "autoFail.fortitude"}"""),
                ContestKit.Def(Shaky, "trait", """{"target": "saveRoll", "rollMode": "disadvantage"}"""),
                ContestKit.Def(Steady, "trait", """{"target": "saveRoll", "rollMode": "advantage"}"""),
            ]),
            ClassRecordKit.Append(
                "conditions/conditions.json",
                $$$"""{"id": "{{{Rooted}}}", "polarity": "beneficial", "duration": [{"turns": 3}], "relations": [{"kind": "blocks", "target": {"condition": "cond.prone"}}]}"""),
            ConditionFixtures.EquivalenceRows(Rooted)),
        items: ItemFixtures.All);

    private static StepResult Strike(GameState s) => Use(Rules, s, H, F);

    // The foe in `armour` and with `effect` when given, `change` made last; the first seed on which the hit is plain.
    private static StepResult Hit(string? armour = null, string? effect = null, Func<GameState, GameState>? change = null)
    {
        GameState Make(ulong seed)
        {
            var s = Scene(seed, Vanguard(Empower), Mace) with { Combat = null };
            s = armour is null ? s : ItemFixtures.Seed(Rules, s, (armour, new ArmourSlot(F), 1)).State;
            s = effect is null ? s : Give(s, F, effect);
            return (change ?? (x => x))(InFight(s, H, F));
        }

        return Strike(Make(SeedWhere(Make, Strike, PlainHit)));
    }

    private static SaveRolled Saved(StepResult r) => Assert.Single(r.Events.OfType<SaveRolled>());

    [Fact]
    public void Empower_gives_the_save_disadvantage()
    {
        var asked = Hit();
        Assert.Equal(Empower, Offered(asked));
        var plain = Saved(Landed(Rules, asked)).Result;
        Assert.Equal(RollMode.Normal, plain.Roll.Mode);

        var r = Landed(Rules, asked, Empower);

        var save = Saved(r).Result;
        Assert.Equal((RollMode.Disadvantage, plain.Target, plain.Total - plain.Roll.Kept), (save.Roll.Mode, save.Target, save.Total - save.Roll.Kept));
        Assert.Equal(1, Left(r.State));
        Assert.Equal([new EmpowerApplied(H, F, "verb.topple")], r.Events.OfType<EmpowerApplied>());
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.Topple));
    }

    /// <summary>
    /// Offered where the line makes the save's roll worse: Sure-Footed armour's advantage becomes a normal roll. Not offered on a
    /// save that has disadvantage already or that fails unrolled, on a target that is Prone, toppled this round, or that Prone
    /// cannot take. Armour that will stop Prone for a charge (Unbowed) is no bar, since a failed save spends the charge.
    /// </summary>
    [Fact]
    public void Empower_is_offered_where_the_save_is_rolled_worse()
    {
        Assert.Equal(Empower, Offered(Hit(armour: Hide)));
        Assert.Equal(Empower, Offered(Hit(effect: Steady)));
        Assert.Equal(Empower, Offered(Hit(armour: KneeguardMail)));

        Assert.Null(Offered(Hit(effect: Shaky)));
        Assert.Null(Offered(Hit(effect: Fumbling)));
        Assert.Null(Offered(Hit(change: s => GameState.MarkRound(s, F, RoundKeys.Topple))));
        Assert.Null(Offered(Hit(change: s => Held(s, Conditions.ProneId))));
        Assert.Null(Offered(Hit(change: s => Held(s, Rooted))));
    }

    /// <summary>A target that falls rolls no save: no event, and the Technique stays spent (lead's call 14).</summary>
    [Fact]
    public void A_target_that_falls_is_not_toppled()
    {
        var r = Landed(Rules, Hit(change: s => s with { Units = s.Units.Replace(s.FindUnit(F)!, s.FindUnit(F)! with { Hp = 1 }) }), Empower);
        Assert.Null(r.State.FindUnit(F));
        Assert.Contains(Empower, Paid(r));
        Assert.Empty(r.Events.OfType<SaveRolled>());
        Assert.Empty(r.Events.OfType<EmpowerApplied>());
        Assert.Equal(1, Left(r.State));
    }

    private static GameState Held(GameState s, string condition) =>
        Conditions.Insert(Rules, s, condition, F, new EffectSource(F), Dungeon.Core.Conditions.ConditionInsert.None).Next;

    /// <summary>One source against another cancels (D-15): with Sure-Footed's advantage the save is a normal roll.</summary>
    [Fact]
    public void The_disadvantage_cancels_Sure_Footed()
    {
        var asked = Hit(armour: Hide);
        Assert.Equal(RollMode.Advantage, Saved(Landed(Rules, asked)).Result.Roll.Mode);
        Assert.Equal(RollMode.Normal, Saved(Landed(Rules, asked, Empower)).Result.Roll.Mode);
    }
}
