# M1-18c Armour at a Rest Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** after a completed short rest, and until the next tick or fight, party units can put armour on, take it off and exchange it. This is the last of M1-18's three PRs and closes the step.

**Architecture:** a completed rest stores a `RestMark` (tick and fight count) on `GameState`. `Inventory.ArmourChangeAllowed` compares it with the state, so nothing ever has to close the window. The party view's `MoveItem` command moves armour with a new folded event, `ItemEquipped`; its public preview runs the same planning code as the command.

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), xUnit (`tests/Core.Tests`), a Godot 4 C# client.

**Base:** branch `m1-18c-armour`, HEAD `52bd1cb`. Rules 33 → **34**, save 23 → **24**. Core.Tests 8,425, Analyzers.Tests 308.

**Spec:** RM "Design carried to M1-18c" (:2322) and "Carried from M1-18b to M1-18c" (:2371), which are binding; ITEMS 7.1, 18.1, 18.3, 19.2; AR 7.1, 7.2, 16.3; AB 11.4, 15.2. Short names: AB = `docs/superpowers/specs/2026-11-16-ability-resource-model-design.md`; DH = `…/2026-11-17-death-healing-design.md`; ITEMS = `…/2026-11-16-items-inventory-design.md`; AR = `…/2026-11-17-armour-design.md`; RM = `docs/roadmap/m1-vertical-slice.md`; RMR = `docs/roadmap/README.md`.

**Out of scope:** any UI, the armour panel included (M1-25, M1-37); kit issue (M1-19); Equip now (M1-33, M1-37); trinkets, `LocationOccupied`, the Sanctum, Downed (M2).

## Owner answers (binding)

OQ2 (a) of M1-18a: armour may change after a completed rest, until the next tick or fight. AB 11.4 (:1055), "a short rest is one screen with one confirmation", favoured the rejected (b), a choice made inside the rest; Task 6 notes the answer there. This plan found no new owner question.

## Lead's calls

None departs from the carried design; each fills a gap in it.

1. **`RestCompleted` gains `RestMark Mark`.** This is the literal reading of "`RestCompleted` reports it".
2. **`PreviewMove` returns a list of warnings**, each naming the unit and the item, not one string. An exchange between two members can strain either or both. `PartyView` becomes public for it; `Apply` stays internal.
3. **`InvalidTarget` also covers armour that lies on a belt or in a hand and is sent to an armour slot.** No command puts it there, but a save can, and the fold has no such row: without the check the command would throw. It can still go to a pack with `ItemMoved`, and on from there. An item that is not armour in an armour slot is not handled: `Armour.WornOf` already throws for that state.
4. **The gate opens in the same task as the handler** (Task 3). With the gate open and the old handler, the command would emit an armour `ItemMoved`, which the fold refuses by throwing.
5. **The load check adds nothing to the design's bounds.** A mark that matches the state during a fight loads; `CombatActive` keeps the window shut.
6. **A 0-HP party unit is not special.** The party view has never looked at HP, and in M1 such a unit exists only in fixtures: dead companions leave the state and a dead hero ends the run. M2's Downed gets a carry.

## The window, settled

| What happens after the rest | Window |
|---|---|
| `MoveItem` (armour included), set swap, hand swap, Retrieve, policy settings, save and load | stays open |
| Any refused command, a refused second rest included | stays open |
| A step, an out-of-combat ability, standing up, a drink | one tick: shut |
| A move denied by a condition (Grappled) | a wait tick: shut |
| A fight, begun by an opener or a trigger, even one won on the same tick | `FightCount` + 1: shut |
| A second rest, interrupted at tick n > 0 | shut by its ticks; the old mark stays |
| A second rest, completed | open again, with a new mark |

- The mark is written once, in `Rests.Complete`, **before** the completion's events are dispatched, and never cleared. So a trigger of the completion sees the window open; a trigger that starts a fight shuts it; no trigger can open it.
- The preview of a rest (`Rests.Preview`) runs `Complete` on a copy and does not open anything.

## What an armour change does to the state

Only the items' `Location` changes. `Tick`, `Phase`, `NextEventSeq`, both random streams, HP, effects and units stay as they are. Proved for every accepted command in the tests by a digest comparison.

- **Derived, so it follows the slot by itself:** AC, the Weighty speed penalty, Stiff, Clatter, Strained, the worn verb, Piercing reduction, Adamant's crit guard, Forewarned, and Shadowed's granted ability. No armour property puts an effect instance or a trigger subscription on the wearer, so none can go stale.
- **On the item:** every pool spend. A spent Ringed comes off spent and goes on spent.
- **On the unit:** reaction settings. They are keyed by the property or verb id, not the item, so Unbowed set to "ask me" stays so for the next armour that has it.
- **No M1 armour changes** maximum HP, Recovery, Strength, or room. So a rest's heal does not depend on what is put on afterwards, and a swap never fails for room: every armour has size 2. Taking armour off needs 2 free pack slots.
- **Other members** are treated like the hero. Armour on the ground, claimed, or carried by an enemy is `InvalidTarget`, as every such item is; an enemy as the owner is `InvalidTarget` too.

## Behaviour changes

- `MoveItem` moves armour in the window. Outside it, `RestOnly` as before.
- An item that is not armour sent to the armour slot is now `InvalidTarget` (was `RestOnly`).
- Armour sent to a unit not trained in its category is `Untrained`, also outside the window (was `RestOnly`).
- Version 23 saves and logs are refused (M1 practice; migration is M2).

## FYIs for the owner (Task 6 writes them into RMR)

- One step or one drink after a rest and the armour can no longer change. The UI must say so (M1-37).
- An untrained piece says "Not trained" even when no rest has been taken, because a rest would not help.
- Too heavy armour can be put on; the preview warns, and it is Strained: its verb is off and it slows the wearer.
- Between fights two Ringed armours give two stops: a rest does not refill a `fight` pool, but the second piece has its own. The next fight's start refills all, and in a fight only one is worn.
- A real run has no supply until M1-19, so the window never opens in the demo.

## Global Constraints

- **Analyzers DUN001-DUN012**, no `#pragma`: no floats; no `Random`; `checked` arithmetic; no `Dictionary`/`HashSet` in `src/Core`; ordinal compares; no `GetHashCode`; signed `/` and `%` only in `IntMath`. `TreatWarningsAsErrors` and nullable are on; every public member needs an XML doc.
- **Append only:** enum members, record parameters and canonical fields go last. Never reorder.
- **Items change only in `InventoryFold`, from events.** `ItemPools.Refilled` is the one silent exception.
- **No content change, so no generated file moves.** `GenVersion` stays 1.
- **Both party units.** Any test of wearing, training or warnings must fail if the code only looks at the hero, or only at the command's `Owner`.
- **Speed:** the Core suite takes about 29 s and must stay under a minute.
- **Never touch `dungeon-ttrpg/addons/godot_ai`**; it is dirty in the working tree and stays so. Every `git add` names its files: never `-A`, `.` or `commit -a`.
- Commit subjects start `M1-18c: `, and every message ends with a `Co-Authored-By:` line naming the model that wrote the commit, e.g. `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.
- Never merge or delete a branch; the user merges.

**Verify, every task**, from the repo root:

1. First, alone, because they write source files: `dotnet run --project src/Sim -- content-hashes`, then `dotnet run --project src/Sim -- stream-handles`.
2. `git status --short -- . ':!dungeon-ttrpg/addons/godot_ai'`: only this task's files.
3. `dotnet test Dungeon.sln`: all green, with the task's count. The scripts grep can run at the same time: `grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts`: no output, exit 1.
4. After 3, because it rebuilds the same `src/Core` outputs: `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental`: 0 warnings.
5. After 4: `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`: fails with `error DUN001` (expected).
6. After the commit: `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'`: exit 0.

## Review Focus

1. **A fight won with no tick leaves the window open**, because only the tick was compared. Pinned by `A_fight_won_without_a_tick_shuts_the_window` and the "a fight later" row (Task 3).
2. **The displaced piece is forgotten in an exchange:** its wearer's training, or its warning. Pinned by `Untrained_comes_after_InvalidTarget_and_before_RestOnly_for_every_piece_that_goes_on` (Task 3) and `The_preview_warns_each_strained_wearer_and_the_command_is_accepted` (Task 4).
3. **Armour that leaves through a path of its own** (`IntoPack`) as an `ItemMoved`, which throws in the fold. Pinned by `Armour_goes_on_from_any_pack_and_off_to_any_pack` (Task 3).
4. **A change that refreshes or loses charges.** Pinned by `ItemEquipped_changes_only_the_location` (Task 2) and `Two_Ringed_mails_give_one_stop_in_a_fight` (Task 5).
5. **The mark is set too late**, after the completion's triggers ran, so a fight they started leaves the window open or they cannot see it. Pinned by `The_completions_triggers_see_the_window_open_and_a_fight_they_start_shuts_it` (Task 3).

## What the prototype showed

The whole of Tasks 1-5 was built in a copy of HEAD outside the repo, tests included.

- Core.Tests after each task: 8,438, 8,455, 8,476, 8,478, 8,483, all green, in 26-31 s. Analyzers.Tests 308. The generators move no file, the Godot build has 0 warnings, and AnalyzerSmoke shows DUN001.
- Every mutation named in Tasks 1-5 was run against the finished prototype and failed the test it names. Dropping the `CombatActive` check fails only the unit row "in a fight", because the command is refused `InCombat` before it asks.
- No existing test failed that a task does not list. The one surprise was the party-view harness: with the ally's leather added, its `accepted > 100` fell to 84 at 20 seeds (Task 5, Step 4).
- The plan's critique is folded in: its changes were made in the prototype, code docs included, and the full suite and the mutations it added (Task 3, 9 and 10) were run again.
- **Not run:** all of Task 6.
- **Cannot be pinned in M1:** whether the preview reads Strength before or after the move. No M1 armour changes Strength, so both give the same warning.

---

### Task 1: The rest mark (save 24)

**Files:**
- Modify: `src/Core/State/GameState.cs`, `src/Core/State/StateDigest.cs` (:76), `src/Core/Persistence/Snapshot.cs` (:97), `src/Core/Engine/Events.cs` (:457), `src/Core/Combat/Rests.cs` (:143, :171)
- Tests: `ItemModelTests` (:63), `ItemPersistenceTests`, `PersistenceTests` (:77), `RestsTests` (:165, :347), `ShortRestCommandTests` (:89), `TurnIdTests` (:136)

**Interfaces produced:**

```csharp
// GameState.cs, namespace Dungeon.Core
public readonly record struct RestMark(long Tick, int FightCount);
// GameState: last parameter `RestMark? Rested = null`
internal static void CheckRested(RestMark? rested, long tick, int fightCount);   // ArgumentException
// Events
public sealed record RestCompleted(RestMark Mark) : GameEvent;                   // had no fields
```

- [ ] **Step 1: Write the failing tests.**
  - `RestsTests.Completion_marks_the_tick_and_the_fight_count`: a state with a tick and a fight count that are not 0 and not equal; `Complete` sets `Rested` to them, and `RestCompleted.Mark` equals it. The two expected events in this class become `new RestCompleted(new RestMark(0, 0))`; the one in `ShortRestCommandTests` becomes `(20, 0)`.
  - `ItemPersistenceTests.Each_field_of_the_rest_mark_reaches_the_digest_and_the_save`: the combat scene at tick 5 with two fights and mark (5, 2), against `null`, (4, 2), (5, 1) and (0, 0). The digest differs, the save round-trips, and its text ends `,"supply":0,"rested":{"tick":5,"fightCount":2}}`.
  - `ItemPersistenceTests.Load_refuses_a_malformed_rest_mark`, `SnapshotFormatException` for: `rested` missing; `tick` missing; `fightCount` missing; tick −1; tick 6 of 5; fight count −1; fight count 3 of 2.
  - `ItemModelTests`: a new state has `Rested` null.
- [ ] **Step 2: Implement.**
  - Digest: `StateRecord` `BeginRecord(27)`, field 26 an `OptionalRecord` with two fields, 0 `Tick` (Int64) and 1 `FightCount` (Int32). Update the class doc.
  - Save: DTO order 32, `"rested"`, `JsonRequired`, written as `null` before the first rest; both inner fields required. `RestMarkDto` gets its own summary and goes before the summary of `RunEndDto`, not between it and its class. `CheckRested` runs beside `CheckSupply`: `0 <= Tick <= tick`, `0 <= FightCount <= fightCount`.
  - `Rests.Complete` builds the mark from its running state after the pool refills, sets `Rested`, then adds `RestCompleted(mark)`. The docs of `Complete`, `RestCompleted` and `GameState` say who writes it and that it is never cleared.
- [ ] **Step 3: Version and pins.** `CurrentVersion` = 24, with its history clause first. The pin becomes `The_save_version_is_twenty_four`; `Older_versions_are_a_version_error` gains a row for 23. The four save-text endings gain `,"rested":null`: `ItemPersistenceTests` :87, :100, :356 and `TurnIdTests` :136.
- [ ] **Step 4: Mutations.** Drop digest field 26: the reach rows fail. Leave `Rested` out of `Snapshot.Load`: the same rows fail on the round trip.
- [ ] **Step 5: Verify set, 8,438 tests, then commit:** `M1-18c: a completed rest leaves its mark; save 24`.

---

### Task 2: `ItemEquipped`, its fold case and its rows

No command emits it yet.

**Files:**
- Modify: `src/Core/Engine/Events.cs` (after :333), `src/Core/Items/Transitions.cs` (:6, :14-15, :32), `src/Core/Items/InventoryFold.cs` (:51, :118), `dungeon-ttrpg/scripts/GameController.cs` (:223)
- Tests: `EventCoverageTests` (:18), `InventoryFoldTests` (:409 and new), `TransitionTableTests` (:18, :69, :89)

**Interfaces produced:**

```csharp
public sealed record ItemEquipped(int Item, ItemLocation From, ItemLocation To) : GameEvent;
internal enum TransitionEvent { Moved, Merged, Dropped, Claimed, Equipped }
```

- [ ] **Step 1: Write the failing tests.**
  - `InventoryFoldTests.ItemEquipped_changes_only_the_location`, rows don (ally's pack → hero), doff, unit to unit: chain mail with two pool spends keeps them, and the state's digest is the same once the items are put back.
  - `InventoryFoldTests.ItemEquipped_outside_its_rows_throws`, each with its message: missing item; stale `From`; `From` equals `To`; pack → pack; armour → belt, hand, ground; on and off in combat.
  - `TransitionTableTests`' written-out table gains `([Pack, Armour], [Armour], [false], Equipped)` and `([Armour], [Pack], [false], Equipped)`; the counts become 5 events and `8 * 8 * 2 * 5`; the row theory gains armour → pack as `Moved` (false), as `Equipped` (true), and as `Equipped` in combat (false).
  - `EventCoverageTests`' `Folded` (55 types in all) and `None_of_the_item_events_is_a_rule_event` gain the type.
- [ ] **Step 2: Implement.**
  - Two rows in `Transitions`, `Phase.OutOfCombat`. Its class doc: armour enters and leaves its slot only with `ItemEquipped`, out of combat, or by a death drop; the table knows the phase, not the rest.
  - `InventoryFold`: `ItemMoved` and `ItemEquipped` share one body that takes the item, both ends and the `TransitionEvent`. It writes `Location` only.
  - Client: `ItemEquipped` joins the quiet case that holds `ItemMoved`.
- [ ] **Step 3: Mutations.** Clear the pools in the fold for `Equipped`: `ItemEquipped_changes_only_the_location` fails. Give the first row `Phase.Any`: the sweep fails.
- [ ] **Step 4: Verify set, 8,455 tests, then commit:** `M1-18c: ItemEquipped with its fold case and transition rows`.

---

### Task 3: Armour changes in the window (rules 34)

**Files:**
- Modify: `src/Core/Items/Inventory.cs` (:177-185), `src/Core/Items/PartyView.cs`, `src/Core/Run/Versions.cs` (:33), `src/Core/Engine/Commands.cs` (:110-124), `src/Core/Engine/Engine.cs` (:133-137, :208)
- Create: `tests/Core.Tests/ArmourChangeTests.cs`
- Tests: `InventoryAssert` (:20, :104), `PartyViewTests` (:84, :410, :441, :450), `RestFixtures`, `RunConfigTests` (:195-200), `WeaponSetRulesTests` (:32)

**Interfaces produced** (in `PartyView`, private):

```csharp
private static (CommandError Error, ImmutableArray<GameEvent> Events) Plan(RulesContext rules, GameState s, MoveItemCommand command);
private static GameEvent Move(int item, ItemLocation from, ItemLocation to);   // ItemEquipped if either end is an ArmourSlot, else ItemMoved
```

- [ ] **Step 1: Write the failing tests in `ArmourChangeTests`**, on the `RestFixtures` scene (hero and ally, Strength 0, pack 3, belt 2). One helper checks every accepted change: the exact events; the state equals their fold; the digest equals the old one once the items are put back; `InventoryAssert.Holds`; the window still open.
  - `Armour_goes_on_from_any_pack_and_off_to_any_pack`: the ally's pack → hero → hero's pack → ally → ally's pack.
  - `A_swap_puts_the_displaced_piece_first_in_the_new_ones_place`, rows for the hero's own pack and the ally's, both full (3 of 3).
  - `Two_units_exchange_what_they_wear_or_one_takes_it`.
  - `Taking_armour_off_needs_room_in_the_pack`: 1 free slot is `PackFull`; a pack at 4 of 3 is `OverCapacity`, and a swap with it still works.
  - `Worn_armour_goes_to_no_belt_and_no_hand`: `NotBeltable` (empty and occupied belt slot), `WrongHand` (all four hands).
  - `Only_armour_from_a_pack_or_a_body_goes_onto_a_body`, all `InvalidTarget`: the same slot; a sword from a hand, a potion from a belt, a shield from a pack, each onto a clothed and a bare unit; armour from a belt, a hand and the ground; an enemy owner. Then the belt's armour goes to a pack with `ItemMoved`.
  - `Untrained_comes_after_InvalidTarget_and_before_RestOnly_for_every_piece_that_goes_on`, rows open and shut: the ally is trained in light armour only. `Untrained` for a medium shirt onto the ally, and for both directions of the exchange of the hero's mail with the ally's leather. Pieces a unit is trained in, and pieces coming off, give `RestOnly` when shut and never `Untrained`. The same shirt sent to `new ItemPlace(PlaceKind.Armour, Ally, Hand: Hand.Off)`, `(…, Ally, WeaponSetId.B)` and `(…, Ally, Index: 1)` is `InvalidTarget`, which pins that it comes first.
- [ ] **Step 2: Write the failing window tests**, all through real commands. `AssertShut` tries four changes (on, onto the other member, across, off) and wants `RestOnly` for each.
  - `A_completed_rest_opens_the_window_and_free_commands_leave_it_open`: shut before; mark (20, 0) after; then an item move, a set swap, a policy command, two armour changes, a refused step (`OutOfBounds`), a refused rest (`NoSupply`) and a save and load leave it open.
  - `A_tick_shuts_the_window`, rows step (the ally's), wait, drink: tick 21, the mark still (20, 0), shut, also after a save and load.
  - `A_fight_won_without_a_tick_shuts_the_window`: `InCombat` during it; afterwards the same tick and mark, and shut.
  - `An_interrupted_rest_shuts_it_and_the_next_completed_one_opens_it`: marks (20, 0), then (43, 0).
  - `The_completions_triggers_see_the_window_open_and_a_fight_they_start_shuts_it`. `RestFixtures` gains hook `test.open`, which adds 1 coin when `ArmourChangeAllowed`, and effect `t.done_open`, which fires it on the completion. Second half: `DoneFight` with no foe on the map is won at tick 20 and leaves the window shut.
- [ ] **Step 3: Rewrite the tests the design names.**
  - `WeaponSetRulesTests.Armour_change_is_never_allowed_in_15a` becomes `Armour_may_change_from_a_completed_rest_to_the_next_tick_or_fight`, rows: no rest, rested, a tick later, a fight later, in a fight.
  - `InventoryAssert.Holds`: the armour clause (:104) applies when `!Inventory.ArmourChangeAllowed(before)`; and every worn item is armour, always. Its doc says so.
  - `PartyViewTests`: `exchangeDisplacingArmour` leaves the `RestOnly` rows; `InvalidTarget` gains a sword and a potion onto the body, and its `handOffOnArmour` row (:429) must send armour (chain mail in the ally's pack), because a sword is now `InvalidTarget` for another reason. Its `Accepted` helper (:84) stays: its states are never rested.
- [ ] **Step 4: Implement.**
  - `ArmourChangeAllowed`: `!s.CombatActive && s.Rested == new RestMark(s.Tick, s.FightCount)`.
  - `Apply` becomes `Plan` plus `InventoryFold.ApplyAll`. Order in `Plan`: `UnknownItem`, `UnknownUnit`, `InCombat`, `InvalidTarget`, `Untrained`, `RestOnly`, then as today. It throws first for an undefined place, as today.
  - `InvalidTarget` gains: the destination is an armour slot, and the item is not armour or lies in neither a pack nor an armour slot.
  - `Untrained`: only when the destination is an armour slot. `Armour.CanWear` for the owner and the item; and, when the item comes from another unit's armour slot and displaces something, for that unit and the displaced piece.
  - All four `new ItemMoved` in the file go through `Move`, `IntoPack`'s included. An exchange emits the displaced piece first.
- [ ] **Step 5: Code docs that became false:** `Commands.cs` :110-124 (the order, `Untrained` before `RestOnly`, armour in the window); `PartyView.cs` :17-25, :77-78, :136 (`IntoPack`: the event comes from `Move`), :193; `Inventory.cs` :177-180; `CommandError.RestOnly`'s doc (`Engine.cs` :208: only from a completed short rest until the next tick or fight); `CommandError.Untrained`'s doc (also armour entering the armour slot of a unit not trained in its category).
- [ ] **Step 6: Rules version 34.** The history clause goes first in `Versions.cs`; the pin becomes `…_rules_version_is_thirty_four`.
- [ ] **Step 7: Mutations.** Restore the code after each.
  1. Compare only the fight count: `A_tick_shuts_the_window` fails.
  2. Compare only the tick: `A_fight_won_without_a_tick_shuts_the_window` fails.
  3. New piece first in the exchange: the swap test fails.
  4. Skip the displaced piece's training check, or check it against the owner: `Untrained_comes_after_…` fails.
  5. Ask `RestOnly` before `Untrained`: the same test's shut row fails.
  6. Let `IntoPack` keep `ItemMoved`: `Armour_goes_on_from_any_pack_…` fails.
  7. Drop the "is armour" half of the new `InvalidTarget`, then the "pack or armour slot" half: `Only_armour_from_a_pack_…` fails for each.
  8. Set `Rested` in the caller after the dispatch: `The_completions_triggers_…` fails.
  9. Exempt the armour slot from the set and hand clause of `InvalidTarget`, then from the index clause: `Untrained_comes_after_…` fails for each.
  10. Ask `Untrained` before `InvalidTarget`: the same test fails.
- [ ] **Step 8: Verify set, 8,476 tests, then commit:** `M1-18c: armour changes after a completed rest; rules 34`.

---

### Task 4: The preview and the Strength warning

**Files:** modify `src/Core/Items/PartyView.cs`; tests in `ArmourChangeTests`.

**Interfaces produced:**

```csharp
public sealed record MoveWarning(UnitId Unit, int Item, string Reason);        // Reason: Weapons.StrainedReason
public sealed record MovePreview(CommandError Error, ImmutableArray<MoveWarning> Warnings);
public static class PartyView                                                  // was internal; Apply stays internal
{
    public static MovePreview PreviewMove(RulesContext rules, GameState s, MoveItemCommand command);
}
```

- [ ] **Step 1: Write the failing tests.**
  - `The_preview_warns_each_strained_wearer_and_the_command_is_accepted`: chain mail needs Strength +1 and both members have 0. Rows: mail onto the hero; the hero's mail exchanged with the ally's leather, named from either side (the ally is warned both times); taking armour off (none); the hero at Strength 1 (none for the hero); two mails exchanged (both, the displaced piece first). `Engine.Apply` accepts each.
  - `The_previews_error_is_the_commands`: `RunEnded`, `DecisionPending`, `UnknownItem`, `UnknownUnit`, `InCombat`, `InvalidTarget`, `RestOnly`, `PackFull` and one accepted move of a dagger. Each equals `Engine.Apply`'s error, and there is no warning. An undefined place kind throws.
- [ ] **Step 2: Implement.** `RunEnded`, then `DecisionPending`, then `Plan`. For each planned `ItemEquipped` whose `To` is an `ArmourSlot`, ask `Armour.StrengthWarning` on the folded state. A shield or weapon that enters a hand is not warned about; the doc says so. `PartyView`'s class doc (:7-12) names the preview. `MovePreview`'s doc says its record equality compares the array by reference.
- [ ] **Step 3: Mutations.** Warn only for the command's own item: the warning test fails. Skip the `Pending` check: the error test fails.
- [ ] **Step 4: Verify set, 8,478 tests, then commit:** `M1-18c: PreviewMove with the Strength warning`.

---

### Task 5: Derived state, pools, replay and the harness

Tests only. They pass once they compile, so the mutations are what proves them.

**Files:** create `tests/Core.Tests/ArmourChangeStateTests.cs`; modify `CritCapTests` (class doc), `ReactionReplayTests` (:51, :1517-1600), `InventoryReplayTests`.

- [ ] **Step 1: `ArmourChangeStateTests`**, after a real `ShortRestCommand`.
  - `Everything_read_from_worn_armour_follows_the_change`, rows hero and ally, at Strength 0:

    | Worn | AC | Speed | Clatter | Stiff, heavy, Strained | Verb | Granted |
    |---|---|---|---|---|---|---|
    | chain mail | 16 | 3 | 5 | all true | none (Strained) | – |
    | Duskleather Jerkin | 12 | 6 | 0 | all false | `averb.supple` | `ability.item.shadowed` |
    | nothing | 10 | 6 | 0 | all false | none | – |

    Mail → jerkin → nothing → mail again, which reads as at first.
  - `No_M1_armour_changes_HP_Recovery_Strength_or_room`: over every armour record of the content (at least 11): pack cost 2, and maximum HP, Recovery, Strength, pack and belt capacity as without it.
  - `Two_Ringed_mails_give_one_stop_in_a_fight` (M1-17g-1 lead's call 6): the first shirt's Ringed is spent, a rest does not refill it, and the spend stays on it off and on again. Between fights the second shirt gives its own stop. A fight's start refills both; in the fight one stop, no change, no second stop.
  - `No_command_brings_in_a_second_armours_charges_during_a_fight` (M1-17g-2's carry): a spent Ironwood Vest is worn, a full one carried. In a fight the swap, taking off and a rest are `InCombat`; Retrieve of the full vest is `NotBeltable`, `WrongHand` and `InvalidTarget`. Out of combat a rest refills both.
- [ ] **Step 2: `CritCapTests`' class doc** names the second premise: a unit meets a whole fight in one armour, because no rest runs and no armour changes in a fight. It cites the test above.
- [ ] **Step 3: The replay row.** `A_rest_between_two_fights_replays_identically` (:1529): H also wears leather (item 3) and carries chain mail (item 4). After the rest (entry 6), entry 7 puts the mail on H and entry 8 puts the leather, now in H's pack, on A; the old entries 7-10 become 9-12. The control row, which does not rest, leaves the two out and keeps its indexes. Assert:
  - entry 7 is exactly two `ItemEquipped`, the leather first; entry 8 exactly one;
  - after entry 8 the tick is the rest's, the mark is (that tick, 1), and both members' AC is higher than after the rest; after entry 9 the window is shut;
  - `AssertReplays` as before, whose splits now save inside the window.
- [ ] **Step 4: `Random_party_view_sequences_keep_the_invariants`.** The ally wears leather (item 17). Seeds with `seed % 8 < 4` start with `Rested` at the current tick and fight count; a seed is over capacity when `seed % 4 == 0`, so half of the over-capacity seeds are in the window. Seeds go from 20 to 40. While the window is open, one pick in four (salt 25) is an armour change: member salt 26, off for one in three by salt 27, the item through `ItemOf` among the armour. Step 5 shares the helper, `ArmourCommand`. It must reach armour on, off and exchanged, and an unrested seed must never give an `ItemEquipped`. The prototype accepted 211 commands and reached on 2, off 1, exchanged 83, over-capacity refusals 33, out of an over-capacity pack 4, merges 34, exchanges 43. If a later change starves one, adjust the picks; never drop the check.
- [ ] **Step 5: `Random_sequences_over_every_item_command_keep_the_invariants`.** While the window is open, half of `RandomItemCommand`'s picks (salt 22) are an armour change: member salt 23, off for one in three by salt 24. An accepted rest always opens the window. After every step, whatever produced it, beside `InventoryAssert.Holds` and outside the command switch: an `ItemEquipped` appears only when the command is a `MoveItemCommand` and `ArmourChangeAllowed(before)`. `Holds` drops its armour clause for the whole window, so without this a drink or a set swap could move worn armour unseen. Step 4's harness sends only `MoveItem` and checks the same for every accepted command. `reached` gains "armour on", "armour off", "armour exchanged" and "armour refused RestOnly" (10, 9, 11 and 5 in the prototype; the lowest older row is pickup merge, 2).
- [ ] **Step 6: Mutations.** Clear the pools in the fold for `Equipped`: `Two_Ringed_mails_…` fails. Leave `Rested` out of `Snapshot.Load`: the replay row fails.
- [ ] **Step 7: Verify set, 8,483 tests.** Note the suite's time against the 29 s baseline. Commit: `M1-18c: armour changes in the state tests, the replay row and the random harness`.

---

### Task 6: Docs and M1-18's close-out

**Files:** `docs/roadmap/README.md`, `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md`, `docs/effects-vocabulary.md`, the AB, AR, DH and ITEMS specs, and any source file whose comment Step 6 finds false. Line numbers are HEAD's.

- [ ] **Step 1: RMR notes.** A new "M1-18c notes for owners" after the M1-18b notes (before "AR 17.1 on the M1 data", :4032), in their form: lead's calls, the window table, behaviour changes, FYIs, test numbers that moved (from the final run), versions and evidence, carries, and the Done-when check of the whole step, which also accounts for every id on RM's Implements line (Step 3).
- [ ] **Step 2: Other RMR lines.**
  - :572-573 (ruling 6) and :642-644 (the forward risk): built in M1-18c.
  - :612-614 (the refusal order): append `[Since M1-18c Untrained, for armour entering an armour slot, comes between InvalidTarget and RestOnly.]`
  - :3497-3498 (M1-17g-1 call 6): append `[M1-18c: equal inside a fight, because armour cannot change in one and every fight start refills every instance; between fights two pieces have two pools.]`
  - :2587-2588: armour changes only after a completed rest, and since M1-18c a member can put on armour that strains it.
  - :3612-3614 and :3758-3760: re-confirmed in M1-18c, naming the two tests of Task 5.
  - :4157, the next step: **M1-19**, once M1-18c is merged; M1-18 closes with it. Name M1-19's precondition D-02 (the SRD wording check).
- [ ] **Step 3: RM's M1-18 section (:2199).**
  - Split (:2225): M1-18c **built**, with links to this plan and the notes. The 18c design (:2322): built as designed, with the plan's lead's calls 1-3. "Carried from M1-18b to M1-18c" (:2371): done.
  - Delivers: mark built the `ItemEquipped` bullet (:2393), `CanWear` (:2415: `Untrained` comes before `RestOnly`), `StrengthWarning` (:2418) and both re-confirmations (:2422, :2427).
  - Implements (:2204-2205): add where each id is built. DH-39 here; HE-1 and DH-37 are the hero kit's 2 potions (M1-19) and a recruit's 1 (M2-21); DH-40 is floor 1's guaranteed potion (M1-33, with HE-3), the sundries (M2-18) and the camp-issue potion (M2-20).
  - Check that boxes 1-3 still hold: run the three tests they cite, by name. Box 2's line gains the armour change.
- [ ] **Step 4: Write the carries** below as "Carried from M1-18c" bullets, amending an existing bullet where it says the same.
- [ ] **Step 5: Spec notes, each tagged (M1-18c).**
  - AR :2179-2183: "cannot change mid-run" becomes: per item equals per (unit, property) for `fight` pools, because armour cannot change inside a fight and every fight start refills every instance. Out of combat two pieces have two pools.
  - AR :2212-2226 (`CanWear`): the party view asks it before `RestOnly`, for each piece that goes on; `PartyView.PreviewMove` gives the Strength warning.
  - ITEMS 7.1 (:508): as built, "at a short rest" means from a completed rest until the next tick or fight.
  - ITEMS 18.1 (:2009): armour moves with `ItemEquipped`, on and off; pack or armour → armour, armour → pack; an exchange is two events, the displaced piece first. 18.3 (:2032): `ItemEquipped{item, from, to}`.
  - ITEMS 19.2 (:2274): the fold checks the phase; the party view checks the rest.
  - AB 11.4 (:1055): armour changes are free commands after the rest, not part of its confirmation (owner answer OQ2 (a)). AB 15.2 (:1392): the completion then sets the mark.
  - DH 11.3 (:910) and 20.4 (:2136): the completion then sets the rest mark, which opens the armour window; `RestCompleted{mark}`.
  - `docs/effects-vocabulary.md` :407: `ItemEquipped` is an engine event, not a rule event.
- [ ] **Step 6: Search for leftovers.** `grep -rnE "ArmourChangeAllowed|ItemEquipped|RestOnly|armour cannot change|per \(unit, property\)|M1-18c" docs content src tests dungeon-ttrpg/scripts --include=*.md --include=*.cs --include=*.json`. Every hit outside the plans is still true, or is corrected here.
- [ ] **Step 7: Verify set, then commit** the files above and any source file Step 6 corrected, each by name: `M1-18c: close-out docs; M1-18 is built`.

The GitHub issue (#21: plan link, evidence, closing after the merge) is the lead's work, not a step of this plan.

**Carries:**

| To | Carry |
|---|---|
| M1-19 | Nothing new; its bullet at :2500 becomes "is refused (M1-18c)". |
| M1-25 | The display of `ItemEquipped` (quiet in `GameController` until then). |
| M1-33, M1-37 | Equip now emits `ItemEquipped` outside the window, so it needs its own way past `RestOnly`, not a change to `ArmourChangeAllowed`. The row pack → armour exists; one from `summary` does not. `InventoryAssert.Holds`'s armour clause and the random harness's `ItemEquipped` check need the same exception (an item with `everHeld` unset, ITEMS 19.2). |
| M1-37 | The armour panel reads `PartyView.PreviewMove` (the refusal, and a warning per strained member) and is offered while `Inventory.ArmourChangeAllowed`, the run has not ended and no decision is pending (the query does not check those two; `PreviewMove` does). It says that the next step, drink or fight ends the chance. |
| M2-16 | While `sanctumEngaged` is set and the boss lives, a combat end in the Sanctum does not reset `fight` pools (BR 4.2.5). A party can still leave, rest elsewhere on the floor, change armour there and come back, so a second Ringed armour could be a fresh stop against the same boss. Decide whether that is accepted: per item no longer equals per (unit, property) there. |
| M2-02 | Whether a Downed member's armour can change at a rest. The party view does not read HP. |
| M2-03 | Trinkets share the rest gate (ITEMS 7.1, 18.1, 19.2): worn places join the `ItemEquipped` rows, `PartyView`'s `Move`, the `RestOnly` check and `InventoryAssert`'s worn-item clause; `LocationOccupied` goes between `Untrained` and `RestOnly` (AR 16.3). The first worn item that changes maximum HP, Recovery, Strength or room breaks what `ArmourChangeStateTests.No_M1_armour_changes_HP_Recovery_Strength_or_room` pins (extend it to trinkets): decide then what a change does to current HP, compute room after the swap (ITEMS 5.4), and check that `PreviewMove` reads Strength after the move. |
| M2-18 | The sundries of DH-40 (DH 12.4, 12.5): `healingSundryMin`, `healingSundryMax` and `sundriesPerFloor` on every floor. M1-33 already places floor 1's guaranteed potion. |
| M2-20 | HE-5: the camp top-up of 1 potion, and its `unsellable` camp-issue record (DH 13.2; CN 16.1). |
| M2-20 | A camp opens the same window (ITEMS 7.1): set `Rested`, or its own mark. |

---

## Self-review

- **Coverage:** the design's window and saved shape → Task 1 and Task 3; `ItemEquipped` → Task 2; handler order → Task 3; `PreviewMove` → Task 4; re-confirmations → Task 5; its test list → Tasks 3 and 5; its rewrites → Tasks 2 and 3; its false docs → Tasks 2, 3 and 6; the client's quiet case → Task 2; both M1-18b carries → Tasks 1 and 5.
- **Green alone:** after Task 1 the mark is written and nothing reads it; after Task 2 the event exists and nothing emits it; the gate opens only in Task 3, with the handler.
- **Names** agree across tasks: `RestMark`, `GameState.Rested`, `CheckRested`, `RestCompleted.Mark`, `ItemEquipped`, `TransitionEvent.Equipped`, `Plan`, `Move`, `PreviewMove`, `MovePreview`, `MoveWarning`.
