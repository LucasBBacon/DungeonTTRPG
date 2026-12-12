# M1-16e-1 Property Records, the W 21.1 Property Checks and the Stateless Properties Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every M1 weapon property and verb signature exists as a `prop.*` record. The 12 shippable M1 notables exist as item records. W 21.1 rules 3, 10, 11 and 12 run as real checks on them. Long Haft, Converted, Far-flight, Settled Aim and Quick Lunge act in play. Rules 17 → 18; no save bump.

**Architecture:**
- **One new kind.** `items/properties.json` (`PropertiesKind`, `PropertyDefinition`) holds all three W 18 tables. A record states what it adds: `effectKinds`, `test` tags, an optional `eligible` filter, and one typed descriptor per behaviour (`reachUp`, `rangeUp`, `typeChange`, `aimMaxMoved`, `lungeMinMoved`), with band-scaled numbers under `bands`.
- **Items point at records.** A weapon item gains `properties: {fixed: [...]}` and `base`. The item loader owns the shape rules (count, budget, eligibility, wave, the code list of properties carried out of M1, the base). The `content.W211.*` checks own the W 21.1 rules. No rule half has both routes, so every check can fail on a fixture that loads.
- **One query per behaviour.** `Properties.Of` reads an item's records. Long Haft acts only through `Weapons.Reach(rules, item)`, Far-flight through `Weapons.LauncherRange`/`ThrownRange`, Converted through `Weapons.DamageTypeOf`, Settled Aim and Quick Lunge through `WeaponAttack.AimMaxMovedFor`/`LungeMinMovedFor`. The zone, the OA and Receive picks, the ring, the preview and resolution already read these choke points.

**Tech Stack:** C# 12 deterministic core (`src/Core`), xUnit (`tests/Core.Tests`), content JSON (`content/`), Godot 4.7.2 mono client (`dungeon-ttrpg/`).

**Spec:** `docs/superpowers/specs/2026-11-17-weapons-design.md` (W) sections:
- 8 (:1000-1011: reach 3 only through Long Haft on a `minReach` 2 weapon);
- 18 opening (:1796-1797) and 18.1 rules (:1798-1826);
- 18.2 minor table (:1828-1845), 18.3 Thunderous (:1861), 18.4 signatures (:1871-1892), 18.6 notables (:1919-1938);
- 20.1 effect kinds (:2082-2091);
- 21.1 rules 3, 10, 11, 12 (:2165-2192); 21.2 test 24 (:2233-2236).

Other sources:
- items design `docs/superpowers/specs/2026-11-16-items-inventory-design.md` (ITEMS) 12.3 (:1322-1350: `base`, `properties`, `pools[]`), 12.4 (:1352-1380: the `prop` shape and the buff test), 12.5 (:1382-1395: budgets), 12.10 (:1544-1583);
- open questions ruling 12 (`docs/superpowers/specs/2026-12-09-open-questions-rulings-design.md:155-164`);
- the roadmap `docs/roadmap/m1-vertical-slice.md` (RM): the M1-16e section (:1540-1610; done-when :1605-1610), M1-16 box 2 (:965-971), the test 24 share (:1257-1259), the duplicate bullet (:1496-1498), M1-33's notables line (:2385);
- `docs/roadmap/README.md` (RMR): the W 21.1 table (:985-1012).

Style and precedents: `docs/superpowers/plans/2026-12-10-m1-16d-2-receive.md` (P2). Research notes (not in the repo) are in the controller's scratchpad `m116e/` (`synth.md` with its Critic, and the five `area-*.md` files).

**Owner answers 18-23** (`m116e/answers.md`, 2026-12-12; all binding; 1-17 bind as before):
18. **Build behaviour only for what M1 play reaches.** Every M1 property and signature gets a record. Edge, Parrying, Ricochet, Fan Throw, Lunge Guard, Deflect and Driving Graze go to M2; Reaping to M3. A load check refuses any M1 item that holds one of these. Binds Tasks 2 and 3 (lead's call 12).
19. **The 12 shippable notables ship as item records now,** with no loot channel. M1-33 still places them. Binds Task 6.
20. Thunderous on a reaction attack: the whole charge is skipped. Binds 16e-3; recorded in Task 11.
21. `ifKills` goes to M1-20 with Hew ("take the charge only when its own damage could turn the hit into a kill"); the off-turn `ask` to M1-25. Recorded in Task 11.
22. Lunging is a turn-scoped free 2-square grant (16e-4). Recorded in Task 11.
23. **Four PRs.** This is 16e-1: records, notables, rules 3/10/11/12, Long Haft, Converted, Far-flight, Settled Aim and Quick Lunge. Rules 18, no save bump.

Lead's calls promoted from the critic (binding): Q5 follows W 7.5 literally (M1-20 keeps the reread); Keep Back follows the off-turn policy (FYI: silent under `Never`); rule 10 is handled with no spec change (lead's call 5).

## Global Constraints

- **Analyzers DUN001-DUN012** (no `#pragma`; `ArchitectureTests`): no floats; no `Random` or clock; no `Dictionary`/`HashSet`, even as scratch, and no enumeration of one (DUN006); ordinal string compares (DUN005), so `NotInM1.Contains(id, StringComparer.Ordinal)` and `string.Equals(..., StringComparison.Ordinal)`; no ad hoc `OrderBy` (DUN007); `IntMath` division (DUN010); `checked` arithmetic (DUN011), including `reach + 1` and `range + bonus`.
- **Versions, exactly once, in Task 2:** `RulesVersion.Current` 17 → 18 (`src/Core/Run/Versions.cs:33`), history line first in the summary: "Version 18 (M1-16e-1): weapon property records; items carry fixed properties and a base; the 12 M1 notables; Long Haft, Far-flight, Converted, Settled Aim and Quick Lunge act." `Snapshot.CurrentVersion` stays 18 (`src/Core/Persistence/Snapshot.cs:92`); `GenVersion` stays 1. No saved shape changes: no `GameState`, `Unit`, `ItemInstance`, `StateDigest` or `CommandLog` edit in this PR.
- **Shapes:**

  | Shape | HEAD | 16e-1 |
  |---|---|---|
  | `ContentKinds.All` (`src/Core/Content/ContentKind.cs:50-68`, "ordinal file-name order", :49) | 16 kinds | 17: `PropertiesKind` inserted after `ItemsKind`, before `VerbsKind` |
  | `PropertyDefinition` canonical | — | `BeginRecord(14)` (fields in Task 2) |
  | `ItemDefinition` canonical (`ItemDefinition.cs:172`) | `BeginRecord(10)` | `BeginRecord(12)`: `w.List(10, Properties, ...)`, `w.OptionalString(11, Base)` |
  | `ItemDto` (`ItemsKind.cs:503-515`) | 10 keys | + `properties` (`{fixed}`, strict) and `base` |
  | `StaticChecks.All` | 11 `content.W211.*` | 13: `PropertyCopyCheck`, `QuickdrawTypeCheck` after `FocusShapeCheck`, before `AltTypeCapCheck` |
  | `content/registry/checks.json` (:235-355) | 11 W211 rows | 13, the two new rows between `content.W211.FocusShape` and `content.W211.AltTypeCap`, same fields as `content.W211.AltTypeCap` (:312-320) |
  | `PropertyFacts` (`WeaponPropertyRules.cs:16-22`) | 6 fields | 5: `BareNumber` removed (lead's call 4) |
- **Content hashes:** Tasks 2, 3, 4 and 6 change content or a canonical record. After each, run `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles` and commit `src/Core/Content/ContentHashes.g.cs` with the task. `PropertiesKind.ReadByGeneration` is false, so `genContentHash` does not move (`ContentHashTests.cs:79` pins it). No new stream rows: nothing in 16e-1 draws.
- **Determinism:** every new query is pure and draws nothing. No golden arms a notable, so every seeded golden is unchanged. The `WeaponPreviewTests` notables are appended after the existing `Items` entries (Task 6), so the existing cases keep their seeds (`fixedSeed` reads the item's index, `WeaponPreviewTests.cs:165`).
- **Preview equals resolution.** Every behaviour goes through the attack source or the frame, which the preview and resolution share. Each runtime task adds a counter to `WeaponPreviewTests.Weapon_preview_odds_are_exact` that proves the property cases reach the new behaviour.
- **One route per rule half** (Critic blocking 1): a loader refusal never covers what a W211 check covers. `ItemFixtures.RepositoryWith` asserts the fixture loads and `RulesContext.Create` accepts it (`ItemFixtures.cs:65-70`), so every failing check fixture uses it.
- **The W211 README table test parses `docs/roadmap/README.md`** (`W211CheckTests.cs:441-495`). Any row change and its pins go in the same commit (Tasks 4, 5 and 11).
- **Test hygiene:**
  - every Replace-then-Throws test first asserts the text it replaces is there;
  - no assert is weakened to get green; a re-pinned test gets a comment naming the cause;
  - a new row that passes at HEAD carries a positive control that fails without the change, or is marked **pin: passes at HEAD**;
  - every pike holder has Strength at least 1 (the pike family is heavy, `families.json:25`; a Strength 0 wielder is Strained and its verbs are off).
- **Not touched:** `dungeon-ttrpg/addons/godot_ai/` is not ours. No task stages, edits or reverts anything under it. Every `git add` names paths.
- **Display layer decides no rule** (CI, `.github/workflows/ci.yml:37`): `grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts` must find nothing (exit 1). No task adds client code.
- **Review checkpoints:** after Tasks 3, 6, 9 and 11, run the whole suite and `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings). A reviewer subagent checks each task.
- **Done-when:**
  - `dotnet test Dungeon.sln` is all green;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings;
  - the AnalyzerSmoke build (`dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`) reports `error DUN001`;
  - `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles` leave `git diff --exit-code -- . ':(exclude)dungeon-ttrpg/addons/godot_ai'` clean;
  - `RulesVersion.Current == 18` and `Snapshot.CurrentVersion == 18`;
  - the display-layer grep above finds nothing;
  - `W211CheckTests.Every_W_21_1_rule_is_a_refusal_a_check_or_a_named_deferral` passes, updated in the same commit as each README row change;
  - the Godot hand-check of Task 11 passes (done by the controller).
- Commits start `M1-16e-1: ` and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **A base edit flows into its notables.** A notable takes its base's block (lead's call 14). So a fixture that edits a base line or its family reaches the notable. Two things follow. First, the weapon-block checks would report the base and each notable, so they read base items only. Second, a property whose eligibility the edit breaks makes the fixture a load refusal: Bonebreaker's Floorer after a mace verb edit, Magpie's Far-flight after the dagger loses `thrown`, Courtier's Quick Lunge after the `AimRapier` edit. Rule 13 is unaffected, because a notable's block equals its base's. Expected: every existing fixture still loads, and a base edit fails once. Pinned by `Base_weapon_items_leave_out_the_notables`, the re-pinned rule 1, 2 and 5 rows, and the two `AimRapier` contexts (Task 6). The rule 3 pike rows are covered by the "raised" guard (Task 5).
2. **Long Haft must reach every reader at distance 3.** The zone, the OA pick, the Receive pick, the ring, targeting, the preview and resolution must all agree for a Long Haft pike at 3, while the haft still answers at 1. Expected: one choke point, `Weapons.Reach(rules, item)`. Pinned by the Task 7 rows, the `withLongHaftAt3` counter, and the Long Haft OA and Receive preview rows.
3. **Quick Lunge's `LungeUsed` mark reads the attack's item.** A plain rapier after 1 square must not mark the target, and a Quick Lunge rapier must (`Resolution.cs:1277`). Pinned by `MovementFactsTests.An_attack_after_one_square_with_Quick_Lunge_marks_the_target` and `.An_attack_after_one_square_with_a_plain_rapier_marks_nothing` (Task 10).
4. **Band edges.** Far-flight reads the wielder's band; levels 4/5 and 8/9 are the edges, and the launcher cap is 20 while the thrown bonus has none. Pinned by `BandTests` (Task 1) and `WeaponTargetingTests.Far_flight_follows_the_wielders_band` and `.Far_flight_adds_8_at_b3_and_caps_at_20` (Task 8).
5. **Converted changes only the weapon's damage.** An improvised blow or haft strike with a converted weapon stays bludgeoning; the Exploit part and the verb parts follow the weapon part. Pinned by `ConvertedTests.An_improvised_blow_with_Skullsplitter_stays_bludgeoning` and `.Converted_changes_the_Exploit_part_too` (Task 9).

## Lead's calls

Each is an engineering call, not an owner question. Task 11 copies them into the README.

1. **Properties are item-record data in M1:** `properties: {fixed: [ids]}` (ITEMS 12.3 :1342). `rollable` and `hiddenMax` stay refused by the strict DTO (M2, W 18.1 :1805-1812).
2. **One kind, `items/properties.json`,** holding all three W 18 tables through `table: weaponMinor | weaponMajor | verb`; a `verb` record names its `verb`. In ordinal file order it sits between `items/items.json` and `items/verbs.json` (Critic 14).
3. **The record against ITEMS 12.4** (`prop: {id, value, bands: {b1, b2, b3}, obvious, test[], tags[]}`, :1361; Critic 9). Kept: `id`, `value`, `test[]` (the buff test), `bands {b1, b2, b3}` for band-scaled numbers. Deviations, named:
   - `obvious` and `tags[]` are left out. Nothing reads them, M1 fixed lines are always obvious (W 18.1 :1809), and a field nothing reads is refused by the 16d-2 call 15 precedent. M2's untold lines and rolled tables add them.
   - Added: `table`, `verb` (W 18's table ids), `wave` and `eligible` (W 18.2's columns), `effectKinds` (W 20.1 :2089-2091), and typed descriptors.
   - **No pool on the property.** ITEMS puts pools on the item (`pools[]`, `grants.abilities {ability, cost, pool}`, 12.3). 16e-3 adds them there, adds `fight` to the refill vocabulary (ITEMS has `never | rest | camp`; W 18.2 uses fight pools), and decides where the per-band uses (1 / 1 / 2) live. The shape does not block it: `bands` entries can gain keys.
4. **Rule 10's halves, one route each.** The bare-number half is a load refusal: the strict `PropertyDto` has no to-hit, damage or AC key, so `PropertyFacts.BareNumber` is removed. The copy half is the check `content.W211.PropertyCopy`. The focus-verb half waits for M2. Kind: "refusal + check + deferral".
5. **Rule 10 with no spec change** (owner-promoted; Critic 3). A signature that only tunes its own verb declares `effectKinds: []` (Heavy Push, Floorer, Wide Cleave, Long Skewer, Paired Throw, Quick Lunge, Lunge Guard, Settled Aim, Deflect, Short Grip). One that adds something declares only that (Binding Parry and Driving Graze `forcedMove`; Driving `selfMove`). `Rule10` is unchanged; there is no `SignatureOf`.
6. **Always-on means "no `charge` tag".** `PropertyFacts.AlwaysOn = !test.Contains(Charge)`. There is no `activation` field. Quickdraw (`economy`) is always on with no kinds, so it passes rule 10. No new `EffectKind` member (`VerbDefinition.cs:113-115`).
7. **Tags and kinds per record** are in Task 2's table. W 18.4 gives signatures no tags, so their `test` tags are the lead's reading; only `type` (rule 11) and `charge` (call 6) change any outcome.
8. **Rule 11 is a check only** (Critic blocking 1): `content.W211.QuickdrawType`. The loader accepts Quickdraw with a `type` property so the check's fixture loads, and the check fails the build (`checks.json` `"action": "fail the build"`), which is W 18.1's "build time". The runtime set rule (`QuickdrawTypeConflict`) is 16e-3's.
9. **Long Haft's eligibility is `familyTags: [polearm, spear]`** (Critic blocking 2). `reach` is not a tag (content README ItemRules rule 7); W 18.2's "reach families, spear" is the `spear` tag (W 17.6 :1678) plus the polearms.
10. **Rule 3's property half** applies each `reachUp` record in listed order: `reach = max(reach, min(reach + 1, minReach >= 2 ? capMinReach2 : cap))`. It fails at `properties.fixed[k]` only when record k raised the reach (the result is above the reach before it), and the result is above `reachMax` or is 3 or more with `minReach` 1. A base reach that already fails is reported by the base half alone, so a pike-line fixture edit fails once, not again on Doorwarden. Synth L9's "Long Haft on an item with no reach" branch is dropped: eligibility owns it. `BaseReachMax` stays; its message drops "M1-16e".
11. **Type properties are one record per named type** (`prop.converted_<type>`, `prop.edge_<element>`), with `typeChange {mode: whole | largestDie, damageTypes}`. Rule 12 counts a property as a per-attack type choice when `damageTypes` has 2 or more entries. Every M1 record has 1, so the repository count stays 0. A 2-type record loads (so rule 12 can fail on a fixture); the runtime deals its first type, as no runtime reads `altDamageType` yet; the per-attack pick is M2's.
12. **Properties carried out of M1 are refused through a code list,** `PropertyRules.NotInM1` (13 ids: the six Edge records, Parrying, Ricochet, Fan Throw, Lunge Guard, Deflect, Driving Graze, Reaping), never a record field (16d-2 call 15; Critic 10). There is no item wave: the wave gate compares the property's `wave` with the item's family `wave`. Some signatures have no record because they are not M1 signatures: Long Hook and Crack (`verb.hook`, M2), Long Flourish (`verb.flourish`, M2), Warding Staff (staff, M2), and the ones W 18.4 marks M2 (Biting Cleave, Shared Vex, Riposte, Pry Deep, Bore).
13. **Properties pending 16e-2 to 16e-4 load and are inert until their PR** (Quickdraw, Forestroke, Thunderous, Lunging, Kiter's Step, Heavy Push, Driving, Floorer, Wide Cleave, Long Skewer, Paired Throw, Binding Parry, Short Grip, Keep Back). The notables carrying them have no channel, so play cannot reach them before M1-33. Owner FYI.
14. **Notables carry `base` and take its `weapon{}`** (ITEMS 12.3 :1327). On a weapon item, `base` is present exactly when the rarity is not mundane. The base is a mundane, base-less weapon of the same family in `items.json`. A notable writes no `weapon` key: the loader copies its base's block when it reads the file, so the two can never differ. Declined: restating the block with an equality refusal (synth L10). Many existing fixtures edit a base line (`W211CheckTests.On`, the 16d-2 finesse pike), and each would then become a load refusal. The five fixtures whose edit breaks a notable's eligibility are re-pinned in Task 6 (Review Focus 1). This departs from the ITEMS 12.10 example, which restates the block; an owner FYI.
15. **The weapon-block halves read base items only** (Critic 16, widened). A notable's block is its base's, so rules 1 (item half), 3 (base half), 5, 12 (`altDamageType` half) and 13 read `WeaponRecordCheck.BaseWeaponItems` (items with no `base`). The property halves (rules 3, 10, 11, 12) read every weapon item. Without this, a fixture that edits the pike's verb would fail rule 1 twice (the pike and Doorwarden). Rule 13 gives the same answer either way, but reads base items for clarity.
16. **Rarity budgets are a code table,** `PropertyRules.Budget(Rarity)`: Mundane 0, Common 1, Uncommon 2, Rare 3, Very rare 4 (ITEMS 12.5). ITEMS puts budgets in `inventory.json`; they move there with the rarity tuning (M1-33 or M2). The budget rule applies to weapon items only.
17. **Long Haft acts only through `Weapons.Reach(RulesContext, ItemDefinition)`;** the one-argument form becomes `Weapons.BaseReach(ItemDefinition)` so no caller reads base reach by mistake (third caller: `WeaponQueryTests.cs:191-193`; Critic 15). `ReachMax` stays 3.
18. **Far-flight reads the wielder's band:** launcher range + 4 / 6 / 8, capped at 20; thrown range + 3 / 4 / 5, no cap (W 18.2). A monster carrier gets it through the profile path (benefit only); none exists in M1.
19. **Converted changes the weapon's own damage type** at the five weapon sources. An improvised blow and a haft strike stay bludgeoning: they are not the weapon's damage (W 13).
20. **Settled Aim and Quick Lunge read the attack's item** (synth L18): `AimOf`, `LungeOf` and the `LungeUsed` mark (`Resolution.cs:1277`). A plain rapier keeps 2. A signature is off when its verb is off (W 18.4 :1872-1873). So `LungeMinMovedFor` and `AimMaxMovedFor` give the signature's value only when the attack's verb is on; an untrained or Strained Courtier's Rapier keeps 2.
21. **`Bands.Of(level)`** (b1 0-4, b2 5-8, b3 9-12) replaces the two inline band expressions in `WeaponsTuning` (:112, :128). b3-only behaviour is carried (M1 heroes are levels 1-3, RM:6).
22. **RM:2385 is re-pointed** (Critic 17): M1-33 places the weapon notables; the records ship here.
23. **Next step after merge: M1-16e-2** (stateless verb signatures).

**FYIs for the owner** (Task 11 copies them into the README):
- Rule 10 is handled with no spec change: signatures declare only what they add.
- The notables ship as records with no channel. Their 16e-2 to 16e-4 properties are inert until those PRs.
- The property record leaves out ITEMS 12.4's `obvious` and `tags[]` until M2 reads them, and holds no pool (16e-3 puts pools on the item).
- Rarity budgets (Mundane 0, Common 1, Uncommon 2, Rare 3, Very rare 4) are a code table, `PropertyRules.Budget`. ITEMS 12.5 puts them under the `rarity` key in `inventory.json`; they move there with the rarity tuning (M1-33 or M2).
- A notable writes no `weapon{}`; it takes its base's (unlike the ITEMS 12.10 example).
- Keep Back (16e-3) follows the off-turn policy, so under the default `Never` it stays silent until the player chooses `Always`.

## Open (not 16e-1's)

- The two 16c-2 questions (Cleave and Hidden; spell attacks and Aim/Lunge) stay open, to be asked separately.

---

### Task 1: `Bands.Of` (pure refactor)

Lead's call 21.

**Files:**
- Create: `src/Core/Stats/Bands.cs`; `tests/Core.Tests/BandTests.cs`.
- Modify: `src/Core/Items/WeaponsTuning.cs` (:112 and :128).

**Interfaces:**
- Produces: `public static class Bands` (namespace `Dungeon.Core.Stats`): `public static int Of(int level)` returns 0 for levels 0-4, 1 for 5-8, 2 for 9-12, and throws `ArgumentOutOfRangeException(nameof(level), level, "The bands cover levels 0 to 12 (ITEMS 12.4).")` outside 0..`UnitStats.MaxLevel`. `ExploitDiceAt` and `PrecisionAt` keep their own range checks and messages (their tests pin them) and index with `Bands.Of(level)`.

- [ ] **Step 1: Write the failing test.** `BandTests.Levels_0_to_4_are_b1_5_to_8_b2_9_to_12_b3`: theory `(0,0) (4,0) (5,1) (8,1) (9,2) (12,2)`. `BandTests.Outside_0_to_12_throws`: theory `-1`, `13` → `ArgumentOutOfRangeException`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter FullyQualifiedName~BandTests`. Expected: FAIL (compile: `Bands` not defined).
- [ ] **Step 3: Implement** `Bands.Of` and use it at `WeaponsTuning.cs:112` and :128. Leave `StatNumbers.cs:139` (proficiency) alone.
- [ ] **Step 4: Run** the whole suite. Expected: PASS (the Exploit and Precision tests are unchanged).
- [ ] **Step 5: Commit**: "M1-16e-1: Bands.Of".

### Task 2: `PropertiesKind` and the M1 records (rules 18)

Lead's calls 2, 3, 5, 6, 7, 9, 11, 12; owner answer 18.

**Files:**
- Create: `src/Core/Items/PropertyDefinition.cs` (enums, records, `PropertiesKind`, its DTOs); `src/Core/Items/PropertyRules.cs`; `content/items/properties.json`; `tests/Core.Tests/PropertyRecordTests.cs`.
- Modify:
  - `src/Core/Content/ContentKind.cs` (`All`, after `new ItemsKind()`);
  - `src/Core/Effects/RulesContext.cs` (a `_properties` table, sorted ordinal by id in `Create`: a new parameter of the main constructor (:62), `ImmutableArray<PropertyDefinition>.Empty` in `Empty` (:123), copied in the seam constructor (:99); `FindProperty`);
  - `content/strings/en.json` (a `<id>.name` (field `name`) and `<id>.text` (field `line`) row per record);
  - `content/README.md` (a new `items/properties.json` row after the `items/items.json` row);
  - `src/Core/Run/Versions.cs` (:33 and the summary);
  - `tests/Core.Tests/RunConfigTests.cs` (:195-199).

**Interfaces:**
- Produces:
  - `public enum PropertyTable { WeaponMinor, WeaponMajor, Verb }`; `public enum PropertyTest { Economy, Charge, Targeting, Prevent, Rider, Type, Cost }`; `public enum TypeChangeMode { Whole, LargestDie }`. JSON lower camel (`ParseLowerEnum`).
  - `public sealed record ReachUp(int Cap, int CapMinReach2)`; `RangeUp(int Cap)`; `TypeChange(TypeChangeMode Mode, ImmutableArray<DamageType> DamageTypes)`; `PropertyEligibility(ImmutableArray<string> FamilyTags, bool Melee, string? NotVerb)`; `PropertyBand(int? Range, int? Thrown)`; `PropertyBands(PropertyBand B1, PropertyBand B2, PropertyBand B3)` with `PropertyBand At(int band)`. Each is `ICanonical`.
  - `public sealed record PropertyDefinition(string File, string Id, PropertyTable Table, string? Verb, int Value, Wave Wave, ImmutableArray<PropertyTest> Test, ImmutableArray<EffectKind> EffectKinds, PropertyEligibility? Eligible, ReachUp? ReachUp, RangeUp? RangeUp, TypeChange? TypeChange, int? AimMaxMoved, int? LungeMinMoved, PropertyBands? Bands) : ContentRecord`. Canonical `BeginRecord(14)`, fields 0-13 in that order (`File` excluded).
  - `public sealed class PropertiesKind : ContentKind`: `public const string File = "items/properties.json"` (`FileName => File`, as `ItemsKind`), `ArrayName = "properties"`, `IdsAreContentIds = true`, `ReadByGeneration` false.
  - `public static class PropertyRules` (ordinal-sorted lists): `QuickdrawId = "prop.quickdraw"`; `NotInM1` = the 13 ids of lead's call 12; `int Budget(Rarity rarity)` (lead's call 16).
  - `RulesContext.FindProperty(string id) → PropertyDefinition?`.
  - `RulesVersion.Current = 18`.
- Read-time refusals, at `$.properties[i].<key>`: id not starting `prop.`; `table`, `value`, `wave`, `test` or `effectKinds` missing; `verb` present other than exactly for `table: verb`; `value` other than 1 (minor, verb) or 2 (major); `test` empty or repeated; an unknown or repeated effect kind; `reachUp`, `rangeUp` or `typeChange` present other than exactly when its kind is in `effectKinds`; `typeChange` without the `type` test tag, or with `damageTypes` empty or repeated; `aimMaxMoved` other than on `verb: verb.aim`, `lungeMinMoved` other than on `verb: verb.lunge` (ordinal), either below 1; `reachUp.cap`, `reachUp.capMinReach2`, `rangeUp.cap` below 1 (no upper bound: rule 3's check owns it); `bands` present other than exactly with `rangeUp`, missing a band, a band key below 1, or bands with different keys; any unknown key (strict JSON). Checked in this order: id, table and verb, value, wave, test, effectKinds, then each descriptor against its kind (a descriptor without its kind fails at the descriptor; a kind without its descriptor fails at `effectKinds`), then `typeChange`'s type tag (at `typeChange`), then `bands`. `Resolve` refuses a `verb` naming no verb record, and a record without its `.name`/`.text` strings (as `VerbsKind`, `VerbDefinition.cs:311-312`).

**The records** (34; one per line, ordinal by id; every `wave` is `M1`; `value` 1 except Thunderous 2; "—" is no `eligible` (any weapon)):

| id | table / verb | test | effectKinds | eligible | descriptor |
|---|---|---|---|---|---|
| `prop.binding_parry` | verb `verb.parry` | prevent | forcedMove | — | — |
| `prop.converted_bludgeoning`, `_piercing`, `_slashing` | weaponMinor | type | typeChange | — | `typeChange {whole, [<type>]}` |
| `prop.deflect` | verb `verb.parry` | prevent | — | — | — |
| `prop.driving` | verb `verb.push` | economy | selfMove | — | — |
| `prop.driving_graze` | verb `verb.graze` | targeting | forcedMove | — | — |
| `prop.edge_acid`, `_cold`, `_fire`, `_lightning`, `_necrotic`, `_radiant` | weaponMinor | type | typeChange | — | `typeChange {largestDie, [<element>]}` |
| `prop.fan_throw` | verb `verb.nick` | charge, targeting | secondTarget | — | — |
| `prop.far_flight` | weaponMinor | targeting | rangeUp | familyTags launcher, thrown | `rangeUp {cap 20}`; `bands` b1 `{range 4, thrown 3}`, b2 `{6, 4}`, b3 `{8, 5}` |
| `prop.floorer` | verb `verb.topple` | targeting | — | — | — |
| `prop.forestroke` | weaponMinor | charge | advantage | — | — |
| `prop.heavy_push` | verb `verb.push` | targeting | — | — | — |
| `prop.keep_back` | verb `verb.receive` | charge, prevent | forcedMove | — | — |
| `prop.kiters_step` | weaponMinor | prevent, charge | reaction, selfMove | familyTags launcher | — |
| `prop.long_haft` | weaponMinor | targeting | reachUp | familyTags polearm, spear | `reachUp {cap 2, capMinReach2 3}` |
| `prop.long_skewer` | verb `verb.skewer` | targeting | — | — | — |
| `prop.lunge_guard` | verb `verb.lunge` | prevent | — | — | — |
| `prop.lunging` | weaponMinor | charge, targeting | selfMove | melee | — |
| `prop.paired_throw` | verb `verb.nick` | prevent | — | — | — |
| `prop.parrying` | weaponMinor | prevent, charge | reaction | notVerb `verb.parry` | — |
| `prop.quick_lunge` | verb `verb.lunge` | targeting | — | — | `lungeMinMoved 1` |
| `prop.quickdraw` | weaponMinor | economy | — | — | — |
| `prop.reaping` | verb `verb.cleave` | charge | extraAttack | — | — |
| `prop.ricochet` | weaponMinor | charge, targeting | secondTarget | familyTags launcher, thrown | — |
| `prop.settled_aim` | verb `verb.aim` | targeting | — | — | `aimMaxMoved 1` |
| `prop.short_grip` | verb `verb.receive` | targeting | — | — | — |
| `prop.thunderous` | weaponMajor (value 2) | charge | forcedMove, condition | familyTags impact | — |
| `prop.wide_cleave` | verb `verb.cleave` | targeting | — | — | — |

Strings: names are the W 18.2-18.6 names. Settled Aim and the five renamed notables follow the name list's "renamed ->" outcomes (`content/naming/name_list.json:6648`, :6846-6886), never the retired names; Converted and Edge are "Converted (bludgeoning)", "Edge (fire)" and so on. Each `.text` is the record's W 18.2/18.3/18.4 b1 wording in one plain sentence.

- [ ] **Step 1: Write the failing tests** (`PropertyRecordTests`, loading the repository and Replace-then-Throws edits of it, as `VerbRecordTests` does):
  - `Every_M1_property_loads`: 34 records; ids equal the table's, ordinal; `prop.long_haft` has `ReachUp == new(2, 3)` and `Eligible.FamilyTags == [polearm, spear]`; `prop.far_flight.Bands.At(0) == new(4, 3)` and `RangeUp.Cap == 20`; `prop.settled_aim` has `Verb == "verb.aim"`, `AimMaxMoved == 1`, empty `EffectKinds`; `prop.thunderous.Value == 2`; every record has both strings.
  - `Every_carried_property_has_a_record`: each `PropertyRules.NotInM1` id is a loaded record, and the list is ordinal and has 13 entries.
  - `A_property_without_a_test_tag_is_refused` (`"test": []`), `A_verb_table_record_must_name_a_verb` (and a `verb` on a minor record is refused), `A_major_property_is_worth_2` (Thunderous `value: 1` refused), `An_unknown_effect_kind_is_refused` (`"economy"` as a kind), `An_absent_effectKinds_is_refused`.
  - `A_numeric_bonus_key_is_refused`: theory over `"toHit": 1`, `"damage": 1`, `"ac": 1` added to `prop.long_haft` → `ContentLoadException` at that record. **pin: passes once the kind exists** (strict JSON); positive control `Every_M1_property_loads`.
  - `A_descriptor_and_its_effect_kind_go_together`: theory: `reachUp` removed from Long Haft's kinds → `$.properties[i].reachUp`; `rangeUp {cap}` removed from Far-flight with its kind kept → `$.properties[i].effectKinds`; `typeChange` on Quickdraw → `$.properties[i].typeChange`.
  - `A_typeChange_needs_the_type_tag`; `aimMaxMoved_off_Aim_is_refused` (on `prop.quick_lunge`); `Bands_need_all_three_with_the_same_keys` (b3 removed; b2 without `thrown`).
  - `Obvious_and_tags_are_refused`: theory over `"obvious": true` and `"tags": []` on a record → refused (lead's call 3). **pin: passes once the kind exists**; positive control `Every_M1_property_loads`.
  - `Every_field_changes_the_canonical_bytes`: each field changed alters `CanonicalWriter.Serialize`; `File` does not (as `VerbRecordTests.cs:374-378`).
  - `Budget_is_0_1_2_3_4_by_rarity`.
  - `ContentHashTests.Exactly_the_stream_registry_is_read_by_generation` stays green unchanged. **pin: passes at HEAD.**
  - `RunConfigTests`: rename `Gen_version_is_one_and_rules_version_is_seventeen` to `..._eighteen` and change `Assert.Equal(17, ...)` (:198) to 18, together.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~PropertyRecordTests`. Expected: FAIL (compile).
- [ ] **Step 3: Implement** the Interfaces, the 34 records, the 68 strings, the content README row (the record keys, the refusals above, "behaviour for each property arrives with its step; `PropertyRules.NotInM1` is refused on M1 items"), the version bump. Run `content-hashes` and `stream-handles`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit** (code, content, strings, README, `ContentHashes.g.cs`, by path): "M1-16e-1: property records, rules 18".

### Task 3: `properties.fixed` and `base` on items, and the item load refusals

Lead's calls 1, 12, 13, 14, 16; Critic 10, 14.

**Files:**
- Create: `src/Core/Items/Properties.cs`; `tests/Core.Tests/PropertyFixtures.cs`; `tests/Core.Tests/ItemPropertiesTests.cs`.
- Modify:
  - `src/Core/Items/ItemDefinition.cs` (record :156-167, canonical :172; doc);
  - `src/Core/Items/ItemsKind.cs` (`ItemDto` :503-515, `Read` :49-67, `Resolve` :318-357, the doc :255-270);
  - `src/Core/Effects/RulesContext.cs` (`Create`: a fixture item naming an unknown property throws `ArgumentException`);
  - `content/README.md` (the `items/items.json` row: `base`, `properties {fixed}` and the refusals below; drop `properties` from "refused until their step");
  - `tests/Core.Tests/WeaponRecordTests.cs`.

**Interfaces:**
- Consumes: `PropertyDefinition`, `PropertyRules` (Task 2).
- Produces:
  - `ItemDefinition(..., WeaponDefinition? Weapon = null, ImmutableArray<string> Properties = default, string? Base = null)`. The record normalises the array once: `public ImmutableArray<string> Properties { get; init; } = Properties.IsDefault ? ImmutableArray<string>.Empty : Properties;`. No reader checks `IsDefault`; fixture items built positionally get an empty list. Canonical `BeginRecord(12)`: `w.List(10, Properties, (iw, p) => iw.String(0, p))`, `w.OptionalString(11, Base)`.
  - Name clashes: `ItemDefinition.Properties` hides the static class `Properties`, and `PropertyDefinition.Bands` hides `Dungeon.Core.Stats.Bands`. Call `Properties.Of` and `Bands.Of` only from types with no member of that name. The `ItemDto` member for the `properties` key is `PropertiesBlock` with `[JsonPropertyName("properties")]`.
  - `public static class Properties`: `ImmutableArray<PropertyDefinition> Of(RulesContext rules, ItemDefinition item)` and `Of(ContentSet content, ItemDefinition item)`, in the item's listed order (empty for none).
  - `PropertyFixtures` (tests), each returning `(string File, Func<string, string> Edit)` edits for `ItemFixtures.RepositoryWith`:
    - `Property(string json, string name)`: adds a property line (ordinal place) and its two strings;
    - `Notable(string id, string baseId, string rarity, params string[] properties)`: a new `items.json` line with the new id, `"category": "weapon"`, the base's `family`, `size`, `equip` and `beltable`, `"base"`, `rarity`, `"properties": {"fixed": [...]}` and no `weapon` key, and its name string.
    - `QuickdrawConverted` = `Notable("item.weapon.test_quick", "item.weapon.longsword", "uncommon", "prop.converted_bludgeoning", "prop.quickdraw")`, shared by `ItemPropertiesTests` and `W211CheckTests` (rule 11).
- `Read` (a second pass over the file, after every row is read), at `$.items[i].<key>`:
  1. `base` or `properties` on a non-weapon category is refused ("properties on a non-weapon item arrive with the shield and armour records (M1-17) and the armour notables (M1-33)");
  2. a weapon with `base` and a `weapon` key is refused at `weapon` ("a notable takes its base's weapon block", lead's call 14);
  3. on a weapon item only: `base` present ⇔ rarity not mundane (at `base`, or at `rarity` when missing). Other categories keep any rarity (the repository's common healing potion has no base);
  4. `base` names a row of this file that is a weapon of the same `family`, mundane, with no `base` (at `base`);
  5. the notable's `Weapon` is set to its base's `WeaponDefinition`.
- `Resolve` refusals, in this order, for each weapon item:
  1. at most 3 entries (at `properties.fixed`);
  2. each names a property (at `properties.fixed[k]`); no repeats;
  3. not in `PropertyRules.NotInM1` (message names owner answer 18 and M2, or M3 for Reaping);
  4. the property's `wave` is not later than the item's family `wave`;
  5. eligibility: a `verb` record's verb equals `weapon.verb`; `familyTags` shares a tag with the family; `melee` needs `weapon.reach`; `notVerb` differs from `weapon.verb`;
  6. the sum of values equals `PropertyRules.Budget(rarity)` (at `properties`).
  There is no Quickdraw-with-`type` refusal (lead's call 8).

- [ ] **Step 1: Write the failing tests** (`ItemPropertiesTests`; each refusal row asserts `(File, Field)` with `Assert.Throws<ContentLoadException>(() => ContentLoader.Load(ItemFixtures.EditedRepository(...)))`; each loading row uses `ItemFixtures.RepositoryWith`):
  - `A_notable_loads_with_its_properties`: `Notable("item.weapon.test_haft", "item.weapon.pike", "uncommon", "prop.long_haft", "prop.quickdraw")` loads; `Properties.Of(content, item)` ids are `[prop.long_haft, prop.quickdraw]`.
  - `A_fourth_property_is_refused`; `A_duplicate_property_is_refused`; `An_unknown_property_is_refused`.
  - `Every_property_carried_out_of_M1_is_refused`: theory over the 13 `NotInM1` ids, each alone on a common longsword notable → refused at `properties.fixed[0]`.
  - `A_later_wave_property_is_refused`: a fixture `prop.test_later` (wave `M2`) on a common longsword notable.
  - `Long_Haft_on_a_launcher_is_refused` (light crossbow); `Lunging_on_a_launcher_is_refused`; `A_signature_of_another_verb_is_refused` (Settled Aim on a rapier). No `notVerb` row: Parrying, its only user, is refused earlier by Resolve row 3.
  - `A_budget_mismatch_is_refused`: `Notable("item.weapon.test_haft", "item.weapon.pike", "common", "prop.long_haft", "prop.quickdraw")` → refused at `$.items[<i>].properties` (sum 2, budget 1); `A_mundane_item_with_a_property_is_refused` (the pike line plus `properties`).
  - `A_non_mundane_weapon_without_a_base_is_refused`; `A_mundane_weapon_with_a_base_is_refused`; `A_base_of_another_family_is_refused`; `A_base_that_is_itself_a_notable_is_refused`; `A_notable_that_writes_its_own_weapon_block_is_refused`; `Properties_on_a_non_weapon_are_refused`.
  - `A_notable_takes_its_bases_weapon_block`: the loaded notable's `Weapon` equals the pike's (`CanonicalWriter.Serialize` bytes equal); and with the pike line edited to `"finesse": true`, the notable reads `Finesse == true` and still loads.
  - `Quickdraw_with_a_type_property_loads`: `PropertyFixtures.QuickdrawConverted` loads (lead's call 8). It is rule 11's fixture in Task 4.
  - `The_repository_potion_is_common_without_a_base_and_loads`. **pin: passes at HEAD.**
  - `A_fixture_item_naming_no_property_is_refused_by_the_rules_context`: `RulesContext.Create(content, items: [ItemFixtures.Weapon(...) with { Properties = ["prop.nope"] }])` throws `ArgumentException`.
  - `WeaponRecordTests.Properties_and_base_change_the_canonical_bytes`; and an `ItemFixtures.Weapon(...)` built without `Properties` serialises without throwing and has `Properties.IsEmpty`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~ItemPropertiesTests`. Expected: FAIL (compile).
- [ ] **Step 3: Implement**, then run `content-hashes` and `stream-handles` (the item canonical record changed).
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16e-1: item properties and base, and their load refusals".

**Checkpoint A:** the whole suite and the client build (0 warnings). Reviewer: lead's calls 3, 8, 12, 14; Global Constraints "One route per rule half".

### Task 4: Rules 10 and 11 as checks

Lead's calls 4, 5, 6, 8; Critic blocking 1, should-fix 3.

**Files:**
- Modify:
  - `src/Core/Items/WeaponPropertyRules.cs` (`PropertyFacts` loses `BareNumber`; `Rule10` loses the bare-number branch; `From`; docs :6-9, :24-27);
  - `src/Core/Validation/Checks/W211Checks.cs` (a `PropertiesFile` const beside :21-33; `PropertyFacts`-based `PropertyCopyCheck` and `QuickdrawTypeCheck`);
  - `src/Core/Validation/StaticChecks.cs` (after `FocusShapeCheck`, :37);
  - `content/registry/checks.json` (two rows);
  - `docs/roadmap/README.md` (rows 10 and 11 at :1003-1004; the trailer :1012);
  - `tests/Core.Tests/W211CheckTests.cs` (doc :11-16; `Checks` :25-38; :281-309; the table test :463-493; the private `Property` helper :499-506 is renamed `Facts`, so it does not hide `PropertyFixtures.Property`).

**Interfaces:**
- Consumes: `Properties.Of(ContentSet, ItemDefinition)` (Task 3); `PropertyFixtures` (Task 3).
- Produces:
  - `PropertyFacts(string Id, bool AlwaysOn, ImmutableArray<EffectKind> EffectKinds, bool TypeProperty, bool Quickdraw)`; `public static PropertyFacts From(PropertyDefinition p)`: `AlwaysOn = !p.Test.Contains(PropertyTest.Charge)`, `TypeProperty = p.Test.Contains(PropertyTest.Type)`, `Quickdraw = p.Id == PropertyRules.QuickdrawId` (ordinal).
  - Both new checks pass `PropertiesFile` (a `const`, `= PropertiesKind.File`) to `base(...)`, so the `ValidationRunner` cache keys on it; `Every_static_check_reads_only_files_a_kind_reads` covers it.
  - `public sealed class PropertyCopyCheck : WeaponRecordCheck` (`content.W211.PropertyCopy`, reads families, items, verbs, properties): per weapon item, per fixed property `k`, `Rule10(From(p), verb)`; fails at `$.items[i].properties.fixed[k]`.
  - `public sealed class QuickdrawTypeCheck : WeaponRecordCheck` (`content.W211.QuickdrawType`, reads families, items, properties): per weapon item, `Rule11(facts)`; fails at `$.items[i].properties.fixed`.
  - README row 10: kind `refusal + check + deferral`; Where: "the strict `PropertyDto` has no to-hit, damage or AC key (a bare number cannot be written); `content.W211.PropertyCopy`: an always-on property (no `charge` tag) on an item declares an effect kind the item's verb declares; signatures declare only what they add (M1-16e-1 lead's call 5); the focus-verb half waits for `focusVerb` (M2)". Row 11: kind `check`; Where: "`content.W211.QuickdrawType`: Quickdraw and a `type`-tagged property on one item; the loader accepts it so the check catches it; the set-level rule (`QuickdrawTypeConflict`) is M1-16e-3's". Trailer: "Rules 6 (guard half) and 7 (counting) run on real records in M1-22."

- [ ] **Step 1: Write the failing tests** (`W211CheckTests`):
  - `Checks` gains `"content.W211.PropertyCopy"` and `"content.W211.QuickdrawType"`, so `Each_check_is_registered_and_passes_on_the_repository_content` covers them (vacuous until Task 6).
  - `Rule_10_on_fixtures`: drop the `prop.bare` row and the `bareNumber` helper parameter (comment: "the bare-number half is a load refusal, M1-16e-1 lead's call 4").
  - Fixtures are called qualified (`PropertyFixtures.Property(json, "Keen")`, `PropertyFixtures.Notable(...)`), and every fixture item's path uses `IndexIn(set, Items, <id>)`, never `Index` (which reads the repository and throws for a fixture-only id).
  - `Rule_10_an_always_on_property_copying_the_verb_fails`: `prop.test_keen` (`table` weaponMinor, `value` 1, `wave` M1, `test [targeting]`, `effectKinds [advantage]`) on `Notable("item.weapon.test_keen_bow", "item.weapon.longbow", "common", "prop.test_keen")` (Aim declares `advantage`) → `Fails(new PropertyCopyCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.weapon.test_keen_bow")}].properties.fixed[0]")`.
  - `Rule_10_a_charge_may_copy`: the same with `"test": ["charge"]` → `Assert.Empty`.
  - `Rule_10_a_signature_that_only_tunes_its_verb_passes`: a common longbow notable with `prop.settled_aim` → `Assert.Empty`. **pin: passes at HEAD** (no check yet); positive control: the copy row above.
  - `Rule_11_Quickdraw_with_Converted_on_one_item_fails`: `PropertyFixtures.QuickdrawConverted` → `Fails(new QuickdrawTypeCheck(), set, Items, "$.items[<i>].properties.fixed")`. `Rule_11_Quickdraw_alone_passes`.
  - The table test: `kinds` gains `"refusal + check + deferral"`; `named.Count` 11 → 13; the deferral loop `{6, 7, 10, 11}` → `{6, 7}`; add `Assert.Equal("refusal + check + deferral", rows[9][2])` and `Assert.Equal("check", rows[10][2])`. Rows 3 and 12 stay `check + deferral` here.
  - Rename the headers `// --- Rule 10 (fixtures, M1-16e) ---` and `// --- Rule 11 ... ---` to `// --- Rule 10 ---`, `// --- Rule 11 ---`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~W211CheckTests`. Expected: FAIL (compile; then the table rows).
- [ ] **Step 3: Implement** the checks, the registrations, the two `checks.json` rows, README rows 10 and 11 and the trailer, all in this commit. Run `content-hashes` and `stream-handles`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16e-1: W 21.1 rules 10 and 11 on property records".

### Task 5: The property halves of rules 3 and 12

Lead's calls 10, 11; Critic blocking 1.

**Files:**
- Modify:
  - `src/Core/Items/Properties.cs` (`RaiseReach`, `Reach`);
  - `src/Core/Validation/Checks/W211Checks.cs` (`ReachCheck` :220-279, doc :221-225, message :259; `AltTypeCapCheck` :476-516, doc :476-480; both read `PropertiesFile`);
  - `docs/roadmap/README.md` (rows 3 and 12, :996 and :1005);
  - `tests/Core.Tests/W211CheckTests.cs` (comment :150; :479 regex; :492-493).

**Interfaces:**
- Consumes: `Properties.Of(ContentSet, ...)`, `PropertyFixtures` (Task 3).
- Produces:
  - `public static int RaiseReach(int minReach, int reach, ReachUp up)` (lead's call 10, `checked`).
  - `public static (int Min, int Max)? Reach(WeaponDefinition weapon, ImmutableArray<PropertyDefinition> properties)`: null for a launcher; else the base `(minReach ?? 1, reach)` raised by each `ReachUp` in order.
  - `ReachCheck`: the base half reads `BaseWeaponItems` from Task 6 on. The property half reads every weapon item: walk its properties from `(minReach ?? 1, reach)` with `RaiseReach`. At the first `k` where record k raised the reach (`next > current`) and the raised reach is above `reachMax`, or is 3 or more with `minReach` 1, fail once at `$.items[i].properties.fixed[k]` ("(W 21.1 rule 3)"). A record that leaves the reach as it is never fails (lead's call 10). The :259 message ends "(W 8)". `ReachCheck` and `AltTypeCapCheck` pass `PropertiesFile` to `base(...)`.
  - `AltTypeCapCheck`: a family is counted by an item with `altDamageType` (from `BaseWeaponItems` after Task 6) or with a fixed property whose `TypeChange.DamageTypes.Length >= 2` (from `WeaponItems`). The two sources merge into one walk by item id, as today; the failing field is `weapon.altDamageType` when the item has one, else `properties.fixed[k]` of its first choice property.
  - README row 3: kind `check`; the Where drops "waits for the property engine (M1-16e)" and gains "; with properties, the effective reach after each `reachUp` record (Long Haft: +1, at most 2, or 3 on `minReach` 2) fails at `properties.fixed[k]` when that record raised it above `reachMax` or to 3 with `minReach` 1". Row 12: kind `check`; Where: "`content.W211.AltTypeCap`, against `altDamageTypeFamiliesMax`, counting `altDamageType` and a fixed property whose `typeChange` lists 2 or more types; Converted and Edge name one type, so they are not choices".

- [ ] **Step 1: Write the failing tests** (`W211CheckTests`; fixtures through `PropertyFixtures`):
  - `Rule_3_a_Long_Haft_pike_reaches_3_and_passes` and `Rule_3_Long_Haft_on_a_spear_reaches_2_and_passes` (`Assert.Empty`).
  - `Rule_3_a_fixture_raiser_reaching_3_with_minReach_1_fails`: `prop.test_far_reach` (`reachUp {cap 3, capMinReach2 3}`, kinds `[reachUp]`, test `[targeting]`) after Long Haft on an uncommon spear notable → fails at `properties.fixed[1]`.
  - `Rule_3_a_raiser_above_reachMax_fails`: `prop.test_far_reach` with `capMinReach2 4` after Long Haft on an uncommon pike notable → fails at `properties.fixed[1]`.
  - `Rule_3_a_base_reach_of_3_fails_even_with_minReach_2`: the comment (:150) drops "(M1-16e)"; its `"(W 8"` assert stays. **pin: passes at HEAD.**
  - `Properties_reach_raises_once_per_record`: `RaiseReach(2, 2, LongHaft) == 3`, `RaiseReach(1, 1, LongHaft) == 2`, `RaiseReach(1, 2, LongHaft) == 2`, `Properties.Reach(longbow, []) is null`.
  - `Rule_12_a_property_type_choice_pushes_a_third_family_over_the_cap`: dagger and flail with `altDamageType` (as `Rule_12_a_third_alt_type_family_fails`) plus `Notable("item.weapon.test_two_type_axe", "item.weapon.greataxe", "common", "prop.test_two_types")` (it sorts after `item.weapon.flail`; the property has test `[type]`, kinds `[typeChange]`, `typeChange {whole, [bludgeoning, piercing]}`) → `Fails` at `$.items[{IndexIn(set, Items, "item.weapon.test_two_type_axe")}].properties.fixed[0]`.
  - `Rule_12_Converted_is_not_a_choice`: dagger and flail with `altDamageType` plus `Notable("item.weapon.test_converted", "item.weapon.longsword", "common", "prop.converted_bludgeoning")` → `Assert.Empty`. **pin: passes at HEAD**; positive control the row above.
  - The table test: `rows[2][2]` and `rows[11][2]` → `"check"`; the regex (:479) → `@"M1-22|M2|Later"`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~W211CheckTests`. Expected: FAIL (the new rows and the table).
- [ ] **Step 3: Implement**; README rows 3 and 12 in this commit.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16e-1: the property halves of W 21.1 rules 3 and 12".

### Task 6: The 12 M1 notables

Owner answer 19; lead's calls 13, 14, 15; Critic 16, 17.

**Files:**
- Modify:
  - `content/items/items.json` (12 lines, in ordinal id order with the rest);
  - `content/strings/en.json` (12 `<id>.name` rows);
  - `src/Core/Validation/Checks/W211Checks.cs` (`WeaponItems` :74-88 and a new `BaseWeaponItems`; `OneVerbCheck`, `ReachCheck`'s base half, `LauncherRangeCheck`, `AltTypeCapCheck`'s `altDamageType` half and `StrictDominanceCheck` :525-560 read it; their docs);
  - `tests/Core.Tests/WeaponContentTests.cs` (:103, :198), `tests/Core.Tests/WeaponDerivedBoundTests.cs` (:104-106), `tests/Core.Tests/WeaponPreviewTests.cs` (:84-91, :387-389);
  - `tests/Core.Tests/W211CheckTests.cs` (:59-63, :74-82, :193-198);
  - `tests/Core.Tests/OpportunityWeaponTests.cs` (:557-566) and `tests/Core.Tests/VerbAvailabilityTests.cs` (:179-186), the two `AimRapier` fields;
  - `tests/Core.Tests/OptOutTests.cs` (none expected; see Step 4).
- Create: `tests/Core.Tests/NotableTests.cs`.

**Interfaces:**
- Consumes: Tasks 2-5.
- Produces:
  - The notables (each `base` is `item.weapon.<base>`; no `weapon` key, the loader copies the base's; `category` weapon; `family`, `size`, `equip` and `beltable` as the base):

    | id | base | rarity | fixed | name |
    |---|---|---|---|---|
    | `item.weapon.bonebreaker_mace` | mace | common | floorer | Bonebreaker Mace |
    | `item.weapon.corridor_crossbow` | light_crossbow | uncommon | long_skewer, quickdraw | Corridor Crossbow |
    | `item.weapon.courtiers_rapier` | rapier | common | quick_lunge | Courtier's Rapier |
    | `item.weapon.doorwardens_pike` | pike | uncommon | long_haft, quickdraw | Doorwarden's Pike |
    | `item.weapon.foragers_spear` | spear | common | lunging | Forager's Spear |
    | `item.weapon.fowlers_longbow` | longbow | common | settled_aim | Fowler's Longbow |
    | `item.weapon.gatebreaker` | warhammer | common | heavy_push | Gatebreaker |
    | `item.weapon.magpies_knife` | dagger | common | far_flight | Magpie's Knife |
    | `item.weapon.skullsplitter` | longsword | common | converted_bludgeoning | Skullsplitter |
    | `item.weapon.thudding_greatclub` | greatclub | uncommon | thunderous | Thudding Greatclub |
    | `item.weapon.vowkeeper` | longsword | uncommon | binding_parry, quickdraw | Vowkeeper |
    | `item.weapon.wolfcleaver` | greataxe | uncommon | wide_cleave, forestroke | Wolfcleaver |

    (All property ids are `prop.<name>`.)
  - `internal static ImmutableArray<(int Index, ItemDefinition Item, WeaponDefinition Weapon, FamilyDefinition? Family)> WeaponRecordCheck.BaseWeaponItems(ContentSet content)`: `WeaponItems` without the items that have a `base` (lead's call 15). `WeaponItems` stays for the property halves (`ReachCheck`'s property half, `PropertyCopyCheck`, `QuickdrawTypeCheck`, `AltTypeCapCheck`'s property half).
  - `WeaponPreviewTests`: `Shipped` becomes `Mundane` (the 15, unchanged) plus `Notables` (the 12, ordinal); `Items = [.. Mundane, None, ProfileShot, NaturalBite.Id, .. Notables]`, so every existing case keeps its seed; `The_shipped_list_is_every_weapon_record` asserts `Assert.Equal([.. Mundane, .. Notables].Order(StringComparer.Ordinal), weapons.ToArray())`, `Assert.Equal(15, Mundane.Length)` and `Assert.Equal(12, Notables.Length)`.

- [ ] **Step 1: Write the failing tests.**
  - `NotableTests.The_twelve_M1_notables_load_within_budget`: the 12 ids exist; each has its table row's base, rarity and fixed ids; `Σ value == PropertyRules.Budget(rarity)`; each `Weapon` has its base's canonical bytes; each has its name string.
  - `NotableTests.No_notable_holds_a_property_carried_out_of_M1`: none of their ids is in `NotInM1`.
  - `W211CheckTests.Base_weapon_items_leave_out_the_notables`: on the repository, `BaseWeaponItems` has 15 items, none with a `base`, and holds `item.weapon.pike` but not `item.weapon.doorwardens_pike`.
  - **Re-pins for base edits that would make a notable a load refusal** (Review Focus 1; comment "M1-16e-1 Task 6: a notable takes this base's block, and the edit would make its property ineligible"):
    - `Rule_1_an_item_with_another_verb_than_its_family_fails` moves to the pike: `On(Items, "item.weapon.pike", "\"verb.receive\"", "\"verb.push\"")` → `Fails` once at the pike's `weapon.verb`. Doorwarden takes the edit and still loads (Long Haft and Quickdraw are not tied to a verb). So this row is the real notable-flow pin. Positive control: with `WeaponItems` in place of `BaseWeaponItems` it reports two failures (check once by hand; do not commit).
    - `Rule_2_a_family_earlier_than_its_verb_fails` moves to the flail (`family.flail` and `item.weapon.flail`, `"verb.pry"` → `"verb.test"`), failing at `family.flail`'s `verb`.
    - `Rule_5_thrown_without_the_thrown_tag_fails` moves to the handaxe (`family.handaxe` `"tags": ["axe", "thrown"]` → `["axe"]`), failing at `item.weapon.handaxe`'s `weapon.thrown`.
    - `OpportunityWeaponTests.AimRapier` and `VerbAvailabilityTests.AimRapier`: the same lambda also asserts `"prop.quick_lunge"` is in the text and replaces it with `"prop.converted_piercing"` (Courtier's line). Without it the static field throws and every test in both classes fails.
    - Before Step 3, grep `tests/Core.Tests` for every `RepositoryWith`/`EditedRepository` edit of a notable's base line (`verb`) or its family's `tags`, and re-pin any further hit the same way. (The critique found only these five; pike `reach`, greataxe `strengthClass`, the finesse pike and the crossbow `pointBlank` edits stay eligible.)
  - The rule 3 pike rows and every rule 13 row stay green unchanged. **pin: passes at HEAD.** The rule 3 rows rely on Task 5's "raised" guard.
  - `Rule_3_a_base_failure_is_not_repeated_by_Long_Haft`: pike line `reach` 4 plus `Notable("item.weapon.test_haft", "item.weapon.pike", "uncommon", "prop.long_haft", "prop.quickdraw")` → `Fails(new ReachCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.weapon.pike")}].weapon.reach")`, one failure. It fails without the "raised" guard. It lives here, not in Task 5: before `BaseWeaponItems` the base half also reads the fixture notable.
  - `Each_check_is_registered_and_passes_on_the_repository_content` now runs every W211 check over the notables. **pin: passes at HEAD** for the 11 old checks; the positive controls for the two new ones are their Task 4 fixtures.
  - Re-pins (each with a comment "M1-16e-1 Task 6: the notables"): `WeaponContentTests.Every_M1_family_has_one_mundane_item` filters `i.Base is null` (:103); :198 becomes `Assert.Equal(15, ...Count(i => i.Category == ItemCategory.Weapon && i.Base is null))` plus `Assert.Equal(12, ...Count(i => i.Base is not null))`; `WeaponDerivedBoundTests` :106 `15` → `27`.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~NotableTests|FullyQualifiedName~W211CheckTests"`. Expected: FAIL.
- [ ] **Step 3: Implement**: the 12 lines and strings, `BaseWeaponItems` and its five readers, the `WeaponPreviewTests` split. Run `content-hashes` and `stream-handles`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS. `OptOutTests.ShippedWeapons` grows from 15 to 27 rows, and `Declinable_matches_the_command_boundary` runs on each notable unchanged (expected green). The `WeaponDerivedBoundTests` loop covers 27 weapons. Rerun both after Tasks 7, 8 and 9. No other test enumerates the weapon records in a way that breaks (`All<ItemDefinition>()` in tests: WeaponContentTests :103/:198 re-pinned, :176 and :320 pass unchanged; WeaponDerivedBoundTests :104; WeaponPreviewTests :387; OptOutTests :160).
- [ ] **Step 5: Commit**: "M1-16e-1: the twelve M1 notables as item records".

**Checkpoint B:** the whole suite and the client build. Reviewer: Review Focus 1 (the five re-pins and the rule 3 guard); lead's calls 13-15; that every W211 check runs over the notables.

### Task 7: Long Haft

Lead's call 17; RM:1597 (the `ReceiveRing` distance-3 rows).

**Files:**
- Modify:
  - `src/Core/Items/Weapons.cs` (:142-147);
  - `src/Core/Abilities/WeaponAttack.cs` (:559, :594; the `ReceiveWeapon` doc :495 → "So a pike Receives at 2 with its reach (2 and 3 with Long Haft, through `Weapons.Reach(rules, item)`), at 1 with its haft, and a haftless pike not at 1.");
  - `src/Core/Queries/Threat.cs` (doc :137 "reach weapons threaten 2" → "reach weapons threaten their reach (2, or 3 with Long Haft)"; :138 "With reach 2 a square" → "With reach 2 or more a square");
  - tests named below.

**Interfaces:**
- Consumes: `Properties.Of(RulesContext, ...)` (Task 3), `Properties.Reach` (Task 5).
- Produces: `public static (int Min, int Max)? Reach(RulesContext rules, ItemDefinition weapon) => Properties.Reach(WeaponOf(weapon), Properties.Of(rules, weapon))`; `public static (int Min, int Max)? BaseReach(ItemDefinition weapon)` (today's body). Both `WeaponAttack` callers use `Reach(rules, item)`. The haft route (`distance < min`, :560-563) is unchanged.

- [ ] **Step 1: Write the failing tests** (Doorwarden's Pike `item.weapon.doorwardens_pike`, wielder Strength 1; the mundane rows stay as they are, each **pin: passes at HEAD**):
  - `WeaponQueryTests.Reach_and_minimum_reach` (:189-194) calls `BaseReach` (re-pin, comment "M1-16e-1: base reach"); new `Long_Haft_raises_the_effective_reach`: Doorwarden (2, 3); Forager's Spear (1, 1) (no Long Haft); a Long Haft spear fixture (1, 2); pike (2, 2); longbow null.
  - `ThreatTests.A_Long_Haft_pike_threatens_1_2_and_3`: `[true, true, true]` (beside `A_pike_threatens_1_and_2`, :152).
  - `ReceiveRingTests.A_Long_Haft_pike_rings_distance_1_to_3`: 48 squares, `Square(1, 3)` (beside :69); `The_Long_Haft_ring_is_where_an_entering_hostile_is_received`: the body of `The_ring_is_where_an_entering_hostile_is_received` (:110) through a shared private method, with Doorwarden.
  - `ReceiveWeaponTests.A_Long_Haft_pike_receives_at_3` (the pike's own ability, kind Reach); `No_Receive_weapon_at_3` (:85) stays for the mundane pike.
  - `OpportunityWeaponTests.A_Long_Haft_pike_OAs_at_3` (reach at 2 and 3, haft at 1; null at 4, which **passes at HEAD**; positive control the reach-at-3 assert).
  - `WeaponTargetingTests.A_Long_Haft_pike_hafts_at_1_and_reaches_at_2_and_3` (`OutOfRange` at 4; sibling of :67), `A_Long_Haft_spear_reaches_2`, and `A_Long_Haft_pike_reaches_3_over_two_units` (sibling of `Reach_attacks_over_a_unit` :57; heroes at distance 1 and 2 on the line; `Ok`, resolves, source kind `Reach`; W 12, W 8 :1005-1007).
  - `WeaponPreviewTests.Weapon_preview_odds_are_exact`: a counter `withLongHaftAt3` (Doorwarden, `c.Distance == 3`, melee, preview error `None`); assert `>= 1` with the others (:923). The base seeds already give such cases; no `VerbRows` entry is needed.
  - `WeaponPreviewTests` reaction rows (preview equals resolution for an OA and a Receive at 3): append `("long haft pike", 3, AttackKind.Reach, "item.weapon.doorwardens_pike")` at the end of `OaRowSpecs` (:1702), so earlier rows keep their index-based seeds. Append `("long haft pike", AttackKind.Reach)` at the end of `RxRowSpecs` (:2154), with a generator branch that arms Doorwarden and has the mover enter at distance 3.
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL (Doorwarden behaves as a pike: nothing at 3).
- [ ] **Step 3: Implement** and update the two docs.
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16e-1: Long Haft through Weapons.Reach".

### Task 8: Far-flight

Lead's call 18.

**Files:**
- Modify: `src/Core/Items/Weapons.cs`; `src/Core/Abilities/WeaponAttack.cs` (:553-556, :588-591, :620-623); tests named below.

**Interfaces:**
- Consumes: `Bands.Of` (Task 1), `Properties.Of` (Task 3).
- Produces:
  - `public static int? LauncherRange(RulesContext rules, ItemDefinition weapon, int level)`: null without `range`; else `total = range`, then for each `RangeUp` record p in listed order `total = Math.Max(total, Math.Min(checked(total + (p.Bands!.At(Bands.Of(level)).Range ?? 0)), p.RangeUp!.Cap))`. The cap never cuts a base range.
  - `public static int? ThrownRange(RulesContext rules, ItemDefinition weapon, int level)`: null without `thrown`; else `thrown.range` plus each record's `Bands.At(Bands.Of(level)).Thrown ?? 0` (checked), no cap.
  - `Bands.Of` is called only when a `RangeUp` record exists.
  - `Melee` and `Thrown` read the user's `Stats.Level`; `Profiled` its `level`. The `Ready` test at :159 is unchanged (it asks only whether a thrown range exists).

- [ ] **Step 1: Write the failing tests** (`WeaponTargetingTests`, beside `A_longbow_reaches_its_range` :156 and `A_dagger_throws_to_its_thrown_range` :168, which stay; **pin: passes at HEAD**). The `Open` map (:30-33) is 16 columns and `Scene` (:37-43) has no level. Add a 24-column `Wide` map and `Scene(RulesContext rules, int distance, string? main, int level, GridMap map)` that builds `Hero(1, 0, 0, level: level)` (`WeaponFixtures.cs:254`). The launcher rows use `FarFlightRules = WeaponFixtures.RulesWith([], ItemFixtures.RepositoryWith(PropertyFixtures.Notable("item.weapon.test_far_longbow", "item.weapon.longbow", "common", "prop.far_flight")))`. Each band row asserts `None` at N and `OutOfRange` at N+1.
  - `Far_flight_adds_4_to_a_launcher_at_b1`: a common Far-flight longbow fixture notable, level 1 → in range at 18, `OutOfRange` at 19.
  - `Far_flight_adds_8_at_b3_and_caps_at_20`: level 9 → in range at 20, `OutOfRange` at 21.
  - `Far_flight_thrown_adds_3_at_b1`: Magpie's Knife thrown at level 1 → in range at 8, `OutOfRange` at 9.
  - `Far_flight_follows_the_wielders_band`: Magpie's Knife at level 4 → 8; level 5 → 9; level 8 → 9; level 9 → 10.
  - `Far_flight_leaves_the_melee_reach_alone`: Magpie's Knife melee at 2 → `OutOfRange`. **pin: passes at HEAD**; positive control `Far_flight_thrown_adds_3_at_b1`.
  - `WeaponPreviewTests`: a counter `withFarFlight` (Magpie's Knife, `AttackMode.Throw`, `c.Distance > 5`, preview error `None`); assert `>= 1`. The base seeds give such cases (distance 6); no `VerbRows` entry is needed.
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16e-1: Far-flight by band".

### Task 9: Converted

Lead's calls 11, 19.

**Files:**
- Modify: `src/Core/Items/Weapons.cs`; `src/Core/Abilities/WeaponAttack.cs` (the weapon sources at :556, :566, :591, :613, :622; the improvised and haft sources :609 and :633 stay bludgeoning).
- Create: `tests/Core.Tests/ConvertedTests.cs`.

**Interfaces:**
- Produces: `public static DamageType DamageTypeOf(RulesContext rules, ItemDefinition weapon)`: the first `TypeChange` with mode `Whole` gives `DamageTypes[0]`; a `LargestDie` change throws `InvalidOperationException` ("Edge is carried to M2; it is refused on M1 items"); else `weapon.damageType`. Every `Source.Type` reader (parts :737, :740; Graze; Skewer; Cleave; the preview) follows unchanged.

- [ ] **Step 1: Write the failing tests** (`ConvertedTests`, Skullsplitter, seeded until a hit):
  - `Skullsplitter_deals_bludgeoning`: `WeaponAttack.Source(...)` type is `Bludgeoning`; the hit's `DamageRolled` parts are bludgeoning.
  - `Converted_changes_the_Exploit_part_too`: Exploit needs a Dexterity roll at advantage or an aimed attack (`WeaponAttack.cs:679-681`), and Skullsplitter is not finesse, so this row uses a common longbow fixture notable with `prop.converted_slashing`. Its first unmoved attack aims, so the hit has an Exploit part; both parts are slashing.
  - `An_improvised_blow_with_Skullsplitter_stays_bludgeoning` (mode `Improvised`). **pin: passes at HEAD**; positive control the first row.
  - `A_plain_longsword_stays_slashing`. **pin: passes at HEAD.**
  - `WeaponPreviewTests`: a counter `withConverted` that counts cases where the item is Skullsplitter, `c.Mode == AttackMode.Melee`, the preview error is `None`, `t.Attack!.Kind == AttackKind.Melee`, and every part of `t.Parts` is `DamageType.Bludgeoning`. Count it before the `OutcomeCount(t) > MaxOutcomes` skip (:894); assert `>= 1` with the others. It is 0 before Converted: the longsword's melee part is slashing, and the mode filter leaves out the improvised, haft and unarmed sources, which are bludgeoning at HEAD.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~ConvertedTests`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16e-1: Converted".

**Checkpoint C:** the whole suite and the client build. Reviewer: Review Focus 2, 4 and 5.

### Task 10: Settled Aim and Quick Lunge

Lead's call 20; W 21.2 test 24 (Settled Aim, :2236); W 7.6 :983-991.

**Files:**
- Modify:
  - `src/Core/Abilities/WeaponAttack.cs` (docs :89-99; `FrameOf` :995; `AimOf` :1002-1012; `LungeOf` :1018-1031);
  - `src/Core/Abilities/Resolution.cs` (`RecordAttackFacts`: drop the `_ = rules;` discard at :1259; the :1252 doc "at least `WeaponAttack.LungeMinMoved` squares" → "at least `WeaponAttack.LungeMinMovedFor(rules, plan.Source.Item)` squares"; :1277).
- Test: `AimTests`, `LungeTests` (`Scene` :38-43 gains `string weapon = Rapier`; existing callers unchanged), `MovementFactsTests`, `WeaponPreviewTests` (`VerbRows` :54-68).

**Interfaces:**
- Produces:
  - `internal static int AimMaxMovedFor(RulesContext rules, ItemDefinition? item)`: the item's `AimMaxMoved` descriptor, else `AimMaxMoved` (0).
  - `internal static int LungeMinMovedFor(RulesContext rules, ItemDefinition? item)`: the item's `LungeMinMoved` descriptor, else `LungeMinMoved` (2).
  - Both give the signature's value only when the attack's verb is on (the frame's verb is `verb.aim` / `verb.lunge`), else the default (lead's call 20; W 18.4 :1872-1873). `RecordAttackFacts` reads the verb from the plan.
  - `AimOf(RulesContext rules, GameState paid, UnitId user, VerbDefinition? verb, ItemDefinition? item)` and `LungeOf(RulesContext rules, GameState paid, UnitId user, UnitId target, VerbDefinition? verb, ItemDefinition? item, GridPos at, GridPos targetAt)` compare with them; `FrameOf` passes `found.Item`.
  - `RecordAttackFacts` marks `LungeUsed` when `SquaresMoved >= LungeMinMovedFor(rules, plan.Source.Item)`.

- [ ] **Step 1: Write the failing tests** (Fowler's Longbow and Courtier's Rapier; the plain rows stay, each **pin: passes at HEAD**: `AimTests.Moving_one_square_spends_Aim` :148, `LungeTests.Moving_one_square_does_not_lunge` :112, `MovementFactsTests.An_attack_after_one_square_uses_no_lunge` :224):
  - `AimTests.Settled_Aim_aims_after_1_square`; `Settled_Aim_does_not_aim_after_2` (**pin: passes at HEAD**; positive control the row before); `Settled_Aim_still_exploits_under_disadvantage` (the W 21.2 test 24 item: one d20, the roll mode unchanged, Exploit dice added).
  - `LungeTests.Quick_Lunge_lunges_after_1_square` (advantage, `LungeUsed == [F]`); `Quick_Lunge_still_needs_a_new_foe` (a foe adjacent at turn start is not lunged; **pin: passes at HEAD**; positive control `Quick_Lunge_lunges_after_1_square`); `An_untrained_Courtiers_Rapier_does_not_lunge_after_1_square` (the verb is off, so the signature is off).
  - `MovementFactsTests.An_attack_after_one_square_with_Quick_Lunge_marks_the_target` (`weapon: item.weapon.courtiers_rapier`) and `An_attack_after_one_square_with_a_plain_rapier_marks_nothing` (`weapon: item.weapon.rapier`; `Assert.Empty(s.Combat!.LungeUsed)`; **pin: passes at HEAD**; positive control the Quick Lunge row).
  - `WeaponPreviewTests`: counters `withSettledAim` (Fowler's, `SquaresMoved == 1`, an Aim verb line) and `withQuickLunge` (Courtier's, `SquaresMoved == 1`, a Lunge verb line); assert each `>= 1`. The base seeds give neither item a qualifying case (critique replay), so append two `VerbRows` entries after every existing row: `("item.weapon.courtiers_rapier", AttackMode.Melee, 13)` and `("item.weapon.fowlers_longbow", AttackMode.Melee, 20)`. Before committing, confirm with a one-off replay (not committed) that each seed is in a fight, trained, not strained, moved 1, and in range (distance 1 and no turn-start adjacency for the rapier). If one does not qualify, take the first qualifying seed from 8 up and record it. `fixedSeed` reads the item index, so no existing case moves.
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL.
- [ ] **Step 3: Implement** and update the docs ("the seam 16e's Settled Aim widens" → "the default; Settled Aim widens it per item").
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16e-1: Settled Aim and Quick Lunge".

### Task 11: Owner notes, roadmap, the W 21.1 rows and the client check

Critic 8, 11 (recorded for 16e-3), 13, 14, 17, 22; owner answers 18-23.

**Files:**
- Modify:
  - `docs/roadmap/README.md` (a new "### M1-16e-1 notes for owners" after the M1-16d-2 notes :1513, before "## All steps in order" :1652; "Next step to start" :1691; the W 21.1 rows if Step 3 changes any);
  - `docs/roadmap/m1-vertical-slice.md` (the lines in Step 2);
  - `content/README.md` (`items/properties.json` and `items/items.json` rows; the `verbs.json` row's mention of signatures);
  - `docs/superpowers/specs/2026-11-16-items-inventory-design.md` (a note under 12.4) and `docs/superpowers/specs/2026-11-17-weapons-design.md` (a note under 18.6).
- No client file changes.

- [ ] **Step 1: README "M1-16e-1 notes for owners".**
  - **What it is:** the plan link; rules 17 → 18; save 18 unchanged.
  - **Owner answers 18-23** and the three promoted calls, one line each, as they bind here and in 16e-2 to 16e-4.
  - **Lead's calls 1-23**, one line each, with the declined alternatives of calls 3 (conform fully to ITEMS 12.4), 4 (a bare-number check), 8 (a load refusal for rule 11), 11 (a `typeChoice` flag), 12 (a record field for "unbuilt") and 17 (keeping a one-argument `Reach`).
  - **FYIs** (the list above).
  - **Behaviour changes:** Long Haft pikes threaten, OA, Receive and attack at 3; Far-flight adds range by band; Converted turns the weapon's damage; Settled Aim survives 1 square; Quick Lunge needs 1 square. No notable is reachable in play until M1-33.
  - **What players see:** nothing yet (no notable has a channel); later, "Doorwarden's Pike strikes at 3"; "Magpie's Knife throws to 8".
  - **Versions and evidence:** rules 18; save 18; `ItemDefinition` canonical 12 fields; `PropertyDefinition` 14; 17 content kinds; `content.W211.PropertyCopy` and `content.W211.QuickdrawType`; content hashes regenerated.
  - **Open:** the two 16c-2 questions.
  - **Carries:** "each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md)".
  - **Next step to start:** "M1-16e-2 (stateless verb signatures), once M1-16e-1 is merged".
- [ ] **Step 2: Roadmap.** Before writing any test name, grep it against `tests/Core.Tests`.
  - **Split the M1-16e section** (:1540-1610) into four bullets under Delivers, each with its plan link once written, its versions and its contents (owner answer 23):
    - **M1-16e-1** (**built**, [plan](../superpowers/plans/2026-12-12-m1-16e-1-property-records.md); rules 18): records for every M1 property and signature; the 12 notables; rules 3, 10, 11 and 12 as checks; Long Haft, Converted, Far-flight, Settled Aim, Quick Lunge; the Long Haft `ReceiveRing` rows.
    - **M1-16e-2** (rules 19): Heavy Push b1, Wide Cleave b1 (call: anchor ring, then wielder ring, row-major), Floorer, Long Skewer b1, Binding Parry, Paired Throw, Short Grip (with the `ReceiveRing` distance-1 rows), Driving (automatic, own turn, 1 step, through `CountOwnStep`). Open calls for its plan: Floorer's miss path (6a or step 9; whether it sets Topple's round mark); where Binding Parry's push resolves inside the enemy's attack; whether Heavy Push's and Binding Parry's pushes are verb-sourced.
    - **M1-16e-3** (rules 20, save 19): item-owned pools on `ItemInstance` (ITEMS 12.8, 18.1 `spent`): `fight` pools refill at fight start, `rest` pools are spent but not refilled until M1-18, and the ITEMS refill vocabulary gains `fight`; held-item charge abilities read by `NextOnHit`, `OffTurnCharge` and `Payable`; Thunderous (lift `CheckOnHit` rules 3 and 7; the non-verb push in the step-10 sum and `PushContributes`; the whole charge skipped on a reaction, owner answer 20; W 21.2 test 21's case on a fixture Thunderous warhammer); Keep Back (the off-turn policy; the replay rows "a Receive hit that pushes the mover" and "Keep Back"; the walk ends on displacement, 16d-2 call 3, an owner FYI); Quickdraw with `QuickdrawTypeConflict` (a `greyed_reasons.json` row); Forestroke; the `AbilityUse.Opens` close pin. Open calls for its plan: whether Keep Back's push is verb-sourced, and how a step-10 drop that can be predicted gates the step-7 spend; Forestroke on the opener (owner answer 5) and on an OA or Receive that is the fight's first attack; the walk order of held-item granted abilities merged with `Unit.Abilities` in `NextOnHit`.
    - **M1-16e-4** (rules 21, save 20 for Lunging's turn-scoped grant field, owner answer 22): Kiter's Step (a second Enter walk after Receive; skipped when a Keep Back push displaced the mover; the W 21.2 replay row "Kiter's Step on a split move"); Lunging as a turn-scoped free 2-square grant that ends at the holder's next attack, with no OA from the target (owner answer 22).
  - Re-point the carried bullets (:1559-1603) to the sub-step that builds each, closing 16e-1's with their tests. `ifKills` → M1-20 with Hew, `ask` → M1-25 (owner answer 21). "At most one `onHit` per hit" and "paid before damage": dropped here, M1-20 keeps its copies (Critic 22; promoted call Q5). Step 7 and record damage on a Cleave hit → M1-20, by rewording RM:1783-1784 to "Carried from M1-16c-2 and M1-16e: step 7 and record damage and effects on a Cleave hit." (not appended a second time). "Thunderous's off-turn policy on a real record" (:1561-1563): met by the pinned skip under `Always` and by Keep Back as the off-turn spender (Critic 11). Reaping → M3 (Headsman's, W:1938), re-pointed from the 16c-2 carry (:1581; Critic 8).
  - Done-when (:1605-1610): tick box 1, naming `W211CheckTests` and the 13-check table; box 2 stays open with "Settled Aim: built in M1-16e-1 (`AimTests.Settled_Aim_aims_after_1_square`, `.Settled_Aim_does_not_aim_after_2`, `.Settled_Aim_still_exploits_under_disadvantage`); Thunderous and Keep Back in M1-16e-3; Kiter's Step in M1-16e-4".
  - M1-16 (:911-917): the M1-16e bullet names the four sub-steps. :909: "moved to M1-16e-3 (owner answer 17)". Box 1 (:926-930): "Settled Aim to M1-16e-1 (built); Thunderous and Keep Back, with the replay case 'a Receive hit that pushes the mover', to M1-16e-3; Kiter's Step to M1-16e-4". M1-22 Depends (:1846): "M1-16e (through M1-16e-4; M1-16e-3's item pools for `uses:1`)". Box 2 text (:965-971): rules 3 and 12's property halves and rules 10 and 11 "built in M1-16e-1".
  - Test 24 share (:1257-1259): "Settled Aim built in M1-16e-1 (the three `AimTests` rows)". Test 21 (:1254): "the Thunderous case carries to M1-16e-3". :1343 and :1489: "M1-16e-3 with Keep Back". :1430-1431: "`ifKills` to M1-20 and `ask` to M1-25 (M1-16e owner answer 21)". :1764 (M1-20): "`ifKills` here with Hew (M1-16e owner answer 21); `ask` M1-25".
  - Drop the duplicate bullet :1496-1498 (Critic D11).
  - M1-33 (:2385): "M1 armour notables as content; place the 12 M1 weapon notables (records since M1-16e-1, owner answer 19) in loot channels" (Critic 17).
  - **Carries out of 16e** (append to each step's list): M1-17 (Forestroke and the AR-40 cap); M1-18 (refill of `rest` pools); M1-17 / M1-33 (properties on shields and armour, lifting M1-16e-1's non-weapon refusal; AR-50: Quickdraw and `props.verb.push` (Heavy Push, Driving) on a shield through its bash's Push, so a verb signature may match a shield bash verb (Wicket Shield); the armour 14.5 M1 rows (Spiked Boss, Raise, Hailguard) as `prop.*` records; Spiked Boss joins rule 11 and `QuickdrawTypeConflict`; armour budgets for signatures (Hound-Collar Mail)); M1-20 (`IfKills` with Hew; the rereads); M1-22 (monster carriers: Forestroke and Quickdraw `uses:1`; the profile path picks up Long Haft and Far-flight automatically); M1-23 (the AI scorer's Settled Aim destination, W:1510-1512); M1-25 (off-turn `ask`; the Kiter's Step square pick; the Driving opt-out; the "will spend charge X" line; the Keep Back policy UI); M2 (b3 behaviour; Edge, Parrying, Ricochet, Fan Throw, Lunge Guard, Deflect, Driving Graze; rolled lines with `rollable`, `hiddenMax`, `obvious`, `tags[]`; the per-attack type pick for `altDamageType` and a 2-type `typeChange`; the focus-verb half of rule 10; the Rowan Staff; records for the M2-verb signatures Long Hook, Crack, Long Flourish and Warding Staff); M3 (Reaping and the Headsman's Greataxe).
- [ ] **Step 3: The W 21.1 rows.** Re-read rows 3, 10, 11 and 12 and the trailer against the code. If any Where cell changes (for example to name the notables' repository run), run `W211CheckTests` in the same commit.
- [ ] **Step 4: content/README and spec notes.** The `items/properties.json` row states which records act ("Long Haft, Converted, Far-flight, Settled Aim and Quick Lunge since M1-16e-1; the rest with M1-16e-2 to M1-16e-4; `PropertyRules.NotInM1` is refused on M1 items"). Under ITEMS 12.4: "M1 records (M1-16e-1 lead's call 3): `obvious` and `tags[]` wait for M2; pools are item-owned (M1-16e-3)." Under W 18.6: "Shipped as item records with no channel in M1-16e-1 (owner answer 19); M1-33 places them." Confirm `content/README.md` is not in the content-hash manifest (`content-hashes` leaves `git diff` clean).
- [ ] **Step 5: Client check.**
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings. No new `GameEvent` exists, so the `GameController.cs` event switch needs no case.
  - `grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts` finds nothing (exit 1).
  - **Godot hand-check (the controller does this):** open `dungeon-ttrpg/` in Godot 4.7.2 mono; run the main scene; walk the hero with a click, attack a foe if one is in reach, end a turn, save and load (version 18). Expected: no errors in the Output panel, no unknown-event warning, the content loads with 17 kinds. This is a regression check; no notable is placed in the demo.
- [ ] **Step 6: Run the done-when set** (Global Constraints). Expected: all as stated there.
- [ ] **Step 7: Commit** (paths named; nothing under `dungeon-ttrpg/addons/godot_ai`): "M1-16e-1: owner notes, roadmap split, carries".

**Checkpoint D (final):** the whole suite, the client build, the analyzer smoke, the content hashes, the display-layer grep and `git diff --exit-code`. Reviewer: all of Review Focus.

## Done when

1. `dotnet test Dungeon.sln` is all green, with no test deleted (one renamed in Task 2).
2. `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings.
3. The AnalyzerSmoke build reports `error DUN001`.
4. `content-hashes` and `stream-handles` leave `git diff --exit-code` clean (`dungeon-ttrpg/addons/godot_ai` excluded and untouched).
5. `RulesVersion.Current == 18`; `Snapshot.CurrentVersion == 18`.
6. The display-layer grep finds nothing.
7. The README W 21.1 table shows rules 3, 11 and 12 as `check` and rule 10 as `refusal + check + deferral`, with 13 named checks, and its parser test passes.
8. RM splits M1-16e into 16e-1 (built) to 16e-4 with their carries; box 1 is ticked; RM:2385 is re-pointed; the duplicate bullet is gone.
9. The README "M1-16e-1 notes for owners" lists owner answers 18-23, lead's calls 1-23, the FYIs, the Open block and the Carries line; "Next step to start" names M1-16e-2.
10. The Godot hand-check passes.

## Self-review

- **Spec coverage:**
  - property records for every M1 property and signature (ruling 12; answer 18): Task 2;
  - `properties.fixed`, `base`, and the shape rules (W 18.1, ITEMS 12.5): Task 3;
  - rules 10 and 11 as checks: Task 4; rules 3 and 12's property halves: Task 5;
  - the 12 notables (answer 19) and rule 13's representative: Task 6;
  - Long Haft: Task 7; Far-flight: Task 8; Converted: Task 9; Settled Aim (the box 2 item) and Quick Lunge: Task 10;
  - rules 18 with no save bump: Task 2; docs, roadmap split, carries and the client check: Task 11.
- **Critic findings folded in:** blocking 1 (lead's calls 4, 8 and 10: one route per half; L9's "no reach" branch dropped); blocking 2 (call 9: `polearm`, `spear`); should-fix 3 (call 5, no `SignatureOf`, no spec change); should-fix 9 (call 3: `bands`, `test[]` kept; `obvious`, `tags[]`, pools named as deviations); should-fix 10 (call 12: family wave and `NotInM1`); notes 14 (`BeginRecord(12)`, kind inserted after `ItemsKind`), 15 (`BaseReach`, `WeaponQueryTests.cs:191-193`), 16 (call 15, rule 13 only), 17 (notable names; RM:2385), 8 and 13 (cites corrected: Magpie W:1937, RM:1581-1584, 1589); 11 and 22 (Task 11 Step 2). Should-fix 4-7 and notes 18-20 belong to 16e-2 to 16e-4 and are recorded as open calls in the Task 11 split bullets.
- **Departures from the synthesis:** notables take their base's `weapon{}` instead of restating it (call 14); no `activation` field (call 6); no `forbidsTag` (call 8); no pool on property records (call 3); Edge ids `prop.edge_<element>` (not `prop.fire_edge`), so they do not clash with M2's named Edges ("Ember Edge"); `NotInM1` lists 13 ids, not the 16e-2..4 properties (call 13).
- **Step scan:** every code task has failing tests, a run with the expected failure, the implementation, a full-suite run and a commit. Rows that pass at HEAD are marked or carry a positive control.
- **Line cites** re-verified at HEAD `5725250`: `Versions.cs:33`; `Snapshot.cs:92`; `ContentKind.cs:49-68`; `ItemDefinition.cs:156-167, :172`; `ItemsKind.cs:255-270, :318-357, :335-338, :503-515`; `WeaponPropertyRules.cs:6-9, :16-22, :24-27, :34-79`; `W211Checks.cs:21-33, :221-279 (:225, :230, :259), :476-516, :525-560 (:541-549)`; `StaticChecks.cs:37-38`; `checks.json:312-320`; `W211CheckTests.cs:11-16, :25-38, :150, :281-309, :463-493`; `WeaponsTuning.cs:81, :112, :128`; `Weapons.cs:142-147`; `WeaponAttack.cs:93, :99, :159, :553-623, :737-740, :995-1031, :495`; `Resolution.cs:1252, :1277`; `Threat.cs:137`; `WeaponQueryTests.cs:191-193`; `ThreatTests.cs:152`; `ReceiveRingTests.cs:69, :110`; `ReceiveWeaponTests.cs:85`; `WeaponTargetingTests.cs:67, :156, :168`; `AimTests.cs:148`; `LungeTests.cs:112`; `MovementFactsTests.cs:224`; `WeaponContentTests.cs:103, :198`; `WeaponDerivedBoundTests.cs:104-106`; `WeaponPreviewTests.cs:84-91, :165, :387-389, :829, :923`; `RunConfigTests.cs:195-199`; `ContentHashTests.cs:79`; README :985-1012, :1513, :1652, :1691; RM :911-917, :965-971, :1254-1259, :1343, :1430-1431, :1489, :1496-1498, :1540-1610, :1764, :2385; W :1678, :1796-1845, :1861, :1871-1892, :1919-1938, :2082-2091, :2165-2192, :2236; after the critique: `RulesContext.cs:62, :99, :123`; `Threat.cs:137-138`; `Resolution.cs:1252, :1259`; `LungeTests.cs:38-43`; `MovementFactsTests.cs:59-66`; `WeaponFixtures.cs:254`; `WeaponTargetingTests.cs:30-43, :57`; `OpportunityWeaponTests.cs:557-566`; `VerbAvailabilityTests.cs:179-186`; `W211CheckTests.cs:59-63, :74-82, :193-198, :499-506`; `WeaponPreviewTests.cs:54-68, :894, :1702, :2154`; `WeaponContentTests.cs:176, :320`; `families.json:6, :13`; `items.json:6, :10`; `name_list.json:6648, :6846-6886`; W :1872-1873; RM :909, :926-930, :1783-1784, :1846.
- **Type consistency:** `Bands.Of`, `PropertyDefinition`, `PropertyTable`, `PropertyTest`, `TypeChangeMode`, `ReachUp`, `RangeUp`, `TypeChange`, `PropertyEligibility`, `PropertyBand(s)`, `PropertiesKind`, `PropertyRules.{QuickdrawId, NotInM1, Budget}`, `RulesContext.FindProperty`, `Properties.{Of, RaiseReach, Reach}`, `PropertyFacts.From`, `PropertyCopyCheck`, `QuickdrawTypeCheck`, `WeaponRecordCheck.BaseWeaponItems`, `Weapons.{Reach, BaseReach, LauncherRange, ThrownRange, DamageTypeOf}`, `WeaponAttack.{AimMaxMovedFor, LungeMinMovedFor}` and `PropertyFixtures.{Property, Notable}` are named the same everywhere.
- **Proportion:** signatures, records, test names and expected values; no method bodies beyond one-line formulas.

## Critique dispositions (five-lens critique, `m116e/critique.md`)

All 10 blocking and 20 should-fix findings are folded in; the notes are taken except as listed.
- content-load/F1's extra row `Rule_1_a_base_edit_reaches_its_notable_once`: declined. The pike re-pin of rule 1 (w211/F2, the verifier's pick over exec/B1's flail) is the real notable-flow row.
- Courtier's Rapier in the `AimRapier` fixtures: swap its property (exec/B1), not delete its line (content-load/F2). This needs no new helper and leaves no orphan name string.
- behaviour/F1 for Tasks 7 and 8: no `VerbRows` entries. The verifier's replay shows the base seeds already reach distance 3 (Doorwarden) and distance 6 (Magpie).
- content-load/F6's guard in the canonical writer: replaced by exec/S1's one-time normalisation in the record.
- w211/F9: dropped the eligibility clause from row 3's Where; the kind stays `check`.
- w211/F8 and exec/N3: no change needed.

