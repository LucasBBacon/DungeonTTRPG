# M1-15b In-Combat Item Commands Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** items can be handled during a fight. A unit can:
- swap its weapon sets for the bonus action;
- Retrieve from its pack to its belt or an empty spare set, for the action;
- pick up a ground item next to it, for the free interaction.

A unit that dies drops everything it holds onto the ground. Every change goes through the inventory fold. A replay of the event stream rebuilds the inventory across combat boundaries, and the ITEMS 19.2 invariants hold over random sequences of every item command, in and out of combat.

**Architecture:**
- **This is the second of the two plans for roadmap step M1-15** (owner ruling 4 of M1-15a). It builds on M1-15a's `src/Core/Items/` (merged as 14db6f0):
  - the instance and location model;
  - `InventoryFold`, the only writer of item state;
  - `Transitions.Allows`;
  - the `Inventory` queries and `CheckSet`;
  - the out-of-combat `MoveItemCommand` (`PartyView`).
- **Three new location kinds:**
  - `GroundSpot(square, fightId)`;
  - `ClaimedBy(unit, fightId)`: held by a party unit but unusable;
  - `CarriedBy(monster)`.
  The fight id comes from a new counter, `GameState.FightCount`.
- **Three new item events:** `ItemDropped`, `ItemClaimed` and `WeaponSetsSwapped`. The transition table becomes per-phase. The fold tracks combat across a stream.
- **Three new commands:**
  - `SwapWeaponSetsCommand`;
  - `RetrieveCommand`;
  - `PickUpCommand`.
  They are dispatched from the engine's main command switch, never the tick route, and they pay from the turn budget the way `Stand` does.
- **The death drop** is in `Harm.Deal`. It happens after `UnitDied` and before the unit is removed.
- **Versions:** rules version 11, save version 15.

**Tech Stack:** C# 12 / .NET 8; `InventoryFold`, `Transitions`, `Inventory`, `PartyView`, `Engine.Apply`, `AbilityUse.Denied`, `Harm.Deal`, `Turns.BeginCombat`, `Snapshot`/`StateDigest`, the command log; xUnit; the Godot client's `GameController.Play`.

**Spec:** [`docs/roadmap/m1-vertical-slice.md`, M1-15](../../roadmap/m1-vertical-slice.md#m1-15-items-and-inventory). This plan covers the in-combat half and the M1-15a carry list. In `docs/superpowers/specs/2026-11-16-items-inventory-design.md` (ITEMS) it implements:
- **ITEMS 5.2 and 5.4:** the spare set, and `claimed` outside capacity.
- **ITEMS 6.2:** placement into stacks.
- **ITEMS 7.1–7.3:** the in-combat rows (set swap, pick up or seize, Retrieve, "Belt to pack | Not allowed") and the greyed reasons `NotAdjacent`, `NoFreeInteraction`, `HardRequirement` (reserved) and `StrengthThreshold` (row only).
- **ITEMS 18.1 and 18.3:** `ground`, `claimed`, `carried`, the in-combat rows, `ItemDropped`, `ItemClaimed` and `WeaponSetsSwapped`.
- **ITEMS 19.2:** the run-time invariants over every command.
- **I-5:** its swap, Retrieve and pickup rows (AB 7.2, AB:495-497).
- **The enemies design** (`docs/superpowers/specs/2026-11-16-enemies-design.md`, ENM): 15.6, the holder-death drop and the nearest safe square; 15.8, pickup in or next to the square; 19.3, the `ItemDropped` reason `death`.

## Rulings that bind this step

Owner, M1-15b answers (2026-12-05):
1. **The fight id is a counter, `GameState.FightCount`.** It starts at 0, and `Turns.BeginCombat` raises it by 1. While `Combat` is set, the current fight's id is `FightCount`. `CombatState` does not change.
2. **The fold tracks combat across a stream.** `InventoryFold.ApplyAll` keeps an in-combat flag:
   - it is seeded from the state;
   - `CombatStarted` sets it, and `CombatEnded` clears it;
   - it is passed to each event's transition check.
   No event's shape changes for this.
3. **A party unit other than the hero that dies drops everything it holds** to the ground with `ItemDropped{death}`, just as a monster does. This covers its claimed items. ITEMS 18.1 gains the death rows from party places to `ground` (flagged for the ITEMS owner).
4. **A mid-fight pickup puts only weapons in the spare set** (the literal ITEMS 7.1). Shields, foci, armour, non-beltable consumables and anything else are claimed. ITEMS owns this; the different wording in AB 7.2 (AB:496) and ENM 15.8 (ENM:2991) is recorded as a contradiction for those documents.
5. **In-combat merges.** Pickup and Retrieve top up matching belt stacks, following ITEMS 6.2 and 7.1. ITEMS 18.1 gains the in-combat merge rows.
   - A partial Retrieve still costs the action.
   - A Retrieve that moves no dose is refused `BeltFull`.
6. **Retrieve out of combat is free.** The command names its destination as an `ItemPlace` (a belt index, or the spare set and a hand), as `MoveItemCommand` does, and it shares the party view's placement checks.
7. **Greyed reasons:**
   - `HardRequirement` is reserved as a `CommandError` with a greyed row and string, and nothing returns it (the `LocationOccupied` precedent).
   - `StrengthThreshold` gets a greyed row and string only, with no `CommandError` member. It is a warning (AR 16.3, W 10.1), and M1-16 builds the warning query.
8. **A holder drops on death whenever it dies.**
   - Out of combat the ground item's fight id is `0`.
   - The drop square is the holder's square if it is passable. Otherwise it is the nearest passable square by grid distance, then by the direction order N, NE, E, SE, S, SW, W, NW, then by square index (ENM 15.6).
   - In M1, "safe" means passable (in bounds and not a wall). M1-30 adds the hazard test.

Earlier rulings that still bind:
- **M1-15a ruling 1:** the weapon sets are A and B, and `Unit.ActiveSet` says which is active. "The swap moves no item and emits `WeaponSetsSwapped{unit}`."
- **M1-15a ruling 2:** `InventoryFold.Apply` is the only writer of item state. This plan widens the rule to `Unit.ActiveSet`, which the fold writes on `WeaponSetsSwapped` (call 2).
- **M1-15a ruling 5:** `InCombat` means "not during combat"; `NotInCombat` means "only in combat".
- **M1-15a ruling 6 and the over-capacity ruling** (README "M1-15a notes for owners"):
  - armour changes are refused `RestOnly` until M1-18;
  - an exchange out of an over-capacity pack is allowed when it does not grow the pack.

## Global Constraints

- **ITEMS 7.1 (verbatim, in combat):**
  - Swap weapon sets: "Bonus action **(settled)**"; out of combat, "Free".
  - Pick up or seize: "**Free interaction (settled); it always succeeds.** A consumable goes to a free belt slot or a matching stack. A weapon goes to an empty spare set; wielding it is the set swap (bonus action, settled). Otherwise the item (or a stack's remainder, 6.2) becomes **claimed**: the unit holds it, it is unusable this fight, and it is resolved at the summary."
  - Retrieve: "pack to belt or to an empty spare set … **Action** (`packInCombat: action`, a client decision) … Never a failsafe in combat"; out of combat, "Free".
  - "Belt to pack; reshuffling | Not allowed". Armour: "Not allowed (`InCombat` …)". "Drop | **No command**".
- **ITEMS 7.2:** "No in-combat command moves an item between a pack and any other place except Retrieve." "**Moving items never costs ticks and never refills a pool.**"
- **ITEMS 5.2:** the spare set "is **empty** only when both hands are empty".
- **ITEMS 5.4:** "Nothing can be added over capacity: Take becomes Swap, and a mid-fight pickup goes to `claimed`." Claimed items sit outside every capacity.
- **ITEMS 6.2:** "a stackable item first fills matching stacks in the destination place, lowest slot index first (ties by instanceId), then takes a free slot there."
- **ITEMS 12.9:** "Strength and training gate **wearing, never carrying**." No requirement refuses a pickup.
- **AB 7.1** (AB:432): `free` is "The turn's one free interaction".
- **ENM:2901:** "**Enemies never pick up party items or any dropped item**". Pickup is for party units only.
- **ENM 15.6:** "Loot is never destroyed". The drop goes in the holder's square, or the nearest safe square.
- **ITEMS 18.3:** "Each event carries the instanceIds, units and locations it changes, so a replay rebuilds the state exactly (19.2)."
- **ITEMS 18.4:** "Inventory operations never draw from any random stream."
- **Determinism:** the DUN001–DUN012 analyzers stay green:
  - no floats, `System.Random` or clocks;
  - no enumeration of a Dictionary or HashSet;
  - sorts only with `[TotalComparer]` or `StringComparer.Ordinal`;
  - `IntMath` for signed `/` and `%`;
  - `checked(...)` arithmetic.
  Item sets are id-sorted `ImmutableArray`s.
- **Out of scope:**
  - **Flee:** the claimed→pile row, the flee pile and the 19.2 flee test. No flee command exists (`CombatEndReason` has only `Win`). Carried to M1-33, and raised as a roadmap gap.
  - **M1-33 and M1-37:** the rows from ground and claimed to the summary, the ENM 15.8 auto-gather, and `LootSummary`.
  - **M1-22, M1-23 and M1-33:** generation into `carried`, and monsters using what they carry. 15b tests seed `carried` items through `ItemCreated` fixtures.
  - **M1-30 and D-06:** keys reaching or leaving `PartyKeys` by pickup, and hazards in the drop search.
  - **M1-16:** the Strained warning (`StrengthThreshold`), `strengthClass`, W 11.2 grips, and W 11.3's hand swap in combat.
  - **M1-17:** armour `Untrained` and the AC of a shield in the active set.
  - **M1-25 and M1-37:** any client UI (buttons, a ground-pile marker).
  - **M2:** routed, yield and disarmed drops; Hand over, Administer, Take from Downed, `ItemSplit` and Steal. Approval of `freeOncePerFight` (`retrieveFreeUsed`) is also not in this plan.

## Plan-level calls (mine, flagged for review)

1. **Locations and the fight count** (`src/Core/Items/ItemLocation.cs`, `src/Core/State/GameState.cs`, `src/Core/Combat/Turns.cs`):
   - **New kinds.** `LocationKind` gains, appended in this order, `Ground`, `Claimed`, `Carried`. New sealed records:
     - `GroundSpot(GridPos Square, int FightId)`, with `Holder` null;
     - `ClaimedBy(UnitId Unit, int FightId)`, with `Holder` `Unit`;
     - `CarriedBy(UnitId Monster)`, with `Holder` `Monster`.
     All three have no slots: any number of items may share a square or a holder, so `SameSlot` stays `false` for them (add a comment).
   - **`GameState.FightCount`.** A trailing `int FightCount = 0`. `Turns.BeginCombat` sets `FightCount + 1` on the state it returns. This draws nothing.
   - **`GameState.CheckItems`** gains the map and the fight count: `CheckItems(GridMap map, ImmutableArray<Unit> units, ImmutableArray<ItemInstance> items, int nextItemId, int coin, int fightCount)`. Its callers are:
     - `Snapshot` load (Snapshot.cs:375), which passes `state.Map` and, from Task 3, the loaded fight count (0 until then);
     - `InventoryAssert` (:28);
     - `ItemModelTests` (:118, :119, :171): call-site edits only, passing a fixture map large enough for its locations and `fightCount: 0`;
     - `PartyViewTests` (:103): a call-site edit only, passing `r.State.Map` and `r.State.FightCount`.

     Add `internal static void CheckItems(GameState s)`, which forwards the state's fields, for state-based callers. 15a tests change only at these call sites, and their assertions and data stay the same. New refusals, each an `ArgumentException` with `param = "items"` unless noted:
     - a `GroundSpot` square outside the map, or on a wall (`!map.IsWalkable`);
     - a `GroundSpot` fight id outside `0..fightCount`;
     - a `ClaimedBy` fight id outside `1..fightCount`;
     - a `CarriedBy` holder that is not an existing `Faction.Enemy` unit;
     - any other held kind whose holder is not an existing `Faction.Party` unit (the 15a rule, now scoped);
     - `fightCount < 0` (`param = "fightCount"`).

     There is deliberately **no** load check tying `Combat != null` to `FightCount ≥ 1`. About 80 existing tests build a fight by hand with `FightCount` 0, and they hold no claimed or ground items. Core code never clamps or defaults a fight id. Record this in the owner notes as a known gap.
   - **`ItemFixtures.Fight(GameState s, params UnitId[] order)`** (test side) is `s with { Combat = new CombatState([.. order], 0, 1), FightCount = s.FightCount + 1 }`. Every 15b in-combat test uses it, or `Turns.BeginCombat`, and never a bare `CombatState`. The fixtures for pickup claims, death drops and earlier fights start from `FightCount = 2`, so the expected fight id (3) differs from both 0 and 1.
   - **Move PartyView's private `InPartyPlace` (PartyView.cs:270) to `internal static Inventory.InPartyPlace`.** It is now true only for the kinds `WeaponSet`, `Armour`, `Belt` and `Pack`, and PartyView calls the moved method. `MoveItemCommand` on a ground, claimed or carried item is therefore refused `InvalidTarget` (step 4 of the 15a order), never thrown.
   - **`Inventory.IsSpareEmpty(GameState s, UnitId unit) : bool`**: both hands of `Spare(s, unit)` are empty.
2. **Events, the transition table and the fold** (`src/Core/Engine/Events.cs`, `src/Core/Items/Transitions.cs`, `src/Core/Items/InventoryFold.cs`):
   - **Events** (none is a rule event):
     - `ItemDropped(int Item, UnitId Unit, ItemLocation From, GroundSpot To, DropReason Reason)`, with `public enum DropReason { Death }` (M2 appends `Routed`, `Yield`, `Disarmed`);
     - `ItemClaimed(int Item, ItemLocation From, ClaimedBy To)`;
     - `WeaponSetsSwapped(UnitId Unit)`.
   - **`TransitionEvent`** gains `Dropped` and `Claimed`. **`Transitions.Allows(from, to, inCombat, e)`** is restructured as a table of rows, each giving (from kinds, to kinds, phase, event):

     | From | To | Phase | Event | Source |
     |---|---|---|---|---|
     | WeaponSet, Belt, Pack | WeaponSet, Belt, Pack | out of combat | Moved | 15a, row 19 |
     | Belt, Pack | Belt, Pack | out of combat | Merged | 15a |
     | Pack | Belt, WeaponSet | in combat | Moved | Retrieve, ITEMS:1914 |
     | Pack | Belt | in combat | Merged | Retrieve, ruling 5 |
     | Ground | Belt, WeaponSet | in combat | Moved | pickup, ITEMS:1910 |
     | Ground | Belt | in combat | Merged | pickup, ruling 5 |
     | Ground | Claimed | in combat | Claimed | pickup, ITEMS:1910 |
     | Carried, WeaponSet, Armour, Belt, Pack, Claimed | Ground | any | Dropped | death, ITEMS:1901 and ruling 3 |

     Every other combination is false. `PartyKeys` is in no row.
   - **The fold.**
     - `Apply(GameState s, GameEvent e)` stays public and uses `s.CombatActive`.
     - A new `internal static GameState Apply(GameState s, GameEvent e, bool inCombat)` does the work.
     - `ApplyAll(s, events)` starts with `inCombat = s.CombatActive`, sets it on `CombatStarted`, clears it on `CombatEnded`, and passes it on (ruling 2).
     - New cases. Each throws `InvalidOperationException` naming the event when the event does not fit:
       - `ItemDropped`: the item exists, its location equals `From`, `From.Holder == Unit`, and `Allows(From.Kind, Ground, inCombat, Dropped)`.
       - `ItemClaimed`: the item exists, its location equals `From`, and `Allows(From.Kind, Claimed, inCombat, Claimed)`.
       - `WeaponSetsSwapped`: the unit exists, and its `ActiveSet` flips (A↔B). This is the fold widening ruling 2 to `ActiveSet`.
3. **Persistence and digest (save version 15)** (`src/Core/Persistence/Snapshot.cs`, `src/Core/State/StateDigest.cs`):
   - **`StateDto`** gains `fightCount`, required, at the next free order after `coin`.
   - **`LocationDto`** gains:
     - the kinds `ground`, `claimed` and `carried`;
     - the fields `x`, `y` and `fightId`, each written only where the kind uses them.

     Field use by kind:
     - `ground`: x, y, fightId;
     - `claimed`: unit, fightId;
     - `carried`: unit.

     The `fits` switch refuses any unused field, so the 15a kinds now also refuse x, y and fightId.
   - **Digest:**
     - `StateRecord` goes from `BeginRecord(23)` to `BeginRecord(24)`, with field 23 `FightCount`.
     - `LocationRecord` goes from `BeginRecord(5)` to `BeginRecord(8)`: fields 5 `x`, 6 `y` and 7 `fightId`, each optional and written where the kind uses it.
     - Update the doc comment.
   - **`Snapshot.CurrentVersion` becomes 15**, with its history line. Sweep the tests that pin 14, and move the "future" version to 16.
4. **The set swap** (`src/Core/Engine/Commands.cs`, new `src/Core/Items/CombatItems.cs`, `Engine.cs`, `CommandLog.cs`):
   - `public sealed record SwapWeaponSetsCommand(UnitId Unit) : Command`.
   - **Refusals, in order:**
     1. `UnknownUnit`.
     2. `InvalidTarget`: the unit is not a party unit.
     3. In combat only, in this order:
        - `NotYourTurn` (`!combat.HoldsTurn`);
        - the denial from `AbilityUse.Denied(rules, s, unit, CostKind.Bonus, budget)`;
        - `NoBonusActionLeft` (`Budget.BonusUsed`).
   - **On success:**
     - the command emits `WeaponSetsSwapped(Unit)` and folds it;
     - in combat it sets `Budget with { BonusUsed = true }` (the handler writes the budget, as `ApplyStand` does; no cost event);
     - out of combat it is free.
     Swapping to an empty set is allowed.
   - **Handler shape.** `internal static StepResult Swap(GameState s, SwapWeaponSetsCommand command, RulesContext rules)` has the same shape as `PartyView.Apply` (PartyView.cs:25). It is dispatched in Engine.cs's switch as `SwapWeaponSetsCommand swap => CombatItems.Swap(state, swap, rules)`. A refusal returns `s` unchanged with no events, as `PartyView.Reject` does. Retrieve and PickUp use the same shape.
   - **No tick.** Every command in this plan goes in the switch at `Engine.Apply`, next to `MoveItemCommand`. `Tick`, `Phase` and both stream counters are unchanged. An accepted item command still passes through `Engine.Apply`'s TriggerDispatch and Settle (Engine.cs:322-357). In a fight that is not won, both do nothing, so the result is exactly the handler's events.
   - **Command log:**
     - The `swapWeaponSets` tag writes `unit`.
     - `CommandLog.FromDto`'s item-field guard becomes a per-type allow-list. Each of `moveItem`, `swapWeaponSets`, `retrieve` and `pickUp` accepts exactly its own fields, and every other type refuses all of them.
     - Each new `FromDto` case refuses every field its command does not read: `dir`, `decision`, `option`, `skill`, `ability`, `mode` and `drag` on all three, `unit` on `retrieve`, and item fields per the allow-list. `MoveItemFromDto` keeps its current guard.
   - **Rules version 11** (`RulesVersion.Current`, and the `RunConfigTests` pin).
5. **Retrieve** (`src/Core/Items/CombatItems.cs`, `src/Core/Items/PartyView.cs`):
   - `public sealed record RetrieveCommand(int Item, ItemPlace To) : Command`. The `To.Kind` is `Belt` or `WeaponSet`. `To.Owner` is the unit whose pack holds the item and whose belt or spare set receives it.
   - **Shared placement.** `PartyView`'s `Matches` and the W 11.1 final-contents check (`CheckSet` over `FinalAt`) become `internal` helpers used by both handlers. 15a's refusal order and behaviour do not change: `PartyViewTests` stays green unedited.
   - **Refusals, in order:**
     1. `UnknownItem`.
     2. `UnknownUnit` (`To.Owner`).
     3. `InvalidTarget`, if any of these holds:
        - the owner is not a party unit;
        - the item is not in a `PackSlot` of `To.Owner` (so a claimed, ground or belt item is refused);
        - `To.Kind` is not `Belt` or `WeaponSet`;
        - a field the kind does not read is non-default (the 15a rule);
        - the belt index is negative;
        - for `WeaponSet`, `To.Set` is not `Inventory.Spare(owner)`;
        - for `WeaponSet`, the spare set is not empty (`IsSpareEmpty`). Retrieve never exchanges, and `LocationOccupied` stays reserved.
     4. `InCombat`: in combat, the item is a failsafe (`ItemCategory.Talisman`). ITEMS 7.1, AB 7.2 and consumables 14.5 all say a failsafe is "never" Retrieved in combat. It is a fixed property of the item, so it comes before the turn and cost checks.
     5. In combat only, in this order:
        - `NotYourTurn`;
        - the denial from `AbilityUse.Denied(..., CostKind.Action, ...)`;
        - `NoActionLeft`.
        The cost is `rules.Inventory.PackInCombat`, which is `Action`.
     6. `NotBeltable`: a belt destination with a non-beltable item.
     7. `WrongHand` / `HandBlocked` from `CheckSet` on the spare set's final contents.
     8. Room, for a `Belt` destination only (as `PartyView.CheckRoom`, which gives `false` for a weapon set). In this order:
        - `OverCapacity` if the owner's belt is over capacity before the command;
        - `BeltFull` if the index is `≥ BeltCapacity`, or if the named slot holds a non-matching item or a matching stack with no room (`Spent == 0`). Such a Retrieve would move no dose (ruling 5).

        A `WeaponSet` destination has no room check: its only limit is the empty spare set (step 3), and the source pack only shrinks.
   - **Retrieve merges only into the named slot's occupant**, as MoveItem's one-slot rule does (15a; ruling 6). The "fill every matching stack, lowest index first" rule of ITEMS 6.2 applies to pickup's automatic destination (call 6). Record this in the README owner notes.
   - **On success:**
     - A belt slot holding a matching stack gets `ItemMerged` of `min(item.Count, occupant.Spent)` doses. The remainder stays in the pack, and the action is still spent.
     - Otherwise the item moves whole with `ItemMoved` to the place.
     - In combat it sets `ActionsUsed + 1`; out of combat it is free.
   - **Command log:** the `retrieve` tag writes `item`, `place` (`belt | weaponSet`), `owner`, and `set`/`hand`/`index` exactly when they are non-default (15a's rule).
6. **Pickup** (`src/Core/Items/CombatItems.cs`, `Engine.cs`, content):
   - `public sealed record PickUpCommand(UnitId Unit, int Item) : Command`.
   - **Refusals, in order:**
     1. `UnknownItem`.
     2. `UnknownUnit`.
     3. `NotInCombat` (out of combat, a pickup is "n/a"; ITEMS 7.1).
     4. `NotYourTurn`.
     5. `InvalidTarget`, if any of these holds:
        - the unit is not a party unit;
        - the item is not on the ground;
        - the item's category is `key` (keys are M1-30's and D-06's).
     6. `NotAdjacent`: the Chebyshev distance (`GridPos.Distance`) from the unit's square to the item's square is more than 1. There is no line-of-sight check: "in or next to your square".
     7. `NoFreeInteraction` (`Budget.FreeUsed`).

     Pickup has no condition-denial step. `AbilityUse.Denied` returns null for `CostKind.Free` (AbilityUse.cs:295), and `Denies` has no free-interaction field (ConditionDefinition.cs:382). So in M1 an Incapacitated unit (Stunned, Held, Asleep, Frozen, Petrified) or a Surprised one can still pick up on its turn. Flag this for the conditions owner in the README notes with one question: should `Denies` gain a free-interaction flag, or should Incapacitated imply no free interaction? The answer also covers M2's Hand over and Take from Downed.

     A pickup never refuses for room or for requirements: "it always succeeds" (ITEMS 7.1 and 12.9).
   - **Destination**, automatic and in this order (ITEMS 6.2 and 7.1, rulings 4 and 5):
     - **An item whose record is `Beltable`** (ItemRules rule 4: a consumable other than a remedy, or a scroll, a wand or a talisman). This reads ITEMS 7.1's "A consumable" as "a beltable item", matching ITEMS 5.2's belt as the only in-combat place for all four; it is flagged to the owner in Task 9:
       - it first fills the unit's matching belt stacks, lowest index first, ties by id, each with `ItemMerged`;
       - any remainder then takes the lowest free belt index below `BeltCapacity` with `ItemMoved`, unless the belt is over capacity;
       - any remainder still on the ground is claimed.
     - **A weapon** goes to the spare set's main hand if the spare set is empty, with `ItemMoved`. Otherwise it is claimed.
     - **Anything else is claimed.**
     - "Claimed" means `ItemClaimed` to `ClaimedBy(unit, s.FightCount)`.
     - Doses that merge leave the ground instance. What is left of it moves or is claimed whole, so no `ItemSplit` is needed.
   - **On success:** the command sets `Budget with { FreeUsed = true }`.
   - **New `CommandError` members**, appended after `LocationOccupied` in this order: `NotAdjacent`, `HardRequirement`. Each gets a greyed row with `"doc": "items"` and a string `items.greyed.<Id>`:
     - `NotAdjacent`: "Not next to it";
     - `HardRequirement`: "Requirement not met".

     `HardRequirement` is returned by nothing (ruling 7). Add one greyed row for `StrengthThreshold` ("Too heavy to wield well"), with no enum member. The parity test already accepts a row without a member. Regenerate the content hashes.
   - **Command log:** the `pickUp` tag writes `unit` and `item`.
7. **The holder-death drop** (`src/Core/Combat/Harm.cs`, new `src/Core/Items/Drops.cs`):
   - In `Harm.Deal`'s non-hero branch, after `UnitDied` and before `Remove`:
     - every item whose `Location.Holder == target` gets one `ItemDropped(item, target, item.Location, GroundSpot(square, fightId), DropReason.Death)`, in id order;
     - these cover carried items, every party place and claimed items;
     - each one is folded through `InventoryFold.Apply`, and the events go into `HarmResult.Events` right after `UnitDied`.
     - `square = Drops.Square(s.Map, pos)` (ruling 8);
     - `fightId = s.CombatActive ? s.FightCount : 0`.

     The drop happens while `Combat` is still set, because the win check comes later in `Settle`. `PartyKeys` items have no holder and stay put. The hero's death ends the run with `RunEnded` and drops nothing (DH 20.3 step 7).
   - **`Drops.Square(GridMap map, GridPos at) : GridPos`.** It returns `at` if `map.IsWalkable(at)`. Otherwise it searches rings at Chebyshev distance 1, 2, … for the first walkable square. Within a ring the order is:
     - first by the `Direction` whose `Offset()` equals `(Math.Sign(dx), Math.Sign(dy))`, where `(dx, dy)` is the square's offset from `at`, in enum order N, NE, E, SE, S, SW, W, NW (N is (0,−1)). So (+1,−2) and (+2,−1) are both NE, and (0,−2) is N;
     - then by square index (`y * width + x`).

     Write it as a scan of each ring's bounding square that keeps the best (direction, index) key, with no sort. This is a plan-level reading of ENM 15.6 beyond ring 1, where the spec is silent; record it in the owner notes and in ITEMS 18.1. In M1 a dying unit always stands on a walkable square (units never occupy walls, and the only `TileChanged`, Engine.cs:1442, turns a shrine into floor), so only the `Drops_Square` test reaches the ring search. The map always has a walkable square; if somehow none exists it throws.
   - Update `Harm.Deal`'s summary: a non-hero death emits `UnitDied`, then one `ItemDropped` per held item in id order, then the removal and the source-tied ends.
8. **What 15b proves of "Done when", and how** (`tests/Core.Tests/InventoryAssert.cs`, `InventoryReplayTests.cs`):
   - **`InventoryAssert.Holds(rules, before, after, bool retrieve = false)`** gains these checks:
     - every key is in `PartyKeys`, on the ground, or carried; no key is in a party place other than `PartyKeys`;
     - if `before.CombatActive` and `!retrieve`, no pack's contents changed (the same ids and the same `Spent`; nothing added or removed), except items removed by a death drop;
     - no armour-slot item moved, except by a death drop;
     - every fight id is within the call 1 bounds (through `CheckItems`).

     **An item counts as removed by a death drop** if and only if all of these hold:
     - its before-location's `Holder` is absent from `after.Units`;
     - its after-location is a `GroundSpot`;
     - that spot's fight id equals `before.CombatActive ? before.FightCount : 0`.

     Any other item that changes to a `GroundSpot` fails.
   - **The random walk.** Its fixture:
     - **Placement:** the hero, the ally and two enemies stand on a 2×2 block of open squares, so every pair is at Chebyshev distance 1.
     - **Start:** the fight is started with `Turns.StartCombat`, so `FightCount` is 1. Then the walk runs `ResumeIfVacated` or `BeginRound1`, as existing combat fixtures do, so that a unit holds the turn.
     - **Carried items:** enemy 1 carries a 3-dose potion P and a longsword; enemy 2 carries a shield and a remedy.
     - **Party items:** the hero's belt holds P with `Spent = 1`, and its pack holds P ×2 and a talisman. The ally's spare set is empty.

     With a fixed list of seeds and a deterministic test-side generator over the current state, the walk mixes:
     - `MoveItemCommand`, `SwapWeaponSetsCommand`, `RetrieveCommand` and `PickUpCommand`;
     - `EndTurnCommand` (through the engine). When an enemy holds the turn, the generator ends its turn; no monster AI is needed;
     - fixture kills: `Harm.Deal` with a lethal fixed roll, never on the hero. Each is followed at once by `CombatEnd.EndIfWon` and then, if the fight is still on, `Turns.ResumeIfVacated`, as Harm.Deal's contract requires. The walk never leaves a won fight for an item command to settle;
     - combat start (`Turns.StartCombat`), only while no fight is on, so the walk also reaches out-of-combat Retrieve and swap. Combat ends only through the `EndIfWon` after a kill.

     After every accepted step, kills and combat start and end included, it asserts:
     - `Holds`;
     - `InventoryFold.ApplyAll(before, events)` equals `after` in `Items`, `NextItemId`, `Coin` and every surviving unit's `ActiveSet`. This is how 15b proves "every location change matches a row": the fold is the only writer, and each item event case checks `Transitions.Allows` under the tracked combat flag;
     - for item commands only, that both stream counters are unchanged.

     It counts and asserts that it reached each of these, failing with a message that names any counter it never reached:
     - a pickup merge, a pickup claim, a weapon to the spare set;
     - a Retrieve merge, a Retrieve move, a refused in-combat talisman Retrieve;
     - an in-combat swap;
     - a death drop;
     - a refusal of each new command.

     Check that the fixed seed list reaches every counter together. If a counter is hard to reach at random, add a short scripted prefix before the random steps.
   - **Replay:** a scripted fight:
     1. a monster carrying items is killed and drops them;
     2. pickups (a merge, a move, a claim), a Retrieve and a swap;
     3. a save and load in the middle;
     4. an ally holding items dies;
     5. the win;
     6. an out-of-combat `MoveItemCommand`.

     All events are collected. The script's start state has an empty inventory, and the seed items are emitted as `ItemCreated`. `ApplyAll` over the whole stream must rebuild `Items`, `NextItemId`, `Coin` and every surviving unit's `ActiveSet`.

## Review Focus

1. **The death drop leaves a sound state.** When an ally holding a pack, a belt stack, a set and a claimed item dies mid-fight:
   - every item ends on the ground at its square, with the current fight id;
   - the events come in the order `UnitDied`, the drops in id order, then the removal's ends;
   - the state saves and loads;
   - a later win (`CombatEnded`) folds cleanly.
2. **Pickup always succeeds and conserves doses.**
   - A 3-dose ground potion picked up with one matching belt stack missing 1 dose and no free slot: 1 dose merges, and 2 doses are claimed.
   - The sum of counts per record is unchanged, and nothing is left on the ground with count 0.
3. **A refusal costs nothing**, for every refusal of swap, Retrieve and pickup:
   - the same state instance, no events, an unchanged budget;
   - unchanged `Tick`, `Phase`, `NextEventSeq` and stream counters.
4. **Replay across a fight boundary.** Folding the whole scripted stream (opener to win, then an out-of-combat move) from an empty inventory rebuilds the final items and `ActiveSet`s. Folding from a state saved mid-fight also works.
5. **Out of combat, the party view cannot reach ground, claimed or carried items.**
   - `MoveItemCommand` on each of them is `InvalidTarget` and does not throw.
   - Pickup out of combat is `NotInCombat`.
   - A claimed item can never be retrieved, swapped or moved.

---

## Task 1: Locations, the fight count and the load checks

**Files:**
- Modify: `src/Core/Items/ItemLocation.cs`, `src/Core/State/GameState.cs` (`FightCount`, `CheckItems`/`CheckLocation`), `src/Core/Combat/Turns.cs` (`BeginCombat`), `src/Core/Items/Inventory.cs` (`InPartyPlace`, `IsSpareEmpty`), `src/Core/Items/PartyView.cs` (use `InPartyPlace`), `src/Core/Persistence/Snapshot.cs` (the `CheckItems` call site), `tests/Core.Tests/InventoryAssert.cs` (the new `CheckItems` signature, and the key rule from call 8), `tests/Core.Tests/ItemModelTests.cs` (call sites only), `tests/Core.Tests/ItemFixtures.cs` (`Fight`).
- Test: `tests/Core.Tests/ItemLocationTests.cs` (new), `tests/Core.Tests/PartyViewTests.cs` (the :103 `CheckItems` call site, plus appended tests).

**Interfaces:**
- Consumes: 15a's `ItemLocation`, `CheckItems`, `Inventory.Spare`, `PartyView`.
- Produces:
  - `LocationKind.Ground/Claimed/Carried`, `GroundSpot`, `ClaimedBy`, `CarriedBy`;
  - `GameState.FightCount`;
  - `GameState.CheckItems(GridMap, ImmutableArray<Unit>, ImmutableArray<ItemInstance>, int nextItemId, int coin, int fightCount)`;
  - `GameState.CheckItems(GameState)`;
  - `Inventory.InPartyPlace(GameState, ItemInstance) : bool`, `Inventory.IsSpareEmpty(GameState, UnitId) : bool`;
  - `ItemFixtures.Fight(GameState, params UnitId[])`.

- [ ] **Step 1: Write the failing tests** (`ItemLocationTests`):
  - `New_kinds_report_kind_and_holder`: ground has no holder, claimed's holder is its unit, carried's is its monster.
  - `Slotless_kinds_share_places`: two items on one ground square, two claimed by one unit and two carried by one monster all pass `CheckItems`.
  - `BeginCombat_raises_the_fight_count_and_draws_nothing`: it goes from 0 to 1, and a second fight makes it 2; both stream counters are unchanged by the increment, compared with the 15a `BeginCombat`'s draws.
  - `CheckItems_refusals_for_the_new_kinds` (theory, asserting the param):
    - a ground square off the map;
    - a ground square on a wall;
    - a ground fight id of −1;
    - a ground fight id above `fightCount`;
    - a claimed fight id of 0;
    - a claimed fight id above `fightCount`;
    - a carried item held by a party unit;
    - a carried item held by an unknown unit;
    - a belt item held by an enemy;
    - `fightCount` −1.
  - `A_ground_item_with_fight_id_0_passes_CheckItems_at_fight_count_0` (ruling 8's out-of-combat case), with the contrast that a claimed fight id of 0 is refused.
  - `Fight_raises_the_fight_count_as_BeginCombat_does`.
  - `IsSpareEmpty`: true with both spare hands empty; false with either occupied.
  - `PartyViewTests` appends `MoveItem_refuses_ground_claimed_and_carried_items` (theory, `InvalidTarget`, no throw).
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "ItemLocationTests|PartyViewTests"`. Expected: FAIL (the types and members are missing).
- [ ] **Step 3: Implement call 1.** Update every `CheckItems` caller.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: everything passes. No 15a test assertion changed: the only edits to 15a tests are the `CheckItems` call sites (InventoryAssert, ItemModelTests, PartyViewTests:103) and `InventoryAssert`'s key rule.
- [ ] **Step 5: Commit** `M1-15b: ground, claimed and carried locations; the fight count`.

## Task 2: Events, the per-phase transition table and the fold

**Files:**
- Modify: `src/Core/Engine/Events.cs`, `src/Core/Items/Transitions.cs`, `src/Core/Items/InventoryFold.cs`.
- Test: `tests/Core.Tests/InventoryFoldTests.cs` (append, plus three 15a edits), `tests/Core.Tests/TransitionTableTests.cs` (new).

**Interfaces:**
- Consumes: Task 1's kinds.
- Produces:
  - `ItemDropped`, `DropReason`, `ItemClaimed`, `WeaponSetsSwapped`;
  - `TransitionEvent.Dropped/Claimed`;
  - `internal static GameState InventoryFold.Apply(GameState, GameEvent, bool inCombat)`.

- [ ] **Step 1: Write the failing tests:**
  - `TransitionTableTests.Every_row_of_the_table` (theory over the call 2 table). It enumerates every (from kind, to kind, phase, event) tuple, all 8 × 8 × 2 × 4, asserts `Allows` is true exactly for the table's rows, and spot-checks named cases:
    - in combat Pack→Belt Moved is true;
    - in combat Belt→Pack Moved is false;
    - in combat WeaponSet→WeaponSet Moved is false;
    - out of combat Ground→Belt Moved is false;
    - Armour→Ground Dropped is true in both phases;
    - Ground→PartyKeys is false for every event.
  - `InventoryFoldTests`:
    - `ItemDropped_moves_a_carried_item_to_the_ground` (in combat and out);
    - `ItemDropped_refuses_a_wrong_from_or_unit`;
    - `ItemClaimed_moves_a_ground_item_to_claimed_in_combat_only`;
    - `WeaponSetsSwapped_flips_the_active_set` (A→B→A);
    - `WeaponSetsSwapped_for_an_unknown_unit_throws`;
    - `ApplyAll_tracks_combat_across_the_stream`. Out of combat, then `CombatStarted`, then an in-combat Ground→Belt `ItemMoved`, then `CombatEnded`, then an out-of-combat Belt→Pack `ItemMoved`: everything folds. The same in-combat event without the preceding `CombatStarted` throws.
  - Three 15a fold tests change, because ruling 5 and Retrieve add in-combat rows. No other 15a fold test changes.
    1. `Moved_rows_out_of_combat` gains a fourth `InlineData` parameter, `bool inCombatAllowed`, and asserts `Assert.Equal(inCombatAllowed, Allows(from, to, true, Moved))`. It is true only for Pack→WeaponSet and Pack→Belt.
    2. `Merged_rows_out_of_combat` does the same, true only for Pack→Belt.
    3. `ItemMerged_refusals_throw`'s "inCombat" case merges Belt into Pack: source `BeltSlot(Hero, 1)`, target `PackSlot(Hero, 0)`. Its message becomes "merges Belt into Pack in combat". Belt→Pack Merged has no in-combat row, so the throw still happens.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "TransitionTableTests|InventoryFoldTests"`. Expected: FAIL.
- [ ] **Step 3: Implement call 2.**
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-15b: item drop, claim and set-swap events; the per-phase transition table; the fold tracks combat`.

## Task 3: Save version 15 and the digest

**Files:**
- Modify: `src/Core/Persistence/Snapshot.cs`, `src/Core/State/StateDigest.cs`, the tests that pin the save version (sweep).
- Test: `tests/Core.Tests/ItemPersistenceTests.cs` (append).

**Interfaces:**
- Consumes: Task 1's kinds and `FightCount`.
- Produces: save version 15, and the `LocationDto` kinds and fields `x`, `y`, `fightId`.

- [ ] **Step 1: Write the failing tests:**
  - `Ground_claimed_and_carried_items_round_trip`: the state is saved and loaded, then compared by items and by digest. It includes an out-of-combat ground item with fight id 0 next to one with fight id equal to the fight count, and the saved file writes fight id 0 for the first.
  - `FightCount_round_trips_and_reaches_the_digest`: changing it changes the digest.
  - `Location_fields_reach_the_digest`: changing a ground square's x, its y, its fight id, or a claimed fight id each changes the digest.
  - `LocationDto_refusals` (theory):
    - a `ground` without `x`;
    - a `ground` with `unit`;
    - a `claimed` without `fightId`;
    - a `carried` with `fightId`;
    - a `pack` with `x`;
    - a `belt` with `fightId`;
    - an unknown kind.
  - `A_save_without_fightCount_is_a_format_error`.
  - `A_version_14_save_is_refused`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "ItemPersistenceTests"`. Expected: FAIL.
- [ ] **Step 3: Implement call 3.** Sweep the version pins from 14 to 15 and the "future" version to 16, as 15a swept 13 to 14.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass, and the seed-7 goldens are unchanged.
- [ ] **Step 5: Commit** `M1-15b: ground, claimed and carried items save and load; save version 15`.

## Task 4: The set swap; rules version 11

**Files:**
- Create: `src/Core/Items/CombatItems.cs`.
- Modify: `src/Core/Engine/Commands.cs`, `src/Core/Engine/Engine.cs` (the switch), `src/Core/Persistence/CommandLog.cs` (the `swapWeaponSets` tag and the per-type allow-list), `src/Core/Run/Versions.cs`, `tests/Core.Tests/RunConfigTests.cs` (pin).
- Test: `tests/Core.Tests/SwapWeaponSetsTests.cs` (new), `tests/Core.Tests/CommandLogTests.cs` (append).

**Interfaces:**
- Consumes: Task 2's `WeaponSetsSwapped` and the fold; `AbilityUse.Denied`; `CombatState.HoldsTurn`.
- Produces:
  - `SwapWeaponSetsCommand`;
  - `CombatItems.Swap(GameState s, SwapWeaponSetsCommand command, RulesContext rules) : StepResult` (call 4's handler shape);
  - the command-log allow-list helper, which Tasks 5 and 6 extend.

- [ ] **Step 1: Write the failing tests** (`SwapWeaponSetsTests`). In-combat fixtures use `ItemFixtures.Fight`:
  - `Out_of_combat_the_swap_is_free_and_takes_no_tick`: `ActiveSet` flips, the event is `[WeaponSetsSwapped]`, the budget is unchanged, and `Tick`, `Phase` and the stream counters are unchanged.
  - `In_combat_the_swap_spends_the_bonus_action`.
  - `Swapping_to_an_empty_set_is_allowed`.
  - `Refusals` (theory, in order; each costs nothing):
    - an unknown unit is `UnknownUnit`;
    - an enemy is `InvalidTarget`;
    - another unit's turn is `NotYourTurn`;
    - before round 1 is `NotYourTurn`;
    - a fixture condition that denies the bonus action gives `BonusActionDenied`;
    - a bonus action already used is `NoBonusActionLeft`.
  - `CommandLogTests` appends:
    - `swapWeaponSets_round_trips`;
    - `Item_fields_are_refused_on_other_types` (theory: `unit`+`item` on `moveItem`, `item` on `swapWeaponSets`, and `dir` on `swapWeaponSets`). Tasks 5 and 6 extend it with `unit` on `retrieve` and `decision` on `pickUp`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "SwapWeaponSetsTests|CommandLogTests"`. Expected: FAIL.
- [ ] **Step 3: Implement call 4**, and set the rules version to 11.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-15b: the weapon-set swap; rules version 11`.

## Task 5: Retrieve

**Files:**
- Modify: `src/Core/Items/CombatItems.cs`, `src/Core/Items/PartyView.cs` (make `Matches` and the set check `internal`, with no behaviour change), `src/Core/Engine/Commands.cs`, `src/Core/Engine/Engine.cs`, `src/Core/Persistence/CommandLog.cs`.
- Test: `tests/Core.Tests/RetrieveTests.cs` (new), `tests/Core.Tests/CommandLogTests.cs` (append).

**Interfaces:**
- Consumes: Task 1's `IsSpareEmpty`, Task 2's rows, Task 4's allow-list and dispatch pattern.
- Produces: `RetrieveCommand`, `CombatItems.Retrieve(GameState, RetrieveCommand, RulesContext) : StepResult`.

- [ ] **Step 1: Write the failing tests** (`RetrieveTests`). In-combat fixtures use `ItemFixtures.Fight`:
  - `In_combat_a_retrieve_to_an_empty_belt_slot_moves_the_stack_and_spends_the_action`.
  - `A_retrieve_onto_a_matching_belt_stack_merges_and_leaves_the_remainder_in_the_pack`: a 3-dose pack potion onto a belt potion missing 1 dose leaves the belt full and 2 doses in the pack, and the action is spent.
  - `A_retrieve_of_a_weapon_to_the_empty_spare_set`: a longsword to spare Main, and a shield to spare Off.
  - `A_retrieve_of_a_two_hander_to_spare_main`.
  - `Out_of_combat_retrieve_is_free_and_takes_no_tick`.
  - `A_weapon_retrieve_ignores_an_over_capacity_belt`: the belt is seeded over capacity, and a longsword goes to spare Main in combat; the action is spent.
  - `Out_of_combat_a_talisman_retrieve_is_free`.
  - `Refusals` (theory, in call 5's order; each costs nothing):
    - an unknown item;
    - an unknown owner;
    - an enemy owner;
    - an item on the belt rather than the pack;
    - an item in another unit's pack;
    - a `ClaimedBy(owner)` item, in combat and after `CombatEnded` (Review Focus 5);
    - `To.Kind` `Pack`;
    - `To.Kind` `Armour`;
    - `Index` set on a weapon-set place;
    - the active set named instead of the spare;
    - a spare set with only its off hand occupied (`InvalidTarget`);
    - a negative belt index;
    - a talisman in combat (`InCombat`);
    - `NotYourTurn`;
    - `ActionDenied` from a fixture condition;
    - `NoActionLeft`;
    - a longsword to the belt (`NotBeltable`);
    - a shield to spare Main (`WrongHand`);
    - a belt over capacity (`OverCapacity`, with the belt seeded over through `ItemFixtures.Seed`);
    - index 2 with belt capacity 2 (`BeltFull`);
    - a belt slot holding a non-matching potion (`BeltFull`);
    - a belt slot holding a full matching stack (`BeltFull`).
  - `No_in_combat_command_but_retrieve_moves_a_pack_item` (with `MoveItem` in combat refused `InCombat`).
  - `CommandLogTests` appends `retrieve_round_trips` (with and without non-default set, hand and index).
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "RetrieveTests|CommandLogTests"`. Expected: FAIL.
- [ ] **Step 3: Implement call 5.** `PartyViewTests` must stay green, with its 15a assertions unchanged (only Task 1's call-site edit).
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-15b: Retrieve, pack to belt or the empty spare set`.

## Task 6: Pickup and the greyed reasons

**Files:**
- Modify: `src/Core/Items/CombatItems.cs`, `src/Core/Engine/Commands.cs`, `src/Core/Engine/Engine.cs` (`CommandError` and the switch), `src/Core/Persistence/CommandLog.cs`, `content/naming/greyed_reasons.json`, `content/strings/en.json`, `src/Core/Content/ContentHashes.g.cs` (regenerate).
- Test: `tests/Core.Tests/PickUpTests.cs` (new), `tests/Core.Tests/CommandLogTests.cs` (append).

**Interfaces:**
- Consumes: Tasks 1, 2, 4 and 5.
- Produces: `PickUpCommand`, `CombatItems.PickUp(GameState, PickUpCommand, RulesContext) : StepResult`, `CommandError.NotAdjacent` and `HardRequirement`.

- [ ] **Step 1: Write the failing tests** (`PickUpTests`). Ground items are seeded with `ItemCreated` at a `GroundSpot`. Fights use `ItemFixtures.Fight` starting from `FightCount = 2`, so the current fight id is 3.
  - `A_potion_merges_into_matching_belt_stacks_lowest_index_first`: two belt potions each missing 1 dose, and a 2-dose ground potion: both stacks are filled, nothing is left, and the ground instance is deleted.
  - `A_potion_remainder_takes_the_lowest_free_belt_slot`.
  - `A_potion_with_no_room_is_claimed`: a full belt stack and no free slot; the 3 doses are claimed by `ClaimedBy(unit, 3)`, and the state passes `CheckItems`.
  - `A_partial_merge_then_claim`: this is Review Focus 2.
  - `A_weapon_goes_to_the_empty_spare_main_hand`.
  - `A_weapon_with_a_spare_set_in_use_is_claimed`.
  - `A_shield_is_claimed_even_with_an_empty_spare_set` (ruling 4).
  - `A_remedy_is_claimed` (not beltable).
  - `A_beltable_wand_goes_to_a_free_belt_slot` (on a synthetic fixture record: category wand, beltable; no wand content exists yet).
  - `A_stunned_unit_can_pick_up_in_M1`, with a comment pointing to the README owner note (call 6), so a later ruling flips one visible test.
  - `A_pickup_on_an_over_capacity_belt_is_claimed`.
  - `A_pickup_spends_the_free_interaction_and_draws_nothing`.
  - `An_item_in_the_units_own_square_can_be_picked_up`, and `A_diagonal_neighbour_can_be_picked_up`.
  - `Items_from_an_earlier_fight_can_be_picked_up` (a ground item with fight id 1).
  - `Refusals` (theory, in call 6's order; each costs nothing):
    - an unknown item;
    - an unknown unit;
    - out of combat (`NotInCombat`);
    - `NotYourTurn`;
    - an enemy picking up (`InvalidTarget`);
    - an item in a pack (`InvalidTarget`);
    - a claimed item (`InvalidTarget`);
    - a ground key (`InvalidTarget`);
    - distance 2 (`NotAdjacent`);
    - the free interaction used (`NoFreeInteraction`).
  - `NamingChecksTests` stays green (the new members have rows and strings), and `Strength_threshold_has_a_greyed_row_and_string`.
  - `CommandLogTests` appends `pickUp_round_trips`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "PickUpTests|CommandLogTests|NamingChecksTests"`. Expected: FAIL.
- [ ] **Step 3: Implement call 6.** Then run `dotnet run --project src/Sim -- content-hashes`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-15b: mid-fight pickup and claimed items; NotAdjacent, HardRequirement and StrengthThreshold rows`.

## Task 7: The holder-death drop

**Files:**
- Create: `src/Core/Items/Drops.cs`.
- Modify: `src/Core/Combat/Harm.cs`.
- Test: `tests/Core.Tests/DeathDropTests.cs` (new).

**Interfaces:**
- Consumes: Task 2's `ItemDropped` and rows, and Task 1's `FightCount`.
- Produces: `Drops.Square(GridMap, GridPos) : GridPos`; `Harm.Deal` emits drops.

- [ ] **Step 1: Write the failing tests** (`DeathDropTests`):
  - `A_killed_monster_drops_what_it_carries_in_id_order`: in a fight made with `ItemFixtures.Fight` from `FightCount = 2`, the drops land in its square with fight id 3, and the events go `DamageDealt`, `UnitDied`, the `ItemDropped`s, then the removal's ends.
  - `A_killed_ally_drops_its_sets_armour_belt_pack_and_claimed_items` (ruling 3; Review Focus 1): afterwards the state saves and loads, and a later win folds.
  - `The_hero_drops_nothing`: `RunEnded` comes last.
  - `A_death_out_of_combat_drops_with_fight_id_0` (ruling 8).
  - `Party_keys_stay_when_their_finder_dies`.
  - `Drops_Square` (theory on a fixture map):
    - a walkable square is itself;
    - a wall square gives the ring-1 neighbour in N, NE, E, … order;
    - a wall square whose ring 1 is all wall goes to ring 2;
    - ring 2, same octant: with (+1,−2) and (+2,−1) both walkable (both NE), (+1,−2) wins on the lower index;
    - ring 2, direction beats index: (0,−2) (N) beats (+1,−2) (NE) and (−2,−2) (NW), although NW has the lowest index.
  - `A_death_drop_draws_nothing`: both stream counters are unchanged compared with the same kill without items.
  - `The_drop_folds_while_combat_is_set`: the last enemy's death drops in combat, then `CombatEnded`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "DeathDropTests"`. Expected: FAIL.
- [ ] **Step 3: Implement call 7.**
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass, and the existing event-order goldens are unchanged, because units without items drop nothing.
- [ ] **Step 5: Commit** `M1-15b: a dying holder drops what it holds`.

## Task 8: ITEMS 19.2 over every command, replay across a fight, and the client

**Files:**
- Modify: `tests/Core.Tests/InventoryAssert.cs` (call 8), `tests/Core.Tests/InventoryReplayTests.cs` (append), `tests/Core.Tests/ItemFixtures.cs` (the random-walk scene), `dungeon-ttrpg/scripts/GameController.cs` (quiet cases).
- Test: the above.

**Interfaces:**
- Consumes: everything above.
- Produces: `InventoryAssert.Holds(rules, before, after, bool retrieve = false)`.

- [ ] **Step 1: Write the failing tests** (`InventoryReplayTests`):
  - `Random_sequences_over_every_item_command_keep_the_invariants` (call 8; it asserts the reached-case counters).
  - `Folding_a_whole_fight_from_an_empty_inventory_rebuilds_items_and_active_sets` (Review Focus 4).
  - `Folding_from_a_state_saved_mid_fight_rebuilds_the_rest`.
  - `Every_item_command_draws_nothing_and_takes_no_tick`: swap, Retrieve and pickup, both accepted and refused.

  The 15a tests in the file stay unedited.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "InventoryReplayTests"`. Expected: FAIL. If a test passes at once because Tasks 1–7 already hold, prove the walk can fail with two mutations, each reverted: remove the in-combat Pack→Belt row, and make one handler write `Items` directly without an event.
- [ ] **Step 3: Implement** `InventoryAssert` and the fixtures. In `GameController.Play`, add quiet cases (return false, with a comment that the item UI is M1-25 and M1-37's) for `ItemCreated`, `ItemMoved`, `ItemMerged`, `CoinChanged`, `ItemDropped`, `ItemClaimed` and `WeaponSetsSwapped`.
- [ ] **Step 4: Run** all of these:
  - `dotnet test Dungeon.sln`;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental`, which must give 0 warnings;
  - `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`, which must report `error DUN001`.
  Expected: all pass.
- [ ] **Step 5: Commit** `M1-15b: ITEMS 19.2 over every command, replay across a fight, and the client's quiet item events`.

## Task 9: Docs and close-out

**Files:**
- Modify:
  - `docs/superpowers/specs/2026-11-16-items-inventory-design.md` (ITEMS);
  - `docs/roadmap/m1-vertical-slice.md`;
  - `docs/roadmap/README.md`.
- Test: none (docs). Run the full verification at the end.

- [ ] **Step 1: Amend ITEMS**, marking each amendment **(M1-15b, owner 2026-12-05)** or **(M1-15b plan call N)**:
  - **18.1:**
    - the `ground`, `claimed` and `carried` field shapes;
    - fight id 0 for an out-of-combat ground item;
    - the fight id is `FightCount`;
    - the in-combat merge rows (ruling 5);
    - the death rows from party places to `ground` (ruling 3);
    - `carried`→`ground` in any phase (ruling 8).
  - **18.3:** the `ItemDropped`, `ItemClaimed` and `WeaponSetsSwapped` fields as built, and `DropReason`.
  - **7.1:** pickup puts weapons only in the spare set (ruling 4). Record that AB 7.2 (AB:496) and ENM 15.8 (ENM:2991) say otherwise, as a contradiction for those owners.
  - **7.3:** `NotAdjacent` and `HardRequirement` as built; `StrengthThreshold` is a row only, with the warning in M1-16.
  - **19.2:** the flee clause is carried (no flee in M1). The pack clause and the armour and trinket clause do not cover the holder-death drop (`ItemDropped{reason: death}`, ruling 3). It happens because a unit died, and it is not a moving command; those moves are checked against the 18.1 death rows instead.
  - **7.2:** add the same death-drop exception after "except Retrieve".
  - **18.3:** replace "Existing, unchanged: `ItemDropped`" with the fields as built: `(item, unit, from, to = ground(square, fightId), reason)`.
  - **7.1:** "A consumable" now reads "a beltable item" (call 6), flagged to the owner as a wording amendment.
  - **18.1:** the drop-square ring order beyond ring 1 (call 7).
  - **Consumables 14.5** (consumables design :1131-1133): the phial's in-combat Retrieve refusal reads `InCombat` (M1-15a ruling 5). Hand over and Take from Downed stay M2.
  - Record ENM 19.3 (enemies design :3748, `ItemDropped`'s fields) and ENM 15.6 (the ring order) as notes for the ENM owner, beside the AB 7.2 and ENM 15.8 note.
- [ ] **Step 2: Write the README section "M1-15b notes for owners".** Follow the 15a section's pattern:
  - the rulings 1–8;
  - each command's refusal order and cost, including Retrieve's failsafe check and that it merges only into the named slot;
  - the conditions-owner question about free interactions (call 6);
  - the known gap that no load check ties `Combat` to `FightCount ≥ 1` (call 1);
  - the death drop;
  - the save line (version 15, `fightCount`, and the location fields);
  - the rules line (version 11);
  - the command-log tags `swapWeaponSets`, `retrieve` and `pickUp`;
  - the new `CommandError` members and greyed rows;
  - the next-step line, pointing to M1-16.
- [ ] **Step 3: Update the roadmap M1-15 section:**
  - Write 15b evidence under each "Done when" box, naming the test classes and tests.
  - Replace the "Carried from M1-15a to M1-15b" list with what remains carried, each in its owning step's section:
    - **M1-33:** the claimed→pile row, the flee pile and the flee clause of 19.2. Raise it as a roadmap gap, because no step builds flee.
    - **M1-37:** the rows from ground and claimed to the summary, and the auto-gather.
    - **M1-30 and D-06:** key pickup and drop, and hazards in `Drops.Square`.
    - **M1-16:** the `StrengthThreshold` warning query, and reading `ActiveSet` for attacks.
    - **M1-17:** shield AC from the active set.
    - **M1-25:** the pickup and Retrieve UI, and a ground-pile marker.
- [ ] **Step 4: Run** all of these:
  - `dotnet test Dungeon.sln`;
  - the client build;
  - `AnalyzerSmoke`;
  - `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles`, which must show no drift.
- [ ] **Step 5: Commit** `M1-15b: docs, roadmap evidence and owner notes`.
