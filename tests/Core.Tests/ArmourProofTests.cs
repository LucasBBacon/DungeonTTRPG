using System.Collections.Immutable;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Damage = Dungeon.Core.Damage.Damage;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// Element-proof armour at the damage ladder (M1-17d-1 Task 7; AR 14.3; lead's call 3; Review Focus 4 and 5): worn
/// armour holding a <c>prop.proof_*</c> record makes its wearer resistant to that element in <see cref="Ladder.StepFor"/>,
/// the one seam resolution (<see cref="Damage.Resolve"/>) and the preview (<see cref="Damage.DealtByPart"/>) share.
/// Proof is ORed with the ladder flags, so it counts once (SM 8.3); a weakness cancels it; immunity wins.
/// <para>
/// Fixtures: <see cref="ProofRules"/> is the repository content plus the fixture items, a fixture notable
/// <see cref="ProofMail"/> (chain mail, uncommon, <c>prop.proof_fire</c>; no M1 notable carries proof) and an effects file
/// holding a fire resistance trait, a fire weakness condition and a fire immunity trait (as <see cref="LadderTests"/>).
/// W is a party unit on 5 HP in a fight (so the out-of-combat floor does not stop it on 1); E is an enemy.
/// </para>
/// </summary>
public class ArmourProofTests
{
    private const string ProofMail = "item.armour.test_fireproof_mail";
    private const string ChainMail = ItemFixtures.ChainMail;
    private const string Longsword = ItemFixtures.Longsword;
    private const string ResistFire = "trait.resist-fire";
    private const string WeakFire = "cond.weak-fire";
    private const string ImmuneFire = "trait.immune-fire";

    private static readonly UnitId W = Fixtures.Hero;
    private static readonly UnitId E = new(3);

    private static readonly RulesContext ProofRules = RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
            .. PropertyFixtures.Notable(ProofMail, ChainMail, "uncommon", "prop.proof_fire"),
            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(
                ", ",
                Def(ResistFire, "trait", Flag("resistant.fire")),
                Def(WeakFire, "condition", Flag("weak.fire")),
                Def(ImmuneFire, "trait", Flag("immune.fire"))) + "]}"),
        ]),
        items: ItemFixtures.All);

    private static readonly DamagePart FirePart = new(DamageType.Fire, 0, 0, 7);

    private static readonly DamageRoll FireRoll = new([new PartRoll(FirePart, [], 7)], false);

    [Fact]
    public void The_fixture_notable_is_chain_mail_with_fire_proof()
    {
        var mail = Record(ProofMail);
        Assert.Equal(["prop.proof_fire"], mail.Properties.ToArray());
        Assert.Equal(new PropertyResist(DamageType.Fire), Assert.Single(Properties.Of(ProofRules, mail)).Resist);
    }

    [Fact]
    public void Fireproof_mail_resists_fire_only()
    {
        var s = State(Worn(ProofMail));
        Assert.Equal(LadderStep.Resistant, Ladder.StepFor(ProofRules, s, W, DamageType.Fire));
        Assert.Equal(LadderStep.Normal, Ladder.StepFor(ProofRules, s, W, DamageType.Cold));
        Assert.Equal(LadderStep.Normal, Ladder.StepFor(ProofRules, s, E, DamageType.Fire));   // per unit

        // pin: passes at HEAD (no proof worn); positive control: the Resistant row above.
        Assert.Equal(LadderStep.Normal, Ladder.StepFor(ProofRules, State(), W, DamageType.Fire));
        Assert.Equal(LadderStep.Normal, Ladder.StepFor(ProofRules, State(Worn(ChainMail)), W, DamageType.Fire));
    }

    [Theory]
    [InlineData(WeakFire, LadderStep.Normal, 9L)]          // a weakness cancels proof (SM 8.3)
    [InlineData(ImmuneFire, LadderStep.Immune, 0L)]        // immunity wins
    [InlineData(ResistFire, LadderStep.Resistant, 4L)]     // proof and a resistant trait count once: 4, not 2
    public void Proof_follows_the_SM_8_3_ladder(string effect, LadderStep step, long dealt)
    {
        var s = With(State(Worn(ProofMail)), effect);
        Assert.Equal(step, Ladder.StepFor(ProofRules, s, W, DamageType.Fire));
        Assert.Equal(dealt, Damage.DealtByPart(ProofRules, s, W, FirePart, 9));
    }

    [Fact]
    public void Proof_and_a_flag_resist_alike()
    {
        // The counted-once row's two halves deal what both together deal.
        Assert.Equal(4, Damage.DealtByPart(ProofRules, State(Worn(ProofMail)), W, FirePart, 9));
        Assert.Equal(4, Damage.DealtByPart(ProofRules, With(State(), ResistFire), W, FirePart, 9));
    }

    [Fact]
    public void An_untyped_part_ignores_proof()
    {
        // pin: passes at HEAD (an untyped part skips the ladder); positive control: Proof_changes_a_damage_outcome.
        Assert.Equal(7, Damage.DealtByPart(ProofRules, State(Worn(ProofMail)), W, DamagePart.UntypedFlat(7), 7));
    }

    [Theory]
    [InlineData("seam_worn", LadderStep.Resistant)]
    [InlineData("untrained_wearer", LadderStep.Resistant)]
    [InlineData("in_the_pack", LadderStep.Normal)]
    [InlineData("in_the_off_hand", LadderStep.Normal)]
    [InlineData("seam_natural", LadderStep.Normal)]
    public void A_seam_worn_proof_item_counts_and_training_does_not_matter(string row, LadderStep step)
    {
        // Review Focus 5; lead's call 12: proof reads the worn armour only (Armour.WornOf), from the inventory's armour
        // slot or the seam's MonsterArmour.Worn, and acts for an untrained wearer.
        var (rules, s, unit) = row switch
        {
            "seam_worn" => (ProofRules.WithMonsterArmour([new MonsterArmour(E, Record(ProofMail), null, null)]), State(), E),
            "untrained_wearer" => (
                ProofRules.WithArmourTraining([new UnitArmourTraining(W, ArmourTraining.None, false)]),
                State(Worn(ProofMail)),
                W),
            "in_the_pack" => (ProofRules, State((ProofMail, new PackSlot(W, 0))), W),
            "in_the_off_hand" => (ProofRules, State((ProofMail, new WeaponSetSlot(W, WeaponSetId.A, Hand.Off))), W),
            "seam_natural" => (ProofRules.WithMonsterArmour([new MonsterArmour(E, null, -2, null)]), State(), E),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "Not a row."),
        };
        Assert.Equal(step, Ladder.StepFor(rules, s, unit, DamageType.Fire));
    }

    [Fact]
    public void A_unit_not_in_the_state_is_not_proof()
    {
        // IsProofAgainst is false for an unknown unit; the ladder throws first, on its immunity read (Effects.Flag).
        Assert.False(Armour.IsProofAgainst(ProofRules, State(Worn(ProofMail)), new UnitId(9), DamageType.Fire));
        Assert.Throws<ArgumentException>(() => Ladder.StepFor(ProofRules, State(), new UnitId(9), DamageType.Fire));
    }

    [Fact]
    public void Proof_changes_a_damage_outcome()
    {
        // Outcome change: 7 fire downs an unarmoured W on 5 HP; in Fireproof mail it deals 3 and W stands on 2.
        // Resolution and the preview read one seam (Damage.StepFor; Preview and DamageFunction call it).
        var bare = Damage.Resolve(ProofRules, State(), W, FireRoll);
        Assert.Equal((7L, 0, true, (ClampReason?)null), (bare.Total, bare.HpAfter, bare.ReachedZero, bare.Clamp));
        Assert.Equal(7, Damage.DealtByPart(ProofRules, State(), W, FirePart, 7));

        var proof = Damage.Resolve(ProofRules, State(Worn(ProofMail)), W, FireRoll);
        Assert.Equal((3L, 2, false, (ClampReason?)null), (proof.Total, proof.HpAfter, proof.ReachedZero, proof.Clamp));
        Assert.Equal(LadderStep.Resistant, Assert.Single(proof.Parts).Step);
        Assert.Equal(3, Damage.DealtByPart(ProofRules, State(Worn(ProofMail)), W, FirePart, 7));
    }

    [Fact]
    public void A_bad_armour_slot_throws_on_a_typed_damage_read()
    {
        // Review Focus 4: Ladder.StepFor now reads Armour.WornOf, so a non-armour record in the armour slot throws on
        // every typed damage read, as it already does on AC and speed. An untyped part never reaches the ladder.
        var s = State(Worn(Longsword));
        var thrown = Assert.Throws<InvalidOperationException>(() => Ladder.StepFor(ProofRules, s, W, DamageType.Fire));
        Assert.Contains(Longsword, thrown.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => Damage.Resolve(ProofRules, s, W, FireRoll));
        Assert.Equal(7, Damage.DealtByPart(ProofRules, s, W, DamagePart.UntypedFlat(7), 7));
    }

    // --- Helpers ---

    private static ItemDefinition Record(string id) =>
        ProofRules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    // W (party, 5 HP) and E (enemy), in a fight, holding the items.
    private static GameState State(params (string Record, ItemLocation At)[] items)
    {
        var s = GameState.Create(
            GridMap.Parse("....."),
            [
                new Unit(W, new GridPos(0, 0), Faction.Party, [], Fixtures.Stats, 5),
                new Unit(E, new GridPos(4, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            7,
            hero: W);
        s = ItemFixtures.Seed(ProofRules, s, [.. items.Select(i => (i.Record, i.At, 1))]).State;
        return ItemFixtures.Fight(s, W, E);
    }

    private static (string, ItemLocation) Worn(string record) => (record, new ArmourSlot(W));

    private static GameState With(GameState s, string effect) => Effects.Apply(s, effect, W, new EffectSource(W));

    private static string Flag(string name) => $$"""{"target": "unit", "flag": "{{name}}"}""";

    private static string Def(string id, string kind, params string[] modifiers) =>
        $$"""{"id": "{{id}}", "kind": "{{kind}}", "modifiers": [{{string.Join(", ", modifiers)}}]}""";
}
