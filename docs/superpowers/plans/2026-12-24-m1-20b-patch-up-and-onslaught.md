# M1-20b Patch Up and Onslaught Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a Vanguard can use two of its class abilities. Patch Up is a bonus action that heals its Recovery, once a rest. Onslaught gives one more action on its own turn, once a camp, and shares a turn with no other camp spend (roadmap box 4).

**Architecture:** both are ordinary abilities used through `UseAbilityCommand`; there is no new command and no new event. The `heal` block of an ability record, which M1-20a-1 loads, is paid out in `Resolution` through `Healing.Gain`, so cures and clamping are those of a potion. Onslaught is a new `ActionHook` that sets one new field of the turn budget, `TurnBudget.ExtraActions`; `Turns.ActionsPerTurn`, which every reader of the action count already asks, adds it to the seam. The camp rule needs no code: `CampSpent` exists, and the loader and the rules context make an `onslaught` record a camp spend by construction. The two abilities join the class's `grants` only after both parts act.

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), xUnit (`tests/Core.Tests`), JSON content, a Godot 4 C# client (`dungeon-ttrpg/`, not touched).

**Base:** branch `m1-20b-patch-up-onslaught`, HEAD `b69740e`. Rules 37 → **38**, save 25 → **26**, `GenVersion` stays 1. Core.Tests 9,296 → **9,362**; Analyzers.Tests 308, unchanged.

**Split of M1-20, seven PRs:** 20a-1: the records (merged). 20a-2: the checks, boxes 1 and 2 (merged). **20b (this plan, 6 tasks): Patch Up and Onslaught. It ticks Done-when box 4.** 20c: Bar the Way (boxes 5 and 6). 20d: Press and Hew. 20e: Empower. 20f: Momentum and the close (box 3).

**Prototype:** Tasks 1 to 5 were built in order in a scratch clone of `b69740e`, one commit a task, with the generators, the solution build and Core.Tests after each. Every signature, text, fixture and test below comes from those commits. The rest of the verification set (Analyzers.Tests, the client build, the smoke project, the `grep`, `name-list`) ran after Task 5. Mutation counts were taken at each task's own commit. Task 6 was not run: it changes documents.

**Spec** (under `docs/superpowers/specs/` unless said otherwise):

| Short | File | Sections |
|---|---|---|
| VG | `2026-11-18-vanguard-class-design.md` | 7.2, 7.3, 7.13, 11, 12, 18.1 |
| AB | `2026-11-16-ability-resource-model-design.md` | 6.2, 6.4, 6.6, 6.8 |
| DH | `2026-11-17-death-healing-design.md` | 8, 12.1, 20.4, 21.2 |
| WR | `2026-12-09-m1-16b-rulings-design.md` | WA-38, ruling 8 of the Loading list |
| RM, RMR | `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/README.md` | M1-20; the M1-20a-1 and M1-20a-2 notes |

## Global Constraints

- **Analyzers DUN001-DUN012 and warnings are errors** in `src/Core`: no `float`/`double`/`decimal`, no `System.Random`, no `Dictionary` or `HashSet`, no `GetHashCode`, no signed `/` (`IntMath.FloorDiv`), ordinal string compares and sorts only, `checked` arithmetic, no `#pragma`. Every public member has an XML doc comment.
- **Versions:** `RulesVersion.Current` 38 and `Snapshot.CurrentVersion` 26, both moved once, in Task 1. No later task moves either.
- **A record joins `grants` only in the commit that makes it act.** Tasks 2 and 3 build what acts; Task 4 grants. Press, Hew and Empower stay ungranted.
- **Append only:** `ActionHook.Onslaught` and `HealSource.Ability` are last in their enums, `ExtraActions` and `Heal` last in their records, `extraActions` is field 16 of the saved budget and of its digest record.
- **Every HP gain goes through `Healing.Gain`.** Nothing else may write a unit's HP upward.
- **The preview reads what the resolution does:** one method, `Resolution.Heal`, serves both, so they agree in a fight. Out of combat see plan call 13.
- **Texts in the tasks are exact.**
- **Diffs** have no context lines: each hunk gives the old lines, then the new. `===` names the file. Line numbers are those before the task; find each hunk by its old text.
- **Generated files are never edited by hand:** `src/Core/Content/ContentHashes.g.cs`, `src/Core/Random/StreamHandles.g.cs`, `content/naming/*.json`.
- **Never touch `dungeon-ttrpg/`,** above all `dungeon-ttrpg/addons/godot_ai`, which holds the user's uncommitted changes. Stage explicit paths only; never `git add -A`, `git add .` or `git commit -a`; never stash or restore.
- No document may say that the owner approved a point of this plan.
- Every commit message ends with `Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>`.

### The verification set

Every task ends with this, from the repository root. The expected Core.Tests count is given in the task.

```bash
dotnet run --project src/Sim -- content-hashes      # "Wrote ContentHashes.g.cs: ..."
dotnet run --project src/Sim -- stream-handles      # "Wrote StreamHandles.g.cs from 42 stream rows."
dotnet build Dungeon.sln                            # 0 Warning(s), 0 Error(s)
dotnet test tests/Core.Tests --no-build             # Failed: 0, Passed: <the task's count>
dotnet test tests/Analyzers.Tests --no-build        # Failed: 0, Passed: 308
grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts   # no output, exit code 1
dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental   # 0 Warning(s), 0 Error(s)
dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj             # must FAIL with "error DUN001"
```

After the commit, run the two generators again, then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'`: exit code 0.

| After task | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|
| Core.Tests | 9,306 | 9,330 | 9,351 | 9,353 | 9,362 | 9,362 |
| manifest hash begins | `47c07ed5` | `47c07ed5` | `47c07ed5` | `b6fa098d` | `b6fa098d` | - |

The display hash stays `4afe60d4…` and the generation hash `364abe53…` in every task, and `StreamHandles.g.cs` never moves, since no player-facing text changes and nothing draws. The manifest hash moves in Task 4 alone, so `ContentHashes.g.cs` belongs in that commit only. A prefix that differs from the table means that a byte of the content differs from the prototype: find out which before going on. `dotnet run --project src/Sim -- name-list` after Task 4 says "Wrote 2897 entries and 344 retired names", with no diff.

A **mutation check** makes one change to the code, sees tests fail, and undoes it. The failure counts are over all of Core.Tests at that task's commit and may differ by one or two on other code; the named test must be among the failures. A mutation that fails no test is reported, not dropped.

## Review Focus

Eight ways this PR could be wrong while the ordinary tests still pass. Each has its own guard, in the task that owns it.

| # | Failure | Test | Task |
|---|---|---|---|
| 1 | The extra action is lost, or doubled, by a save in the middle of the turn | `VanguardKitTests.The_kit_continues_identically_after_a_save_at_every_command`; `ExtraActionsBudgetTests.An_extra_action_round_trips_and_reaches_the_digest` | 1, 5 |
| 2 | The extra action outlives its turn or its fight | `ExtraActionsBudgetTests.The_holders_next_turn_starts_without_it`, `A_fight_end_clears_it`, `An_extra_action_outside_combat_is_refused` | 1 |
| 3 | A later record uses the hook without being a camp spend, so box 4 stops holding | `OnslaughtHookTests.A_broken_onslaught_record_is_refused` | 2 |
| 4 | Onslaught is paid for nothing: the action it gives is denied already. (A Dazed hero can still lose it afterwards: plan call 7) | `OnslaughtHookTests.A_denied_action_greys_it`; the pin `VanguardKitTests.A_Dazed_hero_that_then_uses_Patch_Up_loses_Onslaughts_action` | 2, 5 |
| 5 | Some reader still counts one action | `OnslaughtHookTests.A_second_action_is_usable_after_it`, `The_action_bar_lights_again`, `It_gives_an_action_to_the_turn_an_opener_paid_for`; the older tests of `WithActionsPerTurn(2)`, which read the same method | 2 |
| 6 | The heal counts the Medicine bonus, or a potion and an ability round differently | `PatchUpTests.Patch_Up_heals_exactly_Recovery_for_a_bonus_action_and_one_use`, `The_amount_is_permille_of_Recovery_rounded_down_and_at_least_1` | 3 |
| 7 | A gear grant that heals is used and paid, and heals nothing | `PatchUpTests.A_gear_grants_heal_acts_and_is_paid_by_the_item` | 3 |
| 8 | A class ability is granted that does not act yet | `ClassLinkTests.The_class_grants_the_linked_abilities_that_act` | 4 |

## Plan calls

Every call here is **decided by the lead under delegation** (the standing delegation of 2026-12-24). The owner has ruled on none of them, and each can still be changed.

1. **Both grants land in one commit, after both parts act.** The roadmap's rule is kept, since nothing granted is without effect. The grants row, Onslaught's feature and the ability indexes are repeated by many tests; one commit edits them once.
2. **Rules 38 and save 26.** Rules: a started Vanguard can do two things it could not. Save: the turn budget gains a stored field. It cannot be derived: the spent pool says that Onslaught was used since the last camp, not that it was used this turn, and `CampSpent` does not say on what. M1 has no migration, so a version 25 save or command log is refused as every older one is. For a log the save version is the only guard, since a log holds no rules version.
3. **`Turns.ActionsPerTurn` is min(2, seam + `ExtraActions`).** The test seam `WithActionsPerTurn` stays as the base count. `TurnBudget.MaxActionsPerTurn` (2) stays the cap, so under the seam's 2 Onslaught adds nothing.
4. **`ExtraActions` is 0 or 1; 0 outside combat; never part of an opener's charge.** A state that breaks one of these is refused at load. "Actions used is not above the count" is not checked at load: the count needs the rules, which the state's own validation does not have.
5. **The hook makes itself a camp spend.** The loader refuses an `onslaught` record without a self target, with a cost other than `none`, without `combatOnly` or without a pool; the rules context refuses one whose pool is not a camp pool. The cost is held because the denial is asked for an action (call 7): a bonus cost would never have its own denial asked. AB 6.4's one camp spend a turn then holds for every unit pool tagged `camp` (Arts, slots, Stand Fast). Today the Vanguard has one camp pool, so box 4 is tested with a fixture ability beside the real record. **Three limits, none reachable in M1:** (a) a scroll read and a wand charge are camp spends (AB 6.4) that do not pass `Pools.Spend`, so M2-03 makes them read and set `CampSpent`; (b) a camp spend made as an opener falls before round 1, so its flag is clear on the striker's round-1 turn (M1-10 rulings record 5, step 9), though its action is charged to that turn, and Onslaught may follow it: pinned, and decided by M2-03 and M2-04; (c) the rule reads the pool's record, not a refill tag that an offer has changed (AB 6.2), so M2-04 keeps `timescale:surge` excluded.
6. **Onslaught is refused outside combat, `NotInCombat`.** VG 7.3 says "own turn", and a tick has no turn. A pool that returns only at a camp would be lost for nothing.
7. **It is refused as an action would be, `ActionDenied`,** though it costs no turn part (VG 7.3, "Denial"). Dazed takes the action or the bonus action, so a Dazed unit whose bonus action is unused may still use it (VG 7.3: "a Dazed that took your action"). Two things follow, and each is pinned by a test: it then takes two actions that turn and no bonus action; or, if it then takes a bonus action instead (Patch Up, say), every action is denied and Onslaught's is lost. Onslaught may be used before the turn's first action as well as after it, and leaves an open Attack action open: VG 7.3 asks only that no ability is resolving. It also works on a turn whose action an opener has paid.
8. **No new event, and no change in the client.** `AbilityUsed` and `AbilityCostPaid` say that Onslaught was used and what it cost; the count is in the state (`TurnBudget.ExtraActions`). `Turns.ActionsPerTurn` stays internal, since no spec line of this PR needs it public: the client has no public read of the count yet, and M1-25 adds one. `HealApplied` is handled by the demo already. `EventCoverageTests` does not change. The buttons are M1-25's.
9. **An ability that heals is refused at full HP, `FullHealth`,** as a potion is, so that no one pays for nothing. It is the last reason of the action-bar stage: after the turn, the denial, the cost and the pool. The reasons of the target stage (`InvalidTarget`, `NotInCombat`, `Untrained` and the rest) come after it. Two things follow, and each is pinned: a `combatOnly` ability that heals answers `FullHealth` outside combat at full HP, and `NotInCombat` only when hurt; and the whole use is refused, also of an ability that does more than heal, such as a Raise that heals. No shipped record meets either. Outside combat it reads the stored HP, before the tick's own damage. A Bleeding unit at full HP is refused too: Patch Up cures Bleeding only by healing. Grim Resolve (M1-21) makes Patch Up end conditions of itself and must reread this.
10. **The heal's source is `HealSource.Ability`, one member for every ability that heals. This departs from what was carried here:** the carries of M1-18a asked for "Patch Up's own `HealSource` member", and the M1-20 research named it `PatchUp`. The reason: a gear grant's heal now acts through the same path (call 11), and so will the other classes' rest tools; a member named for Patch Up would be wrong for them. The source is raised in an event and never stored, so the choice can be changed without a save bump. **A client that wants to tell Patch Up apart** reads `AbilityUsed.AbilityId` (`ability.vanguard.patch_up`), the event raised for the same user earlier in the same command; the test of the heal pins that order.
11. **A gear grant's heal acts now.** The refusal in `PropertiesKind.NeedGrant` named this PR, and the same code pays it. No shipped property grants one. A gear grant with a heal and nothing else is a grant that acts.
12. **The heal comes before the use's own effects and hook,** so a cure never ends what the same use applies. No shipped record has both.
13. **The preview says what the heal gives:** `AbilityPreview.Heal`, a new record with the amount, the HP gained, the overheal, the HP after and the cures, null for a use that is refused. It is built from the resolution's own events. Out of combat the numbers come before the tick's own damage (Bleeding's, say), as a potion's preview does (`Drinking.Preview`); the use then leaves less HP. A test pins both numbers.
14. **The Medicine bonus is not counted** (DH 8, VG 7.2). The share of Recovery is one method, `Healing.RecoveryShare`, which the potion uses too: rounded down, at least 1.
15. **Two actions in one turn are now reachable in play.** The rules that count actions (Loading a weapon once an action, the off-hand attack and Nick once a turn, Exploit once a turn, one Attack action open at a time) were built for it in M1-16b and tested through the seam. They read `Turns.ActionsPerTurn`, so this PR adds no rule to them, and no test of Loading or the off-hand attack with Onslaught itself: the seam's tests read the same method.
    **As built (final review):** the off-hand attack and Nick were built in M1-16c-2, not M1-16b. The refusal `LoadingSpent` stays fixture-only in M1, since it needs two attacks in one action; Onslaught's second action shoots again. Task 6's text for ruling 8 of WR said otherwise and is corrected there.

## Carries out

Each goes into its step's section in Task 6.

- **To M1-20c:** a Dash as Onslaught's action after a Bar the Way stop is movement granted after the stop, so it counts (VG 7.4). A test there uses Onslaught for it. The save version is 26 before that PR.
- **To M1-20d and M1-20e:** beside the constant `Grants` of `ClassCheckTests`, the grants of Press, Hew and Empower edit `ClassLinkTests.The_class_grants_the_linked_abilities_that_act`, `A_linked_ability_may_be_granted_at_its_level` (its rows, and the helper `Granting`, which assumes that the two granted ids stand first and together), `A_class_ability_without_a_link_is_not_granted` and `An_onHit_ability_without_an_option_is_not_granted` (indexes); `ClassRecordTests.The_Vanguard_grants_its_two_abilities_every_universal_action_and_the_opportunity_attack` and `Grant_refusals` (indexes, and the row that puts `ability.item.raise` before Onslaught); `HeroCreationTests.A_created_Vanguard_holds_exactly_its_class_grants`; `ClassesTests.GrantsThrough_merges_the_rows_up_to_the_level_in_ordinal_order` (`Abilities[..15]`); and the index in `ClassCheckTests.Another_classs_link_does_not_count`. `ability.vanguard.empower` and `.hew` sort before `.onslaught`, so the row no longer begins with Onslaught. `CreatedHeroTests.Every_granted_action_is_usable_or_greyed_by_name` and `Every_granted_action_out_of_combat` have a row for each granted ability, and nothing enforces it: add the rows. `ClassLinkTests.A_started_Vanguard_cannot_use_a_Technique_yet` replaces `A_started_Vanguard_cannot_use_a_class_ability_yet`: once a Technique is granted, `UseAbility` refuses it as `OnHitOnly`, no longer as `UnknownAbility`.
- **To M1-21:** Grim Resolve (Patch Up also ends one of Frightened, Dazed or Bleeding, and the hero stands from Prone; VG 7.6) must reread the refusal at full HP, or Patch Up cannot be used for the cure or the stand alone. The refusal holds for any ability with a `heal` block, also beside a hook or effects.
- **To M1-25:** the buttons of Patch Up and Onslaught, greyed with `FullHealth`, `ActionDenied`, `CampSpendUsed` or `NoUsesLeft` from `AbilityUse.CheckUsable`. Onslaught's `NotInCombat` comes from `AbilityUse.CheckTarget` (or `Preview`) with a `SelfTarget`: out of combat `CheckUsable` gives `None` for a `combatOnly` ability, so the bar asks both for a self ability. The label of `FullHealth` is `items.greyed.FullHealth` and those of the others are `ab.greyed.*`: read the `doc` in `naming/greyed_reasons.json`. The heal line comes from `AbilityPreview.Heal`; out of combat its numbers are before the tick's own damage. The action pip that Onslaught lights again needs a public query, which this step adds: `Turns.ActionsPerTurn` is internal, and the client does not redo its sum. Off its own turn a unit's `ExtraActions` is still last turn's, until its next turn starts. A Dazed hero that takes a bonus action after Onslaught loses the extra action: the button says so, or the bonus action is greyed. To tell Patch Up's heal from another's, read `AbilityUsed.AbilityId`, since `HealApplied.Source` says only `Ability`. The demo's hero is classless until then, so neither ability is on screen before.
- **To M2-03:** a scroll read (AB 6.4, change CN-11) and a wand charge (an item pool tagged `camp`) read and set the user's `TurnBudget.CampSpent`. Neither passes `Pools.Spend`, and `ItemPools.CheckSpend` reads no flag today. A test uses the shipped Onslaught in both orders. An opener's camp spend does not count against the striker's round-1 turn (`VanguardKitTests.A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn`): decide it before a scroll or a wand can open a fight.
- **To M2-04:** the pools of 2, Onslaught's from level 5 and Patch Up's from level 6 (VG 7.2, 7.3), as data in `classes/pools.json`. With them the texts `feature.vanguard.onslaught.text` ("Once per camp, …") and `feature.vanguard.patch_up.text` ("Once per rest, …") are no longer exact and are reworded. An Art spends `pool.surge` and never comes with the extra action, so it is an ability of its own and not the `onslaught` hook. The pin `VanguardKitTests.A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn` is decided before an Art or a slot spell can open a fight, since both would then come with the extra action in one charged turn. `offerExcludes` keeps `timescale:surge` (VG 7.11): the rule that an `onslaught` record spends a camp pool reads the pool record, not the folded refill tag (AB 6.2), so a retagged `pool.surge` would let Onslaught share a turn with a camp spend.
- **To M2-20:** a camp refills `pool.surge`, through `Pools.Refill` with `RefillTag.Camp`. Nothing in play calls that yet.

## File map

| File | Holds | Task |
|---|---|---|
| `src/Core/Combat/TurnBudget.cs` | `ExtraActions` | 1 |
| `src/Core/Persistence/Snapshot.cs`, `src/Core/State/{GameState,StateDigest}.cs`, `src/Core/Run/Versions.cs` | the field saved, checked and hashed; the versions | 1 |
| `src/Core/Combat/Turns.cs` | a comment (1); the count (2) | 1, 2 |
| `src/Core/Abilities/{AbilityDefinition,AbilitiesKind,AbilityRules}.cs`, `src/Core/Effects/RulesContext.cs` | the hook and its refusals | 2 |
| `src/Core/Abilities/{AbilityUse,Resolution}.cs` | the denial and the hook (2); `FullHealth` and the heal (3) | 2, 3 |
| `src/Core/Combat/Healing.cs`, `src/Core/Items/Drinking.cs`, `src/Core/Engine/{Engine,Events}.cs` | `RecoveryShare`; `HealSource.Ability` | 3 |
| `src/Core/Abilities/Preview.cs` | `HealPreview` | 3 |
| `src/Core/Items/PropertyDefinition.cs` | the gear grant's refusal goes | 3 |
| `content/abilities/abilities.json`, `content/classes/classes.json` | Onslaught's record and link; the grants | 4 |
| `tests/Core.Tests/ClassRecordKit.cs` | `Ungranted`, `OnslaughtLinks` | 4 |
| `tests/Core.Tests/{ExtraActionsBudgetTests,OnslaughtHookTests,PatchUpTests,VanguardKitTests}.cs` (new) | the new tests | 1, 2, 3, 5 |

---

### Task 1: The turn's extra action; rules 38, save 26

**Files:**
- Modify: `src/Core/Combat/TurnBudget.cs`, `src/Core/Combat/Turns.cs` (a comment), `src/Core/Persistence/Snapshot.cs`, `src/Core/Run/Versions.cs`, `src/Core/State/GameState.cs`, `src/Core/State/StateDigest.cs`; `tests/Core.Tests/CombatStartTests.cs`, `DisengageTests.cs`, `MovementCostTests.cs`, `PersistenceTests.cs`, `RaisedBudgetTests.cs`, `RunConfigTests.cs`, `TurnBudgetStateTests.cs`
- Create: `tests/Core.Tests/ExtraActionsBudgetTests.cs`

**Interfaces:**
- Consumes: `TurnBudget.MaxActionsPerTurn` (2), `PersistenceJson.Need`.
- Produces:

```csharp
// Dungeon.Core.Combat
public readonly record struct TurnBudget(…, bool Raised = false, int ExtraActions = 0);   // appended last
```

- [ ] **Step 1: Write the failing tests.** A budget in saved JSON now ends `"raised":false,"extraActions":0}`: ten lines of five older files change with it.

```diff
=== tests/Core.Tests/CombatStartTests.cs
@@ -315 +315 @@
-            + "\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false},\"turnPools\":[{\"pool\":\"pool.turn\",\"spent\":1}]}",
+            + "\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0},\"turnPools\":[{\"pool\":\"pool.turn\",\"spent\":1}]}",
=== tests/Core.Tests/DisengageTests.cs
@@ -250 +250 @@
-            + "\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false}";
+            + "\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0}";
@@ -274 +274 @@
-        const string Tail = "\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false}";
+        const string Tail = "\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0}";
@@ -276 +276 @@
-            + $"\"bonusWeapon\":{bonusWeapon?.ToString() ?? "null"},\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false}}";
+            + $"\"bonusWeapon\":{bonusWeapon?.ToString() ?? "null"},\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0}}";
=== tests/Core.Tests/ExtraActionsBudgetTests.cs
@@ -0,0 +1,154 @@
+using Dungeon.Core.Combat;
+using Dungeon.Core.Damage;
+using Dungeon.Core.Effects;
+using Xunit;
+
+namespace Dungeon.Core.Tests;
+
+/// <summary>
+/// M1-20b Task 1 (VG 7.3; plan calls 2 to 4): the budget's <see cref="TurnBudget.ExtraActions"/>, the action Onslaught adds
+/// to the turn. It is saved (version 26), digested, cleared with the budget, 0 or 1, and refused in an opener charge and on
+/// a unit outside combat.
+/// </summary>
+public class ExtraActionsBudgetTests
+{
+    private static readonly UnitId P1 = new(1);
+    private static readonly UnitId P2 = new(2);
+    private static readonly UnitId E3 = new(3);
+
+    private static readonly RulesContext R = RulesContext.Create(Catalogue.Content);
+
+    // P1 and P2 (party) at (2,2) and (3,2), E3 (enemy, 12 HP) at (2,3); out of combat.
+    private static GameState Calm() =>
+        GameState.Create(
+            GridMap.Parse(".........", ".........", ".........", ".........", "........."),
+            [
+                Fixtures.U(1, 2, 2),
+                Fixtures.U(2, 3, 2),
+                new Unit(E3, new GridPos(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12),
+            ],
+            7,
+            hero: P1);
+
+    // As Calm, in round 1 of a fight in the order P1, P2, E3, P1 holding the turn.
+    private static GameState Fight() => AbilityFixtures.InCombat(Calm(), 1, 2, 3);
+
+    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;
+
+    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
+    {
+        var u = s.FindUnit(unit)!;
+        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
+    }
+
+    // Set by hand after the fight has started: a fight start and a turn start rewrite budgets.
+    private static GameState WithExtra(GameState s, UnitId unit, int extra = 1) =>
+        WithBudget(s, unit, Budget(s, unit) with { ExtraActions = extra });
+
+    // Mid-turn: the action spent and the extra one still held.
+    [Fact]
+    public void An_extra_action_round_trips_and_reaches_the_digest()
+    {
+        var plain = WithBudget(Fight(), P1, new TurnBudget(0, 1, false, false, false, true));
+        var extra = WithExtra(plain, P1);
+
+        var json = Snapshot.Save(extra);
+        Assert.Contains("\"raised\":false,\"extraActions\":1}", json);
+        var loaded = Snapshot.Load(json);
+        Assert.Equal(Budget(extra, P1), Budget(loaded, P1));
+        Assert.Equal(1, Budget(loaded, P1).ExtraActions);
+        Assert.Equal(json, Snapshot.Save(loaded));
+
+        Assert.NotEqual(StateDigest.Of(plain), StateDigest.Of(extra));
+        Assert.Equal(StateDigest.Of(plain), StateDigest.Of(WithExtra(extra, P1, 0)));
+        Assert.NotEqual(StateDigest.Of(WithExtra(plain, P2)), StateDigest.Of(extra));
+    }
+
+    [Fact]
+    public void A_save_missing_extraActions_is_a_format_error()
+    {
+        var json = Snapshot.Save(Calm());
+        Assert.Contains(",\"extraActions\":0", json);
+
+        // Type only: the JsonRequired path's message is System.Text.Json's.
+        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"extraActions\":0", "")));
+
+        var nulled = Assert.Throws<SnapshotFormatException>(
+            () => Snapshot.Load(json.Replace("\"extraActions\":0", "\"extraActions\":null")));
+        Assert.Contains("budget extraActions is missing", nulled.Message);
+    }
+
+    // A version 25 save has no extraActions, and a log of rules 37 names no rules version: the save version refuses both.
+    [Fact]
+    public void A_version_25_save_and_log_are_refused_by_version()
+    {
+        string v25 = Snapshot.Save(Calm())
+            .Replace(SaveText.Version, "\"version\":25", StringComparison.Ordinal)
+            .Replace(",\"extraActions\":0", "", StringComparison.Ordinal);
+        Assert.DoesNotContain("extraActions", v25, StringComparison.Ordinal);
+        Assert.Equal(25, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v25)).Found);
+
+        Assert.Equal(25, Assert.Throws<SnapshotVersionException>(
+            () => CommandLog.Load("{\"version\":25,\"seed\":7,\"commands\":[{\"type\":\"endTurn\",\"unit\":1}]}")).Found);
+    }
+
+    [Theory]
+    [InlineData(-1)]
+    [InlineData(2)]
+    public void Extra_actions_run_0_to_1(int extra)
+    {
+        var json = Snapshot.Save(WithExtra(Fight(), P1));
+        var ex = Assert.Throws<SnapshotFormatException>(
+            () => Snapshot.Load(json.Replace("\"extraActions\":1", $"\"extraActions\":{extra}")));
+        Assert.Contains($"has extra actions {extra}; it must be 0 to 1.", ex.Message);
+    }
+
+    [Fact]
+    public void An_opener_charge_never_grants_an_action()
+    {
+        var action = new TurnBudget(0, 1, false, false, false, false);
+        var bad = action with { ExtraActions = 1 };
+        var held = WithBudget(Turns.BeginCombat(R, Calm()).Next, P1, bad);
+
+        var ex = Assert.Throws<ArgumentException>(() => Turns.MarkOpener(held, P1, new OpenerCharge(bad, [])));
+        Assert.Contains("has an opener charge granting 1 extra actions; an opener never grants.", ex.Message);
+
+        // The control: the same mark without it is accepted.
+        Assert.Equal(action, Turns.MarkOpener(held, P1, new OpenerCharge(action, [])).FindUnit(P1)!.Opener!.Charged);
+    }
+
+    [Fact]
+    public void An_extra_action_outside_combat_is_refused()
+    {
+        var json = Snapshot.Save(Calm());
+        var edited = Assert.Throws<SnapshotFormatException>(
+            () => Snapshot.Load(json.Replace("\"extraActions\":0", "\"extraActions\":1")));
+        Assert.Contains("unit 1 holds an extra action outside combat.", edited.Message);
+    }
+
+    [Fact]
+    public void The_holders_next_turn_starts_without_it()
+    {
+        // pin: a turn start makes the whole budget fresh. The control is the 1 held through P2's turn.
+        var s = WithExtra(Fight(), P1);
+        s = Engine.Apply(s, new EndTurnCommand(P1), R).State;
+        Assert.True(s.Combat!.HoldsTurn(P2));
+        Assert.Equal(1, Budget(s, P1).ExtraActions);
+
+        s = Engine.Apply(s, new EndTurnCommand(P2), R).State;
+        s = Engine.Apply(s, new EndTurnCommand(E3), R).State;
+        Assert.True(s.Combat!.HoldsTurn(P1));
+        Assert.Equal(default, Budget(s, P1));
+    }
+
+    [Fact]
+    public void A_fight_end_clears_it()
+    {
+        // pin: a fight end makes every budget fresh.
+        var won = WithExtra(Fight(), P1);
+        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 30), [], 30)], false);
+        var (_, over) = CombatEnd.EndIfWon(R, Harm.Deal(R, won, E3, lethal).Next);
+        Assert.Null(over.Combat);
+        Assert.All(over.Units, u => Assert.Equal(0, u.Budget.ExtraActions));
+    }
+}
=== tests/Core.Tests/MovementCostTests.cs
@@ -390 +390 @@
-        const string Charged = "\"charged\":{\"movementUsed\":0,\"actionsUsed\":1,\"bonusUsed\":false,\"reactionUsed\":false,\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false}";
+        const string Charged = "\"charged\":{\"movementUsed\":0,\"actionsUsed\":1,\"bonusUsed\":false,\"reactionUsed\":false,\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0}";
=== tests/Core.Tests/PersistenceTests.cs
@@ -77 +77 @@
-    public void The_save_version_is_twenty_five() => Assert.Equal(25, Snapshot.CurrentVersion);
+    public void The_save_version_is_twenty_six() => Assert.Equal(26, Snapshot.CurrentVersion);
@@ -116,0 +117 @@
+    [InlineData("{\"version\":25}", 25)]
=== tests/Core.Tests/RaisedBudgetTests.cs
@@ -57 +57 @@
-        Assert.Contains("\"lightAttackAction\":0,\"raised\":true}", json);
+        Assert.Contains("\"lightAttackAction\":0,\"raised\":true,\"extraActions\":0}", json);
@@ -97 +97 @@
-            + "\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false}";
+            + "\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0}";
=== tests/Core.Tests/RunConfigTests.cs
@@ -195 +195 @@
-    public void Gen_version_is_one_and_rules_version_is_thirty_seven()
+    public void Gen_version_is_one_and_rules_version_is_thirty_eight()
@@ -199,2 +199,2 @@
-        // M1-19c: kit records, kit issue and the run start.
-        Assert.Equal(37, RulesVersion.Current);
+        // M1-20b: Onslaught, and the heal of an ability.
+        Assert.Equal(38, RulesVersion.Current);
=== tests/Core.Tests/TurnBudgetStateTests.cs
@@ -21 +21 @@
-        Assert.Contains("\"attacksUsed\":1,\"attacksAllowed\":2,\"actionWeapon\":7,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false}", json);
+        Assert.Contains("\"attacksUsed\":1,\"attacksAllowed\":2,\"actionWeapon\":7,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0}", json);
@@ -33 +33 @@
-        Assert.Contains("\"actionWeapon\":null,\"bonusWeapon\":5,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false}", json);
+        Assert.Contains("\"actionWeapon\":null,\"bonusWeapon\":5,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0}", json);
@@ -89 +89 @@
-        Assert.Contains("\"bonusWeapon\":null,\"squaresMoved\":2,\"attacksDeclared\":3,\"lightAttackAction\":1,\"raised\":false}", json);
+        Assert.Contains("\"bonusWeapon\":null,\"squaresMoved\":2,\"attacksDeclared\":3,\"lightAttackAction\":1,\"raised\":false,\"extraActions\":0}", json);
```

- [ ] **Step 2: Run them and see them fail.** `dotnet build tests/Core.Tests`: CS0117 and CS1061 for `ExtraActions`.
- [ ] **Step 3: Write the code.**
  - `TurnBudget.ExtraActions`: the actions this turn holds above the unit's own count, set by Onslaught; 0 or 1. The next turn's budget and the end of a fight start from a new `TurnBudget`, so nothing has to clear it; two tests pin that.
  - `Snapshot`: `CurrentVersion` 26, with the doc line "Version 26 (M1-20b): budgets carry `extraActions`."; the budget's JSON field `extraActions`, order 16, required. Without it: `budget extraActions is missing`.
  - `StateDigest`: the budget record has 17 fields; field 16 is `ExtraActions`. Every state's digest changes with it; no test pins one.
  - `GameState`, beside the checks of `Raised`:

| When | Text |
|---|---|
| a unit holds one outside combat | `Invalid run: unit {id} holds an extra action outside combat.` |
| it is not 0 or 1 | `{who}has extra actions {n}; it must be 0 to 1.` (the 1 is `MaxActionsPerTurn - 1`) |
| an opener's charge holds one | `{who}has an opener charge granting {n} extra actions; an opener never grants.` |

  - `RulesVersion.Current` 38. Its doc begins: "Version 38 (M1-20b): Onslaught gives one more action on its user's turn, and an ability's heal block heals (Patch Up, and a gear grant of one); the Vanguard is granted both, so a hero created at level 1 holds them."
  - The docs of `OpenerCharge` and `Turns.MarkOpener` name the new field among what an opener never sets.
- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,306**; no hash moves.
- [ ] **Step 5: Mutation checks.** Each fails, then is undone:

| Change | Failures | Named test |
|---|---|---|
| the digest leaves the field out | 1 | `ExtraActionsBudgetTests.An_extra_action_round_trips_and_reaches_the_digest` |
| a load gives 0 | 4 | `ExtraActionsBudgetTests.An_extra_action_round_trips_and_reaches_the_digest` |
| a save writes 0 | 3 | `ExtraActionsBudgetTests.Extra_actions_run_0_to_1` |
| 2 is allowed | 1 | `ExtraActionsBudgetTests.Extra_actions_run_0_to_1` |
| -1 is allowed | 1 | `ExtraActionsBudgetTests.Extra_actions_run_0_to_1` |
| the check outside combat is gone | 1 | `ExtraActionsBudgetTests.An_extra_action_outside_combat_is_refused` |
| the check of an opener's charge is gone | 1 | `ExtraActionsBudgetTests.An_opener_charge_never_grants_an_action` |
| a version 25 save is read | 2 | `ExtraActionsBudgetTests.A_version_25_save_and_log_are_refused_by_version` |

  One mutation fails no test: without `JsonRequired` on `extraActions`, a missing field is read as null and refused by `PersistenceJson.Need`, so the save is a format error either way. The older budget fields have the same pair.

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Combat/TurnBudget.cs src/Core/Combat/Turns.cs src/Core/Persistence/Snapshot.cs src/Core/Run/Versions.cs src/Core/State/GameState.cs src/Core/State/StateDigest.cs tests/Core.Tests/CombatStartTests.cs tests/Core.Tests/DisengageTests.cs tests/Core.Tests/ExtraActionsBudgetTests.cs tests/Core.Tests/MovementCostTests.cs tests/Core.Tests/PersistenceTests.cs tests/Core.Tests/RaisedBudgetTests.cs tests/Core.Tests/RunConfigTests.cs tests/Core.Tests/TurnBudgetStateTests.cs
git commit -m "M1-20b: a turn's extra action in the budget; rules 38, save 26"
```

---

### Task 2: The onslaught hook

**Files:**
- Modify: `src/Core/Abilities/AbilitiesKind.cs` (a comment), `AbilityDefinition.cs`, `AbilityRules.cs`, `AbilityUse.cs`, `Resolution.cs`; `src/Core/Combat/Turns.cs`; `src/Core/Effects/RulesContext.cs`; `tests/Core.Tests/DisengageTests.cs`
- Create: `tests/Core.Tests/OnslaughtHookTests.cs`

**Interfaces:**
- Consumes: `TurnBudget.ExtraActions` (Task 1), `RulesContext.ActionsPerTurnSeam`, `TurnBudget.CampSpent`, `RefillTag.Camp`.
- Produces:

```csharp
// Dungeon.Core.AbilityModel
public enum ActionHook { …, Raise, Onslaught }                                      // JSON "onslaught"
// Dungeon.Core.Combat.Turns: unchanged, and still internal
internal static int ActionsPerTurn(RulesContext rules, GameState s, UnitId unit);   // min(2, seam + ExtraActions); throws on an unknown unit
```

- [ ] **Step 1: Write the failing tests.** The ability is built in code on the fixture camp pool of 3 uses, so that a second use in a turn meets the camp rule and not an empty pool.

```diff
=== tests/Core.Tests/DisengageTests.cs
@@ -144,2 +144,2 @@
-        // Re-pinned in M1-17f-1 Task 3 (critic S1): the raise hook joins the list.
-        Assert.Equal("unknown hook 99; the hooks are none, dash, rally, disengage and raise.", problem.Value.Problem);
+        // Re-pinned in M1-17f-1 Task 3 (critic S1): the raise hook joins the list; M1-20b: onslaught.
+        Assert.Equal("unknown hook 99; the hooks are none, dash, rally, disengage, raise and onslaught.", problem.Value.Problem);
=== tests/Core.Tests/OnslaughtHookTests.cs
@@ -0,0 +1,269 @@
+using System.Collections.Immutable;
+using Dungeon.Core.AbilityModel;
+using Dungeon.Core.Combat;
+using Dungeon.Core.Conditions;
+using Dungeon.Core.Content;
+using Dungeon.Core.Effects;
+using Xunit;
+using static Dungeon.Core.Tests.WeaponFixtures;
+
+namespace Dungeon.Core.Tests;
+
+/// <summary>
+/// The <c>onslaught</c> hook (M1-20b Task 2; VG 7.3, AB 6.4): one more action this turn, before or after the first, of any
+/// kind; no turn part is charged; the turn's camp spend is used; refused while a condition denies the action, off turn,
+/// outside combat and while a decision is open. A code-built <see cref="Surge"/> on the fixture camp pool of 3 uses, so
+/// that a second use meets the camp rule and not an empty pool; the class's record and grant come after it.
+/// </summary>
+public class OnslaughtHookTests
+{
+    private const string SurgeId = "test.surge";
+    private const string Dagger = "item.weapon.dagger";
+
+    private static readonly AbilityDefinition Surge = new(
+        AbilityFixtures.File, SurgeId, AbilityKind.Limited, new AbilityCost(CostKind.None),
+        new PoolUse(AbilityFixtures.CampPool, 1), new TargetSpec(TargetShape.Self, 0, 0, 0, false), null, [], [], null,
+        Hook: ActionHook.Onslaught, CombatOnly: true);
+
+    private static readonly RulesContext R = RulesWith([Surge, OnHitFixture]);
+
+    private static readonly UnitId H = new(1);
+    private static readonly UnitId F = new(2);
+
+    private static UseAbilityCommand Use => new(H, SurgeId, new SelfTarget());
+
+    private static Unit With(Unit u, params string[] ids) =>
+        u with { Abilities = [.. u.Abilities.Concat(ids).Order(StringComparer.Ordinal)] };
+
+    // The hero at (0,0), a dagger in hand, holding Surge and `extra`; a tough foe at (1,0).
+    private static GameState Calm(ulong seed = 7, params string[] extra) =>
+        Arm(R, GameState.Create(GridMap.Parse("......", "......"), [With(Hero(1, 0, 0), [SurgeId, .. extra]), ToughFoe(2, 1, 0)], seed), H, Dagger);
+
+    private static GameState Scene() => InFight(Calm(), H, F);
+
+    private static GameState Ok(GameState s, Command c, RulesContext? rules = null)
+    {
+        var r = Engine.Apply(s, c, rules ?? R);
+        Assert.True(r.Ok, r.Error.ToString());
+        return r.State;
+    }
+
+    private static TurnBudget Budget(GameState s) => s.FindUnit(H)!.Budget;
+
+    [Fact]
+    public void A_second_action_is_usable_after_it()
+    {
+        var s = Ok(Scene(), Command(H, F));
+        AssertRefused(R, s, Command(H, F), CommandError.NoActionLeft);
+
+        s = Ok(s, Use);
+        s = Ok(s, Command(H, F));
+
+        Assert.Equal(2, Budget(s).ActionsUsed);
+        AssertRefused(R, s, Command(H, F), CommandError.NoActionLeft);
+    }
+
+    [Fact]
+    public void It_may_be_used_before_the_first_action()
+    {
+        var s = Ok(Scene(), Use);
+
+        s = Ok(Ok(s, Command(H, F)), new UseAbilityCommand(H, "act.dash", new SelfTarget()));
+
+        Assert.Equal(2, Budget(s).ActionsUsed);
+        AssertRefused(R, s, new UseAbilityCommand(H, "act.dodge", new SelfTarget()), CommandError.NoActionLeft);
+    }
+
+    // AB 15.4: the bar greys and lights the same way the commands do.
+    [Fact]
+    public void The_action_bar_lights_again()
+    {
+        var s = Ok(Scene(), Command(H, F));
+        Assert.Equal(CommandError.NoActionLeft, AbilityUse.CheckUsable(R, s, H, "act.dash"));
+
+        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, Ok(s, Use), H, "act.dash"));
+    }
+
+    [Fact]
+    public void It_charges_the_camp_spend_and_no_turn_part()
+    {
+        var s = Scene();
+
+        var r = Engine.Apply(s, Use, R);
+
+        Assert.True(r.Ok, r.Error.ToString());
+        Assert.Equal(new TurnBudget(0, 0, false, false, false, true, ExtraActions: 1), Budget(r.State));
+        Assert.Equal([typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(AbilityResolved)], Types(r));
+        var paid = r.Events.OfType<AbilityCostPaid>().Single();
+        Assert.Equal(new PoolSpend(AbilityFixtures.CampPool, 1), Assert.Single(paid.Pools));
+        Assert.Equal(s.Rng, r.State.Rng);
+    }
+
+    // The seam is the base and the extra action is on top, never above the most a turn holds: under the seam of 2 that
+    // stands for no M1 unit, Onslaught adds nothing (plan call 3).
+    [Theory]
+    [InlineData(1, 0, 1)]
+    [InlineData(1, 1, 2)]
+    [InlineData(2, 0, 2)]
+    [InlineData(2, 1, 2)]
+    public void The_count_is_the_seam_and_the_extra_action_up_to_two(int seam, int extra, int actions)
+    {
+        var s = Scene();
+        var hero = s.FindUnit(H)!;
+        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(hero), hero with { Budget = hero.Budget with { ExtraActions = extra } }) };
+
+        Assert.Equal(actions, Turns.ActionsPerTurn(R.WithActionsPerTurn(seam), s, H));
+        Assert.Equal(seam, Turns.ActionsPerTurn(R.WithActionsPerTurn(seam), s, F));
+        Assert.Throws<ArgumentException>(() => Turns.ActionsPerTurn(R, s, new UnitId(9)));
+    }
+
+    // Two attacks an action: the open Attack action goes on after Onslaught, and the extra action is a whole second one.
+    [Fact]
+    public void An_open_Attack_action_stays_open()
+    {
+        var rules = R.WithAttacksPerAction(2);
+        var s = Ok(Scene(), Command(H, F), rules);
+        Assert.True(Budget(s).IsAttackOpen);
+
+        s = Ok(s, Use, rules);
+        Assert.True(Budget(s).IsAttackOpen);
+
+        s = Ok(s, Command(H, F), rules);
+        Assert.Equal((1, false), (Budget(s).ActionsUsed, Budget(s).IsAttackOpen));
+        s = Ok(Ok(s, Command(H, F), rules), Command(H, F), rules);
+        Assert.Equal((2, 4), (Budget(s).ActionsUsed, Budget(s).AttacksDeclared));
+        AssertRefused(rules, s, Command(H, F), CommandError.NoActionLeft);
+    }
+
+    [Fact]
+    public void A_second_use_in_a_turn_is_refused_CampSpendUsed_and_the_next_turn_allows_it()
+    {
+        var s = Ok(Scene(), Use);
+        AssertRefused(R, s, Use, CommandError.CampSpendUsed);
+
+        s = Ok(Ok(s, new EndTurnCommand(H)), new EndTurnCommand(F));
+
+        Assert.Equal(0, Budget(s).ExtraActions);
+        Assert.Equal(1, Budget(Ok(s, Use)).ExtraActions);
+    }
+
+    // VG 7.3: "greyed while any condition denies your action (Stunned, Incapacitated, a Dazed that took your action)".
+    // Incapacitated is a flag other conditions imply (CO 18.2), Stunned among them; no unit holds it alone.
+    [Theory]
+    [InlineData(Catalogue.Stunned, false, CommandError.ActionDenied)]
+    [InlineData(Catalogue.Dazed, true, CommandError.ActionDenied)]
+    [InlineData(Catalogue.Dazed, false, CommandError.None)]
+    public void A_denied_action_greys_it(string condition, bool bonusUsed, CommandError expected)
+    {
+        var rules = RulesContext.Create(Catalogue.Content, pools: AbilityFixtures.PoolTable, abilities: [Surge]);
+        var s = Conditions.Conditions.Insert(rules, Scene(), condition, H, new EffectSource(F), new ConditionInsert()).Next;
+        var hero = s.FindUnit(H)!;
+        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(hero), hero with { Budget = hero.Budget with { BonusUsed = bonusUsed } }) };
+
+        Assert.Equal(expected, AbilityUse.CheckUsable(rules, s, H, SurgeId));
+        Assert.Equal(expected, Engine.Apply(s, Use, rules).Error);
+    }
+
+    // Plan call 7: Dazed gives the action or the bonus action, and "the action" is every action the turn holds. So with
+    // Onslaught a Dazed unit takes two, and its bonus action is gone from the first.
+    [Fact]
+    public void A_Dazed_unit_takes_two_actions_with_it_and_no_bonus_action()
+    {
+        var rules = RulesContext.Create(Catalogue.Content, pools: AbilityFixtures.PoolTable, abilities: [Surge]);
+        var s = Conditions.Conditions.Insert(rules, Scene(), Catalogue.Dazed, H, new EffectSource(F), new ConditionInsert()).Next;
+
+        s = Ok(Ok(s, Use, rules), new UseAbilityCommand(H, "act.dash", new SelfTarget()), rules);
+        s = Ok(s, new UseAbilityCommand(H, "act.dodge", new SelfTarget()), rules);
+
+        Assert.Equal((2, false), (Budget(s).ActionsUsed, Budget(s).BonusUsed));
+        Assert.Equal(CommandError.BonusActionDenied, AbilityUse.Denied(rules, s, H, CostKind.Bonus, Budget(s)));
+    }
+
+    // Outside combat NotInCombat is the target stage's reason, as for every combatOnly ability: CheckUsable alone has none.
+    [Fact]
+    public void It_is_refused_off_turn_and_outside_combat()
+    {
+        AssertRefused(R, Ok(Scene(), new EndTurnCommand(H)), Use, CommandError.NotYourTurn);
+        AssertRefused(R, Calm(), Use, CommandError.NotInCombat);
+        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, Calm(), H, SurgeId));
+        Assert.Equal(CommandError.NotInCombat, AbilityUse.CheckTarget(R, Calm(), H, SurgeId, new SelfTarget()));
+    }
+
+    // VG 7.3: "when no ability is resolving". A hit that waits on its on-hit choice refuses it; the answer lets it through.
+    [Fact]
+    public void It_is_refused_while_a_decision_is_open()
+    {
+        GameState Make(ulong seed) => InFight(Give(Calm(seed, OnHitId), F, AbilityFixtures.Exposed), H, F);
+        var s = Make(SeedWhere(Make, x => Engine.Apply(x, Command(H, F), R), r => PlainHit(r) && r.State.Pending is not null));
+        s = Ok(s, Command(H, F));
+
+        AssertRefused(R, s, Use, CommandError.DecisionPending);
+
+        s = Ok(s, new AnswerDecisionCommand(s.Pending!.Id, Resolution.Decline));
+        Assert.Equal(1, Budget(Ok(s, Use)).ExtraActions);
+    }
+
+    // An opener's action is charged to the striker's round-1 turn (M1-10 rulings 5, step 8), and Onslaught gives that turn one back.
+    [Fact]
+    public void It_gives_an_action_to_the_turn_an_opener_paid_for()
+    {
+        GameState Turn(ulong seed)
+        {
+            var r = Engine.Apply(Calm(seed), Command(H, F), R);
+            return r.Ok ? r.State : throw new InvalidOperationException(r.Error.ToString());
+        }
+
+        ulong seed = 1;
+        while (Turn(seed).Combat?.HoldsTurn(H) != true)
+        {
+            seed++;
+        }
+
+        var s = Turn(seed);
+        AssertRefused(R, s, Command(H, F), CommandError.NoActionLeft);
+
+        s = Ok(Ok(s, Use), Command(H, F));
+        Assert.Equal(2, Budget(s).ActionsUsed);
+    }
+
+    // --- The loader's rules for the hook ---
+
+    public static TheoryData<string, string, string> BrokenRecords => new()
+    {
+        { "target", ".hook", "the onslaught hook needs a self target." },
+        { "cost", ".hook", "the onslaught hook costs no turn part; its price is its pool (VG 7.3)." },
+        { "resolve", ".hook", "a hook runs in place of a resolve; an ability has one or the other." },
+        { "combatOnly", ".hook", "the onslaught hook needs combatOnly; there is no turn to add an action to outside combat." },
+        { "no pool", ".hook", "the onslaught hook needs a pool; an extra action is a camp spend (VG 7.3)." },
+        { "fight pool", ".pool.id", "\"pool.fight\" is no camp pool; an extra action is a camp spend (VG 7.3)." },
+    };
+
+    [Theory]
+    [MemberData(nameof(BrokenRecords))]
+    public void A_broken_onslaught_record_is_refused(string row, string field, string says)
+    {
+        var broken = row switch
+        {
+            "target" => Surge with { Target = new TargetSpec(TargetShape.Single, 1, 1, 0, false) },
+            "cost" => Surge with { Cost = new AbilityCost(CostKind.Bonus) },
+            "resolve" => Surge with { Resolve = new SaveResolve(Stats.Save.Will) },
+            "combatOnly" => Surge with { CombatOnly = false },
+            "no pool" => Surge with { Pool = null },
+            "fight pool" => Surge with { Pool = new PoolUse("pool.fight", 1) },
+            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "unknown row"),
+        };
+
+        var ex = Assert.Throws<ContentLoadException>(() => RulesWith([broken]));
+        Assert.Equal($"$.abilities[{SurgeId}]{field}", ex.Field);
+        Assert.Contains(says, ex.Message, StringComparison.Ordinal);
+    }
+
+    [Fact]
+    public void The_hook_loads_from_JSON() =>
+        Assert.Equal(ActionHook.Onslaught, ContentLoader.Load(
+            [new ContentFile("abilities/abilities.json", """
+                {"abilities": [{"id": "test.a", "kind": "limited", "cost": "none", "pool": {"id": "pool.x", "count": 1},
+                  "target": {"shape": "self"}, "hook": "onslaught", "combatOnly": true}]}
+                """)],
+            [new AbilitiesKind(), new EffectsKind()]).Find<AbilityDefinition>("test.a")!.Hook);
+}
```

- [ ] **Step 2: Run them and see them fail.** `dotnet build tests/Core.Tests`: CS0117 for `ActionHook.Onslaught`.
- [ ] **Step 3: Write the code.**
  - `AbilityRules.CheckHook`, in this order, at `$.abilities[i].hook`. A hook beside a `resolve` stays refused with the text that exists.

| When | Text |
|---|---|
| the target is not `self` | `the onslaught hook needs a self target.` |
| the cost is not `none` | `the onslaught hook costs no turn part; its price is its pool (VG 7.3).` |
| not `combatOnly` | `the onslaught hook needs combatOnly; there is no turn to add an action to outside combat.` |
| no `pool` | `the onslaught hook needs a pool; an extra action is a camp spend (VG 7.3).` |
| the hook is unknown (edited) | `unknown hook {n}; the hooks are none, dash, rally, disengage, raise and onslaught.` |

  - `RulesContext.ValidateAbility`, at `$.abilities[i].pool.id`, after the pool is found: `"{pool}" is no camp pool; an extra action is a camp spend (VG 7.3).`
  - `Turns.ActionsPerTurn` reads the unit's budget. The comments here and at the seam in `RulesContext` that promise M1-20's fold are rewritten: the seam is the count before any extra action.
  - `AbilityUse.Payable`: for this hook, the question whether a condition denies the use is asked for an action (`CostKind.Action`), so the errors are those of an action. Nothing of the turn is charged.
  - `Resolution`: the hook sets the user's `ExtraActions` to 1 and changes nothing else. It is set, not added to. It raises no event and draws nothing: a use raises `AbilityUsed`, `AbilityCostPaid`, `TargetsLocked` and `AbilityResolved`.
- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,330**; no hash moves.
- [ ] **Step 5: Mutation checks.** Each fails, then is undone:

| Change | Failures | Named test |
|---|---|---|
| the count leaves the extra action out | 7 | `OnslaughtHookTests.A_second_action_is_usable_after_it` |
| the count has no cap | 1 | `OnslaughtHookTests.The_count_is_the_seam_and_the_extra_action_up_to_two` |
| the hook does nothing | 9 | `OnslaughtHookTests.The_action_bar_lights_again` |
| the hook closes the open Attack action | 1 | `OnslaughtHookTests.An_open_Attack_action_stays_open` |
| no condition denies it | 2 | `OnslaughtHookTests.A_denied_action_greys_it` |
| it is denied as a bonus action is | 2 | `OnslaughtHookTests.A_denied_action_greys_it` |
| the self target is not asked for | 1 | `OnslaughtHookTests.A_broken_onslaught_record_is_refused` |
| `combatOnly` is not asked for | 1 | `OnslaughtHookTests.A_broken_onslaught_record_is_refused` |
| the pool is not asked for | 1 | `OnslaughtHookTests.A_broken_onslaught_record_is_refused` |
| a resolve beside the hook loads | 1 | `OnslaughtHookTests.A_broken_onslaught_record_is_refused` |
| any pool will do | 1 | `OnslaughtHookTests.A_broken_onslaught_record_is_refused` |
| a cost beside the hook loads | 1 | `OnslaughtHookTests.A_broken_onslaught_record_is_refused` |

  For the rows of the loader, take the whole `case` out: without its `when` alone the code does not build (CS0162).

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Abilities/AbilitiesKind.cs src/Core/Abilities/AbilityDefinition.cs src/Core/Abilities/AbilityRules.cs src/Core/Abilities/AbilityUse.cs src/Core/Abilities/Resolution.cs src/Core/Combat/Turns.cs src/Core/Effects/RulesContext.cs tests/Core.Tests/DisengageTests.cs tests/Core.Tests/OnslaughtHookTests.cs
git commit -m "M1-20b: the onslaught hook gives one more action on its user's turn"
```

---

### Task 3: A used ability's heal block heals

**Files:**
- Modify: `src/Core/Abilities/AbilityDefinition.cs` (a comment), `AbilityUse.cs`, `Preview.cs`, `Resolution.cs`; `src/Core/Combat/Healing.cs`; `src/Core/Engine/Engine.cs` (a comment), `Events.cs`; `src/Core/Items/Drinking.cs`, `PropertyDefinition.cs`; `tests/Core.Tests/ClassLinkTests.cs`, `PropertyRecordTests.cs`
- Create: `tests/Core.Tests/PatchUpTests.cs`

**Interfaces:**
- Consumes: `AbilityDefinition.Heal` (`HealSpec(HealKind Kind, int Permille)`), `Healing.Gain`, `HitPoints.Recovery`, `CommandError.FullHealth`.
- Produces:

```csharp
// Dungeon.Core
public enum HealSource { Potion, Rest, Ability }
// Dungeon.Core.Combat.Healing
internal static long RecoveryShare(RulesContext rules, GameState s, UnitId unit, long permille);   // max(1, floor(Recovery × permille / 1000))
// Dungeon.Core.AbilityModel
public sealed record AbilityPreview(…, ImmutableArray<TargetPreview> Targets, HealPreview? Heal = null);
public sealed record HealPreview(long Amount, long Healed, long Overheal, int HpAfter, ImmutableArray<string> Cures);
// Resolution
internal static (HealResult Result, GameState Next) Heal(RulesContext rules, GameState s, UnitId user, HealSpec heal);
```

- [ ] **Step 1: Write the failing tests.** The Vanguard does not hold Patch Up yet, so the helper adds it by hand; Task 4 drops that line. `ClassLinkTests.A_held_Patch_Up_heals_nothing_yet` is deleted, and the test that a healing gear grant is refused becomes one that it loads.

```diff
=== tests/Core.Tests/ClassLinkTests.cs
@@ -238,16 +237,0 @@
-    /// <summary>The <c>heal</c> block is read by no use: a held Patch Up pays and heals nothing. M1-20b edits this.</summary>
-    [Fact]
-    public void A_held_Patch_Up_heals_nothing_yet()
-    {
-        var hero = ClassFixtures.Created(1, 1, 1);
-        var s = InFight(
-            GameState.Create(
-                ClassFixtures.Field, [hero with { Hp = 5, Abilities = [PatchUp, .. hero.Abilities] }, ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H),
-            H, F);
-        var r = Engine.Apply(s, new UseAbilityCommand(H, PatchUp, new SelfTarget()), R);
-
-        Assert.Equal(CommandError.None, r.Error);
-        Assert.Equal(5, r.State.FindUnit(H)!.Hp);
-        Assert.Equal((0L, 1), (Pools.Current(R, r.State, H, "pool.second_wind"), r.State.FindUnit(H)!.Budget.BonusUsed ? 1 : 0));
-    }
-
=== tests/Core.Tests/PatchUpTests.cs
@@ -0,0 +1,261 @@
+using System.Collections.Immutable;
+using Dungeon.Core.AbilityModel;
+using Dungeon.Core.Combat;
+using Dungeon.Core.Conditions;
+using Dungeon.Core.Effects;
+using Dungeon.Core.Items;
+using Dungeon.Core.Stats;
+using Xunit;
+using static Dungeon.Core.Tests.WeaponFixtures;
+
+namespace Dungeon.Core.Tests;
+
+// The classes share their names with their namespaces, so name them explicitly inside this namespace.
+using Conditions = Dungeon.Core.Conditions.Conditions;
+using Effects = Dungeon.Core.Effects.Effects;
+
+/// <summary>
+/// The <c>heal</c> block of a used ability (M1-20b Task 3; VG 7.2, DH 11, DH 20.4), on Patch Up: a bonus action and one
+/// <c>pool.second_wind</c> for the user's Recovery, without the Medicine bonus. Unit 1 is the created Vanguard (21 HP,
+/// Recovery 8, trained in Medicine) at (1,1); unit 2 a tough foe on its east side.
+/// </summary>
+public class PatchUpTests
+{
+    private const string PatchUp = "ability.vanguard.patch_up";
+    private const string Pool = "pool.second_wind";
+
+    private static readonly UnitId H = new(1);
+    private static readonly UnitId F = new(2);
+    private static readonly RulesContext R = ClassFixtures.Rules;
+
+    private static UseAbilityCommand Use => new(H, PatchUp, new SelfTarget());
+
+    private static Unit Hero(int hp)
+    {
+        var hero = ClassFixtures.Created(1, 1, 1);
+        return hero with { Hp = hp, Abilities = [.. hero.Abilities.Append(PatchUp).Distinct().Order(StringComparer.Ordinal)] };
+    }
+
+    private static GameState Calm(int hp) =>
+        GameState.Create(ClassFixtures.Field, [Hero(hp), ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H);
+
+    private static GameState Scene(int hp) => InFight(Calm(hp), H, F);
+
+    private static GameState With(GameState s, string condition, int? value = null) =>
+        Conditions.Insert(R, s, condition, H, new EffectSource(F), new ConditionInsert(Value: value)).Next;
+
+    private static GameState Edit(GameState s, Func<Unit, Unit> edit)
+    {
+        var u = s.FindUnit(H)!;
+        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
+    }
+
+    private static int Hp(GameState s) => s.FindUnit(H)!.Hp;
+
+    private static StepResult Ok(GameState s, RulesContext? rules = null, UseAbilityCommand? command = null)
+    {
+        var r = Engine.Apply(s, command ?? Use, rules ?? R);
+        Assert.True(r.Ok, r.Error.ToString());
+        return r;
+    }
+
+    [Fact]
+    public void Patch_Up_heals_exactly_Recovery_for_a_bonus_action_and_one_use()
+    {
+        var s = Scene(5);
+        Assert.Equal(8, HitPoints.Recovery(R, s, H));
+        Assert.True(Effects.Number(R, s, H, "medicineRestBonus") > 0);
+
+        var r = Ok(s);
+
+        Assert.Equal(
+            [typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(HealApplied), typeof(AbilityResolved)], Types(r));
+        Assert.Equal(new HealApplied(H, HealSource.Ability, 8, 8, 0, 13), r.Events.OfType<HealApplied>().Single());
+        var paid = r.Events.OfType<AbilityCostPaid>().Single();
+        Assert.Equal((true, new PoolSpend(Pool, 1)), (paid.Charged.BonusUsed, Assert.Single(paid.Pools)));
+        Assert.Equal(13, Hp(r.State));
+        Assert.Equal(new TurnBudget(0, 0, true, false, false, false), r.State.FindUnit(H)!.Budget);
+        Assert.Equal(0, Pools.Current(R, r.State, H, Pool));
+        Assert.Equal(s.Rng, r.State.Rng);
+    }
+
+    [Theory]
+    [InlineData(17, 4, 4)]
+    [InlineData(20, 1, 7)] // one below the maximum: still allowed
+    public void Overheal_is_clamped_and_reported(int hp, long healed, long overheal)
+    {
+        var r = Ok(Scene(hp));
+
+        Assert.Equal(new HealApplied(H, HealSource.Ability, 8, healed, overheal, 21), r.Events.OfType<HealApplied>().Single());
+        Assert.Equal(21, Hp(r.State));
+    }
+
+    [Fact]
+    public void It_ends_Bleeding_after_the_heal()
+    {
+        var r = Ok(With(Scene(5), Catalogue.Bleeding, 2));
+
+        Assert.Equal([typeof(HealApplied), typeof(ConditionEnded), typeof(AbilityResolved)], Types(r)[^3..]);
+        var ended = r.Events.OfType<ConditionEnded>().Single();
+        Assert.Equal((Catalogue.Bleeding, ConditionEndReason.Cured), (ended.ConditionId, ended.Reason));
+        Assert.Empty(r.State.Effects);
+    }
+
+    // VG 7.2, as a potion (M1-18a): nothing to gain, so nothing is paid. Bleeding does not change it.
+    [Theory]
+    [InlineData(false)]
+    [InlineData(true)]
+    public void At_full_HP_it_is_refused_and_greyed(bool bleeding)
+    {
+        var s = Scene(21);
+        s = bleeding ? With(s, Catalogue.Bleeding, 2) : s;
+
+        Assert.Equal(CommandError.FullHealth, AbilityUse.CheckUsable(R, s, H, PatchUp));
+        AssertRefused(R, s, Use, CommandError.FullHealth);
+        var preview = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget());
+        Assert.Equal(CommandError.FullHealth, preview.Error);
+        Assert.Null(preview.Heal);
+    }
+
+    public static TheoryData<string, CommandError> EarlierRefusals => new()
+    {
+        { "off turn", CommandError.NotYourTurn },
+        { "denied", CommandError.BonusActionDenied },
+        { "bonus used", CommandError.NoBonusActionLeft },
+        { "pool spent", CommandError.NoUsesLeft },
+    };
+
+    // Each at full HP, so FullHealth is the last reason of the action-bar stage.
+    [Theory]
+    [MemberData(nameof(EarlierRefusals))]
+    public void Every_other_action_bar_reason_comes_before_FullHealth(string row, CommandError error)
+    {
+        var s = Scene(21);
+        s = row switch
+        {
+            "off turn" => Engine.Apply(s, new EndTurnCommand(H), R).State,
+            "denied" => With(s, Catalogue.Stunned),
+            "bonus used" => Edit(s, u => u with { Budget = u.Budget with { BonusUsed = true } }),
+            "pool spent" => Pools.Spend(R, s, H, Pool, 1).Next,
+            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "unknown row"),
+        };
+
+        AssertRefused(R, s, Use, error);
+    }
+
+    // pin (plan call 9): the target stage comes after the action-bar stage, so at full HP a combatOnly heal answers FullHealth
+    // outside combat too, and NotInCombat only for a hurt unit.
+    [Theory]
+    [InlineData(21, CommandError.FullHealth)]
+    [InlineData(20, CommandError.NotInCombat)]
+    public void FullHealth_comes_before_the_target_stages_reasons(int hp, CommandError error)
+    {
+        var rally = R.Ability(PatchUp) with { Id = "test.fight_heal", CombatOnly = true };
+        var rules = RulesContext.Create(ItemFixtures.Repository(), abilities: [rally]);
+        var s = Edit(Calm(hp), u => u with { Abilities = [.. u.Abilities, "test.fight_heal"] });
+
+        AssertRefused(rules, s, new UseAbilityCommand(H, "test.fight_heal", new SelfTarget()), error);
+    }
+
+    // DH 12.1: a limited heal is allowed out of combat, because it spends a pool. It is a tick, so its turn-start steps come
+    // first: Bleeding 2 takes 5 to 3, then the heal gives 8 and ends it.
+    [Fact]
+    public void Out_of_combat_it_is_a_tick()
+    {
+        var s = With(Calm(5), Catalogue.Bleeding, 2);
+
+        var r = Ok(s);
+
+        Assert.Equal(s.Tick + 1, r.State.Tick);
+        Assert.Null(r.State.Combat);
+        Assert.Equal(new HealApplied(H, HealSource.Ability, 8, 8, 0, 11), r.Events.OfType<HealApplied>().Single());
+        Assert.Empty(r.State.Effects);
+        Assert.Equal(0, Pools.Current(R, r.State, H, Pool));
+    }
+
+    // The potion's pinned rule (M1-18a): the stored HP decides, before the tick's own damage.
+    [Fact]
+    public void Out_of_combat_a_Bleeding_unit_at_full_HP_is_refused() =>
+        AssertRefused(R, With(Calm(21), Catalogue.Bleeding, 2), Use, CommandError.FullHealth);
+
+    // pin, as a potion's preview (Drinking.Preview): the numbers come before the tick's own damage. Bleeding 2 at 5 HP: the
+    // preview says 13 and the use leaves 11.
+    [Fact]
+    public void Out_of_combat_the_preview_comes_before_the_ticks_own_damage()
+    {
+        var s = With(Calm(5), Catalogue.Bleeding, 2);
+
+        var shown = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget()).Heal!;
+
+        Assert.Equal((8L, 8L, 0L, 13), (shown.Amount, shown.Healed, shown.Overheal, shown.HpAfter));
+        Assert.Equal(11, Ok(s).Events.OfType<HealApplied>().Single().HpAfter);
+    }
+
+    // In a fight; out of combat see above.
+    [Fact]
+    public void Preview_equals_resolution()
+    {
+        var s = With(Scene(17), Catalogue.Bleeding, 2);
+        var digest = StateDigest.Of(s);
+
+        var preview = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget());
+        var r = Ok(s);
+
+        Assert.Equal(CommandError.None, preview.Error);
+        var shown = preview.Heal!;
+        var heal = r.Events.OfType<HealApplied>().Single();
+        Assert.Equal((8L, 4L, 4L, 21), (shown.Amount, shown.Healed, shown.Overheal, shown.HpAfter));
+        Assert.Equal((heal.Amount, heal.Healed, heal.Overheal, heal.HpAfter), (shown.Amount, shown.Healed, shown.Overheal, shown.HpAfter));
+        Assert.Equal<string>(r.Events.OfType<ConditionEnded>().Select(e => e.ConditionId), shown.Cures);
+        Assert.Equal<string>([Catalogue.Bleeding], shown.Cures);
+        Assert.Equal(digest, StateDigest.Of(s));
+        Assert.Null(AbilityUse.Preview(R, s, H, "act.dash", new SelfTarget()).Heal);
+    }
+
+    // The share is rounded down and never below 1: of Recovery 8, 500 is 4, 499 is 3 and 1 is 1.
+    [Theory]
+    [InlineData(500, 4)]
+    [InlineData(499, 3)]
+    [InlineData(1, 1)]
+    public void The_amount_is_permille_of_Recovery_rounded_down_and_at_least_1(int permille, long amount)
+    {
+        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(
+            ClassRecordKit.Swap("abilities/abilities.json", "\"permille\": 1000", $"\"permille\": {permille}")));
+
+        Assert.Equal(amount, Ok(Scene(5), rules).Events.OfType<HealApplied>().Single().Amount);
+    }
+
+    // The heal is the use's first landing, so its cures do not end what the same use applies.
+    [Fact]
+    public void The_heal_comes_before_the_uses_own_effects()
+    {
+        var bled = R.Ability(PatchUp) with { Id = "test.bled", Effects = [new AbilityEffect(Catalogue.Bleeding, 2, null, 0)] };
+        var rules = RulesContext.Create(ItemFixtures.Repository(), abilities: [bled]);
+        var s = Edit(Scene(5), u => u with { Abilities = [.. u.Abilities, "test.bled"] });
+
+        var r = Ok(s, rules, new UseAbilityCommand(H, "test.bled", new SelfTarget()));
+
+        Assert.Equal(13, Hp(r.State));
+        Assert.Equal(Catalogue.Bleeding, Assert.Single(r.State.Effects).EffectId);
+    }
+
+    /// <summary>
+    /// A gear grant heals too (M1-17f-1 lead's call 5): the Toll-Taker's Shield's Raise given a heal of half Recovery heals 4,
+    /// raises and spends the shield's charge; at full HP the whole use is refused, the raise too, and the charge is kept.
+    /// </summary>
+    [Fact]
+    public void A_gear_grants_heal_acts_and_is_paid_by_the_item()
+    {
+        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(ClassRecordKit.Swap(
+            "abilities/abilities.json", "\"hook\": \"raise\"", "\"heal\": {\"kind\": \"healRecovery\", \"permille\": 500}, \"hook\": \"raise\"")));
+        var raise = new UseAbilityCommand(H, RaiseTests.Raise, new SelfTarget());
+        GameState Held(int hp) => InFight(Arm(rules, Calm(hp), H, null, RaiseTests.TollTakers), H, F);
+
+        var r = Ok(Held(5), rules, raise);
+
+        Assert.Equal(new HealApplied(H, HealSource.Ability, 4, 4, 0, 9), r.Events.OfType<HealApplied>().Single());
+        Assert.True(r.State.FindUnit(H)!.Budget.Raised);
+        Assert.Single(r.Events.OfType<ItemChargeSpent>());
+        AssertRefused(rules, Held(21), raise, CommandError.FullHealth);
+    }
+}
=== tests/Core.Tests/PropertyRecordTests.cs
@@ -859 +859 @@
-    // M1-20a-1: no use reads a heal block until M1-20b, so the pool would be paid and the heal dropped. The hook alone loads.
+    // M1-20b: a heal acts, so a gear grant may heal, beside a hook or alone; with neither the grant does nothing.
@@ -861,3 +861,4 @@
-    [InlineData(", \"heal\": {\"kind\": \"healRecovery\", \"permille\": 500}", false)]
-    [InlineData("", true)]
-    public void A_gear_grant_naming_an_ability_that_heals_is_refused(string heal, bool loads)
+    [InlineData(", \"hook\": \"raise\", \"heal\": {\"kind\": \"healRecovery\", \"permille\": 500}", true)]
+    [InlineData(", \"heal\": {\"kind\": \"healRecovery\", \"permille\": 500}", true)]
+    [InlineData("", false)]
+    public void A_gear_grant_naming_an_ability_that_heals_loads(string acts, bool loads)
@@ -873 +874 @@
-                $"{{\"id\": \"{Mend}\", \"kind\": \"limited\", \"cost\": \"bonus\", \"target\": {{\"shape\": \"self\"}}, \"hook\": \"raise\"{heal}, \"combatOnly\": true}}")),
+                $"{{\"id\": \"{Mend}\", \"kind\": \"limited\", \"cost\": \"bonus\", \"target\": {{\"shape\": \"self\"}}{acts}, \"combatOnly\": true}}")),
@@ -886 +887 @@
-        Assert.Contains("has a heal block", refused.Message, StringComparison.Ordinal);
+        Assert.Contains("does nothing; a granted charge acts.", refused.Message, StringComparison.Ordinal);
```

- [ ] **Step 2: Run them and see them fail.** `dotnet build tests/Core.Tests`: CS0117 for `HealSource.Ability`, CS1061 for `AbilityPreview.Heal`.
- [ ] **Step 3: Write the code.**
  - `Healing.RecoveryShare`; `Drinking` reads it for a potion. The Medicine bonus is in neither.
  - `Resolution.Heal` gives the share through `Healing.Gain` with `HealSource.Ability`. It is called where a target without a resolve is settled, before the effects and the hook, on the paid state. The events are `HealApplied`, then the end of each condition it cures.
  - `AbilityUse.Usable`: when nothing else of the action-bar stage refuses the use and the ability has a heal, `FullHealth` if the unit's HP is at its maximum. `Targetable` runs after it, so its reasons do too.
  - `AbilityUse.Preview` fills `Heal` from `Resolution.Heal` on the paid state: `Cures` are the conditions that end with the reason `Cured`. The doc of `HealPreview` says that out of combat the numbers come before the tick's own damage.
  - `PropertiesKind.NeedGrant`: the refusal `… has a heal block; a gear grant heals nothing until M1-20b.` is removed, and a heal counts, like a hook, as something the granted ability does.
  - The docs of `CommandError.FullHealth`, `HealSpec` and `HealSource` say what is now true.
- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,351**; no hash moves.
- [ ] **Step 5: Mutation checks.** Each fails, then is undone:

| Change | Failures | Named test |
|---|---|---|
| no heal | 12 | `PatchUpTests.Patch_Up_heals_exactly_Recovery_for_a_bonus_action_and_one_use` |
| no `FullHealth` | 5 | `PatchUpTests.At_full_HP_it_is_refused_and_greyed` |
| `FullHealth` before every other reason | 3 | `PatchUpTests.Every_other_action_bar_reason_comes_before_FullHealth` |
| `FullHealth` only above the maximum | 5 | `PatchUpTests.At_full_HP_it_is_refused_and_greyed` |
| the Medicine bonus counts | 16 | `PatchUpTests.Patch_Up_heals_exactly_Recovery_for_a_bonus_action_and_one_use` |
| no minimum of 1 | 2 | `PatchUpTests.The_amount_is_permille_of_Recovery_rounded_down_and_at_least_1` |
| the source is `Potion` | 5 | `PatchUpTests.Overheal_is_clamped_and_reported` |
| the preview has no heal | 2 | `PatchUpTests.Preview_equals_resolution` |
| the preview has no cures | 1 | `PatchUpTests.Preview_equals_resolution` |
| a gear grant with a heal alone is refused | 1 | `PropertyRecordTests.A_gear_grant_naming_an_ability_that_heals_loads` |
| `FullHealth` from one below the maximum | 2 | `PatchUpTests.Overheal_is_clamped_and_reported` |
| the heal comes after the use's effects | 1 | `PatchUpTests.The_heal_comes_before_the_uses_own_effects` |
| the share is rounded up | 1 | `PatchUpTests.The_amount_is_permille_of_Recovery_rounded_down_and_at_least_1` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Abilities/AbilityDefinition.cs src/Core/Abilities/AbilityUse.cs src/Core/Abilities/Preview.cs src/Core/Abilities/Resolution.cs src/Core/Combat/Healing.cs src/Core/Engine/Engine.cs src/Core/Engine/Events.cs src/Core/Items/Drinking.cs src/Core/Items/PropertyDefinition.cs tests/Core.Tests/ClassLinkTests.cs tests/Core.Tests/PatchUpTests.cs tests/Core.Tests/PropertyRecordTests.cs
git commit -m "M1-20b: a used ability's heal block heals"
```

---

### Task 4: The Vanguard holds both

**Files:**
- Modify: `content/abilities/abilities.json`, `content/classes/classes.json`; `tests/Core.Tests/AbilityChecksTests.cs`, `ClassCheckTests.cs`, `ClassLinkTests.cs`, `ClassRecordKit.cs`, `ClassRecordTests.cs`, `ClassesTests.cs`, `CreatedHeroTests.cs`, `HeroCreationTests.cs`, `PatchUpTests.cs`, `PoolRecordTests.cs`, `VanguardCheckTests.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`

**Interfaces:**
- Consumes: the hook (Task 2), the heal (Task 3).
- Produces: `ability.vanguard.onslaught`, and

```csharp
// tests: ClassRecordKit
public static (string File, Func<string, string> Edit) Ungranted(string ability);        // takes the ability out of the grants of level 1
public static (string File, Func<string, string> Edit) OnslaughtLinks(string ability);   // Onslaught's feature links another ability
```

- [ ] **Step 1: Write the failing tests.** These are all the older tests that the record, the link and the two grants change. `ability.vanguard.onslaught` stands before `patch_up` in the file, so each later index moves by one; the grants row has two more entries, first by ordinal order.

```diff
=== tests/Core.Tests/AbilityChecksTests.cs
@@ -152 +152 @@
-        Assert.Equal((AbilitiesFile, "$.abilities[23].target"), (failure.File, failure.Field));
+        Assert.Equal((AbilitiesFile, "$.abilities[24].target"), (failure.File, failure.Field));
=== tests/Core.Tests/ClassCheckTests.cs
@@ -19,0 +20,2 @@
+    private const string Onslaught = "ability.vanguard.onslaught";
+    private const string PatchUp = "ability.vanguard.patch_up";
@@ -73 +75,2 @@
-    // Each row breaks one rule of the tool, and the failure is at the key to edit.
+    // Each row breaks one rule of the tool, and the failure is at the key to edit. Patch Up is not granted here: a class
+    // without its link, or with a later one, would not load with the grant.
@@ -80 +83 @@
-        Fails(new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features[0]." + key, says, Swap(Classes, from, to));
+        Fails(new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features[0]." + key, says, Swap(Classes, from, to), Ungranted(PatchUp));
@@ -117 +120 @@
-            .. SecondClass(c => c.Replace("ability.vanguard.patch_up", "ability.test.mend", StringComparison.Ordinal)),
+            .. SecondClass(c => c.Replace($"\"{PatchUp}\", ", "", StringComparison.Ordinal).Replace(PatchUp, "ability.test.mend", StringComparison.Ordinal)),
@@ -122 +125 @@
-                new MissingRestDefensiveToolCheck(), Abilities, "$.abilities[23].heal.permille",
+                new MissingRestDefensiveToolCheck(), Abilities, "$.abilities[24].heal.permille",
@@ -136 +139 @@
-        Assert.Equal((Abilities, "$.abilities[6].heal.permille"), (failure.File, failure.Field));
+        Assert.Equal((Abilities, "$.abilities[7].heal.permille"), (failure.File, failure.Field));
@@ -161,0 +165 @@
+    // Onslaught's record loses its hook with it: an extra action is paid from a camp pool or does not load (M1-20b).
@@ -164 +168,3 @@
-        Fails(new ClassPoolsCheck(), Classes, "$.classes[0].pools", Swap(PoolsKind.File, "\"camp\"", "\"rest\""));
+        Fails(
+            new ClassPoolsCheck(), Classes, "$.classes[0].pools",
+            Swap(PoolsKind.File, "\"camp\"", "\"rest\""), Swap(Abilities, "\"hook\": \"onslaught\", ", ""));
@@ -192 +198 @@
-            .. level == 1 ? [] : new[] { Swap(Classes, "\"level\": 1, \"pool\": \"pool.surge\"", $"\"level\": {level}, \"pool\": \"pool.surge\"") },
+            .. level == 1 ? [] : new[] { Swap(Classes, "\"level\": 1, \"pool\": \"pool.surge\"", $"\"level\": {level}, \"pool\": \"pool.surge\""), Ungranted(Onslaught) },
@@ -211,0 +218 @@
+            Ungranted(Onslaught),
@@ -216,3 +223,3 @@
-    [InlineData("pool.second_wind", "\"target\"", 2, 6, "\"ability.vanguard.patch_up\" costs 2 of \"pool.second_wind\", which holds 1 at level 1 (AB 6.2).")]
-    [InlineData("pool.techniques", "\"forcedMovement\"", 3, 7, "\"ability.vanguard.press\" costs 3 of \"pool.techniques\", which holds 2 at level 1 (AB 6.2).")]
-    [InlineData("pool.techniques", "\"forcedMovement\"", 2, 7, null)]
+    [InlineData("pool.second_wind", "\"target\"", 2, 7, "\"ability.vanguard.patch_up\" costs 2 of \"pool.second_wind\", which holds 1 at level 1 (AB 6.2).")]
+    [InlineData("pool.techniques", "\"forcedMovement\"", 3, 8, "\"ability.vanguard.press\" costs 3 of \"pool.techniques\", which holds 2 at level 1 (AB 6.2).")]
+    [InlineData("pool.techniques", "\"forcedMovement\"", 2, 8, null)]
@@ -234,3 +241,3 @@
-    [InlineData("[2, 1, 2]", 1, "$.abilities[23].pool.count", "holds 1 at level 2")]
-    [InlineData("[2, 2, 1]", 1, "$.abilities[23].pool.count", "holds 1 at level 3")]
-    [InlineData("[1, 2, 2]", 1, "$.abilities[23].pool.count", "holds 1 at level 1")]
+    [InlineData("[2, 1, 2]", 1, "$.abilities[24].pool.count", "holds 1 at level 2")]
+    [InlineData("[2, 2, 1]", 1, "$.abilities[24].pool.count", "holds 1 at level 3")]
+    [InlineData("[1, 2, 2]", 1, "$.abilities[24].pool.count", "holds 1 at level 1")]
@@ -246 +253,2 @@
-                Swap(Classes, "\"trigger\": \"ownTurn\"", "\"trigger\": \"ownTurn\", \"ability\": \"ability.test.surge\""),
+                OnslaughtLinks("ability.test.surge"),
+                Ungranted(Onslaught),
@@ -258 +266 @@
-            Enumerable.Repeat("$.abilities[23].pool.count", failures),
+            Enumerable.Repeat("$.abilities[24].pool.count", failures),
@@ -271 +279 @@
-        "{\"level\": 1, \"abilities\": [\"act.attack\", \"act.dash\", \"act.disengage\", \"act.dodge\", \"act.drop_prone\", \"act.frighten\", \"act.grapple\",\n       \"act.hide\", \"act.offhand\", \"act.rally\", \"act.search\", \"act.shove\", \"act.shove_prone\", \"react.opportunity\"]}";
+        "{\"level\": 1, \"abilities\": [\"ability.vanguard.onslaught\", \"ability.vanguard.patch_up\", \"act.attack\", \"act.dash\", \"act.disengage\", \"act.dodge\", \"act.drop_prone\", \"act.frighten\", \"act.grapple\",\n       \"act.hide\", \"act.offhand\", \"act.rally\", \"act.search\", \"act.shove\", \"act.shove_prone\", \"react.opportunity\"]}";
@@ -308 +316 @@
-                Swap(Classes, "\"trigger\": \"ownTurn\"", $"\"trigger\": \"ownTurn\", \"ability\": \"{id}\""),
+                OnslaughtLinks(id),
@@ -438 +446 @@
-            Swap(Classes, "\"trigger\": \"ownTurn\"", $"\"trigger\": \"ownTurn\", \"ability\": \"{id}\""),
+            OnslaughtLinks(id),
@@ -439,0 +448 @@
+            Ungranted(Onslaught),
@@ -452 +461,2 @@
-                Swap(Classes, "\"trigger\": \"ownTurn\"", $"\"trigger\": \"ownTurn\", \"ability\": \"{id}\""),
+                OnslaughtLinks(id),
+                Ungranted(Onslaught),
@@ -455 +465 @@
-        Assert.Equal((Classes, "$.classes[1].grants[0].abilities[14]"), (failure.File, failure.Field));
+        Assert.Equal((Classes, "$.classes[1].grants[0].abilities[16]"), (failure.File, failure.Field));
=== tests/Core.Tests/ClassLinkTests.cs
@@ -17,4 +17,4 @@
-/// the records change nothing in play until their steps grant them (Patch Up 20b; Press and Hew 20d; Empower 20e). What keeps
-/// them out of play is that no unit holds one. A hand-built unit that does is another matter: a held Hew or Empower does
-/// nothing, a held Patch Up pays and heals nothing, and a held Press acts, since it is offered, paid and pushes
-/// (<see cref="A_held_Press_pushes_already_without_its_size_limit"/>).
+/// the three Techniques change nothing in play until their steps grant them (Press and Hew 20d; Empower 20e). Onslaught and
+/// Patch Up are granted since M1-20b (<see cref="VanguardKitTests"/>, <see cref="PatchUpTests"/>). What keeps the three out of play is that no unit holds
+/// one. A hand-built unit that does is another matter: a held Hew or Empower does nothing, and a held Press acts, since it is
+/// offered, paid and pushes (<see cref="A_held_Press_pushes_already_without_its_size_limit"/>).
@@ -26,0 +27 @@
+    private const string Onslaught = "ability.vanguard.onslaught";
@@ -28 +29,2 @@
-    private const string LinkText = ", \"ability\": \"ability.vanguard.patch_up\"";
+    private const string OwnLink = "\"ability\": \"ability.vanguard.patch_up\"";
+    private const string LinkText = ", " + OwnLink;
@@ -48,0 +51,5 @@
+        var surge = R.Ability(Onslaught);
+        Assert.Equal(
+            (AbilityKind.Limited, CostKind.None, new PoolUse("pool.surge", 1), TargetShape.Self, ActionHook.Onslaught, true),
+            (surge.Kind, surge.Cost.Kind, surge.Pool, surge.Target!.Shape, surge.Hook, surge.CombatOnly));
+
@@ -72,0 +80 @@
+                new(Onslaught, 1, "feature.vanguard.onslaught", null),
@@ -84 +92 @@
-        Assert.Equal([1, 2, 2, 2], ClassLinks.Of(feature, Vanguard(feature)).Select(l => l.Level));
+        Assert.Equal([1, 2, 2, 2, 1], ClassLinks.Of(feature, Vanguard(feature)).Select(l => l.Level));
@@ -92,3 +100,3 @@
-    [InlineData(PatchUp, "ability.vanguard.patch", "features[0].ability", "names no record of abilities/abilities.json")]
-    [InlineData(PatchUp, "act.dash", "features[0].ability", "spends \"no pool\", not \"pool.second_wind\"")]
-    [InlineData(PatchUp, "ability.vanguard.hew", "features[0].ability", "spends \"pool.techniques\", not \"pool.second_wind\"")]
+    [InlineData(OwnLink, "\"ability\": \"ability.vanguard.patch\"", "features[0].ability", "names no record of abilities/abilities.json")]
+    [InlineData(OwnLink, "\"ability\": \"act.dash\"", "features[0].ability", "spends \"no pool\", not \"pool.second_wind\"")]
+    [InlineData(OwnLink, "\"ability\": \"ability.vanguard.hew\"", "features[0].ability", "spends \"pool.techniques\", not \"pool.second_wind\"")]
@@ -96 +104 @@
-    [InlineData("[\"action.extra\"], \"subject\": \"self\"", "[\"action.extra\"], \"subject\": \"self\"" + LinkText, "features[2].ability", "not \"pool.surge\"")]
+    [InlineData("\"ability\": \"ability.vanguard.onslaught\"", OwnLink, "features[2].ability", "not \"pool.surge\"")]
@@ -104,15 +111,0 @@
-    // No shipped record costs nothing until Onslaught's (M1-20b), so a fixture holds that pair of the trigger rule.
-    [Fact]
-    public void An_ability_without_a_cost_has_the_trigger_ownTurn()
-    {
-        var free = Append(
-            "abilities/abilities.json",
-            "  {\"id\": \"ability.vanguard.test\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {\"id\": \"pool.surge\", \"count\": 1}, \"target\": {\"shape\": \"self\"}}");
-        const string own = "\"trigger\": \"ownTurn\"";
-        const string link = ", \"ability\": \"ability.vanguard.test\"";
-        Assert.Equal("ability.vanguard.test", Vanguard(ItemFixtures.RepositoryWith(free, Swap(Classes, own, own + link))).Features[2].Ability);
-        RefusedSaying(
-            Classes, C + "features[2].trigger", "costs none, which is not the trigger bonusAction",
-            free, Swap(Classes, own, "\"trigger\": \"bonusAction\"" + link));
-    }
-
@@ -130 +122,0 @@
-    [InlineData("ability.vanguard.patch_up")]
@@ -135 +127 @@
-        Assert.Contains(id, Vanguard(ItemFixtures.RepositoryWith(Granting(id, 1))).Grants[0].Abilities);
+        Assert.Contains(id, Vanguard(ItemFixtures.RepositoryWith(Granting(id))).Grants[0].Abilities);
@@ -145 +137 @@
-        RefusedSaying(Classes, C + "grants[0].abilities[0]", "is linked by no feature or option", Swap(Classes, "\"bonusAction\"" + LinkText, "\"ownTurn\""), Granting(PatchUp, 1));
+        RefusedSaying(Classes, C + "grants[0].abilities[1]", "is linked by no feature or option", Swap(Classes, "\"bonusAction\"" + LinkText, "\"ownTurn\""));
@@ -151 +143 @@
-            Classes, C + "grants[0].abilities[14]", "is linked by no feature or option",
+            Classes, C + "grants[0].abilities[16]", "is linked by no feature or option",
@@ -155 +147 @@
-    // --- Nothing in play changes (M1-20b, 20d and 20e edit these) ---
+    // --- What the class grants, and what it does not yet (M1-20d and 20e edit these) ---
@@ -158 +150 @@
-    public void No_class_grants_a_linked_ability_yet()
+    public void The_class_grants_the_linked_abilities_that_act()
@@ -162,3 +154,4 @@
-        Assert.Empty(Vanguard(set).Grants.SelectMany(g => g.Abilities).Intersect(linked));
-        Assert.Empty(ClassFixtures.Created(1, 1, 1).Abilities.Intersect(linked));
-        Assert.Empty(ClassFixtures.Started().FindUnit(H)!.Abilities.Intersect(linked));
+        string[] acting = [Onslaught, PatchUp];
+        Assert.Equal(acting, Vanguard(set).Grants.SelectMany(g => g.Abilities).Intersect(linked));
+        Assert.Equal(acting, ClassFixtures.Created(1, 1, 1).Abilities.Intersect(linked));
+        Assert.Equal(acting, ClassFixtures.Started().FindUnit(H)!.Abilities.Intersect(linked));
@@ -168,3 +161,3 @@
-    /// A Vanguard that a run starts holds none of the four, so a command that names one is refused and changes nothing, in a
-    /// fight and out of one. M1-20b edits this for Patch Up. The other three stay refused when they are granted, but as
-    /// <see cref="CommandError.OnHitOnly"/>: M1-20d and 20e edit this for them.
+    /// A Vanguard that a run starts holds no Technique, so a command that names one is refused and changes nothing, in a
+    /// fight and out of one. They stay refused when they are granted, but as <see cref="CommandError.OnHitOnly"/>: M1-20d and
+    /// 20e edit this.
@@ -173 +165,0 @@
-    [InlineData(PatchUp)]
@@ -177 +169 @@
-    public void A_started_Vanguard_cannot_use_a_class_ability_yet(string id)
+    public void A_started_Vanguard_cannot_use_a_Technique_yet(string id)
@@ -190 +182 @@
-    /// Press is the one record of the four that acts if a unit holds it, which only a unit built by hand does: the push of
+    /// Press is the one Technique that acts if a unit holds it, which only a unit built by hand does: the push of
@@ -200 +192 @@
-        var hero = made with { Abilities = ["ability.vanguard.press", .. made.Abilities] };
+        var hero = made with { Abilities = [.. made.Abilities.Append("ability.vanguard.press").Order(StringComparer.Ordinal)] };
@@ -238,2 +230,5 @@
-    private static (string File, Func<string, string> Edit) Granting(string id, int level) =>
-        Swap(Classes, $"{{\"level\": {level}, \"abilities\": [", $"{{\"level\": {level}, \"abilities\": [\"{id}\", ");
+    // `id` among the two that are granted, in ordinal order.
+    private static (string File, Func<string, string> Edit) Granting(string id) =>
+        Swap(
+            Classes, $"\"{Onslaught}\", \"{PatchUp}\", ",
+            string.Concat(new[] { Onslaught, PatchUp, id }.Order(StringComparer.Ordinal).Select(a => $"\"{a}\", ")));
=== tests/Core.Tests/ClassRecordKit.cs
@@ -26,0 +27,10 @@
+    /// <summary>An edit of the classes file that takes <paramref name="ability"/> out of the Vanguard's level-1 grants (M1-20b).</summary>
+    public static (string File, Func<string, string> Edit) Ungranted(string ability) => Swap("classes/classes.json", $"\"{ability}\", ", "");
+
+    /// <summary>
+    /// An edit of the classes file after which Onslaught's feature links <paramref name="ability"/> and not its own (M1-20b).
+    /// The class still grants Onslaught, which then lacks its link: give <see cref="Ungranted"/> too, unless the grants go.
+    /// </summary>
+    public static (string File, Func<string, string> Edit) OnslaughtLinks(string ability) =>
+        Swap("classes/classes.json", "\"ability\": \"ability.vanguard.onslaught\"", $"\"ability\": \"{ability}\"");
+
=== tests/Core.Tests/ClassRecordTests.cs
@@ -71 +71 @@
-    public void The_Vanguard_grants_every_universal_action_and_the_opportunity_attack()
+    public void The_Vanguard_grants_its_two_abilities_every_universal_action_and_the_opportunity_attack()
@@ -76,2 +76,8 @@
-        Assert.Equal(ItemFixtures.Repository().All<AbilityDefinition>().Select(a => a.Id).Where(id => id.StartsWith("act.", StringComparison.Ordinal)).Append("react.opportunity"), grant.Abilities);
-        Assert.Equal(14, grant.Abilities.Length);
+        Assert.Equal(
+            [
+                "ability.vanguard.onslaught", "ability.vanguard.patch_up",
+                .. ItemFixtures.Repository().All<AbilityDefinition>().Select(a => a.Id).Where(id => id.StartsWith("act.", StringComparison.Ordinal)),
+                "react.opportunity",
+            ],
+            grant.Abilities.ToArray());
+        Assert.Equal(16, grant.Abilities.Length);
@@ -147,4 +153,4 @@
-    [InlineData("\"act.attack\", \"act.dash\"", "\"act.dash\", \"act.attack\"", "grants[0].abilities[1]", "out of ordinal order")]
-    [InlineData("\"react.opportunity\"]", "\"react.other\"]", "grants[0].abilities[13]", "names no record of abilities/abilities.json")]
-    [InlineData("\"react.opportunity\"]", "\"react.opportunity\", \"react.opportunity\"]", "grants[0].abilities[14]", "appears twice")]
-    [InlineData("\"act.attack\", ", "\"ability.item.raise\", \"act.attack\", ", "grants[0].abilities[0]", "a class does not grant one")] // a shipped gear ability (cost bonus): only the gear rule can refuse it
+    [InlineData("\"act.attack\", \"act.dash\"", "\"act.dash\", \"act.attack\"", "grants[0].abilities[3]", "out of ordinal order")]
+    [InlineData("\"react.opportunity\"]", "\"react.other\"]", "grants[0].abilities[15]", "names no record of abilities/abilities.json")]
+    [InlineData("\"react.opportunity\"]", "\"react.opportunity\", \"react.opportunity\"]", "grants[0].abilities[16]", "appears twice")]
+    [InlineData("\"ability.vanguard.onslaught\", ", "\"ability.item.raise\", \"ability.vanguard.onslaught\", ", "grants[0].abilities[0]", "a class does not grant one")] // a shipped gear ability (cost bonus): only the gear rule can refuse it
@@ -164 +170,2 @@
-    [InlineData("\"trigger\": \"ownTurn\"", "\"trigger\": \"bonusAction\"", "features[2].trigger", "the feature links no ability")]
+    [InlineData("\"trigger\": \"ownTurn\"", "\"trigger\": \"bonusAction\"", "features[2].trigger", "costs none, which is not the trigger bonusAction")]
+    [InlineData("\"trigger\": \"ownTurn\",\n      \"ability\": \"ability.vanguard.onslaught\"", "\"trigger\": \"bonusAction\"", "features[2].trigger", "the feature links no ability")]
=== tests/Core.Tests/ClassesTests.cs
@@ -73 +73 @@
-        Assert.Equal([.. held.Grants[0].Abilities[..13], "react.interpose", "react.opportunity"], Classes.GrantsThrough(held, 2).ToArray());
+        Assert.Equal([.. held.Grants[0].Abilities[..15], "react.interpose", "react.opportunity"], Classes.GrantsThrough(held, 2).ToArray());
=== tests/Core.Tests/CreatedHeroTests.cs
@@ -57,0 +58,2 @@
+    [InlineData("ability.vanguard.onslaught", CommandError.None, CommandError.None)]
+    [InlineData("ability.vanguard.patch_up", CommandError.FullHealth, CommandError.FullHealth)]
@@ -94 +96 @@
-            (id == "act.dash" ? 6 : 0, id == "act.disengage", id == "act.drop_prone" ? 0 : 1),
+            (id == "act.dash" ? 6 : 0, id == "act.disengage", id is "act.drop_prone" or "ability.vanguard.onslaught" ? 0 : 1),
@@ -99,0 +102,2 @@
+    [InlineData("ability.vanguard.onslaught", CommandError.NotInCombat)]
+    [InlineData("ability.vanguard.patch_up", CommandError.FullHealth)]
=== tests/Core.Tests/HeroCreationTests.cs
@@ -128,0 +129 @@
+            "ability.vanguard.onslaught", "ability.vanguard.patch_up",
=== tests/Core.Tests/PatchUpTests.cs
@@ -33,6 +32,0 @@
-    private static Unit Hero(int hp)
-    {
-        var hero = ClassFixtures.Created(1, 1, 1);
-        return hero with { Hp = hp, Abilities = [.. hero.Abilities.Append(PatchUp).Distinct().Order(StringComparer.Ordinal)] };
-    }
-
@@ -40 +34 @@
-        GameState.Create(ClassFixtures.Field, [Hero(hp), ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H);
+        GameState.Create(ClassFixtures.Field, [ClassFixtures.Created(1, 1, 1) with { Hp = hp }, ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H);
=== tests/Core.Tests/PoolRecordTests.cs
@@ -148,2 +148,2 @@
-    /// The content abilities that spend a unit's pool: the Vanguard's own, and no other. No unit holds one until M1-20b
-    /// grants Patch Up, so the maximums above are read by no use yet (<see cref="ClassLinkTests"/>).
+    /// The content abilities that spend a unit's pool: the Vanguard's own, and no other. A level-1 Vanguard holds
+    /// Onslaught and Patch Up (M1-20b); the Techniques come in M1-20d and 20e (<see cref="ClassLinkTests"/>).
@@ -156 +156,2 @@
-                ("ability.vanguard.patch_up", "pool.second_wind"), ("ability.vanguard.press", "pool.techniques"),
+                ("ability.vanguard.onslaught", "pool.surge"), ("ability.vanguard.patch_up", "pool.second_wind"),
+                ("ability.vanguard.press", "pool.techniques"),
=== tests/Core.Tests/VanguardCheckTests.cs
@@ -280 +280 @@
-    // A feature's own ability is measured as an option's is: Onslaught, with an ability that it does not have yet.
+    // A feature's own ability is measured as an option's is: Onslaught, with a fixture ability in place of its own.
@@ -292 +292,2 @@
-                Swap(Classes, "\"trigger\": \"ownTurn\"", "\"trigger\": \"ownTurn\", \"ability\": \"ability.test.surge\""))
+                OnslaughtLinks("ability.test.surge"),
+                Ungranted("ability.vanguard.onslaught"))
@@ -308 +309,2 @@
-    // A feature's own use and a line are had from their feature's level too.
+    // A feature's own use and a line are had from their feature's level too. Onslaught is not granted here: its grant at level 1
+    // would not load with a link at level 2.
@@ -316 +318,2 @@
-            Rate(1000), Swap(Classes, $"\"{feature}\", \"level\": 1", $"\"{feature}\", \"level\": 2"), Swap(file, beside, beside + ", \"collision.enable\""));
+            Rate(1000), Swap(Classes, $"\"{feature}\", \"level\": 1", $"\"{feature}\", \"level\": 2"), Swap(file, beside, beside + ", \"collision.enable\""),
+            Ungranted("ability.vanguard.onslaught"));
@@ -495 +498,2 @@
-                Swap(Classes, "\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\"", $"\"pool\": \"pool.surge\", \"options\": [{ids}]"),
+                Swap(Classes, "\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\",\n      \"ability\": \"ability.vanguard.onslaught\"", $"\"pool\": \"pool.surge\", \"options\": [{ids}]"),
+                Ungranted("ability.vanguard.onslaught"),
```

- [ ] **Step 2: Run them and see them fail.** The build passes. `dotnet test tests/Core.Tests`: 84 fail, among them `ClassLinkTests.The_class_grants_the_linked_abilities_that_act`, `HeroCreationTests.A_created_Vanguard_holds_exactly_its_class_grants` and every `PatchUpTests` that uses the class's grant.
- [ ] **Step 3: Write the content.** The level 1 grants begin with the two abilities, in ordinal order.

```diff
=== content/abilities/abilities.json
@@ -7,0 +8 @@
+  {"id": "ability.vanguard.onslaught", "kind": "limited", "cost": "none", "pool": {"id": "pool.surge", "count": 1}, "target": {"shape": "self"}, "hook": "onslaught", "combatOnly": true},
=== content/classes/classes.json
@@ -14 +14 @@
-     {"level": 1, "abilities": ["act.attack", "act.dash", "act.disengage", "act.dodge", "act.drop_prone", "act.frighten", "act.grapple",
+     {"level": 1, "abilities": ["ability.vanguard.onslaught", "ability.vanguard.patch_up", "act.attack", "act.dash", "act.disengage", "act.dodge", "act.drop_prone", "act.frighten", "act.grapple",
@@ -21 +21,2 @@
-     {"id": "feature.vanguard.onslaught", "level": 1, "pool": "pool.surge", "effectKinds": ["action.extra"], "subject": "self", "trigger": "ownTurn"},
+     {"id": "feature.vanguard.onslaught", "level": 1, "pool": "pool.surge", "effectKinds": ["action.extra"], "subject": "self", "trigger": "ownTurn",
+      "ability": "ability.vanguard.onslaught"},
```

- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,353**; the manifest hash begins `b6fa098d`; `name-list` changes nothing. Every static check passes on the new content, `HewCeiling` and `UnlinkedClassGrant` included.
- [ ] **Step 5: Mutation checks.** The hashes are not regenerated for a mutation, so the count of each edit of the content includes `ContentHashTests` failures. The last row edits `ClassesKind.cs`. Each fails, then is undone:

| Change | Failures | Named test |
|---|---|---|
| Onslaught is not granted | 46 | `ClassLinkTests.The_class_grants_the_linked_abilities_that_act` |
| Patch Up is not granted | 50 | `ClassLinkTests.The_class_grants_the_linked_abilities_that_act` |
| Press is granted too | 38 | `ClassLinkTests.The_class_grants_the_linked_abilities_that_act` |
| Onslaught's record is not `combatOnly` | 4760 | `RepositoryContentTests.Repository_content_loads_and_passes_validation` |
| Patch Up heals 500 permille | 15 | `ClassLinkTests.The_Vanguards_ability_records_load` |
| the trigger `bonusAction` needs no linked ability | 1 | `ClassRecordTests.Feature_refusals` |

  The fourth is large because the content no longer loads: every test that reads it fails.

- [ ] **Step 6: Commit.**

```bash
git add content/abilities/abilities.json content/classes/classes.json src/Core/Content/ContentHashes.g.cs tests/Core.Tests/AbilityChecksTests.cs tests/Core.Tests/ClassCheckTests.cs tests/Core.Tests/ClassLinkTests.cs tests/Core.Tests/ClassRecordKit.cs tests/Core.Tests/ClassRecordTests.cs tests/Core.Tests/ClassesTests.cs tests/Core.Tests/CreatedHeroTests.cs tests/Core.Tests/HeroCreationTests.cs tests/Core.Tests/PatchUpTests.cs tests/Core.Tests/PoolRecordTests.cs tests/Core.Tests/VanguardCheckTests.cs
git commit -m "M1-20b: the Vanguard holds Onslaught and Patch Up"
```

---

### Task 5: The kit in play

**Files:**
- Create: `tests/Core.Tests/VanguardKitTests.cs`

**Interfaces:**
- Consumes: `ClassFixtures.Started`, `ClassFixtures.FieldSeed`, `HeroReplayTests.Canon`, `RulesContext.Create(…, pools, abilities)`, `Replay.Run`, `CommandLog`.
- Produces: the evidence of box 4, `VanguardKitTests.Onslaught_and_another_camp_spend_share_no_turn`.

- [ ] **Step 1: Write the tests.** They pass at once: two pin the limits of plan calls 5 and 7, and the others the whole of Tasks 1 to 4 on a hero as a run starts it, so the mutation checks are their proof. The script attacks unarmed, because the kit's weapon pushes the foe out of reach and the second attack is then refused `OutOfRange`.

```diff
=== tests/Core.Tests/VanguardKitTests.cs
@@ -0,0 +1,210 @@
+using Dungeon.Core.AbilityModel;
+using Dungeon.Core.Combat;
+using Dungeon.Core.Conditions;
+using Dungeon.Core.Damage;
+using Dungeon.Core.Effects;
+using Dungeon.Core.Items;
+using Xunit;
+using static Dungeon.Core.Tests.WeaponFixtures;
+
+namespace Dungeon.Core.Tests;
+
+/// <summary>
+/// Onslaught and Patch Up in play (M1-20b Task 5; VG 7.2, 7.3; AB 6.4): a Vanguard as a run starts it, kit in hand, with a
+/// tough foe on its east side. Onslaught shares a turn with no other camp spend (roadmap M1-20 Done-when), is had once per
+/// camp, and the two replay and survive a save at every command.
+/// </summary>
+public class VanguardKitTests
+{
+    private const string Onslaught = "ability.vanguard.onslaught";
+    private const string PatchUp = "ability.vanguard.patch_up";
+    private const string Rite = "test.rite";
+    private const string RitePool = "pool.test_rite";
+    private const string Bolt = "test.bolt";
+
+    private static readonly UnitId H = new(1);
+    private static readonly UnitId F = new(2);
+
+    // The shipped rules, and two more abilities that spend one more camp pool: M1's content has Onslaught's alone.
+    private static readonly RulesContext R = RulesContext.Create(
+        ItemFixtures.Repository(),
+        pools: [new(RitePool, RefillTag.Camp, _ => 1)],
+        abilities:
+        [
+            new AbilityDefinition(
+                AbilityFixtures.File, Rite, AbilityKind.Limited, new AbilityCost(CostKind.Bonus), new PoolUse(RitePool, 1),
+                new TargetSpec(TargetShape.Self, 0, 0, 0, false), null, [], [], null),
+            new AbilityDefinition(
+                AbilityFixtures.File, Bolt, AbilityKind.Limited, new AbilityCost(CostKind.Action), new PoolUse(RitePool, 1),
+                new TargetSpec(TargetShape.Single, 1, 1, 0, false), null, [new DamagePart(DamageType.Fire, 0, 0, 1)], [], null),
+        ]);
+
+    private static UseAbilityCommand Self(string id) => new(H, id, new SelfTarget());
+
+    private static GameState Fight(int hp = 21)
+    {
+        var s = ClassFixtures.Started(null, ToughFoe(2, 2, 1));
+        var u = s.FindUnit(H)!;
+        return InFight(
+            s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Hp = hp, Abilities = [.. u.Abilities, Rite] }) }, H, F);
+    }
+
+    private static GameState Ok(GameState s, Command c)
+    {
+        var r = Engine.Apply(s, c, R);
+        Assert.True(r.Ok, r.Error.ToString());
+        return r.State;
+    }
+
+    private static (long Surge, long SecondWind) Left(GameState s) =>
+        (Pools.Current(R, s, H, "pool.surge"), Pools.Current(R, s, H, "pool.second_wind"));
+
+    /// <summary>
+    /// The roadmap's box: Onslaught cannot be combined with another camp spend, whichever comes first (AB 6.4). The refused use
+    /// keeps its pool, and the next turn allows it.
+    /// </summary>
+    [Theory]
+    [InlineData(Onslaught, Rite, RitePool)]
+    [InlineData(Rite, Onslaught, "pool.surge")]
+    public void Onslaught_and_another_camp_spend_share_no_turn(string first, string second, string pool)
+    {
+        var s = Fight();
+        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, s, H, second));
+
+        s = Ok(s, Self(first));
+
+        Assert.Equal(CommandError.CampSpendUsed, AbilityUse.CheckUsable(R, s, H, second));
+        AssertRefused(R, s, Self(second), CommandError.CampSpendUsed);
+        Assert.Equal(1, Pools.Current(R, s, H, pool));
+
+        s = Ok(Ok(Ok(s, new EndTurnCommand(H)), new EndTurnCommand(F)), Self(second));
+        Assert.Equal(0, Pools.Current(R, s, H, pool));
+    }
+
+    // pin (AB 6.4; M1-10 rulings 5, step 9): an opener's camp spend is made before round 1, so its flag is clear on the striker's round-1
+    // turn, though its action is charged to that turn, and Onslaught is usable on it. M1's content cannot reach this: its one
+    // camp spender is a self ability in combat only. M2-03 and M2-04 decide it for scrolls, slots and Arts.
+    [Fact]
+    public void A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn()
+    {
+        GameState Opened(ulong seed)
+        {
+            var hero = ClassFixtures.Created(1, 1, 1);
+            hero = hero with { Abilities = [.. hero.Abilities, Bolt] };
+            return Ok(
+                GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 2, 1)], seed, hero: H),
+                new UseAbilityCommand(H, Bolt, new UnitsTarget([F])));
+        }
+
+        ulong seed = 1;
+        while (Opened(seed).Combat?.HoldsTurn(H) != true)
+        {
+            seed++;
+        }
+
+        var s = Opened(seed);
+        var budget = s.FindUnit(H)!.Budget;
+        Assert.Equal((1, false, 0L), (budget.ActionsUsed, budget.CampSpent, Pools.Current(R, s, H, RitePool)));
+
+        s = Ok(Ok(s, Self(Onslaught)), Command(H, F, AttackMode.Unarmed));
+        Assert.Equal((2, 0L), (s.FindUnit(H)!.Budget.ActionsUsed, Pools.Current(R, s, H, "pool.surge")));
+    }
+
+    // Plan call 7: Dazed gives the action or the bonus action. A bonus action after Onslaught takes the turn, so every action
+    // is denied, Onslaught's too, and the camp's one use is lost.
+    [Fact]
+    public void A_Dazed_hero_that_then_uses_Patch_Up_loses_Onslaughts_action()
+    {
+        var s = Conditions.Conditions.Insert(R, Fight(9), "cond.dazed", H, new EffectSource(F), new ConditionInsert()).Next;
+
+        s = Ok(Ok(s, Self(Onslaught)), Self(PatchUp));
+
+        Assert.Equal((0, 0), Left(s));
+        Assert.Equal(1, s.FindUnit(H)!.Budget.ExtraActions);
+        AssertRefused(R, s, Command(H, F, AttackMode.Unarmed), CommandError.ActionDenied);
+        AssertRefused(R, s, Self("act.dodge"), CommandError.ActionDenied);
+    }
+
+    // Patch Up's pool is a rest pool, so it is no camp spend and shares the turn.
+    [Theory]
+    [InlineData(Onslaught, PatchUp)]
+    [InlineData(PatchUp, Onslaught)]
+    public void Onslaught_and_Patch_Up_share_a_turn(string first, string second) =>
+        Assert.Equal((0, 0), Left(Ok(Ok(Fight(9), Self(first)), Self(second))));
+
+    // Nothing in play refills a camp pool yet, so a run has one Onslaught; a completed short rest gives back Patch Up.
+    [Fact]
+    public void A_short_rest_gives_back_Patch_Up_and_not_Onslaught()
+    {
+        // The real pool holds 1, so a second use in the same turn is NoUsesLeft and not CampSpendUsed.
+        var s = Ok(Ok(Fight(9), Self(Onslaught)), Self(PatchUp));
+        AssertRefused(R, s, Self(Onslaught), CommandError.NoUsesLeft);
+        s = Ok(Ok(s, new EndTurnCommand(H)), new EndTurnCommand(F));
+        AssertRefused(R, s, Self(Onslaught), CommandError.NoUsesLeft);
+        AssertRefused(R, s, Self(PatchUp), CommandError.NoUsesLeft);
+
+        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 90), [], 90)], false);
+        s = CombatEnd.EndIfWon(R, Harm.Deal(R, s, F, lethal).Next).Next;
+        Assert.Null(s.Combat);
+        s = Ok(s, new ShortRestCommand());
+
+        Assert.Equal((0, 1), Left(s));
+    }
+
+    // Attack, Onslaught, attack again and Patch Up, in one turn; then a turn in which Onslaught's action is gone.
+    // Unarmed, since the kit's weapon pushes the foe out of reach.
+    private static readonly Command[] Script =
+    [
+        Command(H, F, AttackMode.Unarmed),
+        Self(Onslaught),
+        Command(H, F, AttackMode.Unarmed),
+        Self(PatchUp),
+        new EndTurnCommand(H),
+        new EndTurnCommand(F),
+        Command(H, F, AttackMode.Unarmed),
+        new EndTurnCommand(H),
+    ];
+
+    // The script from a hurt hero, saved and loaded before command `cut`.
+    private static (GameState Final, List<GameEvent> Events) Play(int? cut = null)
+    {
+        var (s, events) = (Fight(9), new List<GameEvent>());
+        for (int i = 0; i < Script.Length; i++)
+        {
+            s = i == cut ? Snapshot.Load(Snapshot.Save(s)) : s;
+            var r = Engine.Apply(s, Script[i], R);
+            Assert.True(r.Ok, $"command {i}: {r.Error}");
+            events.AddRange(r.Events);
+            s = r.State;
+        }
+
+        return (s, events);
+    }
+
+    [Fact]
+    public void The_kit_replays_from_its_log()
+    {
+        var (final, events) = Play();
+        Assert.Equal(3, events.OfType<AttackRolled>().Count(e => e.Attacker == H));
+        Assert.Equal(new HealApplied(H, HealSource.Ability, 8, 8, 0, 17), Assert.Single(events.OfType<HealApplied>()));
+
+        string text = new CommandLog(ClassFixtures.FieldSeed, [.. Script]).Save();
+        var log = CommandLog.Load(text);
+        Assert.Equal(text, log.Save());
+        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(Fight(9))), log.Commands, R);
+        Assert.Equal(StateDigest.Bytes(final), StateDigest.Bytes(replayed));
+    }
+
+    // One cut is after Onslaught and before its action: the save keeps the action still to come.
+    [Fact]
+    public void The_kit_continues_identically_after_a_save_at_every_command()
+    {
+        var (final, events) = Play();
+        for (int cut = 0; cut < Script.Length; cut++)
+        {
+            var again = Play(cut);
+            Assert.Equal(HeroReplayTests.Canon(events), HeroReplayTests.Canon(again.Events));
+            Assert.Equal(Snapshot.Save(final), Snapshot.Save(again.Final));
+        }
+    }
+}
```

- [ ] **Step 2: Run the verification set.** Expected Core.Tests: **9,362**; no hash moves.
- [ ] **Step 3: Mutation checks.** Each fails, then is undone:

| Change | Failures | Named test |
|---|---|---|
| a camp spend sets no flag | 9 | `VanguardKitTests.Onslaught_and_another_camp_spend_share_no_turn` |
| a load gives no extra action | 5 | `VanguardKitTests.The_kit_continues_identically_after_a_save_at_every_command` |
| a rest refills camp pools | 10 | `VanguardKitTests.A_short_rest_gives_back_Patch_Up_and_not_Onslaught` |

- [ ] **Step 4: Commit.**

```bash
git add tests/Core.Tests/VanguardKitTests.cs
git commit -m "M1-20b: Onslaught and Patch Up in play"
```

---

### Task 6: Close-out docs

**Files:**
- Modify: `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/README.md`, `docs/roadmap/m2-full-run.md`, `docs/effects-vocabulary.md`, `content/README.md`, `docs/superpowers/specs/2026-11-18-vanguard-class-design.md` (VG), `2026-11-16-ability-resource-model-design.md` (AB), `2026-11-17-death-healing-design.md` (DH), `2026-12-09-m1-16b-rulings-design.md` (WR)

**Interfaces:** none. Line numbers are those of `b69740e`, before this task's own edits; find each place by its text. Quoted text is written as it stands here, wrapped to the file's width. Nothing may say or suggest that the owner approved a point.

- [ ] **Step 1: `m1-vertical-slice.md`, the M1-20 section (:2692-2914).**
  - In the summary (:2703-2706), "no unit holds them until M1-20b, 20d and 20e" becomes "no unit held them then (Patch Up since M1-20b; the others from 20d and 20e)", and "M1-20b: Patch Up and Onslaught (box 4)." becomes "**M1-20b (built, [plan](../superpowers/plans/2026-12-24-m1-20b-patch-up-and-onslaught.md)):** Patch Up and Onslaught (box 4; rules 38, save 26)."
  - The bracketed notes:

| Line | Edit |
|---|---|
| :2749 | "[M1-20b]" becomes "[built in M1-20b as `HealSource.Ability`, one member for every ability that heals and not Patch Up's own, since a gear grant's heal acts through the same path; `AbilityUsed.AbilityId` before it names the ability (plan call 10)]" |
| :2759 | "Onslaught's record: M1-20b." becomes "Onslaught's record: built in M1-20b." |
| :2803 | "[M1-20b to 20f]" becomes "[M1-20b: done; 20c to 20f]" |
| :2805 | "[M1-20b's notes]" becomes "[in M1-20b's notes, point 1; the refill: M2-20]" |

  - The whole M1-20b bullet (:2824-2844) is replaced by:

```markdown
- M1-20b (built): Onslaught's record, its hook and its link; an ability's `heal` block heals
  (`PatchUpTests`), a gear grant's too
  (`PatchUpTests.A_gear_grants_heal_acts_and_is_paid_by_the_item`); the Vanguard is granted both
  (`ClassLinkTests.The_class_grants_the_linked_abilities_that_act`). The
  [README notes](README.md#m1-20b-notes-for-owners) have the detail.
```

  - The M1-20c bullet gains, at its end: "Carried from M1-20b: a Dash taken as Onslaught's action after the stop is movement granted after the stop, so it counts (VG 7.4); a test there uses Onslaught for it."
  - In the M1-20d bullet (:2858), `A_started_Vanguard_cannot_use_a_class_ability_yet` becomes `A_started_Vanguard_cannot_use_a_Technique_yet`. The bullet gains, at its end: "Carried from M1-20b: the grants also edit `ClassLinkTests.The_class_grants_the_linked_abilities_that_act`, `A_linked_ability_may_be_granted_at_its_level` (its rows, and the helper `Granting`, which assumes that the two granted ids stand first and together), `A_class_ability_without_a_link_is_not_granted` and `An_onHit_ability_without_an_option_is_not_granted` (indexes); `ClassRecordTests.The_Vanguard_grants_its_two_abilities_every_universal_action_and_the_opportunity_attack` and `Grant_refusals` (indexes, and the row that puts `ability.item.raise` before Onslaught); `HeroCreationTests.A_created_Vanguard_holds_exactly_its_class_grants`; `ClassesTests.GrantsThrough_merges_the_rows_up_to_the_level_in_ordinal_order` (`Abilities[..15]`); and the index in `ClassCheckTests.Another_classs_link_does_not_count`. `ability.vanguard.empower` and `.hew` sort before `.onslaught`, so the row no longer begins with Onslaught. `CreatedHeroTests.Every_granted_action_is_usable_or_greyed_by_name` and `Every_granted_action_out_of_combat` have a row for each granted ability, and nothing enforces it: add the rows. A Technique is an `onHit` ability, so `UseAbility` refuses it when it is granted too, `OnHitOnly` in place of `UnknownAbility`."
  - The M1-20e bullet gains, at its end: "Carried from M1-20b: the grant of Empower edits the same tests as those of M1-20d, and its id sorts before Hew's."
  - Box 4:

```markdown
- [x] Onslaught cannot be combined with another camp spend (test).
  M1-20b: `VanguardKitTests.Onslaught_and_another_camp_spend_share_no_turn`,
  in both orders, with a fixture ability on a second camp pool, since
  M1's content has one camp pool. An `onslaught` record that is no camp
  spend does not load
  (`OnslaughtHookTests.A_broken_onslaught_record_is_refused`).
  Limits: a scroll read and a wand charge do not pass the unit pools
  (M2-03); a camp spend made as an opener, before round 1, does not
  count against the round-1 turn
  (`A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn`;
  M2-03 and M2-04 decide it).
```

  - In M1-21, after the bullet "Carried from M1-20a-2" (it ends with "`turnAllowance` records."): "- Carried from M1-20b: an ability with a `heal` block is refused at full HP (`FullHealth`), Bleeding or not, also when it does more than heal. Grim Resolve makes Patch Up also end one of Frightened, Dazed or Bleeding and stand the hero from Prone at no movement cost (VG 7.6; Staggered is Grim Resolve II's, M2-04), so this step decides whether a hero at full HP may then use Patch Up for the cure or the stand alone."
  - In M1-25, after the bullet "Carried from M1-19c" and before "**Done when:**" (:3506): "- Carried from M1-20b: the buttons of Patch Up and Onslaught, greyed with `FullHealth`, `ActionDenied`, `CampSpendUsed` or `NoUsesLeft` from `AbilityUse.CheckUsable`. Onslaught's `NotInCombat` comes from `AbilityUse.CheckTarget` (or `Preview`) with a `SelfTarget`: out of combat `CheckUsable` gives `None` for a `combatOnly` ability, so the bar asks both for a self ability. The label of `FullHealth` is `items.greyed.FullHealth` and those of the others are `ab.greyed.*`: read the `doc` in `naming/greyed_reasons.json`. The heal line comes from `AbilityPreview.Heal`; out of combat its numbers are before the tick's own damage. The action pip that Onslaught lights again needs a public query, which this step adds: `Turns.ActionsPerTurn` is internal, and the client does not redo its sum. Off its own turn a unit's `ExtraActions` is still last turn's, until its next turn starts. A Dazed hero that takes a bonus action after Onslaught loses the extra action: the button says so, or the bonus action is greyed. To tell Patch Up's heal from another's, read `AbilityUsed.AbilityId`, since `HealApplied.Source` says only `Ability`. The demo's hero is classless until this step, so neither ability is on screen before."
- [ ] **Step 2: `m2-full-run.md`.**
  - M2-03, before its "**Done when:**" (:161): "Carried from M1-20b: a scroll read (AB 6.4, change CN-11) and a wand charge (an item pool tagged `camp`) read and set the user's `TurnBudget.CampSpent`. Neither passes `Pools.Spend`, and `ItemPools.CheckSpend` reads no flag today. A test uses the shipped Onslaught in both orders. An opener's camp spend does not count against the striker's round-1 turn (`VanguardKitTests.A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn`): decide it before a scroll or a wand can open a fight." And to its boxes: "- [ ] A scroll read and a wand charge share no turn with Onslaught, in both orders (test); a camp spend made as an opener is decided (carried from M1-20b)."
  - M2-04, before its "**Done when:**" (:247): "Carried from M1-20b: the pools of 2, Onslaught's from level 5 and Patch Up's from level 6 (VG 7.2, 7.3), as data in `classes/pools.json`. With them the texts `feature.vanguard.onslaught.text` ("Once per camp, …") and `feature.vanguard.patch_up.text` ("Once per rest, …") are no longer exact and are reworded. An Art spends `pool.surge` and never comes with the extra action, so it is an ability of its own and not the `onslaught` hook. The pin `VanguardKitTests.A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn` is decided before an Art or a slot spell can open a fight, since both would then come with the extra action in one charged turn. `offerExcludes` keeps `timescale:surge` (VG 7.11): the rule that an `onslaught` record spends a camp pool reads the pool record, not the folded refill tag (AB 6.2), so a retagged `pool.surge` would let Onslaught share a turn with a camp spend."
  - M2-20, before its "**Done when:**": "Carried from M1-20b: a camp refills `pool.surge` and every other `camp` pool through `Pools.Refill` with `RefillTag.Camp`, which refills the `rest` pools too. Until then a run has one Onslaught." And to its boxes: "- [ ] A camp gives back Onslaught (test; carried from M1-20b)."
- [ ] **Step 3: `docs/roadmap/README.md`, stale lines.**

| Line | Edit |
|---|---|
| :3915 | append "[M1-20b: built as the shared `HealSource.Ability`, not Patch Up's own, since a gear grant's heal acts too; `AbilityUsed.AbilityId` names the ability (plan call 10)]" |
| :4186 | "Patch Up: M1-20;" becomes "Patch Up: M1-20b (built);" |
| :4214-4215 | after "slot spells on an Onslaught turn" insert " [built for unit pools in M1-20b; scrolls and wands: M2-03; one that opens the fight: M2-03, M2-04]" |
| :4329 | "Onslaught's record (M1-20b)" becomes "Onslaught's record (M1-20b, built)" |
| :4522-4523 | "no unit holds one until M1-20b]" becomes "a hero holds Patch Up and Onslaught since M1-20b]" |
| :4804 | "**Nothing changes on screen or in play: the records load since M1-20a-1, and no unit holds them until M1-20b, 20d and 20e.**" stays: it is history. Append "[Patch Up and Onslaught are held since M1-20b.]" |
| :4846 | append "[built in M1-20b: the feature links `ability.vanguard.onslaught`]" |
| :4888-4889 | at the end of the sentence append "[M1-20b kept it: both grants land in its Task 4]" |
| :4917, :4918 | "M1-20b" becomes "M1-20b (built)" |
| :4921 | "the engine parts: M1-20b to 20f" becomes "the engine parts: M1-20b (built) to 20f" |
| :4937, :4939 | "To M1-20b" becomes "To M1-20b (built)" |
| :4953-4954 | after "the step that builds level 5 rewords them" append " [M2-04; M1-20b wrote it there]" |
| :5142 | "To M1-20b" becomes "To M1-20b (built)" |
| :5358 | "**Next step to start:** M1-20c, Bar the Way of [M1-20](m1-vertical-slice.md#m1-20-vanguard-level-1-kit), once M1-20b is merged." |

  The CO 20.1, W 21.1, AR 17.1, AR 17.2 and V21 tables are not changed; tests read them by their `###` headings.
- [ ] **Step 4: The notes.** Insert this after the end of the M1-20a-2 notes (:5204) and before `### AR 17.1 on the M1 data`. The text is final but for the five places "(filled in by the lead…)".

```markdown
### M1-20b notes for owners

M1-20b ([plan](../superpowers/plans/2026-12-24-m1-20b-patch-up-and-onslaught.md)). PR: (filled in by the lead). It is the
third of seven PRs for M1-20, and the first that changes play.

**What was built.** A Vanguard now starts with two class abilities that work. **Patch Up:** a bonus action, once per rest;
the hero regains HP equal to its Recovery (8 of 21 at level 1), and Bleeding ends. **Onslaught:** once per camp, in
combat, on the hero's own turn; it costs nothing of the turn and gives one more action of any kind. **Nothing changes on
screen:** the demo's hero has no class until M1-25. Rules version 38, save version 26: older saves and command logs are
refused. Done-when box 4 of M1-20 is ticked.

**Told to the owner, decided by the lead under the standing delegation (2026-12-24).** The points below, the plan calls and
the carries are all the lead's decisions. The owner has not ruled on any of them, and each can still be changed.
1. **A Vanguard has one Onslaught for a whole M1 run.** Its pool refills only at a camp, and camps arrive in M2-20. A short
   rest gives back Patch Up, not Onslaught.
2. **Patch Up is refused at full HP,** as a potion is, so that it is not wasted. A Bleeding hero at full HP cannot use it to
   stop the bleeding. Grim Resolve (M1-21) makes this matter more, and decides it again.
3. **Onslaught is refused outside combat.** Without turns there is nothing to add an action to.
4. **Onslaught is greyed while the hero's action is denied,** as the design says: Stunned, for example. A Dazed hero, who has
   an action or a bonus action but not both, may use it if the bonus action is unused. Two consequences: a Dazed hero can
   take two actions in a turn through Onslaught; and if it uses a bonus action after Onslaught instead (Patch Up, say), both
   actions are denied and the run's one Onslaught is wasted. M1-25's button warns of it, or greys the bonus action.
5. **Onslaught may come before the first action or after it,** and between the attacks of one Attack action once a level gives
   more than one.
6. **A turn never has more than two actions.**
7. **An item may now grant an ability that heals.** No M1 item does. At full HP such an ability is refused whole, whatever
   else it does.
8. **A heal is reported as coming from an ability, not from Patch Up by name.** Earlier notes promised Patch Up a source of
   its own. An item's heal now takes the same path, so one shared source is truer; the event before it names the ability,
   and nothing of this is saved.

FYIs for the owner (no answer needed):
- The combat rules that limit something to once an action or once a turn (loading a crossbow, the off-hand attack, Nick,
  Exploit) meet a second action in play for the first time. They were built and tested for it in M1-16b.
- Onslaught shares its turn with no other camp spend. M1 has no other, so a test ability stands in for one. Two cases wait
  for M2: scrolls and wands must join the rule (M2-03), and a camp spend that opens a fight does not count against the
  hero's first turn (M2-03, M2-04).

Plan calls (the plan gives the reasons):
1. Both grants land in one commit, after both abilities act.
2. Rules 38 and save 26: the turn's extra action is saved.
3. The action count is the base and the extra action, at most 2.
4. The extra action is 0 or 1, never outside combat, never an opener's.
5. An `onslaught` record must be for the user, at no cost of the turn, in combat only, and paid from a camp pool, or it does
   not load.
6. Refused outside combat as `NotInCombat`.
7. Denied as an action is; usable before or after the first action; an open Attack action stays open.
8. No new event, no new command, no change in the client.
9. `FullHealth` is the last reason of the action-bar stage; the target stage's reasons, `NotInCombat` among them, come after.
10. The heal's source is `Ability`, for every ability that heals. The carries of M1-18a asked for a member of
    Patch Up's own.
11. A gear grant's heal acts.
12. The heal comes before the use's own effects.
13. The preview shows the heal; out of combat, before the tick's own damage, as a potion's does.
14. The Medicine bonus is not counted; a potion and an ability round the same way.
15. The rules that count actions needed no change.

Rulings made while building: (filled in by the lead; "none" if none).

Behaviour changes:
- A created or started Vanguard holds 16 abilities, not 14.
- `UseAbility` with an ability that heals can be refused `FullHealth`, which only a potion gave before.
- `HealApplied.Source` may be `Ability`.
- A gear property may grant an ability with a `heal` block; it was refused at load.
- A unit built by hand that held Patch Up paid and healed nothing before; it heals now.

Test numbers that moved:
- Renamed: `PersistenceTests.The_save_version_is_twenty_five` → `..._twenty_six`;
  `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty_seven` → `..._thirty_eight`;
  `ClassRecordTests.The_Vanguard_grants_every_universal_action_and_the_opportunity_attack` →
  `The_Vanguard_grants_its_two_abilities_every_universal_action_and_the_opportunity_attack`: 14 → 16;
  `ClassLinkTests.No_class_grants_a_linked_ability_yet` → `The_class_grants_the_linked_abilities_that_act`;
  `ClassLinkTests.A_started_Vanguard_cannot_use_a_class_ability_yet` → `A_started_Vanguard_cannot_use_a_Technique_yet`;
  `PropertyRecordTests.A_gear_grant_naming_an_ability_that_heals_is_refused` →
  `A_gear_grant_naming_an_ability_that_heals_loads`.
- Deleted: `ClassLinkTests.A_held_Patch_Up_heals_nothing_yet` and `An_ability_without_a_cost_has_the_trigger_ownTurn` (the
  shipped record is that case now).
- Rows removed: Patch Up's in `ClassLinkTests.A_linked_ability_may_be_granted_at_its_level` and in the renamed
  `A_started_Vanguard_cannot_use_a_Technique_yet`. The class grants it, and `CreatedHeroTests` has the rows of both abilities.
- The end of a budget's saved JSON, now `"extraActions"`, in ten lines of `CombatStartTests`, `DisengageTests`,
  `MovementCostTests`, `RaisedBudgetTests` and `TurnBudgetStateTests`.
- The tests that repeat the grants row, Onslaught's feature or an ability's index: `AbilityChecksTests`, `ClassCheckTests`,
  `ClassLinkTests`, `ClassRecordTests`, `ClassesTests`, `CreatedHeroTests`, `HeroCreationTests`, `PoolRecordTests`,
  `VanguardCheckTests`.
- New files: `ExtraActionsBudgetTests`, `OnslaughtHookTests`, `PatchUpTests`, `VanguardKitTests`.

Versions and evidence: rules 38, save 26, `GenVersion` 1; the manifest hash moved with `abilities.json` and `classes.json`,
and neither of the other two did; the name list did not move (2,897 entries, 344 retired). Core.Tests 9,296 → 9,362 (by task: 9,306,
9,330, 9,351, 9,353, 9,362, 9,362); Analyzers.Tests 308.

Implements, so far:

| Id | Built in M1-20b | Left |
|---|---|---|
| VG 7.2 | Patch Up in play | its pool of 2: M2-04; Grim Resolve: M1-21; Stubborn Breath: M2-04 |
| VG 7.3 | Onslaught in play: the base option | its pool of 2, the Arts and `CampOptionBound`: M2-04; the refill: M2-20 |
| AB 6.4 | an extra action is a camp spend by its record | scroll reads and wand charges: M2-03 (with a box); a camp spend as an opener: M2-03, M2-04 |
| DH 12.1 | an ability's `heal`, for its user | heals of an ally: M2-05 to M2-08 |
| VG 11 | Patch Up 1, Onslaught 1 | Bar the Way, Techniques, Momentum: M1-20c to 20f |

Carries, each also in its step:
- To M1-20c: a Dash from Onslaught after a Bar the Way stop counts.
- To M1-20d and M1-20e: the tests that pin what is granted (the step lists them).
- To M1-21: Grim Resolve and the refusal at full HP.
- To M1-25: the two buttons and where each reason comes from, the heal line, the Dazed warning, and a public query for the
  action pip.
- To M2-03: scrolls and wands join the camp spend rule, with a Done-when box.
- To M2-04: the pools of 2, with the two texts reworded; an Art is not the `onslaught` hook; the opener's camp spend;
  `timescale:surge` stays excluded.
- To M2-20: a camp gives back Onslaught, with a Done-when box.

Deferred, no step named: (filled in by the lead; "none" if none).

Deferred minors of the task reviews, by task. None changes what ships: (filled in by the lead from each task's review).

Final review: (filled in by the lead).

Refs #23. The issue stays open until M1-20f. Next step after merge: M1-20c (Bar the Way).
```

- [ ] **Step 5: The specs.** Each is an "As built" note; no rule changes.
  - VG 7.2, at its end: "**As built in M1-20b:** `ability.vanguard.patch_up` heals through `Healing.Gain`, so Bleeding ends. It is refused at full HP, as a potion is. Out of combat it is a tick."
  - VG 7.3, after "**Denial:** …", as a bullet: "**As built in M1-20b:** `ability.vanguard.onslaught` has the hook `onslaught`, which sets the turn budget's `extraActions` to 1; a turn has at most two actions. It is `combatOnly`, and a record with the hook must spend a camp pool. It may be used before or after the first action. A Dazed unit whose bonus action is unused may use it: it then has two actions and no bonus action, or its bonus action and no action."
  - AB 6.4, at its end: "**As built in M1-20b:** Onslaught is the first class ability that spends a `camp` pool. The rules context refuses an extra action that another kind of pool pays for. Scroll reads and wand charges join the flag in M2-03. A camp spend made as an opener falls before round 1 and leaves the flag clear on the striker's round-1 turn."
  - DH 20.4 (:2136-2140): "`source` is `potion` or, since M1-18b, `rest`; M1-20 appends its own." becomes "`source` is `potion`, `rest` (since M1-18b) or `ability` (since M1-20b: Patch Up, or a gear grant that heals; the `AbilityUsed` before it names which)."
  - WR, WA-38 (:365), at the end of its third cell: " **M1-20b:** `Turns.ActionsPerTurn` adds Onslaught's extra action, so two actions in a turn are reachable in play." And ruling 8 (:490-493): "fixture-only in M1 (WA-38, WA-54)." becomes "fixture-only until Onslaught (M1-20b) gives a turn its second action (WA-38, WA-54)."
- [ ] **Step 6: `content/README.md` and the vocabulary.**
  - `abilities/abilities.json` (:9): after "+2 in its shield part until its own next turn starts." add " The `onslaught` hook (M1-20b) gives its user one more action this turn; it needs a self target, the cost `none`, `combatOnly` and a `camp` pool, and no `resolve`." After "beside no `damage` or `resolve`." add " A use heals before its effects and hook, and is refused at full HP (M1-20b)." The last sentence, "The four `ability.vanguard.*` records (M1-20a-1) have no name string of their own; no unit holds them until M1-20b, 20d and 20e.", becomes "The five `ability.vanguard.*` records have no name string of their own; the Vanguard is granted Onslaught and Patch Up (M1-20b), and the three Techniques from M1-20d and 20e."
  - `items/properties.json` (:24): "that has effects, a resolve, forced movement or a hook other than `none`, and no `heal` until M1-20b (M1-20a-1)," becomes "that has effects, a resolve, forced movement, a `heal` (M1-20b) or a hook other than `none`,".
  - `naming/greyed_reasons.json` (:33): after "and the drinker is at its maximum HP." add " Since M1-20b `FullHealth` is also the refusal of an ability that heals; its row and its string `items.greyed.FullHealth` stay."
  - `docs/effects-vocabulary.md:408`: "and what they do arrives in M1-20b to 20f" becomes "and what they do arrives in M1-20b (Patch Up and Onslaught, built) to 20f".
- [ ] **Step 7: Look for stale lines.**

```bash
grep -rn --exclude-dir=bin --exclude-dir=obj "M1-20b" src tests content/README.md docs/effects-vocabulary.md docs/roadmap docs/superpowers/specs
grep -rnE "A_held_Patch_Up_heals_nothing_yet|No_class_grants_a_linked_ability_yet|cannot_use_a_class_ability_yet" src tests docs/roadmap docs/superpowers/specs
```

  Every hit of the first says that something is built, or that something was carried from it, or is history in the M1-20a-1 and M1-20a-2 notes, with its bracket or as the closing line "Next step after merge: M1-20b" (:5204). The second finds only the "Test numbers that moved" of the new notes.
- [ ] **Step 8: Run the verification set.** Expected Core.Tests: **9,362**, unchanged.
- [ ] **Step 9: Commit.**

```bash
git add docs/roadmap/m1-vertical-slice.md docs/roadmap/README.md docs/roadmap/m2-full-run.md docs/effects-vocabulary.md content/README.md docs/superpowers/specs/2026-11-18-vanguard-class-design.md docs/superpowers/specs/2026-11-16-ability-resource-model-design.md docs/superpowers/specs/2026-11-17-death-healing-design.md docs/superpowers/specs/2026-12-09-m1-16b-rulings-design.md
# and, if the lead has not committed it: git add docs/superpowers/plans/2026-12-24-m1-20b-patch-up-and-onslaught.md
git status --short   # every line left is under dungeon-ttrpg/addons/godot_ai
git commit -m "M1-20b: close-out docs"
```

The lead fills in the marked places, opens the PR with the "told to the owner" list and the line that older saves are refused (save 26), and turns on Auto-fix for the PR (never auto-merge). The PR says "Refs #23". The labels are `M1` and `roadmap-step`. In issue #23 the lead adds a line for M1-20b to the list of PRs and a comment with the evidence, and, once the PR is open and the evidence is posted, ticks "Onslaught cannot be combined with another camp spend (test)" with the roadmap box's test names. (The boxes of M1-20a-2, merged as #143, were still open there when this plan was written.) The user merges; the branch `m1-20b-patch-up-onslaught` is kept.
