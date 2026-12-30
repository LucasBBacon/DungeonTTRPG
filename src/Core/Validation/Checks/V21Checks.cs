using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Validation.Checks;

/// <summary>
/// The shared shape of V21 <c>StartingKits</c> (SK 9.2 (a) to (e); M1-19c): each check reads the files it names and reports at
/// <c>$.kits[i].&lt;key&gt;</c> of <c>classes/kits.json</c> (file order). A broken reference is a load refusal; what these checks
/// fail still loads. The roadmap README's V21 table says where each clause is held.
/// </summary>
public abstract class KitCheck : IStaticCheck
{
    /// <summary>The check <paramref name="id"/>, reading <paramref name="files"/>.</summary>
    protected KitCheck(string id, params string[] files)
    {
        Id = new CheckId(id);
        Reads = [.. files];
    }

    /// <inheritdoc />
    public CheckId Id { get; }

    /// <inheritdoc />
    public ImmutableArray<string> Reads { get; }

    /// <inheritdoc />
    public ImmutableArray<CheckFailure> Run(ContentSet content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var failures = ImmutableArray.CreateBuilder<CheckFailure>();
        Check(content, (field, problem) => failures.Add(new CheckFailure(Id, KitsKind.File, field, problem)));
        return failures.ToImmutable();
    }

    /// <summary>Checks <paramref name="content"/>, calling <paramref name="fail"/> with the field and the problem.</summary>
    protected abstract void Check(ContentSet content, Action<string, string> fail);

    /// <summary>Calls <paramref name="visit"/> with the path and the record of each kit, in file order.</summary>
    private protected static void EachKit(ContentSet content, Action<string, KitDefinition> visit)
    {
        var kits = content.RecordsIn(KitsKind.File);
        for (int i = 0; i < kits.Length; i++)
        {
            visit(Item("$.kits", i), (KitDefinition)kits[i]);
        }
    }

    /// <summary>
    /// Calls <paramref name="visit"/> with the path and the item of each gear slot that holds one: set A's hands, set B's, then
    /// the armour. The belt is not gear.
    /// </summary>
    private protected static void EachPiece(ContentSet content, Action<string, ItemDefinition> visit) =>
        EachKit(content, (at, kit) =>
        {
            void Visit(string field, string? id)
            {
                // The loader refuses an id that names no item.
                if (id is not null && content.Find<ItemDefinition>(id) is { } item)
                {
                    visit(Member(at, field), item);
                }
            }

            Visit("sets.A.main", kit.SetA.Main);
            Visit("sets.A.off", kit.SetA.Off);
            Visit("sets.B.main", kit.SetB.Main);
            Visit("sets.B.off", kit.SetB.Off);
            Visit("armour", kit.Armour);
        });

    /// <summary>The number as text, the same in every culture.</summary>
    private protected static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// The shared shape of the V21 checks that need the rules: each reports the kinds of <see cref="Kits.Problems"/> it owns, at the
/// class's suggested array. Content that loads and that <see cref="RulesContext.Create"/> refuses is one failure at
/// <c>$.kits</c>. No check issues a kit or starts a run, which throw on a bad one.
/// </summary>
public abstract class KitRulesCheck : KitCheck
{
    private readonly ImmutableArray<KitProblemKind> _kinds;

    /// <summary>The check <paramref name="id"/>, which reports the problems of <paramref name="kinds"/>.</summary>
    protected KitRulesCheck(string id, params KitProblemKind[] kinds)
        : base(id, [.. RulesContext.ContentFiles])
    {
        _kinds = [.. kinds];
    }

    /// <inheritdoc />
    protected sealed override void Check(ContentSet content, Action<string, string> fail)
    {
        if (content.RecordsIn(KitsKind.File).IsEmpty)
        {
            return;
        }

        RulesContext rules;
        try
        {
            rules = RulesContext.Create(content);
        }
        catch (ContentLoadException ex)
        {
            fail("$.kits", "the rules cannot be built from this content: " + ex.Message);
            return;
        }

        EachKit(content, (at, kit) =>
        {
            var held = rules.FindClass(kit.ClassId)
                ?? throw new InvalidOperationException($"\"{kit.Id}\" names no class record."); // a load refusal
            var problems = Kits.Problems(rules, held, kit, held.SuggestedArray);
            CheckKit(rules, held, kit, problems, (field, problem) => fail(Member(at, field), problem));
        });
    }

    /// <summary>
    /// Checks one kit, whose problems at the suggested array are <paramref name="problems"/>, calling <paramref name="fail"/>
    /// with the kit's key and the text: here, for every problem of the check's kinds.
    /// </summary>
    private protected virtual void CheckKit(
        RulesContext rules,
        ClassDefinition held,
        KitDefinition kit,
        ImmutableArray<KitProblem> problems,
        Action<string, string> fail)
    {
        foreach (var problem in problems.Where(p => _kinds.Contains(p.Kind)))
        {
            fail(problem.Field, problem.Text);
        }
    }
}

/// <summary>
/// <c>V21.KitMundane</c> (SK 9.2 (a)): each weapon, shield and armour is <see cref="Rarity.Mundane"/>. The loader gives a mundane
/// item no base, property or signature, so the rarity is the whole question. The potions are common and <c>V21.KitHealing</c>'s.
/// </summary>
public sealed class KitMundaneCheck : KitCheck
{
    /// <summary>The check.</summary>
    public KitMundaneCheck()
        : base("V21.KitMundane", KitsKind.File, ItemsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string> fail) =>
        EachPiece(content, (at, item) =>
        {
            if (item.Rarity != Rarity.Mundane)
            {
                fail(at, $"\"{item.Id}\" is not a mundane item; a kit's weapons, shield and armour are.");
            }
        });
}

/// <summary>
/// <c>V21.KitHealing</c> (SK 9.2 (b)), a hero's half: the belt is one stack of a healing potion, as many as
/// <see cref="InventoryTuning.HeroKitPotions"/>. A recruit's one potion comes with companion kits (M2-21).
/// </summary>
public sealed class KitHealingCheck : KitCheck
{
    /// <summary>The check.</summary>
    public KitHealingCheck()
        : base("V21.KitHealing", KitsKind.File, ItemsKind.File, InventoryKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string> fail)
    {
        int potions = (content.Find<InventoryTuning>(InventoryTuning.RecordId) ?? InventoryTuning.Default).HeroKitPotions;
        EachKit(content, (at, kit) =>
        {
            string belt = Member(at, "belt");
            if (kit.Belt.Length != 1)
            {
                fail(belt, $"the belt holds {Text(kit.Belt.Length)} stacks; a hero's kit has one belt slot of healing potions.");
            }

            for (int i = 0; i < kit.Belt.Length; i++)
            {
                var entry = kit.Belt[i];
                string entryAt = Item(belt, i);
                if (content.Find<ItemDefinition>(entry.Item) is not
                    { Kind: ConsumableKind.Potion, Use.Effect.Kind: ItemEffectKind.HealRecovery })
                {
                    fail(Member(entryAt, "item"), $"\"{entry.Item}\" is not a healing potion.");
                }
                else if (entry.Count != potions)
                {
                    fail(
                        Member(entryAt, "count"),
                        $"the kit has {Text(entry.Count)} healing potions; heroKitPotions is {Text(potions)}.");
                }
            }
        });
    }
}

/// <summary>
/// <c>V21.KitNoTrinket</c> (SK 9.2 (c)): no gear slot holds a trinket. The belt is not asked: a trinket is never beltable
/// (ITEMS 5.2), and the loader refuses a belt item that is not.
/// </summary>
public sealed class KitNoTrinketCheck : KitCheck
{
    /// <summary>The check.</summary>
    public KitNoTrinketCheck()
        : base("V21.KitNoTrinket", KitsKind.File, ItemsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string> fail) =>
        EachPiece(content, (at, item) =>
        {
            if (item.Category == ItemCategory.Trinket)
            {
                fail(at, $"\"{item.Id}\" is a trinket; a kit has none.");
            }
        });
}

/// <summary>
/// <c>V21.KitCoin</c> (SK 9.2 (c)), a hero's half: <c>coinStart</c> is present and <see cref="Kits.HeroCoinStart"/>.
/// </summary>
public sealed class KitCoinCheck : KitCheck
{
    /// <summary>The check.</summary>
    public KitCoinCheck()
        : base("V21.KitCoin", KitsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string> fail) =>
        EachKit(content, (at, kit) =>
        {
            if (kit.CoinStart != Kits.HeroCoinStart)
            {
                string found = kit.CoinStart is { } coin ? Text(coin) : "missing";
                fail(Member(at, "coinStart"), $"coinStart is {found}; a hero's kit has {Text(Kits.HeroCoinStart)}.");
            }
        });
}

/// <summary><c>V21.KitSetLegal</c> (SK 9.2 (d)): each weapon set is legal under W 11.1.</summary>
public sealed class KitSetLegalCheck : KitRulesCheck
{
    /// <summary>The check.</summary>
    public KitSetLegalCheck()
        : base("V21.KitSetLegal", KitProblemKind.SetIllegal)
    {
    }
}

/// <summary>
/// <c>V21.KitTrained</c> (SK 9.2 (d)): the class is trained in every weapon, shield and armour, and none strains it at the
/// suggested array.
/// </summary>
public sealed class KitTrainedCheck : KitRulesCheck
{
    /// <summary>The check.</summary>
    public KitTrainedCheck()
        : base(
            "V21.KitTrained",
            KitProblemKind.ArmourUntrained,
            KitProblemKind.ShieldUntrained,
            KitProblemKind.WeaponUntrained,
            KitProblemKind.Strained)
    {
    }
}

/// <summary>
/// <c>V21.KitTwoTypes</c> (SK 9.2 (d)): the weapons of both sets deal at least two physical damage types. A shield's bash is not
/// counted.
/// </summary>
public sealed class KitTwoTypesCheck : KitRulesCheck
{
    /// <summary>The check.</summary>
    public KitTwoTypesCheck()
        : base("V21.KitTwoTypes", KitProblemKind.OneDamageType)
    {
    }
}

/// <summary>
/// <c>V21.KitVerbPerSet</c> (SK 9.2 (d)): each set has a weapon verb that works in its hand, and one that acts on a hit and has a
/// payable Empower line where the class, or a talent or a subclass its ladder offers, applies such a line for free
/// (<see cref="ClassEffectKinds.EmpowerFree"/>; VG 7.10). The focus verb and <c>fallbackOnly</c> are M2-09's.
/// </summary>
public sealed class KitVerbPerSetCheck : KitRulesCheck
{
    /// <summary>The check.</summary>
    public KitVerbPerSetCheck()
        : base("V21.KitVerbPerSet", KitProblemKind.NoVerb, KitProblemKind.NoOnHitVerb)
    {
    }
}

/// <summary><c>V21.KitHasFallbackDamage</c> (SK 9.2 (d)): a weapon deals one of the class's fallback damage types.</summary>
public sealed class KitHasFallbackDamageCheck : KitRulesCheck
{
    /// <summary>The check.</summary>
    public KitHasFallbackDamageCheck()
        : base("V21.KitHasFallbackDamage", KitProblemKind.NoFallbackDamage)
    {
    }
}

/// <summary>
/// <c>V21.KitAcFloor</c> (SK 9.2 (e), AR-20): <c>acFloor</c> is present and at least <see cref="Kits.LowestLegalPartyAc"/>; the
/// better set reaches it at the suggested array; and the better set's AC is at least <see cref="Kits.LowestLegalPartyAc"/> in
/// every arrangement of the array. The AC is asked only of a kit that <c>V21.KitSetLegal</c> and <c>V21.KitTrained</c> pass:
/// the runner shows no check another's result, so this one asks itself.
/// </summary>
public sealed class KitAcFloorCheck : KitRulesCheck
{
    /// <summary>The check.</summary>
    public KitAcFloorCheck()
        : base("V21.KitAcFloor", KitProblemKind.AcBelowFloor)
    {
    }

    /// <inheritdoc />
    private protected override void CheckKit(
        RulesContext rules,
        ClassDefinition held,
        KitDefinition kit,
        ImmutableArray<KitProblem> problems,
        Action<string, string> fail)
    {
        if (kit.AcFloor is not >= Kits.LowestLegalPartyAc)
        {
            string found = kit.AcFloor is { } floor ? Text(floor) : "missing";
            fail(
                "acFloor",
                $"acFloor is {found}; it is at least {Text(Kits.LowestLegalPartyAc)}, the lowest AC a party member may have (AR-20).");
        }

        if (problems.Any(p => p.Kind <= KitProblemKind.Strained))
        {
            return;
        }

        base.CheckKit(rules, held, kit, problems, fail);

        // The suggested array is one of the arrangements, so KitProblemKind.AcBelowLowest needs no report of its own.
        var (array, ac) = HeroCreation.Arrangements(held)
            .Select(a => (Array: a, Ac: BetterAc(rules, held, kit, a)))
            .MinBy(a => a.Ac); // the first of the lowest
        if (ac < Kits.LowestLegalPartyAc)
        {
            fail(
                "acFloor",
                $"with the array ({HeroCreation.ScoresText(array)}) the better set has AC {Text(ac)}, below {Text(Kits.LowestLegalPartyAc)}.");
        }
    }

    private static long BetterAc(RulesContext rules, ClassDefinition held, KitDefinition kit, Abilities array)
    {
        var (a, b) = Kits.ArmourClasses(rules, held, kit, array);
        return Math.Max(a, b);
    }
}
