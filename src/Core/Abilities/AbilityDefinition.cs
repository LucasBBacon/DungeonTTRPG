using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Stats;

namespace Dungeon.Core.AbilityModel;

/// <summary>An ability's kind (AB 6.1). M1 content accepts <see cref="AtWill"/>, <see cref="Limited"/> and <see cref="Reaction"/>; the rest parse and are refused at load.</summary>
public enum AbilityKind
{
    /// <summary>Usable every turn at no pool cost.</summary>
    AtWill,

    /// <summary>Spends a pool (AB 6.2).</summary>
    Limited,

    /// <summary>Always on; reserved.</summary>
    Passive,

    /// <summary>Switched on and off; reserved.</summary>
    Toggle,

    /// <summary>Held until ended; reserved.</summary>
    Sustained,

    /// <summary>Used out of turn at a named point (AB 7.3).</summary>
    Reaction,
}

/// <summary>The cost forms of AB 7.1. M1 content accepts <see cref="Action"/>, <see cref="Attack"/>, <see cref="Bonus"/>, <see cref="Free"/>, <see cref="Move"/>, <see cref="None"/>, <see cref="OnHit"/> and <see cref="Reaction"/>.</summary>
public enum CostKind
{
    /// <summary>The action.</summary>
    Action,

    /// <summary>The bonus action.</summary>
    Bonus,

    /// <summary>The reaction.</summary>
    Reaction,

    /// <summary>
    /// The attack cost: "Replaces one attack of the Attack action" (AB 7.1). The open Attack action is built here
    /// (M1-16b-2 ruling 5, WA-38, WA-55): a use with no Attack action open spends an action and opens one with
    /// <c>Turns.AttacksPerAction</c> attacks, its first made; a use while one is open makes the next attack at no further
    /// cost; another action closes it. At the default one attack per action it is paid exactly as <see cref="Action"/>.
    /// </summary>
    Attack,

    /// <summary><c>move:N</c>: N squares of movement.</summary>
    Move,

    /// <summary>The free interaction.</summary>
    Free,

    /// <summary>Spent after a hit is known and before damage; a pending decision on the user's own turn (M1-16b ruling 4). Never used by command.</summary>
    OnHit,

    /// <summary><c>onEvent:&lt;id&gt;</c>; reserved to M2-04.</summary>
    OnEvent,

    /// <summary>No cost.</summary>
    None,
}

/// <summary>
/// An ability's one cost (AB 7.1). <paramref name="Move"/> is N for <see cref="CostKind.Move"/> and 0 otherwise;
/// <paramref name="Event"/> is the event id for <see cref="CostKind.OnEvent"/> and null otherwise.
/// </summary>
public readonly record struct AbilityCost(CostKind Kind, int Move = 0, string? Event = null) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.Enum(0, Kind);
        w.Int32(1, Move);
        w.OptionalString(2, Event);
        w.EndRecord();
    }
}

/// <summary>A pool spend, separate from the cost (AB 7.1): <paramref name="Count"/> (at least 1) of <paramref name="PoolId"/>.</summary>
public sealed record PoolUse(string PoolId, int Count) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.String(0, PoolId);
        w.Int32(1, Count);
        w.EndRecord();
    }
}

/// <summary>The shape of an ability's targeting (AB 8.1).</summary>
public enum TargetShape
{
    /// <summary>One or more units, each named.</summary>
    Single,

    /// <summary>Every square within a radius of a point.</summary>
    Burst,

    /// <summary>A cone from the user.</summary>
    Cone,

    /// <summary>A line from the user.</summary>
    Line,

    /// <summary>The user alone (M1-14a plan call 2): no range, count or size; the command names it with <see cref="SelfTarget"/>.</summary>
    Self,
}

/// <summary>
/// Which units a <see cref="TargetShape.Single"/> use may name (M1-14a plan call 2). <see cref="Foe"/> refuses a unit of
/// the user's faction; <see cref="AllyOrSelf"/> refuses a unit of another faction and lets the user name itself.
/// </summary>
public enum TargetWho
{
    /// <summary>Any living unit other than the user.</summary>
    Any,

    /// <summary>A unit of another faction from the user.</summary>
    Foe,

    /// <summary>A unit of the user's faction, the user included.</summary>
    AllyOrSelf,
}

/// <summary>
/// An ability's targeting. <paramref name="Size"/> is the radius of a burst or the length of a cone or line (0 for
/// <see cref="TargetShape.Single"/>); <paramref name="Count"/> applies only to <see cref="TargetShape.Single"/> (0
/// otherwise); <paramref name="Range"/> applies to <see cref="TargetShape.Single"/> and <see cref="TargetShape.Burst"/>
/// (0 otherwise, and a burst of range 0 is centred on the user). <paramref name="Selective"/> is the AB 8.2 tag.
/// A <see cref="TargetShape.Self"/> target has all four 0 and false. <paramref name="Who"/> filters the units a
/// <see cref="TargetShape.Single"/> use names (M1-14a plan call 2); it is <see cref="TargetWho.Any"/> for every other shape.
/// </summary>
public sealed record TargetSpec(TargetShape Shape, int Range, int Count, int Size, bool Selective, TargetWho Who = TargetWho.Any) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(6);
        w.Enum(0, Shape);
        w.Int32(1, Range);
        w.Int32(2, Count);
        w.Int32(3, Size);
        w.Bool(4, Selective);
        w.Enum(5, Who);
        w.EndRecord();
    }
}

/// <summary>How an ability resolves against each target: an attack roll, a save or a skill contest.</summary>
public abstract record ResolveSpec : ICanonical
{
    /// <inheritdoc />
    public abstract void WriteCanonical(CanonicalWriter w);
}

/// <summary>An attack roll with <paramref name="Attack"/>'s ability and training.</summary>
public sealed record AttackResolve(AttackSpec Attack) : ResolveSpec
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.String(0, "attack");
        w.Enum(1, Attack.Ability);
        w.Bool(2, Attack.Trained);
        w.EndRecord();
    }
}

/// <summary>
/// A save by the target. A success means no effect (owner ruling 4). <c>onSuccess: half</c> is ruled (D-22, M1-11 rulings
/// record 1) and built in the D-22 step; written to the canonical form only when not <c>none</c> (lead's call).
/// </summary>
public sealed record SaveResolve(Save Save) : ResolveSpec
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.String(0, "save");
        w.Enum(1, Save);
        w.EndRecord();
    }
}

/// <summary>What a skill contest is rolled against (M1-14a plan call 2).</summary>
public enum SkillScope
{
    /// <summary>The one named target's defence (a <see cref="TargetShape.Single"/> use).</summary>
    Target,

    /// <summary>Hide: the highest enemy passive Perception (a <see cref="TargetShape.Self"/> use).</summary>
    Hide,

    /// <summary>Search: each hidden enemy in sight (a <see cref="TargetShape.Self"/> use).</summary>
    Search,
}

/// <summary>
/// A skill contest (M1-14a plan call 2; AB 7.2): the user's <paramref name="Skill"/> against <paramref name="Defence"/>,
/// over <paramref name="Scope"/>. <paramref name="TrainedOnly"/> refuses an untrained user; <paramref name="SizeRule"/>
/// refuses a target more than one size larger. A success counts as landed, a failure as not landed. It is neither an
/// attack roll nor a save, so it opens no reaction window. JSON <c>{skill, against, scope?, trainedOnly?, sizeRule?}</c>,
/// scope defaulting to <c>target</c> and the booleans to false; canonical tag <c>"skill"</c>.
/// </summary>
public sealed record SkillResolve(Skill Skill, Defence Defence, SkillScope Scope, bool TrainedOnly, bool SizeRule) : ResolveSpec
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(6);
        w.String(0, "skill");
        w.Enum(1, Skill);
        w.Enum(2, Defence);
        w.Enum(3, Scope);
        w.Bool(4, TrainedOnly);
        w.Bool(5, SizeRule);
        w.EndRecord();
    }
}

/// <summary>
/// An engine step an ability runs in place of a <c>resolve</c> (M1-14a plan call 2): <see cref="Dash"/> grants movement,
/// <see cref="Rally"/> applies the <c>rally</c> cure, <see cref="Disengage"/> sets <c>TurnBudget.Disengaged</c> (M1-14b plan
/// call 2), <see cref="Raise"/> sets <c>TurnBudget.Raised</c> (M1-17f-1 lead's call 7), <see cref="Onslaught"/> sets
/// <c>TurnBudget.ExtraActions</c> (M1-20b plan call 3). JSON <c>"hook"</c>, never beside a <c>resolve</c>.
/// </summary>
public enum ActionHook
{
    /// <summary>No hook.</summary>
    None,

    /// <summary>Dash: granted movement equal to the current speed (D-18).</summary>
    Dash,

    /// <summary>Rally: the <c>rally</c> cure on the target (D-16); single, <c>who: allyOrSelf</c>.</summary>
    Rally,

    /// <summary>Disengage: the user's own movement provokes no opportunity attack for the rest of the turn (AB 7.2).</summary>
    Disengage,

    /// <summary>
    /// Raise (AR 14.5; M1-17f-1): +2 in the user's shield part until its own next turn starts. Self only; granted by a
    /// shield's <c>prop.raise</c> and paid from its pool.
    /// </summary>
    Raise,

    /// <summary>
    /// Onslaught (VG 7.3; M1-20b): one more action this turn. Self and combat only; it costs no turn part and spends a camp
    /// pool, and is refused while a condition denies the user's action. Appended last.
    /// </summary>
    Onslaught,
}

/// <summary>How a reaction decides on its own (AB 7.3). <see cref="AskMe"/> is the party's prompt, never an automatic policy.</summary>
public enum ReactionMode
{
    /// <summary>Always reacts.</summary>
    Always,

    /// <summary>Reacts only when the bonus changes the outcome.</summary>
    IfItChangesOutcome,

    /// <summary>Reacts while the pool's remaining is at least ceil(max / 2).</summary>
    WhilePoolAtLeastHalf,

    /// <summary>Never reacts.</summary>
    Never,

    /// <summary>Asks the player; not an automatic policy.</summary>
    AskMe,
}

/// <summary>
/// A unit's standing answer to the W 7.5 step-7 onHit choice on another unit's turn (M1-16b ruling 4; M1-16d owner
/// answer 13; VG 6.4 rule 5). Practised Hand has policies of its own (M1-21e; VG 7.12), which this one does not set. M1-25
/// appends Ask. Stored by name, so appending moves no save or digest text.
/// </summary>
public enum OnHitPolicy
{
    /// <summary>Spends no onHit charge off the own turn.</summary>
    Never,

    /// <summary>Spends the first payable onHit charge whenever an off-turn attack hits.</summary>
    Always,

    /// <summary>
    /// Spends the first payable onHit charge whose own damage could turn the hit into a kill (M1-20d): the hit's least damage
    /// leaves the target standing, and its greatest with the charge does not. Never a charge that would deal no damage.
    /// </summary>
    IfKills,
}

/// <summary>
/// The named points reactions hook into (AB 14.3). M1-11 has the two wards of AB 7.3's rule text; M1-14b adds
/// <see cref="LeaveZone"/>, the opportunity attack's (W 8); M1-17e adds <see cref="AllyAttackRoll"/>, Interpose's.
/// </summary>
public enum ReactionTrigger
{
    /// <summary>Between an attack roll against the holder and the hit being decided.</summary>
    AttackRoll,

    /// <summary>Between the holder's own save roll and its result.</summary>
    OwnSave,

    /// <summary>
    /// A hostile leaving the holder's threatened zone by its own movement (W 8; M1-14b plan call 1), before the step
    /// that leaves. JSON <c>leaveZone</c>. Its record is the opportunity attack's policy carrier (M1-16d-1 Task 5):
    /// <c>weaponAttack</c>, with no resolve, no damage, no declared ability, bonus 0, no effects, no forced movement, and
    /// never <see cref="ReactionMode.IfItChangesOutcome"/>. The attack itself is the weapon pick's
    /// (<c>WeaponAttack.OpportunityWeapon</c>).
    /// </summary>
    LeaveZone,

    /// <summary>
    /// Between an attack roll against an adjacent ally of the holder and the hit being decided (AR 10.4 tier 2,
    /// Interpose; M1-17e). Never written to a frame: asks stay the target's.
    /// </summary>
    AllyAttackRoll,
}

/// <summary>A reaction's trigger, its roll <paramref name="Bonus"/> and its default <paramref name="Policy"/> (null if the record gives none).</summary>
public sealed record ReactionSpec(ReactionTrigger Trigger, int Bonus, ReactionMode? Policy) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.Enum(0, Trigger);
        w.Int32(1, Bonus);
        w.OptionalString(2, Policy?.ToString());
        w.EndRecord();
    }
}

/// <summary>
/// One entry of an ability's <c>effects</c> (M1-13a plan call 8): an effect or condition <paramref name="Id"/>, written
/// <c>"id"</c>, or for a condition <c>{"condition": id, "value"?: n, "duration"?: [...], "worsen"?: n}</c>.
/// <paramref name="Value"/> and <paramref name="Duration"/> override the record's own (null: the record's), and
/// <paramref name="Worsen"/> is the CO 6.4 raise (0: none). The string form is <c>AbilityEffect(id, null, null, 0)</c>.
/// The band, the value cap and the limited-only rules are checked when the rules context is built
/// (<c>RulesContext.Create</c>, CO 20.1).
/// </summary>
public sealed record AbilityEffect(string Id, int? Value, ImmutableArray<DurationTerm>? Duration, int Worsen) : ICanonical
{
    /// <summary>The string form: <paramref name="id"/> with no overrides.</summary>
    public AbilityEffect(string id)
        : this(id, null, null, 0)
    {
    }

    /// <summary>Whether the entry carries an override (a value, a duration or a worsen): the object form.</summary>
    public bool HasOverrides => Value is not null || Duration is not null || Worsen != 0;

    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        // A duration override is never empty (refused at load), so an absent one is written as an empty list, as a
        // relation's is.
        w.BeginRecord(4);
        w.String(0, Id);
        w.OptionalInt32(1, Value);
        w.List(2, Duration ?? ImmutableArray<DurationTerm>.Empty, (iw, t) => iw.Record(0, t));
        w.Int32(3, Worsen);
        w.EndRecord();
    }
}

/// <summary>What an ability's <c>heal</c> gives (M1-20a-1; VG 7.2). JSON <c>heal.kind</c>.</summary>
public enum HealKind
{
    /// <summary>A share of the user's heal recovery (DH 11). JSON <c>healRecovery</c>.</summary>
    HealRecovery,
}

/// <summary>
/// An ability's healing of its own user (M1-20a-1; VG 7.2, Patch Up): <paramref name="Permille"/> (1 to 1000) of what
/// <paramref name="Kind"/> gives, rounded down, at least 1, without the Medicine bonus (DH 8). JSON
/// <c>heal: {kind, permille}</c>. A use pays it out before the ability's effects and hook, and is refused at full HP,
/// unless a talent on the heal would act (M1-20b plan calls 9 and 12; M1-21b).
/// </summary>
public sealed record HealSpec(HealKind Kind, int Permille) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Kind);
        w.Int32(1, Permille);
        w.EndRecord();
    }
}

/// <summary>
/// An ability record (AB 6.1, 7.1, 14.3) from <c>abilities/abilities.json</c>, or built in code (W 20.1's attack ability
/// is derived, never stored). <see cref="Target"/> is required unless <see cref="Kind"/> is
/// <see cref="AbilityKind.Reaction"/>, and null for one; <see cref="Reaction"/> is set exactly for a reaction.
/// <see cref="Hook"/> is the engine step the ability runs (never beside a resolve), and <see cref="CombatOnly"/> refuses
/// a use out of combat that opens no fight (M1-14a plan call 2). <see cref="WeaponAttack"/> (M1-16b-2 plan call 6; lead's
/// call 1) marks an attack whose roll, range and leading damage come from the wielded weapon, built per use by
/// <c>WeaponAttack</c>: its target is one unit with no range, it has no resolve and no hook, and its stored damage and
/// effects follow the derived parts. <see cref="DeclaredAbility"/> (JSON <c>ability</c>) pins its roll to Strength or
/// Dexterity; null lets the user's better ability be chosen (W 6.2). <see cref="Heal"/> (M1-20a-1) is the healing of its
/// user, or null.
/// </summary>
public sealed record AbilityDefinition(
    string File,
    string Id,
    AbilityKind Kind,
    AbilityCost Cost,
    PoolUse? Pool,
    TargetSpec? Target,
    ResolveSpec? Resolve,
    ImmutableArray<DamagePart> Damage,
    ImmutableArray<AbilityEffect> Effects,
    ReactionSpec? Reaction,
    ImmutableArray<ForcedPart> ForcedMovement = default,
    ActionHook Hook = ActionHook.None,
    bool CombatOnly = false,
    bool WeaponAttack = false,
    Ability? DeclaredAbility = null,
    HealSpec? Heal = null) : ContentRecord(File, Id)
{
    private readonly ImmutableArray<ForcedPart> _forcedMovement = ForcedMovement.IsDefault ? [] : ForcedMovement;

    /// <summary>The ability's forced movement (M1-13b plan call 6), parts in order; empty for none, never an uninitialised array.</summary>
    public ImmutableArray<ForcedPart> ForcedMovement
    {
        get => _forcedMovement;
        init => _forcedMovement = value.IsDefault ? [] : value;
    }

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(15);
        w.String(0, Id);
        w.Enum(1, Kind);
        w.Record(2, Cost);
        w.OptionalRecord(3, Pool);
        w.OptionalRecord(4, Target);
        w.OptionalRecord(5, Resolve);
        w.List(6, Damage, (iw, d) => iw.Record(0, new DamageBytes(d)));
        w.List(7, Effects, (iw, e) => iw.Record(0, e));
        w.OptionalRecord(8, Reaction);
        w.List(9, ForcedMovement, (iw, p) => iw.Record(0, p));
        w.Enum(10, Hook);
        w.Bool(11, CombatOnly);
        w.Bool(12, WeaponAttack);
        w.OptionalString(13, DeclaredAbility?.ToString());
        w.OptionalRecord(14, Heal);
        w.EndRecord();
    }

    private readonly record struct DamageBytes(DamagePart Part) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(7);
            w.Enum(0, Part.Type);
            w.Int32(1, Part.Dice);
            w.Int32(2, Part.Sides);
            w.Int32(3, Part.Flat);
            w.OptionalString(4, Part.Trap?.TrapId);
            w.OptionalString(5, Part.Trap?.DetectionAtFire.ToString());
            w.Bool(6, Part.FromWeapon);
            w.EndRecord();
        }
    }
}
