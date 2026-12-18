using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// Gear grants (M1-17f-1 Task 2; lead's calls 3, 4 and 6, critic B2): a shield or armour property may grant a self
/// ability, paid from the item's pool. <see cref="ItemPools.GearGrants"/> lists the active set's off-hand shield's grants,
/// then the worn armour's; <see cref="ItemPools.GearGrantor"/> picks the instance that pays, whatever its pool holds, so a
/// spent pool is refused <see cref="CommandError.NoUsesLeft"/>, never free. Fixture content only: a shield notable holding
/// <see cref="BraceProperty"/> (<c>shieldMinor</c>) and a leather notable holding <see cref="CloakProperty"/>
/// (<c>armourMinor</c>), each with a fight pool of 1 granting a bonus-action self ability that applies
/// <c>cond.dodging</c>. The hooks are borrowed only to pass the loader; nothing keys on a fixture's hook.
/// </summary>
public class GearGrantTests
{
    private const string Brace = "ability.item.test_brace";
    private const string Cloak = "ability.item.test_cloak";
    private const string BraceProperty = "prop.test_brace";
    private const string CloakProperty = "prop.test_cloak";
    private const string BraceShield = "item.shield.test_brace";
    private const string CloakArmour = "item.armour.test_cloak";
    private const string Dodging = "cond.dodging";

    private static (string File, Func<string, string> Edit) Ability(string id) =>
        ("abilities/abilities.json", text => PropertyFixtures.InsertOrdinal(
            text,
            "id",
            id,
            $"{{\"id\": \"{id}\", \"kind\": \"limited\", \"cost\": \"bonus\", \"target\": {{\"shape\": \"self\"}}, \"effects\": [\"{Dodging}\"], \"combatOnly\": true}}"));

    private static readonly RulesContext Rules = RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
            Ability(Brace),
            Ability(Cloak),
            .. PropertyFixtures.Property(
                $"{{\"id\": \"{BraceProperty}\", \"table\": \"shieldMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"economy\"], "
                + "\"effectKinds\": [], \"eligible\": {\"shieldKinds\": [\"shield\"]}, \"pool\": {\"refill\": \"fight\", \"uses\": 1}, "
                + $"\"grants\": {{\"ability\": \"{Brace}\"}}, \"hook\": \"hook.prop.raise\"}}",
                "Test Brace"),
            .. PropertyFixtures.Property(
                $"{{\"id\": \"{CloakProperty}\", \"table\": \"armourMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"economy\"], "
                + "\"effectKinds\": [], \"eligible\": {\"armourCategories\": [\"light\"]}, \"pool\": {\"refill\": \"fight\", \"uses\": 1}, "
                + $"\"grants\": {{\"ability\": \"{Cloak}\"}}, \"hook\": \"hook.prop.shadowed\"}}",
                "Test Cloak"),
            .. PropertyFixtures.Notable(BraceShield, "item.shield.shield", "common", BraceProperty),
            .. PropertyFixtures.Notable(CloakArmour, "item.armour.leather", "common", CloakProperty),
        ]),
        pools: AbilityFixtures.PoolTable,
        items: [.. ItemFixtures.All]);

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    // H a party hero at (0,0); F an enemy far off at (4,0). `arm` places H's gear; then a fight, H first.
    private static GameState Scene(Func<GameState, GameState> arm, ImmutableArray<string>? extra = null)
    {
        var hero = WeaponFixtures.Hero(1, 0, 0);
        if (extra is { } more)
        {
            hero = hero with { Abilities = [.. hero.Abilities.Concat(more).Order(StringComparer.Ordinal)] };
        }

        var s = GameState.Create(GridMap.Parse("......", "......"), [hero, WeaponFixtures.ToughFoe(2, 4, 0)], 7);
        return WeaponFixtures.InFight(arm(s), H, F);
    }

    // The shield in set A's off hand and the cloak in the armour slot.
    private static GameState Both(GameState s) =>
        ItemFixtures.Seed(Rules, WeaponFixtures.Arm(Rules, s, H, null, BraceShield), (CloakArmour, new ArmourSlot(H), 1)).State;

    private static GameState ShieldOnly(GameState s) => WeaponFixtures.Arm(Rules, s, H, null, BraceShield);

    private static int Instance(GameState s, string record) => s.Items.Single(i => i.Record == record).Id;

    private static UseAbilityCommand Use(string ability) => new(H, ability, new SelfTarget());

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, Rules);

    private static GameState Ok(GameState s, Command c)
    {
        var r = Apply(s, c);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    // Refused at no cost: the same state (so the same digest, combat counter and tick) and no events.
    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var digest = StateDigest.Of(s);
        var r = Apply(s, c);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(r.State));
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Tick, r.State.Tick);
    }

    // --- The query ---

    [Fact]
    public void GearGrants_lists_the_active_shield_then_the_worn_armour()
    {
        var s = Scene(Both);

        Assert.Equal(
            [new GearGrant(Brace, Instance(s, BraceShield), BraceProperty), new GearGrant(Cloak, Instance(s, CloakArmour), CloakProperty)],
            ItemPools.GearGrants(Rules, s, H).ToArray());
    }

    [Fact]
    public void GearGrants_ignores_the_spare_set_and_the_main_hand()
    {
        Assert.Empty(ItemPools.GearGrants(Rules, Scene(s => WeaponFixtures.Arm(Rules, s, H, null, BraceShield, WeaponSetId.B)), H));
        Assert.Empty(ItemPools.GearGrants(Rules, Scene(s => WeaponFixtures.Arm(Rules, s, H, BraceShield)), H));

        // The control: the same shield in set A's off hand is listed.
        Assert.Single(ItemPools.GearGrants(Rules, Scene(ShieldOnly), H));
    }

    // A seam unit's gear has no instance (the 17d-2 lead's call 3 precedent), so nothing pays: no grant is listed.
    [Fact]
    public void GearGrants_is_empty_for_a_seam_unit()
    {
        var s = Scene(Both);
        var seam = Rules.WithMonsterArmour([new MonsterArmour(H, null, null, null)]);

        Assert.Empty(ItemPools.GearGrants(seam, s, H));
        Assert.Null(ItemPools.GearGrantor(seam, s, H, Brace));
    }

    // Lead's call 4: the grantor is the granting instance whatever its pool holds (not HeldPayer, which drops a spent item).
    [Fact]
    public void GearGrantor_returns_the_granting_instance_with_a_spent_pool()
    {
        var s = Scene(Both);
        int shield = Instance(s, BraceShield);
        s = ChargeFixtures.Spend(s, H, shield, BraceProperty);
        Assert.Equal(0, ItemPools.Current(Rules, s, Inventory.Find(s, shield)!, BraceProperty));

        Assert.Equal(shield, ItemPools.GearGrantor(Rules, s, H, Brace));
        Assert.Equal(Instance(s, CloakArmour), ItemPools.GearGrantor(Rules, s, H, Cloak));
        Assert.Null(ItemPools.GearGrantor(Rules, s, H, "act.dash"));
        Assert.Null(ItemPools.HeldPayer(Rules, s, H, WeaponSetId.A, BraceProperty));
    }

    // --- Use and pay ---

    [Fact]
    public void A_gear_grant_is_used_and_spends_its_charge()
    {
        var s = Scene(ShieldOnly);
        int shield = Instance(s, BraceShield);
        Assert.Equal(1, ItemPools.Current(Rules, s, Inventory.Find(s, shield)!, BraceProperty));

        var r = Apply(s, Use(Brace));

        Assert.True(r.Ok, r.Error.ToString());
        var events = r.Events.ToList();
        var paid = Assert.Single(r.Events.OfType<AbilityCostPaid>());
        Assert.True(paid.Charged.BonusUsed);
        var spent = Assert.Single(r.Events.OfType<ItemChargeSpent>());
        Assert.Equal(new ItemChargeSpent(H, shield, BraceProperty), spent);
        int used = events.FindIndex(e => e is AbilityUsed);
        Assert.Equal(new AbilityUsed(H, Brace), events[used]);
        Assert.Equal(used + 1, events.IndexOf(paid));
        Assert.Equal(used + 2, events.IndexOf(spent));
        Assert.IsType<TargetsLocked>(events[used + 3]);
        Assert.Equal(0, ItemPools.Current(Rules, r.State, Inventory.Find(r.State, shield)!, BraceProperty));
        Assert.True(Conditions.Has(Rules, r.State, H, Dodging));
    }

    // Review Focus 1: a spent gear grant is refused, never free.
    [Fact]
    public void A_spent_gear_grant_is_refused_NoUsesLeft()
    {
        var s = Ok(Scene(ShieldOnly), Use(Brace));
        s = Ok(s, new EndTurnCommand(H));
        s = Ok(s, new EndTurnCommand(F));
        Assert.True(s.Combat!.HoldsTurn(H));
        Assert.False(s.FindUnit(H)!.Budget.BonusUsed);

        AssertRefused(s, Use(Brace), CommandError.NoUsesLeft);
    }

    [Fact]
    public void An_ungranted_self_ability_is_refused_UnknownAbility()
    {
        var s = Scene(st => WeaponFixtures.Arm(Rules, st, H, null, BraceShield, WeaponSetId.B));

        AssertRefused(s, Use(Brace), CommandError.UnknownAbility);
        AssertRefused(s, Use(Cloak), CommandError.UnknownAbility);
    }

    // Lead's call 4 (critique grants-raise/F4): a held ability wins, so the unit pays it and the item is never charged.
    [Fact]
    public void A_held_ability_is_never_paid_from_a_gear_grant()
    {
        var s = Scene(ShieldOnly, [Brace]);
        int shield = Instance(s, BraceShield);
        s = ChargeFixtures.Spend(s, H, shield, BraceProperty);

        var r = Apply(s, Use(Brace));

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
        Assert.Equal(0, ItemPools.Current(Rules, r.State, Inventory.Find(r.State, shield)!, BraceProperty));
        Assert.True(Conditions.Has(Rules, r.State, H, Dodging));
    }
}
