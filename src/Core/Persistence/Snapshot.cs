using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

/// <summary>The text is not a readable save: not JSON, a field missing or mistyped, or a state that breaks the rules.</summary>
public sealed class SnapshotFormatException : Exception
{
    public SnapshotFormatException(string message)
        : base(message)
    {
    }

    public SnapshotFormatException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

/// <summary>
/// The save carries a version this build does not read: a newer one, or an older one whose format
/// was retired (each save version is read only by the builds that write it).
/// </summary>
public sealed class SnapshotVersionException : Exception
{
    public SnapshotVersionException(int found)
        : base(found > Snapshot.CurrentVersion
            ? $"Save has version {found}, but this build reads up to version {Snapshot.CurrentVersion}."
            : $"Save has version {found}, and this build no longer reads it (it reads version {Snapshot.CurrentVersion}).")
    {
        Found = found;
    }

    /// <summary>The version number the save carries, or <see cref="int.MaxValue"/> if it is larger than that.</summary>
    public int Found { get; }
}

/// <summary>
/// Saves and loads a complete <see cref="GameState"/> as single-line JSON. The output is
/// canonical: two equal states give identical text, so states can be compared by their saves.
/// </summary>
public static class Snapshot
{
    /// <summary>
    /// The only version this build reads and writes, shared with <see cref="CommandLog"/>.
    /// Version 33 (M1-21f): units carry <c>share</c>, null or <c>{nominal, expectedTenths}</c>; the run carries
    /// <c>experience</c>, <c>banked</c>, an array of <c>{member, nominal, expectedTenths}</c>, and
    /// <c>antechamberCatchUpApplied</c>; the pending kind <c>LevelUp</c> is new.
    /// Version 32 (M1-21e): an <c>OnHit</c> decision's <c>options</c> may list 3, a take with Practised Hand, and a weapon
    /// frame's <c>payer</c> may be <c>PractisedHand</c>; no field is new.
    /// Version 31 (M1-21c): weapon frames carry <c>taken</c> and <c>payer</c>, both null but for the pending kind
    /// <c>OnHitTalent</c>, which is new.
    /// Version 30 (M1-21b): a unit's <c>class</c> carries <c>talents</c> and <c>subclass</c>, null or an id; the log
    /// gains <c>cure</c>.
    /// Version 29 (M1-20f): units carry <c>momentum</c>, null or <c>{target, turnEndsLeft}</c>.
    /// Version 28 (M1-20e): units carry <c>empowerMarks</c>, an array of <c>{verb, target, turnId}</c>.
    /// Version 27 (M1-20c): budgets carry <c>stopped</c>, <c>stopGranted</c> and <c>stopUsed</c>.
    /// Version 26 (M1-20b): budgets carry <c>extraActions</c>.
    /// Version 25 (M1-19b): units carry <c>class</c>, null or the class id and the learned stances.
    /// Version 24 (M1-18c) added <c>rested</c>, the tick and the fight count the last short rest completed on.
    /// Version 23 (M1-18b) added <c>supply</c>, and the <c>shortRest</c> command to the log.
    /// Version 22 (M1-18a) added the <c>drink</c> command to the log; the snapshot's shape is unchanged.
    /// Version 21 (M1-17f-1): budgets carry <c>raised</c>.
    /// Version 20 (M1-16e-4): the fight carries <c>lunging</c>; the log gains <c>lunging</c>.
    /// Version 19 (M1-16e-3): items carry <c>pools</c>.
    /// Version 18 (M1-16d-2): units carry <c>offTurnOnHit</c>; move frames carry <c>phase</c>; the log gains
    /// <c>setOnHitPolicy</c>.
    /// Version 17 (M1-16c-2): units carry round marks; budgets carry <c>squaresMoved</c>, <c>attacksDeclared</c> and
    /// <c>lightAttackAction</c>; the fight carries <c>turnStartAdjacent</c> and <c>lungeUsed</c>; weapon frames carry
    /// <c>declineVerb</c>, <c>secondary</c> and <c>primaryExploit</c>; the log gains <c>declineVerb</c> and <c>swapHands</c>.
    /// Version 16 (M1-16b-2) added the turn id (<c>turnId</c>) and the budget's Attack counters and weapon ids (<c>budget.attacksUsed</c>,
    /// <c>attacksAllowed</c>, <c>actionWeapon</c>, <c>bonusWeapon</c>) and each unit's last-used turn ids (<c>lastUsed</c>, an
    /// array of <c>{key, turnId}</c>) and the log's weapon-attack mode on a use (<c>attackMode</c>) and the suspended use's
    /// weapon-attack fields (<c>resolution.attackMode</c>, <c>weapon</c>, <c>attackAbility</c> and <c>aim</c>) and the on-hit
    /// decision (the pending kind <c>OnHit</c>, whose frame writes <c>resolution.window</c> as null);
    /// version 15 (M1-15b) added the fight count (<c>fightCount</c>) and the ground, claimed and carried item locations (the
    /// location kinds <c>ground</c>, <c>claimed</c> and <c>carried</c>, with the fields <c>x</c>, <c>y</c> and
    /// <c>fightId</c>);
    /// version 14 (M1-15a) added the run's items, the next item id and the coin (<c>items</c>, <c>nextItemId</c>,
    /// <c>coin</c>) and each unit's active weapon set (<c>activeSet</c> by name);
    /// version 13 (M1-14b) added the Disengage bit (<c>budget.disengaged</c>) and the suspended step (<c>moving</c>, with
    /// its held events);
    /// version 12 (M1-14a) added each unit's size, the Frighten repeat set and the Rally record (<c>size</c> by name,
    /// <c>frightenedBy</c>, <c>rallied</c>) and the frame's <c>self</c> target form (M1-14a Task 2);
    /// version 11 (M1-13b) added granted movement (budget.movementGranted) and the frame's harmful bit;
    /// version 10 (M1-12b) added markedHard, the floor and unit rank (<c>effects[].condition.markedHard</c>, <c>floor</c>, and a
    /// unit's <c>rank</c> by name);
    /// version 9 (M1-12a) added held events, the phase clock and condition state (the held events of a suspended use are
    /// <c>resolution.held</c>; the clock is <c>phase</c> and <c>step</c>; an effect's condition part is
    /// <c>effects[].condition</c>, and a unit's lost turn starts <c>hardTurnsLostThisFight</c>);
    /// version 8 (M1-11) added the before-round-1 marker, the opener mark, each unit's abilities and reaction settings,
    /// the reaction decision kind and the suspended ability use (<c>resolution</c>);
    /// version 7 (M1-10) added the run, combat and turn state;
    /// version 6 (M1-09) added current HP and the HP basis;
    /// version 5 (M1-08) added each unit's stat block;
    /// version 4 (M1-07) added the active effects and the next effect seq;
    /// version 3 (M1-06) added the reproducibility-key header and the run configuration and unlock
    /// snapshots; version 2 (M1-02) stored the run seed and stream counters; version 1 held PCG32 states.
    /// </summary>
    public const int CurrentVersion = 33;

    /// <summary>
    /// Writes <paramref name="s"/>. Only the run seed and the stream counters are stored, so a state whose
    /// run seed is not below 2^60, or whose stream keys are not the ones that seed derives, cannot be saved
    /// (it would load as a different run); both throw <see cref="InvalidOperationException"/>. Active effects are
    /// written in seq order whatever order the state holds them in, so equal contents give equal text.
    /// </summary>
    public static string Save(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(s.Rng);
        if (s.RunSeed >= RunSeed.Limit)
        {
            throw new InvalidOperationException($"Cannot save a state whose run seed {s.RunSeed} is not below 2^60.");
        }

        var keys = RunStreams.FromSeed(s.RunSeed);
        if (s.Rng.Combat.Key != keys.Combat.Key || s.Rng.Shrine.Key != keys.Shrine.Key)
        {
            throw new InvalidOperationException(
                $"Cannot save a state whose stream keys are not derived from its run seed {s.RunSeed}.");
        }

        var key = s.Key;
        return PersistenceJson.Write(new StateDto
        {
            Version = CurrentVersion,
            RulesVersion = Dungeon.Core.RulesVersion.Current,
            GenVersion = key.GenVersion,
            ManifestHash = key.ManifestHash.ToHex(),
            ConfigHash = key.ConfigHash.ToHex(),
            UnlockHash = key.UnlockHash.ToHex(),
            RunSeed = s.RunSeed,
            Config = ConfigDto.From(s.Config),
            Unlocks = new UnlocksDto { Ids = s.Unlocks.Ids.OrderBy(id => id, StringComparer.Ordinal).ToArray() },
            Map = s.Map.ToRows().ToArray(),
            Units = s.Units.Select(u => new UnitDto
            {
                Id = u.Id.Value,
                X = u.Pos.X,
                Y = u.Pos.Y,
                Faction = u.Faction.ToString(),
                Boons = u.Boons.ToArray(),
                Stats = StatsDto.From(u.Stats),
                Hp = u.Hp,
                Budget = BudgetDto.From(u.Budget),
                Spent = PoolSpendDto.From(u.Spent),
                Opener = u.Opener is null ? null : new OpenerDto
                {
                    Charged = BudgetDto.From(u.Opener.Charged),
                    TurnPools = PoolSpendDto.From(u.Opener.TurnPools),
                },
                Abilities = u.Abilities.ToArray(),
                Reactions = u.Reactions.Select(r => new ReactionSettingDto { Ability = r.AbilityId, Mode = r.Mode.ToString() }).ToArray(),
                HardTurnsLostThisFight = u.HardTurnsLostThisFight,
                Rank = u.Rank.ToString(),
                Size = u.Size.ToString(),
                FrightenedBy = u.FrightenedBy.Select(id => id.Value).ToArray(),
                Rallied = u.Rallied.Select(id => id.Value).ToArray(),
                ActiveSet = u.ActiveSet.ToString(),
                LastUsed = u.LastUsed.Select(k => new TurnKeyUseDto { Key = k.Key, TurnId = k.TurnId }).ToArray(),
                RoundMarks = u.RoundMarks.Select(k => new RoundKeyUseDto { Key = k.Key, Round = k.Round }).ToArray(),
                OffTurnOnHit = u.OffTurnOnHit.ToString(),
                Class = u.Class is null ? null : UnitClassDto.From(u.Class),
                EmpowerMarks = u.EmpowerMarks.Select(m => new EmpowerMarkDto { Verb = m.Verb, Target = m.Target.Value, TurnId = m.TurnId }).ToArray(),
                Momentum = u.Momentum is null ? null : new MomentumDto { Target = u.Momentum.Target.Value, TurnEndsLeft = u.Momentum.TurnEndsLeft },
                Share = u.Share is null ? null : new ShareDto { Nominal = u.Share.Nominal, ExpectedTenths = u.Share.ExpectedTenths },
            }).ToArray(),
            Rng = new RngStreamsDto
            {
                Combat = s.Rng.Combat.Counter,
                Shrine = s.Rng.Shrine.Counter,
            },
            Pending = s.Pending is null ? null : new PendingDto
            {
                Id = s.Pending.Id.Value,
                Unit = s.Pending.Unit.Value,
                Kind = s.Pending.Kind.ToString(),
                Options = s.Pending.Options.ToArray(),
                X = s.Pending.Source.X,
                Y = s.Pending.Source.Y,
            },
            Tick = s.Tick,
            NextDecisionId = s.NextDecisionId,
            Effects = s.Effects.OrderBy(e => e.Seq).Select(e => new EffectDto
            {
                Seq = e.Seq,
                Effect = e.EffectId,
                Holder = e.Holder.Value,
                Source = e.Source.Unit?.Value,
                Condition = e.Condition is null ? null : ConditionDto.From(e.Condition),
            }).ToArray(),
            NextEffectSeq = s.NextEffectSeq,
            Hero = s.Hero?.Value,
            Combat = s.Combat is null ? null : new CombatDto
            {
                Order = s.Combat.Order.Select(id => id.Value).ToArray(),
                Current = s.Combat.Current,
                Round = s.Combat.Round,
                TurnVacated = s.Combat.TurnVacated,
                BeforeRound1 = s.Combat.BeforeRound1,
                TurnStartAdjacent = s.Combat.TurnStartAdjacent.Select(id => id.Value).ToArray(),
                LungeUsed = s.Combat.LungeUsed.Select(id => id.Value).ToArray(),
                Lunging = s.Combat.Lunging is { } g ? new LungingDto { Target = g.Target.Value, Used = g.Used } : null,
            },
            Ended = s.Ended is null ? null : new RunEndDto
            {
                Cause = s.Ended.Cause.ToString(),
                KillingEventId = s.Ended.KillingEventId,
            },
            NextEventSeq = s.NextEventSeq,
            Resolution = s.Resolution is null ? null : FrameDto.From(s.Resolution),
            Phase = s.Phase,
            Step = s.Step.ToString(),
            Floor = s.Floor,
            Moving = s.Moving is null ? null : MoveFrameDto.From(s.Moving),
            Items = s.Items.Select(ItemDto.From).ToArray(),
            NextItemId = s.NextItemId,
            Coin = s.Coin,
            FightCount = s.FightCount,
            TurnId = s.TurnId,
            Supply = s.Supply,
            Rested = s.Rested is { } r ? new RestMarkDto { Tick = r.Tick, FightCount = r.FightCount } : null,
            Experience = s.Experience,
            Banked = s.Banked.Select(b => new BankedShareDto { Member = b.Member.Value, Nominal = b.Nominal, ExpectedTenths = b.ExpectedTenths }).ToArray(),
            AntechamberCatchUpApplied = s.AntechamberCatchUpApplied,
        });
    }

    /// <summary>
    /// Rebuilds a state from <see cref="Save"/> output. Throws <see cref="SnapshotVersionException"/>
    /// for a save of any version other than <see cref="CurrentVersion"/> and
    /// <see cref="SnapshotFormatException"/> for anything else that is wrong, including a run seed
    /// of 2^60 or more; it never returns a partly loaded state. Stream keys are re-derived from the
    /// run seed, so only the counters come from the file. Active effects must be sorted by seq, with positive,
    /// distinct seqs below <c>nextEffectSeq</c>, content ids, and holder and source units that are in the state; a
    /// condition instance's source may be gone (M1-12a plan call 8). The phase clock and the condition parts are checked
    /// for structure by <c>GameState.CheckClock</c>, and the floor against the route by <c>GameState.CheckFloor</c>; a
    /// unit's rank is read by name. A condition part's marked-hard mark is checked against its tier by <c>Conditions.Read</c>.
    /// The hero, each unit's budget, spent counts, opener charge, abilities, reaction settings and class (M1-19b: the class
    /// and stance ids are content ids, the stances in ordinal order without repeats, on a party unit of level 1 to
    /// <c>ClassLevels.Built</c>; M1-21b: the talents likewise, from level 2, and the subclass id, from level 3; not whether
    /// they name records or the class offers them) and experience share (M1-21f: only an enemy's, within a share's bounds)
    /// are checked by <see cref="GameState.Create"/>, and the
    /// combat state (the before-round-1 marker included), the opener marks, the run end and <c>nextEventSeq</c> by the
    /// same rules the core holds them to (M1-10 task 1; M1-11 task 1). A pending decision is checked by its kind: a shrine
    /// boon against the shrine it stands on, a reaction decision with its suspended use (M1-11 plan call 12) or suspended
    /// step (M1-14b plan call 7), whose structure only is checked here, its held events (M1-12a plan call 12) included; the
    /// rules-dependent part waits for the answer. So does the number of options of a level-up (M1-21f), whose unit, square and
    /// options are checked with the experience. The items, the next item id and the coin are checked for structure by
    /// <c>GameState.CheckItems</c> (M1-15a plan call 2); an item location's kind and its fields are checked as they are
    /// read. The experience, the banked shares and the Forecourt's flag (M1-21f) are checked by
    /// <c>GameState.CheckExperience</c>, and so is a level that the experience gives the hero and no decision asks about.
    /// </summary>
    public static GameState Load(string json) => PersistenceJson.Read<StateDto, GameState>(json, FromDto);

    internal static SaveHeader ReadHeader(string json) => PersistenceJson.Read<StateDto, SaveHeader>(json, dto => dto.ToHeader());

    private static GameState FromDto(StateDto dto)
    {
        var rows = PersistenceJson.Need(dto.Map, "map");
        var map = GridMap.Parse(rows);

        var units = new List<Unit>();
        foreach (var u in PersistenceJson.Need(dto.Units, "units"))
        {
            if (u is null)
            {
                throw new SnapshotFormatException("Invalid save: a unit is null.");
            }

            var unit = new Unit(
                new UnitId(PersistenceJson.Need(u.Id, "unit id")),
                new GridPos(PersistenceJson.Need(u.X, "unit x"), PersistenceJson.Need(u.Y, "unit y")),
                PersistenceJson.ParseEnum<Faction>(u.Faction, "faction"),
                [.. PersistenceJson.Need(u.Boons, "unit boons")],
                PersistenceJson.Need(u.Stats, "unit stats").ToStats(),
                PersistenceJson.Need(u.Hp, "unit hp"),
                PersistenceJson.Need(u.Budget, "unit budget").ToBudget(),
                PoolSpendDto.ToSpends(PersistenceJson.Need(u.Spent, "unit spent"), "unit spent count"),
                u.Opener?.ToCharge(),
                [.. PersistenceJson.Need(u.Abilities, "unit abilities")],
                [.. PersistenceJson.Need(u.Reactions, "unit reactions").Select(r => PersistenceJson.Need(r, "unit reaction").ToSetting())],
                PersistenceJson.Need(u.HardTurnsLostThisFight, "unit hardTurnsLostThisFight"),
                PersistenceJson.ParseEnum<UnitRank>(u.Rank, "unit rank"),
                PersistenceJson.ParseEnum<UnitSize>(u.Size, "unit size"),
                [.. PersistenceJson.Need(u.FrightenedBy, "unit frightenedBy").Select(id => new UnitId(id))],
                [.. PersistenceJson.Need(u.Rallied, "unit rallied").Select(id => new UnitId(id))],
                PersistenceJson.ParseEnum<WeaponSetId>(u.ActiveSet, "unit activeSet"),
                [.. PersistenceJson.Need(u.LastUsed, "unit lastUsed").Select(k => PersistenceJson.Need(k, "unit lastUsed entry").ToUse())],
                [.. PersistenceJson.Need(u.RoundMarks, "unit roundMarks").Select(k => PersistenceJson.Need(k, "unit roundMarks entry").ToUse())],
                PersistenceJson.ParseEnum<OnHitPolicy>(u.OffTurnOnHit, "unit offTurnOnHit"),
                u.Class?.ToClass(),
                [.. PersistenceJson.Need(u.EmpowerMarks, "unit empowerMarks").Select(m => PersistenceJson.Need(m, "unit empowerMarks entry").ToMark())],
                u.Momentum?.ToMomentum(),
                u.Share?.ToShare());
            NeedBoonIds(unit.Boons, $"unit {unit.Id.Value} boons");
            units.Add(unit);
        }

        // The snapshots must be the ones the stored hashes were taken over (SV 4.6). The build identity
        // (rulesVersion, genVersion, manifestHash) is checked for form but not compared with this build in M1:
        // comparability is M2 and the replay rule is M1-27 (M1-06 plan call 6). It stays readable in the file
        // through SaveHeader.Read; a loaded run saved again is stamped with this build's identity, because the
        // run now continues on this build (M1-06 final-review ruling).
        PersistenceJson.Need(dto.RulesVersion, "rulesVersion");
        PersistenceJson.Need(dto.GenVersion, "genVersion");
        Digest.Parse(PersistenceJson.Need(dto.ManifestHash, "manifestHash"));
        var config = RunConfig.Validate(PersistenceJson.Need(dto.Config, "config").ToConfig());
        var unlocks = UnlockSnapshot.Validate(
            new UnlockSnapshot([.. PersistenceJson.Need(PersistenceJson.Need(dto.Unlocks, "unlocks").Ids, "unlock ids")]));
        if (Digest.Parse(PersistenceJson.Need(dto.ConfigHash, "configHash")) != config.ConfigHash)
        {
            throw new SnapshotFormatException("Invalid save: configHash does not match the stored config.");
        }

        if (Digest.Parse(PersistenceJson.Need(dto.UnlockHash, "unlockHash")) != unlocks.UnlockHash)
        {
            throw new SnapshotFormatException("Invalid save: unlockHash does not match the stored unlocks.");
        }

        // Create applies the same rules as a new run: a run seed below 2^60, unique ids, walkable
        // squares, one unit per square. Its streams have the right keys; the saved counters are put back below.
        var state = GameState.Create(
            map,
            units,
            PersistenceJson.Need(dto.RunSeed, "runSeed"),
            config,
            unlocks,
            dto.Hero is { } hero ? new UnitId(hero) : null);

        var rngDto = PersistenceJson.Need(dto.Rng, "rng");
        var rng = new RunStreams(
            state.Rng.Combat.Skip(NeedCounter(rngDto.Combat, "rng combat")),
            state.Rng.Shrine.Skip(NeedCounter(rngDto.Shrine, "rng shrine")));

        long tick = PersistenceJson.Need(dto.Tick, "tick");
        if (tick < 0)
        {
            throw new SnapshotFormatException($"Invalid save: tick {tick} is negative.");
        }

        int nextDecisionId = PersistenceJson.Need(dto.NextDecisionId, "nextDecisionId");
        if (nextDecisionId < 1)
        {
            throw new SnapshotFormatException($"Invalid save: nextDecisionId {nextDecisionId} is below 1.");
        }

        PendingDecision? pending = null;
        if (dto.Pending is { } p)
        {
            pending = new PendingDecision(
                new DecisionId(PersistenceJson.Need(p.Id, "pending id")),
                new UnitId(PersistenceJson.Need(p.Unit, "pending unit")),
                PersistenceJson.ParseEnum<DecisionKind>(p.Kind, "pending kind"),
                [.. PersistenceJson.Need(p.Options, "pending options")],
                new GridPos(PersistenceJson.Need(p.X, "pending x"), PersistenceJson.Need(p.Y, "pending y")));

            if (pending.Id.Value < 1 || pending.Id.Value >= nextDecisionId)
            {
                throw new SnapshotFormatException(
                    $"Invalid save: pending decision id {pending.Id.Value} was never issued (nextDecisionId is {nextDecisionId}).");
            }

            if (state.FindUnit(pending.Unit) is null)
            {
                throw new SnapshotFormatException(
                    $"Invalid save: pending decision names unknown unit {pending.Unit.Value}.");
            }

            if (pending.Options.IsEmpty)
            {
                throw new SnapshotFormatException("Invalid save: pending decision has no options.");
            }

            if (!map.InBounds(pending.Source))
            {
                throw new SnapshotFormatException(
                    $"Invalid save: pending decision source ({pending.Source.X}, {pending.Source.Y}) is outside the map.");
            }

            // Only a decision the rules can produce may be loaded. A shrine boon is checked here, because answering it
            // changes the source square and the unit; a reaction decision (M1-11 plan call 12), an on-hit decision (M1-16b-2
            // Task 16) and a talent's decision (M1-21c) are checked with their suspended use by GameState.CheckRunState below,
            // and a level-up (M1-21f) with the experience by GameState.CheckExperience.
            if (pending.Kind == DecisionKind.ShrineBoon)
            {
                CheckShrineDecision(pending, state, map);
            }
        }

        long nextEffectSeq = PersistenceJson.Need(dto.NextEffectSeq, "nextEffectSeq");
        if (nextEffectSeq < 1)
        {
            throw new SnapshotFormatException($"Invalid save: nextEffectSeq {nextEffectSeq} is below 1.");
        }

        var effects = ReadEffects(PersistenceJson.Need(dto.Effects, "effects"), state, nextEffectSeq);

        long nextEventSeq = PersistenceJson.Need(dto.NextEventSeq, "nextEventSeq");
        var combat = dto.Combat is { } c
            ? new CombatState(
                [.. PersistenceJson.Need(c.Order, "combat order").Select(id => new UnitId(id))],
                PersistenceJson.Need(c.Current, "combat current"),
                PersistenceJson.Need(c.Round, "combat round"),
                PersistenceJson.Need(c.TurnVacated, "combat turnVacated"),
                PersistenceJson.Need(c.BeforeRound1, "combat beforeRound1"),
                [.. PersistenceJson.Need(c.TurnStartAdjacent, "combat turnStartAdjacent").Select(id => new UnitId(id))],
                [.. PersistenceJson.Need(c.LungeUsed, "combat lungeUsed").Select(id => new UnitId(id))],
                c.Lunging?.ToGrant())
            : null;
        var ended = dto.Ended is { } e
            ? new RunEnd(PersistenceJson.ParseEnum<RunEndCause>(e.Cause, "run end cause"), e.KillingEventId)
            : null;

        var resolution = dto.Resolution?.ToFrame();
        var moving = dto.Moving?.ToFrame();
        long phase = PersistenceJson.Need(dto.Phase, "phase");
        var step = PersistenceJson.ParseEnum<ClockStep>(dto.Step, "step");
        int floor = PersistenceJson.Need(dto.Floor, "floor");
        ImmutableArray<ItemInstance> items =
            [.. PersistenceJson.Need(dto.Items, "items").Select(i => PersistenceJson.Need(i, "item").ToItem())];
        int nextItemId = PersistenceJson.Need(dto.NextItemId, "nextItemId");
        int coin = PersistenceJson.Need(dto.Coin, "coin");
        int fightCount = PersistenceJson.Need(dto.FightCount, "fightCount");
        long turnId = PersistenceJson.Need(dto.TurnId, "turnId");
        int supply = PersistenceJson.Need(dto.Supply, "supply");
        var rested = dto.Rested?.ToMark();
        int experience = PersistenceJson.Need(dto.Experience, "experience");
        ImmutableArray<BankedShare> banked =
            [.. PersistenceJson.Need(dto.Banked, "banked").Select(b => PersistenceJson.Need(b, "banked entry").ToBanked())];
        bool toppedUp = PersistenceJson.Need(dto.AntechamberCatchUpApplied, "antechamberCatchUpApplied");

        // The same rules the core holds these fields to; a breach surfaces as a format error.
        GameState.CheckRunState(state.Units, state.Hero, combat, ended, nextEventSeq, pending, resolution, moving, items);
        GameState.CheckClock(phase, step, effects, nextEffectSeq);
        GameState.CheckFloor(floor, state.Config);
        GameState.CheckItems(state.Map, state.Units, items, nextItemId, coin, fightCount);
        GameState.CheckTurnIds(turnId, state.Units, combat);
        GameState.CheckSupply(supply);
        GameState.CheckRested(rested, tick, fightCount);
        GameState.CheckExperience(state.Units, state.Hero, combat, ended, pending, experience, banked, toppedUp);

        return state with
        {
            Combat = combat,
            Ended = ended,
            NextEventSeq = nextEventSeq,
            Effects = effects,
            NextEffectSeq = nextEffectSeq,
            Rng = rng,
            Pending = pending,
            Tick = tick,
            NextDecisionId = nextDecisionId,
            Resolution = resolution,
            Phase = phase,
            Step = step,
            Floor = floor,
            Moving = moving,
            Items = items,
            NextItemId = nextItemId,
            Coin = coin,
            FightCount = fightCount,
            TurnId = turnId,
            Supply = supply,
            Rested = rested,
            Experience = experience,
            Banked = banked,
            AntechamberCatchUpApplied = toppedUp,
        };
    }

    // A shrine boon decision: the unit stands on the shrine it offers, and the options are distinct boons.
    private static void CheckShrineDecision(PendingDecision pending, GameState state, GridMap map)
    {
        if (map[pending.Source] != Tile.Shrine)
        {
            throw new SnapshotFormatException(
                $"Invalid save: pending decision source ({pending.Source.X}, {pending.Source.Y}) is not a shrine.");
        }

        if (state.FindUnit(pending.Unit)!.Pos != pending.Source)
        {
            throw new SnapshotFormatException(
                $"Invalid save: unit {pending.Unit.Value} is not standing on the pending decision's source.");
        }

        NeedBoonIds(pending.Options, "pending options");
        if (pending.Options.Length != Engine.ShrineBoonChoices
            || pending.Options.Distinct().Count() != pending.Options.Length)
        {
            throw new SnapshotFormatException(
                $"Invalid save: pending options must be {Engine.ShrineBoonChoices} different boons.");
        }
    }

    /// <summary>The active effects, checked against the rules: Apply hands out seqs in order and never reuses one.</summary>
    private static ImmutableArray<EffectInstance> ReadEffects(EffectDto?[] dtos, GameState state, long nextEffectSeq)
    {
        var effects = ImmutableArray.CreateBuilder<EffectInstance>(dtos.Length);
        foreach (var e in dtos)
        {
            if (e is null)
            {
                throw new SnapshotFormatException("Invalid save: an effect is null.");
            }

            long seq = PersistenceJson.Need(e.Seq, "effect seq");
            string id = PersistenceJson.Need(e.Effect, "effect id");
            var holder = new UnitId(PersistenceJson.Need(e.Holder, "effect holder"));
            var source = new EffectSource(e.Source is { } unit ? new UnitId(unit) : null);
            var condition = e.Condition?.ToState();
            if (seq < 1 || seq >= nextEffectSeq)
            {
                throw new SnapshotFormatException(
                    $"Invalid save: effect seq {seq} was never issued (nextEffectSeq is {nextEffectSeq}).");
            }

            if (effects.Count > 0 && effects[^1].Seq >= seq)
            {
                throw new SnapshotFormatException(effects[^1].Seq == seq
                    ? $"Invalid save: two effects have seq {seq}."
                    : $"Invalid save: effect seq {seq} follows seq {effects[^1].Seq}; effects are sorted by seq.");
            }

            if (!ContentId.IsValid(id))
            {
                throw new SnapshotFormatException($"Invalid save: effect {seq} id '{id}' is not a content id.");
            }

            if (state.FindUnit(holder) is null)
            {
                throw new SnapshotFormatException($"Invalid save: effect {seq} is held by unknown unit {holder.Value}.");
            }

            // A condition instance keeps a source that has died (M1-12a plan call 8); any other effect's source is present.
            if (source.Unit is { } from && condition is null && state.FindUnit(from) is null)
            {
                throw new SnapshotFormatException($"Invalid save: effect {seq} comes from unknown unit {from.Value}.");
            }

            effects.Add(new EffectInstance(seq, id, holder, source, condition));
        }

        return effects.MoveToImmutable();
    }

    /// <summary>A saved stream counter. A stream at 2^64 - 1 can never draw again, so that value is refused here, at load.</summary>
    private static ulong NeedCounter(ulong? value, string name)
    {
        ulong counter = PersistenceJson.Need(value, name);
        if (counter == ulong.MaxValue)
        {
            throw new SnapshotFormatException($"Invalid save: {name} {counter} leaves the stream no draws.");
        }

        return counter;
    }

    private static void NeedBoonIds(ImmutableArray<int> boons, string name)
    {
        foreach (int boon in boons)
        {
            if (boon < 0 || boon >= Engine.BoonCount)
            {
                throw new SnapshotFormatException($"Invalid save: {name} holds unknown boon {boon}.");
            }
        }
    }

    // The file format. Kept apart from the domain records so that refactoring a record
    // does not silently change what is written to disk.

    private sealed class StateDto
    {
        [JsonPropertyName("version"), JsonPropertyOrder(0)] public int? Version { get; set; }
        [JsonPropertyName("rulesVersion"), JsonPropertyOrder(1)] public int? RulesVersion { get; set; }
        [JsonPropertyName("genVersion"), JsonPropertyOrder(2)] public int? GenVersion { get; set; }
        [JsonPropertyName("manifestHash"), JsonPropertyOrder(3)] public string? ManifestHash { get; set; }
        [JsonPropertyName("configHash"), JsonPropertyOrder(4)] public string? ConfigHash { get; set; }
        [JsonPropertyName("unlockHash"), JsonPropertyOrder(5)] public string? UnlockHash { get; set; }
        [JsonPropertyName("runSeed"), JsonPropertyOrder(6)] public ulong? RunSeed { get; set; }
        [JsonPropertyName("config"), JsonPropertyOrder(7)] public ConfigDto? Config { get; set; }
        [JsonPropertyName("unlocks"), JsonPropertyOrder(8)] public UnlocksDto? Unlocks { get; set; }
        [JsonPropertyName("map"), JsonPropertyOrder(9)] public string[]? Map { get; set; }
        [JsonPropertyName("units"), JsonPropertyOrder(10)] public UnitDto?[]? Units { get; set; }
        [JsonPropertyName("rng"), JsonPropertyOrder(11)] public RngStreamsDto? Rng { get; set; }
        // Required: Save always writes it (as null when nothing is pending), so its absence means a damaged file.
        [JsonPropertyName("pending"), JsonPropertyOrder(12), JsonRequired] public PendingDto? Pending { get; set; }
        [JsonPropertyName("tick"), JsonPropertyOrder(13)] public long? Tick { get; set; }
        [JsonPropertyName("nextDecisionId"), JsonPropertyOrder(14)] public int? NextDecisionId { get; set; }
        [JsonPropertyName("effects"), JsonPropertyOrder(15)] public EffectDto?[]? Effects { get; set; }
        [JsonPropertyName("nextEffectSeq"), JsonPropertyOrder(16)] public long? NextEffectSeq { get; set; }
        // Required: Save always writes these (hero, combat and ended as null when absent).
        [JsonPropertyName("hero"), JsonPropertyOrder(17), JsonRequired] public int? Hero { get; set; }
        [JsonPropertyName("combat"), JsonPropertyOrder(18), JsonRequired] public CombatDto? Combat { get; set; }
        [JsonPropertyName("ended"), JsonPropertyOrder(19), JsonRequired] public RunEndDto? Ended { get; set; }
        [JsonPropertyName("nextEventSeq"), JsonPropertyOrder(20), JsonRequired] public long? NextEventSeq { get; set; }
        // Required: Save always writes it (as null when no ability use is suspended).
        [JsonPropertyName("resolution"), JsonPropertyOrder(21), JsonRequired] public FrameDto? Resolution { get; set; }
        // The phase clock (M1-12a plan call 1): the counter and the step by name.
        [JsonPropertyName("phase"), JsonPropertyOrder(22), JsonRequired] public long? Phase { get; set; }
        [JsonPropertyName("step"), JsonPropertyOrder(23), JsonRequired] public string? Step { get; set; }

        // The floor the run is on (M1-12b owner ruling 1), 1 to the route's floor count.
        [JsonPropertyName("floor"), JsonPropertyOrder(24), JsonRequired] public int? Floor { get; set; }

        // Required: Save always writes it (as null when no step is suspended; M1-14b plan call 8, version 13).
        [JsonPropertyName("moving"), JsonPropertyOrder(25), JsonRequired] public MoveFrameDto? Moving { get; set; }

        // The run's items in id order, the next item id and the coin (M1-15a plan call 3, version 14).
        [JsonPropertyName("items"), JsonPropertyOrder(26), JsonRequired] public ItemDto?[]? Items { get; set; }
        [JsonPropertyName("nextItemId"), JsonPropertyOrder(27), JsonRequired] public int? NextItemId { get; set; }
        [JsonPropertyName("coin"), JsonPropertyOrder(28), JsonRequired] public int? Coin { get; set; }

        // The fights begun so far, the current fight's id while one is in progress (M1-15b plan call 3, version 15).
        [JsonPropertyName("fightCount"), JsonPropertyOrder(29), JsonRequired] public int? FightCount { get; set; }
        [JsonPropertyName("turnId"), JsonPropertyOrder(30), JsonRequired] public long? TurnId { get; set; }

        // The party's supply (M1-18b, version 23).
        [JsonPropertyName("supply"), JsonPropertyOrder(31), JsonRequired] public int? Supply { get; set; }

        // Required: Save always writes it (as null before the first completed rest; M1-18c, version 24).
        [JsonPropertyName("rested"), JsonPropertyOrder(32), JsonRequired] public RestMarkDto? Rested { get; set; }

        // The hero's experience, the shares not yet paid, by unit, and whether the Forecourt Top-up has run (M1-21f, version 33).
        [JsonPropertyName("experience"), JsonPropertyOrder(33), JsonRequired] public int? Experience { get; set; }
        [JsonPropertyName("banked"), JsonPropertyOrder(34), JsonRequired] public BankedShareDto?[]? Banked { get; set; }
        [JsonPropertyName("antechamberCatchUpApplied"), JsonPropertyOrder(35), JsonRequired] public bool? AntechamberCatchUpApplied { get; set; }

        public SaveHeader ToHeader() => new(
            PersistenceJson.Need(Version, "version"),
            PersistenceJson.Need(RulesVersion, "rulesVersion"),
            PersistenceJson.Need(GenVersion, "genVersion"),
            Digest.Parse(PersistenceJson.Need(ManifestHash, "manifestHash")),
            Digest.Parse(PersistenceJson.Need(ConfigHash, "configHash")),
            Digest.Parse(PersistenceJson.Need(UnlockHash, "unlockHash")),
            PersistenceJson.Need(RunSeed, "runSeed"));
    }

    /// <summary>The run configuration snapshot (RS 11.1, SV-12); sets are written sorted.</summary>
    private sealed class ConfigDto
    {
        [JsonPropertyName("routeFloorCount"), JsonPropertyOrder(0)] public int? RouteFloorCount { get; set; }
        [JsonPropertyName("routeTwoDoorsEnabled"), JsonPropertyOrder(1)] public bool? RouteTwoDoorsEnabled { get; set; }
        [JsonPropertyName("routeLastHollowChoiceEnabled"), JsonPropertyOrder(2)] public bool? RouteLastHollowChoiceEnabled { get; set; }
        [JsonPropertyName("routeDoorCamps"), JsonPropertyOrder(3)] public int[]? RouteDoorCamps { get; set; }
        [JsonPropertyName("pacingTrimmedFloors"), JsonPropertyOrder(4)] public int[]? PacingTrimmedFloors { get; set; }
        [JsonPropertyName("recruitCompanionCap"), JsonPropertyOrder(5)] public int? RecruitCompanionCap { get; set; }
        [JsonPropertyName("difficultyTier"), JsonPropertyOrder(6)] public int? DifficultyTier { get; set; }
        [JsonPropertyName("boons"), JsonPropertyOrder(7)] public string?[]? Boons { get; set; }
        [JsonPropertyName("nightmareTier"), JsonPropertyOrder(8)] public int? NightmareTier { get; set; }
        // Required: Save always writes it (as null when there is no run modifier).
        [JsonPropertyName("runModifierId"), JsonPropertyOrder(9), JsonRequired] public string? RunModifierId { get; set; }

        public static ConfigDto From(RunConfig c) => new()
        {
            RouteFloorCount = c.RouteFloorCount,
            RouteTwoDoorsEnabled = c.RouteTwoDoorsEnabled,
            RouteLastHollowChoiceEnabled = c.RouteLastHollowChoiceEnabled,
            RouteDoorCamps = c.RouteDoorCamps.OrderBy(n => n).ToArray(),
            PacingTrimmedFloors = c.PacingTrimmedFloors.OrderBy(n => n).ToArray(),
            RecruitCompanionCap = c.RecruitCompanionCap,
            DifficultyTier = c.DifficultyTier,
            Boons = c.Boons.OrderBy(b => b, StringComparer.Ordinal).ToArray(),
            NightmareTier = c.NightmareTier,
            RunModifierId = c.RunModifierId,
        };

        public RunConfig ToConfig() => new(
            PersistenceJson.Need(RouteFloorCount, "config routeFloorCount"),
            PersistenceJson.Need(RouteTwoDoorsEnabled, "config routeTwoDoorsEnabled"),
            PersistenceJson.Need(RouteLastHollowChoiceEnabled, "config routeLastHollowChoiceEnabled"),
            [.. PersistenceJson.Need(RouteDoorCamps, "config routeDoorCamps")],
            [.. PersistenceJson.Need(PacingTrimmedFloors, "config pacingTrimmedFloors")],
            PersistenceJson.Need(RecruitCompanionCap, "config recruitCompanionCap"),
            PersistenceJson.Need(DifficultyTier, "config difficultyTier"),
            [.. PersistenceJson.Need(Boons, "config boons").Select(b => PersistenceJson.Need(b, "config boon"))],
            PersistenceJson.Need(NightmareTier, "config nightmareTier"),
            RunModifierId);
    }

    /// <summary>The unlock snapshot: its ids, sorted.</summary>
    private sealed class UnlocksDto
    {
        [JsonPropertyName("ids"), JsonPropertyOrder(0)] public string[]? Ids { get; set; }
    }

    private sealed class UnitDto
    {
        [JsonPropertyName("id"), JsonPropertyOrder(0)] public int? Id { get; set; }
        [JsonPropertyName("x"), JsonPropertyOrder(1)] public int? X { get; set; }
        [JsonPropertyName("y"), JsonPropertyOrder(2)] public int? Y { get; set; }
        [JsonPropertyName("faction"), JsonPropertyOrder(3)] public string? Faction { get; set; }
        [JsonPropertyName("boons"), JsonPropertyOrder(4)] public int[]? Boons { get; set; }
        [JsonPropertyName("stats"), JsonPropertyOrder(5), JsonRequired] public StatsDto? Stats { get; set; }
        [JsonPropertyName("hp"), JsonPropertyOrder(6), JsonRequired] public int? Hp { get; set; }
        [JsonPropertyName("budget"), JsonPropertyOrder(7), JsonRequired] public BudgetDto? Budget { get; set; }
        [JsonPropertyName("spent"), JsonPropertyOrder(8), JsonRequired] public PoolSpendDto?[]? Spent { get; set; }
        // Required: Save always writes it (as null when the unit holds no opener mark).
        [JsonPropertyName("opener"), JsonPropertyOrder(9), JsonRequired] public OpenerDto? Opener { get; set; }

        // The ids of the abilities the unit holds (M1-11 plan call 2), in stored (ordinal) order.
        [JsonPropertyName("abilities"), JsonPropertyOrder(10), JsonRequired] public string[]? Abilities { get; set; }

        // The unit's reaction policy overrides (M1-11 plan call 13), in stored (ability id) order.
        [JsonPropertyName("reactions"), JsonPropertyOrder(11), JsonRequired] public ReactionSettingDto?[]? Reactions { get; set; }

        // The turn starts lost to hard conditions in this fight (CO 5.7; M1-12a).
        [JsonPropertyName("hardTurnsLostThisFight"), JsonPropertyOrder(12), JsonRequired] public int? HardTurnsLostThisFight { get; set; }

        // The unit's rank by name (M1-12b owner ruling 1).
        [JsonPropertyName("rank"), JsonPropertyOrder(13), JsonRequired] public string? Rank { get; set; }

        // The unit's size by name, the Frighten repeat set and the Rally record, each id-sorted (M1-14a plan call 1).
        [JsonPropertyName("size"), JsonPropertyOrder(14), JsonRequired] public string? Size { get; set; }
        [JsonPropertyName("frightenedBy"), JsonPropertyOrder(15), JsonRequired] public int[]? FrightenedBy { get; set; }
        [JsonPropertyName("rallied"), JsonPropertyOrder(16), JsonRequired] public int[]? Rallied { get; set; }

        // The unit's active weapon set by name (M1-15a owner ruling 1).
        [JsonPropertyName("activeSet"), JsonPropertyOrder(17), JsonRequired] public string? ActiveSet { get; set; }

        // The turn id each key was last used on, key-sorted (M1-16b-2 WA-51).
        [JsonPropertyName("lastUsed"), JsonPropertyOrder(18), JsonRequired] public TurnKeyUseDto?[]? LastUsed { get; set; }

        // The round each once-per-round key was last stamped on the unit, key-sorted (M1-16c-2 lead's call 2).
        [JsonPropertyName("roundMarks"), JsonPropertyOrder(19), JsonRequired] public RoundKeyUseDto?[]? RoundMarks { get; set; }

        // The unit's off-turn onHit policy by name (M1-16d-2; owner answer 13).
        [JsonPropertyName("offTurnOnHit"), JsonPropertyOrder(20), JsonRequired] public string? OffTurnOnHit { get; set; }

        // The unit's class (M1-19b). Required: Save always writes it (as null when the unit has none).
        [JsonPropertyName("class"), JsonPropertyOrder(21), JsonRequired] public UnitClassDto? Class { get; set; }

        // What the unit's Empower lines left for its turn, by verb, then target (M1-20e).
        [JsonPropertyName("empowerMarks"), JsonPropertyOrder(22), JsonRequired] public EmpowerMarkDto?[]? EmpowerMarks { get; set; }

        // The Momentum the unit holds (M1-20f). Required: Save always writes it (as null when the unit has none).
        [JsonPropertyName("momentum"), JsonPropertyOrder(23), JsonRequired] public MomentumDto? Momentum { get; set; }

        // The experience the unit is worth (M1-21f). Required: Save always writes it (as null when the unit has none).
        [JsonPropertyName("share"), JsonPropertyOrder(24), JsonRequired] public ShareDto? Share { get; set; }
    }

    /// <summary>
    /// A unit's class (M1-19b): the class id and the learned stances, in stored (ordinal) order, and its picks (M1-21b):
    /// the talents, in stored (ordinal) order, and the subclass id, written as null when there is none. The ids, a null
    /// stance or talent included, are checked by <see cref="GameState.Create"/>.
    /// </summary>
    private sealed class UnitClassDto
    {
        [JsonPropertyName("id"), JsonPropertyOrder(0), JsonRequired] public string? Id { get; set; }
        [JsonPropertyName("stances"), JsonPropertyOrder(1), JsonRequired] public string[]? Stances { get; set; }
        [JsonPropertyName("talents"), JsonPropertyOrder(2), JsonRequired] public string[]? Talents { get; set; }
        [JsonPropertyName("subclass"), JsonPropertyOrder(3), JsonRequired] public string? Subclass { get; set; }

        public static UnitClassDto From(UnitClass c) =>
            new() { Id = c.Id, Stances = c.Stances.ToArray(), Talents = c.Talents.ToArray(), Subclass = c.Subclass };

        public UnitClass ToClass() =>
            new(
                PersistenceJson.Need(Id, "unit class id"), [.. PersistenceJson.Need(Stances, "unit class stances")],
                [.. PersistenceJson.Need(Talents, "unit class talents")], Subclass);
    }

    /// <summary>One last-used record: the key and the turn id it was last used on (WA-51).</summary>
    private sealed class TurnKeyUseDto
    {
        [JsonPropertyName("key"), JsonPropertyOrder(0), JsonRequired] public string? Key { get; set; }
        [JsonPropertyName("turnId"), JsonPropertyOrder(1), JsonRequired] public long? TurnId { get; set; }

        public TurnKeyUse ToUse() => new(PersistenceJson.Need(Key, "lastUsed key"), PersistenceJson.Need(TurnId, "lastUsed turnId"));
    }

    /// <summary>One Empower mark: the line's verb, the target and the turn id (M1-20e).</summary>
    private sealed class EmpowerMarkDto
    {
        [JsonPropertyName("verb"), JsonPropertyOrder(0), JsonRequired] public string? Verb { get; set; }
        [JsonPropertyName("target"), JsonPropertyOrder(1), JsonRequired] public int? Target { get; set; }
        [JsonPropertyName("turnId"), JsonPropertyOrder(2), JsonRequired] public long? TurnId { get; set; }

        public EmpowerMark ToMark() =>
            new(
                PersistenceJson.Need(Verb, "empowerMarks verb"),
                new UnitId(PersistenceJson.Need(Target, "empowerMarks target")),
                PersistenceJson.Need(TurnId, "empowerMarks turnId"));
    }

    /// <summary>A unit's Momentum: the target and the holder's turn ends left (M1-20f).</summary>
    private sealed class MomentumDto
    {
        [JsonPropertyName("target"), JsonPropertyOrder(0), JsonRequired] public int? Target { get; set; }
        [JsonPropertyName("turnEndsLeft"), JsonPropertyOrder(1), JsonRequired] public int? TurnEndsLeft { get; set; }

        public Momentum ToMomentum() =>
            new(
                new UnitId(PersistenceJson.Need(Target, "momentum target")),
                PersistenceJson.Need(TurnEndsLeft, "momentum turnEndsLeft"));
    }

    /// <summary>A foe's experience share: its nominal value and the expected level in tenths (M1-21f).</summary>
    private sealed class ShareDto
    {
        [JsonPropertyName("nominal"), JsonPropertyOrder(0), JsonRequired] public int? Nominal { get; set; }
        [JsonPropertyName("expectedTenths"), JsonPropertyOrder(1), JsonRequired] public int? ExpectedTenths { get; set; }

        public ExperienceShare ToShare() =>
            new(PersistenceJson.Need(Nominal, "share nominal"), PersistenceJson.Need(ExpectedTenths, "share expectedTenths"));
    }

    /// <summary>One banked share: the foe that has left the state, and its share's fields (M1-21f).</summary>
    private sealed class BankedShareDto
    {
        [JsonPropertyName("member"), JsonPropertyOrder(0), JsonRequired] public int? Member { get; set; }
        [JsonPropertyName("nominal"), JsonPropertyOrder(1), JsonRequired] public int? Nominal { get; set; }
        [JsonPropertyName("expectedTenths"), JsonPropertyOrder(2), JsonRequired] public int? ExpectedTenths { get; set; }

        public BankedShare ToBanked() =>
            new(
                new UnitId(PersistenceJson.Need(Member, "banked member")),
                PersistenceJson.Need(Nominal, "banked nominal"),
                PersistenceJson.Need(ExpectedTenths, "banked expectedTenths"));
    }

    /// <summary>One round mark: the key and the round it was last stamped on (M1-16c-2 lead's call 2).</summary>
    private sealed class RoundKeyUseDto
    {
        [JsonPropertyName("key"), JsonPropertyOrder(0), JsonRequired] public string? Key { get; set; }
        [JsonPropertyName("round"), JsonPropertyOrder(1), JsonRequired] public long? Round { get; set; }

        public RoundKeyUse ToUse() => new(PersistenceJson.Need(Key, "roundMarks key"), PersistenceJson.Need(Round, "roundMarks round"));
    }

    /// <summary>
    /// An item instance (M1-15a plan call 3): its id, record, location, the stack size in force at its creation, the stack
    /// pool's spent count, the property pools' spent counts (<c>pools</c>, M1-16e-3), whether the party has ever held it,
    /// and its origin. Its structure is checked by
    /// <see cref="GameState.CheckItems(GridMap, ImmutableArray{Unit}, ImmutableArray{ItemInstance}, int, int, int)"/>.
    /// </summary>
    private sealed class ItemDto
    {
        [JsonPropertyName("id"), JsonPropertyOrder(0), JsonRequired] public int? Id { get; set; }
        [JsonPropertyName("record"), JsonPropertyOrder(1), JsonRequired] public string? Record { get; set; }
        [JsonPropertyName("location"), JsonPropertyOrder(2), JsonRequired] public LocationDto? Location { get; set; }
        [JsonPropertyName("stackMax"), JsonPropertyOrder(3), JsonRequired] public int? StackMax { get; set; }
        [JsonPropertyName("spent"), JsonPropertyOrder(4), JsonRequired] public int? Spent { get; set; }
        [JsonPropertyName("pools"), JsonPropertyOrder(5), JsonRequired] public PoolSpendDto?[]? Pools { get; set; }
        [JsonPropertyName("everHeld"), JsonPropertyOrder(6), JsonRequired] public bool? EverHeld { get; set; }
        [JsonPropertyName("origin"), JsonPropertyOrder(7), JsonRequired] public OriginDto? Origin { get; set; }

        public static ItemDto From(ItemInstance i) => new()
        {
            Id = i.Id,
            Record = i.Record,
            Location = LocationDto.From(i.Location),
            StackMax = i.StackMax,
            Spent = i.Spent,
            Pools = PoolSpendDto.From(i.Pools),
            EverHeld = i.EverHeld,
            Origin = new OriginDto { Channel = i.Origin.Channel.ToString(), Floor = i.Origin.Floor },
        };

        public ItemInstance ToItem()
        {
            var origin = PersistenceJson.Need(Origin, "item origin");
            return new ItemInstance(
                PersistenceJson.Need(Id, "item id"),
                PersistenceJson.Need(Record, "item record"),
                PersistenceJson.Need(Location, "item location").ToLocation(),
                PersistenceJson.Need(StackMax, "item stackMax"),
                PersistenceJson.Need(Spent, "item spent"),
                PersistenceJson.Need(EverHeld, "item everHeld"),
                new ItemOrigin(
                    PersistenceJson.ParseEnum<ItemChannel>(origin.Channel, "item origin channel"),
                    PersistenceJson.Need(origin.Floor, "item origin floor")),
                PoolSpendDto.ToSpends(PersistenceJson.Need(Pools, "item pools"), "item pool spend"));
        }
    }

    /// <summary>
    /// An item's location, tagged by <see cref="Kind"/>: <c>weaponSet</c> (<c>unit</c>, <c>set</c> and <c>hand</c> by
    /// name), <c>armour</c> (<c>unit</c>), <c>belt</c> and <c>pack</c> (<c>unit</c>, <c>index</c>), <c>partyKeys</c>
    /// (no fields), and from M1-15b <c>ground</c> (<c>x</c>, <c>y</c>, <c>fightId</c>), <c>claimed</c> (<c>unit</c>,
    /// <c>fightId</c>) and <c>carried</c> (<c>unit</c>). Fields the kind does not use are left out, and a file that
    /// carries one, lacks one, or names another kind is refused.
    /// </summary>
    private sealed class LocationDto
    {
        private const string WeaponSetKind = "weaponSet";
        private const string ArmourKind = "armour";
        private const string BeltKind = "belt";
        private const string PackKind = "pack";
        private const string PartyKeysKind = "partyKeys";
        private const string GroundKind = "ground";
        private const string ClaimedKind = "claimed";
        private const string CarriedKind = "carried";

        [JsonPropertyName("kind"), JsonPropertyOrder(0), JsonRequired] public string? Kind { get; set; }

        [JsonPropertyName("unit"), JsonPropertyOrder(1)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Unit { get; set; }

        [JsonPropertyName("set"), JsonPropertyOrder(2)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Set { get; set; }

        [JsonPropertyName("hand"), JsonPropertyOrder(3)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Hand { get; set; }

        [JsonPropertyName("index"), JsonPropertyOrder(4)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Index { get; set; }

        [JsonPropertyName("x"), JsonPropertyOrder(5)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? X { get; set; }

        [JsonPropertyName("y"), JsonPropertyOrder(6)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Y { get; set; }

        [JsonPropertyName("fightId"), JsonPropertyOrder(7)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? FightId { get; set; }

        public static LocationDto From(ItemLocation l) => l switch
        {
            WeaponSetSlot w => new LocationDto { Kind = WeaponSetKind, Unit = w.Unit.Value, Set = w.Set.ToString(), Hand = w.Hand.ToString() },
            ArmourSlot a => new LocationDto { Kind = ArmourKind, Unit = a.Unit.Value },
            BeltSlot b => new LocationDto { Kind = BeltKind, Unit = b.Unit.Value, Index = b.Index },
            PackSlot p => new LocationDto { Kind = PackKind, Unit = p.Unit.Value, Index = p.Index },
            PartyKeys => new LocationDto { Kind = PartyKeysKind },
            GroundSpot g => new LocationDto { Kind = GroundKind, X = g.Square.X, Y = g.Square.Y, FightId = g.FightId },
            ClaimedBy c => new LocationDto { Kind = ClaimedKind, Unit = c.Unit.Value, FightId = c.FightId },
            CarriedBy c => new LocationDto { Kind = CarriedKind, Unit = c.Monster.Value },
            _ => throw new InvalidOperationException(
                $"Cannot save an item at a {l?.GetType().Name ?? "null"} location; a location is one of weaponSet, armour, belt, pack, partyKeys, ground, claimed and carried."),
        };

        public ItemLocation ToLocation()
        {
            string kind = PersistenceJson.Need(Kind, "item location kind");
            bool noGround = X is null && Y is null;
            bool fits = kind switch
            {
                WeaponSetKind => Index is null && noGround && FightId is null,
                ArmourKind => Set is null && Hand is null && Index is null && noGround && FightId is null,
                BeltKind or PackKind => Set is null && Hand is null && noGround && FightId is null,
                PartyKeysKind => Unit is null && Set is null && Hand is null && Index is null && noGround && FightId is null,
                GroundKind => Unit is null && Set is null && Hand is null && Index is null,
                ClaimedKind => Set is null && Hand is null && Index is null && noGround,
                CarriedKind => Set is null && Hand is null && Index is null && noGround && FightId is null,
                _ => throw new SnapshotFormatException($"Invalid save: unknown item location kind '{kind}'."),
            };
            if (!fits)
            {
                throw new SnapshotFormatException($"Invalid save: a {kind} location carries a field its kind does not use.");
            }

            if (kind == PartyKeysKind)
            {
                return PartyKeys.Instance;
            }

            if (kind == GroundKind)
            {
                return new GroundSpot(
                    new GridPos(PersistenceJson.Need(X, "ground location x"), PersistenceJson.Need(Y, "ground location y")),
                    PersistenceJson.Need(FightId, "ground location fightId"));
            }

            var unit = new UnitId(PersistenceJson.Need(Unit, $"{kind} location unit"));
            return kind switch
            {
                WeaponSetKind => new WeaponSetSlot(
                    unit,
                    PersistenceJson.ParseEnum<WeaponSetId>(Set, "weaponSet location set"),
                    PersistenceJson.ParseEnum<Hand>(Hand, "weaponSet location hand")),
                ArmourKind => new ArmourSlot(unit),
                ClaimedKind => new ClaimedBy(unit, PersistenceJson.Need(FightId, "claimed location fightId")),
                CarriedKind => new CarriedBy(unit),
                BeltKind => new BeltSlot(unit, PersistenceJson.Need(Index, "belt location index")),
                _ => new PackSlot(unit, PersistenceJson.Need(Index, "pack location index")),
            };
        }
    }

    /// <summary>An item's origin: the channel by name and the floor.</summary>
    private sealed class OriginDto
    {
        [JsonPropertyName("channel"), JsonPropertyOrder(0), JsonRequired] public string? Channel { get; set; }
        [JsonPropertyName("floor"), JsonPropertyOrder(1), JsonRequired] public int? Floor { get; set; }
    }

    /// <summary>A reaction policy override: the ability id and the mode by name.</summary>
    private sealed class ReactionSettingDto
    {
        [JsonPropertyName("ability"), JsonPropertyOrder(0), JsonRequired] public string? Ability { get; set; }
        [JsonPropertyName("mode"), JsonPropertyOrder(1), JsonRequired] public string? Mode { get; set; }

        public ReactionSetting ToSetting() => new(
            PersistenceJson.Need(Ability, "reaction ability"),
            PersistenceJson.ParseEnum<ReactionMode>(Mode, "reaction mode"));
    }

    /// <summary>An opener's charge to its striker's round-1 turn (M1-11 plan call 6).</summary>
    private sealed class OpenerDto
    {
        [JsonPropertyName("charged"), JsonPropertyOrder(0), JsonRequired] public BudgetDto? Charged { get; set; }
        [JsonPropertyName("turnPools"), JsonPropertyOrder(1), JsonRequired] public PoolSpendDto?[]? TurnPools { get; set; }

        public OpenerCharge ToCharge() => new(
            PersistenceJson.Need(Charged, "opener charged").ToBudget(),
            PoolSpendDto.ToSpends(PersistenceJson.Need(TurnPools, "opener turnPools"), "opener turn pool"));
    }

    /// <summary>A unit's turn budget (AB 14.2), as used counts and flags.</summary>
    private sealed class BudgetDto
    {
        [JsonPropertyName("movementUsed"), JsonPropertyOrder(0), JsonRequired] public int? MovementUsed { get; set; }
        [JsonPropertyName("actionsUsed"), JsonPropertyOrder(1), JsonRequired] public int? ActionsUsed { get; set; }
        [JsonPropertyName("bonusUsed"), JsonPropertyOrder(2), JsonRequired] public bool? BonusUsed { get; set; }
        [JsonPropertyName("reactionUsed"), JsonPropertyOrder(3), JsonRequired] public bool? ReactionUsed { get; set; }
        [JsonPropertyName("freeUsed"), JsonPropertyOrder(4), JsonRequired] public bool? FreeUsed { get; set; }
        [JsonPropertyName("campSpent"), JsonPropertyOrder(5), JsonRequired] public bool? CampSpent { get; set; }
        [JsonPropertyName("movementGranted"), JsonPropertyOrder(6), JsonRequired] public int? MovementGranted { get; set; }
        [JsonPropertyName("disengaged"), JsonPropertyOrder(7), JsonRequired] public bool? Disengaged { get; set; }
        [JsonPropertyName("attacksUsed"), JsonPropertyOrder(8), JsonRequired] public int? AttacksUsed { get; set; }
        [JsonPropertyName("attacksAllowed"), JsonPropertyOrder(9), JsonRequired] public int? AttacksAllowed { get; set; }
        [JsonPropertyName("actionWeapon"), JsonPropertyOrder(10), JsonRequired] public int? ActionWeapon { get; set; }
        [JsonPropertyName("bonusWeapon"), JsonPropertyOrder(11), JsonRequired] public int? BonusWeapon { get; set; }

        // The own-turn movement fact and attack record (M1-16c-2; version 17).
        [JsonPropertyName("squaresMoved"), JsonPropertyOrder(12), JsonRequired] public int? SquaresMoved { get; set; }
        [JsonPropertyName("attacksDeclared"), JsonPropertyOrder(13), JsonRequired] public int? AttacksDeclared { get; set; }
        [JsonPropertyName("lightAttackAction"), JsonPropertyOrder(14), JsonRequired] public int? LightAttackAction { get; set; }

        // Raise's bit (M1-17f-1; version 21).
        [JsonPropertyName("raised"), JsonPropertyOrder(15), JsonRequired] public bool? Raised { get; set; }

        // The action Onslaught adds to the turn (M1-20b; version 26).
        [JsonPropertyName("extraActions"), JsonPropertyOrder(16), JsonRequired] public int? ExtraActions { get; set; }

        // Bar the Way's stopped marker and its two baselines (M1-20c; version 27).
        [JsonPropertyName("stopped"), JsonPropertyOrder(17), JsonRequired] public bool? Stopped { get; set; }
        [JsonPropertyName("stopGranted"), JsonPropertyOrder(18), JsonRequired] public int? StopGranted { get; set; }
        [JsonPropertyName("stopUsed"), JsonPropertyOrder(19), JsonRequired] public int? StopUsed { get; set; }

        public static BudgetDto From(TurnBudget b) => new()
        {
            MovementUsed = b.MovementUsed,
            ActionsUsed = b.ActionsUsed,
            BonusUsed = b.BonusUsed,
            ReactionUsed = b.ReactionUsed,
            FreeUsed = b.FreeUsed,
            CampSpent = b.CampSpent,
            MovementGranted = b.MovementGranted,
            Disengaged = b.Disengaged,
            AttacksUsed = b.AttacksUsed,
            AttacksAllowed = b.AttacksAllowed,
            ActionWeapon = b.ActionWeapon,
            BonusWeapon = b.BonusWeapon,
            SquaresMoved = b.SquaresMoved,
            AttacksDeclared = b.AttacksDeclared,
            LightAttackAction = b.LightAttackAction,
            Raised = b.Raised,
            ExtraActions = b.ExtraActions,
            Stopped = b.Stopped,
            StopGranted = b.StopGranted,
            StopUsed = b.StopUsed,
        };

        public TurnBudget ToBudget() => new(
            PersistenceJson.Need(MovementUsed, "budget movementUsed"),
            PersistenceJson.Need(ActionsUsed, "budget actionsUsed"),
            PersistenceJson.Need(BonusUsed, "budget bonusUsed"),
            PersistenceJson.Need(ReactionUsed, "budget reactionUsed"),
            PersistenceJson.Need(FreeUsed, "budget freeUsed"),
            PersistenceJson.Need(CampSpent, "budget campSpent"),
            PersistenceJson.Need(MovementGranted, "budget movementGranted"),
            PersistenceJson.Need(Disengaged, "budget disengaged"),
            PersistenceJson.Need(AttacksUsed, "budget attacksUsed"),
            PersistenceJson.Need(AttacksAllowed, "budget attacksAllowed"),
            ActionWeapon,
            BonusWeapon,
            PersistenceJson.Need(SquaresMoved, "budget squaresMoved"),
            PersistenceJson.Need(AttacksDeclared, "budget attacksDeclared"),
            PersistenceJson.Need(LightAttackAction, "budget lightAttackAction"),
            PersistenceJson.Need(Raised, "budget raised"),
            PersistenceJson.Need(ExtraActions, "budget extraActions"),
            PersistenceJson.Need(Stopped, "budget stopped"),
            PersistenceJson.Need(StopGranted, "budget stopGranted"),
            PersistenceJson.Need(StopUsed, "budget stopUsed"));
    }

    /// <summary>How much of one pool a unit has spent; the list is written in stored (pool id) order.</summary>
    private sealed class PoolSpendDto
    {
        [JsonPropertyName("pool"), JsonPropertyOrder(0), JsonRequired] public string? Pool { get; set; }
        [JsonPropertyName("spent"), JsonPropertyOrder(1), JsonRequired] public int? Spent { get; set; }

        public static PoolSpendDto[] From(ImmutableArray<PoolSpend> spends) =>
            spends.Select(p => new PoolSpendDto { Pool = p.PoolId, Spent = p.Spent }).ToArray();

        public static ImmutableArray<PoolSpend> ToSpends(PoolSpendDto?[] dtos, string name) =>
            [.. dtos.Select(p => PersistenceJson.Need(p, name).ToSpend())];

        public PoolSpend ToSpend() => new(
            PersistenceJson.Need(Pool, "spent pool"), PersistenceJson.Need(Spent, "spent count"));
    }

    /// <summary>
    /// The fight in progress: the initiative order as unit ids, the current slot, the round, the vacated-turn and
    /// before-round-1 markers, the turn holder's own-turn id lists (M1-16c-2 lead's call 3), each id-sorted, and its
    /// Lunging grant (M1-16e-4 lead's call 16), written as null when there is none.
    /// </summary>
    private sealed class CombatDto
    {
        [JsonPropertyName("order"), JsonPropertyOrder(0), JsonRequired] public int[]? Order { get; set; }
        [JsonPropertyName("current"), JsonPropertyOrder(1), JsonRequired] public int? Current { get; set; }
        [JsonPropertyName("round"), JsonPropertyOrder(2), JsonRequired] public long? Round { get; set; }
        [JsonPropertyName("turnVacated"), JsonPropertyOrder(3), JsonRequired] public bool? TurnVacated { get; set; }
        [JsonPropertyName("beforeRound1"), JsonPropertyOrder(4), JsonRequired] public bool? BeforeRound1 { get; set; }
        [JsonPropertyName("turnStartAdjacent"), JsonPropertyOrder(5), JsonRequired] public int[]? TurnStartAdjacent { get; set; }
        [JsonPropertyName("lungeUsed"), JsonPropertyOrder(6), JsonRequired] public int[]? LungeUsed { get; set; }
        // Required: Save always writes it (as null when the holder has no grant).
        [JsonPropertyName("lunging"), JsonPropertyOrder(7), JsonRequired] public LungingDto? Lunging { get; set; }
    }

    /// <summary>The turn holder's Lunging grant (M1-16e-4): the named target's unit id and the granted squares used.</summary>
    private sealed class LungingDto
    {
        [JsonPropertyName("target"), JsonPropertyOrder(0), JsonRequired] public int? Target { get; set; }
        [JsonPropertyName("used"), JsonPropertyOrder(1), JsonRequired] public int? Used { get; set; }

        public LungingGrant ToGrant() => new(
            new UnitId(PersistenceJson.Need(Target, "lunging target")), PersistenceJson.Need(Used, "lunging used"));
    }

    /// <summary>The rest mark (M1-18c): the tick and the fight count of the last completed short rest.</summary>
    private sealed class RestMarkDto
    {
        [JsonPropertyName("tick"), JsonPropertyOrder(0), JsonRequired] public long? Tick { get; set; }
        [JsonPropertyName("fightCount"), JsonPropertyOrder(1), JsonRequired] public int? FightCount { get; set; }

        public RestMark ToMark() => new(
            PersistenceJson.Need(Tick, "rested tick"), PersistenceJson.Need(FightCount, "rested fightCount"));
    }

    /// <summary>The run end; the cause by name, the killing event id null unless the hero died.</summary>
    private sealed class RunEndDto
    {
        [JsonPropertyName("cause"), JsonPropertyOrder(0), JsonRequired] public string? Cause { get; set; }
        // Required: Save always writes it (as null when the cause is not a hero death).
        [JsonPropertyName("killingEventId"), JsonPropertyOrder(1), JsonRequired] public long? KillingEventId { get; set; }
    }

    /// <summary>A unit's stat block; enums are written by name, trained skills in skill order.</summary>
    private sealed class StatsDto
    {
        [JsonPropertyName("level"), JsonPropertyOrder(0), JsonRequired] public int? Level { get; set; }
        [JsonPropertyName("abilities"), JsonPropertyOrder(1), JsonRequired] public AbilitiesDto? Abilities { get; set; }
        [JsonPropertyName("mainAbility"), JsonPropertyOrder(2), JsonRequired] public string? MainAbility { get; set; }
        [JsonPropertyName("trainedSave"), JsonPropertyOrder(3), JsonRequired] public string? TrainedSave { get; set; }
        [JsonPropertyName("trainedSkills"), JsonPropertyOrder(4), JsonRequired] public string?[]? TrainedSkills { get; set; }
        [JsonPropertyName("hpTier"), JsonPropertyOrder(5), JsonRequired] public string? HpTier { get; set; }
        [JsonPropertyName("tableHp"), JsonPropertyOrder(6), JsonRequired] public int? TableHp { get; set; }

        public static StatsDto From(UnitStats s) => new()
        {
            Level = s.Level,
            Abilities = new AbilitiesDto
            {
                Strength = s.Abilities.Strength,
                Dexterity = s.Abilities.Dexterity,
                Constitution = s.Abilities.Constitution,
                Intelligence = s.Abilities.Intelligence,
                Wisdom = s.Abilities.Wisdom,
                Presence = s.Abilities.Presence,
            },
            MainAbility = s.MainAbility.ToString(),
            TrainedSave = s.TrainedSave.ToString(),
            TrainedSkills = s.TrainedSkills.Select(k => (string?)k.ToString()).ToArray(),
            HpTier = s.HpTier.ToString(),
            TableHp = s.TableHp,
        };

        public UnitStats ToStats()
        {
            var a = PersistenceJson.Need(Abilities, "stats abilities");
            return new UnitStats(
                PersistenceJson.Need(Level, "stats level"),
                new Dungeon.Core.Stats.Abilities(
                    PersistenceJson.Need(a.Strength, "stats strength"),
                    PersistenceJson.Need(a.Dexterity, "stats dexterity"),
                    PersistenceJson.Need(a.Constitution, "stats constitution"),
                    PersistenceJson.Need(a.Intelligence, "stats intelligence"),
                    PersistenceJson.Need(a.Wisdom, "stats wisdom"),
                    PersistenceJson.Need(a.Presence, "stats presence")),
                PersistenceJson.ParseEnum<Ability>(MainAbility, "main ability"),
                PersistenceJson.ParseEnum<Save>(TrainedSave, "trained save"),
                [.. PersistenceJson.Need(TrainedSkills, "stats trainedSkills")
                    .Select(k => PersistenceJson.ParseEnum<Skill>(k, "trained skill"))],
                PersistenceJson.ParseEnum<HpTier>(HpTier, "hp tier"),
                PersistenceJson.Need(TableHp, "stats tableHp"));
        }
    }

    private sealed class AbilitiesDto
    {
        [JsonPropertyName("strength"), JsonPropertyOrder(0), JsonRequired] public int? Strength { get; set; }
        [JsonPropertyName("dexterity"), JsonPropertyOrder(1), JsonRequired] public int? Dexterity { get; set; }
        [JsonPropertyName("constitution"), JsonPropertyOrder(2), JsonRequired] public int? Constitution { get; set; }
        [JsonPropertyName("intelligence"), JsonPropertyOrder(3), JsonRequired] public int? Intelligence { get; set; }
        [JsonPropertyName("wisdom"), JsonPropertyOrder(4), JsonRequired] public int? Wisdom { get; set; }
        [JsonPropertyName("presence"), JsonPropertyOrder(5), JsonRequired] public int? Presence { get; set; }
    }

    /// <summary>The stream counters (the next draw index of each stream); keys are not stored.</summary>
    private sealed class RngStreamsDto
    {
        [JsonPropertyName("combat"), JsonPropertyOrder(0)] public ulong? Combat { get; set; }
        [JsonPropertyName("shrine"), JsonPropertyOrder(1)] public ulong? Shrine { get; set; }
    }

    /// <summary>
    /// An active effect; <c>source</c> is the source unit's id, or null for the environment; <c>condition</c> is the
    /// condition part (M1-12a plan call 2), or null.
    /// </summary>
    private sealed class EffectDto
    {
        [JsonPropertyName("seq"), JsonPropertyOrder(0)] public long? Seq { get; set; }
        [JsonPropertyName("effect"), JsonPropertyOrder(1)] public string? Effect { get; set; }
        [JsonPropertyName("holder"), JsonPropertyOrder(2)] public int? Holder { get; set; }
        // Required: Save always writes it (as null for the environment).
        [JsonPropertyName("source"), JsonPropertyOrder(3), JsonRequired] public int? Source { get; set; }
        // Required: Save always writes it (as null for an instance with no condition part).
        [JsonPropertyName("condition"), JsonPropertyOrder(4), JsonRequired] public ConditionDto? Condition { get; set; }
    }

    /// <summary>
    /// A condition part (M1-12a plan call 2): the terms in stored (canonical) order; the source faction by name, or null
    /// for the environment; every optional field written, as null when absent.
    /// </summary>
    private sealed class ConditionDto
    {
        [JsonPropertyName("value"), JsonPropertyOrder(0), JsonRequired] public int? Value { get; set; }
        [JsonPropertyName("appliedPhase"), JsonPropertyOrder(1), JsonRequired] public long? AppliedPhase { get; set; }
        [JsonPropertyName("turnsCounted"), JsonPropertyOrder(2), JsonRequired] public int? TurnsCounted { get; set; }
        [JsonPropertyName("terms"), JsonPropertyOrder(3), JsonRequired] public TermDto?[]? Terms { get; set; }
        [JsonPropertyName("charges"), JsonPropertyOrder(4), JsonRequired] public int? Charges { get; set; }
        [JsonPropertyName("recordedDifficulty"), JsonPropertyOrder(5), JsonRequired] public long? RecordedDifficulty { get; set; }
        [JsonPropertyName("sourceFaction"), JsonPropertyOrder(6), JsonRequired] public string? SourceFaction { get; set; }
        [JsonPropertyName("sustainedBy"), JsonPropertyOrder(7), JsonRequired] public long? SustainedBy { get; set; }
        [JsonPropertyName("ownTurn"), JsonPropertyOrder(8), JsonRequired] public bool? OwnTurn { get; set; }
        [JsonPropertyName("onOutOfCombatTerms"), JsonPropertyOrder(9), JsonRequired] public bool? OnOutOfCombatTerms { get; set; }
        [JsonPropertyName("markedHard"), JsonPropertyOrder(10), JsonRequired] public bool? MarkedHard { get; set; }

        public static ConditionDto From(ConditionState c)
        {
            if (c.Terms.IsDefault)
            {
                throw new InvalidOperationException("Cannot save a condition whose terms are uninitialised.");
            }

            return new ConditionDto
            {
                Value = c.Value,
                AppliedPhase = c.AppliedPhase,
                TurnsCounted = c.TurnsCounted,
                Terms = c.Terms.Select(TermDto.Of).ToArray(),
                Charges = c.Charges,
                RecordedDifficulty = c.RecordedDifficulty,
                SourceFaction = c.SourceFaction?.ToString(),
                SustainedBy = c.SustainedBy,
                OwnTurn = c.OwnTurn,
                OnOutOfCombatTerms = c.OnOutOfCombatTerms,
                MarkedHard = c.MarkedHard,
            };
        }

        public ConditionState ToState() => new(
            PersistenceJson.Need(Value, "condition value"),
            PersistenceJson.Need(AppliedPhase, "condition appliedPhase"),
            PersistenceJson.Need(TurnsCounted, "condition turnsCounted"),
            [.. PersistenceJson.Need(Terms, "condition terms").Select(t => PersistenceJson.Need(t, "condition term").ToTerm())],
            Charges,
            RecordedDifficulty,
            SourceFaction is null ? null : PersistenceJson.ParseEnum<Faction>(SourceFaction, "condition sourceFaction"),
            SustainedBy,
            PersistenceJson.Need(OwnTurn, "condition ownTurn"),
            PersistenceJson.Need(OnOutOfCombatTerms, "condition onOutOfCombatTerms"),
            PersistenceJson.Need(MarkedHard, "condition markedHard"));
    }

    /// <summary>
    /// A duration term (M1-12a plan call 2), tagged by <see cref="Type"/>, the term's JSON key: <c>turns</c> (<c>n</c>),
    /// <c>saveEnds</c> (<c>save</c>, <c>cap</c>, <c>graceTurns</c>), <c>charges</c> (<c>n</c>, <c>on</c>,
    /// <c>fallback</c>), <c>trigger</c> (<c>event</c>, <c>cap</c> when capped), <c>sustained</c> (<c>max</c>),
    /// <c>staged</c> (<c>stages</c>, <c>save</c>, <c>cap</c>, <c>then</c> when given), and the windows, <c>decay</c> and
    /// the lingering terms with no field. Saves are written by name. Fields the type does not use are left out, and a
    /// file that carries one, or lacks one the type needs, is refused.
    /// </summary>
    private sealed class TermDto
    {
        [JsonPropertyName("type"), JsonPropertyOrder(0), JsonRequired] public string? Type { get; set; }

        [JsonPropertyName("n"), JsonPropertyOrder(1), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? N { get; set; }

        [JsonPropertyName("save"), JsonPropertyOrder(2), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Save { get; set; }

        [JsonPropertyName("cap"), JsonPropertyOrder(3), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Cap { get; set; }

        [JsonPropertyName("graceTurns"), JsonPropertyOrder(4), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? GraceTurns { get; set; }

        [JsonPropertyName("on"), JsonPropertyOrder(5), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? On { get; set; }

        [JsonPropertyName("fallback"), JsonPropertyOrder(6), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public TermDto? Fallback { get; set; }

        [JsonPropertyName("event"), JsonPropertyOrder(7), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Event { get; set; }

        [JsonPropertyName("max"), JsonPropertyOrder(8), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Max { get; set; }

        [JsonPropertyName("stages"), JsonPropertyOrder(9), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Stages { get; set; }

        [JsonPropertyName("then"), JsonPropertyOrder(10), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Then { get; set; }

        public static TermDto Of(DurationTerm term)
        {
            var dto = new TermDto { Type = term?.Tag ?? throw new InvalidOperationException("Cannot save a null duration term.") };
            switch (term)
            {
                case DurationTerm.Turns t:
                    dto.N = t.N;
                    break;
                case DurationTerm.SaveEnds t:
                    (dto.Save, dto.Cap, dto.GraceTurns) = (t.Save.ToString(), t.Cap, t.GraceTurns);
                    break;
                case DurationTerm.Charges t:
                    (dto.N, dto.On, dto.Fallback) = (t.N, t.On, Of(t.Fallback));
                    break;
                case DurationTerm.TriggerEnd t:
                    (dto.Event, dto.Cap) = (t.Event, t.Cap);
                    break;
                case DurationTerm.Sustained t:
                    dto.Max = t.Max;
                    break;
                case DurationTerm.Staged t:
                    (dto.Stages, dto.Save, dto.Cap, dto.Then) = (t.Stages, t.Save.ToString(), t.Cap, t.Then);
                    break;
            }

            return dto;
        }

        public DurationTerm ToTerm()
        {
            string type = PersistenceJson.Need(Type, "condition term type");
            // The fields each type may carry, as a mask over n, save, cap, graceTurns, on, fallback, event, max, stages, then.
            int carried = (N is null ? 0 : 1) | (Save is null ? 0 : 2) | (Cap is null ? 0 : 4) | (GraceTurns is null ? 0 : 8)
                | (On is null ? 0 : 16) | (Fallback is null ? 0 : 32) | (Event is null ? 0 : 64) | (Max is null ? 0 : 128)
                | (Stages is null ? 0 : 256) | (Then is null ? 0 : 512);
            int allowed = type switch
            {
                "turns" => 1,
                "saveEnds" => 2 | 4 | 8,
                "charges" => 1 | 16 | 32,
                "trigger" => 64 | 4,
                "sustained" => 128,
                "staged" => 256 | 2 | 4 | 512,
                "untilSourceTurnStart" or "untilSourceTurnEnd" or "decay" or "untilRest" or "untilCamp" => 0,
                _ => throw new SnapshotFormatException($"Invalid save: unknown condition term type '{type}'."),
            };
            if ((carried & ~allowed) != 0)
            {
                throw new SnapshotFormatException($"Invalid save: a {type} term carries a field its type does not use.");
            }

            string name = $"condition {type} term";
            return type switch
            {
                "turns" => new DurationTerm.Turns(PersistenceJson.Need(N, $"{name} n")),
                "untilSourceTurnStart" => new DurationTerm.UntilSourceTurnStart(),
                "untilSourceTurnEnd" => new DurationTerm.UntilSourceTurnEnd(),
                "saveEnds" => new DurationTerm.SaveEnds(
                    PersistenceJson.ParseEnum<Save>(Save, $"{name} save"),
                    PersistenceJson.Need(Cap, $"{name} cap"),
                    PersistenceJson.Need(GraceTurns, $"{name} graceTurns")),
                "charges" => new DurationTerm.Charges(
                    PersistenceJson.Need(N, $"{name} n"),
                    PersistenceJson.Need(On, $"{name} on"),
                    PersistenceJson.Need(Fallback, $"{name} fallback").ToTerm()),
                "decay" => new DurationTerm.Decay(),
                "trigger" => new DurationTerm.TriggerEnd(PersistenceJson.Need(Event, $"{name} event"), Cap),
                "sustained" => new DurationTerm.Sustained(PersistenceJson.Need(Max, $"{name} max")),
                "staged" => new DurationTerm.Staged(
                    PersistenceJson.Need(Stages, $"{name} stages"),
                    PersistenceJson.ParseEnum<Save>(Save, $"{name} save"),
                    PersistenceJson.Need(Cap, $"{name} cap"),
                    Then),
                "untilRest" => new DurationTerm.UntilRest(),
                _ => new DurationTerm.UntilCamp(),
            };
        }
    }

    /// <summary>
    /// An ability use suspended on an "ask me" reaction (M1-11 plan call 12). The target writes exactly one of
    /// <c>targets</c>, <c>point</c>, <c>dir</c> and <c>self</c> (true; M1-14a plan call 2), as the command log does; enums
    /// are written by name.
    /// </summary>
    private sealed class FrameDto
    {
        [JsonPropertyName("user"), JsonPropertyOrder(0), JsonRequired] public int? User { get; set; }
        [JsonPropertyName("ability"), JsonPropertyOrder(1), JsonRequired] public string? Ability { get; set; }
        [JsonPropertyName("targets"), JsonPropertyOrder(2), JsonRequired] public int[]? Targets { get; set; }
        [JsonPropertyName("point"), JsonPropertyOrder(3), JsonRequired] public FramePointDto? Point { get; set; }
        [JsonPropertyName("dir"), JsonPropertyOrder(4), JsonRequired] public string? Dir { get; set; }
        [JsonPropertyName("locked"), JsonPropertyOrder(5), JsonRequired] public int[]? Locked { get; set; }
        [JsonPropertyName("index"), JsonPropertyOrder(6), JsonRequired] public int? Index { get; set; }
        [JsonPropertyName("window"), JsonPropertyOrder(7), JsonRequired] public string? Window { get; set; }
        [JsonPropertyName("setup"), JsonPropertyOrder(8), JsonRequired] public SetupDto? Setup { get; set; }
        [JsonPropertyName("roll"), JsonPropertyOrder(9), JsonRequired] public RollDto? Roll { get; set; }
        [JsonPropertyName("candidate"), JsonPropertyOrder(10), JsonRequired] public string? Candidate { get; set; }
        // Null for an attack: only a save carries a difficulty.
        [JsonPropertyName("saveDifficulty"), JsonPropertyOrder(11), JsonRequired] public long? SaveDifficulty { get; set; }
        // The held events (M1-12a plan call 12), in held order.
        [JsonPropertyName("held"), JsonPropertyOrder(12), JsonRequired] public HeldEventDto?[]? Held { get; set; }
        // Whether the use was harmful when it suspended (M1-13b plan call 10; version 11).
        [JsonPropertyName("harmful"), JsonPropertyOrder(13), JsonRequired] public bool? Harmful { get; set; }
        // A self use's target (M1-14a plan call 2; version 12): true, or null for the other forms.
        [JsonPropertyName("self"), JsonPropertyOrder(14), JsonRequired] public bool? Self { get; set; }
        // A weapon attack's mode by its log name, held weapon instance, roll ability by name and aim bit (M1-16b-2 Task 15;
        // version 16): null, null, null and false for any other ability.
        [JsonPropertyName("attackMode"), JsonPropertyOrder(15), JsonRequired] public string? AttackModeName { get; set; }
        [JsonPropertyName("weapon"), JsonPropertyOrder(16), JsonRequired] public int? Weapon { get; set; }
        [JsonPropertyName("attackAbility"), JsonPropertyOrder(17), JsonRequired] public string? AttackAbility { get; set; }
        [JsonPropertyName("aim"), JsonPropertyOrder(18), JsonRequired] public bool? Aim { get; set; }
        // A weapon attack's verb opt-out, Cleave's second target and the primary's Exploit dice (M1-16c-2 lead's calls 6
        // and 7; version 17): false, null and 0 for any frame that does not set them.
        [JsonPropertyName("declineVerb"), JsonPropertyOrder(19), JsonRequired] public bool? DeclineVerb { get; set; }
        [JsonPropertyName("secondary"), JsonPropertyOrder(20), JsonRequired] public int? Secondary { get; set; }
        [JsonPropertyName("primaryExploit"), JsonPropertyOrder(21), JsonRequired] public int? PrimaryExploit { get; set; }
        // The charge a hit has already taken and what paid for it, by name (M1-21c; version 31): null and null but for a
        // frame that asks about a talent.
        [JsonPropertyName("taken"), JsonPropertyOrder(22), JsonRequired] public string? Taken { get; set; }
        [JsonPropertyName("payer"), JsonPropertyOrder(23), JsonRequired] public string? Payer { get; set; }

        public static FrameDto From(AbilityFrame f)
        {
            if (f.Held.IsDefault)
            {
                throw new InvalidOperationException("Cannot save a suspended ability use whose held events are uninitialised.");
            }

            var dto = new FrameDto
            {
                User = f.User.Value,
                Ability = f.AbilityId,
                Locked = f.Locked.Select(id => id.Value).ToArray(),
                Index = f.Index,
                Window = f.Window?.ToString(),
                Setup = new SetupDto { Bonus = f.Setup.Bonus, Target = f.Setup.Target, Mode = f.Setup.Mode.ToString() },
                Roll = new RollDto { Mode = f.Roll.Mode.ToString(), First = f.Roll.First, Second = f.Roll.Second },
                Candidate = f.Candidate,
                SaveDifficulty = f.SaveDifficulty,
                Held = f.Held.Select(HeldEventDto.Of).ToArray(),
                Harmful = f.Harmful,
                AttackModeName = f.Mode is not { } mode ? null
                    : Enum.IsDefined(mode) ? AttackModes.Name(mode)
                    : throw new InvalidOperationException("Cannot save a suspended weapon attack whose attack mode is not defined."),
                Weapon = f.Weapon,
                AttackAbility = f.AttackAbility is not { } ability ? null
                    : Enum.IsDefined(ability) ? ability.ToString()
                    : throw new InvalidOperationException("Cannot save a suspended weapon attack whose roll ability is not defined."),
                Aim = f.Aim,
                DeclineVerb = f.DeclineVerb,
                Secondary = f.Secondary?.Value,
                PrimaryExploit = f.PrimaryExploit,
                Taken = f.Taken,
                Payer = f.Payer is not { } payer ? null
                    : Enum.IsDefined(payer) ? payer.ToString()
                    : throw new InvalidOperationException("Cannot save a suspended weapon attack whose payer is not defined."),
            };
            switch (f.Target)
            {
                case UnitsTarget { Units.IsDefault: false } units:
                    dto.Targets = units.Units.Select(id => id.Value).ToArray();
                    break;
                case PointTarget point:
                    dto.Point = new FramePointDto { X = point.Point.X, Y = point.Point.Y };
                    break;
                case AimTarget aim when Enum.IsDefined(aim.Aim):
                    dto.Dir = aim.Aim.ToString();
                    break;
                case SelfTarget:
                    dto.Self = true;
                    break;
                default:
                    throw new InvalidOperationException("Cannot save a suspended ability use whose target cannot be read back.");
            }

            return dto;
        }

        public AbilityFrame ToFrame()
        {
            int given = (Targets is null ? 0 : 1) + (Point is null ? 0 : 1) + (Dir is null ? 0 : 1) + (Self is null ? 0 : 1);
            if (given != 1)
            {
                throw new SnapshotFormatException("Invalid save: a suspended ability use needs exactly one of targets, point, dir and self.");
            }

            if (Self == false)
            {
                throw new SnapshotFormatException("Invalid save: a suspended ability use's self is written only as true.");
            }

            AbilityTarget target = Targets is { } targets
                ? new UnitsTarget([.. targets.Select(id => new UnitId(id))])
                : Point is { } point
                    ? new PointTarget(new GridPos(PersistenceJson.Need(point.X, "resolution point x"), PersistenceJson.Need(point.Y, "resolution point y")))
                    : Self is not null
                        ? new SelfTarget()
                        : new AimTarget(PersistenceJson.ParseEnum<Direction>(Dir, "resolution dir"));
            var setup = PersistenceJson.Need(Setup, "resolution setup");
            var roll = PersistenceJson.Need(Roll, "resolution roll");
            AttackMode? mode = null;
            if (AttackModeName is { } text)
            {
                mode = AttackModes.TryParse(text, out var parsed)
                    ? parsed
                    : throw new SnapshotFormatException($"Invalid save: \"{text}\" is not an attack mode.");
            }

            return new AbilityFrame(
                new UnitId(PersistenceJson.Need(User, "resolution user")),
                PersistenceJson.Need(Ability, "resolution ability"),
                target,
                [.. PersistenceJson.Need(Locked, "resolution locked").Select(id => new UnitId(id))],
                PersistenceJson.Need(Index, "resolution index"),
                Window is null ? null : PersistenceJson.ParseEnum<ReactionTrigger>(Window, "resolution window"),
                new ContestSetup(
                    PersistenceJson.Need(setup.Bonus, "resolution setup bonus"),
                    PersistenceJson.Need(setup.Target, "resolution setup target"),
                    PersistenceJson.ParseEnum<RollMode>(setup.Mode, "resolution setup mode")),
                new D20Roll(
                    PersistenceJson.ParseEnum<RollMode>(roll.Mode, "resolution roll mode"),
                    PersistenceJson.Need(roll.First, "resolution roll first"),
                    roll.Second),
                PersistenceJson.Need(Candidate, "resolution candidate"),
                SaveDifficulty,
                [.. PersistenceJson.Need(Held, "resolution held").Select(e => PersistenceJson.Need(e, "resolution held event").ToEvent())],
                PersistenceJson.Need(Harmful, "resolution harmful"),
                mode,
                Weapon,
                AttackAbility is null ? null : PersistenceJson.ParseEnum<Ability>(AttackAbility, "resolution attackAbility"),
                PersistenceJson.Need(Aim, "resolution aim"),
                PersistenceJson.Need(DeclineVerb, "resolution declineVerb"),
                Secondary is { } secondary ? new UnitId(secondary) : null,
                PersistenceJson.Need(PrimaryExploit, "resolution primaryExploit"),
                Taken,
                Payer is null ? null : PersistenceJson.ParseEnum<ChargePayer>(Payer, "resolution payer"));
        }
    }

    /// <summary>
    /// A combat step suspended on an "ask me" reaction (M1-14b plan call 7): the mover, the step's direction by
    /// name, the drag bit, the asked reactor and candidate, and the held events in held order, written as a suspended
    /// use's are, then the phase by name (M1-16d-2).
    /// </summary>
    private sealed class MoveFrameDto
    {
        [JsonPropertyName("mover"), JsonPropertyOrder(0), JsonRequired] public int? Mover { get; set; }
        [JsonPropertyName("dir"), JsonPropertyOrder(1), JsonRequired] public string? Dir { get; set; }
        [JsonPropertyName("drag"), JsonPropertyOrder(2), JsonRequired] public bool? Drag { get; set; }
        [JsonPropertyName("reactor"), JsonPropertyOrder(3), JsonRequired] public int? Reactor { get; set; }
        [JsonPropertyName("candidate"), JsonPropertyOrder(4), JsonRequired] public string? Candidate { get; set; }
        [JsonPropertyName("held"), JsonPropertyOrder(5), JsonRequired] public HeldEventDto?[]? Held { get; set; }

        // The frame's phase by name (M1-16d-2 lead's call 1), written after the held events.
        [JsonPropertyName("phase"), JsonPropertyOrder(6), JsonRequired] public string? Phase { get; set; }

        public static MoveFrameDto From(MoveFrame f)
        {
            if (f.Held.IsDefault)
            {
                throw new InvalidOperationException("Cannot save a suspended step whose held events are uninitialised.");
            }

            return new MoveFrameDto
            {
                Mover = f.Mover.Value,
                Dir = f.Dir.ToString(),
                Drag = f.Drag,
                Reactor = f.Reactor.Value,
                Candidate = f.Candidate,
                Held = f.Held.Select(HeldEventDto.Of).ToArray(),
                Phase = f.Phase.ToString(),
            };
        }

        public MoveFrame ToFrame() => new(
            new UnitId(PersistenceJson.Need(Mover, "moving mover")),
            PersistenceJson.ParseEnum<Direction>(Dir, "moving dir"),
            PersistenceJson.Need(Drag, "moving drag"),
            new UnitId(PersistenceJson.Need(Reactor, "moving reactor")),
            PersistenceJson.Need(Candidate, "moving candidate"),
            [.. PersistenceJson.Need(Held, "moving held").Select(e => PersistenceJson.Need(e, "moving held event").ToEvent())],
            PersistenceJson.ParseEnum<MovePhase>(Phase, "moving phase"));
    }

    /// <summary>
    /// A held event of a suspended use (M1-12a plan call 12) or step (M1-14b plan call 7), tagged by <see cref="Type"/>,
    /// its rule-event id (the event name in lower camel case for the condition events). The held types are a closed set: <c>unitDied</c>
    /// (<c>unit</c>, <c>at</c>), <c>unitMoved</c> (<c>unit</c>, <c>from</c>, <c>to</c>), <c>abilityResolved</c>
    /// (<c>unit</c> is the user, <c>ability</c>), and the condition events of Task 3: <c>conditionApplied</c> (<c>unit</c>
    /// is the holder, <c>seq</c>, <c>condition</c>, <c>source</c> as <c>{unit}</c> with null for the environment,
    /// <c>value</c>, <c>new</c>), <c>conditionEnded</c> (<c>unit</c> is the holder, <c>seq</c>, <c>condition</c>,
    /// <c>reason</c> by name) and <c>turnStartLost</c> (<c>unit</c>, <c>thisFight</c>). Fields the type does not use are
    /// left out, and a file that carries one is refused. Saving any other event type throws
    /// <see cref="InvalidOperationException"/>.
    /// </summary>
    private sealed class HeldEventDto
    {
        private const string UnitDiedType = "unitDied";
        private const string UnitMovedType = "unitMoved";
        private const string AbilityResolvedType = "abilityResolved";
        private const string ConditionAppliedType = "conditionApplied";
        private const string ConditionEndedType = "conditionEnded";
        private const string TurnStartLostType = "turnStartLost";

        [JsonPropertyName("type"), JsonPropertyOrder(0), JsonRequired] public string? Type { get; set; }
        [JsonPropertyName("unit"), JsonPropertyOrder(1), JsonRequired] public int? Unit { get; set; }

        [JsonPropertyName("ability"), JsonPropertyOrder(2)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Ability { get; set; }

        [JsonPropertyName("at"), JsonPropertyOrder(3)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public FramePointDto? At { get; set; }

        [JsonPropertyName("from"), JsonPropertyOrder(4)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public FramePointDto? From { get; set; }

        [JsonPropertyName("to"), JsonPropertyOrder(5)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public FramePointDto? To { get; set; }

        [JsonPropertyName("seq"), JsonPropertyOrder(6)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? Seq { get; set; }

        [JsonPropertyName("condition"), JsonPropertyOrder(7)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Condition { get; set; }

        [JsonPropertyName("source"), JsonPropertyOrder(8)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public HeldSourceDto? Source { get; set; }

        [JsonPropertyName("value"), JsonPropertyOrder(9)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Value { get; set; }

        [JsonPropertyName("new"), JsonPropertyOrder(10)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? New { get; set; }

        [JsonPropertyName("reason"), JsonPropertyOrder(11)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Reason { get; set; }

        [JsonPropertyName("thisFight"), JsonPropertyOrder(12)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? ThisFight { get; set; }

        public static HeldEventDto Of(GameEvent e) => e switch
        {
            UnitDied d => new HeldEventDto { Type = UnitDiedType, Unit = d.Unit.Value, At = Point(d.At) },
            UnitMoved m => new HeldEventDto { Type = UnitMovedType, Unit = m.Unit.Value, From = Point(m.From), To = Point(m.To) },
            AbilityResolved r => new HeldEventDto { Type = AbilityResolvedType, Unit = r.User.Value, Ability = r.AbilityId },
            ConditionApplied a => new HeldEventDto
            {
                Type = ConditionAppliedType,
                Unit = a.Holder.Value,
                Seq = a.Seq,
                Condition = a.ConditionId,
                Source = new HeldSourceDto { Unit = a.Source.Unit?.Value },
                Value = a.Value,
                New = a.New,
            },
            ConditionEnded c => new HeldEventDto
            {
                Type = ConditionEndedType, Unit = c.Holder.Value, Seq = c.Seq, Condition = c.ConditionId, Reason = c.Reason.ToString(),
            },
            TurnStartLost l => new HeldEventDto { Type = TurnStartLostType, Unit = l.Unit.Value, ThisFight = l.ThisFight },
            _ => throw new InvalidOperationException(
                $"Cannot save a suspended command holding a {e?.GetType().Name ?? "null"} event; a held event is one of unitDied, "
                + "unitMoved, abilityResolved, conditionApplied, conditionEnded and turnStartLost."),
        };

        public GameEvent ToEvent()
        {
            string type = PersistenceJson.Need(Type, "held event type");
            var unit = new UnitId(PersistenceJson.Need(Unit, "held event unit"));
            bool noMove = At is null && From is null && To is null;
            bool noCondition = Seq is null && Condition is null && Source is null && Value is null && New is null && Reason is null;
            bool fits = type switch
            {
                UnitDiedType => Ability is null && From is null && To is null && noCondition && ThisFight is null,
                UnitMovedType => Ability is null && At is null && noCondition && ThisFight is null,
                AbilityResolvedType => noMove && noCondition && ThisFight is null,
                ConditionAppliedType => Ability is null && noMove && Reason is null && ThisFight is null,
                ConditionEndedType => Ability is null && noMove && Source is null && Value is null && New is null && ThisFight is null,
                TurnStartLostType => Ability is null && noMove && noCondition,
                _ => throw new SnapshotFormatException($"Invalid save: unknown held event type '{type}'."),
            };
            if (!fits)
            {
                throw new SnapshotFormatException($"Invalid save: a held {type} event carries a field its type does not use.");
            }

            return type switch
            {
                UnitDiedType => new UnitDied(unit, Read(At, "held unitDied at")),
                UnitMovedType => new UnitMoved(unit, Read(From, "held unitMoved from"), Read(To, "held unitMoved to")),
                AbilityResolvedType => new AbilityResolved(unit, PersistenceJson.Need(Ability, "held abilityResolved ability")),
                ConditionAppliedType => new ConditionApplied(
                    PersistenceJson.Need(Seq, "held conditionApplied seq"),
                    PersistenceJson.Need(Condition, "held conditionApplied condition"),
                    unit,
                    new EffectSource(PersistenceJson.Need(Source, "held conditionApplied source").Unit is { } from ? new UnitId(from) : null),
                    PersistenceJson.Need(Value, "held conditionApplied value"),
                    PersistenceJson.Need(New, "held conditionApplied new")),
                ConditionEndedType => new ConditionEnded(
                    PersistenceJson.Need(Seq, "held conditionEnded seq"),
                    PersistenceJson.Need(Condition, "held conditionEnded condition"),
                    unit,
                    PersistenceJson.ParseEnum<ConditionEndReason>(Reason, "held conditionEnded reason")),
                _ => new TurnStartLost(unit, PersistenceJson.Need(ThisFight, "held turnStartLost thisFight")),
            };
        }

        private static FramePointDto Point(GridPos p) => new() { X = p.X, Y = p.Y };

        private static GridPos Read(FramePointDto? p, string name)
        {
            var point = PersistenceJson.Need(p, name);
            return new GridPos(PersistenceJson.Need(point.X, $"{name} x"), PersistenceJson.Need(point.Y, $"{name} y"));
        }
    }

    /// <summary>A held condition event's source: the source unit's id, or null for the environment.</summary>
    private sealed class HeldSourceDto
    {
        [JsonPropertyName("unit"), JsonPropertyOrder(0), JsonRequired] public int? Unit { get; set; }
    }

    /// <summary>A burst's point in a suspended use.</summary>
    private sealed class FramePointDto
    {
        [JsonPropertyName("x"), JsonPropertyOrder(0), JsonRequired] public int? X { get; set; }
        [JsonPropertyName("y"), JsonPropertyOrder(1), JsonRequired] public int? Y { get; set; }
    }

    /// <summary>A contest setup: the bonus, the target and the roll mode by name.</summary>
    private sealed class SetupDto
    {
        [JsonPropertyName("bonus"), JsonPropertyOrder(0), JsonRequired] public long? Bonus { get; set; }
        [JsonPropertyName("target"), JsonPropertyOrder(1), JsonRequired] public long? Target { get; set; }
        [JsonPropertyName("mode"), JsonPropertyOrder(2), JsonRequired] public string? Mode { get; set; }
    }

    /// <summary>A drawn d20: the mode by name, the first die and the second (null for a normal roll).</summary>
    private sealed class RollDto
    {
        [JsonPropertyName("mode"), JsonPropertyOrder(0), JsonRequired] public string? Mode { get; set; }
        [JsonPropertyName("first"), JsonPropertyOrder(1), JsonRequired] public int? First { get; set; }
        [JsonPropertyName("second"), JsonPropertyOrder(2), JsonRequired] public int? Second { get; set; }
    }

    private sealed class PendingDto
    {
        [JsonPropertyName("id"), JsonPropertyOrder(0)] public int? Id { get; set; }
        [JsonPropertyName("unit"), JsonPropertyOrder(1)] public int? Unit { get; set; }
        [JsonPropertyName("kind"), JsonPropertyOrder(2)] public string? Kind { get; set; }
        [JsonPropertyName("options"), JsonPropertyOrder(3)] public int[]? Options { get; set; }
        [JsonPropertyName("x"), JsonPropertyOrder(4)] public int? X { get; set; }
        [JsonPropertyName("y"), JsonPropertyOrder(5)] public int? Y { get; set; }
    }
}

/// <summary>
/// The key header of a save (the M1 subset of SV 9.2 <c>SaveHeader</c>; <c>runId</c>, <c>seq</c> and the
/// comparability fields arrive with M1-27 and M2).
/// </summary>
public sealed record SaveHeader(
    int SaveVersion, int RulesVersion, int GenVersion, Digest ManifestHash, Digest ConfigHash, Digest UnlockHash, ulong RunSeed)
{
    /// <summary>
    /// Reads the header of a <see cref="Snapshot.Save"/> output without loading the state. Throws as
    /// <see cref="Snapshot.Load"/> does for an unread version or a malformed document.
    /// </summary>
    public static SaveHeader Read(string json) => Snapshot.ReadHeader(json);
}

/// <summary>JSON plumbing shared by <see cref="Snapshot"/> and <see cref="CommandLog"/>.</summary>
internal static class PersistenceJson
{
    // System.Text.Json always reads and writes numbers in the invariant culture.
    // Unknown properties are refused so that a damaged file is not half understood.
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static string Write<TDto>(TDto dto) => JsonSerializer.Serialize(dto, Options);

    /// <summary>
    /// Checks the version, parses <paramref name="json"/> into a DTO and builds the result.
    /// Every failure other than an unread version surfaces as <see cref="SnapshotFormatException"/>.
    /// </summary>
    public static TResult Read<TDto, TResult>(string json, Func<TDto, TResult> build)
        where TDto : class
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            CheckVersion(json);
            var dto = JsonSerializer.Deserialize<TDto>(json, Options)
                ?? throw new SnapshotFormatException("Invalid save: the document is null.");
            return build(dto);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException
            or NotSupportedException or FormatException or OverflowException)
        {
            throw new SnapshotFormatException($"Invalid save: {ex.Message}", ex);
        }
    }

    public static T Need<T>(T? value, string name)
        where T : struct =>
        value ?? throw new SnapshotFormatException($"Invalid save: {name} is missing.");

    public static T Need<T>(T? value, string name)
        where T : class =>
        value ?? throw new SnapshotFormatException($"Invalid save: {name} is missing.");

    /// <summary>Reads an enum by its exact name. Numbers and unknown names are refused.</summary>
    public static T ParseEnum<T>(string? text, string name)
        where T : struct, Enum
    {
        string needed = Need(text, name);
        foreach (var value in Enum.GetValues<T>())
        {
            if (string.Equals(value.ToString(), needed, StringComparison.Ordinal))
            {
                return value;
            }
        }

        throw new SnapshotFormatException($"Invalid save: unknown {name} '{needed}'.");
    }

    // Runs before any content is looked at, so a save from another version is reported as
    // such even when its layout has changed beyond recognition.
    private static void CheckVersion(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new SnapshotFormatException("Invalid save: the document is not a JSON object.");
        }

        if (!doc.RootElement.TryGetProperty("version", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt64(out long wide))
        {
            throw new SnapshotFormatException("Invalid save: version is missing or not a whole number.");
        }

        // A version too large for an int is still a newer version, not a damaged file.
        int found = (int)Math.Clamp(wide, int.MinValue, int.MaxValue);

        if (found != Snapshot.CurrentVersion)
        {
            throw new SnapshotVersionException(found);
        }

        // A save never repeats a property, so a repeat means the file was altered (JsonStrict).
        if (JsonStrict.FirstDuplicate(doc.RootElement, out string? repeated) is not null)
        {
            throw new SnapshotFormatException($"Invalid save: property '{repeated}' appears twice.");
        }
    }
}
