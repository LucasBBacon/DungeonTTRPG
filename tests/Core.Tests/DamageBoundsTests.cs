using System.Collections.Immutable;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Damage = Dungeon.Core.Damage.Damage;

/// <summary>
/// <see cref="Damage.Bounds"/> (M1-20d Task 4; VG 6.4 rule 5): the least and the most a hit can deal, exact against
/// <see cref="Damage.Resolve"/> of every roll and of real draws.
/// </summary>
public class DamageBoundsTests
{
    private static readonly string[] Steps = ["", "resistant.", "weak.", "immune."];

    // The foe, with `step`'s trait for `type` when there is one.
    private static GameState Target(string step, DamageType type) =>
        step.Length == 0 ? Scene(1, Vanguard()) : Scene(1, Vanguard(), effects: "t." + step + DamageIds.Of(type));

    // Every total a roll of `parts` can deal to the foe, one roll at a time.
    private static List<long> Totals(GameState s, ImmutableArray<DamagePart> parts, bool crit)
    {
        var totals = new List<long>();
        void Next(ImmutableArray<PartRoll> rolled)
        {
            if (rolled.Length == parts.Length)
            {
                totals.Add(Damage.Resolve(R, s, F, new DamageRoll(rolled, crit)).Total);
                return;
            }

            var part = parts[rolled.Length];
            int count = crit ? 2 * part.Dice : part.Dice;
            void Face(ImmutableArray<int> faces)
            {
                if (faces.Length == count)
                {
                    Next(rolled.Add(new PartRoll(part, faces, part.Flat + faces.Sum(f => (long)f))));
                    return;
                }

                for (int f = 1; f <= part.Sides; f++)
                {
                    Face(faces.Add(f));
                }
            }

            Face([]);
        }

        Next([]);
        return totals;
    }

    /// <summary>Exact on small lists: the least and the greatest of every roll, at every ladder step, a crit included.</summary>
    [Fact]
    public void The_bounds_are_the_least_and_the_greatest_total_of_every_roll()
    {
        DamagePart Slash(int dice, int sides, int flat) => new(DamageType.Slashing, dice, sides, flat);
        ImmutableArray<DamagePart>[] lists =
        [
            [], [Slash(0, 0, 0)], [Slash(1, 4, -5)], [Slash(1, 4, -2)], [Slash(1, 1, 0)], [Slash(1, 6, 3), Slash(1, 4, 0)],
            [Slash(2, 3, 1), new DamagePart(DamageType.Fire, 1, 4, -1)], [DamagePart.UntypedFlat(3), Slash(1, 4, 0)],
        ];
        foreach (var parts in lists)
        {
            foreach (string step in Steps)
            {
                var s = Target(step, DamageType.Slashing);
                foreach (bool crit in new[] { false, true })
                {
                    var totals = Totals(s, parts, crit);
                    Assert.Equal((totals.Min(), totals.Max()), Damage.Bounds(R, s, F, parts, crit));
                }
            }
        }
    }

    /// <summary>
    /// Every weapon of the content, with Hew's part and without, at every ladder step for its type, a crit and not: no draw lands
    /// outside the bounds, and all ones and all highest faces land on them.
    /// </summary>
    [Fact]
    public void No_draw_of_any_weapon_lies_outside_the_bounds()
    {
        int rows = 0;
        foreach (var weapon in ItemFixtures.Repository().All<ItemDefinition>().Select(i => i.Weapon).OfType<WeaponDefinition>())
        {
            foreach (string step in Steps)
            {
                var s = Target(step, weapon.DamageType);
                foreach (var die in weapon.Dice)
                {
                    ImmutableArray<DamagePart> hit = [new(weapon.DamageType, die.Count, die.Sides, 3)];
                    foreach (var parts in new[] { hit, hit.Add(new DamagePart(weapon.DamageType, 1, 4, 0)) })
                    {
                        foreach (bool crit in new[] { false, true })
                        {
                            var (min, max) = Damage.Bounds(R, s, F, parts, crit);
                            Assert.Equal((min, max), (Total(s, parts, crit, high: false), Total(s, parts, crit, high: true)));
                            var at = s;
                            for (int i = 0; i < 50; i++)
                            {
                                (var roll, at) = Damage.Roll(at, parts, crit);
                                Assert.InRange(Damage.Resolve(R, s, F, roll).Total, min, max);
                            }

                            rows++;
                        }
                    }
                }
            }
        }

        Assert.True(rows > 200, $"{rows} rows");
    }

    private static long Total(GameState s, ImmutableArray<DamagePart> parts, bool crit, bool high) =>
        Damage.Resolve(
            R, s, F,
            new DamageRoll(
                [.. parts.Select(p =>
                {
                    int count = crit ? 2 * p.Dice : p.Dice;
                    int face = high ? p.Sides : 1;
                    return new PartRoll(p, [.. Enumerable.Repeat(face, count)], p.Flat + ((long)count * face));
                })],
                crit)).Total;

    [Fact]
    public void The_bounds_refuse_what_a_roll_refuses()
    {
        var s = Scene(1, Vanguard());
        foreach (var bad in new DamagePart[] { new(default, -1, 4, 0), new(default, 1, 0, 0), new(default, 1, 4, 0, FromWeapon: true) })
        {
            string refusal = Assert.Throws<ArgumentException>(() => Damage.Roll(s, [bad], false)).Message;
            Assert.Equal(refusal, Assert.Throws<ArgumentException>(() => Damage.Bounds(R, s, F, [bad], false)).Message);
        }

        Assert.Throws<ArgumentException>(() => Damage.Bounds(R, s, new UnitId(9), [new(default, 1, 4, 0)], false));
    }
}
