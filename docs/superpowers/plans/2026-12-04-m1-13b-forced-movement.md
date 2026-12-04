# M1-13b Movement Cost, Stand, Forced Movement and Drags Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Movement works in play as CO 6.7 and the M1-10 rulings describe:
- every step costs per-step movement (crawl 2);
- granted movement is counted;
- a Prone unit can stand (through the stand gap);
- abilities can push, pull and shift units, which collide for the D-09 flat 2 and stop before stop-short squares;
- a grappler can drag its held unit.

**Architecture:**
- **This is the second of two plans for roadmap step M1-13** (M1-13a owner ruling 2). M1-13a shipped the condition catalogue and hooks. This plan builds on its `noOwnMovement`/`fearMovement` denials, the Prone and Grappled records, `Conditions.CheckSeparation`, the out-of-combat wait (`Engine.IsWait`) and `IsHarmful`.
- **One formula for movement.** `Turns.MovementLeft`, `Turns.StepCost` and `Turns.StandCost` are the only places movement is computed. Every refusal reads them, and so will the M1-25 preview.
- **Forced movement is a new subsystem in `src/Core/Combat/ForcedMovement.cs`:**
  - a pure `Plan` (geometry, stop-short, collisions);
  - a `Resolve` that applies it in `Resolution.Land`, after damage and before effects.
- **Stop-short squares** come from one predicate, `StopShort.Before`. M1-13b feeds it from an internal test seam; M1-30 traps and M1-35 arena locks plug into it later.
- **A drag** is a `MoveCommand` with `Drag: true`. The held unit follows as forced movement through one shared helper, used in combat and in out-of-combat ticks.
- **Versions:** rules version 7, save version 11. The save version covers `MovementGranted` and the frame's `Harmful` bit.

**Tech Stack:** C# 12 / .NET 8; the M1-10 turn loop; the M1-11 abilities and `Resolution`; the M1-12/M1-13a conditions, denials and grapple link; xUnit.

**Spec:** [`docs/roadmap/m1-vertical-slice.md`, M1-13](../../roadmap/m1-vertical-slice.md#m1-13-m1-conditions-and-forced-movement), the movement half, implementing:
- **CO 6.7** (movement and stand costs), **10.1** (forced movement), **18.4** (Grappled/Grappling drags, Prone) and **20.2** (push/drag stop-short) in `docs/superpowers/specs/2026-11-16-conditions-design.md`;
- **W 7.2/7.5/7.6** (weapons design) and **VG 8, 10.1, 11** (vanguard design): the collision and verb rules;
- **ROOM 3.4/11.1:** every push source declares `verbSourced`;
- **the M1-10 rulings record** (`docs/superpowers/specs/2026-11-27-m1-10-rulings-design.md`), sections 2.1–2.3 (D-18) and the 6.3 "M1-13" tests;
- **README D-09** (resolved 2026-12-03) and the M1-13 carries for M1-13b (`docs/roadmap/m1-vertical-slice.md`, the README's "M1-13a notes for owners").

## Rulings that bind this step

- **D-09 (owner, 2026-12-03):** a collision deals a flat 2 bludgeoning in M1, with no roll, as one named constant. The 2/3/3 band by pusher level arrives in M2.
- **M1-13a owner ruling 2:** M1-13b is one plan and one PR, with rules version 7 and save version 11.
- **D-18 (client, 2026-11-27):**
  - Movement left = max(0, current speed + granted movement − movement used), rechecked before every step, and 0 while current speed is 0.
  - Stand gap: if movement left is less than the stand cost, standing costs the action; with the action spent, the stand is refused.
- **The M1-13a final ruling (F1):** out of combat, a move refused only by a condition denial runs the tick as a wait.

## Global Constraints

- **CO 6.7:**
  - "Standing costs half its current effective speed, minimum 1, or the action at speed 0 or when movement left is less than that cost."
  - "Crawl, Rough and drag costs never multiply, so a square never costs more than 2 movement."
- **CO 10.1:**
  - Push, pull and shift move "at most 3 squares per hit".
  - "Collisions with walls and units apply", at the D-09 value.
  - Forced movement "never provokes".
  - "In M1, pushes and drags stop before hazard squares."
  - "On ties, the square on the straight line from the source is used, then the fixed square order."
  - A shift never collides. A collision happens only when the move is stopped early and a contributing part is not verb-sourced.
- **CO 18.4:**
  - Grappled: "speed 0; ... only the holder can drag it".
  - Grappling: "It can drag it: each square costs double movement ..., and the held unit follows into the square it left. A drag is forced movement (10.1) and, in M1, stops before hazards."
  - "Separation by more than 1 square" ends the grapple.
- **CO 20.2:** "M1 pushes and drags stop before hazard and terrain squares."
- **M1-10 record 6.3, M1-13 items (verbatim):**
  - "Crawling costs 2 per square, and a crawl step is refused with 1 left."
  - "The stand cost is taken from the current speed."
  - "Stand gap: movement left below the cost spends the action and no movement; with the action spent, the stand is refused."
  - "Grappled (speed 0) refuses movement, even with granted movement."
  - "Movement left is the same whatever order effects were applied in."
  - "Forced movement leaves movement used unchanged."
- **Determinism:** the DUN001–DUN012 analyzers stay green:
  - no floats, `System.Random` or clocks;
  - no Dictionary/HashSet enumeration;
  - sorts only with `[TotalComparer]`;
  - `IntMath` for signed `/` and `%`.
  - Geometry uses integer arithmetic only, with no sorting of candidate squares; use the fixed neighbour order.
- **Out of scope:**
  - **M1-14:**
    - opportunity attacks, which must key on the mover's own `MoveCommand` step, never on `UnitMoved`;
    - the grapple, Escape (free stand, raising `GrappleEscaped`), Release, Shove and Dash (which only writes `MovementGranted`);
    - dropping prone;
    - multi-grapple drags.
  - **M1-16:** the verb-moved-this-round mark (a per-unit state change).
  - **M1-20:** `techniquePush`.
  - **M1-25:** the preview field.
  - **M1-30 and M1-35:** trap and arena stop-short sources.
  - **M2:** Rough tiles, the collision level band, Domino, and the Tangled/Restrained/Anchored can't-be-moved rule.

## Plan-level calls (mine, flagged for review)

1. **The movement formula** (in `src/Core/Combat/Turns.cs`; signatures as written):
   - `public static long MovementLeft(RulesContext, GameState, UnitId)`: 0 when speed is 0, otherwise `max(0, speed + granted − used)`.
   - `public static long StandCost(RulesContext, GameState, UnitId)`: `max(1, FloorDiv(speed, 2))`.
   - `public static int StepCost(RulesContext, GameState, UnitId, GridPos to, bool drag = false)`: 2 when the unit has the `crawling` flag or drags, otherwise 1, never above 2. `to` is the M2 Rough slot and is not read.
   - `TurnBudget` gains a trailing `int MovementGranted = 0`. It has no producer in M1-13b.
   - `Resolution.cs`'s field-by-field budget rebuild becomes `b with { ... }`.
2. **`crawling` flag.** `Conditions.CrawlingFlag = "crawling"` is added to `Flags.ConditionFlagNames`, bringing `Flags.Core` to 37. `cond.prone` gains `{"target": "unit", "flag": "crawling"}`. Crawl tests use the real flag table (`Flags.Core`).
3. **Move checks.**
   - `CheckMove` order: dir, unit, turn, `MovementDenied`, `MovingTowardFear`, `NothingToDrag` (drag only), movement (`MovementLeft < StepCost` → `NoMovementLeft`), square, `DragBlocked` (drag only).
   - `ApplyMove` adds `StepCost` to `MovementUsed`.
   - **Out of combat:** a move spends nothing, but a unit whose current speed is 0 is refused `NoMovementLeft`, and `IsWait` treats that refusal as a wait. This extends the F1 ruling. Without it, a Grappled unit could walk away out of combat and get a free escape.
4. **Stand.**
   - **The command and event:** `StandCommand(UnitId Unit)`, `enum StandRoute { Movement, Action, Free }`. The M1-13a record `UnitStood(UnitId Unit)` gains a `StandRoute Route` field.
   - **Check order:** `UnknownUnit`; in combat, `NotYourTurn`; then `NotProne` (new, appended: the unit holds no `cond.prone`); then `MovementDenied` (`noOwnMovement`).
   - **The route:**
     - if `MovementLeft >= StandCost`, it uses the movement route and spends the cost;
     - otherwise it uses the action route: `ActionDenied` through `AbilityUse.Denied` (made internal), `NoActionLeft` when the action is spent, else `ActionsUsed += 1` with movement unchanged.
   - **Out of combat**, Stand is a tick, like a move: movement route, no cost, no wait.
   - **The end:** `UnitStood` raises `unitStood`, and Prone's `trigger {event: unitStood}` ends it with `Triggered` after any firings. `Free` is reserved for M1-14's Escape.
   - **The log:** the command log type is `stand`.
5. **`MoveCommand(UnitId Unit, Direction Dir, bool Drag = false)`.**
   - The command log writes `"drag": true` only when it is set.
   - `NothingToDrag`: the mover is not the source of a `cond.grappled` instance on a standing unit. With several, take the first in seq order.
   - `DragBlocked`: the held unit's follow step (held position → the holder's square) fails `CheckStep` with the holder treated as gone (corner cut).
   - The cost is `StepCost(drag: true)`, which is 2.
   - **Order:** the holder's `UnitMoved`, then the shared helper `ForcedMovement.Follow(rules, s, holder, held, from)`:
     - if `StopShort.Before(held, from)`: the held unit stays, with `ForcedMoved` stop `StopShort` over 0 squares;
     - else `UnitMoved(held)` and `ForcedMoved(Kind: Drag)`.

     Then comes one `CheckSeparation`, then the holder's shrine decision.
   - The held unit's budget is unchanged. The same helper runs in the out-of-combat tick's move branch.
   - A holder's step without `Drag` keeps today's behaviour: stepping away separates the pair.
6. **Ability data.**
   - `forcedMovement: [{kind: push|pull|shift, squares: 1..3, verbSourced: bool}]`, separate from `effects`.
   - `enum ForcedKind { Push, Pull, Shift, Drag }`. `Drag` is never valid in data.
   - `ForcedPart(ForcedKind Kind, int Squares, bool VerbSourced)`.
   - `AbilityDefinition` gains a trailing `ImmutableArray<ForcedPart> ForcedMovement = default`. A default array is normalised to empty in the record (as `Spent` is on `Unit`). It is always written as canonical field 9, so the record has 10 fields and every ability's bytes change once.
   - **Load rules:**
     - the array is non-empty when present;
     - `verbSourced` is required;
     - non-verb parts come before verb parts;
     - no shift is mixed with a push or pull;
     - the squares sum to 3 or less;
     - the field is refused on a reaction ability.
7. **The plan (pure).** `ForcedMovement.Plan(rules, s, causer, source, moved, parts) -> ForcedPlan`:
   - **Parts:** cancel push against pull, square for square. Drop a shift combined with a push or pull. Cut the total to 3 from the last part. A part contributes if it keeps at least one square.
   - **Push and pull:** candidates are the 8 neighbours (fixed row-major order) whose Chebyshev distance to the source is one more (push) or one less (pull).
   - **The straight-line pick:** the candidate with the least `|dx·(n.Y−S.Y) − dy·(n.X−S.X)|`, where `(dx, dy) = T0 − S` and T0 is the moved unit's square before the move. Ties go to the fixed order. The pick is final: a blocked pick stops the move, with no sliding.
   - **No player or AI pick in M1-13b.** CO 10.1 lets the player or the AI pick another tied square as an input. No command carries that input yet, so every pick uses the default (nearest line, then fixed order). The input is carried to M1-25 (player) and M1-23 (AI), and noted for the owner.
   - **Pull reaching the source:** the move stops with `PullReached`. That is not stopped early, and there is no collision.
   - **Shift:** it moves along the ring of 8 squares around the source, one square at a time to an 8-adjacent ring square, never onto the source, up to the part's squares (W 7.6 "up to"). A ring step may skip diagonal-adjacent ring squares. It ends on the first reachable ring square in fixed row-major order within 1..N steps, never on the start square (W 7.6's default; Task 7 ruling). `Stop` is `Full` on reaching the end square, however few steps that took. It never collides.
     - A shift of a unit that is not on the ring (not adjacent to the source) does not move it: `NotMoved`, not stopped early, no collision.
   - **Each step:**
     1. `StopShort.Before` → `StopShort`. Not stopped early, no collision.
     2. Then `CheckStep`: `Edge`, `Wall`, `CornerCut` or `Unit` (with `Struck`), each stopped early.
     3. Then enter the square.
   - **Collision:** `Collides = StoppedEarly && Kind != Shift && Contributing.Any(p => !p.VerbSourced)`.

   This reading of CO 10.1's tie rule ("nearest to the line", not "exactly on the line, else fixed order") is flagged for the owner, with a worked example as a test.
8. **Resolve in `Land`.** Forced movement runs only when the hit lands (an attack hit, or a failed save, never `Saved`), after the damage block and before the effects loop. The source square is the user's square at that moment. Events, in order:
   1. `UnitMoved` per square;
   2. `Conditions.CheckSeparation` once, after the whole move;
   3. `ForcedMoved(Causer, Moved, Kind, From, To, Squares, Stop, ShortReason)`;
   4. on a collision: `Collided(Causer, Moved, Struck?, At, Amount)`, then `Harm.Deal` on the moved unit with `ForcedMovement.CollisionRoll()`, a flat 2 bludgeoning with no draw. Then, if the run hasn't ended and the struck unit still stands, the same for the struck unit.

   The collision is its own damage event and not a hit.
   - After `Resolve`, `Land` returns before the effects loop when the run has ended or the target is gone, the same guard as after the damage block.
   - Forced movement never changes `MovementUsed`.
   - Forced entry onto a shrine raises no boon.
   - `IsHarmful` also counts a `ForcedMoved` caused by the user against another faction.
   - `ForcedMoved` and `Collided` raise no rule event.
9. **Stop-short seam.** `internal static StopShortReason? StopShort.Before(RulesContext, GameState, UnitId moved, GridPos square)`, with `enum StopShortReason { Hazard, TrapTrigger, ArenaLock }`. M1-13b's only source is an internal, data-only `RulesContext.StopShortSquares`, set by `internal RulesContext WithStopShortSquares(ImmutableArray<GridPos>)` (reason `Hazard`). There is no tile, map or save change.
10. **The `Harmful` bit (carry).**
    - `AbilityFrame` gains `bool Harmful`. It is set at every suspension (`carried || IsHarmful(...)`) and read by `EndHidden`.
    - In the save: `FrameDto` gains `harmful` (required); the frame digest record gets one more field.
    - The known-gap test at `HiddenTests.cs:275` flips to "a resumed use whose only harm was before the suspension ends Hidden".
    - **Held-event set (carry).**
    - The held-event set is not widened: nothing raises `UnitStood` or `GrappleEscaped` inside a suspended use in M1-13b, because Stand is its own command.
    - A guard test checks two things: (1) frame validation and the held-event DTO refuse a held `UnitStood` and a held `GrappleEscaped`; (2) `RuleEvents.Core` minus the events only a turn or command can raise (`CombatStarted`, `TurnStarted`, `TurnEnded`, `UnitStood`, `GrappleEscaped`) is a subset of the held types. The carry stays on M1-14.
12. **Versions.**
    - **Save version 11** (Task 1). It adds `budget.movementGranted` (required), the opener charge's granted value (must be 0), and the frame's `harmful` (Task 5). Load refuses a negative granted value.
    - **Rules version 7** (Task 2). Doc line: "per-step movement cost and granted movement; Stand; forced movement, collisions and drags".
    - Regenerate the content hashes when Prone gains its flag.

## Review Focus

1. **A crawl with exactly 2 left is allowed and with 1 left is refused, while a crawl plus drag still costs 2.** Out of combat, a crawl costs nothing (Task 2).
2. **A push whose straight-line square is a wall:**
   - with a non-verb part, it collides: the moved unit takes 2, and then the struck unit, if there is one, takes 2;
   - a push of 0 squares into a wall also collides;
   - a verb-only push and every shift never collide;
   - a push that stops short does not collide (Tasks 7 and 8).
3. **A push that separates a grapple** ends it `Separated` after the move. A push that passes through adjacency and ends adjacent keeps it (Task 8).
4. **A Stunned or Surprised Prone unit's Stand is refused `MovementDenied`, not `ActionDenied`.** A Grappled Prone unit at speed 0 stands by the action (Task 4).
5. **An out-of-combat drag** drags (it does not separate). An out-of-combat Grappled step waits (Tasks 3 and 9).

---

### Task 1: Granted movement and the one formula; save version 11

**Files:**
- Modify:
  - `src/Core/Combat/TurnBudget.cs` (`MovementGranted`)
  - `src/Core/Combat/Turns.cs` (`MovementLeft`)
  - `src/Core/Abilities/Resolution.cs` (the budget rebuild becomes `with`)
  - `src/Core/State/GameState.cs` (`CheckTurnState`, `CheckOpenerCharge`, `Includes`)
  - `src/Core/Persistence/Snapshot.cs` (v11; `BudgetDto.movementGranted`)
  - `src/Core/State/StateDigest.cs` (the budget record)
- Modify tests: the save-version literals (`"version":10` → 11, "future" → 12)
- Test: `tests/Core.Tests/MovementCostTests.cs`

- [ ] **Step 1: Write the failing tests:**
  - `Grappled_speed_0_refuses_movement_even_with_granted_movement`: the real `cond.grappled`, with `MovementGranted = 3`. `MovementLeft` is 0, and it returns to `speed + 3 − used` when the Grappled ends.
  - `Movement_left_is_the_same_whatever_order_effects_were_applied_in`: three speed modifiers applied in each of the 6 orders.
  - `Granted_movement_resets_at_turn_start_combat_start_combat_end_and_each_tick`.
  - `MovementGranted_round_trips_and_reaches_the_digest`, `A_missing_movementGranted_is_refused`, `A_negative_movementGranted_is_refused`, `A_v10_save_is_refused`, and `An_opener_charge_with_granted_movement_is_refused`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter MovementCostTests`. Expected: the build fails.
- [ ] **Step 3: Implement** plan call 1 (the formula and the field), plus call 12's save part.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13b: granted movement and the movement-left formula; save version 11`.

### Task 2: Per-step cost and the `crawling` flag; rules version 7

**Files:**
- Modify:
  - `src/Core/Effects/Registries.cs`
  - `src/Core/Conditions/Denials.cs` (`CrawlingFlag`)
  - `content/conditions/conditions.json` (Prone's flag)
  - `src/Core/Combat/Turns.cs` (`StepCost`, `StandCost`)
  - `src/Core/Engine/Engine.cs` (`CheckMove`, `ApplyMove`, the `NoMovementLeft` doc)
  - `src/Core/Run/Versions.cs` (`RulesVersion.Current` = 7)
  - `ContentHashes.g.cs` (regenerated)
- Modify tests: `ConditionVocabularyTests` and `EffectsKindTests` (flag count 37), `RunConfigTests` (rules 7)

- [ ] **Step 1: Write the failing tests** (in `MovementCostTests`):
  - `Crawling_costs_2_per_square_and_a_crawl_step_is_refused_with_1_left` (M1-10 6.3, verbatim);
  - `A_crawl_with_exactly_2_left_is_allowed` (Review Focus 1);
  - `The_movement_check_runs_before_the_square_check`: an off-map step with 0 left reports `NoMovementLeft`;
  - `Denials_come_before_the_cost`;
  - `StepCost_never_exceeds_2`: crawl and drag together;
  - `Out_of_combat_a_crawl_costs_nothing`;
  - `StandCost_is_half_the_current_speed_rounded_down_minimum_1`, at speed 6, 5, 1 and 0.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter MovementCostTests`. Expected: fail.
- [ ] **Step 3: Implement** plan calls 1–3 (the cost parts, without the out-of-combat speed-0 rule) and the rules version. Then run `dotnet run --project src/Sim -- content-hashes`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass. Existing move goldens are unchanged, because a step without crawling still costs 1.
- [ ] **Step 5: Commit** `M1-13b: per-step movement cost and the crawling flag; rules version 7`.

### Task 3: Out-of-combat speed 0

**Files:**
- Modify: `src/Core/Engine/Engine.cs` (`CheckMove`, `IsWait`)
- Test: `tests/Core.Tests/MovementCostTests.cs`

- [ ] **Step 1: Write the failing tests:**
  - `Out_of_combat_a_speed_0_unit_waits_a_tick_and_keeps_its_grapple`: a grapple is inserted directly out of combat, the held unit's step gives `MoveDenied(NoMovementLeft)`, the tick runs, and Grappled still holds.
  - `Out_of_combat_a_move_after_a_move_cost_ability_is_not_refused`: the first validation runs before the tick resets, so it must not read `MovementUsed`.
- [ ] **Step 2: Run** the filter. Expected: fail.
- [ ] **Step 3: Implement** the out-of-combat part of plan call 3.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13b: out of combat a speed-0 unit waits instead of walking away`.

### Task 4: Stand

**Files:**
- Modify:
  - `src/Core/Engine/Commands.cs` (`StandCommand`)
  - `src/Core/Engine/Events.cs` (`UnitStood.Route`, `StandRoute`)
  - `src/Core/Engine/Engine.cs` (routing, `CheckStand`, `ApplyStand`, the tick path, `CommandError.NotProne`)
  - `src/Core/Abilities/AbilityUse.cs` (`Denied` internal)
  - `src/Core/Persistence/CommandLog.cs` (`stand`)
  - `content/naming/greyed_reasons.json` and `content/strings/en.json`, only if refusal codes there need every `CommandError`; check first
- Test: `tests/Core.Tests/StandTests.cs`

- [ ] **Step 1: Write the failing tests:**
  - **M1-10 6.3 items (verbatim):**
    - `The_stand_cost_is_taken_from_the_current_speed`: a speed modifier changes it.
    - `Stand_gap_spends_the_action_and_no_movement` and `With_the_action_spent_the_stand_is_refused`.
  - **The RR 2.3 worked example:** a Prone unit at speed 6 crawls two squares (`MovementUsed` 4, 2 left), the stand costs 3, so it stands by the action: `ActionsUsed` 1, `MovementUsed` still 4.
  - **Each route and refusal:**
    - `Grappled_and_prone_stands_by_the_action` (speed 0);
    - `Dazed_with_the_bonus_spent_cannot_take_the_action_route` (`ActionDenied`);
    - `Stunned_or_Surprised_stand_is_MovementDenied` (Review Focus 4);
    - `Not_prone_is_refused_NotProne`;
    - `Not_your_turn_is_refused`.
  - **Events:** `UnitStood_fires_unitStood_triggers_before_Prone_ends_Triggered`.
  - **Out of combat:** `Out_of_combat_Stand_is_a_tick_and_ends_Prone`.
  - **Log and held set:**
    - `A_stand_command_round_trips_in_the_log`;
    - `The_held_set_refuses_UnitStood_and_GrappleEscaped_and_covers_every_use_raisable_rule_event`, per plan call 11.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter StandTests`. Expected: the build fails.
- [ ] **Step 3: Implement** plan calls 4 and 11.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13b: Stand and the stand gap`.

### Task 5: The frame's `Harmful` bit

**Files:**
- Modify: `src/Core/Abilities/AbilityFrame.cs`, `src/Core/Abilities/Resolution.cs` (set and read), `Snapshot.cs` (`FrameDto.harmful`), `StateDigest.cs`
- Modify tests: `HiddenTests.cs` (the known-gap test flips)

- [ ] **Step 1: Write the failing tests:**
  - `A_resumed_use_whose_only_harm_was_before_the_suspension_ends_Hidden`: this renames and flips the known-gap test.
  - `Harmful_round_trips_and_reaches_the_digest`.
  - `A_missing_harmful_is_refused`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "HiddenTests|PersistenceTests"`. Expected: fail.
- [ ] **Step 3: Implement** plan call 10.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13b: a suspended use remembers it was harmful`.

### Task 6: The `forcedMovement` ability data

**Files:**
- Create: `src/Core/Combat/ForcedMovement.cs` (`ForcedKind`, `ForcedPart` only in this task)
- Modify: `src/Core/Abilities/AbilityDefinition.cs`, the abilities loader (`AbilitiesKind`), and the ability rules check
- Test: `tests/Core.Tests/ForcedDataTests.cs`

- [ ] **Step 1: Write the failing tests:**
  - Each load refusal, at its exact path:
    - an empty array;
    - an unknown kind;
    - `drag` in data;
    - `squares` 0 or 4;
    - a missing `verbSourced`;
    - a verb part before a non-verb part;
    - a shift mixed with a push;
    - a sum over 3;
    - the field on a reaction.
  - `The_bytes_change_only_when_forcedMovement_changes`: two abilities that differ only in the field have different bytes, and two that differ only elsewhere keep the field's contribution equal (the AbilityRecordTests pattern).
  - `A_default_forcedMovement_reads_as_empty`. Re-pin any pinned ability digest and say which.
- [ ] **Step 2: Run** the filter. Expected: the build fails.
- [ ] **Step 3: Implement** plan call 6.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass. The content hashes don't change, because `abilities.json` is empty.
- [ ] **Step 5: Commit** `M1-13b: abilities declare forced movement`.

### Task 7: The forced-movement plan and the stop-short predicate

**Files:**
- Modify: `src/Core/Combat/ForcedMovement.cs` (`ForcedPlan`, `ForcedStop`, `Plan`), `src/Core/Combat/StopShort.cs` (new), `src/Core/Effects/RulesContext.cs` (the seam), `src/Core/Grid/Areas.cs` (make the private `BurstSquares` helper internal, or generate the 8 neighbours in row-major order, Y then X, inside `ForcedMovement`, with a comment)
- Test: `tests/Core.Tests/ForcedPlanTests.cs`

**Interfaces:**
- `enum ForcedStop { Full, Wall, CornerCut, Edge, Unit, StopShort, NotMoved, PullReached }`
- `ForcedPlan(UnitId Causer, UnitId Moved, GridPos Source, ForcedKind Kind, ImmutableArray<ForcedPart> Contributing, ImmutableArray<GridPos> Path, ForcedStop Stop, StopShortReason? ShortReason, bool StoppedEarly, bool Collides, UnitId? Struck)`

- [ ] **Step 1: Write the failing tests:**
  - **Push, by direction:**
    - `A_push_moves_straight_away_orthogonally_and_diagonally`.
    - `The_straight_line_pick_off_axis`: S=(0,0), T0=(2,1), push 2. The path is (3,1), then (4,2). This is CO 10.1's tie reading.
  - **Stops:**
    - `A_blocked_pick_stops_with_no_sliding`.
    - `Wall_edge_corner_and_unit_stops_are_stopped_early`; a unit stop sets `Struck`.
    - `A_0_square_block_is_stopped_early`.
    - `A_stop_short_square_stops_the_move_first_and_is_not_early`, including an occupied stop-short square.
  - **Pull:** `A_pull_reaching_the_source_stops_PullReached_without_collision`.
  - **Shift:**
    - `A_shift_walks_the_ring_and_never_collides`.
    - `A_shift_blocked_at_N_ends_at_the_first_reachable_ring_square`.
    - `A_shift_of_a_non_adjacent_unit_does_not_move_it` (`NotMoved`).
  - **Parts:**
    - `Push_and_pull_cancel_and_a_shift_with_them_is_dropped`.
    - `The_total_is_cut_to_3_from_the_last_part`.
    - `Collides_only_with_a_contributing_non_verb_part`.
  - **Purity:** `Plan_draws_nothing_and_changes_no_state`.
- [ ] **Step 2: Run** the filter. Expected: fail.
- [ ] **Step 3: Implement** plan calls 7 and 9.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13b: the forced-movement plan and the stop-short predicate`.

### Task 8: Resolve in `Land` and collisions

**Files:**
- Modify: `src/Core/Combat/ForcedMovement.cs` (`Resolve`, `CollisionRoll`, `CollisionNumbers.Flat = 2`), `src/Core/Engine/Events.cs` (`ForcedMoved`, `Collided`), `src/Core/Abilities/Resolution.cs` (`Land`, `IsHarmful`)
- Test: `tests/Core.Tests/ForcedResolveTests.cs`

- [ ] **Step 1: Write the failing tests.** Use fixture abilities that carry `forcedMovement`.
  - **Stop-short and collision values:**
    - `M1_pushes_stop_before_hazard_squares` (CO 20.2).
    - `A_collision_deals_exactly_the_D09_value`: on a non-resistant unit, the moved unit takes 2 and then the struck unit takes 2. Assert the exact events `[…, UnitMoved…, ForcedMoved, Collided, DamageDealt(moved, 2), DamageDealt(struck, 2)]` (Review Focus 2).
    - `A_verb_only_push_and_a_shift_never_collide`.
    - `A_collision_draws_nothing_and_is_not_a_hit`.
  - **Movement and saves:**
    - `Forced_movement_leaves_movement_used_unchanged` (M1-10 6.3, verbatim; check both units).
    - `A_passed_save_moves_nothing`.
  - **Death:**
    - `A_lethal_collision_kills_once_and_the_struck_unit_is_skipped_if_the_run_ended`.
    - `A_target_killed_by_its_collision_gets_none_of_the_uses_effects`: the ability also carries a condition effect; nothing throws and nothing is applied.
  - **Grapples (Review Focus 3):** `A_push_that_separates_a_grapple_ends_it_Separated_after_the_move`, and the adjacency-kept case.
  - **Event order:**
    - `The_birth_rule_a_condition_applied_by_the_pushing_use_does_not_answer_its_push`.
    - `A_suspended_use_holds_the_push_events_and_round_trips`.
  - **Smaller rules:**
    - `Forced_entry_onto_a_shrine_raises_no_boon`.
    - `A_bare_push_of_a_foe_is_harmful_for_Hidden`.
- [ ] **Step 2: Run** the filter. Expected: fail.
- [ ] **Step 3: Implement** plan call 8.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13b: forced movement resolves in Land, with D-09 collisions`.

### Task 9: Drags

**Files:**
- Modify: `src/Core/Engine/Commands.cs` (`MoveCommand.Drag`), `src/Core/Engine/Engine.cs` (`CheckMove` order, `ApplyMove`, the tick's move branch, `CommandError.NothingToDrag`, `DragBlocked`), `src/Core/Combat/ForcedMovement.cs` (`Follow`), `src/Core/Persistence/CommandLog.cs` (`drag`)
- Test: `tests/Core.Tests/DragTests.cs`

- [ ] **Step 1: Write the failing tests:**
  - **CO 20.2:** `M1_drags_stop_before_hazard_squares`: the held unit stays, then separation ends the grapple.
  - **Cost:**
    - `A_drag_costs_2_and_with_1_left_is_refused`.
    - `Drag_plus_crawl_still_costs_2`.
    - `The_held_units_budget_is_unchanged`.
  - **The follow:**
    - `The_held_unit_follows_into_the_vacated_square_and_the_grapple_holds`.
    - `A_step_without_Drag_still_separates`.
    - `A_corner_cut_follow_is_refused_DragBlocked`.
  - **Refusals:**
    - `Drag_without_a_grapple_is_NothingToDrag_before_the_movement_check`.
    - `A_denied_drag_out_of_combat_waits`.
  - **Out of combat:** `Out_of_combat_a_drag_drags` (Review Focus 5).
  - **Log:** `A_drag_round_trips_in_the_log`.
- [ ] **Step 2: Run** the filter. Expected: fail.
- [ ] **Step 3: Implement** plan call 5.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-13b: grapple drags`.

### Task 10: The client

**Files:**
- Modify: `dungeon-ttrpg/scripts/GameController.cs`

- [ ] **Step 1: Make the client changes.**
  - Add no-op cases for `UnitStood`, `ForcedMoved` and `Collided` in `Play`. None of them may warn.
  - In `WalkTo`, stop quietly on `NoMovementLeft`, `MovementDenied` and `MovingTowardFear`.
  - A forced `UnitMoved` of the hero animates as a move does today.
- [ ] **Step 2: Run** `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj`. Expected: 0 warnings.
- [ ] **Step 3: Commit** `M1-13b: the client ignores the new events quietly`.

### Task 11: Docs and close-out

**Files:**
- Modify:
  - `docs/roadmap/README.md`: the "M1-13b notes for owners" section and the next-step line;
  - `docs/roadmap/m1-vertical-slice.md`:
    - tick the M1-13 boxes with evidence;
    - add the Rough note: "the cost slot only; the tile is M2";
    - add the M1-14 carries, and fix its Dash wording (Dash now only writes `MovementGranted`);
    - add the M1-16 verb-mark carry;
  - `docs/effects-vocabulary.md`: a `crawling` row, and a fix to the stale Prone "halve on speed" line;
  - the version history lines.

- [ ] **Step 1: Docs.**
  - The README notes cover:
    - plan calls 3 (the out-of-combat speed-0 wait), 4 (stand rounding, route order, out-of-combat Stand), 5, 7 (the straight-line reading), 8 (a harmful push) and 9 (the seam);
    - the D-18 RR 2.2 version text, superseded by M1-13a owner ruling 2;
    - the held-set guard.
  - Tick these roadmap boxes:
    - CO 20.2 stop-short: `ForcedResolveTests`, `DragTests`;
    - D-09: `ForcedResolveTests`;
    - M1-10 6.3: `MovementCostTests`, `StandTests`, `ForcedResolveTests`, plus `SurpriseGrantTests` from M1-13a.
- [ ] **Step 2: Verify.** Run each of these:
  - `dotnet test Dungeon.sln`;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj`;
  - `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`, which must report `error DUN001`;
  - `dotnet run --project src/Sim -- content-hashes`;
  - `dotnet run --project src/Sim -- stream-handles`, which must show no drift.
- [ ] **Step 3: Commit** `M1-13b: docs, roadmap and owner notes`.

## Done when → evidence (closes M1-13)

- [ ] "M1 pushes and drags stop before hazard squares" (CO 20.2): `ForcedResolveTests`, `DragTests`.
- [ ] A collision deals exactly the D-09 value: `ForcedResolveTests`.
- [ ] The M1-13 movement, stand-gap and Surprised tests of the M1-10 record 6.3: `MovementCostTests`, `StandTests`, `ForcedResolveTests` and `SurpriseGrantTests`.
