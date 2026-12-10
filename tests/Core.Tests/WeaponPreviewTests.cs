using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// These classes share their names with their namespaces, so name them explicitly inside this namespace.
using Damage = Dungeon.Core.Damage.Damage;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-16b-2 Task 19, box 3 for the attack (AB 16; plan Review Focus 1): for every shipped weapon, unarmed, a monster
/// profile's crossbow shot and a natural bite, under every mode input, the weapon preview equals the resolution, and its
/// chance and expected damage equal brute force. Each case is generated from a fixed seed: the hero (1) at (0,1) attacks
/// the foe (2) at (distance, 1); a second foe (3) at (0,0) is the adjacent hostile when present.
/// </summary>
public class WeaponPreviewTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);

    private const int Seeds = 8;

    /// <summary>
    /// Extra rows past <see cref="Seeds"/> (M1-16c-1): a greatsword Graze is rare among the first seeds (a trained
    /// Strength wielder at positive Strength that misses), so these seeds, each a generated case on which the attack
    /// misses and Grazes, keep a resolved Graze among the cases. A seed stays under 100, so fixed seeds stay distinct.
    /// </summary>
    private static readonly (string Item, AttackMode Mode, int Seed)[] VerbRows =
    [
        ("item.weapon.greatsword", AttackMode.Melee, 39),
        ("item.weapon.greatsword", AttackMode.Melee, 64),
    ];

    // The brute force's largest outcome count: the product over the parts of sides^(2 · dice).
    private const long MaxOutcomes = 100_000;

    private const string LightCrossbow = "item.weapon.light_crossbow";
    private const string Dagger = "item.weapon.dagger";

    /// <summary>The "item" of an unarmed hero: both hands empty.</summary>
    private const string None = "none";

    /// <summary>The profile item group: <see cref="WeaponFixtures.MonsterShot"/> with a light crossbow (Task 18).</summary>
    private const string ProfileShot = "profile.light_crossbow";

    /// <summary>The 15 shipped <c>item.weapon.*</c> records, ordinal.</summary>
    private static readonly string[] Shipped =
    [
        "item.weapon.dagger", "item.weapon.flail", "item.weapon.greataxe", "item.weapon.greatclub", "item.weapon.greatsword",
        "item.weapon.handaxe", "item.weapon.light_crossbow", "item.weapon.longbow", "item.weapon.longsword", "item.weapon.mace",
        "item.weapon.pike", "item.weapon.rapier", "item.weapon.sling", "item.weapon.spear", "item.weapon.warhammer",
    ];

    private static readonly string[] Items = [.. Shipped, None, ProfileShot, NaturalBite.Id];

    private static readonly int[] Levels = [0, 1, 4, 5, 8, 9, 12];

    // The target's armour class is set with one of these add effects.
    private static string AcId(int delta) => $"test.wp.ac.{delta}";

    private static readonly string[] AcEffects =
        [.. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(AcId(n), "gear", ContestKit.Add("armourClass", n)))];

    private static readonly RulesContext Base =
        RulesWith([MonsterShot, NaturalBite], ItemFixtures.Repository([.. EffectRecords(AcEffects)]));

    private static readonly GridMap Open = GridMap.Parse(
        ".................",
        ".................",
        ".................");

    private sealed record Case(RulesContext Rules, GameState S, string AbilityId, AttackMode Mode, int Distance, bool OutOfCombat)
    {
        public UseAbilityCommand Command => new(H, AbilityId, new UnitsTarget([F]), Mode);

        public AbilityPreview Preview() => AbilityUse.Preview(Rules, S, H, AbilityId, new UnitsTarget([F]), Mode);

        public StepResult Resolve() => Engine.Apply(S, Command, Rules);

        public (CommandError Error, AttackSource? Source) Source() =>
            WeaponAttack.Source(Rules, S, H, Rules.Ability(AbilityId), Mode, Distance);
    }

    public static TheoryData<string, AttackMode, int> Cases()
    {
        var data = new TheoryData<string, AttackMode, int>();
        foreach (var item in Items)
        {
            foreach (var mode in Enum.GetValues<AttackMode>())
            {
                for (int seed = 0; seed < Seeds; seed++)
                {
                    data.Add(item, mode, seed);
                }
            }
        }

        foreach (var (item, mode, seed) in VerbRows)
        {
            data.Add(item, mode, seed);
        }

        return data;
    }

    private static IEnumerable<(string Item, AttackMode Mode, int Seed)> Rows() =>
        Cases().Select(row => ((string)row[0], (AttackMode)row[1], (int)row[2]));

    // The case of (item, mode, seed), from a System.Random seeded with a fixed integer (never string.GetHashCode).
    // warningFree keeps every draw but turns off both warning sources: the untrained seam and Strength below the threshold.
    private static Case Generate(string item, AttackMode mode, int seed, bool warningFree = false)
    {
        int fixedSeed = (Array.IndexOf(Items, item) * 1000) + ((int)mode * 100) + seed;
        var rng = new Random(fixedSeed);

        bool profile = item == ProfileShot || item == NaturalBite.Id;
        var weapon = item == ProfileShot ? Base.FindItem(LightCrossbow) : profile || item == None ? null : Base.FindItem(item);
        var block = weapon?.Weapon;

        // Every draw happens on every case, in this order, so the cases stay independent of each other's branches.
        int str = rng.Next(-3, 6);
        int dex = rng.Next(-3, 6);
        int level = Levels[rng.Next(Levels.Length)];
        int offRoll = rng.Next(3);
        int distanceRoll = rng.Next(5);
        bool hostile = rng.Next(2) == 0;
        int rollMode = rng.Next(4);
        bool exploitSpent = rng.Next(2) == 0;
        bool untrained = rng.Next(2) == 0 && !warningFree;
        bool belowThreshold = rng.Next(2) == 0 && !warningFree;
        int ac = 6 + rng.Next(17);
        int flat = rng.Next(3);
        bool outOfCombat = rng.Next(4) == 0;

        // The off hand: empty, a shield or a dagger, only under a one-handed or versatile main hand.
        string? off = block is not null && !profile && weapon!.Slot != EquipSlot.TwoHand
            ? offRoll switch { 0 => null, 1 => ItemFixtures.Shield, _ => Dagger }
            : null;

        // Strength below the family threshold, or at least at it.
        if (block is not null && Weapons.Threshold(Base, weapon!) is { } threshold)
        {
            str = belowThreshold ? Math.Min(str, threshold - 1) : Math.Max(str, threshold);
        }

        // The selected source's range: the item's reach, range or thrown range for its mode.
        int range = item == NaturalBite.Id ? 2
            : block is null ? 1
            : mode switch
            {
                AttackMode.Melee => block.Range ?? block.Reach ?? 1,
                AttackMode.Throw => block.ThrownRange ?? block.Range ?? block.Reach ?? 1,
                _ => 1,
            };
        int distance = new[] { 1, 2, 3, range, range + 1 }[distanceRoll];

        string abilityId = item == ProfileShot ? MonsterShot.Id : profile ? NaturalBite.Id : Attack;
        var hero = Hero(1, 0, 1, str, dex, level);
        if (profile)
        {
            hero = hero with { Abilities = [.. hero.Abilities.Append(abilityId).Order(StringComparer.Ordinal)] };
        }

        Unit[] units = hostile ? [hero, Foe(2, distance, 1), Foe(3, 0, 0)] : [hero, Foe(2, distance, 1)];
        var s = GameState.Create(Open, units, (ulong)fixedSeed + 1);
        if (!profile && item != None)
        {
            s = Arm(Base, s, H, item, off);
        }

        if (rollMode is 1 or 3)
        {
            s = Give(s, H, KeenId);
        }

        if (rollMode is 2 or 3)
        {
            s = Give(s, H, ShakyId);
        }

        long delta = ac - Effects.Number(Base, s, F, "armourClass");
        if (delta != 0)
        {
            s = Give(s, F, AcId((int)delta));
        }

        if (!outOfCombat)
        {
            s = hostile ? InFight(s, H, F, X) : InFight(s, H, F);
        }

        if (exploitSpent)
        {
            var use = new TurnKeyUse(TurnKeys.Exploit, s.TurnId);
            s = s with { Units = [.. s.Units.Select(u => u.Id == H ? u with { LastUsed = [use] } : u)] };
        }

        var rules = Base;
        if (untrained)
        {
            rules = rules.WithUntrainedUnits([H]);
        }

        if (seed == 7)
        {
            rules = rules.WithWeaponsTuning(rules.Weapons with { PrecisionEnabled = true });
        }

        if (profile)
        {
            var record = item == ProfileShot
                ? new MonsterAttackProfile(H, abilityId, flat, weapon, false, null)
                : new MonsterAttackProfile(H, abilityId, flat, null, false, new NaturalAttack(DamageType.Piercing, 2));
            rules = rules.WithMonsterProfiles([record]);
        }

        return new Case(rules, s, abilityId, mode, distance, outOfCombat);
    }

    // The brute force's outcome count for t's parts (the crit count, the larger), capped past MaxOutcomes.
    private static long OutcomeCount(TargetPreview t)
    {
        long count = 1;
        foreach (var part in t.Parts)
        {
            for (int i = 0; i < 2 * part.Dice; i++)
            {
                count *= part.Sides;
                if (count > MaxOutcomes)
                {
                    return MaxOutcomes + 1;
                }
            }
        }

        return count;
    }

    [Fact]
    public void The_shipped_list_is_every_weapon_record()
    {
        var weapons = ItemFixtures.Repository().All<ItemDefinition>().Select(i => i.Id)
            .Where(id => id.StartsWith("item.weapon.", StringComparison.Ordinal)).Order(StringComparer.Ordinal);
        Assert.Equal(Shipped, weapons.ToArray());
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Preview_equals_resolution(string item, AttackMode mode, int seed)
    {
        var c = Generate(item, mode, seed);
        var p = c.Preview();
        var r = c.Resolve();

        Assert.Equal(r.Error, p.Error);

        // The warnings never change Error: the same case with neither warning source previews the same error.
        var clean = Generate(item, mode, seed, warningFree: true).Preview();
        Assert.Equal(p.Error, clean.Error);
        Assert.All(clean.Targets, x => Assert.Empty(x.Attack!.Warnings));
        if (!r.Ok)
        {
            Assert.Empty(p.Targets);
            return;
        }

        var t = Assert.Single(p.Targets);
        Assert.Equal(F, t.Target);
        Assert.Equal(ContestKind.Attack, t.Kind);
        var attack = Assert.IsType<WeaponAttackPreview>(t.Attack);

        var declared = r.Events.OfType<AttackDeclared>().Single(d => d.Target == F);
        Assert.Equal((declared.AttackMode, declared.Ability, declared.Weapon), (attack.Kind, attack.Ability, attack.Weapon));

        // No wards: the rolled result is the preview's setup on the drawn d20.
        var setup = Assert.NotNull(t.Setup);
        var rolled = r.Events.OfType<AttackRolled>().Single(a => a.Target == F);
        var result = rolled.Result;
        Assert.Equal(setup.Target, result.Target);
        Assert.Equal(setup.Mode, result.Roll.Mode);
        Assert.Equal(setup.Bonus, result.Total - result.Roll.Kept);

        // M1-16c-1: a built preview's verb lines are never default; Graze has at most one.
        Assert.False(attack.Verbs.IsDefault);
        var graze = attack.Verbs.SingleOrDefault(v => v.Verb == MonsterWeapons.GrazeVerb);

        bool exploited = r.Events.OfType<ExploitApplied>().Any();
        var primary = r.Events.OfType<DamageRolled>().FirstOrDefault(d => d.Target == F);
        int at = primary is null ? -1 : r.Events.IndexOf(primary);
        if (!result.Hit)
        {
            Assert.False(exploited);
            if (graze is null)
            {
                Assert.True(at < 0);
                Assert.DoesNotContain(r.Events, e => e is VerbFired);
                return;
            }

            // The Graze line: the miss is followed by exactly one DamageRolled on F of the line's parts, its
            // DamageDealt, then VerbFired.
            var afterMiss = r.Events.Skip(r.Events.IndexOf(rolled) + 1).ToList();
            var grazeRoll = Assert.Single(afterMiss.OfType<DamageRolled>(), d => d.Target == F);
            Assert.Same(grazeRoll, afterMiss[0]);
            Assert.Equal(graze.Parts.ToArray(), grazeRoll.Roll.Parts.Select(x => x.Part).ToArray());
            var grazeDealt = Assert.IsType<DamageDealt>(afterMiss[1]);
            Assert.Equal(F, grazeDealt.Target);
            Assert.Equal(Damage.Resolve(c.Rules, c.S, F, grazeRoll.Roll).Total, grazeDealt.Total);
            var fired = Assert.Single(afterMiss.OfType<VerbFired>());
            Assert.True(afterMiss.IndexOf(fired) > 1);
            Assert.Equal((MonsterWeapons.GrazeVerb, H, VerbResult.Applied), (fired.Verb, fired.Source, fired.Result));
            Assert.Equal(new[] { F }, fired.Targets.ToArray());
            return;
        }

        Assert.DoesNotContain(r.Events, e => e is VerbFired v && v.Verb == MonsterWeapons.GrazeVerb);
        var roll = primary!.Roll;
        Assert.Equal(t.Parts.ToArray(), roll.Parts.Select(x => x.Part).ToArray());
        Assert.Equal(attack.ExploitDice > 0, exploited);
        var dealt = r.Events.Skip(at).OfType<DamageDealt>().First(e => e.Target == F);
        Assert.Equal(Damage.Resolve(c.Rules, c.S, F, roll).Total, dealt.Total);
    }

    public static TheoryData<string, AttackMode, int, AttackKind> ExploitCases => new()
    {
        { "item.weapon.rapier", AttackMode.Melee, 1, AttackKind.Melee },
        { "item.weapon.dagger", AttackMode.Melee, 1, AttackKind.Melee },
        { "item.weapon.dagger", AttackMode.Throw, 3, AttackKind.Throw },
        { "item.weapon.handaxe", AttackMode.Throw, 2, AttackKind.Throw },
        { "item.weapon.longbow", AttackMode.Melee, 3, AttackKind.Launcher },
        { "item.weapon.sling", AttackMode.Melee, 4, AttackKind.Launcher },
    };

    // A fixed exact Exploit case per kind: a level 1 hero (Strength 0, Dexterity 3), keen, in a fight on its turn, Exploit
    // unspent, attacking the foe at distance, so a Dexterity attack at advantage takes one Exploit die of part 0's sides
    // and the outcome count stays at or under MaxOutcomes.
    [Theory]
    [MemberData(nameof(ExploitCases))]
    public void Exploit_preview_odds_are_exact(string weapon, AttackMode mode, int distance, AttackKind kind)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 1, 0, 3, 1), Foe(2, distance, 1)], 7);
        s = Arm(Base, s, H, weapon);
        s = Give(s, H, KeenId);
        long delta = 15 - Effects.Number(Base, s, F, "armourClass");
        s = InFight(delta == 0 ? s : Give(s, F, AcId((int)delta)), H, F);

        var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F]), mode);
        Assert.Equal(CommandError.None, p.Error);
        var t = Assert.Single(p.Targets);
        var attack = t.Attack!;
        Assert.Equal((kind, Ability.Dexterity, 1), (attack.Kind, attack.Ability, attack.ExploitDice));
        Assert.Equal(RollMode.Advantage, t.Setup!.Value.Mode);
        Assert.Equal(2, t.Parts.Length);
        Assert.Equal(new DamagePart(t.Parts[0].Type, 1, t.Parts[0].Sides, 0), t.Parts[1]);
        Assert.True(OutcomeCount(t) <= MaxOutcomes);

        var (normal, crits, den) = PreviewKit.Faces(t);
        Assert.Equal(PreviewKit.Ratio(normal + crits, den), t.Chance);
        var expected = PreviewKit.Ratio(normal, den).Multiply(PreviewKit.Mean(Base, s, t, false))
            .Add(PreviewKit.Ratio(crits, den).Multiply(PreviewKit.Mean(Base, s, t, true)));
        Assert.Equal(expected, t.ExpectedDamage);
    }

    [Fact]
    public void Weapon_preview_odds_are_exact()
    {
        var exact = new int[Enum.GetValues<AttackMode>().Length];
        int outOfCombat = 0, withExploit = 0, withCrits = 0, withGraze = 0;
        foreach (var (item, mode, seed) in Rows())
        {
            var c = Generate(item, mode, seed);
            var p = c.Preview();
            if (p.Error != CommandError.None)
            {
                continue;
            }

            var t = Assert.Single(p.Targets);
            if (OutcomeCount(t) > MaxOutcomes)
            {
                continue;
            }

            var (normal, crits, den) = PreviewKit.Faces(t);
            Assert.Equal(PreviewKit.Ratio(normal + crits, den), t.Chance);

            var expected = PreviewKit.Ratio(normal, den).Multiply(PreviewKit.Mean(c.Rules, c.S, t, false));
            if (crits > 0)
            {
                expected = expected.Add(PreviewKit.Ratio(crits, den).Multiply(PreviewKit.Mean(c.Rules, c.S, t, true)));
            }

            Assert.Equal(expected, t.ExpectedDamage);
            exact[(int)mode]++;
            outOfCombat += c.OutOfCombat ? 1 : 0;
            withExploit += t.Attack!.ExploitDice > 0 ? 1 : 0;
            withCrits += crits > 0 ? 1 : 0;

            // Every Graze line against brute force: P(miss) times the mean dealt of its parts.
            foreach (var line in t.Attack!.Verbs)
            {
                AssertGrazeLine(c.Rules, c.S, t, line, normal, crits, den);
                withGraze++;
            }
        }

        foreach (var mode in Enum.GetValues<AttackMode>())
        {
            Assert.True(exact[(int)mode] >= 1, $"{mode}: no case with at most {MaxOutcomes} outcomes");
        }

        // The opener path (a preview made out of combat), an Exploit part and a Graze line are among the exact cases.
        Assert.True(
            outOfCombat >= 1 && withExploit >= 1 && withCrits >= 1 && withGraze >= 1,
            $"{outOfCombat} out of combat, {withExploit} with Exploit, {withCrits} with crits, {withGraze} with Graze");
    }

    // A Graze line (M1-16c-1) against brute force: verb.graze, no second target, the chance P(miss) of t's setup, and the
    // expected damage P(miss) times the brute-force mean of the line's parts on the target, no crit.
    private static void AssertGrazeLine(
        RulesContext rules, GameState s, TargetPreview t, VerbPreview line, long normal, long crits, long den)
    {
        Assert.Equal(MonsterWeapons.GrazeVerb, line.Verb);
        Assert.Null(line.Second);
        var miss = PreviewKit.Ratio(den - normal - crits, den);
        Assert.Equal(miss, line.Chance);
        Assert.Equal(miss.Multiply(PreviewKit.Mean(rules, s, t with { Parts = line.Parts }, false)), line.ExpectedDamage);
    }

    [Fact]
    public void Graze_preview_is_exact()
    {
        // A level 1 greatsword hero at Strength 2 against a foe at AC 15, in a fight on its turn.
        var s = GameState.Create(Open, [Hero(1, 0, 1, 2, 0, 1), Foe(2, 1, 1)], 7);
        s = Arm(Base, s, H, "item.weapon.greatsword");
        long delta = 15 - Effects.Number(Base, s, F, "armourClass");
        s = InFight(delta == 0 ? s : Give(s, F, AcId((int)delta)), H, F);

        var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F]));
        Assert.Equal(CommandError.None, p.Error);
        var t = Assert.Single(p.Targets);
        var line = Assert.Single(t.Attack!.Verbs);
        Assert.Equal(MonsterWeapons.GrazeVerb, line.Verb);
        Assert.Null(line.Second);
        Assert.Equal(new[] { new DamagePart(DamageType.Slashing, 0, 0, 2) }, line.Parts.ToArray());

        var (hits, _, faces) = AbilityUse.AttackFaces(t.Setup!.Value);
        var miss = PreviewKit.Ratio(faces - hits, faces);
        Assert.NotEqual(Rational.Of(0, 1), miss);
        Assert.Equal(miss, line.Chance);
        Assert.Equal(miss.Multiply(PreviewKit.Mean(Base, s, t with { Target = F, Parts = line.Parts }, false)), line.ExpectedDamage);
        Assert.Equal(miss.Multiply(Rational.Of(2, 1)), line.ExpectedDamage);

        var (normal, crits, den) = PreviewKit.Faces(t);
        AssertGrazeLine(Base, s, t, line, normal, crits, den);
    }

    [Fact]
    public void The_property_covers_every_kind()
    {
        var ok = new List<(AttackKind Kind, bool Haft)>();
        var outOfRange = new List<AttackKind>();
        bool crit = false, advantage = false, disadvantage = false, exploit = false, untrained = false, strained = false,
            precision = false, opener = false, graze = false;
        foreach (var (item, mode, seed) in Rows())
        {
            var c = Generate(item, mode, seed);
            var p = c.Preview();
            var (error, source) = c.Source();
            if (error == CommandError.OutOfRange)
            {
                outOfRange.Add(source!.Kind);
            }

            if (p.Error != CommandError.None)
            {
                continue;
            }

            var r = c.Resolve();
            Assert.True(r.Ok);
            var t = Assert.Single(p.Targets);
            var attack = t.Attack!;
            ok.Add((attack.Kind, source!.Haft));
            crit |= r.Events.OfType<AttackRolled>().Single(a => a.Target == F).Result.Crit;
            advantage |= t.Setup!.Value.Mode == RollMode.Advantage;
            disadvantage |= t.Setup!.Value.Mode == RollMode.Disadvantage;
            exploit |= r.Events.OfType<ExploitApplied>().Any();
            untrained |= attack.Warnings.Contains(Weapons.UntrainedReason);
            strained |= attack.Strained;
            precision |= c.Rules.Weapons.PrecisionEnabled && attack.Kind == AttackKind.Launcher && attack.Ability == Ability.Dexterity;
            opener |= c.OutOfCombat;
            graze |= r.Events.OfType<VerbFired>().Any(v => v.Verb == MonsterWeapons.GrazeVerb);
        }

        AttackKind[] seenOk = [AttackKind.Melee, AttackKind.Reach, AttackKind.Throw, AttackKind.Launcher, AttackKind.Unarmed];
        foreach (var kind in seenOk)
        {
            Assert.Contains(ok, o => o.Kind == kind);
        }

        Assert.Contains(ok, o => o.Kind == AttackKind.Improvised && !o.Haft);
        Assert.Contains(ok, o => o.Kind == AttackKind.Improvised && o.Haft);

        AttackKind[] seenOutOfRange =
            [AttackKind.Melee, AttackKind.Reach, AttackKind.Throw, AttackKind.Launcher, AttackKind.Improvised, AttackKind.Unarmed];
        foreach (var kind in seenOutOfRange)
        {
            Assert.Contains(kind, outOfRange);
        }

        Assert.True(
            crit && advantage && disadvantage && exploit && untrained && strained && precision && opener && graze,
            $"crit {crit}, advantage {advantage}, disadvantage {disadvantage}, exploit {exploit}, untrained {untrained}, "
            + $"strained {strained}, precision {precision}, opener {opener}, graze {graze}");
    }
}
