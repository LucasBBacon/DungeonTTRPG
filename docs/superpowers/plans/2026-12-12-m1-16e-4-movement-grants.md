# M1-16e-4 Movement Grants Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Two movement properties act. Kiter's Step: a party reaction where, after a hostile's own step makes it adjacent, the holder steps 1 square without provoking. Lunging: a free command spends a charge and grants a turn-scoped free 2-square move; the named target makes no OA on a granted step; once a granted square is used, the holder's weapon attacks must target that unit until the grant ends. Both get `rest` pools on their property records. The W 21.2 replay row "Kiter's Step on a split move" is built. Rules 20 → 21, save 19 → 20. One PR (owner answer 29).

**Architecture:**
- **Kiter's Step is a third enter-stage walk.** A combat step becomes: leave walk (OAs), the step (`Moved`), Receive walk, **Kiter walk**, shrine. The walk runs in `Engine.Walked` and in the Receive resume. Before each holder it re-checks `Engine.StillOn` and the whole offer.
- **Kiter's Step needs no save field.** An ask-me is an Enter `MoveFrame` whose `Candidate` is `prop.kiters_step`. The square is picked by a fixed order, so the decision stays take/decline `[0, 1]`.
- **The policy lives in data.** A new property descriptor `reaction {policy}` (field 21 of the record) sets the default. The setting is keyed by the property id in the existing `Unit.Reactions`.
- **Lunging is one saved field, `CombatState.Lunging : LungingGrant?`.** It is holder-only turn state, reset at `StartTurn` beside `LungeUsed`. One predicate, `Lunging.GrantedStep`, is read by `CheckMove`, `Moved` and `Threat.Provokes`. `Moved` is the only writer of `Used`.
- **The grant ends at the holder's next own-turn weapon attack**, in `RecordAttackFacts`, or at turn end. While a used grant is live, `AbilityUse.Targetable` refuses a weapon attack at any other unit (owner answer 31).

**Tech Stack:** C# 12 deterministic core (`src/Core`), xUnit (`tests/Core.Tests`), content JSON (`content/`), Godot 4.7.2 mono client (`dungeon-ttrpg/`).

**Spec:** `docs/superpowers/specs/2026-11-17-weapons-design.md` (W):
- 7.6 movement facts: Lunging steps count as moved, Kiter's Step steps do not (:981-985);
- 8: OA on leaving and Receive on entering by the hostile's own movement (:1018-1032); steps and segments (:1046-1058); the only off-turn self-step, reactions do not nest (:1060-1065); Bar the Way (:1066-1078);
- 9.2: ranged attack with a hostile adjacent (:1111-1114);
- 18.2: the Lunging row (:1853) and the Kiter's Step row (:1854);
- 21.2: the replay list (:2263-2266).

Other sources:
- `docs/superpowers/specs/2026-11-16-ability-resource-model-design.md` (AB) 7.3: every reaction resolves automatically by default; each reaction's data names its policy; `whilePoolAtLeastHalf` (:559-571).
- The roadmap `docs/roadmap/m1-vertical-slice.md` (RM): the 16e-4 bullet (:1618-1628); carries (:1630-1635, :1665, :1687-1688, :1724-1725); M1-16e Done-when box 2 (:1745-1753); M1-16 box 1 (:928-937); M1-25's square pick (:2298).
- `docs/roadmap/README.md` (RMR): answer 22 (:1676); answer 29 (:1961); 16c-2 calls 8 and 9 (:1308-1313); 16d-2 calls 1, 3 and 9 (:1538-1558); 16e-2 call 18 (:1869-1874); 16e-3 calls 2, 7, 11, 12, 19 and 21 (:1972-2011); "Next step to start" (:2119).
- `content/README.md` (CR): the properties row (:14), the greyed-reasons row (:23).

Style and precedent: `docs/superpowers/plans/2026-12-12-m1-16e-3-pools-charges.md` (P3). Research notes (not in the repo) are in the controller's scratchpad `m116e4/`: `synth.md` with its Critic, four `area-*.md` files and `answers.md`.

**Owner answers 30-33** (`m116e4/answers.md`, 2026-12-12; binding):
30. **Kiter's Step defaults to `always`** (AB 7.3: every reaction resolves automatically by default). The player can set `never` or `askMe` (party). Binds Task 3.
31. **Lunging names a target when taken.** Once a granted square has been used, a weapon attack at any other unit is refused until the grant ends (at the holder's next weapon attack, or turn end). Before any granted square is used, the restriction does not apply. Binds Tasks 7 and 9.
32. **Lunging's target still Receives the lunger.** Only its opportunity attack is suppressed, and only on granted steps. Binds Task 8.
33. **The lock after the target changes** (the recommended option on both parts). (a) If the Lunging target dies or leaves the fight, the lock lifts. (b) If the target becomes Hidden, the lock holds, so the holder has no legal weapon attack until the grant ends. Binds Task 9 and lead's call 22.

Earlier answers that bind here: **22** (Lunging is a turn-scoped free 2-square grant that ends at the holder's next attack; the target makes no OA; one saved field) and **29** (16e-4 is rules 21, save 20; one PR). Also 18 (build only what M1 reaches), 19 (notables have no loot channel) and 28 (pools are declared on the property record, spends live on the instance).

## Global Constraints

- **Analyzers DUN001-DUN012** (no `#pragma`; `ArchitectureTests`): no floats; no `Random` or clock; no `Dictionary`/`HashSet`, even as scratch (DUN006); no `GetHashCode`/`HashCode` (DUN004); ordinal string compares (DUN005); no ad hoc `OrderBy` (DUN007); `IntMath` division (DUN010); `checked` arithmetic (DUN011), including `Used`, the square score and the pool half test.
- **Versions, exactly once, in Task 1:**
  - `RulesVersion.Current` 20 → 21 (`src/Core/Run/Versions.cs:33`). The history line goes first in the summary (:20): "Version 21 (M1-16e-4): Kiter's Step and Lunging act; their `rest` pools; a property record may carry a reaction policy; a Lunging grant's target makes no OA on a granted step, and after a granted square the holder's weapon attacks must target it."
  - `Snapshot.CurrentVersion` 19 → 20 (`src/Core/Persistence/Snapshot.cs:93`), with "Version 20 (M1-16e-4): the fight carries `lunging`; the log gains `lunging`." first in the doc (:57). `CommandLog` shares it.
  - `GenVersion` stays 1.
- **Shapes:**

  | Shape | HEAD | 16e-4 |
  |---|---|---|
  | `CombatState` (`src/Core/Combat/CombatState.cs:20-22`) | `..., LungeUsed = default` | + `LungingGrant? Lunging = null` last; new `public sealed record LungingGrant(UnitId Target, int Used)` in the same file |
  | `CombatDto` (`Snapshot.cs:960-969`) | orders 0-6 | + `lunging` at order 7 (`LungingDto? {target, used}`, both `JsonRequired`; the key `JsonRequired`, null allowed) |
  | `CombatRecord` digest (`src/Core/State/StateDigest.cs:270-283`) | `BeginRecord(7)` | `BeginRecord(8)`, `w.OptionalRecord(7, …)` over a private `GrantRecord` (`BeginRecord(2)`: target, used) |
  | `PropertyDefinition` (`src/Core/Items/PropertyDefinition.cs:200-249`) | 20 fields, `BeginRecord(20)` | + `PropertyReaction? Reaction = null` last; `BeginRecord(21)`, `OptionalRecord(20, Reaction)` |
  | `CommandError` (`src/Core/Engine/Engine.cs:15-261`) | ends `OnHitPolicyIsPartyOnly` | + `LungingActive`, `LungingTargetOnly`, appended |
  | `Command` | — | + `LungingCommand(UnitId Unit, UnitId Target)`; log type `lunging` |
  | `GameEvent` | — | + `LungingGranted(UnitId Unit, UnitId Target, int Item)` |
- **Content hashes:** Tasks 2, 3, 7 and 9 change content (`items/properties.json`, `strings/en.json`, `naming/greyed_reasons.json`). After each, run `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles`, and commit `src/Core/Content/ContentHashes.g.cs` with the task. No new stream rows.
- **Determinism:** no new draw. The Kiter square, the payer and the holder walk use fixed orders. No golden or replay file names `prop.kiters_step` or `prop.lunging` (grep finds them only in `PropertyRecordTests` and `ItemPropertiesTests`), so every golden is unchanged.
- **Fixture items** are appended to `tests/Core.Tests/ChargeFixtures.cs` `Edits` after the existing entries (Task 2): `KitersCrossbow`, `LungingDagger`, `LungingRapier`, `LungingHandaxe`. The Lunging rows otherwise use the shipped Forager's Spear (`content/items/items.json:7`).
- **Test hygiene** (P3's, kept):
  - every Replace-then-Throws test first asserts the text it replaces is there;
  - no assert is weakened to get green; a re-pinned test gets a comment naming the cause;
  - a new row that passes at HEAD carries a positive control that fails without the change, or is marked **pin: passes at HEAD**;
  - every holder of a heavy weapon (pike) has Strength at least 1. Every scene that holds a notable or a charge fixture asserts `Assert.False(Weapons.IsStrained(rules, s, unit, item))` once, unless the row is about Strain. The spear, dagger, rapier, handaxe and light crossbow have strength class none.
  - Keep Back rows set `OffTurnOnHit = OnHitPolicy.Always` on the reactor. Kiter rows that test the walk leave the default (`always`, answer 30) and assert it once (`Reactions.Mode` is `Always`).
- **Not touched:** `dungeon-ttrpg/addons/godot_ai/` is not ours. No task stages, edits or reverts anything under it. Every `git add` names paths.
- **Display layer decides no rule** (CI, `.github/workflows/ci.yml:37`): `grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts` must find nothing (exit 1). The one client change is Task 7's `return false` case for `LungingGranted` in `GameController.cs`'s event switch (beside `ItemChargeSpent`, :230-231).
- **Review checkpoints:** after Tasks 5, 8 and 10, run the whole suite and `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings). A reviewer subagent checks each task.
- **Done-when:** see the last section.
- Commits start `M1-16e-4: ` and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **The Enter resume dispatches by candidate, and `KiterWalk` returns while `Moving` is set.** `ResolveMoveReaction` must send a `prop.kiters_step` frame to `ResolveMoveKiter` before `ResolveMoveReceive`'s first throw (`Engine.cs:1709-1712`). A Kiter ask must never overwrite a Receive ask's `Pending`/`Moving`, and `ShrineAfter` must run once per step. Pinned by `AskMeMoveTests.An_ask_me_Receive_then_an_ask_me_Kiters_Step_ask_in_turn` and `.An_ask_me_Kiters_Step_on_a_shrine_defers_the_shrine_to_the_answer` (Task 6).
2. **Every holder is re-checked, not just the first.** Before each holder the walk stops on `s.Ended` or `!StillOn(mover, entered)`, then re-runs the whole offer (`Threat.KiterOffered`, square included). An earlier holder's step can take a later holder's only square. Pinned by `KitersStepTests.A_Keep_Back_push_skips_Kiters_Step_and_the_shrine`, `.A_blocked_Keep_Back_still_lets_Kiters_Step_fire` and `.An_earlier_kiter_can_take_a_later_kiters_only_square` (Task 5).
3. **Grant bookkeeping.** `MovementLeft` is untouched. `Used` rises only in `Moved`. Stand and `move:N` costs never spend the grant. Speed 0 gives no granted step. A step costing more than is left is paid from movement, with no split. Pinned by `LungingTests.Two_granted_steps_spend_no_movement_and_count_as_moved`, `.A_step_costing_more_than_is_left_is_paid_from_movement`, `.Stand_never_spends_the_grant`, `.Speed_0_gives_no_granted_step` and `.A_paid_step_with_the_grant_live_still_provokes_the_target` (Task 8).
4. **The answer-31 lock is narrow.** It covers only own-turn declared weapon attacks (`ability.WeaponAttack` through `AbilityUse.Targetable`), only while `Used > 0`, and only while the target is in the state with HP above 0. A Cleave second, a reaction, a Shove and a grapple are never locked. Pinned by `LungingTests.A_Cleave_second_at_another_unit_is_not_refused`, `.A_Shove_at_another_unit_is_not_locked`, `.A_stale_grant_between_turns_locks_nothing` and `.A_target_gone_lifts_the_lock` (Task 9).
5. **The Kiter step really is reaction-free and not "moved".** No `MovementUsed`, no `CountOwnStep`, no OA, Receive or Kiter's Step from anyone, no shrine. Pinned by `KitersStepTests.The_step_provokes_no_OA_no_Receive_no_shrine` and `.The_step_does_not_count_as_moved` (Task 5).

## Lead's calls

Each is an engineering call, not an owner question. Task 11 copies them into the README.

1. **One PR, one bump** (answer 29): rules 21 and save 20, both in Task 1. Save 20 is for `combat.lunging` and the `lunging` log type. Kiter's Step needs no save shape: the frame's stored `Phase` and its `Candidate` carry it (16d-2 call 1, RMR:1538-1540).
2. **Pools on the records** (answer 28): `prop.kiters_step` gets `"pool": {"refill": "rest"}, "bands": {"b1": {"uses": 1}, "b2": {"uses": 1}, "b3": {"uses": 2}}`, and `prop.lunging` the same with uses 1/2/2. This is Thunderous's shape (`content/items/properties.json:35`), with no loader change. Neither gets `grants`: `NeedGrant` takes only `onHit` abilities (`PropertyDefinition.cs:316-343`).
3. **Ids and squares by code:** `PropertyRules.KitersStepId = "prop.kiters_step"`, `LungingId = "prop.lunging"`, `LungingSquares = 2`, beside `DrivingId` (`src/Core/Items/PropertyRules.cs:28`). The Kiter step is always 1 square, by the neighbour pick, so it needs no constant. Precedent: Driving, Forestroke and Quickdraw are read by id.
4. **Strings name the higher bands and the lock,** as Thunderous does (`content/strings/en.json:188`):
   - `prop.kiters_step.text` (:162): "Once per rest (twice from level 9), as a reaction when a hostile moves adjacent to you, step 1 square without provoking."
   - `prop.lunging.text` (:170): "Once per rest (twice from level 5), choose a target and move up to 2 squares for free; it makes no opportunity attack against those squares, and once you have moved, your next attack must be against it."
5. **Party only; untrained or Strained works; one payer reader.** Both are party-only (16e-3 call 12). A minor property is not verb-gated, so it works untrained or Strained (call 21). New `ItemPools.HeldPayer(rules, s, unit, set, propertyId) -> int?`: the item in the set's main hand, then the off hand, whose `ItemPools.Current >= 1` (call 7). `CombatItems.SwapCost`'s loop (`src/Core/Items/CombatItems.cs:101-107`) calls it for the destination set, after its Rule 11 check. Kiter's Step and Lunging call it for the active set.
6. **Kiter trigger.** A hostile's own combat step through `ApplyMove` triggers it when all of these hold: the mover is of another faction; the holder is not the dragged unit; the mover has HP above 0; after the step the mover is at Chebyshev distance 1 from the holder; and the step's `start` was not at distance 1 (W:1050-1051, "the step that makes the mover adjacent"). Drag and crawl steps count. These never trigger it: a move out of combat (a tick), forced movement, shifts, pushes, a drag-follow, and Driving (`Resolution.Driven` never reaches `ApplyMove`). The authority is W 8's "by its own movement" (W:1018-1021) and the step model (W:1046-1051). W:1064-1065 covers only a *reaction's* push or step (Critic S8). **Owner FYI:** an ally's push that leaves a hostile next to the archer does not trigger it.
7. **Mover exemption: Hidden only.** The holder cannot react to what it does not see. Disengage and fear exempt a mover from strikes (W:1028, :1032), and Kiter's Step strikes nothing. There is no `nonMinion` filter: an adjacent minion still imposes W 9.2's disadvantage. **Owner FYI.**
8. **Holder gates** (`Threat.KiterOffered`), all required: party; HP above 0; `ReactionUsed` false; no `noReaction`; `HeldPayer(... ActiveSet, KitersStepId)` is not null; Driving's step gates (`WeaponAttack.cs:353-359`): no `noOwnMovement`, not `crawling`, speed not 0, not holding a grapple (`ForcedMovement.Dragged` is null); and `Queries.KiterSquare` is not null. `Reactions.TakeGuard` is verb-specific and is not reused.
9. **The square is picked automatically until M1-25** (RM:2298). If there is no square, the step is not offered: nothing is asked, nothing is spent, and the reaction is kept (16e-3 call 11). The pick is in Task 4. Its "clear" test (another faction, HP above 0) is deliberately simpler than W 9.2's `WeaponAttack.HostileAdjacent` (`WeaponAttack.cs:1260-1277`, which also drops Incapacitated and unseeing hostiles). M1-25 replaces the pick with the player's.
10. **What the step does** (`Engine.KiterStepped`). Events in this order: `ReactionTaken(holder, "prop.kiters_step")`, `ItemChargeSpent(holder, payer, "prop.kiters_step")`, `UnitMoved(holder, from, to)`, then `CheckSeparation`'s events. It sets `ReactionUsed`. There is no `MovementUsed`, no `CountOwnStep` and no `SquaresMoved` (W:981-985). There is no OA, Receive or Kiter's Step from anyone, and no shrine (W:1060-1065). It raises no new `GameEvent`. Traps and the arena lock on the square carry to M1-30 and M1-35, as Driving's do.
11. **Order and skip.** The enter stage is `Moved` → `ReceiveWalk` → `KiterWalk` → `ShrineAfter`, in both `Walked` (`Engine.cs:848-860`) and `ResolveMoveReceive` (:1766-1767). `KiterWalk` returns at once while `s.Moving` is set. Its holders are `Queries.KiterSteppers` read on the state after the Receive walk, in id order. Before each holder it stops if `s.Ended` is set or `!Engine.StillOn(s, mover, entered)` (16e-3 call 19), then re-runs `Threat.KiterOffered` (the Critic's per-holder note, as `ReceiveWalk` re-checks `Receives`, :882-886). A blocked Keep Back leaves the mover in place, so Kiter's Step still fires (`KeepBackTests.cs:193`). Receive goes first, so a Receive resume never sees a holder that has already stepped away.
12. **Policy** (answer 30). The policy key, frame `Candidate`, `ReactionTaken` id and pool key are all `prop.kiters_step` (extends 16e-3 call 2).
    - A new descriptor `reaction: {"policy": "<mode>"}` on the property record, `PropertyReaction(ReactionMode Policy)`, is field 21 (AB 7.3: "each reaction's data names its automatic policy"; the verb records' `policy` is the precedent, `content/items/verbs.json:14`). `prop.kiters_step` declares `always`.
    - Load refusals, as the verb loader refuses data policies a holder cannot follow (`src/Core/Items/VerbDefinition.cs:490-499`): `reaction` without the `reaction` effect kind; `policy` missing or unknown; `ifItChangesOutcome` (there is no roll); `askMe` (a data policy is automatic; askMe is a party unit's own setting); `whilePoolAtLeastHalf` on a record with no `pool` (it could never fire). The descriptor is not required when the kind is present: Parrying (`properties.json:28`) has the kind, no descriptor, and is in `NotInM1`.
    - A property with no descriptor is **not a reaction** (Critic S6): `Reactions.Mode` throws, `CheckSetting` returns `NotAReaction`.
    - `Reactions.Mode` gains a property branch before `rules.Ability(abilityId)` (`src/Core/Abilities/Reactions.cs:46`).
    - `CheckSetting` gains a property branch after the verb branch (:466-469). Like `CheckVerbSetting`, it accepts a setting whether or not the unit holds the item. The refusals, in order, are `NotAReaction` (no descriptor, or an inert wave), `AskMeIsPartyOnly`, `PolicyNeedsPool` for `WhilePoolAtLeastHalf` on a record with no pool, and `PolicyNeedsRoll` for `IfItChangesOutcome`. The setting is stored in `Unit.Reactions` (`GameState.cs:1660-1686`), so there is no save change.
    - **The walk** (Critic B2, option a): `Always` fires. `WhilePoolAtLeastHalf` fires when the payer's `Current >= IntMath.FloorDiv(checked(Max + 1), 2)`, the rounding `Reactions.PoolAtLeastHalf` uses (:375-376). A party holder on `AskMe` suspends. Anything else skips and spends nothing. **FYI:** with maxima 1 and 2, `whilePoolAtLeastHalf` equals `always` for Kiter's Step in M1.
13. **The ask-me frame** (Critic B1). The frame is `MoveFrame(mover, dir, drag, holder, "prop.kiters_step", [], MovePhase.Enter)` with options `[0, 1]`, through `SuspendMove` (`Engine.cs:1047-1054`).
    - `CheckMoving` (`GameState.cs:910-930`) relaxes to: an Enter frame asks about `verb.receive` **or** `prop.kiters_step`; a Leave frame asks about neither. It checks structure only. There is no item test and no new `items` parameter: the save check has no rules, and `ItemInstance` carries only its record id.
    - The property, pool, square and trigger are re-checked in `ResolveMoveKiter` and throw `InvalidOperationException` on a mismatch, mirroring 16e-3 call 20.
14. **Kiter's Step is fixture-only.** No M1 item carries it (`content/items/items.json:5-31`). It is built on `ChargeFixtures.KitersCrossbow`, a common light crossbow, because the roadmap schedules it and box 2 needs it. **Owner FYI;** carry to M1-33, as Keep Back's is.
15. **Lunging is a free command, `LungingCommand(UnitId Unit, UnitId Target)`** (answer 31). It costs no action, bonus action or free interaction. It is applied by `Lunging.Apply` in a new `src/Core/Combat/Lunging.cs`, dispatched from `Engine.Apply` (`Engine.cs:349-366`) as `CombatItems.Swap` is. Out of combat it is `NotInCombat`: the tick branch (:343) takes only move, use and stand. The log line is `{"type":"lunging","unit":1,"targets":[3]}`. `targets` is the existing key (`CommandLog.cs:495`), and the "ability-use fields" guard (:200) lets `targets` through on `lunging` only.
16. **The saved field is `CombatState.Lunging : LungingGrant?`, with `LungingGrant(UnitId Target, int Used)`.** It is holder-only turn state, reset to null at `StartTurn` beside `LungeUsed` (`src/Core/Combat/Turns.cs:332`). That gives turn scope, null before round 1, and no opener rule. `Used` is "used, never left" (`TurnBudget.cs:6-7`). **`Used` runs 0 to `LungingSquares` inclusive.** A grant whose squares are all used stays live until the next weapon attack or turn end, because answer 31's lock must outlive the squares (a correction to synthesis L17). Invariants (Critic S4):
    - null when `BeforeRound1`;
    - `0 <= Used <= 2`;
    - `Target` is not `CurrentUnit` while a turn is held;
    - a grant is allowed while `TurnVacated` (a save between turns);
    - the target need not still be in the state.
    `TurnBudget` was declined: only the starting unit's budget resets (Turns.cs:303-309), and it would break the budget tail pins.
17. **Granted steps** (`Lunging.GrantedStep(rules, s, unit, to, drag) -> bool`). A step is granted when all of these hold: `s.Combat.HoldsTurn(unit)`; `Lunging` is not null; speed is not 0; and `LungingSquares - Used >= Turns.StepCost(...)`.
    - `CheckMove`'s movement test (`Engine.cs:1203-1209`) becomes `MovementLeft < cost && !GrantedStep`.
    - `Moved` (:1084-1117) judges it on the pre-step state. A granted step raises `Used` by the cost instead of `MovementUsed`, and still calls `CountOwnStep` (W:983).
    - A crawl or drag step costs 2. If fewer squares are left, the step is paid from movement, with no split.
    - `MovementLeft` is untouched, so Stand (:1288) and `move:N` costs (`AbilityUse.cs:324`) never spend the grant. A step cancelled at the Leave stage never reaches `Moved`, so it spends nothing.
    - The leave walk, Receive, Kiter's Step and the shrine run as normal.
18. **The target's OA exemption.** `Threat.Provokes` (`src/Core/Queries/Threat.cs:166-179`) gains one conjunct: not (`holder.Id == Lunging.Target` and `GrantedStep(rules, s, mover.Id, to, dragged is not null)`). One predicate covers the leave walk, the Leave resume (`Engine.cs:1642`) and `Queries.Provokers`. It reads the pre-step state, and `Used` rises only in `Moved`.
    - Critic S5's resume worry cannot arise in M1. The lunger is party (call 19), and only party reactors are asked (`GameState.cs:892-895`), so no ask-me OA ever pauses a granted step. The documented "can only shrink" resume (`Engine.cs:1604-1607`) holds because Topple is off on reactions (`WeaponAttack.cs:1421`). The `Provokes` and `ResolveMoveReaction` docs say both.
    - **FYI:** an OA fires only when the mover leaves a zone (W:1023), so the clause acts only when the lunger walks out of the target's zone.
19. **Activation refusals, in order** (16e-3 call 11: a void charge is not offered):
    1. `UnknownUnit`;
    2. `InvalidTarget` for a non-party user (`CombatItems.cs:41-44`);
    3. `NotInCombat`;
    4. `NotYourTurn` (this covers before round 1 and a vacated turn);
    5. `LungingActive` while `Lunging` is not null (before `NoUsesLeft`, the Critic's nit, as more informative);
    6. `NoUsesLeft` when `HeldPayer(... ActiveSet, LungingId)` is null;
    7. `MovementDenied` (`noOwnMovement`);
    8. `NoMovementLeft` at speed 0;
    9. the target: `UnknownUnit`; `InvalidTarget` for self, a unit of the user's faction, or HP 0; `TargetHidden`.

    There is no range or sight check. `DecisionPending` and `RunEnded` are global (`Engine.cs:325-334`). Taking it again after the grant ends is allowed (b2, b3).
20. **Spend and event.** On take: `ItemChargeSpent(unit, payer, "prop.lunging")`, then `LungingGranted(unit, target, payer)`, and `Combat.Lunging = new(target, 0)`. Item ids are `int` (`Events.cs:381`). `LungingGranted` is not a rule event. The client gets `case LungingGranted: return false; // M1-25` (Critic S7: the `default` case warns). An unused grant stays paid (Q5's rule).
21. **The grant ends at the holder's next own-turn weapon attack.** `RecordAttackFacts` clears `Lunging` after its `HoldsTurn` guard (`src/Core/Abilities/Resolution.cs:1440`). That is after the last `Replan` (:1422), not at `AttackDeclared` (the Critic's wording fix). No step can happen while an attack's frame is pending. It is the single attack-facts site (16c-2 call 8): any weapon attack ends it, whatever its target or weapon, and skill contests do not. Turn end ends it through the `StartTurn` reset. Unused squares are lost, with no event.
22. **The lock** (answer 31): `Lunging.LocksAttack(GameState s, UnitId user, UnitId target) -> bool`. It is `s.Combat is { Lunging: { Used: > 0 } g } c && c.HoldsTurn(user) && target != g.Target && s.FindUnit(g.Target) is { Hp: > 0 }`, so it is false out of combat (the tick view and the out-of-combat preview reach `Targetable` with no fight). `AbilityUse.Targetable` refuses `LungingTargetOnly` for an ability with `WeaponAttack` set when any named unit is locked. The check sits straight after `NotInCombat` (`AbilityUse.cs:502-505`), the first of the fight-concept refusals.
    - It covers every own-turn declared weapon attack: the primary, the off-hand attack, and Nick's (a command).
    - A Cleave second (planned in resolution, `Resolution.cs:1578`) is never checked, and the primary at the target has already ended the grant. Skewer's second unit is part of the attack at the named target.
    - Reactions are never commands, and the grant is null on other units' turns. A stale grant between turns locks nothing (the `HoldsTurn` test).
    - Shove and grapple are skill contests, not weapon attacks: never locked, and they do not end the grant.
    - **A target that has died or left lifts the lock** (answer 33a). A target that turns Hidden does **not** lift it (answer 33b), so the holder has no legal weapon attack until the grant ends.
23. **The target still Receives** (answer 32): `Threat.Receives` is unchanged. Kiter's Step against a lunger cannot arise in M1 (both are party-only).
24. **Interplay.**
    - Granted steps feed `SquaresMoved`: they spend Aim and can qualify Lunge (`Resolution.cs:1457-1459`; a fixture rapier).
    - `Driven` skips `Moved`, so Driving never spends the grant. The attack has already ended the grant anyway.
    - Swapping or dropping the item keeps the grant.
    - The planner's `Engine.Step` (`Engine.cs:1065-1072`) also calls `Moved`. That is safe because the command refuses non-party users, so no monster turn carries a grant (the Critic's fix to L22).
    - 16c-2 call 9 is kept: there is no `SquaresMoved <= MovementUsed` check (RMR:1313).
25. **Next step after merge: M1-17** (armour, AC and shields), once Task 11 confirms that every M1-16e Done-when box and both open M1-16 boxes (RM:928 and RM:981) are ticked: M1-17 depends on M1-16. If an M1-16 box stays open, "Next step to start" names that open box instead of M1-17.

**FYIs for the owner** (Task 11 copies them into the README):
- Kiter's Step sits on no M1 item. It is fixture-only until M1-33 or M2's rolled lines (call 14). Forager's Spear has no loot channel until M1-33 (answer 19).
- `rest` pools never refill in M1 (M1-18), so at b1 each property is once per run.
- The Kiter square is picked automatically until M1-25. The order is: a square with no other hostile adjacent first, then the one nearest the line from the mover through the archer, then row-major (call 9).
- Kiter's Step is not triggered by Driving, forced movement, an ally's push, a Hidden mover or another reaction (calls 6 and 7).
- A Disengaged or frightened mover does trigger it. W:1028's "Disengage prevents both" covers the OA and Receive, which strike; Kiter's Step strikes nothing.
- Kiter's Step onto a shrine square raises no shrine decision (call 10, the Driving precedent).
- `whilePoolAtLeastHalf` equals `always` for Kiter's Step in M1 (call 12).
- Lunging's OA clause acts only when the lunger leaves the target's zone (call 18). The target still Receives (answer 32).
- Swapping or dropping the Lunging item keeps a live grant (call 24).
- Once a granted square is used, every own-turn weapon attack must target the named unit until the grant ends. A dead or departed target lifts the lock; a Hidden one does not (answer 33, call 22).

## Corrections to the research

**Binding critic fixes, folded in:**
- **B1:** `CheckMoving` gets no item test and no `items` parameter. The checks move into `ResolveMoveKiter` (call 13). Task 6 pins a Kiter frame whose reactor holds no Kiter item: it loads, and the resume throws.
- **B2:** `whilePoolAtLeastHalf` is accepted and fires on the payer's pool (option a, call 12).
- **B3:**
  - Task 1 lists the version message pins: `PersistenceTests.cs:77`, :86, `DisengageTests.cs:228`, `MovementCostTests.cs:371`.
  - Task 1 lists the three combat JSON tail pins: `CombatStartTests.cs:312`, `RoundMarkStateTests.cs:173`, :184. They move to Task 1 because the field is added there.
  - Task 2 lists `The_four_charge_records_declare_their_pools`'s `holders` (`PropertyRecordTests.cs:399`).
  - The literal count is 60 occurrences on 59 lines in 17 files. `PersistenceTests.cs:253` holds two.
- **S1:** resolved by owner answer 31 as option (b) (call 22).
- **S2:** the Driving pin is its own fact. An enemy-faction hero block wields the Driving item, and a party archer holds Kiter's Step, with a `MoveCommand` control (Task 5).
- **S3:**
  - Task 11 ticks M1-16e's box 2, which is at RM:1745-1753, not RM:1697-1704.
  - RM:937 says "built in M1-16e-4".
  - The M1-16 box (RM:928-937) is ticked only after a stated check that every listed share is built.
- **S4:** call 16's invariants, Task 1's refusal theory, and the `StateDigestTests` row.
- **S5:** moot in M1 and documented (call 18). The ask-me OA rows of synthesis Tasks 11 and 9 are unreachable, because the lunger is party and only party units are asked. They are replaced by `always` OA rows and a `Queries.Provokers` pin.
- **S6:** the 21st field's canonical rows, and "no descriptor = not a reaction" (call 12).
- **S7:** the client case (call 20).
- **S8:** the trigger's authority is W 8 :1018-1021 and :1046-1051 (call 6).

**Citation and shape fixes:**
- `Queries` is a partial class with no `Queries.cs`. `KiterSteppers` and `KiterSquare` go in `src/Core/Queries/Threat.cs`.
- `CommandError` is in `src/Core/Engine/Engine.cs:15`.
- The property record's 21st field is in `PropertyDefinition.WriteCanonical` (feeding `ContentHashes`), not `StateDigest`.
- The Quickdraw payer is in `CombatItems.SwapCost` (:78-109). It reads the **destination** set after Rule 11. `HeldPayer` takes the set as a parameter.
- `ForcedMovement.Neighbours` is private (`ForcedMovement.cs:573`). Task 4 widens it to `internal`.
- `Reactions.Mode` first throws at `rules.Ability` (:46).
- `LungingGranted.Item` is `int`, not `ItemId`.
- The M1-16 Done-when box is RM:928-937. M1-16e's box 2 is RM:1745-1753.
- The `PersistenceTests` header pin is :387, not :386.
- The Driving pin's Kiter square is (5,4), not (5,3) as the plan critique's kiter/F6 had it. With D on (3,2) and K on (4,3), (5,4) scores 0 on the D-K line.
- The planner's safety rests on the party-only command (call 24).
- Synthesis L17 nulled the grant at `Used == 2`. Answer 31 needs it live, so `Used` runs to 2 inclusive (call 16).

---

### Task 1: Save 20, rules 21, the Lunging grant in state

Lead's calls 1 and 16; Critic B3, S4.

**Files:**
- Modify:
  - `src/Core/Combat/CombatState.cs` (record :20-22, doc :5-19);
  - `src/Core/State/GameState.cs` (`CheckCombat` :441-494);
  - `src/Core/Persistence/Snapshot.cs` (doc :57, `CurrentVersion` :93, save :192, load :374-381, `CombatDto` :960-969);
  - `src/Core/State/StateDigest.cs` (`CombatRecord` :270-283);
  - `src/Core/Items/PropertyRules.cs` (`LungingId`, `LungingSquares` only; `KitersStepId` comes in Task 2);
  - `src/Core/Run/Versions.cs` (:20, :33).
- Test: the version pins below, `tests/Core.Tests/RoundMarkStateTests.cs`, `tests/Core.Tests/CombatStartTests.cs`, `tests/Core.Tests/StateDigestTests.cs`.

**Interfaces:**
- Produces: `public sealed record LungingGrant(UnitId Target, int Used)`; `CombatState(..., ImmutableArray<UnitId> LungeUsed = default, LungingGrant? Lunging = null)`; `PropertyRules.LungingId = "prop.lunging"`, `PropertyRules.LungingSquares = 2`.
- Produces: `CheckCombat` refusals, each with the param `combat`:
  - `Invalid combat: lunging must be null before round 1; no unit has had a turn.`
  - `Invalid combat: lunging has used {u} squares; it is 0 to 2.`
  - `Invalid combat: lunging names unit {id}, which holds the turn.`

- [ ] **Step 1: Write the failing tests.**
  - **Combat JSON tail pins (Critic B3)**, each gains `,\"lunging\":null` before the closing `}`:
    - `CombatStartTests.cs:312` → `...\"lungeUsed\":[],\"lunging\":null}`;
    - `RoundMarkStateTests.cs:173` → `...\"lungeUsed\":[3],\"lunging\":null}`;
    - `RoundMarkStateTests.cs:184` → `\"turnStartAdjacent\":[],\"lungeUsed\":[],\"lunging\":null}`.
  - A new helper `private static GameState Granted() => Listed() with { Combat = Listed().Combat! with { Lunging = new LungingGrant(new UnitId(3), 1) } };`. `Listed()` is unchanged, so the :173 tail still reads `"lunging":null`.
  - `RoundMarkStateTests.The_grant_round_trips_and_reaches_the_digest`: on `Granted()`.
    - Assert the JSON contains `"lungeUsed":[3],"lunging":{"target":3,"used":1}}`. The load is equal, the digests are equal, and save(load) equals the JSON.
    - The digest differs for `Lunging = null`, for `new(new UnitId(2), 1)` and for `new(new UnitId(3), 2)`.
    - `new CombatState([P1], 0, 1).Lunging` is null.
  - `RoundMarkStateTests.Bad_grants_are_refused` (theory, the `Bad_own_turn_lists_are_refused` shape. The non-held rows edit `Snapshot.Save(Granted())`; the held row edits `CombatStartTests.Saved()`, whose save holds `"lunging":null`. Each is a `SnapshotFormatException` whose message contains `lunging`):
    - `,"lunging":{"target":3,"used":1}` → `` (the key missing);
    - `"lunging":{"target":3,"used":1}` → `"lunging":{"target":3,"used":-1}`;
    - → `"lunging":{"target":3,"used":3}`;
    - → `"lunging":{"target":1,"used":1}` (P1 holds the turn), message also contains "holds the turn";
    - on `CombatStartTests.Saved()` (the held opener), `"lunging":null` → `"lunging":{"target":3,"used":0}` (before round 1).
  - `RoundMarkStateTests.A_stale_grant_between_turns_loads`: `new CombatState([P1, P2, E3], 1, 2, TurnVacated: true, Lunging: new(new UnitId(2), 2))` round-trips with equal digests (S4: the next unit may be the target).
  - `StateDigestTests` changed rows (:155-166): add `s with { Combat = combat with { Lunging = new LungingGrant(new(2), 0) } }`. Unit 1 holds the turn there (:149), so target 2 keeps the row a valid state.
  - **Version pins (Critic B3), changed in this order so no literal moves twice:**
    1. "newer" literals 20 → 21 and the current one 19 → 20, in `PersistenceTests`:
       - :74 becomes `Replace("\"version\":20", "\"version\":21")`; :76 `Assert.Equal(21, ex.Found)`;
       - :145-146 `{"version":21,"map":42}` and 21;
       - :253 `[InlineData("\"version\":20", "\"version\":21,\"version\":20")]`;
       - :302-303 `{"version":21,...}` and 21.
    2. Every remaining `"version\":19` literal → 20: 57 occurrences in 17 files. That is `AbilityShapeTests` 1, `AskMeTests` 1, `CombatStartTests` 2, `CommandLogTests` 1, `DisengageTests` 2, `HeldEventsTests` 2, `HitPointStateTests` 2, `ItemPersistenceTests` 6, `LockoutStateTests` 2, `MovementCostTests` 2, `PersistenceTests` 18, `ReactionTests` 1, `RunStateTests` 2, `TurnIdTests` 8, `TurnTests` 4, `UnitStateTests` 2, `UseAbilityTests` 1. Re-grep `version\\":19` afterwards: 0 hits (items 5 and 6 then add the only two).
    3. Message pins "version 19" → 20: `PersistenceTests.cs:77` ("this build reads up to version 20"), :86 ("(it reads version 20)"), `DisengageTests.cs:228`, `MovementCostTests.cs:371`.
    4. `PersistenceTests.cs:387`: `Assert.Equal(20, header.SaveVersion)`.
    5. `PersistenceTests.Older_versions_are_a_version_error` (:89-96): add `[InlineData("{\"version\":19}", 19)]`.
    6. `TurnIdTests`: add `A_version_19_save_is_refused` after `A_version_18_save_is_refused` (:200-208), the same shape: `StartsWith("{\"version\":20,")`, replace with `{\"version\":19,`, `Assert.Equal(19, ...Found)`.
    7. `RunConfigTests` (:195-199): rename to `Gen_version_is_one_and_rules_version_is_twenty_one`, with `Assert.Equal(21, RulesVersion.Current)`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter "FullyQualifiedName~RoundMarkStateTests|FullyQualifiedName~CombatStartTests|FullyQualifiedName~PersistenceTests|FullyQualifiedName~RunConfigTests|FullyQualifiedName~TurnIdTests"`. Expected: FAIL (compile: no `Lunging`; then saves write version 19 and no `lunging` key).
- [ ] **Step 3: Implement** the record, its invariants (after `CheckOwnTurnList` at :493, checked before round 1 first, then `Used`, then the holder; the holder check is `combat.Lunging is { } g && !combat.BeforeRound1 && !combat.TurnVacated && g.Target == combat.CurrentUnit`, `CheckOwnTurnList`'s guard, so it never reads `CurrentUnit` past the end of the order), the DTO and load, the digest, both version bumps with their doc lines and the two constants. The `CombatState` doc gains: "`Lunging` is the turn holder's Lunging grant (M1-16e-4): null before round 1; `Used` 0 to 2; it may survive a vacated turn until the next turn start."
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Combat/CombatState.cs src/Core/State/GameState.cs src/Core/Persistence/Snapshot.cs src/Core/State/StateDigest.cs src/Core/Items/PropertyRules.cs src/Core/Run/Versions.cs tests/Core.Tests/RoundMarkStateTests.cs tests/Core.Tests/CombatStartTests.cs tests/Core.Tests/StateDigestTests.cs tests/Core.Tests/PersistenceTests.cs tests/Core.Tests/TurnIdTests.cs tests/Core.Tests/RunConfigTests.cs tests/Core.Tests/AbilityShapeTests.cs tests/Core.Tests/AskMeTests.cs tests/Core.Tests/CommandLogTests.cs tests/Core.Tests/DisengageTests.cs tests/Core.Tests/HeldEventsTests.cs tests/Core.Tests/HitPointStateTests.cs tests/Core.Tests/ItemPersistenceTests.cs tests/Core.Tests/LockoutStateTests.cs tests/Core.Tests/MovementCostTests.cs tests/Core.Tests/ReactionTests.cs tests/Core.Tests/RunStateTests.cs tests/Core.Tests/TurnTests.cs tests/Core.Tests/UnitStateTests.cs tests/Core.Tests/UseAbilityTests.cs
  git commit -m "M1-16e-4: save 20 and rules 21, the Lunging grant in state" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 2: Pools, strings, fixtures and the held payer

Lead's calls 2-5; Critic B3 (holders), R1 of the records report.

**Files:**
- Modify: `content/items/properties.json` (:22, :26); `content/strings/en.json` (:162, :170); `src/Core/Items/PropertyRules.cs` (`KitersStepId`); `src/Core/Items/ItemPools.cs` (`HeldPayer`); `src/Core/Items/CombatItems.cs` (`SwapCost` :101-107); `src/Core/Content/ContentHashes.g.cs` (regenerated); `tests/Core.Tests/ChargeFixtures.cs`.
- Test: `tests/Core.Tests/PropertyRecordTests.cs`, `tests/Core.Tests/ItemPoolTests.cs`, `tests/Core.Tests/QuickdrawTests.cs` (stays green).

**Interfaces:**
- Produces: `PropertyRules.KitersStepId = "prop.kiters_step"`. `internal static int? ItemPools.HeldPayer(RulesContext rules, GameState s, UnitId unit, WeaponSetId set, string propertyId)`: the item at `WeaponSetSlot(unit, set, Hand.Main)`, then `Hand.Off` (`Inventory.At`), whose `Current(..., propertyId) is >= 1`; null for an unknown unit or none.
- Produces (tests): `ChargeFixtures.KitersCrossbow = "item.weapon.test_kiters_crossbow"` (`item.weapon.light_crossbow`, common, `prop.kiters_step`); `LungingDagger = "item.weapon.test_lunging_dagger"` (dagger, common, `prop.lunging`); `LungingRapier = "item.weapon.test_lunging_rapier"` (rapier, common, `prop.lunging`); `LungingHandaxe = "item.weapon.test_lunging_handaxe"` (handaxe, common, `prop.lunging`; `family.handaxe` has `verb.cleave`). Each is appended to `Edits` with `PropertyFixtures.Notable`.

- [ ] **Step 1: Write the failing tests.**
  - `PropertyRecordTests.The_four_charge_records_declare_their_pools` → rename to `The_charge_records_declare_their_pools`. Add to `holders` (:399) `"prop.kiters_step"` and `"prop.lunging"`, kept ordinal. Assert:
    - Kiter's Step `Pool == new PropertyPool(RefillTag.Rest, null)`, band uses `{1, 1, 2}`, `Grants` null;
    - Lunging `Pool == (Rest, null)`, band uses `{1, 2, 2}`, `Grants` null;
    - `PropertyRules.KitersStepId == "prop.kiters_step"`, `LungingId == "prop.lunging"`, `LungingSquares == 2`.
  - **Retarget the two pins that inject `bands` into Lunging** (R1: Lunging now has its own `bands`), to `prop.long_haft` anchored on `"reachUp": {"cap": 2, "capMinReach2": 3}`, appending `, "bands": {"b1": {}, "b2": {}, "b3": {}}`. Each gets a comment naming the cause:
    - `Bands_without_rangeUp_are_refused` (:348-350): field `bands`;
    - `The_pool_refusals_name_their_rule`'s third assertion (:458-463): message contains "bands are given only with rangeUp or a pool.".
  - `ItemPoolTests.Kiters_step_max_is_1_1_2_by_band`: a party unit at level 1, 5 and 9 holding `KitersCrossbow` in its active main hand. `ItemPools.Max(..., KitersStepId)` is 1, 1, 2.
  - `ItemPoolTests.Lunging_max_is_1_2_2_by_band`: the same for `item.weapon.foragers_spear` and `LungingId`: 1, 2, 2.
  - `ItemPoolTests.Held_payer_is_the_main_hand_then_the_off_hand`: `LungingDagger` in both hands of set A.
    - `HeldPayer(... A, LungingId)` is the main-hand id.
    - After spending the main one, it is the off-hand id.
    - After spending both, it is null.
    - It is null for set B (empty), and null for `prop.kiters_step`.
  - `PropertyRecordTests.ChargeFixtures_load`: also holds the four new items. `Properties.Of` gives `[prop.kiters_step]` for `KitersCrossbow` and `[prop.lunging]` for the other three.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~PropertyRecordTests|FullyQualifiedName~ItemPoolTests"`. Expected: FAIL (no pools; no `HeldPayer`).
- [ ] **Step 3: Implement** the two records (new keys after the existing ones), the strings (lead's call 4, exact text), the id, `HeldPayer`, `SwapCost`'s loop through `HeldPayer(rules, s, unit, destination, QuickdrawId)`, and the fixtures. Run `content-hashes` and `stream-handles`.
- [ ] **Step 4: Run** the whole suite (Quickdraw is the payer refactor's regression guard). Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add content/items/properties.json content/strings/en.json src/Core/Items/PropertyRules.cs src/Core/Items/ItemPools.cs src/Core/Items/CombatItems.cs src/Core/Content/ContentHashes.g.cs tests/Core.Tests/ChargeFixtures.cs tests/Core.Tests/PropertyRecordTests.cs tests/Core.Tests/ItemPoolTests.cs
  git commit -m "M1-16e-4: movement pools, strings, fixtures and the held payer" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 3: Kiter's Step's reaction descriptor and setting

Lead's call 12; owner answer 30; Critic B2, S6.

**Files:**
- Modify:
  - `src/Core/Items/PropertyDefinition.cs` (record :200-221, canonical :222-249, kind doc, `ReadProperty`, DTOs);
  - `src/Core/Abilities/Reactions.cs` (`Mode` :36-50, `CheckSetting` :459-493);
  - `content/items/properties.json` (:22: `"reaction": {"policy": "always"}` after `bands`);
  - `src/Core/Content/ContentHashes.g.cs`.
- Test: `tests/Core.Tests/PropertyRecordTests.cs`, `tests/Core.Tests/ReactionTests.cs`.

**Interfaces:**
- Produces: `public sealed record PropertyReaction(ReactionMode Policy) : ICanonical` (`BeginRecord(1)`, enum at 0). `PropertyDefinition(..., PropertyGrant? Grants = null, PropertyReaction? Reaction = null)`, canonical `BeginRecord(21)`, `OptionalRecord(20, Reaction)`.
- Produces: DTO key `reaction {policy}`. Refusals at `$.properties[i].reaction…`:
  - `reaction` without the `reaction` effect kind: field `reaction`, "a reaction policy needs the reaction effect kind.";
  - `policy` missing or not a `ReactionMode` name: field `reaction.policy`;
  - `ifItChangesOutcome`: field `reaction.policy`, "a property reaction has no roll.";
  - `askMe`: field `reaction.policy`, "a property's data policy is automatic; askMe is a party unit's own setting.";
  - `whilePoolAtLeastHalf` on a record with no `pool`: field `reaction.policy`, "a property with no pool, so whilePoolAtLeastHalf could never fire.".
- Produces: `Reactions.Mode` returns the override, else `Reaction.Policy`, for a property id with a descriptor. A property id with none throws `ArgumentException` "Property \"{id}\" is not a reaction.". `CheckSetting`'s property branch follows lead's call 12, in that order.
- Produces: `internal static bool Reactions.PropertyPoolAtLeastHalf(RulesContext rules, GameState s, ItemInstance payer, string propertyId)`: `Current >= IntMath.FloorDiv(checked(Max + 1), 2)`; false when `Max` is null.

- [ ] **Step 1: Write the failing tests.**
  - `PropertyRecordTests.Kiters_step_declares_an_always_reaction`: `Property("prop.kiters_step").Reaction == new PropertyReaction(ReactionMode.Always)`. Every other record's `Reaction` is null.
  - `PropertyRecordTests.A_reaction_descriptor_refusal_is_refused` (theory, `Refused("prop.kiters_step", from, to, field)`):
    - `"effectKinds": ["reaction", "selfMove"]` → `["selfMove"]`, field `reaction`;
    - `"policy": "always"` → `"policy": "ifItChangesOutcome"`, field `reaction.policy`;
    - → `"policy": "sometimes"`, field `reaction.policy`;
    - `{"policy": "always"}` → `{}`, field `reaction.policy`;
    - `"policy": "always"` → `"policy": "askMe"`, field `reaction.policy`;
    - on `prop.parrying`, `"effectKinds": ["reaction"]` → `"effectKinds": ["reaction"], "reaction": {"policy": "whilePoolAtLeastHalf"}`, field `reaction.policy`.
  - Every Kiter's Step `ReactionTests` row below uses `private static readonly RulesContext KiterRules = ChargeFixtures.Rules();`. It holds the repository property records and `ChargeFixtures.KitersCrossbow`. Pass it explicitly to `Reactions.Mode`, `Reactions.CheckSetting`, `Reactions.PropertyPoolAtLeastHalf` and `Apply`/`Ok(..., KiterRules)`, because the class default `Rules` (`ReactionTests.cs:33-48`) holds no property records.
  - `PropertyRecordTests.Every_field_changes_the_canonical_bytes` (:527-597, S6): add `d with { Reaction = new PropertyReaction(ReactionMode.Always) }`. Add `kiter with { Reaction = new PropertyReaction(ReactionMode.Never) }` and `kiter with { Reaction = null }` against `Property("prop.kiters_step")`'s bytes.
  - `ReactionTests.Mode_reads_the_property_default`:
    - a party unit with no setting gives `Always` for `prop.kiters_step`;
    - with a `Never` setting it gives `Never`;
    - `Mode(..., "prop.lunging")` and `Mode(..., "prop.parrying")` throw `ArgumentException` containing "is not a reaction".
  - `ReactionTests.Kiters_step_setting_rows` (theory on `Reactions.CheckSetting`, the unit holding no Kiter item unless stated):
    - party `Never`, `Always`, `AskMe`, `WhilePoolAtLeastHalf` → `None`;
    - a monster `AskMe` → `AskMeIsPartyOnly`;
    - party `IfItChangesOutcome` → `PolicyNeedsRoll`;
    - `prop.lunging` `Always` → `NotAReaction`;
    - `prop.parrying` `Always` → `NotAReaction`;
    - `prop.nonesuch` → `UnknownAbility` (**pin: passes at HEAD**).
  - `ReactionTests.A_Kiters_step_setting_is_stored_and_saved`: `Engine.Apply(s, new SetReactionPolicyCommand(K, "prop.kiters_step", ReactionMode.Never), R)` is Ok. `K.Reactions` holds the setting, and the save round-trips with an equal digest (no save change).
  - `ReactionTests.Property_pool_at_least_half_rounds_up`: a `KitersCrossbow` held at level 9 (max 2). It is true at current 2 and 1, and false at 0. At level 1 (max 1) it is true at 1.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~PropertyRecordTests|FullyQualifiedName~ReactionTests"`. Expected: FAIL.
- [ ] **Step 3: Implement**; run `content-hashes` and `stream-handles`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Items/PropertyDefinition.cs src/Core/Abilities/Reactions.cs content/items/properties.json src/Core/Content/ContentHashes.g.cs tests/Core.Tests/PropertyRecordTests.cs tests/Core.Tests/ReactionTests.cs
  git commit -m "M1-16e-4: Kiter's Step reaction policy on the property record" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 4: Kiter's Step offer and square (pure queries)

Lead's calls 6-9.

**Files:**
- Modify: `src/Core/Queries/Threat.cs` (after `Receives` :217-230; `Queries` partial :13); `src/Core/Combat/ForcedMovement.cs` (`Neighbours` :573 → `internal`).
- Create: `tests/Core.Tests/KitersStepTests.cs` (scenes on `ChargeFixtures.Rules()`: party archer K with `KitersCrossbow` in its active main hand, enemy E).

**Interfaces:**
- Produces:
  - `internal static bool Threat.KiterOffered(RulesContext rules, GameState s, Unit mover, Unit holder, GridPos from, UnitId? dragged)`: calls 6-8, judged on the state after the step. Reads no policy and draws nothing.
  - `public static ImmutableArray<UnitId> Queries.KiterSteppers(RulesContext rules, GameState s, UnitId mover, Direction dir, bool drag)`: as `Receivers` (`from = mover.Pos.Step(dir.Opposite())`, `dragged` likewise), every unit for which `KiterOffered` holds, in id order.
  - `public static GridPos? Queries.KiterSquare(RulesContext rules, GameState s, UnitId holder, UnitId mover)`: the algorithm below; null for a unit not in the state.
- [ ] **Step 1: Write the failing tests** (`KitersStepTests`; open 7×5 map; K at (3,2); E's step is east from (1,2) to (2,2)). As in `ReceiversTests` (`ReceiversTests.cs:103`), every Task 4 row places E directly on the square it stepped into (E on (2,2), `dir = Direction.E`, so `from` is (1,2)), out of combat. No row runs a `MoveCommand`: from Task 5 on, a combat move's Kiter walk would move K before the query is read.
  - `Stepping_adjacent_from_outside_triggers`: after E's step to (2,2) from (1,2), `KiterSteppers(R, s, E, Direction.E, false)` is `[K]`.
  - `Adjacent_to_adjacent_does_not`: E at (2,1) steps S to (2,2) (from is at distance 1) → empty.
  - `A_Hidden_mover_does_not` (E holds `cond.hidden`) → empty. `A_Disengaged_mover_does` (`Budget.Disengaged`) → `[K]`.
  - `A_holder_that_cannot_step_is_not_offered` (theory, each → empty): reaction used; `noReaction` (a held flag); Prone (`crawling`); Grappled (speed 0); holding a grapple; `noOwnMovement`; pool spent (`ChargeFixtures.Spend`); the crossbow in set B with A active; the crossbow in the pack; K at HP 0; K of the enemy faction with a party mover.
  - `The_square_pick_is_deterministic` (theory; E stands at (2,2), K at (3,2); the expected `KiterSquare`):
    - "on the line": nothing else on the map → (4,2) (score 0 beats row-major (4,1));
    - "clear of other hostiles": a second enemy G at (5,1) → (4,3) (both (4,1) and (4,2) are next to G);
    - "row-major on a tie": an ally at (4,2) → (4,1) ((4,1) and (4,3) both score 1);
    - "none": walls at (4,1), (4,2), (4,3) → null.
  - `No_legal_square_is_not_offered`: the "none" scene. `KiterOffered` is false and `KiterSteppers` is empty.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~KitersStepTests`. Expected: FAIL (no such members).
- [ ] **Step 3: Implement.** `KiterOffered` is calls 6-8 as one conjunction (mover Hidden through `CoreConditions.HoldsHidden`; gates as `DriveSquare`'s, `WeaponAttack.cs:353-359`). The square pick is not determined by the tests' four rows alone, so it is given:
  ```csharp
  // Lead's call 9: the holder's 8 neighbours in row-major order (ForcedMovement.Neighbours); legal (CheckStep None, no
  // step toward fear) and at distance 2 or more from the mover. Rank: adjacent to no other living hostile first, then
  // nearest the line from the mover through the holder (LineWalk's cross product, ForcedMovement.cs:452), then row-major.
  if (s.FindUnit(holder) is not { } h || s.FindUnit(mover) is not { } m) return null;
  GridPos? pick = null; bool pickClear = false; long pickScore = long.MaxValue;
  long dx = checked((long)h.Pos.X - m.Pos.X), dy = checked((long)h.Pos.Y - m.Pos.Y);
  foreach (var n in ForcedMovement.Neighbours(h.Pos))
  {
      if (Engine.CheckStep(s, h, ForcedMovement.DirectionOf(h.Pos, n)) != CommandError.None
          || CoreConditions.StepTowardFear(rules, s, h, n) || GridPos.Distance(n, m.Pos) < 2) continue;
      bool clear = true;
      foreach (var u in s.Units)
          if (u.Id != h.Id && u.Faction != h.Faction && u.Hp > 0 && GridPos.Distance(u.Pos, n) == 1) { clear = false; break; }
      long score = Math.Abs(checked((dx * ((long)n.Y - m.Pos.Y)) - (dy * ((long)n.X - m.Pos.X))));
      if (pick is null || (clear && !pickClear) || (clear == pickClear && score < pickScore))
      { pick = n; pickClear = clear; pickScore = score; }
  }
  return pick;
  ```
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Queries/Threat.cs src/Core/Combat/ForcedMovement.cs tests/Core.Tests/KitersStepTests.cs
  git commit -m "M1-16e-4: Kiter's Step offer and square" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 5: The Kiter walk, both sites, and the negative pins

Lead's calls 6, 10, 11 and 12 (the non-ask modes); Review Focus 2 and 5; Critic S2.

**Files:**
- Modify: `src/Core/Engine/Engine.cs` (`Walked` :848-860 and its comment :838-847; `ResolveMoveReceive` :1766-1767 and doc :1683-1705; new `KiterWalk` and `KiterStepped` after `Received` :910-921; `ApplyMove` doc :810-821).
- Test: `tests/Core.Tests/KitersStepTests.cs`, `tests/Core.Tests/DrivingTests.cs`.

**Interfaces:**
- Consumes: Task 3's `Reactions.Mode`/`PropertyPoolAtLeastHalf`; Task 4's `KiterSteppers`, `KiterOffered`, `KiterSquare`; Task 2's `HeldPayer`.
- Produces:
  - `internal static GameState Engine.KiterWalk(RulesContext rules, GameState s, MoveCommand move, GridPos start, ImmutableArray<UnitId> holders, ImmutableArray<GameEvent>.Builder events)`: lead's call 11. In this task `AskMe` skips. Task 6 makes it suspend.
  - `private static GameState Engine.KiterStepped(RulesContext rules, GameState s, UnitId holder, UnitId mover, ImmutableArray<GameEvent>.Builder events)`: lead's call 10. It throws `InvalidOperationException` when the square or payer is null.
  - The payer instance is `Inventory.Find(s, ItemPools.HeldPayer(...)!.Value)!` (`Inventory.cs:19`; `KiterOffered` has already proved the id non-null). The walk's `whilePoolAtLeastHalf` branch passes it to `PropertyPoolAtLeastHalf`, and `KiterStepped` reads it the same way for `ItemPools.Spend`.
  - Both call sites: `next = KiterWalk(rules, next, move, start, Queries.KiterSteppers(rules, next, move.Unit, move.Dir, move.Drag), events);` between the Receive walk and `ShrineAfter`. In `ResolveMoveReceive` the move is `new MoveCommand(mover.Id, frame.Dir, frame.Drag)`.
- [ ] **Step 1: Write the failing tests** (`KitersStepTests`, Task 4's scene, in combat on E's turn, E moving by `MoveCommand`; assert `Reactions.Mode(R, s, K, KitersStepId) == Always` once):
  - `A_hostile_stepping_adjacent_is_stepped_away_from`: E's step to (2,2). After E's `UnitMoved(E, (1,2), (2,2))`, the events run exactly `ReactionTaken(K, "prop.kiters_step")`, `ItemChargeSpent(K, bow, "prop.kiters_step")`, `UnitMoved(K, (3,2), (4,2))`. Then `K.Budget.ReactionUsed`, `ItemPools.Current(...) == 0`, and E is still on (2,2) with `MovementUsed == 2` (its own two steps from (0,2); K's step charges E nothing). K's `MovementUsed` and `SquaresMoved` are unchanged.
  - `The_step_provokes_no_OA_no_Receive_no_shrine` (theory "oa", "receive", "shrine"):
    - oa: an enemy swordsman with a `leaveZone` reaction next to K's square (3,2) and not next to (4,2);
    - receive: an enemy-faction pikeman hero block (Strength 1) whose reach-2 ring holds (4,2) and not (3,2);
    - shrine: a shrine on (4,2).
    - Each first asserts that the step happened (`UnitMoved(K, (3,2), (4,2))` and `ReactionTaken(K, PropertyRules.KitersStepId)` in the events), then no `ReactionTaken` from the third unit and no `DecisionRequested`. A control per row: K walking (3,2)→(4,2) by `MoveCommand` on its own turn draws the OA, the Receive or the decision.
  - `The_step_does_not_count_as_moved`: the same two step asserts first; then K's `MovementUsed` and `SquaresMoved` are unchanged (0 and 0).
  - `A_policy_other_than_always_or_half_skips` (theory: `Never`; `IfItChangesOutcome` set by hand) → no K events, nothing spent. `WhilePoolAtLeastHalf` fires as `always` (at b1).
  - `Receive_resolves_before_Kiters_Step`: a party pikeman P (Strength 1, reach-2 ring holds (2,2)) under `always` and K. The events have P's `ReactionTaken(P, "verb.receive")` before K's.
  - `A_Keep_Back_push_skips_Kiters_Step_and_the_shrine`: P holds `ChargeFixtures.KeepBackPike` (`OffTurnOnHit = Always`), its Receive hits and pushes E off (2,2), and (2,2) holds a shrine. There is no K event and no `DecisionRequested`, and K's pool is unspent (**pin: passes at HEAD**; positive control: the next row).
  - `A_blocked_Keep_Back_still_lets_Kiters_Step_fire` (the `KeepBackTests.cs:193` scene plus K): K steps.
  - `A_Receive_kill_skips_it`: P's Receive kills E (HP 1) → no K event (**pin: passes at HEAD**; positive control `A_hostile_stepping_adjacent_is_stepped_away_from`).
  - `A_displacing_OA_cancels_the_step_so_no_trigger`: an OA Push (`KeepBackPike` OA, or the `ReactionReplayTests.An_OA_with_Push_replays_identically` scene) moves E off its start square → no `UnitMoved(E)` and no K event (**pin: passes at HEAD**; same control).
  - `An_earlier_kiter_can_take_a_later_kiters_only_square` (Task 4's open 7×5 map):
    - two kiters, K1 (lower id) at (3,1) and K2 at (3,3);
    - walls on (2,0), (3,0), (4,0), (2,4), (3,4) and (4,4);
    - itemless party fillers (plain fixture heroes: no Kiter item, no reach or `leaveZone` weapon) on (4,1) and (4,3). They are units, not walls: `CheckStep`'s corner rule (`Engine.cs:1506-1512`) reads only the map, so the diagonals into (4,2) stay legal;
    - before E moves, `Queries.KiterSquare(R, s0, K2, E)` is (4,2) with E placed on (2,2), so the row cannot pass vacuously;
    - E steps E from (1,2) to (2,2), adjacent to both. K1 steps to (4,2). K2 is not stepped: `KiterSquare(K2)` is now null, its pool is unspent and `ReactionUsed` is false;
    - control: the same scene without K1 steps K2 to (4,2).
  - `An_ask_me_Receive_resume_reaches_Kiters_Step`: P on `AskMe`, K default. Answering P's decision (Take or Decline) yields K's three events in the answer's events, before any shrine decision.
  - `Monsters_never_step`: an enemy-faction holder of `KitersCrossbow` and a party mover → no step (**pin:** the party gate; control: the same scene with factions swapped steps).
  - `An_allys_push_never_triggers`: an ally's Push (`act.attack` with a Push weapon on the ally's turn) moves E from (1,2) to (2,2) → no K event. Control: the same E reaching (2,2) by its own `MoveCommand` steps K.
  - `Out_of_combat_a_move_never_triggers`: the scene with no fight, E's move a tick → no K event (**pin: passes at HEAD**; control `A_hostile_stepping_adjacent_is_stepped_away_from`).
  - `DrivingTests.Driving_never_triggers_Kiters_Step` (S2, a new fact beside `The_step_draws_no_OA_no_Receive_no_shrine` :227-231):
    - rules: `private static readonly RulesContext KR = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity()]);` (it holds `SignatureFixtures`' Driving warhammer too), passed through `Scene`'s `rules:` parameter and every `Use`/`Step` call. `DrivingTests.R` (:37) holds no Kiter item;
    - D, an enemy hero block (Strength 2) with `SignatureFixtures.DrivingWarhammer` (plain Driving; the Thunderous fixture would add an unrelated on-hit path), on its turn at (2,2). The party target T at (3,2) is pushed to (4,2), and D drives into (3,2). K (`KitersCrossbow`, party, level 1) at (4,3) is next to (3,2) and at distance 2 from (2,2); its Kiter square is (5,4);
    - the control: the same scene without T, where D's `MoveCommand` E fires K's three events;
    - the row: `UnitMoved(D, (2,2), (3,2))` is present; there is no `ReactionTaken(K, PropertyRules.KitersStepId)`; K is still on (4,3), `ReactionUsed` is false and the Kiter pool is unspent.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~KitersStepTests|FullyQualifiedName~DrivingTests"`. Expected: FAIL (no step happens). The rows marked **pin** pass.
- [ ] **Step 3: Implement** both functions and the two call sites. The `Walked` and `ResolveMoveReceive` docs gain the fourth stage.
- [ ] **Step 4: Run** the whole suite (`KeepBackTests`, `AskMeMoveTests` and `ReceiveTests` unchanged). Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Engine/Engine.cs tests/Core.Tests/KitersStepTests.cs tests/Core.Tests/DrivingTests.cs
  git commit -m "M1-16e-4: the Kiter walk after Receive" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

**Checkpoint A:** whole suite and client build; reviewer: Review Focus 2 and 5.

### Task 6: The ask-me Kiter frame

Lead's calls 12 and 13; Critic B1; Review Focus 1.

**Files:**
- Modify: `src/Core/State/GameState.cs` (`CheckMoving` :910-930 and doc :840-852); `src/Core/Engine/Engine.cs` (`KiterWalk`'s `AskMe` branch; `ResolveMoveReaction` :1617-1622 and doc :1595-1615; new `ResolveMoveKiter` after `ResolveMoveReceive`); `src/Core/Engine/MoveFrame.cs` (the `MovePhase.Enter` summary :15 and the record doc :28-35: "... asked about Receive (`verb.receive`) or Kiter's Step (`prop.kiters_step`, answered by `ResolveMoveKiter`) ...").
- Test: `tests/Core.Tests/MoveFramePersistenceTests.cs`, `tests/Core.Tests/AskMeMoveTests.cs`.

**Interfaces:**
- Produces: `CheckMoving` refusals:
  - an Enter frame whose candidate is neither: `Invalid move frame: an Enter frame must ask about 'verb.receive' or 'prop.kiters_step', not '{c}'.`;
  - a Leave frame with `prop.kiters_step`: `Invalid move frame: a Leave frame cannot ask about 'prop.kiters_step'.`.
- Produces: `private static StepResult ResolveMoveKiter(GameState state, MoveFrame frame, PendingDecision pending, int option, RulesContext rules)`. It re-checks in this order, each a throw:
  1. `prop.kiters_step` is a property with a `Reaction` descriptor;
  2. the mover and the reactor are in the state;
  3. `start` is rebuilt and the drag checked, as `ResolveMoveReceive` does (:1719-1739);
  4. `Threat.KiterOffered(rules, cleared, mover, reactor, start, dragged)`, which includes the payer and the square: "Reactor {r} is not offered Kiter's Step on the suspended step of mover {m}.".

  Then `DecisionResolved`. Take is `KiterStepped`; decline spends nothing. The later holders are `KiterSteppers` on the cleared state with ids above the reactor's, walked with `KiterWalk`. Last is `ShrineAfter(entered)`.
- [ ] **Step 1: Write the failing tests.**
  - `MoveFramePersistenceTests.Bad_move_frames_are_format_errors` (:201-268). The rows "Enter with the OA candidate" (:232) and "Leave with Receive" (:233) keep throwing. Add the row `("Leave with Kiter's Step", WithUnit(asked, P2, u => u with { Abilities = Sorted([.. u.Abilities, PropertyRules.KitersStepId]) }) with { Moving = f with { Candidate = PropertyRules.KitersStepId } })`, commented "P2 holds the id, so only the explicit Leave refusal can throw" (the :229-233 precedent; without it the HEAD "does not hold" branch, `GameState.cs:928-931`, throws first), and assert the message contains "a Leave frame cannot ask about 'prop.kiters_step'". After the "sound frame passes" block, add: `asked with { Moving = f with { Phase = MovePhase.Enter, Candidate = PropertyRules.KitersStepId, Dir = Direction.E } }` passes `Check` and round-trips with `Phase == Enter`, though P2 holds no Kiter item (B1).
  - `MoveFramePersistenceTests.A_resumed_Kiter_frame_whose_reactor_holds_no_Kiter_item_throws`: that loaded frame (with `Dir = Direction.E`, the rebuilt start is (1,2): walkable and at distance 2 from P2, with E3 on (2,2) next to P2; P2 is party, unused, alive and ungated, so only the missing payer fails the offer), answered, throws `InvalidOperationException` containing "is not offered Kiter's Step".
  - `MoveFramePersistenceTests.A_Kiter_frame_saves_loads_and_resumes_to_the_same_result` (the shape of `An_enter_frame_saves_loads_and_resumes_to_the_same_result` :519, on `ChargeFixtures.Rules()` and `KitersStepTests`' scene with K set to `AskMe` by `SetReactionPolicyCommand`): Take and Decline each give an equal save text and digest, direct or through save/load.
  - The `AskMeMoveTests` Kiter rows use `KR = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity(), AbilityFixtures.Opportunity(OaAsk, ReactionMode.AskMe)], <RR's MovedMark/EndedMark/MovedWatch/EndedWatch effect records>)`, so `KitersCrossbow` is present and the held-events row has dispatchable events (`RR`, :435, holds no Kiter item).
  - `AskMeMoveTests.An_ask_me_Kiters_Step_suspends_after_the_step`: K on `AskMe`. E's command ends with `DecisionRequested` for K (kind `Reaction`, options `[0, 1]`, source K's square). `Moving` is the Enter frame with candidate `prop.kiters_step`. There is no `UnitMoved(K)`, the pool is unspent and `ReactionUsed` is false.
  - `.Taking_it_steps_and_spends`: answering 1 gives the three events of Task 5's first row after `DecisionResolved`.
  - `.Declining_spends_nothing_and_walks_on`: two kiters, K1 `AskMe` and K2 `Always`. Declining K1 leaves K1 unchanged, and K2 steps.
  - `.An_ask_me_Receive_then_an_ask_me_Kiters_Step_ask_in_turn`: P and K both `AskMe`. The first decision is P's (candidate `verb.receive`). Answering it gives a second `DecisionRequested` for K (candidate `prop.kiters_step`). Answering that ends with `Pending` and `Moving` null. The held events dispatch once (the shape of :624).
  - `.An_ask_me_Kiters_Step_on_a_shrine_defers_the_shrine_to_the_answer` (E enters a shrine square; the shape of :725): no shrine decision while K's frame is pending; it comes after the answer, once.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~MoveFramePersistenceTests|FullyQualifiedName~AskMeMoveTests"`. Expected: FAIL (the Enter frame is refused; `AskMe` skips).
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/State/GameState.cs src/Core/Engine/Engine.cs src/Core/Engine/MoveFrame.cs tests/Core.Tests/MoveFramePersistenceTests.cs tests/Core.Tests/AskMeMoveTests.cs
  git commit -m "M1-16e-4: ask-me Kiter's Step frame" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 7: The Lunging command

Lead's calls 15, 16 (reset), 19 and 20; owner answer 31 (the named target).

**Files:**
- Modify:
  - `src/Core/Engine/Commands.cs` (beside `SwapWeaponSetsCommand` :134);
  - `src/Core/Engine/Events.cs` (beside `ItemChargeSpent` :381);
  - `src/Core/Engine/Engine.cs` (`CommandError` append `LungingActive`; `Apply` switch :349-366);
  - `src/Core/Combat/Turns.cs` (`StartTurn` :332: `Lunging = null`; its doc :276: "... `CombatState.LungeUsed` is empty and `CombatState.Lunging` is null");
  - `src/Core/Persistence/CommandLog.cs` (type const :24-37, `ToDto`, `FromDto` :200 guard and a `case`);
  - `content/naming/greyed_reasons.json` (append after `QuickdrawTypeConflict`: `{"id": "LungingActive", "doc": "items"}`) and `content/strings/en.json` (after :66: `{"key": "items.greyed.LungingActive", "text": "Lunging is already active", "field": "label"}`);
  - `src/Core/Content/ContentHashes.g.cs`;
  - `dungeon-ttrpg/scripts/GameController.cs` (:230).
- Create: `src/Core/Combat/Lunging.cs`; `tests/Core.Tests/LungingTests.cs`.
- Test: `tests/Core.Tests/CommandLogTests.cs`, `tests/Core.Tests/NamingChecksTests.cs` (stays green).

**Interfaces:**
- Produces: `public sealed record LungingCommand(UnitId Unit, UnitId Target) : Command;` `public sealed record LungingGranted(UnitId Unit, UnitId Target, int Item) : GameEvent;` `CommandError.LungingActive`.
- Produces: `internal static class Lunging` with `internal static CommandError Check(RulesContext rules, GameState s, LungingCommand command)` (lead's call 19) and `internal static StepResult Apply(GameState s, LungingCommand command, RulesContext rules)` (lead's call 20; on a refusal the state is the same instance and the events are empty).
- Produces: log `{"type":"lunging","unit":U,"targets":[T]}`. Load refuses, as `SnapshotFormatException`:
  - a `lunging` line with no `targets` or with other than one entry: "a lunging command names exactly one target";
  - one carrying move, answer or item fields;
  - one carrying `point` or `self`.
- [ ] **Step 1: Write the failing tests** (`LungingTests`, on `ChargeFixtures.Rules()`; party hero H (level 1) holding `item.weapon.foragers_spear` in its active main hand, on its turn; enemy T and enemy U):
  - `Taking_spends_one_charge_and_grants_2`: `Engine.Apply(s, new LungingCommand(H, T), R)` is Ok. The events are exactly `[ItemChargeSpent(H, spear, "prop.lunging"), LungingGranted(H, T, spear)]`. `Combat.Lunging == new LungingGrant(T, 0)` and `ItemPools.Current(...) == 0`. H's budget is equal to before (no action, bonus or free interaction; `MovementUsed` 0).
  - `Refusals` (theory `(string row, CommandError expected)`; each returns the same state instance and no events):
    - "unknown unit" `UnknownUnit`; "a monster user" `InvalidTarget`; "out of combat" `NotInCombat`; "not its turn" `NotYourTurn`;
    - "before round 1" `NotYourTurn`, built as `s with { Combat = combat with { BeforeRound1 = true, Current = 0, Round = 1 }, Pending = null }`, and "a vacated turn" `NotYourTurn`, built as `combat with { TurnVacated = true }`. Both are hand-built: a real before-round-1 state always holds a pending decision (refused `DecisionPending` first, `Engine.cs:331-334`), and the settle loop resumes a vacated turn inside the command that vacates it;
    - "a grant live with a charge left (H level 5)" `LungingActive`; "a grant live with no charge left (H level 1)" `LungingActive` (order pin);
    - "no Lunging item" `NoUsesLeft`; "spent" `NoUsesLeft`; "the spear in set B" `NoUsesLeft`; "the spear in the pack" `NoUsesLeft`;
    - "noOwnMovement" `MovementDenied`; "Grappled (speed 0)" `NoMovementLeft`;
    - "an unknown target" `UnknownUnit`; "itself" `InvalidTarget`; "an ally" `InvalidTarget`; "a target at 0 HP" `InvalidTarget`; "a Hidden target" `TargetHidden`.
  - `A_unit_with_no_movement_left_may_take_it`: `MovementUsed == speed`, so the take is Ok (the grant is free movement).
  - `The_grant_ends_at_turn_end`: take, then `EndTurnCommand`. After the settle loop starts the next unit's turn, `Combat.Lunging` is null.
  - `A_Prone_holder_may_take_it`: Ok (crawl steps cost 2 granted, Task 8).
  - `CommandLogTests.A_lunging_line_round_trips`: `new CommandLog(7, [new LungingCommand(new(1), new(3))]).Save()` contains `{"type":"lunging","unit":1,"targets":[3]}`, and `Load` gives an equal command.
  - `CommandLogTests.Bad_lunging_lines_are_refused` (theory, each a `SnapshotFormatException`): `"targets":[3,4]`; no `targets`; `"targets":[]`; `"point":{"x":0,"y":0}` added; `"dir":"E"` added.
  - `CommandLogTests.A_move_line_with_targets_is_still_refused` (**pin: passes at HEAD**).
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~LungingTests|FullyQualifiedName~CommandLogTests|FullyQualifiedName~NamingChecksTests"`. Expected: FAIL (compile).
- [ ] **Step 3: Implement**, with the client case `case LungingGranted: return false;   // the Lunging UI is M1-25's`. Run `content-hashes` and `stream-handles`.
- [ ] **Step 4: Run** the whole suite and `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings). Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Engine/Commands.cs src/Core/Engine/Events.cs src/Core/Engine/Engine.cs src/Core/Combat/Turns.cs src/Core/Combat/Lunging.cs src/Core/Persistence/CommandLog.cs content/naming/greyed_reasons.json content/strings/en.json src/Core/Content/ContentHashes.g.cs dungeon-ttrpg/scripts/GameController.cs tests/Core.Tests/LungingTests.cs tests/Core.Tests/CommandLogTests.cs
  git commit -m "M1-16e-4: the Lunging command" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 8: Granted steps, the target's OA exemption, the end of the grant

Lead's calls 17, 18, 21, 23 and 24; owner answer 32; Review Focus 3.

**Files:**
- Modify:
  - `src/Core/Combat/Lunging.cs` (`GrantedStep`);
  - `src/Core/Engine/Engine.cs` (`CheckMove` :1203-1209 and doc :1144-1158; `Moved` :1084-1117 and doc :1074-1083; `Step` doc :1057-1063; `ResolveMoveReaction` doc on the shrink-only set);
  - `src/Core/Queries/Threat.cs` (`Provokes` :166-179 and doc :155-165; the `Queries.Provokers` doc :15-28 gains "... and, for the holder's Lunging target, not on a granted step (`Lunging.GrantedStep`)");
  - `src/Core/Abilities/Resolution.cs` (`RecordAttackFacts` after :1440, and its comment :1408-1421).
- Test: `tests/Core.Tests/LungingTests.cs`, `tests/Core.Tests/MovementFactsTests.cs`.

**Interfaces:**
- Produces: `internal static bool Lunging.GrantedStep(RulesContext rules, GameState s, UnitId unit, GridPos to, bool drag)` (lead's call 17). `Threat.Provokes` gains `&& !(s.Combat?.Lunging is { } g && holder.Id == g.Target && Lunging.GrantedStep(rules, s, mover.Id, to, dragged is not null))`.
- [ ] **Step 1: Write the failing tests** (`LungingTests`; Task 7's scene; T an enemy with a `leaveZone` reaction adjacent to H; H speed 6):
  - `Two_granted_steps_spend_no_movement_and_count_as_moved`: take naming T, then two steps away from T's zone.
    - After them, `MovementUsed == 0`, `SquaresMoved == 2`, `Combat.Lunging == new(T, 2)` and `Turns.MovementLeft == 6`.
    - A third step gives `MovementUsed == 1` and `Lunging == new(T, 2)` (still live).
  - `A_crawl_step_costs_2_granted`: H Prone. One step gives `Used == 2`, `MovementUsed == 0`. The next gives `MovementUsed == 2`.
  - `A_step_costing_more_than_is_left_is_paid_from_movement`: H at (2,2) grapples G at (3,2) (G Grappled by H). Take naming T. One granted plain step N to (2,1): G stays at distance 1, so the grapple holds; `Used == 1`, `MovementUsed == 0`. Assert `ForcedMovement.Dragged(s, H)?.Id == G`. Then a drag step W (cost 2 > 1 left) gives `MovementUsed == 2` and `Used == 1`, and G follows.
  - `Speed_0_gives_no_granted_step`: take naming T, then H becomes Grappled (speed 0; a grappler source G beside H). `MoveCommand` away is `NoMovementLeft`, the state is unchanged and `Combat.Lunging == new(T, 0)`. Positive control: the same step with no Grappled is Ok and gives `Used == 1`.
  - `Granted_steps_go_on_with_no_movement_left`: `MovementUsed == 6`, take, two steps Ok, the third `NoMovementLeft`.
  - `Stand_never_spends_the_grant`: H Prone, take, `StandCommand` → `Used == 0`; the stand is paid from movement as at HEAD.
  - `The_target_makes_no_OA_on_a_granted_step`: H leaves T's zone on a granted step → no `ReactionTaken(T, …)`, and `T.ReactionUsed` is false. The positive control `Without_the_grant_the_same_step_provokes_the_target` (no take) draws T's OA.
  - `Another_hostile_still_provokes`: U also adjacent to H with a `leaveZone` reaction; the step leaves both zones → `ReactionTaken(U, …)`, none from T.
  - `A_paid_step_with_the_grant_live_still_provokes_the_target`: T is an enemy-faction pikeman hero block (reach 2, Strength 1). Two granted steps stay inside T's zone (`Used == 2`), then a paid step out of it draws T's OA.
  - `Queries_Provokers_shows_the_exemption`: with the grant live, `Queries.Provokers(R, s, H, dir, false)` holds U and not T. With `Used == 2` it holds both.
  - `The_target_still_Receives` (answer 32): T is an enemy-faction pikeman hero block (Strength 1) whose reach-2 ring H enters on a granted step → `ReactionTaken(T, "verb.receive")`, and after the step `Combat.Lunging == new LungingGrant(T, 1)` and `MovementUsed == 0` (so the row fails before Task 8).
  - `The_next_weapon_attack_ends_the_grant`: take, one granted step that keeps H adjacent to T (the spear has reach 1), `act.attack` on T → `Combat.Lunging` is null. A further step gives `MovementUsed == 1`.
  - `An_attack_before_any_granted_square_ends_it_too`: take, attack U (`Used == 0`, not locked; Task 9) → `Combat.Lunging` is null.
  - `A_Shove_does_not_end_it`: take, one step, Shove T → `Combat.Lunging == new(T, 1)`.
  - `Taking_it_again_after_an_attack_is_allowed_from_b2`: H level 5. Take, attack, take → Ok, two `ItemChargeSpent`, `Current == 0`. At level 1 the second take is `NoUsesLeft`.
  - `MovementFactsTests.Two_granted_squares_qualify_Lunge`: H, trained with rapiers (`Assert.True(Training.IsTrained(...))`, `Training.cs:22`, so `verb.lunge` is live), holds `ChargeFixtures.LungingRapier` in its active main hand. T stands 3 squares from H at H's turn start: `Assert.DoesNotContain(T, s.Combat!.TurnStartAdjacent)` before the take (`WeaponAttack.cs:1353-1368`). Take naming T, two granted steps ending adjacent to T, attack T → `VerbFired(verb.lunge, H, [T], Applied)` and `Combat.LungeUsed` contains T. `RecordAttackFacts` ran with `SquaresMoved == 2`, and `MovementUsed == 0`.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~LungingTests|FullyQualifiedName~MovementFactsTests"`. Expected: FAIL (steps spend movement; T provokes; the grant never ends).
- [ ] **Step 3: Implement.** The `Moved` doc: "a granted step (`Lunging.GrantedStep`, judged before the step) raises the grant's `Used` instead of `MovementUsed`, and still counts one own square". The `Provokes` doc gains the clause and call 18's M1 note.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Combat/Lunging.cs src/Core/Engine/Engine.cs src/Core/Queries/Threat.cs src/Core/Abilities/Resolution.cs tests/Core.Tests/LungingTests.cs tests/Core.Tests/MovementFactsTests.cs
  git commit -m "M1-16e-4: Lunging granted steps, the target's OA, the end of the grant" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

**Checkpoint B:** whole suite and client build; reviewer: Review Focus 3.

### Task 9: The Lunging target lock

Owner answer 31; lead's call 22; Review Focus 4.

**Files:**
- Modify:
  - `src/Core/Combat/Lunging.cs` (`LocksAttack`);
  - `src/Core/Abilities/AbilityUse.cs` (`Targetable` after `NotInCombat` :502-505, and the `CheckTarget` doc :116-154);
  - `src/Core/Engine/Engine.cs` (`CommandError` append `LungingTargetOnly`);
  - `content/naming/greyed_reasons.json` (after Task 7's row: `{"id": "LungingTargetOnly", "doc": "items"}`) and `content/strings/en.json` (after Task 7's string: `{"key": "items.greyed.LungingTargetOnly", "text": "Attack the unit you lunged at", "field": "label"}`);
  - `src/Core/Content/ContentHashes.g.cs`.
- Test: `tests/Core.Tests/LungingTests.cs`.

**Interfaces:**
- Produces: `CommandError.LungingTargetOnly`. `internal static bool Lunging.LocksAttack(GameState s, UnitId user, UnitId target)` (lead's call 22). In `Targetable`: `if (ability.WeaponAttack && target is UnitsTarget locked && locked.Units.Any(u => Lunging.LocksAttack(s, user, u))) return CommandError.LungingTargetOnly;`.
- [ ] **Step 1: Write the failing tests** (`LungingTests`; H with Forager's Spear; T and U both in reach after the step):
  - `After_a_granted_square_an_attack_on_another_unit_is_refused`: take naming T, one granted step.
    - `Engine.Apply(UseAbilityCommand(H, "act.attack", UnitsTarget [U]))` is `LungingTargetOnly` with the state unchanged, and `AbilityUse.CheckTarget` gives the same.
    - An attack on T is Ok and `Combat.Lunging` is null.
  - `Before_any_granted_square_there_is_no_lock`: take, attack U → Ok (**pin: passes before Task 9**; positive control: the row above).
  - `The_lock_holds_with_both_squares_used`: `Used == 2` → an attack on U is `LungingTargetOnly`.
  - `The_off_hand_attack_is_locked_too`: H with `item.weapon.dagger` main and `ChargeFixtures.LungingDagger` off (two light weapons). H attacks T with the main hand (no grant yet), then takes Lunging naming T (payer: the off-hand dagger), then one granted step. The off-hand attack at U is `LungingTargetOnly`; at T it is Ok.
  - `A_Cleave_second_at_another_unit_is_not_refused`: H with `ChargeFixtures.LungingHandaxe`. Take naming T, one granted step to stand next to T and U, attack T so that Cleave takes its second at U (the `WideCleaveTests` Cleave scene) → the Cleave plan's `AttackDeclared` names U, and `Combat.Lunging` is null after the primary (**pin: passes before Task 9**; positive control `After_a_granted_square_an_attack_on_another_unit_is_refused`).
  - `A_Shove_at_another_unit_is_not_locked`: take, one step, Shove U → Ok (not `LungingTargetOnly`), and `Combat.Lunging == new(T, 1)` (**pin: passes before Task 9**; same control).
  - `A_stale_grant_between_turns_locks_nothing`: `Lunging.LocksAttack(s with { Combat = combat with { TurnVacated = true } }, H, U)` is false; the same state with the turn held is true.
  - `No_fight_locks_nothing`: `Lunging.LocksAttack` on a state with no combat is false and does not throw.
  - `A_target_gone_lifts_the_lock` (answer 33a): after one granted step, `Lunging.LocksAttack(s, H, U)` is true; then T is removed from the state (a kill by another means; or T at HP 0) → an attack on U is Ok and ends the grant (the first assert makes it fail before Task 9).
  - `NamingChecksTests.Every_CommandError_has_a_greyed_row_and_string` stays green with both new rows.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~LungingTests|FullyQualifiedName~NamingChecksTests"`. Expected: FAIL.
- [ ] **Step 3: Implement**; run `content-hashes` and `stream-handles`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Combat/Lunging.cs src/Core/Abilities/AbilityUse.cs src/Core/Engine/Engine.cs content/naming/greyed_reasons.json content/strings/en.json src/Core/Content/ContentHashes.g.cs tests/Core.Tests/LungingTests.cs
  git commit -m "M1-16e-4: the Lunging target lock" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 10: The W 21.2 replay rows

W:2263-2266; RM:1621; Critic S5 (the ask-me OA row replaced).

**Files:**
- Test: `tests/Core.Tests/ReactionReplayTests.cs` (after :1036, the shape of `A_Keep_Back_Receive_push_replays_identically` :902 and `A_Keep_Back_OA_and_pool_replay_across_two_fights` :967; a `KiterR` rules field on `ChargeFixtures.Rules()`).

- [ ] **Step 1: Write the tests.** Each replays its command log from the run seed and asserts an equal save text and `StateDigest`, as the neighbouring rows do.
  - `Kiters_Step_on_a_split_move_replays_identically`: under `always`, E steps adjacent to K, and K steps away. E attacks a party unit (the segment ends), then moves adjacent to K again: there is no second Kiter's Step (`ReactionUsed`, pool 0). Assert exactly one `ReactionTaken(K, "prop.kiters_step")` in the run's events.
  - `An_ask_me_Kiters_Step_saved_mid_frame_replays_identically` (theory, Take and Decline): split at the K decision, save, load and answer. It equals the unsplit run.
  - `Kiters_Step_across_two_fights_keeps_the_rest_pool_spent`: fight 1, under the default `always`, E's approach steps K and spends the pool. After it, `SetReactionPolicyCommand(K, PropertyRules.KitersStepId, ReactionMode.AskMe)` is in the script. Fight 2: `Reactions.Mode(R, s, K, KitersStepId) == AskMe` (the setting kept across fights), `ItemPools.Spent(bow, KitersStepId) == 1`, and E's same approach raises no `DecisionRequested` for K and no `ReactionTaken(K, …)`: the offer fails on the empty pool, so nothing is asked even on askMe.
  - `Kiters_Step_after_a_Keep_Back_Receive_replays_identically`: P's Keep Back pushes E, and K does not step.
  - `A_granted_Lunging_move_past_an_OA_replays_identically`: take naming T. Granted step 1 leaves the zones of T and U (U's `always` OA resolves; T makes none). Granted step 2 re-enters a square adjacent to T and outside U's reach (`Used == 2`), because the spear has reach 1. Then `act.attack` on T (Ok under the lock). Assert exactly one `ReactionTaken`, U's, and `Combat.Lunging` null at the end.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~ReactionReplayTests`. Expected: PASS (these pin Tasks 5-9).
- [ ] **Step 3: Commit**
  ```
  git add tests/Core.Tests/ReactionReplayTests.cs
  git commit -m "M1-16e-4: Kiter's Step and Lunging replay rows" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

**Checkpoint C:** whole suite and client build; reviewer: Review Focus 1-5.

### Task 11: Owner notes, roadmap, spec notes and the client check

Owner answers 30-33; lead's calls 1-25; Critic S3.

**Files:**
- Modify:
  - `docs/roadmap/README.md` (a new "### M1-16e-4 notes for owners" after the 16e-3 notes, before "## All steps in order" :2080; pointers at :1676 and :1720; "Next step to start" :2119);
  - `docs/roadmap/m1-vertical-slice.md` (Step 2);
  - `docs/superpowers/specs/2026-11-17-weapons-design.md` (Step 3);
  - `content/README.md` (:14, :23).
- [ ] **Step 1: README "M1-16e-4 notes for owners"**, mirroring the 16e-3 section (:1941-2079):
  - **What it is:** the plan link; rules 20 → 21 and save 19 → 20 in Task 1; the fourth and last PR for M1-16e (answer 29).
  - **Owner answers 30-33,** one paragraph each, as given in this plan's header, as the 16e-1 notes number theirs (README:1666-1677). Answer 33 reads: "33. The Lunging lock lifts when the target dies or leaves the fight, and holds when the target becomes Hidden. Built in M1-16e-4." Then the earlier answers that bind (22, 29, 18, 19, 28).
  - **Lead's calls 1-25,** one line each, with the declined alternatives:
    - call 12: a code constant for the default; an `ability.item.kiters_step` record through `grants`;
    - call 13: an item test in `CheckMoving`;
    - call 15: an `act.lunging` ability; a path on the attack command;
    - call 16: `TurnBudget` fields;
    - call 9: direction options on the decision.
  - **FYIs** (the list above).
  - **Rulings made while building** (from the implementers' ledger, or "none").
  - **Open (to be asked separately):**
    - The two 16c-2 questions carried from the 16e-3 notes (README:2073-2075), the second extended: "Do spell attacks spend Aim, use up Lunge, or end a Lunging grant? (Call 21 ends the grant only on a weapon attack, per answer 31.)"
  - **Behaviour changes:** Forager's Spear can lunge; Kiter's Step acts on fixtures. Neither is reachable in play until M1-33.
  - **Versions and evidence:** rules 21; save 20; `PropertyDefinition` canonical 21 fields; `CombatRecord` 8 fields; content hashes regenerated for `items/properties.json`, `strings/en.json` (both texts) and `naming/greyed_reasons.json`; the client's `LungingGranted` case.
  - **Carries:** "each is listed in its step in m1-vertical-slice.md (M1-18, M1-20, M1-22, M1-23, M1-25, M1-30, M1-33, M1-35; M2)."
  - At :1676 replace "Built in M1-16e-4." with "Built in M1-16e-4 (owner answers 31 and 32 add the named target, its lock and the target's Receive)." At :1720 add the bracketed "built in M1-16e-4" pointer for Lunging and Kiter's Step.
  - **Next step to start:** "M1-17 (armour, AC and shields), once M1-16e-4 is merged" (:2119), after confirming that every M1-16e Done-when box and M1-16 boxes 1 and 3 are ticked (lead's call 25). Otherwise it names the open box.
- [ ] **Step 2: Roadmap** (RM). Grep every test name against `tests/Core.Tests` before writing it.
  - The 16e-4 bullet (:1618-1628): **built**, the plan link, rules 21, save 20, answers 30-33.
  - Carries marked **built in M1-16e-4**, each naming tests:
    - :1630-1635 (`ReactionReplayTests.Kiters_Step_on_a_split_move_replays_identically`);
    - :1623-1625, Driving (`DrivingTests.Driving_never_triggers_Kiters_Step`);
    - :1625-1628, `StillOn` and pools (`KitersStepTests.A_Keep_Back_push_skips_Kiters_Step_and_the_shrine`, `ItemPoolTests.Lunging_max_is_1_2_2_by_band`);
    - :1665, Lunging (`LungingTests.Two_granted_steps_spend_no_movement_and_count_as_moved`);
    - :1687-1688 (`AskMeMoveTests.An_ask_me_Receive_then_an_ask_me_Kiters_Step_ask_in_turn`);
    - :1724-1725.
  - :920-921: add "(**built**)" after "M1-16e-4 movement grants".
  - **M1-16e Done-when box 2 (:1745-1753, Critic S3):** replace "Kiter's Step in M1-16e-4" with "Kiter's Step built in M1-16e-4 (`KitersStepTests.A_hostile_stepping_adjacent_is_stepped_away_from`, `ReactionReplayTests.Kiters_Step_on_a_split_move_replays_identically`)" and tick it.
  - **M1-16 box 1 (:928-937):** replace "Kiter's Step to M1-16e-4" with "Kiter's Step **built in M1-16e-4** (`ReactionReplayTests.Kiters_Step_on_a_split_move_replays_identically`)". Tick the box only after writing, in the README notes, a stated check that every share listed under it (:938 onward) is marked built. Otherwise leave it unticked and name the open share.
  - **M1-16 box 3 (RM:981-986):** check that its listed shares are built. Tick it with the test names if they are. Otherwise state in the README notes what keeps it open.
  - Carries out, appended to each step's list:
    - M1-18: refill of both `rest` pools;
    - M1-20: Bar the Way and Lunging (W:1066-1078). A grant taken before the stop: does the stop also end its unused squares? A grant taken after the stop adds, as Dash does. `Lunging.GrantedStep` must read the stopped marker accordingly;
    - M1-22 and M1-23: AI and monster use of both properties; the AI anticipating Kiter's Step through `Queries.KiterSquare`; the planner's `Engine.Step` runs no enter walk;
    - M1-25: the Kiter's Step square pick (already at :2298), its policy UI and a "will step" hint; Lunging's activation, target pick and preview line, and the `LungingActive` and `LungingTargetOnly` buttons; DH 17.6 party-knowledge filtering of `Queries.KiterSteppers` and `Queries.KiterSquare`, beside `Receivers` (:2290-2291);
    - M1-30 and M1-35: traps and the arena lock on the Kiter step;
    - M1-33: no M1 item carries Kiter's Step.
  - Add a paragraph after the 16e-3 one (after RM:1736), in its shape: "Carries out of M1-16e-4, each also listed in its step: M1-18 (refill of the Lunging and Kiter's Step `rest` pools), M1-20 (Bar the Way and the Lunging grant), M1-22 and M1-23 (monster and AI use; the AI reading `Queries.KiterSquare`), M1-25 (the Kiter square pick, policy UI and hint; Lunging's activation, target pick, preview line and the two greyed buttons; party-knowledge filtering of the two Kiter queries), M1-30 and M1-35 (traps and the arena lock on the Kiter step), M1-33 (no M1 item carries Kiter's Step). Those past M1: - **M2:** Rough terrain costs granted squares at the step cost; Ready Shot's split-move replay row (W 21.2)." No M2 roadmap file names these, so this paragraph is where they live.
- [ ] **Step 3: Spec notes** (in-text, with a bold provenance marker):
  - W:1853 Lunging: "**(M1-16e-4, owner answers 22, 31, 32)** a free command names the target and spends the charge; a turn-scoped 2-square grant, spent first by own steps; the target makes no OA on a granted step but still Receives; once a granted square is used, the holder's weapon attacks must target it; it ends at the holder's next own-turn weapon attack or at turn end."
  - W:1854 Kiter's Step: "**(M1-16e-4, owner answer 30)** default `always`. It triggers only on the hostile's own step that makes it adjacent: not on forced movement, a push, Driving or another reaction, and not when the mover is Hidden. It resolves after Receive and before the shrine. The square is the fixed-order pick until M1-25, and the step is not offered when no square is legal. The step provokes nothing, and no shrine decision follows it."
  - W 7.6 (:981-985): "**(M1-16e-4)** Lunging's granted steps count as moved and spend no movement."
- [ ] **Step 4: content/README.** CR:14: the `reaction {policy}` descriptor with its refusals and reader (`Reactions.Mode`), and both pools. Replace "Lunging and Kiter's Step with M1-16e-4" with the readers (`ItemPools.HeldPayer`, `Threat.KiterOffered`, `Lunging`). CR:23: the two new greyed rows. Confirm `content/README.md` is not in the hash manifest (`content-hashes` leaves `git diff` clean).
- [ ] **Step 5: Client check.**
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings; `GameController.cs` has the `LungingGranted` case.
  - `grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts` finds nothing (exit 1).
  - **Godot hand-check (the controller does this):** open `dungeon-ttrpg/` in Godot 4.7.2 mono; run the main scene; walk the hero with a click, attack a foe if one is in reach, end a turn, save and load. Expected: no errors in the Output panel and no "No display for event" warning.
- [ ] **Step 6: Run the done-when set.** Expected: all as stated below.
- [ ] **Step 7: Commit**
  ```
  git add docs/roadmap/README.md docs/roadmap/m1-vertical-slice.md docs/superpowers/specs/2026-11-17-weapons-design.md content/README.md
  git commit -m "M1-16e-4: owner notes, roadmap, carries" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

**Checkpoint D (final):** the whole suite, the client build, the analyzer smoke, the content hashes, the display-layer grep and `git diff --exit-code`. Reviewer: all of Review Focus.

## Self-review

- **Scope coverage:**
  - save 20, rules 21 and the grant field (Task 1);
  - pools, strings, ids, fixtures and the payer (2);
  - the Kiter policy (3), offer and square (4), walk and negative pins (5), ask-me frame (6);
  - the Lunging command (7), granted steps, OA exemption and end (8), the answer-31 lock (9);
  - the W 21.2 replay rows (10);
  - docs and box ticks (11).
  - Answers 30 (Task 3), 31 (Tasks 7 and 9) and 32 (Task 8, `The_target_still_Receives`) each have a task.
- **Critic findings folded in:** B1 (call 13; Task 6 rows); B2 (call 12; Task 3 `Property_pool_at_least_half_rounds_up`, Task 5's half row); B3 (Task 1's pins and tail pins, Task 2's holders); S1 (answer 31, Task 9); S2 (Task 5's Driving fact); S3 (Task 11 Step 2); S4 (call 16, Task 1's theory and digest row); S5 (call 18, replaced rows); S6 (Task 3 canonical rows, call 12); S7 (Task 7 client case); S8 (call 6); and all NOTES (Corrections).
- **Type consistency:** these names are used the same everywhere:
  - `LungingGrant(Target, Used)`, `CombatState.Lunging`, `LungingCommand(Unit, Target)`, `LungingGranted(Unit, Target, int Item)`;
  - `CommandError.LungingActive`, `.LungingTargetOnly`;
  - `Lunging.{Check, Apply, GrantedStep, LocksAttack}`;
  - `PropertyRules.{KitersStepId, LungingId, LungingSquares}`, `PropertyReaction(Policy)`, `PropertyDefinition.Reaction`;
  - `ItemPools.HeldPayer`, `Reactions.PropertyPoolAtLeastHalf`;
  - `Threat.KiterOffered`, `Queries.{KiterSteppers, KiterSquare}`;
  - `Engine.{KiterWalk, KiterStepped, ResolveMoveKiter}`;
  - `ChargeFixtures.{KitersCrossbow, LungingDagger, LungingRapier, LungingHandaxe}`.
- **Proportion:** one algorithm body (the square pick, which the tests do not determine). Everything else is signatures, refusal texts and assertions.

## Critique disposition

The plan critique (2 blocking, 1 refuted blocking, 23 should-fix, 18 notes). Everything was applied except the two items rejected below.
- **Blocking, both applied** (kiter/F2 = exec/F1): the two-kiter row uses wall-free fillers on (4,1) and (4,3), so the diagonals into (4,2) are not corner cuts, and it pre-checks `KiterSquare(K2)`.
- **Refuted blocking** (kiter/F1): the voters' clearer wording is applied to Task 4's scene (E placed directly, out of combat, no `MoveCommand`).
- **Should-fix:** all 23 applied.
  - versions-records F1 and F2: `KiterRules` and `Granted()`.
  - kiter:
    - F3: the Leave row's P2 holds the id;
    - F4: the resume frame uses `Dir = E`;
    - F5: rules for Driving, AskMe and MoveFrame;
    - F6: the Driving geometry, with its square corrected to (5,4) in Corrections;
    - F7: the two-fight row uses askMe.
  - lunging:
    - F1: `Speed_0_gives_no_granted_step`;
    - F2: hand-built before-round-1 and vacated rows;
    - F3: the replay row re-enters reach;
    - F4: the null-safe lock.
  - spec:
    - F1: Q33, since answered as owner answer 33;
    - F2: the RM carries paragraph;
    - F3: the :1676 wording;
    - F4: the M1-16 boxes gate M1-17;
    - F5: the M1-20 carry;
    - F6: the Rulings and Open sections;
    - F7: the W:1854 note and the shrine FYI.
  - exec:
    - F2: as kiter/F3;
    - F3: step asserts and pin marks;
    - F4: the Lunge scene;
    - F5: the drag scene;
    - F6: Receive asserts and Task 9 pins.
- **Notes:** 16 applied.
  - versions-records:
    - F3: the digest target 2;
    - F4: the holder guard;
    - F5: askMe and pool-less refusals.
  - kiter:
    - F8: `Inventory.Find`;
    - F9: `MoveFrame.cs` docs;
    - F10: `MovementUsed == 2`;
    - F11: `An_allys_push_never_triggers`.
  - lunging:
    - F5: the level-5 row;
    - F6: the exact greyed rows;
    - F7: the Lunge scene;
    - F8: the `Provokers` and `StartTurn` docs;
    - F9: a Hidden target keeps the lock (owner answer 33b).
  - spec:
    - F8: call 9 names the simpler hostile test;
    - F9: FYIs;
    - F10: the M1-25 carry.
  - exec/F7: `Granted()`.
- **Rejected:**
  - exec/F8: superseded by kiter/F7. Its reading (`Never` then `Always`) cannot tell the policy from the pool, because `Always` is the default.
  - exec/F9 (split Task 5): the Driving fact is one row on the same walk, and Checkpoint A already follows Task 5.

## Done when

1. `dotnet test Dungeon.sln` is all green, with no test deleted. Two pins are retargeted and two tests renamed (Tasks 1 and 2), each with a comment.
2. `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings.
3. `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj` reports `error DUN001`.
4. `dotnet run --project src/Sim -- content-hashes` and `dotnet run --project src/Sim -- stream-handles`, then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'` is clean.
5. `grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts` finds nothing.
6. `RulesVersion.Current == 21` and `Snapshot.CurrentVersion == 20`. The only `"version\":19` literals in `tests/` are `PersistenceTests.Older_versions_are_a_version_error`'s new row and `TurnIdTests.A_version_19_save_is_refused`.
7. RM marks 16e-4 built with its carries, and M1-16e's Done-when box 2 is ticked with test names. The README "M1-16e-4 notes for owners" lists answers 30-33, lead's calls 1-25, the FYIs and the Carries line. "Next step to start" names M1-17 only if M1-16's boxes are all ticked, and otherwise the open box.
8. The Godot hand-check passes (no errors, no "No display for event" warning).
