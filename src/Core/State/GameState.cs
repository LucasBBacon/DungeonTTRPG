using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

public readonly record struct UnitId(int Value);

public enum Faction { Party, Enemy }

/// <summary>
/// A unit's rank (owner ruling 1 of M1-12b; CO 6.6's depth gate): written by name. A monster profile's attack reads it
/// (M1-16b-2): a <see cref="Minion"/> rolls one die size smaller (W 17). M1-22 fills it from monster data; until then
/// every unit is <see cref="Standard"/>.
/// </summary>
public enum UnitRank { Minion, Standard, Elite, Boss }

/// <summary>
/// A unit on the grid. <see cref="Boons"/> holds the boon ids the unit has taken; <see cref="Stats"/> is its stat block.
/// <see cref="Hp"/> is its current HP (DH 7.3: "Each unit stores current HP; the maximum is derived on demand").
/// <see cref="Budget"/> is its turn budget (AB 14.2) and <see cref="Spent"/> its pool spent counts (AB 6.2), sorted by
/// pool id in ordinal order, each pool once and each count at least 1. An uninitialised <see cref="Spent"/> is held as
/// an empty array, so every unit, however built, holds a real one. <see cref="Opener"/> is the "opener charged, first
/// turn not yet started" mark (M1-11 plan call 6), or null. <see cref="Abilities"/> holds the ids of the abilities the
/// unit may use and react with (M1-11 plan call 2), ordinal-sorted and distinct; an uninitialised array is held as an
/// empty one, as for <see cref="Spent"/>. <see cref="Reactions"/> holds the unit's reaction policy overrides (M1-11 plan
/// call 13), sorted by ability id in ordinal order, each once; an uninitialised array is held as an empty one.
/// <see cref="HardTurnsLostThisFight"/> counts the turn starts the unit has lost to hard conditions in this fight (CO 5.7,
/// 17.2; M1-12a), never negative; combat start resets it. <see cref="Rank"/> is the unit's rank (M1-12b owner ruling 1),
/// <see cref="UnitRank.Standard"/> by default. <see cref="Size"/> is the unit's size, <see cref="UnitSize.Medium"/> by
/// default. <see cref="FrightenedBy"/> holds the sources whose Frightened has ended on the unit this fight (the Frighten
/// repeat set, CO 18.1) and <see cref="Rallied"/> the units it has Rallied this fight (D-16); both are sorted by id with no
/// duplicates, an uninitialised array is held as an empty one, and combat start and combat end clear them (M1-14a plan
/// call 1). <see cref="ActiveSet"/> is the unit's active weapon set (M1-15a owner ruling 1), <see cref="WeaponSetId.A"/>
/// by default. <see cref="LastUsed"/> holds the turn id each once-per-turn key was last used on (WA-51, W 20.3): sorted
/// ordinal by key, each key once, every key in <see cref="TurnKeys.All"/> and every id at least 0 and at most
/// <see cref="GameState.TurnId"/>. <see cref="RoundMarks"/> holds the round each once-per-round key was last stamped on the
/// unit (M1-16c-2 lead's call 2; W 20.3), live while that round is <see cref="CombatState.Round"/>: sorted ordinal by key,
/// each key once, every key in <see cref="RoundKeys.All"/>, every round at least 1 and at most the fight's round; held only
/// in combat, and cleared at combat start and combat end. <see cref="OffTurnOnHit"/> is the unit's standing answer to the
/// onHit choice on another unit's turn (M1-16d-2; owner answer 13), <see cref="OnHitPolicy.Never"/> by default; only a
/// party unit may hold another policy (lead's call 16; foes stay never until M1-23), and it lasts for the run (AB 7.3).
/// Practised Hand's free Empower line on a Receive does not follow it (M1-21e; VG 7.12).
/// <see cref="Class"/> is the unit's class (M1-19b), or null for a unit without one; only a party unit of level 1 to
/// <see cref="ClassLevels.Built"/> may have one. <see cref="EmpowerMarks"/> holds what the unit's Empower lines left for the
/// rest of its turn (M1-20e; VG 6.6, 13.1), live while a mark's turn id is <see cref="GameState.TurnId"/>: sorted ordinal by
/// verb, then by target id, each pair once, every verb in <see cref="EmpowerMark.Verbs"/>, no target the unit itself, and all
/// of one turn; held only in combat, and cleared at combat start and combat end. <see cref="Momentum"/> is the Momentum the
/// unit holds (M1-20f; VG 6.7), or null: at most one, held only in combat by a party unit with a class, its target another unit
/// in the state. <see cref="Share"/> is the experience the unit is worth (M1-21f; ENM 16), or null for none; only an enemy may
/// have one.
/// </summary>
public sealed record Unit(
    UnitId Id,
    GridPos Pos,
    Faction Faction,
    ImmutableArray<int> Boons,
    UnitStats Stats,
    int Hp,
    TurnBudget Budget = default,
    ImmutableArray<PoolSpend> Spent = default,
    OpenerCharge? Opener = null,
    ImmutableArray<string> Abilities = default,
    ImmutableArray<ReactionSetting> Reactions = default,
    int HardTurnsLostThisFight = 0,
    UnitRank Rank = UnitRank.Standard,
    UnitSize Size = UnitSize.Medium,
    ImmutableArray<UnitId> FrightenedBy = default,
    ImmutableArray<UnitId> Rallied = default,
    WeaponSetId ActiveSet = WeaponSetId.A,
    ImmutableArray<TurnKeyUse> LastUsed = default,
    ImmutableArray<RoundKeyUse> RoundMarks = default,
    OnHitPolicy OffTurnOnHit = OnHitPolicy.Never,
    UnitClass? Class = null,
    ImmutableArray<EmpowerMark> EmpowerMarks = default,
    Momentum? Momentum = null,
    ExperienceShare? Share = null)
{
    private readonly ImmutableArray<PoolSpend> _spent = Spent.IsDefault ? [] : Spent;
    private readonly ImmutableArray<string> _abilities = Abilities.IsDefault ? [] : Abilities;
    private readonly ImmutableArray<ReactionSetting> _reactions = Reactions.IsDefault ? [] : Reactions;
    private readonly ImmutableArray<UnitId> _frightenedBy = FrightenedBy.IsDefault ? [] : FrightenedBy;
    private readonly ImmutableArray<UnitId> _rallied = Rallied.IsDefault ? [] : Rallied;
    private readonly ImmutableArray<TurnKeyUse> _lastUsed = LastUsed.IsDefault ? [] : LastUsed;
    private readonly ImmutableArray<RoundKeyUse> _roundMarks = RoundMarks.IsDefault ? [] : RoundMarks;
    private readonly ImmutableArray<EmpowerMark> _empowerMarks = EmpowerMarks.IsDefault ? [] : EmpowerMarks;

    /// <summary>The unit's pool spent counts; never an uninitialised array.</summary>
    public ImmutableArray<PoolSpend> Spent
    {
        get => _spent;
        init => _spent = value.IsDefault ? [] : value;
    }

    /// <summary>The ids of the abilities the unit holds; never an uninitialised array.</summary>
    public ImmutableArray<string> Abilities
    {
        get => _abilities;
        init => _abilities = value.IsDefault ? [] : value;
    }

    /// <summary>The unit's reaction policy overrides; never an uninitialised array.</summary>
    public ImmutableArray<ReactionSetting> Reactions
    {
        get => _reactions;
        init => _reactions = value.IsDefault ? [] : value;
    }

    /// <summary>The Frighten repeat set: id-sorted, no duplicates; never an uninitialised array.</summary>
    public ImmutableArray<UnitId> FrightenedBy
    {
        get => _frightenedBy;
        init => _frightenedBy = value.IsDefault ? [] : value;
    }

    /// <summary>The units this unit has Rallied this fight: id-sorted, no duplicates; never an uninitialised array.</summary>
    public ImmutableArray<UnitId> Rallied
    {
        get => _rallied;
        init => _rallied = value.IsDefault ? [] : value;
    }

    /// <summary>The turn id each key was last used on: key-sorted, each key once; never an uninitialised array.</summary>
    public ImmutableArray<TurnKeyUse> LastUsed
    {
        get => _lastUsed;
        init => _lastUsed = value.IsDefault ? [] : value;
    }

    /// <summary>The round each key was last stamped on: key-sorted, each key once; never an uninitialised array.</summary>
    public ImmutableArray<RoundKeyUse> RoundMarks
    {
        get => _roundMarks;
        init => _roundMarks = value.IsDefault ? [] : value;
    }

    /// <summary>What the unit's Empower lines left: sorted by verb, then target; never an uninitialised array.</summary>
    public ImmutableArray<EmpowerMark> EmpowerMarks
    {
        get => _empowerMarks;
        init => _empowerMarks = value.IsDefault ? [] : value;
    }
}

/// <summary>
/// A unit's class (M1-19b; CL 7.4): <see cref="Id"/> is the class record's id, and <see cref="Stances"/> the ids of the
/// stances the unit has learned, ordinal-sorted and distinct; an uninitialised array is held as an empty one. The picks of
/// the unit's level-ups (M1-21b; CL 7.3, 7.4) are <see cref="Talents"/>, talent ids held as the stances are, and
/// <see cref="Subclass"/>, the subclass id or null. In a run a level arrives with its pick (<see cref="ClassModel.LevelUps"/>,
/// M1-21f), so no level waits for one; a unit that lacks a pick of its level is accepted all the same. The class level is
/// <see cref="UnitStats.Level"/>. <see cref="GameState.Create"/> checks the form of the ids and
/// the first level of each kind of pick, not that an id names a record or that the class offers it: that needs the rules
/// (<see cref="ClassModel.Classes.Picks"/>).
/// </summary>
public sealed record UnitClass(
    string Id, ImmutableArray<string> Stances = default, ImmutableArray<string> Talents = default, string? Subclass = null)
{
    private readonly ImmutableArray<string> _stances = Stances.IsDefault ? [] : Stances;
    private readonly ImmutableArray<string> _talents = Talents.IsDefault ? [] : Talents;

    /// <summary>The ids of the stances the unit has learned; never an uninitialised array.</summary>
    public ImmutableArray<string> Stances
    {
        get => _stances;
        init => _stances = value.IsDefault ? [] : value;
    }

    /// <summary>The ids of the talents the unit has picked; never an uninitialised array.</summary>
    public ImmutableArray<string> Talents
    {
        get => _talents;
        init => _talents = value.IsDefault ? [] : value;
    }
}

/// <summary>A once-per-turn key and the turn id it was last used on (WA-51).</summary>
public readonly record struct TurnKeyUse(string Key, long TurnId);

/// <summary>The keys <see cref="Unit.LastUsed"/> may hold.</summary>
public static class TurnKeys
{
    /// <summary>The Exploit gate (W 20.3).</summary>
    public const string Exploit = "exploit";

    /// <summary>The off-hand attack's once-per-turn key (W 11.3; M1-16c-2 lead's call 10).</summary>
    public const string OffHand = "offHand";

    /// <summary>The Cleave verb's once-per-turn key, one per wielder (W 20.3; M1-16c-2 lead's call 7).</summary>
    public const string Cleave = "verb.cleave";

    /// <summary>The Graze verb's once-per-turn key (W 20.3; W 7.2 rule 10).</summary>
    public const string Graze = "verb.graze";

    /// <summary>The Skewer verb's once-per-turn key (W 20.3; W 7.2 rule 10).</summary>
    public const string Skewer = "verb.skewer";

    /// <summary>Every key, ordinal-sorted.</summary>
    public static ImmutableArray<string> All { get; } = [Exploit, OffHand, Cleave, Graze, Skewer];
}

/// <summary>
/// What an Empower line leaves for the rest of its holder's turn (M1-20e; VG 6.6, 13.1): the line of the verb
/// <paramref name="Verb"/>, paid for on a hit on <paramref name="Target"/> on the turn <paramref name="TurnId"/>. The unit
/// that paid holds it (VG 9.2). The target may have left the state since.
/// </summary>
public readonly record struct EmpowerMark(string Verb, UnitId Target, long TurnId)
{
    /// <summary>The verbs whose line leaves a mark, ordinal-sorted: Lunge, Nick and Pry.</summary>
    public static ImmutableArray<string> Verbs { get; } = [VerbIds.Lunge, VerbIds.Nick, VerbIds.Pry];
}

/// <summary>
/// The Momentum a unit holds against <paramref name="Target"/> (M1-20f; VG 6.7, 13.1): <paramref name="TurnEndsLeft"/> counts the
/// ends of the holder's own turns until it expires, <see cref="Fresh"/> on the turn that sets it and 1 once that turn has ended.
/// The holder is the unit that paid (VG 9.2), and it changes nothing about the target.
/// </summary>
public sealed record Momentum(UnitId Target, int TurnEndsLeft)
{
    /// <summary>The turn ends a new Momentum has left: the end of this turn and of the holder's next.</summary>
    public const int Fresh = 2;
}

/// <summary>A once-per-round key and the round it was last stamped on (M1-16c-2 lead's call 2; W 20.3).</summary>
public readonly record struct RoundKeyUse(string Key, long Round);

/// <summary>The keys <see cref="Unit.RoundMarks"/> may hold, stamped on the target (M1-16c-2 lead's call 2).</summary>
public static class RoundKeys
{
    /// <summary>
    /// Topple's once-per-round mark: a save of a verb that shares Topple's count (<c>sharesToppleCount</c>) was attempted
    /// against the unit this round, or a talent's free Shove that shares it put the unit Prone (W 7.1; VG 6.4 rule 6; M1-21d).
    /// </summary>
    public const string Topple = "topple";

    /// <summary>The verb-moved mark: a verb-sourced forced move moved the unit this round (W 7.2 rule 4).</summary>
    public const string VerbMoved = "verbMoved";

    /// <summary>Every key, ordinal-sorted.</summary>
    public static ImmutableArray<string> All { get; } = [Topple, VerbMoved];
}

public readonly record struct DecisionId(int Value);

/// <summary>
/// What a pending decision asks: <see cref="ShrineBoon"/>, a boon from a shrine; <see cref="Reaction"/>, whether to take
/// an "ask me" reaction (M1-11 plan call 12; options <c>[0 = decline, 1 = take]</c>), with the suspended use held in
/// <see cref="GameState.Resolution"/> or the suspended step in <see cref="GameState.Moving"/> (M1-14b plan call 7);
/// <see cref="OnHit"/>, whether a party user takes an <c>onHit</c> ability on its weapon attack's hit (W 7.5 step 7;
/// ruling 4; M1-16b-2 plan calls 17 to 19; options <c>0 = decline</c> and, ascending, one or more of <c>1 = take</c>,
/// <c>2 = take free</c>, for the user's Momentum, M1-20f, and <c>3 = take with Practised Hand</c>, M1-21e), with the
/// suspended attack held in <see cref="GameState.Resolution"/>; <see cref="OnHitTalent"/>, how an <c>onHit</c> ability
/// already taken and paid for acts on that hit, for a user whose talent changes it (M1-21c), with the suspended attack held in
/// <see cref="GameState.Resolution"/>; its options are two or more, ascending, and option <c>0</c> is always the ability as
/// its record has it. The others are other moves of the target (Pivot, M1-21c), or a Shove before the push, <c>1 = for
/// Prone</c> and <c>2 = for one square more</c> (Drive Through, M1-21d); <see cref="LevelUp"/>, which pick the hero takes at
/// its next level (M1-21f; AB 6.9), out of combat and with nothing suspended: its options are the places of the level's picks in the class's
/// ladder, from 0, and its source is the hero's square. Written by name.
/// </summary>
public enum DecisionKind { ShrineBoon, Reaction, OnHit, OnHitTalent, LevelUp }

/// <summary>A choice the game is waiting on. While one is pending, only an answer to it is valid.</summary>
public sealed record PendingDecision(
    DecisionId Id, UnitId Unit, DecisionKind Kind, ImmutableArray<int> Options, GridPos Source);

/// <summary>
/// The tick and the fight count a short rest completed on (M1-18c). Armour may change while both still match the state and
/// no fight is active (<see cref="Inventory.ArmourChangeAllowed"/>).
/// </summary>
public readonly record struct RestMark(long Tick, int FightCount);

/// <summary>
/// The complete immutable state of a run. <see cref="RunSeed"/> is the 60-bit seed every
/// random stream is derived from; <see cref="Rng"/> holds the streams' positions.
/// <see cref="Units"/> is kept sorted by id so that
/// every walk over it is in a fixed order. <see cref="Effects"/> holds the active effect instances, sorted by
/// <see cref="EffectInstance.Seq"/>; <see cref="NextEffectSeq"/> is the seq the next one gets (never reused).
/// <see cref="Hero"/> is the unit whose death ends the run, or null; <see cref="Combat"/> is the fight in progress, null
/// out of combat; <see cref="Ended"/> is the run end, after which every command is refused; <see cref="NextEventSeq"/> is
/// the sequence id the next sequenced event gets (M1-10 plan call 1); <see cref="Resolution"/> is the ability use
/// suspended on an "ask me" reaction, on an <c>onHit</c> choice or on a talent's, set exactly while a
/// <see cref="DecisionKind.Reaction"/> decision (M1-11 plan call 12), a <see cref="DecisionKind.OnHit"/> decision (M1-16b-2
/// plan call 17) or a <see cref="DecisionKind.OnHitTalent"/> decision (M1-21c) is pending. <see cref="Phase"/> is the global phase counter (CO 5.2; M1-12a plan call 1), from 0, and
/// <see cref="Step"/> the turn step the clock is in. <see cref="Floor"/> is the floor the run is on (M1-12b owner ruling
/// 1), from 1 to <see cref="RunConfig.RouteFloorCount"/>; a new run starts on floor 1. <see cref="Moving"/> is the
/// combat step suspended on an "ask me" opportunity attack (M1-14b plan call 7): at most one of <see cref="Resolution"/>
/// and <see cref="Moving"/> is set, and one is set exactly while a <see cref="DecisionKind.Reaction"/> decision is pending
/// (an <see cref="DecisionKind.OnHit"/> or <see cref="DecisionKind.OnHitTalent"/> decision holds <see cref="Resolution"/> only).
/// <see cref="Items"/> holds the run's item instances, sorted by id (an uninitialised array is held as an empty one);
/// <see cref="NextItemId"/> is the id the next one gets (never reused, never an RNG draw); <see cref="Coin"/> is the
/// party's coin, a counter with nothing to spend in M1 (M1-15a plan call 2). <see cref="FightCount"/> counts the fights
/// begun this run (M1-15b owner ruling 1): it starts at 0 and <c>Turns.BeginCombat</c> raises it by 1, so while
/// <see cref="Combat"/> is set the current fight's id is <see cref="FightCount"/>. <see cref="TurnId"/> (M1-16b-2 lead's
/// call 5) is the turn counter that per-turn limits are keyed on: from 0, it rises by 1 at each turn start (a lost turn
/// included) and by 1 at combat declaration (<c>Turns.FightReady</c>), never falls, and ticks and combat end leave it.
/// <see cref="Supply"/> (M1-18b) is the party's supply, which a short rest spends: at least 0, and above the tuning's
/// <see cref="InventoryTuning.SupplyCap"/> only in a save from before the cap was lowered.
/// <see cref="Rested"/> (M1-18c) marks the last completed short rest, null before the first: only <c>Rests.Complete</c>
/// writes it, and nothing clears it, because a later tick or fight no longer matches it.
/// <see cref="Experience"/> (M1-21f; ENM 16) is the hero's total, from 0 and with no upper bound. <see cref="Banked"/> holds the
/// shares of the foes that have left the state and are not yet paid for, sorted by unit, each once; outside combat it is empty
/// unless a decision other than a level-up is pending or the run has ended.
/// <see cref="AntechamberCatchUpApplied"/> is true once the Forecourt Top-up
/// (RS 9.4) has run, and the total is then at least <see cref="ExperienceRules.ForecourtTotal"/>.
/// Two states with the same contents are not equal
/// with <c>==</c> or <c>Equals</c> (the map and the arrays compare by reference); compare
/// their <see cref="Snapshot.Save"/> text instead.
/// </summary>
public sealed record GameState(
    GridMap Map,
    ImmutableArray<Unit> Units,
    ulong RunSeed,
    RunConfig Config,
    UnlockSnapshot Unlocks,
    ImmutableArray<EffectInstance> Effects,
    long NextEffectSeq,
    RunStreams Rng,
    PendingDecision? Pending,
    long Tick,
    int NextDecisionId,
    UnitId? Hero,
    CombatState? Combat,
    RunEnd? Ended,
    long NextEventSeq,
    AbilityFrame? Resolution,
    long Phase = 0,
    ClockStep Step = ClockStep.None,
    int Floor = 1,
    MoveFrame? Moving = null,
    ImmutableArray<ItemInstance> Items = default,
    int NextItemId = 1,
    int Coin = 0,
    int FightCount = 0,
    long TurnId = 0,
    int Supply = 0,
    RestMark? Rested = null,
    int Experience = 0,
    ImmutableArray<BankedShare> Banked = default,
    bool AntechamberCatchUpApplied = false)
{
    private readonly ImmutableArray<ItemInstance> _items = Items.IsDefault ? [] : Items;
    private readonly ImmutableArray<BankedShare> _banked = Banked.IsDefault ? [] : Banked;

    /// <summary>The run's item instances, sorted by id; never an uninitialised array.</summary>
    public ImmutableArray<ItemInstance> Items
    {
        get => _items;
        init => _items = value.IsDefault ? [] : value;
    }

    /// <summary>The shares not yet paid, sorted by unit, each once; never an uninitialised array.</summary>
    public ImmutableArray<BankedShare> Banked
    {
        get => _banked;
        init => _banked = value.IsDefault ? [] : value;
    }

    /// <summary>True while a fight is in progress (DH 10.3's <c>combatActive</c>).</summary>
    public bool CombatActive => Combat is not null;

    /// <summary>
    /// Builds the starting state of a run. Units are sorted by id. Throws an
    /// <see cref="ArgumentException"/> naming the problem if two units share an id, a unit
    /// stands on a square that is not walkable, two units share a square, or a unit's
    /// <see cref="Unit.Boons"/> is an uninitialised array, or a unit's <see cref="Unit.Stats"/> is missing or
    /// outside the stat block's bounds (level 0 to 12, abilities -3 to +5, defined enum values, trained skills sorted and
    /// distinct), or a unit's HP basis or HP is invalid (a party unit needs an HP tier other than
    /// <see cref="HpTier.Table"/> and table HP 0, an enemy the <see cref="HpTier.Table"/> tier and table HP of at least 1;
    /// HP is never negative), and an
    /// <see cref="ArgumentOutOfRangeException"/> if <paramref name="seed"/> is at least 2^60. The run
    /// configuration defaults to <see cref="RunConfig.M1"/> and the unlocks to <see cref="UnlockSnapshot.None"/>;
    /// both are validated. The run starts with no active effects and <see cref="NextEffectSeq"/> 1. HP is not checked
    /// against the maximum (M1-09 plan call 2): a save loads through here before its effects are back, and an effect
    /// may raise the maximum. A unit's turn budget counts must not be negative, and its spent counts must name pools by
    /// content id, sorted in ordinal order, each pool once, each count at least 1; its abilities must be content ids, sorted
    /// in ordinal order, each once; its reaction settings must name content ids in ordinal order, each once, with a defined
    /// mode, and "ask me" only on a party unit. A unit's <see cref="Unit.Class"/> (M1-19b), when it has one, must have a
    /// content id and stances that are content ids in ordinal order, each once; only a party unit may have one, and only at
    /// level 1 to <see cref="ClassLevels.Built"/>. Its talents (M1-21b) are held to the form of the stances and need level
    /// <see cref="ClassLevels.FirstTalent"/>; its subclass, when it has one, is a content id and needs level
    /// <see cref="ClassFeatures.SubclassLevel"/>; a missing pick is not refused. Whether the ids name records, and whether the
    /// class offers the picks, is not checked, since that needs the rules. A unit's <see cref="Unit.Share"/> (M1-21f), which
    /// only an enemy may have, is worth 0 to <see cref="ExperienceRules.Boss"/>, and its expected level is
    /// <see cref="ExperienceRules.MinTenths"/> to <see cref="ExperienceRules.MaxTenths"/> tenths.
    /// <paramref name="hero"/>, when given, must name a party unit in the state. The run starts out of combat, not ended, with <see cref="NextEventSeq"/> 1.
    /// </summary>
    public static GameState Create(
        GridMap map, IEnumerable<Unit> units, ulong seed, RunConfig? config = null, UnlockSnapshot? unlocks = null,
        UnitId? hero = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(units);
        config = RunConfig.Validate(config ?? RunConfig.M1);
        unlocks = UnlockSnapshot.Validate(unlocks ?? UnlockSnapshot.None);
        var streams = RunStreams.FromSeed(Dungeon.Core.RunSeed.Validate(seed, nameof(seed)));

        var sorted = units
            .Select(u => u ?? throw new ArgumentException("Invalid units: a unit is null.", nameof(units)))
            .OrderBy(u => u.Id.Value)
            .ToImmutableArray();

        for (int i = 0; i < sorted.Length; i++)
        {
            var unit = sorted[i];
            if (i > 0 && sorted[i - 1].Id == unit.Id)
            {
                throw new ArgumentException(
                    $"Invalid units: duplicate unit id {unit.Id.Value}.", nameof(units));
            }

            if (unit.Boons.IsDefault)
            {
                throw new ArgumentException(
                    $"Invalid units: unit {unit.Id.Value} has uninitialised boons; use an empty array.",
                    nameof(units));
            }

            CheckStats(unit, nameof(units));
            if (!Enum.IsDefined(unit.Rank))
            {
                throw new ArgumentException($"Invalid units: unit {unit.Id.Value} has an unknown rank.", nameof(units));
            }

            if (!map.IsWalkable(unit.Pos))
            {
                throw new ArgumentException(
                    $"Invalid units: unit {unit.Id.Value} is on non-walkable square ({unit.Pos.X}, {unit.Pos.Y}).",
                    nameof(units));
            }

            for (int j = 0; j < i; j++)
            {
                if (sorted[j].Pos == unit.Pos)
                {
                    throw new ArgumentException(
                        $"Invalid units: units {sorted[j].Id.Value} and {unit.Id.Value} share square ({unit.Pos.X}, {unit.Pos.Y}).",
                        nameof(units));
                }
            }
        }

        if (hero is { } h)
        {
            var heroUnit = sorted.FirstOrDefault(u => u.Id == h)
                ?? throw new ArgumentException($"Invalid hero: unit {h.Value} is not in the state.", nameof(hero));
            if (heroUnit.Faction != Faction.Party)
            {
                throw new ArgumentException(
                    $"Invalid hero: unit {h.Value} is a {heroUnit.Faction} unit; the hero must be a party unit.", nameof(hero));
            }
        }

        return new GameState(
            map, sorted, seed, config, unlocks, ImmutableArray<EffectInstance>.Empty, 1, streams, null, 0, 1, hero, null, null, 1, null);
    }

    /// <summary>
    /// Checks the run fields <see cref="Create"/> does not receive, against <paramref name="units"/>; the save loader
    /// applies it (M1-10 task 1). <paramref name="nextEventSeq"/> is at least 1. A combat state has an initialised order
    /// of distinct units in the state, a round of at least 1, and <c>Current</c> in [0, order length), or equal to the
    /// order length only when its turn is vacated. The before-round-1 marker (M1-11 plan call 7) needs round 1, current
    /// 0, no vacated turn and a non-empty order, and a pending <see cref="DecisionKind.Reaction"/> decision (an opener's
    /// suspended use, M1-11 plan call 12), <see cref="DecisionKind.OnHit"/> decision (an opener's step-7 choice, M1-16b-2
    /// owner answer 2) or <see cref="DecisionKind.OnHitTalent"/> decision (what its talent makes of that choice, M1-21c), or a
    /// run end (with neither, round 1 would already have started). The suspended
    /// use <paramref name="resolution"/> and the suspended step <paramref name="moving"/> are checked for structure only, as
    /// <see cref="CheckResolution"/> and <see cref="CheckMoving"/> say; an on-hit frame reads <paramref name="items"/> by id
    /// for its weapon's hand (M1-16e-3 lead's call 20). An opener mark (plan call 6) needs combat in round 1, its unit in the order
    /// and that unit's round-1 turn not yet started (the marker is set, its slot is after the current one, or its slot is
    /// the current one and vacated); each faction has at most one. A run end has a defined cause and a killing event id
    /// exactly when the cause is <see cref="RunEndCause.HeroDeath"/>, from 1 to below <paramref name="nextEventSeq"/>; a
    /// hero death also needs a <paramref name="hero"/>, on 0 HP. The fight's own-turn lists (M1-16c-2 lead's call 3) are
    /// id-sorted, empty before round 1, and never name the unit holding the turn; a round mark (lead's call 2) needs combat
    /// and a round no later than the fight's. Throws <see cref="ArgumentException"/> naming the problem.
    /// </summary>
    internal static void CheckRunState(
        ImmutableArray<Unit> units, UnitId? hero, CombatState? combat, RunEnd? ended, long nextEventSeq,
        PendingDecision? pending, AbilityFrame? resolution, MoveFrame? moving, ImmutableArray<ItemInstance> items)
    {
        if (nextEventSeq < 1)
        {
            throw new ArgumentException($"Invalid run: nextEventSeq {nextEventSeq} is below 1.", nameof(nextEventSeq));
        }

        if (combat is not null)
        {
            CheckCombat(units, combat);

            // Only a reaction an opener triggered (M1-11 plan call 12; record 5 step 8) or an opener's on-hit choice (M1-16b-2
            // owner answer 2), its talent's question after it included (M1-21c), can hold the fight before round 1.
            if (combat.BeforeRound1 && ended is null
                && pending?.Kind is not (DecisionKind.Reaction or DecisionKind.OnHit or DecisionKind.OnHitTalent))
            {
                throw new ArgumentException(
                    "Invalid combat: the before-round-1 marker is set with no pending reaction, on-hit or talent decision and no run end.",
                    nameof(combat));
            }
        }

        // M1-14a plan call 1: the repeat set and the Rally record exist only within a fight.
        if (combat is null)
        {
            foreach (var u in units)
            {
                if (u.FrightenedBy.Length > 0 || u.Rallied.Length > 0)
                {
                    throw new ArgumentException(
                        $"Invalid run: unit {u.Id.Value} holds a frightenedBy or rallied record outside combat.", nameof(units));
                }

                // M1-17f-1 lead's call 2: Raise lasts to the holder's own turn start, so it exists only within a fight.
                if (u.Budget.Raised)
                {
                    throw new ArgumentException($"Invalid run: unit {u.Id.Value} is raised outside combat.", nameof(units));
                }

                // M1-20b plan call 4: the extra action is a turn's, so it exists only within a fight.
                if (u.Budget.ExtraActions != 0)
                {
                    throw new ArgumentException($"Invalid run: unit {u.Id.Value} holds an extra action outside combat.", nameof(units));
                }

                // M1-20c plan call 4: the stop is a turn's, so it exists only within a fight.
                if (u.Budget.Stopped)
                {
                    throw new ArgumentException($"Invalid run: unit {u.Id.Value} is stopped outside combat.", nameof(units));
                }
            }
        }

        CheckRoundMarks(units, combat);
        CheckEmpowerMarks(units, combat);
        CheckMomentum(units, combat);
        CheckOpenerMarks(units, combat);
        CheckResolution(units, combat, pending, resolution, moving, items);

        if (ended is not null)
        {
            if (!Enum.IsDefined(ended.Cause))
            {
                throw new ArgumentException("Invalid run end: unknown cause.", nameof(ended));
            }

            if (ended.Cause == RunEndCause.HeroDeath)
            {
                long id = ended.KillingEventId
                    ?? throw new ArgumentException("Invalid run end: a hero death needs a killingEventId.", nameof(ended));
                if (id < 1 || id >= nextEventSeq)
                {
                    throw new ArgumentException(
                        $"Invalid run end: killingEventId {id} was never issued (nextEventSeq is {nextEventSeq}).",
                        nameof(ended));
                }

                var heroUnit = hero is { } h ? units.FirstOrDefault(u => u.Id == h) : null;
                if (heroUnit is null)
                {
                    throw new ArgumentException("Invalid run end: a hero death needs a hero.", nameof(ended));
                }

                if (heroUnit.Hp != 0)
                {
                    throw new ArgumentException(
                        $"Invalid run end: a hero death needs the hero on 0 HP, but unit {heroUnit.Id.Value} has {heroUnit.Hp}.",
                        nameof(ended));
                }
            }
            else if (ended.KillingEventId is not null)
            {
                throw new ArgumentException(
                    $"Invalid run end: a {ended.Cause} end has no killingEventId.", nameof(ended));
            }
        }
    }

    private static void CheckCombat(ImmutableArray<Unit> units, CombatState combat)
    {
        if (combat.Order.IsDefault)
        {
            throw new ArgumentException("Invalid combat: the order is uninitialised; use an empty array.", nameof(combat));
        }

        if (combat.Round < 1)
        {
            throw new ArgumentException($"Invalid combat: round {combat.Round} is below 1.", nameof(combat));
        }

        for (int i = 0; i < combat.Order.Length; i++)
        {
            var id = combat.Order[i];
            if (!units.Any(u => u.Id == id))
            {
                throw new ArgumentException($"Invalid combat: the order names unknown unit {id.Value}.", nameof(combat));
            }

            for (int j = 0; j < i; j++)
            {
                if (combat.Order[j] == id)
                {
                    throw new ArgumentException($"Invalid combat: the order names unit {id.Value} twice.", nameof(combat));
                }
            }
        }

        int length = combat.Order.Length;
        bool inOrder = combat.Current >= 0 && combat.Current < length;
        bool pastEnd = combat.Current == length && combat.TurnVacated;
        if (!inOrder && !pastEnd)
        {
            throw new ArgumentException(
                $"Invalid combat: current {combat.Current} is outside the order of {length}"
                + (combat.Current == length ? " and the turn is not vacated." : "."),
                nameof(combat));
        }

        if (combat.BeforeRound1 && (combat.Round != 1 || combat.Current != 0 || combat.TurnVacated || length == 0))
        {
            throw new ArgumentException(
                "Invalid combat: the before-round-1 marker needs round 1, current 0, no vacated turn and a non-empty "
                + $"order (round {combat.Round}, current {combat.Current}, turnVacated {combat.TurnVacated}, order of {length}).",
                nameof(combat));
        }

        // M1-16c-2 lead's call 3: the turn holder's own-turn lists. Their units need not be in the state (a unit leaves the
        // fight on death). Between turns no unit holds the turn, so the next unit may still sit in the lists the last
        // holder left (Critic 1).
        CheckOwnTurnList(combat, combat.TurnStartAdjacent, "turnStartAdjacent");
        CheckOwnTurnList(combat, combat.LungeUsed, "lungeUsed");

        // M1-16e-4 lead's call 16 (Critic S4): the holder's Lunging grant. Its target need not be in the state, and a grant
        // may survive a vacated turn (a save between turns), when the next unit may be its target.
        if (combat.Lunging is { } grant)
        {
            if (combat.BeforeRound1)
            {
                throw new ArgumentException(
                    "Invalid combat: lunging must be null before round 1; no unit has had a turn.", nameof(combat));
            }

            if (grant.Used < 0 || grant.Used > PropertyRules.LungingSquares)
            {
                throw new ArgumentException(
                    $"Invalid combat: lunging has used {grant.Used} squares; it is 0 to {PropertyRules.LungingSquares}.",
                    nameof(combat));
            }

            if (!combat.TurnVacated && grant.Target == combat.CurrentUnit)
            {
                throw new ArgumentException(
                    $"Invalid combat: lunging names unit {grant.Target.Value}, which holds the turn.", nameof(combat));
            }
        }
    }

    private static void CheckOwnTurnList(CombatState combat, ImmutableArray<UnitId> list, string name)
    {
        CheckIdSet(list, name, "Invalid combat: ", nameof(combat));
        if (combat.BeforeRound1 && list.Length > 0)
        {
            throw new ArgumentException($"Invalid combat: {name} must be empty before round 1; no unit has had a turn.", nameof(combat));
        }

        if (!combat.BeforeRound1 && !combat.TurnVacated && list.Contains(combat.CurrentUnit))
        {
            throw new ArgumentException(
                $"Invalid combat: {name} lists unit {combat.CurrentUnit.Value}, which holds the turn.", nameof(combat));
        }
    }

    /// <summary>
    /// The structure of a suspended use (M1-11 plan call 12), the part of the check that needs no rules (the rest is
    /// <c>Resolution.Continue</c>'s): a <see cref="DecisionKind.Reaction"/> decision, whose options are <c>[0, 1]</c>, is
    /// pending exactly when one of <paramref name="resolution"/> and <paramref name="moving"/> is set, never both
    /// (M1-14b plan call 7; a suspended step is checked by <see cref="CheckMoving"/>, and needs a reaction decision), and
    /// a <see cref="DecisionKind.OnHit"/> decision, with option 0 and one or more of 1, 2 (M1-20f) and 3 (M1-21e), ascending,
    /// or a <see cref="DecisionKind.OnHitTalent"/> decision, with two options or more, ascending from 0 (M1-21c), exactly when
    /// <paramref name="resolution"/> is (M1-16b-2 Task 16); a frame needs combat; its ability and candidate are content
    /// ids; its target is one of the three shapes, well formed; its user is in the state; its locked units are in unit
    /// order, each once, and <see cref="AbilityFrame.Index"/> is within them; the roll is well formed (faces 1 to 20, a
    /// second die exactly when the mode is not normal) in the setup's mode. Under a reaction decision, the window is
    /// defined, and a save difficulty is held exactly for the own-save window; the reactor <c>Locked[Index]</c> is a party
    /// unit in the state (AB 7.3: only the party is asked), its reaction unused, holding the candidate; and the decision
    /// names the reactor, on its square. Under an on-hit decision (ruling 4; plan calls 17 and 19), the frame has no
    /// window and no save difficulty, holds an attack mode, and its setup and roll hit; the user is a party unit holding
    /// the candidate, and holds the turn or, before round 1, is the opener; and the decision names the user, on its
    /// square. An on-hit decision that offers option 2 needs the user's Momentum on the unit hit (M1-20f), and one that offers
    /// option 3 a user with a class (M1-21e). A talent's decision is an on-hit decision in all else but the
    /// candidate, which is a talent the user holds; its frame also names a taken charge the user holds and a defined payer, and a user that paid with Momentum holds none
    /// (<see cref="CheckTaken"/>). Any other frame names no taken charge and no payer. In all three, the held events (M1-12a plan call 12) are initialised, each one of the closed set a suspended use can
    /// hold (<see cref="UnitDied"/>, <see cref="UnitMoved"/>, <see cref="AbilityResolved"/> with a content id,
    /// <see cref="ConditionApplied"/> and <see cref="ConditionEnded"/> with a positive seq, a content id and, for an end, a
    /// defined reason, and <see cref="TurnStartLost"/> with a count of at least 1), whose units need not be in the state (a
    /// held <see cref="UnitDied"/>'s unit is gone). A frame with an attack mode (M1-16b-2 Task 15) rolls Strength or
    /// Dexterity, holds no weapon or one of id 1 or more, and does not aim; a frame without one holds no weapon, roll ability
    /// or aim. A weapon frame's secondary target (M1-16c-2 lead's call 7) is neither the user nor
    /// <c>Locked[Index]</c>. Under a reaction decision it is the asked reactor (so a party unit in the state); under an on-hit
    /// decision (M1-20d) it is the unit a Cleave hit: in the state, not of the user's faction, and the user holds the
    /// candidate. Its primary Exploit is at least 0, and 0 without a secondary target. Any other frame holds no verb opt-out, secondary target or primary
    /// Exploit. Throws
    /// <see cref="ArgumentException"/> naming the problem.
    /// </summary>
    private static void CheckResolution(
        ImmutableArray<Unit> units, CombatState? combat, PendingDecision? pending, AbilityFrame? resolution, MoveFrame? moving,
        ImmutableArray<ItemInstance> items)
    {
        const string param = "resolution";
        bool reaction = pending?.Kind == DecisionKind.Reaction;
        bool talent = pending?.Kind == DecisionKind.OnHitTalent; // M1-21c: an on-hit decision with a taken charge
        bool onHit = talent || pending?.Kind == DecisionKind.OnHit;
        bool asking = reaction || onHit;
        if (reaction && !Lists(pending!.Options, 0, 1))
        {
            throw new ArgumentException(
                "Invalid pending decision: a reaction decision's options are [0, 1] (decline, take).", nameof(pending));
        }

        // M1-20f: 2 takes the candidate free, for Momentum. M1-21e: 3 takes it with Practised Hand (CheckOnHit has both).
        if (onHit && !talent && (!Ascends(pending!.Options) || pending.Options[^1] > 3))
        {
            throw new ArgumentException(
                "Invalid pending decision: an on-hit decision's options are 0 (decline) and one or more of 1 (take), 2 (take free) and 3 (take with Practised Hand), ascending.",
                nameof(pending));
        }

        // M1-21c: which options the talent gives needs the rules, so the load checks their shape alone.
        if (talent && !Ascends(pending!.Options))
        {
            throw new ArgumentException(
                "Invalid pending decision: a talent decision has two options or more, ascending from 0.", nameof(pending));
        }

        static bool Lists(ImmutableArray<int> options, params int[] wanted) => !options.IsDefault && options.AsSpan().SequenceEqual(wanted);

        static bool Ascends(ImmutableArray<int> options)
        {
            if (options.IsDefault || options.Length < 2 || options[0] != 0)
            {
                return false;
            }

            for (int k = 1; k < options.Length; k++)
            {
                if (options[k] <= options[k - 1])
                {
                    return false;
                }
            }

            return true;
        }

        // M1-14b plan call 7: a pending reaction decision holds exactly one frame, a suspended use or a suspended step.
        if (resolution is not null && moving is not null)
        {
            throw new ArgumentException("Invalid run: both an ability use and a step are suspended; at most one frame is held.", nameof(moving));
        }

        if (moving is not null)
        {
            CheckMoving(units, combat, pending, moving);
            return;
        }

        if (resolution is null)
        {
            if (reaction)
            {
                throw new ArgumentException("Invalid run: a reaction decision is pending with no suspended ability use or step.", param);
            }

            if (onHit)
            {
                throw new ArgumentException("Invalid run: an on-hit decision is pending with no suspended ability use.", param);
            }

            return;
        }

        if (!asking)
        {
            throw new ArgumentException("Invalid run: an ability use is suspended with no reaction, on-hit or talent decision pending.", param);
        }

        if (combat is null)
        {
            throw new ArgumentException("Invalid run: an ability use is suspended out of combat; only a combat roll can ask.", param);
        }

        var f = resolution;
        if (f.AbilityId is null || !ContentId.IsValid(f.AbilityId))
        {
            throw new ArgumentException($"Invalid frame: ability '{f.AbilityId}' is not a content id ([a-z0-9_.:-]).", param);
        }

        if (f.Candidate is null || !ContentId.IsValid(f.Candidate))
        {
            throw new ArgumentException($"Invalid frame: candidate '{f.Candidate}' is not a content id ([a-z0-9_.:-]).", param);
        }

        if (!talent && (f.Taken is not null || f.Payer is not null))
        {
            throw new ArgumentException("Invalid frame: only a frame that asks about a talent names a taken charge or its payer.", param);
        }

        switch (f.Target)
        {
            case UnitsTarget { Units.IsDefault: false }:
            case PointTarget:
            case AimTarget aim when Enum.IsDefined(aim.Aim):
            case SelfTarget:
                break;
            default:
                throw new ArgumentException("Invalid frame: the target is missing or malformed.", param);
        }

        if (!units.Any(u => u.Id == f.User))
        {
            throw new ArgumentException($"Invalid frame: the user {f.User.Value} is not in the state.", param);
        }

        if (f.Locked.IsDefault)
        {
            throw new ArgumentException("Invalid frame: the locked units are uninitialised.", param);
        }

        for (int k = 1; k < f.Locked.Length; k++)
        {
            if (f.Locked[k - 1].Value >= f.Locked[k].Value)
            {
                throw new ArgumentException(
                    $"Invalid frame: locked units must be in unit order, each once ({f.Locked[k - 1].Value} then {f.Locked[k].Value}).", param);
            }
        }

        if (f.Index < 0 || f.Index >= f.Locked.Length)
        {
            throw new ArgumentException($"Invalid frame: index {f.Index} is outside the {f.Locked.Length} locked units.", param);
        }

        if (reaction)
        {
            if (f.Window is not { } window || !Enum.IsDefined(window))
            {
                throw new ArgumentException("Invalid frame: unknown reaction window.", param);
            }

            // M1-17e lead's call 19: a frame's window is written by name and only ever an attack roll's or an own save's.
            if (window is not (ReactionTrigger.AttackRoll or ReactionTrigger.OwnSave))
            {
                throw new ArgumentException("Invalid frame: a reaction window is attackRoll or ownSave.", param);
            }

            if ((window == ReactionTrigger.OwnSave) != f.SaveDifficulty.HasValue)
            {
                throw new ArgumentException("Invalid frame: a save difficulty is held exactly for an own-save window.", param);
            }
        }
        else if (f.Window is not null || f.SaveDifficulty is not null)
        {
            // Ruling 4 (plan call 17): an on-hit frame opens no window; a weapon attack holds no save difficulty.
            throw new ArgumentException("Invalid frame: an on-hit frame holds no reaction window and no save difficulty.", param);
        }

        var roll = f.Roll;
        static bool Face(int n) => n >= 1 && n <= 20;
        if (!Enum.IsDefined(roll.Mode) || !Enum.IsDefined(f.Setup.Mode) || roll.Mode != f.Setup.Mode
            || !Face(roll.First)
            || (roll.Mode == RollMode.Normal) != (roll.Second is null)
            || (roll.Second is { } second && !Face(second)))
        {
            throw new ArgumentException("Invalid frame: the roll is malformed or not in the setup's mode.", param);
        }

        if (reaction)
        {
            CheckReactor(units, pending!, f, param);
        }
        else
        {
            CheckOnHit(units, combat, pending!, f, items, param);
        }

        // M1-16b-2 Task 15 (plan calls 7 and 21): a weapon attack's frame rolls Strength or Dexterity, with a held weapon
        // instance or none, and may aim (M1-16c-2 Task 9; the resume checks it against its plan); any other frame holds
        // none of the weapon fields.
        if (f.Mode is { } mode)
        {
            if (!Enum.IsDefined(mode))
            {
                throw new ArgumentException("Invalid frame: unknown attack mode.", param);
            }

            if (f.AttackAbility is not (Ability.Strength or Ability.Dexterity))
            {
                throw new ArgumentException($"Invalid frame: a weapon attack rolls Strength or Dexterity, not '{f.AttackAbility}'.", param);
            }

            if (f.Weapon is < 1)
            {
                throw new ArgumentException($"Invalid frame: weapon instance {f.Weapon} is below 1.", param);
            }

            // M1-16c-2 lead's call 7: a Cleave follow-up's frame names its second target, which is the asked reactor or, on
            // an on-hit frame (M1-20d), the unit it hit (CheckOnHit), and carries the primary's Exploit dice; any other
            // weapon frame names none and carries 0.
            if (f.Secondary is { } secondary)
            {
                if (secondary == f.User || secondary == f.Locked[f.Index])
                {
                    throw new ArgumentException(
                        $"Invalid frame: the secondary target {secondary.Value} is the user or the primary target.", param);
                }
            }

            if (f.PrimaryExploit < 0 || (f.PrimaryExploit != 0 && f.Secondary is null))
            {
                throw new ArgumentException(
                    $"Invalid frame: primary Exploit {f.PrimaryExploit} must not be negative, and is 0 without a secondary target.", param);
            }
        }
        else if (f.Weapon is not null || f.AttackAbility is not null || f.Aim)
        {
            throw new ArgumentException("Invalid frame: only a weapon attack's frame holds a weapon, a roll ability or an aim.", param);
        }
        else if (f.DeclineVerb || f.Secondary is not null || f.PrimaryExploit != 0)
        {
            throw new ArgumentException(
                "Invalid frame: only a weapon attack's frame declines a verb, names a secondary target or carries a primary Exploit.", param);
        }

        CheckHeld(f.Held, param);
    }

    // The asked reactor of a reaction frame (AB 7.3): a party unit in the state, its reaction unused, holding the
    // candidate, named by the decision on its square. A Cleave follow-up's reactor is its secondary target (M1-16c-2
    // lead's call 7), so this also holds that target to the state. The candidate "verb.parry" (M1-16d-1 lead's call 2) is
    // a weapon verb, not a held ability: it is accepted only on a weapon attack's frame (an attack mode held) of an attack
    // roll; whether the reactor still has a Parry weapon needs the rules, and Resolution.Continue checks it.
    private static void CheckReactor(ImmutableArray<Unit> units, PendingDecision pending, AbilityFrame f, string param)
    {
        var reactorId = f.Secondary ?? f.Locked[f.Index];
        var reactor = units.FirstOrDefault(u => u.Id == reactorId)
            ?? throw new ArgumentException($"Invalid frame: the reactor {reactorId.Value} is not in the state.", param);
        if (reactor.Faction != Faction.Party)
        {
            throw new ArgumentException($"Invalid frame: the reactor {reactorId.Value} is a {reactor.Faction} unit; only the party is asked.", param);
        }

        if (reactor.Budget.ReactionUsed)
        {
            throw new ArgumentException($"Invalid frame: the reactor {reactorId.Value} has used its reaction.", param);
        }

        if (string.Equals(f.Candidate, VerbIds.Parry, StringComparison.Ordinal))
        {
            if (f.Window != ReactionTrigger.AttackRoll || f.Mode is null)
            {
                throw new ArgumentException(
                    $"Invalid frame: the candidate '{f.Candidate}' is asked only on a weapon attack's attack roll.", param);
            }
        }
        else if (reactor.Abilities.IndexOf(f.Candidate, StringComparer.Ordinal) < 0)
        {
            throw new ArgumentException($"Invalid frame: the reactor {reactorId.Value} does not hold '{f.Candidate}'.", param);
        }

        if (pending.Unit != reactorId || pending.Source != reactor.Pos)
        {
            throw new ArgumentException(
                $"Invalid frame: the reaction decision must name the reactor {reactorId.Value} on its square ({reactor.Pos.X}, {reactor.Pos.Y}).", param);
        }
    }

    // The user of an on-hit frame (ruling 4; owner answer 2; the owner's 2026-12-09 answer on plan call 19): a weapon attack's
    // (an attack mode is held) whose setup and roll hit; the user is a party unit in the state holding the candidate, on
    // its own turn (it holds the current, not vacated, slot) or as the opener before round 1; the decision names the
    // user, on its square. M1-16e-3 lead's call 20: the load holds no rules, so a candidate the user does not hold is
    // accepted when the frame's weapon is an item (looked up by id among `items`, tolerantly: CheckItems runs after) in a
    // hand of the user's active set, which may grant it; the runtime re-checks the grant with rules (ContinueOnHit).
    // M1-20d: a frame that names a secondary target asks about a Cleave's hit on it: a unit in the state, not of the party,
    // and the candidate is held, since a weapon's grants never act on a Cleave. M1-21c: a talent's decision is held to the
    // same, but its candidate is a talent, which CheckTaken checks with the taken charge and its payer.
    private static void CheckOnHit(
        ImmutableArray<Unit> units, CombatState combat, PendingDecision pending, AbilityFrame f, ImmutableArray<ItemInstance> items,
        string param)
    {
        if (f.Mode is null)
        {
            throw new ArgumentException("Invalid frame: an on-hit frame is a weapon attack's and holds an attack mode.", param);
        }

        if (!Contests.ResolveAttack(f.Setup, f.Roll).Hit)
        {
            throw new ArgumentException("Invalid frame: an on-hit frame's setup and roll must hit.", param);
        }

        var user = units.First(u => u.Id == f.User);
        if (user.Faction != Faction.Party)
        {
            throw new ArgumentException($"Invalid frame: the on-hit user {user.Id.Value} is a {user.Faction} unit; only the party is asked.", param);
        }

        if (f.Secondary is { } second)
        {
            var struck = units.FirstOrDefault(u => u.Id == second)
                ?? throw new ArgumentException($"Invalid frame: the secondary target {second.Value} is not in the state.", param);
            if (struck.Faction == user.Faction)
            {
                throw new ArgumentException(
                    $"Invalid frame: the secondary target {second.Value} of an on-hit frame is of the user's faction.", param);
            }
        }

        // M1-20f (VG 6.7): the first question offers a free take on the unit the user holds Momentum against. Whether the
        // candidate is one that Momentum takes needs the rules (ContinueOnHit). A talent's options are moves or a Shove, so
        // its 2 is no free take and its 3 no take with Practised Hand.
        bool talent = pending.Kind == DecisionKind.OnHitTalent;
        if (!talent && pending.Options.Contains(2) && user.Momentum?.Target != (f.Secondary ?? f.Locked[f.Index]))
        {
            throw new ArgumentException(
                $"Invalid frame: the on-hit decision offers a free take, but the user {user.Id.Value} holds no momentum on the unit it hit.", param);
        }

        // M1-21e (VG 8.1): only a class gives Practised Hand. Whether the user's does, and has its use left, needs the rules.
        if (!talent && pending.Options.Contains(3) && user.Class is null)
        {
            throw new ArgumentException(
                $"Invalid frame: the on-hit decision offers Practised Hand, but the user {user.Id.Value} has no class.", param);
        }

        if (talent)
        {
            CheckTaken(user, f, param);
        }
        else if (user.Abilities.IndexOf(f.Candidate, StringComparer.Ordinal) < 0)
        {
            if (f.Secondary is not null)
            {
                throw new ArgumentException(
                    $"Invalid frame: the on-hit user {user.Id.Value} does not hold '{f.Candidate}', and no weapon grants one on a Cleave.", param);
            }

            if (f.Weapon is not { } weapon)
            {
                throw new ArgumentException(
                    $"Invalid frame: the on-hit user {user.Id.Value} does not hold '{f.Candidate}', and its frame names no weapon.", param);
            }

            bool inHand = false;
            foreach (var item in items)
            {
                if (item.Id == weapon)
                {
                    inHand = item.Location is WeaponSetSlot slot && slot.Unit == user.Id && slot.Set == user.ActiveSet;
                    break;
                }
            }

            if (!inHand)
            {
                throw new ArgumentException(
                    $"Invalid frame: the on-hit user {user.Id.Value} does not hold '{f.Candidate}', and its weapon [{weapon}] is not in a hand of its active set.",
                    param);
            }
        }

        // No unit holds the turn before round 1 (CombatState.HoldsTurn): there only the opener is asked.
        bool turn = !combat.BeforeRound1 && !combat.TurnVacated && combat.Current < combat.Order.Length && combat.Order[combat.Current] == user.Id;
        bool opener = combat.BeforeRound1 && user.Opener is not null;
        if (!turn && !opener)
        {
            throw new ArgumentException(
                $"Invalid frame: the on-hit user {user.Id.Value} neither holds the turn nor is the opener before round 1.", param);
        }

        if (pending.Unit != user.Id || pending.Source != user.Pos)
        {
            throw new ArgumentException(
                $"Invalid frame: the on-hit decision must name the user {user.Id.Value} on its square ({user.Pos.X}, {user.Pos.Y}).", param);
        }
    }

    // What a frame that asks about a talent names (M1-21c): a talent the user holds, the charge the hit has taken, which the
    // user holds as an ability, and what paid for it. Momentum pays by ending, so a user that paid with it holds none. Whether
    // the talent changes that charge needs the rules.
    private static void CheckTaken(Unit user, AbilityFrame f, string param)
    {
        if (user.Class is not { } held || held.Talents.IndexOf(f.Candidate, StringComparer.Ordinal) < 0)
        {
            throw new ArgumentException($"Invalid frame: the on-hit user {user.Id.Value} does not hold the talent '{f.Candidate}'.", param);
        }

        if (f.Taken is null || user.Abilities.IndexOf(f.Taken, StringComparer.Ordinal) < 0)
        {
            throw new ArgumentException($"Invalid frame: the on-hit user {user.Id.Value} does not hold the taken charge '{f.Taken}'.", param);
        }

        if (f.Payer is not { } payer || !Enum.IsDefined(payer))
        {
            throw new ArgumentException("Invalid frame: a taken charge has a payer.", param);
        }

        if (payer == ChargePayer.Momentum && user.Momentum is not null)
        {
            throw new ArgumentException(
                $"Invalid frame: the taken charge was paid with Momentum, but the user {user.Id.Value} still holds one.", param);
        }
    }

    /// <summary>
    /// The structure of a suspended step (M1-14b plan call 7; M1-16d-2 lead's calls 1 and 28), in either phase, the part of
    /// the check that needs no rules. The rest is checked when the decision is answered (<c>Engine.ResolveMoveReaction</c>).
    /// A <see cref="MovePhase.Leave"/> frame (an opportunity attack, before the step): the candidate is a leaveZone
    /// reaction, the reactor still provokes (its zone holds the mover's square and not the step's, the mover not exempt),
    /// and the step still passes the move check. An <see cref="MovePhase.Enter"/> frame (a Receive, after the step):
    /// <c>verb.receive</c> is a built reaction verb, the step's start rebuilt from the mover's square and the direction is
    /// on the map and walkable and, for a drag, holds the dragged unit, and the reactor still Receives the step (its zone
    /// holds the mover's square and not the start, the mover not exempt judged at the start, the Receive offered). An
    /// Enter frame asking about Kiter's Step (M1-16e-4 lead's call 13): <c>prop.kiters_step</c> is a property with a
    /// reaction descriptor, the start rebuilt and the drag checked as for Receive, and the reactor is still offered the
    /// step (<c>Threat.KiterOffered</c>: the trigger, the holder gates, a payer in its active set and a square). Here:
    /// a <see cref="DecisionKind.Reaction"/> decision is pending;
    /// the frame needs combat past the before-round-1 marker; its direction and phase are defined; its mover is in the
    /// state and holds the turn (the current, not vacated, slot); its reactor is a party unit in the state (AB 7.3: only the
    /// party is asked), not of the mover's faction, its reaction unused; its candidate is a content id; an
    /// <see cref="MovePhase.Enter"/> frame asks about <c>verb.receive</c> or <c>prop.kiters_step</c> (M1-16d-2 lead's call
    /// 1; M1-16e-4 lead's call 13), with no item test (Critic B1); a <see cref="MovePhase.Leave"/> frame asks about
    /// neither, and its candidate is held by the reactor (Receive is a weapon verb, held as no ability); the decision
    /// names the reactor, on its square; and the held events are the closed set a suspended use holds
    /// (<see cref="CheckHeld"/>). Throws <see cref="ArgumentException"/> naming the problem.
    /// </summary>
    private static void CheckMoving(ImmutableArray<Unit> units, CombatState? combat, PendingDecision? pending, MoveFrame f)
    {
        const string param = "moving";
        if (pending?.Kind != DecisionKind.Reaction)
        {
            throw new ArgumentException("Invalid run: a step is suspended with no reaction decision pending.", param);
        }

        if (combat is null)
        {
            throw new ArgumentException("Invalid run: a step is suspended out of combat; only a combat step provokes.", param);
        }

        if (combat.BeforeRound1)
        {
            throw new ArgumentException("Invalid run: a step is suspended before round 1; no unit has a turn to move in.", param);
        }

        if (!Enum.IsDefined(f.Dir))
        {
            throw new ArgumentException("Invalid move frame: unknown direction.", param);
        }

        if (!Enum.IsDefined(f.Phase))
        {
            throw new ArgumentException("Invalid move frame: unknown phase.", param);
        }

        var mover = units.FirstOrDefault(u => u.Id == f.Mover)
            ?? throw new ArgumentException($"Invalid move frame: the mover {f.Mover.Value} is not in the state.", param);
        if (combat.TurnVacated || combat.Current >= combat.Order.Length || combat.Order[combat.Current] != mover.Id)
        {
            throw new ArgumentException($"Invalid move frame: the mover {mover.Id.Value} does not hold the turn.", param);
        }

        var reactor = units.FirstOrDefault(u => u.Id == f.Reactor)
            ?? throw new ArgumentException($"Invalid move frame: the reactor {f.Reactor.Value} is not in the state.", param);
        if (reactor.Faction != Faction.Party)
        {
            throw new ArgumentException($"Invalid move frame: the reactor {reactor.Id.Value} is a {reactor.Faction} unit; only the party is asked.", param);
        }

        if (reactor.Faction == mover.Faction)
        {
            throw new ArgumentException($"Invalid move frame: the reactor {reactor.Id.Value} is of the mover's faction.", param);
        }

        if (reactor.Budget.ReactionUsed)
        {
            throw new ArgumentException($"Invalid move frame: the reactor {reactor.Id.Value} has used its reaction.", param);
        }

        if (f.Candidate is null || !ContentId.IsValid(f.Candidate))
        {
            throw new ArgumentException($"Invalid move frame: candidate '{f.Candidate}' is not a content id ([a-z0-9_.:-]).", param);
        }

        bool receive = string.Equals(f.Candidate, VerbIds.Receive, StringComparison.Ordinal);
        bool kiter = string.Equals(f.Candidate, PropertyRules.KitersStepId, StringComparison.Ordinal);
        if (f.Phase == MovePhase.Enter)
        {
            // M1-16d-2 lead's call 1: an Enter frame asks about Receive, a weapon verb the reactor holds as no ability; or
            // (M1-16e-4 lead's call 13; Critic B1) about Kiter's Step, a property: structure only, no item test, since the
            // save check has no rules. The answer re-checks the property, the payer and the square.
            if (!receive && !kiter)
            {
                throw new ArgumentException(
                    $"Invalid move frame: an Enter frame must ask about '{VerbIds.Receive}' or '{PropertyRules.KitersStepId}', not '{f.Candidate}'.",
                    param);
            }
        }
        else
        {
            if (receive)
            {
                throw new ArgumentException($"Invalid move frame: a Leave frame cannot ask about '{VerbIds.Receive}'.", param);
            }

            if (kiter)
            {
                throw new ArgumentException(
                    $"Invalid move frame: a Leave frame cannot ask about '{PropertyRules.KitersStepId}'.", param);
            }

            if (reactor.Abilities.IndexOf(f.Candidate, StringComparer.Ordinal) < 0)
            {
                throw new ArgumentException($"Invalid move frame: the reactor {reactor.Id.Value} does not hold '{f.Candidate}'.", param);
            }
        }

        if (pending.Unit != reactor.Id || pending.Source != reactor.Pos)
        {
            throw new ArgumentException(
                $"Invalid move frame: the reaction decision must name the reactor {reactor.Id.Value} on its square ({reactor.Pos.X}, {reactor.Pos.Y}).", param);
        }

        CheckHeld(f.Held, param);
    }

    /// <summary>
    /// The held events of a suspended use or step (M1-12a plan call 12; M1-14b plan call 7): initialised, each one of the
    /// closed set (<see cref="UnitDied"/>, <see cref="UnitMoved"/>, <see cref="AbilityResolved"/> with a content id,
    /// <see cref="ConditionApplied"/> and <see cref="ConditionEnded"/> with a positive seq, a content id and, for an end, a
    /// defined reason, and <see cref="TurnStartLost"/> with a count of at least 1), whose units need not be in the state.
    /// </summary>
    private static void CheckHeld(ImmutableArray<GameEvent> events, string param)
    {
        if (events.IsDefault)
        {
            throw new ArgumentException("Invalid frame: the held events are uninitialised.", param);
        }

        foreach (var held in events)
        {
            switch (held)
            {
                case UnitDied:
                case UnitMoved:
                case AbilityResolved { AbilityId: { } id } when ContentId.IsValid(id):
                case ConditionApplied { Seq: > 0, ConditionId: { } applied } when ContentId.IsValid(applied):
                case ConditionEnded { Seq: > 0, ConditionId: { } ended, Reason: var reason } when ContentId.IsValid(ended) && Enum.IsDefined(reason):
                case TurnStartLost { ThisFight: >= 1 }:
                    break;
                case null:
                    throw new ArgumentException("Invalid frame: a held event is null.", param);
                default:
                    throw new ArgumentException($"Invalid frame: a suspended command does not hold a {held.GetType().Name} event like this one.", param);
            }
        }
    }

    /// <summary>
    /// Checks <paramref name="floor"/> against the route (M1-12b plan call 24): 1 to
    /// <see cref="RunConfig.RouteFloorCount"/>. Throws <see cref="ArgumentException"/> naming the problem; the save loader
    /// applies it.
    /// </summary>
    internal static void CheckFloor(int floor, RunConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (floor < 1 || floor > config.RouteFloorCount)
        {
            throw new ArgumentException(
                $"Invalid run: floor {floor} is outside the route (1 to {config.RouteFloorCount}).", nameof(floor));
        }
    }

    /// <summary>
    /// The inventory fields, for structure only (M1-15a plan call 2; M1-15b plan call 1); the save loader applies it.
    /// Rules-aware checks (beltable, capacity, weapon-set legality) are queries, not load checks.
    /// <paramref name="nextItemId"/> is at least 1, and <paramref name="fightCount"/> is not negative. The items are
    /// initialised and none is null; their ids strictly increase, each from 1 to below <paramref name="nextItemId"/>; each
    /// record is a content id; each has a location; its stack size is at least 1, its spent count from 0 to below the stack
    /// size, its origin channel defined and its origin floor not negative; its pool spends (M1-16e-3) are held as a unit's
    /// are: each pool id a content id, each count at least 1, listed by pool id in ordinal order, each pool once. A ground spot is a walkable square of
    /// <paramref name="map"/> with a fight id from 0 to <paramref name="fightCount"/> (0 out of combat); a claim has a fight
    /// id from 1 to <paramref name="fightCount"/>; a carried item is held by an enemy unit in <paramref name="units"/>; any
    /// other unit-held location names a party unit there, with a defined set and hand and an index that is not negative;
    /// no two items share a unit slot (<see cref="ItemLocation.SameSlot"/>). <paramref name="coin"/> is not negative. There
    /// is deliberately no check tying a fight in progress to a fight count of at least 1 (M1-15b plan call 1). Throws
    /// <see cref="ArgumentException"/> naming <c>nextItemId</c>, <c>fightCount</c>, <c>items</c> or <c>coin</c>.
    /// </summary>
    internal static void CheckItems(
        GridMap map, ImmutableArray<Unit> units, ImmutableArray<ItemInstance> items, int nextItemId, int coin, int fightCount)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (nextItemId < 1)
        {
            throw new ArgumentException($"Invalid run: nextItemId {nextItemId} is below 1.", nameof(nextItemId));
        }

        if (fightCount < 0)
        {
            throw new ArgumentException($"Invalid run: fightCount {fightCount} is negative.", nameof(fightCount));
        }

        if (items.IsDefault)
        {
            throw new ArgumentException("Invalid items: the items are uninitialised; use an empty array.", nameof(items));
        }

        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i] ?? throw new ArgumentException("Invalid items: an item is null.", nameof(items));
            string who = $"Invalid item {item.Id}: ";
            if (item.Id < 1 || item.Id >= nextItemId)
            {
                throw new ArgumentException($"{who}the id is outside 1 to below nextItemId {nextItemId}.", nameof(items));
            }

            if (i > 0 && items[i - 1] is { } before && before.Id >= item.Id)
            {
                throw new ArgumentException(
                    $"{who}items must be in id order, each once ({before.Id} then {item.Id}).", nameof(items));
            }

            if (item.Record is null || !ContentId.IsValid(item.Record))
            {
                throw new ArgumentException($"{who}record '{item.Record}' is not a content id ([a-z0-9_.:-]).", nameof(items));
            }

            if (item.StackMax < 1)
            {
                throw new ArgumentException($"{who}stackMax {item.StackMax} is below 1.", nameof(items));
            }

            if (item.Spent < 0 || item.Spent >= item.StackMax)
            {
                throw new ArgumentException(
                    $"{who}spent {item.Spent} is outside 0 to below stackMax {item.StackMax}.", nameof(items));
            }

            if (!Enum.IsDefined(item.Origin.Channel))
            {
                throw new ArgumentException($"{who}unknown origin channel.", nameof(items));
            }

            if (item.Origin.Floor < 0)
            {
                throw new ArgumentException($"{who}origin floor {item.Origin.Floor} is negative.", nameof(items));
            }

            CheckItemPools(item, who);

            CheckLocation(map, units, item, who, fightCount);
            for (int j = 0; j < i; j++)
            {
                if (ItemLocation.SameSlot(items[j].Location, item.Location))
                {
                    throw new ArgumentException($"{who}shares its slot with item {items[j].Id}.", nameof(items));
                }
            }
        }

        if (coin < 0)
        {
            throw new ArgumentException($"Invalid run: coin {coin} is negative.", nameof(coin));
        }
    }

    /// <summary>
    /// Refuses a negative turn id (M1-16b-2) and a unit whose <see cref="Unit.LastUsed"/> or <see cref="Unit.EmpowerMarks"/>
    /// holds an id above it; and an Empower mark of the current turn on a unit that does not hold it (M1-20e), because only
    /// the turn's holder gains one. Between turns (<see cref="CombatState.TurnVacated"/>) the last holder still has its marks.
    /// </summary>
    internal static void CheckTurnIds(long turnId, ImmutableArray<Unit> units, CombatState? combat)
    {
        if (turnId < 0)
        {
            throw new ArgumentException("Invalid save: the turn id is negative.", nameof(turnId));
        }

        foreach (var unit in units)
        {
            foreach (var use in unit.LastUsed)
            {
                if (use.TurnId > turnId)
                {
                    throw new ArgumentException(
                        $"Invalid save: unit {unit.Id.Value} used '{use.Key}' on turn {use.TurnId}, after the current turn {turnId}.",
                        nameof(units));
                }
            }

            foreach (var mark in unit.EmpowerMarks)
            {
                if (mark.TurnId > turnId)
                {
                    throw new ArgumentException(
                        $"Invalid save: unit {unit.Id.Value} holds a '{mark.Verb}' empower mark of turn {mark.TurnId}, after the current turn {turnId}.",
                        nameof(units));
                }

                if (mark.TurnId == turnId && combat is { TurnVacated: false } fight && !fight.HoldsTurn(unit.Id))
                {
                    throw new ArgumentException(
                        $"Invalid save: unit {unit.Id.Value} holds a '{mark.Verb}' empower mark of the current turn, which is not its own.",
                        nameof(units));
                }
            }
        }
    }

    /// <summary>Refuses a negative supply (M1-18b). A supply above the cap is legal: the cap is tuning, which may change.</summary>
    internal static void CheckSupply(int supply)
    {
        if (supply < 0)
        {
            throw new ArgumentException($"Invalid run: supply {supply} is negative.", nameof(supply));
        }
    }

    /// <summary>
    /// Refuses a rest mark (M1-18c) the run cannot have made: a tick or a fight count that is negative or above the run's own.
    /// </summary>
    internal static void CheckRested(RestMark? rested, long tick, int fightCount)
    {
        if (rested is not { } mark)
        {
            return;
        }

        if (mark.Tick < 0 || mark.Tick > tick)
        {
            throw new ArgumentException(
                $"Invalid run: the rest mark's tick {mark.Tick} is not between 0 and the run's tick {tick}.", nameof(rested));
        }

        if (mark.FightCount < 0 || mark.FightCount > fightCount)
        {
            throw new ArgumentException(
                $"Invalid run: the rest mark's fight count {mark.FightCount} is not between 0 and the run's fight count {fightCount}.",
                nameof(rested));
        }
    }

    /// <summary>
    /// Refuses experience (M1-21f) the run cannot hold: a negative total; the Forecourt's flag on a total below
    /// <see cref="ExperienceRules.ForecourtTotal"/>, since nothing lowers a total; banked shares that are not sorted by unit,
    /// each once, or whose unit is still in the state, or that are out of a share's bounds; and, with no fight and no run end, a
    /// bank with no decision pending or a level-up, where it would have been paid. It also holds the level-up to the run
    /// (<see cref="ClassModel.LevelUps"/>): a level that the experience gives <paramref name="hero"/> in such a state is refused
    /// when no decision is pending, and a pending <see cref="DecisionKind.LevelUp"/> is refused when it is not the hero's, when no
    /// level is owed, when its source is not the hero's square, and when its options do not run from 0. That their number is
    /// that of the class's picks needs the rules, so the answer checks it.
    /// </summary>
    internal static void CheckExperience(
        ImmutableArray<Unit> units, UnitId? hero, CombatState? combat, RunEnd? ended, PendingDecision? pending, int experience,
        ImmutableArray<BankedShare> banked, bool toppedUp)
    {
        if (experience < 0)
        {
            throw new ArgumentException($"Invalid run: experience {experience} is negative.", nameof(experience));
        }

        if (toppedUp && experience < ExperienceRules.ForecourtTotal)
        {
            throw new ArgumentException(
                $"Invalid run: the Forecourt Top-up has run, but experience {experience} is below {ExperienceRules.ForecourtTotal}.",
                nameof(toppedUp));
        }

        for (int i = 0; i < banked.Length; i++)
        {
            var (member, nominal, tenths) = banked[i];
            if (i > 0 && banked[i - 1].Member.Value >= member.Value)
            {
                throw new ArgumentException(
                    $"Invalid run: the banked shares must be sorted by unit, each once ({banked[i - 1].Member.Value} then {member.Value}).",
                    nameof(banked));
            }

            if (units.Any(u => u.Id == member))
            {
                throw new ArgumentException(
                    $"Invalid run: the share of unit {member.Value} is banked, but the unit is still in the state.", nameof(banked));
            }

            CheckShare(nominal, tenths, $"Invalid run: the banked share of unit {member.Value}", nameof(banked));
        }

        // No fight and no run end: here the settle loop pays the bank, then asks about a level, unless another decision waits.
        bool calm = combat is null && ended is null;
        if (!banked.IsEmpty && calm && pending is null or { Kind: DecisionKind.LevelUp })
        {
            throw new ArgumentException(
                "Invalid run: shares are banked outside combat, with no run end and no decision pending but a level-up; they are paid at once there.",
                nameof(banked));
        }

        var leveller = hero is { } id ? units.FirstOrDefault(u => u.Id == id) : null;
        bool owed = calm && leveller is not null && ClassModel.LevelUps.Owed(leveller, experience);
        if (owed && pending is null)
        {
            throw new ArgumentException(
                $"Invalid run: experience {experience} gives unit {leveller!.Id.Value} a level above {leveller.Stats.Level}, and no decision asks about it.",
                nameof(pending));
        }

        if (pending is { Kind: DecisionKind.LevelUp })
        {
            CheckLevelUp(pending, leveller, owed);
        }
    }

    // A pending level-up (M1-21f): what LevelUps.Request asks, but for the number of options, which needs the class.
    private static void CheckLevelUp(PendingDecision pending, Unit? hero, bool owed)
    {
        if (!owed || pending.Unit != hero!.Id)
        {
            throw new ArgumentException(
                $"Invalid run: a level-up of unit {pending.Unit.Value} is pending; a level-up is the hero's, out of combat, for a level that its experience gives.",
                nameof(pending));
        }

        if (pending.Source != hero.Pos)
        {
            throw new ArgumentException(
                $"Invalid run: the pending level-up's source is ({pending.Source.X}, {pending.Source.Y}); its source is the hero's square, ({hero.Pos.X}, {hero.Pos.Y}).",
                nameof(pending));
        }

        for (int i = 0; i < pending.Options.Length; i++)
        {
            if (pending.Options[i] != i)
            {
                throw new ArgumentException(
                    $"Invalid run: option {i} of the pending level-up is {pending.Options[i]}; its options are 0 and up, each once.",
                    nameof(pending));
            }
        }
    }

    // The bounds of a share (M1-21f), on a foe or banked; `who` names the share and the message goes on from it.
    private static void CheckShare(int nominal, int tenths, string who, string param)
    {
        if (nominal is < 0 or > ExperienceRules.Boss)
        {
            throw new ArgumentException($"{who} is worth {nominal}; a share is 0 to {ExperienceRules.Boss}.", param);
        }

        if (tenths is < ExperienceRules.MinTenths or > ExperienceRules.MaxTenths)
        {
            throw new ArgumentException(
                $"{who} has an expected level of {tenths} tenths; it is {ExperienceRules.MinTenths} to {ExperienceRules.MaxTenths}.",
                param);
        }
    }

    /// <summary>
    /// <see cref="CheckItems(GridMap, ImmutableArray{Unit}, ImmutableArray{ItemInstance}, int, int, int)"/> on
    /// <paramref name="s"/>'s own fields, for state-based callers.
    /// </summary>
    internal static void CheckItems(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        CheckItems(s.Map, s.Units, s.Items, s.NextItemId, s.Coin, s.FightCount);
    }

    // An item's pool spends, held to the rules of a unit's spent counts (M1-16e-3 lead's call 1).
    private static void CheckItemPools(ItemInstance item, string who)
    {
        const string param = "items";
        var pools = item.Pools;
        for (int k = 0; k < pools.Length; k++)
        {
            var pool = pools[k];
            if (pool.PoolId is null)
            {
                throw new ArgumentException($"{who}has a pool spend with no pool id.", param);
            }

            if (!ContentId.IsValid(pool.PoolId))
            {
                throw new ArgumentException(
                    $"{who}has a pool spend for '{pool.PoolId}', which is not a content id ([a-z0-9_.:-]).", param);
            }

            if (pool.Spent < 1)
            {
                throw new ArgumentException(
                    $"{who}has spent {pool.Spent} of pool '{pool.PoolId}'; a stored spent count must be at least 1.", param);
            }

            if (k > 0 && string.CompareOrdinal(pools[k - 1].PoolId, pool.PoolId) >= 0)
            {
                throw new ArgumentException(
                    $"{who}must list pool spends by pool id in ordinal order, each pool once ('{pools[k - 1].PoolId}' then '{pool.PoolId}').",
                    param);
            }
        }
    }

    private static void CheckLocation(GridMap map, ImmutableArray<Unit> units, ItemInstance item, string who, int fightCount)
    {
        const string param = "items";
        switch (item.Location)
        {
            case null:
                throw new ArgumentException($"{who}has no location.", param);
            case WeaponSetSlot w when !Enum.IsDefined(w.Set) || !Enum.IsDefined(w.Hand):
                throw new ArgumentException($"{who}names an unknown weapon set or hand.", param);
            case BeltSlot { Index: < 0 } b:
                throw new ArgumentException($"{who}belt index {b.Index} is negative.", param);
            case PackSlot { Index: < 0 } p:
                throw new ArgumentException($"{who}pack index {p.Index} is negative.", param);
            case GroundSpot g when !map.IsWalkable(g.Square):
                throw new ArgumentException(
                    $"{who}lies on square ({g.Square.X}, {g.Square.Y}), which is off the map or a wall.", param);
            case GroundSpot g when g.FightId < 0 || g.FightId > fightCount:
                throw new ArgumentException(
                    $"{who}was dropped in fight {g.FightId}, outside 0 to the fight count {fightCount}.", param);
            case ClaimedBy c when c.FightId < 1 || c.FightId > fightCount:
                throw new ArgumentException(
                    $"{who}was claimed in fight {c.FightId}, outside 1 to the fight count {fightCount}.", param);
        }

        if (item.Location.Holder is { } holder)
        {
            // M1-15b plan call 1: an enemy only carries; every other held place is a party unit's.
            var faction = item.Location is CarriedBy ? Faction.Enemy : Faction.Party;
            var unit = units.FirstOrDefault(u => u.Id == holder)
                ?? throw new ArgumentException($"{who}is held by unit {holder.Value}, which is not in the state.", param);
            if (unit.Faction != faction)
            {
                throw new ArgumentException(
                    $"{who}is held by unit {holder.Value}, a {unit.Faction} unit; a {item.Location.Kind} place is held by a {faction} unit.",
                    param);
            }
        }
    }

    /// <summary>
    /// The phase clock and the condition parts of <paramref name="effects"/>, for structure only (M1-12a plan calls 1 and
    /// 2); the save loader applies it. The phase is not negative and the step is defined. Each condition part has a value,
    /// turn count and charge count that are not negative, an applied phase from 0 to <paramref name="phase"/>, initialised
    /// terms in strictly ascending canonical order (<see cref="DurationTermOrder"/>), each of a good shape
    /// (<see cref="DurationTerm.CheckShape"/>), a recorded difficulty and no out-of-combat mark when a term rolls a repeat
    /// save, a defined source faction, and a sustainer that is another live instance; no holder has two instances with
    /// a condition part of one id (a bare carrier may repeat). Whether the id names a condition, and the own-turn mark's
    /// hard-like tier and the marked-hard mark's harmful, non-hard tier, need the rules (<c>Conditions.Read</c>). Throws <see cref="ArgumentException"/> naming the problem.
    /// </summary>
    internal static void CheckClock(long phase, ClockStep step, ImmutableArray<EffectInstance> effects, long nextEffectSeq)
    {
        if (phase < 0)
        {
            throw new ArgumentException($"Invalid run: phase {phase} is negative.", nameof(phase));
        }

        if (!Enum.IsDefined(step))
        {
            throw new ArgumentException("Invalid run: unknown clock step.", nameof(step));
        }

        for (int i = 0; i < effects.Length; i++)
        {
            var e = effects[i];
            if (e.Condition is not { } c)
            {
                continue;
            }

            string who = $"Invalid effect {e.Seq}: ";
            if (c.Value < 0 || c.TurnsCounted < 0 || c.Charges < 0)
            {
                throw new ArgumentException($"{who}a condition's value, turn count and charges are not negative.", nameof(effects));
            }

            if (c.AppliedPhase < 0 || c.AppliedPhase > phase)
            {
                throw new ArgumentException($"{who}applied phase {c.AppliedPhase} is outside 0 to the clock's {phase}.", nameof(effects));
            }

            if (c.Terms.IsDefault)
            {
                throw new ArgumentException($"{who}the terms are uninitialised.", nameof(effects));
            }

            for (int k = 0; k < c.Terms.Length; k++)
            {
                if (c.Terms[k] is null || (k > 0 && DurationTermOrder.Instance.Compare(c.Terms[k - 1], c.Terms[k]) >= 0))
                {
                    throw new ArgumentException($"{who}the terms must be in canonical order, each once.", nameof(effects));
                }

                if (DurationTerm.CheckShape(c.Terms[k], ContentJson.Item("terms", k), fallback: false) is { } shape)
                {
                    throw new ArgumentException($"{who}{shape.Field}: {shape.Message}", nameof(effects));
                }
            }

            if (DurationTerm.HasRepeatSave(c.Terms))
            {
                if (c.RecordedDifficulty is null)
                {
                    throw new ArgumentException($"{who}a repeat-save term needs a recorded difficulty.", nameof(effects));
                }

                if (c.OnOutOfCombatTerms)
                {
                    throw new ArgumentException($"{who}out-of-combat terms carry no repeat save (D-23).", nameof(effects));
                }
            }

            if (c.SourceFaction is { } faction && !Enum.IsDefined(faction))
            {
                throw new ArgumentException($"{who}unknown source faction.", nameof(effects));
            }

            if (c.SustainedBy is { } sustainer && (sustainer == e.Seq || !effects.Any(other => other.Seq == sustainer)))
            {
                throw new ArgumentException($"{who}sustainer {sustainer} is not another live instance.", nameof(effects));
            }

            for (int j = 0; j < i; j++)
            {
                var other = effects[j];
                if (other.Condition is not null && other.Holder == e.Holder && string.Equals(other.EffectId, e.EffectId, StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"{who}unit {e.Holder.Value} already holds {e.EffectId} (effect {other.Seq}); one instance per condition per holder.",
                        nameof(effects));
                }
            }
        }
    }

    // M1-16c-2 lead's call 2: a round mark exists only within a fight, stamped on a round the fight has reached.
    private static void CheckRoundMarks(ImmutableArray<Unit> units, CombatState? combat)
    {
        foreach (var unit in units)
        {
            foreach (var mark in unit.RoundMarks)
            {
                if (combat is null)
                {
                    throw new ArgumentException(
                        $"Invalid units: unit {unit.Id.Value} holds a '{mark.Key}' round mark outside combat.", nameof(units));
                }

                if (mark.Round > combat.Round)
                {
                    throw new ArgumentException(
                        $"Invalid units: unit {unit.Id.Value} holds a '{mark.Key}' round mark on round {mark.Round}, after the current round {combat.Round}.",
                        nameof(units));
                }
            }
        }
    }

    // M1-20e: an Empower mark lasts for a turn, so it exists only within a fight.
    private static void CheckEmpowerMarks(ImmutableArray<Unit> units, CombatState? combat)
    {
        foreach (var unit in units)
        {
            if (combat is null && !unit.EmpowerMarks.IsEmpty)
            {
                throw new ArgumentException(
                    $"Invalid units: unit {unit.Id.Value} holds a '{unit.EmpowerMarks[0].Verb}' empower mark outside combat.", nameof(units));
            }
        }
    }

    // M1-20f (VG 6.7): Momentum is set on the holder's own turn, by a Technique only a party unit with a class pays for, and
    // ends with its target or the fight. Both turn ends are left while the turn that set it runs, the opener's strike being part
    // of its round-1 turn; so one is left only once a turn of the holder's has ended. Whether the class gives Momentum, and
    // whether the holder is incapacitated, needs the rules, which a load does not have.
    private static void CheckMomentum(ImmutableArray<Unit> units, CombatState? combat)
    {
        foreach (var unit in units)
        {
            if (unit.Momentum is not { } momentum)
            {
                continue;
            }

            string who = $"Invalid units: unit {unit.Id.Value} holds momentum";
            if (combat is null)
            {
                throw new ArgumentException($"{who} outside combat.", nameof(units));
            }

            if (unit.Faction != Faction.Party || unit.Class is null)
            {
                throw new ArgumentException($"{who}; only a party unit with a class does.", nameof(units));
            }

            if (momentum.Target == unit.Id)
            {
                throw new ArgumentException($"{who} on itself.", nameof(units));
            }

            if (!units.Any(u => u.Id == momentum.Target))
            {
                throw new ArgumentException($"{who} on unit {momentum.Target.Value}, which is not in the state.", nameof(units));
            }

            if (momentum.TurnEndsLeft is < 1 or > Momentum.Fresh)
            {
                throw new ArgumentException($"{who} with {momentum.TurnEndsLeft} turn ends left; it is 1 or 2.", nameof(units));
            }

            if (momentum.TurnEndsLeft == Momentum.Fresh)
            {
                if (!combat.HoldsTurn(unit.Id) && unit.Opener is null)
                {
                    throw new ArgumentException($"{who} with 2 turn ends left off its own turn.", nameof(units));
                }
            }
            else if (combat.Round == 1 && combat.Order.IndexOf(unit.Id) >= combat.Current)
            {
                throw new ArgumentException($"{who} with 1 turn end left before its first turn end.", nameof(units));
            }
        }
    }

    // M1-11 plan call 6: a mark lives only on a unit whose round-1 turn has not started, one per faction.
    private static void CheckOpenerMarks(ImmutableArray<Unit> units, CombatState? combat)
    {
        for (int i = 0; i < units.Length; i++)
        {
            var unit = units[i];
            if (unit.Opener is null)
            {
                continue;
            }

            string who = $"Invalid units: unit {unit.Id.Value} has an opener mark";
            if (combat is null)
            {
                throw new ArgumentException($"{who} out of combat.", nameof(units));
            }

            if (combat.Round != 1)
            {
                throw new ArgumentException($"{who} in round {combat.Round}; a mark lasts only until round 1.", nameof(units));
            }

            int index = combat.Order.IndexOf(unit.Id);
            if (index < 0)
            {
                throw new ArgumentException($"{who} but is not in the turn order.", nameof(units));
            }

            bool unstarted = combat.BeforeRound1
                || index > combat.Current
                || (index == combat.Current && combat.TurnVacated);
            if (!unstarted)
            {
                throw new ArgumentException($"{who} but its round-1 turn has already started.", nameof(units));
            }

            for (int j = 0; j < i; j++)
            {
                if (units[j].Opener is not null && units[j].Faction == unit.Faction)
                {
                    throw new ArgumentException(
                        $"{who}, and so does unit {units[j].Id.Value}; a {unit.Faction} side has at most one opener.",
                        nameof(units));
                }
            }
        }
    }

    private static void CheckIdSet(ImmutableArray<UnitId> set, string name, string who, string units)
    {
        for (int k = 1; k < set.Length; k++)
        {
            if (set[k - 1].Value >= set[k].Value)
            {
                throw new ArgumentException(
                    $"{who}must list {name} by unit id in ascending order, each once ({set[k - 1].Value} then {set[k].Value}).", units);
            }
        }
    }

    /// <summary>
    /// <paramref name="set"/> with <paramref name="id"/> added, kept sorted by id with no duplicates (M1-14a plan call 1).
    /// An id already present returns the set unchanged.
    /// </summary>
    internal static ImmutableArray<UnitId> SortedInsert(ImmutableArray<UnitId> set, UnitId id)
    {
        if (set.IsDefault)
        {
            return [id];
        }

        int at = 0;
        while (at < set.Length && set[at].Value < id.Value)
        {
            at++;
        }

        return at < set.Length && set[at] == id ? set : set.Insert(at, id);
    }

    /// <summary>
    /// <paramref name="s"/> with <paramref name="unit"/>'s round mark for <paramref name="key"/> stamped on the fight's
    /// current round (M1-16c-2 lead's call 2; W 20.3): the marks kept key-sorted, each key once, an older stamp of the key
    /// replaced. Out of combat <paramref name="s"/> is returned unchanged: a round mark exists only within a fight.
    /// </summary>
    internal static GameState MarkRound(GameState s, UnitId unit, string key)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Combat is not { } combat)
        {
            return s;
        }

        var holder = s.FindUnit(unit) ?? throw new ArgumentException($"No unit {unit.Value}.", nameof(unit));
        var stamp = new RoundKeyUse(key, combat.Round);
        var marks = holder.RoundMarks;
        int at = 0;
        while (at < marks.Length && string.CompareOrdinal(marks[at].Key, key) < 0)
        {
            at++;
        }

        marks = at < marks.Length && string.Equals(marks[at].Key, key, StringComparison.Ordinal)
            ? marks.SetItem(at, stamp)
            : marks.Insert(at, stamp);
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(holder), holder with { RoundMarks = marks }) };
    }

    /// <summary>
    /// Whether <paramref name="unit"/> holds a live round mark for <paramref name="key"/>: one stamped on the fight's
    /// current round (M1-16c-2 lead's call 2). Always false out of combat or for a unit not in the state.
    /// </summary>
    internal static bool RoundMarked(GameState s, UnitId unit, string key)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Combat is not { } combat || s.FindUnit(unit) is not { } holder)
        {
            return false;
        }

        foreach (var mark in holder.RoundMarks)
        {
            if (mark.Round == combat.Round && string.Equals(mark.Key, key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// <paramref name="s"/> with <paramref name="unit"/> holding the Empower mark of <paramref name="verb"/> on
    /// <paramref name="target"/> for the current turn (M1-20e; VG 6.6): the marks of earlier turns are dropped, and the rest
    /// stay sorted by verb and then by target. The caller writes one only while the unit holds the turn.
    /// </summary>
    internal static GameState MarkEmpower(GameState s, UnitId unit, string verb, UnitId target)
    {
        ArgumentNullException.ThrowIfNull(s);
        var holder = s.FindUnit(unit) ?? throw new ArgumentException($"No unit {unit.Value}.", nameof(unit));
        var mark = new EmpowerMark(verb, target, s.TurnId);
        var marks = holder.EmpowerMarks.RemoveAll(m => m.TurnId != s.TurnId || m == mark);
        int at = 0;
        while (at < marks.Length && (string.CompareOrdinal(marks[at].Verb, verb) is var order && order < 0
            || (order == 0 && marks[at].Target.Value < target.Value)))
        {
            at++;
        }

        return s with { Units = s.Units.SetItem(s.Units.IndexOf(holder), holder with { EmpowerMarks = marks.Insert(at, mark) }) };
    }

    /// <summary>
    /// Whether <paramref name="unit"/> holds an Empower mark of <paramref name="verb"/> of the current turn, on
    /// <paramref name="target"/> or, when that is null, on any unit (M1-20e). False for a unit not in the state.
    /// </summary>
    internal static bool EmpowerMarked(GameState s, UnitId unit, string verb, UnitId? target = null)
    {
        ArgumentNullException.ThrowIfNull(s);
        foreach (var mark in s.FindUnit(unit)?.EmpowerMarks ?? [])
        {
            if (mark.TurnId == s.TurnId && string.Equals(mark.Verb, verb, StringComparison.Ordinal) && (target is null || mark.Target == target))
            {
                return true;
            }
        }

        return false;
    }

    // M1-16b-2 WA-38: the Attack counters and weapon ids of a budget.
    private static void CheckAttackState(TurnBudget b, string who, string units)
    {
        if (b.AttacksUsed < 0)
        {
            throw new ArgumentException($"{who}has attacks used {b.AttacksUsed}; it must not be negative.", units);
        }

        if (b.AttacksAllowed < 0)
        {
            throw new ArgumentException($"{who}has attacks allowed {b.AttacksAllowed}; it must not be negative.", units);
        }

        if (b.ActionWeapon is < 0)
        {
            throw new ArgumentException($"{who}has action weapon {b.ActionWeapon}; it must not be negative.", units);
        }

        if (b.BonusWeapon is < 0)
        {
            throw new ArgumentException($"{who}has bonus weapon {b.BonusWeapon}; it must not be negative.", units);
        }

        if (b.AttacksUsed != 0 || b.AttacksAllowed != 0)
        {
            if (b.AttacksUsed < 1)
            {
                throw new ArgumentException($"{who}has an open Attack action with attacks used {b.AttacksUsed}; it must be at least 1.", units);
            }

            if (b.AttacksAllowed > TurnBudget.MaxAttacksPerAction)
            {
                throw new ArgumentException(
                    $"{who}has attacks allowed {b.AttacksAllowed}; it must be at most {TurnBudget.MaxAttacksPerAction}.", units);
            }

            if (b.AttacksUsed >= b.AttacksAllowed)
            {
                throw new ArgumentException(
                    $"{who}has attacks used {b.AttacksUsed} with attacks allowed {b.AttacksAllowed}; an open action has attacks used below attacks allowed.",
                    units);
            }

            if (b.ActionsUsed < 1)
            {
                throw new ArgumentException($"{who}has an open Attack action with actions used {b.ActionsUsed}; it must be at least 1.", units);
            }
        }

        if (b.ActionWeapon is { } actionWeapon && (!b.IsAttackOpen || actionWeapon < 1))
        {
            throw new ArgumentException($"{who}has action weapon {actionWeapon}; it needs an open Attack action and an id of at least 1.", units);
        }

        if (b.BonusWeapon is { } bonusWeapon && (!b.BonusUsed || bonusWeapon < 1))
        {
            throw new ArgumentException($"{who}has bonus weapon {bonusWeapon}; it needs the bonus action used and an id of at least 1.", units);
        }

        // M1-16c-2: the own-turn movement fact and attack record. SquaresMoved is not bounded by MovementUsed: a step
        // that spends no speed can still count (lead's call 9).
        if (b.SquaresMoved < 0)
        {
            throw new ArgumentException($"{who}has squares moved {b.SquaresMoved}; it must not be negative.", units);
        }

        if (b.AttacksDeclared < 0)
        {
            throw new ArgumentException($"{who}has attacks declared {b.AttacksDeclared}; it must not be negative.", units);
        }

        if (b.LightAttackAction < 0)
        {
            throw new ArgumentException($"{who}has light attack action {b.LightAttackAction}; it must not be negative.", units);
        }

        if (b.LightAttackAction > b.ActionsUsed)
        {
            throw new ArgumentException(
                $"{who}has light attack action {b.LightAttackAction} with actions used {b.ActionsUsed}; it names an action not yet taken.", units);
        }
    }

    // M1-10 plan calls 5 and 7: the budget stores used counts; spent counts are sorted by pool id, positive, each pool once.
    private static void CheckTurnState(Unit unit, string who, string units)
    {
        if (unit.Budget.MovementUsed < 0)
        {
            throw new ArgumentException($"{who}has movement used {unit.Budget.MovementUsed}; it must not be negative.", units);
        }

        if (unit.Budget.ActionsUsed < 0)
        {
            throw new ArgumentException($"{who}has actions used {unit.Budget.ActionsUsed}; it must not be negative.", units);
        }

        if (unit.Budget.MovementGranted < 0)
        {
            throw new ArgumentException($"{who}has movement granted {unit.Budget.MovementGranted}; it must not be negative.", units);
        }

        // M1-20b plan call 4: at most what the cap leaves above a unit's first action.
        if (unit.Budget.ExtraActions is < 0 or > TurnBudget.MaxActionsPerTurn - 1)
        {
            throw new ArgumentException(
                $"{who}has extra actions {unit.Budget.ExtraActions}; it must be 0 to {TurnBudget.MaxActionsPerTurn - 1}.", units);
        }

        // M1-20c plan call 4: the baselines are the counts at the stop, and the counts only rise until the next turn start.
        var budget = unit.Budget;
        if (budget.StopGranted < 0 || budget.StopGranted > budget.MovementGranted || budget.StopUsed < 0 || budget.StopUsed > budget.MovementUsed)
        {
            throw new ArgumentException(
                $"{who}was stopped at {budget.StopGranted} granted and {budget.StopUsed} used; each must be 0 to the turn's count "
                    + $"({budget.MovementGranted} and {budget.MovementUsed}).", units);
        }

        if (!budget.Stopped && (budget.StopGranted != 0 || budget.StopUsed != 0))
        {
            throw new ArgumentException(
                $"{who}is not stopped but holds a stop at {budget.StopGranted} granted and {budget.StopUsed} used.", units);
        }

        CheckAttackState(unit.Budget, who, units);

        var spent = unit.Spent;
        for (int k = 0; k < spent.Length; k++)
        {
            var pool = spent[k];
            if (pool.PoolId is null)
            {
                throw new ArgumentException($"{who}has a spent count with no pool id.", units);
            }

            if (!ContentId.IsValid(pool.PoolId))
            {
                throw new ArgumentException(
                    $"{who}has a spent count for pool '{pool.PoolId}', which is not a content id ([a-z0-9_.:-]).", units);
            }

            if (pool.Spent < 1)
            {
                throw new ArgumentException(
                    $"{who}has spent {pool.Spent} of pool '{pool.PoolId}'; a stored spent count must be at least 1.", units);
            }

            if (k > 0 && string.CompareOrdinal(spent[k - 1].PoolId, pool.PoolId) >= 0)
            {
                throw new ArgumentException(
                    $"{who}must list spent counts by pool id in ordinal order, each pool once ('{spent[k - 1].PoolId}' then '{pool.PoolId}').",
                    units);
            }
        }

        if (unit.Opener is { } opener)
        {
            CheckOpener(unit, opener, who, units);
        }

        // M1-12a plan call 1: the per-fight lost-turn count is never negative.
        if (unit.HardTurnsLostThisFight < 0)
        {
            throw new ArgumentException(
                $"{who}has lost {unit.HardTurnsLostThisFight} turn starts this fight; the count must not be negative.", units);
        }

        // M1-14a plan call 1: a defined size; the repeat set and the Rally record are id-sorted with no duplicates.
        if (!Enum.IsDefined(unit.Size))
        {
            throw new ArgumentException($"{who}has an unknown size.", units);
        }

        CheckIdSet(unit.FrightenedBy, "frightenedBy", who, units);

        // M1-15a plan call 2: the active weapon set is A or B.
        if (!Enum.IsDefined(unit.ActiveSet))
        {
            throw new ArgumentException($"{who}has an unknown active weapon set.", units);
        }

        CheckIdSet(unit.Rallied, "rallied", who, units);

        // M1-16b-2 WA-51: the last-used record is sorted by key, each key once, a known key, a non-negative turn id.
        var lastUsed = unit.LastUsed;
        for (int k = 0; k < lastUsed.Length; k++)
        {
            var use = lastUsed[k];
            if (use.Key is null || !TurnKeys.All.Contains(use.Key))
            {
                throw new ArgumentException($"{who}has a last-used record for unknown key '{use.Key}'.", units);
            }

            if (use.TurnId < 0)
            {
                throw new ArgumentException($"{who}used '{use.Key}' on turn {use.TurnId}; a turn id must not be negative.", units);
            }

            if (k > 0 && string.CompareOrdinal(lastUsed[k - 1].Key, use.Key) >= 0)
            {
                throw new ArgumentException(
                    $"{who}must list last-used keys in ordinal order, each key once ('{lastUsed[k - 1].Key}' then '{use.Key}').", units);
            }
        }

        // M1-16c-2 lead's call 2: the round marks are sorted by key, each key once, a known key, a round of at least 1
        // (CheckRoundMarks holds them to the fight).
        var roundMarks = unit.RoundMarks;
        for (int k = 0; k < roundMarks.Length; k++)
        {
            var mark = roundMarks[k];
            if (mark.Key is null || !RoundKeys.All.Contains(mark.Key))
            {
                throw new ArgumentException($"{who}has a round mark for unknown key '{mark.Key}'.", units);
            }

            if (mark.Round < 1)
            {
                throw new ArgumentException($"{who}has a '{mark.Key}' round mark on round {mark.Round}; a round is at least 1.", units);
            }

            if (k > 0 && string.CompareOrdinal(roundMarks[k - 1].Key, mark.Key) >= 0)
            {
                throw new ArgumentException(
                    $"{who}must list round marks in ordinal order, each key once ('{roundMarks[k - 1].Key}' then '{mark.Key}').", units);
            }
        }

        // M1-20e: the Empower marks are sorted by verb, then target, each pair once, a verb whose line leaves a mark, not at
        // the unit itself, a non-negative turn id, and all of one turn, since a new mark drops those of an earlier turn.
        var empowerMarks = unit.EmpowerMarks;
        for (int k = 0; k < empowerMarks.Length; k++)
        {
            var mark = empowerMarks[k];
            if (mark.Verb is null || !EmpowerMark.Verbs.Contains(mark.Verb))
            {
                throw new ArgumentException($"{who}has an empower mark for '{mark.Verb}', whose line leaves none.", units);
            }

            if (mark.Target == unit.Id)
            {
                throw new ArgumentException($"{who}has a '{mark.Verb}' empower mark on itself.", units);
            }

            if (mark.TurnId < 0)
            {
                throw new ArgumentException($"{who}has a '{mark.Verb}' empower mark of turn {mark.TurnId}; a turn id must not be negative.", units);
            }

            if (k == 0)
            {
                continue;
            }

            var before = empowerMarks[k - 1];
            int order = string.CompareOrdinal(before.Verb, mark.Verb);
            if (order > 0 || (order == 0 && before.Target.Value >= mark.Target.Value))
            {
                throw new ArgumentException(
                    $"{who}must list empower marks by verb, then target, each pair once ('{before.Verb}' on {before.Target.Value} then '{mark.Verb}' on {mark.Target.Value}).", units);
            }

            if (before.TurnId != mark.TurnId)
            {
                throw new ArgumentException($"{who}has empower marks of turns {before.TurnId} and {mark.TurnId}; they are all of one turn.", units);
            }
        }

        // M1-11 plan call 2: the abilities the unit holds are content ids, ordinal-sorted and distinct.
        var abilities = unit.Abilities;
        for (int k = 0; k < abilities.Length; k++)
        {
            if (abilities[k] is not { } id || !ContentId.IsValid(id))
            {
                throw new ArgumentException($"{who}holds ability '{abilities[k]}', which is not a content id ([a-z0-9_.:-]).", units);
            }

            if (k > 0 && string.CompareOrdinal(abilities[k - 1], id) >= 0)
            {
                throw new ArgumentException(
                    $"{who}must list its abilities in ordinal order, each once ('{abilities[k - 1]}' then '{id}').", units);
            }
        }

        // M1-11 plan call 13: reaction settings name content ids, ordinal-sorted and distinct, with a defined mode; "ask
        // me" only on a party unit (AB 7.3: monsters have no "ask me").
        var reactions = unit.Reactions;
        for (int k = 0; k < reactions.Length; k++)
        {
            var setting = reactions[k] ?? throw new ArgumentException($"{who}has a null reaction setting.", units);
            if (setting.AbilityId is not { } id || !ContentId.IsValid(id))
            {
                throw new ArgumentException(
                    $"{who}has a reaction setting for '{setting.AbilityId}', which is not a content id ([a-z0-9_.:-]).", units);
            }

            if (!Enum.IsDefined(setting.Mode))
            {
                throw new ArgumentException($"{who}has an unknown reaction mode for '{id}'.", units);
            }

            if (setting.Mode == ReactionMode.AskMe && unit.Faction != Faction.Party)
            {
                throw new ArgumentException($"{who}is a {unit.Faction} unit with \"ask me\" on '{id}'; only a party unit may be asked.", units);
            }

            if (k > 0 && string.CompareOrdinal(reactions[k - 1].AbilityId, id) >= 0)
            {
                throw new ArgumentException(
                    $"{who}must list its reaction settings by ability id in ordinal order, each once ('{reactions[k - 1].AbilityId}' then '{id}').",
                    units);
            }
        }
    }

    // M1-11 plan call 6: the charge is well formed (CheckOpenerCharge), the budget includes it, and each turn-pool count is
    // within the unit's spent count.
    private static void CheckOpener(Unit unit, OpenerCharge opener, string who, string units)
    {
        CheckOpenerCharge(opener, who, units);
        if (!Includes(unit.Budget, opener.Charged))
        {
            throw new ArgumentException($"{who}has a turn budget that does not include its opener charge.", units);
        }

        foreach (var pool in opener.TurnPools)
        {
            int spent = SpentCount(unit.Spent, pool.PoolId);
            if (spent < pool.Spent)
            {
                throw new ArgumentException(
                    $"{who}charges {pool.Spent} of pool '{pool.PoolId}' to its opener, but its spent count is {spent}.", units);
            }
        }
    }

    /// <summary>
    /// The shape of an opener charge, the part of the load check that needs no unit (M1-11 plan call 6): no negative
    /// count; no reaction or camp-spend flag; no granted movement (M1-13b plan call 12); no Disengaged or Raised bit
    /// (M1-14b plan call 2; M1-17f-1 lead's call 2); no extra action (M1-20b plan call 4); no stop (M1-20c plan call 4); no
    /// attack counter or weapon id (M1-16b-2); no movement fact or attack record (M1-16c-2); initialised turn pools, sorted by pool id in
    /// ordinal order, each pool once, each id a content id and each count at least 1. Throws
    /// <see cref="ArgumentException"/> naming <paramref name="param"/>, its message starting with
    /// <paramref name="who"/>. <c>Turns.MarkOpener</c> runs the same check, so a marked state always loads.
    /// </summary>
    internal static void CheckOpenerCharge(OpenerCharge opener, string who, string param)
    {
        var charged = opener.Charged;
        if (charged.MovementUsed < 0 || charged.ActionsUsed < 0)
        {
            throw new ArgumentException($"{who}has an opener charge with a negative count.", param);
        }

        if (charged.AttacksUsed != 0 || charged.AttacksAllowed != 0 || charged.ActionWeapon is not null || charged.BonusWeapon is not null)
        {
            throw new ArgumentException($"{who}has a refused opener charge: an opener charge holds an open Attack action or a weapon id.", param);
        }

        // M1-16c-2 (owner answer 5): the opener never records an own-turn movement fact or attack.
        if (charged.SquaresMoved != 0 || charged.AttacksDeclared != 0 || charged.LightAttackAction != 0)
        {
            throw new ArgumentException($"{who}has a refused opener charge: an opener charge holds no movement fact or attack record.", param);
        }

        if (charged.ReactionUsed || charged.CampSpent)
        {
            throw new ArgumentException($"{who}has an opener charge that sets the reaction or camp-spend flag.", param);
        }

        if (charged.MovementGranted != 0)
        {
            throw new ArgumentException(
                $"{who}has an opener charge granting {charged.MovementGranted} movement; an opener never grants.", param);
        }

        if (charged.Disengaged)
        {
            throw new ArgumentException($"{who}has an opener charge that sets the Disengaged bit; an opener never disengages.", param);
        }

        if (charged.Raised)
        {
            throw new ArgumentException($"{who}has an opener charge that sets the Raised bit; an opener never raises.", param);
        }

        if (charged.ExtraActions != 0)
        {
            throw new ArgumentException(
                $"{who}has an opener charge granting {charged.ExtraActions} extra actions; an opener never grants.", param);
        }

        if (charged.Stopped || charged.StopGranted != 0 || charged.StopUsed != 0)
        {
            throw new ArgumentException($"{who}has an opener charge that holds a stop; an opener is never stopped.", param);
        }

        var pools = opener.TurnPools;
        if (pools.IsDefault)
        {
            throw new ArgumentException($"{who}has uninitialised opener turn pools; use an empty array.", param);
        }

        for (int k = 0; k < pools.Length; k++)
        {
            var pool = pools[k];
            if (pool.PoolId is null || !ContentId.IsValid(pool.PoolId))
            {
                throw new ArgumentException(
                    $"{who}has an opener turn pool '{pool.PoolId}', which is not a content id ([a-z0-9_.:-]).", param);
            }

            if (pool.Spent < 1)
            {
                throw new ArgumentException(
                    $"{who}has an opener turn pool '{pool.PoolId}' count of {pool.Spent}; it must be at least 1.", param);
            }

            if (k > 0 && string.CompareOrdinal(pools[k - 1].PoolId, pool.PoolId) >= 0)
            {
                throw new ArgumentException(
                    $"{who}must list opener turn pools by pool id in ordinal order, each pool once ('{pools[k - 1].PoolId}' then '{pool.PoolId}').",
                    param);
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="budget"/> includes <paramref name="charged"/>: at least its movement and actions used and
    /// its movement granted, and every flag it sets.
    /// </summary>
    internal static bool Includes(TurnBudget budget, TurnBudget charged) =>
        budget.MovementUsed >= charged.MovementUsed
        && budget.MovementGranted >= charged.MovementGranted
        && budget.ActionsUsed >= charged.ActionsUsed
        && budget.AttacksUsed >= charged.AttacksUsed
        && budget.AttacksAllowed >= charged.AttacksAllowed
        && (!charged.BonusUsed || budget.BonusUsed)
        && (!charged.ReactionUsed || budget.ReactionUsed)
        && (!charged.FreeUsed || budget.FreeUsed)
        && (!charged.CampSpent || budget.CampSpent)
        && (!charged.Disengaged || budget.Disengaged);

    /// <summary>The count of <paramref name="poolId"/> in <paramref name="spent"/>, or 0.</summary>
    internal static int SpentCount(ImmutableArray<PoolSpend> spent, string poolId)
    {
        foreach (var s in spent)
        {
            if (string.Equals(s.PoolId, poolId, StringComparison.Ordinal))
            {
                return s.Spent;
            }
        }

        return 0;
    }

    private static void CheckStats(Unit unit, string units)
    {
        string who = $"Invalid units: unit {unit.Id.Value} ";
        var st = unit.Stats ?? throw new ArgumentException(who + "has no stat block.", units);
        if (st.Level < UnitStats.MinLevel || st.Level > UnitStats.MaxLevel)
        {
            throw new ArgumentException(
                $"{who}has level {st.Level}; it must be {UnitStats.MinLevel} to {UnitStats.MaxLevel}.", units);
        }

        foreach (var a in Enum.GetValues<Ability>())
        {
            int bonus = st.Abilities[a];
            if (bonus < UnitStats.MinAbility || bonus > UnitStats.MaxAbility)
            {
                throw new ArgumentException(
                    $"{who}has {a} {bonus}; abilities must be {UnitStats.MinAbility} to {UnitStats.MaxAbility}.", units);
            }
        }

        if (!Enum.IsDefined(st.MainAbility))
        {
            throw new ArgumentException($"{who}has an unknown main ability.", units);
        }

        if (!Enum.IsDefined(st.TrainedSave))
        {
            throw new ArgumentException($"{who}has an unknown trained save.", units);
        }

        if (st.TrainedSkills.IsDefault)
        {
            throw new ArgumentException($"{who}has uninitialised trained skills; use an empty array.", units);
        }

        for (int k = 0; k < st.TrainedSkills.Length; k++)
        {
            var skill = st.TrainedSkills[k];
            if (!Enum.IsDefined(skill))
            {
                throw new ArgumentException($"{who}trains an unknown skill.", units);
            }

            if (k > 0 && st.TrainedSkills[k - 1] >= skill)
            {
                throw new ArgumentException(
                    $"{who}must list trained skills in order, each once ({st.TrainedSkills[k - 1]} then {skill}).", units);
            }
        }

        CheckHp(unit, st, who, units);
        CheckTurnState(unit, who, units);

        // M1-16d-2 lead's call 16: the off-turn onHit policy is defined, and party only.
        if (!Enum.IsDefined(unit.OffTurnOnHit))
        {
            throw new ArgumentException($"{who}has an unknown off-turn onHit policy.", units);
        }

        if (unit.Faction != Faction.Party && unit.OffTurnOnHit != OnHitPolicy.Never)
        {
            throw new ArgumentException(
                $"{who}is a {unit.Faction} unit on off-turn onHit policy {unit.OffTurnOnHit}; foes stay never until M1-23.", units);
        }

        CheckClass(unit, st, who, units);

        // M1-21f: a foe alone is worth experience.
        if (unit.Share is { } share)
        {
            if (unit.Faction != Faction.Enemy)
            {
                throw new ArgumentException($"{who}has an experience share; only a foe is worth one.", units);
            }

            CheckShare(share.Nominal, share.ExpectedTenths, $"{who}has an experience share that", units);
        }
    }

    // M1-19b plan calls 1 to 3: a class and its stances are content ids, the stances ordinal-sorted and distinct, on a party
    // unit of a built class level. The picks are of the unit's level-ups (M1-21b; CL 7.3, 7.4): talents in the form of the
    // stances, from level 2, and a subclass id, from level 3. A unit may lack a pick of its level. That an id names a
    // record, and that the class offers it, needs the rules, so it is not checked here.
    private static void CheckClass(Unit unit, UnitStats st, string who, string units)
    {
        if (unit.Class is not { } held)
        {
            return;
        }

        if (held.Id is null || !ContentId.IsValid(held.Id))
        {
            throw new ArgumentException($"{who}has class '{held.Id}', which is not a content id ([a-z0-9_.:-]).", units);
        }

        CheckIds(held.Stances, "stance", who, units);
        CheckIds(held.Talents, "talent", who, units);
        if (held.Subclass is { } subclass && !ContentId.IsValid(subclass))
        {
            throw new ArgumentException($"{who}has subclass '{subclass}', which is not a content id ([a-z0-9_.:-]).", units);
        }

        if (unit.Faction != Faction.Party)
        {
            throw new ArgumentException($"{who}has a class; only a party unit has one.", units);
        }

        if (st.Level < 1 || st.Level > ClassLevels.Built)
        {
            throw new ArgumentException(
                $"{who}has a class at level {st.Level}; the built class levels are 1 to {ClassLevels.Built}.", units);
        }

        if (!held.Talents.IsEmpty && st.Level < ClassLevels.FirstTalent)
        {
            throw new ArgumentException(
                $"{who}has a talent at level {st.Level}; the first is chosen at level {ClassLevels.FirstTalent}.", units);
        }

        if (held.Subclass is not null && st.Level < ClassFeatures.SubclassLevel)
        {
            throw new ArgumentException(
                $"{who}has a subclass at level {st.Level}; it is chosen at level {ClassFeatures.SubclassLevel}.", units);
        }
    }

    // A list of the ids of one kind (`what`, in the singular) that a class holds: content ids in ordinal order, each once.
    private static void CheckIds(ImmutableArray<string> ids, string what, string who, string units)
    {
        for (int k = 0; k < ids.Length; k++)
        {
            if (ids[k] is not { } id || !ContentId.IsValid(id))
            {
                throw new ArgumentException($"{who}has {what} '{ids[k]}', which is not a content id ([a-z0-9_.:-]).", units);
            }

            if (k > 0 && string.CompareOrdinal(ids[k - 1], id) >= 0)
            {
                throw new ArgumentException(
                    $"{who}must list its {what}s in ordinal order, each once ('{ids[k - 1]}' then '{id}').", units);
            }
        }
    }

    // M1-09 plan call 2: the HP basis matches the faction, and current HP is not negative.
    private static void CheckHp(Unit unit, UnitStats st, string who, string units)
    {
        if (!Enum.IsDefined(st.HpTier))
        {
            throw new ArgumentException($"{who}has an unknown HP tier.", units);
        }

        if (unit.Faction == Faction.Party && st.HpTier == HpTier.Table)
        {
            throw new ArgumentException($"{who}is a party unit on HP tier Table; it needs a class HP tier.", units);
        }

        if (unit.Faction != Faction.Party && st.HpTier != HpTier.Table)
        {
            throw new ArgumentException($"{who}is an enemy on HP tier {st.HpTier}; it must use HP tier Table.", units);
        }

        if (st.HpTier != HpTier.Table && st.TableHp != 0)
        {
            throw new ArgumentException($"{who}has table HP {st.TableHp} beside HP tier {st.HpTier}; it must be 0.", units);
        }

        if (st.HpTier == HpTier.Table && st.TableHp < 1)
        {
            throw new ArgumentException($"{who}has table HP {st.TableHp}; it must be at least 1.", units);
        }

        if (unit.Hp < 0)
        {
            throw new ArgumentException($"{who}has HP {unit.Hp}; it must not be negative.", units);
        }
    }

    /// <summary>
    /// The run's reproducibility key (SV 4.6): its seed, this build's generator version and manifest hash,
    /// and the hashes of its configuration and unlock snapshots.
    /// </summary>
    public RunKey Key => RunKey.For(RunSeed, Config, Unlocks);

    /// <summary>The unit with this id, or null if there is none.</summary>
    public Unit? FindUnit(UnitId id)
    {
        foreach (var unit in Units)
        {
            if (unit.Id == id)
            {
                return unit;
            }
        }

        return null;
    }

    /// <summary>The unit standing on <paramref name="p"/>, or null if the square is empty.</summary>
    public Unit? UnitAt(GridPos p)
    {
        foreach (var unit in Units)
        {
            if (unit.Pos == p)
            {
                return unit;
            }
        }

        return null;
    }
}
