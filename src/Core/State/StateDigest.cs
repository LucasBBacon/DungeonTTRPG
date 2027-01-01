using System;
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

/// <summary>
/// The replay core-state hash (SV 4.5): the <see cref="Digest"/> of a <see cref="GameState"/>'s
/// canonical bytes. Units are a set keyed by id, so their stored order does not matter; boons and
/// decision options are lists, because their order is data. Active effects are a set keyed by seq. The initiative order,
/// a unit's spent counts, its opener mark's turn-pool counts, its abilities and its reaction settings are lists in stored
/// order. The suspended use (M1-11 plan call 12) writes its locked units as a list in lock order, and its held events
/// (M1-12a plan call 12) as a list in held order. The phase clock, each unit's lost turn starts and each instance's
/// condition part (M1-12a plan calls 1 and 2, its terms a list in stored order) are written too, as are the floor, each
/// unit's rank and each condition part's marked-hard mark (M1-12b owner ruling 1). The suspended step (M1-14b plan
/// call 7) writes its held events as a list in held order, as the suspended use does. The run's items are a set keyed by
/// id, each with every instance field and its location (the kind tag, then the fields the kind uses, absent for the
/// others), followed by the next item id and the coin; each unit writes its active weapon set (M1-15a plan call 3). The
/// fight count follows the coin, and a location writes a ground square's x and y and a ground or claimed item's fight id
/// where its kind uses them (M1-15b plan call 3). The turn id follows the fight count (M1-16b-2). M1-16c-2 adds each
/// unit's round marks (a list of key and round, in stored order), the budget's movement fact and attack record, the
/// fight's two own-turn id lists (in stored order) and a weapon frame's opt-out, second target and primary Exploit.
/// M1-16d-2 adds each unit's off-turn onHit policy and the suspended step's phase, both by name. The supply follows the
/// turn id (M1-18b), and the rest mark, absent before the first completed rest, follows the supply (M1-18c). M1-21f adds
/// the experience, the banked shares (a list in stored order) and the Forecourt's flag after the rest mark, and each unit's
/// experience share, absent when it has none.
/// Stream keys are derived from the run seed and are not written; a state whose keys disagree with its seed is refused.
/// </summary>
public static class StateDigest
{
    /// <summary>The digest of <paramref name="s"/>.</summary>
    /// <exception cref="ArgumentException">
    /// The streams do not belong to <see cref="GameState.RunSeed"/>.
    /// </exception>
    public static Digest Of(GameState s) => Digest.Of(Bytes(s));

    /// <summary>The canonical bytes <see cref="Of"/> hashes.</summary>
    public static byte[] Bytes(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var expected = RunStreams.FromSeed(s.RunSeed);
        if (s.Rng.Combat.Key != expected.Combat.Key || s.Rng.Shrine.Key != expected.Shrine.Key)
        {
            throw new ArgumentException("The state's streams were not derived from its run seed.", nameof(s));
        }

        return CanonicalWriter.Serialize(new StateRecord(s));
    }

    // Maps every int id, negative ones included, to a ulong in the same order.
    private static ulong IdKey(UnitId id) => (ulong)((long)id.Value - int.MinValue);

    // Seqs are positive in every state the rules produce; any other is refused rather than wrapped.
    private static ulong EffectKey(EffectInstance e) =>
        e.Seq > 0 ? (ulong)e.Seq : throw new ArgumentException($"Effect seq {e.Seq} is not positive.", nameof(e));

    // Event sequence ids are positive in every state the rules produce; any other is refused rather than wrapped.
    private static ulong? EventKey(long? seq) => seq switch
    {
        null => null,
        > 0 => (ulong)seq.Value,
        _ => throw new ArgumentException($"Killing event id {seq} is not positive.", nameof(seq)),
    };

    // Item ids are positive in every state the rules produce; any other is refused rather than wrapped.
    private static ulong ItemKey(ItemInstance i) =>
        i.Id > 0 ? (ulong)i.Id : throw new ArgumentException($"Item id {i.Id} is not positive.", nameof(i));

    private sealed class StateRecord(GameState s) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(30);
            w.UInt64(0, s.RunSeed);
            w.List(1, s.Map.ToRows(), (e, row) => e.String(0, row));
            w.SetByKey(2, s.Units, u => IdKey(u.Id), (e, u) => e.Record(0, new UnitRecord(u)));
            w.Record(3, new StreamsRecord(s.Rng));
            w.OptionalRecord(4, s.Pending is null ? null : new PendingRecord(s.Pending));
            w.Int64(5, s.Tick);
            w.Int32(6, s.NextDecisionId);
            w.Record(7, s.Config);
            w.Record(8, s.Unlocks);
            w.SetByKey(9, s.Effects, EffectKey, (e, effect) => e.Record(0, effect));
            w.Int64(10, s.NextEffectSeq);
            w.OptionalInt32(11, s.Hero?.Value);
            w.OptionalRecord(12, s.Combat is null ? null : new CombatRecord(s.Combat));
            w.OptionalRecord(13, s.Ended is null ? null : new RunEndRecord(s.Ended));
            w.Int64(14, s.NextEventSeq);
            w.OptionalRecord(15, s.Resolution is null ? null : new FrameRecord(s.Resolution));
            w.Int64(16, s.Phase);
            w.Enum(17, s.Step);
            w.Int32(18, s.Floor);
            w.OptionalRecord(19, s.Moving is null ? null : new MoveFrameRecord(s.Moving));
            w.SetByKey(20, s.Items, ItemKey, (e, item) => e.Record(0, new ItemRecord(item)));
            w.Int32(21, s.NextItemId);
            w.Int32(22, s.Coin);
            w.Int32(23, s.FightCount);
            w.Int64(24, s.TurnId);
            w.Int32(25, s.Supply);
            w.OptionalRecord(26, s.Rested is { } rested ? new RestMarkRecord(rested) : null);
            w.Int32(27, s.Experience);
            w.List(28, s.Banked, (e, b) => e.Record(0, new BankedShareRecord(b)));
            w.Bool(29, s.AntechamberCatchUpApplied);
            w.EndRecord();
        }
    }

    private sealed class UnitRecord(Unit u) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(25);
            w.Int32(0, u.Id.Value);
            w.Int32(1, u.Pos.X);
            w.Int32(2, u.Pos.Y);
            w.Enum(3, u.Faction);
            w.List(4, u.Boons, (e, boon) => e.Int32(0, boon));
            w.Record(5, new StatsRecord(u.Stats));
            w.Int32(6, u.Hp);
            w.Record(7, new BudgetRecord(u.Budget));
            w.List(8, u.Spent, (e, spend) => e.Record(0, new SpendRecord(spend)));
            w.OptionalRecord(9, u.Opener is null ? null : new OpenerRecord(u.Opener));
            w.List(10, u.Abilities, (e, id) => e.String(0, id));
            w.List(11, u.Reactions, (e, r) => e.Record(0, new ReactionRecord(r)));
            w.Int32(12, u.HardTurnsLostThisFight);
            w.Enum(13, u.Rank);
            w.Enum(14, u.Size);
            w.List(15, u.FrightenedBy, (e, id) => e.Int32(0, id.Value));
            w.List(16, u.Rallied, (e, id) => e.Int32(0, id.Value));
            w.Enum(17, u.ActiveSet);
            w.List(18, u.LastUsed, (e, k) => e.Record(0, new TurnKeyRecord(k)));
            w.List(19, u.RoundMarks, (e, k) => e.Record(0, new RoundKeyRecord(k)));
            w.Enum(20, u.OffTurnOnHit);
            w.OptionalRecord(21, u.Class is null ? null : new UnitClassRecord(u.Class));
            w.List(22, u.EmpowerMarks, (e, m) => e.Record(0, new EmpowerMarkRecord(m)));
            w.OptionalRecord(23, u.Momentum is null ? null : new MomentumRecord(u.Momentum));
            w.OptionalRecord(24, u.Share is null ? null : new ShareRecord(u.Share));
            w.EndRecord();
        }
    }

    // A unit's class (M1-19b): its id, the learned stances in stored (ordinal) order, then its picks (M1-21b): the talents in
    // stored (ordinal) order and the subclass, absent when it has none.
    private sealed class UnitClassRecord(UnitClass c) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(4);
            w.String(0, c.Id);
            w.List(1, c.Stances, (e, id) => e.String(0, id));
            w.List(2, c.Talents, (e, id) => e.String(0, id));
            w.OptionalString(3, c.Subclass);
            w.EndRecord();
        }
    }

    // An item instance (M1-15a plan call 3): every field, the origin as its channel and floor, then the property pools'
    // spent counts (M1-16e-3).
    private sealed class ItemRecord(ItemInstance i) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(9);
            w.Int32(0, i.Id);
            w.String(1, i.Record);
            w.Record(2, new LocationRecord(i.Location));
            w.Int32(3, i.StackMax);
            w.Int32(4, i.Spent);
            w.Bool(5, i.EverHeld);
            w.Enum(6, i.Origin.Channel);
            w.Int32(7, i.Origin.Floor);
            w.List(8, i.Pools, (e, spend) => e.Record(0, new SpendRecord(spend)));
            w.EndRecord();
        }
    }

    // An item location, a tagged union over the closed set: the kind, then the unit, set, hand, index, x, y and fight id,
    // each absent where the kind does not use it.
    private sealed class LocationRecord(ItemLocation l) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            var (unit, set, hand, index, x, y, fightId) = l switch
            {
                WeaponSetSlot s => ((int?)s.Unit.Value, (string?)Name(s.Set), (string?)Name(s.Hand), (int?)null, (int?)null, (int?)null, (int?)null),
                ArmourSlot a => (a.Unit.Value, null, null, null, null, null, null),
                BeltSlot b => (b.Unit.Value, null, null, b.Index, null, null, null),
                PackSlot p => (p.Unit.Value, null, null, p.Index, null, null, null),
                PartyKeys => ((int?)null, (string?)null, (string?)null, (int?)null, (int?)null, (int?)null, (int?)null),
                GroundSpot g => (null, null, null, null, g.Square.X, g.Square.Y, g.FightId),
                ClaimedBy c => (c.Unit.Value, null, null, null, null, null, c.FightId),
                CarriedBy c => (c.Monster.Value, null, null, null, null, null, null),
                _ => throw new ArgumentException($"Unknown item location {l?.GetType().Name ?? "null"}.", nameof(l)),
            };
            w.BeginRecord(8);
            w.Enum(0, l.Kind);
            w.OptionalInt32(1, unit);
            w.OptionalString(2, set);
            w.OptionalString(3, hand);
            w.OptionalInt32(4, index);
            w.OptionalInt32(5, x);
            w.OptionalInt32(6, y);
            w.OptionalInt32(7, fightId);
            w.EndRecord();
        }

        private static string Name<TEnum>(TEnum value)
            where TEnum : struct, Enum =>
            Enum.GetName(value) ?? throw new ArgumentException($"{typeof(TEnum).Name} has no member with value {value}.", nameof(value));
    }

    private sealed class ReactionRecord(ReactionSetting r) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.String(0, r.AbilityId);
            w.Enum(1, r.Mode);
            w.EndRecord();
        }
    }

    private sealed class OpenerRecord(OpenerCharge o) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.Record(0, new BudgetRecord(o.Charged));
            w.List(1, o.TurnPools, (e, spend) => e.Record(0, new SpendRecord(spend)));
            w.EndRecord();
        }
    }

    private sealed class BudgetRecord(TurnBudget b) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(20);
            w.Int32(0, b.MovementUsed);
            w.Int32(1, b.ActionsUsed);
            w.Bool(2, b.BonusUsed);
            w.Bool(3, b.ReactionUsed);
            w.Bool(4, b.FreeUsed);
            w.Bool(5, b.CampSpent);
            w.Int32(6, b.MovementGranted);
            w.Bool(7, b.Disengaged);
            w.Int32(8, b.AttacksUsed);
            w.Int32(9, b.AttacksAllowed);
            w.OptionalInt32(10, b.ActionWeapon);
            w.OptionalInt32(11, b.BonusWeapon);
            w.Int32(12, b.SquaresMoved);
            w.Int32(13, b.AttacksDeclared);
            w.Int32(14, b.LightAttackAction);
            w.Bool(15, b.Raised);
            w.Int32(16, b.ExtraActions);
            w.Bool(17, b.Stopped);
            w.Int32(18, b.StopGranted);
            w.Int32(19, b.StopUsed);
            w.EndRecord();
        }
    }

    private sealed class TurnKeyRecord(TurnKeyUse k) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.String(0, k.Key);
            w.Int64(1, k.TurnId);
            w.EndRecord();
        }
    }

    // An Empower mark (M1-20e): the line's verb, the target and the turn id.
    private sealed class EmpowerMarkRecord(EmpowerMark m) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(3);
            w.String(0, m.Verb);
            w.Int32(1, m.Target.Value);
            w.Int64(2, m.TurnId);
            w.EndRecord();
        }
    }

    // A unit's Momentum (M1-20f): the target and the turn ends left.
    private sealed class MomentumRecord(Momentum m) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.Int32(0, m.Target.Value);
            w.Int32(1, m.TurnEndsLeft);
            w.EndRecord();
        }
    }

    // A foe's experience share (M1-21f): its nominal value and the expected level in tenths.
    private sealed class ShareRecord(ExperienceShare x) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.Int32(0, x.Nominal);
            w.Int32(1, x.ExpectedTenths);
            w.EndRecord();
        }
    }

    // A banked share (M1-21f): the foe that has left the state, then its share's fields.
    private sealed class BankedShareRecord(BankedShare b) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(3);
            w.Int32(0, b.Member.Value);
            w.Int32(1, b.Nominal);
            w.Int32(2, b.ExpectedTenths);
            w.EndRecord();
        }
    }

    // A round mark (M1-16c-2 lead's call 2): the key and the round.
    private sealed class RoundKeyRecord(RoundKeyUse k) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.String(0, k.Key);
            w.Int64(1, k.Round);
            w.EndRecord();
        }
    }

    private sealed class SpendRecord(PoolSpend p) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.String(0, p.PoolId);
            w.Int32(1, p.Spent);
            w.EndRecord();
        }
    }

    private sealed class CombatRecord(CombatState c) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(8);
            w.List(0, c.Order, (e, id) => e.Int32(0, id.Value));
            w.Int32(1, c.Current);
            w.Int64(2, c.Round);
            w.Bool(3, c.TurnVacated);
            w.Bool(4, c.BeforeRound1);
            w.List(5, c.TurnStartAdjacent, (e, id) => e.Int32(0, id.Value));
            w.List(6, c.LungeUsed, (e, id) => e.Int32(0, id.Value));
            w.OptionalRecord(7, c.Lunging is null ? null : new GrantRecord(c.Lunging));
            w.EndRecord();
        }
    }

    private sealed class RestMarkRecord(RestMark r) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.Int64(0, r.Tick);
            w.Int32(1, r.FightCount);
            w.EndRecord();
        }
    }

    private sealed class GrantRecord(LungingGrant g) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.Int32(0, g.Target.Value);
            w.Int32(1, g.Used);
            w.EndRecord();
        }
    }

    private sealed class RunEndRecord(RunEnd r) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.Enum(0, r.Cause);
            w.OptionalUInt64(1, EventKey(r.KillingEventId));
            w.EndRecord();
        }
    }

    private sealed class StatsRecord(UnitStats st) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(12);
            w.Int32(0, st.Level);
            w.Int32(1, st.Abilities.Strength);
            w.Int32(2, st.Abilities.Dexterity);
            w.Int32(3, st.Abilities.Constitution);
            w.Int32(4, st.Abilities.Intelligence);
            w.Int32(5, st.Abilities.Wisdom);
            w.Int32(6, st.Abilities.Presence);
            w.Enum(7, st.MainAbility);
            w.Enum(8, st.TrainedSave);
            w.List(9, st.TrainedSkills, (e, skill) => e.Enum(0, skill));
            w.Enum(10, st.HpTier);
            w.Int32(11, st.TableHp);
            w.EndRecord();
        }
    }

    private sealed class StreamsRecord(RunStreams rng) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.UInt64(0, rng.Combat.Counter);
            w.UInt64(1, rng.Shrine.Counter);
            w.EndRecord();
        }
    }

    private sealed class PendingRecord(PendingDecision p) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(6);
            w.Int32(0, p.Id.Value);
            w.Int32(1, p.Unit.Value);
            w.Enum(2, p.Kind);
            w.List(3, p.Options, (e, option) => e.Int32(0, option));
            w.Int32(4, p.Source.X);
            w.Int32(5, p.Source.Y);
            w.EndRecord();
        }
    }

    // The suspended use (M1-11 plan call 12). The target is a tagged union: the tag, then each shape's fields (absent or
    // empty for the other shapes; a self target has its tag alone). Field 9 is the window by name, absent for an OnHit
    // frame (M1-16b-2 Task 16). The setup and roll are written field by field; a save difficulty is present only for
    // a save. Field 19 is the Harmful bit (M1-13b plan call 10). Fields 20 to 23 are a weapon attack's (M1-16b-2 Task 15):
    // 20 the mode by its log name, 21 the weapon instance, 22 the roll ability by name (each absent for another ability
    // and the weapon absent unarmed), 23 the aim bit (false for another ability). Fields 24 to 26 are M1-16c-2's: 24 the
    // verb opt-out bit, 25 Cleave's second target (absent unless set), 26 the primary's Exploit dice (false, absent and 0
    // for a frame that does not set them). Fields 27 and 28 are M1-21c's: 27 the charge already taken, 28 what paid for it by
    // name (both absent but for an OnHitTalent frame).
    private sealed class FrameRecord(AbilityFrame f) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(29);
            w.Int32(0, f.User.Value);
            w.String(1, f.AbilityId);
            var (tag, units, point, aim) = f.Target switch
            {
                UnitsTarget t => ("units", t.Units, (GridPos?)null, (Direction?)null),
                PointTarget t => ("point", ImmutableArray<UnitId>.Empty, t.Point, null),
                AimTarget t => ("aim", ImmutableArray<UnitId>.Empty, null, t.Aim),
                SelfTarget => ("self", ImmutableArray<UnitId>.Empty, null, null), // M1-14a plan call 2
                _ => throw new ArgumentException("The suspended use has an unknown target.", nameof(f)),
            };
            w.String(2, tag);
            w.List(3, units, (e, id) => e.Int32(0, id.Value));
            w.OptionalInt32(4, point?.X);
            w.OptionalInt32(5, point?.Y);
            w.OptionalString(6, aim is { } d ? Enum.GetName(d) ?? throw new ArgumentException($"Unknown aim {d}.", nameof(f)) : null);
            w.List(7, f.Locked, (e, id) => e.Int32(0, id.Value));
            w.Int32(8, f.Index);
            w.OptionalString(9, f.Window is { } window
                ? Enum.GetName(window) ?? throw new ArgumentException($"Unknown window {window}.", nameof(f))
                : null);
            w.Int64(10, f.Setup.Bonus);
            w.Int64(11, f.Setup.Target);
            w.Enum(12, f.Setup.Mode);
            w.Enum(13, f.Roll.Mode);
            w.Int32(14, f.Roll.First);
            w.OptionalInt32(15, f.Roll.Second);
            w.String(16, f.Candidate);
            w.OptionalRecord(17, f.SaveDifficulty is { } dc ? new DifficultyRecord(dc) : null);
            w.List(18, f.Held.IsDefault ? throw new ArgumentException("The held events are uninitialised.", nameof(f)) : f.Held,
                (e, held) => e.Record(0, new HeldRecord(held)));
            w.Bool(19, f.Harmful);
            w.OptionalString(20, f.Mode is { } mode ? AttackModes.Name(mode) : null);
            w.OptionalInt32(21, f.Weapon);
            w.OptionalString(22, f.AttackAbility is { } ability
                ? Enum.GetName(ability) ?? throw new ArgumentException($"Unknown roll ability {ability}.", nameof(f))
                : null);
            w.Bool(23, f.Aim);
            w.Bool(24, f.DeclineVerb);
            w.OptionalInt32(25, f.Secondary?.Value);
            w.Int32(26, f.PrimaryExploit);
            w.OptionalString(27, f.Taken);
            w.OptionalString(28, f.Payer is { } payer
                ? Enum.GetName(payer) ?? throw new ArgumentException($"Unknown payer {payer}.", nameof(f))
                : null);

            w.EndRecord();
        }
    }

    // The suspended step (M1-14b plan call 7): the mover, the direction, the drag bit, the asked reactor and candidate, and
    // the held events, written as a suspended use's are, then the phase (M1-16d-2 lead's call 1).
    private sealed class MoveFrameRecord(MoveFrame f) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(7);
            w.Int32(0, f.Mover.Value);
            w.Enum(1, f.Dir);
            w.Bool(2, f.Drag);
            w.Int32(3, f.Reactor.Value);
            w.String(4, f.Candidate);
            w.List(5, f.Held.IsDefault ? throw new ArgumentException("The held events are uninitialised.", nameof(f)) : f.Held,
                (e, held) => e.Record(0, new HeldRecord(held)));
            w.Enum(6, f.Phase);
            w.EndRecord();
        }
    }

    // A held event of a suspended use (M1-12a plan call 12) or step (M1-14b plan call 7), a tagged union over the closed set: the tag (the rule-event
    // id, or the event name in lower camel case), the unit (a user for abilityResolved, a holder for the condition
    // events), then each type's fields, absent for the other types. Squares are written x then y: unitDied's at is the
    // first square, unitMoved's from and to the first and second. The condition events (Task 3) add the seq, the
    // condition id, the source (a record whose unit is absent for the environment), the value, the new flag, the reason
    // and the lost-turn count.
    private sealed class HeldRecord(GameEvent e) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            var (tag, unit, ability, first, second) = e switch
            {
                UnitDied d => ("unitDied", d.Unit, (string?)null, (GridPos?)d.At, (GridPos?)null),
                UnitMoved m => ("unitMoved", m.Unit, null, m.From, m.To),
                AbilityResolved r => ("abilityResolved", r.User, r.AbilityId, null, null),
                ConditionApplied a => ("conditionApplied", a.Holder, null, null, null),
                ConditionEnded c => ("conditionEnded", c.Holder, null, null, null),
                TurnStartLost l => ("turnStartLost", l.Unit, null, null, null),
                _ => throw new ArgumentException($"A suspended use does not hold a {e?.GetType().Name ?? "null"} event.", nameof(e)),
            };
            var (seq, condition, source, value, isNew, reason, thisFight) = e switch
            {
                ConditionApplied a => ((ulong?)Positive(a.Seq), a.ConditionId, new SourceRecord(a.Source), (int?)a.Value, (bool?)a.New, (string?)null, (int?)null),
                ConditionEnded c => (Positive(c.Seq), c.ConditionId, null, null, null, Enum.GetName(c.Reason) ?? throw new ArgumentException("Unknown end reason.", nameof(e)), null),
                TurnStartLost l => (null, null, null, null, null, null, l.ThisFight),
                _ => ((ulong?)null, (string?)null, (SourceRecord?)null, (int?)null, (bool?)null, (string?)null, (int?)null),
            };
            w.BeginRecord(14);
            w.String(0, tag);
            w.Int32(1, unit.Value);
            w.OptionalString(2, ability);
            w.OptionalInt32(3, first?.X);
            w.OptionalInt32(4, first?.Y);
            w.OptionalInt32(5, second?.X);
            w.OptionalInt32(6, second?.Y);
            w.OptionalUInt64(7, seq);
            w.OptionalString(8, condition);
            w.OptionalRecord(9, source);
            w.OptionalInt32(10, value);
            w.OptionalInt32(11, isNew is { } n ? (n ? 1 : 0) : null);
            w.OptionalString(12, reason);
            w.OptionalInt32(13, thisFight);
            w.EndRecord();
        }

        // Event seqs are positive in every state the rules produce; any other is refused rather than wrapped.
        private static ulong Positive(long seq) =>
            seq > 0 ? (ulong)seq : throw new ArgumentException($"Held event seq {seq} is not positive.", nameof(seq));
    }

    // A held condition event's source: the source unit, absent for the environment.
    private sealed class SourceRecord(EffectSource source) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(1);
            w.OptionalInt32(0, source.Unit?.Value);
            w.EndRecord();
        }
    }

    // A save difficulty (the writer has no optional Int64).
    private sealed class DifficultyRecord(long difficulty) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(1);
            w.Int64(0, difficulty);
            w.EndRecord();
        }
    }
}
