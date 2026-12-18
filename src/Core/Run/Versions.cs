namespace Dungeon.Core;

/// <summary>
/// The generator's version, a member of the reproducibility key (SV 4.6). Bump it whenever generator
/// code changes the output for any key (SV 4.10); a golden digest change without a bump fails CI.
/// </summary>
public static class GenVersion
{
    /// <summary>The generator version this build implements.</summary>
    public const int Current = 1;
}

/// <summary>
/// The rules core's version (SV 4.10). Bump it whenever rules-core code changes what a command does;
/// a replay is valid only on a build with the same key and rules version (SV 4.7, M1-27).
/// </summary>
public static class RulesVersion
{
    /// <summary>
    /// The rules version this build implements. Version 29 (M1-17f-2): the roll-mode cap's queries (a unit's first turn pending, the charged AC bonus). Version 28 (M1-17f-1): Raise (a shield charge: +2 in the shield part until the holder's next turn starts, which Pry ignores), Shadowed (Hide as a bonus action once a fight), Sure-Footed (a Shove against the wearer has disadvantage; advantage on Topple's save) and Low Stance (a Shove never pushes the wearer) are live; a gear property may grant a self ability paid from its pool. Version 27 (M1-17e): the reaction window walks AR 10.4's tiers: the target's Parry and pool-free wards, then on an attack roll its adjacent allies' Interpose (<c>react.interpose</c>, trigger <c>allyAttackRoll</c>), which Pry skips, then the target's pool-paid wards; any fired reaction AC bonus denies Floorer. Version 26 (M1-17d-2): <c>act.attack</c> takes the shield bash as an input mode (<c>bash</c>): Strength to hit and damage, the shield's bash die and type after Spiked Boss, and its Push, off when the shield is untrained or Strained; a hero's opportunity attack is a shield bash after the haft and before the improvised blow when it holds a trained shield. Version 25 (M1-17d-1): property records gain the armour, armour-verb and shield tables, hooks, negates, a fight-start window, a resistance descriptor and SRD fields, and the effect kinds gain <c>resistance</c>; the armour and shield property records load and Quickdraw is eligible on shields; armour and shield items carry a base and properties by table and eligibility, and a signature carries one authored line outside its budget; the 11 M1 armour and shield notables load; Fitted armour has no Strength threshold and Muffled armour has no Clatter; worn element-proof armour resists its element. Version 24 (M1-17c): worn heavy armour costs 1 speed (Weighty); below its Strength threshold (gear counted, conditions not) a wearer is Strained: speed −2 once; heavy armour costs 5 Stealth, passive included (Clatter); worn medium and heavy armour give disadvantage on Acrobatics checks (Stiff); an armour verb is off when untrained, Strained or worn by a minion. Version 23 (M1-17b): AC reads worn and natural armour by the wearer's band, the Dexterity modes and the active-set shield when trained; Pry drops the shield part; moving a shield into a set needs shield training. Version 22 (M1-17a): armour, shield and armour-verb records and the armour tuning; armour and shield families and items carry typed sub-records; the effect kinds gain <c>incomingDisadvantage</c>, <c>saveAdvantage</c> and <c>preventCondition</c>. Version 21 (M1-16e-4): Kiter's Step and Lunging act; their <c>rest</c> pools; a property record may carry a reaction policy; a Lunging grant's target makes no OA on a granted step, and after a granted square the holder's weapon attacks must target it. Version 20 (M1-16e-3): item instances carry pool spends; <c>fight</c> pools refill at combat start; Thunderous, Keep Back, Quickdraw and Forestroke act; an <c>onHit</c> ability may carry a save and forced movement. Version 19 (M1-16e-2): Heavy Push, Wide Cleave, Floorer, Long Skewer, Binding Parry, Paired Throw, Short Grip and Driving act; an item holding two whole-weapon type changes is refused at load. Version 18 (M1-16e-1): weapon property records; items carry fixed properties and a base; the 12 M1 notables; Long Haft, Far-flight, Converted, Settled Aim and Quick Lunge act. Version 17 (M1-16d-2): Receive; the off-turn onHit policy (never, always). Version 16 (M1-16d-1): per-holder threat zones (reach, haft, improvised, unarmed); OAs are weapon attacks; Parry. Version 15 (M1-16c-2): Topple, Push, Cleave, Aim, Lunge and Nick resolve; the verb opt-out; the off-hand attack and the hand swap; per-target round marks and own-turn movement facts. Version 14 (M1-16c-1): verb records carry hook ids and open questions ruling 3's effect kinds; a weapon attack's verb is a query; Graze and Skewer resolve. Version 13 (M1-16b-2): <c>turnId</c> rises at each turn start and once at combat declaration; an <c>attack</c>-cost use opens or continues one Attack action; another action closes it; <c>act.attack</c> resolves through W 7.5 with Exploit once per turn; a Loading weapon shoots once per action; a party user's weapon hit on its own turn or opener asks the own-turn <c>onHit</c> choice at W 7.5 step 7; monster profile and <c>natural.*</c> attacks (fixture seam) roll one die with the profile's flat. Version 12 (M1-16a): weapon, family, verb and weapons-tuning records; a
    /// weapon is light by its <c>weapon.light</c> field. Version 11 (M1-15b): the weapon-set swap and Retrieve, in and out of
    /// combat, and PickUp in combat; a dying non-hero drops everything it holds to the ground. Version 10 (M1-15a):
    /// item instances and the out-of-combat party view's MoveItem command. Version 9 (M1-14b): threatened zones and
    /// automatic opportunity attacks on a unit's own step; Disengage. Version 8 (M1-14a): universal and skill actions:
    /// self targets, skill contests, the attack cost, Escape and Release. Version 7 (M1-13b): per-step movement cost and granted movement; Stand;
    /// forced movement, collisions and drags. Version 6 (M1-13a): M1 conditions as content; flags for incapacitation
    /// and denials; the capped tick batch; the Surprised grant. Version 5 (M1-12b): conditions go through the CO 9.2 pipeline; condition
    /// events raise rule events; event-driven ends. Version 4 (M1-12a): suspended uses hold their events; the condition clock
    /// runs in the turn steps and ticks. Version 3 (M1-11): abilities run through UseAbility; combat start holds
    /// round 1 for an opener; an opener is charged to its striker's round-1 turn and takes no tick. Version 2 (M1-10):
    /// commands are refused after a run end, and moves in combat change.
    /// </summary>
    public const int Current = 29;
}
