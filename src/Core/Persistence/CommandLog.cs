using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json.Serialization;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

/// <summary>
/// The run seed and every command applied so far. Together, under the rules the run was played with, they reproduce a
/// run exactly.
/// Saved as single-line JSON in the same versioned style as <see cref="Snapshot"/>;
/// <see cref="Load"/> reports problems with the same exceptions, and refuses a seed of 2^60
/// or more, which no run can have (and <see cref="Save"/> refuses to write one). Two logs with the same
/// contents are not equal with <c>==</c> (the array compares by reference); compare their
/// <see cref="Save"/> text instead.
/// </summary>
public sealed record CommandLog(ulong Seed, ImmutableArray<Command> Commands)
{
    private const string MoveType = "move";
    private const string AnswerType = "answer";
    private const string EndTurnType = "endTurn";
    private const string UseAbilityType = "useAbility";
    private const string SetReactionPolicyType = "setReactionPolicy";
    private const string SetOnHitPolicyType = "setOnHitPolicy";
    private const string StandType = "stand";
    private const string EscapeType = "escape";
    private const string ReleaseType = "release";
    private const string MoveItemType = "moveItem";
    private const string SwapWeaponSetsType = "swapWeaponSets";
    private const string SwapHandsType = "swapHands";
    private const string RetrieveType = "retrieve";
    private const string PickUpType = "pickUp";
    private const string DrinkType = "drink";
    private const string LungingType = "lunging";
    private const string ShortRestType = "shortRest";

    // A moveItem's or retrieve's place kinds, as the log writes them (M1-15a plan call 6, M1-15b plan call 5).
    private static readonly ImmutableArray<(PlaceKind Kind, string Name)> PlaceNames =
    [
        (PlaceKind.WeaponSet, "weaponSet"),
        (PlaceKind.Armour, "armour"),
        (PlaceKind.Belt, "belt"),
        (PlaceKind.Pack, "pack"),
    ];

    public string Save()
    {
        if (Commands.IsDefault)
        {
            throw new InvalidOperationException("Cannot save a log whose Commands array is uninitialised.");
        }

        // Load refuses such a seed, so writing it would give a log that cannot be read back.
        if (Seed >= RunSeed.Limit)
        {
            throw new InvalidOperationException($"Cannot save a log whose seed {Seed} is not below 2^60.");
        }

        return PersistenceJson.Write(new LogDto
        {
            Version = Snapshot.CurrentVersion,
            Seed = Seed,
            Commands = Commands.Select(ToDto).ToArray(),
        });
    }

    public static CommandLog Load(string json) => PersistenceJson.Read<LogDto, CommandLog>(json, FromDto);

    private static CommandLog FromDto(LogDto dto)
    {
        ulong seed = RunSeed.Validate(PersistenceJson.Need(dto.Seed, "seed"), "seed");
        var commands = ImmutableArray.CreateBuilder<Command>();
        foreach (var c in PersistenceJson.Need(dto.Commands, "commands"))
        {
            if (c is null)
            {
                throw new SnapshotFormatException("Invalid save: a command is null.");
            }

            commands.Add(FromDto(c));
        }

        return new CommandLog(seed, commands.ToImmutable());
    }

    private static CommandDto ToDto(Command command) => command switch
    {
        // Written as a number, an undefined direction would give a log that Load refuses.
        MoveCommand m when !Enum.IsDefined(m.Dir) =>
            throw new InvalidOperationException($"Cannot save a move with undefined direction {(int)m.Dir}."),
        // "drag" is written only when set (M1-13b plan call 5), so a plain move's line is unchanged.
        MoveCommand m => new CommandDto { Type = MoveType, Unit = m.Unit.Value, Dir = m.Dir.ToString(), Drag = m.Drag ? true : null },
        AnswerDecisionCommand a => new CommandDto
        {
            Type = AnswerType,
            Decision = a.Decision.Value,
            Option = a.OptionIndex,
        },
        EndTurnCommand e => new CommandDto { Type = EndTurnType, Unit = e.Unit.Value },
        StandCommand st => new CommandDto { Type = StandType, Unit = st.Unit.Value },
        // Written by name, an undefined skill would give a log that Load refuses.
        EscapeCommand x when !Enum.IsDefined(x.Skill) =>
            throw new InvalidOperationException($"Cannot save an escape with undefined skill {(int)x.Skill}."),
        EscapeCommand x => new CommandDto { Type = EscapeType, Unit = x.Unit.Value, Skill = x.Skill.ToString() },
        ReleaseCommand rl => new CommandDto { Type = ReleaseType, Unit = rl.Unit.Value },
        SwapWeaponSetsCommand sw => new CommandDto { Type = SwapWeaponSetsType, Unit = sw.Unit.Value },
        SwapHandsCommand sh => new CommandDto { Type = SwapHandsType, Unit = sh.Unit.Value },
        // The target is written in the use line's targets key (M1-16e-4 lead's call 15).
        LungingCommand lg => new CommandDto { Type = LungingType, Unit = lg.Unit.Value, Targets = [lg.Target.Value] },
        MoveItemCommand mi => PlaceDto(MoveItemType, mi.Item, mi.To),
        RetrieveCommand rt => PlaceDto(RetrieveType, rt.Item, rt.To),
        PickUpCommand pu => new CommandDto { Type = PickUpType, Unit = pu.Unit.Value, Item = pu.Item },
        DrinkCommand dr => new CommandDto { Type = DrinkType, Unit = dr.Unit.Value, Item = dr.Item },
        ShortRestCommand => new CommandDto { Type = ShortRestType },
        UseAbilityCommand u => UseDto(u),
        SetReactionPolicyCommand p when p.AbilityId is null =>
            throw new InvalidOperationException("Cannot save a reaction policy with no ability id."),
        SetReactionPolicyCommand p when !Enum.IsDefined(p.Mode) =>
            throw new InvalidOperationException($"Cannot save a reaction policy with undefined mode {(int)p.Mode}."),
        SetReactionPolicyCommand p => new CommandDto
        {
            Type = SetReactionPolicyType,
            Unit = p.Unit.Value,
            Ability = p.AbilityId,
            Mode = p.Mode.ToString(),
        },
        SetOnHitPolicyCommand p when !Enum.IsDefined(p.Policy) =>
            throw new InvalidOperationException($"Cannot save an onHit policy with undefined value {(int)p.Policy}."),
        // The log reuses its mode key (M1-16d-2 lead's call 18).
        SetOnHitPolicyCommand p => new CommandDto { Type = SetOnHitPolicyType, Unit = p.Unit.Value, Mode = p.Policy.ToString() },
        null => throw new InvalidOperationException("Cannot save a null command."),
        _ => throw new NotSupportedException($"Unsupported command type {command.GetType().Name}."),
    };

    // A moveItem or retrieve line (M1-15a plan call 6, M1-15b plan call 5): set, hand and index are written exactly when
    // they differ from A, Main and 0, whatever the place kind (as drag is), so a line names only what the command set; a
    // mismatch with the kind is the engine's InvalidTarget, not the log's.
    private static CommandDto PlaceDto(string type, int item, ItemPlace to)
    {
        if (!Enum.IsDefined(to.Kind) || !Enum.IsDefined(to.Set) || !Enum.IsDefined(to.Hand))
        {
            throw new InvalidOperationException(
                $"Cannot save a {type} with undefined place kind, set or hand ({(int)to.Kind}, {(int)to.Set}, {(int)to.Hand}).");
        }

        return new CommandDto
        {
            Type = type,
            Item = item,
            Place = PlaceNames.Single(p => p.Kind == to.Kind).Name,
            Owner = to.Owner.Value,
            Set = to.Set != WeaponSetId.A ? to.Set.ToString() : null,
            Hand = to.Hand != Hand.Main ? to.Hand.ToString() : null,
            Index = to.Index != 0 ? to.Index : null,
        };
    }

    // A use's target is written as exactly one of targets (units), point, dir (an aim) or "self": true (M1-14a plan call 2).
    private static CommandDto UseDto(UseAbilityCommand u)
    {
        if (u.AbilityId is null)
        {
            throw new InvalidOperationException("Cannot save an ability use with no ability id.");
        }

        // "declineVerb" (M1-16c-2 lead's call 6) and "cure" (M1-21b) are written only when set, so every older use line is
        // unchanged.
        var dto = new CommandDto
        {
            Type = UseAbilityType, Unit = u.User.Value, Ability = u.AbilityId, DeclineVerb = u.DeclineVerb ? true : null,
            Cure = u.Cure,
        };
        if (u.Mode is { } mode)
        {
            dto.AttackMode = Enum.IsDefined(mode)
                ? AttackModes.Name(mode)
                : throw new InvalidOperationException("Cannot save an ability use whose attack mode is not defined.");
        }

        switch (u.Target)
        {
            case UnitsTarget { Units.IsDefault: false } units:
                dto.Targets = units.Units.Select(id => id.Value).ToArray();
                break;
            case PointTarget point:
                dto.Point = new PointDto { X = point.Point.X, Y = point.Point.Y };
                break;
            case AimTarget aim when Enum.IsDefined(aim.Aim):
                dto.Dir = aim.Aim.ToString();
                break;
            case SelfTarget:
                dto.Self = true;
                break;
            default:
                throw new InvalidOperationException("Cannot save an ability use whose target cannot be read back.");
        }

        return dto;
    }

    private static Command FromDto(CommandDto c)
    {
        string type = PersistenceJson.Need(c.Type, "command type");
        // A lunging line reuses targets (M1-16e-4 lead's call 15); its own case refuses point and self.
        if (type != UseAbilityType && ((c.Targets is not null && type != LungingType) || c.Point is not null || c.Self is not null))
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries ability-use fields.");
        }

        if (type != UseAbilityType && type != SetReactionPolicyType && c.Ability is not null)
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries an ability.");
        }

        if (type != SetReactionPolicyType && type != SetOnHitPolicyType && c.Mode is not null)
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries a policy mode.");
        }

        if (type != UseAbilityType && c.AttackMode is not null)
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries an attack mode.");
        }

        if (type != UseAbilityType && c.DeclineVerb is not null)
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries a verb opt-out.");
        }

        if (type != UseAbilityType && c.Cure is not null)
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries a cure.");
        }

        if (type != MoveType && c.Drag is not null)
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries a drag flag.");
        }

        if (type != EscapeType && c.Skill is not null)
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries a skill.");
        }

        var stray = ItemFieldsOf(c) & ~ItemFieldsAllowed(type);
        if (stray != ItemFields.None)
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries item fields it does not read ({stray}).");
        }

        switch (type)
        {
            case MoveType:
                if (c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a move command carries answer fields.");
                }

                return new MoveCommand(
                    new UnitId(PersistenceJson.Need(c.Unit, "move unit")),
                    PersistenceJson.ParseEnum<Direction>(c.Dir, "move dir"),
                    c.Drag ?? false);

            case AnswerType:
                if (c.Unit is not null || c.Dir is not null)
                {
                    throw new SnapshotFormatException("Invalid save: an answer command carries move fields.");
                }

                return new AnswerDecisionCommand(
                    new DecisionId(PersistenceJson.Need(c.Decision, "answer decision")),
                    PersistenceJson.Need(c.Option, "answer option"));

            case EndTurnType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: an endTurn command carries move or answer fields.");
                }

                return new EndTurnCommand(new UnitId(PersistenceJson.Need(c.Unit, "endTurn unit")));

            case StandType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a stand command carries move or answer fields.");
                }

                return new StandCommand(new UnitId(PersistenceJson.Need(c.Unit, "stand unit")));

            case EscapeType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: an escape command carries move or answer fields.");
                }

                return new EscapeCommand(
                    new UnitId(PersistenceJson.Need(c.Unit, "escape unit")),
                    PersistenceJson.ParseEnum<Skill>(c.Skill, "escape skill"));

            case ReleaseType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a release command carries move or answer fields.");
                }

                return new ReleaseCommand(new UnitId(PersistenceJson.Need(c.Unit, "release unit")));

            case UseAbilityType:
                return UseFromDto(c);

            case MoveItemType:
                var move = PlaceFromDto(type, c);
                return new MoveItemCommand(move.Item, move.To);

            case RetrieveType:
                var retrieve = PlaceFromDto(type, c);
                return new RetrieveCommand(retrieve.Item, retrieve.To);

            case PickUpType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a pickUp command carries move or answer fields.");
                }

                return new PickUpCommand(
                    new UnitId(PersistenceJson.Need(c.Unit, "pickUp unit")),
                    PersistenceJson.Need(c.Item, "pickUp item"));

            case DrinkType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a drink command carries move or answer fields.");
                }

                return new DrinkCommand(
                    new UnitId(PersistenceJson.Need(c.Unit, "drink unit")),
                    PersistenceJson.Need(c.Item, "drink item"));

            case ShortRestType:
                if (c.Unit is not null || c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a shortRest command carries move, unit or answer fields.");
                }

                return new ShortRestCommand();

            case SwapWeaponSetsType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a swapWeaponSets command carries move or answer fields.");
                }

                return new SwapWeaponSetsCommand(new UnitId(PersistenceJson.Need(c.Unit, "swapWeaponSets unit")));

            case SwapHandsType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a swapHands command carries move or answer fields.");
                }

                return new SwapHandsCommand(new UnitId(PersistenceJson.Need(c.Unit, "swapHands unit")));

            case LungingType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a lunging command carries move or answer fields.");
                }

                if (c.Targets is not { Length: 1 } target)
                {
                    throw new SnapshotFormatException("Invalid save: a lunging command names exactly one target.");
                }

                return new LungingCommand(new UnitId(PersistenceJson.Need(c.Unit, "lunging unit")), new UnitId(target[0]));

            case SetReactionPolicyType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a setReactionPolicy command carries move or answer fields.");
                }

                return new SetReactionPolicyCommand(
                    new UnitId(PersistenceJson.Need(c.Unit, "setReactionPolicy unit")),
                    PersistenceJson.Need(c.Ability, "setReactionPolicy ability"),
                    PersistenceJson.ParseEnum<ReactionMode>(c.Mode, "setReactionPolicy mode"));

            case SetOnHitPolicyType:
                if (c.Dir is not null || c.Decision is not null || c.Option is not null)
                {
                    throw new SnapshotFormatException("Invalid save: a setOnHitPolicy command carries move or answer fields.");
                }

                return new SetOnHitPolicyCommand(
                    new UnitId(PersistenceJson.Need(c.Unit, "setOnHitPolicy unit")),
                    PersistenceJson.ParseEnum<OnHitPolicy>(c.Mode, "setOnHitPolicy mode"));

            default:
                throw new SnapshotFormatException($"Invalid save: unknown command type '{type}'.");
        }
    }

    // The item fields a line may carry (M1-15b plan call 4): each item command accepts exactly its own, and every other
    // type refuses all of them.
    private static ItemFields ItemFieldsAllowed(string type) => type switch
    {
        MoveItemType or RetrieveType =>
            ItemFields.Item | ItemFields.Place | ItemFields.Owner | ItemFields.Set | ItemFields.Hand | ItemFields.Index,
        PickUpType or DrinkType => ItemFields.Item,
        _ => ItemFields.None,
    };

    private static ItemFields ItemFieldsOf(CommandDto c) =>
        (c.Item is null ? ItemFields.None : ItemFields.Item)
        | (c.Place is null ? ItemFields.None : ItemFields.Place)
        | (c.Owner is null ? ItemFields.None : ItemFields.Owner)
        | (c.Set is null ? ItemFields.None : ItemFields.Set)
        | (c.Hand is null ? ItemFields.None : ItemFields.Hand)
        | (c.Index is null ? ItemFields.None : ItemFields.Index);

    // A moveItem or retrieve line's item and place (the same fields, M1-15b plan call 5).
    private static (int Item, ItemPlace To) PlaceFromDto(string type, CommandDto c)
    {
        if (c.Unit is not null || c.Dir is not null || c.Decision is not null || c.Option is not null)
        {
            throw new SnapshotFormatException($"Invalid save: a {type} command carries move, unit or answer fields.");
        }

        string place = PersistenceJson.Need(c.Place, $"{type} place");
        var kind = PlaceNames.FirstOrDefault(p => string.Equals(p.Name, place, StringComparison.Ordinal));
        if (kind.Name is null)
        {
            throw new SnapshotFormatException($"Invalid save: unknown {type} place '{place}'.");
        }

        return (
            PersistenceJson.Need(c.Item, $"{type} item"),
            new ItemPlace(
                kind.Kind,
                new UnitId(PersistenceJson.Need(c.Owner, $"{type} owner")),
                c.Set is null ? WeaponSetId.A : PersistenceJson.ParseEnum<WeaponSetId>(c.Set, $"{type} set"),
                c.Hand is null ? Hand.Main : PersistenceJson.ParseEnum<Hand>(c.Hand, $"{type} hand"),
                c.Index ?? 0));
    }

    private static UseAbilityCommand UseFromDto(CommandDto c)
    {
        if (c.Decision is not null || c.Option is not null)
        {
            throw new SnapshotFormatException("Invalid save: a useAbility command carries answer fields.");
        }

        int given = (c.Targets is null ? 0 : 1) + (c.Point is null ? 0 : 1) + (c.Dir is null ? 0 : 1) + (c.Self is null ? 0 : 1);
        if (given != 1)
        {
            throw new SnapshotFormatException("Invalid save: a useAbility command needs exactly one of targets, point, dir and self.");
        }

        if (c.Self == false)
        {
            throw new SnapshotFormatException("Invalid save: a useAbility command's self is written only as true.");
        }

        if (c.DeclineVerb == false)
        {
            throw new SnapshotFormatException("Invalid save: a useAbility command's declineVerb is written only as true.");
        }

        AbilityTarget target = c.Targets is { } targets
            ? new UnitsTarget([.. targets.Select(id => new UnitId(id))])
            : c.Point is { } point
                ? new PointTarget(new GridPos(PersistenceJson.Need(point.X, "useAbility point x"), PersistenceJson.Need(point.Y, "useAbility point y")))
                : c.Self is not null
                    ? new SelfTarget()
                    : new AimTarget(PersistenceJson.ParseEnum<Direction>(c.Dir, "useAbility dir"));
        AttackMode? mode = null;
        if (c.AttackMode is { } text)
        {
            mode = AttackModes.TryParse(text, out var parsed)
                ? parsed
                : throw new SnapshotFormatException($"Invalid save: \"{text}\" is not an attack mode.");
        }

        return new UseAbilityCommand(
            new UnitId(PersistenceJson.Need(c.Unit, "useAbility unit")),
            PersistenceJson.Need(c.Ability, "useAbility ability"),
            target,
            mode,
            c.DeclineVerb ?? false,
            c.Cure);
    }

    /// <summary>The item fields of a <see cref="CommandDto"/>, for the per-type allow-list.</summary>
    [Flags]
    private enum ItemFields
    {
        None = 0,
        Item = 1,
        Place = 2,
        Owner = 4,
        Set = 8,
        Hand = 16,
        Index = 32,
    }

    private sealed class LogDto
    {
        [JsonPropertyName("version"), JsonPropertyOrder(0)] public int? Version { get; set; }
        [JsonPropertyName("seed"), JsonPropertyOrder(1)] public ulong? Seed { get; set; }
        [JsonPropertyName("commands"), JsonPropertyOrder(2)] public CommandDto?[]? Commands { get; set; }
    }

    /// <summary>One command, tagged by <see cref="Type"/>. Fields the type does not use are left out.</summary>
    private sealed class CommandDto
    {
        [JsonPropertyName("type"), JsonPropertyOrder(0)] public string? Type { get; set; }

        [JsonPropertyName("unit"), JsonPropertyOrder(1)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Unit { get; set; }

        [JsonPropertyName("dir"), JsonPropertyOrder(2)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Dir { get; set; }

        [JsonPropertyName("decision"), JsonPropertyOrder(3)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Decision { get; set; }

        [JsonPropertyName("option"), JsonPropertyOrder(4)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Option { get; set; }

        [JsonPropertyName("ability"), JsonPropertyOrder(5)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Ability { get; set; }

        [JsonPropertyName("targets"), JsonPropertyOrder(6)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int[]? Targets { get; set; }

        [JsonPropertyName("point"), JsonPropertyOrder(7)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PointDto? Point { get; set; }

        [JsonPropertyName("mode"), JsonPropertyOrder(8)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Mode { get; set; }

        [JsonPropertyName("drag"), JsonPropertyOrder(9)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Drag { get; set; }

        // A self use's target (M1-14a plan call 2): written only as true, so other lines are unchanged.
        [JsonPropertyName("self"), JsonPropertyOrder(10)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Self { get; set; }

        // An escape's skill (M1-14a plan call 7): written only for an escape, so other lines are unchanged.
        [JsonPropertyName("skill"), JsonPropertyOrder(11)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Skill { get; set; }

        // The item fields (M1-15a plan call 6, M1-15b plan calls 5 and 6): written only for the item commands that read
        // them (ItemFieldsAllowed), so other lines are unchanged.
        [JsonPropertyName("item"), JsonPropertyOrder(12)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Item { get; set; }

        [JsonPropertyName("place"), JsonPropertyOrder(13)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Place { get; set; }

        [JsonPropertyName("owner"), JsonPropertyOrder(14)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Owner { get; set; }

        [JsonPropertyName("set"), JsonPropertyOrder(15)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Set { get; set; }

        [JsonPropertyName("hand"), JsonPropertyOrder(16)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Hand { get; set; }

        [JsonPropertyName("index"), JsonPropertyOrder(17)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Index { get; set; }

        [JsonPropertyName("attackMode"), JsonPropertyOrder(18)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AttackMode { get; set; }

        // A use's verb opt-out (M1-16c-2 lead's call 6): written only as true, so other lines are unchanged.
        [JsonPropertyName("declineVerb"), JsonPropertyOrder(19)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? DeclineVerb { get; set; }

        // The condition a use's talent is to end (M1-21b): written only when named, so other lines are unchanged.
        [JsonPropertyName("cure"), JsonPropertyOrder(20)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Cure { get; set; }
    }

    /// <summary>A burst's point.</summary>
    private sealed class PointDto
    {
        [JsonPropertyName("x"), JsonPropertyOrder(0), JsonRequired] public int? X { get; set; }
        [JsonPropertyName("y"), JsonPropertyOrder(1), JsonRequired] public int? Y { get; set; }
    }
}

/// <summary>A command in a replay was rejected by the rules.</summary>
public sealed class ReplayException : Exception
{
    public ReplayException(int commandIndex, CommandError error)
        : base($"Replay stopped: command {commandIndex} was rejected with {error}.")
    {
        CommandIndex = commandIndex;
        Error = error;
    }

    /// <summary>Zero-based position of the rejected command.</summary>
    public int CommandIndex { get; }

    public CommandError Error { get; }
}

/// <summary>Re-applies a sequence of commands to a state.</summary>
public static class Replay
{
    /// <summary>
    /// <see cref="Run(GameState, IEnumerable{Command}, RulesContext)"/> with <see cref="RulesContext.Empty"/>, which
    /// holds no effect definitions and no pools. It reproduces a run only when the run was played with no rules: a
    /// command that raises a rule event while the state holds effect instances throws <see cref="ArgumentException"/>,
    /// and a state with pool spent counts never refills them, so the replay diverges from the live run with no error.
    /// It holds no class record, ability or class pool either (M1-19b): for a unit with a class, reading its weapon, armour
    /// or shield training throws <see cref="InvalidOperationException"/>, reading a pool of its class throws
    /// <see cref="ArgumentException"/>, and its granted abilities are refused <see cref="CommandError.UnknownAbility"/>.
    /// Such a state needs the overload that takes the rules.
    /// </summary>
    public static GameState Run(GameState initial, IEnumerable<Command> commands) =>
        Run(initial, commands, RulesContext.Empty);

    /// <summary>
    /// Applies <paramref name="commands"/> in order with <see cref="Engine.Apply(GameState, Command, RulesContext)"/>
    /// and returns the final state. Throws <see cref="ReplayException"/> at the first command the rules reject. A
    /// command log reproduces a run only under the rules it was played with.
    /// </summary>
    public static GameState Run(GameState initial, IEnumerable<Command> commands, RulesContext rules)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(rules);

        var state = initial;
        int index = 0;
        foreach (var command in commands)
        {
            var result = Engine.Apply(state, command, rules);
            if (!result.Ok)
            {
                throw new ReplayException(index, result.Error);
            }

            state = result.State;
            index++;
        }

        return state;
    }
}
