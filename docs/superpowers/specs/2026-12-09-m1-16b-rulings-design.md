# M1-16b Rulings: Design (the weapon attack: the Attack ability, training, improvised proficiency, onHit, the open Attack action, trait knowledge)

Date: 2026-12-09
Status: Approved, 2026-12-09. The client chose every option below and approved the record on 2026-12-09.
Parents: the M1-16 entry of `docs/roadmap/m1-vertical-slice.md` (lines
750-974; the M1-16b split entry at lines 830-838 and its carries at
lines 882-908), the M1-16a notes for owners in `docs/roadmap/README.md`
(lines 817-950), the M1-16a plan
(`docs/superpowers/plans/2026-12-05-m1-16a-weapon-data.md`), the
[open questions rulings record](2026-12-09-open-questions-rulings-design.md)
and the [open decisions rulings record](2026-12-09-open-decisions-rulings-design.md)
of the same day, and the approved designs they cite. Abbreviations as in
the roadmap index (section "Reading design references"): W is the
weapons design, AB the ability resource model, SM the character stat
model, CL the classes concepts design, VG the Vanguard design, ENM the
enemies design, DH the death and healing design. RR10 is the
[M1-10 rulings record](2026-11-27-m1-10-rulings-design.md); OQ is the
open questions rulings record and OD the open decisions rulings record;
RM is `docs/roadmap/m1-vertical-slice.md`; "the plan" is the M1-16a
plan. SRD 5.2.1 is the System Reference Document 5.2.1, the published
D&D 5e rules text the designs adapt.

Marker used in owning designs: **(agreed 2026-12-09, M1-16b ruling n)**, where n is the ruling's number below.

How the rulings were made: for each question the lead wrote a decision
brief against the designs and the code on main, with options and one
recommendation. A critic checked every brief. Its corrections are
applied here and override the briefs. The client chose option A, as the
lead presented it, for every question on 2026-12-09. Beyond the critic's
corrections, which change rulings 1, 4 and 6, two options differ from
the briefs: for ruling 3 the lead put the SRD 5.2.1
rule to the client in place of the brief's option, and ruling 5 is the
brief's question trimmed as the critic asked. Details the client's
answers leave open are marked **(lead's call)** and listed in 8; they
were not put to the client separately. Points the briefs found already
settled (W 6.2's eligible abilities, W 6.3's Exploit rule, W 9.2, W 9.3,
W 10.1, W 13's profiles, the `onHit` timing, and runtime test 13, the
versatile die read at attack time through `Weapons.DamageDice`, W 11.2)
were not asked.

Why these questions are asked now: M1-16a owner ruling 1 says "The
attack, verb and reaction questions are asked at the start of each later
step" (README lines 826-827). This record is the 16b set. The critique,
the synthesis ("synth §4"), the cross-spec review and the code-carries
review that the M1-16b carries cite are not in the repository or its git
history. They are known only from the one-line carries (RM lines
881-908). The briefs checked their substance against the designs and the
code instead.

Numbering: rulings 1 to 6 follow the order the questions were asked.
Sections 2 to 5 are left out on purpose, so that the change rows (6),
Told plainly (7) and Lead calls (8) have the same numbers as in the
earlier rulings records.

Where to look: the line numbers here are those of the live branch (main
at `9e86a82`), checked on 2026-12-09. The briefs cite the same commit;
where a brief's line was wrong, this record uses the right one (W 21.1
rule 5 is W lines 2102-2103; the launcher-only threat is W lines
1129-1130; the stale test case is `WeaponQueryTests.cs` lines 145-147;
the off-turn Technique policy is CL 8.3, lines 1169-1171).

---

## 0. Summary

| # | Question (source) | Ruling | Built by |
|---|---|---|---|
| 1 | Q2: what shape is the basic weapon attack? (critique B6) | One derived Attack ability, `act.attack`, cost `attack`, single target, `weaponAttack: true`, with a mode input; monster weapon at-wills are their own `weaponAttack` records that may declare `ability`; `natural.*` attacks run the same pipeline | M1-16b; heroes granted it in M1-19; monster records in M1-22 |
| 2 | Q7: where does weapon training come from before class and monster data? (critique C7) | A query, never stored; every unit counts trained in simple and martial until M1-19 and M1-22; natural attacks count trained; the untrained rule is built and tested on fixtures | M1-16b; M1-19 (class), M1-22 (loadout) |
| 3 | Do improvised, haft and unarmed attacks add proficiency? (modes F1) | The haft strike counts as a trained blow of the pike; other improvised blows never add proficiency; unarmed always does (SRD 5.2.1) | M1-16b |
| 4 | Which step builds `onHit`, `missedBy` and `attackAgainstOther`? (critique B2) | 16b builds the own-turn step-7 choice as a pending decision; the off-turn policy moves to M1-16d and M1-16e; Thunderous (M1-16e) is the first consumer; `missedBy` and `attackAgainstOther` move to M2 | M1-16b, M1-16d, M1-16e; M2-04, M2-06 |
| 5 | When do an Attack action's attacks run out? (critique A3) | Starting any other action closes an open Attack action and its unused attacks lapse; the turn budget stores one open action; the Shove question moves to M1-16c | M1-16b; M1-16c (Shove) |
| 6 | Which step gives the preview the party's knowledge of traits? (synth §4) | M1-34; in M1 a trait is revealed only by being seen in play; the weapon ability choice reads no knowledge | M1-34 |

---

## 1. Rulings

### 1.1 Ruling 1: the weapon attack is the derived Attack ability

The client's ruling: "The weapon attack is the derived Attack ability:
one held at-will, `act.attack`, cost `attack`, single target,
`weaponAttack: true`. Its dice, type, reach or range, ability and verb
come from the active main hand when it is used, never from the record.
Its declaration carries the attack mode (melee, throw, improvised,
unarmed; reach and launcher follow from the weapon). It opens fights and
is previewed like any ability. Heroes are granted it with the other
`act.*` actions (M1-19).
Monster weapon at-wills are their own `weaponAttack: true` records that
may declare `ability` (W 6.2, W 20.1, ENM 5.2); their dice, reach and
verb still come from the held item. This is the seam for M1-22's
'monster at-will ↔ item link'. W 21.1 rule 5's refusal of a stored
attack ability narrows to item and family records, and to
`weaponAttack` records held by heroes.
Natural attacks (`natural.*`, such as the Whelp's `natural.bite`) have
no item. They run the W 7.5 pipeline, take their row's die stepped down
for a minion, and count as trained. Exploit never applies to them,
because they are Strength-rolled."

Terms: a derived ability takes its numbers from the held weapon when it
is used, so the record stores none. The mode is how the attack is made:
a strike, a throw, an improvised blow or a punch. An at-will is an
attack with no limit on uses. An opener is a hostile action out of
combat that starts a fight (RR10 4.1). The preview is the display of hit
chance and damage shown before the player confirms an action.
`weaponAttack: true` marks an ability whose numbers come from the held
weapon. Cost `attack` means the use is paid as one attack of the Attack
action. The W 7.5 pipeline is the fixed list of steps every weapon
attack goes through. Exploit is extra weapon dice on the first hit in a
turn of a Dexterity-rolled attack made with advantage (W 6.3). A verb is
a weapon's special move on a hit, such as Push (W 7).

Reasons:
- (a) That the attack is an ability was already settled: RM lines
  776-777 ("the derived Attack ability is M1-16's"), AB 14.3 step 5 (AB
  line 1220), W 7.2 rule 8 (W lines 749-752), and the at-will lists at
  VG line 784 and CL line 1175. Only the shape was open, so the client
  confirmed a shape.
- (b) One ability reuses the machinery that exists. The opener path
  accepts only `UseAbilityCommand` with `AbilityUse.Opens`
  (`src/Core/Engine/Engine.cs` lines 307-311; `AbilityUse.cs` line 192).
  A separate command would need its own opener, preview and log line,
  and the preview and the resolution could drift apart.
- (c) Monsters do not choose their ability: "each monster at-will
  declares its `ability` in data" (W lines 443-447; W line 2035). A
  single `act.attack` that stores no ability could not say that, so the
  critic asked for the monster clause.
- (d) OD ruling 3 makes `natural.bite` an M1 record with no item, and W
  17.10 gives it the row die stepped down for minions (W lines
  1719-1721). W 6.3 rules out Exploit on Strength-rolled attacks (W
  lines 495-496).

The roadmap carries this as "the attack command (Q2)" (RM lines
883-884). The save version rises at build, because the ability frame
(the saved record of an ability use still in progress) gains mode,
weapon, ability and aim fields (Told plainly 2).

### 1.2 Ruling 2: weapon training is a query

The client's ruling: "Weapon training is a query
(`Training.IsTrained`), never stored on the unit. Until class records
(M1-19) and monster loadouts (M1-22) exist, every unit counts as trained
in simple and martial families. Natural attacks count as trained. The
untrained rule (no proficiency; no verb from M1-16c) is built in M1-16b
and tested on fixtures. There is no save version bump for this."

Terms: training is the set of weapon families a unit may use well. A
family is a group of weapons; simple and martial are the two in M1. A
query means the game works the answer out each time it is needed,
instead of storing it on the unit. A fixture is a test-only setup that
is not game content.

Reasons:
- (a) M1 play does not change. The Vanguard, M1's one class, is trained
  in simple and martial (VG line 771), and every M1 family is simple or
  martial. Monsters are "trained in their loadout weapons" (ENM line
  2599), which the default matches in M1.
- (b) SM's "Ability + proficiency if trained in the weapon" (SM line 247)
  still needs a test before M1-19, so the untrained path is built now on
  fixtures.
- (c) Nothing is stored, so a unit made without a training set cannot
  end up silently untrained. Class records already say where training
  comes from (CL 12.1, CL lines 1897-1901).

### 1.3 Ruling 3: proficiency on improvised, haft and unarmed attacks

The client's ruling: "The haft strike counts as a trained blow of the
pike: like a quarterstaff, it adds proficiency when the unit is trained
in the pike's family. Other improvised blows never add proficiency. The
unarmed strike always adds it. Exploit, verbs, riders and properties
stay off for all three (W 13)."

Terms: an improvised blow is an attack with something used as a club,
such as a bow. The haft strike is the pike's blow at an adjacent enemy.
Proficiency is the training bonus, +2 at levels 1-4. A rider is an
extra effect an ability adds to a hit. A property is a weapon's standing
rule, such as Light or Thunderous.

Reasons:
- (a) This is the SRD 5.2.1 rule. SRD 5.2.1 says to ignore your
  Proficiency Bonus with an improvised weapon, and an object like a
  Simple or Martial weapon may be treated as that weapon. The pike's
  haft is quarterstaff-like. The brief had recommended proficiency on
  every improvised blow; the lead put the SRD rule to the client
  instead.
- (b) W 13 calls the haft strike "the pike's normal answer to an
  adjacent foe" (W lines 1284-1285). With proficiency it stays one.
- (c) Monster difficulty does not move: monsters always add proficiency
  (ENM line 245), and the roadmap's 30% reduction in the value of a
  monster's improvised attack (ENM 15.5; RM line 1240) is unaffected.

W 13 was marked a lead's call (W line 1279). Its proficiency sentence is
now a client ruling.

### 1.4 Ruling 4: `onHit` is built in M1-16b; the off-turn policy moves from M1-20 to M1-16d and M1-16e

The client's ruling: "M1-16b builds the step-7 'after the hit, before
damage' choice on the user's own turn as a pending decision (a new
`DecisionKind`), saved and restored, and tests it with one fixture
effect. It shares the save and frame bump of ruling 1. The first content
consumer is Thunderous, an M1 charge property (W 18.3, M1-16e), not
M1-20. The off-turn policy (`never`, `ifKills`, `always`, `ask`; CL 8.3)
moves from M1-20 to M1-16d and M1-16e, where an `onHit` charge can first
fire off-turn on an opportunity attack. M1-20 adds only the Techniques.
`missedBy` and `attackAgainstOther` are re-carried to M2 (the Shade's
Counterstroke; the Redoubt's Retort Strike), with their hook points
unchanged (AB 7.2). This ruling is the sign-off for moving these
carries."

Terms: `onHit` is a kind of cost: the player pays it after a hit is
known and before damage is rolled, to add an effect (AB line 433). Step
7 is that point in the W 7.5 pipeline. The off-turn policy is the unit's
standing answer when the choice comes up on another unit's turn: never,
only if the hit kills (`ifKills`), always, or ask the player. An
opportunity attack is a free attack on an enemy leaving your reach. A
charge property, such as Thunderous, is a weapon effect with limited
uses. A pending decision is the game stopping to ask the player
and saving that question. `missedBy` and `attackAgainstOther` are
reaction attacks: one after an enemy misses you, one when an enemy
attacks someone else.

Reasons:
- (a) Thunderous is "`onHit`: push 2, then Fortitude save or Dazed" (W
  line 1806), an M1 property carried to M1-16e (OQ rulings 6 and 12).
  W 7.5 step 7 names it (W lines 866-868). So the step-7 choice must
  exist before M1-16e, not M1-20.
- (b) A Thunderous weapon on an opportunity attack fires on another
  unit's turn, so the off-turn policy (CL lines 1169-1171) is needed by
  M1-16d and M1-16e, not only by M1-20's Techniques.
- (c) Building the choice once, with the frame change of ruling 1, means
  one save and frame change instead of two.
- (d) `missedBy` and `attackAgainstOther` have no M1 content.
  Counterstroke is the Shade's (M2), and Retort Strike is the Redoubt's,
  "Adopted M2" at level 6 (VG lines 358, 1343; VG line 1810). Their
  hook points are already set (AB line 505; W lines 857-865). Moving a
  carry needs the client (RM line 948 precedent).

### 1.5 Ruling 5: an open Attack action closes when another action starts

The client's ruling: "Starting any other action closes an open Attack
action, and its unused attacks lapse. The turn budget stores one open
action, with its attacks used and allowed. The save version bump is
shared with ruling 1. The six readers that assume one action a turn
count actions, not attacks. Whether a Shove counts as an Attack-action
attack for the off-hand attack moves to the M1-16c questions."

The lead's calls that go with it: movement, bonus actions and free
interactions may come between the attacks of one Attack action (SRD
5.2.1, "Moving Between Attacks"). On an opener the action is spent
(RR10 4.1), and its remaining attacks lapse.

Terms: an Attack action is open while it still has attacks left to
make. The turn budget is the game's record of what a unit has spent
this turn. Unused attacks lapse, meaning they are lost. The six readers
are the six places in the code that check how many actions a unit has
used. The off-hand attack is the extra attack with a second light weapon
(M1-16c). A Shove pushes or knocks down instead of dealing damage. Nick
is the dagger's verb that folds the off-hand attack into the Attack
action.

Reasons:
- (a) At levels 1-3 an Attack action is one attack. Only Nick (M1-16c)
  and Onslaught (M1-20, "One extra action", CL lines 1172-1173) reach the
  question in M1. With this rule Onslaught and Nick cannot leave two
  half-used Attack actions open.
- (b) Six readers hard-code one action a turn: `AbilityUse.Payable`
  (`AbilityUse.cs` line 275), `Denied` (line 309), `Engine.CheckStand`
  (`Engine.cs` line 1092), `CheckEscape` (line 1182), `CombatItems.cs`
  line 329 and `GameState.Includes` (`GameState.cs` lines 1207-1215).
- (c) The Shove question matters only for the off-hand attack, which is
  M1-16c's (RM lines 839-841). SRD 5.2.1's Light extra attack needs an
  attack made with a Light weapon, so under SRD 5.2.1 a Shove most
  likely does not count; W 11.3's
  "at least one Attack-action attack" (W lines 1231-1232) is the text to
  read there.

### 1.6 Ruling 6: trait knowledge in the preview is M1-34's

The client's ruling: "M1-34 also builds the party's knowledge of traits
and resistances for the preview (AB 8.3). An unrevealed trait previews
as normal and is marked uncertain. In M1 the only way to reveal a trait
is to see it in play: Study an enemy (Lore) is M2 (M1-14a owner ruling
3). `KnowledgeLeak` covers it. Nothing changes in M1-16b. The M1-16b
carry 'the ability-choice seam reads the true state; party knowledge is
M1-34' is rewritten."

The lead's call told with it: the weapon ability choice ignores the
target's resistance ladder, so it reads no knowledge state. M1-34 then
never changes a choice, so recorded games still replay the same. W 6.2's Knowledge bullet is
amended to say "the choice reads no knowledge state" (8 item 2).

Terms: a trait is a monster's fixed rule, such as a resistance. The
ladder is the resistance step (immune, resistant, normal, weak).
`KnowledgeLeak` is the fuzz test that the display never shows what the
party does not know.

Reasons:
- (a) AB 8.3 says the preview uses only what the party knows (AB lines
  694-697), but M1-34's Delivers list covers only map knowledge (RM lines
  1721-1731). The preview reads the true ladder today
  (`src/Core/Abilities/Preview.cs` lines 297-305).
- (b) Lore exists in M1 as a skill (RM line 256), but Study an enemy is
  M2 (README line 384; RM lines 505-506), so it cannot reveal anything
  in M1.
- (c) The RM carry (RM lines 907-908) is about the ability choice, not
  the preview. A knowledge-blind choice needs no knowledge state before
  M1-34, and the choice never changes when it arrives.

No M1 content sets a resistance, weakness or immunity yet.

---

## 6. Change rows

Rows WA-1 to WA-61 (WA = weapon attack ruling change row) list every
edit; WA-59 to WA-61 were added after review and sit at the end. Each design edit carries the marker. A row marked **(lead's
call)** puts into the documents a call listed in 8. Rows marked "Code
(M1-16b)" or "Code (M1-34)" are applied by the developer in that step;
the document rows can be applied on one follow-up branch. No version
number is fixed by any row: "bump at build" means the building step
takes the next number. Line numbers are at `9e86a82`. In the Ruling
column, "lead's call n" is item n of section 8, and "stale text" marks a
fix to out-of-date wording that needs no ruling. "Box n" and "test n"
are the numbered checks and runtime tests of the M1-16a plan.

| Row | Target | Change | Ruling |
|---|---|---|---|
| WA-1 | AB 7.1, bullets under the cost table (after line 442) | Add: "The basic weapon attack is the derived Attack ability `act.attack`: cost `attack`, paid as the opening of the Attack action, single target, `weaponAttack: true`. Its dice, type, reach or range, ability and verb come from the active main hand when it is used, and its declaration carries the mode (weapons design 7.5)", with the marker | 1 |
| WA-2 | AB 7.2, Attack row (line 450) | "Attack (Extra Attack at level 5 for martial classes)" → "Attack, through the derived Attack ability `act.attack` (Extra Attack at level 5 for martial classes)", with the marker | 1 |
| WA-3 | W 7.2 rule 8 (lines 749-752) | Add: "The basic weapon attack is the derived Attack ability `act.attack` (cost `attack`, single target, `weaponAttack: true`); it stores no dice, type, reach, ability or verb", with the marker | 1 |
| WA-4 | W 7.5 step 1 (lines 799-800) | Add: "`act.attack` takes the mode as an input: `melee`, `throw`, `improvised` or `unarmed`; reach and launcher follow from the weapon; off-hand, opportunity attack and Receive are set by the pipeline (M1-16c, M1-16d)", with the marker | 1 |
| WA-5 | W 6.2, Monsters bullet (lines 443-447) | After "declares its `ability` in data" add "; each monster weapon at-will is its own `weaponAttack: true` record, with dice, reach and verb from the held item", with the marker | 1 |
| WA-6 | W 20.1, the derived-ability bullet (lines 1985-1989) and the closing bullets (lines 2035-2037) | Lines 1986-1987: "The attack ability is derived, never stored" → "The attack ability is derived, never stored on an item, a family or a hero's ability record; heroes attack through the derived Attack ability `act.attack` (7.2 rule 8)". Line 2035: "Monster at-wills declare `ability` (6.2)" → "Monster weapon at-wills are `weaponAttack: true` records and may declare `ability` (6.2; enemies 5.2); dice, reach and verb come from the held item". Lines 2036-2037: add "A `natural.*` template has no item: it runs the 7.5 pipeline, takes its row's die stepped down for a minion (17.10), counts as trained and never takes Exploit". Marker on each | 1 |
| WA-7 | W 21.1 rule 5 (lines 2102-2103) | "or any record stores an attack ability for a weapon (it is derived, 20.1)" → "or an item or family record, or a `weaponAttack` record held by a hero, stores an attack ability (it is derived, 20.1); a monster weapon at-will may declare one (6.2)", with the marker | 1 |
| WA-8 | W 17.10, after the table (lines 1716-1721) | Add: "A natural template runs the 7.5 pipeline with no item, counts as trained, and never takes Exploit (it is Strength-rolled, 6.3)", with the marker | 1 |
| WA-9 | RM, M1-16 split entry for M1-16b (lines 830-838) | "the attack command and pipeline (W 7.5)" → "the derived Attack ability `act.attack` and the pipeline (W 7.5; M1-16b ruling 1)"; after "the attacks-per-action counter" add "(the open Attack action, ruling 5); the `onHit` step-7 choice (ruling 4); the monster-attack profile seam and `natural.*` attacks (ruling 1); the training query (ruling 2)". Link this record | 1, 2, 4, 5 |
| WA-10 | RM, M1-16b carries: "the attack command (Q2)" (lines 883-884) and "`weaponAttack: true` (critique B3)" (line 897) | Q2: "**Ruled 2026-12-09 (M1-16b ruling 1):** the derived Attack ability `act.attack`, used through `UseAbilityCommand` with a mode input, reusing the opener and targeting machinery". B3: add "a hero-held record stores no ability; a monster weapon at-will may declare one (ruling 1)" | 1 |
| WA-11 | RM, M1-19 Delivers, the M1-14a carry (lines 1098-1100) | Add: "`act.attack`, the derived Attack ability, is granted with the other `act.*` actions (M1-16b ruling 1). Training from the class record (`weaponTraining`, CL 12.1) replaces M1-16b's default of simple and martial (M1-16b ruling 2)" | 1, 2 |
| WA-12 | RM, M1-22 Delivers, "the monster at-will ↔ item link (cross-spec B4)" (line 1238) | Add: "filling M1-16b's monster-attack profile seam: each monster weapon at-will is a `weaponAttack: true` record that may declare `ability`; `natural.*` attacks run the W 7.5 pipeline with the row die stepped down for minions (M1-16b ruling 1); training from the loadout (ENM line 2599) replaces M1-16b's default (ruling 2); check AB 14.5's 'fewer than two at-wills' (AB line 1281) against the one-at-will Whelp (open decisions ruling 3; M1-16b told plainly 5)" | 1, 2 |
| WA-13 | Code (M1-16b): `content/abilities/abilities.json`; `src/Core/Abilities/AbilityDefinition.cs`, `AbilitiesKind.cs`, `AbilityRules.cs`; `AbilityUse.Targetable` (`AbilityUse.cs` line 320); `src/Core/Persistence/CommandLog.cs` (`UseDto`, line 150); `src/Core/Abilities/AbilityFrame.cs` (lines 23-35); `Preview.cs`, `Resolution.cs`; `content/naming/greyed_reasons.json`; `content/strings/en.json`; `CommandError` | Add `act.attack` (cost `attack`, single target, `weaponAttack: true`). The `weaponAttack` key: no `resolve` and no weapon damage on the record; its own extra parts and target spec allowed; a stored ability refused on a hero-held record. `Targetable` gains weapon-derived range (reach, thrown range, launcher range, W 9.1) and `minReach`. New reasons `TooClose`, `NoWeapon`, `LoadingSpent`, each with a greyed row and an `ab.greyed.*` string; `ability.act.attack.name` added to `content/strings/en.json`, as for the other `act.*` records. The log line gains a mode field and its field guard (`CommandLogTests.cs`). The frame gains mode, weapon instance, ability and aim (lead's call 7). Save version, digest and rules version bump at build, once for all 16b state. Tests: preview equals resolution for the attack (box 3); an opener with `act.attack`; save round-trip of a suspended weapon attack; level 5 and 9 fixture units for the Exploit bands. Combat goldens are re-pinned only where the attack path changes them, each re-pin named | 1 |
| WA-14 | Code (M1-16b): a monster-attack profile seam (declared ability, row flat, item); `MonsterWeapons.Die`; `Unit.Rank` | When a unit has a profile, the one-die rule, the minion step and flat-from-row with no ability term apply; keyed on the profile, not on `Faction.Enemy`; `natural.*` records take the row die stepped down for minions, count as trained, never take Exploit. Tested on fixtures (the runtime half of test 15); M1-22 fills it from data (lead's call 13) | 1 |
| WA-15 | W 10.2 (lines 1166-1171) | Add: "Training is a query, never stored on the unit. Until class records (M1-19) and monster loadouts (M1-22) exist, every unit counts as trained in simple and martial families; `natural.*` attacks count as trained", with the marker | 2 |
| WA-16 | RM, M1-16b carries, "unit training and proficiency (Q7; critique C7)" (lines 891-892) | Add "**Ruled 2026-12-09 (M1-16b ruling 2):** a query, never stored; every unit trained in simple and martial until M1-19 and M1-22; the untrained rule built and tested on fixtures; no save bump for it" | 2 |
| WA-17 | Code (M1-16b): a new `Training.IsTrained(rules, state, unit, family)`; callers of `Contests.PrepareAttack` (`src/Core/Stats/Contests.cs` line 34); a test-only rules seam on `RulesContext` | The default answers simple and martial for every unit; `natural.*` answers trained. An untrained fixture loses proficiency (SM line 247); the verb-off half is tested in M1-16c. No save version change for this | 2 |
| WA-18 | W 13 (lines 1279-1289) | After the section mark add "(proficiency: **agreed 2026-12-09, M1-16b ruling 3**)". New bullet: "**Proficiency:** the haft strike counts as a trained blow of the pike and adds proficiency when the unit is trained in the pike's family; other improvised blows never add proficiency (SRD 5.2.1); the unarmed strike always adds it. Exploit, verbs, riders and properties stay off for all three" | 3 |
| WA-19 | AB 7.2, the unarmed and improvised rows (lines 510-511) | Unarmed: add "; adds proficiency". Improvised: add "; no proficiency, except the pike's haft strike, which counts as a trained blow of the pike". Marker on both | 3 |
| WA-20 | SM, the attack bonus row (line 247) | Add "(an improvised blow never adds proficiency, except the pike's haft strike; the unarmed strike always does: weapons design 13, M1-16b ruling 3)" | 3 |
| WA-21 | W 9.5, the launcher-only bullet (lines 1129-1130) | Add: "Its improvised blow adds no proficiency (13), which sets the threat it projects", with the marker | 3 |
| WA-22 | RM, M1-16d carries, the W 9.5 bullet (lines 942-943) | Add: "the opportunity-attack EV of a launcher-only holder reads M1-16b ruling 3 (no proficiency on its improvised blow)" | 3 |
| WA-23 | Code (M1-16b): callers of `Weapons.Improvised` (`src/Core/Items/Weapons.cs` lines 144-149) and `Weapons.Unarmed` (lines 24-27) in the attack setup | Improvised: no proficiency unless the family's `improvised.haftStrike` is true and the unit is trained in it; unarmed: always proficient. Verb, Exploit, rider and properties off. Tests: `WeaponQueryTests` and the runtime halves of tests 9 and 16; the preview property covers all three | 3 |
| WA-24 | AB 7.1, the `onHit` row (line 433) | Add: "On the user's own turn it is a pending decision; on another unit's turn it follows the unit's policy (`never`, `ifKills`, `always`, `ask`; classes design 8.3)", with the marker | 4 |
| WA-25 | W 7.5 step 7 (lines 866-868) | Add: "On the attacker's own turn the choice is a pending decision, saved and restored. On another unit's turn it follows the unit's policy (`never`, `ifKills`, `always`, `ask`; classes design 8.3), for charge properties and Techniques alike", with the marker | 4 |
| WA-26 | `docs/effects-vocabulary.md`, the reserved-costs row (line 379); a new row after line 382 | Line 379: "M1-16b (`onHit`; M1-16a plan call 11)" → "M1-16b (`onHit`: the own-turn choice; the off-turn policy in M1-16d and M1-16e; M1-16b ruling 4)". New row with three cells: (1) "Reaction trigger kinds `missedBy` and `attackAgainstOther`"; (2) "Not in the schema; their hook points are AB 7.2's threatened-zone row"; (3) "M2 (the Shade's Counterstroke, M2-06; the Redoubt's Retort Strike, M2-04; M1-16b ruling 4)" | 4 |
| WA-27 | RM, M1-16b carries, "`onHit`, `missedBy`, `attackAgainstOther` (critique B2)" (line 900) | → "`onHit`: the cost and the step-7 own-turn choice as a pending decision, tested on one fixture effect (M1-16b ruling 4). `missedBy` and `attackAgainstOther` are re-carried to M2 (M2-06, M2-04), hook points unchanged" | 4 |
| WA-28 | RM, M1-16d carries (at the end of the list, after line 949); M1-16 split entry for M1-16d (lines 843-849) | Carries: add "the off-turn `onHit` policy (`never`, `ifKills`, `always`, `ask`; CL 8.3), where an `onHit` charge first fires on an opportunity attack, tested on a fixture charge (M1-16b ruling 4; **lead's call** on the split with M1-16e)". Split entry: after "the move frame" add "; the off-turn `onHit` policy (M1-16b ruling 4)" | 4 |
| WA-29 | RM, M1-16e Delivers (lines 986-995); M1-16 split entry for M1-16e (lines 850-855) | Split entry: add "Thunderous as the first `onHit` content (M1-16b ruling 4)". Delivers: add: "Thunderous is the first content `onHit` consumer: its step-7 choice (M1-16b) and its off-turn policy (M1-16d) on a real record (M1-16b ruling 4)" | 4 |
| WA-30 | RM, M1-20 Delivers (lines 1132-1133) | After "Techniques (Press I, Hew I, Empower I on the M1 verb lines)" add "; M1-20 adds only the Techniques: the step-7 choice is M1-16b's and the off-turn policy M1-16d's (M1-16b ruling 4)" | 4 |
| WA-31 | `docs/roadmap/m2-full-run.md`, M2-06 The Shade (lines 117-130) | Add a **Delivers:** paragraph after **Depends on:** reading "the `missedBy` trigger kind for Counterstroke, hooked at W 7.5 step 6b, after step 6 / 6a in AB 7.2's order (M1-16b ruling 4)" | 4 |
| WA-32 | `docs/roadmap/m2-full-run.md`, M2-04 (lines 90-103) | Add a **Delivers:** paragraph after **Depends on:** reading "the `attackAgainstOther` trigger kind for the Redoubt's Retort Strike (level 6), hooked after W 7.5 step 15 as AB 7.2 sets it (M1-16b ruling 4)" | 4 |
| WA-33 | Code (M1-16b): `src/Core/State/GameState.cs` (`DecisionKind`, line 112); `AbilityRules.cs` line 275; `AbilityUse.cs` lines 280-281; `AbilityFrame`, `Snapshot.cs`, `StateDigest.cs`; `tests/Core.Tests/AbilityRecordTests.cs` line 151 | A new `DecisionKind` for the step-7 choice; the `onHit` cost loads and is payable; the use suspends after the hit and before damage, saved and restored. The `onHit` InlineData leaves the reserved-cost test. Same save bump as WA-13. Tests: a fixture "choose after the hit" test; save and load while it is pending | 4 |
| WA-34 | AB 7.1, bullets under the cost table (after WA-1's bullet) | Add: "An Attack action stays open after its first attack (or an `attack`-cost use) until the unit starts another action or its turn ends; starting any other action closes it, and its unused attacks lapse (M1-16b ruling 5). Movement, bonus actions and free interactions may come between its attacks (SRD 5.2.1, 'Moving Between Attacks'). On an opener the action is spent (M1-10 rulings 4.1) and its remaining attacks lapse", with the marker; the last two sentences are **lead's calls** (8 items 15 and 16) | 5 |
| WA-35 | W 11.3 (lines 1229-1230) | After "use the main-hand weapon" add "; when an Attack action opens and lapses is ability model 7.1 (M1-16b ruling 5)" | 5 |
| WA-36 | RM, M1-16 Delivers, the M1-14a carry (lines 774-777); M1-16b carries, the counter (lines 895-896) | M1-14a carry: add "(ruled 2026-12-09, M1-16b ruling 5: the turn budget stores one open Attack action)". Counter: add "**Ruled (M1-16b ruling 5):** one open Attack action with attacks used and allowed; starting another action closes it; the six readers count actions, not attacks; whether an `attack`-cost use counts for the off-hand trigger moved to M1-16c (WA-37)" | 5 |
| WA-37 | RM, M1-16c carries (lines 909-927) | Add: "whether an `attack`-cost use (Shove, grapple) counts as an Attack-action attack for the off-hand trigger, moved here from M1-16b (M1-16b ruling 5): read W 11.3's 'at least one Attack-action attack' against SRD 5.2.1's Light rule, with open questions ruling 15's SRD check"; "`attacksDeclaredOwnThisTurn` and the other W 20.3 own-turn movement fields, built with Aim (**lead's call**)"; "the untrained rule's verb-off half (W 10.2), on M1-16b's `Training.IsTrained` and its fixture seam (M1-16b ruling 2)". Nick (line 916): "Nick and the attack counter (cross-spec B9)" → "Nick and the attack counter (cross-spec B9); the counter is built in M1-16b (ruling 5); Nick adds its attack to the open Attack action". Q8 (lines 925-926): "the opener and `turnId` (Q8): settled by RR10 4.1 except Aim and Lunge on the opener (critique D1)" → "the opener and `turnId` (Q8): the raise at combat declaration is M1-16b's (M1-16b lead's call 5); Aim and Lunge on the opener stay here (critique D1), and so does Nick on an opener (M1-16b lead's call 15)" | 5 |
| WA-38 | Code (M1-16b): `src/Core/Combat/TurnBudget.cs` (lines 14-16; `OpenerCharge`, line 31); `AbilityUse.cs` lines 21-22 (`ActionsPerTurn`), 275, 309; `Engine.cs` lines 1092, 1182; `src/Core/Items/CombatItems.cs` line 329; `GameState.Includes` (lines 1207-1215); `src/Core/Persistence/Snapshot.cs` lines 829-851; `src/Core/State/StateDigest.cs` line 209 | The budget stores the open Attack action (attacks used and allowed) and the weapon instance used by each action and bonus action (for Loading). The six readers count actions. `ActionsPerTurn` gives way to the per-action counter. Same save bump as WA-13. Tests: a fixture with 2 attacks per action, for Loading (test 11) and Exploit once per turn (test 3); another action closes the open one. **M1-20b:** `Turns.ActionsPerTurn` adds Onslaught's extra action, so two actions in a turn are reachable in play. | 5 |
| WA-39 | W 6.2, the Knowledge bullet (lines 436-438) | → "**Knowledge:** the choice reads no knowledge state. It ignores the target's resistance ladder, so it never shows a hidden trait, and party knowledge (M1-34) never changes it", with "(**lead's call**; told to the client with M1-16b ruling 6)" | 6 |
| WA-40 | AB 8.3, the preview bullet (lines 694-697) | Add: "Built in M1-34. In M1 the only reveal route is 'seen in play': Study an enemy (Lore) is M2 (M1-14a owner ruling 3)", with the marker | 6 |
| WA-41 | RM, M1-16b carries, "the ability-choice seam reads the true state; party knowledge is M1-34 (synth §4)" (lines 907-908) | → "the ability choice ignores the target's ladder and reads no knowledge state (W 6.2; M1-16b ruling 6); trait knowledge in the preview is M1-34's" | 6 |
| WA-42 | RM, M1-34 Delivers (lines 1721-1731) and Done-when (lines 1733-1740) | Delivers: add "the party's knowledge of traits and resistances for the preview (AB 8.3): an unrevealed trait previews as normal, marked uncertain; in M1 revealed only by being seen in play (M1-16b ruling 6)". Done-when: add "[ ] `KnowledgeLeak` covers trait knowledge in the preview (a case with a hidden resistance)" | 6 |
| WA-43 | `docs/roadmap/m2-full-run.md`, M2-22 Exploration, full (lines 382-392) | Add a **Delivers:** paragraph after **Depends on:** reading "Study an enemy (Lore) reveals traits and resistances for the preview (AB 8.3; M1-16b ruling 6)" (**lead's call** on the step) | 6 |
| WA-44 | Code (M1-34): `src/Core/Abilities/Preview.cs` lines 297-305 | The preview reads the party's known ladder step through `IKnowledgeQuery`, never the true one; uncertain marking. Test: a `KnowledgeLeak` case. The weapon ability choice is untouched | 6 |
| WA-45 | W 6.2, the formula bullet (lines 430-435) | Add: "Hit and crit chances are counted in faces out of 400, as the preview does, so there are no false ties. Exploit counts only if the turn's Exploit allowance is unspent at step 3. Precision cannot change the choice (launchers roll Dexterity only)". WA-39's rewrite drops "a monster uses the true state" (line 438), dead text since monsters declare their ability (**lead's call**; 8 item 2(d)) | lead's call 2 |
| WA-46 | W 7.5 step 8 (lines 869-871); W 6.2 (lines 451-452) | Step 8: "minimum 1" → "each part at least 1 (DH 20.3); the ability term, Precision and every flat term sit on the weapon-dice part, and Exploit is a dice-only part of the same type". 6.2: "Total damage of a hit is at least 1 unless immune" → "Each damage part of a hit is at least 1 unless immune (DH 20.3), so a non-immune Exploit hit deals at least 2" (**lead's call**) | lead's call 3 |
| WA-47 | W 20.3, turn ids (lines 2067-2069) | "rises by one at the start of every unit's turn" → "rises by one at the start of every unit's turn, and once at combat declaration before an opener resolves (M1-10 rulings 4.1)" (**lead's call**) | lead's call 5 |
| WA-48 | RM, M1-16b carries, "Exploit and `turnId`" (lines 887-888) | Add "`turnId` is raised also at combat declaration, before an opener, so the opener's Exploit allowance is fresh; this takes Q8's `turnId` half from M1-16c (**lead's call**; WA-37)" | lead's call 5 |
| WA-49 | W 20.3, events (lines 2081-2085); W 7.5 step 15 (lines 906-907) | Events: `AttackDeclared{source, target, attackMode, rollMode, aim, ability, weapon}` (`weapon` null for unarmed), raised after the roll-mode fold and before the reaction window and `AttackRolled`; `ExploitApplied{source, dice, dieSides, viaAim}`, raised at step 15 immediately before `AbilityResolved` for that target. Note the fields added to W 20.3: `rollMode`, `aim`, `dieSides`; the single "mode" becomes `attackMode` (**lead's call**) | lead's call 6 |
| WA-50 | W 15.1, band value (lines 1340-1348); W 9.2 (line 1069) | 15.1: add "+ Precision's byBand on a launcher, when enabled (6.5)". 9.2: "`pointBlank` tag" → "`pointBlank` field (20.1)". Wording fixes only | lead's call 14; stale text |
| WA-51 | Code (M1-16b): a monotonic `TurnId` on `GameState` (not `CombatState`); `lastUsedTurnId` per key on the unit | Raised at each unit turn start and once at combat declaration before an opener; Exploit uses the key now (Graze, verbs and the off-hand later). Until M1-22, +1 per unit turn. Same save bump as WA-13, with digest and rules version. Tests: test 3's Exploit half; an opener's Exploit does not block the first turn's | lead's call 5 |
| WA-52 | Code (M1-16b): the `AttackDeclared` and `ExploitApplied` events; `Resolution.cs` (lines 41-45); `dungeon-ttrpg/scripts/GameController.cs` (the quiet cases, lines 159-195) | Events as in WA-49. Quiet client cases, as M1-13b, M1-14b and M1-15b did. Neither is a rule event, so Snapshot's held-event set is unchanged (M1-16d's) | lead's call 6 |
| WA-53 | Code (M1-16b): `src/Core/Items/WeaponsTuning.cs` (lines 201-207 and 268-283); `src/Core/Items/MonsterWeapons.cs` (`BandEvPermille`, line 70; the comment at line 8); weapon and family loaders | `.dice[i]` count, `versatileDice`, family `improvised.dice[i]` and each `exploitDiceByBand` entry at most 20; refuse `dice.Length > 1`; refuse `precisionLaunchers.byBand` above [1, 2, 3] (W lines 613-616). The derived attack's part list is checked when it is built, or proved by a static worst-case test. `WeaponsTuning.PrecisionAt(level)`; `BandEvPermille` gains a launcher input, and the line-8 comment of `MonsterWeapons.cs` is rewritten as built. Test 4 "on" through a fixture tuning | lead's calls 4, 14 |
| WA-54 | Code (M1-16b): `Weapons.AttackAbilities` (`Weapons.cs` lines 64-73); ranged in melee; Loading; Strained | `AttackAbilities` takes the mode, so a thrown finesse non-light weapon rolls Strength. Ranged in melee reads `Sight.CanSee` (precedent `AbilityUse.cs` line 540); Surprised counts, Stunned does not. Loading refuses a second attack with the weapon in one action or bonus action (`LoadingSpent`). Strained gives disadvantage on every attack with the item, haft and improvised included, never unarmed, and is not gear-sourced. Improvised and unarmed attacks are both always offered, with the AI scoring them. Fixture tests for the M1 halves | lead's calls 8, 9, 10, 11, 12 |
| WA-55 | Code (M1-16b): the `onHit` and counter texts: `AbilityRules.cs` line 275; `AbilitiesKind.cs` lines 19 and 101; `AbilityDefinition.cs` lines 47 and 57; `AbilityUse.cs` lines 21 and 280-281 | Messages and comments that say `onHit` is "reserved to M1-16b" or that the counter is "M1-16b's" are rewritten as built; the `Payable` throw names only M1-20 (`onEvent`) | 4, 5 |
| WA-56 | Code (M1-16b): stale Strained texts: `src/Core/Items/Weapons.cs` lines 121-123; `tests/Core.Tests/WeaponQueryTests.cs` lines 145-147 | Weapons: "(plan call 7; open owner question (a))" → "(open questions ruling 1)". Test: drop "This flips if the owner picks AR 7.1's 'no gear' Strength (open owner question (a))" and rename the case `strength_0_with_plus_1_gear` (ruled by open questions ruling 1). No behaviour change | stale text |
| WA-57 | README, M1-16a owner question (a) (lines 915-916); the plan (line 1151) | "(call 7; cross-spec B2; the AB 7.2 weapon-Strained row)" → "(call 7; cross-spec B2)". There is no AB 7.2 weapon-Strained row: AB line 500 is the armour row | stale text |
| WA-58 | README, M1-16a ruling 1 (lines 826-827); OQ record, Told plainly item 11 (lines 301-304) | README: add "The M1-16b questions were ruled 2026-12-09 ([M1-16b rulings record](../superpowers/specs/2026-12-09-m1-16b-rulings-design.md))". OQ item 11: add "**Superseded 2026-12-09:** ruled by open decisions ruling 1" | stale text |
| WA-59 | RM, M1-16b carries, "improvised, unarmed and haft attacks" (line 893) | Add "**Ruled 2026-12-09 (M1-16b ruling 3):** the haft strike counts as a trained blow of the pike; other improvised blows never add proficiency; the unarmed strike always does" | 3 |
| WA-60 | RM, M1-16b carries settled by lead's calls: line 885 (the derived ability choice); line 886 (the min-1-per-part question); lines 889-890 (ranged in melee, thrown, Loading; Strained); lines 898-899 (`AttackDeclared` and `ExploitApplied`); lines 901-902 (test 4 and Precision); lines 904-906 (the die-count bound) | Line 885: add "(M1-16b lead's call 2, section 8: knowledge-blind, chances counted out of 400)". Line 886: "the min-1-per-part question (critique C1)" → "min 1 per part (critique C1): flats on the weapon-dice part, Exploit a dice-only part, each part at least 1 (M1-16b lead's call 3, section 8)". Lines 889-890: add "(M1-16b lead's calls 8, 9, 11, 12, section 8)". Line 899: "`CommandLog` allow-lists" → "the `CommandLog` command field guard (WA-13)", and add "(M1-16b lead's call 6, section 8)". Lines 901-902: add "(M1-16b lead's call 14, section 8)". Lines 904-906: add "(M1-16b lead's call 4, section 8)" | lead's calls 2, 3, 4, 6, 8, 9, 11, 12, 14 |
| WA-61 | CL 8.3, the Technique off-turn policy (`docs/superpowers/specs/2026-11-17-classes-concepts-design.md` lines 1169-1171) | Add: "`onHit` charge properties follow the same policy on another unit's turn (weapons design 7.5 step 7)", with the marker | 4 |

---

## 7. Told plainly

1. **An Exploit hit always deals at least 2** unless the target is
   immune. Exploit is its own damage part (W 6.3), each part deals at
   least 1 (M1-09 owner ruling 1; DH 20.3), and every fixed bonus or
   penalty (a flat term, such as the Strength modifier) sits on the
   weapon-dice part, so a negative Strength cannot reduce the Exploit
   dice below 1 (WA-46).
2. **One save version bump at build covers all 16b state:** the ability
   frame's mode, weapon, ability and aim; `turnId` and its keys; the open
   Attack action; and the `onHit` decision. The rules version and digest
   rise with it. No number is fixed here. Combat goldens are re-pinned
   only where the attack path changes them, each re-pin named (WA-13).
3. **Ruling 1 confirms a shape, not a new idea.** The roadmap, AB 14.3
   and W 7.2 rule 8 already made the attack an ability. What is new is
   the monster clause and the natural-attack clause, which the briefs
   had missed.
4. **Ruling 3 follows SRD 5.2.1, not the brief.** Hitting someone with a
   bow adds no proficiency, so a launcher-only holder's threat is
   weaker (W lines 1129-1130). That feeds the opportunity-attack value in M1-16d
   (WA-22). Monster bands do not move.
5. **AB 14.5's check may reject the Whelp.** AB 14.5 rejects a unit
   with "fewer than two at-wills" (AB line 1281), and the M1 Whelp has one (OD ruling
   3). Ruling 1 does not depend on that line. It is flagged for M1-22
   (WA-12), not fixed here.
6. **Ruling 4 moves carries.** The off-turn `onHit` policy moves from
   M1-20 to M1-16d and M1-16e, and `missedBy` and `attackAgainstOther`
   move to M2. Thunderous, not a Technique, is the first M1 `onHit`
   content.
7. **The ability choice ignores resistances.** This overrides the RM
   carry that said the choice "reads the true state" (RM lines
   907-908). Because the choice reads no knowledge, M1-34 cannot change
   any choice or make a recorded game replay differently when it
   arrives.
8. **In M1 nothing can reveal a trait except seeing it.** Study an enemy
   is M2. No M1 content sets a resistance today, so the M1-34 work is
   proven on fixtures until M1-22 content has one.
9. **The opener now raises `turnId`.** This takes the `turnId` half of
   M1-16c's Q8 carry into M1-16b and amends W 20.3's "at the start of
   every unit's turn" (WA-47, WA-48). RR10 4.1 is respected: flags from
   the opener still clear at the first turn.
10. **Ruling 2 changes no M1 play.** The default matches the Vanguard
    and every M1 family exactly. Only fixtures see an untrained attack.
11. **Several rules are fixture-only in M1:** the untrained attack,
    Loading's refusal (Extra Attack is level 5; Nick is the dagger's
    verb; the light crossbow is not light), Strained, and Precision when
    it is switched on.
12. **The Shove question is not answered.** It moved to M1-16c (WA-37).
    SRD 5.2.1 likely says a Shove does not trigger the off-hand attack.
13. **The cited critique files are missing.** The critique, synthesis,
    cross-spec and code-carries reviews are not in the repository. The
    briefs checked each carry against the designs and the code instead.
14. **Version numbers are not fixed here.** M1-16b takes the next save,
    rules and digest numbers when it is built.

---

## 8. Lead calls

These fill gaps the client's answers leave. They were not put to the
client separately; each is marked **(lead's call)** where it appears.
Items 1-15 are the briefs' Part B as the critic corrected it. Items
16-18 come from the rulings' texts (ruling 5's lead's call; the M1-16d
and M1-16e split of ruling 4; the M2 step for the Lore reveal of ruling
6) rather than the briefs' Part B.

1. `weaponAttack: true` load rules: no `resolve` and no weapon damage on
   the record; its own extra damage parts and target spec allowed; a
   stored ability refused except on a monster weapon at-will. A
   `weaponAttack` ability with cost `action` is not the Attack action
   unless it says so (W lines 1233-1235). `AttackResolve(AttackSpec)`
   (the code path for spell-like attacks) stays for non-weapon attacks
   only (1.1; WA-7, WA-13).
2. The ability-choice formula (W 6.2): (a) it ignores the target's
   ladder and reads no knowledge state, because there is no knowledge
   state until M1-34 and the choice then never changes; (b) Exploit
   counts only if the turn's allowance is unspent; (c) chances counted
   as exact outcomes out of the 400 possible pairs of d20 rolls, ties to
   Dexterity; (d) "a monster uses the true state" is dead text and goes
   with WA-39's rewrite; (e) Precision cannot change the choice (1.6;
   WA-39, WA-45).
3. Flat terms sit on the weapon-dice part (part 0); Exploit is a
   dice-only part. W 7.5 step 8 and W 6.2 line 451 are reworded (7 item
   1; WA-46).
4. The dice bound: at most 20 dice per group, and `dice.Length > 1`
   refused until a design gives several groups a meaning; the derived
   attack's part list is checked when it is built, or proved by a static
   worst-case test (WA-53).
5. `turnId` is an id on `GameState` that only ever rises, raised at
   each unit turn start and once at combat declaration before an opener. Aim and Lunge
   on the opener stay M1-16c's (critique D1) (7 item 9; WA-37, WA-47,
   WA-48, WA-51).
6. `AttackDeclared` and `ExploitApplied` take the fields and order in
   WA-49; `ExploitApplied` is at W 7.5 step 15, just before
   `AbilityResolved` (WA-49, WA-52).
7. The ability frame carries mode, weapon instance, ability and aim in
   M1-16b. `aim` is always false in M1-16b; `attacksDeclaredOwnThisTurn`
   and the other W 20.3 own-turn movement fields are built in M1-16c
   with Aim (WA-13, WA-37).
8. Loading is derived from the turn budget's weapon record per action;
   it applies to the action and the bonus action (a reaction is one
   attack); the refusal `LoadingSpent` stays fixture-only in M1 (it
   needs two attacks in one action); since M1-20b Onslaught's second
   action shoots again in play (WA-38, WA-54).
9. Strained applies to every attack with the Strained item, the haft
   strike and improvised blows included, never unarmed; it is not
   counted as a gear-sourced roll-mode effect under the armour design's
   cap (AR-40) (WA-54).
10. Improvised and unarmed attacks run W 7.5 with verb, Exploit, rider
    and properties off; both are always offered, with the AI scoring
    them; a pike at distance 1 uses its haft strike automatically; a focus's bash is M2 (1.3;
    WA-23, WA-54).
11. A thrown attack's ability follows the mode (WA-54).
12. Ranged in melee: "can see" means a clear line of sight on the map
    (`Sight.CanSee`); Surprised counts and Stunned does not; M1-16b tests the M1 half (WA-54).
13. The monster-attack profile seam is keyed on the presence of a
    profile, tied to M1-22's at-will ↔ item link, and includes
    `natural.*` (1.1; WA-12, WA-14).
14. Precision: `PrecisionAt(level)`, a flat on the weapon-dice part
    (part 0) not doubled, a launcher input to `BandEvPermille`, and `byBand` above [1, 2, 3]
    refused at load (WA-50, WA-53).
15. The opener spends the action, so its remaining attacks lapse; Nick
    on an opener is M1-16c's (1.5; WA-34, WA-37).
16. Movement, bonus actions and free interactions may come between the
    attacks of one Attack action (SRD 5.2.1) (1.5; WA-34).
17. The off-turn `onHit` policy is built in M1-16d on a fixture charge;
    Thunderous in M1-16e is its first content (1.4; WA-28, WA-29). Built
    in M1-16d-2 (`never`, `always`; `ifKills` and `ask` M1-16e, owner
    answer 13) **(agreed 2026-12-10, M1-16d owner answer 13)**.
18. The Lore reveal of traits goes to M2-22 (1.6; WA-43).
