# M1-19c Kit and Run Start Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a run can start with a created Vanguard that holds its approved kit, 15 coin and 2 supply. The kit is a content record that ten checks guard, its issue is a fixed list of events, and creation can preview it. This is the last of M1-19's three PRs: it ticks Done-when boxes 2 and 3, and issue #22 can close.

**Architecture:** `classes/kits.json` holds one `KitDefinition` per class. One pure query, `Kits.Problems`, says everything that is wrong with a kit; the static checks report it and `Kits.Issue` refuses on it, so the two cannot disagree. `Kits.Issue` and `RunStart.Begin` are setup functions, not commands: they fold existing events (`ItemCreated`, `ItemMerged`, `CoinChanged`, `SupplyChanged`) through `InventoryFold.Apply` and return them. `RunStart.Preview` reads a throwaway started state, so the preview cannot drift from the run. There is no new event, command, fold case, state field or random stream.

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), xUnit (`tests/Core.Tests`), JSON content (`content/`), a Godot 4 C# client (`dungeon-ttrpg/`, not touched).

**Base:** branch `m1-19c-kit`, HEAD `5ea3798`. Rules 36 → **37** (Task 2); save stays **25**; `GenVersion` stays 1. Core.Tests 8,786 → **8,939**; Analyzers.Tests 308, unchanged.

**Split of M1-19:** 19a (merged, PR #139): records and checks, boxes 1 and 4. 19b (merged, PR #140): the hero. **19c (this plan), one PR of 7 tasks: boxes 2 and 3.**

**Prototype:** every signature, content record, refusal text, event list, expected value and test count below was compiled and passed, task by task, in a scratch copy of `5ea3798`. The mutation counts come from the finished prototype. Of Task 7, only the comments and the two ticks were run there; no test reads the other files it edits, but for the README sections that Task 7 leaves unchanged.

**Spec** (under `docs/superpowers/specs/` unless said otherwise):

| Short | File | Sections |
|---|---|---|
| SK | `2026-11-23-starting-kits-design.md` | 4.1, 4.2, 4.6, 5.1, 9.1, 9.2, 10 |
| ITEMS | `2026-11-16-items-inventory-design.md` | 5.1, 18.1 |
| VG | `2026-11-18-vanguard-class-design.md` | 5.5, 7.1, 7.14 |
| CL | `2026-11-17-classes-concepts-design.md` | 7.4, 12.1, 12.2 |
| AR | `2026-11-17-armour-design.md` | 7.1, 11 (AR-20) |
| W | `2026-11-17-weapons-design.md` | 7.2, 11.1 |
| CN, DH | `2026-11-17-consumables-design.md`, `2026-11-17-death-healing-design.md` | 7.2, 18.1; HE-1 |
| RM, RMR | `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/README.md` | M1-19; the M1-19a and M1-19b notes |

## Global Constraints

- **Analyzers DUN001-DUN012 and warnings are errors** in `src/Core`: no `float`/`double`/`decimal`, no `System.Random`, no `Dictionary` or `HashSet`, no `GetHashCode`, ordinal string compares and sorts only, `checked` arithmetic, no `#pragma`. Every public member has an XML doc comment.
- **Versions:** `RulesVersion.Current` becomes 37 in Task 2, the first task that can produce a new state, and does not move again. `Snapshot.CurrentVersion` stays 25.
- **The kit, exactly:** set A `item.weapon.warhammer` and `item.shield.shield`; set B `item.weapon.greataxe`; armour `item.armour.chain_mail`; belt slot 0, 2 × `item.potion.healing`; `coinStart` 15; `acFloor` 16. No pack, no trinket.
- **The opening events, exactly nine, in this order:** `ItemCreated` 1 warhammer (set A main), 2 shield (set A off), 3 greataxe (set B main), 4 chain mail (armour), 5 potion (belt 0; stack 3, spent 2), 6 potion (belt 1; stack 3, spent 2); `ItemMerged(6, 5, 1)`; `CoinChanged(15, Kit)`; `SupplyChanged(2, Start)`. Every instance has origin `{kit, 0}` and `EverHeld` true. The next item id is 7.
- **The started default Vanguard:** HP 21, Recovery 8, ability difficulty 13, speed 5, AC 18 with set A and 16 with set B. With Strength 0 or -1 it is Strained: speed 3, same AC.
- **A warning never blocks** (SK 4.6). Only the class's suggested array can make a kit refused; a hero's own array cannot.
- **Client number, in the tuning file:** `heroKitPotions` 2 (DH-37; the loader takes 1 to `stackMax.potion`, and any value but 2 needs the client). **Code constants:** `Kits.HeroCoinStart` 15, `Kits.LowestLegalPartyAc` 11.
- **Nothing in play calls `RunStart` in this PR** but tests: the demo does from M1-25, generation from M1-27. No document may say a real run has a kit yet.
- **Generated files are never edited by hand:** `src/Core/Content/ContentHashes.g.cs`, `src/Core/Random/StreamHandles.g.cs`, `content/naming/*.json`.
- **Never touch `dungeon-ttrpg/`,** above all `dungeon-ttrpg/addons/godot_ai`, which holds the user's uncommitted changes. Stage explicit paths only; never `git add -A`, `git add .` or `git commit -a`; never stash or restore.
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

| After task | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| Core.Tests | 8,833 | 8,871 | 8,911 | 8,925 | 8,934 | 8,939 | 8,939 |
| `ContentHashes.g.cs` | moves | - | moves | - | moves | - | - |

`StreamHandles.g.cs` and the name list (2,897 entries, 344 retired) never move. `ContentHashes.g.cs` belongs in the commit of Tasks 1, 3 and 5.

A **mutation check** makes one change to the code, sees tests fail, and undoes it. It runs with this filter, which holds 252 tests when the PR is finished; the failure counts in the tasks are of those 252. At an earlier task fewer tests exist, so only the tests named must fail there.

```bash
dotnet test tests/Core.Tests --filter "FullyQualifiedName~Kit|FullyQualifiedName~V21|FullyQualifiedName~RunStart|FullyQualifiedName~CreationPreview|FullyQualifiedName~ArchitectureTests"
```

## Review Focus

Five ways this PR could be wrong while the ordinary tests still pass. Each has its own test, in the task that owns it.

| # | Failure | Test | Task |
|---|---|---|---|
| 1 | Issue refuses, or trims, the kit of a player who rearranged the array: a warning became a gate. The default hero never shows it | `KitIssueTests.A_Strained_arrangement_is_still_issued_whole`; `KitIssueStableTests.The_issue_is_blind_to_the_array_and_the_skills` | 2, 5 |
| 2 | Kit pieces go in in another order or with another origin or `EverHeld`. Every final slot still looks right, but item ids differ, and so does everything keyed on them | `KitIssueTests.The_Vanguard_kit_is_issued_as_eight_events_in_creation_order`, `Every_kit_instance_has_origin_kit_floor_0_and_is_ever_held` | 2 |
| 3 | A V21 check passes because it can no longer see the fault: it builds the rules from files missing in its `Reads`, or throws on content the rules refuse. The shipped kit passes either way | `ArchitectureTests.ContentFiles_names_every_file_the_rules_are_built_from`; `V21CheckTests.Content_the_rules_refuse_is_one_failure_a_check` and a failing fixture for each check | 1, 3 |
| 4 | The run start writes something that no event says (a tick, a stream, HP), so a replay from the events differs | `RunStartTests.The_events_alone_rebuild_the_started_state` | 4 |
| 5 | The preview shows numbers the run does not have, such as set B's AC read with set A in hand | `CreationPreviewTests.The_preview_equals_the_run_start_in_every_arrangement` | 6 |

## V21 (a) to (e): where each clause is held

SK 9.2's M1 clauses. This is the table that Task 3 puts into `docs/roadmap/README.md`, and `V21CheckTests.Every_V21_M1_clause_is_a_check_a_refusal_or_a_named_deferral` reads it there.

| Clause | Rule | Kind | Where |
|---|---|---|---|
| (a) `KitMundane` | VP 0, mundane, no rolled line | check | `V21.KitMundane`: each weapon, shield and armour is `mundane`; the loader gives a mundane item no `base`, property or signature. The healing potions are `common` (CN 7.2) and clause (b)'s |
| (b) `KitHealing`, hero | 2 potions in one belt slot | check + refusal | `V21.KitHealing`: the belt is one stack of a healing potion, as many as `heroKitPotions` in `items/inventory.json`; a stack above its size, a second stack of one item and a belt with no free slot for the merge are load refusals |
| (b) `KitHealing`, recruit | 1 potion | deferral | M2-21 (companion kits; `ownerKind` `companion` is refused at load until then) |
| (c) `KitNoTrinket` | no trinket | check + refusal | `V21.KitNoTrinket`: no piece is a trinket; the belt cannot hold one (a trinket is never beltable, ITEMS 5.2, and a belt item that is not beltable is a load refusal); a `trinket` key is refused at load |
| (c) `KitPackEmpty` | the pack is empty | refusal | a `pack` key is refused at load, and `KitIssueTests.The_kit_leaves_the_pack_empty_and_one_belt_slot_free` reads the pack after issue |
| (c) `KitCoin`, hero | `coinStart` is 15 | check + refusal | `V21.KitCoin`: `coinStart` is present and 15 (`Kits.HeroCoinStart`); a negative one is refused at load |
| (c) `KitCoin`, companion | no `coinStart` | deferral | M2-21 (companion kits) |
| (d) `KitSetLegal` | each set is legal under W 11.1; no stacked gear | check | `V21.KitSetLegal`: `Inventory.CheckSet` accepts each set; a slot names one item by the record's shape |
| (d) `KitTrained` | trained, and no Strain at the suggested array | check | `V21.KitTrained`: every weapon, shield and armour; `Kits.Issue` asks `Armour.CanWear` again |
| (d) `KitTwoTypes` | at least 2 physical damage types | check | `V21.KitTwoTypes`: over the weapons of both sets; a shield's bash is not counted (SK 5's lists) |
| (d) `KitVerbPerSet` | a usable weapon verb in each set, in its layout | check | `V21.KitVerbPerSet`: `WeaponAttack.VerbOf` for the weapon in its hand; Nick counts in the off hand only |
| (d) `KitVerbPerSet`, on-hit | on-hit where a class feature reads it | deferral | M1-21 (Practised Hand's record); `KitRecordTests.Both_Vanguard_sets_carry_an_on_hit_verb` pins the content until then |
| (d) `KitVerbPerSet`, focus and `fallbackOnly` | a focus's verb counts; a `fallbackOnly` set is exempt | deferral | M2-09 (the kits that have them); the `fallbackOnly` key is refused at load |
| (d) `KitHasFallbackDamage` | a fallback damage type | check | `V21.KitHasFallbackDamage`: a weapon deals one of the class's `fallbackDamageTypes` |
| (e) `KitAcFloor`, the number | `acFloor` ≥ 11 | check + refusal | `V21.KitAcFloor`: present and at least 11 (`Kits.LowestLegalPartyAc`); below 1 is a load refusal |
| (e) `KitAcFloor`, suggested | the suggested array reaches it | check | `V21.KitAcFloor`: the better set's AC |
| (e) `KitAcFloor`, arrangements | sustained AC ≥ 11 over every legal arrangement | check | `V21.KitAcFloor`: the better set's AC in each distinct arrangement of the spread (360) |

The failing fixture of each check, all in `V21CheckTests`:

| Check | Test |
|---|---|
| `V21.KitMundane` | `A_notable_weapon_fails_KitMundane`, `A_notable_armour_fails_KitMundane` |
| `V21.KitHealing` | `Another_number_of_potions_fails_KitHealing`, `KitHealing_reads_the_number_from_the_tuning`, `An_empty_belt_fails_KitHealing`, `A_second_belt_slot_fails_KitHealing`, `Another_consumable_fails_KitHealing` |
| `V21.KitNoTrinket` | `A_trinket_fails_KitNoTrinket` |
| `V21.KitCoin` | `Another_coin_fails_KitCoin` |
| `V21.KitSetLegal` | `A_shield_beside_a_two_handed_weapon_fails_KitSetLegal` |
| `V21.KitTrained` | `Untrained_armour_or_shield_fails_KitTrained`, `Untrained_weapons_fail_KitTrained_alone`, `Strain_at_the_suggested_array_fails_KitTrained_alone` |
| `V21.KitTwoTypes` | `One_damage_type_fails_KitTwoTypes` |
| `V21.KitVerbPerSet` | `A_dagger_alone_fails_KitVerbPerSet` |
| `V21.KitHasFallbackDamage` | `No_fallback_damage_type_fails_KitHasFallbackDamage` |
| `V21.KitAcFloor` | `An_acFloor_too_low_missing_or_not_reached_fails_KitAcFloor`, `An_arrangement_below_eleven_fails_KitAcFloor`, `KitAcFloor_asks_the_AC_only_of_a_legal_trained_kit` |

## Plan calls

1. **`KitPackEmpty` is a load refusal, not a check.** A kit record has no `pack` key, so no kit that loads could fail a check. The refusal and a test of the pack after issue hold it. `KitNoTrinket` is a check, because a kit that names a trinket item in a hand does load. It does not ask about the belt: a trinket is never beltable (ITEMS 5.2), and the loader refuses a belt item that is not, so the question could never fail. That makes ten static checks.
2. **`KitMundane` asks only for the rarity.** The loader already refuses a mundane item with a base, a property or a signature, so asking again could never fail (a prototype mutation showed it).
3. **`KitMundane` covers weapons, shield and armour.** The Healing Potion is `common` (CN 7.2), and `KitHealing` holds it.
4. **A shield's bash is neither a damage type nor a verb of the kit.** SK 5 lists the types of the longsword-and-shield kit as slashing and piercing only, and SK 9.2 (d) asks for a weapon or focus verb.
5. **A set of a focus alone reports `NoVerb` until M2-09.** No M1 focus verb exists, and M1 ships no such kit. The clause is a named deferral.
6. **`RulesContext.FindKitOf(classId)`** is the lookup, like the other `Find` methods. A class with no kit loads; `RunStart.Begin` refuses it by name, and `KitRecordTests.Every_built_class_has_one_kit` pins the repository. SK names no check for it.
7. **A kit needs one belt slot more than its stacks** when one holds two doses or more. The fold refuses a second item in a held slot, so each later dose is created in the first free belt slot and merged into the stack (RM, "Carried from M1-15a").
8. **`Issue` asks `Problems` at the class's suggested array and `Armour.CanWear` for the hero itself.** Any problem at the suggested array refuses the issue, not only an illegal set or untrained armour or shield: one list serves the checks and `Issue`, so no second "which kinds block" rule can drift. It is what the M1-19a carry says ("throws on a non-empty list"), and such a kit is a content defect that V21 reports too. Strain at the hero's own array is never asked and never blocks (decisions-19c, amendment after the plan critique).
9. **`KitAcFloor` skips its two AC questions when the kit is illegal, untrained or Strained at the suggested array.** Checks run in no order, so the condition is inside the check. The number itself is always checked.
10. **AC is the better of the two sets** (AR-20: "the best sustained AC it can reach").
11. **The arrangements are the 360 distinct ones** of a spread with one value twice, from a new `HeroCreation.Arrangements`. The skills do not enter: the blindness test takes the 360 arrays and the 20 ordered skill pairs apart, not their product.
12. **Rules 37 comes in Task 2,** where the first new state can arise. No command's outcome changes.
13. **`Problems` and `Begin` use unit id 1,** so an entry for unit 1 in a training test seam applies to them. The seams are fixtures only.
14. **The full-HP assertion in `Begin` has no failing test.** No M1 item or armour can move maximum HP, so no fixture reaches it. It stays as the guard the roadmap asks for.
15. **`ClassFixtures.Created` stays the bare hero;** the kitted one is `ClassFixtures.Started`. The map and seed of the created hero's scenes, written twice in 19b (a deferred minor), move to `ClassFixtures.Field` and `FieldSeed`, with a line that says the tests depend on the seed.
16. **The preview has no attack, damage, verb or warning.** The roadmap names speed and both ACs, SK 4.6 the sets, armour, potions, coin and supply, and the 19b notes HP, Recovery and difficulty. Creation warnings are M2-09's.
17. **No shared cache for the checks.** All ten take about 21 to 24 ms together, 14 to 16 ms of it the 360 arrangements (warm; about 80 ms on the first run of a process). They run under `dotnet test` only.
18. **The V21 rows have no `deps`,** as every row has none today. SV's "V7s → V21s" edge is held by the build tiers, and a `V7.NameRegistry` dep comes with clause (g) in M2-09, the first that compares names.
19. **A kit's `classId` says whose kit it is.** It is no requirement on content (CL 12.2), so `ClassGatedContent` does not read `classes/kits.json`.
20. **Three `KitIssueStable` tests have no mutation here:** equal inputs, save and load, and reloaded content. Only state outside the inputs (a static counter, a field the save leaves out, the file order) can fail them, and this PR adds none.

## Carries out

Each goes into its step's section in Task 7.

- **To M1-21** (`m1-vertical-slice.md`): the on-hit half of `KitVerbPerSet`, read from Practised Hand's record. `KitRecordTests.Both_Vanguard_sets_carry_an_on_hit_verb` pins the content until then. It is also a Done-when box there, because box 2 is ticked without it. The level 2 and 3 rows of VG 5.5, beside `RunStartTests.The_started_Vanguard_matches_VG_5_5_at_level_1`.
- **To M1-22:** `Kits.LowestLegalPartyAc` (11) becomes data with the AC envelope.
- **To M1-25:** the demo starts through `RunStart.Begin`, with its foes as `others`. `Begin` returns the nine opening events; the demo decides whether to show them (quiet in `GameController` until then).
- **To M1-27:** the pipeline calls `RunStart.Begin` before F1 generation (GS0). `HeroInputs` gets its canonical and JSON forms, as 19b carried.
- **To M1-33:** the replay header holds the hero inputs (M1-27 gives them their forms, M1-33 writes the header) and `GenInputs` the kit, and `KitIssueStable` then replays from the stored header; the loot ledger puts `CoinChanged{kit}` on its own line; V21 (f) `KitDueStrictUpgrade`. The ledger reads `CoinSource.Kit`, so `ArchitectureTests.Only_Kits_names_the_kit_channel_and_the_kit_coin` gains the ledger's file there; the rule it keeps is that only `Kits` creates with them.
- **To M1-37:** the creation screen builds the gear strip of SK 4.6 for the Vanguard (SK 10's M1 row) from `RunStart.Preview`, with display strings for the role word, the hand-off line and the words for potions, coin and supply; no text writes a number as a literal (SK 4.2). Which of its numbers the M1 card shows is a question for that step. The spec's default is SK 4.6's run-1 strip: silhouette, role word, AC and the hand-off line, the rest on inspect. M1 has no `uiMemory`.
- **To M1-END:** its line "V21 (a)–(f)" is read with (b) recruit and (c) companion at M2-21, and (d)'s focus and `fallbackOnly` at M2-09, and with (d)'s on-hit half, which M1-21's Done-when box closes.
- **To M2-09** (`m2-full-run.md`): `creationPickId` and one kit per creation pick; `fallbackOnly` and its exemption; the focus verb; `lootLanes`; the display fields, refused until then; creation warnings from `Kits.Problems` at the hero's own array; a `V7.NameRegistry` dep with V21 (g).
- **To M2-21:** companion kits (`ownerKind` `companion`, `companionKitId`), `recruitKitPotions` 1, no `coinStart`; issue on hire, with `boundToUnitId`.
- **To M3-03** (`m3-between-runs.md`): kit variants are kit records too, so "a class has one kit" loosens there; V21 (k) and (l), as its Done-when says. (l) reads SK-12's placement, which is M3-04's, so M3-03's planner decides whether (l) moves with it. **To M3-04:** the heirloom placement that leaves a kit piece unissued (SK-12).
- **To M4-02** (`m4-breadth.md`): `chassisOnly`, refused until then.

## File map

| File | Holds | Task |
|---|---|---|
| `content/classes/kits.json` (new) | the Vanguard's kit | 1 |
| `content/items/inventory.json`, `src/Core/Items/InventoryTuning.cs` | `heroKitPotions` | 1 |
| `src/Core/Classes/KitDefinition.cs` (new), `src/Core/Content/ContentKind.cs` | the record and its loader | 1 |
| `src/Core/Effects/RulesContext.cs` | `FindKitOf`, `ContentFiles` | 1 |
| `src/Core/Classes/Kits.cs` (new) | `Problems`, `ArmourClasses`, `Issue` | 2 |
| `src/Core/Classes/HeroCreation.cs` | `Arrangements` (2); `ScoresText` internal (3) | 2, 3 |
| `src/Core/Run/Versions.cs` | rules 37 | 2 |
| `src/Core/Validation/Checks/V21Checks.cs` (new), `src/Core/Validation/StaticChecks.cs`, `content/registry/checks.json` | the ten checks and their rows; the test row (5) | 3, 5 |
| `src/Core/Run/RunStart.cs` (new) | `Begin` (4); `Preview` (6) | 4, 6 |
| `docs/roadmap/README.md` | the V21 table (3); the notes (7) | 3, 7 |
| `tests/Core.Tests/{KitFixtures,KitRecordTests,KitProblemTests,KitIssueTests,V21CheckTests,RunStartTests,KitIssueStableTests,CreationPreviewTests}.cs` (new) | the tests | 1-6 |

---

### Task 1: The kit record

**Files:**
- Create: `content/classes/kits.json`, `src/Core/Classes/KitDefinition.cs`, `tests/Core.Tests/KitFixtures.cs`, `tests/Core.Tests/KitRecordTests.cs`
- Modify: `content/items/inventory.json`, `src/Core/Items/InventoryTuning.cs`, `src/Core/Content/ContentKind.cs`, `src/Core/Effects/RulesContext.cs`, `tests/Core.Tests/ItemContentTests.cs`, `tests/Core.Tests/ArchitectureTests.cs`, `tests/Core.Tests/FamilyRecordTests.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`

**Interfaces:**
- Consumes: `ContentKind`, `ContentJson` (`Need`, `Item`, `Member`, `ParseLowerEnum`), `ItemsKind.PrefixedId`, `ItemRules.StackMaxOf(ItemDefinition, InventoryTuning)`; in tests `ClassRecordKit.Swap`, `Append`, `ClassFixtures.OtherClass`, `ItemFixtures.Repository`.
- Produces, in `Dungeon.Core.ClassModel`:

```csharp
public enum KitOwnerKind { Class, Companion }
public sealed record KitSet(string Main, string? Off) : ICanonical;
public sealed record KitBeltEntry(string Item, int Count) : ICanonical;
public sealed record KitDefinition(
    string File, string Id, KitOwnerKind OwnerKind, string ClassId, KitSet SetA, KitSet SetB, string Armour,
    ImmutableArray<KitBeltEntry> Belt, int? CoinStart, int? AcFloor) : ContentRecord(File, Id);
public sealed class KitsKind : ContentKind { public const string File = "classes/kits.json"; }   // array "kits", IdsAreContentIds true
```

  on `RulesContext`: `public static ImmutableArray<string> ContentFiles { get; }` and `public KitDefinition? FindKitOf(string classId)`; on `InventoryTuning`: `int HeroKitPotions` after `PotionPermille`.

- [ ] **Step 1: Write the failing tests.** `tests/Core.Tests/KitFixtures.cs`:

```csharp
using System.Collections.Immutable;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>Edits of <c>content/classes/kits.json</c> for the kit tests (M1-19c).</summary>
internal static class KitFixtures
{
    public const string KitsFile = KitsKind.File;

    /// <summary>The shipped kit's lines, as the edits below replace them.</summary>
    public const string SetA = "\"A\": {\"main\": \"item.weapon.warhammer\", \"off\": \"item.shield.shield\"}";
    public const string SetB = "\"B\": {\"main\": \"item.weapon.greataxe\"}";
    public const string BeltLine = "\"belt\": [{\"item\": \"item.potion.healing\", \"count\": 2}]";
    public const string ArmourLine = "\"armour\": \"item.armour.chain_mail\"";

    public static (string File, Func<string, string> Edit) Kit(string from, string to) => Swap(KitsFile, from, to);

    /// <summary>Rules on the repository's content with <paramref name="edits"/>.</summary>
    public static RulesContext Rules(params (string File, Func<string, string> Edit)[] edits) =>
        RulesContext.Create(ItemFixtures.RepositoryWith(edits));
}
```

`tests/Core.Tests/KitRecordTests.cs`:

```csharp
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The kit records, <c>classes/kits.json</c> (M1-19c Task 1; SK 4.1, 4.2, 9.1): the approved Vanguard kit, and what the loader
/// refuses. What the kit rules of SK 9.2 refuse loads, and is <see cref="V21CheckTests"/>'s.
/// </summary>
public class KitRecordTests
{
    [Fact]
    public void The_Vanguard_kit_is_the_approved_one()
    {
        var kit = Assert.Single(ItemFixtures.Repository().All<KitDefinition>());

        Assert.Equal((KitsFile, "kit.vanguard", KitOwnerKind.Class, "class.vanguard"), (kit.File, kit.Id, kit.OwnerKind, kit.ClassId));
        Assert.Equal(new KitSet("item.weapon.warhammer", "item.shield.shield"), kit.SetA);
        Assert.Equal(new KitSet("item.weapon.greataxe", null), kit.SetB);
        Assert.Equal("item.armour.chain_mail", kit.Armour);
        Assert.Equal([new KitBeltEntry("item.potion.healing", 2)], kit.Belt.ToArray());
        Assert.Equal((15, 16), (kit.CoinStart, kit.AcFloor));
    }

    /// <summary>A class without a kit loads (the run start refuses it by name), so the repository's own is pinned here.</summary>
    [Fact]
    public void Every_built_class_has_one_kit()
    {
        var content = ItemFixtures.Repository();
        Assert.Equal(
            content.All<ClassDefinition>().Select(c => c.Id),
            content.All<KitDefinition>().Select(k => k.ClassId).Order(StringComparer.Ordinal));

        var rules = ClassFixtures.Rules;
        Assert.Equal("kit.vanguard", rules.FindKitOf(ClassFixtures.VanguardId)!.Id);
        Assert.Null(rules.FindKitOf("class.nobody"));
        Assert.Null(RulesContext.Empty.FindKitOf(ClassFixtures.VanguardId));
    }

    /// <summary>
    /// SK 4.2: each set's verb is on-hit, which the Vanguard's Practised Hand reads (VG 7.10). The check of it is M1-21's, where
    /// the feature's record ships; until then this pins the content.
    /// </summary>
    [Fact]
    public void Both_Vanguard_sets_carry_an_on_hit_verb()
    {
        var rules = ClassFixtures.Rules;
        var kit = rules.FindKitOf(ClassFixtures.VanguardId)!;
        VerbDefinition Verb(string item) => rules.FindVerb(rules.FindItem(item)!.Weapon!.Verb)!;

        Assert.Equal(("verb.push", VerbTrigger.OnHit), (Verb(kit.SetA.Main).Id, Verb(kit.SetA.Main).Trigger));
        Assert.Equal(("verb.cleave", VerbTrigger.OnHit), (Verb(kit.SetB.Main).Id, Verb(kit.SetB.Main).Trigger));
    }

    [Fact]
    public void The_kit_kind_is_rules_content_that_generation_does_not_read()
    {
        var files = ContentKinds.All.Select(k => k.FileName).ToArray();
        int at = Array.IndexOf(files, KitsFile);
        Assert.Equal((ClassesKind.File, OptionsKind.File), (files[at - 1], files[at + 1]));

        var kind = ContentKinds.All[at];
        Assert.Equal((true, false, "kits"), (kind.IdsAreContentIds, kind.ReadByGeneration, kind.ArrayName));
        Assert.False(kind is INamedRecordSource); // an M1 kit has no name (SK 10)
    }

    [Theory]
    [InlineData("\"id\": \"kit.vanguard\"", "\"id\": \"vanguard\"", "id", "\"vanguard\" does not start with \"kit.\"")]
    [InlineData("\"classId\": \"class.vanguard\"", "\"classId\": \"vanguard\"", "classId", "\"vanguard\" does not start with \"class.\"")]
    [InlineData("\"classId\": \"class.vanguard\"", "\"classId\": \"class.nobody\"", "classId", "\"class.nobody\" names no record of classes/classes.json")]
    [InlineData("\"classId\": \"class.vanguard\",", "", "classId", "the field is missing")]
    [InlineData("\"ownerKind\": \"class\"", "\"ownerKind\": \"companion\"", "ownerKind", "companion kits arrive with M2-21")]
    [InlineData("\"ownerKind\": \"class\"", "\"ownerKind\": \"boon\"", "ownerKind", "unknown KitOwnerKind \"boon\"")]
    [InlineData(SetB, "\"B\": null", "sets.B", "the field is missing")]
    [InlineData(SetB, "\"B\": {}", "sets.B.main", "the field is missing")]
    [InlineData("\"main\": \"item.weapon.greataxe\"", "\"main\": \"weapon.greataxe\"", "sets.B.main", "\"weapon.greataxe\" does not start with \"item.\"")]
    [InlineData("\"main\": \"item.weapon.greataxe\"", "\"main\": \"item.weapon.nothing\"", "sets.B.main", "\"item.weapon.nothing\" names no record of items/items.json")]
    [InlineData("\"off\": \"item.shield.shield\"", "\"off\": \"item.shield.nothing\"", "sets.A.off", "\"item.shield.nothing\" names no record of items/items.json")]
    [InlineData(ArmourLine + ",", "", "armour", "the field is missing")]
    [InlineData(ArmourLine, "\"armour\": \"item.armour.nothing\"", "armour", "\"item.armour.nothing\" names no record of items/items.json")]
    [InlineData(ArmourLine, "\"armour\": \"item.shield.shield\"", "armour", "\"item.shield.shield\" is not armour")]
    [InlineData(BeltLine + ",", "", "belt", "the field is missing")]
    [InlineData("\"item\": \"item.potion.healing\"", "\"item\": \"item.potion.nothing\"", "belt[0].item", "\"item.potion.nothing\" names no record of items/items.json")]
    [InlineData("\"count\": 2", "\"count\": -1", "belt[0].count", "the value is -1; it is at least 1")]
    [InlineData("\"count\": 2", "\"count\": 0", "belt[0].count", "the value is 0; it is at least 1")]
    [InlineData("\"count\": 2", "\"count\": 4", "belt[0].count", "the count is 4; a stack of \"item.potion.healing\" holds 3")]
    [InlineData("\"item\": \"item.potion.healing\"", "\"item\": \"item.weapon.dagger\"", "belt[0].item", "\"item.weapon.dagger\" is not beltable")]
    [InlineData("\"count\": 2}", "\"count\": 1}, {\"item\": \"item.potion.healing\", \"count\": 1}", "belt[1].item", "\"item.potion.healing\" is already on the belt")]
    [InlineData("\"coinStart\": 15", "\"coinStart\": -1", "coinStart", "the value is -1; it is at least 0")]
    [InlineData("\"acFloor\": 16", "\"acFloor\": 0", "acFloor", "the value is 0; it is at least 1")]
    public void Kit_refusals(string from, string to, string key, string says) =>
        RefusedSaying(KitsFile, "$.kits[0]." + key, says, Kit(from, to));

    /// <summary>
    /// Every key of SK 9.1 that no step reads yet, and the two a kit never has (SK 4.2: empty pack, no trinket; the refusal half
    /// of V21 (c)), is an unknown property (M1-19a plan call 10).
    /// </summary>
    [Theory]
    [InlineData("creationPickId", "\"pick.x\"")]
    [InlineData("companionKitId", "\"kit.x\"")]
    [InlineData("namedPiece", "{}")]
    [InlineData("kitLineKeys", "{}")]
    [InlineData("oddmentPoolId", "\"pool.x\"")]
    [InlineData("level3SpareHintKey", "\"x\"")]
    [InlineData("level3SpareHintFamilies", "[]")]
    [InlineData("accentIds", "{}")]
    [InlineData("lootLanes", "[]")]
    [InlineData("chassisOnly", "true")]
    [InlineData("pack", "[]")]
    [InlineData("trinket", "\"item.trinket.x\"")]
    public void A_key_that_nothing_reads_is_refused(string key, string value) =>
        RefusedSaying(KitsFile, "$.kits[0]." + key, "could not be mapped", Kit("\"acFloor\": 16", $"\"acFloor\": 16, \"{key}\": {value}"));

    [Fact]
    public void A_fallback_only_set_is_refused() =>
        RefusedSaying(
            KitsFile, "$.kits[0].sets.B.fallbackOnly", "could not be mapped", Kit(SetB, SetB.Replace("}", ", \"fallbackOnly\": true}", StringComparison.Ordinal)));

    [Fact]
    public void A_class_has_one_kit() =>
        RefusedSaying(
            KitsFile, "$.kits[1].classId", "\"class.vanguard\" already has the kit \"kit.vanguard\"",
            (KitsFile, text =>
            {
                string record = text[text.IndexOf("{\"id\"", StringComparison.Ordinal)..text.LastIndexOf(']')].TrimEnd();
                return "{\"kits\": [" + record + ", " + record.Replace("kit.vanguard", "kit.other", StringComparison.Ordinal) + "]}";
            }));

    /// <summary>
    /// The potions of a stack are created one by one in the next free belt slot and merged, so a full belt has no room for a
    /// second dose (SK 4.1).
    /// </summary>
    [Fact]
    public void A_kit_keeps_a_belt_slot_free_for_the_doses_it_merges()
    {
        var slots = Swap(InventoryKind.File, "\"beltSlots\": 2", "\"beltSlots\": 1");
        RefusedSaying(KitsFile, "$.kits[0].belt", "the kit needs 2 belt slots, the one its doses are merged from included; beltSlots is 1", slots);
        Assert.NotNull(ContentLoader.Load(ItemFixtures.EditedRepository(slots, Kit("\"count\": 2", "\"count\": 1"))));
    }

    [Fact]
    public void Coin_and_AC_floor_may_be_absent_so_that_a_check_reports_them()
    {
        var kit = ItemFixtures.RepositoryWith(Kit(",\n   \"coinStart\": 15,\n   \"acFloor\": 16", "")).Find<KitDefinition>("kit.vanguard")!;
        Assert.Equal((null, null), (kit.CoinStart, kit.AcFloor));
    }
}
```

In `ArchitectureTests`, beside the other text scans:

```csharp
    /// <summary>
    /// M1-19c: <see cref="Effects.RulesContext.ContentFiles"/> is the read set of the checks that build the rules, so it names the
    /// file of every record type <c>RulesContext</c> asks the content for. A missing file would let a cached result outlive a
    /// change to it. A text scan of <c>content.All&lt;T&gt;</c> and <c>content.Find&lt;T&gt;</c>.
    /// </summary>
    [Fact]
    public void ContentFiles_names_every_file_the_rules_are_built_from()
    {
        var content = ItemFixtures.Repository(WeaponFixtures.TraitMark); // the shipped effects file has no record
        string text = File.ReadAllText(Path.Combine(RepoRoot.Find(), "src", "Core", "Effects", "RulesContext.cs"));
        var files = Regex.Matches(text, @"content\.(?:All|Find)<(\w+)>", RegexOptions.CultureInvariant)
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .Select(type => Assert.Single(content.KindFiles, f => content.RecordsIn(f).Any(r => r.GetType().Name == type)))
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(16, files.Count);
        Assert.Equal(files, Effects.RulesContext.ContentFiles);
    }
```

In `ItemContentTests`, the `consumables` fixture becomes `"consumables": {"potionPermille": 1000, "heroKitPotions": 2}`; the two tuple asserts on the tuning read `Assert.Equal((3, 2, 2), (tuning.SupplyCap, tuning.SupplyStart, tuning.HeroKitPotions));` (and `d.` for the default); the two `consumables` rows of the refusal theory are replaced by these five:

```csharp
    [InlineData(", \"consumables\": {\"potionPermille\": 1000, \"heroKitPotions\": 2}", "", "$.consumables")]
    [InlineData("\"potionPermille\": 1000, ", "", "$.consumables.potionPermille")]
    [InlineData(", \"heroKitPotions\": 2", "", "$.consumables.heroKitPotions")]
    [InlineData("\"heroKitPotions\": 2", "\"heroKitPotions\": 0", "$.consumables.heroKitPotions")]
    [InlineData("\"heroKitPotions\": 2", "\"heroKitPotions\": 4", "$.consumables.heroKitPotions")] // stackMax.potion is 3
```

In `FamilyRecordTests.Load`, `RepositoryFiles.Select(` becomes `RepositoryFiles.Where(f => f.Name != ClassModel.KitsKind.File).Select(`: that class loads a cut-down item table that has none of the kit's items, and 31 of its tests fail without this.

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: the test project does not compile, first `error CS0103: The name 'KitsKind' does not exist in the current context`.
- [ ] **Step 3: Write the content.** `content/classes/kits.json`, laid out exactly so, with LF line endings and the three-space indent (the fixtures replace these lines by text, two of them across a line end):

```json
{"kits": [
  {"id": "kit.vanguard", "ownerKind": "class", "classId": "class.vanguard",
   "sets": {"A": {"main": "item.weapon.warhammer", "off": "item.shield.shield"}, "B": {"main": "item.weapon.greataxe"}},
   "armour": "item.armour.chain_mail",
   "belt": [{"item": "item.potion.healing", "count": 2}],
   "coinStart": 15,
   "acFloor": 16}
]}
```

In `content/items/inventory.json`: `"consumables": { "potionPermille": 1000, "heroKitPotions": 2 }`.

- [ ] **Step 4: Implement.**
  - **Canonical forms.** `KitSet`: `BeginRecord(2)`, `String(0, Main)`, `OptionalString(1, Off)`. `KitBeltEntry`: `BeginRecord(2)`, `String(0, Item)`, `Int32(1, Count)`. `KitDefinition`: `BeginRecord(9)`, `String(0, Id)`, `Enum(1, OwnerKind)`, `String(2, ClassId)`, `Record(3, SetA)`, `Record(4, SetB)`, `String(5, Armour)`, `List(6, Belt, (iw, e) => iw.Record(0, e))`, `OptionalInt32(7, CoinStart)`, `OptionalInt32(8, AcFloor)`. `InventoryTuning`: `BeginRecord(14)`, with `Int32(13, HeroKitPotions)` last. The hash prefixes of Tasks 1, 3 and 5 hold for exactly this encoding.
  - **`KitsKind.Read`** refuses, at `$.kits[i].<key>`: a missing field; ids without `kit.`, `class.` or `item.`; an unknown owner kind; `companion`; a belt item listed twice; `count` below 1, `coinStart` below 0, `acFloor` below 1. `coinStart` and `acFloor` may be absent. Every other key is an unknown property.
  - **`KitsKind.Resolve`** refuses, in this order for each kit: a class that is no record, a class that an earlier kit has, a set item that is no record, an armour that is no record or not armour, then for each belt entry an unknown item, one not beltable, a count above the stack; last, a belt that needs more slots than `beltSlots`. The need is `belt.Length`, plus 1 when any entry has two doses or more. The tuning is `set.Find<InventoryTuning>(InventoryTuning.RecordId) ?? InventoryTuning.Default`. All texts are in `KitRecordTests`.
  - **`ContentKind`'s list:** `new KitsKind()` directly after `new ClassesKind()`.
  - **`InventoryTuning`:** default 2; `$.consumables.heroKitPotions` is at least 1, and above `stackMax.potion` it is refused with `heroKitPotions (4) is above stackMax.potion (3): a kit has one stack.`
  - **`RulesContext`:** a `_kits` field from `content.All<KitDefinition>()`, copied by the `With...` constructor and empty in `Empty`. `FindKitOf` returns null for a class with no kit, and throws on null. `ContentFiles` is, in ordinal order: `abilities/abilities.json`, `classes/classes.json`, `classes/kits.json`, `classes/options.json`, `classes/pools.json`, `classes/stances.json`, `conditions/conditions.json`, `effects/effects.json`, `items/armour.json`, `items/armour_verbs.json`, `items/families.json`, `items/inventory.json`, `items/items.json`, `items/properties.json`, `items/verbs.json`, `items/weapons.json`; use the kinds' `File` constants where there is one.
- [ ] **Step 5: Run the content-hash generator, then the verification set.** `ContentHashes.g.cs`: `Manifest` begins `c1b89e28`, the display hash `3a5caac7`; `GenContent` does not move. Expected Core.Tests: **8,833** (+47).
- [ ] **Step 6: Mutation check** (these tests pass as soon as the code compiles). Run each, see the failure, undo it: remove `StancesKind.File` from `ContentFiles` → `ContentFiles_names_every_file_the_rules_are_built_from` fails (1); drop the extra slot for the merge from the belt need → `A_kit_keeps_a_belt_slot_free_for_the_doses_it_merges` fails (1).
- [ ] **Step 7: Commit** the twelve files: `M1-19c: the kit record`.

---

### Task 2: What is wrong with a kit, and its issue (rules 37)

**Files:**
- Create: `src/Core/Classes/Kits.cs`, `tests/Core.Tests/KitProblemTests.cs`, `tests/Core.Tests/KitIssueTests.cs`
- Modify: `src/Core/Classes/HeroCreation.cs`, `src/Core/Run/Versions.cs`, `tests/Core.Tests/KitFixtures.cs`, `tests/Core.Tests/ArchitectureTests.cs`, `tests/Core.Tests/RunConfigTests.cs`

**Interfaces:**
- Consumes: Task 1; `HeroCreation.Build(rules, inputs, id, at)`, `Classes.Of(rules, unit)`, `Inventory.CheckSet`, `InventoryFold.Apply`, `Armour.CanWear`, `Armour.VisibleAC`, `Armour.IsStrainedBy`, `Weapons.IsStrained`, `Weapons.FamilyOf`, `Weapons.DamageTypeOf`, `Training.IsTrained`, `WeaponAttack.VerbOf`.
- Produces, in `Dungeon.Core.ClassModel`:

```csharp
public enum KitProblemKind
{
    SetIllegal, ArmourUntrained, ShieldUntrained, WeaponUntrained, Strained,
    OneDamageType, NoVerb, NoFallbackDamage, AcBelowFloor, AcBelowLowest,
}
public sealed record KitProblem(KitProblemKind Kind, string Field, string Text);
public static class Kits
{
    public const int HeroCoinStart = 15;
    public const int LowestLegalPartyAc = 11;
    public static ImmutableArray<KitProblem> Problems(RulesContext rules, ClassDefinition held, KitDefinition kit, Abilities array);
    public static (long SetA, long SetB) ArmourClasses(RulesContext rules, ClassDefinition held, KitDefinition kit, Abilities array);
    public static (GameState Next, ImmutableArray<GameEvent> Events) Issue(RulesContext rules, GameState s, UnitId hero, KitDefinition kit);
}
// HeroCreation
public static ImmutableArray<Abilities> Arrangements(ClassDefinition held);
```

- [ ] **Step 1: Write the failing tests.** Add to `KitFixtures`, after `Kit`:

```csharp
    /// <summary>
    /// A kit for <see cref="ClassFixtures.OtherClass"/>, which wears light armour, bears no shield and wields simple weapons:
    /// <paramref name="armour"/>, a mace and a dagger beside a dagger, one potion. AC 15 in leather at the suggested array (Dexterity +3).
    /// </summary>
    public static (string File, Func<string, string> Edit)[] OtherKit(
        string armour = "item.armour.leather",
        string setA = "{\"main\": \"item.weapon.mace\"}",
        string setB = "{\"main\": \"item.weapon.dagger\", \"off\": \"item.weapon.dagger\"}",
        int potions = 1,
        int acFloor = 12) =>
    [
        .. ClassFixtures.OtherClass(),
        Append(KitsFile, $$"""
              {"id": "kit.other", "ownerKind": "class", "classId": "class.other",
               "sets": {"A": {{setA}}, "B": {{setB}}},
               "armour": "{{armour}}", "belt": [{"item": "item.potion.healing", "count": {{potions}}}],
               "coinStart": 15, "acFloor": {{acFloor}}}
            """),
    ];
```

`tests/Core.Tests/KitProblemTests.cs`:

```csharp
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.ClassModel.KitProblemKind;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19c Task 2: <see cref="Kits.Problems"/> and <see cref="Kits.ArmourClasses"/>, the list that the V21 checks and
/// <see cref="Kits.Issue"/> both read (SK 4.2).
/// </summary>
public class KitProblemTests
{
    private const string Hammer = "\"main\": \"item.weapon.warhammer\"";

    private static KitProblem[] ProblemsOf(RulesContext rules, string classId = ClassFixtures.VanguardId, Abilities? array = null)
    {
        var held = rules.FindClass(classId)!;
        return [.. Kits.Problems(rules, held, rules.FindKitOf(classId)!, array ?? held.SuggestedArray)];
    }

    private static (KitProblemKind, string)[] KindsOf(params (string File, Func<string, string> Edit)[] edits) =>
        [.. ProblemsOf(Rules(edits)).Select(p => (p.Kind, p.Field))];

    [Fact]
    public void The_Vanguard_kit_has_no_problem() => Assert.Empty(ProblemsOf(ClassFixtures.Rules));

    /// <summary>One row for each kind, alone in its list where the kind can stand alone, with its field and text.</summary>
    [Theory]
    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.greataxe\", \"off\": \"item.shield.shield\"}",
        SetIllegal, "sets.B", "\"item.weapon.greataxe\" beside \"item.shield.shield\" is not a legal set: HandBlocked (W 11.1).")]
    [InlineData(ClassesKind.File, "\"armourTraining\": \"heavy\"", "\"armourTraining\": \"medium\"",
        ArmourUntrained, "armour", "\"class.vanguard\" is not trained in \"item.armour.chain_mail\".")]
    [InlineData(ClassesKind.File, "\"shields\": true", "\"shields\": false",
        ShieldUntrained, "sets.A.off", "\"class.vanguard\" is not trained in \"item.shield.shield\".")]
    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.flail\"}",
        OneDamageType, "sets", "the weapons deal 1 physical damage types; a kit has at least 2.")]
    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.dagger\"}",
        NoVerb, "sets.B", "no weapon of the set has a verb that works in its hand.")]
    [InlineData(ClassesKind.File, "\"fallbackDamageTypes\": [\"bludgeoning\", \"slashing\"]", "\"fallbackDamageTypes\": [\"piercing\"]",
        NoFallbackDamage, "sets", "no weapon deals a fallback damage type of \"class.vanguard\".")]
    [InlineData(KitsFile, "\"acFloor\": 16", "\"acFloor\": 19",
        AcBelowFloor, "acFloor", "the better set has AC 18, below the kit's 19.")]
    public void Each_problem_is_reported_alone(string file, string from, string to, KitProblemKind kind, string field, string text)
    {
        var problem = Assert.Single(ProblemsOf(Rules(Swap(file, from, to))));
        Assert.Equal(new KitProblem(kind, field, text), problem);
    }

    [Fact]
    public void An_untrained_weapon_is_reported_for_each_set() =>
        Assert.Equal(
            [(WeaponUntrained, "sets.A.main"), (WeaponUntrained, "sets.B.main")],
            KindsOf(Swap(ClassesKind.File, "\"martial\": \"all\"", "\"martial\": \"none\"")));

    /// <summary>
    /// A Strength of -1 strains the greataxe and the chain mail (threshold +1) and nothing else: Strain is asked once, not again
    /// as a missing verb, and it does not lower AC (AR 7.1).
    /// </summary>
    [Fact]
    public void A_Strength_minus_one_arrangement_reports_Strained_and_nothing_else()
    {
        var problems = ProblemsOf(ClassFixtures.Rules, array: new Abilities(-1, 3, 2, 0, 1, 1));
        Assert.Equal(
            [
                new KitProblem(Strained, "sets.B.main", "\"item.weapon.greataxe\" strains a Strength of -1."),
                new KitProblem(Strained, "armour", "\"item.armour.chain_mail\" strains a Strength of -1."),
            ],
            problems);
    }

    /// <summary>The loader lets any item into a hand, so every question asked of a set must stand a potion there.</summary>
    [Fact]
    public void A_set_holding_a_non_weapon_reports_SetIllegal_and_does_not_throw() =>
        Assert.Equal(
            [(SetIllegal, "sets.A"), (SetIllegal, "sets.B"), (OneDamageType, "sets"), (NoVerb, "sets.A"), (NoVerb, "sets.B"), (NoFallbackDamage, "sets")],
            KindsOf(
                Kit(Hammer, "\"main\": \"item.armour.chain_mail\""), Kit("\"main\": \"item.weapon.greataxe\"", "\"main\": \"item.potion.healing\"")));

    /// <summary>
    /// SK 9.2 (d): Nick counts only in an off hand beside a light main hand, and a shield's bash is no weapon verb. The third row
    /// is the same dagger where its verb works.
    /// </summary>
    [Theory]
    [InlineData("{\"main\": \"item.weapon.dagger\"}", false)]
    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.shield.shield\"}", false)]
    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.weapon.dagger\"}", true)]
    [InlineData("{\"main\": \"item.weapon.handaxe\"}", true)]
    [InlineData("{\"main\": \"item.weapon.longbow\"}", true)]
    public void A_verb_counts_where_the_weapon_is_held(string setB, bool works) =>
        Assert.Equal(works ? [] : [(NoVerb, "sets.B")], KindsOf(Kit(SetB, "\"B\": " + setB)));

    /// <summary>SK 5's type lists leave the bash out: two bludgeoning weapons and a shield of another type are still one type.</summary>
    [Fact]
    public void A_shields_bash_is_not_a_damage_type_of_the_kit() =>
        Assert.Equal(
            [(OneDamageType, "sets")],
            KindsOf(
                Kit(SetB, "\"B\": {\"main\": \"item.weapon.flail\"}"),
                Swap("items/items.json", "\"bash\": {\"dice\": [\"1d4\"], \"damageType\": \"bludgeoning\"", "\"bash\": {\"dice\": [\"1d4\"], \"damageType\": \"piercing\"")));

    /// <summary>
    /// The AC of a kit that cannot be placed or worn is not asked; an untrained weapon or Strain does not stop it. The better set
    /// decides (AR-20: "the best sustained AC it can reach").
    /// </summary>
    [Fact]
    public void The_AC_is_asked_of_a_kit_that_can_be_worn()
    {
        var floor = Kit("\"acFloor\": 16", "\"acFloor\": 19");
        Assert.Equal([(ShieldUntrained, "sets.A.off")], KindsOf(floor, Swap(ClassesKind.File, "\"shields\": true", "\"shields\": false")));
        Assert.Equal(
            [(WeaponUntrained, "sets.A.main"), (WeaponUntrained, "sets.B.main"), (AcBelowFloor, "acFloor")],
            KindsOf(floor, Swap(ClassesKind.File, "\"martial\": \"all\"", "\"martial\": \"none\"")));
        Assert.Empty(KindsOf(Kit("\"acFloor\": 16", "\"acFloor\": 18"))); // set B's 16 is below it
    }

    [Fact]
    public void An_AC_below_eleven_is_reported_beside_the_kits_own_floor()
    {
        var rules = Rules([.. OtherKit(acFloor: 11), Swap("items/armour.json", "\"light\": [12,", "\"light\": [11,")]);
        Assert.Empty(ProblemsOf(rules, ClassFixtures.OtherId));
        Assert.Equal(
            [
                new KitProblem(AcBelowFloor, "acFloor", "the better set has AC 10, below the kit's 11."),
                new KitProblem(AcBelowLowest, "acFloor", "the better set has AC 10, below 11, the lowest a party member may have (AR-20)."),
            ],
            ProblemsOf(rules, ClassFixtures.OtherId, new Abilities(3, -1, 1, 0, 2, 1)));
    }

    /// <summary>Heavy armour ignores Dexterity and Strain keeps AC, so the array never moves the Vanguard's.</summary>
    [Fact]
    public void Chain_mail_gives_18_and_16_in_every_arrangement()
    {
        var rules = ClassFixtures.Rules;
        var held = rules.FindClass(ClassFixtures.VanguardId)!;
        var arrays = HeroCreation.Arrangements(held);

        Assert.Equal(360, arrays.Length);
        Assert.Equal(360, arrays.Distinct().Count());
        Assert.Contains(held.SuggestedArray, arrays);
        Assert.Equal((new Abilities(-1, 0, 1, 1, 2, 3), new Abilities(3, 2, 1, 1, 0, -1)), (arrays[0], arrays[^1]));
        var kit = rules.FindKitOf(held.Id)!;
        Assert.All(arrays, a => Assert.Equal((18L, 16L), Kits.ArmourClasses(rules, held, kit, a)));
    }

    [Fact]
    public void Another_class_or_array_is_the_callers_mistake()
    {
        var rules = Rules(OtherKit());
        var (vanguard, other) = (rules.FindClass(ClassFixtures.VanguardId)!, rules.FindClass(ClassFixtures.OtherId)!);
        var kit = rules.FindKitOf(ClassFixtures.VanguardId)!;

        var ex = Assert.Throws<ArgumentException>(() => Kits.Problems(rules, other, kit, other.SuggestedArray));
        Assert.StartsWith("\"kit.vanguard\" is the kit of \"class.vanguard\", not of \"class.other\".", ex.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => Kits.Problems(rules, vanguard, kit, new Abilities(5, 5, 5, 5, 5, 5)));
    }
}
```

`tests/Core.Tests/KitIssueTests.cs`:

```csharp
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

/// <summary>M1-19c Task 2: <see cref="Kits.Issue"/> (ITEMS 18.1; SK 4.1), on a created hero alone on one square.</summary>
public class KitIssueTests
{
    private static readonly UnitId H = new(1);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static GameState Bare(RulesContext rules, string classId = ClassFixtures.VanguardId, int id = 1, Abilities? array = null)
    {
        var inputs = HeroCreation.Defaults(rules, classId);
        var hero = HeroCreation.Build(rules, inputs with { Array = array ?? inputs.Array }, new UnitId(id), new GridPos(0, 0));
        return GameState.Create(GridMap.Parse("."), [hero], 7, hero: hero.Id);
    }

    private static (GameState Next, GameEvent[] Events) Issue(RulesContext rules, GameState s, string classId = ClassFixtures.VanguardId)
    {
        var (next, events) = Kits.Issue(rules, s, s.Units[0].Id, rules.FindKitOf(classId)!);
        return (next, [.. events]);
    }

    internal static ItemCreated Made(int id, string item, ItemLocation at, int stack = 1, int spent = 0) =>
        new(new ItemInstance(id, item, at, stack, spent, EverHeld: true, new ItemOrigin(ItemChannel.Kit, 0)));

    /// <summary>The Vanguard's kit as SK 4.1 orders it: set A, set B (no off hand, so no event and no id), armour, belt, coin.</summary>
    internal static GameEvent[] VanguardEvents(UnitId hero) =>
    [
        Made(1, "item.weapon.warhammer", new WeaponSetSlot(hero, WeaponSetId.A, Hand.Main)),
        Made(2, "item.shield.shield", new WeaponSetSlot(hero, WeaponSetId.A, Hand.Off)),
        Made(3, "item.weapon.greataxe", new WeaponSetSlot(hero, WeaponSetId.B, Hand.Main)),
        Made(4, "item.armour.chain_mail", new ArmourSlot(hero)),
        Made(5, "item.potion.healing", new BeltSlot(hero, 0), stack: 3, spent: 2),
        Made(6, "item.potion.healing", new BeltSlot(hero, 1), stack: 3, spent: 2),
        new ItemMerged(6, 5, 1),
        new CoinChanged(15, CoinSource.Kit),
    ];

    [Fact]
    public void The_Vanguard_kit_is_issued_as_eight_events_in_creation_order() =>
        Assert.Equal(VanguardEvents(H), Issue(R, Bare(R)).Events);

    /// <summary>M1-19 Done-when box 3 (SK-1): the 15 coin come from the kit, in one event, after its items.</summary>
    [Fact]
    public void Kit_issue_emits_CoinChanged_15_from_kit()
    {
        var before = Bare(R);
        var (after, events) = Issue(R, before);

        Assert.Equal(new CoinChanged(15, CoinSource.Kit), Assert.Single(events.OfType<CoinChanged>()));
        Assert.IsType<CoinChanged>(events[^1]);
        Assert.Equal((0, 15), (before.Coin, after.Coin));
        Assert.Equal(15, Kits.HeroCoinStart);
    }

    [Fact]
    public void Every_kit_instance_has_origin_kit_floor_0_and_is_ever_held()
    {
        var items = Issue(R, Bare(R)).Next.Items;

        Assert.Equal([1, 2, 3, 4, 5], items.Select(i => i.Id));
        Assert.All(items, i => Assert.Equal((new ItemOrigin(ItemChannel.Kit, 0), true), (i.Origin, i.EverHeld)));
        Assert.Equal((3, 1), (items[4].StackMax, items[4].Spent)); // two doses left of three
    }

    [Fact]
    public void The_events_alone_rebuild_the_issued_state()
    {
        var before = Bare(R);
        var (after, events) = Issue(R, before);
        Assert.Equal(Snapshot.Save(after), Snapshot.Save(events.Aggregate(before, InventoryFold.Apply)));
        Assert.Equal(7, after.NextItemId);
    }

    /// <summary>SK 4.2: the pack is empty (half of V21 (c)'s <c>KitPackEmpty</c>), one belt slot is free, and no supply.</summary>
    [Fact]
    public void The_kit_leaves_the_pack_empty_and_one_belt_slot_free()
    {
        var after = Issue(R, Bare(R)).Next;
        Assert.DoesNotContain(after.Items, i => i.Location is PackSlot);
        Assert.Equal(new BeltSlot(H, 0), Assert.Single(after.Items, i => i.Location is BeltSlot).Location);
        Assert.Equal(0, after.Supply);
    }

    /// <summary>An empty off hand takes no id, and one dose is not merged.</summary>
    [Fact]
    public void A_kit_with_an_empty_off_hand_and_one_potion_skips_no_id()
    {
        var rules = Rules(OtherKit());
        Assert.Equal(
            [
                Made(1, "item.weapon.mace", new WeaponSetSlot(H, WeaponSetId.A, Hand.Main)),
                Made(2, "item.weapon.dagger", new WeaponSetSlot(H, WeaponSetId.B, Hand.Main)),
                Made(3, "item.weapon.dagger", new WeaponSetSlot(H, WeaponSetId.B, Hand.Off)),
                Made(4, "item.armour.leather", new ArmourSlot(H)),
                Made(5, "item.potion.healing", new BeltSlot(H, 0), stack: 3, spent: 2),
                new CoinChanged(15, CoinSource.Kit),
            ],
            Issue(rules, Bare(rules, ClassFixtures.OtherId), ClassFixtures.OtherId).Events);
    }

    /// <summary>Three doses: each later one passes through the same free slot.</summary>
    [Fact]
    public void Each_dose_after_the_first_is_merged_into_the_stack()
    {
        var rules = Rules(OtherKit(potions: 3));
        var (after, events) = Issue(rules, Bare(rules, ClassFixtures.OtherId), ClassFixtures.OtherId);
        Assert.Equal(
            [
                Made(5, "item.potion.healing", new BeltSlot(H, 0), stack: 3, spent: 2),
                Made(6, "item.potion.healing", new BeltSlot(H, 1), stack: 3, spent: 2), new ItemMerged(6, 5, 1),
                Made(7, "item.potion.healing", new BeltSlot(H, 1), stack: 3, spent: 2), new ItemMerged(7, 5, 1),
            ],
            events[4..^1]);
        Assert.Equal(0, after.Items[4].Spent);
    }

    [Theory]
    [InlineData("\"coinStart\": 15", "\"coinStart\": 0")]
    [InlineData("\"coinStart\": 15,", "")]
    public void A_kit_without_coin_emits_no_CoinChanged(string from, string to)
    {
        var rules = Rules(Kit(from, to));
        var (after, events) = Issue(rules, Bare(rules));
        Assert.Equal(VanguardEvents(H)[..^1], events);
        Assert.Equal(0, after.Coin);
    }

    /// <summary>
    /// SK 4.6: a rearranged array that the kit strains is a warning at creation and never a refusal, so <see cref="Kits.Issue"/>
    /// asks <see cref="Kits.Problems"/> at the class's suggested array and not at the hero's.
    /// </summary>
    [Fact]
    public void A_Strained_arrangement_is_still_issued_whole()
    {
        var (after, events) = Issue(R, Bare(R, array: new Abilities(-1, 3, 2, 0, 1, 1)));
        Assert.Equal(VanguardEvents(H), events);
        Assert.True(Armour.IsStrained(R, after, H));
    }

    /// <summary>Every problem is in the text, so the writer of a kit sees them together.</summary>
    [Fact]
    public void A_kit_with_problems_is_refused_with_each_text()
    {
        var rules = Rules(Kit("\"acFloor\": 16", "\"acFloor\": 19"), Kit(SetB, "\"B\": {\"main\": \"item.weapon.dagger\"}"));
        var ex = Assert.Throws<InvalidOperationException>(() => Issue(rules, Bare(rules)));
        Assert.Equal(
            "\"kit.vanguard\" cannot be issued: sets.B: no weapon of the set has a verb that works in its hand. "
            + "acFloor: the better set has AC 18, below the kit's 19.",
            ex.Message);
    }

    [Fact]
    public void A_kit_its_class_cannot_wear_is_refused_at_issue()
    {
        var rules = Rules(OtherKit("item.armour.chain_mail"));
        var ex = Assert.Throws<InvalidOperationException>(
            () => Issue(rules, Bare(rules, ClassFixtures.OtherId), ClassFixtures.OtherId));
        Assert.StartsWith(
            "\"kit.other\" cannot be issued: armour: \"class.other\" is not trained in \"item.armour.chain_mail\".", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The M1-17b carry: issue asserts <see cref="Armour.CanWear"/> on the unit itself. Its training can differ from its class's
    /// only through the training seam, and the stand-in of <see cref="Kits.Problems"/> is unit 1, so the unit here is 2.
    /// </summary>
    [Theory]
    [InlineData(ArmourTraining.Medium, true, "\"item.armour.chain_mail\" (armour of \"kit.vanguard\")")]
    [InlineData(ArmourTraining.Heavy, false, "\"item.shield.shield\" (sets.A.off of \"kit.vanguard\")")]
    public void CanWear_is_asserted_on_the_unit_itself(ArmourTraining armour, bool shields, string piece)
    {
        var rules = R.WithArmourTraining([new UnitArmourTraining(new UnitId(2), armour, shields)]);
        var ex = Assert.Throws<InvalidOperationException>(() => Issue(rules, Bare(rules, id: 2)));
        Assert.Equal($"Unit 2 may not wear {piece}.", ex.Message);
        Assert.Equal(VanguardEvents(new UnitId(2)), Issue(R, Bare(R, id: 2)).Events);
    }

    [Fact]
    public void Only_a_party_unit_of_the_kits_class_is_issued_it()
    {
        var kit = R.FindKitOf(ClassFixtures.VanguardId)!;
        var s = Bare(R);
        void Refused(GameState state, UnitId unit) => Assert.StartsWith(
            $"Unit {unit.Value} is not a party unit of \"class.vanguard\", which \"kit.vanguard\" is for.",
            Assert.Throws<ArgumentException>(() => Kits.Issue(R, state, unit, kit)).Message, StringComparison.Ordinal);

        Refused(s, new UnitId(9));
        Refused(GameState.Create(GridMap.Parse("."), [Fixtures.U(1, 0, 0)], 7, hero: H), H); // no class
        var rules = Rules(OtherKit());
        var other = Bare(rules, ClassFixtures.OtherId);
        Assert.Throws<ArgumentException>(() => Kits.Issue(rules, other, H, rules.FindKitOf(ClassFixtures.VanguardId)!));
    }

    [Fact]
    public void A_kit_is_issued_once_and_never_in_a_fight()
    {
        var once = Issue(R, Bare(R)).Next;
        Assert.Throws<InvalidOperationException>(() => Issue(R, once));

        var ex = Assert.Throws<InvalidOperationException>(() => Issue(R, ItemFixtures.Fight(Bare(R), H)));
        Assert.Equal("\"kit.vanguard\" is issued at a run's start, never in a fight.", ex.Message);
    }
}
```

In `ArchitectureTests`:

```csharp
    /// <summary>
    /// SK 4.1: "origin <c>{kit, 0}</c>" is how a report tells the hero's kit from what the run found, so one file writes the kit's
    /// channel and its coin source. A text scan of the code's lines; comment lines are left out.
    /// </summary>
    [Fact]
    public void Only_Kits_names_the_kit_channel_and_the_kit_coin()
    {
        string src = Path.Combine(RepoRoot.Find(), "src");
        var hits = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: Path.GetRelativePath(src, path).Replace('\\', '/'), Lines: File.ReadAllLines(path)))
            .Where(f => !f.Path.Contains("/obj/", StringComparison.Ordinal))
            .SelectMany(f => f.Lines
                .Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .SelectMany(l => Regex.Matches(l, @"\b(?:ItemChannel|CoinSource)\.Kit\b", RegexOptions.CultureInvariant))
                .Select(m => $"{f.Path} {m.Value}"))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        Assert.Equal(["Core/Classes/Kits.cs CoinSource.Kit", "Core/Classes/Kits.cs ItemChannel.Kit"], hits);
    }
```

In `RunConfigTests`, `Gen_version_is_one_and_rules_version_is_thirty_six` becomes `..._thirty_seven`, with `// M1-19c: kit records, kit issue and the run start.` and `Assert.Equal(37, RulesVersion.Current);`.

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: `error CS0246` for `KitProblemKind` and `KitProblem`.
- [ ] **Step 3: Implement `HeroCreation.Arrangements`:** every distinct permutation of the class's six scores, ascending by the scores in ability order, 360 for a spread with one value twice.
- [ ] **Step 4: Implement `Kits.Problems` and `ArmourClasses`.**
  - The stand-in is `HeroCreation.Build` with the class's default skills and stance and the given array, unit 1, alone on a one-square map. A kit of another class throws `ArgumentException`: `"kit.vanguard" is the kit of "class.vanguard", not of "class.other".`
  - Problems come in enum order; inside a kind, set A main, set A off, set B main, set B off, armour. Fields are `sets.A`, `sets.A.main`, ..., `armour`, `sets`, `acFloor`.
  - **Every question is asked per piece and guarded by what the piece is,** because the loader lets any item into a hand. The pieces are the five gear slots; the belt is not one. Training: a piece with `Weapon` is asked `Training.IsTrained(rules, s, probe, Weapons.FamilyOf(rules, item))`; any other is asked `Armour.CanWear`, and a refusal is `ShieldUntrained` when the item has `Shield`, else `ArmourUntrained`. Strain: `Weapons.IsStrained` for a piece with `Weapon`, else `Armour.IsStrainedBy`. All on the bare stand-in, before anything is placed. Damage types and the verb are asked of pieces with `Weapon` only. A non-weapon in a hand is `SetIllegal`'s to report (`Inventory.CheckSet`), and nothing throws on it.
  - Damage types are those of the **weapons** (plan call 4). At least two of bludgeoning, piercing and slashing.
  - `NoVerb`: for each hand that holds a weapon, build `new AttackSource(weapon.Range is null ? AttackKind.Melee : AttackKind.Launcher, AttackMode.Melee, item, null, weapon.Dice[0], weapon.DamageType, 1, 1, Haft: false, Natural: false)` and ask `WeaponAttack.VerbOf(rules, s, probe, source, trained: true, strained: false)`, so that a missing training or Strain is not reported twice. A set has a verb when its main hand has one whose trigger is not `VerbTrigger.OffHandAttack`, or its off hand has any.
  - The AC is asked unless `SetIllegal`, `ArmourUntrained` or `ShieldUntrained` was found. It places the kit on the stand-in, reads `Armour.VisibleAC`, folds `WeaponSetsSwapped` and reads it again. The better one counts.
- [ ] **Step 5: Implement `Kits.Issue`.** In this order: `ArgumentException` unless the unit is a party unit of the kit's class; `InvalidOperationException` in a fight; `Problems` at **`held.SuggestedArray`**, any problem of any kind refuses, with all texts joined; `Armour.CanWear` for the unit itself on every piece; then the item events and, when `CoinStart` is above 0, `CoinChanged(coin, CoinSource.Kit)`. Each event is folded with `InventoryFold.Apply` as it is made, and the state returned is the fold's. An item takes `s.NextItemId`. An instance's `StackMax` is `ItemRules.StackMaxOf` and its `Spent` is that minus 1, so each instance is one piece or one dose. Dose 1 goes to belt slot `i`; each later one to the slot `Belt.Length`, followed by `ItemMerged(new, stack, 1)`. A second issue needs no check of its own: the fold refuses an `ItemCreated` on a held slot with `InvalidOperationException`, and `A_kit_is_issued_once_and_never_in_a_fight` pins that.
- [ ] **Step 6: Rules 37.** `RulesVersion.Current = 37`; its history gains, in front: `Version 37 (M1-19c): kit records; a run start builds the hero from its inputs, issues its class's kit as item events in the creation order of SK 4.1 with 15 coin from the kit, and gives the starting supply. No command's outcome changes.`
- [ ] **Step 7: Run the verification set.** No generated file moves. Expected Core.Tests: **8,871** (+38).
- [ ] **Step 8: Mutation check.** Run each, see at least the test named fail, undo it:

| Mutation in `Kits.cs` | Fails in the finished PR (of 252) | One that must |
|---|---|---|
| create set B before set A | 10 | `The_Vanguard_kit_is_issued_as_eight_events_in_creation_order` |
| `EverHeld: false` | 11 | `Every_kit_instance_has_origin_kit_floor_0_and_is_ever_held` |
| origin floor 1 | 11 | the same |
| `CoinSource.Found` | 9 | `Kit_issue_emits_CoinChanged_15_from_kit` |
| `Issue` asks `Problems` at the hero's own array | 6 | `A_Strained_arrangement_is_still_issued_whole` |
| no `CanWear` in `Issue` | 2 | `CanWear_is_asserted_on_the_unit_itself` |
| the worse set decides the AC | 4 | `The_AC_is_asked_of_a_kit_that_can_be_worn` |
| Nick counts in the main hand | 5 | `A_verb_counts_where_the_weapon_is_held` |
| Strain turns the verb off | 2 | `A_Strength_minus_one_arrangement_reports_Strained_and_nothing_else` |
| a shield's bash counts as a type | 2 | `A_shields_bash_is_not_a_damage_type_of_the_kit` |
| no fight check | 1 | `A_kit_is_issued_once_and_never_in_a_fight` |

- [ ] **Step 9: Commit** the eight files: `M1-19c: kit problems and kit issue (rules 37)`.

---

### Task 3: The V21 checks

**Files:**
- Create: `src/Core/Validation/Checks/V21Checks.cs`, `tests/Core.Tests/V21CheckTests.cs`
- Modify: `src/Core/Validation/StaticChecks.cs`, `src/Core/Classes/HeroCreation.cs` (`ScoresText` from `private` to `internal`), `content/registry/checks.json`, `docs/roadmap/README.md`, `tests/Core.Tests/ArchitectureTests.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`

**Interfaces:**
- Consumes: `Kits.Problems`, `Kits.ArmourClasses`, `HeroCreation.Arrangements`, `RulesContext.ContentFiles`, `IStaticCheck`, `CheckFailure`.
- Produces: `public abstract class KitCheck : IStaticCheck`, `public abstract class KitRulesCheck : KitCheck`, and ten sealed checks, each with a public parameterless constructor:

| Class | Id | Reads |
|---|---|---|
| `KitMundaneCheck` | `V21.KitMundane` | kits, items |
| `KitHealingCheck` | `V21.KitHealing` | kits, items, inventory |
| `KitNoTrinketCheck` | `V21.KitNoTrinket` | kits, items |
| `KitCoinCheck` | `V21.KitCoin` | kits |
| `KitSetLegalCheck` | `V21.KitSetLegal` | `RulesContext.ContentFiles` |
| `KitTrainedCheck` | `V21.KitTrained` | the same; the three `...Untrained` kinds and `Strained` |
| `KitTwoTypesCheck` | `V21.KitTwoTypes` | the same |
| `KitVerbPerSetCheck` | `V21.KitVerbPerSet` | the same |
| `KitHasFallbackDamageCheck` | `V21.KitHasFallbackDamage` | the same |
| `KitAcFloorCheck` | `V21.KitAcFloor` | the same |

- [ ] **Step 1: Write the failing tests.** `tests/Core.Tests/V21CheckTests.cs`:

```csharp
using System.Text.RegularExpressions;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19c Task 3: the V21 <c>StartingKits</c> static checks (SK 9.2 (a) to (e)). Each fixture loads, and is run through all
/// ten checks: <see cref="Fails"/> asserts the whole list, so no other check fires and none throws.
/// </summary>
public class V21CheckTests
{
    private static readonly IStaticCheck[] Checks =
        [.. StaticChecks.All.Where(c => c.Id.Value.StartsWith("V21.", StringComparison.Ordinal))];

    private const string Trinket = """{"id": "item.trinket.button", "family": "family.button", "category": "trinket", "rarity": "mundane", "size": 1, "equip": {"slot": "trinket"}, "beltable": false}""";
    private const string TrinketFamily = """{"id": "family.button", "category": "trinket"}""";
    private const string Tonic = """{"id": "item.tonic.bitters", "family": "family.tonic", "category": "consumable", "kind": "tonic", "rarity": "common", "size": 1, "equip": {"slot": "none"}, "beltable": true}""";
    private const string TonicFamily = """{"id": "family.tonic", "category": "consumable"}""";

    private static readonly (string, Func<string, string>)[] WithTrinket =
        [Append(ItemsKind.File, Trinket), Append(FamiliesKind.File, TrinketFamily), Named("item.trinket.button")];

    private static readonly (string, Func<string, string>)[] WithTonic =
        [Append(ItemsKind.File, Tonic), Append(FamiliesKind.File, TonicFamily), Named("item.tonic.bitters")];

    private static (string, Func<string, string>) Named(string id) =>
        Append("strings/en.json", $$"""{"key": "{{id}}.name", "text": "Fixture", "field": "name"}""");

    private static ContentSet Load(params (string File, Func<string, string> Edit)[] edits) =>
        ContentLoader.Load(ItemFixtures.EditedRepository(edits));

    private static void Fails((string, Func<string, string>)[] edits, params (string Id, string Key, string Problem)[] expected)
    {
        var content = Load(edits);
        Assert.Equal(
            expected.Select(e => new CheckFailure(new CheckId("V21." + e.Id), KitsKind.File, e.Key, e.Problem)),
            Checks.SelectMany(c => c.Run(content)));
    }

    [Theory]
    [InlineData("V21.KitMundane")]
    [InlineData("V21.KitHealing")]
    [InlineData("V21.KitNoTrinket")]
    [InlineData("V21.KitCoin")]
    [InlineData("V21.KitSetLegal")]
    [InlineData("V21.KitTrained")]
    [InlineData("V21.KitTwoTypes")]
    [InlineData("V21.KitVerbPerSet")]
    [InlineData("V21.KitHasFallbackDamage")]
    [InlineData("V21.KitAcFloor")]
    public void Each_V21_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        var row = Catalogue.Content.Find<CheckRow>(id)!;
        Assert.Equal((Phase.S, "build", "pr", "M1", "starting kits"), (row.Phase, row.Class, row.CiTier, row.Wave, row.Owner));
        Assert.Empty(check.Run(Catalogue.Content));
        Assert.Equal(10, Checks.Length);
    }

    // A result is cached by the digest of the files a check declares, so each names every file it looks at.
    [Fact]
    public void Each_check_declares_the_files_it_reads()
    {
        string[] Reads(string id) => [.. Checks.Single(c => c.Id.Value == "V21." + id).Reads];
        Assert.Equal([KitsKind.File, ItemsKind.File], Reads("KitMundane"));
        Assert.Equal([KitsKind.File, ItemsKind.File, InventoryKind.File], Reads("KitHealing"));
        Assert.Equal([KitsKind.File, ItemsKind.File], Reads("KitNoTrinket"));
        Assert.Equal([KitsKind.File], Reads("KitCoin"));
        Assert.All(Checks.OfType<KitRulesCheck>(), c => Assert.Equal(RulesContext.ContentFiles.ToArray(), c.Reads.ToArray()));
        Assert.Equal(6, Checks.OfType<KitRulesCheck>().Count());
    }

    // --- (a) ---

    [Fact]
    public void A_notable_weapon_fails_KitMundane() =>
        Fails(
            [Kit("\"main\": \"item.weapon.warhammer\"", "\"main\": \"item.weapon.gatebreaker\"")],
            ("KitMundane", "$.kits[0].sets.A.main", "\"item.weapon.gatebreaker\" is not a mundane item; a kit's weapons, shield and armour are."));

    [Fact]
    public void A_notable_armour_fails_KitMundane() =>
        Fails(
            OtherKit("item.armour.duskleather_jerkin", potions: 2),
            ("KitMundane", "$.kits[1].armour", "\"item.armour.duskleather_jerkin\" is not a mundane item; a kit's weapons, shield and armour are."));

    // --- (b) ---

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Another_number_of_potions_fails_KitHealing(int count) =>
        Fails(
            [Kit("\"count\": 2", $"\"count\": {count}")],
            ("KitHealing", "$.kits[0].belt[0].count", $"the kit has {count} healing potions; heroKitPotions is 2."));

    [Fact]
    public void KitHealing_reads_the_number_from_the_tuning() =>
        Fails(
            [Swap(InventoryKind.File, "\"heroKitPotions\": 2", "\"heroKitPotions\": 3")],
            ("KitHealing", "$.kits[0].belt[0].count", "the kit has 2 healing potions; heroKitPotions is 3."));

    [Fact]
    public void An_empty_belt_fails_KitHealing() =>
        Fails(
            [Kit(BeltLine, "\"belt\": []")],
            ("KitHealing", "$.kits[0].belt", "the belt holds 0 stacks; a hero's kit has one belt slot of healing potions."));

    /// <summary>The second entry must be another beltable item, and none ships; one dose of each leaves no merge to make room for.</summary>
    [Fact]
    public void A_second_belt_slot_fails_KitHealing() =>
        Fails(
            [
                .. WithTonic, Swap(InventoryKind.File, "\"heroKitPotions\": 2", "\"heroKitPotions\": 1"),
                Kit(BeltLine, "\"belt\": [{\"item\": \"item.potion.healing\", \"count\": 1}, {\"item\": \"item.tonic.bitters\", \"count\": 1}]"),
            ],
            ("KitHealing", "$.kits[0].belt", "the belt holds 2 stacks; a hero's kit has one belt slot of healing potions."),
            ("KitHealing", "$.kits[0].belt[1].item", "\"item.tonic.bitters\" is not a healing potion."));

    [Fact]
    public void Another_consumable_fails_KitHealing() =>
        Fails(
            [.. WithTonic, Kit(BeltLine, "\"belt\": [{\"item\": \"item.tonic.bitters\", \"count\": 1}]")],
            ("KitHealing", "$.kits[0].belt[0].item", "\"item.tonic.bitters\" is not a healing potion."));

    // --- (c) ---

    [Theory]
    [InlineData("\"coinStart\": 15", "\"coinStart\": 14", "14")]
    [InlineData("\"coinStart\": 15", "\"coinStart\": 0", "0")]
    [InlineData("\"coinStart\": 15,", "", "missing")]
    public void Another_coin_fails_KitCoin(string from, string to, string found) =>
        Fails([Kit(from, to)], ("KitCoin", "$.kits[0].coinStart", $"coinStart is {found}; a hero's kit has 15."));

    /// <summary>A trinket in a hand loads. It is no weapon either, so the set is illegal and has no verb, and nothing throws.</summary>
    [Fact]
    public void A_trinket_fails_KitNoTrinket() =>
        Fails(
            [.. WithTrinket, Kit(SetB, "\"B\": {\"main\": \"item.trinket.button\"}")],
            ("KitNoTrinket", "$.kits[0].sets.B.main", "\"item.trinket.button\" is a trinket; a kit has none."),
            ("KitSetLegal", "$.kits[0].sets.B", "\"item.trinket.button\" is not a legal set: WrongHand (W 11.1)."),
            ("KitTwoTypes", "$.kits[0].sets", "the weapons deal 1 physical damage types; a kit has at least 2."),
            ("KitVerbPerSet", "$.kits[0].sets.B", "no weapon of the set has a verb that works in its hand."));

    // --- (d) ---

    [Fact]
    public void A_shield_beside_a_two_handed_weapon_fails_KitSetLegal() =>
        Fails(
            [Kit("\"main\": \"item.weapon.greataxe\"", "\"main\": \"item.weapon.greataxe\", \"off\": \"item.shield.shield\"")],
            ("KitSetLegal", "$.kits[0].sets.B", "\"item.weapon.greataxe\" beside \"item.shield.shield\" is not a legal set: HandBlocked (W 11.1)."));

    [Theory]
    [InlineData("\"armourTraining\": \"heavy\"", "\"armourTraining\": \"medium\"", "armour", "item.armour.chain_mail")]
    [InlineData("\"shields\": true", "\"shields\": false", "sets.A.off", "item.shield.shield")]
    public void Untrained_armour_or_shield_fails_KitTrained(string from, string to, string key, string item) =>
        Fails([Swap(ClassesKind.File, from, to)], ("KitTrained", "$.kits[0]." + key, $"\"class.vanguard\" is not trained in \"{item}\"."));

    [Fact]
    public void Untrained_weapons_fail_KitTrained_alone() =>
        Fails(
            [Swap(ClassesKind.File, "\"martial\": \"all\"", "\"martial\": \"none\"")],
            ("KitTrained", "$.kits[0].sets.A.main", "\"class.vanguard\" is not trained in \"item.weapon.warhammer\"."),
            ("KitTrained", "$.kits[0].sets.B.main", "\"class.vanguard\" is not trained in \"item.weapon.greataxe\"."));

    private static readonly (string, Func<string, string>) StrengthZero = Swap(
        ClassesKind.File,
        "\"suggestedArray\": {\"strength\": 3, \"dexterity\": -1, \"constitution\": 2, \"intelligence\": 0,",
        "\"suggestedArray\": {\"strength\": 0, \"dexterity\": -1, \"constitution\": 2, \"intelligence\": 3,");

    [Fact]
    public void Strain_at_the_suggested_array_fails_KitTrained_alone() =>
        Fails(
            [StrengthZero],
            ("KitTrained", "$.kits[0].sets.B.main", "\"item.weapon.greataxe\" strains a Strength of 0."),
            ("KitTrained", "$.kits[0].armour", "\"item.armour.chain_mail\" strains a Strength of 0."));

    [Fact]
    public void One_damage_type_fails_KitTwoTypes() =>
        Fails(
            [Kit(SetB, "\"B\": {\"main\": \"item.weapon.flail\"}")],
            ("KitTwoTypes", "$.kits[0].sets", "the weapons deal 1 physical damage types; a kit has at least 2."));

    /// <summary>SK 2.3 F10's own case: a dagger alone, whose Nick needs an off hand.</summary>
    [Fact]
    public void A_dagger_alone_fails_KitVerbPerSet() =>
        Fails(
            [Kit(SetB, "\"B\": {\"main\": \"item.weapon.dagger\"}")],
            ("KitVerbPerSet", "$.kits[0].sets.B", "no weapon of the set has a verb that works in its hand."));

    [Fact]
    public void No_fallback_damage_type_fails_KitHasFallbackDamage() =>
        Fails(
            [Swap(ClassesKind.File, "\"fallbackDamageTypes\": [\"bludgeoning\", \"slashing\"]", "\"fallbackDamageTypes\": [\"piercing\"]")],
            ("KitHasFallbackDamage", "$.kits[0].sets", "no weapon deals a fallback damage type of \"class.vanguard\"."));

    // --- (e) ---

    [Theory]
    [InlineData("\"acFloor\": 16", "\"acFloor\": 10", "acFloor is 10; it is at least 11, the lowest AC a party member may have (AR-20).")]
    [InlineData(",\n   \"acFloor\": 16", "", "acFloor is missing; it is at least 11, the lowest AC a party member may have (AR-20).")]
    [InlineData("\"acFloor\": 16", "\"acFloor\": 19", "the better set has AC 18, below the kit's 19.")]
    public void An_acFloor_too_low_missing_or_not_reached_fails_KitAcFloor(string from, string to, string problem) =>
        Fails([Kit(from, to)], ("KitAcFloor", "$.kits[0].acFloor", problem));

    /// <summary>Only a kit whose AC reads Dexterity can fail this clause alone: heavy armour gives one AC in all arrangements.</summary>
    [Fact]
    public void An_arrangement_below_eleven_fails_KitAcFloor() =>
        Fails(
            [.. OtherKit(potions: 2, acFloor: 11), Swap(ArmourKind.File, "\"light\": [12,", "\"light\": [11,")],
            ("KitAcFloor", "$.kits[1].acFloor", "with the array (0, -1, +1, +1, +2, +3) the better set has AC 10, below 11."));

    /// <summary>
    /// The M1-19a carry, "KitAcFloor only when KitSetLegal and KitTrained would pass": the runner orders checks by id and shows none
    /// another's result, so KitAcFloor asks itself. The number is asked all the same.
    /// </summary>
    [Fact]
    public void KitAcFloor_asks_the_AC_only_of_a_legal_trained_kit()
    {
        var floor = Kit("\"acFloor\": 16", "\"acFloor\": 19");
        string[] AcFloorOf(params (string, Func<string, string>)[] edits) =>
            [.. Checks.Single(c => c.Id.Value == "V21.KitAcFloor").Run(Load(edits)).Select(f => f.Problem)];

        Assert.Empty(AcFloorOf(floor, Swap(ClassesKind.File, "\"shields\": true", "\"shields\": false")));
        Assert.Empty(AcFloorOf(floor, Swap(ClassesKind.File, "\"martial\": \"all\"", "\"martial\": \"none\"")));
        Assert.Empty(AcFloorOf(floor, StrengthZero));
        Assert.Empty(AcFloorOf(floor, Kit(SetB, "\"B\": {\"main\": \"item.potion.healing\"}")));
        Assert.Equal(
            ["acFloor is 10; it is at least 11, the lowest AC a party member may have (AR-20)."],
            AcFloorOf(Kit("\"acFloor\": 16", "\"acFloor\": 10"), Swap(ClassesKind.File, "\"shields\": true", "\"shields\": false")));
    }

    // --- The shared parts ---

    /// <summary>
    /// The 19a carry: content that loads and that <see cref="RulesContext.Create"/> refuses is a failure at the kit, never a throw
    /// out of a check. The other four checks do not build the rules.
    /// </summary>
    [Fact]
    public void Content_the_rules_refuse_is_one_failure_a_check()
    {
        var content = Load(RulesRefused);
        string message = Assert.Throws<ContentLoadException>(() => RulesContext.Create(content)).Message;

        var failures = Checks.SelectMany(c => c.Run(content)).ToArray();
        Assert.Equal(Checks.OfType<KitRulesCheck>().Select(c => c.Id), failures.Select(f => f.Check));
        Assert.All(failures, f => Assert.Equal(
            (KitsKind.File, "$.kits", "the rules cannot be built from this content: " + message), (f.File, f.Field, f.Problem)));
    }

    // An effect on a number that is not one: the loader does not know the numbers, the rules do.
    private static readonly (string, Func<string, string>) RulesRefused = (
        "effects/effects.json",
        _ => "{\"effects\": [" + ContestKit.Def("trait.x", "trait", "{\"target\": \"nothing\", \"add\": 1}") + "]}");

    [Fact]
    public void Content_without_kits_passes()
    {
        ContentSet WithoutKits(params (string File, Func<string, string> Edit)[] edits) =>
            ContentLoader.Load([.. ItemFixtures.EditedRepository(edits).Where(f => f.Name != KitsKind.File)]);

        Assert.All(Checks, c => Assert.Empty(c.Run(WithoutKits())));
        Assert.All(Checks, c => Assert.Empty(c.Run(WithoutKits(RulesRefused)))); // no kit, so the rules are not built
    }

    // --- The README table ---

    [Fact]
    public void Every_V21_M1_clause_is_a_check_a_refusal_or_a_named_deferral()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoRoot.Find(), "docs", "roadmap", "README.md"));
        int start = Array.FindIndex(lines, l => l.StartsWith("### V21 (a) to (e) on the M1 data", StringComparison.Ordinal));
        Assert.True(start >= 0, "The README has no V21 table.");
        var rows = lines
            .Skip(start + 1)
            .TakeWhile(l => !l.StartsWith('#'))
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal))
            .Skip(1)
            .Select(l => l.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray())
            .ToArray();

        // SK 9.2's M1 clauses, in its order: a missing or repeated clause fails.
        Assert.Equal(
            [
                ("(a) `KitMundane`", "check"), ("(b) `KitHealing`, hero", "check + refusal"), ("(b) `KitHealing`, recruit", "deferral"),
                ("(c) `KitNoTrinket`", "check + refusal"), ("(c) `KitPackEmpty`", "refusal"), ("(c) `KitCoin`, hero", "check + refusal"),
                ("(c) `KitCoin`, companion", "deferral"), ("(d) `KitSetLegal`", "check"), ("(d) `KitTrained`", "check"),
                ("(d) `KitTwoTypes`", "check"), ("(d) `KitVerbPerSet`", "check"), ("(d) `KitVerbPerSet`, on-hit", "deferral"),
                ("(d) `KitVerbPerSet`, focus and `fallbackOnly`", "deferral"), ("(d) `KitHasFallbackDamage`", "check"),
                ("(e) `KitAcFloor`, the number", "check + refusal"), ("(e) `KitAcFloor`, suggested", "check"),
                ("(e) `KitAcFloor`, arrangements", "check"),
            ],
            rows.Select(r => (r[0], r[2])));

        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            Assert.Equal(4, row.Length);
            Assert.All(row, cell => Assert.False(string.IsNullOrWhiteSpace(cell)));
            var ids = Regex.Matches(row[3], @"`(V21\.[A-Za-z0-9]+)`").Select(m => m.Groups[1].Value).ToArray();
            Assert.Equal(row[2].Contains("check", StringComparison.Ordinal), ids.Length > 0);
            Assert.Equal(row[2] == "deferral", Regex.IsMatch(row[3], "^M(1-21|2-09|2-21) "));
            Assert.All(ids, id => Assert.Contains("`" + id["V21.".Length..] + "`", row[0], StringComparison.Ordinal)); // its own clause's check
            named.UnionWith(ids);
        }

        Assert.Equal(Checks.Select(c => c.Id.Value).Order(StringComparer.Ordinal), named.Order(StringComparer.Ordinal));
    }
}
```

In `ArchitectureTests`, before the `ContentFiles` test:

```csharp
    /// <summary>
    /// The M1-19a carry: a check reports what <see cref="ClassModel.Kits.Problems"/> says and never issues a kit or starts a run,
    /// which throw on a bad one. A text scan of the code's lines; comment lines are left out.
    /// </summary>
    [Fact]
    public void No_static_check_calls_Kits_Issue()
    {
        string validation = Path.Combine(RepoRoot.Find(), "src", "Core", "Validation");
        var hits = Directory.EnumerateFiles(validation, "*.cs", SearchOption.AllDirectories)
            .SelectMany(path => File.ReadAllLines(path).Select(line => (File: Path.GetFileName(path), Line: line.Trim())))
            .Where(l => !l.Line.StartsWith("//", StringComparison.Ordinal))
            .Where(l => Regex.IsMatch(l.Line, @"\b(?:Kits\.Issue|RunStart\.\w+)\s*\(", RegexOptions.CultureInvariant));
        Assert.Empty(hits);
    }
```

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: `error CS0246` for `KitRulesCheck`. After Step 3 the file compiles and nearly all of `V21CheckTests` still fails, because `Checks` is read from `StaticChecks.All`. Step 4 leaves only the table test failing, and Step 5 passes it. The code and the rows of Step 4 go in together: `RepositoryContentTests` fails with either alone.
- [ ] **Step 3: Implement the checks.** A failure is at `$.kits[i].<key>` in `classes/kits.json`, with the texts of the tests. `KitRulesCheck.Check` returns at once when there is no kit; else it calls `RulesContext.Create(content)` in a `try` that catches **`ContentLoadException` only** and reports it as one failure at `$.kits` (`the rules cannot be built from this content: ` and the message); then it reports the kinds it owns from `Kits.Problems(rules, held, kit, held.SuggestedArray)`. No check calls `Kits.Issue` or starts a run. `KitAcFloorCheck` first asks whether `acFloor` is present and at least 11; returns if any problem is `Strained` or an earlier kind; then reports `AcBelowFloor`, and the first lowest arrangement whose better AC is below 11, with `HeroCreation.ScoresText` in the text.
  - `KitMundaneCheck`: each of the five gear slots (main and off of both sets, the armour) holds an item of `Rarity.Mundane`.
  - `KitHealingCheck`: fail at `belt` when `Belt.Length != 1`. For each entry, fail at `belt[i].item` unless its item is `{ Kind: ConsumableKind.Potion, Use.Effect.Kind: ItemEffectKind.HealRecovery }` (never compare the id); else fail at `belt[i].count` when the count is not `HeroKitPotions` of `content.Find<InventoryTuning>(InventoryTuning.RecordId) ?? InventoryTuning.Default`.
  - `KitNoTrinketCheck`: no gear slot holds an item with `Category == ItemCategory.Trinket`. Not the belt (plan call 1).
  - `KitCoinCheck`: `CoinStart` is present and equals `Kits.HeroCoinStart`.
- [ ] **Step 4: Register them.** In `StaticChecks.All` in the order above, and in `content/registry/checks.json` ten rows in the same order, directly before `V19.DrawLedger`, each of this form:

```json
    {
      "id": "V21.KitMundane",
      "owner": "starting kits",
      "phase": "s",
      "deps": [],
      "uses": [],
      "class": "build",
      "action": "fail the build",
      "wave": "M1",
      "ciTier": "pr"
    },
```

- [ ] **Step 5: The README table.** In `docs/roadmap/README.md`, directly before `## All steps in order`, add this section, then the table of "V21 (a) to (e): where each clause is held" above, unchanged (17 rows; `V21CheckTests` parses it):

```markdown
### V21 (a) to (e) on the M1 data

SK 9.2's M1 clauses, read by the same rule (owner ruling 3 of 2026-12-03): each is a load refusal, a static check that passes
on `content/`, or a named deferral. Each `V21.*` check is in `StaticChecks.All` and has a row in
`content/registry/checks.json`; its failing fixture still loads. Clause (f) is M1-33's, and (g) to (m) are later waves'.
`V21CheckTests` parses this table.
```

- [ ] **Step 6: Run the content-hash generator, then the verification set.** `Manifest` begins `d38229d9`. Expected Core.Tests: **8,911** (+40).
- [ ] **Step 7: Mutation check.** `KitMundane` lets `common` pass → 2 fail (`A_notable_weapon_...`, `A_notable_armour_fails_KitMundane`); `KitHealing` accepts a second slot → 1 (`A_second_belt_slot_fails_KitHealing`); the `ContentLoadException` not caught → 1 (`Content_the_rules_refuse_is_one_failure_a_check`); the arrangements not asked → 1 (`An_arrangement_below_eleven_fails_KitAcFloor`); `KitAcFloor` never skips → 1 (`KitAcFloor_asks_the_AC_only_of_a_legal_trained_kit`); no early return for content without a kit → 1 (`Content_without_kits_passes`); a check that calls `Kits.Issue` → 1 (`No_static_check_calls_Kits_Issue`).
- [ ] **Step 8: Commit** the eight files: `M1-19c: the V21 starting-kit checks`.

---

### Task 4: The run start

**Files:**
- Create: `src/Core/Run/RunStart.cs`, `tests/Core.Tests/RunStartTests.cs`
- Modify: `tests/Core.Tests/ClassFixtures.cs`, `tests/Core.Tests/CreatedHeroTests.cs`, `tests/Core.Tests/HeroReplayTests.cs`

**Interfaces:**
- Consumes: `HeroCreation.Build`, `RulesContext.FindKitOf`, `Kits.Issue`, `GameState.Create(map, units, seed, config, unlocks, hero)`, `Supply.Gain(rules, s, amount, source)`, `HitPoints.Max`.
- Produces, in `Dungeon.Core`:

```csharp
public static class RunStart
{
    public static readonly UnitId HeroId = new(1);
    public static (GameState State, ImmutableArray<GameEvent> Events) Begin(
        RulesContext rules, GridMap map, GridPos heroAt, ulong seed, HeroInputs hero,
        RunConfig? config = null, UnlockSnapshot? unlocks = null, IEnumerable<Unit>? others = null);
}
```

- [ ] **Step 1: Write the failing tests.** Add to `ClassFixtures`:

```csharp
    /// <summary>The open 7 by 3 map and the seed of the created hero's scenes. The tests that roll a contest or an attack there
    /// depend on this seed.</summary>
    public static readonly GridMap Field = GridMap.Parse(".......", ".......", ".......");
    public const ulong FieldSeed = 7;

    /// <summary>
    /// The default Vanguard as a run starts it (<see cref="RunStart.Begin"/>), kit, coin and supply included, at (1, 1) of
    /// <see cref="Field"/>. <see cref="Created"/> stays the hero without a kit.
    /// </summary>
    public static GameState Started(HeroInputs? hero = null, params Unit[] others) =>
        RunStart.Begin(
            Rules, Field, new GridPos(1, 1), FieldSeed, hero ?? HeroCreation.Defaults(Rules, VanguardId), others: others).State;
```

`CreatedHeroTests` and `HeroReplayTests` use `ClassFixtures.Field` and `ClassFixtures.FieldSeed` for their own map and seed 7 (the `Seed` constant of `HeroReplayTests` goes). `tests/Core.Tests/RunStartTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-19c Task 4: <see cref="RunStart.Begin"/>, and the started Vanguard in play on the shipped content (SK 4.1, 4.2; VG 5.5).
/// Unit 1 is the hero at (1, 1), unit 2 a foe on its east side.
/// </summary>
public class RunStartTests
{
    private static readonly UnitId H = RunStart.HeroId;
    private static readonly UnitId F = new(2);
    private static readonly RulesContext R = ClassFixtures.Rules;
    private static readonly HeroInputs Defaults = HeroCreation.Defaults(R, ClassFixtures.VanguardId);
    private static readonly Abilities Weak = new(-1, 3, 2, 0, 1, 1);

    private static long Number(GameState s, string id) => Effects.Number(R, s, H, id);

    private static (GameState State, GameEvent[] Events) Begin(RulesContext rules, HeroInputs? hero = null)
    {
        var (state, events) = RunStart.Begin(rules, GridMap.Parse(".."), new GridPos(1, 0), 7, hero ?? Defaults);
        return (state, [.. events]);
    }

    private static GameState Swapped(GameState s)
    {
        var r = Engine.Apply(s, new SwapWeaponSetsCommand(H), R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    [Fact]
    public void A_run_starts_with_the_kit_then_the_supply()
    {
        var (s, events) = Begin(R);
        Assert.Equal([.. KitIssueTests.VanguardEvents(H), new SupplyChanged(2, SupplySource.Start)], events);
        Assert.Equal((15, 2, 5, 7), (s.Coin, s.Supply, s.Items.Length, s.NextItemId));
        Assert.Equal((H, new GridPos(1, 0), 7UL), (s.Hero, s.FindUnit(H)!.Pos, s.RunSeed));
    }

    /// <summary>
    /// Folded over the bare hero, the events give the started state to the byte. So the start writes nothing outside them: no
    /// stream, tick, phase or counter moves but the fold's own.
    /// </summary>
    [Fact]
    public void The_events_alone_rebuild_the_started_state()
    {
        var hero = HeroCreation.Build(R, Defaults, H, new GridPos(0, 0));
        var bare = GameState.Create(GridMap.Parse(".."), [hero], 7, hero: H);
        var (started, events) = RunStart.Begin(R, GridMap.Parse(".."), new GridPos(0, 0), 7, Defaults);

        Assert.Equal(Snapshot.Save(started), Snapshot.Save(events.Aggregate(bare, InventoryFold.Apply)));
        Assert.Equal((bare.Tick, bare.Phase, bare.NextEventSeq), (started.Tick, started.Phase, started.NextEventSeq));
    }

    /// <summary>VG 5.5's level-1 row: HP 21, Recovery 8, AC 18, +5 to hit with either weapon, difficulty 13.</summary>
    [Fact]
    public void The_started_Vanguard_matches_VG_5_5_at_level_1()
    {
        var s = ClassFixtures.Started(others: ToughFoe(2, 2, 1));
        Assert.Equal((21, 21L), (s.FindUnit(H)!.Hp, HitPoints.Max(R, s, H)));
        Assert.Equal((8, 13, 18), (Number(s, "recovery"), Number(s, "abilityDifficulty"), Number(s, "armourClass")));

        var hammer = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F);
        var axe = WeaponAttack.Plan(R, Swapped(s), H, R.Ability(Attack), AttackMode.Melee, F);
        Assert.Equal((5, "item.weapon.warhammer", "1d8"), (hammer.Setup.Bonus, hammer.Source.Item!.Id, hammer.Source.Die.ToString()));
        Assert.Equal((5, "item.weapon.greataxe", "1d12"), (axe.Setup.Bonus, axe.Source.Item!.Id, axe.Source.Die.ToString()));
    }

    /// <summary>The M1-17c carry, "speed 5 in the kit": chain mail takes 1 from 6, with either set in hand.</summary>
    [Fact]
    public void The_started_Vanguard_has_speed_five_and_AC_18_then_16()
    {
        var a = ClassFixtures.Started();
        var b = Swapped(a);
        Assert.Equal((5, 18), (Number(a, "speed"), Number(a, "armourClass")));
        Assert.Equal((5, 16), (Number(b, "speed"), Number(b, "armourClass")));
        Assert.False(Armour.IsStrained(R, a, H));
    }

    [Fact]
    public void A_kit_potion_heals_8_and_leaves_one()
    {
        var s = ClassFixtures.Started();
        s = s with { Units = [s.FindUnit(H)! with { Hp = 5 }] };
        var r = Engine.Apply(s, new DrinkCommand(H, 5), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal((13, 2), (r.State.FindUnit(H)!.Hp, r.State.Items[4].Spent));
    }

    /// <summary>The M1-18b carry: a run has supply, so its first short rest is no longer refused.</summary>
    [Fact]
    public void A_short_rest_is_no_longer_refused_for_supply_after_run_start()
    {
        var bare = GameState.Create(GridMap.Parse("."), [HeroCreation.Build(R, Defaults, H, new GridPos(0, 0)) with { Hp = 5 }], 7, hero: H);
        Assert.Equal(CommandError.NoSupply, Engine.Apply(bare, new ShortRestCommand(), R).Error);

        var s = ClassFixtures.Started();
        var r = Engine.Apply(s with { Units = [s.FindUnit(H)! with { Hp = 5 }] }, new ShortRestCommand(), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal((16, 1), (r.State.FindUnit(H)!.Hp, r.State.Supply));
    }

    /// <summary>
    /// SK 4.6 and lead's call: a Strength of 0 or -1 is a legal hero, gets the whole kit and starts Strained: speed 3, its AC
    /// unchanged (AR 7.1).
    /// </summary>
    [Fact]
    public void A_Strained_arrangement_still_starts()
    {
        var (s, events) = Begin(R, Defaults with { Array = Weak });
        Assert.Equal(Begin(R).Events, events);
        Assert.True(Armour.IsStrained(R, s, H));
        Assert.Equal((3, 18), (Number(s, "speed"), Number(s, "armourClass")));
        Assert.Equal((3, 16), (Number(Swapped(s), "speed"), Number(Swapped(s), "armourClass")));
    }

    [Fact]
    public void Every_arrangement_starts_at_full_HP_and_120_start_Strained()
    {
        int strained = 0;
        foreach (var array in HeroCreation.Arrangements(R.FindClass(ClassFixtures.VanguardId)!))
        {
            var s = Begin(R, Defaults with { Array = array }).State;
            Assert.Equal(HitPoints.Max(R, s, H), s.FindUnit(H)!.Hp);
            bool weak = array.Strength < 1;
            Assert.Equal((weak, weak ? 3L : 5L), (Armour.IsStrained(R, s, H), Number(s, "speed")));
            strained += weak ? 1 : 0;
        }

        Assert.Equal(120, strained);
    }

    [Fact]
    public void Inputs_that_creation_refuses_throw_with_its_text()
    {
        var bad = Defaults with { Array = new Abilities(5, 5, 5, 5, 5, 5), StanceId = "stance.nobody" };
        string text = Assert.Throws<ArgumentException>(() => HeroCreation.Build(R, bad, H, new GridPos(0, 0))).Message;
        Assert.Equal(text, Assert.Throws<ArgumentException>(() => Begin(R, bad)).Message);
        Assert.Throws<ArgumentException>(() => Begin(RulesContext.Empty));
    }

    [Fact]
    public void A_class_without_a_kit_is_refused_by_name()
    {
        var rules = Rules(ClassFixtures.OtherClass());
        var ex = Assert.Throws<InvalidOperationException>(() => Begin(rules, HeroCreation.Defaults(rules, ClassFixtures.OtherId)));
        Assert.Equal("\"class.other\" has no kit in classes/kits.json, so no run can start with it.", ex.Message);
    }

    [Fact]
    public void Another_class_starts_with_its_own_kit()
    {
        var rules = Rules(OtherKit());
        var s = Begin(rules, HeroCreation.Defaults(rules, ClassFixtures.OtherId)).State;
        Assert.Equal(["item.weapon.mace", "item.weapon.dagger", "item.weapon.dagger", "item.armour.leather", "item.potion.healing"], s.Items.Select(i => i.Record));
    }

    [Fact]
    public void Other_units_config_and_unlocks_pass_through_and_a_bad_square_or_id_is_refused()
    {
        var foe = ToughFoe(2, 0, 0);
        var unlocks = new UnlockSnapshot(["unlock.x"]);
        var config = RunConfig.M1 with { RouteFloorCount = 3 };
        var s = RunStart.Begin(R, GridMap.Parse(".."), new GridPos(1, 0), 7, Defaults, config, unlocks, [foe]).State;
        Assert.Equal(foe, s.FindUnit(F));
        Assert.Equal(unlocks, s.Unlocks);
        Assert.Equal(config, s.Config);
        Assert.Throws<ArgumentException>(() => RunStart.Begin(R, GridMap.Parse(".."), new GridPos(1, 0), 7, Defaults, others: [ToughFoe(1, 0, 0)]));

        string Refused(Action start) => Assert.Throws<ArgumentException>(start).Message;
        Assert.StartsWith(
            "Invalid units: unit 1 is on non-walkable square (1, 0).",
            Refused(() => RunStart.Begin(R, GridMap.Parse(".#"), new GridPos(1, 0), 7, Defaults)), StringComparison.Ordinal);
        Assert.StartsWith(
            "Invalid units: units 1 and 2 share square (1, 0).",
            Refused(() => RunStart.Begin(R, GridMap.Parse(".."), new GridPos(1, 0), 7, Defaults, others: [ToughFoe(2, 1, 0)])), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void The_starting_supply_is_the_tunings(int start)
    {
        var (s, events) = Begin(Rules(Swap(InventoryKind.File, "\"supplyStart\": 2", $"\"supplyStart\": {start}")));
        Assert.Equal(start, s.Supply);
        Assert.Equal(start == 0 ? [] : [new SupplyChanged(start, SupplySource.Start)], events[8..]);
    }
}
```

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: `error CS0103` for `RunStart`.
- [ ] **Step 3: Implement `Begin`.** Build the hero; find its kit, or throw `InvalidOperationException` with the text of the test; `GameState.Create(map, [unit, .. others ?? []], seed, config, unlocks, HeroId)`; `Kits.Issue`; `Supply.Gain(rules, kitted, rules.Inventory.SupplyStart, SupplySource.Start)`; then assert that the hero's `Hp` equals `HitPoints.Max` and throw if not. **Never write `Hp`.** The events are the kit's, then the supply's. A supply of 0 gives no event.
- [ ] **Step 4: Run the verification set.** No generated file moves. Expected Core.Tests: **8,925** (+14).
- [ ] **Step 5: Mutation check.** The supply before the kit → 3, here `A_run_starts_with_the_kit_then_the_supply` and `The_starting_supply_is_the_tunings`; no text for a class without a kit → 1; `config` not passed on → 1 (`Other_units_config_and_unlocks_pass_through_and_a_bad_square_or_id_is_refused`); 1 added to the returned state's `Tick` → 1 (`The_events_alone_rebuild_the_started_state`). Removing the full-HP assertion fails nothing (plan call 14).
- [ ] **Step 6: Commit** the five files: `M1-19c: the run start`.

---

### Task 5: `KitIssueStable`

**Files:**
- Create: `tests/Core.Tests/KitIssueStableTests.cs`
- Modify: `content/registry/checks.json`
- Generated: `src/Core/Content/ContentHashes.g.cs`

**Interfaces:** Consumes: `RunStart.Begin`, `CommandLog`, `Replay.Run`, `Snapshot`, `StateDigest`, `HeroReplayTests.Canon`, `KitIssueTests.VanguardEvents`. Produces: nothing in code; the registry row `V21.KitIssueStable`.

- [ ] **Step 1: Write the tests.** `tests/Core.Tests/KitIssueStableTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Dungeon.Core.Validation;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// V21t <c>KitIssueStable</c> (SK 9.2; M1-19c Task 5): for any legal inputs, seed, map and square, the run start issues the
/// class's kit as one event list, in SK 4.1's creation order, and equal inputs give equal bytes. The bytes survive a save and
/// load, a content reload, and a replay of a command script from the started state. That the events alone rebuild the state, so
/// issue draws nothing and moves no clock, is pinned by <see cref="RunStartTests.The_events_alone_rebuild_the_started_state"/>.
/// A replay from a header that holds the inputs is M1-27's and M1-33's.
/// </summary>
public class KitIssueStableTests
{
    private static readonly UnitId H = RunStart.HeroId;
    private static readonly UnitId F = new(2);
    private static readonly UnitId G = new(3);
    private static readonly RulesContext R = ClassFixtures.Rules;
    private static readonly HeroInputs Defaults = HeroCreation.Defaults(R, ClassFixtures.VanguardId);

    private static (GameState State, List<string> Events) Begin(
        RulesContext? rules = null, HeroInputs? hero = null, ulong seed = 7, string[]? map = null, GridPos? at = null)
    {
        var (state, events) = RunStart.Begin(rules ?? R, GridMap.Parse(map ?? [".."]), at ?? new GridPos(0, 0), seed, hero ?? Defaults);
        return (state, HeroReplayTests.Canon(events));
    }

    [Fact]
    public void The_check_is_registered_as_a_pr_build_check()
    {
        var row = Catalogue.Content.Find<CheckRow>("V21.KitIssueStable");
        Assert.NotNull(row);
        Assert.Equal((Phase.T, "build", "pr", "M1", "starting kits"), (row.Phase, row.Class, row.CiTier, row.Wave, row.Owner));
    }

    /// <summary>
    /// The opening in SK 4.1's order, the ids it leaves and the empty pack (V21 (c)). The events are those of
    /// <see cref="RunStartTests.A_run_starts_with_the_kit_then_the_supply"/>, here as text; a new field with a default value fails neither.
    /// </summary>
    [Fact]
    public void The_kit_is_issued_in_the_creation_order_of_SK_4_1()
    {
        var (s, events) = Begin();
        Assert.Equal(HeroReplayTests.Canon([.. KitIssueTests.VanguardEvents(H), new SupplyChanged(2, SupplySource.Start)]), events);
        Assert.Equal([1, 2, 3, 4, 5], s.Items.Select(i => i.Id));
        Assert.Equal(7, s.NextItemId);
        Assert.DoesNotContain(s.Items, i => i.Location is PackSlot); // V21 (c) KitPackEmpty
    }

    [Fact]
    public void Equal_inputs_give_equal_events_and_equal_bytes()
    {
        var (one, two) = (Begin(), Begin());
        Assert.Equal(one.Events, two.Events);
        Assert.Equal(Snapshot.Save(one.State), Snapshot.Save(two.State));
        Assert.Equal(StateDigest.Bytes(one.State), StateDigest.Bytes(two.State));
    }

    /// <summary>Id 6 was merged away: the gap is kept on load, so the next item is 7 in a loaded run too.</summary>
    [Fact]
    public void The_started_state_survives_a_save_and_load()
    {
        var started = Begin().State;
        var loaded = Snapshot.Load(Snapshot.Save(started));
        Assert.Equal(Snapshot.Save(started), Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Bytes(started), StateDigest.Bytes(loaded));
        Assert.Equal(7, loaded.NextItemId);
    }

    [Fact]
    public void A_reloaded_content_issues_the_same_kit()
    {
        var files = ItemFixtures.EditedRepository().Reverse().Select(f => f with { Text = f.Text.ReplaceLineEndings("\r\n") });
        var again = Begin(RulesContext.Create(ContentLoader.Load(files)));
        Assert.Equal(Begin().Events, again.Events);
        Assert.Equal(Snapshot.Save(Begin().State), Snapshot.Save(again.State));
    }

    [Fact]
    public void The_issue_is_blind_to_the_seed_the_map_and_the_square()
    {
        var expected = Begin();
        foreach (ulong seed in new ulong[] { 0, 1, 7, (1UL << 60) - 1 })
        {
            var other = Begin(seed: seed, map: ["...", ".#.", "..."], at: new GridPos(2, 2));
            Assert.Equal(expected.Events, other.Events);
            Assert.Equal(expected.State.Items.ToArray(), other.State.Items.ToArray());
        }
    }

    /// <summary>
    /// SK 4.6: a warning never changes the kit. Every one of the 360 arrangements, and each of the 10 pairs of the class's skills,
    /// in both orders, gives the same events.
    /// </summary>
    [Fact]
    public void The_issue_is_blind_to_the_array_and_the_skills()
    {
        var expected = Begin().Events;
        var held = R.FindClass(ClassFixtures.VanguardId)!;
        foreach (var array in HeroCreation.Arrangements(held))
        {
            Assert.Equal(expected, Begin(hero: Defaults with { Array = array }).Events);
        }

        int pairs = 0;
        foreach (var (a, b) in held.SkillList.SelectMany(a => held.SkillList.Where(b => b != a).Select(b => (a, b))))
        {
            Assert.Equal(expected, Begin(hero: Defaults with { Skills = [a, b] }).Events);
            pairs++;
        }

        Assert.Equal(20, pairs);
    }

    // --- The script ---

    private static UseAbilityCommand Attack(UnitId user, UnitId target, AttackMode? mode = null) =>
        new(user, "act.attack", new UnitsTarget([target]), mode);

    /// <summary>
    /// A wall hides the hero from two foes that stand together, so it can rest; it walks round the wall and its attack starts the
    /// fight. The foes hold <c>act.attack</c>. The rolls depend on seed 2: the opener and the last attack hit, and so does the foe's.
    /// </summary>
    private static GameState Scene()
    {
        Unit Foe(int id, int x, int y) => WeaponFixtures.ToughFoe(id, x, y) with { Abilities = ["act.attack"] };
        return RunStart.Begin(
            R, GridMap.Parse(".#...", ".#...", ".#...", "....."), new GridPos(0, 0), 2, Defaults, others: [Foe(2, 3, 2), Foe(3, 3, 3)]).State;
    }

    private static readonly Command[] Script =
    [
        new SwapWeaponSetsCommand(H), // the greataxe
        new ShortRestCommand(),
        new MoveCommand(H, Direction.S),
        new MoveCommand(H, Direction.S),
        new MoveCommand(H, Direction.S),
        new MoveCommand(H, Direction.E),
        new MoveCommand(H, Direction.E),
        Attack(H, F), // starts the fight; Cleave
        new EndTurnCommand(H),
        Attack(F, H, AttackMode.Unarmed),
        new EndTurnCommand(F),
        new EndTurnCommand(G),
        new DrinkCommand(H, 5),
        new EndTurnCommand(H),
        new EndTurnCommand(F),
        new EndTurnCommand(G),
        new SwapWeaponSetsCommand(H), // the warhammer and the shield
        Attack(H, F), // Push
        new EndTurnCommand(H),
    ];

    private static (GameState Final, List<GameEvent> Events) Play(GameState s, int cut = -1)
    {
        var events = new List<GameEvent>();
        for (int i = 0; i < Script.Length; i++)
        {
            s = i == cut ? Snapshot.Load(Snapshot.Save(s)) : s;
            var r = Engine.Apply(s, Script[i], R);
            Assert.True(r.Ok, $"cut {cut}, command {i}: {r.Error}");
            events.AddRange(r.Events);
            s = r.State;
        }

        return (s, events);
    }

    [Fact]
    public void A_script_from_the_started_state_replays_identically()
    {
        var start = Scene();
        var (final, events) = Play(start);

        // The script did what it says, with the kit's own pieces.
        Assert.Equal([("verb.cleave", H), ("verb.push", H)], events.OfType<VerbFired>().Select(v => (v.Verb, v.Source)));
        Assert.Equal(
            ["item.weapon.greataxe", null, "item.weapon.warhammer"],
            events.OfType<AttackDeclared>().Where(a => a.Role == AttackRole.Primary).Select(a => a.Weapon));
        Assert.Single(events.OfType<RestCompleted>());
        Assert.Single(events.OfType<CombatStarted>());
        Assert.Equal((5, H), Assert.Single(events.OfType<ItemUsed>().Select(u => (u.Item, u.Unit))));
        Assert.Equal((2, 1, 15), (final.Items[4].Spent, final.Supply, final.Coin));

        var log = CommandLog.Load(new CommandLog(2, [.. Script]).Save());
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(start)), log.Commands, R);
        Assert.Equal(Snapshot.Save(final), Snapshot.Save(replayed));

        for (int cut = 0; cut < Script.Length; cut++)
        {
            var again = Play(start, cut);
            Assert.Equal(HeroReplayTests.Canon(events), HeroReplayTests.Canon(again.Events));
            Assert.Equal(Snapshot.Save(final), Snapshot.Save(again.Final));
        }
    }

    /// <summary>The replay a header will make (M1-33): the start again from equal inputs, then the log.</summary>
    [Fact]
    public void Two_starts_play_the_same_script_to_the_same_bytes() =>
        Assert.Equal(StateDigest.Bytes(Play(Scene()).Final), StateDigest.Bytes(Play(Scene()).Final));
}
```

- [ ] **Step 2: See the one that must fail.** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~KitIssueStableTests"`: 1 failed (`The_check_is_registered_as_a_pr_build_check`, `Assert.NotNull`), 8 passed. The eight describe code that Tasks 2 and 4 wrote. Step 5 and Task 2 Step 8 show that five can fail; the other three are guards (plan call 20).
- [ ] **Step 3: Add the row** `V21.KitIssueStable` as the last of `checks.json`: like Task 3's rows, with `"phase": "t"`. The file then has 60 rows.
- [ ] **Step 4: Run the content-hash generator, then the verification set.** `Manifest` begins `588d7988`. Expected Core.Tests: **8,934** (+9).
- [ ] **Step 5: Mutation check.** In `RunStart.Begin`, return a state with another `RunSeed` → 2 fail (`A_script_from_the_started_state_replays_identically`, `Two_starts_play_the_same_script_to_the_same_bytes`). In `Kits.cs`, read the origin's floor from the hero's square (`s.FindUnit(hero)!.Pos.X`) → 2 fail, in this file `The_issue_is_blind_to_the_seed_the_map_and_the_square`.
- [ ] **Step 6: Commit** the three files: `M1-19c: KitIssueStable`.

---

### Task 6: The creation preview

**Files:**
- Create: `tests/Core.Tests/CreationPreviewTests.cs`
- Modify: `src/Core/Run/RunStart.cs`

**Interfaces:**
- Consumes: `RunStart.Begin`, `InventoryFold.Apply`, `WeaponSetsSwapped`, `HitPoints.Recovery`, `Effects.Number`.
- Produces, in `Dungeon.Core`:

```csharp
public sealed record KitSetLine(WeaponSetId Set, string? Main, string? Off, long ArmourClass, long Speed);
public sealed record KitBeltLine(string Item, int Doses);
public sealed record CreationPreview(
    long MaxHp, long Recovery, long AbilityDifficulty, string? Armour,
    ImmutableArray<KitSetLine> Sets, ImmutableArray<KitBeltLine> Belt, int Coin, int Supply);
// RunStart
public static CreationPreview Preview(RulesContext rules, HeroInputs hero);
```

- [ ] **Step 1: Write the failing tests.** `tests/Core.Tests/CreationPreviewTests.cs`:

```csharp
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>M1-19c Task 6: <see cref="RunStart.Preview"/> (SK 4.6; CL 7.4), compared field by field, since its lists are arrays.</summary>
public class CreationPreviewTests
{
    private static readonly UnitId H = RunStart.HeroId;
    private static readonly RulesContext R = ClassFixtures.Rules;
    private static readonly HeroInputs Defaults = HeroCreation.Defaults(R, ClassFixtures.VanguardId);

    [Fact]
    public void The_default_Vanguards_preview()
    {
        var p = RunStart.Preview(R, Defaults);
        Assert.Equal((21, 8, 13), (p.MaxHp, p.Recovery, p.AbilityDifficulty));
        Assert.Equal("item.armour.chain_mail", p.Armour);
        Assert.Equal(
            [
                new KitSetLine(WeaponSetId.A, "item.weapon.warhammer", "item.shield.shield", 18, 5),
                new KitSetLine(WeaponSetId.B, "item.weapon.greataxe", null, 16, 5),
            ],
            p.Sets.ToArray());
        Assert.Equal([new KitBeltLine("item.potion.healing", 2)], p.Belt.ToArray());
        Assert.Equal((15, 2), (p.Coin, p.Supply));
    }

    /// <summary>A Strained arrangement shows its cost: speed 3, and the AC it keeps.</summary>
    [Fact]
    public void A_Strained_arrangement_previews_speed_3()
    {
        var p = RunStart.Preview(R, Defaults with { Array = new Abilities(-1, 3, 2, 0, 1, 1) });
        Assert.Equal([(18L, 3L), (16L, 3L)], p.Sets.Select(s => (s.ArmourClass, s.Speed)));
        Assert.Equal((21, 8, 9), (p.MaxHp, p.Recovery, p.AbilityDifficulty));
    }

    /// <summary>The preview is the run: every number again on a started state, with set B after the player's own swap command.</summary>
    [Fact]
    public void The_preview_equals_the_run_start_in_every_arrangement()
    {
        foreach (var array in HeroCreation.Arrangements(R.FindClass(ClassFixtures.VanguardId)!))
        {
            var hero = Defaults with { Array = array };
            var p = RunStart.Preview(R, hero);
            var a = ClassFixtures.Started(hero);
            var b = Engine.Apply(a, new SwapWeaponSetsCommand(H), R).State;
            Assert.Equal(
                (HitPoints.Max(R, a, H), HitPoints.Recovery(R, a, H), Effects.Number(R, a, H, "abilityDifficulty"), a.Coin, a.Supply),
                (p.MaxHp, p.Recovery, p.AbilityDifficulty, p.Coin, p.Supply));
            Assert.Equal(
                new[] { a, b }.Select(s => (Armour.VisibleAC(R, s, H), Effects.Number(R, s, H, "speed"))),
                p.Sets.Select(s => (s.ArmourClass, s.Speed)));
        }
    }

    [Fact]
    public void The_preview_reads_the_kit_and_the_tuning()
    {
        var rules = Rules([.. OtherKit(potions: 3), Swap(InventoryKind.File, "\"supplyStart\": 2", "\"supplyStart\": 1")]);
        var p = RunStart.Preview(rules, HeroCreation.Defaults(rules, ClassFixtures.OtherId));
        Assert.Equal("item.armour.leather", p.Armour);
        Assert.Equal(
            [
                new KitSetLine(WeaponSetId.A, "item.weapon.mace", null, 15, 6),
                new KitSetLine(WeaponSetId.B, "item.weapon.dagger", "item.weapon.dagger", 15, 6),
            ],
            p.Sets.ToArray());
        Assert.Equal([new KitBeltLine("item.potion.healing", 3)], p.Belt.ToArray());
        Assert.Equal((15, 1), (p.Coin, p.Supply));
    }

    [Fact]
    public void Inputs_that_creation_refuses_have_no_preview() =>
        Assert.StartsWith(
            "The hero cannot be created: ",
            Assert.Throws<ArgumentException>(() => RunStart.Preview(R, Defaults with { Skills = [Skill.Lore] })).Message, StringComparison.Ordinal);
}
```

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: `error CS0117` for `RunStart.Preview` and `CS0246` for `KitSetLine`.
- [ ] **Step 3: Implement `Preview`.** `Begin` on a one-square map with seed 0; every value read from that state, never from the kit record. Set B's line is read after folding `WeaponSetsSwapped(HeroId)`. Doses are `StackMax - Spent`.
- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **8,939** (+5).
- [ ] **Step 5: Mutation check.** Set B's line read with set A in hand → 3 fail; the supply written as 2 → 1 fails (`The_preview_reads_the_kit_and_the_tuning`); doses shown as the stack size → 1 fails (`The_default_Vanguards_preview`).
- [ ] **Step 6: Commit** the two files: `M1-19c: the creation preview`.

---

### Task 7: Close-out docs

**Files:**
- Modify: `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/README.md`, `docs/roadmap/m2-full-run.md`, `docs/roadmap/m3-between-runs.md`, `docs/roadmap/m4-breadth.md`, `docs/effects-vocabulary.md`, `content/README.md`, and under `docs/superpowers/specs/`: SK (4.1, 9.1, 9.2, 10), ITEMS (18.1), VG (5.5)
- Comments only: `src/Core/Engine/Events.cs:445`, `src/Core/Items/InventoryTuning.cs:27-28`, `src/Core/Classes/HeroCreation.cs:12, 59`, `tests/Core.Tests/CreatedHeroTests.cs:17`

**Interfaces:** none. Line numbers are those of `5ea3798`, before Task 3's README section; find each by its text.

Rules for the wording:
- The phrase for what is live is: "**a run start creates the hero and gives the kit, 15 coin and 2 supply since M1-19c; only tests call it until the demo (M1-25) and generation (M1-27)**".
- Nothing in the notes may say or suggest that the owner approved a point. They are "decided by the lead under the standing delegation (2026-12-24)", and each can still be changed.

- [ ] **Step 1: The comments.** `Events.cs` and `InventoryTuning.cs`: "given from M1-19c" becomes "given by `RunStart.Begin`" (as a `cref` where it resolves). `HeroCreation.cs:12`: "the replay header will (M1-27)" becomes "the replay header will (its forms: M1-27; the header: M1-33)". `:59`: "come with the run start (`<see cref="RunStart"/>`)". `CreatedHeroTests.cs`: "its kit is M1-19c's" becomes "the hero with its kit is `ClassFixtures.Started`".
- [ ] **Step 2: The M1-19 section of `m1-vertical-slice.md` (:2477-2645).**
  - **Delivers:** the 19c part of the first bullet becomes "**M1-19c (built, [plan](../superpowers/plans/2026-12-24-m1-19c-kit-and-run-start.md)):** the kit and run start, boxes 2 and 3 (rules 37, save 25)". The kit bullet (:2505) gains "**built in M1-19c**". `:2502-2504` and `:2527-2528`: "no run creates a hero until M1-19c, and the demo until M1-25" becomes the phrase above.
  - Every carry marked **M1-19c** becomes **built in M1-19c**, with its evidence:

| Carry | Evidence |
|---|---|
| kit events and creation order (M1-15a) | `KitIssueTests.The_Vanguard_kit_is_issued_as_eight_events_in_creation_order` |
| the kit's content ids (M1-17a) | `KitRecordTests.The_Vanguard_kit_is_the_approved_one` |
| `CanWear` asserted (M1-17b, M1-19b) | `KitIssueTests.CanWear_is_asserted_on_the_unit_itself` |
| speed 5 in the preview and the kit (M1-17c) | `CreationPreviewTests.The_default_Vanguards_preview`, `RunStartTests.The_started_Vanguard_has_speed_five_and_AC_18_then_16` |
| created in place (M1-18a) | the first row's test: it lists no `ItemEquipped` |
| the starting supply (M1-18b) | `RunStartTests.The_starting_supply_is_the_tunings`, `A_short_rest_is_no_longer_refused_for_supply_after_run_start` |
| `Kits.Problems`, shared by the checks and `Issue` (M1-19a) | `KitProblemTests`, `KitIssueTests.A_kit_with_problems_is_refused_with_each_text`, `ArchitectureTests.No_static_check_calls_Kits_Issue` |
| `Reads` and the caught `ContentLoadException` (M1-19a) | `ArchitectureTests.ContentFiles_names_every_file_the_rules_are_built_from`, `V21CheckTests.Content_the_rules_refuse_is_one_failure_a_check` |
| `KitAcFloor` skipped (M1-19a) | `V21CheckTests.KitAcFloor_asks_the_AC_only_of_a_legal_trained_kit` |
| `Hp == HitPoints.Max` (M1-19b) | `RunStartTests.Every_arrangement_starts_at_full_HP_and_120_start_Strained` |

  - Two of M1-19a's sentences are made exact: `KitAcFloor` does not run after the other two (checks have no order), it asks its AC questions only when neither would fail; and `Kits.Issue` throws on a non-empty list **at the class's suggested array**.
  - **Box 2**, ticked: "[x] V21 (a)–(e) pass; V21t `KitIssueStable` (byte-identical across reload and replay). M1-19c: ten static checks, `V21.KitMundane` to `V21.KitAcFloor` (`V21CheckTests`); `KitPackEmpty` is a load refusal and `KitIssueTests.The_kit_leaves_the_pack_empty_and_one_belt_slot_free`; `V21.KitIssueStable` (`KitIssueStableTests`, `RunStartTests.The_events_alone_rebuild_the_started_state`). Carried by name: the companion halves of (b) and (c) to M2-21, the on-hit half of `KitVerbPerSet` to M1-21, its focus and `fallbackOnly` parts to M2-09 ([table](README.md#v21-a-to-e-on-the-m1-data))."
  - **Box 3**, ticked: "[x] `CoinChanged{kit, 15}` is emitted. M1-19c: `KitIssueTests.Kit_issue_emits_CoinChanged_15_from_kit`, and in a run start `RunStartTests.A_run_starts_with_the_kit_then_the_supply`."
- [ ] **Step 3: The other steps.** Add a "Carried from M1-19c" entry, worded from "Carries out", to M1-21, M1-22, M1-25, M1-27, M1-33, M1-37 and M1-END; in `m2-full-run.md` to M2-09 and M2-21; in `m3-between-runs.md` to M3-03 and M3-04; in `m4-breadth.md` to M4-02. In the same file correct: `:551-552` (the phrase above), `:683` ("(kit issue's events, built in M1-19c)"), `:2201` (M1-19 is no longer among the open deferrals), `:2216` ("the hero kit's 2 potions are built in M1-19c"), `:2415` ("M1-19c gives the starting 2").
  - In M1-21, besides the carry, a Done-when box: "- [ ] V21 (d) `KitVerbPerSet`'s on-hit clause: each set of a kit whose class has a feature that reads on-hit verbs (Practised Hand) carries one, read from the feature's record; the README V21 table row '(d) `KitVerbPerSet`, on-hit' becomes a check (carried from M1-19c)."
  - `:3347-3349` (M1-27, carried from M1-19b): "and enters the replay header" becomes "; M1-27 also calls `RunStart.Begin` before generation, and the replay header that holds the inputs is M1-33's [M1-19c]". `:3606-3607` (M1-33 Delivers): "hero inputs" gains "(their forms are M1-27's)".
- [ ] **Step 4: `docs/roadmap/README.md`, stale lines.** Each gets a bracketed note or a corrected clause:
  - `:427-428`, `:467-468`, `:481-482`, `:1499-1501`, `:1626`, `:4195-4196`, `:4289-4290`, `:4377-4378` ("no run creates a hero until M1-19c, and the demo until M1-25"): the phrase above.
  - `:653`: kit issue's events are built in M1-19c. `:2390` and `:2639-2640`: the kit's content ids, and speed 5 at creation and in the kit, are built in M1-19c.
  - `:2047`, `:2188`, `:3832-3833`, `:3938-3939`, `:4067` (no real run has supply or a potion until M1-19): "[M1-19c: a run start gives 2 supply and the kit's 2 potions; the demo has neither until M1-25.]"
  - `:3908`, `:4029`, `:4149`, `:4313`, `:4497-4498` (carries to M1-19 or M1-19c): "[built in M1-19c]".
  - `:4175`, `:4176`, `:4180`, `:4181` (M1-18's table): the kit's potions, `heroKitPotions` and the starting supply read "M1-19c (built)".
  - `:4186`, `:4197-4198`, `:4369-4370`, `:4379`, `:4551-4553`: M1-19c is built, boxes 2 and 3 are ticked, M1-19 is complete.
  - `:4398`, `:4420`, `:4425`, `:4437-4438` (the preview): "[built in M1-19c: `RunStart.Preview`]".
  - The M1-19b carry to M1-27 (just after `:4498`): "`HeroInputs` in the replay header" gains "[M1-19c: M1-27 gives the forms, M1-33 writes the header]".
  - `:4680`, "Next step to start": M1-20, once M1-19c is merged; M1-19 is closed by it.
  - The AR 17.1 table is not changed (`AR171CheckTests` reads it), nor is `:1435`, which is history.
- [ ] **Step 5: A new `### M1-19c notes for owners`** after the M1-19b notes and before `### AR 17.1 on the M1 data`, in their shape. It opens with "PR: (filled in by the lead)". It holds:
  - **What was built**, one paragraph: the kit record and its ten checks; the kit issued as events; the run start; the creation preview. Nothing changes on screen. Rules 36 → 37, save 25. M1-19 is complete.
  - **Told to the owner, decided by the lead under the standing delegation (2026-12-24).** Each can still be changed:
    1. V21 (a) `KitMundane` covers the kit's weapons, shield and armour. The two Healing Potions are of rarity common, and the healing rule checks them.
    2. Done-when box 2 is ticked with ten static checks, one load refusal with a test (the empty pack), one test row, and clauses carried by name: the companion halves of (b) and (c) to M2-21, the on-hit half of `KitVerbPerSet` to M1-21, its focus and `fallbackOnly` parts to M2-09. Basis: owner ruling 3 of 2026-12-03 and the way box 1 was ticked.
    3. Nothing changes on screen: the Godot demo keeps its classless hero until M1-25, and issue #22 closes on tests.
    4. A hero arranged with Strength 0 or -1 still gets the whole kit. It starts Strained, at speed 3, with its AC unchanged, because a creation warning never blocks (SK 4.6). M1's creation screen offers only the suggested array, so a player cannot make one.
    5. The opening events are not in the command log, and the hero inputs are stored nowhere durable yet. A replay rebuilds the start with `RunStart.Begin`. M1-27 gives the inputs their stored form, and M1-33 writes the replay header.
    6. Rules version 37 changes no existing outcome, and the save version stays 25.
    7. Which numbers the M1 creation card shows is a question for M1-37. The spec's default is SK 4.6's run-1 strip: silhouette, role word, AC and the hand-off line, with the rest on inspect.
  - **FYIs:** command logs from rules 36 are refused, as at every rules bump; a class with no kit loads, and only a run start refuses it, by name; the kit leaves one belt slot free. **[As built: the first part is wrong. Saves and command logs from rules 36 still load: `CommandLog` stores only the save version, which stayed 25, and a save's `rulesVersion` is checked for form only until M1-27.]**
  - **Plan calls**, one line each. Call 8 in full: `Kits.Issue` refuses on any problem at the class's suggested array, not only an illegal set or untrained armour or shield. One list serves the checks and the issue, and such a kit is a content defect that V21 reports too. Strain at a hero's own array never blocks.
  - **Behaviour changes:** none in play. New refusals: a kit record that the loader or a V21 check refuses; `heroKitPotions` missing, below 1 or above `stackMax.potion`.
  - **Test numbers that moved:** `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty_six` → `..._thirty_seven`; the two `consumables` rows of `ItemContentTests` rewritten and three added; `FamilyRecordTests.Load` drops the kits file; new files `KitRecordTests` (43), `KitProblemTests` (21), `KitIssueTests` (16), `V21CheckTests` (39), `RunStartTests` (14), `KitIssueStableTests` (9), `CreationPreviewTests` (5), with the helper `KitFixtures`.
  - **Versions and evidence:** rules 37, save 25, `GenVersion` 1; `ContentHashes.g.cs` moved in Tasks 1, 3 and 5; 60 rows in `checks.json`; Core.Tests 8,786 → 8,939 (by task: 8,833, 8,871, 8,911, 8,925, 8,934, 8,939, 8,939); Analyzers.Tests 308.
  - **The Implements table of the whole step**, every id of the step's line (first table below).
  - **Carries**, each also in its step.
  - **Deferred, no step named:** the full-HP assertion at a run start has no fixture that fails it (plan call 14). The deferred minors of 19a and 19b stay as they are listed in their notes, but for the two that Task 4 closed: the scene written twice, and the silent dependence on seed 7.
  - **Final review:** "(filled in by the lead)".
  - **M1-19 Done-when check** (the whole step): box 1, `ClassCheckTests` and `ClassNameTests` (M1-19a); boxes 2 and 3, with the evidence of Step 2 (M1-19c); box 4, the M1-19a plan and issue #22. Issue #22 can close. Next step after merge: M1-20.

| Id | Built | Left for a later step |
|---|---|---|
| CL 7.3 | the subclass's place, level 3 only, in the ladder (M1-19a) | the subclass record and its choice: M1-21; two more: M2-04 |
| CL 7.4 | the ladder's levels 1 to 3 as records and preview (M1-19a, M1-19b); level 1's full kit (M1-19c) | the level-ups: M1-21; levels 4 to 10: M2-04 |
| CL 12.1 | the class record (M1-19a), read by units (M1-19b) | talent and subclass records: M1-21 |
| CL 12.2 | the class checks (M1-19a) | `ClassGatedContent` grows with each requirement field: M1-22, M1-33 |
| VG 5.5 | the level-1 row, on a started hero (M1-19c) | levels 2 and 3: M1-21; above: M2-04 |
| VG 7.1 | the chassis and training (M1-19a, M1-19b) | |
| VG 7.10 | the starting kit: gear, 2 potions, 15 coin, both sets with an on-hit verb (M1-19c) | Practised Hand, which reads those verbs: M1-21 |
| VG 7.14 | the inputs, their refusals and the ladder preview (M1-19b) | the screen: M1-37 |
| VG 9.1 | option records with ranks, stance records, `turnAllowance` as a pool kind (M1-19a) | the option abilities and Empower lines: M1-20; verb borrowing: M1-21; `rankSchedule`, Arts and window fills: M2-04 |
| VG 13.1 | the records (M1-19a), `stanceIds` on the unit (M1-19b) | talent and subclass picks: M1-21; the camp re-pick: M2-20 |
| SK 4.1 | the hero's kit, its issue and creation order (M1-19c) | companion kits: M2-21; variants: M3-03 |
| SK 4.2 | the budget: 2 potions, 15 coin, no trinket, empty pack, one free belt slot; supply from the run (M1-19c) | a recruit's: M2-21 |
| SK 5.1 | the Vanguard's row (M1-19c) | the other classes: M2-09 |
| SK 10 | the M1 row but for V21 (f) and the gear strip (M1-19c) | V21 (f): M1-33; the gear strip: M1-37 |
| SK-1 | exactly 15 coin from the kit (M1-19c) | its ledger line: M1-33 |
| SK-3 | the issue row for a hero (M1-19c) | hire: M2-21; Old Friend: M3-03 |
| SK-10 | V21 (a) to (e) registered, but for the named deferrals of the README table (M1-19c) | (b) recruit and (c) companion: M2-21; (d) on-hit: M1-21; (d) focus and `fallbackOnly`: M2-09; (f): M1-33; (g) to (j): M2-09; (k), (l): M3-03 |
| VG-10, VG-11 | the `turnAllowance` pool kind; `rankCategory` and the option checks (M1-19a) | `perTargetRoundCount` as a record: M1-21; the rank validators and `rankSchedule`: M1-20, M2-04 |

  Before writing the rows that name M1-19a, read them against the "Built in M1-19a" list and the M2-04 section of the roadmap. Where a row and the roadmap differ on the owning step, the roadmap wins.

- [ ] **Step 6: The specs,** one "As built in M1-19c" note each:
  - SK 4.1 and ITEMS 18.1: each potion after the first is created in the first free belt slot and merged into belt 0, because a held slot refuses a second item. The ids and the final state are as written there.
  - SK 9.1: the M1 record is `{id, ownerKind, classId, sets {A {main, off?}, B {main, off?}}, armour, belt [{item, count}], coinStart?, acFloor?}`. `ownerKind` `companion` and `companionKitId` are refused until M2-21; `creationPickId`, `fallbackOnly`, `lootLanes` and the display fields until M2-09; `chassisOnly` until M4-02.
  - SK 9.2: (a) is asked of weapons, shield and armour, the potions are common and (b)'s; (c) `KitPackEmpty` is a load refusal, and `coinStart` has its first consumer in M1 (the run start), not M2; (d) a shield's bash is neither a type nor a verb; (e) the AC is the better set's. `KitAcFloor` asks its AC questions only when `KitSetLegal` and `KitTrained` would pass. Of the M1 clauses, (b) "recruit 1" and (c) "absent for companions" are M2-21's, (d) "on-hit where a class feature reads it" is M1-21's, and (d)'s focus verb and `fallbackOnly` exemption are M2-09's; the table is in `docs/roadmap/README.md`, "V21 (a) to (e) on the M1 data".
  - SK 10, M1 row: the display fields are refused at load until M2-09, not reserved in the record.
  - VG 5.5: the level-1 row is pinned by `RunStartTests.The_started_Vanguard_matches_VG_5_5_at_level_1`.
- [ ] **Step 7: `content/README.md` and the vocabulary.**
  - A new row for `classes/kits.json` after `classes/classes.json`: the shape `{id, ownerKind, classId, sets {A {main, off?}, B {main, off?}}, armour, belt [{item, count}], coinStart?, acFloor?}`, ids starting `kit.`, one kit a class; the refusals of Task 1; that `coinStart` and `acFloor` are optional only so that V21 can report them; that `RunStart.Begin` reads it.
  - The `classes/classes.json` row (:10): the clause that names M1-19c says that a run start creates the hero since M1-19c, and only tests call it until M1-25.
  - The `items/inventory.json` row: `consumables {potionPermille, heroKitPotions}`, the second at least 1 and at most `stackMax.potion`, and a client number (DH 20.1): another value needs client approval; `supplyStart` "given by the run start" for "given from M1-19c".
  - `docs/effects-vocabulary.md`, the M1-19 row (:408): "Kit records (M1-19c) add none."
- [ ] **Step 8: Look for stale lines.** `grep -rnE "(until|from) M1-19c?( |\.|,|;|:|\))" src tests docs/roadmap content/README.md`: every hit left is history with a bracketed note, or `README.md:1435`. `grep -rn "M1-19c's" docs/roadmap src tests`: every hit left is in a closed carry.
- [ ] **Step 9: Run the verification set.** Expected Core.Tests: **8,939**, unchanged.
- [ ] **Step 10: Commit** the files above, and this plan if the lead has not committed it: `M1-19c: close-out docs`.

The lead fills in the PR number and the final-review outcome, and opens the PR with the "told to the owner" list. The PR says "Refs #22". The lead ticks boxes 2 and 3 on the issue with the test names of Step 2. The user merges; once CI is green on `main`, the issue is closed as completed with a closing note, and the branch `m1-19c-kit` is kept.
