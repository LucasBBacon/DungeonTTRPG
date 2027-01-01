# M1 Vertical Slice

**Question it answers:** Is the loop fun? Does the effects system hold?
(MAIN 9)

**Scope:** one class (the Vanguard, Weaponmaster subclass) at levels 1–3,
solo; one generated floor (floor 1, the Kennel Wood); three enemy types
(Kennel Mastiff, Huntsman, Poacher) plus the minion (the Kennel Whelp;
open decisions ruling 3); one boss (Old
Ragged in the Den); basic loot; permadeath. No companions, camp, hub,
species, multiclassing, riders or mid-floor resume.

**Saves in M1:** safe-point run saves only. The mid-floor suspend slot is
M2 (SV-14, XI-28). Mid-floor reload is therefore possible in M1; this is
accepted for the slice and is not a bug.

**Sign-off checklist:** SV 7 "M1" (reproduced as the M1-END step).

**Fixtures:** where a step must be tested before the system that normally
feeds it exists, it uses a hand-built fixture (a test room, a test
monster). The real input replaces the fixture in the later step named.

Abbreviations and step format: see the [index](README.md).

---

## Phase A: Foundations

These steps rework M0 to meet the approved seeds and validation design
before any new rules are written. Everything later depends on them.

### M1-01 Project layout and build guards

**Goal:** The repository matches the agreed project layout and the build
enforces the determinism rules at compile time.

**Implements:** MAIN 6.1; SV DS11, 9.5; SV-28.

**Depends on:** M0-END. (D-01 ruled: MAIN 6.1 now names
`dungeon-ttrpg/`; this step creates `content/` and `src/Sim`.)

**Delivers:**
- Folder layout per D-01 (content folder, empty `Sim` console project in
  `Dungeon.sln`).
- A Roslyn analyzer in the build that bans, inside Core: `float`,
  `double`, `decimal`, `System.Random`, clocks, `GetHashCode`, enumeration
  of `Dictionary`/`HashSet`, unstable sorts, culture-sensitive
  comparisons, Godot references.
- `FloorDiv`/`FloorMod` helpers.
- Checked arithmetic (`CheckForOverflowUnderflow`) in Debug and CI builds,
  with a mechanism to exempt one named file (the key-algebra file).

**Done when:**
- [ ] One test fixture per banned construct fails the build with a
  message naming the rule.
- [ ] Core, tests and the Godot project build clean with the analyzer on.
- [ ] `ArchitectureTests` still pass; MAIN 6.1 and the repository agree.

**Out of scope:** the hostile-environment nightly (M1-40).

### M1-02 Key algebra

**Goal:** Replace PCG32 with the SplitMix64 key algebra every random draw
in the game is derived from.

**Implements:** SV 4.1, 4.2 (path grammar), K-rules; SV-1, SV-7, SV-8;
MAIN 6.3.

**Depends on:** M1-01.

**Delivers:**
- `Mix`, `LabelId` (FNV-1a-64), `Absorb`, `Derive`, `Draw`, `Bound`
  (multiply-shift, asserts n ≥ 1), `H`, `D20` in one `unchecked` file,
  unsigned indices only.
- Keyed sorts with an ordinal-id tiebreak.
- 60-bit `runSeed`; no salt option (SV-7).
- `Pcg32` removed; M0 callers moved to the new API.
- `Engine.DrawBoons` rewritten to a fixed draw count (no rejection loop).
- Snapshot `saveVersion` bumped; M0 snapshots rejected with the typed
  version error.

**Done when:**
- [ ] `KeyAlgebraVectors` (SV 4.1 vector table) pass on Windows and Linux.
- [ ] The same vectors pass under the checked-arithmetic debug build.
- [ ] A test proves `DrawBoons` makes the same number of draws for every
  seed.
- [ ] All M0 behaviour tests (movement, decisions, replay) pass on the
  new generator.

### M1-03 Canonical writer and digests

**Goal:** One binary serialiser produces every digest and journal delta.

**Implements:** SV 4.5.

**Depends on:** M1-02.

**Delivers:** `CanonicalWriter` (schema ordinals, sorted collections,
length prefixes) and SHA-256 digests over its bytes.

**Done when:**
- [ ] Round-trip and byte-stability tests pass on both OSs.
- [ ] Reordering an input collection does not change the digest (test).

**Out of scope:** the pinned `FloorStatic` vector (M1-33, once the floor
schema locks).

### M1-04 Content pipeline and validator framework

**Goal:** Game data loads from JSON with stable IDs, fails loudly when
wrong, and every check in the designs has a place to live.

**Implements:** MAIN 6.5; SV DS13, 5.1–5.3, 9.1, 4.6 (hashes); SV-19
(partial), SV-20 (model); NP staging ("M1 records").

**Depends on:** M1-03.

**Delivers:**
- Core content loader (System.Text.Json into integer types, ASCII rule
  strings, canonical p/q rationals).
- Load errors name the file and the field.
- `manifestHash`, `displayHash`, `genContentHash` computed at build time.
- Validator framework: qualified ids `Vn.Name`, phases s/g/r/t,
  `CheckRow`/`ReportRow`/`ArmRow` registries, build tiers 0–6 with
  caching keyed on each check's read set.
- `V7.NameRegistry` loaded from the naming pass name list.
- V24 static rows r1, r2, r6; the check that every greyed-reason id has a
  display key.

**Done when:**
- [ ] A missing field, a bad reference and a duplicate id each fail the
  build with file and field named (fixture per case).
- [ ] Content validation runs as part of `dotnet test`.
- [ ] V19s `ClassDeclared`: every registered check declares one failure
  class.
- [ ] V24 r1, r2, r6 pass.

### M1-05 Stream registry and draw ledger

**Goal:** Every random stream is a registered row, opened only through a
handle, with its draw count checked.

**Implements:** SV 4.2, 4.3, 9.1, DS1–DS3, DS15; SV-2, SV-31.

**Depends on:** M1-04.

**Delivers:**
- `content/registry/streams.json` (`StreamRow`: path, count class, count,
  stage, retry scope, owner, wave).
- Source-generated stream handles; an unregistered path does not compile.
- Fresh streams per stage run; `DrawLedger` closed at each stage end.
- M1 rows registered: `route` stub, `floor`, `attempt`, `layout`,
  `dressing` (display side), `terrain` (with `hzTagMax` reserved), `traps`
  (+`retry1`), `encounters/plan`, `encounters/place` (+`retry1`),
  `trapsResolve` (+`retry1`), `checks` (`h:object`, `h:save`, `h:notice`,
  `h:steal`, `h:lurkStealth` reserved and inert; `h:roll` reserved and
  inert ([M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 2.1; **lead's call**)), `combat`,
  `loot/floor` blocks, `lootPlan` (`lineRoll` registered in M1-33,
  D-13, open decisions ruling 8;
  `bossCard` registered with `wave: M2`, inert, per D-08), `loot/run`.
- Inert rows: a row whose registry wave is later than the build's wave
  is expected to draw 0 (R-SEED-3 as amended by D-08).
- The M0 shrine stream `loot/shrine` (sequential-saved, added by M1-02 for
  the demo boons and not in SV 4.3) is either registered or removed with
  the shrine; it must not stay an unregistered path.

**Done when:**
- [ ] V19s stream-row completeness, `DomainDisjoint` and the 64-bit
  collision scan pass.
- [ ] The DrawLedger expects 0 draws on `loot/lootPlan/{N}/bossCard/*`
  in an M1 build, and a draw on it fails (test).
- [ ] A fixture stage that draws a different count from its row raises
  `DrawLedgerMismatch` (test).
- [ ] V19t `StreamIndependence` passes.

**Out of scope:** V19s completeness over stages, checks and reports
(M1-27, once the stages exist); stream counts fixed by D-10 (open
decisions ruling 6; `hzTagMax` in M1-30; traps formulas in M1-30).

### M1-06 Reproducibility key and run configuration

**Goal:** Every run is identified by a key that fixes everything that can
change its outcome.

**Implements:** SV 4.6; MAIN 6.6; SV-12 (fields only), HL-14.

**Depends on:** M1-05.

**Delivers:**
- Key (`runSeed`, `genVersion`, `manifestHash`, `configHash`,
  `unlockHash`); `rulesVersion` and `saveVersion` in saves.
- Run config snapshot type with reserved `difficulty.tier`, `boons[]`,
  `nightmareTier`, `runModifierId`; `route.floorCount` = 1 (in the
  snapshot and so in `configHash`; D-08).
- V22 registered with only row (m) live.

**Done when:**
- [ ] V19t `ConfigHashCoversRunConfig` passes.
- [ ] V22t (m) `RunModifierIdInConfigHash` passes.
- [ ] The same key twice gives byte-identical state (test).

**Out of scope:** the GS0.2 snapshot stage itself (M1-27).

---

## Phase B: Rules core

The combat rules, built and tested headless. The effects system is the
milestone's main technical risk (MAIN 6.4); it comes first.

### M1-07 Effects system

**Goal:** Every rule exception is a modifier or a trigger, folded and
fired the same way whatever its source.

**Implements:** MAIN 6.4; SM 3, 9; AB 6.1, 6.2, 14.3–14.4; CO 6.7,
17.1–17.2; DH 20.3–20.4.

**Depends on:** M1-06.

**Delivers:**
- The modifier and trigger vocabulary (builders' call, AB 18, CO 23),
  written up in `docs/`.
- Effect-folding queries: nothing derived is stored.
- Non-stacking and same-number rules.
- Trigger order: priority, then source unit order, then creation order.
- C# hooks referenced from data by ID.

**Done when:**
- [ ] Unit tests for folding, non-stacking, the same-number rule and
  trigger ordering pass.
- [ ] A test effect defined only in JSON (no new C#) changes a derived
  number and fires a trigger.
- [ ] The vocabulary document is approved by the other developer in the
  step's pull request.

### M1-08 Stats and contests

**Goal:** Units have abilities, derived numbers, saves and skills, and
every contest is one d20 roll on the combat stream.

**Implements:** SM 5.1, 6, 7.1–7.2 (M1 skills), 9; DH 9 (crits).

**Depends on:** M1-07.

**Delivers:**
- Six abilities as single modifiers; every SM 6 derived number except
  trap sense, max HP and Recovery (M1-09), carrying capacity (M1-15),
  guile (M1-22), and armour class beyond the unarmoured row (M1-17)
  (owner ruling 2026-11-27).
- Three saves; attack, save and skill-vs-unit contests.
- Natural 20 and natural 1 on attack rolls only.
- Initiative d20 + Int, ties by Int then unit order.
- M1 skills: Athletics, Acrobatics, Stealth, Mechanics, Perception,
  Intimidation, Leadership (the skill only; Rally does not roll it, D-16
  resolved 2026-12-04), Medicine (rest bonus only), Lore.
- `combat` stream as a saved sequential counter.

**Done when:**
- [ ] SM 11 unit tests for each derived number and the non-stacking rule
  pass.
- [ ] Natural 1 and 20 tests pass.
- [ ] A replay of a scripted contest sequence is identical.

### M1-09 Damage and HP

**Goal:** Damage and healing follow the single normative damage function.

**Implements:** SM 8.3–8.4, 9; AB 9.1 (M1, no riders); DH 7, 8, 9, 15.2,
20.3; DH-4, DH-5, DH-6.

**Depends on:** M1-08; precondition D-02 (crit wording).

**Delivers:**
- Typed damage parts; the ladder (weak, normal, resistant, immune) and
  traits.
- The DH 20.3 damage function in its normative order.
- Max HP = 11 + L × max(1, tier + Con); Recovery = 4 + 2L + Con (min 1).
- Crits roll all damage dice twice.

**Done when:**
- [ ] SM 11 ladder and order-of-operations tests pass.
- [ ] The DH 7.1 reference table (18/25/32) is reproduced by test.
- [ ] Crit wording checked against SRD 5.2.1 (recorded in the issue).

### M1-10 Turns, combat lifecycle and death

**Goal:** Fights start, run turn by turn and end in the fixed orders the
designs give, and the hero's death ends the run.

**Implements:** AB 6.2, 6.4, 6.9, 7.1, 14.2; DH 10, 20.5; CO 5.5;
DH-15, DH-18; TL-8.

**Depends on:** M1-09.

**Delivers:**
- The turn loop: the initiative order stored at combat start, the
  current turn and the round, End Turn, and moves in combat that spend
  the mover's movement and are refused out of turn; the turn-start and
  turn-end steps stay empty for M1-12 (owner rulings 2026-11-27).
- Turn budget: move, action, bonus, reaction, free interaction.
- Pools store spent count only; refill tags `turn`/`fight`/`rest`/
  `camp`/`never`; one camp spend per unit per turn.
- `combatActive`; combat-start resets; combat-end order (turn end →
  `combatOnly` ends → get-ups → XP and level-ups → flag false).
- The combat-end level-up seam (step 4 of the combat-end order) and
  `HitPoints.RaiseLevel`, which adds the HP increase and never refills;
  M1-21f (built) pays the experience in step 4, and asks about the
  level-up right after `CombatEnded` (DH 20.5, as built).
- `RunEnded{cause, killingEventId?}`, cause `heroDeath` (with
  `killingEventId`), `victory`, or `unravelled` (reserved, M2); every
  command rejected after it (DH 10.1 as amended by D-08).
- Out-of-combat 1-HP floor; undetected-trap floor with
  `detectionAtFire`; the `PartyInstantDeath` denylist.

**Done when:**
- [ ] AB 16 tests for each refill tag and the camp-spend rule pass.
- [ ] DH 21.4 property tests pass (floors before the save chain; HP 5 +
  undetected trap 10 → HP 1, `DamageClamped{undetectedTrap}`, the save
  chain never reached; the temporary-HP half is owned by the Later entry
  [Bolstered](m4-breadth.md#bolstered-temporary-hp-dh-14) (D-17)) (owner
  rulings 2026-11-27).
- [ ] Scenario "hero dies alongside the last enemy" ends the run (test).
- [ ] An opening ambush strike counts as in-combat damage (test).

### M1-11 Abilities, reactions and areas

**Goal:** Every action goes through one UseAbility pipeline, with
reactions and area targeting.

**Implements:** AB 7.3, 8.1–8.2, 14.3, 14.6, 15.4; DH 20.5.

**Depends on:** M1-10; decision D-19(b) (resolved 2026-11-27, [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 4
and 5).

**Delivers:**
- Declared → validated (one reason code) → cost paid → targets locked →
  per target → resolved; combat-start step before cost.
- Reaction policies `always`, `ifItChangesOutcome`,
  `whilePoolAtLeastHalf`, `never`, plus "ask me" (a pending decision).
- Burst, cone and line areas (Chebyshev, equal cones in 8 directions,
  row-by-row square order, area-origin line of sight, friendly fire
  unless `selective`, 25-square cap at levels 1–6).
- Preview query that shares the resolution code.
- Combat start steps 6 to 9 of the [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) section 5: a "before
  round 1" marker (not `TurnVacated`); `CombatStarted`, then the held
  condition and surprise messages; an opener validated at declaration
  (a refused opener starts no fight and costs nothing), charged to the
  striker's round-1 turn (action and once-per-round spends charged;
  movement and bonus action kept), resolved, then `EndIfWon`; the
  per-unit "opener charged, first turn not yet started" mark and the
  first-turn rule. The command that declares an opener takes no
  out-of-combat tick (record 8 item 4).
- Snapshot v8, the state digest shape and `GameState` validation for the
  marker and the mark, unit abilities, reaction settings and the
  suspended-resolution frame; RulesVersion 3.
- `CanSee` (integer symmetric shadowcasting, walls only) (owner ruling
  2026-11-27).

**Done when:**
- [ ] Property test: preview equals resolution (AB 16).
- [ ] Cone and burst tests in all 8 directions pass.
- [ ] The AB 14.5 validator "reaction has no automatic policy" passes,
  and an area over 25 squares at level ≤ 6 fails content validation
  (fixture).
- [ ] The M1-11 opener tests of the [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 6.3 pass, and
  `CombatScenarioTests` goes through the new path.

### M1-12 Conditions core

**Goal:** Conditions apply, tick and end on one clock through one
pipeline.

**Implements:** CO 5, 6, 7.2, 9, 17; C1; CO 5.7, 6.6.

**Depends on:** M1-11.

Planned as two PRs: M1-12a (clock and carry-overs) and M1-12b (pipeline,
relations, guards, property tests) (owner ruling 2026-11-28).

**Delivers:**
- Global phase counter, `appliedPhase`, the wearer clock (C1), own-turn
  rule, turn-start and turn-end step order (CO 5.4).
- One instance per condition; re-application by effective end.
- The 9-step application pipeline and entry-point table; all relation
  kinds; `ConditionEnded`/`ConditionResisted`.
- Control guards: Steeled, lost-turn-start cap leading to Unyielding,
  composite lockout, depth gates, party composure, hard exclusivity.
- Test-only fixture conditions covering every relation kind and duration
  model (CO 18.1).
- The CO 5.5 combat-start condition step ([M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 5, step 2),
  placed before the surprise grant and before initiative.
- **Done in M1-12a:** Hold a suspended ability use's earlier events until the use completes,
  before any trigger can change state a resumed resolution reads (effects
  and flags, HP, position, pools, reactions), whatever the trigger's
  action (`applyEffect` included, not only damage or a reaction spend).
  Today an "ask me" suspension dispatches the use's events so far in the
  suspending command, so their triggers fire mid-use; the reaction policy
  alone then changes the outcome ("never" and "ask me" resolve the same
  use differently), not only the frame's validity. Dispatch the held
  events, then the resumed ones, in the command that completes the use,
  both in `Engine.Apply` and in the opener path (snapshot and digest gain
  the held list). M1-12 is the first step whose content can do this
  (M1-11 final review C1).
- **Done in M1-12a:** Preview an opener on the state after combat start (or document the gap)
  once combat-start conditions exist (M1-11 final review).
- **Done in M1-12b** (carried from M1-12a): a fight won by a trigger
  answering a round-end event is stopped before the next `TurnStarted`
  (`EventEndTests`); the party band of an out-of-combat list on a party
  holder (`PipelineTests`, `CombatStartConditionTests`); the condition
  events raise the rule events `conditionApplied` and `conditionEnded`
  (`EventEndTests`). The difficulty carry is `ConditionCarryTests`.

**Done when:**
- [x] CO 20.2 clock edge-case and pipeline-order tests pass (`ClockTests`,
  `TickClockTests`; `PipelineOrderTests`, `PipelineTests`,
  `ControlGuardTests`, `UnyieldingTests`, `RelationStepTests`).
- [x] Each entry point skips exactly its listed steps (`EntrySkipTests`).
- [x] Property tests: no party unit loses more than 1 consecutive turn
  start; no unit loses more than 2 per fight; a party unit gains no
  hostile turn-part major in its next turn (owner ruling 3)
  (`ControlPropertyTests`).
- [x] The M1-12 combat-start tests of the [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 6.3 pass (`CombatStartConditionTests`).
- [x] The M1-12a carries are closed (`ConditionCarryTests`, `EventEndTests`,
  `PipelineTests`, `CombatStartConditionTests`).

### M1-13 M1 conditions and forced movement

**Goal:** The ten M1 conditions and forced movement work in play.

**Implements:** CO 10.1, 18.1–18.9, 21; W-8, VG-8.

**Depends on:** M1-12; decision D-09 (resolved 2026-12-03).

**Delivers:**
- Surprised, Prone, Grappled, Frightened, Hidden, Dodging, Stunned,
  Steeled, Dazed, Bleeding; engine states Incapacitated, Grappling,
  Unyielding.
- Bleeding ends on any HP gain; tick batches capped at 1/4 max HP.
- The tick batch's 1/4-max-HP cap, the concentration event and Bleeding
  on M1-12a's uncapped batch; Steeled and Unyielding are core definitions
  (M1-12a), so M1-13 ships their display and tests, not their records.
  Done in M1-13a.
- Push, pull, shift: at most 3 squares per hit, collision damage at the
  D-09 value, never provokes, stops before hazard squares, grapple drags.
- A generic "stop-short square" predicate, used by hazards now and by
  the Forecourt lock in M1-35 (D-03): the moved unit stops before it
  with no collision and no collision damage.
- The per-step movement cost (crawl and Rough 2, standing half the
  current speed, minimum 1), replacing the flat 1 per step; the stand
  gap (movement left below the stand cost: standing costs the action,
  refused if the action is spent) (D-18, [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 2).
- The Surprised grant at combat start (record 5, step 3).

Planned as two PRs: M1-13a (the catalogue and engine hooks, rules version
6) and M1-13b (movement cost, Stand, forced movement and drags, rules
version 7, save version 11) (owner ruling 2026-12-03). D-09 is resolved:
a collision deals a flat 2 bludgeoning in M1.

Carried to M1-13b from M1-13a (all done in M1-13b, except the held-event
carry, which stays on M1-14):
- A `Harmful` bit on `AbilityFrame` (save version 11), so a resumed "ask
  me" use ends the user's Hidden for harm done before the suspension.
  Done.
- Add `UnitStood` and `GrappleEscaped` to the held-event set when they
  become raisable inside a suspended use. Not raisable there in M1-13b:
  Stand is its own command, so the held set is not widened and a guard
  test pins it (`StandTests`). The carry stays on M1-14 (Escape).
  [M1-21b: a heal with a talent (Grim Resolve on Patch Up) raises
  `UnitStood` too, but a use that heals never suspends, so the held set
  stays as it is]
- Every forced move calls `Conditions.CheckSeparation`. Done.

Rough note: the cost slot only. The step cost has a place for a Rough
tile (cost 2), but the tile itself is M2.

**Done when:**
- [x] Tick batch tests pass (seq order, cap, one concentration event)
  (`TickBatchTests`).
- [x] CO 20.1 validator list passes on the M1 data (`Co201CheckTests`,
  `CatalogueTests`; the [README table](README.md#co-201-on-the-m1-data)).
- [x] "M1 pushes and drags stop before hazard squares" (CO 20.2) passes
  (`ForcedResolveTests`, `DragTests`).
- [x] A collision deals exactly the D-09 value (test)
  (`ForcedResolveTests`).
- [x] The M1-13 movement, stand-gap and Surprised tests of the
  [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 6.3 pass
  (`MovementCostTests`, `StandTests`, `ForcedResolveTests`; the Surprised
  part in M1-13a, `SurpriseGrantTests`).

### M1-14 Universal and skill actions

**Goal:** Every M1 action a unit can take exists and is tested.

**Implements:** AB 7.2; SM 7.1–7.2; W 8 (threatened zone, opportunity
attacks).

**Depends on:** M1-13; decision D-16 (Leadership and Rally; resolved 2026-12-04: Rally has no roll and needs no training).

**Delivers:** Attack, Dash, Disengage, Dodge, ~~Help~~, Shove and grapple,
Escape, Hide, Search, Frighten, Rally; opportunity attacks and threatened
zones; trained-only skill uses. Help moved to M2 with Helped (M1-14a owner
ruling 3, 2026-12-04). Dash adds granted movement equal to the
current speed at the Dash (D-18, [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 2.2); Dash only writes `MovementGranted` (M1-13b owns the per-step cost and the stand gap). The
version clause for Dash is already met: `MovementGranted` was saved,
digested and validated from save version 11 (M1-13b), so Dash raises no
version of its own; M1-14a raises them for its own state (rules version
8, save version 12).
- Out of M1-14 (M2): slip past (AB 7.2, Acrobatics as part of movement),
  Study an enemy and Treat, beside Help.
- Planned as two PRs (owner ruling 1, 2026-12-04): **M1-14a** (the
  actions and the skill contest; rules version 8, save version 12; done,
  see the [README notes](README.md#m1-14a-notes-for-owners)) and
  **M1-14b** (threatened zones, opportunity attacks, Disengage and "ask
  me" opportunity attacks; rules version 9, save version 13; done, see
  the [README notes](README.md#m1-14b-notes-for-owners)).
- **Done in M1-12a (see its Delivers):** hold a suspended
  ability use's earlier events until the use completes, so a pending
  "ask me" frame stays valid and the reaction policy alone cannot change
  the outcome.
- Every M1-14 contest or check that does not start a fight (out-of-combat
  Hide, Search, Shove, grapple, Escape, Frighten; Rally has no roll, D-16
  resolved) uses `checks` or is refused; none draws the combat stream out of
  combat. The routes to change were `Contests.Attack` and the private
  `Contests.Draw` behind `SaveRoll`, `SkillCheck` and `SkillVsUnit`
  (**lead's call**, extending AB 14.4's pattern; [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 2.4).
  Done in M1-14a: each draws through `CombatDraw.D20`, which throws out of
  combat, and every such use is refused `NotInCombat` at no cost (D-16
  gave Rally no roll).
- Carried from M1-13b: Escape stands the unit free (`StandRoute.Free`) and
  raises `GrappleEscaped`. Done in M1-14a; Escape is its own command, so
  neither event is raisable inside a suspended use, the held-event set is
  not widened and the `StandTests` guard comment says so. Opportunity
  attacks key on the mover's own `MoveCommand` step, never on
  `UnitMoved` (forced movement never provokes): done in M1-14b, where
  `Engine.ApplyMove` is check, then provoke, then step, and only the
  mover's own step reaches it
  (`OpportunityAttackTests.Push_pull_shift_drag_follow_Stand_and_Escape_never_provoke`). A grapple
  holder's multi-grapple drag moved to Later with multi-grabs
  ([m4-breadth Later list](m4-breadth.md#later-not-scheduled)).
- Carried from M1-13a: raise `GrappleEscaped`; the Release, Hide,
  Search, Dodge, Frighten, Rally and Shove actions over the M1-13a
  records; dropping prone. Done in M1-14a. ~~A grappler holding two linked
  grapples (today one link would be lost)~~: answered by owner ruling 5
  (one grapple per holder; a second grapple is refused `AlreadyGrappling`
  and a content grab by a grappler is resisted `AlreadyGrappling`). Owner
  question O4 is resolved as [D-24](README.md#open-decisions) and built
  in M1-14b (`Conditions.FearExempt`, read by `Queries.Provokers`).
- Carried on from M1-14a: an attacks-per-action counter (Nick, Extra
  Attack) to M1-16; the reaction target filter `nonMinion` to M1-22;
  boss Frighten persistence across fights and the save-advantage half of
  Frightened's repeat rule to M1-24; granting the actions to heroes
  (M1-19b, built) and monsters (M1-22).
- Carried on from M1-14b (no content OA record shipped then, owner answer
  Q2 of 2026-12-05; `react.opportunity` ships since M1-19a. A created
  hero holds it since M1-19b; a run start creates the hero and gives the
  kit, 15 coin and 2 supply since M1-19c; only tests call it until the
  demo (M1-25) and generation (M1-27). Monsters get the record in M1-22.
  So in a real game no unit makes opportunity attacks yet):
  reach 2+, Receive, a ward window on an OA roll, Push on reactions
  (Topple never fires on a reaction, W 7.2 rule 3; CO:2091-2092) and the
  move-frame resume checks to M1-16; the OA record and
  Disengage to heroes (M1-19b, built) and monsters (M1-22); Bar the Way's stop
  inside the provoke stage to M1-20 (M1-20c, built); `nonMinion` to M1-22; moving with
  `Queries.Provokers` and planning through `Engine.Step` to M1-23; the
  move-frame panel and the move preview's OA flags to M1-25.

**Done when:**
- [x] Grapple and shove size-rule tests pass (M1-14a:
  `ShoveGrappleTests.Shove_and_grapple_size_rule_refuses_two_sizes_larger_and_binds_every_faction`,
  `SkillContestTests.Size_rule`).
- [x] Each action has a test for success, failure and its greyed reason.
  M1-14a's share: `BasicActionTests` (Dash, Dodge, drop prone,
  `Drop_prone_while_Prone_is_AlreadyProne`,
  `Each_action_out_of_combat_is_refused_NotInCombat_at_no_cost`),
  `ShoveGrappleTests` (`Shove_success_pushes_1_and_a_blocked_push_collides_for_2`,
  `Shove_prone_success_applies_Prone_and_failure_does_nothing`,
  `Grapple_success_links_Grappled_and_Grappling`,
  `Grapple_failure_spends_the_action_only`,
  `A_second_grapple_by_a_grappler_is_AlreadyGrappling_before_any_roll`,
  `Grappling_an_already_Grappled_unit_is_AlreadyGrappled`),
  `EscapeReleaseTests` (`Escape_success_while_Prone_stands_free`,
  `Escape_failure_spends_the_action_and_keeps_the_grapple`,
  `Escape_refusals`, `Release_ends_both_halves_at_no_cost`,
  `Release_without_a_grapple_is_NotGrappling`), `HideSearchTests`
  (`Hide_rolls_against_the_highest_enemy_passive_Perception`,
  `Hide_in_sight_of_a_living_enemy_is_SeenByEnemy`,
  `Hide_while_Hidden_is_AlreadyHidden`,
  `Search_rolls_once_per_hidden_enemy_in_sight_in_unit_id_order_and_ends_each_success`),
  `FrightenRallyTests` (`Frighten_success_applies_Frightened_with_the_user_as_source`,
  `Frighten_at_range_7_is_OutOfRange`, `Frighten_an_ally_is_InvalidTarget`,
  `Rally_cures_Frightened_on_self_once_per_fight`,
  `Rally_with_nothing_to_cure_is_NothingToCure`); every refusal has a
  greyed row (`NamingChecksTests.Every_CommandError_has_a_greyed_row_and_string`). M1-14b's share,
  Disengage: `DisengageTests` (`Disengage_spends_the_action_and_sets_Disengaged`,
  `Disengage_twice_needs_two_actions`, `Disengage_refusals`,
  `Disengaged_clears_at_the_units_next_turn_start_and_at_fight_start_and_end`),
  `OpportunityAttackTests.Disengage_then_leaving_provokes_nothing_over_two_steps_and_provokes_again_next_turn`;
  `PolicyNeedsRoll` has its greyed row too.
- [x] The M1-14 Escape and Dash tests of the [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 6.3 pass
  (`EscapeReleaseTests.Escape_in_the_same_turn_gives_back_speed_minus_movement_used`,
  `EscapeReleaseTests.The_grant_counts_again_after_Escape`,
  `BasicActionTests.Dash_adds_the_current_speed_at_the_Dash_and_a_later_speed_change_does_not_alter_it`).
- [x] The M1-14 test of the [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 6.3 passes:
  out of combat, each contest or check that does not start a fight leaves
  the combat counter unchanged
  (`ActionRoutingTests.Out_of_combat_each_M1_14_contest_or_check_that_does_not_start_a_fight_leaves_the_combat_counter_unchanged`;
  the guard itself, `SkillContestTests.Every_combat_draw_throws_out_of_combat`).
- [x] M1-14b: threatened zones, opportunity attacks, Disengage, "ask me"
  opportunity attacks and the O4 exemption (D-24) have their tests:
  `ThreatTests` (the zone, the exemptions, including
  `O4_a_Frightened_mover_with_its_source_in_sight_provokes_nobody` and
  `A_drag_step_does_not_provoke_the_dragged_unit_but_does_provoke_other_hostiles`),
  `OpportunityAttackTests` (including
  `An_OA_that_kills_the_hero_ends_with_RunEnded_last_and_does_not_throw`,
  `A_refused_step_provokes_nothing_and_draws_nothing`,
  `An_OA_and_a_ward_share_one_reaction_both_ways`),
  `AskMeMoveTests` (including `Declined_equals_never_and_taken_equals_always`,
  `Held_events_dispatch_once_on_completion`),
  `MoveFramePersistenceTests` (including
  `A_pending_move_frame_saves_loads_and_resumes_to_the_same_result` and
  `A_second_ask_in_the_same_step_carries_the_held_events_and_they_dispatch_once`),
  `DisengageTests` (including
  `Disengaged_clears_at_the_units_next_turn_start_and_at_fight_start_and_end`)
  and `OpportunityRecordTests` (the `leaveZone` load rules and
  `PolicyNeedsRoll`, including
  `Setting_ifItChangesOutcome_on_a_leaveZone_reaction_is_PolicyNeedsRoll_at_no_cost`).

---

## Phase C: Equipment

### M1-15 Items and inventory

**Goal:** Items exist as data and instances, live in exactly one place,
and move only through logged events.

**Implements:** ITEMS 4, 5.1–5.4, 7.1–7.3, 12.1–12.3, 12.8, 18.1–18.4;
I-1, I-5, I-7; W 11.1–11.2; SV-15.

**Depends on:** M1-14.

**Delivers:**
- `inventory.json`, family and record schema, `ItemInstance` with a
  single `location`, `instanceId` counter, `everHeld`, `stackMax`.
- Item events (`ItemCreated` … `ItemDestroyed`, `CoinChanged`) and the
  transition table. `MarkerCreated` moved to
  [M1-33](#m1-33-floor-1-loot-and-floor-commit), which makes the
  leftovers and flee-pile markers it records (README rule 5; M1-15a). The
  events whose commands belong to later steps are carried there (see
  below).
- Active and spare weapon sets, body armour, belt of 2, pack = max(2, 3 +
  Strength).
- Combat costs: set swap (bonus action), Retrieve (action), free pickup,
  no armour change in combat; greyed reasons.
- Coin purse counter.
- Planned as two PRs (owner ruling 4, 2026-12-05): **M1-15a** (item
  content, instances and locations, the item events' fold and the
  transition table, capacity, and the out-of-combat party view's
  `MoveItemCommand`; rules version 10, save version 14; see the
  [README notes](README.md#m1-15a-notes-for-owners)) and **M1-15b** (the
  in-combat commands).
- M1-15b built what M1-15a carried to it: `SwapWeaponSetsCommand` and
  `WeaponSetsSwapped`; Retrieve; pickup, `ground(square, fightId)`,
  `claimed(unit, fightId)`, the fight count, `carried(monster)`,
  `ItemDropped` and `ItemClaimed`; the holder-death drop; the greyed
  reasons `NotAdjacent`, `HardRequirement` (reserved) and
  `StrengthThreshold` (a row only); the ITEMS 19.2 property tests over
  every command; the client's quiet event cases; and the fold's combat
  flag across a stream, with a replay across a fight. Rules version 11,
  save version 15; see the
  [README notes](README.md#m1-15b-notes-for-owners).
- Carried from M1-15b to later steps (each listed in that step): M1-33
  (the claimed→pile row, the flee pile and the flee clause of ITEMS
  19.2; M1 ships no flee ([open questions ruling 13](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.12); built in
  [M2-25](m2-full-run.md#m2-25-party-flee)); M1-33 and M1-37 (the rows from
  `ground` and `claimed` to the summary, and the auto-gather); M2-14
  (key pickup and drop, and hazards in `Drops.Square`; D-06, open
  decisions ruling 5); M1-16
  (the `StrengthThreshold` warning query, and attacks reading
  `ActiveSet`); M1-17 (shield AC from the active set); M1-25 (the pickup
  and Retrieve UI, and a ground-pile marker; at the latest, the
  free-interaction denial of open questions ruling 9 and the in-combat
  failsafe pickup refusal of ruling 10, **lead's call** on the step).
- Carried from M1-15a to later steps (each listed in that step):
  M1-16 (`light` into `weapon{}`, `IsLight`), M1-17 (armour and shield
  records), M1-18 (`ItemEquipped`, the armour gate, drinking, supply),
  M1-19 (kit issue's events, built in M1-19c), M1-33 and M1-37
  (`MarkerCreated`, `ItemTaken`, `ItemLeft`, Equip now, `basePrice`, loot fields). To M2
  ([M2-03](m2-full-run.md#m2-03-items-second-wave) and the steps that
  build each): `ItemRevealed`, `ItemSold`, `ItemBought`, `ItemSplit`,
  Hand over, Administer, Take from Downed, and trinkets (with the
  worn-items reason `LocationOccupied`, reserved in M1-15a).

**Done when:**
- [x] ITEMS 19.2 invariants pass (one location per instance; belt rules;
  over capacity only from a capacity loss).
  - 15a evidence (the party view):
    `InventoryReplayTests.Random_party_view_sequences_keep_the_invariants`
    (`InventoryAssert.Holds` after every step), `PartyViewTests`,
    `ItemModelTests`.
  - 15b evidence (every command, in and out of combat):
    `InventoryReplayTests.Random_sequences_over_every_item_command_keep_the_invariants`
    (moves, swaps, Retrieves, pickups, end turns, fixture kills and
    combat starts over fixed seeds; `InventoryAssert.Holds`, now with the
    key, in-combat pack, armour and fight-id checks, and the fold after
    every step; it fails naming any path it never reached, such as a
    pickup merge, a claim, a death drop or a refused talisman Retrieve),
    `RetrieveTests.No_in_combat_command_but_retrieve_moves_a_pack_item`,
    `TransitionTableTests.Every_row_of_the_table`,
    `TransitionTableTests.Every_combination_outside_the_table_is_forbidden`,
    `TransitionTableTests.Nothing_reaches_the_key_ring_from_the_ground`,
    `ItemLocationTests.CheckItems_refusals_for_the_new_kinds`,
    `DeathDropTests.A_killed_ally_drops_its_sets_armour_belt_pack_and_claimed_items`,
    `DeathDropTests.A_killed_monster_drops_what_it_carries_in_id_order`,
    `PickUpTests.A_partial_merge_then_claim` (doses conserved, nothing
    left on the ground at count 0),
    `PickUpTests.A_claimed_item_cannot_be_picked_up_by_its_claimant_or_another`,
    and the `Refusals` theories of `SwapWeaponSetsTests`,
    `RetrieveTests` and `PickUpTests` (same state, no events, budget
    unchanged).
- [x] No inventory command draws a random number (test).
  - 15a evidence: `PartyViewTests.MoveItem_draws_nothing_and_takes_no_tick`,
    `InventoryReplayTests.Every_step_of_the_script_draws_nothing_and_takes_no_tick`.
  - 15b evidence: `InventoryReplayTests.Every_item_command_draws_nothing_and_takes_no_tick`
    (swap, Retrieve and pickup, accepted and refused, in and out of
    combat), `SwapWeaponSetsTests.Out_of_combat_the_swap_is_free_and_takes_no_tick`,
    `RetrieveTests.Out_of_combat_retrieve_is_free_and_takes_no_tick`,
    `PickUpTests.A_pickup_spends_the_free_interaction_and_draws_nothing`,
    `DeathDropTests.A_death_drop_draws_nothing`,
    `ItemLocationTests.BeginCombat_raises_the_fight_count_and_draws_nothing`;
    the random walk also asserts both stream counters unchanged after
    every item command.
- [x] Replay rebuilds inventory from events.
  - 15a evidence:
    `InventoryReplayTests.Folding_every_event_from_an_empty_inventory_rebuilds_the_final_state`.
  - 15b evidence (across a fight boundary):
    `InventoryReplayTests.Folding_a_whole_fight_from_an_empty_inventory_rebuilds_items_and_active_sets`
    (a monster's drop, pickups that merge, move and claim, a Retrieve, a
    swap, a save and load, an ally's death drop, the win and an
    out-of-combat move),
    `InventoryReplayTests.Folding_from_a_state_saved_mid_fight_rebuilds_the_rest`,
    `InventoryFoldTests.ApplyAll_tracks_combat_across_the_stream`,
    `ItemPersistenceTests.Ground_claimed_and_carried_items_round_trip`,
    `ItemPersistenceTests.FightCount_round_trips_and_reaches_the_digest`,
    `CommandLogTests.swapWeaponSets_round_trips`,
    `CommandLogTests.A_logged_retrieve_replays`,
    `CommandLogTests.A_logged_pickUp_replays`.
- [x] Capacity reads Strength without conditions (test).
  - 15a evidence: `CapacityTests.Capacity_ignores_a_condition_that_raises_Strength`,
    `CapacityTests.Capacity_counts_gear_that_raises_Strength`.
  - 15b changes no capacity rule. Pickup and Retrieve read the same belt
    capacity: `PickUpTests.A_pickup_on_an_over_capacity_belt_is_claimed`,
    `PickUpTests.An_over_capacity_belt_still_takes_doses_into_matching_stacks`
    (an owner question in the README notes), and the `RetrieveTests.Refusals`
    row "belt over capacity" (`OverCapacity`).

### M1-16 Weapons and attacks

**Goal:** Weapon attacks run through the full pipeline with the M1
families and verbs.

**Implements:** W 6.1–6.3, 6.6, 7.1–7.6, 8, 9.1–9.3, 10, 11, 13, 15.1,
20.1–20.3; W-17.

**Depends on:** M1-15.

**Delivers:**
- 15 M1 families (dagger, rapier, longsword, greatsword, handaxe,
  greataxe, mace, greatclub, warhammer, flail, pike, spear, longbow, light
  crossbow, sling) plus improvised and unarmed.
- Exploit (1 die at levels 1–3); ranged disadvantage in melee; thrown;
  Loading; Strained; soft training; dual wielding.
- Verbs: Push, Topple, Cleave, Skewer, Nick, Lunge, Aim, Parry, Receive,
  Graze, Pry.
- Carried from M1-13a: the verb rules are the first real sources of the
  M1-13a records (Topple's Prone) and of M1-13b's forced movement.
  **Built in M1-16c-2:** Topple is the first verb Prone source
  (`ToppleTests.A_hit_topples_a_target_that_fails_its_save`).
- Carried from M1-13b: the verb-moved-this-round mark (a per-unit state
  change; a push or pull by a verb is a verb-sourced part, so it never
  collides) is M1-16's. M1-13b's `ForcedMovement.Plan` already takes the
  `VerbSourced` flag on each part. **Built in M1-16c-2:**
  `ForcedResolveTests.A_verb_part_marks_the_target_in_combat`,
  `PushTests.A_verb_only_push_into_a_wall_is_blocked`.
- Carried from M1-14a: an attacks-per-action counter (Nick, Extra
  Attack). M1-14a pays the `attack` cost exactly as `action` (one attack
  per Attack action at levels 1–3; AB 7.1), and the derived Attack
  ability is M1-16's (ruled 2026-12-09, M1-16b ruling 5: the turn budget
  stores one open Attack action). **Nick's half built in M1-16c-2:**
  `NickTests.Nick_keeps_the_Attack_action_open`; Extra Attack is
  M2-04's (level 5).
- Carried from M1-14b (opportunity attacks at reach 1 from a held
  `leaveZone` record, owner ruling 6 of 2026-12-04; W 8's weapon choice
  replaces the record here):
  - Reach 2+. It wakes the dormant "not seen" branch of the `to` test in
    `Queries.Provokers`, which follows W 8 literally but cannot fire at
    reach 1. **Built in M1-16d-1:** `ThreatTests.Leaving_reach_2_provokes`,
    `ThreatTests.An_unseen_square_at_reach_2_provokes`.
  - Receive, on the enter trigger (W 8); it shares the one reaction with
    the opportunity attack, and Disengage stops both (AB 7.2). **Built in
    M1-16d-2:** `ReceiveTests.Entering_reach_2_is_received_after_the_step`,
    `ReceiveTests.A_Receive_spent_on_entry_leaves_no_OA_on_leave`,
    `ReceiveTests.An_OA_spent_on_leave_leaves_no_Receive_on_entry`,
    `ReceiveTests.Disengage_frees_the_mover_from_Receive`.
  - A ward window on an opportunity attack's roll (Parry). M1-14b's
    `Resolution.Opportunity` opens none, since reactions do not nest
    (AB 7.3). **Built in M1-16d-1** as the one named exception (owner
    answer 11): Parry, and only Parry, answers an OA, automatically
    (`ParryTests.Parry_answers_an_opportunity_attack`).
  - Push on reactions (Topple never fires on a reaction, W 7.2 rule 3;
    CO:2091-2092). It replaces plan call 6's throw in
    `Engine.Step` with W 8's segment end: when a reaction displaces the
    mover or sets its speed to 0, the command ends where it stands,
    accepted, with no `UnitMoved` and no movement spent, and the mover
    keeps its unspent movement (RR10 2.1 item 4). **Built in M1-16d-1**
    for the displacing OA (no M1 reaction sets speed to 0):
    `PushTests.An_opportunity_attack_with_Push_ends_the_movers_segment`.
  - With them, the resumed move frame: it recomputes the provokers after
    the reactor (`Queries.Provokers` on the resumed state) instead of
    storing them. That is safe only while no reaction moves a unit or
    changes the mover's exemption, so this step must store the list in
    `MoveFrame` or re-verify it. **Built in M1-16d-1** by re-verifying,
    not storing (lead's call 1):
    `MoveFramePersistenceTests.A_resume_asks_no_provoker_at_or_below_the_reactor`,
    `OpportunityAttackTests.A_pushed_mover_provokes_no_later_provoker`.
  - Hardening note: when the resume checks after a loaded move frame
    (`ResolveMoveReaction`) change, also re-check the dragged-unit
    exclusion (owner answer Q1), the reactor's `Hp > 0` and `CheckMove`. Today a hand-made save
    with `Drag` set and the dragged unit as reactor would resolve an
    opportunity attack Q1 forbids; no save the engine writes reaches it.
    **Built in M1-16d-1:**
    `MoveFramePersistenceTests.A_resumed_frame_whose_candidate_is_not_a_leaveZone_reaction_throws`.
- Carried from M1-15a: `light` moves into `weapon{}` and the one query
  `ItemRules.IsLight` is rewired to read it (until then a weapon is
  light if and only if its tags hold `light`); the weapon records
  themselves (tests use fixture records until then); W 11.2 grips beyond
  the blocked off hand; W 11.3's hand swap in combat.
- Carried from M1-15b: the `StrengthThreshold` warning query (a
  warning, never a refusal: M1-15b added only its greyed row and string,
  with no `CommandError` member; AR 16.3, W 10.1) (assigned to
  M1-16b-2); attacks read the active set (`Unit.ActiveSet`,
  `Inventory.Active`), which `SwapWeaponSetsCommand` flips.

**Split (owner answer 1, 2026-12-05).** M1-16 ships as four PRs, each
with its own plan. 16b ships as two PRs, 16b-1 and 16b-2, under one save
bump (owner answer, 2026-12-09). W 21.2's unit tests are numbered here by their order
in W 21.2, one per semicolon-separated item: 1–17 from the first list
(1 the ability choice ... 17 Notched), 18–32 from "Further unit tests"
(18 the pipeline order ... 32 Lunge and Aim movement facts).
- **M1-16a, weapon data and content rules**
  ([plan](../superpowers/plans/2026-12-05-m1-16a-weapon-data.md)): the
  SRD 5.2.1 check (W 19.1) and `CREDITS.md`; the `weapon{}` block, the
  family fields and `weapons.json`; the 11 M1 verbs and 4 data-only M2
  stub verbs; the 15 M1 families with one mundane item each, and the
  wave-gated stubs; `light` read from `weapon{}`; W 21.1 rules 1–16 as
  refusals, checks or named deferrals; the pure queries (`Weapons`,
  `MonsterWeapons`). Done-when share: box 2 (below); box 1's tests 12,
  13 (data), 15 and 25 (pure) and 16 (data).
- **M1-16b, the weapon attack** (ruled 2026-12-09, [M1-16b rulings record](../superpowers/specs/2026-12-09-m1-16b-rulings-design.md)):
  the derived Attack ability `act.attack` and the pipeline (W 7.5;
  M1-16b ruling 1), the derived ability choice, Exploit and `turnId`, ranged in
  melee, thrown, Loading, Strained disadvantage, training, improvised,
  unarmed and haft attacks, own-turn reach, `minReach` and reach over
  units, the attacks-per-action counter (the open Attack action, ruling
  5); the `onHit` step-7 choice (ruling 4); the monster-attack profile
  seam and `natural.*` attacks (ruling 1); the training query (ruling
  2). Done-when share: tests 1, 2, 3
  (its "Exploit by band, once per turn" half, where Exploit ships), 4,
  8 (reach over units, for own-turn attacks), 9, 10, 11, 22, 23 (its
  Exploit half), 27, the runtime halves of 12, 13, 15, 16
  and 25; box 3 for the attack itself.
  **Ships as two PRs, one save bump (owner answer, 2026-12-09):** 16b-1 ([plan](../superpowers/plans/2026-12-09-m1-16b-1-attack-groundwork.md))
  is the pure and loader half (WA-53's loader bounds and `PrecisionAt`,
  `AttackAbilities` by mode, `Training.IsTrained`,
  `MonsterWeapons.NaturalDie`, WA-56) with no save change; 16b-2 is the
  attack and all 16b state under one save bump.
- **M1-16c, verbs and dual wielding** (owner answer, 2026-12-09: two PRs; the
  answers are in the [README notes](README.md#m1-16c-1-notes-for-owners)):
  - **M1-16c-1, verb groundwork** ([plan](../superpowers/plans/2026-12-09-m1-16c-1-verb-groundwork.md)):
    verb `hook` ids and the effect kinds of open questions ruling 3, the
    query that tells whether a weapon attack's verb is on, `VerbFired`,
    Graze (step 6) and Skewer (step 12). Rules bump 14, no save change.
    Done-when share: W 21.2 tests 19 and 26 and the 16c-1 halves of 5 and
    18 (bounds and order for Graze and Skewer); box 3 for Graze and
    Skewer. The tests are named in the share line under the carries.
  - **M1-16c-2, the rest** ([plan](../superpowers/plans/2026-12-10-m1-16c-2-verb-state.md); **built**; the
    [README notes](README.md#m1-16c-2-notes-for-owners)): steps 9 and 10 and the other verbs'
    behaviour (Push, Topple, Cleave, Aim, Lunge, Nick), the opt-out input,
    the off-hand attack, the hand swap, and all new saved state under one
    save bump (save 17, rules 15). Done-when share: tests 14, 21, 24, 28, 29, 32, the
    16c-2 halves of 5 and 18; box 3 for Push, Topple, Cleave, Aim, Lunge
    and Nick (Parry gets its box 3 in M1-16d-1, Receive in M1-16d-2 (built:
    `WeaponPreviewTests.Receive_preview_equals_resolution`), Pry in M1-17).
- **M1-16d, threat and reactions** (owner answer 8, 2026-12-10: two PRs;
  the answers are in the [README notes](README.md#m1-16d-1-notes-for-owners)):
  - **M1-16d-1, threat and weapon reactions** ([plan](../superpowers/plans/2026-12-10-m1-16d-1-threat-reactions.md);
    **built**): per-holder reach and threat, the opportunity-attack
    weapon choice (the unarmed strike last, owner answer 9), OAs through
    `WeaponAttack`, verbs on reactions, Push on reactions with the
    segment end, the move frame and its hardening, and Parry (own turn,
    Cleave's window and reaction attacks). Rules bump 16, no save change.
    Done-when share: tests 3 (its "on reactions" half) and 31 (its "turn
    ids across reactions" half), as weapon reactions arrive here
    (critique A7), the leave half of 7; the W 21.2 replay tests for OAs
    and Parry; box 3 for opportunity attacks and Parry. The tests are
    named in the share line under the carries.
  - **M1-16d-2, Receive and the off-turn `onHit` policy**
    ([plan](../superpowers/plans/2026-12-10-m1-16d-2-receive.md); **built**;
    the [README notes](README.md#m1-16d-2-notes-for-owners)): Receive and
    its exemptions, the off-turn `onHit` policy (`never`, `always`; M1-16b
    ruling 4), and the new saved state under one save bump (save 18,
    rules 17). Done-when share: test 7's enter and shared-reaction rows;
    the Receive halves of tests 3 and 31 (through Exploit); the Receive
    replay rows; box 3 for Receive and `zoneRing`. The tests are named in
    the share line under the carries. The replay row "a Receive hit that
    pushes the mover" moved to M1-16e-3 (owner answer 17); **built in
    M1-16e-3** (`ReactionReplayTests.A_Keep_Back_Receive_push_replays_identically`).
  Test 31's "shared minion slot" half goes to M1-22 (carried there).
- **M1-16e, weapon property engine** (open questions ruling 12; its own
  step, [M1-16e](#m1-16e-weapon-property-engine)): the M1 property
  records (W 18.2, 18.3 M1 rows; 18.4 M1 verb signatures); W 21.1 rules
  10 and 11 on real records; rule 3's property-raised reach (Long Haft);
  rule 12's property type choice; the W 21.2 items of ruling 6
  (Thunderous, Kiter's Step, Keep Back, Settled Aim); Thunderous as the
  first `onHit` content (M1-16b ruling 4). Depends on M1-16d-2. Ships as
  four PRs (owner answer 23, 2026-12-12): M1-16e-1 property records
  (**built**), M1-16e-2 stateless verb signatures (**built**), M1-16e-3 item pools
  and charge properties (**built**), M1-16e-4 movement grants (**built**).
- Test 20 (the shift path) is covered by M1-13b's `ForcedPlanTests.cs:198,
  240, 252, 272`. Tests 6 (Topple and the rider save slot; riders are
  M2), 17 (Notched, Later) and 30 (the staff) are M2 or Later (carried
  below).

**Done when:**
- [ ] W 21.2 unit tests pass (including Skewer in 8 directions). W 21.2
  items naming non-M1 content do not count toward this box (open
  questions ruling 6): Vex, Hook, Executioner's Stroke, Ready Shot, the
  staff and the hand crossbow carry to M2; Notched to Later; Settled Aim
  to M1-16e-1 (built); Thunderous and Keep Back, with the replay case "a
  Receive hit that pushes the mover", to M1-16e-3 (owner answer 17;
  M1-16d-2 lead's call 23), **built in M1-16e-3**
  (`ThunderousTests.Thunderous_and_Push_sum_to_3`,
  `KeepBackTests.A_Receive_hit_under_always_pushes_1_and_spends`); Kiter's
  Step **built in M1-16e-4**
  (`ReactionReplayTests.Kiters_Step_on_a_split_move_replays_identically`).
  Still open (M1-16e-4 check, README notes): every share listed below is
  built; W 21.2 test 31's "shared minion slot" half is carried to M1-22,
  so the box stays unticked until then.
  - M1-16a's share: tests 12 (`WeaponQueryTests.Strained_reads_Strength_excluding_conditions`),
    13 (data; `WeaponQueryTests.Versatile_is_derived_from_the_off_hand`),
    15 and 25 (pure; `MonsterWeaponTests`) and 16 (data;
    `WeaponQueryTests.Improvised_profiles` and
    `The_unarmed_profile_is_one_plus_Strength_bludgeoning_at_reach_1`).
  - M1-16b-1's share: test 4's pure "on" half
    (`MonsterWeaponTests.Precision_on_adds_a_flat_per_band`) and test 25's
    natural-die half
    (`MonsterWeaponTests.Natural_attacks_take_the_row_die_stepped_down_for_minions`).
  - M1-16c-1's, M1-16c-2's, M1-16d-1's and M1-16d-2's shares: in their
    share lines under the carries below.
  - M1-16b-2's share:
    - 1: `WeaponAttackTests.The_ability_choice`;
    - 2: `WeaponAttackTests.Dexterity_damage_with_negative_Strength`, and the minimum damage in
      `WeaponResolutionTests.A_dagger_rolling_1_at_Str_minus_1_deals_1` and
      `WeaponResolutionTests.An_Exploit_hit_deals_at_least_2`;
    - 3 (its "Exploit by band, once per turn" half): `ExploitTests.*`;
    - 4: `WeaponAttackTests.Precision_off_and_on`,
      `MonsterAttackTests.A_Dexterity_crossbow_profile_takes_Precision`;
    - 8: `WeaponTargetingTests.Reach_attacks_over_a_unit`;
    - 9: `WeaponTargetingTests.The_pike_hafts_at_1_reaches_at_2_and_is_out_of_range_at_3`,
      `WeaponTargetingTests.A_haftless_minReach_2_weapon_is_TooClose_at_1`;
    - 10 and 27: `WeaponAttackTests.The_hostile_test_for_shooting_in_melee`;
    - 11: `WeaponLoadingTests.Loading_refuses_a_second_shot_in_one_action`;
    - 12: `WeaponAttackTests.Strained_is_one_disadvantage`;
    - 13: `WeaponAttackTests.Versatile_follows_the_off_hand`;
    - 15: `MonsterAttackTests.A_profile_attack_rolls_one_die_from_the_row_and_the_row_flat`;
    - 16: `WeaponAttackTests.Improvised_and_unarmed`;
    - 22: `WeaponAttackTests.Exploit_by_band`, `WeaponResolutionTests.A_crit_doubles_dice_not_flats`,
      `MonsterAttackTests.A_Dexterity_profile_takes_Exploit_on_its_versatile_die`;
    - 23 (its Exploit half): `WeaponAttackTests.Advantage_and_disadvantage_cancel_Exploit`;
    - 25: `MonsterAttackTests.A_minion_profile_steps_its_die_down`,
      `MonsterAttackTests.Natural_bites_by_level_and_rank`.
- [x] W 21.1 content rules 1–16 pass. M1-16a: `W211CheckTests`,
  `WeaponRecordTests`, `FamilyRecordTests`, the README W 21.1 table;
  rule 6's guard half and rule 7's counting run on real records in
  M1-22; rules 10 and 11 on real property records (owner answer 4) and
  the property halves of rules 3 (property-raised reach) and 12
  (property type choice): built in M1-16e-1, as checks
  (`content.W211.Reach`, `PropertyCopy`, `QuickdrawType`, `AltTypeCap`).
  Rule 6's Precision term is built in M1-16b-1 (`PrecisionAt` and
  `BandEvPermille`'s launcher input; its runtime half, test 4, in 16b-2).
  Rule 10's focus verb stays a named deferral (M2).
- [x] Preview equals resolution for every family (property test).
  - The attack itself: `WeaponPreviewTests.Preview_equals_resolution` (every shipped family and mode, profile and
    natural); the verbs are built (16c-1 and 16c-2: box 3 in
    `WeaponPreviewTests`, named in the share lines under the carries); reactions: opportunity attacks and Parry
    built in 16d-1 (`Opportunity_preview_equals_resolution`); Receive built in 16d-2
    (`Receive_preview_equals_resolution`).
  - Pry's preview line and box-3 row (carried to M1-17 by 16c-2's share line; M1-16e-4 check, README notes):
    built: M1-17b the shield half, M1-17e the Interposer rows (the 500-599 Melee band).

**Carries from M1-16a**, by name (each sub-step's plan takes its list):
- **M1-16b:**
  - the attack command (Q2) and the reuse of the opener and targeting
    machinery (critique B6). **Ruled 2026-12-09 (M1-16b ruling 1):** the
    derived Attack ability `act.attack`, used through `UseAbilityCommand`
    with a mode input, reusing the opener and targeting machinery.
    **Built (16b-2 Tasks 7, 9 and 13):** `BasicActionTests` (the
    `act.attack` record), `CommandLogTests.An_attack_mode_round_trips_through_the_log`,
    `WeaponResolutionTests.An_act_attack_opener_starts_the_fight_and_hits`;
  - the derived ability choice (M1-16b lead's call 2, section 8:
    knowledge-blind, chances counted out of 400). **Built (Task 11):**
    `WeaponAttackTests.The_ability_choice`;
  - min 1 per part (critique C1): flats on the weapon-dice part, Exploit
    a dice-only part, each part at least 1 (M1-16b lead's call 3,
    section 8). **Built (Tasks 11 and 13):**
    `WeaponResolutionTests.A_dagger_rolling_1_at_Str_minus_1_deals_1`,
    `WeaponResolutionTests.An_Exploit_hit_deals_at_least_2`;
  - Exploit and `turnId`, with W 21.2 test 3's "Exploit by band, once
    per turn" half; `turnId` is raised also at combat declaration,
    before an opener, so the opener's Exploit allowance is fresh; this
    takes Q8's `turnId` half from M1-16c (**lead's call**; M1-16b record 8 item 5).
    **Built (Tasks 2, 5 and 13):**
    `TurnIdTests.Starting_combat_raises_it_at_declaration_and_at_the_first_turn`,
    `ExploitTests.Exploit_once_per_turn`,
    `ExploitTests.An_opener_Exploit_does_not_block_the_first_turn_Exploit`;
  - ranged in melee, thrown, Loading (M1-16b lead's calls 8, 11 and 12,
    section 8) (lead's call 11, the thrown ability: built in 16b-1; calls
    8 and 12 stay open). **Built (Tasks 11, 13 and 14):**
    `WeaponAttackTests.The_hostile_test_for_shooting_in_melee`,
    `WeaponResolutionTests.A_thrown_weapon_stays_with_the_thrower`,
    `WeaponLoadingTests.Loading_refuses_a_second_shot_in_one_action`;
  - Strained disadvantage (M1-16b lead's call 9, section 8). **Built
    (Task 11):** `WeaponAttackTests.Strained_is_one_disadvantage`;
  - unit training and proficiency (Q7; critique C7) (`Training.IsTrained`
    and its fixture seam built in 16b-1; its callers in 16b-2), and the
    Strained Strength (with gear, excluding conditions; open questions
    ruling 1).
    **Ruled 2026-12-09 (M1-16b ruling 2):** a query, never stored; every
    unit trained in simple and martial until M1-19 and M1-22 [a unit with
    a class reads its class record since M1-19b; the default is for
    classless units until M1-22]; the
    untrained rule built and tested on fixtures; no save bump for it.
    **Built (Task 11):** `WeaponAttackTests.Untrained_drops_proficiency`;
  - improvised, unarmed and haft attacks. **Ruled 2026-12-09 (M1-16b
    ruling 3):** the haft strike counts as a trained blow of the pike;
    other improvised blows never add proficiency; the unarmed strike
    always does. **Built (Tasks 10 and 11):**
    `WeaponAttackTests.Improvised_and_unarmed`,
    `WeaponTargetingTests.The_pike_hafts_at_1_reaches_at_2_and_is_out_of_range_at_3`;
  - own-turn reach and `minReach`. **Built (Task 10):**
    `WeaponTargetingTests.Reach_attacks_over_a_unit`,
    `WeaponTargetingTests.A_haftless_minReach_2_weapon_is_TooClose_at_1`;
  - the attacks-per-action counter and its six `ActionsUsed` readers
    (critique A3). **Ruled (M1-16b ruling 5):** one open Attack action
    with attacks used and allowed; starting another action closes it;
    the six readers count actions, not attacks; whether an
    `attack`-cost use counts for the off-hand trigger moved to M1-16c
    (in its carries below). **Built (Tasks 3 and 4):**
    `OpenAttackActionTests.Two_attacks_share_one_action`,
    `OpenAttackActionTests.Another_action_closes_it`;
  - `weaponAttack: true` (critique B3); a hero-held record stores no
    ability; a monster weapon at-will may declare one (M1-16b ruling 1).
    **Built (Tasks 7 and 18):**
    `WeaponRecordShapeTests.A_dexterity_declaring_weapon_attack_loads`,
    `MonsterAttackTests.A_hero_held_weapon_attack_that_declares_an_ability_is_refused`;
  - `AttackDeclared` and `ExploitApplied`, with their quiet client
    cases and the `CommandLog` command field guard (critique B5; M1-16b
    lead's call 6, section 8). **Built (Tasks 9 and 13):**
    `WeaponResolutionTests.A_hit_raises_the_events_in_order`,
    `CommandLogTests.Attack_mode_on_another_command_is_refused`;
  - `onHit`: the cost and the step-7 own-turn choice as a pending
    decision, tested on one fixture effect (M1-16b ruling 4). `missedBy`
    and `attackAgainstOther` are re-carried to M2 (M2-06, M2-04), hook
    points unchanged (critique B2). **Built (Tasks 8, 16 and 17):**
    `OnHitRecordTests.A_target_less_onHit_record_loads`,
    `OnHitDecisionTests.An_own_turn_hit_asks`,
    `OnHitDecisionTests.Take_pays_and_lands_the_effect`;
  - W 21.2 test 4 (Precision on, by a tuning fixture), with the
    Precision term of `BandEvPermille`, and the runtime half of test 15
    (M1-16b lead's call 14, section 8) (`PrecisionAt` and the launcher
    input built in 16b-1; test 4's runtime half in 16b-2) (`NaturalDie`
    built in 16b-1; the profile seam, lead's call 13, stays in 16b-2).
    **Built (Tasks 11 and 18):** `WeaponAttackTests.Precision_off_and_on`,
    `MonsterAttackTests.A_Dexterity_crossbow_profile_takes_Precision`,
    `MonsterAttackTests.A_profile_attack_rolls_one_die_from_the_row_and_the_row_flat`;
  - attacks read `Unit.ActiveSet` (the M1-15b carry). **Built (Task
    13):** `WeaponResolutionTests.Attacks_read_the_active_set`;
  - a weapon die-count bound at `.dice[i]` that keeps Exploit and crit
    doubling inside the M1-11 damage-part bound of 20 dice
    (code-carries §7; M1-16b lead's call 4, section 8) (loader bounds
    built in 16b-1; the part-list check or static worst-case test stays
    in 16b-2). **Built (Tasks 7 and 11):** the load check's rule-9 row in
    `AbilityRecordTests.A_code_built_definition_breaking_a_structural_rule_is_refused`
    and `AbilityRecordTests.The_derived_bound_row_uses_eight_fire_copies`;
    the build-time check in `WeaponAttack.Plan`;
  - the ability choice ignores the target's ladder and reads no
    knowledge state (W 6.2; M1-16b ruling 6); trait knowledge in the
    preview is M1-34's. **Built (Task 11):**
    `WeaponAttackTests.A_resistant_target_gives_identical_choice_values`;
  - the step-7 `onHit` choice is offered on an opener as a pending
    decision; widen the before-round-1 check (`GameState.CheckRunState`)
    to the new kind; fixture-only in 16b (owner answer, 2026-12-09).
    **Built (Tasks 16 and 17):**
    `OnHitFrameTests.A_marker_with_an_OnHit_decision_loads`,
    `OnHitDecisionTests.An_opener_hit_asks_before_round_1`;
  - the `StrengthThreshold` warning query (M1-15b carry, RM:811-813)
    shows in the attack preview as a warning, never a refusal, with an
    untrained-weapon warning beside it (a new warning id, not
    `CommandError.Untrained`) (lead's call; critique 7). **Built (Tasks 6
    and 12):** `WeaponPreviewBasicsTests.Strained_and_untrained_warn_but_do_not_refuse`;
  - the Exploit gate refuses `natural.*` by id, not by the roll ability
    (owner answers 2026-12-09, item 4). **Built (Task 18):**
    `MonsterAttackTests.A_natural_attack_never_takes_Exploit_even_declared_Dexterity`.
- **M1-16c:** (split by owner answer 1, 2026-12-09. **Built in M1-16c-1:**
  step 6 (Graze), step 12's Skewer, `VerbFired`, `hook` ids, OQ ruling 3's
  effect kinds, Skewer test 19 and SK-2, and the untrained verb-off half.
  The B11 `SecondaryEligible` seam is built; its guard is carried to
  M1-35. The provisional fields `modes`, `strengthOnly`, `oncePer` and
  `effectKinds` are read or settled in 16c-1; `ownTurnOnly`,
  `previewHint`, `verbSourcedMove` and `optional` were left for 16c-2.
  **Built in M1-16c-2** ([plan](../superpowers/plans/2026-12-10-m1-16c-2-verb-state.md)):
  the items below, each marked with what built it.)
  - the verb pipeline steps 9 and 10, and step 12's Cleave (steps 6 and
    12's Skewer are built in 16c-1). **Built:** Topple (step 9), Push
    (step 10) and Cleave (step 12), in W 7.5's order
    (`VerbPipelineOrderTests`);
  - the opt-out input for Push, Topple and Cleave (ruling 7). **Built:**
    `UseAbilityCommand.DeclineVerb` (lead's call 6;
    `OptOutTests.Declining_an_optional_verb_is_accepted`);
  - the provisional verb fields of plan call 4 (`modes` and `effectKinds`
    were settled in 16c-1). **Closed, field by field:**
    - `trigger`: settled in 16c-1, by `VerbHooks` and the loader's trigger
      check (16c-1 Task 1);
    - `policy`: unchanged here; Parry built in 16d-1; Receive built in
      16d-2 (`ReceiveTests.A_Receive_kept_by_policy_never_spends_nothing`,
      `ReceiveTests.A_non_party_ask_me_Receive_does_not_fire`,
      `AskMeMoveTests.An_ask_me_Receive_suspends_after_the_step_before_any_d20`);
    - `previewHint`: read through `VerbPreview.Second` and `Landing`,
      pinned by `VerbRecordTests.Each_built_verbs_preview_hint_has_a_reader`;
      `plantedBadge` and `qualifyingSquares` carry to M1-25; `wardAc` is
      read in M1-16d-1 (the Parry preview line; its badge is M1-25's);
      `zoneRing` is read by `Queries.ReceiveRing` (built in M1-16d-2,
      `ReceiveRingTests`) and drawn in M1-25;
    - `ownTurnOnly`: read by Aim and Lunge (16c-2 Task 9);
    - `verbSourcedMove`: read by Push (16c-2 Task 7): a second
      verb-sourced move on the same unit in the same round is dropped;
    - `optional`: read by the opt-out (16c-2 Task 4);
  - Nick and the attack counter (cross-spec B9); the counter is built in
    M1-16b (M1-16b ruling 5). **Built** as lead's call 10 reads WA-37's
    "Nick adds its attack to the open Attack action": Nick's attack
    spends none of the action's attacks and lapses when another action
    starts (REC ruling 5) (`NickTests.Nick_keeps_the_Attack_action_open`,
    `NickTests.Nick_lapses_after_another_action`);
  - the hand swap and its ITEMS 18.1 row (cross-spec B10). **Built:**
    `SwapHandsCommand` (lead's call 11; `HandSwapTests`), the ITEMS 18.1
    row and the 7.1 note;
  - the Cleave anchor (critique C6). **Built** (owner answer 4):
    `CleaveTests.The_anchor_follows_the_push`;
  - (Graze's damage path, critique C5, and Skewer test 19 with SK-2 are built in 16c-1.)
  - Shove's Prone does not share Topple's count (N2, synth §4). **Built:**
    `ToppleTests.Shove_prone_after_a_Topple_attempt_lands`
    (`sharesToppleCount` is on `verb.topple` since M1-21a; the
    universal Shove has none);
  - (the secondary-target seam, B11, is built in 16c-1; its guard is carried to M1-35;)
  - Topple's Prone as the first verb Prone source (`act.shove_prone`
    already applies Prone), and the verb-moved mark. **Built** (the
    M1-13a and M1-13b carries above);
  - the opener and `turnId` (Q8): the raise at combat declaration is
    M1-16b's (M1-16b lead's call 5). **Built** (owner answer 5): Aim on
    the opener (`AimTests.An_opener_aims_and_round_one_aims_again`), no
    Lunge (`LungeTests.An_opener_never_lunges`), and no off-hand unlock
    or Nick (`OffHandAttackTests.An_opener_never_unlocks_the_off_hand`);
  - (the effect kinds of open questions ruling 3, W 20.1, are built in 16c-1;)
  - whether an `attack`-cost use (Shove, grapple) counts as an
    Attack-action attack for the off-hand trigger, moved here from
    M1-16b (M1-16b ruling 5). **Answered** by owner answer 2: it does not
    (`OffHandAttackTests.Other_attacks_do_not_unlock_it`). Lead's call 8
    reads Aim's and Lunge's "attack" the same way
    (`AimTests.A_shove_does_not_spend_Aim`,
    `LungeTests.A_shove_does_not_use_up_the_lunge`);
  - `attacksDeclaredOwnThisTurn` and the other W 20.3 own-turn movement
    fields, built with Aim (**lead's call**; M1-16b record 8 item 7).
    **Built:** `TurnBudget.SquaresMoved`, `AttacksDeclared` and
    `LightAttackAction`, and `CombatState.TurnStartAdjacent` and
    `LungeUsed` (`MovementFactsTests`);
  - the untrained rule's verb-off half (W 10.2), on M1-16b's
    `Training.IsTrained` and its fixture seam (M1-16b ruling 2). **Built
    in 16c-1:** `GrazeTests.An_untrained_wielder_does_not_graze`,
    `SkewerTests.An_untrained_wielder_does_not_skewer`,
    `VerbAvailabilityTests.The_verb_is_on_or_off`;
  - the off-hand trigger needs its own record of an Attack-action attack
    this turn: the 16b-2 budget closes to (0, 0) (M1-16b-2 plan call 11).
    **Built:** `TurnBudget.LightAttackAction` (lead's call 8;
    `OffHandAttackTests.The_off_hand_waits_for_an_attack`).
- **M1-16c-1's share of W 21.2** (built; tests in `tests/Core.Tests`):
  - test 26 (Graze): `GrazeTests` (`A_miss_grazes_for_the_wielders_Strength`,
    `A_second_miss_in_the_same_turn_does_not_graze`,
    `The_next_own_turn_grazes_again`, `A_natural_1_grazes`,
    `A_hit_does_not_graze`, `A_minion_takes_no_Graze`,
    `A_ward_that_turns_a_hit_into_a_miss_denies_Graze`,
    `A_ward_taken_on_a_roll_that_missed_anyway_allows_Graze`,
    `A_suspended_and_resumed_miss_grazes_as_an_unsuspended_one`);
  - test 19 (Skewer's line): `SkewerLineTests` (`Next_square_follows_the_line`
    (8 directions, octants, knight's offsets), `From_offset_origin`,
    `Same_square_throws`, `Secondary_eligible_reads_the_order`) and
    `SkewerTests` (`A_foe_behind_the_target_whose_AC_the_roll_meets_is_skewered`,
    `A_foe_behind_whose_AC_the_roll_does_not_meet_is_missed_and_the_key_is_spent`,
    `A_natural_20_hits_the_second_beyond_its_AC_without_a_crit`,
    `A_knights_offset_past_a_wall_corner_stops_the_line`,
    `A_miss_does_not_skewer`, `The_line_stops_without_a_key` (empty,
    wall, edge, ally, Hidden, non-participant));
  - the 16c-1 halves of tests 5 and 18 (bounds and order): `SkewerTests`
    (`A_second_Skewer_in_the_same_turn_does_nothing`,
    `The_next_own_turn_skewers_again`,
    `An_opener_Skewer_does_not_block_the_first_turn_Skewer`,
    `Skewers_VerbFired_comes_before_ExploitApplied`,
    `A_killing_hit_skewers_from_the_square_the_primary_died_on`) and `GrazeTests`
    (`An_opener_Graze_does_not_block_the_first_turn_Graze`);
  - the verb-on query: `VerbAvailabilityTests.The_verb_is_on_or_off`; the
    records and keys: `VerbRecordTests`
    (`Each_built_verb_names_its_hook`) and `LastUsedStateTests`
    (`A_verb_key_round_trips_and_reaches_the_digest`);
  - box 3 for Graze and Skewer: `WeaponPreviewTests`
    (`Weapon_preview_odds_are_exact`, `Graze_preview_is_exact`,
    `Skewer_preview_is_exact`, `A_stopped_Skewer_line_previews_no_line`,
    `The_property_covers_every_kind`).
- **M1-16c-2's share of W 21.2** (built; tests in `tests/Core.Tests`):
  - test 5 (each verb's text, then its bounds):
    - text: `ToppleTests` (`A_hit_topples_a_target_that_fails_its_save`,
      `A_passed_save_resists_and_still_marks`, `An_auto_failed_save_topples`);
      `PushTests` (`A_hit_pushes_one_square`, `Size_limits_the_push`,
      `A_sling_pushes_at_range`); `CleaveTests`
      (`A_kill_cleaves_a_foe_beside_the_fallen_target`,
      `Cleave_adds_only_a_negative_Strength`,
      `A_thrown_handaxe_does_not_cleave`);
      `AimTests.The_first_unmoved_attack_aims`;
      `LungeTests.Moving_two_squares_to_a_new_foe_lunges`; `NickTests`
      (`Nick_frees_the_bonus_action`,
      `A_Nick_throw_keeps_ranged_in_melee_disadvantage`);
      `OptOutTests.Declining_an_optional_verb_is_accepted` (W 7.1's "may");
    - bounds: `CleaveTests` (`A_second_Cleave_in_the_same_turn_does_nothing`,
      `A_paired_handaxe_cleaves_once_per_turn`,
      `The_next_own_turn_cleaves_again`,
      `An_opener_Cleave_does_not_block_the_first_turn_Cleave`);
      `ToppleTests` (`A_second_attacker_in_the_same_round_does_not_topple`,
      `The_next_round_topples_again`, `A_prone_target_is_not_attempted`,
      `An_opener_Topple_does_not_block_round_ones_Topple`); `PushTests`
      (`A_second_Push_in_the_same_round_is_dropped`,
      `The_next_round_pushes_again`,
      `An_opener_Push_does_not_block_round_ones_Push`);
      `NickTests.Nick_is_once_per_turn`;
      `OffHandAttackTests.An_attack_unlocks_one_off_hand_attack`;
      `AimTests.An_earlier_attack_spends_Aim`;
      `LungeTests.A_second_attack_on_the_same_foe_does_not_lunge`;
  - test 14: `OffHandAttackTests` (`The_off_hand_waits_for_an_attack`,
    `Other_attacks_do_not_unlock_it`, `The_unlock_survives_a_set_swap`,
    `The_unlock_survives_a_set_swap_to_a_bonus_off_hand`,
    `An_off_hand_attack_keeps_the_Attack_action_open`,
    `An_opener_never_unlocks_the_off_hand`); `NickTests`
    (`Nick_frees_the_bonus_action`, `An_off_Nick_costs_the_bonus`,
    `Nick_lapses_after_another_action`,
    `Dazed_allows_Nick_but_not_the_bonus_off_hand`,
    `Nick_keeps_the_Attack_action_open`);
  - test 18 (the 16c-2 half): `VerbPipelineOrderTests`
    (`Topple_comes_before_the_push`,
    `Cleave_comes_after_the_landing_and_before_Exploit`);
    `SkewerTests.A_pushed_primary_is_skewered_from_its_new_square`;
    `CleaveTests.The_anchor_follows_the_push`. "Vex's Helped before a Nick
    attack" carries to M2;
  - test 21: `PushTests` (`A_fixture_push_and_Push_sum`,
    `A_fixture_push_into_a_wall_collides`,
    `A_verb_only_push_into_a_wall_is_blocked`,
    `A_cut_verb_part_does_not_fire`); `ForcedPlanTests`
    (`A_verb_moved_target_drops_verb_parts_first`,
    `The_drop_runs_before_the_cut`);
    `ForcedResolveTests.A_second_verb_shove_in_the_same_round_does_not_move`.
    This is with the fixture `test.wa.push1`; the Thunderous case:
    **built in M1-16e-3** (`ThunderousTests.Thunderous_and_Push_sum_to_3`,
    `.Thunderous_into_a_wall_collides`,
    `.A_verb_moved_target_is_still_pushed_2`);
  - test 24: `AimTests` (`The_first_unmoved_attack_aims`,
    `Aim_under_disadvantage_still_exploits`,
    `An_earlier_attack_spends_Aim`, `Moving_one_square_spends_Aim`,
    `An_opener_aims_and_round_one_aims_again`). Vex carries to M2; Settled
    Aim built in M1-16e-1 (`AimTests.Settled_Aim_aims_after_1_square`,
    `Settled_Aim_does_not_aim_after_2`,
    `Settled_Aim_still_exploits_under_disadvantage`);
  - test 28: `OffHandAttackTests` (`The_off_hand_adds_no_positive_modifier`,
    `A_low_off_hand_roll_still_deals_1_per_part`). The hand crossbow
    carries to M2;
  - test 29: `DualWieldTests.Each_hand_attacks_with_its_own_weapon`;
    `HandSwapTests` (`Out_of_combat_the_swap_is_free_and_takes_no_tick`,
    `In_combat_the_swap_spends_the_bonus_action`,
    `A_swap_after_a_dagger_attack_lets_Nick_apply`, `Refusals`);
  - test 32: `MovementFactsTests` (`Own_steps_count_one_square_each`,
    `A_crawl_counts_one_square_for_its_cost`,
    `A_drag_counts_for_the_dragger_only`, `Adjacency_is_taken_at_turn_start`,
    `An_opener_writes_no_facts`); `LungeTests`
    (`Moving_two_squares_to_a_new_foe_lunges`,
    `A_foe_adjacent_at_turn_start_is_not_lunged`,
    `Being_pushed_two_squares_does_not_lunge`, `An_opener_never_lunges`);
  - box 3: `WeaponPreviewTests` (`Preview_equals_resolution`,
    `Weapon_preview_odds_are_exact`, `Topple_preview_is_exact`,
    `Push_preview_lands_where_resolution_does`, `Cleave_preview_is_exact`,
    `OffHand_preview_equals_resolution`, `The_property_covers_every_kind`).
- **M1-16d-1's share of W 21.2** (built; tests in `tests/Core.Tests`):
  - test 3 (its reaction half): `ExploitTests`
    (`Exploit_applies_on_an_opportunity_attack`,
    `An_own_turn_Exploit_does_not_block_an_Exploit_on_a_reaction`);
  - test 7 (its leave half): `ThreatTests` (`Leaving_reach_2_provokes`,
    `Moving_2_to_1_next_to_a_pike_does_not_provoke`,
    `An_unseen_square_at_reach_2_provokes`,
    `Disengage_stops_a_reach_2_leave`, `A_set_swap_changes_the_zone`);
    `OpportunityWeaponTests` (the pick rows). The enter and
    shared-reaction rows are in M1-16d-2's share line;
  - test 31 (its reaction half): `GrazeTests`
    (`A_Graze_on_the_own_turn_does_not_block_a_Graze_on_an_opportunity_attack`,
    `A_Graze_on_a_reaction_does_not_block_the_next_own_turn_Graze`);
    `SkewerTests.A_Skewer_on_the_own_turn_does_not_block_a_Skewer_on_an_opportunity_attack`;
    `CleaveTests.A_Cleave_on_the_own_turn_does_not_block_a_Cleave_on_an_opportunity_attack`;
  - Parry: `ParryTests` (`Parry_turns_a_hit_into_a_miss`,
    `Parry_answers_every_close_attack`, `Parry_answers_an_opportunity_attack`,
    `Only_Parry_answers_an_OA_roll`,
    `An_ask_me_parry_suspends_and_both_answers_finish`);
    `OpportunityAttackTests.An_OA_and_a_Parry_share_the_movers_reaction`;
  - replay: `ReactionReplayTests` (`An_OA_with_Push_replays_identically`,
    `A_Parry_replays_identically`,
    `A_parry_policy_command_replays_identically`,
    `An_ask_me_OA_that_pushes_replays_identically`,
    `A_parry_policy_and_a_push_replay_across_two_fights`);
  - box 3: `WeaponPreviewTests` (`Opportunity_preview_equals_resolution`,
    `Weapon_preview_odds_are_exact`, and the Parry cases of
    `Preview_equals_resolution`).
- **M1-16d-2's share of W 21.2** (built; tests in `tests/Core.Tests`):
  - test 7 (its enter and shared-reaction rows): `ReceiversTests`
    (`Entering_reach_2_from_3_receives`, `A_step_from_2_to_1_does_not_receive`,
    `Leaving_the_zone_does_not_receive`,
    `Entering_from_an_unseen_square_at_2_receives`,
    `Entering_at_1_past_a_wall_corner_receives_with_the_haft` (a query-level
    pin only: no legal M1 step reaches a distance-1 Receive),
    `Exempt_movers_are_not_received`,
    `Fear_exemption_is_judged_where_the_step_began`,
    `A_minion_mover_is_not_received`,
    `A_dragged_pike_holder_never_receives_its_dragger`); `ReceiveTests`
    (`Entering_reach_2_is_received_after_the_step`,
    `Moving_2_to_1_inside_a_pike_zone_is_not_received`,
    `An_OA_and_a_Receive_on_one_step_fire_in_that_order`,
    `A_Receive_spent_on_entry_leaves_no_OA_on_leave`,
    `An_OA_spent_on_leave_leaves_no_Receive_on_entry`,
    `A_fleeing_frightened_mover_is_not_received`,
    `A_minion_entering_is_not_received_and_the_reaction_is_kept`,
    `The_drag_holders_step_is_received_and_the_follow_is_not`);
  - test 3 (its Receive half): `ExploitTests`
    (`Exploit_applies_on_a_Receive`,
    `An_own_turn_Exploit_does_not_block_an_Exploit_on_a_Receive`);
  - test 31 (its Receive half):
    `ExploitTests.A_Receive_writes_its_turn_keys_under_the_movers_turn_id`.
    A weapon has one verb, and the pike's is Receive, so no weapon can
    carry Receive and Graze, Skewer or Cleave; Exploit is not a verb, so
    these halves close through Exploit;
  - replay: `ReactionReplayTests` (`A_Receive_replays_identically`,
    `A_missed_Receive_replays_identically`,
    `An_ask_me_Receive_replays_identically`,
    `A_declined_ask_me_Receive_replays_identically`,
    `A_Receive_kill_replays_identically`,
    `An_off_turn_charge_on_a_Receive_replays_identically`,
    `A_shared_reaction_replays_across_rounds`,
    `Receive_and_onHit_policies_replay_across_two_fights` (a Receive fires
    in fight 1; the policies hold in fight 2),
    `An_Exploit_on_a_Receive_replays_identically`). Two replay rows wait:
    "a Receive hit that pushes the mover" for M1-16e-3 with Keep Back
    (owner answer 17; **built in M1-16e-3**,
    `ReactionReplayTests.A_Keep_Back_Receive_push_replays_identically`),
    and a parried Receive for M1-22 (no enemy holds a weapon
    set before then);
  - box 3: `WeaponPreviewTests` (`Receive_preview_equals_resolution`,
    `A_Receive_preview_is_refused_when_it_would_not_fire`), and
    `Queries.ReceiveRing` (`ReceiveRingTests`). Dropped in execution, since
    no legal M1 step reaches a distance-1 Receive: the `pike haft` preview
    property row and Task 5's `A_haft_Receive_at_1_is_bludgeoning`; the
    haft pick is pinned at the query
    (`ReceiveWeaponTests.A_pike_receives_with_the_haft_at_1`).
- **M1-16c-2:**
  - W 21.2 test 18's Skewer-after-push half: a fixture push of 1 plus a
    spear, with the line running from the pushed square. This pins owner
    answer 4's "after step 10". **Built:**
    `SkewerTests.A_pushed_primary_is_skewered_from_its_new_square`.
- **M1-16d:** (split by owner answer 8, 2026-12-10. **Built in M1-16d-1**
  ([plan](../superpowers/plans/2026-12-10-m1-16d-1-threat-reactions.md)):
  the items below marked built, each with its test. The rest are carried
  to M1-16d-2 (built, see its share line) or later, as marked.)
  - per-holder reach and threat (the `Threat.cs:61` comment). **Built:**
    `ThreatTests` (`A_pike_threatens_1_and_2`,
    `An_itemless_unit_threatens_only_1`, `Leaving_reach_2_provokes`);
  - whether Skewer's second unit gets a reaction window (Interpose, wards)
    is decided with M1-16d's reactions; 16c-1 gives it none. **Closed**
    by W 7.6 :961 ("It gets no reaction window and no verb"; lead's call
    18), with no code: `Skewered` already opens none;
  - Graze, Skewer and Exploit apply when `Resolution.Opportunity` and
    Receive run through `WeaponAttack` (W 7.2 rule 3). Test rule 10: a
    Graze or Skewer spent on the wielder's own turn fires again on an
    opportunity attack in another unit's turn. `VerbOf` gains a reaction
    input, so Topple (`conditionsUsed`), Aim and Lunge (`ownTurnOnly`) are
    off on reactions. **Built for the OA** (Receive's half: built in
    M1-16d-2 through Exploit, see the share line):
    `GrazeTests.A_Graze_on_the_own_turn_does_not_block_a_Graze_on_an_opportunity_attack`,
    `SkewerTests.A_Skewer_on_the_own_turn_does_not_block_a_Skewer_on_an_opportunity_attack`,
    `ExploitTests.Exploit_applies_on_an_opportunity_attack`,
    `VerbAvailabilityTests.WeaponAttack_Plan_on_a_reaction_has_no_aim_and_no_topple`;
  - the OA weapon choice and the `leaveZone` record (critique A4:
    `OpportunityRecordTests.cs:40, :59-63`; a record storing
    `resolve.attack` against rule 5). **Built:** the pick
    (`OpportunityWeaponTests`, lead's call 5) and the record as a policy
    carrier only
    (`OpportunityRecordTests.A_leaveZone_record_loads_as_a_weapon_policy_carrier`);
  - Receive and its exemptions (critique B4, C3, C4). **Built in
    M1-16d-2:** `ReceiveTests` (`Disengage_frees_the_mover_from_Receive`,
    `A_Hidden_mover_is_not_received`,
    `A_fleeing_frightened_mover_is_not_received`),
    `ReceiversTests.Fear_exemption_is_judged_where_the_step_began`;
  - the Parry window (cross-spec B1), and whether Parry's "melee attack
    roll" includes reach attacks and monster melee at-wills (critique
    C8). **Built** (owner answer 14: every close attack):
    `ParryTests.Parry_turns_a_hit_into_a_miss`,
    `ParryTests.Parry_answers_every_close_attack`;
  - the held-event set, its DTO and the digest if an ask-me Parry
    suspends after `AttackDeclared` (critique B5;
    `MoveFramePersistenceTests`, the `StandTests` guard). **Closed:** the
    held set is unchanged, since every event 16d-1 raises is a non-rule
    event (`WeaponFrameTests.A_suspended_Parry_frames_Held_holds_no_AttackDeclared`);
  - `effects-vocabulary.md:382` (`nonMinion`) and the AB 7.3 named
    exception that goes with the Parry window (critique B8). **Built:**
    the vocabulary row (Parry's half) and the AB 7.3 note (owner answer
    11);
  - W 9.5 settles Q4's launcher case; unarmed threat is an amendment
    (critique D3); the opportunity-attack EV of a launcher-only holder
    reads M1-16b ruling 3 (no proficiency on its improvised blow).
    **Built:** `OpportunityWeaponTests.A_launcher_only_OA_adds_no_proficiency`,
    `OpportunityWeaponTests.A_pike_haft_OA_adds_proficiency_when_trained`,
    `OpportunityWeaponTests.An_unarmed_OA_adds_proficiency`. The unarmed
    threat amendment is **closed** by owner answer 9 and the W 8 note;
  - W 21.2 test 3's "on reactions" half and test 31's "turn ids across
    reactions" half (critique A7). **Built:** in the share line above;
  - Push on reactions with the segment end. **Built:**
    `PushTests.An_opportunity_attack_with_Push_ends_the_movers_segment`,
    `AskMeMoveTests.An_ask_me_opportunity_attack_that_pushes_ends_the_step`;
  - the move frame and its hardening. **Built** (lead's call 1):
    `MoveFramePersistenceTests.A_resumed_frame_whose_candidate_is_not_a_leaveZone_reaction_throws`,
    `MoveFramePersistenceTests.A_resume_asks_no_provoker_at_or_below_the_reactor`;
  - `nonMinion` (critique C10: moving it from M1-22 needs owner
    sign-off; 16a ships it as data with no reader). **Built for Parry**
    (owner answer 10): `ReactionTests.A_minion_is_filtered_for_Parry`,
    `ParryTests.A_minion_attack_is_not_parried`. Receive's half is built
    in M1-16d-2:
    `ReceiveTests.A_minion_entering_is_not_received_and_the_reaction_is_kept`;
    the opportunity attack's half stays M1-22's;
  - the off-turn `onHit` policy (`never`, `ifKills`, `always`, `ask`;
    CL 8.3), where an `onHit` charge first fires on an opportunity
    attack, tested on a fixture charge (M1-16b ruling 4; **lead's call**
    on the split with M1-16e; M1-16b record 8 item 17). **Carried:**
    `never` and `always` to M1-16d-2; `ifKills` to M1-20 (built in
    M1-20d) and `ask` to M1-25 (M1-16e owner answer 21). **Built in
    M1-16d-2** (`never`, `always`): `OffTurnOnHitTests`
    (`Off_turn_never_spends_nothing`,
    `Off_turn_always_takes_the_first_payable_charge_on_an_opportunity_attack`,
    `A_condition_charge_never_fires_on_a_reaction_attack`,
    `A_Receive_hit_under_always_pays_the_charge`),
    `OffTurnOnHitCommandTests.SetOnHitPolicy_refusals`;
  - `Resolution.Opportunity` runs through `WeaponAttack` (16b-2 left it
    `AttackResolve`), where the step-7 off-turn guard (16b-2: `never`)
    reads the policy of the off-turn `onHit` carry above (RM:1092-1095).
    **Built:** `OpportunityWeaponTests.The_OA_is_declared_with_role_Opportunity`;
    the guard's policy reader is built in M1-16d-2 (`OffTurnCharge`;
    `OffTurnOnHitTests.Off_turn_always_takes_at_most_one`).
  - Carried from M1-16c-2:
    - the opt-out, Topple, Aim and Lunge off on reactions through
      `VerbOf`'s reaction input (Aim and Lunge read `ownTurnOnly`).
      **Built:** `OpportunityWeaponTests` (`An_opportunity_attack_never_topples`,
      `An_opportunity_attack_never_aims`,
      `An_opportunity_attack_never_lunges`); no opt-out on reactions
      (lead's call 10; `WeaponPreviewTests.A_reaction_preview_offers_no_opt_out`);
    - Push on reactions. **Built** (above);
    - Parry on Cleave's reaction window. **Built:**
      `CleaveTests.A_Parry_on_the_Cleave_roll_turns_a_hit_into_a_miss`,
      `CleaveTests.An_opportunity_attack_cleaves_with_a_Parry_only_window`;
    - off-hand reactions (W 11.3 :1277). **Built:**
      `OpportunityWeaponTests.An_off_hand_OA_adds_the_full_Strength_modifier`,
      `OpportunityWeaponTests.An_off_hand_reaction_spends_no_off_hand_attack`;
    - the verb `policy` field (Parry and Receive), unchanged in 16c-2,
      and the `wardAc` and `zoneRing` preview hints. **Built for Parry:**
      `ReactionTests.A_policy_for_Parry_is_accepted`,
      `ReactionTests.Parrys_default_policy_is_ifItChangesOutcome`, and
      `wardAc` as the Parry preview line
      (`WeaponPreviewTests.Weapon_preview_odds_are_exact`). Receive's policy
      and `zoneRing` are built in M1-16d-2 (the `policy` and `zoneRing`
      lines above).
- **M1-16d-2** (from the M1-16d-1 plan's "Open" section; **built**
  ([plan](../superpowers/plans/2026-12-10-m1-16d-2-receive.md)), item by
  item):
  - Receive (critique B4, C3, C4) with its exemptions (owner answer 12)
    and its `nonMinion` half (owner answer 10: a minion entering is never
    struck, the reaction is kept). **Built:** in the share line above;
  - C4's distance-1 weapon (the haft, or none for a haftless pike).
    **Built** as lead's call 7 (W 7.1 "this weapon"; the W 8 note):
    `ReceiveWeaponTests` (`A_pike_receives_with_the_haft_at_1`,
    `A_haftless_pike_has_no_Receive_at_1`). No legal M1 step reaches a
    distance-1 Receive, so the haft branch is pinned at the query only;
  - the off-turn `onHit` policy `never`/`always` (`Unit.OffTurnOnHit`,
    `SetOnHitPolicyCommand`) with the VG 6.4 rule 5 guard. **Built:**
    `OffTurnOnHitTests.A_condition_charge_never_fires_on_a_reaction_attack`,
    `OffTurnOnHitCommandTests.SetOnHitPolicy_refusals`;
  - `MoveFrame.Phase` and the save-18 pins. **Built** (lead's call 1):
    `MoveFramePersistenceTests.A_resumed_enter_frame_whose_reactor_no_longer_receives_throws`,
    `AskMeMoveTests.A_resumed_enter_frame_never_steps_again`;
  - the `Received` event decision. **Closed:** no new event (lead's call
    10; `ReceiveTests.A_Receive_raises_no_VerbFired_and_no_marker`);
  - test 7's enter and shared-reaction (Receive + OA) rows, box 3 for
    Receive and `zoneRing`. **Built:** in the share line above;
  - "a Receive hit that pushes the mover" (W 21.2 replay). **Carried to
    M1-16e-3 with Keep Back, owner-approved** (owner answer 17): Keep Back is
    the only M1 way a Receive pushes, and `AbilityRules.cs:202-205`
    refuses the other way. **Built in M1-16e-3**
    (`ReactionReplayTests.A_Keep_Back_Receive_push_replays_identically`);
  - `AttackRole.Receive` and `VerbIds.Receive`. **Closed:** already
    appended in 16d-1 Task 1.
  - Carried from M1-14b: the 14b Receive carry (above). **Built** (above).
- **M1-17, M1-22, M1-23, M1-25, M1-37 and M1-39:** in those steps' carry lists.
- **M2:**
  - room terrain for Skewer (W 7.6: Tall pieces stop the line; Low pieces,
    Furnishings and hazards never do);
  - riders: W 7.2 rule 9's at-will rider bound on Skewer's second unit,
    and its weak-target rider;
  - the stubs' dice and items, and the SRD flags of the stubs other
    than the trident and heavy crossbow, among them the citations still
    owed for the staff (the SRD 5.2.1 Weapons table's Quarterstaff row)
    and the sabre (its Scimitar row);
  - the behaviour of Hook, Vex, Flourish and Puncture (16a ships them as
    data-only stub verb records);
  - focus items with `focusVerb`;
  - condition records' `wave` for rule 2 (critique B7);
  - W 21.2 test 30 (staff);
  - test 6 (Topple and the rider save slot; riders are M2);
  - "W 11.2 grips beyond the blocked off hand", re-carried explicitly
    (the buckler is M2; critique B8);
  - the W 21.2 items naming Vex, Hook, Executioner's Stroke, Ready Shot
    and the hand crossbow (open questions ruling 6).
  - Carried from M1-16c-2:
    - Topple's own-save window at step 9;
    - `sharesToppleCount` [on `verb.topple`: M1-21a; on Drive Through:
      M1-21d (built); the other sources: M2-04];
    - Prone tags and Anchored;
    - the rider save slot;
    - verb borrowing (the opt-out bit becomes a list; a pending-`VerbFired`
      list in the frame);
    - the off-hand hand crossbow (test 28's half);
    - the Vex halves of tests 18 ("Vex's Helped before a Nick attack") and
      24;
    - Topple preview exactness under riders (M1-16c-2 lead's call 15).
  - Carried from M1-16d-1: the focus bash as the OA pick before the
    unarmed strike (W 14).
- **Later:** the W 21.2 item naming Notched (open questions ruling 6).
- **Roadmap gaps** (critique B7, cross-spec S1). No step builds:
  - the M1-wave W 21.3 simulator reports (damage per round by family,
    verb trigger rate, lockout watch, Receive stalls, swaps per fight);
    for the guard verbs (Parry, Receive), the trigger rate reads
    `ReactionTaken` with a `verb.` id, since they raise no `VerbFired`
    (M1-16d-2);
  - a `wave` on condition records.

### M1-16e Weapon property engine

**Goal:** The M1 weapon properties exist as records, and the W 21.1
property rules run on them.

**Implements:** W 18.2, 18.3 (M1 rows), 18.4 (M1 verb signatures);
W 21.1 rules 3 (property-raised reach), 10, 11 and 12 (property type
choice); open questions ruling 12 (D-28), [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.11.

**Depends on:** M1-16 (M1-16d-2).

**Delivers** (owner answer 23, 2026-12-12: four PRs, each with its own
plan; the answers are in the [README notes](README.md#m1-16e-1-notes-for-owners)):
- **M1-16e-1, property records** (**built**,
  [plan](../superpowers/plans/2026-12-12-m1-16e-1-property-records.md);
  rules 18, no save change): records for every M1 property and verb
  signature (`items/properties.json`); the 12 shippable M1 notables as
  item records with `base` and `properties.fixed`, with no loot channel
  (owner answer 19); W 21.1 rules 3 (property-raised reach), 10, 11 and
  12 (property type choice) as checks; Long Haft, Converted, Far-flight,
  Settled Aim and Quick Lunge act in play; the Long Haft `ReceiveRing`
  rows (`ReceiveRingTests.A_Long_Haft_pike_rings_distance_1_to_3`,
  `ReceiveRingTests.The_Long_Haft_ring_is_where_an_entering_hostile_is_received`).
- **M1-16e-2, stateless verb signatures** (**built**,
  [plan](../superpowers/plans/2026-12-12-m1-16e-2-signatures.md);
  rules 19, no save change): Heavy Push b1 (2 squares); Wide Cleave b1
  (the anchor's ring, then the wielder's ring, row-major); Floorer (a
  miss by 2 or less, not a natural 1, not parried); Long Skewer b1 (one
  ally skipped, along the true centre line); Binding Parry (a push of 1
  when a Parry was applied and the attack missed); Paired Throw; Short Grip (with the
  `ReceiveRing` distance-1 rows); Driving (automatic, own turn, 1 step,
  through `Turns.CountOwnStep`, no movement spent); the load refusal for
  an item holding two whole-weapon type changes. The open calls are
  answered: Heavy Push's and Binding Parry's pushes are verb-sourced
  (lead's call 1); Floorer runs from the miss branch with step 9's save
  (call 2) in a fixed miss-branch order (call 3) and sets Topple's round
  mark (call 4); Binding Parry resolves at step 6b (call 7).
- **M1-16e-3, item pools and charge properties** (**built**,
  [plan](../superpowers/plans/2026-12-12-m1-16e-3-pools-charges.md);
  rules 20, save 19; the
  [README notes](README.md#m1-16e-3-notes-for-owners)):
  item-owned pools on `ItemInstance` (ITEMS 12.8, 18.1 `spent`): `fight`
  pools refill at fight start, `rest` pools are spent and refill at a
  short rest (the refill **built** in M1-18b), and the ITEMS refill
  vocabulary gains `fight`; held-item charge abilities read by
  `NextOnHit`, `OffTurnCharge` and `Payable`; Thunderous (lift
  `AbilityRules.CheckOnHit` rules 3 and 7; the non-verb push in the
  step-10 sum and `PushContributes`; the whole charge skipped on a
  reaction, owner answer 20; W 21.2 test 21's case on a fixture
  Thunderous warhammer); Keep Back (the off-turn policy; the
  replay rows "a Receive hit that pushes the mover" and "Keep Back"; the
  walk ends on displacement, M1-16d-2 lead's call 3, an owner FYI);
  Quickdraw with `QuickdrawTypeConflict` (a `greyed_reasons.json` row);
  Forestroke; the `AbilityUse.Opens` close pin. Open calls for its plan:
  whether Keep Back's push is verb-sourced, and how a step-10 drop that
  can be predicted gates the step-7 spend; Forestroke on the opener
  (owner answer 5) and on an OA or Receive that is the fight's first
  attack; the walk order of held-item granted abilities merged with
  `Unit.Abilities` in `NextOnHit`. Carried from M1-16e-2: Keep Back's push
  takes Binding Parry's no-size-limit reading (M1-16e-2 lead's call 9).
  The open calls are answered: the pool is declared on the property
  record and spent on the instance (owner answer 28); Keep Back's push is
  verb-sourced (lead's call 9); a charge whose step-10 part predictably
  does nothing is not offered or spent (call 11); held abilities and
  item grants walk as one ordinal, distinct union (call 8); Forestroke
  is the item's first attack each fight, the opener, OA and Receive
  included (owner answer 26); Quickdraw is automatic (owner answer 27).
- **M1-16e-4, movement grants** (**built**,
  [plan](../superpowers/plans/2026-12-12-m1-16e-4-movement-grants.md);
  rules 21, save 20 for Lunging's turn-scoped grant field, owner answer
  22; owner answers 30-33 in the
  [README notes](README.md#m1-16e-4-notes-for-owners)): Kiter's Step (a second Enter
  walk after Receive; skipped when a Keep Back push displaced the mover;
  the W 21.2 replay row "Kiter's Step on a split move"); Lunging as a
  turn-scoped free 2-square grant that ends at the holder's next attack,
  with no OA from the target (owner answer 22). Carried from M1-16e-2:
  Kiter's Step must not trigger on a Driving step (Driving spends no
  movement and raises no `MovementUsed`): **built in M1-16e-4**
  (`DrivingTests.Driving_never_triggers_Kiters_Step`). Carried from
  M1-16e-3: Kiter's Step reads `Engine.StillOn` (the Keep Back
  displacement test); the pools of Lunging and Kiter's Step (`pool` on
  their property records, read through `ItemPools`): **built in
  M1-16e-4** (`KitersStepTests.A_Keep_Back_push_skips_Kiters_Step_and_the_shrine`,
  `ItemPoolTests.Lunging_max_is_1_2_2_by_band`,
  `ItemPoolTests.Kiters_step_max_is_1_1_2_by_band`). Built: Kiter's Step
  as a third enter walk after Receive and before the shrine, default
  `always` (owner answer 30; `KitersStepTests.A_hostile_stepping_adjacent_is_stepped_away_from`,
  `KitersStepTests.Receive_resolves_before_Kiters_Step`); Lunging as a
  free command that names its target (owner answer 31), whose target
  makes no OA on a granted step but still Receives (owner answer 32;
  `LungingTests.The_target_makes_no_OA_on_a_granted_step`,
  `LungingTests.The_target_still_Receives`), with the answer-31 lock
  (`LungingTests.After_a_granted_square_an_attack_on_another_unit_is_refused`)
  that lifts when the target dies or leaves and holds when it is Hidden
  (owner answer 33; `LungingTests.A_target_gone_lifts_the_lock`,
  `LungingTests.A_Hidden_target_keeps_the_lock`).

Carried into M1-16e, each pointed at the sub-step that builds it:
- Carried from M1-16a (open questions ruling 6): the W 21.2 items naming
  Settled Aim (**built in M1-16e-1**, below), Thunderous and Keep Back
  (**built in M1-16e-3**: `ThunderousTests.Thunderous_and_Push_sum_to_3`,
  `KeepBackTests.A_Receive_hit_under_always_pushes_1_and_spends`) and
  Kiter's Step (**built in M1-16e-4**:
  `KitersStepTests.A_hostile_stepping_adjacent_is_stepped_away_from`, and
  the replay row "Kiter's Step on a split move",
  `ReactionReplayTests.Kiters_Step_on_a_split_move_replays_identically`).
- Thunderous as the first content `onHit` consumer, with its step-7
  choice (M1-16b) on a real record (M1-16b ruling 4): **built in
  M1-16e-3** (`ThunderousTests.Thunderous_and_Push_sum_to_3`). Its
  off-turn policy on a real record (M1-16d-2) is met there by the pinned
  skip under `Always` (owner answer 20) and by Keep Back as the off-turn
  spender (`KeepBackTests.A_Receive_hit_under_always_pushes_1_and_spends`).
- Carried from M1-16b-2:
  - lift `AbilityRules.CheckOnHit` rules 3 (resolve) and 7
    (forcedMovement) for Thunderous's push and Fortitude save at W 7.5
    steps 10-11 (M1-16b-2 Task 8): **built in M1-16e-3**
    (`OnHitRecordTests.An_onHit_save_resolve_loads`);
  - "at most one `onHit` taken per hit" and "a taken `onHit` is paid
    before the damage roll": dropped here. M1-20 keeps its copies of
    both (W 7.5 is followed literally; promoted call Q5) [both reread in
    M1-20d, lead's calls 6 and 7: kept].
- Carried from M1-16c-2:
  - non-verb `onHit` forced movement in `AbilityUse.Opens` and in the
    step-10 sum: **built in M1-16e-3**
    (`ForcedResolveTests.An_out_of_combat_Thunderous_attack_on_an_ally_is_NotInCombat`,
    `StepTenTests.The_push_part_index_is_returned_not_assumed_last`);
  - step 7, and record damage and effects, on a Cleave hit: M1-20 (in
    its list);
  - Heavy Push (`PushSquares`), Floorer, Wide Cleave (`CleaveCandidate`),
    Driving (`Turns.CountOwnStep`) and Paired Throw: **built in
    M1-16e-2** (`PushTests.A_Gatebreaker_hit_pushes_2`,
    `FloorerTests.A_miss_by_2_topples`,
    `WideCleaveTests.A_Wolfcleaver_cleaves_a_hostile_adjacent_only_to_the_wielder`,
    `DrivingTests.A_push_steps_into_the_vacated_square`,
    `NickTests.Paired_Throw_Nick_throw_has_no_adjacent_disadvantage`);
  - Reaping: M3, with the Headsman's Greataxe (W 18.6);
  - Lunging: **built in M1-16e-4**
    (`LungingTests.Two_granted_steps_spend_no_movement_and_count_as_moved`,
    `MovementFactsTests.Two_granted_squares_qualify_Lunge`);
  - Settled Aim and Quick Lunge (`AimMaxMoved`, `LungeMinMoved`):
    **built in M1-16e-1** (`AimTests.Settled_Aim_aims_after_1_square`,
    `LungeTests.Quick_Lunge_lunges_after_1_square`,
    `MovementFactsTests.An_attack_after_one_square_with_Quick_Lunge_marks_the_target`);
  - W 21.2 test 21's Thunderous case: **built in M1-16e-3**
    (`ThunderousTests.Thunderous_and_Push_sum_to_3`).
- Carried from M1-16d-1:
  - the off-turn `onHit` policy's `ifKills` and `ask` (owner answer 13):
    `ifKills` to M1-20 (built in M1-20d) with Hew, `ask` to M1-25 (owner
    answer 21);
  - Thunderous under the M1-16d-2 guard (VG 6.4 rule 5): **built in
    M1-16e-3**, the whole charge skipped (owner answer 20;
    `ThunderousTests.Thunderous_is_skipped_whole_on_a_reaction`);
  - Short Grip: **built in M1-16e-2**
    (`ShortGripTests.A_Short_Grip_pike_thrusts_at_1_with_disadvantage`).
- Carried from M1-16d-2:
  - the W 21.2 replay row "a Receive hit that pushes the mover", built
    with Keep Back (W 18.4; owner answer 17): **built in M1-16e-3**
    (`ReactionReplayTests.A_Keep_Back_Receive_push_replays_identically`);
  - the enter walk after a displacing Receive: **built in M1-16e-3**,
    keeping lead's call 3 (the walk ends), an owner FYI
    (`KeepBackTests.A_Keep_Back_Receive_ends_the_enter_walk_and_skips_the_shrine`);
  - Kiter's Step as a second Enter-phase reaction (relax `CheckMoving`'s
    Enter rule, and set its order against Receive): **built in M1-16e-4**,
    Receive first (`KitersStepTests.Receive_resolves_before_Kiters_Step`,
    `AskMeMoveTests.An_ask_me_Receive_then_an_ask_me_Kiters_Step_ask_in_turn`,
    `MoveFramePersistenceTests.A_Kiter_frame_saves_loads_and_resumes_to_the_same_result`);
  - Short Grip at distance 1 (re-run the `ReceiveRing` property rows):
    **built in M1-16e-2**
    (`ReceiveRingTests.A_haftless_Short_Grip_pike_rings_1_and_2`). Long Haft's distance-3 ring: **built in M1-16e-1** (the
    `ReceiveRingTests` rows above);
  - `IfKills` and `Ask`: `ifKills` to M1-20 (built in M1-20d), `ask` to
    M1-25 (owner answer 21);
  - Thunderous under the guard: **built in M1-16e-3** (owner answer 20;
    `ThunderousTests.Thunderous_is_skipped_whole_on_a_reaction`);
  - the non-verb `onHit` push in the step-10 sum: **built in M1-16e-3**
    (`ThunderousTests.Thunderous_and_Push_sum_to_3`).

Carries out of M1-16e-1, each also listed in its step: M1-17 and M1-33
(properties on shields and armour), M1-18 (refill of `rest` pools),
M1-20 (`IfKills` with Hew; the rereads), M1-22 (monster carriers),
M1-23 (the AI's reach and Settled Aim), M1-25 (the property UI). Those
past M1:
- **M2:** b3 behaviour; Edge, Parrying, Ricochet, Fan Throw, Lunge
  Guard, Deflect and Driving Graze (refused on M1 items through
  `PropertyRules.NotInM1`); rolled lines with `rollable`, `hiddenMax`,
  `obvious` and `tags[]`; the per-attack type pick for `altDamageType`
  and for a 2-type `typeChange` (until then the runtime deals the first
  type); the focus-verb half of W 21.1 rule 10; the Rowan Staff; records
  for the M2-verb signatures Long Hook, Crack, Long Flourish and Warding
  Staff; records for the M2 signatures with no record (Biting Cleave,
  Shared Vex, Riposte, Pry Deep and Bore; W 18.4); the b3 halves of the
  M1-16e-2 signatures (Heavy Push "choose 1-3", the Wide Cleave chain,
  the Long Skewer third unit); Heavy Push on Hook; Wide Cleave with
  `minReach` 2 (the haft-strike reach quirk, `WeaponAttack.Melee` with
  `Weapons.Reach`); `Whole` with `LargestDie` on one item, with Edge;
  Floorer with Upend and Sure Form (VG 6.4); Binding Parry on a
  `countsAsParry` ward (W 7.5 step 6b); the first multi-target weapon
  ability (Fan Throw): an out-of-reach locked target after a Binding
  Parry push (M1-16e-2 lead's call 20).
- **M3:** Reaping and the Headsman's Greataxe.

Carries out of M1-16e-3, each also listed in its step: M1-16e-4
(`Engine.StillOn`; Lunging's and Kiter's Step's pools; **built in
M1-16e-4**, above), M1-17 (the AR-40
cap and Forestroke; `fightUses` against per-item pools), M1-18 (refill
of item `rest` pools), M1-20 (`ifKills` and Keep Back), M1-22 (`uses:1`),
M1-23 (monsters spending item charges), M1-25 (the charge line, the
Thunderous Take preview, the Quickdraw swap surface and
`QuickdrawTypeConflict`, a Quickdraw opt-in), M1-33 (no item carries
Keep Back). Those past M1:
- **M2:** unify the stack `Spent` and the property `Pools` into the
  ITEMS 18.1 map; wands' `spent = max − rolled`; pools for rolled lines;
  "limited" (CO 7.1) widened to item pools for a charge that applies a
  hard condition; M2's rider gate lets a reserving save through (lead's
  call 15).

Carries out of M1-16e-4, each also listed in its step: M1-18 (refill of
the Lunging and Kiter's Step `rest` pools), M1-20 (Bar the Way and the
Lunging grant), M1-22 and M1-23 (monster and AI use; the AI reading
`Queries.KiterSquare`), M1-25 (the Kiter square pick, policy UI and
hint; Lunging's activation, target pick, preview line and the two greyed
buttons; party-knowledge filtering of the two Kiter queries), M1-30 and
M1-35 (traps and the arena lock on the Kiter step; M1-35 also a Lunging
target outside the fight), M1-33 (no M1 item carries Kiter's Step).
Those past M1:
- **M2:** Rough terrain costs granted squares at the step cost; Ready
  Shot's split-move replay row (W 21.2).

**Done when:**
- [x] W 21.1 rules 10 and 11 pass on the real M1 property records, and
  the property halves of rules 3 and 12 are checks, not deferrals.
  **Built in M1-16e-1:** `W211CheckTests` (the rule 3, 10, 11 and 12
  rows and `Each_check_is_registered_and_passes_on_the_repository_content`)
  and the README W 21.1 table with its 13 named checks
  (`W211CheckTests.Every_W_21_1_rule_is_a_refusal_a_check_or_a_named_deferral`).
- [x] The W 21.2 items for Thunderous, Kiter's Step, Keep Back (with the
  replay case "a Receive hit that pushes the mover") and Settled Aim
  pass. Settled Aim: built in M1-16e-1
  (`AimTests.Settled_Aim_aims_after_1_square`,
  `.Settled_Aim_does_not_aim_after_2`,
  `.Settled_Aim_still_exploits_under_disadvantage`); Thunderous and Keep
  Back built in M1-16e-3 (`ThunderousTests.Thunderous_and_Push_sum_to_3`,
  `ReactionReplayTests.A_Keep_Back_Receive_push_replays_identically`);
  Kiter's Step built in M1-16e-4
  (`KitersStepTests.A_hostile_stepping_adjacent_is_stepped_away_from`,
  `ReactionReplayTests.Kiters_Step_on_a_split_move_replays_identically`).

### M1-17 Armour, AC and shields

**Goal:** Armour class is a query, and armour and shields behave as
designed.

**Implements:** AR 6, 7, 8, 10.1–10.5 (M1 rows), 12.1 (the natural-armour
seam), 13 (M1 rows), 14.1–14.6 (M1 rows), 15, 16.1–16.3 (M1 rows; `critDowngradesThisFight` is M2, owner answer
OQ4 (a)), 17.1, 17.2 (M1 rows); AR-6, AR-7, AR-8, AR-14, AR-33, AR-35, AR-36, AR-40, AR-41, AR-42,
AR-45, AR-50, AR-51. AR 12.2–12.3 (level shift and the verified loadouts)
are M1-22's.

**Depends on:** M1-16.

**Out of scope:** the buckler and its grip rule; piercing and the
reduction cap; Pitted Armour (Later); worn pieces and the location rule;
the Reliquary and tower shields; the M2 armour verbs and signatures;
Guarding, Bashing Rim and Shelter; Proof; steps 0 and 0b and tier 3b of
the window; Pry Deep; Staggered; the AR 16.4 suggested recipient (M1-33).

**Split (owner answer 34, 2026-12-16).** M1-17 ships as ten PRs (owner
answer 34, amended 2026-12-18 by QS: 17d ships as 17d-1 and 17d-2;
amended 2026-12-18 by owner answer OQ1 of M1-17f-1, delegated: 17f ships
as 17f-1 and 17f-2; and amended 2026-12-18 by owner answer OQ1 of
M1-17g-1, delegated: 17g ships as 17g-1 and 17g-2), each with its own plan; the answers are in the
[README notes](README.md#m1-17a-notes-for-owners). Like M1-16a, every
M1-17 PR bumps the rules version once per PR (17d-1 to 25, 17d-2 to 26,
17f-1 to 28, 17f-2 to 29, 17g-1 to 30, 17g-2 to 31); only 17f-1 bumps the save (to 21).
- **M1-17a, armour and shield records**
  ([plan](../superpowers/plans/2026-12-16-m1-17a-armour-records.md);
  **built**; rules 22, no save change): the SRD 5.2.1 check (AR 15.1) and
  `CREDITS.md`; `items/armour.json` and `items/averbs.json` (Supple,
  Sure-Footed and Ringed, inert); the typed armour and shield family
  fields; the item sub-records `armour{}` and `shield{}`; leather, hide,
  chain shirt, chain mail and the shield as families and items;
  `ItemFixtures.Shield` and `ChainMail` re-pointed to content; AR 17.1
  rules 1–19 as refusals, checks or named deferrals (the
  [README table](README.md#ar-171-on-the-m1-data)). Done-when share: box
  2's table (ticked in 17g-2).
- **M1-17b, AC query and Pry**
  ([plan](../superpowers/plans/2026-12-16-m1-17b-ac-and-pry.md);
  **built**; rules 23, no save change): `VisibleAC` and `AC(unit, attack)`; the
  band read from the wearer's level and the Dexterity modes; a shield
  counts in the active set only, and only if the unit is trained; the
  natural and monster armour seam; the armour and shield training seams
  with `CanWear`; the OD-9 gate on moving a shield into a set; Pry drops
  the shield part; every reader of `armourClass` migrates, Skewer's second
  unit included; Pry's preview line and its box-3 row (shield half).
  Done-when share: box 1's "AC query" M1 rows and "shield in active vs
  spare set".
- **M1-17c, requirements**
  ([plan](../superpowers/plans/2026-12-18-m1-17c-requirements.md);
  **built**; rules 24, no save change): armour `IsStrained` (gear Strength
  counted, conditions excluded); Strained speed −2, verb off, signatures
  off: the `Armour.VerbOn` contract; their outcome tests land with Ghost
  Step (17f-2, **built**), Low Stance (17f-1, **built**) and Double Ring (17g-1, **built**); Weighty, Stiff and
  Clatter; armour verbs off when the wearer is untrained, Strained or a
  minion. Done-when share: box 1's "Requirements" M1 rows. `CanWear`
  priority's `Untrained` half is built in M1-17b (`ArmourTrainingTests`);
  `LocationOccupied` and reaction-cap suppression are M2.
- **M1-17d-1, gear property records and the live armour properties**
  ([plan](../superpowers/plans/2026-12-18-m1-17d-1-gear-properties.md);
  **built**; rules 25, no save change): the `base`/`properties` refusal
  lifted for armour and shields; the gear property tables
  (`armourMinor`, `armourMajor`, `averb`, `shieldMinor`) with `hook`,
  `negates`, a fight-start `window`, `resist` and the SRD fields, and gear
  eligibility with the table-to-category matrix and a symmetric
  `notWith`; the 18 M1 armour and shield `prop.*` records and the 11 AR
  14.6 notables (owner answer 35; the live map below); the signature line
  (Hound-Collar Mail's authored Unbowed); AR 17.1 rule 11 as
  `content.AR171.OneTable` and rule 14's hook half as a load refusal
  (rule 13's `prop.*` half is built in M1-17a: `content.AR171.PropName`
  reads every `prop.*` record, so 17d-1's join it on load); AR 8.1 rule 8
  over `averb.*` (`content.W211.PropertyCopy`); W 21.1 rule 11 on shields;
  AR-50; AR-45's magic-item citations and `CREDITS.md` line; Fitted,
  Muffled, element-proof, Quickdraw on a shield and the Spiked Boss set
  conflict live. Done-when share: none of its own.
- **M1-17d-2, the shield bash**
  ([plan](../superpowers/plans/2026-12-18-m1-17d-2-shield-bash.md);
  **built**; rules 26, no save change):
  `AttackMode.Bash` and `AttackKind.Bash`; the bash frame and preview
  parity; the bash as an OA pick per owner answer Q6 (b) (after the haft,
  before the improvised blow); Spiked Boss's piercing bash, Heavy Push and
  Driving on a shield live. Done-when share: none of its own.
- **M1-17e, reaction window with Interpose**
  ([plan](../superpowers/plans/2026-12-18-m1-17e-interpose.md);
  **built**; rules 27, no save change):
  the AR 10.4 tiers (1, then
  2 for allies and Interpose, then 3a); the Interpose record and trigger;
  Pry skips Interpose; Interpose and any reaction AC bonus deny Floorer
  (owner answer 36); carried from M1-17b (call 16): `Replan` is not
  hardened against a shield moving during a suspension (and a suspended
  shield bash, whose frame holds the shield instance; M1-17d-2), so 17e
  and 17f must recheck that once a reaction can move gear (built: the
  guard; a gone bash shield already throws in `FrameOf` (pinned); closed
  in M1-17f-1, lead's call 15: Raise cannot change during a suspension,
  since every command but the answer is refused `DecisionPending` and no
  M1 reaction moves gear or a budget, so the guard needs no code change;
  `RaiseReplanTests` pins it; M2's early Raise ends and Fortified are
  by-design trips); the
  preview folds Interpose; Pry's box-3 row with an
  Interposer. Done-when share: box 1's "Reaction AC rule". **Ticks M1-16
  box 3.**
- **M1-17f-1, Raise and the off-cap verbs**
  ([plan](../superpowers/plans/2026-12-18-m1-17f-1-raise.md);
  **built**; rules 28, save 21): 17f ships as two PRs (owner answer OQ1,
  delegated; answer 34 now nine PRs). Raise (`prop.raise`, the
  Toll-Taker's Shield) is a bonus action that spends a charge and adds +2
  to the shield part until the holder's next turn starts; its saved state
  is the turn budget's `Raised` bit (the only save bump), read in
  `Armour.PartsOf`, so Pry drops it. Gear properties grant self abilities
  paid from the item's pool (`ItemPools.GearGrants`); Shadowed (Hide as a
  bonus action once a fight) is live through one. Sure-Footed (a Shove
  against the wearer has disadvantage; advantage on Topple's save against
  Prone) and Low Stance (a Shove never pushes the wearer) are live, the
  latter through `Armour.SignatureOn`, the one reader of an `averb`
  signature. `chargedAc` is a `shieldMinor`-only effect kind. The 17e
  `Replan` carry is closed (above). The Forestroke ruling (owner Q4,
  delegated): outside the cap and the charged exclusion. Done-when share:
  the Raise half of box 1's "AC query".
- **M1-17f-2, the roll-mode cap**
  ([plan](../superpowers/plans/2026-12-18-m1-17f-2-cap.md);
  **built**; rules 29, no save change): at most one gear effect changes
  an attack's roll mode, the first by priority and only when it changes
  it: Supple (an opportunity attack against a leather wearer), Ghost Step
  (a Receive against Tumbler's Leathers), Forewarned (any attack roll
  before the wearer's first turn, `Turns.FirstTurnPending`, derived) and
  Hailguard (a ranged weapon attack by a non-minion, spending a shield
  charge, with its automatic `policy{kind,filter}` and policy readers);
  none applies while the target's AC holds Raise's +2 (the charged
  exclusion, `Armour.ChargedBonus`), and when gear leaves the roll at
  Disadvantage no reaction of any tier is offered (owner answer OQ2 (b));
  Hailguard's "ask me" is decided as `always` with no prompt until M2
  (OQ3). Done-when share: box 1's "Roll-mode cap", the M1 half. Carried
  from M1-17e (**built**): the skip after gear-sourced disadvantage
  applies across every tier of the window (tier 1, the allies' tier 2
  and tier 3a). Carried from M1-17f-1 (**built**): the four Forestroke
  pins, the second-unit gear cap, the Supple and Forewarned inert-pin
  controls, the preview gear lines, the `PropertyRules` ids for Ghost
  Step, Forewarned and Hailguard, B3's policy readers, and OQ3's
  `always`. See the README's "M1-17f-2 notes for owners".
- **M1-17g-1, gear prevention**
  ([plan](../superpowers/plans/2026-12-18-m1-17g-1-prevention.md);
  **built**; rules 30, no save change): the AR-51 gear step of the
  condition pipeline (`Pipeline.Gear`, between the contest and the ward,
  and again at the step-7 re-check) stops a new condition with its three
  M1 sources, Ringed (the first Bleeding each fight, keyed on the worn
  armour and refilled at fight start), Double Ring (two a fight, three at
  band 3) and Unbowed (Prone, one per-rest charge, with the automatic
  `policy {always, nonMinion}`), never for an already-held condition or
  the wearer's own ability on itself; each stop spends one use and emits
  `ArmourVerbFired`, and the Topple preview shows Unbowed's stop.
  Done-when share: box 1's "Gear prevention" row (the M1 half) and
  Ringed's, Double Ring's and Unbowed's rule-14 outcome tests. Carried
  from M1-17f-2 (**built**): Ringed and `ArmourVerbFired`; `fightUses`
  reconciled (per-item pools); the armour-verb hooks (bound labels);
  Unbowed's `policy` (OQ2, OQ3). See the README's "M1-17g-1 notes for
  owners".
- **M1-17g-2, Adamant, the crit cap, close-out**
  ([plan](../superpowers/plans/2026-12-19-m1-17g-2-close.md);
  **built**; rules 31, no save change): Adamant goes live at W 7.5 step 6
  (a critical hit against a wearer with a charge left becomes a normal
  hit and spends one per-rest charge, with the automatic
  `policy {always, nonMinion}`), through one shared gear-policy helper
  (`Armour.GearPolicyFires`), the rule-7 crit-cap order and OQ4 (a)'s
  M1-data pin (`CritCapTests`), crit preview parity, an Adamant replay
  row, and the README "AR 17.2 on the M1 data" table with its guard
  (`AR172TableTests`). Done-when share: box 1's "Crit cap" and replay
  rows; box 1 and box 2 ticked. Carried from M1-17f-2 (**built**): the
  "AR 17.2 on the M1 data" table carries the Roll-mode cap row's M1
  mapping (box 1). Carried from M1-17g-1 (**built**): Adamant with
  OQ2 (a) and OQ3 (b) as recorded in the M1-17g-1 notes
  (`policy {always, nonMinion}`; `ReactionTests.Unbowed_setting_rows`'
  `prop.adamant` row deleted for `Adamant_setting_rows`;
  `GearHookBindingTests`' Adamant row by id; the last `Unread` row
  gone); the shared policy-switch helper beside `HailguardOf` and
  Unbowed's; the crit-cap order and OQ4's M1-data pin; crit preview
  parity; the README "AR 17.2 on the M1 data" table (built, absorbing
  box 1's 17e, 17f-2 and 17g-1 mappings); boxes 1 and 2; close-out. See
  the README's "M1-17g-2 notes for owners".

**Delivers** (each item names its PR; owner answer 34):
- `AC()` and `VisibleAC()`; unarmoured and natural armour; training and
  `CanWear` → **M1-17b** (**built (M1-17b)**).
- Leather, hide, chain shirt, chain mail (the four armour records) →
  **M1-17a** (**built**).
- Clatter, Weighty, Stiff → **M1-17c** (**built**).
- Verbs Supple, Sure-Footed, Ringed → records **M1-17a** (**built**);
  switched off when untrained, Strained or a minion **M1-17c** (**built**);
  Sure-Footed live **M1-17f-1** (**built**); Supple live **M1-17f-2**
  (**built**);
  Ringed live **M1-17g-1** (**built**).
- Shield bash → **M1-17d-2** (**built**). Raise → **M1-17f-1** (**built**). Interpose → **M1-17e** (**built (M1-17e)**).
- Roll-mode cap → **M1-17f-2** (**built**); crit cap → **M1-17g-2**
  (**built**: the rule-7 order and OQ4's M1-data pin; the per-fight
  counter is M2, owner answer OQ4 (a)).
- Carried from M1-15a: the armour and shield records (`armour{}`,
  `shield{}`) → **M1-17a** (**built**; tests use the content records).
  `CanWear` and `Untrained` for armour → **M1-17b** (**built (M1-17b)**).
- Carried from M1-15b: a shield's AC counts only while it is in the
  active set (`Inventory.Active`), so the set swap changes AC →
  **M1-17b** (**built (M1-17b)**).
- Carried from M1-16a and M1-16c-1:
  - Pry against the shield bonus → **M1-17b** (**built (M1-17b)**);
  - Pry against Interpose, and Pry's box-3 row with an Interposer →
    **M1-17e** (**built (M1-17e)**; ticked M1-16 box 3);
  - Pry's preview line → **M1-17b** (**built (M1-17b)**);
  - Pry on Skewer's second unit (W 7.6) covers the shield bonus to AC
    only, since 16c-1 gives that unit no reaction window → **M1-17b**
    (**built (M1-17b)**: closed as unreachable in M1: one verb per weapon,
    and the flail is the only M1 Pry family; `WeaponAttack.SecondAc`
    applies Pry if a later weapon pairs them);
  - the shield bash mode → **M1-17d-2** (**built**);
  - armour family `wave`, `strengthClass` (`heavyPlus`) and `verb`
    (`averb.*`) as typed armour family fields, with M1-16a's refusals,
    `WeaponStrengthClass` and the `verb.*`-only resolve kept weapon-only
    (M1-16a plan call 3) → **M1-17a** (**built**; no `training` key, told
    plainly: armour training is the `armourCategory`, M1-17a lead's call
    6).
- Armour `IsStrained` reads Strength with gear, excluding conditions
  (AR 7.1; open questions ruling 1) → **M1-17c** (**built (M1-17c)**).
- Whether `CanWear` (shield training) gates moving a shield into a
  weapon set by Retrieve, the party view or a swap; `PartyView.CheckSets`
  and `CheckSet` (`src/Core/Items/PartyView.cs` lines 167-199) check no
  training today (open decisions ruling 1, told plainly; **lead's call**
  on the step). The Vanguard is trained, so M1 play is unaffected →
  **M1-17b** (**built (M1-17b)**: the gate sits in `PartyView.CheckSet`
  (MoveItem and Retrieve, shields only, entering items only); no swap
  gate (OD-10, M2)).
- Carried from M1-16d-1:
  - the full AR 10.4 tier 1/3a split of the reaction window (16d-1 walks
    Parry first, then the pool-free ability wards in id order, then the
    pool-paid wards; lead's call 12) → **M1-17e** (**built (M1-17e)**:
    `Reactions.Window` walks tier 1, then tier 2 on an attack roll, then
    tier 3a, and a resume derives its cursor from the asked candidate's
    pool); correction: the parenthetical describes the target walk; 16d-1
    walked Parry then one ordinal pass over the holder's abilities, with
    pool-free and pool-paid wards interleaved;
  - the skip for gear-sourced disadvantage in the window (AR 10.4) →
    **M1-17f-2** (owner answer OQ2 (b)) (**built (M1-17f-2)**: one early
    return in `Reactions.Window` on `WindowAttack.GearShut`, before Parry;
    `WindowSkipTests`);
  - the shield bash as the OA pick before the unarmed strike (W 8; owner
    answer 9) → **M1-17d-2** (owner answer Q6 (b), 2026-12-18: after the
    haft, before the improvised blow; **built**).
- Carried from M1-16e-1 (records in M1-17d-1, owner answer 35):
  - Forestroke and the AR-40 cap (M1-16e-3: Forestroke is spent in
    `RecordAttackFacts` even when the roll folds or already has
    advantage; the cap must skip the spend when it suppresses
    Forestroke) → **M1-17f** (owner Q4, asked at the start of 17f)
    (**closed as moot in M1-17f-1**: owner answer Q4, delegated, puts
    Forestroke outside the AR-40 cap and outside the charged exclusion,
    so `ForestrokeOf` and its spend do not change; the four Forestroke
    pins are **M1-17f-2**'s (**built**: `ForestrokeTests`));
  - properties on shields and armour, lifting M1-16e-1's refusal of
    `base` and `properties` on a non-weapon item → **M1-17d-1**
    (**built**);
  - AR-50: Quickdraw on a shield → **M1-17d-1** (**built**);
    `props.verb.push` (Heavy Push, Driving) on a shield through its
    bash's Push, so a verb signature may match a shield bash verb (Wicket
    Shield) → records **M1-17d-1** (**built**), live **M1-17d-2**
    (**built**);
  - the armour 14.5 M1 rows (Spiked Boss, Raise, Hailguard) as `prop.*`
    records; Spiked Boss joins W 21.1 rule 11 and
    `QuickdrawTypeConflict` → records **M1-17d-1** (**built**; the
    Spiked Boss set conflict live **M1-17d-1**, its piercing bash
    **M1-17d-2** (**built**); Raise live **M1-17f-1** (**built**);
    Hailguard live **M1-17f-2** (**built**: `HailguardTests`));
  - armour budgets for signatures (Hound-Collar Mail) → **M1-17d-1**
    (**built**);
  - AR 8.1 rule 8, the copy rule over `averb.*` (M1-17a lead's call 13)
    → **M1-17d-1** (**built**);
  - AR-45's magic-item half (the citations on Fitted and Adamant, and the
    `CREDITS.md` line) → **M1-17d-1** (**built**).
- Carried from M1-16e-2:
  - Wicket Shield (the Heavy Push and Driving readers key off the
    attack's push verb and source item, so the AR-50 shield bash above
    can reuse them) → ships **M1-17d-1** (**built**), live
    **M1-17d-2** (**built**);
  - Interpose, and any reaction AC bonus, denies Floorer (owner answer
    24's Graze basis, W 7.6): widen `parried` to "a reaction AC bonus was
    applied in the window" in `Struck`, `CleaveStruck` and
    `AbilityUse.NearMissFaces` → **M1-17e** (**owner answer 36**, 2026-12-16;
    Binding Parry stays Parry-only) (**built (M1-17e)**: `WindowFired.Warded`
    feeds `Struck`'s `WeaponAttack.FloorerQualifies` and
    `AbilityUse.NearMissFaces`; correction: `CleaveStruck` is not widened,
    as a Cleave has no Topple or Floorer, and its only `parried` reader is
    `BindingParried`, which stays Parry-only).
- Carried from M1-16e-3: reconcile armour 16.3 `fightUses` (per unit)
  with per-item weapon pools (lead's call 26) → **M1-17g** (with Ringed's
  pool) (**built (M1-17g-1)**: per-item pools; lead's call 6).
- Carried from M1-17c:
  - Fitted feeds `Armour.Threshold` and Muffled `Armour.ClatterOf` (the
    single points 17c leaves for them); every `props.averb.*` reader
    gates on `Armour.VerbOn` → **M1-17d-1** (**built**; no averb
    signature reader exists yet, so the contract binds 17f and 17g-1;
    **built**: Double Ring reads it through `Armour.SignatureOn` in
    M1-17g-1);
  - the shield bash gate reads `IsStrainedBy(shield)` (AR 7.1, "the
    item's verb is off"); whether an untrained shield's bash is off is
    17d-2's call (no AR rule says so); never `Training.IsTrained` →
    **M1-17d-2** (**built**: the bash gate reads `IsStrainedBy(shield)`;
    an untrained bash is legal with its Push off);
  - Supple and Sure-Footed read `Armour.VerbOf`;
    `ArmourVerbTests.Supple_is_inert_until_M1_17f` flips into an
    outcome-change test → **M1-17f** (Sure-Footed **built (M1-17f-1)**:
    read by id through `Armour.VerbOn` (`ArmourVerbIds.SureFooted`) in
    `Resolution.SkillSetup` and `WeaponAttack.ToppleSave`,
    `SureFootedTests`; Supple and its pin → **M1-17f-2** (**built**:
    `Armour.GearRollMode` reads it through `Armour.VerbOn`
    (`ArmourVerbIds.Supple`);
    `ArmourVerbTests.Supple_gives_an_opportunity_attack_disadvantage`));
  - Ringed reads `Armour.VerbOf`;
    `ArmourVerbTests.Ringed_is_inert_until_M1_17g` flips into an
    outcome-change test → **M1-17g** (**built (M1-17g-1)**:
    `ArmourVerbTests.Ringed_stops_the_first_Bleeding_each_fight`).
- Carried from M1-17d-1:
  - the bash: replace
    `ArmourPropertyInertTests.The_bash_properties_are_inert_until_M1_17d_2`
    (deleted in M1-17d-2) with outcome-change tests (Spiked Boss's piercing bash, Wicket
    Shield's Heavy Push, Driving on a shield); Ready's off-hand branch
    and `RoleOf` keep the ability's own hand (the bash sources from the
    off hand without becoming an off-hand attack); `Weapons.AttackAbilities`
    answers `[Strength]` for the bash before it reads the weapon record;
    the OA pick inserts the bash between the haft and the improvised blow
    (Q6 (b)); `Armour.IsShieldTrained` is not seam-aware, so a seam unit
    is refused the bash (AR 10.5; M1-17d-2 lead's call 3), and
    `IsShieldTrained` stays seam-blind, as the seam never reaches it; `WeaponPreviewTests`
    `AssertDeclinedVerb` and `The_property_covers_every_kind` read
    `.Weapon!.Verb`, so they widen to the bash verb; an untrained bash is
    legal (Strength, no proficiency, Push and its signatures off, Spiked
    Boss on), a Strained bash loses Push with no attack disadvantage, the
    bash is a mode of `act.attack` (any unprofiled main-hand
    weapon-attack ability of attack cost; M1-17d-2 lead's call 2) (Strength flat, never Exploit, Parry
    answers it), and the preview warns for an untrained or strained shield
    → **M1-17d-2** (**built**);
  - Forewarned reads its `window` for `forewarnedOpen`; `grants` for
    Raise and Shadowed; the policy and the `nonMinion` filter for
    Hailguard; Raise's charged-AC kind; Ghost Step and Low Stance read
    their signature through `Armour.VerbOn`, with `Armour.SignatureOn` and
    its architecture test; flip the 17f pins of `ArmourPropertyInertTests`
    → **M1-17f** (**built (M1-17f-1)**: the `grants` for Raise and
    Shadowed (`ItemPools.GearGrants`); Raise's kind is `chargedAc`,
    legal only on a `shieldMinor` record; Low Stance through
    `Armour.SignatureOn` (`PropertyRules.LowStanceId`, read by
    `Armour.LowStanceOn`), pinned by
    `ArchitectureTests.Only_SignatureOn_reads_an_averb_signature`; the
    Raise, Shadowed and Low Stance pins flipped. Forewarned's `window`,
    Hailguard's policy and filter, and Ghost Step → **M1-17f-2**
    (**built (M1-17f-2)**: Forewarned reads its `fightStart` window with
    `Turns.FirstTurnPending`; Hailguard's `policy{kind,filter}` on the
    property record, read by `Reactions.Mode`, `CheckPropertySetting` and
    `Reactions.Filtered`; Ghost Step through `Armour.GhostStepOn`; the
    Forewarned and Hailguard pins flipped));
  - Unbowed, Adamant and their policy; Double Ring's pool reconciled with
    Ringed's; flip the 17g pins of `ArmourPropertyInertTests` →
    **M1-17g** (Unbowed and its policy, Double Ring's pool →
    **M1-17g-1** (**built**: `ArmourPropertyInertTests.Unbowed_stops_Prone_and_spends_a_charge`,
    `UnbowedTests`, `RingedTests`); Adamant and its policy →
    **M1-17g-2** (**built**: `AdamantTests`; `policy {always, nonMinion}`)).

**Live map** (owner answer 35): each armour and shield record, the PR
that ships it, and the PR that makes it live; until then it is inert.

| Record | Ships | Live |
|---|---|---|
| Sure-Footed | 17a | 17f-1 (**built**) |
| Supple | 17a | 17f-2 (**built**) |
| Ringed | 17a | 17g-1 (**built**) |
| Fitted, Muffled | 17d-1 | 17d-1: 17c builds Strained and Clatter with no exemption; 17d-1 adds the Fitted and Muffled exemptions and their rule 14 outcome-change tests, one PR after their rule. |
| Raise, Low Stance | 17d-1 | 17f-1 (**built**) |
| Forewarned, Ghost Step, Hailguard | 17d-1 | 17f-2 (**built**) |
| Shadowed | 17d-1 | 17f-1 (**built**; rides the gear `grants.ability` widening; its pool is a 16e-3 per-item pool (`fightUses`, reconciled in 17g-1)) |
| Unbowed, Double Ring | 17d-1 | 17g-1 (**built**) |
| Adamant | 17d-1 | 17g-2 (**built**) |
| Quickdraw on a shield; the Spiked Boss set conflict | 17d-1 | 17d-1 |
| Spiked Boss (bash type), Heavy Push and Driving on a shield | 17d-1 | 17d-2 (**built**) |
| `<element>-proof` | 17d-1 | 17d-1, through the M1-09 resistance ladder (`src/Core/Damage/Ladder.cs`), with its rule 14 outcome-change test; no M1 notable carries one, and M1-33 places theme-authored lines |
| The 11 AR 14.6 notables | 17d-1 | as their properties; loot channel M1-33 |

**Done when:**
- [x] AR 17.2 tests pass (AC query, caps, gear prevention, shield in
  active vs spare set). Every AR 17.2 row is mapped clause by clause in
  the README's [AR 17.2 on the M1 data](README.md#ar-172-on-the-m1-data)
  table, as built tests (M1-17b to M1-17g-2) or named M2 or Later
  deferrals; `AR172TableTests.Every_AR_17_2_row_is_tested_or_a_named_deferral`
  resolves every named test (**built**, M1-17g-2).
- [x] AR 17.1 content rules pass on M1 data. The table was built in
  M1-17a ([README](README.md#ar-171-on-the-m1-data)); rule 11 in
  M1-17d-1 (`content.AR171.OneTable`); rule 14's property half completes
  in M1-17g-2 with Adamant: each gear record's outcome-change test in its
  live PR, `GearHookBindingTests` with no pending row, the `Unread`
  theory deleted.
  `AR171CheckTests.Every_AR_17_1_rule_is_a_refusal_a_check_or_a_named_deferral`
  passes; the table's M1-22, M1-23, M1-35 and M1-38 deferrals lie
  outside this box's scope (its M1-19 one was built in M1-19a).

### M1-18 Healing, rests and supply

**Goal:** The hero can heal with potions and short rests, limited by
supply.

**Implements:** CN 7.2, 8, 10, 18.1; DH 8, 11.3, 12.1; AB 15;
DH-37, DH-39, DH-40, HE-1. Where each is built, part by part, is in the
[README notes](README.md#m1-18c-notes-for-owners); most of the section
ids are built only in part here. Of the change ids, none is built only
in this step:
- DH-39, the Recovery formula, is M1-09's; the potion (M1-18a) and the
  rest (M1-18b) read it.
- DH-37 and HE-1: the hero kit's 2 potions are built in M1-19c, a
  recruit's 1 is M2-21's, and the hero's camp top-up of 1 (DH-37) is M2-20's.
- DH-40: floor 1's guaranteed potion is M1-33's (with HE-3), the
  sundries are M2-18's, and the camp-issue potion is M2-20's.

**Depends on:** M1-17.

**Split (M1-18a lead's call 1, 2026-12-23).** M1-18 ships as three PRs,
each with its own plan; the owner answers and lead's calls are in the
[README notes](README.md#m1-18a-notes-for-owners). Each PR bumps the
rules version and the save version once.
- **M1-18a, drinking**
  ([plan](../superpowers/plans/2026-12-23-m1-18a-drinking.md);
  **built**; rules 32, save 22): `DrinkCommand` in and out of combat; the
  potion's `use` block and its SRD credit; `ItemUsed` and
  `ItemDestroyed{usedUp}`; `Healing.Gain` reports `HealApplied` and
  refuses an ended run. Done-when share: box 1.
- **M1-18b, supply and the short rest**
  ([plan](../superpowers/plans/2026-12-23-m1-18b-short-rest.md);
  **built**; rules 33, save 23; the
  [README notes](README.md#m1-18b-notes-for-owners)): the supply
  counter, `ShortRestCommand` and the `rest` refills. Done-when share:
  boxes 2 and 3.
- **M1-18c, armour at a rest**
  ([plan](../superpowers/plans/2026-12-23-m1-18c-armour-at-a-rest.md);
  **built**; rules 34, save 24; the
  [README notes](README.md#m1-18c-notes-for-owners)): `ItemEquipped`, the
  window in which armour may change, and M1-18's close-out. M1-18 closes
  when this PR is merged.

The designs of M1-18b and M1-18c follow. They were researched with
M1-18a and are carried here from it; each PR's plan started from its
design. Both are built.

#### Design carried to M1-18b: supply and the short rest (rules 33, save 23, boxes 2 and 3)

**Built** in M1-18b, as designed below except for these lead's calls of
its [plan](../superpowers/plans/2026-12-23-m1-18b-short-rest.md):
- the completion was built before the command (call 1);
- `Rests.Preview` is added beside the public check (call 3);
- "a fight began" also reads `FightCount`, so a fight won inside one
  tick interrupts (call 4);
- the tick split's oracle is a reference tick in the tests; the
  comparison with 20 real wait moves is kept beside it (call 7).

The check also returns `RunEnded` and `DecisionPending`, before
`InCombat`.

- **Reuse from M1-18a:** append `HealSource.Rest`; `SaveText`; extend
  both coverage tests.
- **Supply state.** `GameState.Supply` (int, appended, default 0), a
  digest field (`StateRecord` 25 → 26), a save field and a load check of
  at least 0.
  - `SupplySource { Start, Rest }` (M1-33 appends its own);
    `SupplyChanged(int Delta, SupplySource Source)`, folded in
    `InventoryFold`, refusing a zero delta and a result below 0.
  - `inventory.json`: `supplyCap` 3 (at least 1) and `supplyStart` 2 (0
    to the cap).
  - `Supply.Gain(rules, s, amount, source)` banks up to the cap and
    returns the excess. A save above the cap loads, but supply never
    rises above the cap.
- **Command.** `ShortRestCommand` has no fields (log `shortRest`) and
  runs to completion in one `Apply`, so no half-finished rest is saved.
  A rest is 20 ticks: Tick + 20, Phase + 60. There is no `RestStarted`
  event.
- **Refusals, in order:** `InCombat`; `HostileAware` (new, "An enemy can
  see you"); `NoSupply` (new, "No supply"). The M2 Sanctum ban and the
  M3 room bans go right after `InCombat`; a comment marks the place. The
  check is public, as `Drinking.Preview` is.
- **Awareness stand-in.** `Awareness.AnyHostileAware(s)`: a living unit
  of another faction can see a living party unit (`Sight.CanSee`).
  Hidden is ignored, which errs towards refusing.
- **Engine route.** Split `ApplyTick` into a begin half and an end half;
  existing tests pass unedited. Route `ShortRestCommand` before the
  command switch with an early return, as `ApplyTick`: its events must
  not be dispatched twice. Each rest tick is a fresh trigger counter,
  the begin half, Phase + 1 with `ClockStep.Act`, the end half with
  `s.Tick + 1` (the running state, not the command's input), then
  `Settle`.
- **Stop** after any tick, tick 20 included, on Ended (`RunEnded` last),
  Combat, or an aware hostile; the last two raise `RestInterrupted(int
  Ticks)`. Pending cannot happen in M1, so it throws. An interrupted
  rest keeps its elapsed ticks and gives no benefit.
- **Completion, in order (AB 15.2, DH 11.3):** `SupplyChanged(-1,
  Rest)`; per living party unit in id order, `Healing.Gain(Recovery +
  bonus, Rest)`; `Pools.Refill(unit, Rest)` for party units only;
  `ItemPools.Refilled(Rest)`; `RestCompleted`. These dispatch once, on a
  fresh counter, then `Settle`. The bonus is the best
  `medicineRestBonus` among living party units trained in Medicine, at
  least 0, read once. A rest with nothing to regain is allowed. Rest
  events stay out of `RuleEvents.Core`.
- **Box 2 (replay at every split):** a fight spends a `rest` pool and
  HP; win; drink; rest; step; a fixture adds foe 2 **after the rest** (a
  visible enemy would refuse it); the second fight spends the pool
  again. Control: without the rest, the second spend is refused.
- **Box 3:** a hero effect with a `conditionEnded` trigger moves a
  walled-off enemy into view, at ticks 3 and 20. The trigger sits on a
  separate effect, because a condition's own never fires. Supply, HP and
  `rest` pools are unchanged, and the state equals the same number of
  bare ticks. Also compare 20 bare rest ticks with 20 real wait moves
  through `Engine.Apply`, as an independent oracle.
- **Also test:** a `conditionEnded` hook fires exactly once per expiry
  across a completed rest; every `rest` property refills and no `fight`
  pool does; DH 8's rest column with and without Medicine; potion
  against rest differs by exactly the bonus; a rest in combat is refused
  with Adamant and Unbowed spends intact; over 64 firings spread across
  a rest do not throw (the bound is per tick); no M1 content uses
  `untilRest` or `untilCamp`. The random harness applies
  `ItemPools.Refilled(Rest)` at `RestCompleted`, because that refill is
  silent.
- **Docs that become false:** ITEMS 5.1, 7.3, 18.3, 19.2; AB 15; box 3
  below (the bare-ticks reading); "rest pools never refill in M1" (the
  M1-16e-3 bullet of [M1-16e](#m1-16e-weapon-property-engine); the
  README's M1-16e-3 notes, twice, and M1-16e-4 notes); the per-command
  trigger-bound text in `Engine.Apply`, `TriggerDispatch.cs`,
  `TriggerLoopException.cs`, the doc of `Effects.MaxTriggerFirings`
  (`src/Core/Effects/Effects.cs`) and section 6.3 of
  [effects-vocabulary.md](../effects-vocabulary.md).
- **No Core test covers these two:** `GameController.cs` needs a quiet
  case for each of `SupplyChanged`, `RestInterrupted` and
  `RestCompleted` (its `default` case warns "No display for event"),
  with their displays added to M1-25's carry; the `items/inventory.json`
  row of `content/README.md` needs `supplyCap` and `supplyStart`.

#### Design carried to M1-18c: armour at a rest (rules 34, save 24)

**Built** in M1-18c, as designed below, with these lead's calls of its
[plan](../superpowers/plans/2026-12-23-m1-18c-armour-at-a-rest.md), each
of which fills a gap in it:
- `RestCompleted` carries the mark, as `RestCompleted(RestMark Mark)`
  (call 1);
- `PreviewMove` returns a list of warnings, each naming the unit and the
  item (call 2);
- `InvalidTarget` also covers armour that lies on a belt or in a hand
  and is sent to an armour slot (call 3).

"Today" and the line numbers below mean the code before M1-18c.

- **Window (OQ2 (a)).** `RestMark(long Tick, int FightCount)`;
  `GameState.Rested` is null until a rest completes. Armour may change
  while no fight is active and both numbers still match the state. It
  closes on the next tick or fight; item moves and set swaps leave it
  open. A tick alone is not enough, because an opener takes no tick.
- **`Rested` is saved shape:** a digest field, a DTO field, a
  field-reach test row, and a load check (`0 <= Tick <= s.Tick`, `0 <=
  FightCount <= s.FightCount`). The rest handler writes it before the
  completion events are dispatched, and `RestCompleted` reports it, as
  handlers do for HP.
- **`ItemEquipped(int Item, ItemLocation From, ItemLocation To)`** with
  its fold case and rows, out of combat only: Pack or Armour → Armour,
  and Armour → Pack. Taking armour off uses the same event. A swap emits
  two events, the displaced piece first. One helper picks `ItemEquipped`
  when either end is an `ArmourSlot`, `IntoPack` included; armour stays
  forbidden to `ItemMoved`. The fold checks the phase, never the rest.
- **Handler order:** `UnknownItem`, `UnknownUnit`, `InCombat`,
  `InvalidTarget`, `Untrained` (armour entering an armour slot, either
  way in an exchange), `RestOnly`, then as today. `InvalidTarget` gains
  "an item entering the armour slot is not armour", which nothing checks
  today.
- **`PartyView.PreviewMove`** is public and returns the error and
  `Armour.StrengthWarning`, a warning that never refuses.
- **Re-confirm with tests:** per item equals per (unit, property) for
  `fight` pools holds, because armour cannot change inside a fight and
  every fight start refills every instance; amend AR:2179-2181 to say
  that. For M2: in a Sanctum, where `fight` pools stay unreset, an
  armour swap could be worth a fresh Ringed. `CritCapTests` holds, given
  that a rest is refused in combat and refills only when it completes.
- **Tests:** don, swap, doff; pool spends stay on the item; the window
  shuts on a step, a drink, and a fight won without a tick; it survives
  save and load; an interrupted rest leaves it shut; `Untrained` beats
  `RestOnly`. Rewrite
  `WeaponSetRulesTests.Armour_change_is_never_allowed_in_15a`, the
  armour clause of `InventoryAssert.Holds` and the transition sweep;
  `PartyViewTests`' sword row becomes `InvalidTarget`. Extend box 2's
  replay row with an armour change.
- **Docs that become false:** Commands.cs:117; PartyView.cs:17-25,
  :77-78, :193; Inventory.cs:177-180; Transitions.cs:14-15;
  `CommandError.Untrained`'s doc; ITEMS 18.1 (the party-view row) and
  19.2. The kit-issue text of ITEMS 18.1 and of the
  [starting kits design](../superpowers/specs/2026-11-23-starting-kits-design.md)
  (4.1 and section 7 item 1) is already amended (M1-18a: no
  `ItemEquipped`) and needs no work here.
- **No Core test covers this:** `GameController.cs` needs a quiet case
  for `ItemEquipped` (its `default` case warns "No display for event"),
  with its display added to M1-25's carry.

**Carried from M1-18b to M1-18c** (both **built** in M1-18c):
- `Rests.Complete` writes `Rested` before it adds `RestCompleted`, so the
  mark is set before the events are dispatched.
- Box 2's replay row,
  `ReactionReplayTests.A_rest_between_two_fights_replays_identically`,
  changes armour after the rest.

**Delivers:**
- Healing Potion: bonus action from your own belt, heals Recovery;
  stacks of 3 (**built** in M1-18a).
- Short rest: 20 ticks, no aware hostile, interrupted rests gain nothing;
  completion order (Recovery + Medicine bonus, then `rest` pools)
  (**built** in M1-18b).
- Supply counter (start 2, cap 3) (**built** in M1-18b; M1-19c gives the
  starting 2).
- The potion and the short rest route every HP gain through `Healing.Gain`
  (M1-13a), so heal cures such as Bleeding end (the potion **built** in
  M1-18a, the rest in M1-18b). Carried from M1-13a: decide whether
  `Healing.Gain` refuses an ended run (**built** in M1-18a: it throws, as
  `Harm.Deal` does).
- Carried from M1-15a:
  - `ItemEquipped`, the armour move, with its fold case and its
    transition rows. The party view emits it from a completed short rest
    until the next tick or fight. At any other time out of combat it
    refuses armour `RestOnly` (`Inventory.ArmourChangeAllowed`). Armour never
    moves with `ItemMoved`, which the fold refuses (**built** in M1-18c).
  - Drinking: `ItemUsed` and `ItemDestroyed{usedUp}` (a stack at count 0
    is deleted), with their fold cases and transition rows (**built** in
    M1-18a).
  - Supply (`SupplyChanged`) and its ITEMS 19.2 bound (**built** in
    M1-18b).
- Carried from M1-16e (M1-16e-3): the refill of item-owned `rest` pools
  at a rest (M1-16e-3 spends them but does not refill them). The reader
  is built: `ItemPools.Refilled(rules, s, RefillTag.Rest)` drops `rest`
  spends, and `RefillTag.Camp` drops `rest` spends too (as
  `Pools.Refilled` does for unit pools, a ruling of M1-16e-3 Task 4); no
  M1-16e-3 code calls either (**built** in M1-18b: `Rests.Complete` calls
  the first).
- Carried from M1-16e-4: the same refill for the Lunging and Kiter's Step
  `rest` pools (1 / 2 / 2 and 1 / 1 / 2 uses by band); until then each is
  once per run at b1 (**built** in M1-18b).
- Carried from M1-17b: the party view asks `Armour.CanWear` for each
  piece that goes onto a body, the displaced piece of an exchange
  included. `Untrained` comes before `RestOnly` (AR 16.3) (**built** in
  M1-18c).
- Carried from M1-17c: `PartyView.PreviewMove` gives
  `Armour.StrengthWarning` before the armour goes on (a warning, never a
  refusal; AR 7.1) (**built** in M1-18c; M1-37 shows it).
- Carried from M1-17g-1: the short rest refills Unbowed's `rest` pool
  (1 / 1 / 2 by band; the reader is built, `ItemPools.Refilled`)
  (**built** in M1-18b). Per item equals per (unit, property) for `fight`
  pools inside a fight (M1-17g-1 lead's call 6): **re-confirmed** in
  M1-18c by
  `ArmourChangeStateTests.Two_Ringed_mails_give_one_stop_in_a_fight`.
  Between fights two pieces have two pools.
- Carried from M1-17g-2: the short rest refills Adamant's `rest` pool
  beside Unbowed's (**built** in M1-18b). No rest runs while
  `CombatActive`, and `CritCapTests`' argument still holds:
  **re-confirmed** in M1-18c by
  `ArmourChangeStateTests.No_command_brings_in_a_second_armours_charges_during_a_fight`.

**Done when:**
- [x] CN 19.2: heal equals Recovery without the Medicine bonus (test).
  M1-18a: `DrinkingTests.A_potion_heals_exactly_Recovery`.
- [x] Replay across a rest is identical (AB 16). M1-18b:
  `ReactionReplayTests.A_rest_between_two_fights_replays_identically`.
  Since M1-18c the row also changes armour after the rest.
- [x] An interrupted rest changes nothing (test) beyond the ticks that
  passed: the state equals the same number of bare ticks. M1-18b:
  `ShortRestCommandTests.An_interrupted_rest_equals_the_same_number_of_bare_ticks`.

---

## Phase D: The Vanguard

### M1-19 Class records and hero creation

**Goal:** A Vanguard can be created with its kit, ready to play.

**Implements:** CL 7.3, 7.4, 12.1, 12.2; VG 5.5, 7.1, 7.10, 7.14, 9.1,
13.1; SK 4.1, 4.2, 5.1, 10; SK-1, SK-3, SK-10; VG-10, VG-11.

**Depends on:** M1-18; precondition D-02 (SRD check; done 2026-12-24).

**Delivers:**
- Three PRs. **M1-19a (built,
  [plan](../superpowers/plans/2026-12-24-m1-19a-class-records.md)):** the
  records and their checks, boxes 1 and 4 (rules 35, save 24).
  **M1-19b (built,
  [plan](../superpowers/plans/2026-12-24-m1-19b-the-hero.md)):** the hero:
  class id on the unit, training, grants, creation (rules 36, save 25);
  it ticks no box. **M1-19c (built,
  [plan](../superpowers/plans/2026-12-24-m1-19c-kit-and-run-start.md)):**
  the kit and run start, boxes 2 and 3 (rules 37, save 25).
- **Built in M1-19a:** class record shape and loader; option records with
  ranks; `stance` records; class pool records, with `turnAllowance` as a
  pool kind that no record uses until M1-21a. `perTargetRoundCount` is
  engine state (`RoundKeys.Topple`, `RoundKeys.VerbMoved`); its record
  kind moves to M1-21 with `sharesToppleCount` (M1-19a plan call 4)
  [M1-21a built the mark on Topple, and no record kind].
- **Built in M1-19b:** creation (`HeroCreation`): default ability array,
  2 of 5 skills, stance pick, ladder preview (`HeroCreationTests`). Any
  arrangement of the array is legal; the default is the class's. A run
  start creates the hero and gives the kit, 15 coin and 2 supply since
  M1-19c; only tests call it until the demo (M1-25) and generation
  (M1-27).
- **Built in M1-19c:** kit issue at run start (WO1): chain mail; set A
  warhammer and shield; set B greataxe; 2 Healing Potions; coin 15;
  supply 2. The kit record is `content/classes/kits.json`, `Kits.Issue`
  issues it, `RunStart.Begin` starts the run and `RunStart.Preview` is
  the creation preview
  ([README notes](README.md#m1-19c-notes-for-owners)).
- Moved to [M2-04](m2-full-run.md#m2-04-offers-and-levels-410) by
  M1-19a, because Extra Attack is level 5: the Binding Parry re-pick
  (M1-16e-2), and M1-16b-2's two carries (the `weaponAttack` target spec
  and the second Loading weapon).
- Carried from M1-14a, **built in M1-19b:** granting the universal and skill
  actions (`act.*` records) to heroes. Actions are held per unit
  (`Unit.Abilities`); only creation grants them. `act.attack`,
  the derived Attack ability, is granted with the other `act.*` actions
  (M1-16b ruling 1). The class record lists them since M1-19a
  (`grants`). Training from the class record (`weaponTraining`,
  CL 12.1) replaces M1-16b's default of simple and martial (M1-16b
  ruling 2) for a unit with a class; a classless unit keeps the default
  until M1-22.
  Evidence: `HeroCreationTests.A_created_Vanguard_holds_exactly_its_class_grants`,
  `ClassesTests.GrantsThrough_merges_the_rows_up_to_the_level_in_ordinal_order`,
  `CreatedHeroTests.Every_granted_action_is_usable_or_greyed_by_name`,
  `ClassTrainingTests`.
- Carried from M1-14b, **built in M1-19b:** granting heroes the
  opportunity-attack record and Disengage (`act.disengage`). The record
  itself, `react.opportunity`, is **built in M1-19a**. A created hero
  holds both since M1-19b; a run start creates the hero and gives the
  kit, 15 coin and 2 supply since M1-19c; only tests call it until the
  demo (M1-25) and generation (M1-27).
  `CreatedHeroTests.A_foe_leaving_a_created_Vanguards_reach_draws_an_opportunity_attack`,
  `CreatedHeroTests.A_foe_that_Disengaged_draws_none`, and for the hero's
  own Disengage
  `CreatedHeroTests.A_created_Vanguard_that_Disengaged_leaves_a_foe_unhurt`.
- Carried from M1-15a, **built in M1-19c:** kit issue emits `ItemCreated{kit}`
  (origin `{kit, 0}`, `everHeld` true), created in place in its slot (no
  `ItemEquipped`: From would equal To; amended by M1-18a), and
  `CoinChanged{delta: 15, source: kit}`, in ITEMS 18.1's creation order.
  The second kit potion is `ItemCreated` at belt 1, then `ItemMerged`
  into belt 0, which M1-15a's Belt → Belt merge row already allows.
  `KitIssueTests.The_Vanguard_kit_is_issued_as_eight_events_in_creation_order`.
- Carried from M1-17a (see the
  [README AR 17.1 table](README.md#ar-171-on-the-m1-data)): AR 17.1 rule
  16's class-data half, **built in M1-19a**
  (`ClassRecordTests.The_training_refusals_name_their_rule`); the kit
  names the content ids `item.armour.chain_mail` and
  `item.shield.shield`, **built in M1-19c**
  (`KitRecordTests.The_Vanguard_kit_is_the_approved_one`).
- Carried from M1-17b:
  - the class's starting training has its own fields, `armourTraining`
    and `shields`, beside the ceilings `armourTrainingCeiling` and
    `shieldTraining`: **built in M1-19a** (OQ1 (b), taken by delegation);
  - **built in M1-19b:** they replace M1-17b's seam default
    (`(heavy, true)`) for a unit with a class (`ClassTrainingTests`); a
    classless unit keeps it until M1-22;
  - **built in M1-19c:** kit issue asserts `Armour.CanWear`
    (`KitIssueTests.CanWear_is_asserted_on_the_unit_itself`);
  - the ceilings bound the training offers, which are
    [M2-04](m2-full-run.md#m2-04-offers-and-levels-410)'s (AB 10.2).
- Carried from M1-17c, **built in M1-19c:** the Vanguard's derived speed 5
  (Weighty in chain mail) is shown in the creation preview and in the
  kit. Both need the kit's chain mail. M1-19b pins the number:
  `CreatedHeroTests.A_created_Vanguard_in_chain_mail_has_speed_five`.
  M1-19c shows it:
  `CreationPreviewTests.The_default_Vanguards_preview`,
  `RunStartTests.The_started_Vanguard_has_speed_five_and_AC_18_then_16`.
- Carried from M1-18a, **built in M1-19c:** the kit creates its potions
  and armour in place, because an `ItemEquipped` whose `From` equals `To`
  is refused (M1-18c).
  `KitIssueTests.The_Vanguard_kit_is_issued_as_eight_events_in_creation_order`
  lists no `ItemEquipped`.
- Carried from M1-18b (and M1-18a), **built in M1-19c:** the run start,
  after the kit issue, gives the starting supply through `Supply.Gain(rules, s,
  rules.Inventory.SupplyStart, SupplySource.Start)`, which emits
  `SupplyChanged`: `RunStartTests.The_starting_supply_is_the_tunings`,
  `RunStartTests.A_short_rest_is_no_longer_refused_for_supply_after_run_start`.
  The demo's run has 0 supply until M1-25, and every rest there is
  refused `NoSupply`.
- Carried from M1-19a to M1-19b, all **built in M1-19b**:
  - the unit's class id. `RulesContext.FromContent`'s maximum of 0
    becomes a lookup of the unit's class (`ClassDefinition.Pools`, then
    `PoolRecord.MaxAt`); it stays 0 for a unit whose class does not list
    the pool. `MaxAt` throws past level 3. Built as `Unit.Class` and
    `Classes.Of`: `UnitClassStateTests`,
    `PoolRecordTests.A_unit_without_the_class_has_no_Patch_Up`,
    `PoolRecordTests.A_class_pool_maximum_is_read_at_the_units_level`;
  - the grants by level:
    `ClassesTests.GrantsThrough_merges_the_rows_up_to_the_level_in_ordinal_order`;
  - a hero's ability array is not tied to the class's suggested one (the
    class record accepts any arrangement of the spread as its suggested
    array):
    `HeroCreationTests.Every_arrangement_of_the_spread_and_every_skill_pair_builds`;
  - an unknown class id throws `InvalidOperationException` from a
    `Classes.Of(rules, unit)` query, with no load check (rules-aware
    checks are queries):
    `ClassesTests.An_unknown_class_id_throws_naming_the_unit_and_the_class`,
    `UnitClassStateTests.A_class_id_that_names_no_record_still_loads`;
  - the SRD 5.2.1 check of the other universal actions, before the grant
    makes them playable: Dash (p. 180), Disengage and Dodge (p. 181),
    Grappling (p. 182), Unarmed Strike (p. 190), and Hide and Search in
    the same glossary. Done 2026-12-24 and recorded in the
    [plan](../superpowers/plans/2026-12-24-m1-19b-the-hero.md), Vanguard
    design 18.1 and
    [issue #22](https://github.com/LucasBBacon/DungeonTTRPG/issues/22#issuecomment-8019436535).
- Carried from M1-19a (final review, deferred), **built in M1-19b**: a
  fixture pool that repeats a content pool's id was refused with a text
  that blamed the `pools` parameter; the text now blames the fixture pool
  and names `classes/pools.json`
  (`PoolRecordTests.A_fixture_pool_repeating_a_content_id_names_the_content_file`).
- Carried from M1-19a, all **built in M1-19c**:
  - the V21 checks need a pure `Kits.Problems(rules, class, kit,
    abilities)` that returns every refusal. `Kits.Issue` throws on a
    non-empty list at the class's suggested array; the checks call
    `Problems` and never `Issue`: `KitProblemTests`,
    `KitIssueTests.A_kit_with_problems_is_refused_with_each_text`,
    `ArchitectureTests.No_static_check_calls_Kits_Issue`;
  - the checks wrap `RulesContext.Create` and report a
    `ContentLoadException` as one failure, at `$.kits`. Their `Reads` name
    every file `RulesContext.Create` reads, `classes/classes.json` and
    `classes/kits.json` among them:
    `ArchitectureTests.ContentFiles_names_every_file_the_rules_are_built_from`,
    `V21CheckTests.Content_the_rules_refuse_is_one_failure_a_check`;
  - `KitAcFloor` asks its two AC questions only of a kit that neither
    `KitSetLegal` nor `KitTrained` would fail; checks run in no order, so
    the condition is inside the check. It always checks the number
    itself. Being Strained does not lower AC, so chain mail gives 16 in
    every arrangement of the ability array:
    `V21CheckTests.KitAcFloor_asks_the_AC_only_of_a_legal_trained_kit`,
    `KitProblemTests.Chain_mail_gives_18_and_16_in_every_arrangement`.
- Carried from M1-19b, all **built in M1-19c** (rules 37, save 25):
  - `classes/kits.json`, `Kits.Problems` and `Kits.Issue`
    (`KitRecordTests`, `KitProblemTests`, `KitIssueTests`);
  - a run start that calls `HeroCreation.Build`, issues the kit and gives
    the supply:
    `RunStartTests.A_run_starts_with_the_kit_then_the_supply`;
  - `CoinChanged{kit, 15}`:
    `KitIssueTests.Kit_issue_emits_CoinChanged_15_from_kit`;
  - V21 (a) to (e) and `KitIssueStable`: `V21CheckTests`,
    `KitIssueStableTests`;
  - `Armour.CanWear` is asserted when the kit is issued:
    `KitIssueTests.CanWear_is_asserted_on_the_unit_itself`;
  - `Hp == HitPoints.Max` is asserted after the kit is issued, never
    written:
    `RunStartTests.Every_arrangement_starts_at_full_HP_and_120_start_Strained`;
  - the creation preview with the kit: speed 5, and AC 18 with set A and
    16 with set B (`RunStart.Preview`):
    `CreationPreviewTests.The_default_Vanguards_preview`.
    `HeroCreation.Ladder` has no numbers;
  - the README lines that said a real run has no supply or potion until
    M1-19 are corrected.

**Done when:**
- [x] `content.*` class rows pass (`MissingRestDefensiveTool`,
  `ForbiddenClassGrant`, `ClassGatedContent`, `NameCollision`, cap of 8).
  M1-19a: `content.DH21.MissingRestDefensiveTool` (on the declared
  feature; the heal's permille half is M1-20a-2's, built),
  `content.CL122.ForbiddenClassGrant`, `content.CL122.ClassGatedContent`
  (item tags; no record has a requirement field yet),
  `content.ABL145.CapOfEight` and `content.ABL145.ClassPools`
  (`ClassCheckTests`); `NameCollision` through `V7.NameRegistry` and
  `content.CL10.ClassNames` (`ClassNameTests`).
- [x] V21 (a)–(e) pass; V21t `KitIssueStable` (byte-identical across
  reload and replay). M1-19c: ten static checks, `V21.KitMundane` to
  `V21.KitAcFloor` (`V21CheckTests`); `KitPackEmpty` is a load refusal
  and `KitIssueTests.The_kit_leaves_the_pack_empty_and_one_belt_slot_free`;
  `V21.KitIssueStable` (`KitIssueStableTests`,
  `RunStartTests.The_events_alone_rebuild_the_started_state`). Carried by
  name: the companion halves of (b) and (c) to M2-21, the on-hit half of
  `KitVerbPerSet` to M1-21, its focus and `fallbackOnly` parts to M2-09,
  each with a Done-when box there
  ([table](README.md#v21-a-to-e-on-the-m1-data)).
- [x] `CoinChanged{kit, 15}` is emitted. M1-19c:
  `KitIssueTests.Kit_issue_emits_CoinChanged_15_from_kit`, and in a run
  start `RunStartTests.A_run_starts_with_the_kit_then_the_supply`.
- [x] D-02: the wording of Patch Up, Onslaught, Extra Attack and Shove
  checked against SRD 5.2.1 before any class record is written, recorded
  in the plan and on the issue, as M1-09 recorded the crit check (open
  questions ruling 15). M1-19a: the
  [plan](../superpowers/plans/2026-12-24-m1-19a-class-records.md)'s D-02
  section, Vanguard design 18.1 and
  [issue #22](https://github.com/LucasBBacon/DungeonTTRPG/issues/22#issuecomment-8015827268),
  before the first class record.

**Out of scope:** kit issue before floor generation is wired in M1-27.

### M1-20 Vanguard level-1 kit

**Goal:** The Vanguard's level-1 mechanics work in combat.

**Implements:** VG 6.4–6.7, 7.2–7.4, 9.2, 11, 12.1; VG-2, VG-6,
VG-7 (to M2-04, M1-20a-1), VG-16 (to M1-23, M1-20c), VG-23; CL-6.

**Depends on:** M1-19.

**Delivers:**
In seven PRs. **M1-20a-1 (built, [plan](../superpowers/plans/2026-12-24-m1-20a-1-the-records.md)):**
the content records and their loaders; the records of Patch Up, Press, Hew and Empower load, and no
unit held them then (Patch Up since M1-20b; Press and Hew since M1-20d; Empower since M1-20e) (rules 37, save
25; no box). **M1-20a-2 (built, [plan](../superpowers/plans/2026-12-24-m1-20a-2-the-checks.md)):** the
checks (boxes 1 and 2, and `FlagNotCondition` of box 3; rules 37, save 25). **M1-20b (built,
[plan](../superpowers/plans/2026-12-24-m1-20b-patch-up-and-onslaught.md)):** Patch Up and Onslaught
(box 4; rules 38, save 26). **M1-20c (built,
[plan](../superpowers/plans/2026-12-25-m1-20c-bar-the-way.md)):** Bar the Way (boxes 5 and 6; rules 39,
save 27). **M1-20d (built, [plan](../superpowers/plans/2026-12-25-m1-20d-press-and-hew.md)):** Press and
Hew (rules 40, save 27; no box). **M1-20e (built,
[plan](../superpowers/plans/2026-12-25-m1-20e-empower.md)):** Empower (rules 41, save 28; no box).
**M1-20f (built, [plan](../superpowers/plans/2026-12-26-m1-20f-momentum.md)):** Momentum and the close (box 3; rules 42, save 29).

Patch Up; Techniques (Press I, Hew I, Empower I on the M1
verb lines); M1-20 adds only the Techniques: the step-7 choice is
M1-16b's and the off-turn policy: built in M1-16d-2 (`never`, `always`); `ifKills` here with Hew (M1-16e
owner answer 21) [built in M1-20d: `IfKillsTests`]; `ask` M1-25 (M1-16b ruling 4); Onslaught;
Momentum [built in M1-20f: `MomentumClauseTests`]; Bar the Way stance;
`conditions.equiv.json` [built in M1-20a-1]. Bar the Way sets a per-turn stopped marker that
a later speed raise cannot undo (D-18, [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 2.2); the
snapshot version, state digest shape, `GameState` validation and
RulesVersion rise after M1-11's. [the marker: built in M1-20c, three
budget fields, rules 39, save 27: `StoppedBudgetTests`] Patch Up routes every HP gain through
`Healing.Gain` (M1-13a), so heal cures such as Bleeding end. Carried
from M1-13a: the `techniquePush` tag [built in M1-20a-1; read since M1-20d: `PressTests`], and Techniques as
real sources of the M1-13a condition records (through the ability `effects` object form)
[built in M1-20e, by Empower on Topple (`EmpowerToppleTests`): no rank I Technique applies a condition
itself. The object form's first Technique is M2-04's; M1-20f writes that carry; written into M2-04, with a box].
Carried from M1-14b: Bar the Way's stop applies inside the provoke stage
(`Engine.Provoke`), when the opportunity attack hits and before the
leaving step (VG 7.4, W 8), not through end-of-command trigger dispatch
[built in M1-20c: `Resolution.Opportunity`, for the automatic and the
asked attack].
Carried from M1-16b-2:
- lift `CheckOnHit` rule 6 (damage parts) for Hew, a separate damage part
  doubled on a crit (CL 8.3; M1-16b-2 Task 8) [the rule is lifted in
  M1-20a-1; the damage acts since M1-20d: `HewTests`];
- reread plan call 18's "at most one `onHit` taken per hit" (owner answer
  2026-12-09, provisional) once Techniques are real `onHit` abilities
  [reread in M1-20d, lead's call 6: kept, for gear and Techniques alike:
  `TechniqueChoiceTests.A_gear_charge_and_a_Technique_never_join_one_hit`;
  it is the owner's answer and stays the owner's to change, M1-20d
  notes];
- reread the step-7 order: a taken `onHit` is chosen and paid before the
  damage roll, so if the damage kills the target its effects never land
  but its cost is spent (W 7.5's order; M1-16b-2 Task 17) [reread in
  M1-20d, lead's call 7: nothing changes:
  `HewTests.The_charge_is_paid_before_the_roll_and_is_not_refunded`;
  M1-20d notes, point 2].
Carried from M1-16c-2 and M1-16e: step 7 and record damage and effects
on a Cleave hit [step 7: built in M1-20d, `CleaveChoiceTests`; the
record damage and effects: M1-22, with a box, since no M1 attack record
has any].
Carried from M1-16e-1:
- `IfKills` with Hew (owner answer 21): take the charge only when its
  own damage could turn the hit into a kill; carried from M1-16e-3:
  `ifKills` never takes Keep Back, which deals no damage [built in
  M1-20d: `KeepBackTests.Under_ifKills_Keep_Back_is_never_spent`,
  `IfKillsTests.A_charge_without_damage_is_never_taken`];
- the rereads of "at most one `onHit` per hit" and "paid before the
  damage roll" above (W 7.5 followed literally; promoted call Q5)
  [reread in M1-20d, lead's calls 6 and 7, above].
Carried from M1-16e-4: Bar the Way and Lunging (W 8). A grant
taken before the stop: does the stop also end its unused squares? A
grant taken after the stop adds, as Dash does. `Lunging.GrantedStep`
must read the stopped marker accordingly [built in M1-20c: yes, the
unused squares end; one taken after the stop is whole. `Lunging.Stop`
changes the grant, so `GrantedStep` reads no marker:
`BarTheWayTests.A_stop_takes_the_squares_left_of_a_Lunging_grant`].
Carried from M1-18a: Patch Up heals through `Healing.Gain` with its own
new `HealSource` member [built in M1-20b as `HealSource.Ability`, one
member for every ability that heals and not Patch Up's own, since a gear
grant's heal acts through the same path; `AbilityUsed.AbilityId` before
it names the ability (plan call 10)].
Carried from M1-19a (the class, option and stance records exist; what
they do is this step's):
- the ability records of Patch Up, Onslaught and the Techniques, with the
  ability levels that `content.ABL145.AreaCapByLevel` reads; Patch Up and
  Onslaught join the `CREDITS.md` sentence [M1-20a-1: Patch Up's and the
  Techniques' records (`ClassLinkTests.The_Vanguards_ability_records_load`),
  their levels
  (`The_Vanguards_links_name_each_ability_with_its_level`) and the credit
  (`CreditsTests.The_credits_name_Patch_Up_and_Onslaught`). Onslaught's
  record: built in M1-20b. The check reads the levels since M1-20a-2:
  `AbilityChecksTests.A_class_ability_is_capped_at_the_level_it_arrives`.];
- the rank and feature texts, and Bar the Way's. An ability record that
  shows a feature's name uses the feature's string: a second
  `ability.*.name` string with the same text fails
  `content.CL10.ClassNames` [built in M1-20a-1:
  `ClassTuningTests.The_texts_say_the_rule`,
  `No_class_ability_has_a_name_string`];
- Bar the Way stops on `leaveZone` only, as its record says (`setHit` and
  `slipPast` are M2-04's) [built in M1-20c:
  `BarTheWayTests.A_Receive_hit_does_not_stop`];
- the class fields `hewUseCap` (VG 6.4) and the Empower line records
  (VG 9.1, 13.1) [built in M1-20a-1:
  `ClassRecordTests.Hew_use_cap_refusals`,
  `EmpowerLineTests.The_M1_lines_are_the_canonical_table`];
- `subject` on options and stances, and `trigger` on every feature
  (CL 12.1) [built in M1-20a-1: `ClassRecordTests.Feature_refusals`,
  `OptionRecordTests.Option_refusals`,
  `StanceRecordTests.Stance_refusals`; the Empower lines' own: M2-04];
- AB 14.5's "fewer than two at-wills, or none that deals damage", for the
  class [built in M1-20a-2: `content.ABL145.ClassAtWills`,
  `ClassCheckTests.A_class_has_two_at_wills_at_level_1_and_one_deals_damage`;
  a monster's: M1-22];
- the class-only ability ids join `content.CL122.ClassGatedContent`
  [built in M1-20a-2:
  `ClassCheckTests.An_item_naming_a_class_layer_id_fails`].
Carried from M1-19a (final review, deferred;
[README notes](README.md#m1-19a-notes-for-owners)): the rest tool check
passes a pool that holds 0 or arrives after level 1, lacks a test for
other effect kinds beside the heal, reports a wrong subject at
`effectKinds` and gives one text for a missing pool and a wrong refill;
`ClassPools` passes a listed pool that nothing spends or that holds 0
[built in M1-20a-2:
`ClassCheckTests.A_rest_tool_that_breaks_one_rule_fails_at_its_key`,
`A_rest_tool_whose_pool_does_not_serve_it_fails`,
`A_rest_tool_may_do_more_than_heal`,
`A_pool_that_no_feature_spends_fails`,
`A_pool_that_holds_0_where_a_feature_spends_it_fails`].
Carried from M1-19b:
- Bar the Way reads `Unit.Class.Stances`. The stance does nothing until
  then, so `CreatedHeroTests.A_hero_with_and_without_its_stance_plays_the_same`
  changes with it [built in M1-20c: the test is now
  `A_hero_with_and_without_its_stance_plays_the_same_until_its_opportunity_attack_hits`];
- the first abilities that spend a class pool arrive here, so
  `PoolRecordTests.No_repository_ability_spends_a_unit_pool` is edited
  [M1-20a-1: it is now `Only_the_Vanguards_abilities_spend_a_unit_pool`];
- use `ClassFixtures.Created` for a whole hero in tests [M1-20b,
  20c, 20d, 20e, 20f: done];
- for the owner: a Vanguard has one Onslaught for a whole M1 run, because
  its pool refills only at a camp [in M1-20b's notes, point 1; the
  refill: M2-20].

Carried from M1-20a-1, by PR:
- M1-20a-2 (built): `content.VG132.HewCeiling`, `TechniquePickerSize` and `FlagNotCondition`;
  `content.DH21.MissingRestDefensiveTool` reads the linked heal; `content.ABL145.ClassPools` counts a feature
  as a pool's spender and holds each linked ability's cost to its pool; `content.ABL145.AreaCapByLevel` and
  `content.CL122.ClassGatedContent` read the links;
  `content.CL122.ForbiddenClassGrant` reads the Empower lines. From the final review of M1-20a-1:
  `FlagNotCondition` covers the three conditions defined in code (`ConditionEquivalence.Core`;
  `VanguardCheckTests.Each_condition_defined_in_code_has_a_row`); an absent tuning, line list or table is a
  failure where a class has Hew, something applies a line or a record has a flag
  (`Without_the_tuning_the_ceiling_fails`, `Without_the_table_or_the_lines_the_flag_check_fails`);
  every grant that is no universal action is linked (`content.CL122.UnlinkedClassGrant`, `UniversalActions`;
  `ClassCheckTests.A_grant_of_another_id_without_a_link_loads_and_fails`); a `techniquePush` is a Technique's
  (`content.VG33.TechniquePush`; `VanguardCheckTests.A_gear_charge_with_the_mark_fails`); the loader's four
  untested behaviours have tests (`ClassTuningTests.A_text_whose_string_is_a_name_is_refused`,
  `A_crit_rate_equal_to_the_hit_rate_loads`, `EmpowerLineTests.An_empty_list_of_lines_loads`,
  `A_rank_may_name_a_level_past_the_last`). The [README notes](README.md#m1-20a-2-notes-for-owners) have the
  detail.
- M1-20b (built): Onslaught's record, its hook and its link; an ability's `heal` block heals
  (`PatchUpTests`), a gear grant's too
  (`PatchUpTests.A_gear_grants_heal_acts_and_is_paid_by_the_item`); the Vanguard is granted both
  (`ClassLinkTests.The_class_grants_the_linked_abilities_that_act`; since M1-20e
  `The_class_grants_every_linked_ability`). The [README notes](README.md#m1-20b-notes-for-owners) have the
  detail.
- M1-20c (built): an opportunity attack that hits stops the mover (`BarTheWayTests`); what a stopped unit
  may still move (`StoppedMovementTests`); the text tells granted movement from a raised speed. A Dash taken
  as Onslaught's action after the stop counts
  (`CompositeLockoutTests.An_Onslaught_Dash_adds_movement_after_the_stop`; carried from M1-20b). The
  [README notes](README.md#m1-20c-notes-for-owners) have the detail.
- M1-20d (built): a taken charge's damage joins the hit, a `weapon` part with the weapon's type
  (`HewTests`); Press has the normal size limit, read off `techniquePush`, and a check asks a Technique's
  push for the mark (`PressTests`, `VanguardCheckTests.A_Techniques_push_without_the_mark_fails`); the
  Vanguard is granted both (`TechniqueChoiceTests`); the off-turn policy `ifKills` (`IfKillsTests`); a
  Cleave's hit has its own step 7 (`CleaveChoiceTests`); replay and the preview (`TechniqueReplayTests`).
  The [README notes](README.md#m1-20d-notes-for-owners) have the detail.
- M1-20e (built): eight Empower lines act, each by the verb of the hit (`EmpowerPushTests`, `EmpowerToppleTests`,
  `EmpowerReachTests`, `EmpowerReceiveTests`, `EmpowerMarkLineTests`, `EmpowerLungeTests`), three of them by marks saved on
  the unit (`EmpowerMarkStateTests`); Empower is not offered where the line would change nothing, as on a Parry weapon or
  one whose property gives as much already; the Vanguard is granted it (`TechniqueChoiceTests`); a check asks a grant for
  each linked ability of a built level (`content.CL122.UngrantedClassLink`,
  `ClassCheckTests.A_linked_ability_that_no_row_grants_fails`); replay, saves and the preview (`EmpowerReplayTests`). No M1
  line names `collision.enable`, so `HewCeiling` has none to measure; beside an attack record's own push, which only
  fixtures have in M1, the Push line can lengthen a move into a collision, and no check charges that to the line (M2-04,
  with the first attack record that pushes). Core.Tests: 9,677 after Task 9; 9,690 after the final review's fixes. The
  [README notes](README.md#m1-20e-notes-for-owners) have the detail.
- M1-20f (built): a paid Press or Empower whose hit leaves the target standing gives the Vanguard Momentum against it
  (`MomentumSetTests`); until the end of the hero's next turn its own-turn hits on that target may take Press, or the
  weapon's Empower line, free, as a third option of the step-7 question (`MomentumCashInTests`); it ends with its time, its
  target, the holder's incapacitation or the fight (`MomentumEndTests`); one Momentum is saved on the unit
  (`MomentumStateTests`); replays, saves and the preview (`MomentumReplayTests`). A paid hit that kills gives none and leaves
  an older one as it was, on a Cleave's hit too
  (`MomentumSetTests.A_Cleaves_paid_hit_that_kills_gives_none_and_leaves_what_was_held`).
  It is set where `EmpowerRules.Applied` is
  called, before a Skewer's second unit and a Cleave's own question
  (`MomentumSetTests.Each_hit_of_a_Cleave_gives_its_own`), and a free Empower asks `EmpowerRules.On` as a paid one does. The
  carry from M1-13a, the Techniques that apply a condition themselves, is written into M2-04, with a box. The
  [README notes](README.md#m1-20f-notes-for-owners) have the detail.

**Done when:**
- [x] `content.DH21.MissingRestDefensiveTool` also reads the ability
  record: `healRecovery` permille is at most 1000 for Patch Up and at
  most 500 for any other class's rest tool (DH 21.2; a fixture class
  tests the 500; the 1000 is also the loader's limit on any heal).
  The `heal` block: M1-20a-1; the check: M1-20a-2.
  `ClassCheckTests.Another_classs_rest_tool_heals_at_most_half`,
  `Another_class_may_not_link_Patch_Up_itself`,
  `A_linked_ability_without_a_heal_fails`. That the pool can pay for the
  tool is `content.ABL145.ClassPools`'
  (`A_linked_ability_costs_at_most_what_its_pool_holds`).
  Limit: DH 21.2's other way to be a rest tool, the approved defensive
  list, is M2-06's.
- [x] `HewCeiling` and `TechniquePickerSize` pass. The tuning and the
  lines: M1-20a-1; the checks: M1-20a-2.
  `VanguardCheckTests.Each_Vanguard_check_is_registered_and_passes_on_the_repository_content`;
  the failing fixtures: `A_use_adds_at_most_Hews_expected_damage`,
  `One_unit_takes_at_most_Hews_expected_damage`,
  `At_most_six_options_of_a_pool_can_be_known`.
  Limits: `HewCeiling` runs at the built levels 1 to 3 (4, 5 and 10:
  M2-04); it fails an ability with an area or with several targets
  instead of summing it (M2-04); it does not measure what a condition
  deals later, or the weapon's own damage in a linked `weaponAttack`
  (both M2-04), or a gear charge's damage; neither check reads the
  options of talents and subclasses (M1-21a, built; a talent adds no
  option before M2-04); `TechniquePickerSize` does not read
  `offerExcludes` (M2-04).
- [x] Every Momentum clause has a unit test (VG 6.7). M1-20f:
  `MomentumClauseTests`, one or more for each clause and each limit of
  the rule box that M1 can reach; that an incapacitated holder loses it
  is `MomentumEndTests.It_ends_when_its_holder_is_incapacitated`; that
  only payable lines are free is
  `MomentumCashInTests.Only_a_payable_line_is_free_and_only_by_the_feature`,
  on a fixture line, since every M1 line is payable; that a reaction
  attack sets none is `MomentumSetTests.A_reaction_attack_gives_none`.
  **Limits:** the parts that M1 has no content for have a box in their
  step: a Practised Hand Empower (M1-21e, built), a Downed target or holder
  (M2-02), Ram, the signature option, Puncture's own line, Sure Form's
  miss, Retort Strike (M2-04), a target that flees (M2-10);
  `FlagNotCondition` passes [built in M1-20a-2:
  `VanguardCheckTests.Each_Vanguard_check_is_registered_and_passes_on_the_repository_content`,
  `A_flag_that_does_what_a_condition_does_fails`].
- [x] Onslaught cannot be combined with another camp spend (test).
  M1-20b: `VanguardKitTests.Onslaught_and_another_camp_spend_share_no_turn`,
  in both orders, with a fixture ability on a second camp pool, since
  M1's content has one camp pool. An `onslaught` record that is no camp
  spend does not load
  (`OnslaughtHookTests.A_broken_onslaught_record_is_refused`), and an
  item that grants one pays its charge on top of the camp pool, so it is
  held to the same rule
  (`VanguardKitTests.A_gear_granted_onslaught_is_a_camp_spend`).
  Limits: a scroll read and a wand charge do not pass the unit pools
  (M2-03); a camp spend made as an opener, before round 1, does not
  count against the round-1 turn
  (`A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn`;
  M2-03 and M2-04 decide it).
- [x] The composite-lockout invariant holds (VG 12.1).
  M1-20c: `CompositeLockoutTests.A_stopped_unit_can_always_act_and_is_free_next_turn`,
  over the 32 sets of the eleven M1 conditions with which the test's foe
  comes to a stop, and `Conditions_held_after_the_stop_lock_no_more_than_they_do_alone`,
  over all 2,048 sets held after a stop; and a test for each row that
  M1's records can make today. M1-20e repeats the Topple row's M1 part
  (`Prone_and_stopped_it_can_stand`) with the Prone that Empower on
  Topple makes:
  `CompositeLockoutTests.Prone_by_Empower_on_Topple_and_stopped_it_can_stand`.
  **Limits:** the acts that the two tests compare are eight that are no
  weapon attack, and in the first also Stand (the fixture foe cannot
  attack; M1-22 adds the attack); row 1 is built for `leaveZone` only:
  that `setHit` and `slipPast` stop, and that Retort Strike and
  `wardensReach` never do, are M2-04's; Drive Through's row is M1-21's
  [built in M1-21d];
  the rows that need Square Up, the Redoubt, Topple II, Teetering,
  Earthshaker, Domino, Stance Drill, Spurred or a slip past are M2-04's.
  Each has a box there.
- [x] A fixture speed raise after a Bar the Way stop gives back no
  movement (test).
  M1-20c: `StoppedMovementTests.A_fixture_speed_raise_after_a_stop_gives_back_no_movement`,
  and in play
  `BarTheWayTests.A_speed_raise_after_a_stop_gives_nothing_and_a_Dash_is_movement_until_the_next_stop`.

### M1-21 Experience and levels 2–3

**Goal:** The hero earns experience and levels to 3 with real choices.

**Implements:** ENM 16 (with level scaling); VG 7.6, 8.1; CL 7.3, 7.4;
AB 6.2, 6.9, 10.1; RS 9.4 (the Top-up rule, M1 by D-03).

**Depends on:** M1-20. (D-03 ruled: the floor-1 Forecourt Top-up ships
in M1; see the [rulings record](../superpowers/specs/2026-11-24-m1-scope-rulings-design.md) 2.)

**Delivers:**
In six PRs, decided by the lead under the owner's standing delegation.
**M1-21a
([plan](../superpowers/plans/2026-12-29-m1-21a-the-records.md)):** the
talent and subclass records and the checks that read them (boxes 4, 6
and 7; rules 42, save 29: nothing in play changes). **M1-21b:** the
picks on `UnitClass`, and Grim Resolve (no box; rules 43, save 30). [built
in M1-21b, [plan](../superpowers/plans/2026-12-30-m1-21b-grim-resolve.md)]
**M1-21c:** the second
question of a hit, and Pivot (no box; rules 44, save 31). [built in
M1-21c, [plan](../superpowers/plans/2026-12-30-m1-21c-pivot.md)]
**M1-21d:** Drive Through (box
8; rules 45). [built in M1-21d,
[plan](../superpowers/plans/2026-12-31-m1-21d-drive-through.md)]
**M1-21e:** Practised Hand (boxes 9 and 10; rules 46, save 32). [built
in M1-21e, [plan](../superpowers/plans/2026-12-31-m1-21e-practised-hand.md)]
**M1-21f:** experience, the Top-up and the level-ups (boxes 1, 2, 3 and
5; 3 and 5 in part, since no command sets the flag before M1-35, which
has a Done-when box for it; rules 47, save 33), and the close. [built in
M1-21f, [plan](../superpowers/plans/2027-01-01-m1-21f-levels.md)]
No rule could raise a level before M1-21f, so no pick was ever offered
and inert. In play a level comes once foes have shares (M1-31) or the
Top-up is called (M1-35). A carry below ends with the PR that took it,
in brackets.

- Experience on kill: band values split by frozen cost, each share
  level-scaled (ENM 16, clamped 50–150%, FloorDiv per share), paid once.
  [built in M1-21f: `ExperienceRules`, `ExperienceBank`. No foe of the
  content or the demo has a share yet: M1-31 gives them]
- Level 2 talent card: Drive Through, Pivot, Grim Resolve. [the records:
  M1-21a; the effects: M1-21d (Drive Through, built), M1-21c (Pivot,
  built) and M1-21b (Grim Resolve, built);
  the card: M1-21f (built: `LevelUps.Card`; its screen: M1-37)]
- Level 3 subclass card (Weaponmaster, the only M1 subclass): Practised
  Hand. [the record: M1-21a; the effect: M1-21e (built); the card:
  M1-21f (built)]
- Level-up as a pending decision at combat end or, out of combat, at
  once; several levels resolve in level order; HP 21/31/41. [built
  in M1-21f: `LevelUps`]
- Core rule `AntechamberCatchUp`: experience := max(current, 540);
  floor-1 run-state flag `antechamberCatchUpApplied`; fires once; no
  draws; overflow recorded. Combat-end order when deferred: kill shares
  at the pre-Top-up level, then the Top-up, then one level-up screen.
  (Its trigger is wired in M1-35.) [built in M1-21f: `ForecourtTopUp`,
  which no play reaches before M1-35]
- The level-up Δ ends heal-cured conditions such as Bleeding but is not
  reported as a heal: it does not go through `Healing.Gain`, which raises
  `HealApplied` since M1-18a (DH 7.4; see the carry from M1-18a).
  [built in M1-21f]
- Carried from M1-18a: the level-up HP must get the `heal` cure without
  reporting a heal (DH 7.4 says it is not a healing source): for example
  an inner method of `Healing` that raises no event. [built in M1-21f:
  `Healing.RaiseLevel`]
- Carried from M1-19a:
  - the talent and subclass records, under the ids the Vanguard's ladder
    already names (`talent.vanguard.drive_through`, `.pivot`,
    `.grim_resolve`; `subclass.vanguard.weaponmaster`), checked in
    `ClassesKind.Resolve`. Their name strings ship already. Once the
    records are named records, `content.CL10.ClassNames` can take their
    names from them instead of from the ladder; [built in M1-21a:
    `TalentRecordTests`, `SubclassRecordTests`; `ClassNames` reads every
    class kind that names its records]
  - the first `turnAllowance` pool records; [built in M1-21a:
    `pool.drive_through` and `pool.practised_hand`; first spent in M1-21d
    (built) and M1-21e (built)]
  - the `perTargetRoundCount` record kind, with `sharesToppleCount`
    (M1-19a plan call 4). [M1-21a builds `sharesToppleCount` on
    `verb.topple`, which the engine reads; Drive Through's own comes with
    its reader, M1-21d (built). The record kind is not built: the counts stay
    engine state (`RoundKeys`), and nothing would read a record of one]
- Carried from M1-19a (final review, deferred;
  [README notes](README.md#m1-19a-notes-for-owners)): `ClassNames` lacks
  tests for a talent that two ladder rows offer, a string not of field
  `name`, and two equal class-layer names other than a ladder's and a
  feature's; it names only the other layer's string when a name also
  clashes inside the class layer, and keeps its own list of the class
  layer's kinds. [all built in M1-21a: `ClassNameTests`]
- Carried from M1-19b:
  - an event that grants abilities in mid-run and carries their ids
    (`InventoryFold` takes no rules). Creation stores the level-1 grants
    in `Unit.Abilities`; [built in M1-21f: `LevelGained.Abilities`, empty
    on the M1 content]
  - the talent and subclass picks on `UnitClass`, with their own save
    bump; [built in M1-21b: `UnitClassStateTests`, `ClassPickTests`]
  - level-ups stay within `ClassLevels.Built`. `HitPoints.RaiseLevel` has
    no class bound today: a classed unit raised past level 3 still saves,
    but is refused at load, and throws on a class pool question. [built in
    M1-21f: `LevelUpTests.A_unit_with_a_class_stays_within_the_built_levels`]
- Carried from M1-19c:
  - the on-hit half of V21 (d) `KitVerbPerSet`, read from Practised
    Hand's record.
    `KitRecordTests.Both_Vanguard_sets_carry_an_on_hit_verb` pins the
    content until then. It is a Done-when box here, because M1-19's box 2
    is ticked without it; [built in M1-21a: `V21.KitVerbPerSet`]
  - the level 2 and 3 rows of VG 5.5, tested beside
    `RunStartTests.The_started_Vanguard_matches_VG_5_5_at_level_1`.
    [built in M1-21f:
    `LevelUpCardTests.The_level_table_holds_on_the_real_path`]
- Carried from M1-20a-1: Drive Through and Pivot read `techniquePush` on
  Press's push (VG 7.13, 8.3); M1-20d (built) reads it for the size
  limit. Carried from M1-20d: Practised Hand's free effect is that hit's
  Technique (VG 6.4 rule 3), so it takes the one place that a paid
  charge would, on a Cleave's hit too. Carried from M1-20e: a free
  Empower is `EmpowerRules.On` with the option's ability as the charge,
  so it does nothing where the line would do nothing; Practised Hand
  reads the line record's `payable` as M1-20f's cash-in does. Drive
  Through's trigger also counts an Empower push part (VG 7.13, CL 8.3).
  Neither of the two has `techniquePush`: Push's line is the verb's own
  part of a plan whose `AttackPlan.Empowered` is Push's, and Receive's
  line is the last part of a Receive's plan whose `Empowered` is
  Receive's. The talent reads `AttackPlan.Empowered`, not the mark.
  [Pivot: built in M1-21c; Drive Through: built in M1-21d, for Push's
  line alone: a Receive always hits past the Shove's reach; Practised
  Hand: built in M1-21e. A Cleave's hit has no verb and so no Empower
  line: it takes a Technique as before and is never offered it]
- Carried from M1-20f (VG 6.4 rule 3, 6.7): Practised Hand and a
  Momentum cash-in are two free effects, and a hit takes one. The step-7
  question offers a free take as its option 2 (`Resolution.TakeFree`),
  which today always means the cash-in. This step decides how a hit that
  could take either says which one pays, so that only the one taken is
  spent. [built in M1-21e: option 3, `Resolution.TakeWithHand`] A free
  Empower by Practised Hand sets no Momentum: `MomentumRules.Set` reads
  the payer since M1-21e, and acts for a paid charge alone. A hit that
  takes Practised Hand on the Momentum target leaves the Momentum in
  place.
- Carried from M1-20a-2: `content.VG132.HewCeiling` and
  `content.VG132.TechniquePickerSize` read a class's features, their
  options, its stances and the Empower lines. The talent and subclass
  records of this step are a new kind that neither reads: `HewCeiling`
  measures each one that enables or lengthens a collision or adds damage
  to a hit (Drive Through's extra square, VG 7.6), `TechniquePickerSize`
  counts any option one adds to a pool, and their ids join
  `content.CL122.ClassGatedContent`. `TurnAllowanceNoDamage` (VG 7.9,
  13.2) arrives with the first `turnAllowance` records. [built in
  M1-21a: `PickCheckTests`, `ClassCheckTests`; no talent record can name
  an option yet, so `TechniquePickerSize` counts one from M2-04]
- Carried from M1-20b: an ability with a `heal` block is refused at full
  HP (`FullHealth`), Bleeding or not, also when it does more than heal.
  Grim Resolve makes Patch Up also end one of Frightened, Dazed or
  Bleeding and stand the hero from Prone at no movement cost (VG 7.6;
  Staggered is Grim Resolve II's, M2-04), so this step decides whether a
  hero at full HP may then use Patch Up for the cure or the stand alone.
  [built in M1-21b: it may, where the talent would act;
  `GrimResolveTests.At_full_HP_it_is_used_only_where_the_talent_acts`]
- Carried from M1-20c (VG 12.1): Drive Through's Prone with Bar the Way,
  as Topple II. The talent's Shove leaves the foe Prone and the hit's
  push then moves it without provoking, so the push itself is never
  stopped. If the foe is stopped on its own turn, it keeps its action
  and can stand. The Prone counts once per round with Topple's
  (`sharesToppleCount`). The row joins `CompositeLockoutTests` on the
  real record. Practised Hand on an opportunity-attack Push defaults to
  `never` ("it would undo the Bar the Way stop", VG 7.12). That policy
  is Practised Hand's alone. The weapon's own Push, as of the kit's
  warhammer, already fires on every opportunity attack that hits, moves
  the foe a square, as a rule out of the zone, and has no opt-out; and
  no push clears the marker: the foe is stopped where it lands
  (`BarTheWayTests.A_mover_the_attack_pushes_is_stopped_where_it_lands`).
  [Drive Through and the row: built in M1-21d; Practised Hand's policies:
  built in M1-21e, `never` for every line on an opportunity attack]
- Carried from M1-21a:
  - to M1-21b: the engine reads `effectKinds` of a class's features only
    (`RulesContext.HasFeatureKind`), and `Classes.PoolMax` the pools of
    the class. The unit's picks join both: until they do, an allowance
    holds 0 for everyone. `ends` is in the order in which Grim Resolve
    ends a condition when the player names none; [built in M1-21b:
    `ClassPickTests`, `GrimResolveTests`]
  - to M1-21c: `talent.vanguard.pivot` names no distance and says
    nothing of the weapon's own push; its text already says that the
    weapon does not also push; [built in M1-21c: `PivotTests`,
    `PivotCleaveTests`]
  - to M1-21d: `sharesToppleCount` for Drive Through's Prone (VG 6.4
    rule 6). The talent record refuses the field until its reader is
    built; [built in M1-21d: `TalentRecordTests`, `DriveThroughTests`]
  - to M1-21e: Practised Hand's two policies, own turn and reaction (VG
    7.12), as fields of the record or in code; the record has none.
    `MomentumRules.Set` reads which ability the charge is, not what paid
    for it (M1-20f, a deferred minor of its Task 3), so a Practised Hand
    Empower must not set Momentum by that path; [built in M1-21e: the
    policies in code (`Resolution.OffTurnHand`), and `Set` reads the
    payer]
  - to M1-21f: the cards show `<talent>.text`, `<subclass>.preview` and
    `<feature>.text`, which ship already. [`LevelUps.Card`
    gives the talent's or the subclass's id, M1-21f; a feature's id is in
    the subclass's record; the screen shows the texts: M1-37]
- Carried from M1-21b:
  - to M1-21c to M1-21e: a unit's picks are read through `Classes.Picks`,
    or `RulesContext.HasFeatureKind` for a kind and `Pools` for an
    allowance; no talent id is in the code.
    `GrimResolveReplayTests.A_fight_without_Patch_Up_is_the_same_with_any_picks`
    holds that no pick but Grim Resolve acts: each of these steps takes
    its own pick out of it; [Pivot's row went in M1-21c, Drive Through's
    in M1-21d, the subclass's in M1-21e, where the test becomes
    `A_fight_without_Patch_Up_is_the_same_with_Grim_Resolve`]
  - to M1-21f: the level-up writes `UnitClass.Talents` (sorted by id) and
    `Subclass`. A load refuses a talent at level 1 and a subclass below
    level 3, so the level rises before the pick is stored; a unit that
    lacks a pick of its level loads, and so a pending choice can be
    saved. `Classes.Picks` throws for a pick that the ladder does not
    offer. The tests' `ClassFixtures.Levelled` gives way to the real
    level-up, and Grim Resolve is then first reached in play; [built in
    M1-21f. `Levelled` stays as a fixture:
    `LevelUpDecisionTests.The_forecourt_gives_two_cards` holds that it is
    the hero the real level-ups give. Until foes have shares (M1-31) only
    tests reach it so]
  - to M1-21f: `HitPoints.RaiseLevel` heals a unit at 0 HP. No unit
    stands at 0 HP in M1; Downed is M2-02's. [M2-02 has the carry and a
    box]
- Carried from M1-21c:
  - to M1-21d: Drive Through asks in the same place as Pivot, after the
    charge is paid and before step 8, with the same decision
    (`DecisionKind.OnHitTalent`, the talent as the frame's `Candidate`)
    and the same two fields (`Taken`, `Payer`). The load accepts any
    talent the hero holds and any two options or more that ascend from
    0. `Resolution.ContinueOnTalent` takes every such question for
    Pivot's (`PushChoice`): it learns to tell the talents apart, as does
    the place in `ContinueOnHit` that asks. A hero has one talent in M1;
    [built in M1-21d: `Resolution.TalentAsks`, which both read]
  - to M1-21d: a load wants `Taken` to be an ability the hero holds, so
    a weapon's own `onHit` charge cannot stand there; [M1-21d: none ever
    does. Neither talent asks about a charge whose own push lacks the
    mark `techniquePush` (`DriveThroughTests.Nothing_else_asks`), and
    `content.VG33.TechniquePush` refuses the mark on the ability of a
    property]
  - to M1-21e: `ChargePayer` gains `PractisedHand`. The landing still
    takes a flag `free`, which `ContinueOnTalent` reads from the payer
    (`Momentum`); this step passes the payer itself. A load refuses a
    frame paid with Momentum if the hero still holds one, which is not
    so for Practised Hand. [built in M1-21e]
- Carried from M1-21d:
  - to M1-21e: `Allowances.Spend` pays an allowance, tells
    `TurnAllowanceSpent` and charges it to an opener. Practised Hand's
    goes through it, once it is sure that the free line acts; [built in
    M1-21e: `PractisedHand.Spend`]
  - to M1-21e: at level 3 a hero may hold Drive Through and Practised
    Hand. `Resolution.TalentAsks` reads the charge and not what paid, so
    a free Empower on Push is asked about as a paid one is, and off turn
    `FreeShove.OffTurn` follows it. The two allowances are two pools.
    This step tests both on one hit; [built in M1-21e:
    `PractisedHandTests.Drive_Through_asks_after_it`. Off turn no Shove
    follows it yet: it acts on a Receive alone, whose target is past the
    Shove's reach. Carried to M1-25 and M2-04]
  - to M1-21e: `GrimResolveReplayTests` still has the row with the
    subclass, beside Grim Resolve at level 3: this step takes it out;
    [done in M1-21e]
  - to M1-21f: Drive Through's card text does not say that the player
    chooses Prone or the square before the Shove is rolled; this step
    rewords it, or relies on the question to say so. [reworded in M1-21f]
- Carried from M1-21e to M1-21f: the first hero that reaches level 3 in a
  run is the first to hold Practised Hand in play. The card shows the
  feature's text, which does not say that a Receive's hit takes the line
  by itself, nor that an opportunity attack never takes it: this step
  rewords the text, or says why the card need not tell either. That hero
  also meets the step-7 question before M1-25: `DecisionPanel` shows
  "Take" for options 1, 2 and 3 alike and has no key for a fourth. This
  step gives them a label of their own, or says that it waits. [the text:
  reworded in M1-21f. The labels wait for M1-25: the demo's hero has no
  class and there is no foe to fight, so no screen can show the question
  before]

**Done when:**
- [x] Level-scaled shares match a fixture table at hero levels 1–3 on
  floor-1 expected levels. [M1-21f: `ExperienceRulesTests`]
- [x] Top-up fixtures: heroes at 200, 455 and 560 experience end at
  max(xp, 540) with one event and no second firing; the 200 hero
  resolves the talent card, then the subclass card. [M1-21f:
  `ForecourtTopUpTests.It_brings_the_hero_to_540_once`,
  `LevelUpDecisionTests.The_forecourt_gives_two_cards`]
- [x] Combat-end order fixture: a hero at 500 with a Forecourt kill gets
  the kill share at level 2 first, then the Top-up. [M1-21f:
  `ForecourtTopUpTests.At_a_fights_end_it_comes_after_the_shares`. In
  part: the test says that the hero stands on the Forecourt, since no map
  has one. The live order is a box of M1-35]
- [x] `SubclassCopiesBaseLean`, `SubclassAddsPool` pass. [M1-21a:
  `PickCheckTests.Each_check_is_registered_and_passes_on_the_repository_content`;
  the failing fixtures:
  `A_subclass_that_introduces_a_mechanic_of_its_class_fails`,
  `A_subclass_feature_with_a_named_pool_its_class_lacks_fails`,
  `A_subclass_feature_with_a_button_fails`,
  `A_subclass_option_used_as_nothing_of_the_class_is_fails`,
  `A_subclass_feature_used_on_the_heros_own_turn_is_a_button_unless_its_class_has_one`.
  Limits: the first compares ids, which a person writes; the second
  fails every linked ability, since "where a trigger would do" (CL 12.2)
  is a judgement, and every use of a pool that nothing of the class
  matches; it does not see an own-turn feature with no pool and no
  ability (M2-04)]
- [x] Level-up choices and the flag persist through save and replay.
  [M1-21f: the choices:
  `LevelUpReplayTests.A_run_with_level_ups_replays_and_survives_a_save_at_every_command`;
  the flag, once it is set, through the same saves and the replay of both
  answers and of a later fight. In part: no command sets the flag yet, so
  the replay of its setting is a box of M1-35]
- [x] V21 (d) `KitVerbPerSet`'s on-hit clause: each set of a kit whose
  class has a feature that reads on-hit verbs (Practised Hand) carries
  one, read from the feature's record; the README V21 table row "(d)
  `KitVerbPerSet`, on-hit" becomes a check (carried from M1-19c).
  [M1-21a:
  `V21CheckTests.A_set_without_an_on_hit_verb_fails_KitVerbPerSet`,
  `KitProblemTests.An_on_hit_verb_is_asked_where_a_free_line_is_applied`,
  `V21CheckTests.Every_V21_M1_clause_is_a_check_a_refusal_or_a_named_deferral`]
- [x] `HewCeiling` and `TechniquePickerSize` read the talent and
  subclass records, and `TurnAllowanceNoDamage` passes (carried from
  M1-20a-2). [M1-21a: `PickCheckTests`
  (`Drive_Through_and_Pivot_are_held_to_Hews_expected_damage`,
  `A_subclasss_options_join_those_of_the_class`,
  `A_talent_whose_allowance_pays_for_damage_fails`). Limits:
  `TechniquePickerSize` reads the subclasses only, since a talent record
  has no field for an option and no M1 talent adds one (M2-04); a talent
  that changes an option is measured alone, not on top of it; what Prone
  or another condition is worth later is not measured (M2-04); the rank
  validators and `CampOptionBound` are not needed by any M1-21 record,
  since none has a rank or an Art (M2-04)]
- [x] The VG 12.1 row "Drive Through Prone + Bar the Way" is a passing
  test in `CompositeLockoutTests` (carried from M1-20c). [M1-21d:
  `Prone_by_Drive_Through_on_open_floor_lies_outside_the_zone`,
  `Prone_by_Drive_Through_in_the_zone_and_stopped_it_can_stand`; that no
  reaction knocks Prone:
  `DriveThroughOffTurnTests.No_reaction_fells_anybody`]
- [x] Practised Hand's free effect takes the hit's one Technique place,
  so no paid charge joins it, on a Cleave's hit too (test; carried from
  M1-20d). [M1-21e: `PractisedHandTests.It_takes_the_hits_one_place`; a
  Cleave's hit has no Empower line, so there it can never join a charge:
  `PractisedHandCleaveTests.The_Cleaves_hit_is_never_offered_it`,
  `Taken_on_the_first_hit_it_leaves_the_Cleaves_hit_its_own_place`]
- [x] A free Empower by Practised Hand sets no Momentum and leaves one
  that is held in place, and a hit that could take it or a Momentum
  cash-in spends only the one taken (tests; carried from M1-20f).
  [M1-21e:
  `PractisedHandTests.Taken_it_spends_the_allowance_and_applies_the_line`,
  `Only_the_payer_taken_is_spent`,
  `It_leaves_a_Momentum_held_against_another`]

**Out of scope:** the floor-wide experience check (M1-31).

---

## Phase E: Enemies and the boss

### M1-22 Monsters and the Kennel roster

**Goal:** Monsters are data, checked against permadeath guards, and the
three Kennel types plus the minion (the Kennel Whelp) exist.

**Implements:** ENM 5, 6.4, 6.5, 7.1, 9.1–9.5, 10.1, 17.1, 19.1; RS 8.4,
12; RT-22; CC-2; DH-26; AR 12.2–12.3 (level shift and the verified
loadouts; moved from M1-17 by M1-17a).

**Depends on:** M1-21; M1-16e (through M1-16e-4; M1-16e-3's item
pools for `uses:1`) (**lead's call**, open questions ruling 12); decisions D-04 (minion), D-29 (level shift) and D-07 (patrol and
lair), all ruled 2026-12-09 (open decisions rulings 2, 3 and 7).

**Delivers:**
In six PRs ([split record](../superpowers/specs/2027-01-01-m1-22-split-design.md),
which gives every line below its PR or its later step), decided by the
lead under the owner's standing delegation.
**M1-22a
([plan](../superpowers/plans/2027-01-01-m1-22a-monster-records.md)):**
the monster records, their tuning and attacks, the level shift and the
cost (no box; rules 48, save 33: nothing in play changes). **M1-22b:**
the bands, the spread of ENM 5.3, the guards against the reference hero,
the level 0 waiver, power and the group rows (boxes 2 and 4), with the
Mastiff's one named power exception (ENM 6.5 counts its Bleeding tick),
and with the reason why `defaultMonsterProfile` stays refused, in its
refusal and at W 20.1 and AR 16.1. **M1-22c:** the kit checks,
`ThemeSix`, the AC envelope and the armour rules (boxes 1, 3 and 5); and
whether the naming checks read the names of abilities, which none does
yet, or M1-25 decides it.
**M1-22d:** the Mastiff and the Whelp in play (no box; a save change);
a natural reach in play is held to the loaded `reachMax`, as the loader
holds it.
**M1-22e:** the Huntsman and the Poacher in play (boxes 7 and 9).
**M1-22f:** the foe that Bar the Way stops, and the close (boxes 6 and
8).
M1-22a sends out of this step, by refusals that name the later step: the
shield bash, `traits` (the `armoured` trait with them), elites and the
other roles (M2-10); `metal` (the rust rule) and `improvised` (with
Disarmed), both Later.

The whole step: monster record and derived values, including guile (SM 6;
moved here from M1-08); ranks; [`readyAt`, with `turnsTaken`, is moved
to M1-23 by M1-22a: no record of this step has a limited ability];
guard checks against the reference hero; Kennel Mastiff, Huntsman,
Poacher and the Kennel Whelp (minion, `natural.bite`, one attack; Help
in M2; open decisions ruling 3) as content. Level shift (ENM 7.3; D-29,
open decisions ruling 2): the derivation, the AC recheck, every guard
run at each shifted level, `earliestRoomLevel` per level, and the tint
data. Carried from M1-13a: the
monster sources of the M1-13a records (the Mastiff's bleeding claw); any
M1 monster that carries a stun or Frightened source must use the object
form, limited or cooldown; the CO 20.1 rows deferred here (depth-gate
placement, the trait tag-immunity budget, the per-theme and per-enemy
budgets; see the [README table](README.md#co-201-on-the-m1-data)).
Carried from M1-14a: granting the actions to monsters (ENM 5.5: every
monster has Dash, Disengage, Dodge and Search; Shove, grapple, Hide and
Frighten only when the kit declares them); the reaction target filter
`nonMinion` (needs ranks). `nonMinion`: built for Parry (M1-16d-1) and
Receive (M1-16d-2); on the opportunity attack it stays here.
Carried from M1-14b: granting monsters the opportunity-attack record (a
`leaveZone` reaction, from M1-16's weapon choice; owner answer Q2 of
2026-12-05) and Disengage (`act.disengage`); `nonMinion` on the
opportunity attack too (see above). Monsters have no "ask me" (AB 7.3).
The filter holds for Bar the Way's stop too, which rides the attack
(VG 7.4; M1-20c).
Carried from M1-16a (owner answer 4 of 2026-12-05; see the
[README W 21.1 table](README.md#w-211-on-the-m1-data)):
- W 21.1 rule 6's guard half and the band on real monster rows, with
  the ENM 6.2 band table (M1-16a built `MonsterWeapons.Die`,
  `BandEvPermille`, `FlatOk` and `InBand` on fixtures);
- rule 7's counting of guard and condition verbs under ENM 9.1–9.2
  (`Weapons.InertOnMinion` is built);
- `defaultMonsterProfile` on the family record (W 20.1);
- the monster at-will ↔ item link (cross-spec B4), filling M1-16b's
  monster-attack profile seam: each monster weapon at-will is a
  `weaponAttack: true` record that may declare `ability`; `natural.*`
  attacks run the W 7.5 pipeline with the row die stepped down for
  minions (M1-16b ruling 1); training from the loadout (ENM line 2599)
  replaces M1-16b's default (ruling 2); check AB 14.5's "fewer than two
  at-wills" (AB line 1281) against the one-at-will Whelp (open
  decisions ruling 3; M1-16b told plainly 5);
- monsters are bound by Strength thresholds at authoring (W:1142);
- improvised attacks for monsters at the enemies 15.5 −30% (W:1269);
- `selfAdvantage` set for kits with Aim, Lunge or another own advantage
  source (M1-16a plan call 8);
- the W 21.2 test 10 exceptions with no M1 content (hand-crossbow
  `pointBlank`, Seeking; Downed, Asleep and Blinded), as named
  deferrals (to M2 where the content is M2) (critique A7);
- W 21.2 test 31's "shared minion slot" half: minion slot code lives
  here (its "turn ids across reactions" half is built in M1-16d-1);
- the level 0 waiver over the whole weapon, verb terms included, Exploit
  never (open questions ruling 7), in `MonsterWeapons.InBand`;
- a Dexterity-declared natural template's band value passes
  `dexterityRolled: false` to `BandEvPermille` (no Exploit; M1-16b-1
  owner answers, item 4).
Carried from M1-16c-1: verbs on `natural.*` and profile item attacks
follow W 15.2 as built there (an item's verb; none for natural). The
preview also tells an inert-on-minion verb, shown greyed per W 15.2,
apart from an off verb.
Carried from M1-16b-2 (the W 21.2 test 10 exceptions are carried above,
RM:1434-1436; not repeated here):
- the natural attack's damage type and reach come from the monster
  record (in 16b-2 they come from the test profile, `NaturalAttack`);
- throw, Loading and the haft strike on profiles (16b-2 profiles are
  `Melee` only, with no auto-haft and no Loading; plan call 25);
- the monster at-will cost (16b-2 fixtures use `attack`);
- `RulesContext.WithMonsterProfiles` is the seam monster data replaces.
Carried from M1-16d-1:
- monster Parry (lead's call 9: a unit with a monster attack profile
  never parries in 16d);
- the real monster OA order (lead's call 5; 16d-1 takes the first
  reaching profile in id order);
- a monster's improvised blow with a launcher at distance 1 (16d-1 gives
  it the unarmed punch, lead's call 6);
- the haft fallback when a monster holds several item profiles (16d-1
  takes the first in id order);
- a claw's extras (Bleeding, a push) on an OA (lead's call 4: 16d-1
  drops them);
- monster improvised −30% (W 13): 16d-1 only caps a monster's haft die
  at its profile's die (final ruling TP-1).
- The pike soldier's distance-1 threat is built (owner answer 15): its
  M1-22 record only needs the `leaveZone` carrier.
Carried from M1-16d-2:
- nothing for the client walk: the plan carried "`WalkTo` stops on
  `_state.Ended is not null`" here (lead's call 31), but M1-16d-2 built
  it (a Receive that kills the hero ends the run after the step lands).
  M1-22's enemy pikes are the first content that can reach it;
- the monster OA walk accepting Limited profiled abilities (TP-2, a
  16d-1 deferred minor);
- monster Receive on the profile path: the pike soldier is the first
  profiled attack whose item verb is `verb.receive` (`GuardHand`'s monster
  branch);
- the replay row "a parried Receive": a party pike Receives only enemies,
  and no enemy can hold a weapon set before M1-22, so it cannot happen in
  play until then (M1-16d-2 Task 10);
- the round guard "turn plus its Receive attack ≤ 50%" (already the
  README W 21.1 table's row 6; not repeated here);
- test 31's shared-minion-slot half (carried above).
Carried from M1-16e-1: monster carriers of properties. Forestroke and
Quickdraw take `uses:1` from M1-16e-3's item pools (built: `ItemPools`,
M1-16e-3); the profile path
already picks up Long Haft, Far-flight and Converted (`Weapons.Reach`,
`LauncherRange`, `ThrownRange` and `DamageTypeOf` serve it).
Carried from M1-16e-2: monster carriers of every new signature (Heavy
Push, Wide Cleave, Floorer, Long Skewer, Binding Parry, Paired Throw,
Short Grip, Driving), and monster Short Grip profiles.
Carried from M1-16e-4: monster use of Lunging and Kiter's Step. Both are
party-only (`Threat.KiterOffered`, `Lunging.Check`'s `InvalidTarget`),
so no monster carrier acts until this step lifts it.
Carried from M1-20c: once monsters carry Driving and Kiter's Step and
use Lunging, a foe is the first holder of them that Bar the Way stops
through an opportunity attack in play. Holding the stopped marker, it
still takes both free steps (M1-20c plan call 8): Driving's, pinned by
`DrivingTests.A_stopped_holder_still_steps`, and Kiter's Step on another
unit's turn, since the marker lasts to its own next turn start, pinned
by `KitersStepTests.A_stopped_holder_still_steps`. Both pins write the
marker by hand. A holder with no movement left but no marker is not this
case: the party has taken Driving's step so since M1-16e-2. The stopped
foe also loses the squares left of a Lunging grant (`Lunging.Stop`; call
9). This step shows all in play, or changes the call and its test.
Carried from M1-20d (from M1-16c-2 and M1-16e): does a Cleave's hit
carry the damage, effects and push of the attack's own record? No M1
record of a weapon attack has any. The first are this step's monster
attacks. Until then they stay with the first target
(`Resolution.CleaveRecord`; pinned on a fixture record by
`CleaveChoiceTests.The_records_own_parts_stay_with_the_primary`). This
step decides, or moves the question by name to the first record that has
them on a Cleave weapon.
Carried from M1-17a (see the
[README AR 17.1 table](README.md#ar-171-on-the-m1-data)):
- AR 17.1 rules 4, 5 (with the `negates[]` tag vocabulary, provisional on
  the armour verbs since M1-17a), 6, 8, 15 (with `acEnvelope` in
  `items/armour.json`) and 19;
- AR 17.1 rule 13's affix half (an armour verb or property name matching
  an affix's; `content.AR171.VerbName` and `content.AR171.PropName` gain
  the affix source);
- natural armour on monster rows (AR 12.1–12.3; M1-17b built the seam);
- the armour family's `defaultMonsterProfile` (AR 16.1; refused on every
  family until here, M1-17a lead's call 6).

Carried from M1-17b: monster rows replace `WithMonsterArmour` and
`WithArmourTraining` for monsters (natural armour, built as a seam in
M1-17b); `metal`; the `armoured` trait half of `CountsAsHeavy` (M1-17c
built the worn-heavy half; it lands in `Armour.CountsAsHeavyOf`, so
Clatter picks it up, and Weighty (`WeightyOf`) must not); the level-shift
AC rechecks; the `OffHandEmpty` cross-check of a monster's seam shield
against its `MonsterProfiles`; AR 6.4's monster gear line ("current AC
only").

Carried from M1-17c: authored monster speed is before Weighty and
Strained (AR 7.3), and AR 17.1 rules 4, 8 and 19 become checks over the
runtime queries (`Armour.HeavySpeedPenalty`, `IsStrained`,
`VerbStatus`); real ranks feed the minion gate of `Armour.VerbStatus`.

Carried from M1-17d-1: AR 8.1 rule 10's role check over `negates[]` (AR
17.1 rule 5; the tags load on property records since M1-17d-1); the
`armoured` trait joins `Armour.CountsAsHeavyOf`, and Muffled still wins
(`Armour.QuietOf` silences the unit's Clatter; M1-17d-1 lead's call 11).

Carried from M1-17d-2: AR 10.5's authored bash at-will, with `Profiled`
support for a shield profile item (it reads `.Weapon!` today); a profiled
monster or `MonsterArmours` seam unit is refused the bash until then
(M1-17d-2 lead's call 3). Unprofiled enemies holding a shield bash as a
hero does, and stop once they have profiles.

Carried from M1-17e: give the Huntsman `react.interpose` (the soldier's
role Interpose, enemies 17.1; the record ships live in M1-17e); the
enemies 17.1 checks "Interpose or a Guard-verb weapon, never both" and
"at most 1 reaction beyond the OA"; no minion holds Interpose; lift the
reaction filter refusal (`AbilitiesKind.cs:385`, "reaction filters other
than \"none\" arrive with M1-22") if a filtered Interpose is wanted.

Carried from M1-17g-1: the `MonsterArmours` seam's Ringed `uses: 1` (AR
8.1 rule 5; a seam unit has no gear prevention until then, M1-17g-1
lead's call 8); the first Bleeding source (the Mastiff's claw), and with
it Ringed on the monster gear line (AR 6.4).

Carried from M1-19a: a Shove succeeds more often than the SRD's, by about
20 percentage points for a user trained in Athletics and 10 for one who
is not (Vanguard design 18.1), so set monster Fortitude knowing the gap;
the opportunity-attack record to grant is `react.opportunity`. Each
requirement or gate field on a record this step ships joins
`ClassGatedContentCheck`, with its file in the check's `Reads` (CL 12.2).
The later steps that ship encounter, loot or dungeon records carry the
same line.

Carried from M1-19b: monster training rows, which end the classless
default (simple and martial weapons, heavy armour, shields) for monsters;
the `nonMinion` filter on `react.opportunity`; and the grapple and Escape
numbers of Vanguard design 18.1, beside the Shove's, when setting monster
Fortitude.

Carried from M1-19c: `Kits.LowestLegalPartyAc` (11, AR-20) is a code
constant that V21 (e) `KitAcFloor` reads; it becomes data with the AC
envelope.

Carried from M1-20e: Pry's line of Empower is offered when the hit
denied an Interpose or dropped a shield part. The first is played, saved
and replayed (`EmpowerReplayTests`). No foe holds a shield part before
this step, and a save refuses an item held by a foe, so the second is
played on a fixture and never saved
(`EmpowerReplayTests.A_fight_against_shields_replays_the_Pry_line`).
Pry's line is offered whether or not the hero can still attack that foe
this turn; with a shielded foe in play, decide whether an action or
Onslaught left is asked for, as Nick's line asks for an unspent off-hand
attack. The mark gives Pry to an unarmed or improvised attack too (W 7.2
rule 5 speaks of the weapon's own verb).

Carried from M1-20a-2: AB 14.5's at-will rule ("fewer than two at-wills,
or none that deals damage") for a monster. `content.ABL145.ClassAtWills`
reads classes only; this step decides what a monster with one at-will,
such as the Kennel Whelp, needs. `content.ABL145.AreaCapByLevel` counts
every ability that no class links as level 1 until the monsters' levels
are read here. Every `act.` record must be in the closed list
`UniversalActions`
(`ClassCheckTests.The_universal_actions_are_the_act_records_and_the_opportunity_attack`
fails otherwise), so a monster's own ability takes another prefix.

Carried from M1-21a: a target has one count a round of saves to knock it
Prone, whoever makes them (`RoundKeys.Topple`; VG 6.4 rule 6).
Today a verb joins it by `sharesToppleCount`, and only `verb.topple`
does; since M1-21d a talent may too (Drive Through). The universal
Shove's Prone (`act.shove_prone`) does not share it. A monster's attack
with the Topple verb shares it. If a monster's own ability knocks Prone
in another way, this step decides whether it shares the count and gives
its record the field.

Carried from M1-21d: Drive Through offers its Shove for Prone only where
Prone would land (`FreeShove.Options` asks the condition pipeline), and
none on a target more than one size larger than the hero. No M1
condition blocks Prone, so a test condition stands for one. A monster
that cannot be knocked Prone must be seen there: this step tests one if
it ships one.

Carried from M1-21f: a foe is worth experience by `Unit.Share`, its part
of its group's value and the level its room expects, in tenths. Nothing
sets it in play yet. `ExperienceRules.Split` needs each member's frozen
cost (ENM 10.1), which this step's records give. M1-31 sets the shares
of the placed groups; a fight that this step sets up by hand has none
unless it gives them.

**Done when:**
- [ ] ENM 20.1 build-fail list passes.
- [ ] Every guard row passes at the lowest legal party AC (AR-20).
- [ ] V1 `ThemeSix` (as called by V17s (a)) passes for the Kennel's M1
  kit space.
- [ ] The pinned (h) test
  (`MonsterWeaponTests.A_level_0_Strength_spear_minion_at_d4_flat_0_is_not_waived_pending_owner_question_h`)
  is flipped and renamed (open questions ruling 7).
- [ ] AB 14.5's at-will rule is decided and checked for monsters (two
  at-wills, one that deals damage; the Kennel Whelp has one), and
  `content.ABL145.AreaCapByLevel` reads a monster ability's level
  (carried from M1-20a-2).
- [ ] A foe that Bar the Way stops through an opportunity attack is
  tested in play with Driving, with Kiter's Step and with a Lunging
  grant (carried from M1-20c).
- [ ] An armed foe's weapon attack is among the acts that
  `CompositeLockoutTests` compares before and after a stop (carried from
  M1-20c).
- [ ] What a weapon attack record adds to its Cleave's hit is decided
  and tested on a real record, or the question is carried by name to the
  first record that has such parts on a Cleave weapon (carried from
  M1-20d).
- [ ] Empower is offered on a Pry weapon's hit against a foe whose row
  has a shield part, the hero's other attacks on it that turn ignore the
  shield, and that fight survives a save at every command (test on a
  real record, or carried by name to the first such record; carried from
  M1-20e).

### M1-23 Enemy AI

**Goal:** Enemies choose actions with one integer scorer, fairly and
fast.

**Implements:** ENM 11.1, 11.3, 11.5, 17.3; AB 12.1, 13; CO 17.3; VG-16.

**Depends on:** M1-22.

**Delivers:** the one-step scorer with M1 terms (approach, exposure,
opportunity cost including known triggers, range, hazard path, target
preference, kill bonus); profiles Charger, Holder, Kiter, Mob, Boss;
`uses` and `cooldown`, with `readyAt` and `turnsTaken` (moved here from
M1-22 by M1-22a; a save change). Carried from M1-13a: the condition `ai` and
`controlRank` keys (reserved until here; CO 20.1 row 19), and "on
cooldown" joins "limited" for `worsen` and for Grappled with Prone (CO
18.4).
- Carried from M1-13b: the AI's pick among tied forced-movement squares
  (CO 10.1). The core always takes the default (nearest the straight line, then
  fixed order).
- Carried from M1-14b: the AI moves with `Queries.Provokers` (the
  rules-true provoker set for a step), and plans a move without
  opportunity attacks through `Engine.Step`, the step half that runs
  without the provoke stage (ENM:2024-2025).
- the scorer scores the improvised and unarmed attack modes (M1-16b lead's
  call 10; owner answer, 2026-12-09).
- the scorer answers a foe's own-turn step-7 `onHit` choice (M1-16b-2
  plan call 19; 16b-2 skips it, `never`).
- Carried from M1-16c-2: the AI's verb opt-out (`DeclineVerb`); the AI's
  pick of Cleave's second target (16c-2 takes the first in the fixed
  order, owner answer 3).
- Carried from M1-16d-1: the AI's reaction policies (Parry, and the
  opportunity attack's `leaveZone` carrier).
- Carried from M1-16d-2:
  - foes' Receive and off-turn `onHit` policies (lift the three
    party-only refusals: the command's `OnHitPolicyIsPartyOnly`, the
    state check and the `OffTurnCharge` reader);
  - the AI path cost of entering a live Receive zone (W 15.4);
  - the planner uses `Queries.Receivers` on a simulated post-step state,
    and `Engine.Step`.
- Carried from M1-20d: a foe's off-turn policy may then be `ifKills`
  (`Resolution.CouldKill`, over `Damage.Bounds`), and the scorer also
  answers the question at a Cleave's own hit, where the frame's
  `Secondary` is the target. A Cleave that follows an opportunity attack
  or a Receive pays nothing on its own hit, whatever the policy
  (M1-16d-2 lead's call 26, kept by M1-20d call 12;
  `OffTurnOnHitTests.A_cleave_after_an_OA_pays_at_most_the_first_hits_charge`),
  while W 7.5 step 7 says that the policy applies. This step applies it
  there or records why not. One Cleave may then ask twice: a foe's Cleave
  suspends in the reaction window of a hero whose Parry is "ask me", and,
  once that is answered, again at its own step 7. The second frame takes
  `Secondary` and `PrimaryExploit` over from the first. M1 cannot reach
  this and no test runs it: this step tests it, with a save at each of
  the two questions.
- Carried from M1-16e-1:
  - the AI reads reach through `WeaponAttack`'s attack source or
    opportunity weapon, or `Weapons.Reach(rules, item)`, never the weapon
    block's `reach` (Long Haft raises it to 3);
  - the scorer's Settled Aim destination (W:1510-1512).
- Carried from M1-16e-2:
  - the AI's Cleave pick (`CleaveCandidate`, the Wide Cleave rings);
  - a scorer for Binding Parry's `Landing` (the Parry preview line);
  - the re-pick after a push moves the attacker out of reach (lead's
    call 20).
- Carried from M1-16e-3: monsters spending item charges. Grants are
  offered to party users only (the party-only rule in `NextOnHit` and
  `OffTurnCharge`), and a monster profile attack takes no charge or
  Forestroke (lead's call 12); lifting either is this step's.
- Carried from M1-16e-4:
  - AI use of Lunging and Kiter's Step (both party-only until M1-22);
  - the AI anticipating Kiter's Step through `Queries.KiterSquare`;
  - the planner's `Engine.Step` runs no enter walk (no Receive or Kiter's
    Step; the shrine check still runs); it is safe while no monster turn carries a Lunging
    grant.
- Carried from M1-17a: AR 17.1 rule 13's behaviour-profile half (an armour
  verb or armour property name matching a behaviour profile's; see the
  [README AR 17.1 table](README.md#ar-171-on-the-m1-data)).
- Carried from M1-17c: AI move planning reads `speed` or
  `Turns.MovementLeft`, never a literal 6 (armour lowers speed).
- Carried from M1-17d-2: AI scoring and choice of the shield bash
  (`attackMode: "bash"`; the default mode stays Melee), priced by the
  forced-movement scorer (AR 10.5).
- Carried from M1-17e: AI prices targets on the Interpose-folded preview
  (ENM 11.1); the party suggestion values Pry against an Interposed pair.
- Carried from M1-17g-1: AI candidate scoring reads the Topple preview's
  Unbowed line and the gear spent-state (AR-25).
- Carried from M1-17g-2: AI scoring reads the Adamant-folded expected
  damage and the spent state.
- Carried from M1-18a and M1-18b: exclude enemy-held items from both
  refills of `ItemPools.Refilled`, the fight's (`Turns.FightReady`) and
  the rest's (`Rests.Complete`). A monster's pool becomes uses for its
  life, never refilled (weapons design 15.2, AB 12.1, enemies design
  change W-5). Today both refill every item instance; no M1 path reaches
  it, since a fight ends only when no enemy is left. Items on the ground
  keep refilling
  (`RestsTests.Every_rest_property_refills_and_no_fight_pool_does`).
- Carried from M1-20c (VG-16, VG 7.4): the opportunity-cost term prices
  the stop as well as the damage.
  `Threat.WouldStop(rules, state, reactor, mover)` names the stance that
  would stop the mover, or null; it says nothing of whether the attack
  comes (`Threat.Provokes`) or hits. The scorer reads it and never the
  class. A stop costs the movement left, not the action, and a Dash
  after it still moves. With a weapon that pushes, as the kit's
  warhammer, the price is higher: the hit also moves the foe a square,
  as a rule out of the zone, and stops it there
  (`BarTheWayTests.A_mover_the_attack_pushes_is_stopped_where_it_lands`),
  so a foe of reach 1 must Dash, which is its action, before it can
  attack the Vanguard again. This step also defines the reroute that VG
  7.4 counts as a signature event: the cheapest path with the stop
  priced at 0 crosses a trigger, and the chosen path does not. The party
  suggestion marks "releases from your zone" as a cost of a push that
  moves a foe out of a stopping unit's zone when a companion is within
  that foe's reach or speed after the push (VG 7.4); no M1 run has a
  companion, so a fixture tests it, or the line moves by name to the
  step that adds companions.
- Carried from M1-20f (VG 6.7 "AI", VG 11): the party suggestion prices a
  paid Press or Empower with a fixed Momentum term, the value of one free
  option times the conversion rate (about 55% at levels 1 to 4,
  *illustr.*), and with about 0 when Practised Hand already covers the
  next hit on that target. It reads `Unit.Momentum` and never the class,
  and it values a free take (option 2 of the step-7 question) at no
  cost. A foe's scorer may read the same field as state (VG 6.7, "Enemies
  see the glint"); whether it prices the free take that waits on its
  target is this step's call. A foe holds no Momentum: `GameState`
  refuses it on any unit but a party unit with a class, so a foe's own
  question never has a free take.
- Carried from M1-21b: Patch Up with Grim Resolve is worth more than its
  heal. `AbilityPreview.Heal` gives what the use ends (`Cures`, `Ends`)
  and `Stands`; the party suggestion prices them, and names a `Cure`
  where the first of the list is not the best.
- Carried from M1-21c: a hit may ask a second question
  (`DecisionKind.OnHitTalent`), whose options are the push, the pull and
  the squares of a shift that act. The party suggestion prices each by
  where the target ends and by a collision, and knows that a pull or a
  shift leaves out the weapon's own Push. A foe holds no talent, so none
  of its hits asks.
- Carried from M1-21d: for a hero with Drive Through the same question
  has the options 0 no Shove, 1 a Shove for Prone and 2 a Shove for one
  square more (`FreeShove`). The party suggestion prices 1 and 2 by the
  chance to win the Shove, and knows that the use comes back only at the
  hero's next turn, and that Prone would spend Topple's count for the
  round.
- Carried from M1-21e: the step-7 question may have option 3, take with
  Practised Hand. The party suggestion values it at no cost, and prices
  the Momentum of a paid Press or Empower at about 0 where the hero's next
  hit on that target has Practised Hand (VG 6.7).
  `Queries.PractisedHandReady` says that the use is left now; the
  allowance is back at the hero's next turn start, before that turn's hit,
  and whether the line would act is the hit's to say. A foe holds no
  class, so none is offered it.
- Carried from M1-21f: a command that wins a fight may leave a level-up
  pending, out of combat (`DecisionKind.LevelUp`). A loop that plays
  turns answers it, or stops there. Nothing is suggested for it.
- Carried from M1-22a:
  - the fields `limited` and `bonus` of a monster record, which
    `MonstersKind` refuses by name until here. `uses`, `cooldown` and
    `readyAt` are an ability's fields (ENM 9.3) and not a monster's;
  - the Mastiff's Charge (ENM 17.1, RS 8.4): a limited ability with a
    cooldown, and the move-then-attack shape that no record has yet
    (`AbilityRules` refuses a hook on a weapon attack);
  - the last line of ENM 7.3 (a type shifted by -2 drops its second
    limited ability) is built with `limited`: `Monsters.At` gives the
    attacks only;
  - the first reader of `MonsterDefinition.Behaviour`: the four profiles
    are on the records.

**Done when:**
- [ ] Golden scenarios per profile pass.
- [ ] Each ENM 11.3 fairness invariant (1–10) is a passing property test.
- [ ] The AI rolls no dice (test); stall detector passes.
- [ ] p95 decision time < 50 ms over the golden scenarios, measured in a
  Release build on the CI Windows runner.
- [ ] A golden scenario shows an enemy that prices Bar the Way's stop:
  it goes around a Vanguard's zone, or through it when the way around
  costs more (VG-16; carried from M1-20c).
- [ ] A foe on `ifKills` pays a charge only when it could kill, and the
  AI answers the step-7 question of a Cleave's own hit, also after a
  reaction window that asked (test or golden scenario; carried from
  M1-20d).
- [ ] A Cleave's hit on another unit's turn follows the off-turn `onHit`
  policy, or the ruling that it does not is recorded in W 7.5 (test;
  carried from M1-20d).
- [ ] The party suggestion prices a paid Press or Empower with the
  Momentum term of VG 6.7, about 0 where Practised Hand covers the next
  hit (test; carried from M1-20f).
- [ ] The Kennel Mastiff's record has Charge, and its cooldown survives a
  save (test; carried from M1-22a).

### M1-24 Old Ragged

**Goal:** The floor-1 boss fights to its approved kit and phases.

**Implements:** ENM 13.2, 17.5; BR 4.9, 5.3, 6; CO 12.3 (C2); AB 12.2.

**Depends on:** M1-23.

**Delivers:** resolve pips; Unyielding; one phase at 50%; phase 1 claw,
bite, roar, slam; phase 2 Pin-Down; life-long state; HP from
`hpByPartySize[1]`. Carried from M1-13a: the boss `resolveThreshold`
(CO 20.1 row 19); the boss kit's condition sources (Old Ragged's roar and
slam) use the object form, limited or cooldown. Carried from M1-14a:
boss Frighten persistence across fights (M1-14a clears the Frighten
repeat set at every combat start and end), and the save-advantage half
of Frightened's repeat rule (CO 18.1; M1-14a builds only the
disadvantage on a repeat Frighten). Carried from M1-20e: a boss action
runs between `EndTurn` and the next `StartTurn` (the seam in `Turns`),
on the last holder's turn id, so that unit's Empower marks and its
once-a-turn keys still read as live there. This step raises the turn id
for the boss action or has `GameState.EmpowerMarked` ask `HoldsTurn`.
Carried from M1-22a: what `MonstersKind` refuses by name on a monster
record until here: the rank `boss`, the field `signature`, the morale
`fearless` and the behaviour `boss` (ENM 14.2, 17.3). Also a boss's guile
adjustment of +2, which goes before its role's in `Monsters.At` (ENM
13.3); its HP, which is `hpByPartySize` and not the record's `hp` (ENM
17.5); and its cost, which is authored (`MonsterCost.Of` throws for the
rank). Old Ragged's claw may use `natural.claw` only with its Bleeding of
1; another value is another ability record.

**Done when:**
- [ ] V17s (a)–(c) pass on Old Ragged.
- [ ] `Floor1BossMindReachable` passes.
- [ ] "Resolve by each route" test passes.
- [ ] DH-26 floor-1 solo boss rows pass with the reference hero and the
  lowest legal hero (tier 6, Con −1, AR-20 lowest legal AC) both at
  level 3 (boss term only; D-03).

### M1-25 Playable combat in Godot

**Goal:** A person can play the Vanguard against the Kennel enemies and
Old Ragged in a hand-built room.

**Implements:** MAIN 6.8; ENM 13.1–13.2; DH 17.3–17.5, 17.8, 17.12, 22
(end-turn warning); XI 5 (threat layer).

**Depends on:** M1-24.

**Delivers:**
- Godot combat scene on a hand-authored test room, with four fixed
  scenario seeds: one per enemy type and one for Old Ragged.
- Turn order, action bar with greyed reasons, previews, threat reach on
  hover, HP plates, combat log.
- Decision panels for reactions ("ask me"), Techniques and level-ups.
- The decision panel answers `DecisionKind.Reaction` (decline / take);
  the M0 demo panel shows only shrine boons.
- Danger band, lethal tags, end-turn warning, basic death recap. Until
  the D-22 step the danger band prices only a failure, because no M1
  content is half on a success (DH 17.3 item 3; [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1.6).
- The initiative bar shows a spent-action pip on an opener's striker
  ([M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 4.1).
- Death screen.
- Carried from M1-13a: the condition `display` key (CO 20.1 row 19); the
  condition ring reads the core held-conditions query and the approved
  `<id>.name` strings.
- Carried from M1-13b:
  - The player's pick among tied forced-movement squares (CO 10.1). The core always takes the default: the line nearest the straight path, then the fixed order.
  - A cause field on collision damage. Today the `Collided` event just before it identifies the damage.
  - Planning a multi-target push in `AbilityUse.Opens` against the state as it stands after the earlier targets moved. See the README's M1-13b notes.
- Carried from M1-14b:
  - The decision panel answers the move frame too: a `DecisionKind.Reaction` decision pending with `GameState.Moving` set (an "ask me" opportunity attack, asked before its roll).
  - The DH 17.6 move preview flags opportunity attacks from `Queries.Provokers`, filtered through `PartyKnowledge` and leaving out "ask me" reactors (AB:690-693, 703-704). The query itself is rules-true and ignores what the party knows.
  - A display for `OpportunityAttacked`, `AttackRolled`, `ReactionTaken` and `DamageDealt`; the M0 demo gives the marker a quiet case and warns on the rest.
- Carried from M1-15b:
  - The pickup and Retrieve UI: buttons that send `PickUpCommand` and `RetrieveCommand` (and the set swap), greyed with their reasons (`NotAdjacent`, `NoFreeInteraction`, `InCombat` for a failsafe, `BeltFull`…).
  - A ground-pile marker on squares holding `ground` items. Today the M0 demo gives every item event a quiet case.
  - The pickup button previews where the item goes: "to belt", "to spare set (swap: bonus action)" or "claimed: unusable this fight" (open decisions ruling 1).
- Carried from M1-16c-2 (lead's call 19):
  - The decline toggle for Push, Topple and Cleave, from the preview's `Declinable`.
  - The off-hand and hand-swap buttons, greyed with their reasons (`OffHandNotReady` "Attack first", `OffHandUsed` "Already used this turn").
  - The Push landing and Cleave second-target highlights.
  - Lunge's qualifying squares and Aim's badge (the `qualifyingSquares` and `plantedBadge` preview hints).
  - The player's pick of Cleave's second target (owner answer 3).
- Carried from M1-16d-1:
  - The player's filter override (`nonMinion`; `ReactionRecord` 2 → 3).
  - The opt-out on reactions (lead's call 10): a third ask option, so a
    reaction attack's Push and Cleave can be declined.
  - The Parry policy UI on the reaction-settings screen.
  - The `wardAc` badge.
- Carried from M1-16d-2:
  - Draw `zoneRing` from `Queries.ReceiveRing`, and the general threat
    ring over `Threat.InZone` (W 7.2 rule 7).
  - The Receive policy UI and the ask-me Receive prompt.
  - The off-turn `onHit` policy UI.
  - The player's filter override (above) covers Receive too.
  - DH 17.6 party-knowledge filtering of `Receivers`, `ReceiveRing` and
    box 3.
  - Quiet `Play` cases for `ReactionTaken`, `AttackRolled` and
    `DamageRolled` once the demo has a fight.
  - A "will spend charge X" preview line (lead's call 27).
  - Hide a zero-chance Parry line in box 3 (a 16d-1 deferred minor).
- Carried from M1-16e-1:
  - the off-turn `ask` policy (owner answer 21);
  - the Kiter's Step square pick;
  - the Driving opt-out;
  - the "will spend charge X" line (above), for item charges too;
  - the Keep Back policy UI.
- Carried from M1-16e-2:
  - the player Cleave choice (Wide Cleave's anchor and ring);
  - the Short Grip attack choice (thrust or haft) and its "You may"
    string (`strings/en.json`).
- Carried from M1-16e-3:
  - the "will spend charge X" line (above) for Thunderous, Keep Back,
    Quickdraw and Forestroke;
  - a Take-path preview for Thunderous: the preview is the decline path,
    so it shows Topple, and a taken Thunderous also moves the target 2
    more squares than the preview's Push line, landing and anchors show
    (fixture-only in M1;
    `WeaponPreviewTests.A_taken_Thunderous_differs_from_the_preview`);
  - the weapon-set swap's surface: no preview or client view shows the
    free Quickdraw swap (no bonus action spent) or the
    `QuickdrawTypeConflict` warning yet. The swap button reads
    `CombatItems.SwapCost` for both, and the warning string is
    `items.greyed.QuickdrawTypeConflict`;
  - an optional Quickdraw opt-in (owner answer 27 makes it automatic).
- Carried from M1-16e-4:
  - the Kiter's Step square pick (above), its policy UI and a "will
    step" hint;
  - Lunging's activation, target pick and preview line, and the
    `LungingActive` and `LungingTargetOnly` greyed buttons
    (`items.greyed.*`); the client's `LungingGranted` case has no
    display yet;
  - DH 17.6 party-knowledge filtering of `Queries.KiterSteppers` and
    `Queries.KiterSquare`, beside `Receivers` (above).
- Carried from M1-17b: the target's visible AC in the preview; Pry's
  line (`verb.pry`, the visible-AC setup); the AC change on a set swap;
  `Untrained` greyed on party-view and Retrieve shield moves; AR 6.4's
  monster gear line ("current AC only", with M1-22).
- Carried from M1-17c: the unit's Strained icon from `Armour.StrainNeed`;
  the `StrengthThreshold` label reworded "Too heavy to use well" and the
  verdict "Strained: needs Str +{n}" (owner answer Q1); Lore and
  gear-line greying from `Armour.VerbStatus(...).Off`, with Minion and
  LaterWave reason strings.
- Carried from M1-17d-2: the shield bash in the attack UI (choosing
  `attackMode: "bash"`; the default mode stays Melee); the
  `UntrainedShield` string "Not trained with shields" reworded with the
  other greyed labels.
- Carried from M1-17e: the Interpose preview line (`VerbPreview.Reactor`
  names the Interposer) and the text for an `always` Parry pre-empting it
  (a chance-0 Interpose line, AR:1142-1144); the `prop.floorer.text`
  wording (reworded in M1-17e: "not when a reaction raised its AC against
  the attack"); the Cleave line assumes the primary survives its own
  window (M1-17e lead's call 7: `AssertCleave` skips its compare when the
  primary died and was a legal Interposer for the second); the ally prompt
  UI, and `DecisionPanel` naming the asked unit.
- Carried from M1-17f-1: the ability bar lists gear-granted abilities
  (Raise, Shadowed) through `ItemPools.GearGrants`, named by their
  property, since they are not in `Unit.Abilities` (M1-17f-1 lead's calls
  13 and 21); the override of Hailguard's `nonMinion` filter (owner
  answer OQ3 of M1-17f-1; the filter is fixed until then).
- Carried from M1-17f-2: the gear line's display and "Parry not
  offered: Supple already applies" (AR 8.1 rule 6), composed from
  `WeaponAttackPreview.GearShut`, the gear line's id and `ParryOffered`
  (17f-2 lead's call 23); the `GearShut` UI; Hailguard's policy UI (with
  the `nonMinion` override above); a Receive gear line (`averb.supple` on
  a Receive) shown as Ghost Step (lead's call 6).
- Carried from M1-17g-1: the display of `ArmourVerbFired` and
  `ConditionResisted{ArmourVerb}`; the `prevention` preview hint and
  "will prevent" lines for Ringed and Unbowed (on Shove-to-Prone too,
  whose preview shows only the contest); the spent state of Ringed,
  Double Ring and Unbowed on the gear line; Unbowed's policy UI (with
  Hailguard's) and a player filter override.
- Carried from M1-17g-2: the Adamant line and its spent state; Adamant's
  policy UI (with Hailguard's and Unbowed's) and the `nonMinion`
  override; a Cleave-second Adamant line.
- The Whelp body; the level-shift tint and arrow on units (ENM 7.3;
  D-29, open decisions rulings 2 and 3; **lead's call** on the step).
- Carried from the open questions rulings (2026-12-09; M1-25 at the latest, **lead's call**), unless an earlier step builds it:
  - The free-interaction denial (ruling 9): `Denies` gains a free-interaction flag, read for `CostKind.Free`, so an Incapacitated or Surprised unit cannot pick up; pickup gets the denial step, and `PickUpTests.A_stunned_unit_can_pick_up_in_M1` flips. The lockout test still reads only the action and bonus action.
  - With it, pickup refuses a failsafe in combat with `InCombat` (ruling 10; tested with the phial in M2-03).
- Carried from M1-18a: the Drink button, greyed by the error of
  `Drinking.Preview`; the heal preview, with a note that Bleeding ticks
  first out of combat; displays for `HealApplied`, `ItemUsed` and
  `ItemDestroyed` (quiet in `GameController` until then).
- Carried from M1-18b: the Rest button, greyed by `Rests.Check`; displays
  for `SupplyChanged`, `RestInterrupted` and `RestCompleted` (quiet in
  `GameController` until then).
- Carried from M1-18c: the display of `ItemEquipped` (quiet in
  `GameController` until then).
- Carried from M1-19b:
  - the demo adopts a created hero and loads content; its hero is
    classless until then;
  - the action bar for the 14 granted abilities (16 since M1-20b; 18
    grants since M1-20d, of which Hew and Press are no buttons; 19 since
    M1-20e, Empower no button either) and their reasons, with `unarmed`
    offered when nothing is held: `act.attack` is then refused
    `NoWeapon`, which `AbilityUse.CheckUsable` alone does not show
    (M1-19b plan call 17). Every hero holds all 13 actions, so hiding
    useless ones is decided here;
  - the "ask me" panel for the opportunity attack;
  - the names "Drop prone" and "Shove prone".
- Carried from M1-19c: the demo starts through `RunStart.Begin`, with its
  foes as `others`. Until then its hero has no kit, coin or supply.
  `Begin` returns the nine opening events; the demo decides whether to
  show them (item and coin events are quiet in `GameController` until
  then).
- Carried from M1-20b: the buttons of Patch Up and Onslaught, greyed
  with `FullHealth`, `ActionDenied`, `CampSpendUsed` or `NoUsesLeft`
  from `AbilityUse.CheckUsable`. Onslaught's `NotInCombat` comes from
  `AbilityUse.CheckTarget` (or `Preview`) with a `SelfTarget`: out of
  combat `CheckUsable` gives `None` for a `combatOnly` ability, so the
  bar asks both for a self ability. The label of `FullHealth` is
  `items.greyed.FullHealth` and those of the others are `ab.greyed.*`:
  read the `doc` in `naming/greyed_reasons.json`. The heal line comes
  from `AbilityPreview.Heal`; out of combat its numbers are before the
  tick's own damage. The action pip that Onslaught lights again needs a
  public query, which this step adds: `Turns.ActionsPerTurn` is
  internal, and the client does not redo its sum. Off its own turn a
  unit's `ExtraActions` is still last turn's, until its next turn
  starts. A Dazed hero that takes a bonus action after Onslaught loses
  the extra action: the button says so, or the bonus action is greyed.
  To tell Patch Up's heal from another's, read `AbilityUsed.AbilityId`,
  since `HealApplied.Source` says only `Ability`. The demo's hero is
  classless until this step, so neither ability is on screen before.
- Carried from M1-20c: threatened squares of a unit whose hit would stop
  carry a Bar the Way marker in the move preview and in the intent
  display, and an attack preview marks "releases from your zone" as a
  cost when a companion is within the pushed foe's reach or speed after
  the push (VG 7.4 "Visibility"; M1 has no companion, so a fixture tests
  it, or it moves by name to the step that adds companions).
  `Threat.WouldStop` is internal, so this step adds the public query.
  `GameController.Play` gets a case for `MovementStopped`: until then it
  only warns of an unhandled event, which the demo cannot raise. The
  movement shown for a stopped unit comes from `Turns.MovementLeft`,
  never from speed less movement used. A stopped foe is shown on the
  square where it is after the attack, which is not always the one it
  was leaving: the kit's warhammer pushes it one square first, as a rule
  out of the zone, and the marker goes there
  (`BarTheWayTests.A_mover_the_attack_pushes_is_stopped_where_it_lands`).
- Carried from M1-20d: the question at step 7 names the hit it is about.
  On a Cleave's hit that is the frame's `Secondary`, not
  `Locked[Index]`; the decision itself names only the hero. Hew's
  question shows the damage it adds, and Press's where the target would
  land and whether it collides; the preview of the attack shows neither,
  since it is the attack with every charge declined
  (`TechniqueReplayTests.The_preview_is_the_declined_attack`). Hew and
  Press come as two questions in a row; one panel with both is this
  step's to make [since M1-20e Empower is asked about before them where
  its line would act, and a weapon's own charge before all three; the
  one panel holds each of them]. The policy screen offers `never`,
  `ifKills` and `always`, and says that `ifKills` spends a Technique
  when it could kill, not when it will. Under `ifKills` the "will spend
  charge X" line (carried from M1-16d-2) cannot say "will": it depends
  on the crit, which the preview does not know, so it says "may spend"
  or shows both cases. If the question shows exact figures for the hit
  with the charge, `AbilityUse.CheckPreviewable` must first hold for
  each weapon part list with each `onHit` damage list
  (`RulesContext.DerivedBoundMessage` covers the hit's own parts only);
  `Damage.Bounds` needs no such bound. The action bar leaves Hew and
  Press out: a command for either is refused `OnHitOnly`.
- Carried from M1-20e: Empower's question names the weapon's line
  (`empower.<verb>.rank1.text`) and shows what it would do: where the
  target would land, the second target, the save's disadvantage. Nick's
  line is offered without asking whether a hostile can be adjacent for
  the throw, and Lunge's without asking whether the wielder stands in
  the target's zone or can still move: this step decides whether the
  question says so or the offer is narrowed (M1-22 decides the same for
  Pry's line). The player chooses here what the design leaves to them:
  Push's distance (VG 6.6, "up to 2 (chosen)"; the engine pushes the
  most) and the second target of the Cleave line (the engine takes one
  next to the first target before one next to the wielder). With that
  choice Empower must also be asked about whenever a hostile next to the
  wielder is one the weapon's own Cleave would not strike, even if
  somebody stands next to the first target:
  `EmpowerRules.ReachesAnother` compares one second target with another
  today, and
  `EmpowerReachTests.The_Cleave_line_is_offered_for_a_target_the_weapon_would_not_reach`
  pins that. Neither has a field in the answer yet. Where no line fires
  the engine leaves Empower out of the question and gives no reason
  (`WeaponAttack.ChargeVoid`); if the screen shows it greyed, as VG 6.5
  words it, this step adds a public query that says why. The marks are
  shown as each line's `flag.display` says, a glint for Pry and Lunge
  and a row for Nick, and `GameController.Play` gets a case for
  `EmpowerApplied`; until then it only warns of an unhandled event,
  which the demo cannot raise. The action bar leaves Empower out, as it
  does Press and Hew.
- Carried from M1-20f (VG 6.7, 9.2, 11): the step-7 question may have
  three options, or the two "decline" and "take free"
  (`Resolution.TakeFree`, 2). `DecisionPanel.Label` calls each option but
  0 "Take", so today the paid and the free take look alike; the label
  says which one is free, and the one panel for Empower, Hew and Press
  shows the free take on Press and Empower alone. The hero's Momentum
  (`Unit.Momentum`) is shown as a glint on its target and a badge on the
  hero's row, with the turn ends left. `GameController.Play` gets cases
  for `MomentumGained`, `MomentumCashedIn` and `MomentumEnded`; until
  then it only warns of an unhandled event, which the demo cannot raise.
  A new Momentum that replaces an old one raises `MomentumGained` alone,
  so the display moves the glint on that event.
- Carried from M1-21a: when `ask` works off turn, Pivot may be offered
  on a reaction attack too, and `talent.vanguard.pivot.text` then loses
  "On your own turn".
- Carried from M1-21c: the question about Pivot
  (`DecisionKind.OnHitTalent`): option 0 pushes, 1 pulls, and 2 to 9
  shift the target to the 8 squares around the hero, row by row
  (`PushChoice`). The player picks the square on the map; until then
  `DecisionPanel.Label` shows "Option n", and only the first three
  options have a key (`OptionActions`). The panel says that Press is
  paid for already and that a pull or a shift leaves out the weapon's own
  push.
- Carried from M1-21d: the question about Drive Through is the same
  decision with other options (0 none, 1 Prone, 2 one square more). The
  panel tells the two apart by the frame's `Candidate`, says that the
  choice comes before the roll, shows the chance to win the Shove, and
  says why an option is missing (Topple's count is spent, the target
  cannot go farther). `Options` holds the values, and the answer gives
  the place in the list: with Prone missing, option 2 is the second.
  Once `ask` works off turn, a reaction may choose between the square
  and none, never Prone (VG 6.4 rule 5). The log line of
  `TurnAllowanceSpent` names the talent of the pool, or the feature
  (Practised Hand, M1-21e).
- Carried from M1-21e: the step-7 question may list option 3, take with
  Practised Hand (`Resolution.TakeWithHand`). `DecisionPanel.Label` shows
  "Take" for it, as for options 1 and 2: each needs a label that names
  what pays. The question may have four options, and only the first three
  have a key. `Queries.PractisedHandReady` drives the glint (VG 8.1), which
  counts 0. VG 7.12 lets the player change Practised Hand's two policies,
  on a Receive's hit (`always`, `nonMinion`) and on an opportunity attack
  (`never`), also to "ask me": they are in code (`Resolution.OffTurnHand`),
  apart from `Unit.OffTurnOnHit`, and this step makes them the hero's own.
  The minion filter there is not reached while `verb.receive`'s own
  policy passes minions over. Once the policy on an opportunity attack may
  be other than `never`, a free Empower on Push off turn is followed by
  Drive Through's Shove, as a paid one is: the branch of Practised Hand in
  `Resolution.Struck` then asks `FreeShove.OffTurn` and passes its Shove
  to the landing, with a test. It does not today, since a Receive never
  meets its target within the Shove's reach. The line "will spend charge
  X" names Practised Hand, not the charge, for a Receive where it is
  ready and its line would act on a foe that is no minion; under
  `ifKills` that hangs on whether a charge could make the kill.
- Carried from M1-21b: Patch Up's button with Grim Resolve needs a way to
  choose the condition when the hero holds two or more of Dazed,
  Frightened and Bleeding: it sets `UseAbilityCommand.Cure`; unset, the
  first still held of the talent's list ends. The heal line shows
  `AbilityPreview.Heal.Ends` and `.Stands` beside `.Cures`. Out of combat
  they are before the tick's own damage, as its numbers are.
- Carried from M1-21f: `GameController.Play` has no display for
  `ExperienceGained`, `AntechamberCatchUp` and `LevelGained`, and
  `DecisionPanel.Label` shows "Option n" for a level-up. A hero with a
  class that wins a fight against foes with shares meets all but the
  Top-up, so this step shows them: a plain card with the picks' names and
  `LevelUps.Card` is enough; M1-37 builds the screen.
  `GameController.Submit` applies commands without rules
  (`RulesContext.Empty`); a hero with a class that is owed a level then
  throws in `LevelUps.Request`, so this step passes the real rules.
- Carried from M1-21f: `feature.vanguard.practised_hand.text` now says
  that a Receive's hit applies the line by itself, and that an
  opportunity attack cannot use it. Those are the two defaults of
  VG 7.12: once the player can change them, the text loses the sentence
  or says "by default". Under the off-turn policy `ifKills` a charge
  that could make the kill goes before it, which the text leaves out.

**Done when:**
- [ ] Each of the four scenarios has been played to a win and to a loss
  on Windows and Linux, noted in the issue.
- [ ] Hovering changes no state and draws no random number (test).
- [ ] The CI display-layer rule grep passes.
- [ ] The striker's spent-action pip shows after an opener (noted in the
  issue).
- [ ] The Whelp passes a minimum-zoom silhouette check against the
  Mastiff (RS lines 1299, 1310; open decisions ruling 3).
- [ ] A Bar the Way stop is shown: the marker on the threatened squares
  in the move preview and the intent display, and a display for
  `MovementStopped` (noted in the issue; carried from M1-20c).
- [ ] The step-7 question shows which target was hit, a Cleave's second
  one included, and what the charge would add (noted in the issue;
  carried from M1-20d).
- [ ] The player chooses how far Empower on Push pushes and whom Empower
  on Cleave strikes, a foe next to the first target being no bar to the
  question, or the rulings that the engine chooses are recorded in VG
  6.6 (test; carried from M1-20e).
- [ ] Empower's marks are shown as each line's `flag.display` says, and
  `EmpowerApplied` has a display (noted in the issue; carried from
  M1-20e).
- [ ] The step-7 question tells a free take from a paid one, and the
  Momentum a hero holds is shown on its target and on its own row, with
  a display for each of its three events (noted in the issue; carried
  from M1-20f).

---

## Phase F: Floor generation

Stages are built in pipeline order. The arena is stamped early (GS4);
its fairness checks that run after loot are completed in M1-33.

### M1-26 Den arena template

**Goal:** Old Ragged's arena exists as a proven template ready to stamp.

**Implements:** BR 4.1.1, 4.2.1, 10; BR-1, BR-4; CC-70.

**Depends on:** M1-25.

**Delivers:** Den Guise template; root-columns as sight blockers; two
Arches; start zone; the signature-cache socket.

**Done when:**
- [ ] V17s (f) root-column Deny passes.
- [ ] The Den Guise stamp proof (V17s) passes.

### M1-27 Generation pipeline and route stub

**Goal:** A floor is generated by a fixed sequence of stages with
assertion points and a retry ladder.

**Implements:** SV 4.4, 5.4, 5.5, 5.6; RS 6.4 (R-SEED-1/2/3/5), 11.1;
SV-4, SV-9, SV-10, SV-11, SV-20; RT-3.

**Depends on:** M1-26; decision D-05 (ruled 2026-12-09: GS4; open
decisions ruling 4).

**Delivers:**
- Stages GS0–GS17 in canonical order (stubs until their step);
  GS0.2 config, unlock and `drawableSet` snapshot; kit issue before
  generation.
- `attempt/{a}` and `retry1` keys; AP1 and AP2 hooks (act-then-assert).
- Retry ladder LR0–LR4; `GenMaxAttempts` = 3; LR5 hard failure in dev
  and CI; events `StageRetried`, `GenerationRetried`,
  `GenerationFallback`, `GenerationDefect`.
- Route code returning the single Kennel Wood theme; route drawn after
  hero creation; `RouteDrawn` event.
- Carried from M1-22a: the theme's id is `theme.kennel_wood`, as the
  `themes` of the monster records name it (`MonstersKind` holds the
  closed list until M2-11).
- Draw-ledger gaps handed over from M1-05 (PR #93; the owner deferred
  them here, 2026-11-28):
  - The generated `Open()` on every drawn key bypasses the ledger.
    Emit it only for `sequential-saved` rows (`combat`, `loot/shrine`),
    so counted, inert, vector and display rows open only through
    `StageRun`.
  - A draw on an inert row (D-08) fails only at `Close`; it should fail
    at the draw.
  - `leaf-formula` rows must be checked on their recorded choice (SV 4.2,
    DS3): `StageRun` fixes parameters at construction, so a stage needs
    a way to record a choice (layout's `#Sites`) before `Close`.
  - `Close` checks only the rows a stage opened. With stage rows
    (`StageRow.streams[]`), every live counted row a stage owns must be
    checked, even if never opened ("fixed count" means the counter equals
    its declared count when the stage ends, SV 4.2).
- Carried from M1-19b: `HeroInputs` gets its canonical and JSON forms
  (skills sorted); M1-27 also calls `RunStart.Begin` before generation,
  and the replay header that holds the inputs is M1-33's [M1-19c]. Until
  then a command log alone cannot rebuild a created hero, which is true
  of every unit today.
- Carried from M1-19c: the pipeline calls `RunStart.Begin` before F1
  generation (GS0), so the party that generation reads already holds the
  kit (SK 4.1). The opening events are not in the command log: a replay
  rebuilds the start with `RunStart.Begin` from the hero inputs.

**Done when:**
- [ ] V19t `RetryIsolation` passes.
- [ ] `DevReleaseParity` passes.
- [ ] V6 `RouteDeterminism` stub passes.
- [ ] V19s completeness over every opened path and stage passes.

### M1-28 Floor layout

**Goal:** Floor 1 of the Kennel Wood is laid out as designed.

**Implements:** FL 6.1 (LS1–LS13), 6.3–6.8, 6.11, 7.3, 11.1, 11.2, 12;
FL-2 to FL-6, FL-8 to FL-11, FL-13 to FL-15; DH 12.4 (HE-4, HE-7).

**Depends on:** M1-27.

**Delivers:**
- Layout records: LayoutGrammar, Blueprint, SiteRule, RoomTemplate; the
  Kennel's two Blueprints (Hunting Circle, Lodge Grounds).
- A Godot editor plugin that authors room templates as scenes, exports
  them to core data and runs the template checks on save.
- Socket router, rewrite and side budget, structure and indices
  (`mainPathIndex`, `roomId`, `equivalentHosts`, `fleeExit`).
- Hearing and movement graphs with repair; Circuit; Bypass; Sanctum
  (Forecourt, arena socket, Bossgate, Downstair).
- HE-7 and HE-4 reservations; `layoutDigest`.

**Done when:**
- [ ] V8 M1 rows pass (LG1–LG10, LG12, LG15, LG16, LG18–LG20 and named
  checks: `DrawCount`, `SideBudget`, `HearingGapBound`,
  `CircuitIsolation`, `SkippablePoolProof`, `HE7Sockets`).
- [ ] Runtime asserts pass on 1,000 seeds: `MainPathConnected`,
  `NothingInWalls`, `PortalMinimums`, `IndexIntegrity`, `HE7Reserved`.
- [ ] On 1,000 seeds, arena squares are reachable out of combat only
  through the floor-1 Forecourt (the premise of D-03), and the Downstair
  stairs square is reachable through the Bossgate once it opens (D-08).

### M1-29 Arena stamp

**Goal:** The Den is stamped into every floor 1 at its pipeline position.

**Implements:** BR 4.1.1, 4.1.3; SV-9; CC-68.

**Depends on:** M1-28.

**Delivers:** the stamp at stage GS4, draw-free, with the Den's Mirror
fixed (D-05, open decisions ruling 4); AP1 stamp check.

**Done when:**
- [ ] `V17g.StampProven` passes at AP1.
- [ ] `ArenaStampFallback` = 0 over 1,000 seeds.
- [ ] No generated terrain, hazard or trap lands in the `arenaCell`
  (test).

### M1-30 Terrain, traps and locks

**Goal:** Floor 1 has its blocking terrain, locks and trap records, with
hazard draws reserved.

**Implements:** ROOM 6.2.1–6.2.5, 7.3, 12; TR-3, TR-5, TR-17, TR-19;
HZ 11.2, 12; SV-3; TL 6.1, 6.2, 6.6, 6.11, 6.22, 7.3, 12; TL-1 to
TL-5, TL-19 (M1 part: pushes stop before F1 trigger squares; the
condition end is M2), TL-21; DH-32. (TL 6.19 and TL-20 move to M2 with
the floor-1 trap package; open decisions ruling 5.)

**Depends on:** M1-29; decisions D-06 (ruled 2026-12-09, open decisions
ruling 5: no trap placed, so D-22 and D-23 do not touch M1) and D-10
(ruled 2026-12-09, open decisions ruling 6: `hzTagMax` =
`maxFightSlots` + 1; the trap formulas are D-10 item (4)).

**Delivers:**
- Tall and Low pieces as blockers; Clearway; clutter bands; reservation
  tags with `hzTagMax` dummy draws; no reservation tag on the arena.
- The arena node's terrain slot spent as dummies (open decisions
  ruling 4).
- Keyed object checks on `checks` (`h:object`); floor-1 DC ladder.
- One pen gate, a Plain Locked Portal (F1 Middling 12, Force 14,
  retryable, the third try opens; open decisions ruling 5); party door
  open-by-moving. Pick and Take time are built and fixture-tested only,
  since the solo Vanguard cannot use them.
- Trap records with `detectionAtFire` on fixtures; `traps` and
  `trapsResolve` passes with fixed draws and no placed trap (open
  decisions rulings 5 and 6).
- Pushes stop before F1 trigger squares, using M1-13's stop-short
  check; no M1 F1 trap applies a condition ([M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 3).
- The M1-15b carry for keys and `Drops.Square` hazards moved to
  [M2-14](m2-full-run.md#m2-14-traps-and-locks-full) (D-06, open decisions ruling 5).

- Carried from M1-16e-2: whether Driving's automatic step may enter a
  trap trigger square or cross the arena lock (the `StopShort` reasons);
  until then it checks only bounds, walkability and corner cuts
  (`Engine.CheckStep`).
- Carried from M1-16e-4: the same for the Kiter's Step square
  (`Queries.KiterSquare` checks only `Engine.CheckStep` and fear).
- Carried from M1-20d (final review, CD-1): `WeaponAttack.ChargeVoid`
  does not look at where a push ends. Press, or Keep Back, is offered and
  paid for when the first square of its push is a stop-short square: the
  push then moves nobody and nothing collides. Today only the test seam
  `RulesContext.StopShortSquares` makes such a square; this step's
  trigger squares are the first in play, and M1-35's arena lock the next.
- Carried from M1-21c: with Pivot a Press whose push stops short at once
  may still pull or shift the target (`PushChoice.Options`), and today it
  is offered and asked about. If this step stops offering a push that
  moves nobody, it keeps Press for a hero whose talent has another move
  that acts, or says why not. M1-35's arena lock is the same case.
- Carried from M1-21d: Drive Through offers one square more only where the
  target would go farther or collide, so not where the push stops short
  first; a target may still be Shoved Prone there. If Press is no longer
  offered on such a target, that Shove goes with it, which this step
  weighs beside Pivot's case above.
- Carried from M1-19a: each requirement or gate field on a record this
  step ships joins `ClassGatedContentCheck`, with its file in the check's
  `Reads` (CL 12.2: no content is gated by class).

**Done when:**
- [ ] V9 M1 rows pass: `ClearwayConnected`, `ProtectedIntact`,
  `FreeSpaceAfterClutter`, `RoomMixAfterClutter`, `ClutterBand`,
  `ReservationCapacity`, `WayRound`, `CutawayWithTall`,
  `TerrainDrawCount`.
- [ ] No reservation tag lands on the arena, and the GS5 draw count
  matches the `TerrainDrawCount` row (ROOM line 2690) (test).
- [ ] V11 skeleton passes (`LockNeverCritical`, `HeNoLock`,
  `KeyReachable`). (`F1TrapRules` is M2, RS V11.)
- [ ] Guard check: no M1 F1 trap record applies a condition.
- [ ] A push toward an F1 trigger square stops before it (test).
- [ ] A charge that only pushes is not offered, and not taken by a
  policy, when its push would stop short at once and move nobody, or the
  ruling that it is paid is recorded (test; carried from M1-20d).
- [ ] Swapping party members gives the same check roll (fixture test).
- [ ] Pick and Take time work on a fixture lock (fixture test).
- [ ] The solo Vanguard can always force every lock (test).
- [ ] The pen gate is on optional content, off the Forecourt and the
  arena path (LG14).

### M1-31 Encounter placement

**Goal:** Enemy groups are budgeted and placed on floor 1 as designed.

**Implements:** ENM 10.1–10.5, 16, 17.4; EP 6.1, 6.2, 6.6.1, 6.6.6,
6.17, 6.19, 7.3, 12; EP-1, EP-4, EP-11, EP-13, EP-32.

**Depends on:** M1-30; decisions D-04 (minion), D-07 (M1 patrol and
start shapes) and D-29 (level shift), all ruled 2026-12-09 (open
decisions rulings 2, 3 and 7).

**Delivers:**
- Party weight 15; floor-1 budgets (patrol 8, guard post 12, lair 16);
  slot plan.
- Templates Picket, Pack, Line and Bow, Boss Court; formations Picket
  Line, Door Line, Crescent; Patrol File start shape; the solo table
  with its formation column.
- The floor-1 placement package. (EP's Keybearer candidate guarantee is
  M2: M1 has no key; open decisions ruling 5.)
- Composition with level shifts (D-29); the M1 start rule
  (`startShapeId` = `formationId`); step 10b as a dummy draw, one per
  slot (open decisions ruling 7).
- The `trapsResolve` TP10 check: a force point at path distance ≥ 7
  from Dormant homes and Circuit rooms (FL lines 2096-2098), testable
  once encounters exist (open decisions ruling 5).
- `encounters/plan` and `encounters/place` with K = 4 tries and
  fallbacks.
- Carried from M1-19a: each requirement or gate field on a record this
  step ships joins `ClassGatedContentCheck`, with its file in the check's
  `Reads` (CL 12.2: no content is gated by class).
- Carried from M1-21f: each placed foe gets its `Unit.Share`:
  `ExperienceRules.Split` of its group's value (`Patrol` 70, `GuardPost`
  100, `Lair` 140, `Boss` 200) over the frozen costs in unit order, with
  the expected level of the group's home room in tenths. Until this step
  no foe in play is worth any. The floor-wide check below reads the same
  constants.
- Carried from M1-22a: a unit's cost is `MonsterCost.Of` at its home
  room's level, frozen at placement (ENM 10.1). The lair at room level 1
  is a level 0 Mastiff with two level 1 Whelps, 13 points, under the
  fill of 14: no legal fill costs more there. It is worth the same 140
  experience. `themes` and `family` on the monster records get their
  first reader here (the theme's roster; a Pack is one family, EP 6.1);
  the theme's id is `theme.kennel_wood`.
- Carried from M1-22a: of what makes a monster, `genContentHash` covers
  `monsters/monsters.json` and `monsters/tuning.json` only. Its dice
  come from `items/items.json` and `items/weapons.json`, and its
  attacks' effects from `abilities/abilities.json`. Once placement reads
  `earliestRoomLevel` (M1-22b), which depends on them, this step adds
  those kinds to the hash or freezes the value another way.

**Done when:**
- [ ] Every placed foe has its experience share, and the shares of a
  group add up to the group's value (test; carried from M1-21f).
- [ ] The ENM 10.2 M1 rows (patrol, guard post, lair) pass as content
  tests.
- [ ] The patrol is one Kennel Mastiff at −1 in Patrol File (test).
- [ ] The first fight is a Posted Picket Line costing 11-12 (test).
- [ ] The lair is a Dormant Pack filled 14-16, or 13 at room level 1, in
  both floor orders (the two legal floor-1 room orders, FL line 886)
  (test; the 13 from M1-22a).
- [ ] A Posted Picket at Gb is legal (test).
- [ ] The F1 patrol home room is at room level 1 over 1,000 seeds.
- [ ] `startShapeId` = `formationId` for every group not walking (test).
- [ ] The awareness mix and every F1 cap hold (test).
- [ ] Step 10b spends 1 draw per slot (test).
- [ ] The patrol stays clear of rooms 0-2 for its opening window (EP
  lines 1847-1848) (test).
- [ ] The 2.5% cumulative round-1 ceiling holds with a patrol that can
  join (test).
- [ ] V12 static checks pass, including `FirstSight`, `LandingShooters`
  and `Floor1NoCoveredStarts`; V12g floor-1 assertions pass.
- [ ] "The M1 floor fills from M1 templates alone" passes.
- [ ] A retry never changes layout, terrain or traps (test).
- [ ] `FormationFallbackRate` < 5% on floor 1 over 1,000 seeds.
- [ ] Floor experience is 110–135% of need after one bypass, over 1,000
  seeds. (A pacing check only: the level-3 guarantee is the Forecourt
  Top-up, D-03, so the patrol outcome of D-07 cannot change the door
  level.)

### M1-32 Curiosity stub

**Goal:** The Curiosity hooks exist so later stages and checks run in
their final order.

**Implements:** EV 9.1, 9.3, 10; EV-40; SV 5.2 (V16 M1 stub).

**Depends on:** M1-31.

**Delivers:** `CuriosityRecord`; empty `curiosityKit` on the theme;
EventDraw and EventPlace stages as stubs; Curiosity event payloads; V16
registered as a stub.

**Done when:**
- [ ] Records load and every payload serialises (test).
- [ ] V16 stub runs at its AP2 position and passes.

### M1-33 Floor-1 loot and floor commit

**Goal:** Floor 1 deals its loot, coin and guaranteed healing exactly as
designed, and the finished floor is committed and saved.

**Implements:** LE 6.3, 6.4, 6.6, 6.10, 10.1, 11; IR 4.1–4.3, 4.9, 4.13;
LP 4.1–4.4, 4.9, 10; ENM 15; DH 12.4, 12.5; ITEMS 9; BR 10 ("Guards:"
line); SV 4.7, 4.8.1, 4.8.2, 4.8.3 (WO1 M1 form), 5.2; MAIN 6.6;
ITEMS 10.5 steps 1–2 and item 6 (Scrap); LE-1, LE-2, LE-7, LE-8,
LE-13, LE-14 (WO1 form); IR-1, IR-10, IR-13, IR-14; LP-1 (`bossCard`
kind enumerated, inert); LP-11, LP-12; SV-5, SV-14 (M1 part), SV-17;
DH-27; HE-3; rulings record 3 (D-08).

**Depends on:** M1-32; decision D-10 (ruled 2026-12-09, open decisions
ruling 6: LP V15 M1 rows by the start of M1-33, else the SV fallback;
the other items closed), D-13 (`lineRoll` rows; open decisions ruling 8)
and D-06 (the pen box; open decisions ruling 5). (D-08 ruled: no boss card in M1; coin drops
with no sink; Descend from floor 1 is victory.)

**Delivers:**
- Loot keys; SocketPlan, LootPlan, step 3, LootBind.
- Plain containers and the pen box (unlocked, D-06); rarity deck C C U U U; item pipeline
  (filter-first identity draw).
- Dream's Due for the hero; coin pool 35 (salvage 4, found 31, main-path
  floor 17).
- Old Ragged's guarded Hound-Collar Mail with its "Guards:" line;
  `BossDefeated` opens the cache and the Bossgate and does not end the
  run.
- `LootLedger` with kit coin on its own `kit` line outside Ledger C and
  a `bossCard` line fixed at 0; the LootPlan `bossCard` field serialised
  empty.
- The GS17 floor-commit routine in SV 4.8.3 order (static file written
  and flushed, then `run.save` seq 1 by atomic replace), called at WO1;
  M2-19 reuses it unchanged at WO5.
- Core descent pipeline: left-behind warning data (leftovers markers,
  flee piles, seen-but-unopened containers by name only), Descend or
  Stay, per-instance Scrap (`ItemScrapped`, `CoinChanged{scrap}`),
  `ItemDestroyed{lost}`, then `RunEnded{victory}` when the floor is
  `route.floorCount`.
- A placeholder `basePrice` > 0 on every family that can be scrapped in
  M1 (SK 8.4 scale).
- Guaranteed main-path potion; leftovers; the flee-pile marker kind
  only, since no flee pile arises in M1 (**lead's call**, open questions
  ruling 13).
- Place the 11 M1 armour and shield notables (records since M1-17d-1,
  owner answer 35) in loot channels; the AR 16.4 suggested recipient;
  place the 12 M1 weapon notables (records since M1-16e-1, owner answer
  19) in loot channels.
- Carried from M1-16e-1 (records in M1-17d-1):
  properties on shields and armour (the M1-17 list names them); the
  rarity budgets move from the code table `PropertyRules.Budget` to
  `inventory.json` with the rarity tuning (or in M2).
- Carried from M1-17d-1: notable placement (the 11 armour and shield
  notables above); Hound-Collar Mail in Old Ragged's signature cache
  (guarded, not worn); the signature's `oncePerRun` and the echo check
  (its authored Unbowed is grandfathered, AR 14.6).
- Carried from M1-16e-3: no M1 item carries Keep Back, so it acts only
  on fixtures until an item record (here or in M2) holds it.
- Carried from M1-16e-4: no M1 item carries Kiter's Step, so it acts only
  on fixtures until an item record (here or in M2) holds it; Forager's
  Spear (Lunging) gains its loot channel here (owner answer 19).
- Carried from M1-19a: each requirement or gate field on a record this
  step ships joins `ClassGatedContentCheck`, with its file in the check's
  `Reads` (CL 12.2: no content is gated by class).
- AP2 in its full order; `FloorStatic` named by content hash;
  `GenInputs` (hero class, species field reserved, kit).
- `run.save` with temp file, flush and atomic replace; `SaveHeader`
  (`runId`, `seq`, versions); replay header with key, `rulesVersion`,
  hero inputs (their forms are M1-27's) and rolling state hashes every
  64 commands.
- Pinned `FloorStatic` vector in `KeyAlgebraVectors`.
- The five inert `lineRoll` rows (D-13, open decisions ruling 8):
  `lineRoll:dreamsDue`, `lineRoll:bossCard`, `lineRoll:parent.container`,
  `lineRoll:parent.carried` and `lineRoll:parent.camp`.
- `MarkerCreated{kind: leftovers | pile | trader, room}` (ITEMS 18.3),
  moved here from M1-15 (README rule 5; M1-15a).
- Carried from M1-15a (with M1-37, whichever builds the summary's
  commands): `ItemTaken` and `ItemLeft` with the summary, leftovers and
  flee-pile rows of the transition table, the first `ItemTaken` setting
  `everHeld`; Equip now through `ItemEquipped`; `basePrice` required
  where Scrap reads it (`FamiliesKind` accepts it as optional today); the
  loot fields on item records (`channels`, `minFloor`, `value`,
  `lootLane`), which the strict item schema refuses until this step adds
  them.
- Carried from M1-15b: the `claimed` → `pile` row (ITEMS 7.1, 18.1),
  the flee pile and the flee clause of ITEMS 19.2: M1 ships no flee
  (open questions ruling 13; D-25); built in
  [M2-25](m2-full-run.md#m2-25-party-flee). With M1-37 (whichever builds the
  summary): the rows from `ground` and `claimed` to `summary` (ITEMS
  18.1) and the ENM 15.8 auto-gather of the fight's ground items.
- Carried from M1-18a:
  - found supply, 1-2 on the floor, at least one on the main path (AB
    15.3; DH 12.4), gained through `Supply.Gain` (M1-18b) with its own
    `SupplySource` member; the excess it returns goes to the leftovers'
    `supplyCount`;
  - Equip now changes armour without a rest, so re-decide "per item
    equals per (unit, property)" for `rest` pools (also M1-37).
- Carried from M1-18c (with M1-37, whichever builds the summary's
  commands): Equip now, and Take when it equips armour into an empty slot
  (ITEMS 8.3), move armour outside a rest's window. Both need their own
  way past `RestOnly`, not a change to `Inventory.ArmourChangeAllowed`.
  - Only an item with `everHeld` unset may go on this way (ITEMS 19.2).
    But Equip now also takes off the armour it displaces, which has
    `everHeld` set. That piece goes to a pack, or to the leftovers if
    every pack is full.
  - The transition table has the rows pack → armour and armour → pack. It
    has none from `summary` and none for armour → leftovers (`ItemLeft`).
    ITEMS 18.1's displacement row names only "pack, belt or spare set":
    add armour there too.
  - The armour clause of `InventoryAssert.Holds` and the random harness's
    `ItemEquipped` check (`InventoryReplayTests`) need an exception for
    both pieces: the first-entry item, and the one it displaces.
- Carried from M1-19c:
  - the replay header holds the hero inputs (M1-27 gives them their
    forms, this step writes the header) and `GenInputs` the kit;
    `KitIssueStable` then replays from the stored header;
  - the loot ledger puts `CoinChanged{kit}` on its own line. It reads
    `CoinSource.Kit`, so
    `ArchitectureTests.Only_Kits_names_the_kit_channel_and_the_kit_coin`
    gains the ledger's file. The rule that test keeps is that only `Kits`
    creates with them;
  - V21 (f) `KitDueStrictUpgrade` (the box below) joins the README V21
    table.
- Carried from M1-21f, with M1-37 (whichever builds the summary): the
  experience line reads `ExperienceGained`, whose `PaidShare`s hold the
  nominal share, the percent and what was paid (ENM 16: "the loot summary
  shows the adjustment"). The level-up is asked about right after
  `CombatEnded`, and no other command is accepted before the answer, so
  the summary comes after the cards.
- Carried from M1-22a: the fields `notableSlot` and `loadout.carried` of
  a monster record, which `MonstersKind` refuses by name until here (ENM
  15.1, 15.3). A loadout item with properties is refused too: issue gear
  has none.

**Done when:**
- [ ] V13 (a)(c), (g)(i) on F1 pass; V13 (m) passes with its WO1 clause
  and the inert `bossCard` (its WO5 clause is M2-19).
- [ ] `LootLedger` F1: Ledger A 6, Floor VP 11, `bossCard` line 0,
  Ledger C = 35 (salvage 4 + found 31), kit 15 on its own line (test).
- [ ] No `loot/lootPlan/1/bossCard` key and no `lineRoll:*` key is
  drawn; the field round-trips empty (test).
- [ ] A crash injected after the static file but before `run.save`
  seq 1 leaves no run; load deletes the orphan (test).
- [ ] Descend scraps the sum, per instance, of FloorDiv(base × count ×
  scrapPermille, 1000) (test); a family with no `basePrice` fails content
  validation (fixture).
- [ ] `RunEnded{victory}` is the last event, after the descent events,
  only on Descend from floor `route.floorCount`, never at `BossDefeated`
  (test).
- [ ] V14 (a)(b)(d)(h)(j) and the draw test pass.
- [ ] V15 M1 rows listed in LP 9.2 (or the D-10 fallback, adopted if LP
  is silent by the start of M1-33) pass.
- [ ] V17g start zones and lanes pass.
- [ ] V19t `AP1EarlyEquivalence`, block independence and the
  `LootDoorInvariant` harness pass.
- [ ] V21 (f) `KitDueStrictUpgrade` passes.
- [ ] `GuaranteedItemUnreachable` = 0 and `HealingFloorUnmet` = 0 over
  1,000 seeds.
- [ ] `SaveDigestMatch` passes; the same key gives identical
  `FloorStatic` bytes on Windows and Linux.
- [ ] A replay with a mismatched `rulesVersion` is rejected with a typed
  error; loading a save never regenerates a floor (test).

---

## Phase G: Exploration

### M1-34 Sight and party knowledge

**Goal:** What the party knows about the floor is core state, derived
only from what it has seen and entered.

**Implements:** XI 4.1.1–4.1.4, 4.2, 4.11, 4.13; XI-1, XI-2, XI-3, XI-5.

**Depends on:** M1-33; decisions D-11 (M1 Afterimage states), D-06 (no
Keybearer pip in M1) and D-07 (the patrol makes Patrolling Afterimages
live), all ruled 2026-12-09 (open decisions rulings 5, 7 and 9).

**Delivers:**
- `KnownCanSee`, `KnownNoiseReach` (`CanSee` is built in M1-11; M1-34
  extends its blockers to doors and pieces).
- `PartyKnowledge`: Unknown, Chalked, Remembered, Seen; `entered`.
- `KnowledgePass` in fixed order (Hairline step stubbed).
- Chalk on entry; remembered rows; the four Afterimage states derived
  from stored raw facts (D-11, open decisions ruling 9); the age clock
  (ticks out of combat, rounds in combat); the `afterimage` content
  record.
- `KnowledgeLeak` fuzz harness; `IKnowledgeQuery` as the only route for
  display.
- The party's knowledge of traits and resistances for the preview (AB
  8.3): an unrevealed trait previews as normal, marked uncertain; in M1
  revealed only by being seen in play (M1-16b ruling 6).
- Carried from M1-17e: the preview folds an enemy's Interpose only once
  the party has seen it (AB 8.3); M1-17e folds every adjacent
  Interposer.
- Carried from M1-17g-2: the AB 8.3 party-knowledge filter for an
  enemy's gear lines (moot in M1).

**Done when:**
- [ ] V18t `LosSymmetric`, `LosVsLineAgree`, `FogEqualsRules`,
  `ReplayView`, `AfterimageHonesty`, `SaveReloadKnowledge` pass.
- [ ] V18r `MapNeverUnknown`, `ChalkNeverContents`, `ChalkNeverStub`
  pass.
- [ ] `KnowledgeLeak` smoke runs in the PR tier, including a case for
  the left-behind warning data (it never names the contents of an
  unopened container or a living monster; D-08).
- [ ] `KnowledgeLeak` covers trait knowledge in the preview (a case with
  a hidden resistance).

### M1-35 Awareness, noticing and the explore–combat loop

**Goal:** Exploring the floor leads into fights the way the designs
describe, and back out again.

**Implements:** ENM 11.2, 12.1–12.5, 10.4; EP-2 (recorded only), EP-16
(static parts); DH 17.1 (DH-2); SV-6; RS 9.4 and BR 4.2.1 (Forecourt
Top-up trigger and F1 guard, M1 by D-03); BR-3.

**Depends on:** M1-34; decision D-19 (resolved 2026-11-27, [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md)
4 and 5).

**Delivers:**
- Group awareness records; noticing triggers; out-of-combat `h:notice`
  checks; Hidden rule; noise as path distance; joining (max 1 on floor
  1) with footsteps warning; pursuit; floor-1 surprise rule; boss arena
  counts as noticed; fight end back to exploration.
- Forecourt Top-up trigger (D-03): an out-of-combat move ends on its
  first Forecourt square and, after that step's `KnowledgePass`, fires
  `AntechamberCatchUp` (or defers it to combat end if the pass started
  combat); arena squares refused at no cost while the lock holds; party
  forced movement stops short before arena squares.
- Carried from M1-16c-1: the boss-group guard in
  `Skewer.SecondaryEligible`. When not every unit joins a fight,
  `SecondaryEligible` must give the same answer on the combat-start view
  (`Combat` null) as at `BeforeRound1`, or an opener's Skewer preview and
  its resolution disagree.
- F1 guard (BR-3): while the flag is false the boss group cannot notice
  the party, ignores noise, cannot join a fight and stays in the arena.
  While `antechamberCatchUpApplied` is false or its level-up is pending,
  an attack, ability or shove that targets or includes a boss-group unit
  is refused at no cost, with a reason code ([M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 8 item 3).
- Fight membership fixed from the declaring or noticing action (record
  5, step 1); combat start and the win check count participants only.
- Whether a use is refused out of combat is decided before and
  independently of any noticing roll; V19t counts an opener as the first
  command of its fight ([M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 2.3).
- Carried from M1-13a: who is surprised (callers pass an empty surprised
  set to `Turns.BeginCombat` until then); per-observer Hidden, which may
  replace M1-13a's whole-unit instance (owner ruling 4 of 2026-12-03, CO
  24 C21), with `TargetHidden` on openers and Hidden's out-of-combat
  turn-end check.
- The patrol walks its loop (1 square per tick, 2-tick pauses; ENM line
  1614); Afterimage keying on the last-seen activity (Watchful as
  Stationary; Engaged takes Short for `combatKeepRounds`, then Pursuing;
  Patrolling as Searching); the Short round stamp (open decisions
  rulings 7 and 9).

- Carried from M1-16e-2: Driving's step against the arena lock and trap
  triggers (the `StopShort` reasons), with M1-30.
- Carried from M1-20d (final review, CD-1): Press or Keep Back paid for a
  push that the arena lock stops at once, with M1-30, which has the box.
- Carried from M1-21c: the squares that Pivot lists can give away a Hidden
  unit: its square is missing from the shifts, and a pull that it blocks
  is listed as a collision. When this step settles what the player may
  know, it settles `PushChoice.Options` too.
- Carried from M1-21d: Drive Through's square more (`FreeShove.Options`)
  tells of a Hidden unit in the same way, by being listed or missing.
- Carried from M1-21f:
  - `ForecourtTopUp.HeroIsThere` is always false: it learns to read the
    map, and `CombatEnd.EndIfWon` then tops up by itself. The test
    `ForecourtTopUpTests.No_play_reaches_it_yet` goes;
  - a move out of combat calls `ExperienceBank.Pay` and then
    `ForecourtTopUp.Apply` after its step's `KnowledgePass`, if that
    started no fight: a foe that died in the same tick is paid first, as
    at a fight's end (RS 9.4; D-03 item 3). The settle loop then asks
    about the levels; the calls themselves raise none;
  - "its level-up is pending" is `GameState.Pending` of the kind
    `LevelUp`, and every command but the answer is refused then
    (`DecisionPending`), so the arena needs no check of its own for it;
  - shares are paid at a fight's end, or out of combat as soon as no
    decision is pending (`Engine.Settle`). Once a foe may stay out of
    the fight, one that dies while a fight goes on is paid at that
    fight's end.
- Carried from M1-16e-4:
  - the Kiter's Step square against the arena lock and trap triggers,
    with M1-30;
  - a Lunging target in `Units` with HP above 0 but outside
    `Combat.Order` would keep the answer-31 lock
    (`Lunging.LocksAttack` reads the state's units, not the order);
    unreachable in M1, where every unit in the state joins the fight
    (`Turns.cs:118`, who joins is this step's). Owner answer 33a says a
    target that leaves the fight lifts the lock, so the reader moves to
    the fight's order here.
- Carried from M1-17a: AR 17.1 rule 13's awareness-state half (an armour
  verb or armour property name matching an awareness state's; see the
  [README AR 17.1 table](README.md#ar-171-on-the-m1-data)).
- Carried from M1-17c: the party-worst passive Stealth reads
  `passiveStealth`, which carries Clatter (AR 7.3).
- Carried from M1-18a and M1-18b:
  - replace the stand-in `Awareness.AnyHostileAware`, both for the rest's
    check and for its interruption;
  - put `CombatStarted` after `RestInterrupted`: today a fight that starts
    inside a rest tick puts it before;
  - add an interrupted-rest replay with a real patrol;
  - before anything can start a fight in a turn-start step, make the loop
    of `Engine.BeginTick` stop when `Combat` is set. Today it stops only
    when the run ends, so the later units run `Clock.TurnStart` in combat
    mode before round 1: extra `TurnStarted` events, their triggers, and
    no 1 HP floor on tick damage. No M1 content reaches this.
    `ShortRestCommandTests.A_fight_that_starts_in_a_turn_start_step_interrupts_at_0`
    pins today's events and will change.

**Done when:**
- [ ] V19t `ExplorationCombatIsolation` passes.
- [ ] V17t M1 row: `AntechamberCatchUp` precedes `ArenaEngaged` in the
  command log; no arena entry is accepted and no `ArenaEngaged` fires
  while the flag is false or its level-up is pending.
- [ ] The flag `antechamberCatchUpApplied` is set by a logged command and
  rebuilt by replaying the log, and a fight won on a Forecourt square pays
  its shares first and then tops up, on a real map (tests; boxes 3 and 5
  of M1-21 are ticked without them; carried from M1-21f).
- [ ] V19t `TopUpNoDraw`: the `combat` counter is unchanged and the
  DrawLedger attributes no draw to the Top-up or its level-up.
- [ ] Fixtures: an enemy chases the hero into the Forecourt (Top-up
  applies at combat end, arena stays locked until it resolves); a
  Shove toward an Arch doorway leaves the hero in the Forecourt with no
  collision damage; with the flag false, Old Ragged neither notices a
  hero in Arch view nor answers noise.
- [ ] The Hidden-rule test passes; the `h:notice` reference vector
  (d20 = 14) matches.
- [ ] "No party surprise on floor-1 squares 0–1" passes.
- [ ] Scenario tests: a joining group's footsteps marker appears at least
  1 round before it arrives, in each joining case of ENM 12.4.
- [ ] The M1-35 tests of the [M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 6.3 pass: membership
  fixed at declaration; a fight ends while a monster lives elsewhere on
  the floor; hostile targeting of the boss group is refused before the
  catch-up.
- [ ] The M1-35 tests of the [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 6.3 pass:
  V19t `ExplorationCombatIsolation` with the opener clause; a drawing
  non-opener out of combat is refused before any noticing roll.
- [ ] The patrol walks its loop at 1 square per tick with 2-tick pauses
  (test).

---

## Phase H: The full slice in Godot

### M1-36 Floor rendering

**Goal:** The generated floor is drawn from theme kit pieces, readable
from every camera angle.

**Implements:** MAIN 6.8; FL 8.0, 8.1; ROOM TR-19, TR-20; XI 4.3.1,
4.9.4, XI-7, XI-16, XI-17.

**Depends on:** M1-35.

**Delivers:**
- Kennel greybox kit (walls, Portals, Tall and Low pieces, root-columns)
  assembled from `FloorStatic`.
- Cutaway and stub walls at 4 rotations.
- Knowledge-state looks (fog bank, chalk, remembered, seen edge);
  Afterimage cut-outs in three looks (Fresh, Persisting, Short
  half-height; D-11, open decisions ruling 9); the Dormant pose for the
  Mastiff and the Whelp (D-07, open decisions ruling 7; **lead's call**
  on the step).
- Minimap; dressing from the display-side `dressing` stream only.

**Done when:**
- [ ] `CutawayPockets` and `TemplateReadability` pass.
- [ ] Greyscale pair checks (RS 7.4) pass at all 4 rotations
  (screenshots attached to the issue), including "Afterimage vs unit"
  (half-height included) and "Short vs Fresh" (open decisions ruling 9).
- [ ] Clicks map to the right square at all 4 rotations on a generated
  floor.

### M1-37 Interface, flows and accessibility

**Goal:** A whole run can be played start to finish without developer
tools.

**Implements:** CH 10; XI 4.9.4, 4.10, XI-20; ITEMS 6.3, 8, 9; CL 7.4;
RS 9.4 (D-03); SV 4.8.3 WO6 (M1 form, D-08); BR 4.13 (M1 reading).

**Depends on:** M1-36.

**Delivers:**
- Explore and combat HUD modes; loot summary; inventory and equip
  screens; level-up cards, including the out-of-combat level-up that
  blocks every other command until resolved.
- The greyed arena move preview (known squares only) with the Forecourt
  Top-up reason line and its overflow number.
- The left-behind warning screen (Descend or Stay; Stay changes
  nothing).
- Run end, M1 form of WO6: `run.save` atomically replaced with a copy
  carrying the result record; victory or death screen; run record;
  `run.save` and the floor static file removed; Begin. A save carrying a
  result record loads straight to the run record. The victory screen
  shows no coin.
- Hero creation screen.
- Rebinding (with OS-reserved chord check), text scale to 150%, glyph
  scale, hold-or-toggle overlays, reduced motion.
- Carried from M1-15a, with M1-33 (whichever builds the summary's
  commands): `ItemTaken` and `ItemLeft` with the summary, leftovers and
  flee-pile rows of the transition table (ITEMS 18.1), the first
  `ItemTaken` setting `everHeld`; Equip now through `ItemEquipped`
  (M1-18's event).
- Carried from M1-15b, with M1-33 (whichever builds the summary): the
  rows from `ground` and `claimed` to `summary` (ITEMS 18.1) and the ENM
  15.8 auto-gather.
- Carried from M1-16a, with M1-39 (owner ruling 10 of 2026-12-05): the
  SRD 5.2.1 statement is visible in the shipped build, read from the
  same text `CreditsTests` checks (`CREDITS.md` at the repository root
  is not in the Godot export).
- Carried from M1-17b: AR 6.4's armour card band ladder.
- Carried from M1-18a and M1-18b: the rest screen reads `Rests.Preview`
  (HP after, supply left) and says that damage during the rest is not
  included; the armour panel; supply on the party bar. For Equip now and
  `rest` pools, see M1-33's carry from M1-18a.
- Carried from M1-18c:
  - the armour panel reads `PartyView.PreviewMove`: the refusal, and one
    warning per member the armour would strain. It is offered while
    `Inventory.ArmourChangeAllowed`, the run has not ended and no
    decision is pending; that query does not check the last two, but
    `PreviewMove` does;
  - on an exchange between two members, `Untrained` may mean the displaced
    piece on the other member, and the refusal does not say so: the panel
    must say which piece and which member (`Armour.CanWear`);
  - the panel says that the next step, drink or fight ends the chance.
    The refusal text of `RestOnly`, "Only at a rest" (in
    `content/strings/en.json`), may need to say that the chance ends with
    the next tick or fight;
  - for Equip now, Take's auto-equip and `RestOnly`, see M1-33's carry
    from M1-18c.
- Carried from M1-19a: the creation screen shows the class's suggested
  array and does not offer to rearrange it (character stat model 5.1
  lets a player). M1-19's scope is the "default ability array", and the
  lead decided on 2026-12-24, under the owner's delegation, that M1 does
  not offer rearranging. The class record accepts any arrangement of the
  spread as its suggested array, and M1-19b does not tie a hero's array to
  the suggested one (`HeroCreation.Problems` accepts any arrangement). The
  rearranging is
  [M2-09's](m2-full-run.md#m2-09-starting-kits-for-every-class).
- Carried from M1-19b: the creation screen reads `HeroCreation.Defaults`,
  `Problems` and `Ladder`; it needs display strings for the skills and for
  the complexity word, the note that Lore has no use yet, and the hero's
  name, if it is to have one.
- Carried from M1-19c: the creation screen builds the gear strip of SK 4.6
  for the Vanguard (SK 10's M1 row) from `RunStart.Preview`. It needs
  display strings for the role word, the hand-off line and the words for
  potions, coin and supply; no text writes a number as a literal (SK
  4.2). Which of its numbers the M1 card shows is a question for this
  step. The spec's default is SK 4.6's run-1 strip: silhouette, role
  word, AC and the hand-off line, the rest on inspect. M1 has no
  `uiMemory`.
- Carried from M1-21a: the level-up cards show a talent's `<id>.name`
  and `<id>.text`, and a subclass's `<id>.name` and `<id>.preview` with
  the name and text of each of its features. All of them ship
  (`content/strings/en.json`), and Drive Through's and Practised Hand's
  texts are the longest, so `CardFit` measures them.
- Carried from M1-21f: the level-up cards read `LevelUps.Card`: for each
  pick the HP, the Recovery and the pools it changes, a use a turn
  included (Drive Through's, Practised Hand's), and the overflow past 540.
  Several levels are several decisions, one after the other. The line of
  the Forecourt Top-up reads the event `AntechamberCatchUp`, a name that
  no player sees. A hero that had 540 already is as a rule level 3 by
  then: the event comes with its `Overflow`, but no question and so no
  `LevelUps.Card`. The line is shown then too, without a card (RS 9.4:
  the overflow on a full clear is shown). For the experience line of the
  loot summary, see M1-33's carry from M1-21f.

**Done when:**
- [ ] The developer who did not build this step creates a hero, plays
  floor 1 to death and to victory, and starts again, on Windows and
  Linux, using only the game's own screens (noted in the issue).
- [ ] `CardFit` passes at 150% text scale, including the Forecourt
  Top-up line and the two-card level-up sequence.
- [ ] The loot summary shows the experience paid and its level adjustment,
  from `ExperienceGained` (test; ENM 16; carried from M1-21f. M1-33 may
  meet it).
- [ ] Death and victory each remove `run.save` and the floor static
  file; Begin starts a fresh seed (test).
- [ ] A crash injected after the result record is written and before the
  files are removed reloads to the run record, never to a live run
  (test).
- [ ] The signature cache can be looted after `BossDefeated` and before
  Descend (scenario test).

---

## Phase I: Proof

### M1-38 Simulator skeleton

**Goal:** The balance simulator plays floor 1 headless and reports.

**Implements:** MAIN 7; SV 6.1, 6.3; SV-21, SV-23; DH 21.1, 21.5;
VG 11; AB 14.6.

**Depends on:** M1-37.

**Delivers:** `Sim` console app with the S instrument on floor 1;
reports with declared result classes; DH 21.5 rows except those that
need a camp, companions or a party; the VG 11 rows; measurements of
floor time, stage times, retry correlation and fsync latency. The bot
descends once the boss is dead and its cache looted; outcomes are
"cleared" (no placed group has a living member at Descend) and "left
early"; win rate = Descend from floor 1 (D-08).
- Carried from M1-17a: AR 17.1 rule 14's simulator half, a trigger rate
  of zero for an armour verb or an armour or shield property reported as a
  failure (AR 17.3; see the
  [README AR 17.1 table](README.md#ar-171-on-the-m1-data)).
- Carried from M1-17c: the "Strained frequency: Rare" report (AR 17.3).
- Carried from M1-17d-2: the "Bash use rate: Low but non-zero" report
  (AR 17.3).
- Carried from M1-20c: the rate at which Bar the Way stops a foe and the
  rate of reroutes around it (VG 7.4, 11), read from `MovementStopped`
  and from M1-23's planner.
- Carried from M1-20f (VG 11, 13.3): the signature share per kit counts a
  Momentum cash-in (`MomentumCashedIn`) as a signature event, and the
  share of Momentums that are cashed in (`MomentumCashedIn` over
  `MomentumGained`) is compared with the 55% that the scorer's term
  assumes.
- Carried from M1-21c: the bot answers `DecisionKind.OnHitTalent` too; a
  fight waits for it. Option 0 is always there. With Drive Through
  (M1-21d) the options are other ones; the frame's `Candidate` names the
  talent.
- Carried from M1-21e: the bot answers option 3 of the step-7 question,
  take with Practised Hand. For the Weaponmaster the signature share
  counts such a take, told by `TurnAllowanceSpent` with
  `pool.practised_hand` (VG 11: Momentum and it compete for one hit at
  level 3).
- Carried from M1-21f: the bot answers `DecisionKind.LevelUp`, which
  comes out of combat, once for each level; the recommended pick is in
  `LevelUps.Card`. `AntechamberCatchUpRate` counts the event
  `AntechamberCatchUp` with `From` below `To`: the event also comes for a
  hero that had 540 already. The report column `levelUpHp` (DH 21.5) sums
  `LevelGained.HpGained`, which no `HealApplied` tells.

**Done when:**
- [ ] `Floor1BossSustain` passes (BUILD).
- [ ] `AntechamberCatchUpRate` (Vanguard; bypass and full clear) and F1
  `BossDeathShare` are printed as reports (D-03).
- [ ] The F1 smoke run completes on CI.
- [ ] The four measurements are filed as a report against SV 8.7.
- [ ] The rates per fight of Bar the Way's stop and of reroutes around
  it are printed beside the VG 11 rows (VG 7.4; carried from M1-20c).
- [ ] The signature share per kit counts Momentum cash-ins, and the share
  of Momentums cashed in is printed (VG 11; carried from M1-20f).

### M1-39 Golden seeds and release set

**Goal:** Floor-1 generation is frozen by recorded fixtures and a
release seed set.

**Implements:** SV 4.11, 5.6; SV-18.

**Depends on:** M1-38; every SV 4.5 lock applied or its fallback adopted
(D-10, ruled 2026-12-09, open decisions ruling 6; the other locks by
their dated owners).

**Delivers:** 16 floor-1 golden fixtures and 4 replays chosen by set
cover; the F1 release set (2,000 runs per cap); the digest manifest.
- Carried from M1-16a, with M1-37 (owner ruling 10 of 2026-12-05): the
  release set ships the SRD 5.2.1 statement visibly, read from the same
  text `CreditsTests` checks.
- Carried from M1-21f: the replays below hold the answers to the
  level-ups (`AnswerDecisionCommand`), one for each level.

**Done when:**
- [ ] A digest change without a `genVersion` bump fails CI.
- [ ] Digests match on two OSs.
- [ ] Release set: `GenerationRetried` = 0; the LR4 rate is within the
  SV 5.6 budget, with the budget value used recorded in the issue.
- [ ] Of the 4 replays, one includes a bypass and the Forecourt
  level-up, and one a Top-up deferred to combat end (D-03).
- [ ] Runtime assert over the release set: every arena arrival has
  `antechamberCatchUpApplied` true and the hero at level 3 or higher.

### M1-40 CI tiers

**Goal:** Every M1 check runs in a defined CI tier within its time
budget.

**Implements:** SV 5.8; SV-28.

**Depends on:** M1-39.

**Delivers:** PR tier (≤ 10 min), main tier (≤ 30 min), minimal nightly
(cross-OS × 2, hostile environment, F1 pooled budgets,
`DevReleaseParity`); the PR digest gate.

**Done when:**
- [ ] Every row of the M1 sign-off checklist names the tier that runs
  it.
- [ ] The hostile-environment run (tr-TR culture, non-UTC timezone, 1 and
  N cores, invariant globalisation on and off) is green.
- [ ] One full nightly run is green.

### M1-END Sign-off and playtest

**Goal:** M1 meets its sign-off checklist and the slice answers "is the
loop fun?".

**Implements:** SV 7 "M1"; MAIN 8.

**Depends on:** M1-40.

Carried from M1-19c: the line "V21 (a)–(f)" below is read without the
clauses that later steps own: (b) recruit and (c) companion are M2-21's,
and (d)'s focus and `fallbackOnly` parts are M2-09's, each with a
Done-when box there. (d)'s on-hit half is built (M1-21a)
([table](README.md#v21-a-to-e-on-the-m1-data)).

**Done when** (SV 7 M1, condensed; the full list is in SV 7):
- [ ] Seeds: SV-1 frozen; streams registered; owner deliverables in or
  fallbacks adopted; GS0–GS17; AP1 and AP2; LR0–LR3 and LR4 rows;
  reproducibility key.
- [ ] Validators: V8 core; V9 partial; V11 skeleton; V12 static + chain;
  V13s (a)(c), V13g (g)(i) on F1, (m); V14 (a)(b)(d)(h)(j); V15 M1 rows;
  V16 stub; V17 subset (with the D-03 V17t row); V18 tests; V19s/g/t
  M1 rows (with `TopUpNoDraw`); V21 (a)–(f); V22 (m); V24 r1, r2, r6.
- [ ] Rulings D-03 and D-08 are in force as built: every arena arrival at
  level 3 or higher; victory on Descend; no boss card; the client has
  been told plainly of the RT-8 and BR-3 restaging.
- [ ] Content suites green; `Floor1BossSustain` green.
- [ ] Goldens recorded; release set clean; run save with `FloorStatic`
  and `GenInputs`; `SaveDigestMatch`.
- [ ] Simulator measurement report filed.
- [ ] CI PR, main and minimal nightly tiers green.
- [ ] The M1 playtest is held with at least one player who did not build
  the game. Its notes answer the two M1 questions ("is the loop fun?",
  "does the effects system hold?") and are filed in `docs/`.
- [ ] No REL, SW, HOLD or SHIP verdict is claimed (not M1).
