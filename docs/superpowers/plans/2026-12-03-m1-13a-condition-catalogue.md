# M1-13a M1 Condition Catalogue and Engine Hooks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship the ten M1 conditions as content, plus the engine states Incapacitated and Grappling. Each one behaves in play as CO 18 describes, through the M1-12 pipeline and clock.

**Architecture:**
- **This is the first of two plans for roadmap step M1-13** (owner ruling 2).
  - M1-13a (this plan): the catalogue, and the engine hooks the condition records need.
  - M1-13b, planned after this one merges: the per-step movement cost, Stand, push/pull/shift, collisions and drags.
- **Records live in `content/conditions/conditions.json`**, the first production file of the `ConditionsKind` content kind. Steeled, Unyielding and composure stay core definitions.
- **New record behaviour is written as flags and gated modifiers, not new `Denies` fields.** An implied record acts only through modifiers and flags (README "M1-12b notes for owners"). Incapacitated reaches a unit only by `implies`, so a flag is the only form that works.
- **Engine hooks sit where the existing pipeline and clock already decide:**
  - step 9's after-insert, for the Incapacitated sweep;
  - the turn-start step, for the capped tick batch;
  - the turn-end step, for Hidden's line-of-sight check;
  - the combat-start step 3, for the Surprised grant;
  - one new HP-gain path, for cures.
- **Versions:** rules version 6. No save-version change: no state shape changes in M1-13a.

**Tech Stack:**
- C# 12 / .NET 8;
- the M1-04 content framework;
- the M1-07 effects and triggers;
- the M1-11 abilities, `Sight.CanSee` and areas;
- the M1-12 condition clock, pipeline, guards and relations;
- xUnit.

**Spec:** [`docs/roadmap/m1-vertical-slice.md`, M1-13](../../roadmap/m1-vertical-slice.md#m1-13-m1-conditions-and-forced-movement), the condition half. It implements:
- **CO 6.8** (tick batch), **8** (cures, end events), **12.1** (tag registry), **16** (budget), **17.1** (record data), **18.1–18.9** (the M1 catalogue), **19** (the M1 relation rows), **20.1** (validators on M1 data) and **20.2** (tick batch, per-fight cap, composure). Source: `docs/superpowers/specs/2026-11-16-conditions-design.md`.
- **The [M1-10 rulings record](../specs/2026-11-27-m1-10-rulings-design.md)**: section 5 step 3 (Surprise) and the section 6.3 Surprised test.
- **Carried items:**
  - the "M1-12a notes for owners" and "M1-12b notes for owners" in `docs/roadmap/README.md`;
  - plan M1-12a (staged-only-Calcifying check, tick-batch early stop);
  - plan M1-12b (the ability `effects` object form, ability properties);
  - the M1-12b parked gap "the pending Steeled reaches an `onApply` aimed at the source unit".

## Owner rulings for this step (2026-12-03)

1. **D-09: a collision deals a flat 2 bludgeoning in M1**, with no roll, as one named constant. The base band 2/3/3 by pusher level, with its L5+ boundaries, arrives in M2. The README D-09 row is corrected: 2/3/3 is the base band for non-verb pushes (ROOM 3.4/11.1, VG 10.1), not "the Wrecker's". This is built in M1-13b; M1-13a records it.
2. **M1-13 is two plans and two PRs.** M1-13a covers the catalogue and engine hooks, rules version 6. M1-13b covers movement cost, Stand, forced movement and drags, rules version 7 and save version 11.
3. **"Display" means a query plus names.**
   - A core held-conditions query gives the ring shape for Steeled, Unyielding and composure, plus approved name strings for every M1 id.
   - The `display`, `ai` and `controlRank` keys stay reserved.
   - The CO 20.1 clause "lacks AI, `controlRank` or display data, or a boss lacks `resolveThreshold`" is a named deferral to M1-23 (AI, `controlRank`), M1-24 (`resolveThreshold`) and M1-25 (display).
4. **Hidden is whole-unit for now.**
   - **The instance:** a single Hidden instance hides the unit from every enemy.
   - **It ends** when the unit resolves a harmful use, when it becomes Incapacitated, or at its turn end with an enemy within 3 squares that can see it.
   - **While it holds:** single-target abilities from enemies are refused, and its attacks have advantage.
   - **Later:** M1-35 decides the per-observer model and may replace the instance.

## Global Constraints

- **CO 18.1:** M1 content uses "no `saveEnds`, `charges`, `decay` or `staged` duration" and no cancel/override/transform/suppress relations. Fixtures may (they are test-only and loaded through the real loader).
- **CO 6.8 (the tick batch):**
  - "At turn start, harmful ticks resolve one at a time in `seq` order, each through the ladder, temporary hit points and `damageType` ends. The results are summed."
  - "If the sum exceeds the cap (a quarter of the unit's maximum hit points, minimum the largest single tick), the later ticks in `seq` order are reduced first."
  - "The batch is **one damage event** (9.3)." Ticks never pay riders.
- **CO 18 records**, verbatim essentials:
  - **Stunned** "implies Incapacitated; automatically fails Reflex saves; attacks against it have advantage", `turns:1`, downgrade Dazed.
  - **Incapacitated** "no action, bonus action or reaction; own movement 0; forced movement still moves it. Ends its concentration, its Hidden, the grapples it holds" ("derived flag only", "Sources: `implies` only").
  - **Surprised** "no movement, action, bonus action or reaction until its first turn ends. Does **not** end concentration or Hidden. Counts as hard for exclusivity", "ends at the end of its first turn; grants Steeled".
  - **Dazed** "movement plus either its action or its bonus action; no reactions until the end of its next turn. `denies: oneOf`", `turns:1`.
  - **Prone** "adjacent attackers have advantage; attackers at 2+ squares have disadvantage; its own attacks have disadvantage", "trigger until it stands (self-ended, no cap)", combatOnly.
  - **Grappled** "speed 0; disadvantage on attacks against anyone but the holder", "combatOnly, sourceTied", ends on Escape, on the holder being incapacitated, downed, dead or releasing it, or on "separation by more than 1 square". Grappling is "linked to one Grappled unit" and "ends with the link".
  - **Bleeding** "at turn start, N untyped damage (ignores the ladder and layers)", "valued by band (illustrative 2/4/6). `worsen` only from limited or cooldown abilities", `turns:3`, "In M1, any hit point gain is the in-fight end".
  - **Frightened** "tied to one source, and only while that source is in line of sight: disadvantage on attacks and skill checks; cannot willingly move closer to the source", `turns:2`, combatOnly, sourceTied.
  - **Hidden** (owner ruling 4) and **Dodging** "attacks against it have disadvantage; advantage on Reflex saves", `untilSourceTurnStart` with itself as source, "ends on Incapacitated".
- **M1-10 record 5 step 3:** Surprise is granted "before initiative", its "messages are held and follow `CombatStarted`, and nothing later in combat start adds a hard condition".
- **CO 20.1:** every bullet must end up as one of three things on the M1 data: a load refusal, a passing check, or a named deferral (owner ruling 3).
- **Determinism:** the DUN001–DUN012 analyzers stay green. That means:
  - no floats, `System.Random` or clocks;
  - no Dictionary/HashSet enumeration;
  - sorts only with `[TotalComparer]`;
  - `IntMath` for signed `/` and `%`.

  Walks over instances are over `s.Effects` in seq order.
- **Out of scope:**
  - **M1-13b:** per-step movement cost (crawl, Rough), `MovementGranted`, Stand and the stand gap, the `crawling` flag, forced movement, collisions, drags, stop-short.
  - **M1-14:** the grapple, Escape, Release, Hide, Search, Dodge, Frighten, Rally and Shove actions; dropping prone; opportunity attacks; Frightened's repeat set; raising `grappleEscaped`.
  - **M1-16, M1-20 and M1-22:** verb rules and `techniquePush`; real sources (the claw, skull-crack, Techniques).
  - **M1-23, M1-24 and M1-25:** `ai`, `controlRank`, `resolveThreshold` and `display`.
  - **M1-35:** who is surprised, and per-observer Hidden.
  - **M2 or Later:** Asleep → Surprised, concentration casters, Rough tiles.

## Plan-level calls (mine, flagged for review)

1. **Vocabularies.**
   - **The CO 12.1 tag registry**, as a code table: `mind, fear, sleep, restraint, sight, sound, goad, prone, petrify, poison, bleed, disease, agency, morale, dot, awareness, lingering, wet`, plus `engineState`. The loader refuses an unknown tag.
   - **The CO 8 cure vocabulary:** `heal, treat, rally, escape, stand, shakeOff, damage, tonic, cleanse, bossShed`, plus `damageType:<type>` for a known type. An unknown cure is refused.
   - **New flags** (`Flags.Core`): `incapacitated`, `noReaction`, `noOwnMovement`, `autoFail.reflex`, `autoFail.fortitude`, `autoFail.will`.
   - **New rule events, registered but not raised in M1-13a:** `unitStood` (M1-13b raises it) and `grappleEscaped` (M1-14 raises it).
   - **End reasons:** append `Cured` and `Separated`.
2. **The untyped tick.** `TickSpec(DamageType? DamageType)` is written `"tick": {"untyped": true}`, and `DamagePart` gains an untyped form that `Damage.Resolve` sends past the ladder (step `Normal`). The out-of-combat 1-HP floor still applies.
3. **The modifier `when` gate.** A condition modifier may carry `"when"`, from the closed set `adjacent`, `notAdjacent`, `targetIsNotSource`, `sourceInSight`.
   - It applies only to roll-mode modifiers.
   - `Effects.RollModeOf` gains an overload whose sources carry their own other party: `IEnumerable<(UnitId Unit, string Target, UnitId? Other)>`. An attack passes `(attacker, attackRoll, defender)` and `(defender, attacksAgainst, attacker)`; saves and skill checks pass `Other = null`. `adjacent`, `notAdjacent` and `targetIsNotSource` fail closed (the modifier does not apply) when `Other` is null.
   - Gated modifiers are read per instance, with that instance's source. The internal walk behind `Effects.Held` yields `(definition, instance)`, and an implied record uses its implier's instance. `when` is refused on a plain effect in `effects.json`.
   - Each gate is evaluated against the holder, the other party and the instance's source:
     - `adjacent` means Chebyshev distance 1 between the holder and the other party;
     - `targetIsNotSource` means the other party is not the instance's source;
     - `sourceInSight` means `Sight.CanSee` from the holder to the source; a gone source fails it.
   - `Contests` passes each pair's other party as above.
4. **The `onApply.linked` relation flag.** The applied instance's `SustainedBy` is set to the parent's seq, so it ends with the parent through the existing cascade.
   - A linked `onApply` must apply a beneficial record that has no duration terms.
   - Its parent must be `noRefresh`.
5. **Denial readers.**
   - **`noReaction`:** `Reactions.Legal` refuses a reaction while the flag is set.
   - **`noOwnMovement`:** `Engine.CheckMove` refuses an own move with a new `CommandError.MovementDenied`, appended last. This applies in and out of combat. It is checked after `NotYourTurn` and before `NoMovementLeft`.
   - **`autoFail.<save>`:** a save against that defence fails without a draw, wherever saves are made:
     - an ability save in `Resolution.ResolveTarget` skips the d20 and the own-save reaction window, and goes straight to `Land`;
     - a repeat save in the clock skips its d20 too;
     - the preview shows a save chance of 0.

     The new event `SaveAutoFailed(UnitId Unit, Save Save)` replaces `SaveRolled` for that save. `CheckResult`, `SaveRolled` and `AbilityFrame` keep their shapes.
   - **Frightened:** an own step that lowers the Chebyshev distance to the source of a held Frightened, while the holder can see that source, is refused with `CommandError.MovingTowardFear` (appended). It is checked after `MovementDenied`.
   - **Load rules:**
     - a record that implies `cond.incapacitated` must itself deny the action and the bonus;
     - a record named by any `implies` may not be applied by an ability, a trigger or a relation.
   - The README note "Movement is not denied" is updated.
6. **Incapacitated on gain.** In step 9's after-insert, before `onApply`: if the target held no instance implying a record with the `incapacitated` flag before the insert, and holds one after, end these in seq order with reason `Ended`:
   - the target's `cond.hidden` and `cond.dodging`;
   - every `cond.grappled` whose source is the target (Grappling then follows through the link).

   A refresh is not a gain.
7. **The grapple link.**
   - **Grappled** is `noRefresh`. It carries the relation `onApply {apply: cond.grappling, to: source, linked: true}`.
   - **Separation:** after any `UnitMoved`, a Grappled whose holder and source are more than 1 square apart (Chebyshev) ends with `Separated`.
   - **`cond.grappling`** may be named only in Grappled's `onApply`; this is a load rule.
   - **The parked M1-12b gap:** an `onApply` whose recipient is not the target no longer inherits `PendingSteeled`.
8. **The ability `effects` object form.**
   - Each entry is either `"id"` or `{"condition": id, "value"?: n, "duration"?: [...], "worsen"?: n}`. `AbilityDefinition.Effects` becomes `ImmutableArray<AbilityEffect>`; this changes canonical bytes and regenerates `ContentHashes.g.cs`.
   - **Validation:** overrides are checked against the band for the side they target. `worsen` is refused on an ability that is not limited (CO 20.1). An ability whose effects apply both `cond.grappled` and `cond.prone` must be limited (CO 18.4, "on cooldown" until M1-23).
   - **Harmful use:** a use is harmful when its own events show an attack roll or a save (rolled or auto-failed) against a unit of another faction, or a harmful condition applied to one. It is decided from the use's events, not from a state.
9. **Hidden.**
   - After `AbilityResolved`, a harmful use ends the user's Hidden with reason `Ended`. This runs in `Resolution.Targets`, so the resumed ask-me path is covered too.
   - **Turn-end item 4** (after trigger caps): Hidden ends when an enemy within 3 squares (Chebyshev) can see the holder.
   - **Targeting:** `AbilityUse` refuses an enemy's single-target use against a Hidden unit with `CommandError.TargetHidden` (appended). Areas still hit it.
   - **Advantage:** Hidden's attacks have advantage. This is an unconditional `attackRoll` modifier, since Hidden is whole-unit.
   - Hidden has no duration terms. It is engine-ended, so `ConditionsKind` must accept a beneficial record with none.
10. **The tick batch.**
    - **One `Harm.Deal` per unit per batch**, given a multi-part roll with one part per tick in seq order. `Damage.Resolve` gains `long? cap`.
    - **The cap** is `max(FloorDiv(maxHp, 4), largest post-ladder single tick)`. When the total exceeds it, the parts are reduced from the last backwards.
    - **One `DamageDealt` per batch.** This is how M1 reads "one concentration event"; no `damageTaken` rule event is added.
    - **The early stop** becomes "skip the batch if the run ended or the unit is gone".
11. **Cures.**
    - `Cures.Apply(rules, s, unit, cureId)` ends the unit's instances whose `cures` list that id, in seq order, with reason `Cured`.
    - `Healing.Gain(rules, s, unit, amount) -> (HealResult, GameState)` (new, in `src/Core/Combat/Healing.cs`) calls `HitPoints.Heal`. When `Healed > 0` it then calls `Cures.Apply(..., "heal")`. "Gain" means Healed > 0: an overheal gains nothing.
    - No production caller exists in M1-13a. The roadmap entries for M1-18, M1-20 and M1-21 gain a note: route every HP gain through `Healing.Gain` (level-up Δ included).
12. **The Surprised grant.**
    - **The new entry points:** `Turns.BeginCombat(rules, s, ImmutableArray<UnitId> surprised = default)` and `CombatStartView(..., surprised)` take the same set.
    - **Step 3**, `Conditions.Surprise`, runs between `Conditions.CombatStart` and `FightReady`. It takes each unit in ascending id order, deduplicated, skipping any not present:
      - if `Guards.HoldsControl`, it emits `ConditionResisted(cond.surprised, unit, unit, AlreadyControlled)`;
      - otherwise it inserts `cond.surprised` through `Entry: EngineGrant`, with the unit itself as source.
    - **Events:** they are held and sorted with step 2's. `Conditions.SortHeld` gains `ConditionResisted`, keyed by `(Holder, the next effect seq at emission)`, so a resist sorts where its grant would have. The held order is by holder, then seq.
    - **Callers** pass `default` until M1-35.
    - **The record:** harmful, hard, `engineState`, `turns:1`, `combatOnly`, `combatStartEnds`, `denies {action, bonus}`, flags `noReaction` and `noOwnMovement`.
13. **The content file.** `content/conditions/conditions.json` holds 11 records: `cond.stunned`, `cond.dazed`, `cond.prone`, `cond.grappled`, `cond.frightened`, `cond.hidden`, `cond.dodging`, `cond.bleeding`, `cond.surprised`, `cond.incapacitated` and `cond.grappling`. Steeled and Unyielding stay core definitions.
    - **Incapacitated:** harmful, hard, `engineState`, a nominal `turns:1`, flags `incapacitated`, `noReaction` and `noOwnMovement` as flag modifiers.
    - **Grappling:** beneficial, `combatOnly`, no tier, no tags, no duration terms. It never carries `engineState`, which would make every grappler count as hard-controlled and grant Steeled on every grapple end.
    - **Bleeding:** `valueCap 6`.
    - **Frightened's** in-fight end is `sourceTied` plus the `rally` cure. Rally is M1-14; the record loads now.
    - **Prone's** duration is `trigger {event: unitStood}`.
    - **Grappled's** duration is `trigger {event: grappleEscaped}`, with the cure `escape`.
14. **CO 20.1 on M1 data.**
    - **A table in the README** maps every bullet to an existing load refusal, a new check, or a named deferral.
    - **New production-content checks** (`content.CO201.*` in `content/registry/checks.json`; fixtures exempt, so they run on `content/` only):
      - tags and cures in their registries;
      - `staged` only on `cond.calcifying`;
      - no save-ends save that the record auto-fails;
      - a harmful record lasting more than 1 turn needs an in-fight end: a cure, a `trigger` term, `sourceTied` or a repeat save;
      - the budget: at most 32 distinct families across M1 and M2. The count excludes an explicit list of engine states: `cond.incapacitated`, `cond.grappling`, `cond.unyielding`, `cond.composed`. It counts Surprised (an M1 condition in CO 18.1) and core Steeled;
      - the CO 18.1 M1-wave limits.
15. **The display query (owner ruling 3).**
    - `Queries.HeldConditions(rules, s, unit) -> ImmutableArray<HeldConditionView>`, where `HeldConditionView(long Seq, string ConditionId, int Value, EffectSource Source, ConditionShape Shape)` and `enum ConditionShape { Square, Round, Diamond, Ring }`.
    - **Shapes** (CO 15.1): `Ring` for Steeled, Unyielding and composure; `Square` for harmful; `Round` for beneficial. Implied records are not listed.
    - **Names:** a name string for every condition id, core ones included, in `content/strings/en.json` under `cond.<id>.name`, using the approved names from `content/naming/name_list.json`. A content check enforces it.
16. **Versions.** Rules version 6 in Task 1, the first task that changes behaviour. Doc line: "M1 conditions as content; flags for incapacitation and denials; the capped tick batch; the Surprised grant". No save-version change.

## Review Focus

1. **A Stun on a Hidden, Dodging grappler** ends Hidden, Dodging and the held grapple, with Grappling following through the link. A Stun on a Surprised unit is resisted `AlreadyControlled` (Tasks 3 and 9).
2. **A lethal tick batch** gives exactly one `DamageDealt` and one `UnitDied`, and the rest of the turn-start step is skipped. A batch of ticks that are all suppressed deals nothing (Task 6).
3. **Gates at their boundaries:**
   - Prone's advantage at distance 1 and disadvantage at distance 2;
   - Frightened's penalty switching off when the source is out of sight;
   - Grappled's disadvantage against a non-holder only (Task 2).
4. **A Grappled pair separated by a move** ends `Separated`, and Grappling ends too. When a grappler is killed by damage, Grappled ends `SourceGone` and Grappling goes with its holder (Task 3).
5. **An empty surprised set** leaves every existing combat-start golden and replay digest unchanged (Task 8).

---

### Task 1: Vocabularies, flags, rule events and end reasons; rules version 6

**Files:**
- Modify: `src/Core/Effects/Registries.cs` (flags, rule events), `src/Core/Conditions/ConditionsKind.cs` (tag and cure checks), `src/Core/Conditions/ConditionState.cs` (`Cured`, `Separated`), `src/Core/Run/Versions.cs` (`RulesVersion.Current` = 6)
- Modify tests: `RunConfigTests` (rules 6), `EffectsKindTests` (rule-event list, flags), `ConditionFixtures.cs` (only if a fixture uses an unregistered tag or cure), `ConditionRecordTests` (the canonical-digest test's tags `x`/`y` become registered tags such as `mind`/`fear`; re-pin the digest)
- Test: `tests/Core.Tests/ConditionVocabularyTests.cs`

**Interfaces:**
- `Conditions.Tags` (the registry, ordinal); `Conditions.CureIds`; `Flags.Core` gains the six flags of plan call 1. The rule events are `RuleEvent.Of<UnitStood>("unitStood", e => e.Unit)` and `RuleEvent.Of<GrappleEscaped>("grappleEscaped", e => e.Unit)`, so the subject is the unit that stood or escaped. Their game events are `UnitStood(UnitId Unit)` and `GrappleEscaped(UnitId Unit, UnitId Grappler)` in `Events.cs`; M1-13b and M1-14 raise them.

- [ ] **Step 1: Write the failing tests:**
  - `An_unknown_tag_is_refused` and `An_unknown_cure_is_refused`, each at its exact path;
  - `damageType_cures_name_a_known_type`;
  - `Every_fixture_still_loads`;
  - `The_new_flags_and_rule_events_are_registered` (ordinal order);
  - `Cured_and_Separated_round_trip_by_name`;
  - `A_GrappleEscaped_for_the_escaper_ends_its_Grappled_fixture`: queue the event directly. It ends the escaper's instance, not the grappler's.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter ConditionVocabularyTests`. Expected: fail.
- [ ] **Step 3: Implement** plan calls 1 and 16.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13a: tag and cure vocabularies, incapacitation flags, new rule events and end reasons; rules version 6`.

### Task 2: Record shapes and gated roll modes

**Files:**
- Modify: `src/Core/Conditions/ConditionDefinition.cs` (`TickSpec`, modifier `When`, `Relation.OnApply.Linked`), `ConditionsKind.cs`, `src/Core/Effects/EffectsKind.cs` (refuse `when` on a plain effect), `src/Core/Effects/Effects.cs` (`RollModeOf` with the other party), `src/Core/Stats/Contests.cs`, `src/Core/Damage/DamageFunction.cs` and `DamageTypes.cs` (untyped part), `src/Core/Conditions/Pipeline.cs` (linked `onApply` sets `SustainedBy`)
- Modify tests: `ConditionRecordTests` (re-pin the canonical digest)
- Test: `tests/Core.Tests/ConditionGateTests.cs`

**Interfaces:**
- `enum ModifierWhen { Adjacent, NotAdjacent, TargetIsNotSource, SourceInSight }`.
- `Effects.RollModeOf(RulesContext, GameState, IEnumerable<(UnitId Unit, string Target, UnitId? Other)> sources)` (plan call 3).
- `TickSpec(DamageType? DamageType)`.

- [ ] **Step 1: Write the failing tests.** Use inline fixture records:
  - Prone-like:
    - `An_adjacent_attacker_has_advantage_and_one_at_2_has_disadvantage` (Review Focus 3);
    - `Its_own_attacks_have_disadvantage`.
  - Grappled-like:
    - `Grappled_attacks_against_the_holder_are_normal_and_against_another_have_disadvantage`.
  - Frightened-like:
    - `Frightened_penalty_applies_only_while_the_source_is_in_sight`, using a wall between the units and a gone source;
    - `when_on_a_non_roll_mode_modifier_is_refused`, and `when_on_a_plain_effect_is_refused`;
    - `An_adjacent_gate_fails_closed_on_a_save`.
  - Untyped tick:
    - `An_untyped_tick_ignores_immunity`;
    - `untyped_and_damageType_together_are_refused`.
  - Linked `onApply`:
    - `A_linked_onApply_ends_with_its_parent`;
    - `A_linked_onApply_needs_a_beneficial_termless_record_and_a_noRefresh_parent`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter ConditionGateTests`. Expected: build fails.
- [ ] **Step 3: Implement** plan calls 2, 3 and 4.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass, and existing attack goldens are unchanged.
- [ ] **Step 5: Commit** `M1-13a: untyped ticks, gated roll modes and linked onApply`.

### Task 3: Denial readers, the Incapacitated sweep and the grapple link

**Files:**
- Modify: `src/Core/Abilities/Reactions.cs`, `src/Core/Engine/Engine.cs` (`CheckMove`, `CommandError.MovementDenied`, `MovingTowardFear`), `src/Core/Stats/Contests.cs`, `src/Core/Abilities/Resolution.cs`, `src/Core/Abilities/Preview.cs`, `src/Core/Conditions/Clock.cs` and `src/Core/Engine/Events.cs` (auto-fail and `SaveAutoFailed`), `src/Core/Conditions/Pipeline.cs` (Incapacitated sweep in after-insert; the `PendingSteeled` recipient fix), `src/Core/Combat/` (separation check after `UnitMoved`), `src/Core/Effects/RulesContext.cs` (load rules from plan calls 5 and 7)
- Test: `tests/Core.Tests/IncapacitationTests.cs`, `tests/Core.Tests/GrappleLinkTests.cs`

**Interfaces:**
- `CommandError.MovementDenied` and `CommandError.MovingTowardFear`, appended.
- `ConditionEndReason.Separated` (from Task 1).

- [ ] **Step 1: Write the failing tests.** Use fixtures shaped like the M1 records:
  - **Denials:**
    - `noReaction_skips_the_unit_in_a_reaction_window`;
    - `noOwnMovement_refuses_a_move_MovementDenied_in_and_out_of_combat`;
    - `An_ability_reflex_save_auto_fails_without_a_draw`: through a real save ability, the `combat` stream position is unchanged, `SaveAutoFailed` is emitted, no own-save reaction window opens, and the effects land;
    - `The_preview_shows_no_chance_to_save_an_auto_failed_save`;
    - `A_step_closer_to_a_seen_fear_source_is_refused_and_away_or_unseen_is_allowed`.
  - **The Incapacitated sweep (Review Focus 1):**
    - `A_stun_ends_Hidden_Dodging_and_the_held_grapple_in_seq_order`: the events are `[ConditionApplied(stun), ConditionEnded(hidden, Ended), ConditionEnded(dodging, Ended), ConditionEnded(grappled, Ended), ConditionEnded(grappling, …)]`;
    - `A_refreshed_stun_is_not_a_gain`;
    - `Surprised_does_not_end_Hidden`.
  - **The grapple link (Review Focus 4):**
    - `Grappled_puts_Grappling_on_the_source_linked`;
    - `A_move_that_separates_the_pair_ends_Separated_and_Grappling_follows`;
    - `A_grappler_killed_ends_Grappled_sourceGone`: the victim's Grappled ends `SourceGone`, and Grappling goes with its dead holder under `UnitDied`, with no `ConditionEnded` (`Harm.Remove`).
  - **Load rules:**
    - `A_record_implying_incapacitated_must_deny_action_and_bonus`;
    - `An_implied_only_record_cannot_be_applied_by_an_ability_or_trigger`;
    - `cond_grappling_may_be_named_only_by_Grappleds_onApply`.
  - **The `PendingSteeled` fix:** `An_onApply_to_the_source_does_not_inherit_the_targets_pending_Steeled`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "IncapacitationTests|GrappleLinkTests"`. Expected: fail.
- [ ] **Step 3: Implement** plan calls 5, 6 and 7, and update the README note "Movement is not denied".
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13a: denial flags, the Incapacitated sweep and the grapple link`.

### Task 4: The ability effects object form and harmful uses

**Files:**
- Modify: `src/Core/Abilities/AbilityDefinition.cs` (`AbilityEffect`), the abilities content kind loader, `src/Core/Abilities/Resolution.cs` (`Land` and `Saved` pass `Value`, `Duration` and `Worsen`; `IsHarmful`), `src/Core/Effects/RulesContext.cs` (validators), `ContentHashes.g.cs` (regenerated)
- Modify tests: ability fixtures and tests that build `AbilityDefinition` directly
- Test: `tests/Core.Tests/AbilityEffectFormTests.cs`

**Interfaces:**
- `sealed record AbilityEffect(string Id, int? Value, ImmutableArray<DurationTerm>? Duration, int Worsen) : ICanonical`. A plain string `"id"` loads as `AbilityEffect(id, null, null, 0)`.
- `private static bool Resolution.IsHarmful(RulesContext, GameState before, UnitId user, ImmutableArray<GameEvent> useEvents)`. A use is harmful when its events include an `AttackRolled`, `SaveRolled` or `SaveAutoFailed` against a unit of another faction, or a `ConditionApplied` of a harmful record on such a unit.

- [ ] **Step 1: Write the failing tests:**
  - `A_string_entry_loads_as_before`. Existing ability goldens and digests are unchanged when the content is all strings, apart from the regenerated hashes.
  - `An_object_entry_sets_value_and_duration`: a Bleeding-like valued fixture lands at value 4.
  - `An_override_outside_the_band_is_refused`.
  - `worsen_on_an_at_will_is_refused`. `worsen_on_a_limited_ability_raises_the_value_to_the_cap`.
  - `An_ability_applying_grappled_and_prone_must_be_limited`.
  - `A_harmful_use_is_harmful_and_a_buff_on_an_ally_is_not`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter AbilityEffectFormTests`. Expected: build fails.
- [ ] **Step 3: Implement** plan call 8. Then run `dotnet run --project src/Sim -- content-hashes` and commit the regenerated file.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13a: the ability effects object form, worsen and harmful uses`.

### Task 5: Hidden

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs` (the end after `AbilityResolved`), `src/Core/Abilities/AbilityUse.cs` (`TargetHidden`, checked after `NoLineOfSight`), `src/Core/Engine/Engine.cs` (`CommandError.TargetHidden`), `content/naming/greyed_reasons.json` and `content/strings/en.json` (its greyed reason `ab.greyed.TargetHidden`), `ContentHashes.g.cs` (regenerated), `tests/Core.Tests/UseAbilityTests.cs` (`Codes` gains `TargetHidden` after `NoLineOfSight`), `src/Core/Conditions/Clock.cs` (turn-end item 4 sight check), `ConditionsKind.cs` (a beneficial record may have no terms)
- Test: `tests/Core.Tests/HiddenTests.cs`

- [ ] **Step 1: Write the failing tests.** Use an inline record shaped like `cond.hidden`:
  - `A_harmful_use_ends_the_users_Hidden_after_it_resolves`: the hit lands with advantage, then `ConditionEnded(hidden, Ended)` follows `AbilityResolved`;
  - `A_harmless_use_keeps_Hidden`;
  - `An_enemy_single_target_use_against_a_Hidden_unit_is_refused_TargetHidden`;
  - `An_area_still_hits_it`;
  - `An_ally_may_target_it`;
  - `Ending_the_turn_within_3_of_a_seeing_enemy_ends_Hidden`;
  - `At_4_squares_or_behind_a_wall_it_stays`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter HiddenTests`. Expected: fail.
- [ ] **Step 3: Implement** plan call 9.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13a: Hidden's ends and targeting`.

### Task 6: The tick batch

**Files:**
- Modify: `src/Core/Conditions/Clock.cs` (turn-start item 3; fix the stale item-5 "Regenerating" comment), `src/Core/Damage/DamageFunction.cs` (`cap`), `src/Core/Combat/Harm.cs` (`cap`)
- Modify tests: `ClockTests` tick goldens that relied on one `DamageDealt` per tick (re-pin; say which in the report)
- Test: `tests/Core.Tests/TickBatchTests.cs`

**Interfaces:**
- `Damage.Resolve(..., bool tick = false, long? cap = null)`
- `Harm.Deal(..., bool tick = false, long? cap = null)`

- [ ] **Step 1: Write the failing tests:**
  - `Ticks_resolve_in_seq_order_as_one_damage_event`: one `DamageDealt` per batch, and the total is the sum.
  - `The_cap_reduces_later_ticks_first`: max HP 20 (cap 5), ticks 4 then 4. The parts dealt are 4 and 1; the total is 5.
  - `The_cap_is_at_least_the_largest_single_tick`: max HP 8, ticks 6 and 2. The total is 6.
  - `The_cap_reads_post_ladder_results`.
  - `An_untyped_tick_ignores_the_ladder_in_the_batch`.
  - `A_lethal_batch_kills_once_and_skips_the_rest_of_the_step` (Review Focus 2).
  - `Out_of_combat_the_capped_batch_still_floors_at_1`.
  - `A_suppressed_tick_is_neither_dealt_nor_counted_in_the_cap`.
  - `A_tick_batch_pays_no_rider_and_fires_no_hit_trigger`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter TickBatchTests`. Expected: fail.
- [ ] **Step 3: Implement** plan call 10.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13a: the tick batch is one capped damage event`.

### Task 7: Cures and HP gain

**Files:**
- Create: `src/Core/Combat/Healing.cs`, `src/Core/Conditions/Cures.cs`
- Modify: `docs/roadmap/m1-vertical-slice.md` (notes on M1-18, M1-20 and M1-21)
- Test: `tests/Core.Tests/CureTests.cs`

**Interfaces:**
- `Healing.Gain(RulesContext, GameState, UnitId, long amount) -> (HealResult Result, GameState Next)`
- `HealResult(HealOutcome Outcome, ImmutableArray<GameEvent> Events)`
- `Cures.Apply(RulesContext, GameState, UnitId, string cureId) -> (ImmutableArray<GameEvent>, GameState)`

- [ ] **Step 1: Write the failing tests:**
  - `Any_HP_gain_ends_heal_cured_instances_Cured`: a Bleeding-like fixture. No Steeled follows.
  - `A_heal_that_gains_nothing_leaves_them`: the unit is at full HP.
  - `Cures_Apply_ends_only_matching_instances_in_seq_order`.
  - `A_cure_on_a_hard_instance_grants_Steeled`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter CureTests`. Expected: fail.
- [ ] **Step 3: Implement** plan call 11.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13a: cures and the HP-gain path`.

### Task 8: The Surprised grant

**Files:**
- Modify: `src/Core/Combat/Turns.cs` (`BeginCombat`, `CombatStartView`, `BeforeInitiative`), `src/Core/Conditions/Conditions.cs` (`SurprisedId`, `Surprise`, `SortHeld`/`HeldOrder` accepting `ConditionResisted`), `src/Core/Engine/Engine.cs` (callers pass `default`), `src/Core/Abilities/Preview.cs` (doc update)
- Test: `tests/Core.Tests/SurpriseGrantTests.cs`

**Interfaces:**
- `Conditions.SurprisedId = "cond.surprised"`
- `internal static (ImmutableArray<HeldEntry> Held, GameState Next) Conditions.Surprise(RulesContext, GameState, ImmutableArray<UnitId>)` (final review: the keyed form, once `SurpriseHeld`; the unkeyed projection was unused and deleted)

- [ ] **Step 1: Write the failing tests.** Use a fixture record identical to plan call 12's:
  - `Surprised_is_granted_before_initiative_and_draws_nothing_extra`.
  - `Its_messages_are_held_and_follow_CombatStarted`: on one unit, the order is `[CombatStarted, its step-2 ends…, ConditionApplied(surprised), TurnStarted]`. Across units, the held messages are ordered by holder, then seq.
  - `Nothing_after_step_3_adds_a_hard_condition`. This includes a `combatStarted` trigger fixture through `ApplyOpener`. (M1-10 record 6.3, verbatim.)
  - `Surprised_denies_action_bonus_movement_and_reactions`.
  - `It_ends_at_its_first_turn_end_and_grants_Steeled`.
  - `It_never_costs_a_turn_start` (CO 20.2, per-fight cap).
  - `A_stun_on_a_Surprised_unit_is_resisted_AlreadyControlled`.
  - `A_unit_already_under_hard_control_is_resisted_and_not_granted`.
  - `The_opener_view_holds_Surprised`.
  - `An_opener_that_wins_ends_it_CombatEnd`.
  - `An_empty_set_changes_nothing`: existing combat-start goldens and replay digests are unchanged (Review Focus 5).
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter SurpriseGrantTests`. Expected: fail.
- [ ] **Step 3: Implement** plan call 12.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13a: the Surprised grant at combat-start step 3`.

### Task 9: The M1 condition catalogue, CO 20.1 checks and the display query

**Files:**
- Create: `content/conditions/conditions.json` (plan call 13), `src/Core/Conditions/Queries.cs` (or `HeldConditions` on an existing query class), CO 20.1 check code beside the existing content checks
- Modify: `content/strings/en.json` (names), `content/registry/checks.json` (new check rows), `docs/roadmap/README.md` (the CO 20.1 table: one row per bullet, naming its refusal, check or deferral), `ContentHashes.g.cs` (regenerated), and the Task 8 tests if they move from the fixture to the real `cond.surprised`
- Test: `tests/Core.Tests/CatalogueTests.cs`, `tests/Core.Tests/Co201CheckTests.cs`, `tests/Core.Tests/ConditionDisplayTests.cs`

**Interfaces:**
- `Queries.HeldConditions(RulesContext, GameState, UnitId) -> ImmutableArray<HeldConditionView>`
- `enum ConditionShape { Square, Round, Diamond, Ring }`

- [ ] **Step 1: Write the failing tests, on the real records:**
  - **Stunned:**
    - it denies the action and bonus;
    - Incapacitated is implied (`Has` is true, and no instance exists);
    - attacks against it have advantage;
    - Reflex saves auto-fail;
    - an Unyielding holder gets Dazed;
    - Steeled follows it;
    - a Steeled holder resists it, reason `Steeled`.
  - **Dazed:** `oneOf`, no reactions, and composure follows it on a party unit (CO 20.2, "party composure after Dazed").
  - **Prone, Grappled and Frightened:** their gates and ends on the real ids.
  - **Dodging:** disadvantage on attacks against it and advantage on Reflex. It ends at the holder's next turn start, and on a Stun.
  - **Bleeding:**
    - 3 turns of untyped ticks at its value;
    - a higher value refreshes;
    - `worsen` caps at 6;
    - `Healing.Gain` ends it `Cured`.
  - **Per-fight cap (CO 20.2):** losing 2 turn starts to Stunned grants Unyielding; Surprised does not count.
  - **CO 20.1:** each new `content.CO201.*` check has one failing fixture and passes on `content/`. `Every_CO_20_1_bullet_is_a_refusal_a_check_or_a_named_deferral` reads the README table.
  - **Display:**
    - `HeldConditions` lists the instances in seq order;
    - Steeled, Unyielding and composure are `Ring`;
    - implied records are not listed;
    - every condition id has a `cond.<id>.name` string.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "CatalogueTests|Co201CheckTests|ConditionDisplayTests"`. Expected: fail.
- [ ] **Step 3: Implement** plan calls 13, 14 and 15. Run `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles`, and commit the regenerated output.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13a: the M1 condition catalogue, CO 20.1 checks and the held-conditions query`.

### Task 10: Docs, roadmap and the client check

**Files:**
- Modify: `docs/roadmap/README.md` ("M1-13a notes for owners", which link to Task 9's CO 20.1 table; the D-09 row; the next-step line), `docs/roadmap/m1-vertical-slice.md` (the M1-13 boxes M1-13a closes; carried items on M1-14, M1-16, M1-20, M1-22, M1-23, M1-24, M1-25 and M1-35), `docs/effects-vocabulary.md` (flags, `when`, the effects object form, untyped ticks), `docs/superpowers/specs/2026-11-16-conditions-design.md` (CO 24 change rows for owner ruling 4, Hidden whole-unit)

- [ ] **Step 1: Docs.**
  - **README "M1-13a notes for owners":** owner rulings 1–4, plan calls 3, 5, 6, 8, 10, 11 and 12. Add the reading of "one concentration event", "gain means Healed > 0", "Surprised's source is the unit itself" and "Asleep → Surprised is Later", plus a link to the CO 20.1 table.
  - **The D-09 row** becomes resolved: "flat 2 in M1; 2/3/3 is the base band".
  - **Roadmap:** tick "Tick batch tests pass" and "CO 20.1 validator list passes on the M1 data" with test-class evidence. Mark the Surprised half of the M1-10 6.3 line done. The movement items stay for M1-13b.
- [ ] **Step 2: Verify:**
  - `dotnet test Dungeon.sln`: all pass, 0 warnings.
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj`: 0 warnings.
  - `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj` reports `error DUN001`.
  - `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles`: no drift.
- [ ] **Step 3: Commit** `M1-13a: docs, roadmap and owner notes`.

## Done when → evidence (M1-13a's share of the roadmap boxes)

- [ ] Tick batch tests pass (seq order, cap, one concentration event): `TickBatchTests`.
- [ ] CO 20.1 validator list passes on the M1 data: `Co201CheckTests`, `CatalogueTests` and the README table.
- [ ] The M1-10 record 6.3 Surprised test: `SurpriseGrantTests`.
- [ ] Left for M1-13b: forced movement and the hazard stop, the D-09 collision, and the movement and stand-gap tests.
