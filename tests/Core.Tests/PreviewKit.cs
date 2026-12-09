using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Damage = Dungeon.Core.Damage.Damage;

/// <summary>
/// The brute-force preview helpers shared by <see cref="PreviewTests"/> and <see cref="WeaponPreviewTests"/> (M1-16b-2
/// Task 19): the d20 faces of a target preview, and the mean damage over every dice outcome, by enumeration.
/// </summary>
internal static class PreviewKit
{
    // The faces (or face pairs) that land a normal hit or fail the save, those that crit, and the face count.
    internal static (long Normal, long Crits, long Den) Faces(TargetPreview t)
    {
        if (t.Kind == ContestKind.Automatic)
        {
            return (1, 0, 1);
        }

        var setup = t.Setup!.Value;
        var rolls = setup.Mode == RollMode.Normal
            ? Enumerable.Range(1, 20).Select(f => new D20Roll(RollMode.Normal, f, null)).ToList()
            : Enumerable.Range(1, 20).SelectMany(a => Enumerable.Range(1, 20).Select(b => new D20Roll(setup.Mode, a, b))).ToList();
        long normal = 0, crits = 0;
        foreach (var roll in rolls)
        {
            if (t.Kind == ContestKind.Attack)
            {
                var res = Contests.ResolveAttack(setup, roll);
                crits += res.Crit ? 1 : 0;
                normal += res.Hit && !res.Crit ? 1 : 0;
            }
            else
            {
                normal += Contests.ResolveCheck(setup, roll).Success ? 0 : 1;
            }
        }

        return (normal, crits, rolls.Count);
    }

    // The mean of Damage.Resolve's total over every dice outcome of every part jointly, by brute force.
    internal static Rational Mean(RulesContext rules, GameState s, TargetPreview t, bool crit)
    {
        if (t.Parts.IsEmpty)
        {
            return Rational.Of(0, 1);
        }

        var faces = t.Parts.Select(part => Outcomes(crit ? 2 * part.Dice : part.Dice, part.Sides)).ToArray();
        long sum = 0, count = 0;
        foreach (var combo in Product(faces, 0))
        {
            var parts = t.Parts.Select((part, i) => new PartRoll(part, combo[i], part.Flat + combo[i].Sum())).ToImmutableArray();
            sum += Damage.Resolve(rules, s, t.Target, new DamageRoll(parts, crit)).Total;
            count++;
        }

        return Ratio(sum, count);
    }

    internal static List<ImmutableArray<int>> Outcomes(int dice, int sides)
    {
        var all = new List<ImmutableArray<int>> { ImmutableArray<int>.Empty };
        for (int d = 0; d < dice; d++)
        {
            all = [.. all.SelectMany(prefix => Enumerable.Range(1, sides).Select(f => prefix.Add(f)))];
        }

        return all;
    }

    internal static IEnumerable<ImmutableArray<int>[]> Product(List<ImmutableArray<int>>[] faces, int i)
    {
        if (i == faces.Length)
        {
            yield return new ImmutableArray<int>[faces.Length];
            yield break;
        }

        foreach (var rest in Product(faces, i + 1))
        {
            foreach (var f in faces[i])
            {
                var copy = (ImmutableArray<int>[])rest.Clone();
                copy[i] = f;
                yield return copy;
            }
        }
    }

    internal static Rational Ratio(long p, long q) => Rational.Of(p, 1).Multiply(Rational.Of(1, q));
}
