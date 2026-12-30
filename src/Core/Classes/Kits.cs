using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.ClassModel;

/// <summary>What is wrong with a kit, in the order <see cref="Kits.Problems"/> reports it.</summary>
public enum KitProblemKind
{
    /// <summary>A weapon set breaks W 11.1.</summary>
    SetIllegal,

    /// <summary>The class is not trained in the armour.</summary>
    ArmourUntrained,

    /// <summary>The class is not trained in shields.</summary>
    ShieldUntrained,

    /// <summary>The class is not trained in a weapon.</summary>
    WeaponUntrained,

    /// <summary>The array's Strength is below a piece's threshold.</summary>
    Strained,

    /// <summary>The weapons deal fewer than two physical damage types.</summary>
    OneDamageType,

    /// <summary>No weapon of a set has a verb that works in its hand.</summary>
    NoVerb,

    /// <summary>
    /// A set has a verb that works, but none that acts on a hit and has a payable Empower line, and the class, or a talent or a
    /// subclass its ladder offers, applies such a line for free (VG 7.10).
    /// </summary>
    NoOnHitVerb,

    /// <summary>No weapon deals one of the class's fallback damage types.</summary>
    NoFallbackDamage,

    /// <summary>The better set's AC is below the kit's own <c>acFloor</c>.</summary>
    AcBelowFloor,

    /// <summary>The better set's AC is below <see cref="Kits.LowestLegalPartyAc"/>.</summary>
    AcBelowLowest,
}

/// <summary>
/// One thing wrong with a kit. <paramref name="Field"/> is the key of the kit record it is about: <c>sets</c>, <c>sets.A</c>,
/// <c>sets.A.main</c> and the like, <c>armour</c> or <c>acFloor</c>.
/// </summary>
public sealed record KitProblem(KitProblemKind Kind, string Field, string Text);

/// <summary>
/// The starting kit (M1-19c; SK 4.1, 4.2, 9.2): what is wrong with one, and its issue to a created hero. A setup function, not
/// a command: it draws nothing, and its events are folded as they are made.
/// </summary>
public static class Kits
{
    /// <summary>The coin a hero's kit starts with (SK-1).</summary>
    public const int HeroCoinStart = 15;

    /// <summary>The lowest sustained AC a party member may have (AR-20). It becomes data with the AC envelope (M1-22).</summary>
    public const int LowestLegalPartyAc = 11;

    private const int LeastDamageTypes = 2;

    /// <summary>
    /// Everything wrong with <paramref name="kit"/> for a hero of <paramref name="held"/> with <paramref name="array"/>, in the
    /// order of <see cref="KitProblemKind"/> and, inside a kind, set A's main hand and off hand, set B's, then the armour; empty
    /// when the kit is sound. The AC is asked only of a kit that can be placed and worn. Throws <see cref="ArgumentException"/>
    /// for a kit of another class and for an array that is not an arrangement of the class's.
    /// </summary>
    public static ImmutableArray<KitProblem> Problems(
        RulesContext rules, ClassDefinition held, KitDefinition kit, Abilities array)
    {
        var (s, probe) = StandIn(rules, held, kit, array);
        var pieces = PiecesOf(rules, kit);
        var problems = ImmutableArray.CreateBuilder<KitProblem>();
        AddIllegalSets(problems, rules, kit);
        AddUntrained(problems, rules, s, probe, held, pieces);
        bool wearable = !problems.Any(p =>
            p.Kind is KitProblemKind.SetIllegal or KitProblemKind.ArmourUntrained or KitProblemKind.ShieldUntrained);
        AddStrained(problems, rules, s, probe, array, pieces);
        AddWeaponProblems(problems, rules, s, probe, held, pieces);
        if (wearable)
        {
            AddAcProblems(problems, kit, ArmourClasses(rules, held, kit, array));
        }

        return problems.ToImmutable();
    }

    /// <summary>
    /// The visible AC (<see cref="Armour.VisibleAC"/>) of a hero of <paramref name="held"/> with <paramref name="array"/> who
    /// holds <paramref name="kit"/>, with set A in hand and with set B. It asks nothing about the kit's legality. Throws as
    /// <see cref="Problems"/> does.
    /// </summary>
    public static (long SetA, long SetB) ArmourClasses(
        RulesContext rules, ClassDefinition held, KitDefinition kit, Abilities array)
    {
        var (bare, probe) = StandIn(rules, held, kit, array);
        var s = PlaceItems(rules, bare, probe, kit, ImmutableArray.CreateBuilder<GameEvent>());
        long a = Armour.VisibleAC(rules, s, probe);
        long b = Armour.VisibleAC(rules, InventoryFold.Apply(s, new WeaponSetsSwapped(probe)), probe);
        return (a, b);
    }

    /// <summary>
    /// Gives <paramref name="hero"/> its class's kit (ITEMS 18.1, SK 4.1): one <see cref="ItemCreated"/> for each piece and
    /// dose, in the order set A, set B, armour, belt, with a <see cref="ItemMerged"/> after each dose that joins a stack, then
    /// the coin. Returns the events and the state they fold to.
    /// <para>
    /// The kit is judged at the class's suggested array, never at the hero's own: a rearranged array that the kit strains is a
    /// warning at creation and does not block (SK 4.6). Throws <see cref="ArgumentException"/> unless <paramref name="hero"/> is
    /// a party unit of the kit's class, and <see cref="InvalidOperationException"/> in a fight, for a kit with any of
    /// <see cref="Problems"/>, for a piece the unit itself may not wear, and when a slot is held, so for a second issue.
    /// </para>
    /// </summary>
    public static (GameState Next, ImmutableArray<GameEvent> Events) Issue(
        RulesContext rules, GameState s, UnitId hero, KitDefinition kit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(kit);
        if (s.FindUnit(hero) is not { Faction: Faction.Party } unit
            || Classes.Of(rules, unit) is not { } held
            || !IsFor(kit, held))
        {
            throw new ArgumentException(
                $"Unit {Text(hero.Value)} is not a party unit of \"{kit.ClassId}\", which \"{kit.Id}\" is for.", nameof(hero));
        }

        if (s.CombatActive)
        {
            throw new InvalidOperationException($"\"{kit.Id}\" is issued at a run's start, never in a fight.");
        }

        var problems = Problems(rules, held, kit, held.SuggestedArray);
        if (!problems.IsEmpty)
        {
            throw new InvalidOperationException(
                $"\"{kit.Id}\" cannot be issued: " + string.Join(" ", problems.Select(p => $"{p.Field}: {p.Text}")));
        }

        foreach (var piece in PiecesOf(rules, kit))
        {
            if (Armour.CanWear(rules, s, hero, piece.Item) != CommandError.None)
            {
                throw new InvalidOperationException(
                    $"Unit {Text(hero.Value)} may not wear \"{piece.Item.Id}\" ({piece.Field} of \"{kit.Id}\").");
            }
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var next = PlaceItems(rules, s, hero, kit, events);
        if (kit.CoinStart is > 0 and int coin)
        {
            next = Emit(next, events, new CoinChanged(coin, CoinSource.Kit));
        }

        return (next, events.ToImmutable());
    }

    // One gear slot of a kit that holds an item. The belt is not gear.
    private sealed record Piece(string Field, WeaponSetId? Set, Hand Hand, ItemDefinition Item);

    // The loader lets any item into a hand, so a reader asks what the piece is before it asks about it.
    private static ImmutableArray<Piece> PiecesOf(RulesContext rules, KitDefinition kit)
    {
        var pieces = ImmutableArray.CreateBuilder<Piece>();
        foreach (var (set, hands) in SetsOf(kit))
        {
            pieces.Add(new($"{SetField(set)}.main", set, Hand.Main, ItemOf(rules, hands.Main)));
            if (hands.Off is { } off)
            {
                pieces.Add(new($"{SetField(set)}.off", set, Hand.Off, ItemOf(rules, off)));
            }
        }

        pieces.Add(new("armour", null, Hand.Main, ItemOf(rules, kit.Armour)));
        return pieces.ToImmutable();
    }

    private static ImmutableArray<(WeaponSetId Set, KitSet Hands)> SetsOf(KitDefinition kit) =>
        [(WeaponSetId.A, kit.SetA), (WeaponSetId.B, kit.SetB)];

    private static string SetField(WeaponSetId set) => set == WeaponSetId.A ? "sets.A" : "sets.B";

    // The level-1 hero of the class with its default skills and stance and the given array, alone on one square, bare.
    private static (GameState State, UnitId Probe) StandIn(
        RulesContext rules, ClassDefinition held, KitDefinition kit, Abilities array)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(kit);
        if (!IsFor(kit, held))
        {
            throw new ArgumentException($"\"{kit.Id}\" is the kit of \"{kit.ClassId}\", not of \"{held.Id}\".", nameof(kit));
        }

        var inputs = HeroCreation.Defaults(rules, held.Id) with { Array = array };
        var unit = HeroCreation.Build(rules, inputs, new UnitId(1), new GridPos(0, 0));
        return (GameState.Create(GridMap.Parse("."), [unit], 0, hero: unit.Id), unit.Id);
    }

    private static bool IsFor(KitDefinition kit, ClassDefinition held) =>
        string.Equals(kit.ClassId, held.Id, StringComparison.Ordinal);

    private static void AddIllegalSets(
        ImmutableArray<KitProblem>.Builder problems, RulesContext rules, KitDefinition kit)
    {
        foreach (var (set, hands) in SetsOf(kit))
        {
            var off = hands.Off is { } id ? ItemOf(rules, id) : null;
            var error = Inventory.CheckSet(rules, ItemOf(rules, hands.Main), off);
            if (error != CommandError.None)
            {
                string held = off is null ? $"\"{hands.Main}\"" : $"\"{hands.Main}\" beside \"{off.Id}\"";
                problems.Add(new(KitProblemKind.SetIllegal, SetField(set), $"{held} is not a legal set: {error} (W 11.1)."));
            }
        }
    }

    private static void AddUntrained(
        ImmutableArray<KitProblem>.Builder problems,
        RulesContext rules,
        GameState s,
        UnitId probe,
        ClassDefinition held,
        ImmutableArray<Piece> pieces)
    {
        var untrained = pieces
            .Where(p => p.Item.Weapon is not null
                ? !Training.IsTrained(rules, s, probe, Weapons.FamilyOf(rules, p.Item))
                : Armour.CanWear(rules, s, probe, p.Item) != CommandError.None)
            .Select(p => new KitProblem(
                UntrainedKind(p.Item), p.Field, $"\"{held.Id}\" is not trained in \"{p.Item.Id}\"."))
            .OrderBy(p => p.Kind); // stable, so the slot order holds inside a kind
        problems.AddRange(untrained);
    }

    private static KitProblemKind UntrainedKind(ItemDefinition item) =>
        item.Weapon is not null ? KitProblemKind.WeaponUntrained
        : item.Shield is not null ? KitProblemKind.ShieldUntrained
        : KitProblemKind.ArmourUntrained;

    private static void AddStrained(
        ImmutableArray<KitProblem>.Builder problems,
        RulesContext rules,
        GameState s,
        UnitId probe,
        Abilities array,
        ImmutableArray<Piece> pieces)
    {
        foreach (var piece in pieces)
        {
            bool strained = piece.Item.Weapon is not null
                ? Weapons.IsStrained(rules, s, probe, piece.Item)
                : Armour.IsStrainedBy(rules, s, probe, piece.Item);
            if (strained)
            {
                problems.Add(new(
                    KitProblemKind.Strained,
                    piece.Field,
                    $"\"{piece.Item.Id}\" strains a Strength of {Text(array.Strength)}."));
            }
        }
    }

    // SK 9.2 (d) on the weapons alone: a shield's bash is neither a damage type nor a verb of the kit (SK 5's lists).
    private static void AddWeaponProblems(
        ImmutableArray<KitProblem>.Builder problems,
        RulesContext rules,
        GameState s,
        UnitId probe,
        ClassDefinition held,
        ImmutableArray<Piece> pieces)
    {
        ImmutableArray<Piece> weapons = [.. pieces.Where(p => p.Item.Weapon is not null)];
        ImmutableArray<DamageType> types = [.. weapons.Select(p => Weapons.DamageTypeOf(rules, p.Item)).Distinct()];
        int physical = types.Count(t => t is DamageType.Bludgeoning or DamageType.Piercing or DamageType.Slashing);
        if (physical < LeastDamageTypes)
        {
            problems.Add(new(
                KitProblemKind.OneDamageType,
                "sets",
                $"the weapons deal {Text(physical)} physical damage types; a kit has at least {Text(LeastDamageTypes)}."));
        }

        foreach (var set in Enum.GetValues<WeaponSetId>())
        {
            if (WorkingVerbs(set).IsEmpty)
            {
                problems.Add(new(
                    KitProblemKind.NoVerb, SetField(set), "no weapon of the set has a verb that works in its hand."));
            }
        }

        if (AppliesFreeLine(rules, held) is { } reader)
        {
            foreach (var set in Enum.GetValues<WeaponSetId>())
            {
                var verbs = WorkingVerbs(set);
                if (!verbs.IsEmpty && !verbs.Any(v => v.Trigger == VerbTrigger.OnHit && rules.FindEmpowerLine(v.Id) is { Payable: true }))
                {
                    problems.Add(new(
                        KitProblemKind.NoOnHitVerb,
                        SetField(set),
                        $"no weapon of the set has an on-hit verb with a payable Empower line, which \"{reader}\" applies."));
                }
            }
        }

        if (!types.Any(t => held.FallbackDamageTypes.Contains(t)))
        {
            problems.Add(new(
                KitProblemKind.NoFallbackDamage, "sets", $"no weapon deals a fallback damage type of \"{held.Id}\"."));
        }

        ImmutableArray<VerbDefinition> WorkingVerbs(WeaponSetId set) =>
            [.. weapons.Where(p => p.Set == set).Select(p => WorkingVerb(rules, s, probe, p)).OfType<VerbDefinition>()];
    }

    // The id of the first record that applies an Empower line without a Technique (VG 8.1): a feature of the class, then a
    // feature of a subclass and a talent that its ladder offers. Null for none. A pick is asked for before it is made, since the
    // kit is given at level 1 (SK 9.2 (d)).
    private static string? AppliesFreeLine(RulesContext rules, ClassDefinition held)
    {
        var offered = held.Ladder.SelectMany(row => row.Options).ToImmutableArray();
        return held.Features
            .Concat(offered.Select(rules.FindSubclass).OfType<SubclassDefinition>().SelectMany(subclass => subclass.Features))
            .Select(feature => (feature.Id, feature.EffectKinds))
            .Concat(offered.Select(rules.FindTalent).OfType<TalentDefinition>().Select(talent => (talent.Id, talent.EffectKinds)))
            .Where(record => record.EffectKinds.Contains(ClassEffectKinds.EmpowerFree, StringComparer.Ordinal))
            .Select(record => record.Id)
            .FirstOrDefault();
    }

    // The piece's verb where it works in its hand, or null: a verb of the off-hand attack (Nick) works in the off hand alone.
    // Training and Strain have their own problems, so the verb is asked as if neither were wrong.
    private static VerbDefinition? WorkingVerb(RulesContext rules, GameState s, UnitId probe, Piece piece)
    {
        var weapon = piece.Item.Weapon!;
        var source = new AttackSource(
            weapon.Range is null ? AttackKind.Melee : AttackKind.Launcher,
            AttackMode.Melee,
            piece.Item,
            null,
            weapon.Dice[0],
            weapon.DamageType,
            1,
            1,
            Haft: false,
            Natural: false);
        return WeaponAttack.VerbOf(rules, s, probe, source, trained: true, strained: false) is { } verb
            && (piece.Hand == Hand.Off || verb.Trigger != VerbTrigger.OffHandAttack)
                ? verb
                : null;
    }

    // AR-20 asks for the best sustained AC the hero can reach, so the better set counts.
    private static void AddAcProblems(
        ImmutableArray<KitProblem>.Builder problems, KitDefinition kit, (long SetA, long SetB) ac)
    {
        long best = Math.Max(ac.SetA, ac.SetB);
        if (kit.AcFloor is { } floor && best < floor)
        {
            problems.Add(new(
                KitProblemKind.AcBelowFloor,
                "acFloor",
                $"the better set has AC {Text(best)}, below the kit's {Text(floor)}."));
        }

        if (best < LowestLegalPartyAc)
        {
            problems.Add(new(
                KitProblemKind.AcBelowLowest,
                "acFloor",
                $"the better set has AC {Text(best)}, below {Text(LowestLegalPartyAc)}, the lowest a party member may have (AR-20)."));
        }
    }

    // SK 4.1's creation order: set A, set B, armour, belt. An empty off hand makes no event and takes no id. The fold refuses an
    // item on a held slot, so each dose after a stack's first is created in the first free belt slot and merged from there.
    private static GameState PlaceItems(
        RulesContext rules, GameState s, UnitId hero, KitDefinition kit, ImmutableArray<GameEvent>.Builder events)
    {
        foreach (var piece in PiecesOf(rules, kit))
        {
            ItemLocation at = piece.Set is { } set ? new WeaponSetSlot(hero, set, piece.Hand) : new ArmourSlot(hero);
            s = Create(rules, s, events, piece.Item, at);
        }

        for (int slot = 0; slot < kit.Belt.Length; slot++)
        {
            var item = ItemOf(rules, kit.Belt[slot].Item);
            int stack = s.NextItemId;
            s = Create(rules, s, events, item, new BeltSlot(hero, slot));
            for (int dose = 2; dose <= kit.Belt[slot].Count; dose++)
            {
                int added = s.NextItemId;
                s = Create(rules, s, events, item, new BeltSlot(hero, kit.Belt.Length));
                s = Emit(s, events, new ItemMerged(added, stack, 1));
            }
        }

        return s;
    }

    // One piece, or one dose of a stack.
    private static GameState Create(
        RulesContext rules, GameState s, ImmutableArray<GameEvent>.Builder events, ItemDefinition item, ItemLocation at)
    {
        int stackMax = ItemRules.StackMaxOf(item, rules.Inventory);
        return Emit(s, events, new ItemCreated(new ItemInstance(
            s.NextItemId, item.Id, at, stackMax, stackMax - 1, EverHeld: true, new ItemOrigin(ItemChannel.Kit, 0))));
    }

    private static GameState Emit(GameState s, ImmutableArray<GameEvent>.Builder events, GameEvent e)
    {
        events.Add(e);
        return InventoryFold.Apply(s, e);
    }

    private static ItemDefinition ItemOf(RulesContext rules, string id) =>
        rules.FindItem(id) ?? throw new InvalidOperationException($"The kit names \"{id}\", which is no item record.");

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}
