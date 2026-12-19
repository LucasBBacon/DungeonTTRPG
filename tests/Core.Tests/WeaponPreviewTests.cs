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
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;
using Conditions = Dungeon.Core.Conditions.Conditions;
using Damage = Dungeon.Core.Damage.Damage;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-16b-2 Task 19, box 3 for the attack (AB 16; plan Review Focus 1): for every shipped weapon, unarmed, a monster
/// profile's crossbow shot and a natural bite, under every mode input, the weapon preview equals the resolution, and its
/// chance and expected damage equal brute force. Each case is generated from a fixed seed: the hero (1) at (0,1) attacks
/// the foe (2) at (distance, 1); a second foe (3) at (0,0) is the adjacent hostile when present; a third foe (4) stands
/// behind the target on Skewer's line when drawn (M1-16c-1), in the fight's order. A Wide Cleave weapon that draws
/// `wide` moves the hero to (1,1) and the foe to (1 + distance, 1), so the second foe is beside the hero only (M1-16e-2).
/// A Long Skewer weapon that draws `allyBehind` puts a party ally (5) on the square behind the target and the third foe
/// on the next square of Skewer's line (M1-16e-2).
/// </summary>
public class WeaponPreviewTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);

    /// <summary>The foe behind the target on Skewer's line, when a case places one (M1-16c-1).</summary>
    private static readonly UnitId U = new(4);

    /// <summary>The Interposer a box-3 Interposer row places (M1-17e Task 6): unit ids 1 to 5 are taken.</summary>
    private static readonly UnitId I6 = new(6);

    private const int Seeds = 8;

    /// <summary>
    /// Extra rows past <see cref="Seeds"/> (M1-16c-1). A greatsword Graze is rare among the first seeds (a trained
    /// Strength wielder at positive Strength that misses), so the greatsword seeds, each a generated case on which the
    /// attack misses and Grazes, keep a resolved Graze among the cases. A Skewer that reaches the unit behind and misses
    /// it is rare too (a hit on the primary whose total falls short of the second's AC), so the spear and crossbow seeds,
    /// each an in-fight case on which Skewer fires and misses, keep a Missed Skewer among the cases. A seed stays under
    /// 100, so fixed seeds stay distinct. The Skewer seeds are in-fight cases, so an added unit's initiative d20 (an
    /// opener's) cannot move their attack roll. An Aim (longbow) and a Lunge (rapier, moved 2) need a trained, unstrained
    /// wielder that has not moved or has moved 2 (M1-16c-2 Task 9), rare among the first seeds too, so the longbow and
    /// rapier seeds, each an in-fight case that aims or lunges, one hitting and one missing, keep both lines and both of
    /// their VerbFired tails among the cases. A Topple that fires needs a trained, unstrained mace or greatclub hit on a
    /// standing, unmarked, not Prone F, and a Cleave that fires a trained handaxe or greataxe hit with the adjacent hostile
    /// present (M1-16c-2 Task 15), rare too, so the mace seeds (one Resisted, one Applied) and the handaxe seeds (one
    /// Applied, one Missed) keep each outcome among the cases. No melee handaxe seed under 100 fires a Missed Cleave, so
    /// that row's seed is 299: its fixed seed equals the handaxe's Improvised seed 99, which is no row, so it stays distinct.
    /// Settled Aim (Fowler's Longbow) and Quick Lunge (Courtier's Rapier) after 1 square moved are not among the notables'
    /// first seeds either (M1-16e-1 Task 10), so one seed each, an in-fight case, trained and unstrained, moved 1, that
    /// aims or lunges, keeps both signatures among the cases. They come after every existing row.
    /// Heavy Push (Gatebreaker) reaches no base seed (M1-16e-2 Task 3), so one seed, trained, at distance 1, not declined,
    /// F not Huge or verb-moved, keeps a 2-square Push line among the cases; it comes after every existing row.
    /// Wide Cleave (Wolfcleaver) reaches no seed under 100 (M1-16e-2 Task 4), so one seed, hostile, wide, at distance 1,
    /// trained, unstrained, not declined, keeps a Cleave line into the wielder's ring among the cases; it comes after every
    /// existing row. Its seed is 170, as the handaxe's 299 is: seed 107 would share fixed seed 29107 with Wolfcleaver's
    /// Throw seed 7, while 170's fixed seed 29170 is no other row's.
    /// Floorer (Bonebreaker Mace) floors on no seed under 100 (M1-16e-2 Task 6b): it needs a trained, in-fight Topple
    /// line on a standing, unmarked, not Prone F and a miss by 1 or 2 that is no natural 1 and that no Parry caused. So
    /// one seed, an in-fight case whose miss floors (the save fails: Applied), keeps a resolved Floorer among the cases;
    /// it comes after every existing row. Its seed is 622 (fixed seed 18622), outside 100-107, 200-207 and 300-307.
    /// Thunderous's step-7 ask (M1-16e-3 Task 6b; Critic S2) needs an in-fight, own-turn Thudding Greatclub melee hit, and
    /// none of its melee seeds 0-7 hits in a fight, so one seed, an in-fight melee hit that asks (the harness declines it),
    /// keeps the decline path among the cases; it comes after every existing row. Its seed is 108, the first such seed
    /// from 108, outside 100-107, 200-207 and 300-307; its fixed seed is the greatclub's Throw seed 8, which is no row.
    /// Pry (the flail) reaches one in-fight, in-reach, trained case with a shielded F under seeds 0-7 (seed 1, no Parry).
    /// So three seeds keep Pry among the cases, after every existing row: 9 (F's Parry always), 40 (ifItChangesOutcome)
    /// and 72 (F holds no Parry weapon: parry draw 0), verified by replaying the draws. Their fixed seeds 1009, 1040 and
    /// 1072 are no other row's.
    /// M1-17d-2 Task 2: AttackMode.Bash is appended, so each item's Bash cases take fixed seeds X400-X407 (mode 4); every
    /// earlier case keeps its seed. No row here collides with them: every row is a melee or throw row whose seed offset
    /// (mode * 100 + seed) is under 1000 and outside 400-407.
    /// M1-17e Task 6 (lead's call 13; critic S1; M1-16 box 3): the Interposer rows, after every existing row. Fixed seeds
    /// collide only within one item, since each item owns idx*1000 to idx*1000+999. The Melee band 500-599 holds no
    /// existing row's seed, and its upper bound keeps the Bonebreaker row 622 out. In the band the case is forced in fight,
    /// trained, not declined, F standing and unmarked, distance 1, with X present, and the trailing draws interposeRoll and
    /// interposeAt place the Interposer (see Generate). Each seed is the first in the band whose case meets its row's
    /// predicate, found by replaying the draws: a flail, the Interposer a foe beside F, F shielded and the Interposer not
    /// never, with a Pry line, no Interpose line and the Interposer unspent (500); a flail, the Interposer a foe beside F
    /// and F shieldless, with Pried 0, PriedInterpose, the Pry line and Pry's VerbFired (502); a mace, the Interposer a foe
    /// beside F, not never, F with no Parry or a never Parry, and the Interposer's ReactionTaken (509); a mace, the
    /// Interposer a foe beside F, not never, F's Parry always and taken, the Interpose line at chance 0 and the Interposer
    /// unspent (501); a Bonebreaker, the Interposer a foe beside F, not never, a Topple line, the Interposer's
    /// ReactionTaken, the rolled result a plain Floorer near miss and no Topple VerbFired (511); a handaxe, the Interposer a
    /// foe at (foeX, 0) on the record default, F's Parry not always, the primary hitting, F surviving and the Cleave line's
    /// second X at its AC plus 2 (511); and a handaxe, F itself holding Interpose, not never, F's Parry not always, the
    /// primary hitting, F surviving and the Cleave line's second X at its AC plus 2 (502): F's own window never spends F's
    /// Interpose, so an always F still folds for X.
    /// M1-17f-2 Task 6 (lead's call 25; critique window-preview/F1, F2): the gear rows, after every existing row. The
    /// Melee band 700-707 holds no existing row's seed (the used Melee offsets top out at 622). The trailing draws gearRoll
    /// and gearClock happen on every case, so no seed moves; in the band the incidental draws are forced off (untrained,
    /// declined, hostile, prone, toppleMarked, verbMoved, belowThreshold) and (gearRoll, gearClock, rollMode, parry,
    /// distance) is read from <see cref="GearBand"/>, no seed search. F's armour is seeded before the AC delta, so the drawn
    /// AC holds; gearRoll 3 and 4 arm F's off hand with the Hailstruck Shield. The rows: a longbow shot at 2 at a Hailstruck
    /// F (Hailguard, spent; 700); the same at 1 (ranged in melee: no gear, the pool unchanged; 701); an Ironwood and
    /// Hailstruck F at 2 (Forewarned outranks Hailguard, unspent; 702); a mace on a pending Ironwood F whose Parry is always
    /// (the window shut; 703); the same at Keen's advantage (Advantage to Normal, the window open; 704); the same in round 2
    /// (no gear; 705); a longbow at Keen and Shaky on a Hailstruck F (a cancelling Normal: no gear, unspent; lead's call 3;
    /// 706); a mace opener on a Tumbler's F (Forewarned in preview and resolution; Review Focus 1; 707).
    /// M1-17g-1 Task 5 (lead's call 12): the band widened to 700-710 for Unbowed, F's AC pinned at 6 and its Fortitude so
    /// P(save fails) is one half. The rows: a mace in round 2 on a Kneeguard Mail F with its charge (the Topple line at 0 and
    /// an Unbowed line after it; a hit and a failed save spend; 708); the same with F's charge spent and F Frail (no Unbowed
    /// line, F floored by its failed save; 709); and a Bonebreaker in round 2 on a Linkmender's Shirt F under Fumbling (a
    /// Floorer near miss and an auto-failed save spend; 710).
    /// M1-17g-2 Task 3 (lead's call 12; critic SF1): the band widened to 700-716 for Adamant, rows 711-713 and 715-716 have their
    /// first combat d20 fixed at 20 by the recorded <see cref="GearBand"/> state seed 6 (a gate, not a draw, so no seed
    /// moves); row 714 shares that seed but is never resolved, only checked for having no guard. The rows, all
    /// in round 2 at distance 1: a mace on an Ironwood F (the Adamant line; the natural 20 downgraded and one charge spent;
    /// 711); the same with F's Adamant charge spent (no line, doubled; 712); the same with F's Adamant set to never (no
    /// line, doubled; 713); the same with H a minion (OQ3 (b): no guard; 714); a Thudding Greatclub on an Ironwood F (the
    /// downgrade survives the step-7 ask the harness declines, through ContinueOnHit's Replan; 715); and a mace on a
    /// Hound-Collar Mail F (the Adamant, Topple and Unbowed lines; 716).
    /// </summary>
    private static readonly (string Item, AttackMode Mode, int Seed)[] VerbRows =
    [
        ("item.weapon.greatsword", AttackMode.Melee, 39),
        ("item.weapon.greatsword", AttackMode.Melee, 64),
        ("item.weapon.spear", AttackMode.Throw, 9),
        ("item.weapon.light_crossbow", AttackMode.Melee, 54),
        ("item.weapon.longbow", AttackMode.Melee, 71),
        ("item.weapon.longbow", AttackMode.Melee, 55),
        ("item.weapon.rapier", AttackMode.Melee, 16),
        ("item.weapon.rapier", AttackMode.Melee, 90),
        ("item.weapon.mace", AttackMode.Melee, 9),
        ("item.weapon.mace", AttackMode.Melee, 83),
        ("item.weapon.handaxe", AttackMode.Melee, 40),
        ("item.weapon.handaxe", AttackMode.Melee, 299),
        ("item.weapon.courtiers_rapier", AttackMode.Melee, 13),
        ("item.weapon.fowlers_longbow", AttackMode.Melee, 20),
        ("item.weapon.gatebreaker", AttackMode.Melee, 14),
        ("item.weapon.wolfcleaver", AttackMode.Melee, 170),
        ("item.weapon.bonebreaker_mace", AttackMode.Melee, 622),
        ("item.weapon.thudding_greatclub", AttackMode.Melee, 108),
        ("item.weapon.flail", AttackMode.Melee, 9),
        ("item.weapon.flail", AttackMode.Melee, 40),
        ("item.weapon.flail", AttackMode.Melee, 72),
        ("item.weapon.flail", AttackMode.Melee, 500),
        ("item.weapon.flail", AttackMode.Melee, 502),
        ("item.weapon.mace", AttackMode.Melee, 509),
        ("item.weapon.mace", AttackMode.Melee, 501),
        ("item.weapon.bonebreaker_mace", AttackMode.Melee, 511),
        ("item.weapon.handaxe", AttackMode.Melee, 511),
        ("item.weapon.handaxe", AttackMode.Melee, 502),
        ("item.weapon.longbow", AttackMode.Melee, 700),
        ("item.weapon.longbow", AttackMode.Melee, 701),
        ("item.weapon.longbow", AttackMode.Melee, 702),
        ("item.weapon.mace", AttackMode.Melee, 703),
        ("item.weapon.mace", AttackMode.Melee, 704),
        ("item.weapon.mace", AttackMode.Melee, 705),
        ("item.weapon.longbow", AttackMode.Melee, 706),
        ("item.weapon.mace", AttackMode.Melee, 707),
        ("item.weapon.mace", AttackMode.Melee, 708),
        ("item.weapon.mace", AttackMode.Melee, 709),
        ("item.weapon.bonebreaker_mace", AttackMode.Melee, 710),
        ("item.weapon.mace", AttackMode.Melee, 711),
        ("item.weapon.mace", AttackMode.Melee, 712),
        ("item.weapon.mace", AttackMode.Melee, 713),
        ("item.weapon.mace", AttackMode.Melee, 714),
        ("item.weapon.thudding_greatclub", AttackMode.Melee, 715),
        ("item.weapon.mace", AttackMode.Melee, 716),
    ];

    /// <summary>
    /// The gear band (M1-17f-2 Task 6; lead's call 25): one row per Melee seed 700-710 (708-710 since M1-17g-1 Task 5), read
    /// by <see cref="Generate"/> in place of the drawn values. GearRoll: 0 F wears the Ironwood Vest; 1 Tumbler's Leathers;
    /// 2 plain leather; 3 F holds only the Hailstruck Shield; 4 the Ironwood Vest and the Hailstruck Shield; and the
    /// band-only values (never drawn) 5 Kneeguard Mail (Unbowed charged); 6 Kneeguard Mail, its Unbowed charge spent; 7
    /// Linkmender's Shirt (Unbowed charged) with F under Fumbling. On 5-7 F's AC is 6 and its Fortitude is pinned so P(save
    /// fails) is one half, then 6 makes F Frail (every rolled save fails). GearClock: 0 in a fight, round 1, F's
    /// first turn pending (F is in slot 1); 1 round 2 (F's Forewarned closed); 2 out of combat (an opener). RollMode and
    /// Parry are the drawn inputs' codes; Distance is the distance itself.
    /// M1-17g-2 Task 3 (lead's call 12; critic SF1): rows 711-716, and three more columns. The band-only gearRoll values 8
    /// the Ironwood Vest with its Adamant charge spent, and 9 the Hound-Collar Mail (Adamant and Unbowed). StateSeed, when
    /// set, is the state's seed in place of the case's (a gate found once by search, so rows 711-713, 715 and 716 have a first combat d20 of 20; no
    /// draw moves); MinionH makes H a minion (OQ3 (b)); Adamant, when set, is F's prop.adamant setting.
    /// </summary>
    private static readonly (int GearRoll, int GearClock, int RollMode, int Parry, int Distance, ulong? StateSeed, bool MinionH, ReactionMode? Adamant)[] GearBand =
    [
        (3, 0, 0, 0, 2, null, false, null),
        (3, 0, 0, 0, 1, null, false, null),
        (4, 0, 0, 0, 2, null, false, null),
        (0, 0, 0, 2, 1, null, false, null),
        (0, 0, 1, 2, 1, null, false, null),
        (0, 1, 0, 0, 1, null, false, null),
        (3, 0, 3, 0, 2, null, false, null),
        (1, 2, 0, 0, 1, null, false, null),
        (5, 1, 0, 0, 1, null, false, null),
        (6, 1, 0, 0, 1, null, false, null),
        (7, 1, 0, 0, 1, null, false, null),
        (0, 1, 0, 0, 1, 6UL, false, null), // found once by search (1..10_000): the first combat d20 is 20
        (8, 1, 0, 0, 1, 6UL, false, null), // found once by search (1..10_000): the first combat d20 is 20
        (0, 1, 0, 0, 1, 6UL, false, ReactionMode.Never), // found once by search (1..10_000): the first combat d20 is 20
        (0, 1, 0, 0, 1, 6UL, true, null), // row 714: same seed, but never resolved (checked only for having no guard)
        (0, 1, 0, 0, 1, 6UL, false, null), // found once by search (1..10_000): the first combat d20 is 20
        (9, 1, 0, 0, 1, 6UL, false, null), // found once by search (1..10_000): the first combat d20 is 20
    ];


    // M1-17f-2 Task 6 (lead's call 20): a gear line is the roll-mode cap's one effect, named by its source.
    private static readonly string[] GearIds = [ArmourVerbIds.Supple, PropertyRules.ForewarnedId, PropertyRules.HailguardId];

    private static bool IsGearLine(VerbPreview v) => GearIds.Contains(v.Verb);

    // The Hailguard charges resolution spent (ItemChargeSpent on prop.hailguard).
    private static int HailguardSpends(IEnumerable<GameEvent> events) =>
        events.OfType<ItemChargeSpent>().Count(e => e.Pool == PropertyRules.HailguardId);

    // The brute force's largest outcome count: the product over the parts of sides^(2 · dice).
    private const long MaxOutcomes = 100_000;

    private const string LightCrossbow = "item.weapon.light_crossbow";
    private const string Longsword = "item.weapon.longsword";
    private const string Dagger = "item.weapon.dagger";

    /// <summary>The "item" of an unarmed hero: both hands empty.</summary>
    private const string None = "none";

    /// <summary>The profile item group: <see cref="WeaponFixtures.MonsterShot"/> with a light crossbow (Task 18).</summary>
    private const string ProfileShot = "profile.light_crossbow";

    /// <summary>The 15 shipped mundane <c>item.weapon.*</c> records, ordinal.</summary>
    private static readonly string[] Mundane =
    [
        "item.weapon.dagger", "item.weapon.flail", "item.weapon.greataxe", "item.weapon.greatclub", "item.weapon.greatsword",
        "item.weapon.handaxe", "item.weapon.light_crossbow", "item.weapon.longbow", "item.weapon.longsword", "item.weapon.mace",
        "item.weapon.pike", "item.weapon.rapier", "item.weapon.sling", "item.weapon.spear", "item.weapon.warhammer",
    ];

    /// <summary>The 12 shipped notables (M1-16e-1 Task 6), ordinal.</summary>
    private static readonly string[] Notables =
    [
        "item.weapon.bonebreaker_mace", "item.weapon.corridor_crossbow", "item.weapon.courtiers_rapier",
        "item.weapon.doorwardens_pike", "item.weapon.foragers_spear", "item.weapon.fowlers_longbow", "item.weapon.gatebreaker",
        "item.weapon.magpies_knife", "item.weapon.skullsplitter", "item.weapon.thudding_greatclub", "item.weapon.vowkeeper",
        "item.weapon.wolfcleaver",
    ];

    // The notables come after the existing entries, so every existing case keeps its seed (fixedSeed reads the index).
    // M1-16e-2 Task 9: the Short Grip fixture pike after them, for the same reason (it is in Base through
    // SignatureFixtures.Edits). M1-16e-2 Task 10: the two Driving fixture warhammers after it, for the same reason.
    // M1-16e-3 Task 10: the Forestroke fixture dagger after them, for the same reason.
    private static readonly string[] Items =
    [
        .. Mundane, None, ProfileShot, NaturalBite.Id, .. Notables, SignatureFixtures.ShortGripPike,
        SignatureFixtures.DrivingWarhammer, SignatureFixtures.HeavyDrivingWarhammer, ChargeFixtures.ForestrokeDagger,
    ];

    private static readonly int[] Levels = [0, 1, 4, 5, 8, 9, 12];

    // The target's armour class is set with one of these add effects.
    private static string AcId(int delta) => $"test.wp.ac.{delta}";

    private static readonly string[] AcEffects =
        [.. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(AcId(n), "gear", ContestKit.Add("armourClass", n)))];

    // M1-16c-2: a target's Fortitude is set with one of these add effects; FumblingId auto-fails its Fortitude saves.
    private static string FortId(int delta) => $"test.wp.fort.{delta}";

    private static readonly string[] FortEffects =
        [.. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(FortId(n), "gear", ContestKit.Add("fortitude", n)))];

    private const string FumblingId = "test.wp.fumbling";

    private static readonly string Fumbling =
        ContestKit.Def(FumblingId, "trait", """{"target": "unit", "flag": "autoFail.fortitude"}""");

    // M1-16e-2 Task 8: on SignatureFixtures.Edits, so every signature fixture item appended to Items exists here.
    // M1-16e-3 Task 6a: and on ChargeFixtures.Edits, so every charge fixture item appended to Items exists here.
    private static readonly RulesContext Base =
        RulesWith(
            [MonsterShot, NaturalBite, PushOne],
            ItemFixtures.RepositoryWith(
                [EffectsEdit([.. AcEffects, .. FortEffects, Fumbling]), .. SignatureFixtures.Edits, .. ChargeFixtures.Edits]));

    private static readonly GridMap Open = GridMap.Parse(
        ".................",
        ".................",
        ".................");

    // Decline is the use's verb opt-out (M1-16c-2 Task 15): set only on a case whose weapon is Declinable, and passed by
    // both the preview and the command. Ally is set when a party ally stands between the target and U (M1-16e-2 Task 5).
    private sealed record Case(
        RulesContext Rules, GameState S, string AbilityId, AttackMode Mode, int Distance, bool OutOfCombat, bool Behind,
        bool Decline = false, bool Ally = false)
    {
        public UseAbilityCommand Command => new(H, AbilityId, new UnitsTarget([F]), Mode, Decline);

        public AbilityPreview Preview() => AbilityUse.Preview(Rules, S, H, AbilityId, new UnitsTarget([F]), Mode, Decline);

        // M1-16e-3 Task 6a (Global Constraints, "Preview equals resolution"): the own-turn preview is step 7's decline
        // path, so every OnHit ask the command raises is declined, and the events of each answer are concatenated into
        // one result. A refused command or answer returns as is.
        public StepResult Resolve()
        {
            var r = Engine.Apply(S, Command, Rules);
            var events = r.Events;
            while (r.Ok && r.State.Pending is { Kind: DecisionKind.OnHit } p)
            {
                r = Engine.Apply(r.State, new AnswerDecisionCommand(p.Id, Resolution.Decline), Rules);
                events = events.AddRange(r.Events);
            }

            return r with { Events = events };
        }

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

        // M1-16c-1: a foe (4) behind the target on Skewer's line, at its own AC. This draw trails every earlier one, so the
        // earlier draws keep their values.
        bool behind = rng.Next(2) == 0;
        int behindAc = 6 + rng.Next(17);

        // M1-16c-2 Task 9: the squares the hero has moved this turn (in a fight only), for Aim and Lunge. It trails every
        // earlier draw.
        int moved = rng.Next(3);

        // M1-16c-2 Task 15 (box 3 for every verb): these draws trail every earlier one, in this order, and are drawn on
        // every case; each applies only where gated. The opt-out (a Declinable weapon); F Prone (mace or greatclub); F
        // marked toppled this round (mace or greatclub, in a fight); F verb-moved this round (warhammer or sling, in a
        // fight); F Huge (warhammer or sling); F adjacent to the hero at turn start (in a fight).
        bool decline = rng.Next(4) == 0;
        bool prone = rng.Next(4) == 0;
        bool toppleMarked = rng.Next(4) == 0;
        bool verbMoved = rng.Next(4) == 0;
        bool huge = rng.Next(6) == 0;
        bool adjacentAtStart = rng.Next(2) == 0;

        // M1-16d-1 Task 11 (lead's call 22): F's Parry. This draw trails every earlier one (the Task 15 draws above
        // included), so no earlier value moves. 0: F holds no Parry weapon; 1, 2, 3: F holds a longsword, its Parry set
        // to never, always or ifItChangesOutcome (written through Reactions.With since M1-17e Task 6, which keeps every
        // existing case's list: it starts empty). Ask me is not drawn: F is not party, and a non-party ask me resolves as
        // ifItChangesOutcome, which 3 covers (the ask path is ParryTests').
        int parry = rng.Next(4);
        // M1-16e-2 lead's call 21 (Task 6b): the Topple gate reads the family, so it reaches Bonebreaker and Thudding
        // Greatclub (a gate is not a draw, so no seed moves).
        bool toppler = weapon is not null && Weapons.FamilyOf(Base, weapon).Id is "family.mace" or "family.greatclub";
        // M1-16e-2 lead's call 21: the Push gate reads the family, so it reaches Gatebreaker (a gate is not a draw, so no
        // seed moves). weapon is null for None and the natural bite; ProfileShot's light crossbow is outside it.
        // M1-17d-2: a gate, not a draw, so no seed moves; only Bash cases, which are new, read it (the bash's Push).
        bool pusher = (weapon is not null && Weapons.FamilyOf(Base, weapon).Id is "family.warhammer" or "family.sling")
            || mode == AttackMode.Bash;

        // M1-16e-2 Task 4 (lead's call 21): the hero one square in from the map edge, so the adjacent hostile X at (0,0) is
        // beside the hero and, at distance 1, not beside F: only Wide Cleave's wielder ring reaches it. This draw trails
        // parry, so no earlier value moves; it applies only to a weapon holding Wide Cleave.
        bool wide = rng.Next(2) == 0;
        bool wideAt = wide && weapon is not null && Properties.Of(Base, weapon).Any(p => p.Id == PropertyRules.WideCleaveId);

        // M1-16e-2 Task 5 (lead's calls 12 and 21): a party ally on the square behind the target and U on the next square
        // of Skewer's line, which only Long Skewer's ally skip reaches. This draw trails wide, so no earlier value moves;
        // it applies only to a case that places U and a weapon holding a skewerAllySkips record (Corridor Crossbow).
        bool allyBehind = rng.Next(2) == 0;
        bool skipper = weapon is not null && Properties.Of(Base, weapon).Any(p => p.SkewerAllySkips is not null);

        // M1-17b: F holds a shield in set A off hand, which the AC delta absorbs and only Pry reads; this draw trails
        // allyBehind, so no earlier value moves.
        bool shieldOnF = rng.Next(2) == 0;

        // M1-17e Task 6 (lead's call 13; critic S1): the Interposer. These draws trail shieldOnF, so no earlier value moves,
        // and are drawn on every case; they apply only in the Melee seed band 500-599 (a gate, not a draw), which holds no
        // existing row's seed. interposeRoll: 0 the record default (ifItChangesOutcome), 1 always, 2 never. interposeAt: 0
        // a foe (6) at (foeX + 1, 2), beside F only; 1 a foe (6) at (foeX, 0), beside F and, at distance 1, beside X and
        // the hero; 2 no unit 6, F itself holds Interpose. In the band the case is forced in fight, trained, not declined,
        // F standing and unmarked, distance 1, with X present.
        int interposeRoll = rng.Next(3);
        int interposeAt = rng.Next(3);
        bool band = mode == AttackMode.Melee && seed is >= 500 and < 600;
        if (band)
        {
            outOfCombat = false;
            untrained = false;
            decline = false;
            prone = false;
            toppleMarked = false;
            hostile = true;
        }

        // M1-17f-2 Task 6 (lead's call 25; critique window-preview/F1): the gear band. These draws trail interposeAt, so no
        // earlier value moves, and are drawn on every case; they apply only in the Melee seed band 700-710 (a gate, not a
        // draw; 708-710 since M1-17g-1 Task 5), which holds no existing row's seed. In the band the incidental draws are
        // forced off and (gearRoll, gearClock, rollMode, parry, distance) is read from GearBand: no seed search.
        // 0 Ironwood Vest; 1 Tumbler's Leathers; 2 plain leather; 3 Hailstruck only; 4 Ironwood + Hailstruck. Band-only
        // values (M1-17g-1 Task 5; read from GearBand, never drawn): 5 Kneeguard Mail; 6 Kneeguard Mail spent (+ Frail); 7
        // Linkmender's Shirt (+ Fumbling); and (M1-17g-2 Task 3, the band widened to 700-716) 8 Ironwood Vest, its Adamant
        // charge spent; 9 Hound-Collar Mail.
        int gearRoll = rng.Next(5);
        int gearClock = rng.Next(3); // 0 F's first turn pending; 1 round 2; 2 out of combat (an opener)
        bool gearBand = mode == AttackMode.Melee && seed is >= 700 and <= 716;
        if (gearBand)
        {
            var row = GearBand[seed - 700];
            untrained = false;
            decline = false;
            hostile = false;
            prone = false;
            toppleMarked = false;
            verbMoved = false;
            belowThreshold = false;
            (gearRoll, gearClock, rollMode, parry) = (row.GearRoll, row.GearClock, row.RollMode, row.Parry);
            outOfCombat = gearClock == 2;
        }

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
        int distance = band ? 1 : gearBand ? GearBand[seed - 700].Distance : new[] { 1, 2, 3, range, range + 1 }[distanceRoll];

        string abilityId = item == ProfileShot ? MonsterShot.Id : profile ? NaturalBite.Id : Attack;
        var hero = wideAt ? Hero(1, 1, 1, str, dex, level) : Hero(1, 0, 1, str, dex, level);
        if (profile)
        {
            hero = hero with { Abilities = [.. hero.Abilities.Append(abilityId).Order(StringComparer.Ordinal)] };
        }

        // M1-17g-2 Task 3 (OQ3 (b)): 714's H is a minion, whose crit meets no Adamant (a gate, not a draw).
        if (gearBand && GearBand[seed - 700].MinionH)
        {
            hero = hero with { Rank = UnitRank.Minion };
        }

        int foeX = wideAt ? 1 + distance : distance;
        var foe = huge && pusher ? Foe(2, foeX, 1) with { Size = UnitSize.Huge } : Foe(2, foeX, 1);
        Unit[] units = hostile ? [hero, foe, Foe(3, 0, 0)] : [hero, foe];
        var next = Skewer.NextSquare(hero.Pos, foe.Pos);
        behind &= Open.IsWalkable(next);
        var past = Skewer.Line(hero.Pos, foe.Pos).ElementAt(1);
        bool ally = behind && allyBehind && skipper && Open.IsWalkable(past);
        if (ally)
        {
            units = [.. units, Foe(4, past.X, past.Y), Hero(5, next.X, next.Y, str, dex, level)];
        }
        else if (behind)
        {
            units = [.. units, Foe(4, next.X, next.Y)];
        }

        // M1-17e Task 6: the band's Interposer, placed only on a free square of the map.
        static Unit Interposing(Unit u) => u with { Abilities = [.. u.Abilities.Append(InterposeTests.Interpose).Order(StringComparer.Ordinal)] };
        GridPos? sixAt = !band ? null : interposeAt switch { 0 => new GridPos(foeX + 1, 2), 1 => new GridPos(foeX, 0), _ => null };
        bool six = sixAt is { } at && Open.IsWalkable(at) && units.All(u => u.Pos != at);
        if (six)
        {
            units = [.. units, Interposing(Foe(6, sixAt!.Value.X, sixAt.Value.Y))];
        }
        else if (band && interposeAt == 2)
        {
            units = [.. units.Select(u => u.Id == F ? Interposing(u) : u)];
        }

        // M1-17g-2 Task 3: a band row's recorded state seed (a gate found once by search, not a draw) fixes its first combat
        // d20; every other case keeps its own.
        var s = GameState.Create(
            Open, units, gearBand && GearBand[seed - 700].StateSeed is { } st ? st : (ulong)fixedSeed + 1);
        if (!profile && item != None)
        {
            s = Arm(Base, s, H, item, off);
        }

        // M1-17f-2 Task 6: in the gear band, gearRoll 3 and 4 put the Hailstruck Shield in F's off hand whatever shieldOnF
        // drew (the main hand keeps parry's longsword).
        bool hailstruck = gearBand && gearRoll is 3 or 4;
        if (parry > 0 || shieldOnF || hailstruck)
        {
            s = Arm(Base, s, F, parry > 0 ? Longsword : null, hailstruck ? HailguardTests.Hailstruck : shieldOnF ? ItemFixtures.Shield : null);
        }

        // M1-17f-2 Task 6 (critique window-preview/F2): F's body armour in the gear band, before the AC delta, so the drawn
        // AC still holds. M1-17g-1 Task 5: 5-7 wear Unbowed; 6 spends F's one charge right after the seed (Generate keeps
        // no instance id, so it is read back off F's armour slot).
        string? armour = !gearBand ? null : gearRoll switch
        {
            0 or 4 or 8 => ForewarnedTests.IronwoodVest,
            1 => ForewarnedTests.TumblersLeathers,
            2 => RollModeCapTests.Leather,
            5 or 6 => UnbowedTests.KneeguardMail,
            7 => RingedTests.LinkmendersShirt,
            9 => ForewarnedTests.HoundCollarMail,
            _ => null,
        };
        if (armour is not null)
        {
            s = ItemFixtures.Seed(Base, s, (armour, new ArmourSlot(F), 1)).State;
            if (gearRoll == 6)
            {
                s = ItemPools.Spend(s, F, Inventory.At(s, new ArmourSlot(F))!.Id, PropertyRules.UnbowedId).Next;
            }

            // M1-17g-2 Task 3: 8 spends F's one Adamant charge the same way.
            if (gearRoll == 8)
            {
                s = ItemPools.Spend(s, F, Inventory.At(s, new ArmourSlot(F))!.Id, PropertyRules.AdamantId).Next;
            }
        }

        if (parry > 0)
        {
            var policy = parry switch { 1 => ReactionMode.Never, 2 => ReactionMode.Always, _ => ReactionMode.IfItChangesOutcome };
            s = s with { Units = [.. s.Units.Select(u => u.Id == F ? u with { Reactions = Reactions.With(u.Reactions, VerbIds.Parry, policy) } : u)] };
        }

        // M1-17g-2 Task 3: 713's F sets its Adamant to never (through Reactions.With, as the Parry setting is).
        if (gearBand && GearBand[seed - 700].Adamant is { } adamant)
        {
            s = s with { Units = [.. s.Units.Select(u => u.Id == F ? u with { Reactions = Reactions.With(u.Reactions, PropertyRules.AdamantId, adamant) } : u)] };
        }

        // M1-17e Task 6: the Interposer's setting, through Reactions.With (ordinal, so F's list is [Interpose?, Parry?]).
        var interposer = six ? I6 : band && interposeAt == 2 ? F : (UnitId?)null;
        if (interposer is { } holder && interposeRoll > 0)
        {
            var interposeMode = interposeRoll == 1 ? ReactionMode.Always : ReactionMode.Never;
            s = s with { Units = [.. s.Units.Select(u => u.Id == holder ? u with { Reactions = Reactions.With(u.Reactions, InterposeTests.Interpose, interposeMode) } : u)] };
        }

        if (rollMode is 1 or 3)
        {
            s = Give(s, H, KeenId);
        }

        if (rollMode is 2 or 3)
        {
            s = Give(s, H, ShakyId);
        }

        // M1-17g-1 Task 5 (controller's ruling): the Unbowed rows pin F's AC at 6 (a gate, not a draw, so no seed moves), as
        // the band forces its incidental draws, so their fixed seeds reach the Topple save: the verbatim seeds missed.
        if (gearBand && gearRoll is 5 or 6 or 7)
        {
            ac = 6;
        }

        long delta = ac - Effects.Number(Base, s, F, "armourClass");
        if (delta != 0)
        {
            s = Give(s, F, AcId((int)delta));
        }

        // M1-17g-1 Task 5: the Unbowed rows pin F's Fortitude so P(save fails) is one half (as Floorer_preview_is_exact
        // does); 6 makes F Frail (Fortitude -50, so its rolled save fails: the verbatim seed passed it) and 7 puts F under
        // Fumbling (gates, not draws, so no seed moves).
        if (gearBand && gearRoll is 5 or 6 or 7)
        {
            long fort = Effects.Number(Base, s, H, "abilityDifficulty") - 11 - Effects.Number(Base, s, F, "fortitude");
            if (fort != 0)
            {
                s = Give(s, F, FortId((int)fort));
            }

            if (gearRoll == 6)
            {
                s = Give(s, F, FrailId);
            }

            if (gearRoll == 7)
            {
                s = Give(s, F, FumblingId);
            }
        }

        if (behind)
        {
            long behindDelta = behindAc - Effects.Number(Base, s, U, "armourClass");
            if (behindDelta != 0)
            {
                s = Give(s, U, AcId((int)behindDelta));
            }
        }

        if (prone && toppler)
        {
            s = Conditions.Insert(Base, s, Conditions.ProneId, F, new EffectSource(F), ConditionInsert.None).Next;
        }

        if (!outOfCombat)
        {
            UnitId[] order = hostile ? [H, F, X] : [H, F];
            order = behind ? [.. order, U] : order;
            s = InFight(s, six ? [.. order, I6] : order);
        }

        if (!outOfCombat && moved > 0)
        {
            s = s with { Units = [.. s.Units.Select(u => u.Id == H ? u with { Budget = u.Budget with { SquaresMoved = moved } } : u)] };
        }

        if (exploitSpent)
        {
            var use = new TurnKeyUse(TurnKeys.Exploit, s.TurnId);
            s = s with { Units = [.. s.Units.Select(u => u.Id == H ? u with { LastUsed = [use] } : u)] };
        }

        // The fight-only verb state, after InFight: a round mark or an own-turn list exists only within a fight.
        if (!outOfCombat)
        {
            if (toppleMarked && toppler)
            {
                s = GameState.MarkRound(s, F, RoundKeys.Topple);
            }

            if (verbMoved && pusher)
            {
                s = GameState.MarkRound(s, F, RoundKeys.VerbMoved);
            }

            if (adjacentAtStart)
            {
                s = s with { Combat = s.Combat! with { TurnStartAdjacent = [F] } };
            }

            // M1-17f-2 Task 6: the gear band's round 2, so F has held a turn and its Forewarned is closed.
            if (gearBand && gearClock == 1)
            {
                s = s with { Combat = s.Combat! with { Round = 2 } };
            }
        }

        var rules = Base;
        if (untrained)
        {
            rules = rules.WithUntrainedUnits([H]);
        }

        // M1-17d-2: a gate, not a draw, so no seed moves; only Bash cases, which are new, read it. The bash's training is
        // the shield's (Armour.IsShieldTrained), which the weapon seam above leaves on.
        if (untrained && mode == AttackMode.Bash)
        {
            rules = rules.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, false)]);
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

        decline &= WeaponAttack.Declinable(rules, s, H, rules.Ability(abilityId), mode);
        return new Case(rules, s, abilityId, mode, distance, outOfCombat, behind, decline, ally);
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

    // The policy a defender's folded Parry is judged by (M1-16d-1 lead's call 22): its setting, "ask me" read as
    // ifItChangesOutcome.
    private static ReactionMode ParryPolicy(RulesContext rules, GameState s, UnitId defender) =>
        PolicyOf(rules, s, defender, VerbIds.Parry);

    // M1-17e Task 5: the policy `unit`'s reaction `id` is judged by in a window (Parry or Interpose), "ask me" read as
    // ifItChangesOutcome (lead's call 22; owner answer OQ2).
    private static ReactionMode PolicyOf(RulesContext rules, GameState s, UnitId unit, string id)
    {
        var mode = Reactions.Mode(rules, s, unit, id);
        return mode == ReactionMode.AskMe ? ReactionMode.IfItChangesOutcome : mode;
    }

    // M1-17e Task 5 (lead's call 16): a window line is the folded Parry's or an Interpose's (the one that names a
    // Reactor); its reactor is the Reactor, or the target for Parry.
    private static bool IsWindowLine(VerbPreview v) => v.Verb == VerbIds.Parry || v.Reactor is not null;

    private static UnitId LineReactor(VerbPreview v, UnitId target) => v.Reactor ?? target;

    // M1-17f-2 Task 6 (lead's call 20; owner answer OQ2 (b)): the preview's gear parity with `plan` (the plan resolution
    // builds) and the resolved `events`. At most one gear line, which exists exactly when the plan has a gear effect,
    // names it and holds the plan's setup at the pre-gear mode; GearShut is the plan's WindowShut (a gear effect and the
    // final mode Disadvantage); a Hailguard line exists exactly when resolution spends one Hailguard charge.
    private static void AssertGearParity(AttackPlan plan, WeaponAttackPreview attack, ContestSetup setup, IEnumerable<GameEvent> events)
    {
        var gearLine = attack.Verbs.SingleOrDefault(IsGearLine);
        Assert.Equal(plan.Gear is not null, gearLine is not null);
        if (plan.Gear is { } g)
        {
            Assert.Equal(g.Id, gearLine!.Verb);
            Assert.Equal(plan.Setup with { Mode = g.From }, gearLine.Setup);
        }

        Assert.Equal(plan.Gear is not null && setup.Mode == RollMode.Disadvantage, attack.GearShut);
        Assert.Equal(gearLine?.Verb == PropertyRules.HailguardId ? 1 : 0, HailguardSpends(events));
    }

    // M1-17g-2 Task 3 (lead's calls 1 and 8; Review Focus 1 and 4): the preview's crit-guard parity with `plan` (the plan
    // resolution builds) and the resolved `events` on `target`. The Adamant line exists exactly when the plan has a crit
    // guard, and names its pool; its chance is P(natural 20) on t's (folded) setup, with no parts, no expected damage, no
    // second target, no setup and no reactor. Resolution spends one charge of the guard's pool exactly when the guarded
    // d20 is a natural 20, and the roll is a crit exactly on an unguarded natural 20; on a hit the target's damage roll
    // agrees, and any spend comes before it.
    private static void AssertCritGuardParity(
        AttackPlan plan, WeaponAttackPreview attack, TargetPreview t, UnitId target, AttackResult rolled, IEnumerable<GameEvent> events)
    {
        var line = attack.Verbs.SingleOrDefault(v => v.Verb == PropertyRules.AdamantId);
        Assert.Equal(plan.CritGuard is not null, line is not null);
        Assert.Equal(plan.CritGuard?.Pool, line?.Verb);
        if (line is not null)
        {
            var (_, crits, den) = PreviewKit.Faces(t);
            AssertCritGuardLine(t, line, crits, den);
        }

        bool nat20 = rolled.Roll.Kept == 20;
        var list = events.ToList();
        var spends = list.OfType<ItemChargeSpent>().Where(e => e.Unit == target && e.Pool == plan.CritGuard?.Pool).ToList();
        Assert.Equal(plan.CritGuard is not null && nat20 ? 1 : 0, spends.Count);
        Assert.Equal(nat20 && plan.CritGuard is null, rolled.Crit);
        if (rolled.Hit)
        {
            var damage = list.OfType<DamageRolled>().First(d => d.Target == target);
            Assert.Equal(rolled.Crit, damage.Roll.Crit);
            Assert.All(spends, e => Assert.True(list.IndexOf(e) < list.IndexOf(damage)));
        }
    }

    // M1-17g-2 Task 3 (lead's call 8): an Adamant line's shape: no second target, no parts, an expected damage of 0, no
    // landing, setup, drive or reactor, and its chance the spend chance, P(natural 20) of t's setup (`crits` of `den`).
    private static void AssertCritGuardLine(TargetPreview t, VerbPreview line, long crits, long den)
    {
        Assert.Equal(PropertyRules.AdamantId, line.Verb);
        Assert.Null(line.Second);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        Assert.Null(line.Landing);
        Assert.Null(line.Setup);
        Assert.Null(line.Drive);
        Assert.Null(line.Reactor);
        Assert.Equal(PreviewKit.Ratio(crits, den), line.Chance);
    }

    // The ReactionTaken raised strictly between the AttackDeclared on `target` and its AttackRolled (at most one): the
    // window's take.
    private static ReactionTaken? WindowTaken(StepResult r, UnitId target)
    {
        int from = r.Events.IndexOf(r.Events.OfType<AttackDeclared>().Single(d => d.Target == target));
        int to = r.Events.IndexOf(r.Events.OfType<AttackRolled>().Single(a => a.Target == target));
        return r.Events.Skip(from + 1).Take(to - from - 1).OfType<ReactionTaken>().SingleOrDefault();
    }

    [Fact]
    public void The_shipped_list_is_every_weapon_record()
    {
        var weapons = ItemFixtures.Repository().All<ItemDefinition>().Select(i => i.Id)
            .Where(id => id.StartsWith("item.weapon.", StringComparison.Ordinal)).Order(StringComparer.Ordinal);
        string[] shipped = [.. Mundane, .. Notables];
        Assert.Equal(shipped.Order(StringComparer.Ordinal), weapons.ToArray());
        Assert.Equal(15, Mundane.Length);
        Assert.Equal(12, Notables.Length);
    }

    [Fact]
    public void Only_greatclub_cases_suspend_on_OnHit()
    {
        // M1-16e-3 Task 6b (Critic S2): no generated hero holds an onHit ability, and the Thudding Greatclub's Thunderous is
        // the only grant among the Items, so only its own-turn hits ask at step 7, and the harness (Case.Resolve) declines
        // them. At least one does (the seed-108 VerbRows row), so the decline path is exercised.
        const string ThuddingGreatclub = "item.weapon.thudding_greatclub";
        int asked = 0;
        foreach (var (item, mode, seed) in Rows())
        {
            var c = Generate(item, mode, seed);
            var r = Engine.Apply(c.S, c.Command, c.Rules);
            if (r.Ok && r.State.Pending is { Kind: DecisionKind.OnHit })
            {
                Assert.Equal(ThuddingGreatclub, item);
                asked++;
            }
        }

        Assert.True(asked >= 1, "No Thudding Greatclub case asks at step 7.");
    }

    [Fact]
    public void A_taken_Thunderous_differs_from_the_preview()
    {
        // M1-16e-3 Task 7 (lead's call 14; the stated gap, carried to M1-25): the preview is step 7's decline path, so on a
        // Thudding Greatclub hit it shows a Topple line and no forced move. A taken Thunderous reserves the save slot (no
        // Topple) and pushes 2; a declined one matches the preview. The seed-108 row is an opener, so its round marks are
        // gone by round 1: the events alone are read.
        var c = Generate("item.weapon.thudding_greatclub", AttackMode.Melee, 108);
        var t = Assert.Single(c.Preview().Targets);
        Assert.Contains(t.Attack!.Verbs, v => v.Verb == VerbIds.Topple);
        Assert.DoesNotContain(t.Attack.Verbs, v => v.Verb == VerbIds.Push);

        var asked = Engine.Apply(c.S, c.Command, c.Rules);
        Assert.True(asked.Ok, asked.Error.ToString());
        Assert.Equal("ability.item.thunderous", asked.State.Resolution!.Candidate);

        var taken = Engine.Apply(asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, Resolution.Take), c.Rules);
        Assert.True(taken.Ok, taken.Error.ToString());
        Assert.DoesNotContain(taken.Events, e => e is VerbFired { Verb: VerbIds.Topple });
        Assert.DoesNotContain(taken.Events, e => e is ConditionApplied { ConditionId: Conditions.ProneId });
        var moved = Assert.Single(taken.Events.OfType<ForcedMoved>());
        Assert.Equal((F, 2), (moved.Moved, moved.Squares));
        Assert.True(taken.Events.IndexOf(moved) < taken.Events.IndexOf(Assert.Single(taken.Events.OfType<SaveRolled>())));

        var declined = c.Resolve();
        Assert.True(declined.Ok, declined.Error.ToString());
        Assert.Contains(declined.Events, e => e is VerbFired { Verb: VerbIds.Topple });
        Assert.Single(declined.Events.OfType<SaveRolled>());
        Assert.DoesNotContain(declined.Events, e => e is ForcedMoved);
    }

    [Fact]
    public void The_gear_band_rows_have_their_outcomes()
    {
        // M1-17f-2 Task 6 (lead's call 25): each gear band row's stated outcome on the plan resolution builds, so the rows
        // fail loudly if the band drifts. Spent: null when F holds no Hailstruck Shield, else the charges resolution spends.
        (string Item, int Seed, string? Gear, bool Shut, bool Parry, int? Spent)[] rows =
        [
            ("item.weapon.longbow", 700, PropertyRules.HailguardId, true, false, 1),
            ("item.weapon.longbow", 701, null, false, false, 0),
            ("item.weapon.longbow", 702, PropertyRules.ForewarnedId, true, false, 0),
            ("item.weapon.mace", 703, PropertyRules.ForewarnedId, true, false, null),
            ("item.weapon.mace", 704, PropertyRules.ForewarnedId, false, true, null),
            ("item.weapon.mace", 705, null, false, false, null),
            ("item.weapon.longbow", 706, null, false, false, 0),
            ("item.weapon.mace", 707, PropertyRules.ForewarnedId, true, false, null),
        ];
        foreach (var row in rows)
        {
            Assert.Contains((row.Item, AttackMode.Melee, row.Seed), VerbRows);
            var c = Generate(row.Item, AttackMode.Melee, row.Seed);
            var p = c.Preview();
            Assert.Equal(CommandError.None, p.Error);
            var attack = Assert.Single(p.Targets).Attack!;
            var plan = WeaponAttack.Plan(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, F, declineVerb: c.Decline);
            Assert.Equal(row.Gear, plan.Gear?.Id);
            Assert.Equal(row.Shut, plan.WindowShut);
            Assert.Equal(row.Shut, attack.GearShut);
            Assert.Equal(row.Parry, attack.Verbs.Any(v => v.Verb == VerbIds.Parry));
            Assert.Equal(row.Gear, attack.Verbs.SingleOrDefault(IsGearLine)?.Verb);

            var r = c.Resolve();
            Assert.True(r.Ok, r.Error.ToString());
            Assert.Equal(plan.Setup.Mode, r.Events.OfType<AttackDeclared>().Single(d => d.Target == F).RollMode);
            if (row.Shut)
            {
                Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
            }

            var shield = c.S.Items.SingleOrDefault(i => i.Record == HailguardTests.Hailstruck);
            Assert.Equal(row.Spent is not null, shield is not null);
            if (shield is not null)
            {
                int before = ItemPools.Current(c.Rules, c.S, shield, PropertyRules.HailguardId)!.Value;
                int after = ItemPools.Current(c.Rules, r.State, r.State.Items.Single(i => i.Id == shield.Id), PropertyRules.HailguardId)!.Value;
                Assert.True(before >= 1);
                Assert.Equal(row.Spent, before - after);
            }
        }
    }

    [Fact]
    public void The_Unbowed_band_rows_have_their_lines()
    {
        // M1-17g-1 Task 5 (lead's call 12; Review Focus 2): each Unbowed band row's lines and its resolution on its fixed
        // seed. 708 (a mace on a charged Kneeguard Mail F) and 710 (a Bonebreaker on a charged Linkmender's Shirt F under
        // Fumbling): the Topple line at 0 and an Unbowed line above 0 right after it; F's Unbowed spent count rises by 1
        // exactly when F's save failed (rolled or auto-failed), and F is never Prone. 709 (708's F with its charge spent):
        // no Unbowed line, a Topple line above 0, nothing spent or fired, and F Prone exactly when its save failed. Each
        // row's own outcome on its fixed seed (the band's AC 6, Frail and Fumbling; the controller's ruling): 708 hits and
        // fails its rolled save, so it spends; 709 hits and fails its rolled save (Frail), so F is Prone; 710 is a Floorer
        // near miss whose save is auto-failed (Fumbling), so it spends.
        (string Item, int Seed, bool Charged, bool Hit, bool AutoFail)[] rows =
        [
            ("item.weapon.mace", 708, true, true, false),
            ("item.weapon.mace", 709, false, true, false),
            (Bonebreaker, 710, true, false, true),
        ];
        int spends = 0;
        foreach (var row in rows)
        {
            Assert.Contains((row.Item, AttackMode.Melee, row.Seed), VerbRows);
            var c = Generate(row.Item, AttackMode.Melee, row.Seed);
            var p = c.Preview();
            Assert.Equal(CommandError.None, p.Error);
            var verbs = Assert.Single(p.Targets).Attack!.Verbs;
            var topple = Assert.Single(verbs, v => v.Verb == VerbIds.Topple);
            var unbowedLine = verbs.SingleOrDefault(v => v.Verb == PropertyRules.UnbowedId);
            if (row.Charged)
            {
                Assert.Equal(Rational.Of(0, 1), topple.Chance);
                Assert.NotNull(unbowedLine);
                Assert.Equal(verbs.IndexOf(topple) + 1, verbs.IndexOf(unbowedLine));
                Assert.NotEqual(Rational.Of(0, 1), unbowedLine.Chance);
            }
            else
            {
                Assert.Null(unbowedLine);
                Assert.NotEqual(Rational.Of(0, 1), topple.Chance);
            }

            var mail = Inventory.At(c.S, new ArmourSlot(F))!;
            var r = c.Resolve();
            Assert.True(r.Ok, r.Error.ToString());
            bool rolledFail = r.Events.Any(e => e is SaveRolled { Result.Success: false } sr && sr.Target == F);
            bool autoFailed = r.Events.Any(e => e is SaveAutoFailed a && a.Unit == F);
            bool failed = rolledFail || autoFailed;
            Assert.Equal(row.Hit, r.Events.OfType<AttackRolled>().Single(a => a.Target == F).Result.Hit);
            Assert.Equal((!row.AutoFail, row.AutoFail), (rolledFail, autoFailed));
            int before = ItemPools.Spent(mail, PropertyRules.UnbowedId);
            int after = ItemPools.Spent(Inventory.Find(r.State, mail.Id)!, PropertyRules.UnbowedId);
            bool prone = r.State.Effects.Any(e => e.EffectId == Conditions.ProneId && e.Holder == F);
            if (row.Charged)
            {
                Assert.Equal(failed ? 1 : 0, after - before);
                Assert.False(prone);
                spends += after - before;
            }
            else
            {
                Assert.Equal((1, 1), (before, after));
                Assert.DoesNotContain(r.Events, e => e is ArmourVerbFired);
                Assert.Equal(failed, prone);
                // The Prone check is not vacuous: 709's fixed seed reaches a failed save.
                Assert.Contains(r.Events, e => (e is SaveRolled { Result.Success: false } sr && sr.Target == F) || (e is SaveAutoFailed a && a.Unit == F));
            }

            // 710's F is under Fumbling: whenever the run reaches the Topple save, it is auto-failed, never rolled.
            if (row.Seed == 710)
            {
                Assert.DoesNotContain(r.Events, e => e is SaveRolled sr && sr.Target == F);
                if (r.Events.Any(e => e is VerbFired { Verb: VerbIds.Topple }))
                {
                    Assert.True(autoFailed);
                }
            }
        }

        Assert.True(spends >= 1, "Neither 708 nor 710 spends prop.unbowed on its fixed seed.");
    }

    [Fact]
    public void The_Adamant_band_rows_have_their_lines()
    {
        // M1-17g-2 Task 3 (lead's calls 8 and 12; Review Focus 1, 2 and 3): each Ironwood band row's crit guard and Adamant
        // line, and each Adamant row's resolution on its recorded state seed (a natural 20). 702-705, 711, 715 and 716: the
        // plan guards with prop.adamant and the preview has one Adamant line; 711, 715 (through ContinueOnHit's Replan, the
        // step-7 ask declined first) and 716 downgrade the natural 20 and spend one charge. 712 (the charge spent) and 713
        // (never): no guard, no line, and the natural 20 doubles with nothing spent. 714 (H a minion, OQ3 (b)): no guard and
        // no line, and only that (a minion H turns off H's verb lines too; critic SF1). The line's place (lead's call 8):
        // straight after the window lines on 704 (Parry's), and before Topple's and Unbowed's on 716.
        (string Item, int Seed, bool Guarded, bool Rolled)[] rows =
        [
            ("item.weapon.longbow", 702, true, false),
            ("item.weapon.mace", 703, true, false),
            ("item.weapon.mace", 704, true, false),
            ("item.weapon.mace", 705, true, false),
            ("item.weapon.mace", 711, true, true),
            ("item.weapon.mace", 712, false, true),
            ("item.weapon.mace", 713, false, true),
            ("item.weapon.mace", 714, false, false),
            ("item.weapon.thudding_greatclub", 715, true, true),
            ("item.weapon.mace", 716, true, true),
        ];
        foreach (var row in rows)
        {
            Assert.Contains((row.Item, AttackMode.Melee, row.Seed), VerbRows);
            var c = Generate(row.Item, AttackMode.Melee, row.Seed);
            var plan = WeaponAttack.Plan(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, F, declineVerb: c.Decline);
            var p = c.Preview();
            Assert.Equal(CommandError.None, p.Error);
            var verbs = Assert.Single(p.Targets).Attack!.Verbs;
            var adamant = verbs.SingleOrDefault(v => v.Verb == PropertyRules.AdamantId);
            if (row.Guarded)
            {
                Assert.Equal(PropertyRules.AdamantId, plan.CritGuard?.Pool);
                Assert.Single(verbs, v => v.Verb == PropertyRules.AdamantId);
            }
            else
            {
                Assert.Null(plan.CritGuard);
                Assert.Null(adamant);
            }

            if (row.Seed == 704)
            {
                var parry = Assert.Single(verbs, v => v.Verb == VerbIds.Parry);
                Assert.Equal(verbs.IndexOf(parry) + 1, verbs.IndexOf(adamant!));
            }

            if (row.Seed == 716)
            {
                var topple = Assert.Single(verbs, v => v.Verb == VerbIds.Topple);
                Assert.Equal(verbs.IndexOf(topple) + 1, verbs.IndexOf(Assert.Single(verbs, v => v.Verb == PropertyRules.UnbowedId)));
                Assert.True(verbs.IndexOf(adamant!) < verbs.IndexOf(topple));
            }

            if (!row.Rolled)
            {
                continue;
            }

            var r = c.Resolve();
            Assert.True(r.Ok, r.Error.ToString());
            var rolled = r.Events.OfType<AttackRolled>().Single(a => a.Target == F).Result;
            Assert.Equal(20, rolled.Roll.Kept);
            var spends = r.Events.OfType<ItemChargeSpent>().Where(e => e.Unit == F && e.Pool == PropertyRules.AdamantId).ToList();
            Assert.Equal(!row.Guarded, rolled.Crit);
            Assert.Equal(row.Guarded ? 1 : 0, spends.Count);
            if (row.Seed == 715)
            {
                var resolved = Assert.Single(r.Events.OfType<DecisionResolved>());
                Assert.True(r.Events.IndexOf(resolved) < r.Events.IndexOf(spends[0]));
            }
        }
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

        // No ability wards. M1-16d-1 Task 11 (lead's call 22): a folded Parry makes the preview's setup the warded one and
        // adds a Parry line holding the plain setup. M1-17e Task 5 (lead's calls 6 and 16; critic B2): the fold-shaped
        // compare. The window lines (Parry's, then each Interpose's) all hold the plain setup, and the preview's setup is
        // the warded one when there is any. The window's take is the ReactionTaken between F's AttackDeclared and its
        // AttackRolled; the rolled result is the warded setup when one was taken, else the plain one, on the drawn d20;
        // and the take is the first window line whose policy fires on that d20 (none when none fires).
        var setup = Assert.NotNull(t.Setup);
        var rolled = r.Events.OfType<AttackRolled>().Single(a => a.Target == F);
        var result = rolled.Result;
        var windowLines = attack.Verbs.Where(IsWindowLine).ToList();
        var plain = windowLines.FirstOrDefault()?.Setup ?? setup;
        Assert.All(windowLines, l => Assert.Equal(plain, l.Setup));
        var taken = WindowTaken(r, F);
        bool warded = taken is not null;
        Assert.Equal(warded ? setup.Target : plain.Target, result.Target);
        Assert.Equal(setup.Mode, result.Roll.Mode);
        Assert.Equal(setup.Bonus, result.Total - result.Roll.Kept);
        if (windowLines.Count > 0)
        {
            Assert.Equal(plain with { Target = plain.Target + WeaponAttack.ParryBonus }, setup);
        }

        var first = windowLines.FirstOrDefault(l => Reactions.GuardFires(
            PolicyOf(c.Rules, c.S, LineReactor(l, F), l.Verb), plain, result.Roll, WeaponAttack.ParryBonus));
        (UnitId, string)? expectedTake = first is null ? null : (LineReactor(first, F), first.Verb);
        (UnitId, string)? actualTake = taken is null ? null : (taken.Reactor, taken.AbilityId);
        Assert.Equal(expectedTake, actualTake);

        // M1-17f-2 Task 6 (lead's call 20; owner answer OQ2 (b)): the gear line exists exactly when the plan has a gear
        // effect, holding the plan's setup at the pre-gear mode; GearShut is the plan's WindowShut, and a shut window
        // folds no window line and takes nothing; a Hailguard line exists exactly when resolution spends one charge.
        var gearPlan = WeaponAttack.Plan(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, F, declineVerb: c.Decline);
        AssertGearParity(gearPlan, attack, setup, r.Events);
        // M1-17g-2 Task 3 (Review Focus 1 and 4): the Adamant line and the downgrade match resolution.
        AssertCritGuardParity(gearPlan, attack, t, F, result, r.Events);
        if (attack.GearShut)
        {
            Assert.Empty(windowLines);
            Assert.Null(taken);
        }

        // M1-16c-1: a built preview's verb lines are never default; Graze and Skewer have at most one each.
        Assert.False(attack.Verbs.IsDefault);
        var graze = attack.Verbs.SingleOrDefault(v => v.Verb == MonsterWeapons.GrazeVerb);
        var skewer = attack.Verbs.SingleOrDefault(v => v.Verb == TurnKeys.Skewer);
        var skewered = r.Events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == TurnKeys.Skewer);

        // M1-16c-2 Task 9: an Aim or Lunge line exists iff resolution reports that verb qualified (hit or miss), unless the
        // run ended first; its VerbFired is Applied, on F. M1-17b: Pry's line and VerbFired (only when Pried > 0 or,
        // M1-17e, PriedInterpose) too.
        foreach (var qualifier in new[] { VerbIds.Aim, VerbIds.Lunge, VerbIds.Pry })
        {
            bool lined = attack.Verbs.Any(v => v.Verb == qualifier);
            var qualified = r.Events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == qualifier);
            if (r.State.Ended is null || !lined)
            {
                Assert.Equal(lined, qualified is not null);
            }

            if (qualified is not null)
            {
                Assert.Equal((H, VerbResult.Applied), (qualified.Source, qualified.Result));
                Assert.Equal(new[] { F }, qualified.Targets.ToArray());
            }
        }

        // M1-16c-2 Task 15: the Aim line exists iff the attack is declared aimed; the declared roll mode (above) covers
        // Lunge's advantage.
        Assert.Equal(attack.Verbs.Any(v => v.Verb == VerbIds.Aim), declared.Aim);
        AssertDeclinedVerb(c, attack, r);
        bool floored = AssertToppleAndPush(c, attack, r, result, warded);
        AssertCleave(c, t, attack, r, result.Hit);

        bool exploited = r.Events.OfType<ExploitApplied>().Any();
        var primary = r.Events.OfType<DamageRolled>().FirstOrDefault(d => d.Target == F);
        int at = primary is null ? -1 : r.Events.IndexOf(primary);
        if (!result.Hit)
        {
            Assert.False(exploited);
            Assert.Null(skewered);

            // M1-16d-1 Task 11: a miss Parry caused (the plain setup hits) denies Graze (W 7.6), as resolution does.
            // M1-17e Task 5: any folded reaction (Parry or Interpose) that caused it.
            if (Contests.ResolveAttack(plain, result.Roll).Hit)
            {
                Assert.True(warded);
                Assert.True(at < 0);
                Assert.DoesNotContain(r.Events, e => e is DamageRolled d && d.Target == F);
                Assert.DoesNotContain(r.Events, e => e is VerbFired v && v.Verb == MonsterWeapons.GrazeVerb);
                // M1-17b: Pry's VerbFired closes a miss as Aim's and Lunge's do, only when Pried > 0 or (M1-17e)
                // PriedInterpose; the qualifier loop pins that.
                Assert.DoesNotContain(
                    r.Events,
                    e => e is VerbFired v && v.Verb != VerbIds.Aim && v.Verb != VerbIds.Lunge && v.Verb != VerbIds.Pry
                        && !(floored && v.Verb == VerbIds.Topple));
                return;
            }

            if (graze is null)
            {
                Assert.True(at < 0);
                // M1-16e-2 Task 6b: a floored miss (AssertToppleAndPush) raises Topple's VerbFired. M1-17b: Pry's VerbFired
                // closes a miss as Aim's and Lunge's do, only when Pried > 0 or (M1-17e) PriedInterpose; the qualifier
                // loop pins that.
                Assert.DoesNotContain(
                    r.Events,
                    e => e is VerbFired v && v.Verb != VerbIds.Aim && v.Verb != VerbIds.Lunge && v.Verb != VerbIds.Pry
                        && !(floored && v.Verb == VerbIds.Topple));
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
            var fired = Assert.Single(afterMiss.OfType<VerbFired>(), v => v.Verb == MonsterWeapons.GrazeVerb);
            Assert.True(afterMiss.IndexOf(fired) > 1);
            Assert.Equal((MonsterWeapons.GrazeVerb, H, VerbResult.Applied), (fired.Verb, fired.Source, fired.Result));
            Assert.Equal(new[] { F }, fired.Targets.ToArray());
            return;
        }

        Assert.DoesNotContain(r.Events, e => e is VerbFired v && v.Verb == MonsterWeapons.GrazeVerb);
        var roll = primary!.Roll;
        Assert.Equal(t.Parts.ToArray(), roll.Parts.Select(x => x.Part).ToArray());
        Assert.Equal(attack.ExploitDice > 0, exploited);
        if (exploited)
        {
            Assert.Equal(attack.ExploitDice, Assert.Single(r.Events.OfType<ExploitApplied>()).Dice);
        }

        var dealt = r.Events.Skip(at).OfType<DamageDealt>().First(e => e.Target == F);
        Assert.Equal(Damage.Resolve(c.Rules, c.S, F, roll).Total, dealt.Total);

        // The Skewer line (W 7.5 step 12; box 3): on a hit, a line reaching U exists iff resolution fires Skewer on U. It
        // applies iff the same roll is a natural 20 or meets U's AC; then U's DamageRolled has the line's parts and its
        // DamageDealt is Damage.Resolve's total.
        Assert.Equal(skewer is not null, skewered is not null);
        if (skewer is null)
        {
            Assert.DoesNotContain(r.Events, e => e is DamageRolled d && d.Target == U);
            return;
        }

        Assert.Equal(U, skewer.Second);
        Assert.Equal((TurnKeys.Skewer, H), (skewered!.Verb, skewered.Source));
        Assert.Equal(new[] { U }, skewered.Targets.ToArray());
        bool applied = result.Roll.Kept == 20 || result.Total >= Effects.Number(c.Rules, c.S, U, "armourClass");
        Assert.Equal(applied ? VerbResult.Applied : VerbResult.Missed, skewered.Result);
        var second = r.Events.OfType<DamageRolled>().SingleOrDefault(d => d.Target == U);
        if (!applied)
        {
            Assert.Null(second);
            return;
        }

        Assert.NotNull(second);
        Assert.False(second.Roll.Crit);
        Assert.Equal(skewer.Parts.ToArray(), second.Roll.Parts.Select(x => x.Part).ToArray());
        var secondDealt = r.Events.Skip(r.Events.IndexOf(second)).OfType<DamageDealt>().First(e => e.Target == U);
        Assert.Equal(Damage.Resolve(c.Rules, c.S, U, second.Roll).Total, secondDealt.Total);
    }

    // The opt-out (M1-16c-2 Task 15; lead's call 6): the preview's Declinable is the command boundary's; a declined verb
    // shows as a null Verb, with no line and no VerbFired of the weapon's verb.
    private static void AssertDeclinedVerb(Case c, WeaponAttackPreview attack, StepResult r)
    {
        Assert.Equal(WeaponAttack.Declinable(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode), attack.Declinable);
        if (!c.Decline)
        {
            return;
        }

        Assert.True(attack.Declinable);
        Assert.Null(attack.Verb);
        // M1-17d-2: a bash's item is a shield, whose verb is its bash's (Armour.DeclaredVerb reads either).
        string verb = Assert.IsType<string>(Armour.DeclaredVerb(c.Rules.FindItem(attack.Weapon!)!));
        Assert.DoesNotContain(attack.Verbs, v => v.Verb == verb);
        Assert.DoesNotContain(r.Events, e => e is VerbFired v && v.Verb == verb);
    }

    // The Topple and Push lines (M1-16c-2 Task 15; W 7.5 steps 9-10; lead's call 15). The preview assumes F survives step
    // 8; when F died at step 8, or the attack missed and did not floor, resolution raises no Topple save and no forced
    // move. M1-16e-2 Task 6b (lead's calls 3 and 5; owner answer 24; Critic B3): a miss floors when a Topple line exists
    // and WeaponAttack.FloorerQualifies holds on the rolled result with `warded` (any window take, M1-17e Task 5; owner
    // answer 36) and the weapon's toppleMissBy; then the
    // save and Topple's VerbFired are checked as on a hit, and there is no Push and no forced move. Otherwise a Topple
    // line exists iff F makes the save (rolled or auto-failed), on the line's setup, and the save's outcome sets the
    // Topple VerbFired's result (Resisted on a pass, Applied with Prone on a fail); a Push line exists iff Push fires, its
    // landing is ForcedMoved's To, and it is Blocked iff the landing is F's square. M1-16e-2 Task 10: when the Push line
    // has a Drive square and the run goes on, H's one UnitMoved is to that square, before Push's VerbFired, and H ends
    // there; otherwise H does not move. Returns whether the miss floored.
    private static bool AssertToppleAndPush(Case c, WeaponAttackPreview attack, StepResult r, AttackResult result, bool warded)
    {
        var toppleLine = attack.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Topple);
        var pushLine = attack.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Push);
        var rolledSave = r.Events.OfType<SaveRolled>().SingleOrDefault(e => e.Target == F);
        var autoFailed = r.Events.OfType<SaveAutoFailed>().SingleOrDefault(e => e.Unit == F);
        var toppled = r.Events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == VerbIds.Topple);
        var pushed = r.Events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == VerbIds.Push);
        var forced = r.Events.OfType<ForcedMoved>().SingleOrDefault(m => m.Moved == F);
        bool died = r.Events.Any(e => e is UnitDied d && d.Unit == F);
        int margin = attack.Weapon is { } weapon && attack.Verb is { } verb
            ? WeaponAttack.ToppleMissByFor(c.Rules, c.Rules.FindItem(weapon), c.Rules.FindVerb(verb))
            : 0;
        bool floored = !result.Hit && toppleLine is not null && WeaponAttack.FloorerQualifies(result, warded, margin);
        if ((!result.Hit && !floored) || died)
        {
            Assert.Null(rolledSave);
            Assert.Null(autoFailed);
            Assert.Null(toppled);
            Assert.Null(pushed);
            Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
            return false;
        }

        bool saved = rolledSave is not null || autoFailed is not null;
        Assert.Equal(toppleLine is not null, saved);
        if (toppleLine is not null)
        {
            var setup = Assert.NotNull(toppleLine.Setup);
            bool proneApplied = r.Events.Any(e => e is ConditionApplied a && a.Holder == F && a.ConditionId == Conditions.ProneId);
            // M1-17g-1 Task 5 (lead's call 12; Review Focus 1 and 2): an Unbowed line means a failed save (rolled or
            // auto-failed) spends one charge and fires Unbowed, and F is not floored; a passed save spends nothing.
            bool unbowed = attack.Verbs.Any(v => v.Verb == PropertyRules.UnbowedId);
            bool failed;
            if (rolledSave is not null)
            {
                var save = rolledSave.Result;
                Assert.Equal((setup.Target, setup.Mode, setup.Bonus), (save.Target, save.Roll.Mode, save.Total - save.Roll.Kept));
                Assert.Equal(!save.Success && !unbowed, proneApplied);
                failed = !save.Success;
            }
            else
            {
                Assert.Equal(Save.Fortitude, autoFailed!.Save);
                Assert.True(Conditions.AutoFails(c.Rules, c.S, F, Save.Fortitude));
                Assert.Equal(!unbowed, proneApplied);
                failed = true;
            }

            int unbowedSpends = r.Events.OfType<ItemChargeSpent>().Count(e => e.Pool == PropertyRules.UnbowedId);
            int unbowedFired = r.Events.Count(e => e is ArmourVerbFired a && a == new ArmourVerbFired(F, PropertyRules.UnbowedId, Conditions.ProneId));
            Assert.Equal(failed && unbowed ? (1, 1) : (0, 0), (unbowedSpends, unbowedFired));
            if (!failed)
            {
                Assert.DoesNotContain(r.Events, e => e is ArmourVerbFired);
            }

            if (r.State.Ended is null)
            {
                Assert.NotNull(toppled);
                Assert.Equal((H, proneApplied ? VerbResult.Applied : VerbResult.Resisted), (toppled.Source, toppled.Result));
                Assert.Equal(new[] { F }, toppled.Targets.ToArray());
            }
        }
        else
        {
            Assert.Null(toppled);
        }

        if (floored)
        {
            Assert.Null(pushed);
            Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
            return true;
        }

        Assert.Equal(pushLine is not null, forced is not null);
        if (r.State.Ended is null)
        {
            Assert.Equal(pushLine is not null, pushed is not null);
        }

        if (pushLine is null)
        {
            return false;
        }

        var landing = Assert.NotNull(pushLine.Landing);
        Assert.Equal(landing, forced!.To);
        if (pushed is not null)
        {
            bool blocked = landing == c.S.FindUnit(F)!.Pos;
            Assert.Equal((H, blocked ? VerbResult.Blocked : VerbResult.Applied), (pushed.Source, pushed.Result));
            Assert.Equal(new[] { F }, pushed.Targets.ToArray());
        }

        var heroMoved = r.Events.OfType<UnitMoved>().Where(m => m.Unit == H).ToArray();
        if (pushLine.Drive is { } drive && r.State.Ended is null)
        {
            var step = Assert.Single(heroMoved);
            Assert.Equal(new UnitMoved(H, c.S.FindUnit(H)!.Pos, drive), step);
            Assert.Equal(drive, r.State.FindUnit(H)!.Pos);
            Assert.True(r.Events.IndexOf(step) < r.Events.IndexOf(pushed!));
        }
        else
        {
            Assert.Empty(heroMoved);
        }

        return false;
    }

    // The Cleave line (M1-16c-2 Task 15; W 7.5 step 12; owner answer 4): on a hit, a line exists iff resolution declares
    // a Cleave attack, on the line's second target; that attack's roll is the line's setup on the drawn d20, and on a hit
    // its damage is the line's parts. The Cleave VerbFired is Applied iff that roll hits. M1-17e Task 5 (lead's call 7;
    // critic B1): fold-shaped. The line's setup is the second's warded one when ExpectedCleaveFold holds, else its plain
    // one; the Cleave roll is against the warded target iff the Cleave window took a reaction (only when folded), and the
    // take is the first expected candidate whose policy fires on the plain setup and the drawn d20. When F died and was a
    // legal Interposer for the second on the case's state, resolution's Cleave window lacks it while the preview, which
    // assumes the primary alive, counts it: the compare is skipped (carried to M1-25).
    private static void AssertCleave(Case c, TargetPreview t, WeaponAttackPreview attack, StepResult r, bool hit)
    {
        var line = attack.Verbs.SingleOrDefault(v => v.Verb == TurnKeys.Cleave);
        var declared = r.Events.OfType<AttackDeclared>().SingleOrDefault(d => d.Role == AttackRole.Cleave);
        var cleaved = r.Events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == TurnKeys.Cleave);
        if (!hit)
        {
            Assert.Null(declared);
            Assert.Null(cleaved);
            return;
        }

        Assert.Equal(line is not null, declared is not null);
        if (line is null)
        {
            Assert.Null(cleaved);
            return;
        }

        var second = Assert.NotNull(line.Second);
        Assert.Equal((H, second), (declared!.Source, declared.Target));
        if (r.Events.Any(e => e is UnitDied d && d.Unit == F) && Reactions.InterposeOffered(c.Rules, c.S, F, second, H))
        {
            return;
        }

        var setup = Assert.NotNull(line.Setup);
        var candidates = ExpectedCleaveCandidates(c, t, second);
        bool folded = candidates.Count > 0;
        var cleavePlain = folded ? setup with { Target = setup.Target - WeaponAttack.ParryBonus } : setup;
        var rolled = r.Events.OfType<AttackRolled>().Single(a => a.Target == second).Result;
        var cleaveTaken = WindowTaken(r, second);
        Assert.Equal(
            (cleaveTaken is null ? cleavePlain.Target : cleavePlain.Target + WeaponAttack.ParryBonus, setup.Mode, setup.Bonus),
            (rolled.Target, rolled.Roll.Mode, rolled.Total - rolled.Roll.Kept));
        Assert.True(cleaveTaken is null || folded);
        if (folded)
        {
            (UnitId, string)? expectedTake = null;
            foreach (var (by, id) in candidates)
            {
                if (Reactions.GuardFires(PolicyOf(c.Rules, c.S, by, id), cleavePlain, rolled.Roll, WeaponAttack.ParryBonus))
                {
                    expectedTake = (by, id);
                    break;
                }
            }

            (UnitId, string)? actualTake = cleaveTaken is null ? null : (cleaveTaken.Reactor, cleaveTaken.AbilityId);
            Assert.Equal(expectedTake, actualTake);
        }

        Assert.Equal(setup.Mode, declared.RollMode);
        var damage = r.Events.OfType<DamageRolled>().SingleOrDefault(d => d.Target == second);
        Assert.Equal(rolled.Hit, damage is not null);
        if (damage is not null)
        {
            Assert.Equal(line.Parts.ToArray(), damage.Roll.Parts.Select(x => x.Part).ToArray());
            var dealt = r.Events.Skip(r.Events.IndexOf(damage)).OfType<DamageDealt>().First(e => e.Target == second);
            Assert.Equal(Damage.Resolve(c.Rules, c.S, second, damage.Roll).Total, dealt.Total);
        }

        if (r.State.Ended is null)
        {
            Assert.NotNull(cleaved);
            Assert.Equal((H, rolled.Hit ? VerbResult.Applied : VerbResult.Missed), (cleaved.Source, cleaved.Result));
            Assert.Equal(new[] { second }, cleaved.Targets.ToArray());
        }
    }

    // M1-17e Task 5 (lead's call 7): the second's window candidates, in walk order, as the preview folds them on the
    // state the primary's window leaves on a face where the primary hits, judged test-side on the case's state. The
    // primary's first always window line was taken on every such face, so its reactor answers no Cleave window. The
    // second's own Parry (a close Cleave roll, Parry offered, its policy always or ifItChangesOutcome); then, unless the
    // case's role is a reaction (AB 7.3), each Interposer by ascending id: a unit beside the second, of its faction,
    // holding Interpose with its reaction unused and its policy always or ifItChangesOutcome.
    private static List<(UnitId By, string Id)> ExpectedCleaveCandidates(Case c, TargetPreview t, UnitId second)
    {
        var ability = c.Rules.Ability(c.AbilityId);
        var primaryLines = t.Attack!.Verbs.Where(IsWindowLine).ToList();
        UnitId? spent = primaryLines.FirstOrDefault(
            l => PolicyOf(c.Rules, c.S, LineReactor(l, t.Target), l.Verb) == ReactionMode.Always) is { } onHit
            ? LineReactor(onHit, t.Target)
            : null;
        static bool Folds(ReactionMode mode) => mode is ReactionMode.Always or ReactionMode.IfItChangesOutcome;

        var candidates = new List<(UnitId By, string Id)>();
        var cleave = WeaponAttack.Plan(c.Rules, c.S, H, ability, c.Mode, second, role: AttackRole.Cleave);
        if (second != spent && WeaponAttack.IsMeleeRoll(cleave.Source) && Reactions.ParryOffered(c.Rules, c.S, second, H)
            && Folds(PolicyOf(c.Rules, c.S, second, VerbIds.Parry)))
        {
            candidates.Add((second, VerbIds.Parry));
        }

        if (WeaponAttack.IsReaction(WeaponAttack.RoleOf(ability)))
        {
            return candidates;
        }

        var u = c.S.FindUnit(second)!;
        foreach (var v in c.S.Units)
        {
            if (v.Id != second && v.Id != spent && v.Faction == u.Faction && GridPos.Distance(v.Pos, u.Pos) == 1
                && v.Abilities.Contains(InterposeTests.Interpose) && !v.Budget.ReactionUsed
                && Folds(PolicyOf(c.Rules, c.S, v.Id, InterposeTests.Interpose)))
            {
                candidates.Add((v.Id, InterposeTests.Interpose));
            }
        }

        return candidates;
    }

    private static bool ExpectedCleaveFold(Case c, TargetPreview t, UnitId second) => ExpectedCleaveCandidates(c, t, second).Count > 0;

    private const string Handaxe = "item.weapon.handaxe";
    private const string OffHandId = "act.offhand";

    private static readonly string[] LightPair = [Dagger, Handaxe];

    public static TheoryData<string, string, int, AttackMode> OffHandCases()
    {
        var data = new TheoryData<string, string, int, AttackMode>();
        foreach (var main in LightPair)
        {
            foreach (var off in LightPair)
            {
                for (int seed = 0; seed < 10; seed++)
                {
                    data.Add(main, off, seed, AttackMode.Melee);
                    data.Add(main, off, seed, AttackMode.Throw);
                }
            }
        }

        return data;
    }

    // Box 3 for the off-hand attack (M1-16c-2 Task 15; W 11.3; Review Focus 1 and 6): a level 1 hero (1) at (0,1) with a
    // light main and a light off hand, Strength and Dexterity 0 to 3, keen, shaky, both or neither; the tough foe F (2)
    // at (1,1) at AC 6 to 22. In a fight on the hero's turn, the main-hand melee Attack-action attack on F unlocks the
    // off hand; then the off-hand attack's preview, melee or thrown, equals its resolution: the setup is the drawn roll's,
    // the chance and expected damage are brute force's, and on a hit the parts are the rolled ones. Its cost is
    // AbilityCostPaid.Charged: nothing under Nick (a dagger off hand, in the Attack action that unlocked it), else the
    // bonus action, which the budget then shows spent.
    [Theory]
    [MemberData(nameof(OffHandCases))]
    public void OffHand_preview_equals_resolution(string main, string off, int seed, AttackMode mode)
    {
        int fixedSeed = (Array.IndexOf(LightPair, main) * 1000) + (Array.IndexOf(LightPair, off) * 100) + ((int)mode * 10) + seed;
        var rng = new Random(fixedSeed);
        int str = rng.Next(4);
        int dex = rng.Next(4);
        int rollMode = rng.Next(4);
        int ac = 6 + rng.Next(17);

        var s = GameState.Create(Open, [Hero(1, 0, 1, str, dex), ToughFoe(2, 1, 1)], (ulong)fixedSeed + 1);
        s = Arm(Base, s, H, main, off);
        s = rollMode is 1 or 3 ? Give(s, H, KeenId) : s;
        s = rollMode is 2 or 3 ? Give(s, H, ShakyId) : s;
        s = InFight(WithAc(s, F, ac), H, F);
        var opened = Engine.Apply(s, Command(H, F), Base);
        Assert.True(opened.Ok, opened.Error.ToString());
        s = opened.State;
        var before = s.FindUnit(H)!.Budget;
        Assert.Equal((1, 1, false), (before.ActionsUsed, before.LightAttackAction, before.BonusUsed));

        var p = AbilityUse.Preview(Base, s, H, OffHandId, new UnitsTarget([F]), mode);
        var r = Engine.Apply(s, new UseAbilityCommand(H, OffHandId, new UnitsTarget([F]), mode), Base);
        Assert.Equal(CommandError.None, p.Error);
        Assert.True(r.Ok, r.Error.ToString());

        var t = Assert.Single(p.Targets);
        var attack = Assert.IsType<WeaponAttackPreview>(t.Attack);
        var declared = r.Events.OfType<AttackDeclared>().Single(d => d.Target == F);
        Assert.Equal((AttackRole.OffHand, off), (declared.Role, declared.Weapon));
        Assert.Equal((declared.AttackMode, declared.Ability, declared.Weapon), (attack.Kind, attack.Ability, attack.Weapon));
        Assert.Equal(mode == AttackMode.Throw ? AttackKind.Throw : AttackKind.Melee, attack.Kind);

        // The odds: the drawn roll is the preview's setup, and the chance and expected damage are brute force's.
        var setup = Assert.NotNull(t.Setup);
        var result = r.Events.OfType<AttackRolled>().Single(a => a.Target == F).Result;
        Assert.Equal((setup.Target, setup.Mode, setup.Bonus), (result.Target, result.Roll.Mode, result.Total - result.Roll.Kept));
        Assert.Equal(setup.Mode, declared.RollMode);
        Assert.True(OutcomeCount(t) <= MaxOutcomes);
        var (normal, crits, den) = PreviewKit.Faces(t);
        Assert.Equal(PreviewKit.Ratio(normal + crits, den), t.Chance);
        var expected = PreviewKit.Ratio(normal, den).Multiply(PreviewKit.Mean(Base, s, t, false));
        if (crits > 0)
        {
            expected = expected.Add(PreviewKit.Ratio(crits, den).Multiply(PreviewKit.Mean(Base, s, t, true)));
        }

        Assert.Equal(expected, t.ExpectedDamage);

        // The parts: on a hit, the rolled parts are the preview's; on a miss, nothing is rolled on F.
        var rolledDamage = r.Events.OfType<DamageRolled>().SingleOrDefault(d => d.Target == F);
        Assert.Equal(result.Hit, rolledDamage is not null);
        if (rolledDamage is not null)
        {
            Assert.Equal(t.Parts.ToArray(), rolledDamage.Roll.Parts.Select(x => x.Part).ToArray());
        }

        // The cost: nothing under Nick, else the bonus action.
        bool nick = off == Dagger;
        var charged = r.Events.OfType<AbilityCostPaid>().Single(e => e.AbilityId == OffHandId).Charged;
        Assert.Equal(nick ? default : default(TurnBudget) with { BonusUsed = true }, charged);
        var after = r.State.FindUnit(H)!.Budget;
        Assert.Equal((!nick, before.ActionsUsed), (after.BonusUsed, after.ActionsUsed));
    }

    // M1-16e-2 Task 8 (lead's call 16; W 18.4 Paired Throw): the box-3 generator attacks with act.attack only, so this row
    // is Paired Throw's parity evidence. The hero (1) at (0,1) holds a dagger in the main hand and the Paired Throw dagger
    // in the off hand; the tough foe F (2) at (1,1). After the main-hand melee attack unlocks Nick, the off-hand throw at
    // the adjacent F previews with no RangedInMelee and a normal roll, and its setup is resolution's: the drawn roll's
    // setup and the declared roll mode.
    [Fact]
    public void Paired_Throw_preview_has_no_RangedInMelee()
    {
        var rules = SignatureFixtures.Rules();
        var s = GameState.Create(Open, [Hero(1, 0, 1), ToughFoe(2, 1, 1)], 11);
        s = InFight(Arm(rules, s, H, Dagger, SignatureFixtures.PairedDagger), H, F);
        Assert.False(Weapons.IsStrained(rules, s, H, Weapons.Held(rules, s, H, Hand.Off)!));
        var opened = Engine.Apply(s, Command(H, F), rules);
        Assert.True(opened.Ok, opened.Error.ToString());
        s = opened.State;
        Assert.True(WeaponAttack.NickApplies(rules, s, H));

        var p = AbilityUse.Preview(rules, s, H, OffHandId, new UnitsTarget([F]), AttackMode.Throw);
        var r = Engine.Apply(s, new UseAbilityCommand(H, OffHandId, new UnitsTarget([F]), AttackMode.Throw), rules);
        Assert.Equal(CommandError.None, p.Error);
        Assert.True(r.Ok, r.Error.ToString());

        var t = Assert.Single(p.Targets);
        var attack = Assert.IsType<WeaponAttackPreview>(t.Attack);
        Assert.Equal((AttackKind.Throw, SignatureFixtures.PairedDagger, false), (attack.Kind, attack.Weapon, attack.RangedInMelee));
        var declared = r.Events.OfType<AttackDeclared>().Single(d => d.Target == F);
        Assert.Equal((AttackRole.OffHand, AttackKind.Throw), (declared.Role, declared.AttackMode));
        var setup = Assert.NotNull(t.Setup);
        var result = r.Events.OfType<AttackRolled>().Single(a => a.Target == F).Result;
        Assert.Equal((setup.Target, setup.Mode, setup.Bonus), (result.Target, result.Roll.Mode, result.Total - result.Roll.Kept));
        Assert.Equal(setup.Mode, declared.RollMode);
        Assert.Equal(RollMode.Normal, declared.RollMode);
    }

    // M1-16e-2 Task 9 (lead's call 17; owner answer 25): the Short Grip thrust previews with no warning (trained, Strength 1,
    // so neither the Strained nor the untrained reason), no RangedInMelee, kind Melee and the pike's die; its setup is
    // resolution's: the drawn roll's setup and the declared roll mode, at disadvantage. The hero (1) at (0,1), the tough
    // foe F (2) at (1,1).
    [Fact]
    public void Short_Grip_preview_matches()
    {
        var rules = SignatureFixtures.Rules();
        var s = GameState.Create(Open, [Hero(1, 0, 1, str: 1), ToughFoe(2, 1, 1)], 11);
        s = InFight(Arm(rules, s, H, SignatureFixtures.ShortGripPike), H, F);
        Assert.False(Weapons.IsStrained(rules, s, H, Weapons.Held(rules, s, H, Hand.Main)!));

        var p = AbilityUse.Preview(rules, s, H, Attack, new UnitsTarget([F]), AttackMode.Melee);
        var r = Engine.Apply(s, new UseAbilityCommand(H, Attack, new UnitsTarget([F]), AttackMode.Melee), rules);
        Assert.Equal(CommandError.None, p.Error);
        Assert.True(r.Ok, r.Error.ToString());

        var t = Assert.Single(p.Targets);
        var attack = Assert.IsType<WeaponAttackPreview>(t.Attack);
        Assert.Equal((AttackKind.Melee, SignatureFixtures.ShortGripPike, false), (attack.Kind, attack.Weapon, attack.RangedInMelee));
        Assert.Empty(attack.Warnings);
        Assert.Equal((DamageType.Piercing, 1, 10), (t.Parts[0].Type, t.Parts[0].Dice, t.Parts[0].Sides));
        var declared = r.Events.OfType<AttackDeclared>().Single(d => d.Target == F);
        Assert.Equal(AttackKind.Melee, declared.AttackMode);
        var setup = Assert.NotNull(t.Setup);
        var result = r.Events.OfType<AttackRolled>().Single(a => a.Target == F).Result;
        Assert.Equal((setup.Target, setup.Mode, setup.Bonus), (result.Target, result.Roll.Mode, result.Total - result.Roll.Kept));
        Assert.Equal(setup.Mode, declared.RollMode);
        Assert.Equal(RollMode.Disadvantage, declared.RollMode);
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
        int outOfCombat = 0, withExploit = 0, withCrits = 0, withGraze = 0, withSkewer = 0, withTopple = 0, withPush = 0, withAim = 0;
        int withLunge = 0, withCleave = 0, withParry = 0, withLongHaftAt3 = 0, withFarFlight = 0, withConverted = 0;
        int withSettledAim = 0, withQuickLunge = 0, withHeavyPush = 0, withWideCleave = 0, withLongSkewer = 0, withFloorer = 0;
        int withShortGrip = 0, withDrive = 0, withPry = 0, withPryAndParry = 0;
        int withInterpose = 0, withInterposeAfterParry = 0, withPryAndInterposer = 0, withCleaveInterpose = 0;
        int withUnbowed = 0, withAdamant = 0;
        foreach (var (item, mode, seed) in Rows())
        {
            var c = Generate(item, mode, seed);
            var p = c.Preview();
            if (p.Error != CommandError.None)
            {
                continue;
            }

            // M1-16e-1 Task 7: Doorwarden's Pike previewed in melee at distance 3, which only Long Haft reaches.
            withLongHaftAt3 += item == DoorwardensPike && mode == AttackMode.Melee && c.Distance == 3 ? 1 : 0;

            // M1-16e-1 Task 8: Magpie's Knife previewed as a throw past the dagger's thrown range 5, which only Far-flight reaches.
            withFarFlight += item == MagpiesKnife && mode == AttackMode.Throw && c.Distance > 5 ? 1 : 0;

            var t = Assert.Single(p.Targets);

            // M1-16e-1 Task 9: Skullsplitter previewed as a weapon melee attack, every part bludgeoning (its longsword base
            // is slashing; the mode and kind filters leave out the improvised, haft and unarmed sources).
            withConverted += item == Skullsplitter && mode == AttackMode.Melee && t.Attack!.Kind == AttackKind.Melee
                && t.Parts.All(part => part.Type == DamageType.Bludgeoning) ? 1 : 0;

            // M1-16e-1 Task 10: Fowler's Longbow aiming and Courtier's Rapier lunging after 1 square, which only Settled Aim
            // and Quick Lunge allow.
            int moved = c.S.FindUnit(H)!.Budget.SquaresMoved;
            withSettledAim += item == FowlersLongbow && moved == 1 && t.Attack!.Verbs.Any(v => v.Verb == VerbIds.Aim) ? 1 : 0;
            withQuickLunge += item == CourtiersRapier && moved == 1 && t.Attack!.Verbs.Any(v => v.Verb == VerbIds.Lunge) ? 1 : 0;

            // M1-16e-2 Task 3: Gatebreaker's Push line landing 2 squares from F's square, which only Heavy Push gives.
            var fAt = c.S.FindUnit(F)!.Pos;
            withHeavyPush += item == Gatebreaker && t.Attack!.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Push) is { Landing: { } l }
                && Math.Max(Math.Abs(l.X - fAt.X), Math.Abs(l.Y - fAt.Y)) == 2 ? 1 : 0;

            // M1-16e-2 Task 4: a Cleave line whose second target is not beside F's landing, which only Wide Cleave's
            // wielder ring gives.
            withWideCleave += t.Attack!.Verbs.SingleOrDefault(v => v.Verb == TurnKeys.Cleave) is { Second: { } second }
                && GridPos.Distance(c.S.FindUnit(second)!.Pos, CleaveAnchor(c, t)) > 1 ? 1 : 0;

            // M1-16e-2 Task 5: a Skewer line past a party ally, which only Long Skewer's ally skip gives.
            withLongSkewer += c.Ally && t.Attack!.Verbs.Any(v => v.Verb == TurnKeys.Skewer) ? 1 : 0;

            // M1-16e-2 Task 9: the Short Grip pike previewed in melee at distance 1 as a weapon (Melee) attack, which only
            // Short Grip's thrust gives (the haft is Improvised).
            withShortGrip += item == SignatureFixtures.ShortGripPike && mode == AttackMode.Melee && c.Distance == 1
                && t.Attack!.Kind == AttackKind.Melee ? 1 : 0;

            // M1-16e-2 Task 10: a Push line with a Drive square, which only Driving gives.
            withDrive += t.Attack!.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Push) is { Drive: not null } ? 1 : 0;

            var (normal, crits, den) = PreviewKit.Faces(t);

            // M1-16d-1 Task 11: with a folded Parry, Graze reads the plain setup's misses (the Parry line's setup). M1-17e
            // Task 5: the plain setup is the first window line's (Parry's or an Interpose's).
            var parryLine = t.Attack!.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Parry);
            var windowLine = t.Attack.Verbs.FirstOrDefault(IsWindowLine);

            // M1-16e-2 Task 6b: a Bonebreaker Topple line with a near-miss face that floors, which only Floorer gives.
            // M1-17e Task 5: counted on the fold (AbilityUse.NearMissFaces reads its plain setup and its candidates).
            if (item == Bonebreaker && t.Attack!.Verbs.Any(v => v.Verb == VerbIds.Topple))
            {
                int margin = WeaponAttack.ToppleMissByFor(c.Rules, c.Rules.FindItem(Bonebreaker), c.Rules.FindVerb(t.Attack.Verb!));
                var plan = WeaponAttack.Plan(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, F);
                withFloorer += AbilityUse.NearMissFaces(AbilityUse.Fold(c.Rules, c.S, H, F, plan), margin) > 0 ? 1 : 0;
            }
            var (plainNormal, plainCrits, plainDen) = windowLine is null ? (normal, crits, den) : PreviewKit.Faces(t with { Setup = windowLine.Setup });

            // Every verb line against brute force (M1-16c-1). Its parts never roll a crit, so it is checked even when the
            // attack's own parts are past the cap. Each verb has its own arm (M1-16c-2): a line with no arm fails.
            foreach (var line in t.Attack!.Verbs)
            {
                switch (line.Verb)
                {
                    case MonsterWeapons.GrazeVerb:
                        AssertGrazeLine(c.Rules, c.S, t, line, plainNormal, plainCrits, plainDen);
                        withGraze++;
                        break;
                    case VerbIds.Parry:
                        AssertParryLine(c, t, line);
                        withParry++;
                        break;
                    case TurnKeys.Skewer:
                        AssertSkewerLine(c.Rules, c.S, t, line);
                        withSkewer++;
                        break;
                    case VerbIds.Topple:
                        AssertToppleLine(c.Rules, c.S, t, line);
                        withTopple++;
                        break;
                    case VerbIds.Push:
                        AssertPushLine(c, t, line, normal, crits, den);
                        withPush++;
                        break;
                    case VerbIds.Aim:
                        AssertQualifierLine(c, t, line);
                        withAim++;
                        break;
                    case VerbIds.Lunge:
                        AssertQualifierLine(c, t, line);
                        withLunge++;
                        break;
                    case TurnKeys.Cleave:
                    {
                        AssertCleaveLine(c, t, line, normal, crits, den);
                        withCleave++;
                        var cleave = WeaponAttack.Plan(
                            c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, line.Second!.Value, role: AttackRole.Cleave).Setup;
                        withCleaveInterpose += line.Setup == cleave with { Target = cleave.Target + WeaponAttack.ParryBonus } ? 1 : 0;
                        break;
                    }
                    case InterposeTests.Interpose:
                        AssertInterposeLine(c.Rules, c.S, t, line);
                        withInterpose += line.Chance != Rational.Of(0, 1) ? 1 : 0;
                        withInterposeAfterParry += parryLine is not null
                            && t.Attack.Verbs.IndexOf(parryLine) < t.Attack.Verbs.IndexOf(line) ? 1 : 0;
                        break;
                    case VerbIds.Pry:
                        AssertPryLine(c, t, line, parryLine);
                        withPry++;
                        withPryAndParry += parryLine is null ? 0 : 1;
                        withPryAndInterposer += WeaponAttack.Plan(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, F).PriedInterpose ? 1 : 0;
                        break;
                    case ArmourVerbIds.Supple or PropertyRules.ForewarnedId or PropertyRules.HailguardId:
                        AssertGearLine(c, t, line);
                        break;
                    case PropertyRules.UnbowedId:
                        AssertPreventionLine(c.Rules, c.S, t, line);
                        withUnbowed++;
                        break;
                    case PropertyRules.AdamantId:
                        // M1-17g-2 Task 3 (lead's call 8): the crit guard's line, named by the plan's guard pool.
                        Assert.Equal(
                            line.Verb,
                            WeaponAttack.Plan(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, F, declineVerb: c.Decline).CritGuard?.Pool);
                        AssertCritGuardLine(t, line, crits, den);
                        withAdamant++;
                        break;
                    default:
                        Assert.Fail($"no line check for {line.Verb}");
                        break;
                }
            }

            if (OutcomeCount(t) > MaxOutcomes)
            {
                continue;
            }

            Assert.Equal(PreviewKit.Ratio(normal + crits, den), t.Chance);

            // M1-17g-2 Task 3 (lead's call 8): a crit the plan's guard downgrades counts as a normal hit.
            if (WeaponAttack.Plan(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, F, declineVerb: c.Decline).CritGuard is not null)
            {
                normal += crits;
                crits = 0;
            }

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
        }

        foreach (var mode in Enum.GetValues<AttackMode>())
        {
            Assert.True(exact[(int)mode] >= 1, $"{mode}: no case with at most {MaxOutcomes} outcomes");
        }

        // The opener path (a preview made out of combat) and an Exploit part are among the exact cases; a Graze line, a
        // Skewer line, a Topple line and a Push line are among the checked lines.
        Assert.True(
            outOfCombat >= 1 && withExploit >= 1 && withCrits >= 1 && withGraze >= 1 && withSkewer >= 1 && withTopple >= 1
                && withPush >= 1 && withAim >= 1 && withLunge >= 1 && withCleave >= 1 && withParry >= 1 && withLongHaftAt3 >= 1
                && withFarFlight >= 1 && withConverted >= 1 && withSettledAim >= 1 && withQuickLunge >= 1 && withHeavyPush >= 1
                && withWideCleave >= 1 && withLongSkewer >= 1 && withFloorer >= 1 && withShortGrip >= 1 && withDrive >= 1
                && withPry >= 3 && withPryAndParry >= 2 && withInterpose >= 1 && withInterposeAfterParry >= 1
                && withPryAndInterposer >= 1 && withCleaveInterpose >= 1 && withUnbowed >= 1 && withAdamant >= 1,
            $"{outOfCombat} out of combat, {withExploit} with Exploit, {withCrits} with crits, {withGraze} with Graze, "
            + $"{withSkewer} with Skewer, {withTopple} with Topple, {withPush} with Push, {withAim} with Aim, {withLunge} with Lunge, "
            + $"{withCleave} with Cleave, {withParry} with Parry, {withLongHaftAt3} with Long Haft at 3, "
            + $"{withFarFlight} with Far-flight, {withConverted} with Converted, {withSettledAim} with Settled Aim, "
            + $"{withQuickLunge} with Quick Lunge, {withHeavyPush} with Heavy Push, {withWideCleave} with Wide Cleave, "
            + $"{withLongSkewer} with Long Skewer, {withFloorer} with Floorer, {withShortGrip} with Short Grip, "
            + $"{withDrive} with Drive, {withPry} with Pry, {withPryAndParry} with Pry and Parry, "
            + $"{withInterpose} with Interpose, {withInterposeAfterParry} with Interpose after Parry, "
            + $"{withPryAndInterposer} with Pry and an Interposer, {withCleaveInterpose} with a Cleave Interpose"
            + $", {withUnbowed} with Unbowed, {withAdamant} with Adamant");
    }

    // A Parry line (M1-16d-1 Task 11; lead's call 22) against brute force: verb.parry, no second target, no parts, no
    // expected damage and no landing; its setup the plain one, which t's setup wards by WeaponAttack.ParryBonus; and its
    // chance the count of the faces (or face pairs) of the plain setup on which the policy fires (every face under
    // always; under ifItChangesOutcome those the plain setup hits and the warded one misses), over the face count.
    private static void AssertParryLine(Case c, TargetPreview t, VerbPreview line) => AssertParryLine(c.Rules, c.S, F, t, line);

    private static void AssertParryLine(RulesContext rules, GameState s, UnitId defender, TargetPreview t, VerbPreview line)
    {
        Assert.Equal(VerbIds.Parry, line.Verb);
        Assert.Null(line.Second);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        Assert.Null(line.Landing);
        var plain = Assert.NotNull(line.Setup);
        var warded = t.Setup!.Value;
        Assert.Equal(plain with { Target = plain.Target + WeaponAttack.ParryBonus }, warded);

        var policy = ParryPolicy(rules, s, defender);
        Assert.True(policy is ReactionMode.Always or ReactionMode.IfItChangesOutcome);
        var rolls = Rolls(plain.Mode);
        long fires = rolls.LongCount(roll => policy == ReactionMode.Always
            || (Contests.ResolveAttack(plain, roll).Hit && !Contests.ResolveAttack(warded, roll).Hit));
        Assert.Equal(PreviewKit.Ratio(fires, rolls.Count), line.Chance);
    }

    // An Interpose line (M1-17e Task 5; lead's call 16) against brute force: its Reactor an ally of the target beside it,
    // holding the id; no second target, landing, drive or parts and no expected damage; its setup the first window line's
    // (the plain one); and its chance the count of the faces (or face pairs) on which it is the first window line to fire
    // (Reactions.GuardFires under its reactor's policy), over the face count.
    private static void AssertInterposeLine(RulesContext rules, GameState s, TargetPreview t, VerbPreview line)
    {
        var reactor = s.FindUnit(Assert.NotNull(line.Reactor))!;
        var target = s.FindUnit(t.Target)!;
        Assert.Equal(1, GridPos.Distance(reactor.Pos, target.Pos));
        Assert.Equal(target.Faction, reactor.Faction);
        Assert.Contains(line.Verb, reactor.Abilities);
        Assert.Null(line.Second);
        Assert.Null(line.Landing);
        Assert.Null(line.Drive);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        var windowLines = t.Attack!.Verbs.Where(IsWindowLine).ToList();
        var plain = Assert.NotNull(windowLines[0].Setup);
        Assert.Equal(plain, line.Setup);

        var rolls = Rolls(plain.Mode);
        long first = rolls.LongCount(roll => ReferenceEquals(
            windowLines.FirstOrDefault(l => Reactions.GuardFires(
                PolicyOf(rules, s, LineReactor(l, t.Target), l.Verb), plain, roll, WeaponAttack.ParryBonus)),
            line));
        Assert.Equal(PreviewKit.Ratio(first, rolls.Count), line.Chance);
    }

    // An Aim or Lunge line (M1-16c-2 Task 9): the verb qualified on the paid state, so its chance is 1, with no second
    // target, no parts, no expected damage, no setup and no landing; the case's plan has that verb's bit.
    private static void AssertQualifierLine(Case c, TargetPreview t, VerbPreview line)
    {
        Assert.Null(line.Second);
        Assert.Equal(Rational.Of(1, 1), line.Chance);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        Assert.Null(line.Setup);
        Assert.Null(line.Landing);
        Assert.Same(line, t.Attack!.Verbs[0]);
        var plan = WeaponAttack.Plan(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, t.Target);
        Assert.True(line.Verb == VerbIds.Aim ? plan.Aim : plan.Lunge);
    }

    // A Pry line (M1-17b, lead's call 12): verb.pry, chance 1, no second target, parts, expected damage, landing or drive;
    // its setup the visible-AC one, which the setup the roll meets (the Parry line's plain one, else t's) undercuts by
    // F's shield part; it is the attack's first verb line (one weapon has one verb).
    private static void AssertPryLine(Case c, TargetPreview t, VerbPreview line, VerbPreview? parryLine)
    {
        Assert.Equal(VerbIds.Pry, line.Verb);
        Assert.Null(line.Second);
        Assert.Null(line.Landing);
        Assert.Null(line.Drive);
        Assert.Equal(Rational.Of(1, 1), line.Chance);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        var visible = Assert.NotNull(line.Setup);
        Assert.Equal(Armour.VisibleAC(c.Rules, c.S, F), visible.Target);
        Assert.Equal(visible with { Target = visible.Target - Armour.ShieldPart(c.Rules, c.S, F) }, parryLine?.Setup ?? t.Setup!.Value);
        Assert.Same(line, t.Attack!.Verbs[0]);
    }

    // A gear line (M1-17f-2 Task 6; lead's call 20): the roll-mode cap's one effect, named by its source. Chance 1, no
    // second target, landing, drive or reactor (a non-null Reactor is a window line's), no parts and no expected damage;
    // its setup the plan's at the pre-gear mode, and the case's plan has that gear effect.
    private static void AssertGearLine(Case c, TargetPreview t, VerbPreview line)
    {
        Assert.Equal(Rational.Of(1, 1), line.Chance);
        Assert.Null(line.Second);
        Assert.Null(line.Landing);
        Assert.Null(line.Drive);
        Assert.Null(line.Reactor);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        var plan = WeaponAttack.Plan(c.Rules, c.S, H, c.Rules.Ability(c.AbilityId), c.Mode, t.Target, declineVerb: c.Decline);
        var g = Assert.NotNull(plan.Gear);
        Assert.Equal(g.Id, line.Verb);
        Assert.Equal(plan.Setup with { Mode = g.From }, line.Setup);
    }

    // A Topple line (M1-16c-2) against brute force: verb.topple, no second target, no parts and no expected damage, the
    // setup the target's Fortitude save against the user's abilityDifficulty, and the chance the count of the pairs of
    // an attack face (or face pair) and a save face (or face pair) that fails (every save face under autoFail.fortitude),
    // over the pair count. M1-16e-2 Task 6b (lead's call 15; Critic B3): the attack faces are the plain setup's (the
    // first window line's setup, else t's; M1-17e Task 5); on each, the fold fires when a window line's
    // Reactions.GuardFires holds on the plain setup under its reactor's policy, and the face counts when the attack hits the
    // effective setup (warded when it fired, else plain) or WeaponAttack.FloorerQualifies holds on it with the weapon's
    // toppleMissBy (counted per face, so a face where Parry fires never floors). M1-17g-1 Task 5 (lead's call 12): against
    // a target whose Unbowed would fire (UnbowedCharged) the chance is 0; ToppleRatio is then the Unbowed line's.
    private static void AssertToppleLine(RulesContext rules, GameState s, TargetPreview t, VerbPreview line)
    {
        Assert.Equal(VerbIds.Topple, line.Verb);
        Assert.Null(line.Second);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        Assert.Equal(ToppleSaveOf(rules, s, t.Target), line.Setup);
        Assert.Equal(UnbowedCharged(rules, s, t.Target) ? Rational.Of(0, 1) : ToppleRatio(rules, s, t), line.Chance);
    }

    // The Topple save of `target` against H's abilityDifficulty. M1-17f-2 Task 6: the gear band's Ironwood Vest is hide,
    // whose Sure-Footed saves against Prone with advantage (Armour.SaveAdvantageAgainst, M1-17f-1 lead's call 20), as
    // WeaponAttack.ToppleSave reads it; no earlier case's target wore armour, so this changes no earlier case's save.
    private static ContestSetup ToppleSaveOf(RulesContext rules, GameState s, UnitId target) =>
        Contests.PrepareSave(
            rules, s, target, Save.Fortitude, Effects.Number(rules, s, H, "abilityDifficulty"),
            Armour.SaveAdvantageAgainst(rules, s, target, Conditions.ProneId));

    // The brute-force P(Topple floors t's target) on the case's state, Unbowed aside (M1-17g-1 Task 5: extracted from
    // AssertToppleLine): the pairs of an attack face (or face pair) that hits or floors and a save face (or face pair)
    // that fails (every save face under autoFail.fortitude), over the pair count.
    private static Rational ToppleRatio(RulesContext rules, GameState s, TargetPreview t)
    {
        var save = ToppleSaveOf(rules, s, t.Target);
        bool autoFails = Conditions.AutoFails(rules, s, t.Target, Save.Fortitude);
        // M1-17e Task 5: the plain setup is the first window line's; a face is warded when any window line fires on it
        // (the first-fire rule makes "any" the window's).
        var windowLines = t.Attack!.Verbs.Where(IsWindowLine).ToList();
        var plain = windowLines.FirstOrDefault()?.Setup ?? t.Setup!.Value;
        var warded = plain with { Target = plain.Target + WeaponAttack.ParryBonus };
        int margin = WeaponAttack.ToppleMissByFor(rules, rules.FindItem(t.Attack.Weapon!), rules.FindVerb(t.Attack.Verb!));
        long both = 0;
        long pairs = 0;
        foreach (var hitRoll in Rolls(plain.Mode))
        {
            bool fires = windowLines.Any(l => Reactions.GuardFires(
                PolicyOf(rules, s, LineReactor(l, t.Target), l.Verb), plain, hitRoll, WeaponAttack.ParryBonus));
            var result = Contests.ResolveAttack(fires ? warded : plain, hitRoll);
            bool attempted = result.Hit || WeaponAttack.FloorerQualifies(result, fires, margin);
            foreach (var saveRoll in Rolls(save.Mode))
            {
                pairs++;
                both += attempted && (autoFails || !Contests.ResolveCheck(save, saveRoll).Success) ? 1 : 0;
            }
        }

        return PreviewKit.Ratio(both, pairs);
    }

    // M1-17g-1 Task 5 (lead's call 12), test-side and independent of Armour.GearPreventionOf: `target` wears an armour record
    // holding prop.unbowed with a charge left, and its Unbowed setting is not never (H, the source, is never a minion).
    private static bool UnbowedCharged(RulesContext rules, GameState s, UnitId target) =>
        Inventory.At(s, new ArmourSlot(target)) is { } armour
        && rules.FindItem(armour.Record) is { } record
        && record.Properties.Contains(PropertyRules.UnbowedId, StringComparer.Ordinal)
        && ItemPools.Current(rules, s, armour, PropertyRules.UnbowedId) >= 1
        && Reactions.Mode(rules, s, target, PropertyRules.UnbowedId) != ReactionMode.Never;

    // A prevention line (M1-17g-1 Task 5; lead's call 12): Unbowed's, right after the Topple line, against a target whose
    // Unbowed would fire. No second target, landing, drive, reactor or setup, no parts and no expected damage; its chance
    // the spend chance, the Topple line's brute force with Unbowed aside (ToppleRatio). Not a gear line (GearIds).
    private static void AssertPreventionLine(RulesContext rules, GameState s, TargetPreview t, VerbPreview line)
    {
        Assert.Equal(PropertyRules.UnbowedId, line.Verb);
        Assert.False(IsGearLine(line));
        Assert.Null(line.Second);
        Assert.Null(line.Landing);
        Assert.Null(line.Drive);
        Assert.Null(line.Reactor);
        Assert.Null(line.Setup);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        Assert.True(UnbowedCharged(rules, s, t.Target));
        Assert.Equal(ToppleRatio(rules, s, t), line.Chance);
        int at = t.Attack!.Verbs.IndexOf(line);
        Assert.True(at >= 1);
        Assert.Equal(VerbIds.Topple, t.Attack.Verbs[at - 1].Verb);
    }

    // A Push line (M1-16c-2 Task 7) against brute force: verb.push, no second target, no parts, no expected damage and no
    // setup; the chance P(hit) of t's setup; the landing the end of the step-10 plan (WeaponAttack.StepTenParts through
    // Resolution.ForcedPlanOf) on the case's state, the target's square when the path is empty; M1-16e-2 Task 10: the
    // Drive WeaponAttack.DriveSquare on the case's state with that landing.
    private static void AssertPushLine(Case c, TargetPreview t, VerbPreview line, long normal, long crits, long den)
    {
        Assert.Equal(VerbIds.Push, line.Verb);
        Assert.Null(line.Second);
        Assert.Empty(line.Parts);
        Assert.Equal(Rational.Of(0, 1), line.ExpectedDamage);
        Assert.Null(line.Setup);
        Assert.Equal(PreviewKit.Ratio(normal + crits, den), line.Chance);

        var ability = c.Rules.Ability(c.AbilityId);
        var plan = WeaponAttack.Plan(c.Rules, c.S, H, ability, c.Mode, t.Target);
        var parts = WeaponAttack.StepTenParts(c.Rules, c.S, H, t.Target, ability, plan);
        var forced = Resolution.ForcedPlanOf(c.Rules, c.S, H, parts, t.Target);
        Assert.NotNull(forced);
        var landing = forced.Path.IsEmpty ? c.S.FindUnit(t.Target)!.Pos : forced.Path[^1];
        Assert.Equal(landing, line.Landing);
        Assert.Equal(WeaponAttack.DriveSquare(c.Rules, c.S, H, t.Target, plan, landing), line.Drive);
    }

    // The anchor of t's Cleave (owner answer 4): the target's step-10 landing on the case's state, or its square.
    private static GridPos CleaveAnchor(Case c, TargetPreview t)
    {
        var ability = c.Rules.Ability(c.AbilityId);
        var plan = WeaponAttack.Plan(c.Rules, c.S, H, ability, c.Mode, t.Target);
        var forced = Resolution.ForcedPlanOf(c.Rules, c.S, H, WeaponAttack.StepTenParts(c.Rules, c.S, H, t.Target, ability, plan), t.Target);
        return forced is { Path.IsEmpty: false } ? forced.Path[^1] : c.S.FindUnit(t.Target)!.Pos;
    }

    // A Cleave line (M1-16c-2 Task 10) against brute force: verb.cleave; its second target the candidate
    // (WeaponAttack.CleaveCandidate) around the target's step-10 landing on the case's state; its setup the Cleave plan's
    // (WeaponAttack.Plan with AttackRole.Cleave), against the second's AC; its parts that plan's one part, the weapon's
    // dice plus min(0, Strength); the chance P(hit) of t's setup times P(hit) of the line's setup; and the expected
    // damage P(hit) of t's setup times the brute-force expected damage of the line's parts on the second, crits included.
    private static void AssertCleaveLine(Case c, TargetPreview t, VerbPreview line, long normal, long crits, long den)
    {
        Assert.Equal(TurnKeys.Cleave, line.Verb);
        var second = Assert.NotNull(line.Second);
        Assert.Null(line.Landing);
        var ability = c.Rules.Ability(c.AbilityId);
        var plan = WeaponAttack.Plan(c.Rules, c.S, H, ability, c.Mode, t.Target);
        Assert.Equal(
            WeaponAttack.CleaveCandidate(c.Rules, c.S, H, ability, t.Target, CleaveAnchor(c, t), plan.Source.Item, plan.Verb), second);

        // M1-17e Task 5 (lead's call 7): the second's setup is folded on the state the primary's window leaves.
        var cleave = WeaponAttack.Plan(c.Rules, c.S, H, ability, c.Mode, second, role: AttackRole.Cleave);
        var setup = Assert.NotNull(line.Setup);
        Assert.Equal(Effects.Number(c.Rules, c.S, second, "armourClass"), cleave.Setup.Target);
        Assert.Equal(
            ExpectedCleaveFold(c, t, second) ? cleave.Setup with { Target = cleave.Setup.Target + WeaponAttack.ParryBonus } : cleave.Setup,
            setup);
        long strength = Effects.Number(c.Rules, c.S, H, StatIds.Number(Ability.Strength));
        var die = plan.Source.Die;
        Assert.Equal(new[] { new DamagePart(plan.Source.Type, die.Count, die.Sides, (int)Math.Min(0, strength)) }, line.Parts.ToArray());

        var u = t with { Target = second, Setup = setup, Parts = line.Parts };
        Assert.True(OutcomeCount(u) <= MaxOutcomes);
        var (normal2, crits2, den2) = PreviewKit.Faces(u);
        var first = PreviewKit.Ratio(normal + crits, den);
        Assert.Equal(first.Multiply(PreviewKit.Ratio(normal2 + crits2, den2)), line.Chance);

        // M1-17g-2 Task 3 (lead's call 8): a guarded second's crit counts as a normal hit, as Preview.CleaveLine folds it.
        if (cleave.CritGuard is not null)
        {
            normal2 += crits2;
            crits2 = 0;
        }

        var expected = PreviewKit.Ratio(normal2, den2).Multiply(PreviewKit.Mean(c.Rules, c.S, u, false));
        if (crits2 > 0)
        {
            expected = expected.Add(PreviewKit.Ratio(crits2, den2).Multiply(PreviewKit.Mean(c.Rules, c.S, u, true)));
        }

        Assert.Equal(first.Multiply(expected), line.ExpectedDamage);
    }

    // Every d20 face, or every face pair under advantage or disadvantage.
    private static List<D20Roll> Rolls(RollMode mode) => mode == RollMode.Normal
        ? Enumerable.Range(1, 20).Select(f => new D20Roll(RollMode.Normal, f, null)).ToList()
        : Enumerable.Range(1, 20).SelectMany(a => Enumerable.Range(1, 20).Select(b => new D20Roll(mode, a, b))).ToList();

    // The P(save fails) of a Fortitude save setup, by brute force.
    private static Rational SaveFails(ContestSetup save)
    {
        var rolls = Rolls(save.Mode);
        return PreviewKit.Ratio(rolls.LongCount(roll => !Contests.ResolveCheck(save, roll).Success), rolls.Count);
    }

    [Fact]
    public void Topple_preview_is_exact()
    {
        // A level 1 mace hero at Strength 2 (1) at (0,1); three foes at AC 15 beside it: M (2) at (1,1), whose Fortitude
        // puts P(save fails) at one half; Weak (5) at (1,0), Fortitude −50 (every save fails); Dull (6) at (1,2), which
        // auto-fails. In a fight on the hero's turn.
        var mid = F;
        var weak = new UnitId(5);
        var dull = new UnitId(6);
        var s = GameState.Create(Open, [Hero(1, 0, 1, 2, 0, 1), Foe(2, 1, 1), Foe(5, 1, 0), Foe(6, 1, 2)], 7);
        s = Arm(Base, s, H, "item.weapon.mace");
        s = WithAc(WithAc(WithAc(s, mid, 15), weak, 15), dull, 15);
        long dc = Effects.Number(Base, s, H, "abilityDifficulty");
        long fortitude = dc - 11 - Effects.Number(Base, s, mid, "fortitude");
        s = fortitude == 0 ? s : Give(s, mid, FortId((int)fortitude));
        s = Give(Give(s, weak, FrailId), dull, FumblingId);
        s = InFight(s, H, mid, weak, dull);

        TargetPreview Target(UnitId unit)
        {
            var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([unit]));
            Assert.Equal(CommandError.None, p.Error);
            var t = Assert.Single(p.Targets);
            Assert.Equal(VerbIds.Topple, t.Attack!.Verb);
            Assert.True(OutcomeCount(t) <= MaxOutcomes);
            return t;
        }

        foreach (var (unit, fails) in new[] { (mid, (Rational?)null), (weak, Rational.Of(1, 1)), (dull, Rational.Of(1, 1)) })
        {
            var t = Target(unit);
            var line = Assert.Single(t.Attack!.Verbs);
            var save = Assert.NotNull(line.Setup);
            Assert.Equal(Contests.PrepareSave(Base, s, unit, Save.Fortitude, dc), save);
            var (normal, crits, den) = PreviewKit.Faces(t);
            var hit = PreviewKit.Ratio(normal + crits, den);
            Assert.NotEqual(Rational.Of(0, 1), hit);

            // The mid target's save is a true coin, so a wrong save setup changes the chance.
            var p = unit == dull ? Rational.Of(1, 1) : SaveFails(save);
            if (fails is null)
            {
                Assert.True(4 * p.P > p.Q && 4 * p.P < 3 * p.Q, $"P(save fails) {p}");
            }
            else
            {
                Assert.Equal(fails, p);
            }

            Assert.Equal(hit.Multiply(p), line.Chance);
            AssertToppleLine(Base, s, t, line);
        }

        // The auto-fail target's save setup alone would pass sometimes: the auto-fail sets its chance.
        Assert.True(Conditions.AutoFails(Base, s, dull, Save.Fortitude));
        Assert.NotEqual(Rational.Of(1, 1), SaveFails(Target(dull).Attack!.Verbs[0].Setup!.Value));
    }

    // M1-16e-2 Task 6b (lead's call 15; owner answer 24): a level 1 Bonebreaker hero at Strength 2 (1) at (0,1) and the
    // foe F (2) at (1,1), at armour class `ac` (or the hero's attack bonus plus `gap`), its Fortitude set so P(save
    // fails) is a true coin, with `prepare` applied before the fight. In a fight on the hero's turn. M1-17e Task 6: with
    // `interposer`, a foe (3) at (2,0), beside F, holds Interpose on ifItChangesOutcome, in the fight.
    private static GameState FloorerScene(
        int? ac = null, int gap = 0, Func<GameState, GameState>? prepare = null, bool interposer = false)
    {
        var i3 = Foe(3, 2, 0);
        i3 = i3 with
        {
            Abilities = [.. i3.Abilities.Append(InterposeTests.Interpose).Order(StringComparer.Ordinal)],
            Reactions = Reactions.With(i3.Reactions, InterposeTests.Interpose, ReactionMode.IfItChangesOutcome),
        };
        var s = GameState.Create(Open, interposer ? [Hero(1, 0, 1, 2, 0, 1), Foe(2, 1, 1), i3] : [Hero(1, 0, 1, 2, 0, 1), Foe(2, 1, 1)], 7);
        s = Arm(Base, s, H, Bonebreaker);
        s = prepare is null ? s : prepare(s);
        long bonus = WeaponAttack.Plan(Base, s, H, Base.Ability(Attack), AttackMode.Melee, F).Setup.Bonus;
        s = WithAc(s, F, ac ?? checked((int)bonus + gap));
        long dc = Effects.Number(Base, s, H, "abilityDifficulty");
        long fortitude = dc - 11 - Effects.Number(Base, s, F, "fortitude");
        s = fortitude == 0 ? s : Give(s, F, FortId((int)fortitude));
        s = interposer ? InFight(s, H, F, X) : InFight(s, H, F);
        Assert.False(Weapons.IsStrained(Base, s, H, Base.FindItem(Bonebreaker)!));
        return s;
    }

    private static TargetPreview FloorerTarget(GameState s)
    {
        var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F]));
        Assert.Equal(CommandError.None, p.Error);
        var t = Assert.Single(p.Targets);
        Assert.Equal(VerbIds.Topple, t.Attack!.Verb);
        Assert.Equal(2, WeaponAttack.ToppleMissByFor(Base, Base.FindItem(Bonebreaker), Base.FindVerb(VerbIds.Topple)));
        return t;
    }

    [Theory]
    [InlineData(12, 9, 2)]
    [InlineData(3, 18, 1)]
    public void Floorer_preview_counts_near_misses_not_natural_1s(int gap, long hits, long near)
    {
        // AC = the attack bonus + gap, a normal roll. Gap 12: faces 12 to 20 hit and faces 10 and 11 miss by 2 and 1. Gap 3:
        // faces 3 to 20 hit, face 2 misses by 1 and face 1, a natural 1, misses by 2 and is not counted (without the
        // natural-1 term the count would be 2).
        var s = FloorerScene(gap: gap);
        var t = FloorerTarget(s);
        var (normal, crits, den) = PreviewKit.Faces(t);
        Assert.Equal(RollMode.Normal, t.Setup!.Value.Mode);
        Assert.Equal((hits, 20L), (normal + crits, den));
        var line = Assert.Single(t.Attack!.Verbs);
        var fails = SaveFails(line.Setup!.Value);
        Assert.True(4 * fails.P > fails.Q && 4 * fails.P < 3 * fails.Q, $"P(save fails) {fails}");
        Assert.Equal(PreviewKit.Ratio(hits + near, 20).Multiply(fails), line.Chance);
        AssertToppleLine(Base, s, t, line);
    }

    public static TheoryData<int, int, int> FloorerRows()
    {
        var data = new TheoryData<int, int, int>();
        for (int rollMode = 0; rollMode < 3; rollMode++)
        {
            for (int parry = 0; parry < 3; parry++)
            {
                for (int interpose = 0; interpose < 2; interpose++)
                {
                    data.Add(rollMode, parry, interpose);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(FloorerRows))]
    public void Floorer_preview_is_exact(int rollMode, int parry, int interpose)
    {
        // The Topple_preview_is_exact scene with Bonebreaker against AC 15: a normal, advantage (Keen) or disadvantage
        // (Shaky) roll; F with no Parry weapon, or a longsword whose Parry is always or ifItChangesOutcome (Review Focus 2:
        // the preview decides Parry per face on the plain setup). M1-17e Task 6 (Review Focus 4): with or without an
        // ifItChangesOutcome Interposer beside F, whose line comes after Parry's (under an always Parry at chance 0, lead's
        // call 12).
        GameState Prepare(GameState s)
        {
            s = rollMode switch { 1 => Give(s, H, KeenId), 2 => Give(s, H, ShakyId), _ => s };
            if (parry == 0)
            {
                return s;
            }

            var policy = parry == 1 ? ReactionMode.Always : ReactionMode.IfItChangesOutcome;
            s = Arm(Base, s, F, Longsword);
            return s with { Units = [.. s.Units.Select(u => u.Id == F ? u with { Reactions = [new ReactionSetting(VerbIds.Parry, policy)] } : u)] };
        }

        var s = FloorerScene(ac: 15, prepare: Prepare, interposer: interpose == 1);
        var t = FloorerTarget(s);
        var parryLine = t.Attack!.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Parry);
        Assert.Equal(parry > 0, parryLine is not null);
        var interposeLine = t.Attack.Verbs.SingleOrDefault(v => v.Verb == InterposeTests.Interpose);
        Assert.Equal(interpose == 1, t.Attack.Verbs.Any(v => v.Verb == InterposeTests.Interpose));
        if (parryLine is not null && interposeLine is not null)
        {
            Assert.True(t.Attack.Verbs.IndexOf(parryLine) < t.Attack.Verbs.IndexOf(interposeLine));
        }

        var plain = t.Attack.Verbs.FirstOrDefault(IsWindowLine)?.Setup ?? t.Setup!.Value;
        Assert.Equal(rollMode switch { 1 => RollMode.Advantage, 2 => RollMode.Disadvantage, _ => RollMode.Normal }, plain.Mode);
        var line = t.Attack.Verbs.Single(v => v.Verb == VerbIds.Topple);
        AssertToppleLine(Base, s, t, line);

        // An always Parry fires on every face, so no face floors; otherwise some near miss does.
        // M1-17e Task 5: counted on the fold.
        long near = AbilityUse.NearMissFaces(
            AbilityUse.Fold(Base, s, H, F, WeaponAttack.Plan(Base, s, H, Base.Ability(Attack), AttackMode.Melee, F)), 2);
        Assert.Equal(parry == 1, near == 0);
    }

    [Fact]
    public void Floorer_is_reached_in_box_3()
    {
        // M1-16e-2 Task 6b: among the generated Bonebreaker cases, one whose attack misses and still raises Topple's
        // VerbFired (a resolved Floorer).
        int floored = 0;
        foreach (var (item, mode, seed) in Rows().Where(x => x.Item == Bonebreaker))
        {
            var r = Generate(item, mode, seed).Resolve();
            if (r.Ok && r.Events.OfType<AttackRolled>().FirstOrDefault(a => a.Target == F) is { Result.Hit: false }
                && r.Events.Any(e => e is VerbFired { Verb: VerbIds.Topple }))
            {
                floored++;
            }
        }

        Assert.True(floored >= 1, $"{floored} floored Bonebreaker cases");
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

    // A Skewer line (M1-16c-1) against brute force: verb.skewer, a second target, the chance the joint count of the faces
    // (or face pairs) of t's setup that hit the primary and whose natural 20 or total meets the second's AC, and the
    // expected damage that chance times the brute-force mean of the line's parts (the weapon's dice, flat 0) on the second,
    // no crit. The brute force stays at or under MaxOutcomes.
    private static void AssertSkewerLine(RulesContext rules, GameState s, TargetPreview t, VerbPreview line)
    {
        Assert.Equal(TurnKeys.Skewer, line.Verb);
        var second = Assert.NotNull(line.Second);
        var part = Assert.Single(line.Parts);
        Assert.Equal(0, part.Flat);
        Assert.True(OutcomeCount(t with { Parts = line.Parts }) <= MaxOutcomes);

        var setup = t.Setup!.Value;
        long ac = Effects.Number(rules, s, second, "armourClass");
        var rolls = setup.Mode == RollMode.Normal
            ? Enumerable.Range(1, 20).Select(f => new D20Roll(RollMode.Normal, f, null)).ToList()
            : Enumerable.Range(1, 20).SelectMany(a => Enumerable.Range(1, 20).Select(b => new D20Roll(setup.Mode, a, b))).ToList();
        long both = rolls.Select(roll => Contests.ResolveAttack(setup, roll))
            .LongCount(x => x.Hit && (x.Roll.Kept == 20 || x.Total >= ac));
        var chance = PreviewKit.Ratio(both, rolls.Count);
        Assert.Equal(chance, line.Chance);
        Assert.Equal(
            chance.Multiply(PreviewKit.Mean(rules, s, t with { Target = second, Parts = line.Parts }, false)), line.ExpectedDamage);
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

    private const string Spear = "item.weapon.spear";

    // A Skewer scene (M1-16c-1; SkewerTests' scenes): the hero (1, Strength 2, Dexterity 3) at `at` (default (0,1)) with
    // `weapon`; the primary F `distance` squares east at AC 10 (or `primary`); the second unit U one square east of it at
    // AC 18 (or `second`), Hidden when asked, or none. In a fight on the hero's turn, U in the order unless `inOrder` is
    // false.
    private static GameState SkewerScene(
        string weapon, int distance = 1, GridMap? map = null, GridPos? at = null, Unit? primary = null, Unit? second = null,
        bool noSecond = false, bool hidden = false, bool inOrder = true)
    {
        var pos = at ?? new GridPos(0, 1);
        var f = primary ?? Foe(2, pos.X + distance, pos.Y);
        var u = noSecond ? null : second ?? Foe(4, f.Pos.X + 1, f.Pos.Y);
        var s = GameState.Create(map ?? Open, u is null ? [Hero(1, pos.X, pos.Y, 2, 3), f] : [Hero(1, pos.X, pos.Y, 2, 3), f, u], 7);
        s = Arm(Base, s, H, weapon);
        s = WithAc(s, F, 10);
        if (u is not null)
        {
            s = WithAc(s, U, 18);
        }

        if (hidden)
        {
            s = Conditions.Insert(Base, s, Conditions.HiddenId, U, new EffectSource(U), ConditionInsert.None).Next;
        }

        return u is not null && inOrder ? InFight(s, H, F, U) : InFight(s, H, F);
    }

    private static GameState WithAc(GameState s, UnitId unit, int ac)
    {
        long delta = ac - Effects.Number(Base, s, unit, "armourClass");
        return delta == 0 ? s : Give(s, unit, AcId((int)delta));
    }

    private static TargetPreview SkewerTarget(GameState s, AttackMode mode)
    {
        var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F]), mode);
        Assert.Equal(CommandError.None, p.Error);
        var t = Assert.Single(p.Targets);
        Assert.Equal(TurnKeys.Skewer, t.Attack!.Verb);
        return t;
    }

    [Theory]
    [InlineData(Spear, AttackMode.Melee, 1)]
    [InlineData(Spear, AttackMode.Throw, 3)]
    [InlineData(LightCrossbow, AttackMode.Melee, 4)]
    public void Skewer_preview_is_exact(string weapon, AttackMode mode, int distance)
    {
        var s = SkewerScene(weapon, distance);
        var t = SkewerTarget(s, mode);
        var setup = t.Setup!.Value;
        Assert.Equal(RollMode.Normal, setup.Mode);

        var line = Assert.Single(t.Attack!.Verbs);
        Assert.Equal(TurnKeys.Skewer, line.Verb);
        Assert.Equal(U, line.Second);
        var die = WeaponAttack.Plan(Base, s, H, Base.Ability(Attack), mode, F).Source.Die;
        Assert.Equal(new[] { new DamagePart(DamageType.Piercing, die.Count, die.Sides, 0) }, line.Parts.ToArray());

        // AC 18 is above AC 10, so the primary is hit whenever U is: on 20, and on each face whose total meets 18.
        long need = 18 - setup.Bonus;
        Assert.InRange(need, 2, 20);
        var chance = PreviewKit.Ratio(21 - need, 20);
        Assert.Equal(chance, line.Chance);
        Assert.Equal(chance.Multiply(PreviewKit.Mean(Base, s, t with { Target = U, Parts = line.Parts }, false)), line.ExpectedDamage);
        AssertSkewerLine(Base, s, t, line);

        // Once Skewer is spent this turn, no line shows.
        var use = new TurnKeyUse(TurnKeys.Skewer, s.TurnId);
        var spent = s with { Units = [.. s.Units.Select(x => x.Id == H ? x with { LastUsed = [use] } : x)] };
        Assert.Empty(SkewerTarget(spent, mode).Attack!.Verbs);
    }

    [Fact]
    public void Cleave_preview_is_exact()
    {
        // A level 1 greataxe hero at Strength 2 (1) at (0,1); the target F (2) at (1,1), AC 15; the candidate X (3) at
        // (1,0), AC 12, beside F and in reach. In a fight on the hero's turn.
        var s = GameState.Create(Open, [Hero(1, 0, 1, 2, 0, 1), Foe(2, 1, 1), Foe(3, 1, 0)], 7);
        s = Arm(Base, s, H, "item.weapon.greataxe");
        s = InFight(WithAc(WithAc(s, F, 15), X, 12), H, F, X);

        var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F]));
        Assert.Equal(CommandError.None, p.Error);
        var t = Assert.Single(p.Targets);
        Assert.Equal(TurnKeys.Cleave, t.Attack!.Verb);
        var line = Assert.Single(t.Attack.Verbs);
        Assert.Equal((TurnKeys.Cleave, (UnitId?)X), (line.Verb, line.Second));
        Assert.Equal(new[] { new DamagePart(DamageType.Slashing, 1, 12, 0) }, line.Parts.ToArray());
        var first = t.Setup!.Value;
        var second = line.Setup!.Value;
        Assert.Equal((RollMode.Normal, RollMode.Normal, 12L), (first.Mode, second.Mode, second.Target));

        // The joint brute force (CleaveBrute, lifted from here in M1-17g-2 Task 3); X wears no armour, so no guard.
        Assert.Equal(CleaveBrute(s, first, line, second, guarded: false), (line.Chance, line.ExpectedDamage));
        Assert.NotEqual(Rational.Of(0, 1), line.ExpectedDamage);

        // M1-16d-1 Task 11 (lead's call 22): a second target that parries. X holds a longsword, its Parry on the data
        // default (ifItChangesOutcome), so the Cleave line folds it: its setup is X's AC plus WeaponAttack.ParryBonus, and
        // its chance and expected damage are that warded setup's. The primary (F holds no Parry weapon) is unchanged.
        var parrying = Arm(Base, s, X, Longsword);
        Assert.Equal(ReactionMode.IfItChangesOutcome, Reactions.Mode(Base, parrying, X, VerbIds.Parry));
        var wardedTarget = Assert.Single(AbilityUse.Preview(Base, parrying, H, Attack, new UnitsTarget([F])).Targets);
        Assert.Equal(t.Setup, wardedTarget.Setup);
        var wardedLine = Assert.Single(wardedTarget.Attack!.Verbs);
        Assert.Equal((TurnKeys.Cleave, (UnitId?)X), (wardedLine.Verb, wardedLine.Second));
        Assert.Equal(second with { Target = 12L + WeaponAttack.ParryBonus }, wardedLine.Setup);
        Assert.Equal(line.Parts.ToArray(), wardedLine.Parts.ToArray());
        Assert.Equal(CleaveBrute(parrying, first, wardedLine, wardedLine.Setup!.Value, guarded: false), (wardedLine.Chance, wardedLine.ExpectedDamage));
        Assert.True(wardedLine.Chance.P * line.Chance.Q < line.Chance.P * wardedLine.Chance.Q, $"{wardedLine.Chance} < {line.Chance}");

        // Once Cleave is spent this turn, no line shows.
        var use = new TurnKeyUse(TurnKeys.Cleave, s.TurnId);
        var spent = s with { Units = [.. s.Units.Select(x => x.Id == H ? x with { LastUsed = [use] } : x)] };
        Assert.Empty(Assert.Single(AbilityUse.Preview(Base, spent, H, Attack, new UnitsTarget([F])).Targets).Attack!.Verbs);
    }

    // The joint faces of the primary's d20s (`first`) and the Cleave's (`secondSetup`) and, where both hit, of X's damage
    // (doubled dice on the Cleave's crit). M1-17g-2 Task 3 (lead's call 8): when `guarded`, X's crit guard downgrades the
    // Cleave's crit, so it rolls normal dice and is not a crit.
    private static (Rational Chance, Rational Expected) CleaveBrute(
        GameState state, ContestSetup first, VerbPreview cleaveLine, ContestSetup secondSetup, bool guarded)
    {
        var rolls1 = Rolls(first.Mode);
        var rolls2 = Rolls(secondSetup.Mode);
        var part0 = cleaveLine.Parts[0];
        var normalFaces = PreviewKit.Outcomes(part0.Dice, part0.Sides);
        var critFaces = PreviewKit.Outcomes(2 * part0.Dice, part0.Sides);
        long outcomes = (long)rolls1.Count * rolls2.Count * critFaces.Count;
        Assert.True(outcomes <= MaxOutcomes, $"{outcomes} outcomes");

        long both = 0;
        var sum = Rational.Of(0, 1);
        foreach (var roll1 in rolls1)
        {
            if (!Contests.ResolveAttack(first, roll1).Hit)
            {
                continue;
            }

            foreach (var roll2 in rolls2)
            {
                var hit = Contests.ResolveAttack(secondSetup, roll2);
                if (!hit.Hit)
                {
                    continue;
                }

                both++;
                bool crit = hit.Crit && !guarded;
                var faces = crit ? critFaces : normalFaces;
                long dealt = 0;
                foreach (var face in faces)
                {
                    var part = new PartRoll(part0, face, part0.Flat + face.Sum());
                    dealt += Damage.Resolve(Base, state, X, new DamageRoll([part], crit)).Total;
                }

                sum = sum.Add(PreviewKit.Ratio(dealt, faces.Count));
            }
        }

        long pairs = (long)rolls1.Count * rolls2.Count;
        return (PreviewKit.Ratio(both, pairs), sum.Multiply(PreviewKit.Ratio(1, pairs)));
    }

    [Fact]
    public void Cleave_preview_folds_a_guarded_second()
    {
        // M1-17g-2 Task 3 (lead's call 8; Review Focus 4): Cleave_preview_is_exact's scene with X in the Ironwood Vest (seeded
        // before its AC, so X stays at AC 12) in round 2 (X's Forewarned closed). The Cleave plan on X has a crit guard, so
        // the line's expected damage counts the Cleave's crit as a normal hit; the chance is unchanged. The positive control:
        // the unguarded brute force differs.
        var s = GameState.Create(Open, [Hero(1, 0, 1, 2, 0, 1), Foe(2, 1, 1), Foe(3, 1, 0)], 7);
        s = Arm(Base, s, H, "item.weapon.greataxe");
        s = ItemFixtures.Seed(Base, s, (ForewarnedTests.IronwoodVest, new ArmourSlot(X), 1)).State;
        s = InFight(WithAc(WithAc(s, F, 15), X, 12), H, F, X);
        s = s with { Combat = s.Combat! with { Round = 2 } };

        var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F]));
        Assert.Equal(CommandError.None, p.Error);
        var t = Assert.Single(p.Targets);
        var line = Assert.Single(t.Attack!.Verbs);
        Assert.Equal((TurnKeys.Cleave, (UnitId?)X), (line.Verb, line.Second));
        var second = line.Setup!.Value;
        Assert.Equal((RollMode.Normal, 12L), (second.Mode, second.Target));

        var cleave = WeaponAttack.Plan(Base, s, H, Base.Ability(Attack), AttackMode.Melee, X, role: AttackRole.Cleave);
        Assert.NotNull(cleave.CritGuard);
        Assert.Equal(CleaveBrute(s, t.Setup!.Value, line, second, guarded: true), (line.Chance, line.ExpectedDamage));
        Assert.NotEqual(CleaveBrute(s, t.Setup!.Value, line, second, guarded: false).Expected, line.ExpectedDamage);
    }

    // M1-16e-2 Task 7 (lead's call 8): Binding Parry has no preview line. The hero's preview against F holding Vowkeeper
    // equals its preview against F holding a plain longsword under the same Parry policy: the same warded setup and the
    // same Parry line; no line is a Push and none has a landing. Pin: passes at HEAD (Task 7 changes no preview).
    [Theory]
    [InlineData(ReactionMode.Always)]
    [InlineData(ReactionMode.IfItChangesOutcome)]
    public void A_Binding_Parry_target_previews_as_a_plain_parry(ReactionMode policy)
    {
        TargetPreview Against(string weapon)
        {
            var s = GameState.Create(Open, [Hero(1, 0, 1), Foe(2, 1, 1) with { Reactions = [new ReactionSetting(VerbIds.Parry, policy)] }], 7);
            s = InFight(Arm(Base, Arm(Base, s, H, Longsword), F, weapon), H, F);
            Assert.False(Weapons.IsStrained(Base, s, F, Base.FindItem(weapon)!));
            var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F]));
            Assert.Equal(CommandError.None, p.Error);
            return Assert.Single(p.Targets);
        }

        static object Line(VerbPreview v) => (v.Verb, v.Second, v.Chance, v.Parts.ToArray().Length, v.ExpectedDamage, v.Landing, v.Setup);

        var binding = Against("item.weapon.vowkeeper");
        var plain = Against(Longsword);

        Assert.Equal(plain.Setup, binding.Setup);
        Assert.Equal(plain.Attack!.Verbs.Select(Line), binding.Attack!.Verbs.Select(Line));
        var parryLine = Assert.Single(binding.Attack.Verbs);
        Assert.Equal(VerbIds.Parry, parryLine.Verb);
        var lineSetup = parryLine.Setup!.Value;
        Assert.Equal(binding.Setup, (ContestSetup?)(lineSetup with { Target = lineSetup.Target + WeaponAttack.ParryBonus }));
        Assert.DoesNotContain(binding.Attack.Verbs, v => v.Verb == VerbIds.Push || v.Landing is not null);
    }

    private const string Warhammer = "item.weapon.warhammer";

    // A Push scene (M1-16c-2 Task 7): the level 1 hero (1, Strength 2) at (0,1) with a warhammer; the exposed foe F at
    // (1,1), of `size`; a wall at (2,1) when walled; F already verb-moved this round when marked. In a fight on the
    // hero's turn.
    private static GameState PushScene(
        ulong seed, UnitSize size = UnitSize.Medium, bool walled = false, bool marked = false, string weapon = Warhammer)
    {
        var map = walled
            ? GridMap.Parse(
                ".................",
                "..#..............",
                ".................")
            : Open;
        var s = GameState.Create(map, [Hero(1, 0, 1, 2, 0, 1), Foe(2, 1, 1) with { Size = size }], seed);
        s = Give(Arm(Base, s, H, weapon), F, AbilityFixtures.Exposed);
        s = InFight(s, H, F);
        return marked ? GameState.MarkRound(s, F, RoundKeys.VerbMoved) : s;
    }

    public static TheoryData<string> PushRows => ["plain", "blocked", "Large", "Huge", "marked"];

    // Review Focus 1: the Push line shows iff resolution fires Push, and its landing is where resolution's ForcedMoved
    // ends (the target's square for a blocked push). A Huge target is too large; a marked one drops the verb part.
    [Theory]
    [MemberData(nameof(PushRows))]
    public void Push_preview_lands_where_resolution_does(string row)
    {
        GameState Make(ulong seed) => PushScene(
            seed, row switch { "Large" => UnitSize.Large, "Huge" => UnitSize.Huge, _ => UnitSize.Medium },
            walled: row == "blocked", marked: row == "marked");
        StepResult Hit(GameState x) => Engine.Apply(x, Command(H, F), Base);
        var s = Make(SeedWhere(Make, Hit, PlainHit));

        var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F]));
        Assert.Equal(CommandError.None, p.Error);
        var t = Assert.Single(p.Targets);
        Assert.Equal(VerbIds.Push, t.Attack!.Verb);
        var line = t.Attack.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Push);

        var r = Hit(s);
        Assert.True(PlainHit(r));
        var fired = r.Events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == VerbIds.Push);
        Assert.Equal(row is not ("Huge" or "marked"), line is not null);
        Assert.Equal(line is not null, fired is not null);
        if (line is null)
        {
            Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
            Assert.Equal(new GridPos(1, 1), r.State.FindUnit(F)!.Pos);
            return;
        }

        var moved = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal(row == "blocked" ? new GridPos(1, 1) : new GridPos(2, 1), line.Landing);
        Assert.Equal(line.Landing, moved.To);
        Assert.Equal(line.Landing, r.State.FindUnit(F)!.Pos);
        Assert.Equal(row == "blocked" ? VerbResult.Blocked : VerbResult.Applied, fired!.Result);
    }

    // The Push line's chance is P(hit), by brute force over t's setup (AC 15, so neither 0 nor 1).
    [Theory]
    [InlineData(Warhammer, 1)]
    [InlineData("item.weapon.sling", 4)]
    public void Push_preview_is_exact(string weapon, int distance)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 1, 2, 0, 1), Foe(2, distance, 1)], 7);
        s = InFight(WithAc(Arm(Base, s, H, weapon), F, 15), H, F);
        var p = AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F]));
        Assert.Equal(CommandError.None, p.Error);
        var t = Assert.Single(p.Targets);
        var line = Assert.Single(t.Attack!.Verbs);

        var setup = t.Setup!.Value;
        var rolls = Rolls(setup.Mode);
        var hit = PreviewKit.Ratio(rolls.LongCount(roll => Contests.ResolveAttack(setup, roll).Hit), rolls.Count);
        Assert.NotEqual(Rational.Of(0, 1), hit);
        Assert.NotEqual(Rational.Of(1, 1), hit);
        Assert.Equal(hit, line.Chance);
        Assert.Equal(new GridPos(distance + 1, 1), line.Landing);

        var (normal, crits, den) = PreviewKit.Faces(t);
        AssertPushLine(new Case(Base, s, Attack, AttackMode.Melee, distance, false, false), t, line, normal, crits, den);
    }

    // M1-16e-2 Task 3 (lead's call 10): Gatebreaker's Push line lands 2 squares on, at (3,1), where resolution's
    // ForcedMoved ends.
    [Fact]
    public void Heavy_Push_landing_is_2()
    {
        GameState Make(ulong seed) => PushScene(seed, weapon: Gatebreaker);
        StepResult Hit(GameState x) => Engine.Apply(x, Command(H, F), Base);
        var s = Make(SeedWhere(Make, Hit, PlainHit));
        Assert.False(Weapons.IsStrained(Base, s, H, Base.FindItem(Gatebreaker)!));

        var t = Assert.Single(AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F])).Targets);
        var line = Assert.Single(t.Attack!.Verbs, v => v.Verb == VerbIds.Push);
        Assert.Equal(new GridPos(3, 1), line.Landing);

        var r = Hit(s);
        Assert.True(PlainHit(r));
        Assert.Equal(line.Landing, Assert.Single(r.Events.OfType<ForcedMoved>()).To);
        Assert.Equal(line.Landing, r.State.FindUnit(F)!.Pos);
    }

    // M1-16e-2 Task 10 (lead's call 18): the Driving warhammer's Push line drives into F's square, (1,1), where resolution
    // steps the hero.
    [Fact]
    public void Drive_matches_resolution()
    {
        const string driving = SignatureFixtures.DrivingWarhammer;
        GameState Make(ulong seed) => PushScene(seed, weapon: driving);
        StepResult Hit(GameState x) => Engine.Apply(x, Command(H, F), Base);
        var s = Make(SeedWhere(Make, Hit, PlainHit));
        Assert.False(Weapons.IsStrained(Base, s, H, Base.FindItem(driving)!));

        var t = Assert.Single(AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F])).Targets);
        var line = Assert.Single(t.Attack!.Verbs, v => v.Verb == VerbIds.Push);
        Assert.Equal(new GridPos(2, 1), line.Landing);
        Assert.Equal(new GridPos(1, 1), line.Drive);

        var r = Hit(s);
        Assert.True(PlainHit(r));
        Assert.Equal(line.Drive, r.State.FindUnit(H)!.Pos);
    }

    // M1-16e-2 Task 10 (lead's call 18; Review Focus 3): an OA with the Driving warhammer previews its Push line with no
    // Drive. Pin: passes at HEAD; positive control Drive_matches_resolution.
    [Fact]
    public void Drive_is_null_on_a_reaction()
    {
        const string driving = SignatureFixtures.DrivingWarhammer;
        var rules = SignatureFixtures.RulesWith([AbilityFixtures.Opportunity()]);
        var s = GameState.Create(Open, [Reacting(Hero(1, 1, 1, 2, 0, 1)), ToughFoe(2, 2, 1)], 7);
        s = InFight(Give(Arm(rules, s, H, driving), F, AbilityFixtures.Exposed), F, H);
        Assert.False(Weapons.IsStrained(rules, s, H, rules.FindItem(driving)!));

        var p = AbilityUse.PreviewReaction(rules, s, H, F, AttackRole.Opportunity);
        Assert.Equal(CommandError.None, p.Error);
        var line = Assert.Single(Assert.Single(p.Targets).Attack!.Verbs, v => v.Verb == VerbIds.Push);
        Assert.Equal(new GridPos(3, 1), line.Landing);
        Assert.Null(line.Drive);
    }

    // M1-16e-2 Task 4 (lead's call 11): Wolfcleaver's Cleave line names X at (0,1), beside the wielder at (1,1) only, and
    // resolution cleaves the same unit.
    [Fact]
    public void Preview_names_the_wielder_ring_candidate()
    {
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Hero(1, 1, 1, str: 1), Foe(2, 2, 1), Foe(3, 0, 1)], seed);
            s = Arm(Base, s, H, Wolfcleaver);
            return InFight(s, H, F, X);
        }

        StepResult Hit(GameState x) => Engine.Apply(x, Command(H, F), Base);
        static bool PrimaryHit(StepResult r) => r.Ok && r.Events.OfType<AttackRolled>().First(a => a.Target == F).Result.Hit;
        var s = Make(SeedWhere(Make, Hit, PrimaryHit));
        Assert.False(Weapons.IsStrained(Base, s, H, Base.FindItem(Wolfcleaver)!));

        var t = Assert.Single(AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F])).Targets);
        var line = Assert.Single(t.Attack!.Verbs, v => v.Verb == TurnKeys.Cleave);
        Assert.Equal(X, line.Second);
        var (normal, crits, den) = PreviewKit.Faces(t);
        AssertCleaveLine(new Case(Base, s, Attack, AttackMode.Melee, 1, false, false), t, line, normal, crits, den);

        var r = Hit(s);
        Assert.True(PrimaryHit(r));
        Assert.Equal(X, r.Events.OfType<AttackDeclared>().Single(d => d.Role == AttackRole.Cleave).Target);
    }

    // M1-16e-2 Task 5 (lead's call 12): Corridor Crossbow's Skewer line passes the party ally A at (3,1) and names U at
    // (4,1); resolution skewers the same unit. A plain light crossbow on the same scene shows no line.
    [Fact]
    public void Skewer_preview_names_the_unit_past_the_ally()
    {
        GameState Make(ulong seed, string weapon = CorridorCrossbow)
        {
            var s = GameState.Create(Open, [Hero(1, 0, 1, 2, 3), Foe(2, 2, 1), Hero(5, 3, 1), Foe(4, 4, 1)], seed);
            return InFight(WithAc(WithAc(Arm(Base, s, H, weapon), F, 10), U, 18), H, F, U);
        }

        StepResult Shoot(GameState x) => Engine.Apply(x, Command(H, F), Base);
        ulong seed = SeedWhere(x => Make(x), Shoot, PlainHit);
        var s = Make(seed);
        Assert.False(Weapons.IsStrained(Base, s, H, Base.FindItem(CorridorCrossbow)!));

        var t = SkewerTarget(s, AttackMode.Melee);
        var line = Assert.Single(t.Attack!.Verbs, v => v.Verb == TurnKeys.Skewer);
        Assert.Equal(U, line.Second);
        AssertSkewerLine(Base, s, t, line);
        Assert.DoesNotContain(SkewerTarget(Make(seed, LightCrossbow), AttackMode.Melee).Attack!.Verbs, v => v.Verb == TurnKeys.Skewer);

        var r = Shoot(s);
        Assert.True(PlainHit(r));
        Assert.Equal(new[] { U }, r.Events.OfType<VerbFired>().Single(v => v.Verb == TurnKeys.Skewer).Targets.ToArray());
    }

    // Test 18's preview half (lead's call 15): the record's push moves F from (1,1) to (2,1) at step 10, so Skewer's line
    // runs from (2,1) and reaches U at (3,1). With act.attack the line from (1,1) stops on the empty (2,1).
    [Fact]
    public void Skewer_preview_uses_the_pushed_anchor()
    {
        var plain = Hero(1, 0, 1, 2, 3);
        var hero = plain with { Abilities = [.. plain.Abilities.Append(PushOneId).Order(StringComparer.Ordinal)] };
        var s = GameState.Create(Open, [hero, Foe(2, 1, 1), Foe(4, 3, 1)], 7);
        s = Arm(Base, s, H, Spear);
        s = InFight(WithAc(WithAc(s, F, 10), U, 18), H, F, U);
        Assert.Null(s.UnitAt(new GridPos(2, 1)));

        var pushed = Assert.Single(AbilityUse.Preview(Base, s, H, PushOneId, new UnitsTarget([F])).Targets);
        Assert.Equal(TurnKeys.Skewer, pushed.Attack!.Verb);
        var line = Assert.Single(pushed.Attack.Verbs);
        Assert.Equal(TurnKeys.Skewer, line.Verb);
        Assert.Equal(U, line.Second);
        AssertSkewerLine(Base, s, pushed, line);

        var plainAttack = Assert.Single(AbilityUse.Preview(Base, s, H, Attack, new UnitsTarget([F])).Targets);
        Assert.Empty(plainAttack.Attack!.Verbs);
    }

    public static TheoryData<string> SkewerStops => ["empty", "wall", "edge", "unseen", "ally", "hidden", "non-participant"];

    // Box 3 for Skewer's stop squares (W 7.6; Review Focus 3): each SkewerTests stop scene, with the same preconditions,
    // previews no Skewer line.
    [Theory]
    [MemberData(nameof(SkewerStops))]
    public void A_stopped_Skewer_line_previews_no_line(string stop)
    {
        var walled = GridMap.Parse(
            "..........",
            "..#.......",
            "..........");
        var corner = GridMap.Parse(
            ".#........",
            "..........",
            "..........");
        var edge = new GridPos(Open.Width - 2, 1);
        string weapon = stop == "unseen" ? LightCrossbow : Spear;
        var s = stop switch
        {
            "empty" => SkewerScene(weapon, second: Foe(4, 3, 1)),
            "wall" => SkewerScene(weapon, map: walled, second: Foe(4, 3, 1)),
            "edge" => SkewerScene(weapon, at: edge, noSecond: true),
            "unseen" => SkewerScene(weapon, map: corner, at: new GridPos(0, 0), primary: Foe(2, 2, 1), second: Foe(4, 3, 1)),
            "ally" => SkewerScene(weapon, second: Hero(4, 2, 1)),
            "hidden" => SkewerScene(weapon, hidden: true),
            _ => SkewerScene(weapon, inOrder: false),
        };

        switch (stop)
        {
            case "empty":
                Assert.Null(s.UnitAt(new GridPos(2, 1)));
                break;
            case "wall":
                Assert.False(s.Map.IsWalkable(new GridPos(2, 1)));
                break;
            case "edge":
                Assert.False(s.Map.InBounds(Skewer.NextSquare(edge, new GridPos(edge.X + 1, 1))));
                break;
            case "unseen":
                Assert.Equal(new GridPos(3, 1), Skewer.NextSquare(new GridPos(0, 0), new GridPos(2, 1)));
                Assert.True(Sight.CanSee(s.Map, new GridPos(0, 0), new GridPos(2, 1)));
                Assert.False(Sight.CanSee(s.Map, new GridPos(0, 0), new GridPos(3, 1)));
                break;
            case "ally":
                Assert.Equal(Faction.Party, s.UnitAt(new GridPos(2, 1))!.Faction);
                break;
            case "hidden":
                Assert.True(Conditions.HoldsHidden(s, U));
                break;
            case "non-participant":
                Assert.DoesNotContain(U, s.Combat!.Order);
                break;
        }

        var t = SkewerTarget(s, AttackMode.Melee);
        Assert.DoesNotContain(t.Attack!.Verbs, v => v.Verb == TurnKeys.Skewer);
    }

    [Fact]
    public void The_property_covers_every_kind()
    {
        var ok = new List<(AttackKind Kind, bool Haft)>();
        var outOfRange = new List<AttackKind>();
        bool crit = false, advantage = false, disadvantage = false, exploit = false, untrained = false, strained = false, untrainedShield = false,
            precision = false, opener = false, graze = false, skewerApplied = false, skewerMissed = false, skewerStopped = false;

        // M1-16c-2 Task 15: each built verb's outcomes, and each optional verb declined at least once.
        bool toppleApplied = false, toppleResisted = false, pushApplied = false, pushBlocked = false, cleaveApplied = false,
            cleaveMissed = false, aim = false, lunge = false;

        // M1-16d-1 Task 11: a Parry line generated, and F parrying.
        bool parryLine = false, parried = false;

        // M1-16e-3 Task 10: a Forestroke attack previewed and resolved at advantage.
        int withForestroke = 0;

        // M1-17f-2 Task 6: the gear band's outcomes: a Forewarned line, a Hailguard charge spent, a gear-shut window, a gear
        // effect cancelling an advantage with the window open, and Forewarned outranking a Hailguard that could fire.
        int withForewarned = 0, withHailguard = 0, withGearShut = 0, withGearOpenOnAdvantage = 0, withGearPriority = 0;
        var declined = new List<string>();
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
            untrainedShield |= attack.Kind == AttackKind.Bash && attack.Warnings.Contains(Armour.UntrainedShieldReason);
            strained |= attack.Strained;
            precision |= c.Rules.Weapons.PrecisionEnabled && attack.Kind == AttackKind.Launcher && attack.Ability == Ability.Dexterity;
            opener |= c.OutOfCombat;
            graze |= r.Events.OfType<VerbFired>().Any(v => v.Verb == MonsterWeapons.GrazeVerb);
            var skewer = r.Events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == TurnKeys.Skewer);
            skewerApplied |= skewer is { Result: VerbResult.Applied };
            skewerMissed |= skewer is { Result: VerbResult.Missed };

            // A Skewer weapon's hit with a unit placed behind the target that fires no Skewer: the line stopped.
            bool skewerWeapon = attack.Weapon is "item.weapon.spear" or LightCrossbow;
            bool hit = r.Events.OfType<AttackRolled>().Single(a => a.Target == F).Result.Hit;
            skewerStopped |= skewerWeapon && c.Behind && hit && skewer is null;

            bool Fired(string verb, VerbResult result) => r.Events.Any(e => e is VerbFired v && v.Verb == verb && v.Result == result);
            toppleApplied |= Fired(VerbIds.Topple, VerbResult.Applied);
            toppleResisted |= Fired(VerbIds.Topple, VerbResult.Resisted);
            pushApplied |= Fired(VerbIds.Push, VerbResult.Applied);
            pushBlocked |= Fired(VerbIds.Push, VerbResult.Blocked);
            cleaveApplied |= Fired(TurnKeys.Cleave, VerbResult.Applied);
            cleaveMissed |= Fired(TurnKeys.Cleave, VerbResult.Missed);
            aim |= Fired(VerbIds.Aim, VerbResult.Applied);
            lunge |= Fired(VerbIds.Lunge, VerbResult.Applied);
            parryLine |= attack.Verbs.Any(v => v.Verb == VerbIds.Parry);
            parried |= r.Events.Contains(new ReactionTaken(F, VerbIds.Parry));
            if (source.Instance is { } id
                && ItemPools.Declared(c.Rules, Inventory.Find(c.S, id)!, PropertyRules.ForestrokeId) is not null
                && t.Setup!.Value.Mode == RollMode.Advantage
                && r.Events.OfType<AttackDeclared>().First(d => d.Source == H).RollMode == t.Setup.Value.Mode
                && r.Events.Contains(new ItemChargeSpent(H, id, PropertyRules.ForestrokeId)))
            {
                withForestroke++;
            }

            var gearLine = attack.Verbs.SingleOrDefault(IsGearLine);
            withForewarned += gearLine?.Verb == PropertyRules.ForewarnedId ? 1 : 0;
            withHailguard += HailguardSpends(r.Events) > 0 ? 1 : 0;
            withGearShut += attack.GearShut ? 1 : 0;
            withGearOpenOnAdvantage += gearLine?.Setup is { Mode: RollMode.Advantage } && !attack.GearShut ? 1 : 0;
            withGearPriority += gearLine?.Verb == PropertyRules.ForewarnedId
                && c.S.Items.Any(i => i.Record == HailguardTests.Hailstruck && i.Location.Holder == F) ? 1 : 0;

            if (c.Decline)
            {
                // M1-17d-2: a bash's item is a shield, whose verb is its bash's.
                declined.Add(Armour.DeclaredVerb(c.Rules.FindItem(attack.Weapon!)!)!);
            }
        }

        AttackKind[] seenOk =
            [AttackKind.Melee, AttackKind.Reach, AttackKind.Throw, AttackKind.Launcher, AttackKind.Unarmed, AttackKind.Bash];
        foreach (var kind in seenOk)
        {
            Assert.Contains(ok, o => o.Kind == kind);
        }

        Assert.Contains(ok, o => o.Kind == AttackKind.Improvised && !o.Haft);
        Assert.Contains(ok, o => o.Kind == AttackKind.Improvised && o.Haft);

        AttackKind[] seenOutOfRange =
            [AttackKind.Melee, AttackKind.Reach, AttackKind.Throw, AttackKind.Launcher, AttackKind.Improvised, AttackKind.Unarmed,
                AttackKind.Bash];
        foreach (var kind in seenOutOfRange)
        {
            Assert.Contains(kind, outOfRange);
        }

        Assert.True(
            crit && advantage && disadvantage && exploit && untrained && untrainedShield && strained && precision && opener && graze
                && skewerApplied && skewerMissed && skewerStopped,
            $"crit {crit}, advantage {advantage}, disadvantage {disadvantage}, exploit {exploit}, untrained {untrained}, untrainedShield {untrainedShield}, "
            + $"strained {strained}, precision {precision}, opener {opener}, graze {graze}, skewerApplied {skewerApplied}, "
            + $"skewerMissed {skewerMissed}, skewerStopped {skewerStopped}");
        Assert.True(
            toppleApplied && toppleResisted && pushApplied && pushBlocked && cleaveApplied && cleaveMissed && aim && lunge,
            $"toppleApplied {toppleApplied}, toppleResisted {toppleResisted}, pushApplied {pushApplied}, pushBlocked {pushBlocked}, "
            + $"cleaveApplied {cleaveApplied}, cleaveMissed {cleaveMissed}, aim {aim}, lunge {lunge}");
        Assert.Contains(VerbIds.Topple, declined);
        Assert.Contains(VerbIds.Push, declined);
        Assert.Contains(TurnKeys.Cleave, declined);
        Assert.True(parryLine && parried, $"parryLine {parryLine}, parried {parried}");
        Assert.True(withForestroke >= 1, $"withForestroke {withForestroke}");
        Assert.True(
            withForewarned >= 1 && withHailguard >= 1 && withGearShut >= 1 && withGearOpenOnAdvantage >= 1 && withGearPriority >= 1,
            $"withForewarned {withForewarned}, withHailguard {withHailguard}, withGearShut {withGearShut}, "
            + $"withGearOpenOnAdvantage {withGearOpenOnAdvantage}, withGearPriority {withGearPriority}");

        // M1-16d-1 Task 11: the reaction preview's rows cover AttackRole.Opportunity, each declared and previewed, and
        // every verb that can fire on an OA fires among them (Graze, Exploit, Push, Skewer, Cleave), as does Parry.
        var roles = new List<AttackRole>();
        var fired = new List<string>();
        bool oaParried = false;

        // M1-17f-2 Task 6: Supple on an OA, a gear-shut OA window, and Raise's charged bonus suppressing Supple.
        int oaSupple = 0, oaGearShut = 0, oaRaiseSuppressesGear = 0;

        // M1-17g-2 Task 3: an Adamant line on an OA, and the OA rows whose natural 20 spends it (reported, not asserted: a
        // natural 20 is 1 in 20 a seed).
        int oaAdamant = 0, oaAdamantSpent = 0;
        foreach (var (row, seed) in OaRows())
        {
            var c = GenerateOpportunity(row, seed);
            var oaPreview = AbilityUse.PreviewReaction(c.Rules, c.S, H, M, AttackRole.Opportunity);
            Assert.Equal(CommandError.None, oaPreview.Error);
            var oaAttack = Assert.Single(oaPreview.Targets).Attack!;
            var oaGear = oaAttack.Verbs.SingleOrDefault(IsGearLine);
            oaSupple += oaGear?.Verb == ArmourVerbIds.Supple ? 1 : 0;
            oaGearShut += oaAttack.GearShut ? 1 : 0;
            oaRaiseSuppressesGear += c.S.FindUnit(M)!.Budget.Raised && Armour.WornOf(c.Rules, c.S, c.S.FindUnit(M)!) is not null && oaGear is null ? 1 : 0;
            oaAdamant += oaAttack.Verbs.Any(v => v.Verb == PropertyRules.AdamantId) ? 1 : 0;
            var events = Resolution.Opportunity(c.Rules, c.S, H, Oa, M).Events;
            oaAdamantSpent += events.Any(e => e is ItemChargeSpent sp && sp.Unit == M && sp.Pool == PropertyRules.AdamantId) ? 1 : 0;
            roles.AddRange(events.OfType<AttackDeclared>().Select(d => d.Role));
            fired.AddRange(events.OfType<VerbFired>().Select(v => v.Verb));
            fired.AddRange(events.OfType<ExploitApplied>().Select(_ => TurnKeys.Exploit));
            oaParried |= events.Contains(new ReactionTaken(M, VerbIds.Parry));
        }

        Assert.Contains(AttackRole.Opportunity, roles);
        Assert.All([MonsterWeapons.GrazeVerb, TurnKeys.Exploit, VerbIds.Push, TurnKeys.Skewer, TurnKeys.Cleave], v => Assert.Contains(v, fired));
        Assert.True(oaParried);
        Assert.True(
            oaSupple >= 1 && oaGearShut >= 1 && oaRaiseSuppressesGear >= 1 && oaAdamant >= 1,
            $"oaSupple {oaSupple}, oaGearShut {oaGearShut}, oaRaiseSuppressesGear {oaRaiseSuppressesGear}, oaAdamant {oaAdamant}, "
            + $"oaAdamantSpent {oaAdamantSpent}");

        // M1-16d-2 Task 9: the Receive rows, each previewed with its step's start square and resolved on the same
        // post-step state, hit and miss, a Parry, an Exploit, a kill and a disadvantaged roll among them; every attack H
        // declares is a Receive. No row is a distance-1 (haft) Receive: no legal M1 step reaches one (the Task 4 ruling).
        bool rxHit = false, rxMiss = false, rxParried = false, rxExploit = false, rxKill = false, rxDisadvantage = false;
        int rxDeclared = 0;

        // M1-17f-2 Task 6: Ghost Step on a Receive (its line Supple's, lead's call 6), and a gear-shut Receive window.
        int rxGhostStep = 0, rxGearShut = 0;

        // M1-17g-2 Task 3: an Adamant line on a Receive, and the rows whose natural 20 spends it (reported, not asserted).
        int rxAdamant = 0, rxAdamantSpent = 0;
        foreach (var (row, seed) in RxRows())
        {
            var c = GenerateReceive(row, seed);
            var rxPreview = AbilityUse.PreviewReaction(c.Rules, c.S, H, M, AttackRole.Receive, c.From);
            Assert.Equal(CommandError.None, rxPreview.Error);
            var rxAttack = Assert.Single(rxPreview.Targets).Attack!;
            rxGhostStep += rxAttack.Verbs.Any(v => v.Verb == ArmourVerbIds.Supple) ? 1 : 0;
            rxGearShut += rxAttack.GearShut ? 1 : 0;
            rxAdamant += rxAttack.Verbs.Any(v => v.Verb == PropertyRules.AdamantId) ? 1 : 0;
            var events = Resolution.Receive(c.Rules, c.S, H, M).Events;
            rxAdamantSpent += events.Any(e => e is ItemChargeSpent sp && sp.Unit == M && sp.Pool == PropertyRules.AdamantId) ? 1 : 0;
            var mine = events.OfType<AttackDeclared>().Where(d => d.Source == H).ToList();
            Assert.All(mine, d => Assert.Equal(AttackRole.Receive, d.Role));
            rxDeclared += mine.Count;
            bool hit = events.OfType<AttackRolled>().Single(a => a.Target == M).Result.Hit;
            rxHit |= hit;
            rxMiss |= !hit;
            rxParried |= events.Contains(new ReactionTaken(M, VerbIds.Parry));
            rxExploit |= events.OfType<ExploitApplied>().Any();
            rxKill |= events.Any(e => e is UnitDied d && d.Unit == M);
            rxDisadvantage |= mine.Any(d => d.RollMode == RollMode.Disadvantage);
        }

        Assert.True(rxDeclared > 0);
        Assert.True(
            rxHit && rxMiss && rxParried && rxExploit && rxKill && rxDisadvantage,
            $"rxHit {rxHit}, rxMiss {rxMiss}, rxParried {rxParried}, rxExploit {rxExploit}, rxKill {rxKill}, "
            + $"rxDisadvantage {rxDisadvantage}");
        Assert.True(
            rxGhostStep >= 1 && rxGearShut >= 1 && rxAdamant >= 1,
            $"rxGhostStep {rxGhostStep}, rxGearShut {rxGearShut}, rxAdamant {rxAdamant}, rxAdamantSpent {rxAdamantSpent}");
    }

    // --- M1-16d-1 Task 11: the reaction preview (W 21.2 box 3 for opportunity attacks; lead's calls 10, 16 and 22) ---

    /// <summary>The mover of an opportunity-attack row: id 2, as F.</summary>
    private static readonly UnitId M = new(2);

    private const string Oa = AbilityFixtures.OpportunityAttack;
    private const string MonsterPikeId = "test.monster.pike";
    private const string Pike = "item.weapon.pike";
    private const string DoorwardensPike = "item.weapon.doorwardens_pike";
    private const string MagpiesKnife = "item.weapon.magpies_knife";
    private const string Skullsplitter = "item.weapon.skullsplitter";
    private const string FowlersLongbow = "item.weapon.fowlers_longbow";
    private const string CourtiersRapier = "item.weapon.courtiers_rapier";
    private const string Gatebreaker = "item.weapon.gatebreaker";
    private const string Bonebreaker = "item.weapon.bonebreaker_mace";
    private const string Wolfcleaver = "item.weapon.wolfcleaver";
    private const string CorridorCrossbow = "item.weapon.corridor_crossbow";
    private const string Greatsword = "item.weapon.greatsword";
    private const string Flail = "item.weapon.flail";

    private const int OaSeeds = 8;

    private static readonly ImmutableArray<AbilityDefinition> OaAbilities =
        [AbilityFixtures.Opportunity(), MonsterStrike with { Id = MonsterPikeId }, NaturalBite];

    // The OA rules (Global Constraints, the OA test rules): the fixture leaveZone record, the pike soldier's at-will and a
    // natural bite, with the AC effects; and the same on the haftless pike family.
    private static readonly RulesContext OaBase = RulesWith(OaAbilities, ItemFixtures.Repository([.. EffectRecords(AcEffects)]));

    private static readonly RulesContext OaHaftless = HaftlessPikeRulesWith(
        OaAbilities, ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords(AcEffects)) + "]}"));

    private static readonly GridMap Field = GridMap.Parse(".......", ".......", ".......", ".......");

    /// <summary>
    /// The opportunity-attack rows (M1-16d-1 Task 11; Review Focus 1 and 7): each names the mover's distance and the kind
    /// and weapon the reactor's pick (<see cref="WeaponAttack.OpportunityWeapon"/>) strikes with. The reactor H (1) at
    /// (1,1) holds the fixture OA; the mover M (2), a tough foe, stands at (1 + distance, 1); in a fight on the mover's
    /// turn. The greataxe row places the Cleave candidate X (3) at (2,0); the spear rows the unit U (4) behind M on
    /// Skewer's line. The "parried" rows arm M with a longsword: on the data default (ifItChangesOutcome) for the spear,
    /// always for the greatsword. The monster rows give H a monster profile (owner answer 15). The long haft row (M1-16e-1
    /// Task 7, appended so earlier rows keep their seeds) arms H with Doorwarden's Pike, which reaches M at 3. The four
    /// shield bash rows (M1-17d-2 Task 6, owner answer Q6 (b); appended so earlier rows keep their seeds) arm H with a
    /// shield and no main-hand melee weapon: the plain shield, a sling beside it, the Wicket Shield (Heavy Push), and the
    /// plain shield against a longsword M that parries on the data default. The six gear rows (M1-17f-2 Task 6; appended so
    /// earlier rows keep their seeds; M holds the turn, so its Forewarned is closed): M in plain leather (Supple); the same
    /// with a longsword on always (the window gear-shut); the "dagger exploit" row's Prone M in leather (Advantage to
    /// Normal, so no Exploit); M in Tumbler's Leathers (the line is Supple's, lead's call 6); M in leather holding the
    /// Toll-Taker's Shield, raised (hand-set after the fight; reachable: M raised on its own turn, lead's call 18), so the
    /// charged exclusion suppresses Supple; and the same M against H's flail, whose Pry drops the Raise, so Supple applies.
    /// The Adamant row (M1-17g-2 Task 3; appended so earlier rows keep their seeds; M holds the turn, so its Forewarned is
    /// closed): H's longsword against M in the Ironwood Vest (the Adamant line; a natural 20 downgraded and spent).
    /// </summary>
    private static readonly (string Row, int Distance, AttackKind Kind, string? Weapon)[] OaRowSpecs =
    [
        ("longsword", 1, AttackKind.Melee, Longsword),
        ("pike", 2, AttackKind.Reach, Pike),
        ("pike haft", 1, AttackKind.Improvised, Pike),
        ("haftless pike", 1, AttackKind.Improvised, Pike),
        ("longbow", 1, AttackKind.Improvised, "item.weapon.longbow"),
        ("sling and dagger", 1, AttackKind.Melee, Dagger),
        ("empty hand", 1, AttackKind.Unarmed, null),
        ("dagger exploit", 1, AttackKind.Melee, Dagger),
        ("spear", 1, AttackKind.Melee, Spear),
        ("spear parried", 1, AttackKind.Melee, Spear),
        ("greataxe", 1, AttackKind.Melee, "item.weapon.greataxe"),
        ("greatsword", 1, AttackKind.Melee, Greatsword),
        ("greatsword parried", 1, AttackKind.Melee, Greatsword),
        ("warhammer", 1, AttackKind.Melee, Warhammer),
        ("monster pike", 2, AttackKind.Reach, Pike),
        ("monster pike haft", 1, AttackKind.Improvised, Pike),
        ("monster haftless pike", 1, AttackKind.Unarmed, null),
        ("natural reach 2", 1, AttackKind.Melee, null),
        ("long haft pike", 3, AttackKind.Reach, DoorwardensPike),
        ("shield bash", 1, AttackKind.Bash, ItemFixtures.Shield),
        ("sling and shield", 1, AttackKind.Bash, ItemFixtures.Shield),
        ("wicket shield bash", 1, AttackKind.Bash, "item.shield.wicket_shield"),
        ("shield bash parried", 1, AttackKind.Bash, ItemFixtures.Shield),
        ("supple longsword", 1, AttackKind.Melee, Longsword),
        ("supple parried", 1, AttackKind.Melee, Longsword),
        ("supple exploit", 1, AttackKind.Melee, Dagger),
        ("tumbler supple", 1, AttackKind.Melee, Longsword),
        ("supple raised", 1, AttackKind.Melee, Longsword),
        ("supple raised pry", 1, AttackKind.Melee, Flail),
        ("adamant longsword", 1, AttackKind.Melee, Longsword),
    ];

    public static TheoryData<string, int> OpportunityRows()
    {
        var data = new TheoryData<string, int>();
        foreach (var spec in OaRowSpecs)
        {
            for (int seed = 0; seed < OaSeeds; seed++)
            {
                data.Add(spec.Row, seed);
            }
        }

        return data;
    }

    private static IEnumerable<(string Row, int Seed)> OaRows() =>
        OpportunityRows().Select(row => ((string)row[0], (int)row[1]));

    private sealed record OaCase(RulesContext Rules, GameState S, AttackKind Kind, string? Weapon);

    // The case of (row, seed), from a System.Random seeded with a fixed integer: H's Strength and Dexterity (Strength at
    // least the struck weapon's threshold, so no verb row is Strained), M's AC and the AC of X or U.
    private static OaCase GenerateOpportunity(string row, int seed)
    {
        int index = Array.FindIndex(OaRowSpecs, x => x.Row == row);
        var spec = OaRowSpecs[index];
        int fixedSeed = (index * 100) + seed;
        var rng = new Random(fixedSeed);
        int str = rng.Next(4);
        int dex = rng.Next(4);
        int moverAc = 8 + rng.Next(13);
        int otherAc = 8 + rng.Next(13);

        var rules = row is "haftless pike" or "monster haftless pike" ? OaHaftless : OaBase;
        (string? main, string? off) = row switch
        {
            "longsword" => (Longsword, null),
            "pike" or "pike haft" or "haftless pike" => (Pike, null),
            "longbow" => ("item.weapon.longbow", null),
            "sling and dagger" => ("item.weapon.sling", Dagger),
            "dagger exploit" => (Dagger, null),
            "spear" or "spear parried" => (Spear, null),
            "greataxe" => ("item.weapon.greataxe", null),
            "greatsword" or "greatsword parried" => (Greatsword, null),
            "warhammer" => (Warhammer, (string?)null),
            "long haft pike" => (DoorwardensPike, null),
            "shield bash" or "shield bash parried" => (null, ItemFixtures.Shield),
            "sling and shield" => ("item.weapon.sling", ItemFixtures.Shield),
            "wicket shield bash" => (null, "item.shield.wicket_shield"),
            "supple longsword" or "supple parried" or "tumbler supple" or "supple raised" or "adamant longsword" => (Longsword, null),
            "supple exploit" => (Dagger, null),
            "supple raised pry" => (Flail, null),
            _ => (null, null),
        };
        string? profile = row switch
        {
            "monster pike" or "monster pike haft" or "monster haftless pike" => MonsterPikeId,
            "natural reach 2" => NaturalBite.Id,
            _ => null,
        };

        // A Dexterity dagger against a Prone mover: advantage, so Exploit (M1-17f-2: Supple cancels it on "supple exploit").
        bool exploitRow = row is "dagger exploit" or "supple exploit";
        if (exploitRow)
        {
            (str, dex) = (0, 3);
        }

        string? struck = profile == MonsterPikeId ? Pike : main;
        if (struck is not null && Weapons.Threshold(rules, rules.FindItem(struck)!) is { } threshold)
        {
            str = Math.Max(str, threshold);
        }

        var hero = Hero(1, 1, 1, str, dex);
        var reactor = profile is null
            ? Reacting(hero)
            : hero with { Abilities = [.. hero.Abilities.Append(profile).Append(Oa).Order(StringComparer.Ordinal)] };
        var mover = ToughFoe(2, 1 + spec.Distance, 1);
        var units = new List<Unit> { reactor, mover };
        var order = new List<UnitId> { M, H };
        if (row == "greataxe")
        {
            units.Add(Foe(3, 2, 0));
            order.Add(X);
        }

        bool skewer = row is "spear" or "spear parried";
        if (skewer)
        {
            var behind = Skewer.NextSquare(reactor.Pos, mover.Pos);
            units.Add(Foe(4, behind.X, behind.Y));
            order.Add(U);
        }

        var s = GameState.Create(Field, [.. units], (ulong)fixedSeed + 1);
        s = Arm(rules, s, H, main, off);
        if (row is "spear parried" or "greatsword parried" or "shield bash parried" or "supple parried")
        {
            s = Arm(rules, s, M, Longsword);
        }

        if (row is "greatsword parried" or "supple parried")
        {
            ImmutableArray<ReactionSetting> always = [new ReactionSetting(VerbIds.Parry, ReactionMode.Always)];
            s = s with { Units = [.. s.Units.Select(u => u.Id == M ? u with { Reactions = always } : u)] };
        }

        // M1-17f-2 Task 6: M's body armour and the raised rows' Toll-Taker's Shield, before the AC, so the drawn AC holds.
        string? moverArmour = row switch
        {
            "supple longsword" or "supple parried" or "supple exploit" or "supple raised" or "supple raised pry" => RollModeCapTests.Leather,
            "tumbler supple" => ForewarnedTests.TumblersLeathers,
            "adamant longsword" => ForewarnedTests.IronwoodVest,
            _ => null,
        };
        if (moverArmour is not null)
        {
            s = ItemFixtures.Seed(rules, s, (moverArmour, new ArmourSlot(M), 1)).State;
        }

        bool raised = row is "supple raised" or "supple raised pry";
        if (raised)
        {
            s = Arm(rules, s, M, null, RaiseTests.TollTakers);
        }

        s = WithAc(s, M, moverAc);
        s = row == "greataxe" ? WithAc(s, X, otherAc) : skewer ? WithAc(s, U, otherAc) : s;
        if (exploitRow)
        {
            s = Conditions.Insert(rules, s, Conditions.ProneId, M, new EffectSource(M), ConditionInsert.None).Next;
        }

        s = InFight(s, [.. order]);

        // Hand-set after the fight (17f-1 Global Constraints): M raised on its own turn, which it holds.
        if (raised)
        {
            s = s with { Units = [.. s.Units.Select(u => u.Id == M ? u with { Budget = u.Budget with { Raised = true } } : u)] };
        }

        if (profile is not null)
        {
            var record = profile == MonsterPikeId
                ? new MonsterAttackProfile(H, MonsterPikeId, 0, rules.FindItem(Pike), false, null)
                : new MonsterAttackProfile(H, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 2));
            rules = rules.WithMonsterProfiles([record]);
        }

        return new OaCase(rules, s, spec.Kind, spec.Weapon);
    }

    // W 21.2 box 3 for the opportunity attack (M1-16d-1 Task 11; Global Constraints "preview equals resolution"; Review
    // Focus 1 and 7): the reactor's preview (AbilityUse.PreviewReaction) equals Resolution.Opportunity on the same state,
    // as the engine's walk calls it. The pick: AttackDeclared's kind, ability and weapon are the preview plan's, and the
    // row's. The setup: the rolled target is the warded one when M parried, else the plain one; the Parry line exists
    // whenever M parries, and M parries exactly when its policy fires on the drawn d20. No opt-out (lead's call 10), and no
    // Aim, Lunge or Topple (W 7.2 rule 3). Each verb line exists exactly when resolution fires it: Graze on a miss the plain
    // setup misses too (a miss Parry caused is not grazed, W 7.6); Exploit, Push, Skewer and Cleave on a hit.
    [Theory]
    [MemberData(nameof(OpportunityRows))]
    public void Opportunity_preview_equals_resolution(string row, int seed)
    {
        var c = GenerateOpportunity(row, seed);

        // M1-16d-2 lead's call 27: box 3 shows the attack as if the policy were never, so the property pins it.
        Assert.Equal(OnHitPolicy.Never, c.S.FindUnit(H)!.OffTurnOnHit);
        var p = AbilityUse.PreviewReaction(c.Rules, c.S, H, M, AttackRole.Opportunity);
        var (events, _) = Resolution.Opportunity(c.Rules, c.S, H, Oa, M);

        Assert.Equal(CommandError.None, p.Error);
        Assert.Empty(p.Squares);
        Assert.Equal(new[] { M }, p.Affected.ToArray());
        var t = Assert.Single(p.Targets);
        Assert.Equal((M, ContestKind.Attack), (t.Target, t.Kind));
        var attack = Assert.IsType<WeaponAttackPreview>(t.Attack);
        Assert.False(attack.Declinable);
        Assert.False(attack.Verbs.IsDefault);

        var declared = Assert.Single(events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Opportunity);
        Assert.Equal((H, M), (declared.Source, declared.Target));
        Assert.Equal((declared.AttackMode, declared.Ability, declared.Weapon), (attack.Kind, attack.Ability, attack.Weapon));
        Assert.Equal((c.Kind, c.Weapon), (attack.Kind, attack.Weapon));

        var setup = Assert.NotNull(t.Setup);
        Assert.Equal(setup.Mode, declared.RollMode);
        var result = events.OfType<AttackRolled>().First(a => a.Target == M).Result;
        var parryLine = attack.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Parry);
        bool parried = events.Contains(new ReactionTaken(M, VerbIds.Parry));
        var plain = parryLine?.Setup ?? setup;
        Assert.Equal(parried ? setup.Target : plain.Target, result.Target);
        Assert.Equal(setup.Mode, result.Roll.Mode);
        Assert.Equal(setup.Bonus, result.Total - result.Roll.Kept);
        Assert.Equal(
            parryLine is not null && Reactions.GuardFires(ParryPolicy(c.Rules, c.S, M), plain, result.Roll, WeaponAttack.ParryBonus),
            parried);
        // M1-17f-2 Task 6: a gear-shut window offers no Parry (owner answer OQ2 (b)).
        Assert.Equal(row.EndsWith("parried", StringComparison.Ordinal) && !attack.GearShut, parryLine is not null);
        if (parryLine is not null)
        {
            AssertParryLine(c.Rules, c.S, M, t, parryLine);
        }

        // M1-17f-2 Task 6 (lead's call 20; critique window-preview/F4): the gear parity against the plan resolution builds
        // (gear reads no ReactionUsed, so the unpaid state is enough); a shut window takes nothing; and a "parried" row's M
        // holds a Parry, so a shut row cannot pass with no Parry to suppress.
        var pick = WeaponAttack.OpportunityWeapon(c.Rules, c.S, H, GridPos.Distance(c.S.FindUnit(H)!.Pos, c.S.FindUnit(M)!.Pos))!.Value;
        var plan = WeaponAttack.Plan(c.Rules, c.S, H, Resolution.Surrogate(pick), pick.Mode, M, role: AttackRole.Opportunity);
        AssertGearParity(plan, attack, setup, events);
        AssertCritGuardParity(plan, attack, t, M, result, events);
        if (attack.GearShut)
        {
            Assert.Null(parryLine);
            Assert.DoesNotContain(events, e => e is ReactionTaken { Reactor: var who } && who == M);
        }

        if (row.EndsWith("parried", StringComparison.Ordinal))
        {
            Assert.NotNull(WeaponAttack.GuardVerb(c.Rules, c.S, M, VerbIds.Parry));
        }

        var (normal, crits, den) = PreviewKit.Faces(t);
        Assert.Equal(PreviewKit.Ratio(normal + crits, den), t.Chance);

        string[] off = [VerbIds.Aim, VerbIds.Lunge, VerbIds.Topple];
        Assert.DoesNotContain(attack.Verbs, v => off.Contains(v.Verb));
        Assert.DoesNotContain(events, e => e is VerbFired v && off.Contains(v.Verb));

        var graze = attack.Verbs.SingleOrDefault(v => v.Verb == MonsterWeapons.GrazeVerb);
        var push = attack.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Push);
        var skewer = attack.Verbs.SingleOrDefault(v => v.Verb == TurnKeys.Skewer);
        var cleave = attack.Verbs.SingleOrDefault(v => v.Verb == TurnKeys.Cleave);
        var onM = events.OfType<DamageRolled>().Where(d => d.Target == M).ToList();
        var skewered = events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == TurnKeys.Skewer);
        var cleaved = events.OfType<AttackDeclared>().SingleOrDefault(d => d.Role == AttackRole.Cleave);
        var forced = events.OfType<ForcedMoved>().SingleOrDefault(m => m.Moved == M);
        bool grazed = events.Any(e => e is VerbFired v && v.Verb == MonsterWeapons.GrazeVerb);
        if (!result.Hit)
        {
            bool grazes = graze is not null && !Contests.ResolveAttack(plain, result.Roll).Hit;
            Assert.Equal(grazes, grazed);
            if (grazes)
            {
                Assert.Equal(graze!.Parts.ToArray(), Assert.Single(onM).Roll.Parts.Select(x => x.Part).ToArray());
            }
            else
            {
                Assert.Empty(onM);
            }

            Assert.Null(skewered);
            Assert.Null(cleaved);
            Assert.Null(forced);
            Assert.DoesNotContain(events, e => e is ExploitApplied);
            return;
        }

        Assert.False(grazed);
        Assert.Equal(t.Parts.ToArray(), onM[0].Roll.Parts.Select(x => x.Part).ToArray());
        Assert.Equal(attack.ExploitDice > 0, events.OfType<ExploitApplied>().Any());
        if (!events.Any(e => e is UnitDied d && d.Unit == M))
        {
            Assert.Equal(push is not null, forced is not null);
            if (push is not null)
            {
                Assert.Equal(push.Landing, forced!.To);
            }
        }

        Assert.Equal(skewer is not null, skewered is not null);
        if (skewer is not null)
        {
            Assert.Equal(U, skewer.Second);
            Assert.Equal(new[] { U }, skewered!.Targets.ToArray());
        }

        Assert.Equal(cleave is not null, cleaved is not null);
        if (cleave is not null)
        {
            Assert.Equal(cleaved!.Target, cleave.Second);
            var second = events.OfType<AttackRolled>().Single(a => a.Target == cleaved.Target).Result;
            var cleaveSetup = Assert.NotNull(cleave.Setup);
            Assert.Equal(
                (cleaveSetup.Target, cleaveSetup.Mode, cleaveSetup.Bonus), (second.Target, second.Roll.Mode, second.Total - second.Roll.Kept));
        }
    }

    // Carry-in T10-M1 (Review Focus 6): Graze reads the plain setup on a reaction attack too. A greatsword OA on a
    // longsword mover (Parry on the data default, ifItChangesOutcome) at AC 15: on a roll the plain setup hits and the
    // warded one misses, M parries and the miss is not grazed, while the preview's Graze line counts the plain setup's
    // misses. The control: a plain miss is grazed.
    [Fact]
    public void A_parried_opportunity_miss_is_not_grazed()
    {
        int str = Math.Max(2, Weapons.Threshold(OaBase, OaBase.FindItem(Greatsword)!) ?? 0);
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Field, [Reacting(Hero(1, 1, 1, str)), ToughFoe(2, 2, 1)], seed);
            s = Arm(OaBase, Arm(OaBase, s, H, Greatsword), M, Longsword);
            return InFight(WithAc(s, M, 15), M, H);
        }

        ImmutableArray<GameEvent> Strike(GameState s) => Resolution.Opportunity(OaBase, s, H, Oa, M).Events;
        GameState Find(Func<ImmutableArray<GameEvent>, bool> wanted) =>
            Enumerable.Range(1, 1999).Select(seed => Make((ulong)seed)).First(s => wanted(Strike(s)));

        var preview = Assert.Single(AbilityUse.PreviewReaction(OaBase, Make(1), H, M, AttackRole.Opportunity).Targets);
        var parryLine = Assert.Single(preview.Attack!.Verbs, v => v.Verb == VerbIds.Parry);
        var plain = parryLine.Setup!.Value;
        var grazeLine = Assert.Single(preview.Attack.Verbs, v => v.Verb == MonsterWeapons.GrazeVerb);
        var rolls = Rolls(plain.Mode);
        Assert.Equal(PreviewKit.Ratio(rolls.LongCount(roll => !Contests.ResolveAttack(plain, roll).Hit), rolls.Count), grazeLine.Chance);

        bool ParriedMiss(ImmutableArray<GameEvent> events) =>
            events.Contains(new ReactionTaken(M, VerbIds.Parry)) && !events.OfType<AttackRolled>().Single().Result.Hit;
        var parried = Strike(Find(ParriedMiss));
        Assert.True(Contests.ResolveAttack(plain, parried.OfType<AttackRolled>().Single().Result.Roll).Hit);
        Assert.DoesNotContain(parried, e => e is DamageRolled);
        Assert.DoesNotContain(parried, e => e is VerbFired v && v.Verb == MonsterWeapons.GrazeVerb);

        bool PlainMiss(ImmutableArray<GameEvent> events) =>
            !events.OfType<AttackRolled>().Single().Result.Hit && !events.OfType<ReactionTaken>().Any(r => r.Reactor == M);
        var missed = Strike(Find(PlainMiss));
        Assert.Contains(missed, e => e is VerbFired v && v.Verb == MonsterWeapons.GrazeVerb);
    }

    [Fact]
    public void An_opportunity_preview_is_refused_for_a_downed_reactor_or_out_of_combat()
    {
        GameState Scene(Unit? reactor = null, Unit? mover = null) =>
            Arm(OaBase, GameState.Create(Field, [reactor ?? Reacting(Hero(1, 1, 1, 2)), mover ?? ToughFoe(2, 2, 1)], 7), H, Longsword);

        GameState Fight(Unit? reactor = null, Unit? mover = null) => InFight(Scene(reactor, mover), M, H);

        AbilityPreview Of(GameState s) => AbilityUse.PreviewReaction(OaBase, s, H, M, AttackRole.Opportunity);

        static void Refused(AbilityPreview p, CommandError error)
        {
            Assert.Equal(error, p.Error);
            Assert.Empty(p.Squares);
            Assert.Empty(p.Affected);
            Assert.Empty(p.Targets);
        }

        static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> edit) =>
            s with { Units = [.. s.Units.Select(u => u.Id == id ? edit(u) : u)] };

        static Unit Down(Unit u) => u with { Hp = 0 };

        // Out of combat: NotInCombat, ahead of out-of-zone, a used reaction and a missing record.
        Assert.Null(Scene().Combat);
        Refused(Of(Scene()), CommandError.NotInCombat);
        Refused(Of(Scene(mover: ToughFoe(2, 4, 1))), CommandError.NotInCombat);
        Refused(Of(Edit(Scene(), H, u => u with { Budget = u.Budget with { ReactionUsed = true } })), CommandError.NotInCombat);
        Refused(Of(Scene(reactor: Hero(1, 1, 1, 2))), CommandError.NotInCombat);

        // In a fight, a downed reactor: ReactionOnly, ahead of out-of-zone.
        Refused(Of(Edit(Fight(), H, Down)), CommandError.ReactionOnly);
        Refused(Of(Edit(Fight(mover: ToughFoe(2, 4, 1)), H, Down)), CommandError.ReactionOnly);

        // A downed reactor with no record: NotAReaction (the downed check sits after it).
        Refused(Of(Edit(Fight(reactor: Hero(1, 1, 1, 2)), H, Down)), CommandError.NotAReaction);

        // Controls: the same scenes in a fight with H alive.
        Assert.Equal(CommandError.None, Of(Fight()).Error);
        Refused(Of(Fight(mover: ToughFoe(2, 4, 1))), CommandError.OutOfRange);
        Refused(Of(Fight(reactor: Hero(1, 1, 1, 2))), CommandError.NotAReaction);
    }

    [Fact]
    public void An_opportunity_preview_is_refused_out_of_zone_or_exempt()
    {
        // H (longsword, holding the OA) at (1,1); the mover M at (moverX, 1); in a fight on M's turn.
        GameState Scene(Unit? reactor = null, Unit? mover = null)
        {
            var s = GameState.Create(Field, [reactor ?? Reacting(Hero(1, 1, 1, 2)), mover ?? ToughFoe(2, 2, 1)], 7);
            return InFight(Arm(OaBase, s, H, Longsword), M, H);
        }

        AbilityPreview Of(GameState s) => AbilityUse.PreviewReaction(OaBase, s, H, M, AttackRole.Opportunity);

        static void Refused(AbilityPreview p, CommandError error)
        {
            Assert.Equal(error, p.Error);
            Assert.Empty(p.Squares);
            Assert.Empty(p.Affected);
            Assert.Empty(p.Targets);
        }

        static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> edit) =>
            s with { Units = [.. s.Units.Select(u => u.Id == id ? edit(u) : u)] };

        // The control: in zone, hostile, not exempt, the reaction unused.
        Assert.Equal(CommandError.None, Of(Scene()).Error);

        // Out of zone: a longsword threatens distance 1 only.
        Refused(Of(Scene(mover: ToughFoe(2, 3, 1))), CommandError.OutOfRange);
        Refused(Of(Scene(mover: ToughFoe(2, 4, 1))), CommandError.OutOfRange);

        // Exempt (Disengaged), or not hostile.
        Refused(Of(Edit(Scene(), M, u => u with { Budget = u.Budget with { Disengaged = true } })), CommandError.InvalidTarget);
        Refused(Of(Scene(mover: Hero(2, 2, 1))), CommandError.InvalidTarget);

        // The reactor's reaction used.
        Refused(Of(Edit(Scene(), H, u => u with { Budget = u.Budget with { ReactionUsed = true } })), CommandError.ReactionOnly);

        // No leaveZone record.
        Refused(Of(Scene(reactor: Hero(1, 1, 1, 2))), CommandError.NotAReaction);

        // Only the reaction roles are previewed here (Receive since M1-16d-2: A_Receive_preview_is_refused_when_it_would_not_fire).
        Assert.Throws<ArgumentOutOfRangeException>(() => AbilityUse.PreviewReaction(OaBase, Scene(), H, M, AttackRole.Cleave));
        Assert.Throws<ArgumentOutOfRangeException>(() => AbilityUse.PreviewReaction(OaBase, Scene(), H, M, AttackRole.OffHand));
        Assert.Throws<ArgumentOutOfRangeException>(() => AbilityUse.PreviewReaction(OaBase, Scene(), H, M, AttackRole.Primary));
    }

    // Lead's call 10: a reaction attack offers no opt-out. A warhammer OA previews its Push, not declinable; the control:
    // the same warhammer on H's own turn is declinable.
    [Fact]
    public void A_reaction_preview_offers_no_opt_out()
    {
        int str = Math.Max(2, Weapons.Threshold(OaBase, OaBase.FindItem(Warhammer)!) ?? 0);
        var s = Arm(OaBase, GameState.Create(Field, [Reacting(Hero(1, 1, 1, str)), ToughFoe(2, 2, 1)], 7), H, Warhammer);

        var reaction = Assert.Single(AbilityUse.PreviewReaction(OaBase, InFight(s, M, H), H, M, AttackRole.Opportunity).Targets).Attack!;
        Assert.False(reaction.Declinable);
        Assert.Equal(VerbIds.Push, reaction.Verb);
        Assert.Contains(reaction.Verbs, v => v.Verb == VerbIds.Push);

        var own = Assert.Single(AbilityUse.Preview(OaBase, InFight(s, H, M), H, Attack, new UnitsTarget([M])).Targets).Attack!;
        Assert.True(own.Declinable);
    }

    // M1-16d-2 lead's call 27 (the stated gap): box 3 ignores the off-turn charge. The OA preview is the same whether H's
    // off-turn onHit policy is always or never; the resolution is not: on a hit, always pays TraitCharge inline. The
    // "will spend charge X" line is M1-25's, so nobody folds the charge into the property above.
    [Fact]
    public void A_reaction_preview_ignores_the_off_turn_charge()
    {
        var rules = RulesWith([.. OaAbilities, TraitCharge], ItemFixtures.Repository([.. EffectRecords(AcEffects)]));
        var hero = Reacting(Hero(1, 1, 1, 2));
        hero = hero with { Abilities = [.. hero.Abilities.Append(TraitChargeId).Order(StringComparer.Ordinal)] };
        GameState Make(ulong seed, OnHitPolicy policy) =>
            InFight(Arm(rules, GameState.Create(Field, [hero with { OffTurnOnHit = policy }, ToughFoe(2, 2, 1)], seed), H, Longsword), M, H);

        static string Verbs(WeaponAttackPreview a) => string.Join(
            "; ", a.Verbs.Select(v => $"{v.Verb} {v.Second} {v.Chance} [{string.Join(",", v.Parts)}] {v.ExpectedDamage} {v.Landing} {v.Setup}"));
        TargetPreview Of(GameState s) => Assert.Single(AbilityUse.PreviewReaction(rules, s, H, M, AttackRole.Opportunity).Targets);

        var always = Of(Make(7, OnHitPolicy.Always));
        var never = Of(Make(7, OnHitPolicy.Never));
        Assert.Equal(never.Chance, always.Chance);
        Assert.Equal(never.Parts.ToArray(), always.Parts.ToArray());
        Assert.Equal(never.ExpectedDamage, always.ExpectedDamage);
        Assert.Equal(Verbs(never.Attack!), Verbs(always.Attack!));

        ImmutableArray<GameEvent> Strike(ulong seed, OnHitPolicy policy) =>
            Resolution.Opportunity(rules, WithAc(Make(seed, policy), M, 1), H, Oa, M).Events;
        ulong hit = (ulong)Enumerable.Range(1, 1999)
            .First(seed => Strike((ulong)seed, OnHitPolicy.Never).OfType<AttackRolled>().Single().Result.Hit);

        var paid = Assert.Single(Strike(hit, OnHitPolicy.Always).OfType<AbilityCostPaid>());
        Assert.Equal((H, TraitChargeId), (paid.User, paid.AbilityId));
        Assert.DoesNotContain(Strike(hit, OnHitPolicy.Never), e => e is AbilityCostPaid);
    }

    // --- M1-16d-2 Task 9: box 3 for Receive (lead's calls 19, 25 and 27; owner answers 10, 11, 12 and 16) ---

    private const int RxSeeds = 8;

    // The OA rules on the finesse pike (lead's call 25), with the AC effects WithAc needs, as OaHaftless has them.
    private static readonly RulesContext OaFinesse = FinessePikeRulesWith(
        OaAbilities, ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords(AcEffects)) + "]}"));

    /// <summary>
    /// The Receive rows (M1-16d-2 Task 9; Review Focus 3 and 6): the pike hero H (1) at (1,1); the mover M (2), a tough
    /// foe, steps W from (4,1) (distance 3, outside the pike's zone) to (3,1) (distance 2) on its own turn through
    /// <c>Engine.Step</c> (the step with no reaction stage), so every state is an engine-legal step's. The "parried"
    /// rows arm M with a longsword: always, or the data default (ifItChangesOutcome). The finesse row is lead's call 25's
    /// (a Hidden Dexterity +3 reactor on the finesse pike); the prone row's M crawls; the kill row's M has 1 HP. No row is
    /// a distance-1 (haft) Receive: no legal M1 step reaches one (the Task 4 ruling), so the brief's "pike haft" row is
    /// left to the query-level pins (<c>ReceiversTests</c>, <c>ReceiveWeaponTests</c>,
    /// <see cref="The_Receive_preview_at_1_picks_the_haft"/>). The long haft row (M1-16e-1 Task 7, appended so earlier rows
    /// keep their seeds) arms H with Doorwarden's Pike, and M steps W from (5,1) (distance 4) to (4,1) (distance 3).
    /// The four gear rows (M1-17f-2 Task 6; appended so earlier rows keep their seeds; M steps on its own turn, so its
    /// Forewarned is closed): M in Tumbler's Leathers (Ghost Step, its line Supple's, lead's call 6); the same with a
    /// longsword on always (the window gear-shut); the finesse row's Hidden H against M in Tumbler's (Advantage to Normal,
    /// the window open); and M in plain leather (Supple never applies to a Receive: no gear line). The Adamant row (M1-17g-2
    /// Task 3; appended so earlier rows keep their seeds; M steps on its own turn, so its Forewarned is closed): M in the
    /// Ironwood Vest (the Adamant line; a natural 20 downgraded and spent).
    /// </summary>
    private static readonly (string Row, AttackKind Kind)[] RxRowSpecs =
    [
        ("pike", AttackKind.Reach),
        ("pike always parried", AttackKind.Reach),
        ("pike if-changes parried", AttackKind.Reach),
        ("finesse pike exploit", AttackKind.Reach),
        ("pike prone", AttackKind.Reach),
        ("pike kill", AttackKind.Reach),
        ("long haft pike", AttackKind.Reach),
        ("ghost step pike", AttackKind.Reach),
        ("ghost step always parried", AttackKind.Reach),
        ("ghost step finesse", AttackKind.Reach),
        ("leather pike", AttackKind.Reach),
        ("adamant pike", AttackKind.Reach),
    ];

    public static TheoryData<string, int> ReceiveRows()
    {
        var data = new TheoryData<string, int>();
        foreach (var spec in RxRowSpecs)
        {
            for (int seed = 0; seed < RxSeeds; seed++)
            {
                data.Add(spec.Row, seed);
            }
        }

        return data;
    }

    private static IEnumerable<(string Row, int Seed)> RxRows() =>
        ReceiveRows().Select(row => ((string)row[0], (int)row[1]));

    private sealed record ReceiveCase(RulesContext Rules, GameState S, AttackKind Kind, string? Weapon, GridPos From);

    // The case of (row, seed), from a System.Random seeded with a fixed integer: H's Strength and Dexterity (Strength at
    // least the pike's threshold, so H is never Strained) and M's AC; then M's step. The state is the one after the step.
    private static ReceiveCase GenerateReceive(string row, int seed)
    {
        int index = Array.FindIndex(RxRowSpecs, x => x.Row == row);
        var spec = RxRowSpecs[index];
        int fixedSeed = 5000 + (index * 100) + seed;
        var rng = new Random(fixedSeed);
        int str = rng.Next(4);
        int dex = rng.Next(4);
        int moverAc = 8 + rng.Next(13);

        bool finesse = row is "finesse pike exploit" or "ghost step finesse";
        var rules = finesse ? OaFinesse : OaBase;

        // A Hidden Dexterity reactor on the finesse pike: advantage, so Exploit (lead's call 25).
        if (finesse)
        {
            (str, dex) = (0, 3);
        }

        // M1-16e-1 Task 7: Doorwarden's Pike, whose Long Haft reach 3 Receives M stepping from distance 4 to 3.
        bool longHaft = row == "long haft pike";
        string weapon = longHaft ? DoorwardensPike : Pike;
        if (Weapons.Threshold(rules, rules.FindItem(weapon)!) is { } threshold)
        {
            str = Math.Max(str, threshold);
        }

        var from = new GridPos(longHaft ? 5 : 4, 1);
        var mover = row == "pike kill" ? Foe(2, from.X, from.Y) with { Hp = 1 } : ToughFoe(2, from.X, from.Y);
        var s = GameState.Create(Field, [Hero(1, 1, 1, str, dex), mover], (ulong)fixedSeed + 1);
        s = Arm(rules, s, H, weapon);
        if (row.EndsWith("parried", StringComparison.Ordinal))
        {
            s = Arm(rules, s, M, Longsword);
        }

        if (row is "pike always parried" or "ghost step always parried")
        {
            ImmutableArray<ReactionSetting> always = [new ReactionSetting(VerbIds.Parry, ReactionMode.Always)];
            s = s with { Units = [.. s.Units.Select(u => u.Id == M ? u with { Reactions = always } : u)] };
        }

        // M1-17f-2 Task 6: M's body armour, before the AC, so the drawn AC holds.
        string? moverArmour = row switch
        {
            "ghost step pike" or "ghost step always parried" or "ghost step finesse" => ForewarnedTests.TumblersLeathers,
            "leather pike" => RollModeCapTests.Leather,
            "adamant pike" => ForewarnedTests.IronwoodVest,
            _ => null,
        };
        if (moverArmour is not null)
        {
            s = ItemFixtures.Seed(rules, s, (moverArmour, new ArmourSlot(M), 1)).State;
        }

        s = InFight(WithAc(s, M, moverAc), M, H);
        if (finesse)
        {
            s = Conditions.Insert(rules, s, Conditions.HiddenId, H, new EffectSource(H), ConditionInsert.None).Next;
        }

        if (row == "pike prone")
        {
            s = Conditions.Insert(rules, s, Conditions.ProneId, M, new EffectSource(M), ConditionInsert.None).Next;
        }

        s = Engine.Step(rules, s, new MoveCommand(M, Direction.W)).Next;
        Assert.Equal(new GridPos(from.X - 1, 1), s.FindUnit(M)!.Pos);
        return new ReceiveCase(rules, s, spec.Kind, weapon, from);
    }

    // W 21.2 box 3 for Receive (M1-16d-2 Task 9; Global Constraints "preview equals resolution"; Review Focus 3 and 6):
    // the reactor's preview with the step's start square equals Resolution.Receive on the same post-step state, as the
    // enter walk calls it. The pick: AttackDeclared's kind, ability and weapon are the preview plan's, and the row's (the
    // pike's reach, ReceiveWeapon at 2). The setup: the rolled target is the warded one when M parried; the Parry line
    // exists exactly when M can parry, and M parries exactly when its policy fires (owner answer 11). No opt-out, no Aim,
    // Lunge or Topple, no line for Receive itself, and on a hit the parts and Exploit are the preview's. The reactor's
    // off-turn policy is never (lead's call 27).
    [Theory]
    [MemberData(nameof(ReceiveRows))]
    public void Receive_preview_equals_resolution(string row, int seed)
    {
        var c = GenerateReceive(row, seed);
        Assert.Equal(OnHitPolicy.Never, c.S.FindUnit(H)!.OffTurnOnHit);
        var p = AbilityUse.PreviewReaction(c.Rules, c.S, H, M, AttackRole.Receive, c.From);
        var (events, _) = Resolution.Receive(c.Rules, c.S, H, M);

        Assert.Equal(CommandError.None, p.Error);
        Assert.Empty(p.Squares);
        Assert.Equal(new[] { M }, p.Affected.ToArray());
        var t = Assert.Single(p.Targets);
        Assert.Equal((M, ContestKind.Attack), (t.Target, t.Kind));
        var attack = Assert.IsType<WeaponAttackPreview>(t.Attack);
        Assert.False(attack.Declinable);
        Assert.False(attack.Verbs.IsDefault);

        var declared = Assert.Single(events.OfType<AttackDeclared>());
        Assert.Equal((H, M, AttackRole.Receive), (declared.Source, declared.Target, declared.Role));
        Assert.Equal((declared.AttackMode, declared.Ability, declared.Weapon), (attack.Kind, attack.Ability, attack.Weapon));
        Assert.Equal((c.Kind, c.Weapon), (attack.Kind, attack.Weapon));

        var setup = Assert.NotNull(t.Setup);
        Assert.Equal(setup.Mode, declared.RollMode);
        var result = events.OfType<AttackRolled>().Single(a => a.Target == M).Result;
        var parryLine = attack.Verbs.SingleOrDefault(v => v.Verb == VerbIds.Parry);
        bool parried = events.Contains(new ReactionTaken(M, VerbIds.Parry));
        var plain = parryLine?.Setup ?? setup;
        Assert.Equal(parried ? setup.Target : plain.Target, result.Target);
        Assert.Equal(setup.Mode, result.Roll.Mode);
        Assert.Equal(setup.Bonus, result.Total - result.Roll.Kept);
        Assert.Equal(
            parryLine is not null && Reactions.GuardFires(ParryPolicy(c.Rules, c.S, M), plain, result.Roll, WeaponAttack.ParryBonus),
            parried);
        // M1-17f-2 Task 6: a gear-shut window offers no Parry (owner answer OQ2 (b)).
        Assert.Equal(row.EndsWith("parried", StringComparison.Ordinal) && !attack.GearShut, parryLine is not null);
        if (parryLine is not null)
        {
            AssertParryLine(c.Rules, c.S, M, t, parryLine);
        }

        // M1-17f-2 Task 6 (lead's call 20; critique window-preview/F4): the gear parity against the plan resolution builds
        // (gear reads no ReactionUsed, so the unpaid state is enough); a shut window takes nothing; and a "parried" row's M
        // holds a Parry, so a shut row cannot pass with no Parry to suppress.
        var pick = WeaponAttack.ReceiveWeapon(c.Rules, c.S, H, GridPos.Distance(c.S.FindUnit(H)!.Pos, c.S.FindUnit(M)!.Pos))!.Value;
        var plan = WeaponAttack.Plan(c.Rules, c.S, H, Resolution.Surrogate(pick), pick.Mode, M, role: AttackRole.Receive);
        AssertGearParity(plan, attack, setup, events);
        AssertCritGuardParity(plan, attack, t, M, result, events);
        if (attack.GearShut)
        {
            Assert.Null(parryLine);
            Assert.DoesNotContain(events, e => e is ReactionTaken { Reactor: var who } && who == M);
        }

        if (row.EndsWith("parried", StringComparison.Ordinal))
        {
            Assert.NotNull(WeaponAttack.GuardVerb(c.Rules, c.S, M, VerbIds.Parry));
        }

        var (normal, crits, den) = PreviewKit.Faces(t);
        Assert.Equal(PreviewKit.Ratio(normal + crits, den), t.Chance);

        string[] off = [VerbIds.Aim, VerbIds.Lunge, VerbIds.Topple, VerbIds.Receive];
        Assert.DoesNotContain(attack.Verbs, v => off.Contains(v.Verb));
        Assert.DoesNotContain(events, e => e is VerbFired);

        var onM = events.OfType<DamageRolled>().Where(d => d.Target == M).ToList();
        if (!result.Hit)
        {
            Assert.Empty(onM);
            Assert.DoesNotContain(events, e => e is ExploitApplied);
            return;
        }

        Assert.Equal(t.Parts.ToArray(), onM[0].Roll.Parts.Select(x => x.Part).ToArray());
        Assert.Equal(attack.ExploitDice > 0, events.OfType<ExploitApplied>().Any());
    }

    // Lead's call 19's gate, after the shared head (Task 8), on engine-legal steps: each refusal has empty arrays.
    [Fact]
    public void A_Receive_preview_is_refused_when_it_would_not_fire()
    {
        static void Refused(AbilityPreview p, CommandError error)
        {
            Assert.Equal(error, p.Error);
            Assert.Empty(p.Squares);
            Assert.Empty(p.Affected);
            Assert.Empty(p.Targets);
        }

        static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> edit) =>
            s with { Units = [.. s.Units.Select(u => u.Id == id ? edit(u) : u)] };

        static AbilityPreview Of(ReceiveCase c) => AbilityUse.PreviewReaction(c.Rules, c.S, H, M, AttackRole.Receive, c.From);

        // The control: the plain row is previewed.
        Assert.Equal(CommandError.None, Of(Scene()).Error);

        // OutOfRange: M entered distance 3; a haftless pike's M stepped in to distance 1 (in its zone, its improvised
        // blow; no Receive weapon there); M on a square at distance 2 that H does not see, past a wall corner.
        Refused(Of(Scene(from: new GridPos(5, 1))), CommandError.OutOfRange);
        Refused(Of(Scene(rules: OaHaftless, from: new GridPos(3, 1))), CommandError.OutOfRange);

        // The gate's order: no Receive weapon at the distance is OutOfRange ahead of an exempt mover's InvalidTarget.
        Refused(Of(Scene(rules: OaHaftless, from: new GridPos(3, 1), before: s => Insert(s, Conditions.HiddenId, M, M))), CommandError.OutOfRange);
        var corner = GridMap.Parse(".......", ".......", ".......", "...#...", ".......");
        var unseen = Scene(map: corner, reactorAt: new GridPos(2, 2), from: new GridPos(5, 4));
        Assert.False(Sight.CanSee(corner, new GridPos(2, 2), unseen.S.FindUnit(M)!.Pos));
        Refused(Of(unseen), CommandError.OutOfRange);

        // InvalidTarget: an ally; a Disengaged, Hidden or minion M; a Frightened M that sees its source X from where its
        // step began but not from where it stands (owner answer 16: the step is fleeing).
        Refused(Of(Scene(mover: Hero(2, 4, 1))), CommandError.InvalidTarget);
        Refused(Of(Scene(before: s => Edit(s, M, u => u with { Budget = u.Budget with { Disengaged = true } }))), CommandError.InvalidTarget);
        Refused(Of(Scene(before: s => Insert(s, Conditions.HiddenId, M, M))), CommandError.InvalidTarget);
        Refused(Of(Scene(before: s => Edit(s, M, u => u with { Rank = UnitRank.Minion }))), CommandError.InvalidTarget);
        var fled = Feared(GridMap.Parse("....#..", "....#..", "....#..", ".......", "......."), new GridPos(5, 0));
        Assert.True(Conditions.FearExempt(OaBase, fled.S, M, fled.From));
        Assert.False(Conditions.FearExempt(OaBase, fled.S, M));
        Refused(Of(fled), CommandError.InvalidTarget);

        // The fear control: seen only from where M stands, not from where the step began: previewed.
        var turned = Feared(GridMap.Parse(".....#.", ".....#.", ".....#.", ".......", "......."), new GridPos(4, 0));
        Assert.False(Conditions.FearExempt(OaBase, turned.S, M, turned.From));
        Assert.True(Conditions.FearExempt(OaBase, turned.S, M));
        Assert.Equal(CommandError.None, Of(turned).Error);

        // ReactionOnly: the reaction used; noReaction (Dazed); H downed.
        Refused(Of(Scene(before: s => Edit(s, H, u => u with { Budget = u.Budget with { ReactionUsed = true } }))), CommandError.ReactionOnly);
        var dazed = Scene(before: s => Insert(s, Catalogue.Dazed, H, M));
        Assert.True(Conditions.HasFlag(OaBase, dazed.S, H, Conditions.NoReactionFlag));
        Refused(Of(dazed), CommandError.ReactionOnly);
        Refused(Of(Scene(before: s => Edit(s, H, u => u with { Hp = 0 }))), CommandError.ReactionOnly);

        // NotAReaction (no Receive hand): no pike; a pike in the spare set; untrained; Strained; a monster reactor; a
        // minion wielder.
        Refused(Of(Scene(weapon: Longsword)), CommandError.NotAReaction);
        Refused(Of(Scene(weapon: Longsword, before: s => Arm(OaBase, s, H, Pike, set: WeaponSetId.B))), CommandError.NotAReaction);
        Refused(Of(Scene(rules: OaBase.WithUntrainedUnits([H]))), CommandError.NotAReaction);
        var strained = Scene(str: 0);
        Assert.True(Weapons.IsStrained(OaBase, strained.S, H, OaBase.FindItem(Pike)!));
        Refused(Of(strained), CommandError.NotAReaction);
        var monster = OaBase.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, OaBase.FindItem(Pike), false, null)]);
        var profiled = Hero(1, 1, 1, 1);
        Refused(
            Of(Scene(rules: monster, reactor: profiled with { Abilities = [.. profiled.Abilities.Append(MonsterPikeId).Order(StringComparer.Ordinal)] })),
            CommandError.NotAReaction);
        Refused(Of(Scene(before: s => Edit(s, H, u => u with { Rank = UnitRank.Minion }))), CommandError.NotAReaction);

        // NotInCombat: the same step out of a fight.
        Refused(Of(Scene(fight: false)), CommandError.NotInCombat);

        // H (pike, Strength 1 unless given) at (1,1) or `reactorAt`; M steps W from (4,1) or `from` through Engine.Step,
        // in a fight on its turn unless `fight` is false; `before` edits the state before the step.
        static ReceiveCase Scene(
            RulesContext? rules = null, GridMap? map = null, GridPos? reactorAt = null, GridPos? from = null, Unit? reactor = null,
            Unit? mover = null, string? weapon = Pike, int str = 1, bool fight = true, Func<GameState, GameState>? before = null,
            Unit[]? others = null)
        {
            rules ??= OaBase;
            var at = reactorAt ?? new GridPos(1, 1);
            var start = from ?? new GridPos(4, 1);
            var s = GameState.Create(
                map ?? Field,
                [reactor ?? Hero(1, at.X, at.Y, str), mover ?? ToughFoe(2, start.X, start.Y), .. others ?? []],
                7);
            s = Arm(rules, s, H, weapon);
            if (fight)
            {
                s = InFight(s, M, H);
            }

            if (before is not null)
            {
                s = before(s);
            }

            s = Engine.Step(rules, s, new MoveCommand(M, Direction.W)).Next;
            return new ReceiveCase(rules, s, AttackKind.Reach, weapon, start);
        }

        // H at (2,3); M, Frightened of the itemless hero X at `source`, steps W from (5,3) to (4,3).
        static ReceiveCase Feared(GridMap map, GridPos source) => Scene(
            map: map, reactorAt: new GridPos(2, 3), from: new GridPos(5, 3), others: [Hero(3, source.X, source.Y)],
            before: s => Insert(s, Catalogue.Frightened, M, X));

        static GameState Insert(GameState s, string condition, UnitId holder, UnitId source) =>
            Conditions.Insert(OaBase, s, condition, holder, new EffectSource(source), ConditionInsert.None).Next;
    }

    // Lead's call 19: Receive needs the step's start square (fear is judged there, owner answer 16), and an opportunity
    // attack takes none (the mover stands on it). Both throw before anything else, the unit lookup included.
    [Fact]
    public void A_Receive_preview_needs_the_steps_start_square()
    {
        var c = GenerateReceive("pike", 0);
        Assert.Equal(CommandError.None, AbilityUse.PreviewReaction(c.Rules, c.S, H, M, AttackRole.Receive, c.From).Error);
        Assert.Throws<ArgumentNullException>(() => AbilityUse.PreviewReaction(c.Rules, c.S, H, M, AttackRole.Receive));
        Assert.Throws<ArgumentNullException>(() => AbilityUse.PreviewReaction(c.Rules, c.S, new UnitId(99), M, AttackRole.Receive));
        Assert.Throws<ArgumentException>(() => AbilityUse.PreviewReaction(c.Rules, c.S, H, M, AttackRole.Opportunity, c.From));
        Assert.Throws<ArgumentException>(
            () => AbilityUse.PreviewReaction(c.Rules, c.S, new UnitId(99), M, AttackRole.Opportunity, c.From));
    }

    // A query-level pin on a state Engine.CheckStep never produces (the Task 4 ruling): no legal M1 own step enters
    // distance 1 from outside a pike's zone, so a haft Receive is unreachable in play. H at (2,2), a wall at (3,2); M
    // "stepped" NW from (4,2) (unseen, behind the wall) to (3,1), adjacent. The preview's pick at 1 is ReceiveWeapon's,
    // the haft (an improvised, trained blow of the pike), never the OA pick drifting in.
    [Fact]
    public void The_Receive_preview_at_1_picks_the_haft()
    {
        var map = GridMap.Parse(".......", ".......", "...#...", ".......", ".......");
        var s = Arm(OaBase, GameState.Create(map, [Hero(1, 2, 2, 1), ToughFoe(2, 3, 1)], 7), H, Pike);
        s = InFight(s, M, H);
        var from = new GridPos(4, 2);
        Assert.Equal(new[] { H }, Queries.Receivers(OaBase, s, M, Direction.NW, false).ToArray());

        var t = Assert.Single(AbilityUse.PreviewReaction(OaBase, s, H, M, AttackRole.Receive, from).Targets);
        var w = WeaponAttack.ReceiveWeapon(OaBase, s, H, 1)!.Value;
        Assert.True(WeaponAttack.Source(OaBase, s, H, w.Ability, w.Mode, 1, loading: false).Source!.Haft);
        Assert.Equal((AttackKind.Improvised, (string?)Pike), (t.Attack!.Kind, t.Attack.Weapon));
        Assert.DoesNotContain(Weapons.UntrainedReason, t.Attack.Warnings);
    }

    // M1-16d-2 lead's call 27 (the stated gap), for Receive: box 3 is the same whether H's off-turn onHit policy is
    // always or never; resolution is not: on a hit, always pays TraitCharge inline.
    [Fact]
    public void A_Receive_preview_ignores_the_off_turn_charge()
    {
        var rules = RulesWith([.. OaAbilities, TraitCharge], ItemFixtures.Repository([.. EffectRecords(AcEffects)]));
        var hero = Hero(1, 1, 1, 1);
        hero = hero with { Abilities = [.. hero.Abilities.Append(TraitChargeId).Order(StringComparer.Ordinal)] };
        var from = new GridPos(4, 1);
        GameState Make(ulong seed, OnHitPolicy policy, int? ac = null)
        {
            var s = Arm(rules, GameState.Create(Field, [hero with { OffTurnOnHit = policy }, ToughFoe(2, from.X, from.Y)], seed), H, Pike);
            s = ac is { } value ? WithAc(s, M, value) : s;
            return Engine.Step(rules, InFight(s, M, H), new MoveCommand(M, Direction.W)).Next;
        }

        static string Verbs(WeaponAttackPreview a) => string.Join(
            "; ", a.Verbs.Select(v => $"{v.Verb} {v.Second} {v.Chance} [{string.Join(",", v.Parts)}] {v.ExpectedDamage} {v.Landing} {v.Setup}"));
        TargetPreview Of(GameState s) => Assert.Single(AbilityUse.PreviewReaction(rules, s, H, M, AttackRole.Receive, from).Targets);

        var always = Of(Make(7, OnHitPolicy.Always));
        var never = Of(Make(7, OnHitPolicy.Never));
        Assert.Equal(never.Chance, always.Chance);
        Assert.Equal(never.Parts.ToArray(), always.Parts.ToArray());
        Assert.Equal(never.ExpectedDamage, always.ExpectedDamage);
        Assert.Equal(Verbs(never.Attack!), Verbs(always.Attack!));

        ImmutableArray<GameEvent> Strike(ulong seed, OnHitPolicy policy) =>
            Resolution.Receive(rules, Make(seed, policy, ac: 1), H, M).Events;
        int hit = Enumerable.Range(1, 1999)
            .FirstOrDefault(seed => Strike((ulong)seed, OnHitPolicy.Never).OfType<AttackRolled>().Single().Result.Hit);
        Assert.NotEqual(0, hit);

        var paid = Assert.Single(Strike((ulong)hit, OnHitPolicy.Always).OfType<AbilityCostPaid>());
        Assert.Equal((H, TraitChargeId), (paid.User, paid.AbilityId));
        Assert.DoesNotContain(Strike((ulong)hit, OnHitPolicy.Never), e => e is AbilityCostPaid);
    }

    // M1-16e-3 Task 8 (16d-2 lead's call 27, the stated gap, for Keep Back): the OA rules with the charge fixtures, since
    // OaBase holds no charge item. H holds the Keep Back pike: box 3 for the Receive is the same under always and never;
    // resolution is not: on a hit, always pushes F 1 and spends the pike's pool.
    private static readonly RulesContext OaCharge = ChargeFixtures.RulesWith(OaAbilities, AcEffects);

    [Fact]
    public void A_reaction_preview_ignores_Keep_Back()
    {
        var from = new GridPos(4, 1);
        GameState Make(ulong seed, OnHitPolicy policy, int? ac = null)
        {
            var hero = Hero(1, 1, 1, 1) with { OffTurnOnHit = policy };
            var s = Arm(OaCharge, GameState.Create(Field, [hero, ToughFoe(2, from.X, from.Y)], seed), H, ChargeFixtures.KeepBackPike);
            s = ac is { } value ? WithAc(s, M, value) : s;
            return Engine.Step(OaCharge, InFight(s, M, H), new MoveCommand(M, Direction.W)).Next;
        }

        Assert.False(Weapons.IsStrained(OaCharge, Make(7, OnHitPolicy.Always), H, OaCharge.FindItem(ChargeFixtures.KeepBackPike)!));

        static string Verbs(WeaponAttackPreview a) => string.Join(
            "; ", a.Verbs.Select(v => $"{v.Verb} {v.Second} {v.Chance} [{string.Join(",", v.Parts)}] {v.ExpectedDamage} {v.Landing} {v.Setup}"));
        TargetPreview Of(GameState s) => Assert.Single(AbilityUse.PreviewReaction(OaCharge, s, H, M, AttackRole.Receive, from).Targets);

        var always = Of(Make(7, OnHitPolicy.Always));
        var never = Of(Make(7, OnHitPolicy.Never));
        Assert.Equal(never.Chance, always.Chance);
        Assert.Equal(never.Parts.ToArray(), always.Parts.ToArray());
        Assert.Equal(never.ExpectedDamage, always.ExpectedDamage);
        Assert.Equal(Verbs(never.Attack!), Verbs(always.Attack!));
        Assert.Equal(never.Attack!.Warnings.ToArray(), always.Attack!.Warnings.ToArray());

        ImmutableArray<GameEvent> Strike(ulong seed, OnHitPolicy policy) =>
            Resolution.Receive(OaCharge, Make(seed, policy, ac: 1), H, M).Events;
        int hit = Enumerable.Range(1, 1999)
            .FirstOrDefault(seed => Strike((ulong)seed, OnHitPolicy.Never).OfType<AttackRolled>().Single().Result.Hit);
        Assert.NotEqual(0, hit);

        var pushed = Assert.Single(Strike((ulong)hit, OnHitPolicy.Always).OfType<ForcedMoved>());
        Assert.Equal((H, M, 1), (pushed.Causer, pushed.Moved, pushed.Squares));
        Assert.Single(Strike((ulong)hit, OnHitPolicy.Always).OfType<ItemChargeSpent>());
        Assert.DoesNotContain(Strike((ulong)hit, OnHitPolicy.Never), e => e is ForcedMoved or ItemChargeSpent);
    }
}
