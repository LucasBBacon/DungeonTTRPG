using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16d-2 Task 4 (lead's calls 7 and 8; W 7.1 "with this weapon", W 8 :1009-1010): the Receive weapon pick,
/// <see cref="WeaponAttack.ReceiveWeapon"/>, and <see cref="WeaponAttack.GuardHand"/> under <see cref="WeaponAttack.GuardVerb"/>.
/// The Receive hand's own ability in <see cref="AttackMode.Melee"/>, of kind Melee or Reach, or the haft at distance 1;
/// never an improvised blow or the unarmed strike. The holder (1) stands alone at (0,0) with Strength 1 (the pike is
/// heavy; Strength 0 is Strained) unless a row says otherwise.
/// </summary>
public class ReceiveWeaponTests
{
    private static readonly UnitId H = new(1);

    private const string Pike = "item.weapon.pike";
    private const string Longsword = "item.weapon.longsword";
    private const string Dagger = "item.weapon.dagger";
    private const string DoorwardensPike = "item.weapon.doorwardens_pike";

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......");

    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity(), MonsterPike]);

    private static ItemDefinition Item(RulesContext rules, string id) =>
        rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    // The holder at (0,0) with Strength `str`, main and off as given in set `set` (A, the active set, by default).
    private static GameState Armed(
        RulesContext rules, string? main, string? off = null, int str = 1, WeaponSetId set = WeaponSetId.A) =>
        Arm(rules, GameState.Create(Open, [Hero(1, 0, 0, str: str)], 7), H, main, off, set);

    private static (string Id, AttackMode Mode)? Pick(RulesContext rules, GameState s, int distance) =>
        WeaponAttack.ReceiveWeapon(rules, s, H, distance) is { } w ? (w.Ability.Id, w.Mode) : null;

    private static AttackSource SourceOf(RulesContext rules, GameState s, int distance)
    {
        var w = WeaponAttack.ReceiveWeapon(rules, s, H, distance)!.Value;
        var (error, source) = WeaponAttack.Source(rules, s, H, w.Ability, w.Mode, distance, loading: false);
        Assert.Equal(CommandError.None, error);
        return source!;
    }

    [Fact]
    public void A_pike_receives_at_reach_2()
    {
        var s = Armed(R, Pike);
        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 2));
        Assert.Equal(AttackKind.Reach, SourceOf(R, s, 2).Kind);
    }

    [Fact]
    public void A_pike_receives_with_the_haft_at_1()
    {
        var s = Armed(R, Pike);
        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 1));
        var haft = SourceOf(R, s, 1);
        Assert.Equal((AttackKind.Improvised, true), (haft.Kind, haft.Haft));

        // Part 0 of the Receive's plan against a hostile at 1: the family's improvised 1d6, bludgeoning.
        var target = Arm(R, GameState.Create(Open, [Hero(1, 0, 0, str: 1), Foe(2, 1, 0)], 7), H, Pike);
        var plan = WeaponAttack.Plan(R, target, H, R.Ability(Attack), AttackMode.Melee, new UnitId(2), role: AttackRole.Receive);
        var part = plan.Parts[0];
        Assert.Equal((DamageType.Bludgeoning, 1, 6), (part.Type, part.Dice, part.Sides));
    }

    [Fact]
    public void A_haftless_pike_has_no_Receive_at_1()
    {
        var rules = HaftlessPikeRules();
        var s = Armed(rules, Pike);
        Assert.Null(Pick(rules, s, 1));
        Assert.Equal((Attack, AttackMode.Improvised), WeaponAttack.OpportunityWeapon(rules, s, H, 1) is { } w ? (w.Ability.Id, w.Mode) : default);

        // The control: at 2 the haftless pike still Receives with its reach.
        Assert.Equal((Attack, AttackMode.Melee), Pick(rules, s, 2));
    }

    [Fact]
    public void Short_Grip_is_the_Receive_pick_at_1()
    {
        // M1-16e-2 Task 9 (owner answer 25; lead's call 17): the pick keeps its ability and input, act.attack in Melee, and
        // its source at 1 is the thrust, not the haft: the pike's 1d10 piercing from 1 to its reach, at one disadvantage.
        var rules = SignatureFixtures.RulesWith([AbilityFixtures.Opportunity()]);
        var s = Armed(rules, SignatureFixtures.ShortGripPike);
        Assert.False(Weapons.IsStrained(rules, s, H, Item(rules, SignatureFixtures.ShortGripPike)));
        Assert.Equal((Attack, AttackMode.Melee), Pick(rules, s, 1));
        var thrust = SourceOf(rules, s, 1);
        Assert.Equal((AttackKind.Melee, false, true), (thrust.Kind, thrust.Haft, thrust.ShortGrip));
        Assert.Equal((1, 10, DamageType.Piercing, 1, 2), (thrust.Die.Count, thrust.Die.Sides, thrust.Type, thrust.MinRange, thrust.MaxRange));

        // The Receive plan against a hostile at 1: part 0 is the pike's die, rolled at disadvantage.
        var target = Arm(rules, GameState.Create(Open, [Hero(1, 0, 0, str: 1), Foe(2, 1, 0)], 7), H, SignatureFixtures.ShortGripPike);
        var plan = WeaponAttack.Plan(rules, target, H, rules.Ability(Attack), AttackMode.Melee, new UnitId(2), role: AttackRole.Receive);
        var part = plan.Parts[0];
        Assert.Equal((DamageType.Piercing, 1, 10), (part.Type, part.Dice, part.Sides));
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);

        // At 2 the reach, as for a plain pike.
        Assert.Equal((Attack, AttackMode.Melee), Pick(rules, s, 2));
        Assert.Equal((AttackKind.Reach, false), SourceOf(rules, s, 2) is var reach ? (reach.Kind, reach.ShortGrip) : default);
    }

    [Fact]
    public void A_Long_Haft_pike_receives_at_3()
    {
        // M1-16e-1 Task 7 (lead's call 17): Doorwarden's Pike reaches 3 through Weapons.Reach(rules, item), so it Receives
        // there with its own ability and its reach; the haft still answers at 1.
        var s = Armed(R, DoorwardensPike);
        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 3));
        Assert.Equal(AttackKind.Reach, SourceOf(R, s, 3).Kind);
        Assert.Equal(AttackKind.Reach, SourceOf(R, s, 2).Kind);
        var haft = SourceOf(R, s, 1);
        Assert.Equal((AttackKind.Improvised, true), (haft.Kind, haft.Haft));
        Assert.Null(Pick(R, s, 4));
    }

    [Fact]
    public void No_Receive_weapon_at_3()
    {
        Assert.Equal(3, R.Weapons.ReachMax);
        var s = Armed(R, Pike);
        Assert.Null(Pick(R, s, 3));
        Assert.Null(Pick(R, s, 0));
        Assert.Null(Pick(R, s, 4));
    }

    [Theory]
    [InlineData("a longsword")]
    [InlineData("an untrained pike")]
    [InlineData("a Strained pike")]
    [InlineData("a minion holder")]
    [InlineData("a pike in the spare set")]
    [InlineData("a monster with a pike profile")]
    public void No_Receive_weapon_for(string row)
    {
        // Positive control: the plain pike holder Receives at 1 and 2.
        var plain = Armed(R, Pike);
        Assert.NotNull(Pick(R, plain, 1));
        Assert.NotNull(Pick(R, plain, 2));

        var (rules, s) = row switch
        {
            "a longsword" => (R, Armed(R, Longsword)),
            "an untrained pike" => (R.WithUntrainedUnits([H]), plain),
            "a Strained pike" => (R, Armed(R, Pike, str: 0)),
            "a minion holder" => (R, Edit(plain, u => u with { Rank = UnitRank.Minion })),
            "a pike in the spare set" => (R, Arm(R, Armed(R, Longsword), H, Pike, set: WeaponSetId.B)),
            "a monster with a pike profile" => (
                R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null)]),
                Edit(plain, u => u with { Faction = Faction.Enemy, Abilities = [MonsterPikeId] })),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };
        if (row == "a Strained pike")
        {
            Assert.True(Weapons.IsStrained(rules, s, H, Item(rules, Pike)));
        }

        Assert.Null(Pick(rules, s, 1));
        Assert.Null(Pick(rules, s, 2));
        Assert.Null(WeaponAttack.GuardHand(rules, s, H, VerbIds.Receive));

        // Each still threatens: the zone is the opportunity weapon's (W 10.1/10.2: verbs off, attacks on).
        Assert.NotNull(WeaponAttack.OpportunityWeapon(rules, s, H, 1));
    }

    [Fact]
    public void Receive_weapon_implies_the_zone()
    {
        var states = new (RulesContext Rules, GameState State)[]
        {
            (R, Armed(R, Pike)),
            (HaftlessPikeRules(), Armed(HaftlessPikeRules(), Pike)),
            (R, Armed(R, Longsword)),
            (R, Armed(R, null, Dagger)),
            (R, Armed(R, null)),
            (R, Armed(R, Pike, str: 0)),

            // M1-17d-2 (pin: passes at HEAD; control OpportunityWeaponTests.A_trained_shield_picks_the_bash_at_1): a
            // shield bash is an opportunity weapon, never a Receive weapon, so `some` stays 3.
            (R, Armed(R, null, ItemFixtures.Shield)),
            (R, Armed(R, "item.weapon.sling", ItemFixtures.Shield)),
        };
        int some = 0;
        foreach (var (rules, s) in states)
        {
            for (int d = 1; d <= 3; d++)
            {
                if (WeaponAttack.ReceiveWeapon(rules, s, H, d) is not null)
                {
                    some++;
                    Assert.NotNull(WeaponAttack.OpportunityWeapon(rules, s, H, d));
                }
            }
        }

        Assert.Equal(3, some);
    }

    [Fact]
    public void A_shield_never_Receives()
    {
        // M1-17d-2: the shield bash is never a Receive weapon (W 7.1 "with this weapon"). Pin: passes at HEAD; control
        // OpportunityWeaponTests.A_trained_shield_picks_the_bash_at_1.
        var s = Armed(R, null, ItemFixtures.Shield);
        for (int d = 1; d <= 3; d++)
        {
            Assert.Null(Pick(R, s, d));
        }
    }

    [Fact]
    public void GuardVerb_matches_GuardHand()
    {
        const string Rapier = "item.weapon.rapier";

        // Parry rows unchanged: a longsword (verb.parry) in either hand, a rapier (no Parry), nothing.
        Assert.Equal(VerbIds.Parry, WeaponAttack.GuardVerb(R, Armed(R, Longsword, str: 2), H, VerbIds.Parry)?.Id);
        Assert.Equal(Hand.Main, WeaponAttack.GuardHand(R, Armed(R, Longsword, str: 2), H, VerbIds.Parry));
        Assert.Null(WeaponAttack.GuardVerb(R, Armed(R, Rapier), H, VerbIds.Parry));
        Assert.Null(WeaponAttack.GuardVerb(R, Armed(R, null), H, VerbIds.Parry));

        var states = new[]
        {
            Armed(R, Pike), Armed(R, Pike, str: 0), Armed(R, Longsword, str: 2), Armed(R, Dagger, Longsword, str: 2),
            Armed(R, Rapier), Armed(R, null), Armed(R, Longsword, set: WeaponSetId.B),
        };
        foreach (var s in states)
        {
            foreach (var verb in new[] { VerbIds.Parry, VerbIds.Receive, VerbIds.Nick, "verb.unknown" })
            {
                var hand = WeaponAttack.GuardHand(R, s, H, verb);
                var found = WeaponAttack.GuardVerb(R, s, H, verb);
                Assert.Equal(hand is null, found is null);
                if (found is not null)
                {
                    Assert.Equal(verb, found.Id);
                }
            }
        }

        // An off-hand longsword guards from the off hand.
        Assert.Equal(Hand.Off, WeaponAttack.GuardHand(R, Armed(R, Dagger, Longsword, str: 2), H, VerbIds.Parry));

        // The same throws: an unknown unit is an ArgumentException.
        Assert.Throws<ArgumentException>(() => WeaponAttack.GuardHand(R, Armed(R, Pike), new UnitId(9), VerbIds.Receive));
        Assert.Throws<ArgumentException>(() => WeaponAttack.GuardVerb(R, Armed(R, Pike), new UnitId(9), VerbIds.Receive));
    }

    private static GameState Edit(GameState s, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(H)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }
}
