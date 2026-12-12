# M1-16e-3 Item Pools and Charge Properties Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Item instances carry per-property pool spends. `fight` pools refill at fight start; `rest` pools are spent and stay spent until M1-18. Four charge properties act: Thunderous (push 2, then Fortitude or Dazed), Keep Back (a reaction hit pushes 1), Quickdraw (the first in-combat swap into the set is free) and Forestroke (the first attack with the item each fight has advantage). `onHit` abilities may carry a save and forced movement. Rules 19 → 20, save 18 → 19. One PR (owner answer 29).

**Architecture:**
- **Declaration on the property, spend on the instance** (owner answer 28). A property record declares `pool {refill, uses?}` (with `bands.bN.uses` for band-scaled maxes) and `grants {ability, reactionOnly?}`. `ItemInstance.Pools` holds the spent counts, keyed by property id, ordinal, each at least 1.
- **One pure reader, `ItemPools`**, gives max, spent, current, the fight refill and the granted abilities of the attack's source instance. Resolution, the preview, the swap and the load check all read it.
- **One folded event, `ItemChargeSpent`**, is the only writer of item spends. The fight refill is silent in `Turns.FightReady`, as unit fight pools are.
- **Granted `onHit` abilities join the existing walk.** `NextOnHit` and `OffTurnCharge` walk one ordinal, distinct union of the unit's abilities and the source instance's grants, so the `after` cursor and the saved `Candidate` keep working.
- **Step 10 knows where Push's part is.** `WeaponAttack.StepTenOf` returns the parts and Push's index. Charge parts are placed in data order, and `PushContributes` reads the index.
- **Forestroke is a step-2 roll-mode source, spent where the attack facts are written** (`RecordAttackFacts`, after every `Replan`), so a resumed attack keeps its mode.

**Tech Stack:** C# 12 deterministic core (`src/Core`), xUnit (`tests/Core.Tests`), content JSON (`content/`), Godot 4.7.2 mono client (`dungeon-ttrpg/`).

**Spec:** `docs/superpowers/specs/2026-11-17-weapons-design.md` (W):
- 7.2 rule 4, verb-sourced movement (:713-722: Keep Back is, Thunderous is not); 7.5 step 2 (:821-838), step 7 (:886-893), step 9's reservation (:902-910), step 10 (:914-919), step 11 (:925-927);
- 10.2 properties on untrained or Strained weapons (:1224-1226);
- 18.1 `QuickdrawTypeConflict` (:1833-1835); 18.2 Quickdraw and Forestroke (:1847-1848); 18.3 Thunderous (:1869); 18.4 Keep Back (:1897);
- 20.3 "Nothing new is stored on an item instance" (:2140);
- 21.2 test 21 (:2244-2245) and the replay list (:2259-2262).

Other sources:
- `docs/superpowers/specs/2026-11-16-items-inventory-design.md` (ITEMS): 7.1 swap costs (:499); 12.3 `grants` and `pools[]` (:1342, :1345); 12.4 (:1356); 12.8 (:1510-1540, "never touches `spent`" :1538); 18.1 (:1863-1880); 18.3 events (:2016; `ItemRecharged` :2033); validation rule 4 (:2116-2121).
- `docs/superpowers/specs/2026-11-16-ability-resource-model-design.md` (AB) 6.2: "No major power is per-fight" (:233).
- `docs/superpowers/specs/2026-11-17-armour-design.md` 16.3 `fightUses` (:1503).
- The roadmap `docs/roadmap/m1-vertical-slice.md` (RM): the 16e-3 bullet (:1580-1598), its carries (:1609-1626, :1642, :1646-1647, :1651-1654, :1663-1664), M1-17's AR-40 carry (:1745-1746), M1-18's rest refill (:1801-1802), M1-22's `uses:1` (:2068-2069).
- `docs/roadmap/README.md` (RMR): answer 5 (:1278), the `Opens` carry (:1350), 16d-2 lead's call 3 (:1540), call 14 (:1563), call 26 (:1585), the `always` FYI (:1605), answer 20 (:1670), answer 23 (:1674-1675), Q5 (:1678), Keep Back's policy (:1679), 16e-1 call 3 and its FYI (:1688, :1745-1746), the 16e-2 notes (:1790-1934), "Next step to start" (:1974).
- `content/README.md` (CR): the abilities row (:9), the properties row (:14), the greyed-reasons row (:23).

Style and precedent: `docs/superpowers/plans/2026-12-12-m1-16e-2-signatures.md` (P2). Research notes (not in the repo) are in the controller's scratchpad `m116e3/` (`synth.md` with its Critic, five `area-*.md` files, `answers.md`).

**Owner answers 26-29** (`m116e3/answers.md`, 2026-12-12; binding):
26. **Forestroke** is the first attack made with the Forestroke item each fight. It uses the item's `fight` pool (1 use). The opener and reactions (OA, Receive) are included. It is per item, so a set-swap double dip is accepted. Binds Task 10.
27. **Quickdraw is automatic.** The first in-combat swap into the Quickdraw set is free (no bonus action) and spends Quickdraw. Bonus-action denials (Dazed, Stunned, Surprised) still refuse. The hand swap never uses it. No command field. Binds Task 11.
28. **The pool declaration lives on the property record** (`pool {refill, uses}`, `bands.bN.uses`, `grants`). **Spent counts live on each item instance.** A spec note goes on ITEMS 12.3. Binds Tasks 1, 3 and 13.
29. **One PR:** rules 20, save 19. 16e-4 stays rules 21, save 20.

Earlier answers that bind here: 5 (the opener counts as an own turn), 13 and 21 (the off-turn policy is `never | always`; `ask` and `ifKills` are deferred), 17 (the Receive-push replay row is built with Keep Back), 18 (build only what M1 reaches), 19 (notables have no channel), 20 (Thunderous on a reaction attack: the whole charge is skipped), 22 (Lunging is 16e-4's), 23 (16e-3 is per-item charges, rules 20, save 19). The promoted calls Q5 (a taken `onHit` is paid before damage, RMR:1678) and Q7 (Keep Back follows the off-turn policy, RMR:1679) bind too.

## Global Constraints

- **Analyzers DUN001-DUN012** (no `#pragma`; `ArchitectureTests`): no floats; no `Random` or clock; no `Dictionary`/`HashSet`, even as scratch (DUN006); ordinal string compares (DUN005); no ad hoc `OrderBy` (DUN007); `IntMath` division (DUN010); `checked` arithmetic (DUN011), including pool counts and the band max.
- **Versions, exactly once, in Task 1:**
  - `RulesVersion.Current` 19 → 20 (`src/Core/Run/Versions.cs:33`). The history line goes first in the summary (:20): "Version 20 (M1-16e-3): item instances carry pool spends; `fight` pools refill at combat start; Thunderous, Keep Back, Quickdraw and Forestroke act; an `onHit` ability may carry a save and forced movement."
  - `Snapshot.CurrentVersion` 18 → 19 (`src/Core/Persistence/Snapshot.cs:92`), with "Version 19 (M1-16e-3): items carry `pools`." first in the doc (:57-60). `CommandLog` shares it.
  - `GenVersion` stays 1. No command field changes (answer 27).
- **Shapes:**

  | Shape | HEAD | 16e-3 |
  |---|---|---|
  | `ItemInstance` (`src/Core/Items/ItemInstance.cs:15-16`) | 7 positional fields | + `ImmutableArray<PoolSpend> Pools = default` last, normalised to `[]`; custom `Equals`; `GetHashCode() => Id` (DUN004) |
  | `ItemDto` (`Snapshot.cs:700-735`) | orders 0-6 | `pools` at order 5 (`PoolSpendDto[]`, `JsonRequired`); `everHeld` 6, `origin` 7 |
  | `ItemRecord` digest (`src/Core/State/StateDigest.cs:136-150`) | `BeginRecord(8)` | `BeginRecord(9)`, `w.List(8, i.Pools, SpendRecord)` |
  | `PropertyBand` (`src/Core/Items/PropertyDefinition.cs:118`) | `(int? Range, int? Thrown)`, `BeginRecord(2)` | + `int? Uses = null`, `BeginRecord(3)` |
  | `PropertyDefinition` (:160-202) | `BeginRecord(18)` | + `PropertyPool? Pool = null, PropertyGrant? Grants = null`; `BeginRecord(20)` |
  | `AttackPlan` (`src/Core/Abilities/WeaponAttack.cs:63-74`) | `..., AttackRole Role` | + `bool Forestroke = false` last |
  | `GameEvent` | — | + `ItemChargeSpent(UnitId Unit, int Item, string Pool)` |
- **Content hashes:** Tasks 3 and 11 change content (`items/properties.json`, `abilities/abilities.json`, `naming/greyed_reasons.json`, `strings/en.json`: the greyed string and `prop.thunderous.text`). After each, run `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles`, and commit `src/Core/Content/ContentHashes.g.cs` with the task. No new stream rows.
- **Determinism:** every reader is pure and draws nothing. The new draws are Thunderous's save (one `CombatDraw.D20` per taken Thunderous that is not auto-failed) and Forestroke's second d20 (an advantage roll on the item's first attack of the fight). No golden or replay file names a notable (grep finds them only in `NotableTests`, `WeaponPreviewTests`, `WideCleaveTests` and the 16e-2 signature tests), so every golden is unchanged. Where a seed moves, the task names the row and how to re-pick it.
- **Preview equals resolution.** The own-turn preview is the decline path of step 7. The box-3 harness answers Decline on `DecisionKind.OnHit` (Task 6a). Each runtime task adds a counter or a dedicated parity or stated-gap row.
- **Box-3 generator rules** (`tests/Core.Tests/WeaponPreviewTests.cs`, `Generate`): new items are appended to `Items` (:124-128) after the existing entries, so `fixedSeed` keeps every existing seed. No new draw. A new `VerbRows` row (:70-89) follows P2's rule: after the existing rows; a seed of 100 or more avoids 100-107, 200-207 and 300-307 and stays under 1000; a one-off replay (not committed) shows the case previews with no error and shows the line.
- **Fixture items** live in a new `tests/Core.Tests/ChargeFixtures.cs` (Task 3). `WeaponPreviewTests.Base` (:154-157) gains `.. ChargeFixtures.Edits` in Task 6a. `ChargeFixtures.Rules` and `RulesWith` build on `SignatureFixtures.Edits`, `ChargeFixtures.Edits` and `WeaponFixtures.EffectsEdit` (the fixture grant applies `WeaponFixtures.TraitMarkId`, which only `EffectRecords` holds).
- **Test hygiene:**
  - every Replace-then-Throws test first asserts the text it replaces is there;
  - no assert is weakened to get green; a re-pinned test gets a comment naming the cause;
  - a new row that passes at HEAD carries a positive control that fails without the change, or is marked **pin: passes at HEAD**;
  - every holder of a heavy weapon (greataxe, pike) has Strength at least 1, and every scene that holds a notable or a charge fixture asserts `Assert.False(Weapons.IsStrained(rules, s, unit, item))` once, unless the row is about Strain. The warhammer, greatclub, dagger and longsword have strength class none and cannot be Strained.
  - Keep Back and off-turn rows set `OffTurnOnHit = OnHitPolicy.Always` on the reactor, unless the row is about `Never` (N9: under `Never` a skip passes vacuously).
- **Not touched:** `dungeon-ttrpg/addons/godot_ai/` is not ours. No task stages, edits or reverts anything under it. Every `git add` names paths.
- **Display layer decides no rule** (CI, `.github/workflows/ci.yml:37`): `grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts` must find nothing (exit 1). The one client change is Task 4's `return false` case for `ItemChargeSpent` in `GameController.cs`'s event switch (:222-229).
- **Round marks are state, not events:** a mark is asserted with `GameState.RoundMarked(r.State, unit, RoundKeys.X)`.
- **Review checkpoints:** after Tasks 4, 7 and 10, run the whole suite and `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings). A reviewer subagent checks each task.
- **Done-when:** see the last section.
- Commits start `M1-16e-3: ` and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **Forestroke is spent after every `Replan`** (Critic B1). `Replan` throws when the plan's mode differs from the frame's (`src/Core/Abilities/Resolution.cs:1100-1104`), and both resumes (`ContinueOnHit` :322, `DecideWeapon` :1039-1043) replan before landing. The spend sits in `RecordAttackFacts` (:1328), on both branches, **before** its `HoldsTurn` guard (:1330-1333), so the opener and reactions spend too. Pinned by `ForestrokeTests.A_Forestroke_attack_resumed_from_an_OnHit_ask_keeps_its_mode`, `.A_Forestroke_attack_resumed_from_a_Parry_window_keeps_its_mode` and `.An_OA_first_attack_spends_it` (Task 10).
2. **Push's `VerbFired` reads Push's index, not "the last part".** Once charge parts join step 10, `parts.Length > record` (`WeaponAttack.cs:1467-1468`) would raise a false Push `VerbFired` and a false Driving step. Pinned by `StepTenTests.The_push_part_index_is_returned_not_assumed_last` (Task 5), `ThunderousTests.A_declined_Push_with_Thunderous_raises_no_Push_VerbFired` (Task 7) and `KeepBackTests.Keep_Back_raises_no_VerbFired_and_does_not_drive` (Task 8).
3. **Thunderous's save gates the effects only, reserves step 9, and applies Dazed once.** `Decide`/`Saved` cancel forced movement on a pass (`Resolution.cs:1711`, :1938), so they are not reused, and `LandRest` (:1871) skips a charge's effects when the charge has a resolve. Pinned by `ThunderousTests.A_passed_save_still_pushes`, `.A_taken_Thunderous_applies_Dazed_once` and `.Thudding_Greatclub_Thunderous_blocks_Topple` (Task 7).
4. **A grant is the attacking instance's, gated by verb, role and kind, and the saved frame stays structural.** Pinned by `HeldChargeTests.Only_the_attacking_instance_grants` (Task 6b), `OnHitFrameTests.A_candidate_the_user_does_not_hold_is_refused_when_its_weapon_is_in_the_pack` (Task 6a) and `KeepBackTests.Own_turn_pike_hits_never_offer_Keep_Back` (Task 8). The relaxed check still refuses a candidate neither held nor granted: `OnHitFrameTests.Bad_OnHit_frames_are_format_errors` ("a user without the candidate", Task 6a) and `HeldChargeTests.ContinueOnHit_throws_for_an_ungranted_candidate` (Task 6b).
5. **Save 19 compares equal and the fight refill lives only in `FightReady`.** Pinned by `ItemPoolStateTests.Item_pools_round_trip_and_compare_equal` (Task 1) and `ItemPoolTests.Fight_pools_refill_at_combat_start_and_in_the_opener_view` (Task 4).

## Lead's calls

Each is an engineering call, not an owner question. Task 13 copies them into the README.

1. **The spent counter is a new field** `ImmutableArray<PoolSpend> Pools` on `ItemInstance`, with the `Unit.Spent` invariants (ordinal by pool id, each at least 1, a zero dropped; `src/Core/Combat/Pools.cs:233-264`). `int Spent` stays the stack pool: merge and split read it (`src/Core/Items/InventoryFold.cs:141-154`), and gear never stacks. Unifying into the ITEMS 18.1 map is M2 (RMR:581-583). Cost if wrong: an M2 migration.
2. **The pool key is the property id.** A property appears at most once per item (`src/Core/Items/ItemsKind.cs:494-505`), the id is a content id, and it serves M2 rolled lines. Cost if wrong: renaming saved keys at M2.
3. **The declaration** (owner answer 28): `pool: {refill, uses?}` and `grants: {ability, reactionOnly?}` on the property record; band-scaled maxes in `bands.bN.uses`, read at the holder's band (`Bands.Of(level)`, as `Weapons.LauncherRange` at `src/Core/Items/Weapons.cs:156-172`). Correction to the synthesis: the 16e-1 plan's lead's call 3 (`docs/superpowers/plans/2026-12-12-m1-16e-1-property-records.md:95`) says "**No pool on the property.** ITEMS puts pools on the item ... `bands` entries can gain keys"; the last clause is about where per-band uses live, not where the pool lives. Answer 28 overrides it. ITEMS 12.3/12.4 get a spec note (Task 13).
4. **The refill vocabulary and its refusals.** `refill` is `fight | rest` in M1 (`camp` and `never` refused until a record needs them). A `fight` pool on a `weaponMajor` record is refused (AB 6.2, :233). `uses` is at least 1 and given flat or in bands, never both. Reuse `RefillTag.Fight` (`Pools.cs:12`). "Has a pool" is `PropertyDefinition.Pool is not null`, never the `charge` tag: Quickdraw has only `economy` (`content/items/properties.json:30`). Charge properties left without a pool (Lunging, Kiter's Step, and the M2 ones) stay so: 16e-4 adds theirs.
5. **The fight refill is silent, in `Turns.FightReady`** (`src/Core/Combat/Turns.cs:202-203`): after `Pools.RefillAll`, `ItemPools.Refilled(rules, s, RefillTag.Fight)` walks `s.Items` in id order and drops each pool entry whose property declares `fight`; entries whose property declares no pool, or another refill, are kept (as `Pools.Refilled`, `Pools.cs:196-211`). Every instance refills (ground, carried, pack). `CombatStartView` ends in `FightReady` (:192-193), so the opener's view and the fight agree; the opener is paid after `BeginCombat` (`src/Core/Engine/Engine.cs:503-512`). `ItemRecharged` stays camp's (ITEMS :2033). The fold contract doc (`InventoryFold.cs:6-13`) becomes "the fold owns existence, location, stack and charge spends; `FightReady` owns the fight refill, as it does for unit pools".
6. **Spends are one folded event, `ItemChargeSpent(UnitId Unit, int Item, string Pool)`.** Quickdraw and Forestroke have no ability, so `AbilityCostPaid` (`src/Core/Engine/Events.cs:93`) cannot carry them. A taken Thunderous or Keep Back raises `AbilityCostPaid(user, id, default, [])` then `ItemChargeSpent`. Legality (declared pool, current at least 1) is `ItemPools.CheckSpend`'s, at emission. The fold has no `RulesContext` (`InventoryFold.cs:22-48`), so it checks only that the item exists, that `Location.Holder == Unit`, and that the pool id is a content id, then raises the count by 1 (Critic N2). It raises no rule event, so a suspended use never holds it (`Engine.Dispatchable`, `Engine.cs:417-428`; Critic N4).
7. **Which instance pays.** Thunderous, Keep Back and Forestroke: the attack's source instance (`plan.Source.Instance`; on a resume `AbilityFrame.Weapon`, `src/Core/Abilities/AbilityFrame.cs:59`). Quickdraw: the Quickdraw item of the destination set, main hand first, then the lower id.
8. **Walk order:** `NextOnHit` and `OffTurnCharge` walk one ordinal, distinct union of `holder.Abilities` and the source instance's grants. The `after` cursor (`Resolution.cs:404-407`) and the saved `Candidate` keep working. `ability.item.*` sorts before `act.*` and `test.*`. An id both held by the unit and granted is paid by the unit (its pool), never by the item.
9. **Keep Back's push is verb-sourced** (W:715-716): `forcedMovement [{push, 1, verbSourced: true}]` (the loader reads the bit, `src/Core/Abilities/AbilitiesKind.cs:367`). Once per round per target, no collision alone.
10. **Neither Thunderous nor Keep Back has a size limit** (Critic S11). The limit is Push's own sentence (W:659); neither property's text has one; the code limit sits only on Push's verb part (`WeaponAttack.cs:1450`). This extends 16e-2 lead's call 9 (RMR:1831). Cost if wrong: one `AbilityUse.TooLarge` guard per part. Heroes are Medium in M1.
11. **A predictably void charge is not offered.** A granted or held `onHit` ability with no effects, no resolve, and no forced part that contributes (`ForcedMovement.Contributes`) on the step-7 state, planned with the attack's step-10 parts, is skipped and the walk goes on (16d-2 call 14's pattern, RMR:1563). Only steps 8-9 run before step 10 and neither moves a unit or stamps `VerbMoved`, so the prediction is exact except a kill, which stays paid (Q5, RMR:1678). It never voids Thunderous (non-verb, listed first, with a save). It skips Keep Back on a mover already verb-moved this round. A 0-square blocked Keep Back still contributes and still spends. A grant that could never act (no effects, no resolve, no forced movement) is refused at load (Critic N5; call 18).
12. **Charge gates** (`ItemPools.Grants`), all required:
    - the property is on the attack's source instance, and the source is that item used as a weapon: kind `Melee`, `Reach`, `Throw` or `Launcher`, no monster profile (Critic N6: **an improvised blow, the haft included, takes no charge and gets no Forestroke**; the item is not being used as the weapon its properties describe, as `VerbOf` turns the verb off on `Improvised`, `WeaponAttack.cs:1129`). Cost if wrong: one kind test in two readers. For Forestroke this is a reading of owner answer 26, not a new rule: a blow that uses the item as an improvised weapon is not an attack made with it as the weapon its properties describe. Cost if wrong there: drop the kind test in `ForestrokeOf` (one line) and the `An_improvised_blow_neither_has_nor_spends_it` pin;
    - a `verb`-table property only while `plan.Verb?.Id` is its verb (W 10.2, W:1224-1226; untrained, Strained and Improvised turn it off);
    - `reactionOnly` only on `AttackRole.Opportunity | Receive` (`WeaponAttack.IsReaction`, :506). A pike's own-turn attack also has `plan.Verb == verb.receive` (`VerbOf`, :1124-1170), so this is what keeps Keep Back off the own turn;
    - never on `AttackRole.Cleave` (call 26, RMR:1585);
    - the party-only rule is unchanged (`Resolution.cs:397`, :435).
13. **Thunderous's step 10:** parts in W 7.2 order (W:702-705): the record's non-verb parts, the charge's non-verb parts, the record's verb parts, the charge's verb parts, then Push's verb part. `StepTenOf` returns Push's index (null when absent). Today no charge part reaches step 10 (rule 7, `src/Core/Abilities/AbilityRules.cs:202-205`), so the "last part" test is not yet wrong; once charge parts join, `parts.Length > record` (`WeaponAttack.cs:1467-1468`) would take a charge part for Push's (Critic S10).
14. **Thunderous's step 9:** a taken charge with a resolve reserves the target's save slot (W:905-910): `ToppleSave(..., bool reserved)` returns null, replacing `SaveSlotFree() => true` (`WeaponAttack.cs:1412`, :1519) for this case. Derived, no data flag. The preview is the decline path and still shows Topple: a stated gap (Task 7). A taken Thunderous also moves the target 2 more squares than the preview's Push line, landing and anchors show (decline path, `Preview.cs:457-459`, :553, :599); fixture-only in M1 (no shipped Push item has Thunderous).
15. **Thunderous's step 11** (`ChargeSave`): one Fortitude save against the user's `abilityDifficulty`, as `Toppled` (`Resolution.cs:1362-1393`): `SaveAutoFailed` with no draw, or one d20 and `SaveRolled`. Each condition effect then goes through `Conditions.Run` with `ConditionEntry.AbilityUse` and `ContestPassed: !saved` (Critic S8: the charge is an ability record's effect, the entry `ApplyEffects` uses, `Resolution.cs:1916-1921`; the rider gate is a seam in M1, `src/Core/Conditions/Pipeline.cs:14-15`, :259, and M2's rider gate must let a reserving save through: carried). `LandRest` applies `charge.Effects` only when `charge.Resolve is null`. A load refusal keeps it sound: every effect of an `onHit` ability with a `SaveResolve` is a CO condition record (`FindCondition(id)` is not null; Task 2), so `ChargeSave` has no `Effects.Apply` branch.
16. **`CheckOnHit` rule 3 is lifted for `SaveResolve` only; rule 7 is removed.** `AttackResolve` and `SkillResolve` stay refused at `resolve`. `CheckForced` (`AbilityRules.cs:310-368`) keeps the shape rules.
17. **The reaction skip (answer 20) is already met** by `AppliesCondition` (`Resolution.cs:445-456`, :469-480) because `cond.dazed` is a condition record (`content/conditions/conditions.json:15`). One pin, under `Always`.
18. **The ability records.** `ability.item.thunderous`: `limited`, `onHit`, `resolve {save: fortitude, onSuccess: none}`, `forcedMovement [{push, 2, verbSourced: false}]`, `effects [cond.dazed]`, no pool. `ability.item.keep_back`: `limited`, `onHit`, `forcedMovement [{push, 1, verbSourced: true}]`, no pool. Dazed is `major`, not hard (`conditions.json:18`), so the CO 7.1 "limited" rule (`src/Core/Effects/RulesContext.cs:668-674`) passes with no unit pool; an item charge applying a hard condition would need "limited" widened to item pools (carried to M2). `PropertiesKind.Resolve` (`PropertyDefinition.cs:258-270`) refuses a grant naming no `onHit` ability, or one with no effects, resolve or forced movement. No `ability.<id>.name` strings: the player-facing line is `prop.<id>.text`; M1-25's "will spend charge X" line names them.
19. **Keep Back and the walk** (16d-2 lead's call 3, RMR:1540, kept): a displacing Receive ends the enter walk and skips the shrine (`Engine.ReceiveWalk` :887-891, `ShrineAfter` :1117-1121); a displacing OA cancels the step (`StillSteps`, :935-936). No new state. The three guards become one predicate `Engine.StillOn(GameState s, UnitId mover, GridPos square)`, which 16e-4's Kiter's Step reuses. No `VerbFired` (a Receive raises none, `tests/Core.Tests/ReceiveTests.cs:104`).
20. **The relaxed frame check** (Critic S4). `GameState.CheckOnHit` (`src/Core/State/GameState.cs:770`, holder test :788-791) accepts the candidate when the user holds it **or** `f.Weapon` names an item whose location is `WeaponSetSlot(user, user.ActiveSet, any hand)`. `CheckRunState` (:361), `CheckResolution` (:537) and `CheckOnHit` gain `ImmutableArray<ItemInstance> items`; `Snapshot.Load` passes its parsed `items` (`Snapshot.cs:391-399`); the lookup is by id and tolerant (`CheckItems` still runs after, :402). Refusal text: `Invalid frame: the on-hit user {u} does not hold '{candidate}', and its weapon [{w}] is not in a hand of its active set.`; when `f.Weapon` is null, `Invalid frame: the on-hit user {u} does not hold '{candidate}', and its frame names no weapon.` Both keep the fragment "does not hold '{candidate}'". `ContinueOnHit` re-checks the grant with rules right after `var plan = Replan(...)` (:322), before the Take/Decline branch: `The asked candidate "{c}" is neither held by unit {u} nor granted by its weapon [{w}].`
21. **Forestroke** (answer 26): `ForestrokeOf` in `FrameOf` (`WeaponAttack.cs:1275-1313`) is true when the role is not `Cleave`, call 12's kind gate holds, the source instance holds `PropertyRules.ForestrokeId` and `ItemPools.Current >= 1`. `OptionOf` passes `extraAdvantage: frame.Lunge || frame.Forestroke` to `Contests.PrepareAttack` (`src/Core/Stats/Contests.cs:44-46`; call site `WeaponAttack.cs:1366-1368`); `Plan` copies it to `AttackPlan.Forestroke` and clears it for Cleave (beside :1022). It is spent in `RecordAttackFacts` before the `HoldsTurn` guard (Review Focus 1), so the paid-state preview and every resume see it unspent, and the Cleave plan is built after the spend. It is spent even when the roll already has advantage or folds to normal (the AR-40 "not spent when suppressed" rule is M1-17's, RM:1745-1746). Not on 10.2's verb gate: Forestroke is not a verb signature, so it works untrained or Strained (W:1224-1226).
22. **Quickdraw** (answer 27): "free" means **no bonus action, with the denial kept**. In combat the refusal order is `NotYourTurn`, `BonusActionDenied` (`AbilityUse.Denied`, `src/Core/Abilities/AbilityUse.cs:370`), then `NoBonusActionLeft` only when no Quickdraw pays (`CombatItems.CheckBonus`, `src/Core/Items/CombatItems.cs:404-417`). A free swap leaves `BonusUsed` unset, so two swaps in one turn are possible. Out of combat nothing is spent (the swap is already free, :43-57). The hand swap never uses it: it swaps no set (W:1847 "Swapping *to this set*"), and ITEMS :499's "counts as the set swap" is about its cost (Critic S6). Max 1 at every band.
23. **`QuickdrawTypeConflict` is a warning id, not a refusal**: `Weapons.QuickdrawConflictReason = "QuickdrawTypeConflict"`, a greyed row and `items.greyed.QuickdrawTypeConflict`, no `CommandError` member (the `StrainedReason` precedent, `Weapons.cs:17-27`). Detected by `WeaponPropertyRules.Rule11` (`src/Core/Items/WeaponPropertyRules.cs:65-87`) on the facts of both hands of the destination set. While it holds, the swap costs the bonus action and spends nothing. Fixture-only in M1 (`Inventory.CheckSet`, `src/Core/Items/Inventory.cs:151-175`).
24. **The `Opens` carry closes with pins only** (RMR:1350): `act.attack` is single-target and `combatOnly`; out of combat an attack on an ally is `NotInCombat` (`AbilityUse.cs:486-490`); the step-7 choice comes after the roll, so `Opens` (:200-232) can never plan it.
25. **`ItemInstance` equality** compares `Pools` with `SequenceEqual` (about 40 asserts compare `Items.SequenceEqual`, for example `tests/Core.Tests/ItemPersistenceTests.cs:69`). `public override int GetHashCode() => Id;`: DUN004 bans invoking `GetHashCode` or `System.HashCode` in Core (`src/Analyzers/BannedApiAnalyzer.cs:34`, :102-106), and equal instances have equal ids, so this is a valid hash.
26. **Pools are per item, not per (unit, property)** (answers 23 and 26). Two Forestroke items give two advantaged attacks a fight. Armour 16.3 keys `fightUses` per (unit, property) (armour :1503); M1-17 reconciles the two (carried). W 20.3 ("Nothing new is stored on an item instance", W:2140) gets a one-line note: ITEMS 18.1 `spent` governs pools.
27. **README history stays history.** RMR:1688 and :1745-1746 ("M1-16e-3 puts pools on the item") gain a bracketed pointer to answer 28 instead of a rewrite; RMR:1897 ("no new `GameEvent` exists") is true of 16e-2 and is left; the 16e-3 notes say the client gains one case.
28. **Next step after merge: M1-16e-4** (movement grants).

**FYIs for the owner** (Task 13 copies them into the README):
- Thunderous on the Thudding Greatclub gives up that hit's Topple (W:905-910).
- Rest pools never refill in M1, so Thunderous is once per run (twice at b3) and Keep Back twice, until M1-18.
- Keep Back sits on no M1 item, and `QuickdrawTypeConflict` cannot arise on M1 content. Both are fixture-only.
- Under the default `Never`, Keep Back stays silent until the player chooses `Always` (Q7).
- A Keep Back push ends the mover's enter walk: later receivers lose their strike (call 19). On an OA it cancels the step, which mainly reroutes the foe.
- Forestroke is spent on an OA or Receive that is the item's first attack, and on an opener; round 1 does not get it again (unlike Aim, answer 5). A swap to a second Forestroke item gets advantage again (answer 26).
- Quickdraw spends on the first in-combat swap into its set even when the bonus action was unused (answer 27).
- A charge that would do nothing (Keep Back on a mover already verb-moved this round) is not spent (call 11). A charge on a hit that kills is still spent (Q5).
- An improvised blow with a charge item takes no charge and no Forestroke (call 12).

## Corrections to the research

- `Turns.FightReady` is at `Turns.cs:202-203`, not :220-228.
- `RecordAttackFacts` returns early unless the user holds the turn (`Resolution.cs:1330-1333`), so "spend in `RecordAttackFacts`" means before that guard; it also runs for the Cleave plan (:1467), which `AttackPlan.Forestroke = false` covers.
- `HeldEventDto` is at `Snapshot.cs:1440`, not :1496-1515.
- `ItemPersistenceTests.cs:101` pins an empty state (`"items":[]`); it does not move. Only the layout string at :80-81 does.
- `CheckItems` is `GameState.cs:977`; `extraAdvantage` is a parameter of `Contests.PrepareAttack` (`Contests.cs:44-46`); `ItemRecharged` is ITEMS :2033; Q5 is RMR:1678; answer 23 is RMR:1674-1675; RMR:1679 is the Keep Back line (Critic N7).
- `StepTenParts` has test call sites (`PushTests.cs:580`, `WeaponPreviewTests.cs:1246`, :1259), so it stays as a wrapper over the new `StepTenOf`.
- The `Preview_equals_resolution` harness lines are `Case.Resolve()` at `WeaponPreviewTests.cs:170`, with callers :464, :1475 and :2056 (Critic S2).

---

### Task 1: Save 19, rules 20, item pools in state

Lead's calls 1, 2 and 25; Critic B3 and S12; Review Focus 5.

**Files:**
- Modify: `src/Core/Items/ItemInstance.cs` (:9-20); `src/Core/Persistence/Snapshot.cs` (doc :57-60, `CurrentVersion` :92, `ItemDto` :700-735); `src/Core/State/StateDigest.cs` (`ItemRecord` :136-150); `src/Core/State/GameState.cs` (`CheckItems` :977-1059, its doc :965-976); `src/Core/Items/InventoryFold.cs` (`Created` :73-85); `src/Core/Run/Versions.cs` (:20, :33).
- Create: `tests/Core.Tests/ItemPoolStateTests.cs`.
- Test (the version pins, below), `tests/Core.Tests/ItemPersistenceTests.cs`, `tests/Core.Tests/RunConfigTests.cs`.

**Interfaces:**
- Produces: `ItemInstance(int Id, string Record, ItemLocation Location, int StackMax, int Spent, bool EverHeld, ItemOrigin Origin, ImmutableArray<PoolSpend> Pools = default)`, `Pools` never default, normalised as `AbilityDefinition.ForcedMovement` is (`src/Core/Abilities/AbilityDefinition.cs:380-386`: a private readonly backing field initialised from the parameter, and a `Pools` property whose `init` maps default to `[]`; C# 12 has no `field` keyword). `public bool Equals(ItemInstance? other)`: null → false, `ReferenceEquals` → true, then `Id`, `StackMax`, `Spent` and `EverHeld` with `==`, `Record` with `string.Equals(..., StringComparison.Ordinal)` (DUN005), `Location == other.Location`, `Origin == other.Origin`, and `Pools.SequenceEqual(other.Pools)`. `public override int GetHashCode() => Id;` (lead's call 25; DUN004). The four constructor sites keep compiling (`Snapshot.cs:725`, `ItemFixtures.cs:114`, `PartyViewTests.cs:49`, `InventoryReplayTests.cs:61`).
- Produces: `CheckItems` refusals (texts mirror the unit's, `GameState.cs:1477-1500`): `{who}has a pool spend with no pool id.`; `{who}has a pool spend for '{id}', which is not a content id ([a-z0-9_.:-]).`; `{who}has spent {n} of pool '{id}'; a stored spent count must be at least 1.`; `{who}must list pool spends by pool id in ordinal order, each pool once ('{a}' then '{b}').`
- Produces: `InventoryFold.Created` refuses an item with non-empty `Pools`: `has pool spends; a new item starts with every pool full`.

- [ ] **Step 1: Write the failing tests.**
  - `ItemPoolStateTests.Item_pools_round_trip_and_compare_equal`: a held item with `Pools = [new PoolSpend("prop.forestroke", 1), new PoolSpend("prop.thunderous", 1)]`; `Snapshot.Load(Snapshot.Save(s))` → `Assert.True(s.Items.SequenceEqual(loaded.Items))`, `Assert.Equal(s.Items[0], loaded.Items[0])`, equal digests, and `Assert.Contains("\"pools\":[{\"pool\":\"prop.forestroke\",\"spent\":1},{\"pool\":\"prop.thunderous\",\"spent\":1}]", json)`.
  - `ItemPoolStateTests.A_default_pools_array_reads_as_empty`: `new ItemInstance(...).Pools.IsDefault` is false and empty.
  - `ItemPoolStateTests.ItemCreated_with_pool_spends_is_refused`: `InventoryFold.Apply` throws `InvalidOperationException` containing "has pool spends".
  - `ItemPersistenceTests.A_state_with_items_coin_and_active_set_B_round_trips` (:62-88): the layout string becomes `...,"stackMax":1,"spent":0,"pools":[],"everHeld":true,"origin":{...}},`, and `StartsWith("{\"version\":19,")`.
  - `ItemPersistenceTests.Each_item_field_reaches_the_digest` (:106-127): add `[InlineData("pools")]` (a pool spend added to item 1 changes `StateDigest.Of`).
  - `ItemPersistenceTests.Load_refuses_a_malformed_inventory` (:209-224): rows `pools missing`, `pools null entry`, `pool id null`, `pool id not a content id`, `pool spent 0`, `pools unsorted`, `pools repeated`, each a `SnapshotFormatException`.
  - **Version pins (Critic B3), changed in this order so no literal is moved twice:**
    1. "newer" literals 19 → 20: `PersistenceTests.cs:74` (`Replace("\"version\":18", "\"version\":19")` becomes `..."\"version\":19", "\"version\":20"`), :76 (`Assert.Equal(20, ex.Found)`), :143-145 (`{"version":20,"map":42}`, `Assert.Equal(20, ...)`), :252 (`"\"version\":19", "\"version\":20,\"version\":19"`), :300-302 (`{"version":20,...}`, 20);
    2. every `"version\":18` literal → 19: 57 hits in 17 files (`AbilityShapeTests` 1, `AskMeTests` 1, `CombatStartTests` 2, `CommandLogTests` 1, `DisengageTests` 2, `HeldEventsTests` 2, `HitPointStateTests` 2, `ItemPersistenceTests` 6, `LockoutStateTests` 2, `MovementCostTests` 2, `PersistenceTests` 20 less those moved in 1, `ReactionTests` 1, `RunStateTests` 2, `TurnIdTests` 6, `TurnTests` 4, `UnitStateTests` 2, `UseAbilityTests` 1). Re-grep `version\\":18` afterwards: 0 hits (items 5 and 6 then add the only two);
    3. message pins "version 18" → 19: `PersistenceTests.cs:77` ("this build reads up to version 19"), :86 ("(it reads version 19)"), `DisengageTests.cs:228`, `MovementCostTests.cs:371`;
    4. `PersistenceTests.cs:386`: `Assert.Equal(19, header.SaveVersion)`;
    5. `PersistenceTests.Older_versions_are_a_version_error` (:90-94): add `[InlineData("{\"version\":18}", 18)]`;
    6. `TurnIdTests`: add `A_version_18_save_is_refused` after `A_version_17_save_is_refused` (:189-198), as that test: `StartsWith("{\"version\":19,")`, replace with `{\"version\":18,`, `Assert.Equal(18, ...Found)`;
    7. `RunConfigTests` (:195-199): rename to `Gen_version_is_one_and_rules_version_is_twenty`, `Assert.Equal(20, RulesVersion.Current)`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter "FullyQualifiedName~ItemPoolStateTests|FullyQualifiedName~ItemPersistenceTests|FullyQualifiedName~PersistenceTests|FullyQualifiedName~RunConfigTests"`. Expected: FAIL (compile: no `Pools`; then saves write version 18).
- [ ] **Step 3: Implement** the field, equality, DTO (renumber orders 5-7), `CheckItems`, the digest (`w.List(8, i.Pools, (e, spend) => e.Record(0, new SpendRecord(spend)))`), the `Created` refusal and both version bumps with their doc lines. The `ItemInstance` doc: "`Spent` is the stack pool; `Pools` holds the property pools, keyed by property id (M1-16e-3)."
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Items/ItemInstance.cs src/Core/Persistence/Snapshot.cs src/Core/State/StateDigest.cs src/Core/State/GameState.cs src/Core/Items/InventoryFold.cs src/Core/Run/Versions.cs tests/Core.Tests/ItemPoolStateTests.cs tests/Core.Tests/ItemPersistenceTests.cs tests/Core.Tests/PersistenceTests.cs tests/Core.Tests/TurnIdTests.cs tests/Core.Tests/RunConfigTests.cs tests/Core.Tests/AbilityShapeTests.cs tests/Core.Tests/AskMeTests.cs tests/Core.Tests/CombatStartTests.cs tests/Core.Tests/CommandLogTests.cs tests/Core.Tests/DisengageTests.cs tests/Core.Tests/HeldEventsTests.cs tests/Core.Tests/HitPointStateTests.cs tests/Core.Tests/LockoutStateTests.cs tests/Core.Tests/MovementCostTests.cs tests/Core.Tests/ReactionTests.cs tests/Core.Tests/RunStateTests.cs tests/Core.Tests/TurnTests.cs tests/Core.Tests/UnitStateTests.cs tests/Core.Tests/UseAbilityTests.cs
  git commit -m "M1-16e-3: save 19 and rules 20, item pools in state" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 2: `onHit` may carry a save and forced movement

Lead's calls 15 and 16; Critic B2 and S8.

**Files:**
- Modify: `src/Core/Abilities/AbilityRules.cs` (class doc :17-18; comment :163-164; rule 3 :182-185; rule 7 :202-205); `src/Core/Effects/RulesContext.cs` (`ValidateAbility` :618-695).
- Test: `tests/Core.Tests/OnHitRecordTests.cs` (`Refusals` :59-68).

**Interfaces:**
- Produces: rule 3 refuses `resolve` unless it is a `SaveResolve` ("an onHit ability's resolve is a save only."). Rule 7 is gone. `ValidateAbility` refuses, after its "names no effect" check (`src/Core/Effects/RulesContext.cs:664-666`), at `$.abilities[i].effects[e]`, an effect of an `onHit` ability with a `SaveResolve` that is not a condition record (`FindCondition(id) is null`, the test `ApplyEffects` routes on, `Resolution.cs:1907`): `"{id}" is not a condition record; an onHit save gates conditions only.` A condition-kind effect definition with no record (the fixture `Clumsy`) is refused too.
- Produces (tests): `private static RulesContext CreateWithCondition(AbilityDefinition a) => RulesContext.Create(ConditionFixtures.Load([.. ConditionFixtures.EffectRecords, ContestKit.Def("test.fx", "ability")], ConditionFixtures.Records), pools: PoolTable, abilities: [a]);` (`tests/Core.Tests/ConditionFixtures.cs:185`, :144, :206). Every condition record needs an effect definition too, which `ConditionFixtures.EffectRecords` supplies.

- [ ] **Step 1: Write the failing tests** (`OnHitRecordTests`):
  - `Refusals` (Critic B2): remove the rows `"a resolve"` (`SaveResolve(Save.Reflex)`) and `"forced movement"` (`ForcedPart(Push, 1, false)`); add `{ "an attack resolve", OnHit with { Resolve = new AttackResolve(new AttackSpec(Ability.Strength, true)) }, "resolve" }` and `{ "a skill resolve", OnHit with { Resolve = new SkillResolve(...) }, "resolve" }` (any valid `SkillResolve`; it was refused before too: **pin: passes at HEAD**).
  - `An_onHit_save_resolve_loads`: `CreateWithCondition(OnHit with { Resolve = new SaveResolve(Save.Fortitude), Effects = [new AbilityEffect(ConditionFixtures.Slow)] })` is not null (`test.cond.slow` is a minor record, so the hard-condition rule is not reached).
  - `An_onHit_non_verb_push_loads`: `OnHit with { ForcedMovement = [new ForcedPart(ForcedKind.Push, 2, false)] }` loads.
  - `An_onHit_verb_push_loads`: `[new ForcedPart(ForcedKind.Push, 1, true)]` loads.
  - `An_onHit_save_with_a_plain_effect_is_refused`: `CreateWithCondition(OnHit with { Resolve = new SaveResolve(Save.Fortitude), Effects = [new AbilityEffect("test.fx")] })` → `ContentLoadException`, field exactly `$.abilities[test.onhit].effects[0]`, message contains "gates conditions only".
  - `An_onHit_save_with_a_condition_kind_definition_is_refused`: `Create(OnHit with { Resolve = new SaveResolve(Save.Fortitude) })` (`Clumsy`, no record) → the same field and message. Pins the record reading.
  - `An_onHit_push_of_4_is_refused`: `OnHit with { ForcedMovement = [new ForcedPart(ForcedKind.Push, 4, false)] }` → field exactly `$.abilities[test.onhit].forcedMovement[0].squares`, message contains "1 to 3" (`CheckForced`'s per-part bound, `AbilityRules.cs:338-341`). Red at HEAD (rule 7 refuses at `forcedMovement` first).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~OnHitRecordTests`. Expected: FAIL: the new loads are refused at `resolve` and `forcedMovement`; the three refusal rows are refused at `resolve` or `forcedMovement`, not at their fields.
- [ ] **Step 3: Implement** the two rules and the load refusal. Docs: "an `onHit` ability has effects, and optionally a save resolve and forced movement (M1-16e-3); no reaction block, target, hook, `weaponAttack` or damage parts (the last until M1-20)".
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Abilities/AbilityRules.cs src/Core/Effects/RulesContext.cs tests/Core.Tests/OnHitRecordTests.cs
  git commit -m "M1-16e-3: onHit may carry a save and forced movement" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 3: Property `pool` and `grants`, the two `ability.item.*` records, inert

Lead's calls 3, 4, 9 and 18; owner answer 28; Critic S12, N5.

**Files:**
- Modify: `src/Core/Items/PropertyDefinition.cs` (`PropertyBand` :118-128; record :160-202 and canonical :184; kind doc :207-225; `Resolve` :258-270; `ReadProperty` :348-370; `ReadBands` :496-525; DTOs :550-610); `src/Core/Items/PropertyRules.cs` (`ForestrokeId` beside `QuickdrawId` :13); `content/items/properties.json` (:19, :21, :30, :35); `content/abilities/abilities.json`; `src/Core/Content/ContentHashes.g.cs` (regenerated).
- Create: `tests/Core.Tests/ChargeFixtures.cs`.
- Test: `tests/Core.Tests/PropertyRecordTests.cs`, `tests/Core.Tests/ContentHashTests.cs` (stays green).

**Interfaces:**
- Produces:
  - `public sealed record PropertyPool(RefillTag Refill, int? Uses) : ICanonical` (`BeginRecord(2)`); `public sealed record PropertyGrant(string Ability, bool ReactionOnly) : ICanonical` (`BeginRecord(2)`).
  - `PropertyBand(int? Range, int? Thrown, int? Uses = null)`, canonical `OptionalInt32(2, Uses)`.
  - `PropertyDefinition(..., int? ParryPush = null, PropertyPool? Pool = null, PropertyGrant? Grants = null)`; canonical `BeginRecord(20)`, `OptionalRecord(18, Pool)`, `OptionalRecord(19, Grants)`.
  - DTO keys `pool {refill, uses?}`, `grants {ability, reactionOnly?}`, band key `uses`. Refusals, in this order after `parryPush`: `refill` missing or other than `fight`/`rest` ("M1 pools refill at `fight` or `rest`."); `fight` on `weaponMajor` ("no major power is per-fight (AB 6.2)."); `uses` below 1; `uses` both flat and in bands; no `uses` at all; band `uses` without a `pool`; `grants` without a `pool`; `reactionOnly` other than on `table: verb`. `bands` is accepted with `rangeUp` or `pool`: `range`/`thrown` only with `rangeUp`, `uses` only with `pool`, every band the same keys ("bands are given only with rangeUp or a pool.").
  - `Resolve`: `grants.ability` must name an ability whose cost is `onHit` (`"{id}" names no onHit ability.`) and that has effects, a resolve or forced movement (`"{id}" does nothing; a granted charge acts.`), at `$.properties[i].grants.ability`.
  - `PropertyRules.ForestrokeId = "prop.forestroke"`.
  - Records: `prop.thunderous` + `"pool": {"refill": "rest"}, "bands": {"b1": {"uses": 1}, "b2": {"uses": 1}, "b3": {"uses": 2}}, "grants": {"ability": "ability.item.thunderous"}`; `prop.keep_back` + `"pool": {"refill": "rest", "uses": 2}, "grants": {"ability": "ability.item.keep_back", "reactionOnly": true}`; `prop.quickdraw` and `prop.forestroke` + `"pool": {"refill": "fight", "uses": 1}`. Each new key goes after the existing keys, so the `PropertyRecordTests` substring edits still match. The two ability records of lead's call 18, each on one line, in ordinal place before `act.attack` (`onSuccess` is required, `AbilitiesKind.cs:246-264`; `verbSourced` is required, :367):
    ```
      {"id": "ability.item.keep_back", "kind": "limited", "cost": "onHit", "forcedMovement": [{"kind": "push", "squares": 1, "verbSourced": true}]},
      {"id": "ability.item.thunderous", "kind": "limited", "cost": "onHit", "resolve": {"save": "fortitude", "onSuccess": "none"}, "effects": ["cond.dazed"], "forcedMovement": [{"kind": "push", "squares": 2, "verbSourced": false}]},
    ```
    Each ability record stays on one line, so `PropertyFixtures.InsertOrdinal` (`tests/Core.Tests/PropertyFixtures.cs:98-120`) can place `ChargeFixtures.MarkAbility` (`ability.item.test_mark`) before `ability.item.thunderous`.
  - `internal static class ChargeFixtures` (tests): `ThunderousWarhammer = "item.weapon.test_thunderous_warhammer"` (warhammer, uncommon, `prop.thunderous`); `KeepBackPike = "item.weapon.test_keep_back_pike"` (pike, common, `prop.keep_back`); `KeepBackShortGripPike = "item.weapon.test_keep_back_short_pike"` (pike, uncommon, `prop.short_grip`, `prop.keep_back`); `ForestrokeDagger = "item.weapon.test_forestroke_dagger"` and `ForestrokePike = "item.weapon.test_forestroke_pike"` (common, `prop.forestroke`); `QuickdrawDagger` (common, `prop.quickdraw`) and `ConvertedDagger` (common, `prop.converted_bludgeoning`); `MarkProperty = "prop.test_mark_charge"` (`weaponMinor`, value 1, test `[charge]`, `effectKinds []`, `pool {rest, uses 2}`, `grants {ability: MarkAbility}`), `MarkAbility = "ability.item.test_mark"` (`limited`, `onHit`, `effects [WeaponFixtures.TraitMarkId]`) `MarkDagger = "item.weapon.test_mark_dagger"` (common, `MarkProperty`) and `MarkHandaxe = "item.weapon.test_mark_handaxe"` (handaxe, common, `MarkProperty`; `family.handaxe` has `verb.cleave`, `content/items/families.json:13`); `static (string File, Func<string, string> Edit)[] Edits` (the ability line inserted in ordinal place in `abilities/abilities.json`, as `PropertyFixtures.Property` inserts; make `PropertyFixtures.InsertOrdinal` internal if it is private); `static RulesContext Rules(params string[] effects)` and `RulesWith(ImmutableArray<AbilityDefinition> extra, params string[] effects)` over `[.. SignatureFixtures.Edits, .. Edits, WeaponFixtures.EffectsEdit(effects)]`, as `SignatureFixtures.Rules`; `static GameState Spend(GameState s, UnitId unit, int item, string pool)` folding one `ItemChargeSpent` (from Task 4; until then the helper is absent).

- [ ] **Step 1: Write the failing tests** (`PropertyRecordTests`):
  - `The_four_charge_records_declare_their_pools`: Thunderous `Pool == (Rest, null)`, bands uses 1/1/2, `Grants == ("ability.item.thunderous", false)`; Keep Back `(Rest, 2)`, `("ability.item.keep_back", true)`; Quickdraw and Forestroke `(Fight, 1)`, no grant; every other record `Pool` and `Grants` null.
  - `The_two_charge_abilities_load`: `ability.item.thunderous` is `onHit`, `SaveResolve(Fortitude)`, `[Push 2 non-verb]`, `[cond.dazed]`, no pool; `ability.item.keep_back` is `onHit`, `[Push 1 verb]`, no effects.
  - `A_pool_refusal_is_refused`: theory, each a `Replace` on one record then `Refused(id, from, to, field)`: `camp` refill (`pool.refill`); `never` (`pool.refill`); Thunderous (`weaponMajor`) with `"refill": "fight"` (`pool.refill`, the AB 6.2 row); Keep Back `"uses": 0` (`pool.uses`); Thunderous plus a flat `"uses": 1` (`pool.uses`, both); Quickdraw `"pool": {"refill": "fight"}` with no bands (`pool.uses`); Quickdraw with `bands` holding `uses` and no `pool` (`bands`); Forestroke `grants` with no `pool` (`grants`); Forestroke `grants.reactionOnly: true` (`grants.reactionOnly`, not a verb record).
  - `A_grant_naming_no_onHit_ability_is_refused`: Keep Back `grants.ability` → `"act.attack"` → field `$.properties[i].grants.ability`, message "names no onHit ability".
  - `Bands_without_rangeUp_are_refused` (:343-345) stays green (no `pool` there); its message is now "bands are given only with rangeUp or a pool." **pin: passes at HEAD.**
  - `Every_field_changes_the_canonical_bytes` (:375): add `Pool` and `Grants` and band `Uses`; add the length row `Serialize(d with { Pool = new PropertyPool(RefillTag.Fight, 1) }).Length > Serialize(d).Length` for `d = Property("prop.far_flight")`.
  - `ChargeFixtures_load`: `ChargeFixtures.Rules()` holds every fixture item and `MarkAbility`, and `Properties.Of(rules, rules.FindItem(ChargeFixtures.MarkDagger)!)` and the same for `MarkHandaxe` are `[MarkProperty]`.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~PropertyRecordTests"`. Expected: FAIL (compile; then the strict DTO refuses `pool`).
- [ ] **Step 3: Implement** the shapes, refusals, `Resolve` checks, the records and the id. Run `content-hashes` and `stream-handles`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS (no reader yet).
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Items/PropertyDefinition.cs src/Core/Items/PropertyRules.cs content/items/properties.json content/abilities/abilities.json src/Core/Content/ContentHashes.g.cs tests/Core.Tests/ChargeFixtures.cs tests/Core.Tests/PropertyFixtures.cs tests/Core.Tests/PropertyRecordTests.cs
  git commit -m "M1-16e-3: pool and grant descriptors, charge ability records" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 4: `ItemPools`, `ItemChargeSpent`, the fight refill, the client case

Lead's calls 2, 5, 6, 7 and 26; Critic N2 and N4; Review Focus 5.

**Files:**
- Create: `src/Core/Items/ItemPools.cs`; `tests/Core.Tests/ItemPoolTests.cs`.
- Modify: `src/Core/Engine/Events.cs` (after `WeaponSetsSwapped` :373); `src/Core/Items/InventoryFold.cs` (doc :6-13, switch :35-47); `src/Core/Combat/Pools.cs` (`WithSpent` :233, private → internal); `src/Core/Combat/Turns.cs` (`FightReady` :195-203 and its doc); `dungeon-ttrpg/scripts/GameController.cs` (the item cases :222-229: add `case ItemChargeSpent:` before `return false;`, the comment "item charges show with M1-25's property UI").
- Test: `tests/Core.Tests/ChargeFixtures.cs` (`Spend`).

**Interfaces:**
- Produces:
  - `public sealed record ItemChargeSpent(UnitId Unit, int Item, string Pool) : GameEvent` (doc: one use of the item's property pool; the fold raises the count by 1).
  - `internal static class ItemPools`: `PropertyDefinition? Declared(RulesContext rules, ItemInstance item, string propertyId)` (the item's record holds the property and it has a `Pool`); `int? Max(RulesContext rules, GameState s, ItemInstance item, string propertyId)` (flat `Uses`, else the holder's band's `Uses`; null without a pool, or band-scaled with no holder unit); `int Spent(ItemInstance item, string propertyId)`; `int? Current(...)` (`Math.Max(0, Max − Spent)`); `CommandError CheckSpend(RulesContext rules, GameState s, ItemInstance item, string propertyId)` (`NoUsesLeft` when `Current` is null or below 1); `(GameState Next, ItemChargeSpent Event) Spend(GameState s, UnitId unit, int item, string propertyId)` (emits and folds); `GameState Refilled(RulesContext rules, GameState s, RefillTag tag)` (lead's call 5).
  - `InventoryFold`: `ItemChargeSpent spent => ChargeSpent(s, spent)`; refusals `names no item`, `is not held by unit {u}`, `pool '{p}' is not a content id`.
  - `Turns.FightReady(rules, s) => ItemPools.Refilled(rules, Pools.RefillAll(rules, FreshBudgets(s), RefillTag.Fight), RefillTag.Fight) with { TurnId = checked(s.TurnId + 1) }`.

- [ ] **Step 1: Write the failing tests** (`ItemPoolTests`, on `ChargeFixtures.Rules()`; holders are party units):
  - `Max_follows_the_holder_band`: the Thunderous warhammer held at level 1 → `Max == 1`; at level 9 → 2; Keep Back pike → 2 at both; a ground item with Thunderous → null.
  - `Current_floors_at_zero_after_a_band_drop`: a level-9 holder spends 2, the item moves to a level-1 unit (an `ItemMoved` folded) → `Spent == 2`, `Current == 0`.
  - `Spend_folds_and_the_fold_equals_the_state`: two `Spend`s on Keep Back → `Pools == [new PoolSpend("prop.keep_back", 2)]`; `InventoryFold.ApplyAll(before, events)` equals the state's `Items`; `CheckSpend` is then `NoUsesLeft`.
  - `Fight_pools_refill_at_combat_start_and_in_the_opener_view`: Forestroke and Quickdraw spent 1 each, Thunderous spent 1 → after `Turns.BeginCombat` and on `Turns.CombatStartView`: Forestroke and Quickdraw entries gone, Thunderous kept.
  - `Rest_pools_are_not_refilled_at_fight_start`: Keep Back spent 2 stays 2 across two `BeginCombat`s.
  - `Unknown_pool_ids_are_kept`: an entry for `prop.long_haft` (no pool) survives the refill.
  - `Handing_over_keeps_spent`: `ItemMoved` to another party unit keeps `Pools` (ITEMS :1538).
  - `ItemChargeSpent_raises_no_rule_event`: `rules.EventsRaisedBy(new ItemChargeSpent(H, 1, "prop.forestroke")).IsEmpty` (Critic N4). **pin: passes once the type exists**; the guard is that no future rule event names it.
  - `The_fold_refuses_a_spend_on_an_item_the_unit_does_not_hold`: a ground item → `InvalidOperationException` containing "is not held".
- [ ] **Step 2: Run** `--filter FullyQualifiedName~ItemPoolTests`. Expected: FAIL (compile).
- [ ] **Step 3: Implement** `ItemPools`, the event, the fold, the refill and the client case; amend the fold contract doc (lead's call 5) and the `FightReady` doc ("then every item `fight` pool, `ItemPools.Refilled`").
- [ ] **Step 4: Run** the whole suite and `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental`. Expected: PASS, 0 warnings.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Items/ItemPools.cs src/Core/Engine/Events.cs src/Core/Items/InventoryFold.cs src/Core/Combat/Pools.cs src/Core/Combat/Turns.cs dungeon-ttrpg/scripts/GameController.cs tests/Core.Tests/ItemPoolTests.cs tests/Core.Tests/ChargeFixtures.cs
  git commit -m "M1-16e-3: item pools, ItemChargeSpent and the fight refill" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

**Checkpoint A:** the whole suite and the client build (0 warnings). Reviewer: lead's calls 1-6 and 25; Review Focus 5; the regenerated hashes; `GameController`'s new case.

### Task 5: `StepTenOf` and the `PushContributes` fix, no charge yet

Lead's call 13; Critic S10; Review Focus 2.

**Files:**
- Modify: `src/Core/Abilities/WeaponAttack.cs` (`StepTenParts` :1431-1457 and doc; `PushContributes` :1459-1469); `src/Core/Abilities/Resolution.cs` (`LandWeapon` :1220-1224); `src/Core/Abilities/Preview.cs` (the Push line :457-459; the Skewer and Cleave anchors :553, :599 keep `StepTenParts`).
- Create: `tests/Core.Tests/StepTenTests.cs`.

**Interfaces:**
- Produces: `internal sealed record StepTen(ImmutableArray<ForcedPart> Parts, int? PushPart, ImmutableArray<int> ChargeParts)` (`ChargeParts`: ascending indices of the charge's parts, which are not contiguous in call 13's order; empty without a charge); `internal static StepTen StepTenOf(RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan, AbilityDefinition? charge = null)` (lead's call 13's order; `charge` is read from Task 7); `StepTenParts(...) => StepTenOf(...).Parts` (kept for its test callers); `internal static bool PushContributes(StepTen stepTen, ForcedPlan? forced) => forced is not null && stepTen.PushPart is { } i && ForcedMovement.Contributes(forced, stepTen.Parts, i)`.

- [ ] **Step 1: Write the failing tests** (`StepTenTests`; its own rules `RulesWith([PushTwo], ItemFixtures.Repository([.. EffectRecords()]))` and a scene built as `PushTests.Scene` builds it, since its helpers are private (`PushTests.cs:30-78`): hero Strength 2 at (0,0) with a warhammer, a ToughFoe at (1,0) exposed, `InFight`; plans come from `WeaponAttack.Plan(R, s, H, R.Ability(...), AttackMode.Melee, F, declineVerb: ...)`, and no attack is resolved):
  - `The_push_part_index_is_returned_not_assumed_last`: plain warhammer → `PushPart == 0`; `PushTwo` record with a warhammer → `PushPart == 1`; a declined Push → `PushPart == null`; a Huge target → null.
  - `A_charge_part_comes_before_the_push_part` (on `StepTenOf` with a code-built charge `[Push 2 non-verb]`): `Parts == [Push 2 nv, Push 1 v]`, `PushPart == 1`, `ChargeParts == [0]`; with a verb charge part `[Push 1 v]` and the `PushTwo` record: `[Push 2 nv (record), Push 1 v (charge), Push 1 v (Push)]`, `PushPart == 2`, `ChargeParts == [1]`; a declined Push with that charge → `PushPart == null` and `PushContributes` false whatever the plan.
  - The existing Push, Driving, Heavy Push and preview pins stay green (`PushTests`, `DrivingTests`, `WeaponPreviewTests`).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~StepTenTests`. Expected: FAIL (compile).
- [ ] **Step 3: Implement**; `charge` parts are added but no caller passes one yet.
- [ ] **Step 4: Run** the whole suite. Expected: PASS, no event changes.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Abilities/WeaponAttack.cs src/Core/Abilities/Resolution.cs src/Core/Abilities/Preview.cs tests/Core.Tests/StepTenTests.cs
  git commit -m "M1-16e-3: step 10 returns Push's index" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 6a: The relaxed frame check and the preview harness

Lead's call 20; Critic S2 and S4; critique exec/S6 (Task 6 split), exec/B1, exec/B2; Review Focus 4.

**Files:**
- Modify: `src/Core/State/GameState.cs` (`CheckRunState` :361-399, `CheckResolution` :537, :668, `CheckOnHit` :766-800); `src/Core/Persistence/Snapshot.cs` (:399 passes `items`).
- Test:
  - `tests/Core.Tests/MoveFramePersistenceTests.cs` (:87) and `tests/Core.Tests/StandTests.cs` (:343): append `s.Items` after `s.Moving`. `items` stays required (no default), so no caller can skip the lookup unnoticed. `CheckResolution` and `CheckOnHit` are private, so no other caller moves.
  - `tests/Core.Tests/OnHitFrameTests.cs` (`BadRows` :114; the switch :146): the row "a user without the candidate" becomes `Snapshot.Save(s with { Resolution = frame with { Candidate = "test.other", Weapon = null } })`, with the comment "M1-16e-3 lead's call 20: a weapon in a hand of the active set would make the candidate a possible grant, so the weapon is cleared". The fragment "does not hold 'test.other'" is kept (a weapon frame may name no weapon, GameState.cs:670-688).
  - `tests/Core.Tests/WeaponPreviewTests.cs` (`Base` :154-157; `Case.Resolve` :170 and its callers :464, :1475, :2056).

**Interfaces:**
- Produces: `GameState.CheckRunState(..., MoveFrame? moving, ImmutableArray<ItemInstance> items)`; `CheckResolution` and `CheckOnHit` gain `items`; lead's call 20's texts.
- Produces (tests): `WeaponPreviewTests.Case.Resolve()`: `Engine.Apply`; while `r.State.Pending is { Kind: DecisionKind.OnHit } p`, apply `new AnswerDecisionCommand(p.Id, Resolution.Decline)` and concatenate the events into one `StepResult` (the three callers keep their code). `Base` gains `.. ChargeFixtures.Edits`. No preview row suspends yet (no grant exists until Task 6b), so the loop is a no-op here.

- [ ] **Step 0: Rebuild `Base`** and the harness with `Items` unchanged; run `--filter FullyQualifiedName~WeaponPreviewTests`. Expected: PASS, unchanged.
- [ ] **Step 1: Write the failing tests** (`OnHitFrameTests`, on its `OnHitPending` state: the dagger in set A's main hand, `ActiveSet` A):
  - `A_candidate_the_user_does_not_hold_loads_when_its_weapon_is_in_hand`: `frame with { Candidate = "test.other" }` saves and loads (the relaxed path; the M1 runtime then re-checks the grant with rules, Task 6b).
  - `A_candidate_the_user_does_not_hold_is_refused_when_its_weapon_is_in_the_pack`: the same frame with the dagger's location replaced by `{"kind":"pack","unit":1,"index":0}` (assert the replaced text is there first) → `SnapshotFormatException` containing "is not in a hand of its active set".
  - The reworked `Bad_OnHit_frames_are_format_errors` row: with `Weapon = null` the message contains "does not hold 'test.other'" and "names no weapon".
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~OnHitFrameTests|FullyQualifiedName~MoveFramePersistenceTests|FullyQualifiedName~StandTests"`. Expected: FAIL (the first row is refused by the strict holder check).
- [ ] **Step 3: Implement** the parameter, the tolerant by-id lookup and both refusal texts.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/State/GameState.cs src/Core/Persistence/Snapshot.cs tests/Core.Tests/MoveFramePersistenceTests.cs tests/Core.Tests/StandTests.cs tests/Core.Tests/OnHitFrameTests.cs tests/Core.Tests/WeaponPreviewTests.cs
  git commit -m "M1-16e-3: a granted candidate's frame check, the preview harness declines OnHit" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 6b: The held-item charge walk

Lead's calls 6, 7, 8, 11 and 12; Critic S2 and S9; Review Focus 4.

**Files:**
- Modify:
  - `src/Core/Items/ItemPools.cs` (`Grants`, `GrantingProperty`);
  - `src/Core/Abilities/WeaponAttack.cs` (`ChargeVoid`);
  - `src/Core/Abilities/AbilityUse.cs` (`Payable` :290-332);
  - `src/Core/Abilities/Resolution.cs` (`NextOnHit` :388-421; `OffTurnCharge` :422-465; `ContinueOnHit` :287-345; `Struck` :1155-1172; `PayCharge`).
- Create: `tests/Core.Tests/HeldChargeTests.cs`.
- Test: `tests/Core.Tests/OnHitDecisionTests.cs`, `tests/Core.Tests/OffTurnOnHitTests.cs`, `tests/Core.Tests/WeaponPreviewTests.cs`.

**Interfaces:**
- Produces:
  - `internal static ImmutableArray<string> ItemPools.Grants(RulesContext rules, GameState s, int? instance, AttackPlan plan, AttackRole role)`: ordinal granted ability ids of the instance's properties, by lead's call 12, each with `Current >= 1`.
  - `internal static string? ItemPools.GrantingProperty(RulesContext rules, ItemInstance item, string abilityId)`: the first property id of the item's record, in ordinal order, whose `Grants?.Ability` equals `abilityId`; null when there is none. `Payable` (with a grantor) and `PayCharge` both call it; `PayCharge` with a grantor and a null result throws `InvalidOperationException`.
  - `internal static bool WeaponAttack.ChargeVoid(RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan, AbilityDefinition charge)` (lead's call 11): `charge.Effects` empty, `charge.Resolve` null, and no `i` in `stepTen.ChargeParts` with `ForcedMovement.Contributes(forced, stepTen.Parts, i)`, where `stepTen = StepTenOf(..., charge)` and `forced = Resolution.ForcedPlanOf(rules, s, user, stepTen.Parts, target)` (`Resolution.cs:1814`, already internal); a null plan counts as void.
  - `AbilityUse.Payable(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, int? grantor = null)`: with a grantor the pool check is `ItemPools.CheckSpend` on that instance and `GrantingProperty`'s property; `Pools.CheckSpend` is never called with a property id (`Pools.cs:36`, :80).
  - `NextOnHit(RulesContext rules, GameState s, UnitId user, UnitId target, AttackPlan plan, AttackRole role, string? after)`; `OffTurnCharge(RulesContext rules, GameState s, UnitId user, UnitId target, AttackPlan plan, AttackRole role) -> (AbilityDefinition Charge, int? Grantor)?`; `private static int? GrantorOf(RulesContext rules, GameState s, UnitId user, string id, AttackPlan plan, AttackRole role)` (null when the unit holds the id, lead's call 8).
  - `private static (GameState Next, ImmutableArray<PoolSpend> Pools) PayCharge(RulesContext rules, GameState s, UnitId user, AbilityDefinition charge, int? grantor, ImmutableArray<GameEvent>.Builder events)`: `Pay`, `AbilityCostPaid`, then, with a grantor, `ItemPools.Spend` and its event; it returns `Pay`'s unit pool spends. `ContinueOnHit` does `(s, var pools) = PayCharge(...); s = ChargeOpener(rules, s, frame.User, pools);` (`ChargeOpener` :356 needs them); `Struck`'s off-turn site discards `pools`.
  - `ContinueOnHit` re-checks the grant with rules right after `var plan = Replan(...)` (:322), before the Take/Decline branch.

- [ ] **Step 1: Write the failing tests** (`HeldChargeTests`, on `ChargeFixtures.RulesWith([AbilityFixtures.Opportunity(), WeaponFixtures.TraitCharge])`; a party hero at level 1 with `ChargeFixtures.MarkDagger` main hand in a fight on its turn, F adjacent, seeded to a hit; Critic S9: no test takes Thunderous before Task 7):
  - `A_held_item_grant_is_asked_on_the_own_turn`: `Pending.Kind == OnHit`, `Resolution.Candidate == ChargeFixtures.MarkAbility`.
  - `Take_spends_the_item_pool_and_lands_the_effect`: events `AbilityCostPaid(H, MarkAbility, default, [])` then `ItemChargeSpent(H, dagger, MarkProperty)` before `DamageRolled`; `EffectApplied(TraitMarkId)` on F; `Pools == [new PoolSpend(MarkProperty, 1)]`; the unit's `Spent` unchanged.
  - `Decline_lands_as_without_it`: the events after `DecisionResolved` equal a plain dagger's on the same seed; nothing spent.
  - `Only_the_attacking_instance_grants`: `MarkDagger` in the off hand, a plain dagger main; the main-hand attack → no `Pending`. **pin: passes at HEAD**; positive control `A_held_item_grant_is_asked_on_the_own_turn`.
  - `Granted_and_unit_abilities_walk_in_ordinal_order`: the hero also holds `WeaponFixtures.TraitCharge` (`test.onhit.trait`); first candidate `ability.item.test_mark`, Decline → `test.onhit.trait`.
  - `An_empty_item_pool_asks_nothing`: `MarkProperty` spent 2 → no ask. **pin: passes at HEAD**; positive control as above.
  - `A_cleave_second_hit_takes_no_grant`: `ChargeFixtures.MarkHandaxe` main hand, the CleaveTests geometry (hero at (1,1), F at (2,1), a second hostile X at (2,0)), seeded through `SeedWhere` so the primary and the Cleave both hit. Decline the primary's ask. The events hold an `AttackDeclared` with role `AttackRole.Cleave` and a hit on X, exactly one `DecisionRequested` in all, and no `ItemChargeSpent`; `Pools` is empty. **pin: passes at HEAD** as to the Cleave (it never reaches step 7, `Resolution.cs:1440-1448`); positive control as above.
  - `Grants_excludes_the_cleave_role`: `ItemPools.Grants(rules, s, handaxe, plan with { Role = AttackRole.Cleave }, AttackRole.Cleave)` is empty, and with `AttackRole.Primary` it is `[MarkAbility]`.
  - `An_improvised_blow_takes_no_grant`: `AttackMode.Improvised` with the dagger → no ask. **pin: passes at HEAD**; positive control as above.
  - `A_foe_never_spends_an_item_pool`: a foe holding `MarkDagger` (fixture seam, as `OffTurnOnHitTests.A_foe_reactor_never_spends` :256) → no `ItemChargeSpent`. **pin: passes at HEAD**; positive control `Take_spends_the_item_pool_and_lands_the_effect`.
  - `Off_turn_always_takes_a_held_item_grant_on_an_OA`: `OffTurnOnHit = Always`, the hero OAs F leaving its zone → `AbilityCostPaid` then `ItemChargeSpent` inline, no `Pending`.
  - `Save_and_load_while_a_granted_OnHit_is_pending` (as `OnHitDecisionTests.Save_and_load_while_OnHit_is_pending` :421): round trip, then Take resumes with equal events.
  - `ContinueOnHit_throws_for_an_ungranted_candidate`: the frame's candidate set to `ability.item.keep_back` (not granted by the dagger) → `InvalidOperationException` containing "nor granted by its weapon".
  - `WeaponPreviewTests.Only_greatclub_cases_suspend_on_OnHit`: over `Rows()`, every case whose first `Engine.Apply` leaves `Pending.Kind == OnHit` has item `item.weapon.thudding_greatclub`; the count is at least 1 (Critic S2).
  - The existing `OnHitDecisionTests` and `OffTurnOnHitTests` stay green (the merged walk equals the unit walk when nothing is granted).
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~HeldChargeTests|FullyQualifiedName~OnHitDecisionTests|FullyQualifiedName~OffTurnOnHitTests|FullyQualifiedName~WeaponPreviewTests"`. Expected: FAIL (no ask from the dagger; `Grants` absent).
- [ ] **Step 3: Implement** the readers, the signatures and `PayCharge` at both pay sites (`ContinueOnHit` :323-330, `Struck` :1164-1170). Until Task 7, `LandWeapon` still takes `charge.Effects`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS. Every Thudding Greatclub own-turn hit in `Preview_equals_resolution` now suspends and is declined by the Task 6a harness; its rows stay green.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Items/ItemPools.cs src/Core/Abilities/WeaponAttack.cs src/Core/Abilities/AbilityUse.cs src/Core/Abilities/Resolution.cs tests/Core.Tests/HeldChargeTests.cs tests/Core.Tests/WeaponPreviewTests.cs
  git commit -m "M1-16e-3: held-item charges in the onHit walk" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 7: Thunderous lands

Lead's calls 10, 13-15 and 17; owner answer 20; Critic S8, S11, N9; Review Focus 2 and 3.

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs` (`LandWeapon` :1174-1287 and its doc; `LandRest` :1866-1896; `Toppled` :1352-1393; `ChargeSave` new; the three `LandWeapon` callers :338, :1169, :1172; `Land` :1833-1845 drops its unused `extraEffects` parameter and doc clause, since no caller passes it (:950, :958, :1721, :1731, :1743), and passes `charge: null` to `LandRest`); `src/Core/Abilities/WeaponAttack.cs` (`ToppleSave` :1395-1413; `SaveSlotFree` :1518-1519).
- Modify (tests): `tests/Core.Tests/ChargeFixtures.cs` (`HeavyThunderousWarhammer = "item.weapon.test_heavy_thunderous_warhammer"`: warhammer, rare, `prop.heavy_push`, `prop.thunderous`).
- Create: `tests/Core.Tests/ThunderousTests.cs`.
- Test: `tests/Core.Tests/VerbPipelineOrderTests.cs`, `tests/Core.Tests/WeaponPreviewTests.cs`.

**Interfaces:**
- Produces: `LandWeapon(..., ImmutableArray<GameEvent>.Builder events, AbilityDefinition? charge = null)`; `LandRest(..., DamageEvent mark, AbilityDefinition? charge, ImmutableArray<GameEvent>.Builder events)` (the record's effects; then `charge.Effects` when `charge.Resolve is null`, else `ChargeSave`); `private static GameState ChargeSave(RulesContext rules, GameState s, InFlight use, UnitId target, AbilityDefinition charge, DamageEvent mark, ImmutableArray<GameEvent>.Builder events)`; `ToppleSave(RulesContext rules, GameState s, UnitId user, UnitId target, AttackPlan plan, bool reserved = false)`; `Toppled(..., bool reserved)` (`LandWeapon` passes `charge?.Resolve is not null`; the miss branch passes false).
- Consumes: `StepTenOf(..., charge)` (Task 5), `PayCharge` (Task 6b).

- [ ] **Step 1: Write the failing tests** (`ThunderousTests`, on `ChargeFixtures.RulesWith([AbilityFixtures.Opportunity()])`; a level-1 party hero with `ChargeFixtures.ThunderousWarhammer` in a fight on its turn, F adjacent east on an open map, seeded to a hit; Take unless stated; every pin's positive control is `Thunderous_and_Push_sum_to_3`):
  - `Thunderous_and_Push_sum_to_3`: one `ForcedMoved` of 3; `VerbFired(Push, Applied)`; `RoundMarked(F, VerbMoved)`; `ItemChargeSpent(H, w, "prop.thunderous")` after `AbilityCostPaid`.
  - `Thunderous_into_a_wall_collides`: a wall in the square directly behind F (as `PushTests.Walled`) → `Collided`, `ForcedMoved` with an empty path, Push `Blocked` (its part contributed at 0).
  - `A_verb_moved_target_is_still_pushed_2`: F marked `VerbMoved` → `ForcedMoved.Squares == 2`, no Push `VerbFired`.
  - `A_declined_Push_with_Thunderous_raises_no_Push_VerbFired`: `declineVerb: true` → `ForcedMoved` 2, no Push `VerbFired` (the Task 5 index; Review Focus 2).
  - `Heavy_Push_with_Thunderous_is_cut_to_3`: `ChargeFixtures.HeavyThunderousWarhammer` (value 3) → `Squares == 3`; Push `Applied`.
  - `A_too_large_target_is_pushed_by_Thunderous_alone` (lead's call 10): a Huge F → `Squares == 2`, no Push part.
  - `Thunderous_saves_after_the_push`: order `ForcedMoved`, `SaveRolled(F)`, then Dazed's `ConditionApplied` (or its resist), then `VerbFired(Push)`.
  - `A_passed_save_still_pushes`: the save seeded to pass → `ForcedMoved` 2+1, no Dazed (Review Focus 3).
  - `An_auto_failed_save_draws_nothing`: `autoFail.fortitude` → `SaveAutoFailed`, Dazed, and the stream counter rises by the attack's draws only.
  - `A_taken_Thunderous_applies_Dazed_once`: exactly one Dazed `ConditionApplied` on a failed save (Critic S8).
  - `Thudding_Greatclub_Thunderous_blocks_Topple`: the greatclub, Take → exactly one `SaveRolled(F)`, after the `ForcedMoved` (`SaveRolled` has no source, `Events.cs:146`; one before `ForcedMoved` would be Topple's); no `RoundMarked(F, Topple)`; no Topple `VerbFired`. Decline → one `SaveRolled(F)` before any `ForcedMoved`, and `RoundMarked(F, Topple)` (the control).
  - `Thunderous_is_skipped_whole_on_a_reaction` (answer 20; N9): the greatclub holder with `OffTurnOnHit = Always` OAs F → no `AbilityCostPaid`, no `ItemChargeSpent`, no `ForcedMoved`, no `SaveRolled`. **pin: passes at HEAD** (`AppliesCondition`); positive control `HeldChargeTests.Off_turn_always_takes_a_held_item_grant_on_an_OA`.
  - `A_killing_hit_still_spends_the_charge`: F at 1 HP → `ItemChargeSpent`, `UnitDied`, no `ForcedMoved` (Q5).
  - `The_opener_asks_and_takes_Thunderous`: an opener attack suspends; Take lands as on the own turn; the state saves and loads.
  - `VerbPipelineOrderTests.A_Thunderous_hit_runs_steps_8_10_11_15_in_order` (on `ChargeFixtures.RulesWith([PushOne, MonsterShot])`, the file's `R` (:30) holding no charge item): `DamageRolled`, `ForcedMoved`, `SaveRolled`, Dazed, `VerbFired(Push)`, `AbilityResolved`.
  - `WeaponPreviewTests.A_taken_Thunderous_differs_from_the_preview` (the stated gap; the M1-25 carry): on a Thudding Greatclub hit, the preview shows a Topple line; resolution with Take has no Topple and a 2-square `ForcedMoved`; with Decline it matches the preview.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~ThunderousTests|FullyQualifiedName~VerbPipelineOrderTests|FullyQualifiedName~WeaponPreviewTests"`. Expected: FAIL (Take lands Dazed with no push and no save).
- [ ] **Step 3: Implement**; docs: `LandWeapon` names steps 9-11 with the charge; `SaveSlotFree`'s comment names the reservation.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Abilities/Resolution.cs src/Core/Abilities/WeaponAttack.cs tests/Core.Tests/ThunderousTests.cs tests/Core.Tests/ChargeFixtures.cs tests/Core.Tests/VerbPipelineOrderTests.cs tests/Core.Tests/WeaponPreviewTests.cs
  git commit -m "M1-16e-3: Thunderous" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

**Checkpoint B:** the whole suite and the client build. Reviewer: Review Focus 2-4; lead's calls 8, 11-17 and 20; that `Decide`/`Saved` are not called for a charge.

### Task 8: Keep Back

Lead's calls 9-12 and 19; Q7; Review Focus 2 and 4.

**Files:**
- Modify: `src/Core/Engine/Engine.cs` (`StillOn`; used at `ReceiveWalk` :887-891, `StillSteps` :935-936, `ShrineAfter` :1117-1121).
- Create: `tests/Core.Tests/KeepBackTests.cs`.
- Test: `tests/Core.Tests/WeaponPreviewTests.cs`.

**Interfaces:**
- Produces: `internal static bool Engine.StillOn(GameState s, UnitId mover, GridPos square)` (the mover is in the state on `square`); the three guards read it, with no behaviour change. `ReceiveWalk` and `ShrineAfter` keep their lookups, since later lines use `mover` and `unit` (`Engine.cs:888`, :893, :1118): `if (s.Ended is not null || !StillOn(s, move.Unit, entered)) return s; var mover = s.FindUnit(move.Unit)!;`. Keep Back itself needs no new code past Tasks 6b and 7: its grant is `reactionOnly`, verb-gated on `verb.receive`, and its part is verb-sourced.

- [ ] **Step 1: Write the failing tests** (`KeepBackTests`; a party pike holder H, Strength 1, `OffTurnOnHit = Always`, with `ChargeFixtures.KeepBackPike`; a foe mover F; rules `private static readonly RulesContext R = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity()]);`, so the OA rows have the fixture leaveZone record; the `ReceiveTests`/`OpportunityAttackTests` scenes are copied, not their rules; every pin's positive control is `A_Receive_hit_under_always_pushes_1_and_spends`):
  - `A_Receive_hit_under_always_pushes_1_and_spends`: F steps into the ring; after `AttackRolled`: `AbilityCostPaid(H, ability.item.keep_back)`, `ItemChargeSpent(H, pike, "prop.keep_back")`, then `DamageRolled`, `UnitMoved(F)`, `ForcedMoved(causer H, Squares 1)` away from H; `RoundMarked(F, VerbMoved)`; `Pools == [new PoolSpend("prop.keep_back", 1)]`.
  - `Keep_Back_raises_no_VerbFired_and_does_not_drive`: no `VerbFired` at all, H does not move (Review Focus 2).
  - `A_Keep_Back_Receive_ends_the_enter_walk_and_skips_the_shrine`: two receivers; the lower id pushes; the higher id makes no attack and keeps its reaction; F entered a shrine square → no `DecisionRequested`. Control: the same seed under `OnHitPolicy.Never` raises `DecisionRequested { Decision.Kind: ShrineBoon }` for F (`ShrineAfter` has no faction test, `Engine.cs:1115-1125`) and the higher-id receiver attacks.
  - `A_blocked_Keep_Back_spends_and_the_walk_goes_on`: a wall behind F → `ForcedMoved.Squares == 0`, spent, marked, `Assert.DoesNotContain(events, e => e is Collided)` (comment: "W 7.2 rule 4: a verb-only move never collides", W:722-730); the next receiver still strikes.
  - `A_verb_moved_mover_is_not_pushed_and_nothing_is_spent` (lead's call 11): F marked `VerbMoved` → no `AbilityCostPaid`, no `ItemChargeSpent`.
  - `A_Huge_mover_is_pushed` (lead's call 10).
  - `An_OA_hit_pushes_and_the_step_is_not_taken`: F leaves H's zone → pushed 1, no step `UnitMoved`, movement unspent, later provokers skipped.
  - `A_Short_Grip_OA_at_1_pushes`: `KeepBackShortGripPike`; `A_haft_OA_at_1_does_not` (plain `KeepBackPike` at 1: the haft is `Improvised`, verb off) — **pin: passes at HEAD**.
  - `Own_turn_pike_hits_never_offer_Keep_Back`: H's own-turn reach-2 hit and Short Grip thrust at 1 → no `Pending`, no spend (Review Focus 4).
  - `Under_never_Keep_Back_is_silent` (Q7). **pin: passes at HEAD.**
  - `The_third_hit_in_a_run_pays_nothing`: two spends, a third Receive hit → no `AbilityCostPaid`, and no refill at a second `BeginCombat`.
  - `An_untrained_or_Strained_pike_does_not_push`: theory (Strength 0 for Strained) → no spend. **pin: passes at HEAD.**
  - `The_pushed_mover_provokes_nothing` (W:1062-1065): a third hostile's zone left by the push → no OA, no Receive. **pin: passes at HEAD.**
  - `WeaponPreviewTests.A_reaction_preview_ignores_Keep_Back` (16d-2 call 27; on a local `OaCharge = ChargeFixtures.RulesWith(OaAbilities, AcEffects)`, since `OaBase` (:2202) holds no charge item): the Receive preview with `Always` equals `Never`'s; resolution with `Always` raises `ForcedMoved`.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~KeepBackTests|FullyQualifiedName~ReceiveTests|FullyQualifiedName~OpportunityAttackTests|FullyQualifiedName~WeaponPreviewTests"`. Expected: PASS (Tasks 6b-7 built Keep Back; this task is a pin set and the `StillOn` refactor). Every row is **pin: passes after Task 7**; the positive control for the negative rows is `A_Receive_hit_under_always_pushes_1_and_spends`, and that row's own control is the same seed under `OnHitPolicy.Never` (no `ForcedMoved`).
- [ ] **Step 3: Implement** `StillOn` and use it at the three guards.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Engine/Engine.cs tests/Core.Tests/KeepBackTests.cs tests/Core.Tests/WeaponPreviewTests.cs
  git commit -m "M1-16e-3: Keep Back" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 9: The Keep Back replay rows

W 21.2 (W:2259-2262); owner answer 17.

**Files:**
- Test: `tests/Core.Tests/ReactionReplayTests.cs` (new rows after :816):
  - add `private static readonly RulesContext KeepBackR = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity(), TraitCharge]);`, qualified, since a bare `RulesWith` binds to `WeaponFixtures` (`using static`, :9); the file's `R` (:45) holds no charge item;
  - `ReceiveScene` (:540) gains `string pike = Pike, RulesContext? rules = null` and arms with `Arm(rules ?? R, s, H, pike)`;
  - `Received` (:552) gains `string weapon = Pike` and matches `Weapon: var w` with `w == weapon` (it matches `Pike` today, so a Keep Back row would find no seed);
  - every Keep Back row passes `pike: ChargeFixtures.KeepBackPike, rules: KeepBackR` to `ReceiveScene`, `rules: KeepBackR` to `Seeded`, `Play` and `AssertReplays` (as the Exploit rows pass `PikeR`, :799), and `weapon: ChargeFixtures.KeepBackPike` to `Received`. The OA row arms its own scene under `KeepBackR` too.

- [ ] **Step 1: Write the tests:**
  - `A_Keep_Back_Receive_push_replays_identically` ("a Receive hit that pushes the mover"): `ReceiveScene` with `ChargeFixtures.KeepBackPike`, H's policy set by `SetOnHitPolicyCommand(H, Always)`, F steps W into the ring and is pushed, F moves on from the pushed square, then H's turn. Asserts `ForcedMoved`, the ended walk and `Pools == [new PoolSpend("prop.keep_back", 1)]`; split at every k, so the pool round-trips through `Snapshot`.
  - `A_Keep_Back_OA_and_pool_replay_across_two_fights` ("Keep Back"): an OA push cancels F's step; fight 2 is started by a command, not the fixture (`InFight` runs no `FightReady`, `ItemFixtures.cs:129-130`): H's opener `Cmd(Command(H, F2))` on F2 in reach, so `Turns.BeginCombat` → `FightReady` runs inside the replayed script; assert `Pools == [new PoolSpend("prop.keep_back", 1)]` on the state just after that entry (the rest pool survives a real refill); then the second spend, and a third hit pays nothing.
  - `An_ask_me_Receive_with_Keep_Back_replays_identically`: H's Receive `AskMe`; the k = 1 split saves the Enter frame before the push.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~ReactionReplayTests`. Expected: PASS (Tasks 6b-8 built the behaviour); each row first asserts its push, so it fails if Keep Back is off.
- [ ] **Step 3: Commit**
  ```
  git add tests/Core.Tests/ReactionReplayTests.cs
  git commit -m "M1-16e-3: Keep Back replay rows" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 10: Forestroke

Owner answer 26; lead's calls 12 and 21; Critic B1, S3 and N6; Review Focus 1.

**Files:**
- Modify: `src/Core/Abilities/WeaponAttack.cs` (`AttackPlan` :63-74; `Frame` :958-959; `Plan` :1012-1074, the Cleave reset :1022 and the constructor :1071-1073; `FrameOf` :1275-1313; `OptionOf` :1366-1368); `src/Core/Abilities/Resolution.cs` (`RecordAttackFacts` :1318-1350 and its three callers :1134, :1199, :1467).
- Create: `tests/Core.Tests/ForestrokeTests.cs`.
- Test: `tests/Core.Tests/WideCleaveTests.cs` (`Scene` :49-61, `An_OA_Wolfcleaver_cleaves_the_wielder_ring` :252-270), `tests/Core.Tests/WeaponPreviewTests.cs` (`Items` :124-128; `Preview_names_the_wielder_ring_candidate` :1891; `VerbRows` Wolfcleaver 170, :87).

**Interfaces:**
- Produces: `AttackPlan(..., AttackRole Role = AttackRole.Primary, bool Forestroke = false)`; `Frame(..., bool Lunge, bool Forestroke)`; `private static bool ForestrokeOf(RulesContext rules, GameState paid, AttackSource source, AttackRole role)`; `RecordAttackFacts(RulesContext rules, GameState s, InFlight use, UnitId target, AttackPlan plan, ImmutableArray<GameEvent>.Builder events)`, which first, when `plan.Forestroke`, calls `ItemPools.Spend(s, use.User, plan.Source.Instance!.Value, PropertyRules.ForestrokeId)` and adds the event, then runs its `HoldsTurn` guard as today.

- [ ] **Step 1: Write the failing tests** (`ForestrokeTests`, on `R = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity(), WeaponFixtures.TraitCharge])`; a Wolfcleaver hero, Strength 1, level 1, F adjacent, in a fight on its turn, unless stated; seeds through `SeedWhere`):
  - `The_first_attack_has_advantage_and_spends`: `AttackDeclared.RollMode == Advantage`; `ItemChargeSpent(H, w, "prop.forestroke")` after `AttackRolled`, on a hit and on a miss (theory over two seeds).
  - `The_second_attack_is_normal`: `WithActionsPerTurn(2)`, a second attack → `Normal`, no spend.
  - `The_opener_has_it_and_round_1_does_not`: an opener → `Advantage` and spent; the hero's round-1 attack → `Normal`.
  - `The_next_fight_refills_it`.
  - `An_OA_first_attack_spends_it` and `A_Receive_first_attack_spends_it` (`ChargeFixtures.ForestrokePike`) (answer 26; Review Focus 1).
  - `Wide_Cleave_second_attack_never_has_it`: the Cleave's `AttackDeclared` (role `Cleave`) is `Normal`; its preview line's setup mode is `Normal`.
  - `Against_disadvantage_it_folds_to_normal_and_spends`: a Shaky effect → `Normal`, spent.
  - `A_shove_spends_nothing` (a shove is no attack, 16c-2 lead's call 8). **pin: passes at HEAD.**
  - `An_improvised_blow_neither_has_nor_spends_it` (lead's call 12): `AttackMode.Improvised`. **pin: passes at HEAD**; positive control the first row.
  - `A_Dexterity_fixture_takes_Exploit`: `ForestrokeDagger`, Dexterity 3 > Strength → `ExploitApplied` on its first hit.
  - `A_swap_to_a_second_Forestroke_item_has_advantage_again` (answer 26), on `ForestrokeTests.R.WithActionsPerTurn(2)`: set A `ForestrokeDagger` attacks; swap (it pays the bonus action); set B Wolfcleaver attacks → `Advantage`.
  - `A_Forestroke_attack_resumed_from_an_OnHit_ask_keeps_its_mode` (B1): the hero also holds `WeaponFixtures.TraitCharge`; the hit suspends; Take and, on a second seed, Decline → no throw; `AttackDeclared.RollMode == Advantage`; one `ItemChargeSpent`.
  - `A_Forestroke_attack_resumed_from_a_Parry_window_keeps_its_mode` (B1): H attacks party ally A holding a longsword with Parry `AskMe` (a close roll); Take and Decline → no throw, one spend.
  - `A_pending_Forestroke_attack_round_trips`: save and load while the OnHit ask above is pending; resume equals the unsaved run; `Pools` is empty until the landing.
  - `A_suspended_Forestroke_opener_saves`: the opener above suspended on its OnHit ask round-trips (N4; no held `ItemChargeSpent`).
  - `WeaponPreviewTests`: append `ChargeFixtures.ForestrokeDagger` to `Items` after `HeavyDrivingWarhammer`. In `The_property_covers_every_kind` (:2027, the one Fact that loops `Rows()` and resolves) add `int withForestroke`, counted when `ItemPools.Declared(c.Rules, instance, PropertyRules.ForestrokeId) is not null` for the attacking instance, `t.Setup!.Value.Mode == RollMode.Advantage`, and `r.Events.OfType<AttackDeclared>().First(d => d.Source == H).RollMode == t.Setup.Value.Mode`; assert `withForestroke >= 1` in its summary assert.
  - **Seeds that move (Critic S3):**
    - `WideCleaveTests.Scene` spends Forestroke only when `weapon == Wolfcleaver` (`s = ChargeFixtures.Spend(s, H, Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Main))!.Id, PropertyRules.ForestrokeId)`), after `Arm` and before `InFight` (the fixture fight runs no refill); the plain-greataxe control and the Strained rows get no spend (the fold would accept a phantom entry). So every Wide Cleave row rolls one d20 as at HEAD; `A_Wolfcleaver_cleaves_a_hostile_adjacent_only_to_the_wielder`'s plain-greataxe control (:110-114) then shares its draws. `An_OA_Wolfcleaver_cleaves_the_wielder_ring` (:252-270) does the same after its `Arm`. Comment: "M1-16e-3: Forestroke spent so the row isolates Wide Cleave."
    - `WeaponPreviewTests.Preview_names_the_wielder_ring_candidate` keeps Forestroke live; `SeedWhere` re-picks its seed; its asserts are unchanged (the Cleave line has no Forestroke).
    - `VerbRows` Wolfcleaver seed 170 is unchanged: `withWideCleave` is preview-only (:1038-1039) and `Generate` draws nothing from the state (:205-206); its `Preview_equals_resolution` row now resolves at advantage and stays a parity row.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~ForestrokeTests|FullyQualifiedName~WideCleaveTests|FullyQualifiedName~WeaponPreviewTests"`. Expected: FAIL (no advantage, no spend).
- [ ] **Step 3: Implement** lead's call 21.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Abilities/WeaponAttack.cs src/Core/Abilities/Resolution.cs tests/Core.Tests/ForestrokeTests.cs tests/Core.Tests/WideCleaveTests.cs tests/Core.Tests/WeaponPreviewTests.cs
  git commit -m "M1-16e-3: Forestroke" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

**Checkpoint C:** the whole suite and the client build. Reviewer: Review Focus 1; lead's calls 12 and 21; that `RecordAttackFacts` spends before its guard and the Cleave plan never has Forestroke.

### Task 11: Quickdraw and `QuickdrawTypeConflict`

Owner answer 27; lead's calls 7, 22 and 23.

**Files:**
- Modify: `src/Core/Items/CombatItems.cs` (`Swap` :18-58 and its doc; `SwapCost` new); `src/Core/Items/Weapons.cs` (`QuickdrawConflictReason` beside :27); `content/naming/greyed_reasons.json` (append `{"id": "QuickdrawTypeConflict", "doc": "items"}` after `UntrainedWeapon`, the file's spacing, Critic N8); `content/strings/en.json` (`{"key": "items.greyed.QuickdrawTypeConflict", "text": "Quickdraw is off while this set holds a type-changing weapon", "field": "label"}` on the line after `items.greyed.UntrainedWeapon` :65, mirroring the registry row's place: the `items.greyed.*` strings follow `greyed_reasons.json`'s order, not ordinal order, en.json:52-65; and `prop.thunderous.text` (:187) becomes "Once per rest (twice from level 9), on a hit, push the target 2 squares, then it makes a Fortitude save or is Dazed.", matching W:1869's 1 / 1 / 2); `src/Core/Content/ContentHashes.g.cs` (regenerated).
- Create: `tests/Core.Tests/QuickdrawTests.cs`.
- Test: `tests/Core.Tests/NamingChecksTests.cs` (beside :491).

**Interfaces:**
- Produces: `internal static (int? Quickdraw, string? Suppressed) CombatItems.SwapCost(RulesContext rules, GameState s, UnitId unit)`: out of combat `(null, null)`; in combat, the destination set's Quickdraw item with `Current >= 1` (main hand first, then off hand) when `WeaponPropertyRules.Rule11([.. facts of the main item's properties, .. facts of the off item's properties])` (each `PropertyFacts.From`) is null; when it returns a problem, `(null, Weapons.QuickdrawConflictReason)`; `(null, null)` when the set holds no usable Quickdraw. `Swap`: refusal order of lead's call 22; on success `[WeaponSetsSwapped, ItemChargeSpent]` when Quickdraw pays (no `SpendBonus`), else as today. `public const string Weapons.QuickdrawConflictReason = "QuickdrawTypeConflict"`.

- [ ] **Step 1: Write the failing tests** (`QuickdrawTests`, on `RulesContext.Create(ItemFixtures.RepositoryWith([.. SignatureFixtures.Edits, .. ChargeFixtures.Edits, .. PropertyFixtures.QuickdrawConverted]), pools: AbilityFixtures.PoolTable, items: [.. ItemFixtures.All])`, so both conflict fixtures load in one context; a party hero, set A a plain longsword, set B `item.weapon.vowkeeper`, in a fight on its turn):
  - `A_swap_to_a_Quickdraw_set_is_free_and_spends`: `BonusUsed` false; events `WeaponSetsSwapped`, `ItemChargeSpent(H, v, "prop.quickdraw")`.
  - `The_second_swap_into_it_costs_the_bonus`: swap B → A (costs the bonus), next turn A → B → `BonusUsed` true, nothing spent.
  - `With_the_bonus_used_it_still_swaps`: a bonus action first, then the swap → accepted.
  - `Swapping_away_costs_the_bonus`: start on B → swap to A → `BonusUsed`.
  - `Out_of_combat_spends_nothing` (extends `SwapWeaponSetsTests.Out_of_combat_the_swap_is_free_and_takes_no_tick` :70). **pin: passes at HEAD.**
  - `A_bonus_denial_still_refuses_and_spends_nothing`: theory over Dazed (after the action, its `oneOf` denial), Stunned, and `cond.surprised` (the hero Surprised on its round-1 turn; it denies `{action, bonus}`, `content/conditions/conditions.json:121-128`) → `BonusActionDenied`, no `ItemChargeSpent`.
  - `NotYourTurn_still_refuses`. **pin: passes at HEAD.**
  - `The_hand_swap_never_uses_it`: on set B with `ChargeFixtures.QuickdrawDagger` main and a plain dagger off, `SwapHandsCommand` → `BonusUsed`, nothing spent.
  - `The_next_fight_refills_it`, including an opener fight.
  - `A_type_conflict_set_costs_the_bonus_and_reports_QuickdrawTypeConflict`: theory over the set fixture (`QuickdrawDagger` main, `ConvertedDagger` off) and the single-item fixture (`PropertyFixtures.QuickdrawConverted`, `item.weapon.test_quick`) → `BonusUsed`, nothing spent, `SwapCost(...).Suppressed == "QuickdrawTypeConflict"`.
  - `Main_hand_Quickdraw_pays_first`: two `QuickdrawDagger`s in set B → the main hand's instance is spent.
  - `The_fold_equals_the_state` (as `HandSwapTests.cs:210`).
  - `NamingChecksTests.Quickdraw_type_conflict_has_a_greyed_row_and_string`: the row exists with doc `items`, the string `items.greyed.QuickdrawTypeConflict` exists with field `label`, and `Enum.TryParse<CommandError>("QuickdrawTypeConflict", out _)` is false.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~QuickdrawTests|FullyQualifiedName~SwapWeaponSetsTests|FullyQualifiedName~NamingChecksTests"`. Expected: FAIL.
- [ ] **Step 3: Implement**; run `content-hashes` and `stream-handles`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**
  ```
  git add src/Core/Items/CombatItems.cs src/Core/Items/Weapons.cs content/naming/greyed_reasons.json content/strings/en.json src/Core/Content/ContentHashes.g.cs tests/Core.Tests/QuickdrawTests.cs tests/Core.Tests/NamingChecksTests.cs
  git commit -m "M1-16e-3: Quickdraw and QuickdrawTypeConflict" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 12: The `Opens` close pins

Lead's call 24; RM:1625-1626; RMR:1350.

**Files:**
- Test: `tests/Core.Tests/ForcedResolveTests.cs` (after :290).

- [ ] **Step 1: Write the tests** (out of combat, on their own `ChargeFixtures.Rules()`, since the file's `R` is `DenialFixtures.Create` (:68) and holds no charge item; a party hero H holding `act.attack` with `ChargeFixtures.ThunderousWarhammer` armed (`Arm`), `Assert.False(Weapons.IsStrained(...))`; ally A adjacent east of H, a foe F behind A on the push line; `Engine.Apply` is the opener path, a `UseAbilityCommand` out of combat):
  - `An_out_of_combat_Thunderous_attack_on_an_ally_is_NotInCombat`: `AbilityUse.Opens(...)` is false; `Engine.Apply` refuses `NotInCombat`. **pin: passes without Task 12 code changes** (the reason the carry closes).
  - `The_same_attack_on_a_foe_opens_by_its_target`: a second foe G adjacent to H off A's line (diagonally, in the warhammer's reach 1; F is 2 squares away and would be `OutOfRange` first, `AbilityUse.cs:444-455`); G is the only target: `Opens` is true and `Engine.Apply` raises `CombatStarted`. **pin: passes without Task 12 code changes**; it is the positive control of the row above.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~ForcedResolveTests`. Expected: PASS.
- [ ] **Step 3: Commit**
  ```
  git add tests/Core.Tests/ForcedResolveTests.cs
  git commit -m "M1-16e-3: Opens close pins" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

### Task 13: Owner notes, roadmap, spec notes and the client check

Owner answers 26-29; lead's calls 3, 5, 26 and 27; Critic S1, N1, N3.

**Files:**
- Modify:
  - `docs/roadmap/README.md` (a new "### M1-16e-3 notes for owners" after the 16e-2 notes, before "## All steps in order" :1935; pointers at :1688 and :1745-1746; "Next step to start" :1974);
  - `docs/roadmap/m1-vertical-slice.md` (the lines in Step 2);
  - `docs/superpowers/specs/2026-11-16-items-inventory-design.md`, `docs/superpowers/specs/2026-11-17-weapons-design.md`, `docs/superpowers/specs/2026-11-17-armour-design.md` (Step 3);
  - `content/README.md` (:9, :14, :23).
- No client change beyond Task 4's case.

- [ ] **Step 1: README "M1-16e-3 notes for owners"**, mirroring the 16e-2 section (:1790-1934):
  - **What it is:** the plan link; rules 19 → 20 and save 18 → 19 in Task 1; one PR (answer 29).
  - **Owner answers 26-29,** one paragraph each, and the earlier answers that bind. The answer-26 paragraph adds lead's call 12's sentence: "This is a reading of owner answer 26, not a new rule: a blow that uses the item as an improvised weapon is not an attack made with it as the weapon its properties describe. Cost if wrong: drop the kind test in `ForestrokeOf` (one line) and the `An_improvised_blow_neither_has_nor_spends_it` pin."
  - **Lead's calls 1-28,** one line each, with the declined alternatives of calls 1 (the 18.1 map now), 3 (ITEMS 12.3 `pools[]` per item record), 5 (`ItemRecharged{fight}`), 8 (item abilities first or last), 11 (always spend), 15 (`ConditionEntry.Verb`; reusing `Decide`/`Saved`) and 23 (a `CommandError`).
  - **FYIs** (the list above).
  - **Behaviour changes:** Thudding Greatclub asks Thunderous on its owner's turn; Wolfcleaver's first attack each fight has advantage; Doorwarden's Pike, Vowkeeper and Corridor Crossbow swap in free once a fight; Keep Back acts on fixtures. No notable is reachable in play until M1-33.
  - **Versions and evidence:** rules 20; save 19; `PropertyDefinition` canonical 20 fields; `ItemRecord` 9 fields; content hashes regenerated for `items/properties.json`, `abilities/abilities.json`, `naming/greyed_reasons.json` and `strings/en.json` (with `prop.thunderous.text` now naming its b3 uses); the counters and gap rows (`withForestroke`, `Only_greatclub_cases_suspend_on_OnHit`, `A_taken_Thunderous_differs_from_the_preview`, `A_reaction_preview_ignores_Keep_Back`); the client's new `ItemChargeSpent` case.
  - **Carries:** "each is listed in its step in m1-vertical-slice.md (M1-16e-4, M1-17, M1-18, M1-20, M1-22, M1-23, M1-25, M1-33; M2)."
  - At :1688 and :1745-1746 append "(M1-16e-3, owner answer 28: the pool declaration is on the property record; spent counts are on the item)". Leave :1897 (lead's call 27).
  - At :1004 replace "the set-level rule (`QuickdrawTypeConflict`) is M1-16e-3's" with "the set-level rule (`QuickdrawTypeConflict`) is built in M1-16e-3 as a warning id (`Weapons.QuickdrawConflictReason`, `QuickdrawTests.A_type_conflict_set_costs_the_bonus_and_reports_QuickdrawTypeConflict`); Spiked Boss joins it in M1-17".
  - **Open (to be asked separately; not 16e-3's):** the two 16c-2 questions, as in the 16e-2 notes (README:1928-1930).
  - **Next step to start:** "M1-16e-4 (movement grants), once M1-16e-3 is merged" (:1974).
- [ ] **Step 2: Roadmap** (RM). Grep every test name against `tests/Core.Tests` before writing it.
  - The 16e-3 bullet (:1580-1598): **built**, the plan link, rules 20, save 19; the open calls answered (lead's calls 9, 11 and 8; answers 26 and 27).
  - Carries marked **built in M1-16e-3**, each naming one test: :1609-1611 and :1612-1616 (`ThunderousTests.Thunderous_and_Push_sum_to_3`, `KeepBackTests.A_Receive_hit_under_always_pushes_1_and_spends`); :1618-1620 (`OnHitRecordTests.An_onHit_save_resolve_loads`); :1625-1626 (`ForcedResolveTests.An_out_of_combat_Thunderous_attack_on_an_ally_is_NotInCombat`, `StepTenTests.The_push_part_index_is_returned_not_assumed_last`); :1642 and :1664 (`ThunderousTests.Thunderous_and_Push_sum_to_3`); :1646-1647 and :1663 (`ThunderousTests.Thunderous_is_skipped_whole_on_a_reaction`); :1651-1654 (`ReactionReplayTests.A_Keep_Back_Receive_push_replays_identically`, `KeepBackTests.A_Keep_Back_Receive_ends_the_enter_walk_and_skips_the_shrine`). Also: :909, :1349-1350 and :1494-1497 → built in M1-16e-3 (`ReactionReplayTests.A_Keep_Back_Receive_push_replays_identically`); :931-933 → Thunderous and Keep Back built in M1-16e-3 (`ThunderousTests.Thunderous_and_Push_sum_to_3`, `KeepBackTests.A_Receive_hit_under_always_pushes_1_and_spends`); :1257-1258 → "the Thunderous case: **built in M1-16e-3** (`ThunderousTests.Thunderous_and_Push_sum_to_3`, `.Thunderous_into_a_wall_collides`, `.A_verb_moved_target_is_still_pushed_2`)"; :1697-1703 → replace "Thunderous and Keep Back in M1-16e-3" with "Thunderous and Keep Back built in M1-16e-3 (`ThunderousTests.Thunderous_and_Push_sum_to_3`, `ReactionReplayTests.A_Keep_Back_Receive_push_replays_identically`)", and leave the box unticked until Kiter's Step (M1-16e-4).
  - At :919-920 add "(**built**)" after "M1-16e-3 item pools and charge properties", as M1-16e-2's entry is marked (commit d8fbb08).
  - Carries out, appended to each step's list: M1-16e-4 (Kiter's Step reads `Engine.StillOn`; Lunging's and Kiter's Step's pools); M1-17: at :1746 append "(M1-16e-3: Forestroke is spent in `RecordAttackFacts` even when the roll folds or already has advantage; the cap must skip the spend when it suppresses Forestroke)"; leave :1753-1754 as is; add one line, "Carried from M1-16e-3: reconcile armour 16.3 `fightUses` (per unit) with per-item weapon pools (lead's call 26)"; M1-18 (refill item `rest` pools at a rest, :1801-1802 kept); M1-20 (`ifKills` never takes Keep Back, which deals no damage); M1-22: at :2068-2069 append "(built: `ItemPools`, M1-16e-3)"; M1-23 (monsters spending item charges, the party-only rule, lead's call 12); M1-25 (the "will spend charge X" line; a Take-path preview for Thunderous, which also moves the target 2 more squares than the preview's Push line, landing and anchors show (fixture-only in M1); the `QuickdrawTypeConflict` button string through `SwapCost`; an optional Quickdraw opt-in); M1-33 (no item carries Keep Back); M2 (unify the stack `Spent` into the 18.1 map; wands' `spent = max − rolled`; pools for rolled lines; "limited" widened to item pools for a hard-condition charge; M2's rider gate lets a reserving save through).
- [ ] **Step 3: Spec notes** (in-text, with a bold provenance marker):
  - ITEMS 12.3 (:1345): leave the item-record vocabulary as it is and append "**(M1-16e-3, owner answer 28):** a weapon property's pool is declared on its property record (`pool {refill: fight | rest, uses}`, `bands.bN.uses`, `grants {ability, reactionOnly}`) and spent on the instance, keyed by property id; this `pools[]` row stays for stacks and M2 wands." The same pointer at 12.4 (:1356).
  - ITEMS 12.8 (after :1538): "A property's `fight` pool refills at combat start, in `Turns.FightReady`, on every instance **(M1-16e-3)**."
  - ITEMS 18.3 (:2016 onward): add `ItemChargeSpent {unit, item, pool}` (one use of an item property pool; Critic N3).
  - ITEMS rule 4 (:2116-2121): "Weapon properties: `fight` only on minor properties, `rest` on charge properties **(M1-16e-3)**."
  - W 20.3 (:2140): "Pool spends are ITEMS 18.1 `spent`, on the instance **(M1-16e-3)**."
  - W:1847 Quickdraw: "**(M1-16e-3, owner answer 27)** automatic: the first in-combat swap into this set is free (no bonus action) and spends it; bonus-action denials still refuse; the hand swap never uses it."
  - W:1848 Forestroke: "**(M1-16e-3, owner answer 26)** the first attack made with this item each fight, the opener, OA and Receive included; per item; never on a Cleave second attack or an improvised blow."
  - W:1869 Thunderous: "**(M1-16e-3)** skipped whole on a reaction (owner answer 20); not verb-sourced; no size limit (lead's call 10); a taken charge reserves step 9's slot."
  - W:1897 Keep Back: "**(M1-16e-3)** an off-turn `onHit` charge under the holder's policy (Q7); verb-sourced; no size limit (lead's call 10)."
  - W:1835: "**(M1-16e-3)** `QuickdrawTypeConflict` is a warning id (`Weapons.QuickdrawConflictReason`), not a refusal: the swap costs the bonus action and spends nothing."
  - Armour 16.3 (:1503): "Weapon property pools are per item (M1-16e-3); M1-17 reconciles `fightUses` with them."
- [ ] **Step 4: content/README.** CR:9 names `ability.item.*` records (`onHit`, granted by a property). CR:14 adds `pool`, `grants` and band `uses` with their refusals and readers (`ItemPools`). CR:23's registry gains `QuickdrawTypeConflict` as a warning row. Confirm `content/README.md` is not in the hash manifest (`content-hashes` leaves `git diff` clean).
- [ ] **Step 5: Client check.**
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings; `GameController.cs` has the `ItemChargeSpent` case.
  - `grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts` finds nothing (exit 1).
  - **Godot hand-check (the controller does this):** open `dungeon-ttrpg/` in Godot 4.7.2 mono; run the main scene; walk the hero with a click, attack a foe if one is in reach, end a turn, save and load. Expected: no errors in the Output panel and no "No display for event" warning.
- [ ] **Step 6: Run the done-when set.** Expected: all as stated below.
- [ ] **Step 7: Commit**
  ```
  git add docs/roadmap/README.md docs/roadmap/m1-vertical-slice.md docs/superpowers/specs/2026-11-16-items-inventory-design.md docs/superpowers/specs/2026-11-17-weapons-design.md docs/superpowers/specs/2026-11-17-armour-design.md content/README.md
  git commit -m "M1-16e-3: owner notes, roadmap, carries" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
  ```

**Checkpoint D (final):** the whole suite, the client build, the analyzer smoke, the content hashes, the display-layer grep and `git diff --exit-code`. Reviewer: all of Review Focus.

## Self-review

- **Scope coverage:** item pools and save 19 (Task 1); `onHit` save and push (2); descriptors and records (3); `ItemPools`, the event and the refill (4); step-10 index (5); the frame check and harness (6a); the charge walk (6b); Thunderous (7); Keep Back (8) and its replay rows (9); Forestroke (10); Quickdraw (11); the `Opens` pins (12); docs (13).
- **Critic findings folded in:** B1 (lead's call 21, Review Focus 1, Task 10's resume and round-trip rows); B2 (Task 2's `Refusals` rework); B3 (Task 1's ordered pin list); S1 (owner answer 28, lead's call 3, Task 13's 12.3/12.4 notes); S2 (Task 6a's harness at all three callers, Task 6b's suspend pin); S3 (Task 10's seed handling); S4 (lead's call 20 and its refusal text); S5 and S6/S7 (answers 26 and 27; lead's calls 21 and 22); S8 (lead's call 15, Task 2's load refusal, `A_taken_Thunderous_applies_Dazed_once`); S9 (Task 6b's fixture effects-only grant); S10 (lead's call 13 reworded); S11 (lead's call 10); S12 (Task 3's band default and `Bands_without_rangeUp_are_refused`; Task 1's layout and DTO order); N1 (lead's call 26); N2 and N4 (lead's call 6; `ItemChargeSpent_raises_no_rule_event`, `A_suspended_Forestroke_opener_saves`); N3 (Task 13's 18.3 note); N5 (lead's call 18's load refusal); N6 (lead's call 12: improvised off); N7 (Corrections); N8 (Task 11's row spacing); N9 (Global Constraints and `Thunderous_is_skipped_whole_on_a_reaction`); N10 moot (one PR).
- **Type consistency:** `ItemInstance.Pools`, `ItemChargeSpent`, `ItemPools.{Declared, Max, Spent, Current, CheckSpend, Spend, Refilled, Grants, GrantingProperty}`, `PropertyPool`, `PropertyGrant`, `PropertyBand.Uses`, `PropertyRules.ForestrokeId`, `StepTen` (with `ChargeParts`), `StepTenOf`, `PushContributes(StepTen, ForcedPlan?)`, `ChargeVoid`, `PayCharge`, `GrantorOf`, `ChargeSave`, `ToppleSave(..., reserved)`, `AttackPlan.Forestroke`, `Engine.StillOn`, `CombatItems.SwapCost`, `Weapons.QuickdrawConflictReason` and `ChargeFixtures.{ThunderousWarhammer, HeavyThunderousWarhammer, KeepBackPike, KeepBackShortGripPike, ForestrokeDagger, ForestrokePike, QuickdrawDagger, ConvertedDagger, MarkProperty, MarkAbility, MarkDagger, MarkHandaxe, Edits, Rules, RulesWith, Spend}`, `OnHitRecordTests.CreateWithCondition` and `ReactionReplayTests.KeepBackR` are named the same everywhere.


## Critique disposition

The plan critique (`m116e3/critique.md`: 14 blocking, 26 should-fix, 22 notes) is folded in whole; where a verifier refined a fix, the refined fix is used.
- **Blocking:** `GetHashCode() => Id` (save-records/F1; table, Task 1, call 25); `FindCondition` refusal with `CreateWithCondition` on `ConditionFixtures` (F2, exec/B3, using the verifier's fixture, since every condition record needs an effect definition); push-of-4 at `forcedMovement[0].squares`, red at HEAD (F3, exec/B4); `CheckRunState` test callers (onhit/F1, exec/B1); the `OnHitFrameTests` row (onhit/F2, exec/B2); `MarkHandaxe` for the Cleave row (exec/B5); `KeepBackR`, `ReceiveScene` rules and `Received` weapon (T9-1, spec/F1, exec/B6); Task 12's adjacent foe G and its rules (T12-1).
- **Should-fix:** all applied: ability record lines (F4); `PayCharge` returns pools (F3); `GrantingProperty` (F4); `StepTen.ChargeParts` (F5); `StepTenTests` own scene (F6); one-`SaveRolled` ordering (F7); pin marks and a non-vacuous Cleave row (F8); KeepBack, Thunderous, VerbPipelineOrder and preview rules named (exec/S1, spec/F1); en.json placement (T11-1, exec/S3); `Rule11` is null (T11-2); one rules context for both conflict fixtures (T11-3); Task 8 as a pin set (T8-1); call 12's reading of answer 26 (spec/F2); carries de-duplicated (spec/F3); RM :919-920 (spec/F4); named carry tests (spec/F5); README :1004 (spec/F6); exact W texts (spec/F7); Done-when 6 (exec/S4); fight 2 by an opener (T9-2, exec/S5's first option); Task 6 split into 6a and 6b (exec/S6).
- **Notes:** all taken. Two choices between alternatives: the `OnHitFrameTests` row clears `Weapon` (onhit/F2) rather than naming item 99 (exec/B2), which pairs with onhit/F11's "names no weapon" text; and the Thunderous string is fixed in Task 11 (spec/F11's first option) rather than carried.

## Done when

1. `dotnet test Dungeon.sln` is all green, with no test deleted (two theory rows replaced and one test renamed, Tasks 1 and 2).
2. `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings.
3. `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj` reports `error DUN001`.
4. `dotnet run --project src/Sim -- content-hashes` and `dotnet run --project src/Sim -- stream-handles`, then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'` is clean.
5. `grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts` finds nothing.
6. `RulesVersion.Current == 20`; `Snapshot.CurrentVersion == 19`; the only `"version\":18` literals in `tests/` are `PersistenceTests.Older_versions_are_a_version_error`'s new row and `TurnIdTests.A_version_18_save_is_refused`.
7. RM marks 16e-3 built with its carries; the README "M1-16e-3 notes for owners" lists answers 26-29, lead's calls 1-28, the FYIs and the Carries line; "Next step to start" names M1-16e-4.
8. The Godot hand-check passes (no errors, no "No display for event" warning).
