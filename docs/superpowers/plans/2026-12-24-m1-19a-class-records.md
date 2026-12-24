# M1-19a Class Records and Checks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the Vanguard exists as content: its class record, pools, options, stance and opportunity attack load, are checked, and are named, after a recorded SRD check. This is the first of M1-19's three PRs. No unit has a class yet, so no fight or run plays differently.

**Architecture:** four new content kinds under `content/classes/` (`pools`, `options`, `stances`, `classes`), read by `src/Core/Classes/` (namespace `Dungeon.Core.ClassModel`) and carried on `RulesContext`. References between files are checked in each kind's `Resolve`, so a broken record is a load refusal; design rules that a loadable record can break are six new static checks. Content pools join the pool table with a maximum of 0 for every unit until M1-19b gives a unit its class.

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), JSON content (`content/`), xUnit (`tests/Core.Tests`), a Godot 4 C# client (`dungeon-ttrpg/`, not touched).

**Base:** branch `m1-19-classes`, HEAD `2fab9dc`. Rules 34 → **35**; save stays **24**. Core.Tests 8,483 → **8,678**; Analyzers.Tests 308, unchanged.

**Split of M1-19:** 19a (this plan; Done-when boxes 1 and 4), which stays one PR: 7 tasks, under the lead's limit of about 8; 19b, the hero: class id on the unit, training, grants, creation (rules 36, save 25); 19c, the kit and run start (rules 37, save 25; boxes 2 and 3).

**Spec** (all under `docs/superpowers/specs/` unless said otherwise):

| Short | File | Sections |
|---|---|---|
| VG | `2026-11-18-vanguard-class-design.md` | 5.5, 6.5, 7.1-7.4, 7.8, 7.9, 7.11, 7.13, 7.14, 8.2, 9.1, 11, 13.1, 18.1 |
| CL | `2026-11-17-classes-concepts-design.md` | 6.3, 7.3, 7.4, 10, 12.1, 12.2 |
| DH | `2026-11-17-death-healing-design.md` | 12.1, 21.2 |
| AB | `2026-11-16-ability-resource-model-design.md` | 6.2, 6.3, 7.2, 14.5 |
| W | `2026-11-17-weapons-design.md` | 8, 19.1 |
| AR | `2026-11-17-armour-design.md` | 7.2, 17.1 rule 16 |
| NP list | `2026-11-24-naming-pass-name-list.md` | B.13 |
| OQR | `2026-12-09-open-questions-rulings-design.md` | rulings 2 and 15 |
| RM, RMR, M2 | `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/README.md`, `docs/roadmap/m2-full-run.md` | M1-19, M1-20; owner notes; M2-04 |

## Global Constraints

- **Analyzers DUN001-DUN012 and warnings are errors** in `src/Core`: no `float`/`double`/`decimal`, no `System.Random`, no `Dictionary` or `HashSet`, no `GetHashCode`, ordinal string compares and sorts only, `checked` arithmetic, `IntMath.FloorDiv` for signed division, no `#pragma`. Every public member has an XML doc comment.
- **Versions:** `RulesVersion.Current` becomes 35 in Task 2 and is not raised again in this PR. The save version stays 24.
- **Exact values.** Pools: `pool.second_wind` rest 1/1/1; `pool.surge` camp 1/1/1; `pool.techniques` rest 2/2/2. Chassis: Str +3, Dex -1, Con +2, Int 0, Wis +1, Pre +1; `sturdy`; Fortitude; starting training heavy with shields; ceiling heavy, shields allowed; simple and martial `all`; 2 skills of Athletics, Intimidation, Medicine, Perception, Lore; defaults Athletics, Medicine, Bar the Way, Drive Through, Weaponmaster. Bar the Way is keyed to `leaveZone` only.
- **Content ids** are `[a-z0-9_.:-]`. String keys are `<id>.name`.
- **Generated files are never edited by hand:** `src/Core/Content/ContentHashes.g.cs` (content-hashes), `src/Core/Random/StreamHandles.g.cs` (stream-handles), `content/naming/*.json` (name-list).
- **Never touch `dungeon-ttrpg/addons/godot_ai`.** It holds the user's uncommitted changes. Stage explicit paths only; never `git add -A`, `git add .` or `git commit -a`; never stash or restore.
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

Run the generators **before** the tests whenever content changed. Tests that already exist guard the shipped files: `RepositoryContentTests` runs every registered check on `content/` and matches the code's checks with `checks.json`; `ContentHashTests` fails on a stale `ContentHashes.g.cs`; `NameListExporterTests.Committed_files_match_the_appendix` fails on a stale name list.

## Review Focus

Five ways this PR could be wrong while the ordinary record tests still pass. Each has its own test, in the task that owns it.

| # | Failure | Test | Task |
|---|---|---|---|
| 1 | A content pool gives charges to a monster or a classless unit, or throws for a unit above level 3 | `PoolRecordTests.A_content_pool_holds_nothing_for_a_unit_without_a_class_at_any_level` (levels 0, 1, 12) | 2 |
| 2 | `RulesContext`'s copy constructor forgets a new table, so the class vanishes in every context made by a `With...` method | `OptionRecordTests.A_copied_context_keeps_the_options`, `StanceRecordTests.A_copied_context_keeps_the_stances`; `ClassRecordTests.A_copied_context_keeps_the_class_tables` | 3; 4 |
| 3 | `react.opportunity` loads but does not attack, or attacks for a unit that does not hold it | `OpportunityAttackTests.The_shipped_opportunity_attack_fires_for_its_holder_only` | 4 |
| 4 | A class check omits a file from `Reads`, so its cached pass outlives an edit of that file | `ClassCheckTests.Fails`, which asserts that every file a failing fixture edits is in the check's `Reads`; `Each_check_declares_the_files_it_reads` pins the lists | 5 |
| 5 | The same for the older naming checks, which until now had no names from `strings/en.json` | `ClassNameTests.Fails`, the same assertion over `strings/en.json` edits; `The_naming_checks_read_the_strings_file` pins the lists | 6 |

## D-02: the SRD 5.2.1 class check (done 2026-12-24)

This section is the record that M1-19's fourth Done-when box asks for. The lead posts it on issue #22 as well.

Checked before any class record was written (roadmap D-02; open questions ruling 15). Source: the SRD 5.2.1 PDF (CC-BY-4.0), `https://media.dndbeyond.com/compendium-images/srd/5.2/SRD_CC_v5.2.1.pdf`, read 2026-12-24. The crit half was done for M1-09 (2026-11-27, issue #12).

| Project | SRD 5.2.1 (paraphrased) | Verdict |
|---|---|---|
| **Patch Up** (VG 7.2; AB 6.6; DH 8, 12.1) | Fighter level 1, Second Wind, p. 48 (uses, p. 47): a Bonus Action heals 1d10 + Fighter level; 2 uses, 3 from level 4, 4 from level 10; one use back on a Short Rest, all on a Long Rest | **Adapted, documented** (DH-10). Same level and action cost. Heals Recovery instead of a roll; pool 1, then 2 from level 6; the whole pool refills at a rest. Tactical Mind and Tactical Shift are not used. Renamed (naming pass 5.1.9) |
| **Onslaught** (VG 7.3; AB 6.4, 6.6) | Fighter level 2, Action Surge, p. 48: one more action on your own turn, except the Magic action; 1 use per Short or Long Rest; 2 from level 17, one per turn | **Adapted, documented** (VG-6; AB 6.2). Level 1, not 2; a `camp` pool, not a rest one; 2 from level 5; one per turn through the camp-spend rule. The Magic-action exception is **deliberately not taken** (adaptation 1 below). Renamed (naming pass 5.1.10) |
| **Extra Attack** (AB 7.2; CL 7.4; VG 5.5) | Fighter level 5, Extra Attack, p. 48: two attacks per Attack action on your own turn. Multiclassing, p. 25: it does not stack. Attack [Action], p. 177: movement may come between the attacks | **Match.** Name kept (allowlisted, naming pass 4.5 N5d). Level 5, so M1 has no record of it (carried to M2-04) |
| **Shove** (AB 7.2; ST 6; VG 7.1; `act.shove`, `act.shove_prone`, built in M1-14a) | Rules Glossary, Unarmed Strike, Shove, p. 190: replaces an attack; a target within 5 feet and at most one size larger saves with Strength or Dexterity against 8 + Strength + Proficiency Bonus, or is pushed 5 feet or knocked Prone | Cost, reach, size limit and outcome **match**; the contest is **adapted and settled**: Athletics against 10 + the target's Fortitude (ST 6; AB 7.2) (adaptation 2 below). The outcome is chosen before the roll, as two records. Name kept (allowlisted). No shipped record changes |
| **Opportunity attack** (W 8; `react.opportunity`, new in M1-19a). Not one of D-02's four: checked because the designs' headers ask for a check before any SRD-shaped record | Combat, p. 15, and Rules Glossary, p. 185: when a creature you can see leaves your reach by its own movement, a Reaction makes one melee attack with a weapon or an Unarmed Strike, right before it leaves. The Disengage action prevents it, and so does being moved without using your own movement or actions | Trigger, timing, cost and Disengage **match**. **Adapted, documented** (W 8): a Hidden mover and a step of fleeing fear do not provoke (M1-16d owner answers 12 and 16); the attack is picked in a fixed order that adds the haft strike, shield bash and improvised attack (owner answers 9 and Q6 (b)); a policy decides whether to react. Name kept (allowlisted) |

**The two adaptations, ruled 2026-12-24** (taken by the lead under the owner's delegation; the owner is told in the PR):

1. **Onslaught gives an extra action of any kind** (VG 7.3). The SRD bars the Magic action from its version. Here the one-camp-spend rule does the limiting: scrolls, wands and slot spells are camp spends and so are already barred on an Onslaught turn. An at-will cantrip on the extra action is allowed. This has no effect in M1, where a Vanguard has no spells; CL 7.7's dip guards are the place to revisit it (M4).
2. **A Shove succeeds more often than the SRD's.** At equal numbers (Strength +3, proficiency +2, target save +0) the SRD's form succeeds 60% of the time; ours succeeds 80% for a user trained in Athletics and 70% for one who is not: about 20 and 10 percentage points more. The same contest form governs grapple, slip past and Frighten. It is kept; M1-22 sets monster Fortitude knowing the gap.

Also confirmed: a Shove does not count for the off-hand trigger (M1-16c-2 owner answer 2; SRD Light, p. 89).

No design text reproduces SRD wording. The mechanisms are adapted from the SRD, so `CREDITS.md` names them beside the SRD 5.2.1 statement: the Shove now (Task 1), Patch Up and Onslaught when their ability records ship (M1-20).

Not covered: the other universal actions (Dash, Disengage, Dodge, grapple, Hide, Search), whose records shipped in M1-14a (carried to M1-19b, before a hero is granted them), and the nine M2 shapes in CL's header.

## Plan calls

1. **Starting training has its own fields** (owner question OQ1, answer (b), taken by delegation): `armourTraining` and `shields` beside `armourTrainingCeiling` and `shieldTraining`. A start above its ceiling is a load refusal, which is AR 17.1 rule 16's class-data half.
2. **Content pools have a maximum of 0 for every unit in 19a.** No unit names a class, and a pool belongs to the classes that list it. Nothing in `src/`, `dungeon-ttrpg/scripts` or `tests/` enumerates `RulesContext.Pools`, so the three extra rows change nothing. 19b replaces the 0 with a lookup of the unit's class. A fixture pool that repeats a content id is refused, as any repeat is.
3. **`pool.second_wind` and `pool.surge`** are the design's `secondWind` and `surge` in the content id form. Ids are not renamed by the naming pass and are never displayed.
4. **No `counts.json`.** VG 13.1's `perTargetRoundCount` already exists as engine state (`RoundKeys.Topple`). The record arrives with `sharesToppleCount` (M1-21).
5. **`turnAllowance` is a pool kind with no record yet.** M1-21 ships the first. `subLimit` is not a kind until something needs it.
6. **Stances have their own trigger enum, `StanceTrigger { LeaveZone, SetHit }`.** `ReactionTrigger` has no `SetHit`: the Receive verb is a verb policy, not a reaction record. **The shipped Bar the Way is keyed to `leaveZone` only.** `setHit` and `slipPast` each need the Redoubt clause or a `triggerMenu` trigger (VG 7.4, 7.11, 8.2), all M2. `setHit` parses, but no M1 record lists it; `slipPast` is refused until M2.
7. **Class effect kinds are one closed list with a forbidden part** (`ClassEffectKinds`). An unknown kind is a load refusal. A forbidden one loads, so `ForbiddenClassGrant` is what catches it. CL 6.3's condition budget has no id: no class field names a condition.
8. **`creationPicks` is a typed object** (`skills`, `stance`), not a list of `{kind, count, options, default}`. M1 has two pick kinds, each with one shape; `skillList`, `skillCount` and `stances` already state the options.
9. **`weaponTraining` accepts `all` and `none`.** Any other text is refused with a message naming M2. CL 12.1's filter expressions, and the family id lists they resolve to, wait for a class that needs them.
10. **Fields that nothing in M1-19 reads are unknown properties, which the strict reader refuses:** `rankSchedule` (M2-04), `hewUseCap` (M1-20), `level1MechanicIds`, `leans`, `offerLanes`, `offerExcludes`, `triggerMenu`, `signatureEvents`, `signatureVerb`, `seedTarget`, `companionMainAbility`, `scalesBy` and `rankOverride` (M2).
11. **Ladder options are ids of records that M1-21 ships** (`talent.vanguard.*`, `subclass.vanguard.weaponmaster`). Only their strings exist now. They are not named records, because M1-21's real records would then clash with them under `V24.R1ExactEquality`; `ClassNames` reads them instead.
12. **The code namespace is `Dungeon.Core.ClassModel`** in the folder `src/Core/Classes/`, as `AbilityModel` is for `Abilities/`: 19b needs a type called `Classes`.
13. **`MissingRestDefensiveTool` checks the declared feature:** exactly one tag, a pool that refills at a rest, a self `heal.recovery`. DH 21.2's other arm, an approved list of defensive kinds, belongs to the M2 classes. The permille half needs the ability record and goes to M1-20.
14. **`ClassGatedContent` reads item `tags`.** That is the only place a loadable record can name a class id today: family tags are closed lists, and a property that grants an unknown ability is already a load refusal. It compares tags with the ids of the loaded records, not with a prefix. No item has a tag today, so the check guards later content.
15. **`ClassPools` (AB 6.3, 14.5) is built** although the Done-when box does not name it: it is a few lines beside `CapOfEight`.
16. **`NameCollision` is `V7.NameRegistry` plus `content.CL10.ClassNames`.** CL 12.2 (change SV-20) gives the rule to `V7.NameRegistry`, but that check compares no names. `ClassNames` makes CL 10's comparison, ignoring case. CL 10's head-word rule only warns, which a build check cannot do.
17. **Patch Up, Onslaught and Bar the Way get name-list rows**, by the method of open questions ruling 2: until now they existed only as rename outcomes. They go last in B.13; the rows of later sections keep their ids, which count per document.
18. **No `srd` flags on ability records.** VG's and CL's headers ask for a source only on records that are flagged, and no ability record is. D-02 is recorded here, in VG 18.1 and in the roadmap README.
19. **`react.opportunity` ships now and no unit holds it.** 19b grants it from the class record; M1-22 gives it to monsters.
20. **`subject` is on class features only, and `trigger` on nothing.** CL 12.1 asks for both on every feature. An option's and a stance's subject, and every trigger, arrive with the ability records (M1-20), which carry cost and target. Momentum's subject is `self`; its target half (VG 7.13) is M1-20's.
21. **A subclass is chosen at level 3 and only there** (settled: CL 7.3, AB 10.1); any other ladder row is a load refusal. With the creation row fixed at level 1, level 2 is a talent.
22. **An option rank's `minClassLevel` has no upper bound**, so a rank II may be written before `ClassLevels.Built` reaches its level.
23. **Every class has at least one stance**, because `creationPicks.stance` is required. The first M2 class without one makes it optional (carried).
24. **No test pins that class-layer names are final.** The lead cut the finality clause from `ClassNames`; `NameListExporterTests` still counts the three new rows.
25. **Refusal tests check the problem text**, not only the field, so a row cannot pass because of another rule at the same field. Rows with an empty text are refused by the shared JSON readers. The `onHit` half of the grant rule has no fixture of its own: every shipped `onHit` ability is an `ability.item.*` record.
26. **Not tested, by choice:** a class whose `pools`, `grants` or `features` list is empty. It loads. `ClassPools` fails empty pools and `MissingRestDefensiveTool` fails empty features; nothing fails empty grants until M1-20 checks the at-wills (carried).

## Carries out

**To M1-19b:** a unit's class id; `FromContent`'s 0 replaced by `ClassDefinition.Pools` and `PoolRecord.MaxAt` (0 for a unit whose class does not list the pool: `A_unit_without_the_class_has_no_Patch_Up`; `MaxAt` throws past level 3); grants by level; `armourTraining`, `shields` and `weaponTraining` replace the seam defaults; creation and its preview; an unknown class id throws `InvalidOperationException` from a `Classes.Of(rules, unit)` query, with no load check (house rule: rules-aware checks are queries); the SRD 5.2.1 check of the other universal actions before the grant makes them playable (Dash p. 180, Disengage and Dodge p. 181, Grappling p. 182, Unarmed Strike p. 190; Hide and Search are in the same glossary).

**To M1-19c:** the V21 checks need a pure `Kits.Problems(rules, class, kit, abilities)` that returns every refusal. `Kits.Issue` throws on a non-empty list; the checks call `Problems` and never `Issue`. The checks wrap `RulesContext.Create` and report a `ContentLoadException` as one failure at the kit. Their `Reads` name every file `RulesContext.Create` reads, plus `classes/classes.json` and `classes/kits.json`, with a test. `KitAcFloor` runs after `KitSetLegal` and `KitTrained` and is skipped when either fails. Being Strained does not lower AC, so chain mail gives 16 in every arrangement of the ability array.

**To M1-20:** the ability records of Patch Up, Onslaught and the Techniques; DH 21.2's permille half (at most 1000 for Patch Up); rank and feature texts, and Bar the Way's; `hewUseCap`; ability levels for `AreaCapByLevel`; Patch Up and Onslaught in `CREDITS.md`; an ability record that shows a feature's name uses the feature's string, because a second `ability.*.name` string with the same text fails `ClassNames`; Bar the Way's stop on `leaveZone` only; the Empower line records (VG 9.1, 13.1); `subject` on options and stances and `trigger` on every feature (CL 12.1); AB 14.5's "fewer than two at-wills, or none that deals damage" for the class; the class-only ability ids in `ClassGatedContent`.

**To M1-21:** the talent and subclass records under the ladder's ids, checked in `ClassesKind.Resolve`; the turn-allowance pools; the `perTargetRoundCount` record kind with `sharesToppleCount` (plan call 4).

**To M1-22:** the Shove's odds when setting monster Fortitude; `react.opportunity` for monsters. This step and every later one that ships encounter, loot or dungeon records: a requirement or gate field is added, with its file, to `ClassGatedContentCheck` and its `Reads`.

**To M1-37:** rearranging the ability array at creation (OQ5: not in M1).

**To M2-04:** Extra Attack (level 5) with `Turns.AttacksPerAction`, the Binding Parry re-pick (M1-16e-2 call 20) and the second Loading weapon (M1-16b-2 call 12); by-level lists past level 3; `rankSchedule`; the pools that offers create, in `CapOfEight` (AB 14.5, CL-2); Extra Attack in `CREDITS.md`; `setHit` and `slipPast` on `stance.bar_the_way` with the Redoubt clause (VG 7.4, 8.2) and its triggers; an optional `creationPicks.stance` for a class with no stance; the class fields of plan calls 9 and 10, each with the step that first reads it. M2-04 is the first M2 step to extend the class record, and it already delivers the Redoubt's Retort Strike.

**To M2-04 as well, unless an earlier step writes a class `weaponAttack` ability:** lifting `AbilityRules.CheckWeaponAttack` rules 4-6 (M1-16b-2 call 6).

## File map

| File | Holds | Task |
|---|---|---|
| `content/classes/pools.json`, `src/Core/Classes/PoolRecord.cs` | `ClassLevels`, `PoolKind`, `PoolRecord`, `PoolsKind` | 2 |
| `src/Core/Classes/ClassEffectKinds.cs` | the closed effect-kind lists; `ClassJson`, the shared readers | 3 |
| `content/classes/options.json`, `src/Core/Classes/OptionDefinition.cs` | `RankCategory`, `OptionTag`, `OptionRank`, `OptionDefinition`, `OptionsKind` | 3 |
| `content/classes/stances.json`, `src/Core/Classes/StanceDefinition.cs` | `StanceTrigger`, `StanceDefinition`, `StancesKind` | 3 |
| `content/classes/classes.json`, `src/Core/Classes/ClassDefinition.cs`, `src/Core/Classes/ClassesKind.cs` | the class record; its reader | 4 |
| `src/Core/Validation/Checks/ClassChecks.cs` | the six checks | 5, 6 |
| `tests/Core.Tests/ClassRecordKit.cs` | content edits for the tests | 2 |
| `tests/Core.Tests/{PoolRecord,OptionRecord,StanceRecord,ClassRecord,ClassCheck,ClassName}Tests.cs` | the tests | 2-6 |

---

### Task 1: The D-02 record

**Files:**
- Modify: `docs/superpowers/specs/2026-11-18-vanguard-class-design.md` (header :102-111; 7.3; new 18.1 before `## 19.`), `docs/superpowers/specs/2026-11-17-weapons-design.md` (19.1), `docs/superpowers/specs/2026-11-17-classes-concepts-design.md` (header :62-69), `docs/superpowers/specs/2026-11-17-death-healing-design.md` (header :45-55), `CREDITS.md`
- Test: `tests/Core.Tests/CreditsTests.cs`

**Interfaces:** Consumes: the D-02 section above. Produces: nothing in code.

This task comes first because the box says "before any class record is written".

- [ ] **Step 1: Write the failing test.** Add to `CreditsTests`, and in `The_credits_name_the_Healing_Potion` change the expected text to `"properties, the Healing Potion (Potion of Healing), and"`:

```csharp
    // D-02 (M1-19a): the Shove adapts the Shove option of the Unarmed Strike (SRD 5.2.1, Rules Glossary, p. 190). Patch Up
    // and Onslaught join the sentence with their ability records (M1-20).
    [Fact]
    public void The_credits_name_the_Shove()
    {
        Assert.Contains(
            "(Potion of Healing), and the Shove (Unarmed Strike) are adapted from SRD 5.2.1.",
            Collapse(Credits()),
            StringComparison.Ordinal);
    }
```

- [ ] **Step 2: See it fail.** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~CreditsTests"`: two failures, both `Assert.Contains() Failure: Sub-string not found`.
- [ ] **Step 3: Edit `CREDITS.md`.** `properties, and the Healing Potion (Potion of Healing) are adapted` becomes `properties, the Healing Potion (Potion of Healing), and the Shove (Unarmed Strike) are adapted`.
- [ ] **Step 4: Write the record into the specs.**
  - VG: a new `### 18.1 SRD 5.2.1 check (2026-12-24)` at the end of section 18, holding the D-02 section above: source line, table, the two adaptations, what is not covered. After the header's "SRD check" paragraph add: `**(M1-19, SRD check 2026-12-24)** Done for Patch Up, Onslaught, Extra Attack and Shove: see 18.1. The weapon verbs were checked in M1-16a (weapons design 19.1).` In 7.3, after the "Base option" bullet, add: `**(M1-19, SRD check 2026-12-24)** Unlike the SRD's Action Surge, no kind of action is barred: see 18.1, adaptation 1.`
  - W: at the end of 19.1 add: `**(M1-19a, SRD check 2026-12-24)** The opportunity attack (8) is checked: Vanguard design 18.1.`
  - CL, after its paragraph: `**(M1-19, SRD check 2026-12-24)** Second Wind, Action Surge and Extra Attack are checked: Vanguard design 18.1. The other nine shapes are checked by the M2 step that writes their record.`
  - DH, after its paragraph: `**(M1-19, SRD check 2026-12-24)** Second Wind is checked: Vanguard design 18.1. The adaptation stands (DH-10).`
- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **8,484**. No generated file moves.
- [ ] **Step 6: Commit** the six files: `M1-19a: D-02, the SRD 5.2.1 check of the class wording`.

---

### Task 2: Pool records and the pool table

**Files:**
- Create: `content/classes/pools.json`, `src/Core/Classes/PoolRecord.cs`
- Modify: `src/Core/Content/ContentKind.cs` (`ContentKinds.All`, after `AbilitiesKind`), `src/Core/Effects/RulesContext.cs` (`Create`, `SortedPools`), `src/Core/Combat/Pools.cs` (doc of `PoolDefinition`), `src/Core/Run/Versions.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`
- Test: create `tests/Core.Tests/ClassRecordKit.cs`, `tests/Core.Tests/PoolRecordTests.cs`; modify `tests/Core.Tests/RunConfigTests.cs:195`

**Interfaces:**
- Consumes: `ContentKind`, `ContentRecord`, the `ContentJson` helpers, `ItemsKind.PrefixedId`, `RefillTag`, `PoolDefinition(string Id, RefillTag Refill, NumberBase Max)`.
- Produces (namespace `Dungeon.Core.ClassModel`):

```csharp
public static class ClassLevels
{
    public const int Built = 3;
    internal static ImmutableArray<int> ByLevel(ContentFile file, string at, ByLevelDto? dto);
}
internal sealed class ByLevelDto { public int[]? ByLevel { get; set; } }          // {"byLevel": [..]}
public enum PoolKind { Named, TurnAllowance }
public sealed record PoolRecord(string File, string Id, PoolKind Kind, RefillTag Refill, ImmutableArray<int> MaxByLevel) : ContentRecord(File, Id)
{
    public int MaxAt(int classLevel);                                             // canonical fields: Id, Kind, Refill, MaxByLevel
}
public sealed class PoolsKind : ContentKind { public const string File = "classes/pools.json"; }   // ArrayName "pools", IdsAreContentIds true
```

- [ ] **Step 1: Write the failing tests.** `tests/Core.Tests/ClassRecordKit.cs`:

```csharp
using Dungeon.Core.Content;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>Edits of the repository's <c>content/classes/</c> files for the class record tests (M1-19a).</summary>
internal static class ClassRecordKit
{
    /// <summary>An edit of <paramref name="file"/> replacing the one occurrence of <paramref name="from"/>.</summary>
    public static (string File, Func<string, string> Edit) Swap(string file, string from, string to) =>
        (file, text =>
        {
            int at = text.IndexOf(from, StringComparison.Ordinal);
            Assert.True(at >= 0, $"{file} does not hold {from}");
            Assert.True(text.IndexOf(from, at + 1, StringComparison.Ordinal) < 0, $"{file} holds {from} more than once");
            return text[..at] + to + text[(at + from.Length)..];
        });

    /// <summary>An edit of <paramref name="file"/> adding <paramref name="records"/> (JSON objects) after its last record.</summary>
    public static (string File, Func<string, string> Edit) Append(string file, params string[] records) =>
        (file, text =>
        {
            int at = text.LastIndexOf(']');
            return text[..at].TrimEnd() + ",\n" + string.Join(",\n", records) + "\n" + text[at..];
        });

    /// <summary>Loading the edited repository is refused at <paramref name="field"/> of <paramref name="file"/>; returns the problem's text.</summary>
    public static string Refused(string file, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(ItemFixtures.EditedRepository(edits)));
        Assert.Equal((file, field), (ex.File, ex.Field));
        return ex.Message;
    }

    /// <summary>
    /// As <see cref="Refused"/>, and the problem contains <paramref name="says"/>, so another rule at the same field does not
    /// satisfy the row. An empty <paramref name="says"/> is for the shared JSON readers (a missing or unknown property or token).
    /// </summary>
    public static void RefusedSaying(string file, string field, string says, params (string File, Func<string, string> Edit)[] edits) =>
        Assert.Contains(says, Refused(file, field, edits), StringComparison.Ordinal);
}
```

`tests/Core.Tests/PoolRecordTests.cs`:

```csharp
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 2: the class pool records (<c>classes/pools.json</c>; AB 6.2, VG 7.8, 7.9) and the pool table they feed.</summary>
public class PoolRecordTests
{
    private const string File = PoolsKind.File;
    private const string Allowance =
        "  {\"id\": \"pool.test\", \"kind\": \"turnAllowance\", \"refill\": \"turn\", \"max\": {\"byLevel\": [1, 1, 1]}}";

    [Fact]
    public void The_three_Vanguard_pools_load_with_their_refill_tags_and_maximums()
    {
        var pools = ItemFixtures.Repository().All<PoolRecord>();

        Assert.Equal(["pool.second_wind", "pool.surge", "pool.techniques"], pools.Select(p => p.Id));
        Assert.Equal([RefillTag.Rest, RefillTag.Camp, RefillTag.Rest], pools.Select(p => p.Refill));
        Assert.All(pools, p => Assert.Equal(PoolKind.Named, p.Kind));
        Assert.Equal([1, 1, 1], pools[0].MaxByLevel.ToArray());
        Assert.Equal([1, 1, 1], pools[1].MaxByLevel.ToArray());
        Assert.Equal([2, 2, 2], pools[2].MaxByLevel.ToArray());
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 4)]
    public void A_pool_maximum_is_its_entry_for_the_class_level(int level, int max) =>
        Assert.Equal(max, new PoolRecord(File, "pool.test", PoolKind.Named, RefillTag.Rest, [2, 3, 4]).MaxAt(level));

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void A_level_the_record_does_not_cover_throws_naming_the_pool_and_the_level(int level)
    {
        var pool = new PoolRecord(File, "pool.test", PoolKind.Named, RefillTag.Rest, [2, 3, 4]);

        var ex = Assert.Throws<InvalidOperationException>(() => pool.MaxAt(level));
        Assert.Contains("\"pool.test\"", ex.Message, StringComparison.Ordinal);
        Assert.Contains($"class level {level}", ex.Message, StringComparison.Ordinal);
    }

    // --- The pool table ---

    [Fact]
    public void The_content_pools_join_the_fixture_pools_in_the_rules_table()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository(), pools: [new("pool.rest", RefillTag.Rest, _ => 2)]);

        Assert.Equal(["pool.rest", "pool.second_wind", "pool.surge", "pool.techniques"], rules.Pools.Select(p => p.Id));
        Assert.Equal(RefillTag.Camp, rules.Pool("pool.surge").Refill);
        var s = GameState.Create(GridMap.Parse("..."), [U(1, 0, 0)], 7);
        Assert.Equal(2, Pools.Max(rules, s, new UnitId(1), "pool.rest")); // a fixture pool keeps its own maximum
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(12)]
    public void A_content_pool_holds_nothing_for_a_unit_without_a_class_at_any_level(int level)
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());
        var s = GameState.Create(GridMap.Parse("..."), [U(1, 0, 0) with { Stats = Fixtures.Stats with { Level = level } }], 7);

        Assert.Equal(3, rules.Pools.Length);
        foreach (var pool in rules.Pools)
        {
            Assert.Equal(0, Pools.Max(rules, s, new UnitId(1), pool.Id));
            Assert.Equal(CommandError.NoUsesLeft, Pools.CheckSpend(rules, s, new UnitId(1), pool.Id, 1));
        }
    }

    [Fact]
    public void A_fixture_pool_repeating_a_content_id_is_refused()
    {
        var ex = Assert.Throws<ArgumentException>(
            () => RulesContext.Create(ItemFixtures.Repository(), pools: [new("pool.surge", RefillTag.Camp, _ => 1)]));
        Assert.Contains("\"pool.surge\" is registered twice", ex.Message, StringComparison.Ordinal);
    }

    // --- Turn allowances ---

    [Fact]
    public void A_turn_allowance_loads_with_the_turn_refill_and_a_maximum_of_one()
    {
        var pool = ItemFixtures.RepositoryWith(Append(File, Allowance)).Find<PoolRecord>("pool.test")!;

        Assert.Equal((PoolKind.TurnAllowance, RefillTag.Turn, 1), (pool.Kind, pool.Refill, pool.MaxAt(1)));
    }

    // --- The refusals ---

    [Fact]
    public void A_turn_allowance_with_another_refill_is_refused() =>
        RefusedSaying(File, "$.pools[3].refill", "and only one, has the refill", Append(File, Allowance.Replace("\"turn\"", "\"rest\"", StringComparison.Ordinal)));

    [Fact]
    public void A_turn_allowance_holding_two_is_refused() =>
        RefusedSaying(File, "$.pools[3].max.byLevel[2]", "holds exactly 1", Append(File, Allowance.Replace("[1, 1, 1]", "[1, 1, 2]", StringComparison.Ordinal)));

    [Theory]
    [InlineData("\"refill\": \"camp\"", "\"refill\": \"turn\"", "refill", "and only one, has the refill")]
    [InlineData("\"refill\": \"camp\"", "\"refill\": \"never\"", "refill", "\"never\" is not one of its tags")]
    [InlineData("\"refill\": \"camp\"", "\"refill\": \"dawn\"", "refill", "")]
    [InlineData("\"id\": \"pool.surge\", \"kind\": \"named\"", "\"id\": \"pool.surge\", \"kind\": \"subLimit\"", "kind", "")]
    [InlineData("\"pool.surge\"", "\"pool.Surge\"", "id", "is not a content id")]
    [InlineData("\"pool.surge\"", "\"surge\"", "id", "does not start with \"pool.\"")]
    [InlineData("\"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"camp\", \"max\": {\"byLevel\": [1, 1]}", "max.byLevel", "one for each level 1 to 3")]
    [InlineData("\"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"camp\", \"max\": {\"byLevel\": [1, 1, 1, 1]}", "max.byLevel", "one for each level 1 to 3")]
    [InlineData("\"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"camp\", \"max\": {\"byLevel\": [1, -1, 1]}", "max.byLevel[1]", "it is at least 0")]
    [InlineData("\"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"camp\"", "max", "")]
    public void Pool_record_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$.pools[1]." + field, says, Swap(File, from, to));

    [Fact]
    public void Every_field_of_a_pool_record_is_in_the_canonical_bytes()
    {
        var pool = new PoolRecord(File, "pool.test", PoolKind.Named, RefillTag.Rest, [1, 1, 1]);
        PoolRecord[] others =
        [
            pool with { Id = "pool.other" }, pool with { Kind = PoolKind.TurnAllowance },
            pool with { Refill = RefillTag.Camp }, pool with { MaxByLevel = [1, 1, 2] },
        ];
        Assert.All(others, o => Assert.NotEqual(Canonical.Digest.Of(pool), Canonical.Digest.Of(o)));
    }

    [Fact]
    public void The_pools_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is PoolsKind);
        Assert.Equal(("classes/pools.json", "pools"), (kind.FileName, kind.ArrayName));
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
    }
}
```

In `RunConfigTests`, rename `Gen_version_is_one_and_rules_version_is_thirty_four` to `..._thirty_five`, expect 35, and replace its comment with `// M1-19a: class, option, stance and pool records; react.opportunity.`

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: `error CS0234`/`CS0246`, `ClassModel` and `PoolsKind` do not exist.
- [ ] **Step 3: Write `content/classes/pools.json`:**

```json
{"pools": [
  {"id": "pool.second_wind", "kind": "named", "refill": "rest", "max": {"byLevel": [1, 1, 1]}},
  {"id": "pool.surge", "kind": "named", "refill": "camp", "max": {"byLevel": [1, 1, 1]}},
  {"id": "pool.techniques", "kind": "named", "refill": "rest", "max": {"byLevel": [2, 2, 2]}}
]}
```

- [ ] **Step 4: Write `PoolRecord.cs`** to the signatures above. Refusals (`ContentLoadException`), each at the field the tests name:

| Field | Problem text |
|---|---|
| `refill`, for `never` | `a class pool refills; "never" is not one of its tags.` |
| `refill`, when exactly one of "kind is turnAllowance" and "refill is turn" holds | `a turnAllowance, and only one, has the refill "turn" (VG 7.9).` |
| `max.byLevel[i]`, a turnAllowance other than 1 | `a turnAllowance holds exactly 1 (VG 7.9).` |
| `max.byLevel`, wrong length | `the list has {n} entries; it has one for each level 1 to 3.` |
| `max.byLevel[i]`, negative | `the value is {n}; it is at least 0.` |

`MaxAt` never clamps: outside 1 to the list's length it throws `InvalidOperationException`, `Pool "{Id}" has no maximum for class level {n}; its record covers 1 to {length}.`

- [ ] **Step 5: Wire it.** Register `new PoolsKind()` after `new AbilitiesKind()`. In `RulesContext`:

```csharp
    // A content pool belongs to the classes that list it (CL 12.1). No unit names a class until M1-19b, so its maximum is 0
    // for every unit: a use of it is refused NoUsesLeft, and nothing a classless unit does changes.
    private static PoolDefinition FromContent(PoolRecord record) => new(record.Id, record.Refill, _ => 0);

    private static ImmutableArray<PoolDefinition> SortedPools(ImmutableArray<PoolRecord> fromContent, ImmutableArray<PoolDefinition> pools)
    // body as today, over fromContent.Select(FromContent).Concat(pools)
```

`Create` calls `SortedPools(content.All<PoolRecord>(), pools ?? ImmutableArray<PoolDefinition>.Empty)`. Correct the two doc comments that say the pool records are still to arrive: `Create`'s and `PoolDefinition`'s.

- [ ] **Step 6: Raise the rules version** to 35. The history line in `Versions.cs` starts: `Version 35 (M1-19a): class, option, stance and pool records and the opportunity-attack record <c>react.opportunity</c>; the pool table reads the content's pool records, which hold 0 for every unit until M1-19b gives a unit its class. No unit's play changes.` The Version 34 text follows it unchanged.
- [ ] **Step 7: Run the verification set.** Expected Core.Tests: **8,509**. `ContentHashes.g.cs` moves.
- [ ] **Step 8: Commit** the files above: `M1-19a: class pool records in the pool table; rules version 35`.

---

### Task 3: Option and stance records

**Files:**
- Create: `content/classes/options.json`, `content/classes/stances.json`, `src/Core/Classes/ClassEffectKinds.cs`, `src/Core/Classes/OptionDefinition.cs`, `src/Core/Classes/StanceDefinition.cs`
- Modify: `content/strings/en.json`, `src/Core/Content/ContentKind.cs`, `src/Core/Effects/RulesContext.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`
- Test: create `tests/Core.Tests/OptionRecordTests.cs`, `tests/Core.Tests/StanceRecordTests.cs`

**Interfaces:**
- Consumes: Task 2's `PoolRecord`, `PoolKind`, `PoolsKind`, `ClassRecordKit`; `Wave`, `Waves.TryParse` (namespace `Dungeon.Core`), `StringEntry`, `StringField`.
- Produces:

```csharp
public static class ClassEffectKinds
{
    public static ImmutableArray<string> Forbidden { get; }     // CL 6.3, 16 ids, ordinal
    public static ImmutableArray<string> Allowed { get; }       // VG 7.13, 9 ids, ordinal
    public static bool IsForbidden(string kind);
    public static bool IsKnown(string kind);                    // in either list
    internal static ImmutableArray<string> Read(ContentFile file, string field, string?[]? items);   // known and distinct
}
internal static class ClassJson
{
    public static ImmutableArray<T> Distinct<T>(ContentFile file, string field, ImmutableArray<T> items);             // refuses at the later index
    public static ImmutableArray<string> Ids(ContentFile file, string field, string?[]? items, string prefix);        // required, distinct
    public static Wave Wave(ContentFile file, string field, string? s);
    public static void NeedString(ContentSet set, string file, string at, string key, StringField field);
}
public enum RankCategory { Core, Other, Signature, Art }
public enum OptionTag { Position, Control, Guard, Geometry, Accuracy, Tempo, Damage }
public sealed record OptionRank(int Rank, int MinClassLevel, ImmutableArray<string> EffectKinds) : ICanonical;
public sealed record OptionDefinition(string File, string Id, string Pool, RankCategory RankCategory, ImmutableArray<OptionTag> Tags, ImmutableArray<OptionRank> Ranks) : ContentRecord(File, Id)
{
    public int RankAt(int classLevel);                          // 0 below the first rank
}
public sealed class OptionsKind : ContentKind { public const string File = "classes/options.json"; }   // ArrayName "options", IdsAreContentIds true
public enum StanceTrigger { LeaveZone, SetHit }
public sealed record StanceDefinition(string File, string Id, Wave Wave, ImmutableArray<string> EffectKinds, ImmutableArray<StanceTrigger> KeyedTriggers) : ContentRecord(File, Id);
public sealed class StancesKind : ContentKind { public const string File = "classes/stances.json"; }   // ArrayName "stances", IdsAreContentIds true
// RulesContext
public OptionDefinition? FindOption(string id);
public StanceDefinition? FindStance(string id);
```

`Forbidden`: `ai.targeting`, `ally.action`, `campSpend.override`, `coin.grant`, `liftsDowned`, `loot.grant`, `movement.teleport`, `potion.value`, `rally.extra`, `reaction.second`, `refill.override`, `rest.generate`, `speed.change`, `stealth.party`, `supply.generate`, `unit.extra`.

`Allowed`: `action.extra`, `collision.enable`, `cost.free.momentum`, `damage.extraDice`, `forcedMovement.push`, `heal.recovery`, `momentum.load`, `movement.remainingZero`, `verb.empower`.

- [ ] **Step 1: Write the failing tests.** `tests/Core.Tests/OptionRecordTests.cs`:

```csharp
using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 3: the option records with ranks (<c>classes/options.json</c>; VG 6.5, 9.1, 13.1).</summary>
public class OptionRecordTests
{
    private const string File = OptionsKind.File;
    private const string HewRank = "{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"damage.extraDice\"]}";

    [Theory]
    [InlineData("option.vanguard.empower", "", "verb.empower")]
    [InlineData("option.vanguard.hew", "Damage", "damage.extraDice")]
    [InlineData("option.vanguard.press", "Position", "forcedMovement.push,collision.enable")]
    public void The_three_Techniques_load_at_rank_one(string id, string tags, string kinds)
    {
        var option = RulesContext.Create(ItemFixtures.Repository()).FindOption(id)!;

        Assert.Equal(("pool.techniques", RankCategory.Core), (option.Pool, option.RankCategory));
        Assert.Equal(tags, string.Join(',', option.Tags));
        var rank = Assert.Single(option.Ranks);
        Assert.Equal((1, 1, kinds), (rank.Rank, rank.MinClassLevel, string.Join(',', rank.EffectKinds)));
    }

    [Fact]
    public void There_are_three_options() => Assert.Equal(3, ItemFixtures.Repository().All<OptionDefinition>().Length);

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(7, 3)]
    [InlineData(10, 3)]
    public void The_current_rank_is_the_highest_the_level_has_reached(int level, int rank)
    {
        string[] kinds = ["verb.empower"];
        var signature = new OptionDefinition(
            File, "option.test", "pool.techniques", RankCategory.Signature, [], [new(1, 3, [.. kinds]), new(2, 5, [.. kinds]), new(3, 7, [.. kinds])]);
        Assert.Equal(rank, signature.RankAt(level));
    }

    [Fact]
    public void Rising_ranks_load()
    {
        var set = ItemFixtures.RepositoryWith(Swap(File, HewRank, HewRank + ", {\"rank\": 2, \"minClassLevel\": 5, \"effectKinds\": [\"damage.extraDice\"]}"));
        Assert.Equal(2, set.Find<OptionDefinition>("option.vanguard.hew")!.RankAt(5));
    }

    [Theory]
    [InlineData("\"rank\": 1", "\"rank\": 2", "ranks[0].rank", "ranks run 1, 2, 3 in order")]
    [InlineData("\"minClassLevel\": 1", "\"minClassLevel\": 0", "ranks[0].minClassLevel", "the rank before")]
    [InlineData("\"minClassLevel\": 1, ", "", "ranks[0].minClassLevel", "")]
    [InlineData("[\"damage.extraDice\"]", "[]", "ranks[0].effectKinds", "a rank names what it does")]
    [InlineData("[\"damage.extraDice\"]", "[\"damage.extraDie\"]", "ranks[0].effectKinds[0]", "unknown class effect kind")]
    [InlineData("[\"damage.extraDice\"]", "[\"damage.extraDice\", \"damage.extraDice\"]", "ranks[0].effectKinds[1]", "appears twice")]
    public void Rank_refusals(string from, string to, string field, string says)
    {
        Assert.Contains(from, HewRank, StringComparison.Ordinal);
        RefusedSaying(File, "$.options[1]." + field, says, Swap(File, HewRank, HewRank.Replace(from, to, StringComparison.Ordinal)));
    }

    [Fact]
    public void A_second_rank_at_the_first_ranks_level_is_refused() =>
        RefusedSaying(File, "$.options[1].ranks[1].minClassLevel", "the rank before", Swap(File, HewRank, HewRank + ", " + HewRank.Replace("\"rank\": 1", "\"rank\": 2", StringComparison.Ordinal)));

    [Theory]
    [InlineData("\"tags\": [\"damage\"]", "\"tags\": [\"damage\", \"damage\"]", "tags[1]", "appears twice")]
    [InlineData("\"tags\": [\"damage\"]", "\"tags\": [\"harm\"]", "tags[0]", "")]
    [InlineData("\"tags\": [\"damage\"]", "\"tags\": [\"damage\"], \"rankOverride\": true", "rankOverride", "")]
    [InlineData(HewRank, "", "ranks", "at least one rank")]
    [InlineData("\"option.vanguard.hew\"", "\"vanguard.hew\"", "id", "does not start with \"option.\"")]
    public void Option_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$.options[1]." + field, says, Swap(File, from, to));

    // Resolve's refusals, on an appended option that no class offers: the class file resolves first.
    [Theory]
    [InlineData("pool.unknown", "pool", "names no named pool")]
    [InlineData("pool.test", "pool", "names no named pool")] // a turn allowance
    [InlineData("pool.techniques", "id", "there is no name string")] // no option.test.name string
    public void Option_reference_refusals(string pool, string field, string says) =>
        RefusedSaying(
            File,
            "$.options[3]." + field,
            says,
            Append(PoolsKind.File, "  {\"id\": \"pool.test\", \"kind\": \"turnAllowance\", \"refill\": \"turn\", \"max\": {\"byLevel\": [1, 1, 1]}}"),
            Append(File, $"  {{\"id\": \"option.test\", \"pool\": \"{pool}\", \"rankCategory\": \"other\", \"tags\": [], \"ranks\": [{HewRank}]}}"));

    [Fact]
    public void Every_field_of_an_option_record_is_in_the_canonical_bytes()
    {
        var option = new OptionDefinition(File, "option.test", "pool.a", RankCategory.Core, [OptionTag.Damage], [new(1, 1, ["verb.empower"])]);
        OptionDefinition[] others =
        [
            option with { Id = "option.other" }, option with { Pool = "pool.b" }, option with { RankCategory = RankCategory.Art },
            option with { Tags = [] }, option with { Ranks = [new(2, 1, ["verb.empower"])] },
            option with { Ranks = [new(1, 2, ["verb.empower"])] }, option with { Ranks = [new(1, 1, ["damage.extraDice"])] },
        ];
        Assert.All(others, o => Assert.NotEqual(Digest.Of(option), Digest.Of(o)));
    }

    [Fact]
    public void The_effect_kind_lists_are_the_design_lists_sorted_and_disjoint()
    {
        foreach (var list in new[] { ClassEffectKinds.Allowed, ClassEffectKinds.Forbidden })
        {
            Assert.Equal(list.Order(StringComparer.Ordinal).Distinct(StringComparer.Ordinal), list);
        }

        // CL 6.3, one id per enumerated line.
        Assert.Equal<string>(
            [
                "ai.targeting", "ally.action", "campSpend.override", "coin.grant", "liftsDowned", "loot.grant", "movement.teleport", "potion.value",
                "rally.extra", "reaction.second", "refill.override", "rest.generate", "speed.change", "stealth.party", "supply.generate", "unit.extra",
            ],
            ClassEffectKinds.Forbidden);

        // VG 7.13.
        Assert.Equal<string>(
            [
                "action.extra", "collision.enable", "cost.free.momentum", "damage.extraDice", "forcedMovement.push", "heal.recovery", "momentum.load",
                "movement.remainingZero", "verb.empower",
            ],
            ClassEffectKinds.Allowed);
        Assert.Empty(ClassEffectKinds.Allowed.Intersect(ClassEffectKinds.Forbidden));
        Assert.True(ClassEffectKinds.IsKnown("movement.teleport") && ClassEffectKinds.IsForbidden("movement.teleport"));
        Assert.True(ClassEffectKinds.IsKnown("movement.remainingZero") && !ClassEffectKinds.IsForbidden("movement.remainingZero"));
        Assert.False(ClassEffectKinds.IsKnown("movement.fly"));
    }

    [Fact]
    public void The_options_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is OptionsKind);
        Assert.Equal(("classes/options.json", "options"), (kind.FileName, kind.ArrayName));
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
    }

    // The copying With... methods go through RulesContext's copy constructor, which lists its tables by hand.
    [Fact]
    public void A_copied_context_keeps_the_options() =>
        Assert.NotNull(RulesContext.Create(ItemFixtures.Repository()).WithAttacksPerAction(2).FindOption("option.vanguard.hew"));
}
```

`tests/Core.Tests/StanceRecordTests.cs`:

```csharp
using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 3: the stance records (<c>classes/stances.json</c>; VG 7.4, 7.13, 9.1 N10).</summary>
public class StanceRecordTests
{
    private const string File = StancesKind.File;

    // VG 7.4: setHit and slipPast each need the Redoubt clause or a triggerMenu trigger, which are M2.
    [Fact]
    public void Bar_the_Way_loads_keyed_to_leaving_its_zone()
    {
        Assert.Single(ItemFixtures.Repository().All<StanceDefinition>());
        var stance = RulesContext.Create(ItemFixtures.Repository()).FindStance("stance.bar_the_way")!;

        Assert.Equal(Wave.M1, stance.Wave);
        Assert.Equal(["movement.remainingZero"], stance.EffectKinds.ToArray());
        Assert.Equal([StanceTrigger.LeaveZone], stance.KeyedTriggers.ToArray());
    }

    [Theory]
    [InlineData("\"wave\": \"M1\"", "\"wave\": \"M9\"", "wave", "unknown wave")]
    [InlineData("[\"movement.remainingZero\"]", "[]", "effectKinds", "a stance names what it does")]
    [InlineData("[\"movement.remainingZero\"]", "[\"movement.stop\"]", "effectKinds[0]", "unknown class effect kind")]
    [InlineData("[\"leaveZone\"]", "[\"leaveZone\", \"slipPast\"]", "keyedTriggers[1]", "unknown StanceTrigger")] // M2 (VG 7.4)
    [InlineData("[\"leaveZone\"]", "[\"leaveZone\", \"leaveZone\"]", "keyedTriggers[1]", "appears twice")]
    [InlineData("\"stance.bar_the_way\"", "\"bar_the_way\"", "id", "does not start with \"stance.\"")]
    public void Stance_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$.stances[0]." + field, says, Swap(File, from, to));

    [Fact]
    public void A_stance_without_a_name_string_is_refused() =>
        RefusedSaying(
            File,
            "$.stances[1].id",
            "there is no name string",
            Append(File, "  {\"id\": \"stance.test\", \"wave\": \"M1\", \"effectKinds\": [\"movement.remainingZero\"], \"keyedTriggers\": []}"));

    [Fact]
    public void Every_field_of_a_stance_record_is_in_the_canonical_bytes()
    {
        var stance = new StanceDefinition(File, "stance.test", Wave.M1, ["movement.remainingZero"], [StanceTrigger.SetHit]);
        StanceDefinition[] others =
        [
            stance with { Id = "stance.other" }, stance with { Wave = Wave.M2 }, stance with { EffectKinds = [] }, stance with { KeyedTriggers = [] },
        ];
        Assert.All(others, o => Assert.NotEqual(Digest.Of(stance), Digest.Of(o)));
    }

    [Fact]
    public void The_stances_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is StancesKind);
        Assert.Equal(("classes/stances.json", "stances"), (kind.FileName, kind.ArrayName));
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
    }

    [Fact]
    public void A_copied_context_keeps_the_stances() =>
        Assert.NotNull(RulesContext.Create(ItemFixtures.Repository()).WithAttacksPerAction(2).FindStance("stance.bar_the_way"));
}
```

The reference and missing-string cases append a record of their own. From Task 4 the class file resolves before these files and would report an edited shipped id first.

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: `error CS0246`, `OptionsKind` and `StancesKind` do not exist.
- [ ] **Step 3: Write the content.** `content/classes/options.json`:

```json
{"options": [
  {"id": "option.vanguard.empower", "pool": "pool.techniques", "rankCategory": "core", "tags": [],
   "ranks": [{"rank": 1, "minClassLevel": 1, "effectKinds": ["verb.empower"]}]},
  {"id": "option.vanguard.hew", "pool": "pool.techniques", "rankCategory": "core", "tags": ["damage"],
   "ranks": [{"rank": 1, "minClassLevel": 1, "effectKinds": ["damage.extraDice"]}]},
  {"id": "option.vanguard.press", "pool": "pool.techniques", "rankCategory": "core", "tags": ["position"],
   "ranks": [{"rank": 1, "minClassLevel": 1, "effectKinds": ["forcedMovement.push", "collision.enable"]}]}
]}
```

`content/classes/stances.json`:

```json
{"stances": [
  {"id": "stance.bar_the_way", "wave": "M1", "effectKinds": ["movement.remainingZero"], "keyedTriggers": ["leaveZone"]}
]}
```

In `content/strings/en.json`, at their ordinal places among the record names (after `item.*`, and after `prop.*`):

```json
    {"key": "option.vanguard.empower.name", "text": "Empower", "field": "name"},
    {"key": "option.vanguard.hew.name", "text": "Hew", "field": "name"},
    {"key": "option.vanguard.press.name", "text": "Press", "field": "name"},
    {"key": "stance.bar_the_way.name", "text": "Bar the Way", "field": "name"},
```

- [ ] **Step 4: Write the three code files.** `Read` checks each file alone; `Resolve` checks what crosses files. Refusals:

| Where | Field | Problem text |
|---|---|---|
| option | `ranks`, empty | `an option has at least one rank.` |
| option | `ranks[i].rank` is not i + 1 | `the rank is {n}; ranks run 1, 2, 3 in order.` |
| option | `ranks[i].minClassLevel` is not above the rank before (0 before the first) | `the level is {n}; it is above {m}, the rank before.` |
| option | `ranks[i].effectKinds`, empty | `a rank names what it does.` |
| option, `Resolve` | `pool` is not a `Named` pool record | `"{id}" names no named pool of classes/pools.json.` |
| stance | `effectKinds`, empty | `a stance names what it does.` |
| both | an effect kind in neither list | `unknown class effect kind "{kind}".` |
| both | a repeated entry | `"{x}" appears twice.` |
| both, `Resolve` | `id`, no `<id>.name` string of field `name` | `there is no name string "{key}" in strings/en.json.` |

An option's `tags` and a stance's `keyedTriggers` are required and may be empty.

- [ ] **Step 5: Wire them.** `ContentKinds.All`: `OptionsKind`, `PoolsKind`, `StancesKind` in file-name order. `RulesContext`: fields `_options` and `_stances`, added in step to the private constructor, the **copy constructor**, `Empty` and `Create`; `FindOption` and `FindStance` through the existing `Find` helper. `Find` is a binary search, so pass the tables as `content.All<T>()`, which is ordinal by id.
- [ ] **Step 6: Run the verification set.** Expected Core.Tests: **8,550**. `ContentHashes.g.cs` moves.
- [ ] **Step 7: Commit** the files above: `M1-19a: option records with ranks, and the stance record`.

---

### Task 4: The class record and the opportunity attack

**Files:**
- Create: `content/classes/classes.json`, `src/Core/Classes/ClassDefinition.cs`, `src/Core/Classes/ClassesKind.cs`
- Modify: `content/abilities/abilities.json` (last record), `content/strings/en.json`, `src/Core/Content/ContentKind.cs`, `src/Core/Effects/RulesContext.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`
- Test: create `tests/Core.Tests/ClassRecordTests.cs`; modify `tests/Core.Tests/OpportunityAttackTests.cs`

**Interfaces:**
- Consumes: Tasks 2 and 3; `Ability`, `Abilities`, `HpTier`, `Save`, `Skill` (`Dungeon.Core.Stats`), `ArmourTraining` (`Dungeon.Core.Items`), `DamageType` (`Dungeon.Core.Damage`), `AbilityDefinition`, `CostKind`.
- Produces:

```csharp
public enum ShieldTraining { Never, Allowed }
public enum WeaponTrainingScope { None, All }
public enum ClassComplexity { Simple, Medium, Complex }
public enum LadderChoice { CreationPicks, Talent, Subclass }
public enum FeatureTag { RestDefensiveTool, ChassisOnly }
public enum FeatureSubject { Self, Target }
public sealed record ClassFeature(string Id, int Level, string? Pool, ImmutableArray<FeatureTag> Tags, ImmutableArray<string> EffectKinds, FeatureSubject? Subject, ImmutableArray<string> Options) : ICanonical;
public sealed record ClassGrant(int Level, ImmutableArray<string> Abilities) : ICanonical;
public sealed record CreationPicks(ImmutableArray<Skill> Skills, string Stance) : ICanonical;
public sealed record LadderRow(int Level, LadderChoice Choice, ImmutableArray<string> Options, string? Recommended) : ICanonical;
public sealed record ClassDefinition(
    string File, string Id, Wave Wave, ClassComplexity Complexity, Ability MainAbility, Abilities SuggestedArray, HpTier HpTier, Save TrainedSave,
    ArmourTraining ArmourTrainingCeiling, ShieldTraining ShieldTraining, ArmourTraining ArmourTraining, bool Shields,
    WeaponTrainingScope SimpleWeapons, WeaponTrainingScope MartialWeapons, ImmutableArray<Skill> SkillList, int SkillCount,
    ImmutableArray<string> Pools, ImmutableArray<string> Stances, CreationPicks CreationPicks, ImmutableArray<ClassGrant> Grants,
    ImmutableArray<ClassFeature> Features, ImmutableArray<LadderRow> Ladder, ImmutableArray<DamageType> FallbackDamageTypes) : ContentRecord(File, Id);
public sealed class ClassesKind : ContentKind { public const string File = "classes/classes.json"; }   // ArrayName "classes", IdsAreContentIds true
// RulesContext
public ClassDefinition? FindClass(string id);
```

- [ ] **Step 1: Write the failing tests.** `tests/Core.Tests/ClassRecordTests.cs`:

```csharp
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 4: the class record (<c>classes/classes.json</c>; CL 12.1, VG 7.1, 7.13, 7.14) and <c>react.opportunity</c>.</summary>
public class ClassRecordTests
{
    private const string File = ClassesKind.File;
    private const string C = "$.classes[0].";

    private static ClassDefinition Vanguard() => RulesContext.Create(ItemFixtures.Repository()).FindClass("class.vanguard")!;

    // --- The record ---

    [Fact]
    public void The_Vanguard_chassis_is_the_design_table()
    {
        Assert.Single(ItemFixtures.Repository().All<ClassDefinition>());
        var c = Vanguard();

        Assert.Equal((Wave.M1, ClassComplexity.Simple, Ability.Strength), (c.Wave, c.Complexity, c.MainAbility));
        Assert.Equal(new Abilities(3, -1, 2, 0, 1, 1), c.SuggestedArray);
        Assert.Equal((HpTier.Sturdy, Save.Fortitude), (c.HpTier, c.TrainedSave));
        Assert.Equal((WeaponTrainingScope.All, WeaponTrainingScope.All), (c.SimpleWeapons, c.MartialWeapons));
        Assert.Equal([Skill.Athletics, Skill.Intimidation, Skill.Medicine, Skill.Perception, Skill.Lore], c.SkillList.ToArray());
        Assert.Equal(2, c.SkillCount);
        Assert.Equal(["pool.second_wind", "pool.techniques", "pool.surge"], c.Pools.ToArray());
        Assert.Equal(["stance.bar_the_way"], c.Stances.ToArray());
        Assert.Equal([DamageType.Bludgeoning, DamageType.Slashing], c.FallbackDamageTypes.ToArray());
    }

    // OQ1 (b): what a hero starts with is its own pair of fields, beside what offers may raise it to.
    [Fact]
    public void The_Vanguard_starts_with_heavy_armour_and_shields()
    {
        var c = Vanguard();
        Assert.Equal((ArmourTraining.Heavy, true), (c.ArmourTraining, c.Shields));
        Assert.Equal((ArmourTraining.Heavy, ShieldTraining.Allowed), (c.ArmourTrainingCeiling, c.ShieldTraining));
    }

    [Fact]
    public void The_Vanguard_features_declare_their_pools_and_effects()
    {
        var features = Vanguard().Features;

        Assert.Equal(
            ["feature.vanguard.patch_up", "feature.vanguard.techniques", "feature.vanguard.onslaught", "feature.vanguard.momentum"],
            features.Select(f => f.Id));
        Assert.Equal(["pool.second_wind", "pool.techniques", "pool.surge", null], features.Select(f => f.Pool));
        Assert.All(features, f => Assert.Equal(1, f.Level));
        Assert.Equal([FeatureTag.RestDefensiveTool, FeatureTag.ChassisOnly], features[0].Tags.ToArray());
        Assert.Equal(["heal.recovery"], features[0].EffectKinds.ToArray());
        Assert.Equal(["option.vanguard.press", "option.vanguard.hew", "option.vanguard.empower"], features[1].Options.ToArray());
        Assert.Equal(["action.extra"], features[2].EffectKinds.ToArray());
        Assert.Equal(["momentum.load", "cost.free.momentum"], features[3].EffectKinds.ToArray());
        Assert.Equal([FeatureSubject.Self, null, FeatureSubject.Self, FeatureSubject.Self], features.Select(f => f.Subject));
    }

    [Fact]
    public void The_Vanguard_grants_every_universal_action_and_the_opportunity_attack()
    {
        var grant = Assert.Single(Vanguard().Grants);

        Assert.Equal(1, grant.Level);
        Assert.Equal(ItemFixtures.Repository().All<AbilityDefinition>().Select(a => a.Id).Where(id => id.StartsWith("act.", StringComparison.Ordinal)).Append("react.opportunity"), grant.Abilities);
        Assert.Equal(14, grant.Abilities.Length);
    }

    [Fact]
    public void The_defaults_are_the_design_defaults()
    {
        var c = Vanguard();
        Assert.Equal([Skill.Athletics, Skill.Medicine], c.CreationPicks.Skills.ToArray());
        Assert.Equal("stance.bar_the_way", c.CreationPicks.Stance);
        Assert.Equal([LadderChoice.CreationPicks, LadderChoice.Talent, LadderChoice.Subclass], c.Ladder.Select(r => r.Choice));
        Assert.Equal([null, "talent.vanguard.drive_through", "subclass.vanguard.weaponmaster"], c.Ladder.Select(r => r.Recommended));
        Assert.Equal(["talent.vanguard.drive_through", "talent.vanguard.pivot", "talent.vanguard.grim_resolve"], c.Ladder[1].Options.ToArray());
    }

    // The copying With... methods go through RulesContext's copy constructor, which lists its tables by hand.
    [Fact]
    public void A_copied_context_keeps_the_class_tables()
    {
        var copy = RulesContext.Create(ItemFixtures.Repository()).WithAttacksPerAction(2);

        Assert.NotNull(copy.FindClass("class.vanguard"));
        Assert.NotNull(copy.FindOption("option.vanguard.hew"));
        Assert.NotNull(copy.FindStance("stance.bar_the_way"));
        Assert.Equal(3, copy.Pools.Length);
        Assert.Null(RulesContext.Empty.FindClass("class.vanguard"));
    }

    // --- The opportunity attack ---

    [Fact]
    public void The_opportunity_attack_record_is_a_leave_zone_weapon_reaction()
    {
        var ability = ItemFixtures.Repository().Find<AbilityDefinition>("react.opportunity")!;

        Assert.Equal((AbilityKind.Reaction, CostKind.Reaction), (ability.Kind, ability.Cost.Kind));
        Assert.True(ability.WeaponAttack);
        Assert.Equal((ReactionTrigger.LeaveZone, 0, (ReactionMode?)ReactionMode.Always), (ability.Reaction!.Trigger, ability.Reaction.Bonus, ability.Reaction.Policy));
    }

    // --- The refusals ---

    [Theory]
    [InlineData("\"hpTier\": \"sturdy\"", "\"hpTier\": \"table\"", "hpTier", "table HP is a monster's")]
    [InlineData("\"strength\": 3", "\"strength\": 4", "suggestedArray", "creation spread")]
    [InlineData("\"strength\": 3, \"dexterity\": -1", "\"strength\": 3, \"dexterity\": 0", "suggestedArray", "creation spread")]
    [InlineData("\"armourTrainingCeiling\": \"heavy\"", "\"armourTrainingCeiling\": \"medium\"", "armourTraining", "above the ceiling")]
    [InlineData("\"shieldTraining\": \"allowed\"", "\"shieldTraining\": \"never\"", "shields", "never trains shields")]
    [InlineData("\"armourTraining\": \"heavy\", ", "", "armourTraining", "")]
    [InlineData("\"shields\": true", "\"shields\": null", "shields", "")]
    [InlineData("\"martial\": \"all\"", "\"martial\": \"family.rapier\"", "weaponTraining.martial", "(M2)")]
    [InlineData("\"skillCount\": 2", "\"skillCount\": 0", "skillCount", "1 to the list's 5")]
    [InlineData("\"skillCount\": 2", "\"skillCount\": 6", "skillCount", "1 to the list's 5")]
    [InlineData("\"skillCount\": 2", "\"skillCount\": 3", "creationPicks.skills", "the class picks 3")]
    [InlineData("[\"athletics\", \"medicine\"]", "[\"medicine\", \"athletics\"]", "creationPicks.skills[1]", "out of skill order")]
    [InlineData("[\"athletics\", \"medicine\"]", "[\"athletics\", \"stealth\"]", "creationPicks.skills[1]", "is not in the class's skillList")]
    [InlineData("\"stance\": \"stance.bar_the_way\"", "\"stance\": \"stance.other\"", "creationPicks.stance", "is not one of the class's stances")]
    [InlineData("\"stances\": [\"stance.bar_the_way\"]", "\"stances\": [\"stance.bar_the_way\", \"stance.other\"]", "stances[1]", "names no record of classes/stances.json")]
    [InlineData("\"pool.surge\"],", "\"pool.surge\", \"pool.other\"],", "pools[3]", "names no record of classes/pools.json")]
    [InlineData("\"pool.surge\"],", "\"pool.surge\", \"pool.surge\"],", "pools[3]", "appears twice")]
    [InlineData("\"skillCount\": 2", "\"skillCount\": 2, \"rankSchedule\": {}", "rankSchedule", "")]
    [InlineData("\"armourTrainingCeiling\": \"heavy\"", "\"armourTrainingCeiling\": \"light\"", "armourTraining", "above the ceiling")]
    [InlineData("\"skillList\": [\"athletics\", \"intimidation\", \"medicine\", \"perception\", \"lore\"]", "\"skillList\": []", "skillList", "the list is empty")]
    [InlineData("\"perception\", \"lore\"]", "\"perception\", \"lore\", \"lore\"]", "skillList[5]", "appears twice")]
    [InlineData("[\"bludgeoning\", \"slashing\"]", "[]", "fallbackDamageTypes", "the list is empty")]
    [InlineData("[\"bludgeoning\", \"slashing\"]", "[\"slashing\", \"slashing\"]", "fallbackDamageTypes[1]", "appears twice")]
    [InlineData("\"simple\": \"all\"", "\"simple\": \"some\"", "weaponTraining.simple", "(M2)")]
    [InlineData("\"pool.surge\"],", "\"pool.surge\", \"surge\"],", "pools[3]", "does not start with \"pool.\"")]
    public void Chassis_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    [Theory]
    [InlineData("\"act.attack\", \"act.dash\"", "\"act.dash\", \"act.attack\"", "grants[0].abilities[1]", "out of ordinal order")]
    [InlineData("\"react.opportunity\"]", "\"react.other\"]", "grants[0].abilities[13]", "names no record of abilities/abilities.json")]
    [InlineData("\"react.opportunity\"]", "\"react.opportunity\", \"react.opportunity\"]", "grants[0].abilities[14]", "appears twice")]
    [InlineData("\"act.attack\", ", "\"ability.item.raise\", \"act.attack\", ", "grants[0].abilities[0]", "a class grants neither")] // a shipped gear ability (cost bonus): only the gear rule can refuse it
    [InlineData("\"react.opportunity\"]}]", "\"react.opportunity\"]}, {\"level\": 1, \"abilities\": []}]", "grants[1].level", "rising level order")]
    [InlineData("{\"level\": 1, \"abilities\"", "{\"level\": 4, \"abilities\"", "grants[0].level", "the built levels are 1 to 3")]
    public void Grant_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    [Theory]
    [InlineData("\"effectKinds\": [\"heal.recovery\"], \"subject\": \"self\"", "\"effectKinds\": [\"heal.recovery\"]", "features[0].subject", "names its subject")]
    [InlineData("\"effectKinds\": [\"heal.recovery\"]", "\"effectKinds\": [\"heal.hp\"]", "features[0].effectKinds[0]", "unknown class effect kind")]
    [InlineData("\"tags\": [\"restDefensiveTool\", \"chassisOnly\"]", "\"tags\": [\"chassisOnly\", \"chassisOnly\"]", "features[0].tags[1]", "appears twice")]
    [InlineData("\"level\": 1, \"pool\": \"pool.second_wind\"", "\"level\": 4, \"pool\": \"pool.second_wind\"", "features[0].level", "the built levels are 1 to 3")]
    [InlineData("\"level\": 1, \"pool\": \"pool.second_wind\"", "\"level\": 1, \"pool\": \"pool.other\"", "features[0].pool", "is not one of the class's pools")]
    [InlineData("\"level\": 1, \"pool\": \"pool.techniques\",", "\"level\": 1,", "features[1].pool", "names the pool they spend")]
    [InlineData("\"level\": 1, \"pool\": \"pool.techniques\",", "\"level\": 1, \"pool\": \"pool.surge\",", "features[1].options[0]", "not the feature's pool")]
    [InlineData("\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.vanguard.cut\"]", "features[1].options[3]", "names no record of classes/options.json")]
    [InlineData("\"option.vanguard.empower\"]", "\"option.vanguard.empower\"], \"effectKinds\": [\"verb.empower\"]", "features[1].effectKinds", "and not both")]
    [InlineData("\"effectKinds\": [\"action.extra\"], ", "", "features[2].effectKinds", "and not both")]
    [InlineData("\"feature.vanguard.momentum\"", "\"feature.vanguard.patch_up\"", "features[3].id", "appears twice")]
    [InlineData("\"feature.vanguard.momentum\"", "\"feature.vanguard.impetus\"", "features[3].id", "there is no name string")] // no name string
    [InlineData("\"feature.vanguard.momentum\"", "\"vanguard.momentum\"", "features[3].id", "does not start with \"feature.\"")]
    [InlineData("\"option.vanguard.empower\"]", "\"option.vanguard.empower\"], \"effectKinds\": []", "features[1].effectKinds", "a feature names what it does")]
    public void Feature_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    [Theory]
    [InlineData("{\"level\": 1, \"choice\": \"creationPicks\"},", "", "ladder", "one for each level 1 to 3")]
    [InlineData("\"level\": 2, \"choice\": \"talent\"", "\"level\": 3, \"choice\": \"talent\"", "ladder[1].level", "row 1 is level 2")]
    [InlineData("{\"level\": 1, \"choice\": \"creationPicks\"}", "{\"level\": 1, \"choice\": \"talent\"}", "ladder[0].choice", "has the creation picks")]
    [InlineData("{\"level\": 1, \"choice\": \"creationPicks\"}", "{\"level\": 1, \"choice\": \"creationPicks\", \"options\": [\"talent.a\"]}", "ladder[0].options", "the creation row lists none")]
    [InlineData("\"options\": [\"subclass.vanguard.weaponmaster\"], ", "", "ladder[2].options", "lists its options")]
    [InlineData("\"recommended\": \"talent.vanguard.drive_through\"", "\"recommended\": \"talent.vanguard.other\"", "ladder[1].recommended", "one of the row's options")]
    [InlineData(", \"recommended\": \"subclass.vanguard.weaponmaster\"", "", "ladder[2].recommended", "one of the row's options")]
    [InlineData("\"talent.vanguard.pivot\"", "\"talent.vanguard.turn\"", "ladder[1].options[1]", "there is no name string")] // no name string
    [InlineData("\"level\": 3, \"choice\": \"subclass\"", "\"level\": 3, \"choice\": \"talent\"", "ladder[2].choice", "a subclass is chosen at level 3")]
    [InlineData("\"level\": 2, \"choice\": \"talent\"", "\"level\": 2, \"choice\": \"subclass\"", "ladder[1].choice", "a subclass is chosen at level 3")]
    [InlineData("\"options\": [\"subclass.vanguard.weaponmaster\"]", "\"options\": [\"talent.vanguard.pivot\"]", "ladder[2].options[0]", "does not start with \"subclass.\"")]
    [InlineData("{\"level\": 1, \"choice\": \"creationPicks\"}", "{\"level\": 1, \"choice\": \"creationPicks\", \"recommended\": \"talent.a\"}", "ladder[0].recommended", "one of the row's options")]
    public void Ladder_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    [Theory]
    [InlineData("class.vanguard.name", "id", "there is no name string")]
    [InlineData("subclass.vanguard.weaponmaster.preview", "ladder[2].options[0]", "there is no line string")]
    public void A_missing_string_is_refused_at_the_record_that_needs_it(string key, string field, string says) =>
        RefusedSaying(File, C + field, says, Swap("strings/en.json", $"\"{key}\"", $"\"{key}.gone\""));

    [Fact]
    public void The_training_refusals_name_their_rule()
    {
        Assert.Contains("AR 17.1 rule 16", Refused(File, C + "shields", Swap(File, "\"allowed\"", "\"never\"")), StringComparison.Ordinal);
        Assert.Contains("AR 17.1 rule 16", Refused(File, C + "armourTraining", Swap(File, "\"armourTrainingCeiling\": \"heavy\"", "\"armourTrainingCeiling\": \"none\"")), StringComparison.Ordinal);
    }

    // OQ1 (b): the start may be anywhere at or below the ceiling.
    [Theory]
    [InlineData("\"armourTraining\": \"heavy\"", "\"armourTraining\": \"none\"")]
    [InlineData("\"armourTraining\": \"heavy\"", "\"armourTraining\": \"light\"")]
    [InlineData("\"armourTraining\": \"heavy\"", "\"armourTraining\": \"medium\"")]
    [InlineData("\"shields\": true", "\"shields\": false")]
    public void A_class_may_start_below_its_ceiling(string from, string to) =>
        Assert.NotNull(ItemFixtures.RepositoryWith(Swap(File, from, to)).Find<ClassDefinition>("class.vanguard"));

    [Fact]
    public void A_weapon_group_may_be_untrained() =>
        Assert.Equal(
            WeaponTrainingScope.None,
            ItemFixtures.RepositoryWith(Swap(File, "\"martial\": \"all\"", "\"martial\": \"none\"")).Find<ClassDefinition>("class.vanguard")!.MartialWeapons);

    // --- The canonical bytes ---

    [Fact]
    public void Every_field_of_a_class_record_is_in_the_canonical_bytes()
    {
        var c = Vanguard();
        var a = c.SuggestedArray;
        ClassFeature F(Func<ClassFeature, ClassFeature> edit) => edit(c.Features[0]);
        ClassDefinition WithFeature(Func<ClassFeature, ClassFeature> edit) => c with { Features = c.Features.SetItem(0, F(edit)) };
        ClassDefinition WithRow(Func<LadderRow, LadderRow> edit) => c with { Ladder = c.Ladder.SetItem(1, edit(c.Ladder[1])) };
        ClassDefinition[] others =
        [
            c with { Id = "class.other" }, c with { Wave = Wave.M2 }, c with { Complexity = ClassComplexity.Complex }, c with { MainAbility = Ability.Dexterity },
            c with { SuggestedArray = new(9, a.Dexterity, a.Constitution, a.Intelligence, a.Wisdom, a.Presence) },
            c with { SuggestedArray = new(a.Strength, 9, a.Constitution, a.Intelligence, a.Wisdom, a.Presence) },
            c with { SuggestedArray = new(a.Strength, a.Dexterity, 9, a.Intelligence, a.Wisdom, a.Presence) },
            c with { SuggestedArray = new(a.Strength, a.Dexterity, a.Constitution, 9, a.Wisdom, a.Presence) },
            c with { SuggestedArray = new(a.Strength, a.Dexterity, a.Constitution, a.Intelligence, 9, a.Presence) },
            c with { SuggestedArray = new(a.Strength, a.Dexterity, a.Constitution, a.Intelligence, a.Wisdom, 9) },
            c with { HpTier = HpTier.Slight }, c with { TrainedSave = Save.Reflex }, c with { ArmourTrainingCeiling = ArmourTraining.Light },
            c with { ShieldTraining = ShieldTraining.Never }, c with { ArmourTraining = ArmourTraining.Light }, c with { Shields = false },
            c with { SimpleWeapons = WeaponTrainingScope.None }, c with { MartialWeapons = WeaponTrainingScope.None },
            c with { SkillList = [Skill.Lore] }, c with { SkillCount = 1 }, c with { Pools = [] }, c with { Stances = [] },
            c with { CreationPicks = c.CreationPicks with { Skills = [Skill.Lore] } }, c with { CreationPicks = c.CreationPicks with { Stance = "stance.other" } },
            c with { Grants = [c.Grants[0] with { Level = 2 }] }, c with { Grants = [c.Grants[0] with { Abilities = [] }] },
            WithFeature(f => f with { Id = "feature.other" }), WithFeature(f => f with { Level = 2 }), WithFeature(f => f with { Pool = null }),
            WithFeature(f => f with { Tags = [] }), WithFeature(f => f with { EffectKinds = [] }), WithFeature(f => f with { Subject = null }),
            WithFeature(f => f with { Options = ["option.a"] }),
            WithRow(r => r with { Level = 3 }), WithRow(r => r with { Choice = LadderChoice.Subclass }), WithRow(r => r with { Options = [] }),
            WithRow(r => r with { Recommended = null }), c with { FallbackDamageTypes = [] },
        ];

        var digests = others.Select(o => Digest.Of(o)).Append(Digest.Of(c)).ToImmutableArray();
        Assert.Equal(digests.Length, digests.Distinct().Count());
    }

    [Fact]
    public void The_classes_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is ClassesKind);
        Assert.Equal(("classes/classes.json", "classes"), (kind.FileName, kind.ArrayName));
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
    }
}
```

At the end of `OpportunityAttackTests`:

```csharp
    // M1-19a: the content's own record, react.opportunity, attacks for the unit that holds it and for no other.
    [Fact]
    public void The_shipped_opportunity_attack_fires_for_its_holder_only()
    {
        var r = Ok(Fight(Hero(1, 2, 2), Foe(3, 3, 2, 12, "react.opportunity"), Foe(4, 3, 1, 12, Disengage)), Move(Direction.W));

        Assert.Equal([E3], Attackers(r));
        Assert.True(Used(r.State, E3));
        Assert.False(Used(r.State, E4));
    }
```

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: `error CS0246`, `ClassesKind` does not exist.
- [ ] **Step 3: Write the content.** `content/classes/classes.json`:

```json
{"classes": [
  {"id": "class.vanguard", "wave": "M1", "complexity": "simple",
   "mainAbility": "strength",
   "suggestedArray": {"strength": 3, "dexterity": -1, "constitution": 2, "intelligence": 0, "wisdom": 1, "presence": 1},
   "hpTier": "sturdy", "trainedSave": "fortitude",
   "armourTrainingCeiling": "heavy", "shieldTraining": "allowed",
   "armourTraining": "heavy", "shields": true,
   "weaponTraining": {"simple": "all", "martial": "all"},
   "skillList": ["athletics", "intimidation", "medicine", "perception", "lore"], "skillCount": 2,
   "pools": ["pool.second_wind", "pool.techniques", "pool.surge"],
   "stances": ["stance.bar_the_way"],
   "creationPicks": {"skills": ["athletics", "medicine"], "stance": "stance.bar_the_way"},
   "grants": [
     {"level": 1, "abilities": ["act.attack", "act.dash", "act.disengage", "act.dodge", "act.drop_prone", "act.frighten", "act.grapple",
       "act.hide", "act.offhand", "act.rally", "act.search", "act.shove", "act.shove_prone", "react.opportunity"]}],
   "features": [
     {"id": "feature.vanguard.patch_up", "level": 1, "pool": "pool.second_wind", "tags": ["restDefensiveTool", "chassisOnly"],
      "effectKinds": ["heal.recovery"], "subject": "self"},
     {"id": "feature.vanguard.techniques", "level": 1, "pool": "pool.techniques",
      "options": ["option.vanguard.press", "option.vanguard.hew", "option.vanguard.empower"]},
     {"id": "feature.vanguard.onslaught", "level": 1, "pool": "pool.surge", "effectKinds": ["action.extra"], "subject": "self"},
     {"id": "feature.vanguard.momentum", "level": 1, "effectKinds": ["momentum.load", "cost.free.momentum"], "subject": "self"}],
   "ladder": [
     {"level": 1, "choice": "creationPicks"},
     {"level": 2, "choice": "talent", "options": ["talent.vanguard.drive_through", "talent.vanguard.pivot", "talent.vanguard.grim_resolve"],
      "recommended": "talent.vanguard.drive_through"},
     {"level": 3, "choice": "subclass", "options": ["subclass.vanguard.weaponmaster"], "recommended": "subclass.vanguard.weaponmaster"}],
   "fallbackDamageTypes": ["bludgeoning", "slashing"]}
]}
```

In `content/abilities/abilities.json`, after `react.interpose`, the last record today:

```json
  {"id": "react.opportunity", "kind": "reaction", "cost": "reaction", "weaponAttack": true, "reaction": {"trigger": "leaveZone", "bonus": 0, "policy": {"kind": "always"}}}
```

In `content/strings/en.json`, each at its ordinal place among the record names:

```json
    {"key": "ability.react.opportunity.name", "text": "Opportunity attack", "field": "name"},
    {"key": "class.vanguard.name", "text": "Vanguard", "field": "name"},
    {"key": "feature.vanguard.momentum.name", "text": "Momentum", "field": "name"},
    {"key": "feature.vanguard.onslaught.name", "text": "Onslaught", "field": "name"},
    {"key": "feature.vanguard.patch_up.name", "text": "Patch Up", "field": "name"},
    {"key": "feature.vanguard.techniques.name", "text": "Techniques", "field": "name"},
    {"key": "subclass.vanguard.weaponmaster.name", "text": "Weaponmaster", "field": "name"},
    {"key": "subclass.vanguard.weaponmaster.preview", "text": "Weaponmaster: control, not damage; best with two different verbs.", "field": "line"},
    {"key": "talent.vanguard.drive_through.name", "text": "Drive Through", "field": "name"},
    {"key": "talent.vanguard.grim_resolve.name", "text": "Grim Resolve", "field": "name"},
    {"key": "talent.vanguard.pivot.name", "text": "Pivot", "field": "name"},
```

- [ ] **Step 4: Write `ClassDefinition.cs` and `ClassesKind.cs`.** The canonical form writes every constructor field but `File`, in order, with the array's six scores one by one (27 fields). `Read` refuses:

| Field | Rule | Problem text |
|---|---|---|
| `suggestedArray` | sorted, it is -1, 0, 1, 1, 2, 3 | `the array is not the creation spread +3, +2, +1, +1, 0, -1 (stat model 5.1).` |
| `hpTier` | not `table` | `a class has an HP tier; table HP is a monster's.` |
| `armourTraining` | not **above** the ceiling; anything at or below it is legal | `the starting training {x} is above the ceiling {y} (AR 17.1 rule 16).` |
| `shields` | not true with `shieldTraining` `never`; false is always legal | `the class never trains shields (AR 17.1 rule 16).` |
| `weaponTraining.simple`, `.martial` | `all` or `none` | `"{s}" is not "all" or "none"; filter expressions arrive with the first class that needs one (M2).` |
| `skillList`, `fallbackDamageTypes` | not empty; distinct | `the list is empty.`; `"{x}" appears twice.` |
| `skillCount` | 1 to the list's length | `the count is {n}; it is 1 to the list's {m}.` |
| `creationPicks.skills` | exactly `skillCount` | `the default picks {n} skills; the class picks {m}.` |
| `creationPicks.skills[i]` | in `skillList`, in `Skill` order | `{skill} is not in the class's skillList, or is out of skill order.` |
| `creationPicks.stance` | one of `stances` | `"{id}" is not one of the class's stances.` |
| `pools`, `stances` | distinct ids with their prefix | the shared readers' texts |
| `grants[i].level` | 1 to 3; rising | `the level is {n}; the built levels are 1 to 3.`; `the grants are in rising level order, one row per level.` |
| `grants[i].abilities[j]` | distinct; ordinal | `"{x}" appears twice.`; `"{id}" is out of ordinal order.` |
| `features[i].id` | prefix `feature.`; not repeated | `"{id}" appears twice.` |
| `features[i].level` | 1 to 3 | as for grants |
| `features[i].pool` | one of the class's `pools`; required with `options` | `"{id}" is not one of the class's pools.`; `a feature with options names the pool they spend.` |
| `features[i].tags` | optional; distinct | `"{x}" appears twice.` |
| `features[i].effectKinds` | not an empty list; exactly one of `effectKinds` and `options` | `a feature names what it does.`; `a feature has effectKinds or options, and not both.` |
| `features[i].subject` | present exactly when `effectKinds` is | `a feature with effectKinds, and only one, names its subject.` |
| `ladder` | one row for each level 1 to 3 | `the ladder has {n} rows; it has one for each level 1 to 3.` |
| `ladder[i].level` | i + 1 | `the level is {n}; row {i} is level {i + 1}.` |
| `ladder[i].choice` | `creationPicks` at level 1 and only there; `subclass` at level 3 and only there | `level 1, and only level 1, has the creation picks.`; `a subclass is chosen at level 3, and only there.` |
| `ladder[i].options` | none on the creation row; otherwise at least one, each prefixed `talent.` on a talent row and `subclass.` on a subclass row | `a talent or subclass row lists its options; the creation row lists none.` |
| `ladder[i].recommended` | required on a talent or subclass row, and one of its options; absent on the creation row | `the recommended option is one of the row's options.` |

`Resolve` refuses, at the entry that names it: a pool, stance, option or ability id with no record; a granted ability whose cost is `onHit` or whose id starts `ability.item.`; an option whose pool is not its feature's; a missing `.name` string of the class, a feature or a ladder option (`talent`, `subclass`); a missing `.preview` string (field `line`) of a subclass option. The texts are `"{id}" names no record of {file}.`, `"{id}" is an onHit or a gear ability; a class grants neither.`, `"{option}" spends "{pool}", not the feature's pool "{pool}".` and Task 3's missing-string text.

- [ ] **Step 5: Wire it.** `ClassesKind` goes before `OptionsKind` in `ContentKinds.All`. `RulesContext` gets `_classes` in the same four places as Task 3, and `FindClass`.
- [ ] **Step 6: Run the verification set.** Expected Core.Tests: **8,625**. `ContentHashes.g.cs` moves. No existing test changes: no unit holds `react.opportunity`.
- [ ] **Step 7: Commit** the files above: `M1-19a: the Vanguard class record and the opportunity-attack record`.

---

### Task 5: The class checks

**Files:**
- Create: `src/Core/Validation/Checks/ClassChecks.cs`
- Modify: `src/Core/Validation/StaticChecks.cs` (after `ArmourOneTableCheck`), `content/registry/checks.json` (before `V19.DrawLedger`)
- Generated: `src/Core/Content/ContentHashes.g.cs`
- Test: create `tests/Core.Tests/ClassCheckTests.cs`

**Interfaces:**
- Consumes: Tasks 2-4; `IStaticCheck`, `CheckId`, `CheckFailure(CheckId Check, string File, string Field, string Problem)`, `NamedRecords.Sorted` and `Contains`.
- Produces: `public abstract class ClassLayerCheck : IStaticCheck` (constructor `(string id, params string[] files)`; `protected abstract void Check(ContentSet content, Action<string, string, string> fail)`; `private protected static void EachClass(ContentSet content, Action<string, ClassDefinition> visit)`), and five sealed checks with public parameterless constructors:

| Class | Id | Owner | Fails when | At |
|---|---|---|---|---|
| `MissingRestDefensiveToolCheck` | `content.DH21.MissingRestDefensiveTool` | `death and healing` | the class has not exactly one feature tagged `restDefensiveTool`; a tagged feature's pool is absent or not `rest`; it is not `heal.recovery` with subject `self` | `features`; `features[i].pool`; `features[i].effectKinds` |
| `CapOfEightCheck` (`const int Cap = 8`) | `content.ABL145.CapOfEight` | `ability model` | more than 8 `Named` pools | `pools` |
| `ClassPoolsCheck` | `content.ABL145.ClassPools` | `ability model` | no `rest` pool, or no `camp` pool (one failure each) | `pools` |
| `ForbiddenClassGrantCheck` | `content.CL122.ForbiddenClassGrant` | `classes` | a feature, option rank or stance has a kind of `ClassEffectKinds.Forbidden` | that `effectKinds[i]` |
| `ClassGatedContentCheck` | `content.CL122.ClassGatedContent` | `classes` | an entry of an item's `tags` equals the id of a loaded class, feature, option, pool, stance, talent or subclass id | that `tags[i]` |

- [ ] **Step 1: Write the failing tests.** `tests/Core.Tests/ClassCheckTests.cs`:

```csharp
using Dungeon.Core.ClassModel;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19a Task 5: the class-layer checks (CL 12.2; DH 21.2; AB 14.5). Each passes on the repository's content and fails on a
/// fixture that still loads, so the check is what catches it.
/// </summary>
public class ClassCheckTests
{
    private const string Classes = ClassesKind.File;
    private const string PatchUpTags = "\"tags\": [\"restDefensiveTool\", \"chassisOnly\"]";

    [Theory]
    [InlineData("content.DH21.MissingRestDefensiveTool")]
    [InlineData("content.ABL145.CapOfEight")]
    [InlineData("content.ABL145.ClassPools")]
    [InlineData("content.CL122.ForbiddenClassGrant")]
    [InlineData("content.CL122.ClassGatedContent")]
    public void Each_class_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        Assert.NotNull(Catalogue.Content.Find<CheckRow>(id));
        Assert.Empty(check.Run(Catalogue.Content));
    }

    // A result is cached by the digest of the files a check declares, so each names every file it looks at.
    [Fact]
    public void Each_check_declares_the_files_it_reads()
    {
        Assert.Equal<string>([Classes, PoolsKind.File], new MissingRestDefensiveToolCheck().Reads);
        Assert.Equal<string>([Classes, PoolsKind.File], new CapOfEightCheck().Reads);
        Assert.Equal<string>([Classes, PoolsKind.File], new ClassPoolsCheck().Reads);
        Assert.Equal<string>([Classes, OptionsKind.File, StancesKind.File], new ForbiddenClassGrantCheck().Reads);
        Assert.Equal<string>([Classes, OptionsKind.File, PoolsKind.File, StancesKind.File, ItemsKind.File], new ClassGatedContentCheck().Reads);
    }

    // --- MissingRestDefensiveTool ---

    [Fact]
    public void A_class_with_no_rest_tool_fails() =>
        Fails(new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features", Swap(Classes, PatchUpTags, "\"tags\": [\"chassisOnly\"]"));

    [Fact]
    public void A_class_with_two_rest_tools_fails() =>
        Fails(
            new MissingRestDefensiveToolCheck(),
            Classes,
            "$.classes[0].features",
            Swap(Classes, "\"effectKinds\": [\"momentum.load\", \"cost.free.momentum\"]", "\"tags\": [\"restDefensiveTool\"], \"pool\": \"pool.techniques\", \"effectKinds\": [\"heal.recovery\"]"));

    [Theory]
    [InlineData("\"pool\": \"pool.second_wind\", ", "\"pool\": \"pool.surge\", ", "pool")] // a camp pool
    [InlineData("\"pool\": \"pool.second_wind\", ", "", "pool")]
    [InlineData("\"effectKinds\": [\"heal.recovery\"], \"subject\": \"self\"", "\"effectKinds\": [\"heal.recovery\"], \"subject\": \"target\"", "effectKinds")]
    [InlineData("\"effectKinds\": [\"heal.recovery\"]", "\"effectKinds\": [\"action.extra\"]", "effectKinds")]
    public void A_rest_tool_that_is_not_a_self_heal_from_a_rest_pool_fails(string from, string to, string field) =>
        Fails(new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features[0]." + field, Swap(Classes, from, to));

    // --- The pools ---

    private static string Pool(int n, string kind = "named", string refill = "rest") =>
        $"  {{\"id\": \"pool.test_{n}\", \"kind\": \"{kind}\", \"refill\": \"{refill}\", \"max\": {{\"byLevel\": [1, 1, 1]}}}}";

    private static string ClassPools(int extra) =>
        "\"pool.surge\", " + string.Join(", ", Enumerable.Range(1, extra).Select(n => $"\"pool.test_{n}\"")) + "],";

    [Fact]
    public void A_ninth_named_pool_fails_and_an_eighth_passes()
    {
        string[] pools = [.. Enumerable.Range(1, 6).Select(n => Pool(n))];
        Assert.Empty(new CapOfEightCheck().Run(ItemFixtures.RepositoryWith(Append(PoolsKind.File, pools), Swap(Classes, "\"pool.surge\"],", ClassPools(5)))));
        Fails(new CapOfEightCheck(), Classes, "$.classes[0].pools", Append(PoolsKind.File, pools), Swap(Classes, "\"pool.surge\"],", ClassPools(6)));
    }

    [Fact]
    public void A_turn_allowance_does_not_count_toward_the_cap()
    {
        string[] pools = [.. Enumerable.Range(1, 5).Select(n => Pool(n)), Pool(6, "turnAllowance", "turn")];
        Assert.Empty(new CapOfEightCheck().Run(ItemFixtures.RepositoryWith(Append(PoolsKind.File, pools), Swap(Classes, "\"pool.surge\"],", ClassPools(6)))));
    }

    [Fact]
    public void A_class_without_a_camp_pool_fails() =>
        Fails(new ClassPoolsCheck(), Classes, "$.classes[0].pools", Swap(PoolsKind.File, "\"camp\"", "\"rest\""));

    [Fact]
    public void A_class_without_a_rest_pool_fails() =>
        Fails(
            new ClassPoolsCheck(),
            Classes,
            "$.classes[0].pools",
            (PoolsKind.File, text => text.Replace("\"rest\"", "\"camp\"", StringComparison.Ordinal)));

    // --- ForbiddenClassGrant ---

    public static TheoryData<string> Forbidden => new([.. ClassEffectKinds.Forbidden]);

    [Theory]
    [MemberData(nameof(Forbidden))]
    public void A_forbidden_effect_kind_loads_and_fails_the_check(string kind) =>
        Fails(new ForbiddenClassGrantCheck(), Classes, "$.classes[0].features[2].effectKinds[0]", Swap(Classes, "action.extra", kind));

    [Fact]
    public void The_check_reads_option_ranks_and_stances_too()
    {
        Fails(new ForbiddenClassGrantCheck(), OptionsKind.File, "$.options[2].ranks[0].effectKinds[1]", Swap(OptionsKind.File, "collision.enable", "movement.teleport"));
        Fails(new ForbiddenClassGrantCheck(), StancesKind.File, "$.stances[0].effectKinds[0]", Swap(StancesKind.File, "movement.remainingZero", "speed.change"));
    }

    // --- ClassGatedContent ---

    [Theory]
    [InlineData("class.vanguard")]
    [InlineData("feature.vanguard.patch_up")]
    [InlineData("option.vanguard.hew")]
    [InlineData("pool.techniques")]
    [InlineData("stance.bar_the_way")]
    [InlineData("talent.vanguard.pivot")]
    [InlineData("subclass.vanguard.weaponmaster")]
    public void An_item_naming_a_class_layer_id_fails(string id)
    {
        const string ChainMail = "\"id\": \"item.armour.chain_mail\", ";
        var set = ItemFixtures.RepositoryWith(Swap(ItemsKind.File, ChainMail, ChainMail + $"\"tags\": [\"{id}\"], "));

        var failure = Assert.Single(new ClassGatedContentCheck().Run(set));
        Assert.Equal((ItemsKind.File, "$.items[1].tags[0]"), (failure.File, failure.Field));
        Assert.Contains(ItemsKind.File, new ClassGatedContentCheck().Reads);
    }

    [Theory]
    [InlineData("starter")]
    [InlineData("class.other")] // no such record: the check compares loaded ids, not a prefix
    [InlineData("pool.rest")]
    public void An_item_tag_that_names_no_class_layer_record_passes(string tag)
    {
        const string ChainMail = "\"id\": \"item.armour.chain_mail\", ";
        Assert.Empty(new ClassGatedContentCheck().Run(ItemFixtures.RepositoryWith(Swap(ItemsKind.File, ChainMail, ChainMail + $"\"tags\": [\"{tag}\"], "))));
    }

    private static void Fails(IStaticCheck check, string file, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        Assert.All(edits, e => Assert.Contains(e.File, check.Reads)); // an edit that changes the result is of a declared file
        var failure = Assert.Single(check.Run(ItemFixtures.RepositoryWith(edits)));
        Assert.Equal((check.Id, file, field), (failure.Check, failure.File, failure.Field));
    }
}
```

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: `error CS0246`, `MissingRestDefensiveToolCheck` does not exist.
- [ ] **Step 3: Write the checks** to the table above, register them in `StaticChecks.All` in the table's order, and add one row each to `checks.json`:

```json
    {
      "id": "content.DH21.MissingRestDefensiveTool",
      "owner": "death and healing",
      "phase": "s",
      "deps": [],
      "uses": [],
      "class": "build",
      "action": "fail the build",
      "wave": "M1",
      "ciTier": "pr"
    },
```

- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **8,668**. `ContentHashes.g.cs` moves.
- [ ] **Step 5: Commit** the files above: `M1-19a: the class content checks`.

---

### Task 6: Names

**Files:**
- Modify: `docs/superpowers/specs/2026-11-24-naming-pass-name-list.md` (:8, B.13), `src/Core/Classes/ClassEffectKinds.cs` (`ClassJson.Named`), `src/Core/Classes/ClassesKind.cs`, `src/Core/Classes/OptionDefinition.cs`, `src/Core/Classes/StanceDefinition.cs`, `src/Core/Validation/INamedRecordSource.cs` (doc), `src/Core/Validation/Checks/NameRegistry.cs`, `src/Core/Validation/Checks/V24Checks.cs`, `src/Core/Validation/Checks/ClassChecks.cs`, `src/Core/Validation/StaticChecks.cs`, `content/registry/checks.json`
- Generated: `content/naming/name_list.json`, `src/Core/Content/ContentHashes.g.cs`
- Test: create `tests/Core.Tests/ClassNameTests.cs`; modify `tests/Core.Tests/ClassCheckTests.cs`, `tests/Core.Tests/NameListExporterTests.cs`

**Interfaces:**
- Consumes: Task 5's `ClassLayerCheck`; `INamedRecordSource`; `NamedRecord(File, Field, DisplayName, Category, MeaningId, Internal, DisplayKey, CategoryField, KeyField)`; `NamingFiles.Strings`.
- Produces: `ClassesKind`, `OptionsKind` and `StancesKind` implement `INamedRecordSource`; `internal static NamedRecord ClassJson.Named(ContentSet set, string file, string at, string id, string category)`; `public sealed class ClassNamesCheck : ClassLayerCheck`, id `content.CL10.ClassNames`, owner `classes`.

- [ ] **Step 1: Write the failing tests.** `tests/Core.Tests/ClassNameTests.cs`:

```csharp
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 6: the class layer feeds the naming checks (CL 10, 12.2 <c>NameCollision</c>; V7, V24) and <c>content.CL10.ClassNames</c>.</summary>
public class ClassNameTests
{
    private const string Strings = "strings/en.json";
    private const string Classes = ClassesKind.File;

    [Fact]
    public void The_class_kinds_name_their_records()
    {
        var set = ItemFixtures.Repository();
        var names = ContentKinds.All.OfType<INamedRecordSource>().SelectMany(s => s.NamedRecords(set)).ToList();

        Assert.Equal(
            ["Vanguard", "Patch Up", "Techniques", "Onslaught", "Momentum", "Empower", "Hew", "Press", "Bar the Way"],
            names.Select(n => n.DisplayName));
        Assert.Equal(["class", .. Enumerable.Repeat("ability", 8)], names.Select(n => n.Category));
        Assert.All(names, n => Assert.False(n.Internal));
        Assert.Equal((Classes, "$.classes[0].features[0].id", "feature.vanguard.patch_up.name"), (names[1].File, names[1].Field, names[1].DisplayKey));
    }

    // A result is cached by the digest of the files a check reads, and the names come from the strings file.
    [Fact]
    public void The_naming_checks_read_the_strings_file()
    {
        IStaticCheck[] checks = [new NameRegistryCheck(), new R1ExactEqualityCheck(), new R2RetiredReusedCheck(), new R6InternalByKeyCheck(), new ClassNamesCheck()];
        Assert.All(checks, c => Assert.Contains(Strings, c.Reads));
        Assert.All(checks, c => Assert.Contains(Classes, c.Reads));
    }

    [Theory]
    [InlineData("\"Hew\"", "\"Prone\"")] // a condition
    [InlineData("\"Hew\"", "\"cleave\"")] // a weapon verb, ignoring case
    [InlineData("\"Hew\"", "\"Dash\"")] // a universal action
    [InlineData("\"Hew\"", "\"Low Stance\"")] // a property
    public void A_class_name_equal_to_another_name_fails(string from, string to) =>
        Fails(new ClassNamesCheck(), OptionsKind.File, "$.options[1].id", Swap(Strings, from, to));

    [Fact]
    public void A_ladder_name_equal_to_a_feature_name_fails_at_the_ladder() =>
        Fails(new ClassNamesCheck(), Classes, "$.classes[0].ladder[1].options[1]", Swap(Strings, "\"Pivot\"", "\"Patch up\""));

    [Fact]
    public void A_retired_ability_name_on_a_feature_fails_V24() =>
        Fails(new R2RetiredReusedCheck(), Classes, "$.classes[0].features[0].id", Swap(Strings, "\"Patch Up\"", "\"Second Wind\""));

    [Fact]
    public void Two_class_records_with_one_display_name_fail_V24() =>
        Fails(new R1ExactEqualityCheck(), StancesKind.File, "$.stances[0].id", Swap(Strings, "\"Bar the Way\"", "\"Press\""));

    private static void Fails(IStaticCheck check, string file, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        Assert.All(edits, e => Assert.Contains(e.File, check.Reads)); // an edit that changes the result is of a declared file
        var failure = Assert.Single(check.Run(ItemFixtures.RepositoryWith(edits)));
        Assert.Equal((check.Id, file, field), (failure.Check, failure.File, failure.Field));
    }
}
```

Add `[InlineData("content.CL10.ClassNames")]` to `ClassCheckTests.Each_class_check_is_registered_and_passes_on_the_repository_content`. In `NameListExporterTests`: entries 2894 → **2897**; entries with a note 2 → **5** (comment: `// Held Ground, Receive (open questions ruling 2), and M1-19a's Patch Up, Onslaught and Bar the Way`); `["final"]` 2511 → **2514**. The other pinned counts do not move.

- [ ] **Step 2: See them fail.** `dotnet build Dungeon.sln`: `error CS0246`, `ClassNamesCheck` does not exist.
- [ ] **Step 3: Add the three name rows** at the end of B.13, change its heading to `(58)`, and in line 8 replace `and one row added by ruling (Receive, 2026-12-09)` with `and four rows added by ruling (Receive, 2026-12-09; Patch Up, Onslaught and Bar the Way, 2026-12-24)`:

```markdown
- Patch Up · ability · approved-final · **final as written** (agreed 2026-12-24, by the method of open questions ruling 2; M1-19a)
- Onslaught · ability · approved-final · **final as written** (agreed 2026-12-24, by the method of open questions ruling 2; M1-19a)
- Bar the Way · ability · approved-final · **final as written** (agreed 2026-12-24, by the method of open questions ruling 2; M1-19a)
```

- [ ] **Step 4: Make the kinds named sources.** `ClassJson.Named` takes the display name from the string `<id>.name`, with field, category field and key field all `<at>.id`, no meaning id, not internal. `ClassesKind` gives the class (category `class`) and then its features (`ability`), and leaves the ladder out (plan call 11). Options and stances are `ability`.
- [ ] **Step 5: Add `NamingFiles.Strings`** to the `Reads` of `NameRegistryCheck`, `R1ExactEqualityCheck` and `R2RetiredReusedCheck`. `R6InternalByKeyCheck` has it already. Correct `INamedRecordSource`'s "No repository kind is one in M1-04".
- [ ] **Step 6: Write `ClassNamesCheck`.** Its names are the three sources' records plus every ladder option (field `ladder[i].options[j]`). Each is compared, `OrdinalIgnoreCase`, with every string of field `name` whose key starts `ability.`, `averb.`, `cond.`, `family.`, `item.`, `prop.` or `verb.`, and with the class-layer names before it that have another key. One failure per name, at the name's field. `Reads`: the classes, options and stances files and `NamingFiles.Strings`. Register it last among the class checks, with its `checks.json` row.
- [ ] **Step 7: Regenerate the name list, then run the verification set.** `dotnet run --project src/Sim -- name-list` prints `Wrote 2897 entries and 344 retired names to content/naming.` and adds 30 lines to `name_list.json`. Expected Core.Tests: **8,678**. `ContentHashes.g.cs` moves.
- [ ] **Step 8: Commit** the files above: `M1-19a: the class layer feeds the naming checks; name rows for Patch Up, Onslaught and Bar the Way`.

---

### Task 7: Close-out docs

**Files:**
- Modify: `docs/roadmap/README.md`, `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md`, `content/README.md`, `docs/effects-vocabulary.md`, `docs/superpowers/specs/2026-11-18-vanguard-class-design.md` (13.1), `docs/superpowers/specs/2026-11-17-classes-concepts-design.md` (12.1, 12.2)
- Comments only: `src/Core/Combat/Turns.cs:76`, `src/Core/Effects/RulesContext.cs` (`AttacksPerActionSeam`), `src/Core/Validation/Checks/AreaCapByLevelCheck.cs:10-12`

**Interfaces:** none. Line numbers are those of `2fab9dc`; find each by its text.

- [ ] **Step 1: The roadmap, M1-19 section of `m1-vertical-slice.md`.** Tick two boxes and leave boxes 2 and 3 open:
  - Box 1, `[x]`, adding: "M1-19a: `content.DH21.MissingRestDefensiveTool` (on the declared feature; the heal's permille half is M1-20's), `content.CL122.ForbiddenClassGrant`, `content.CL122.ClassGatedContent` (item tags; no record has a requirement field yet), `content.ABL145.CapOfEight` and `content.ABL145.ClassPools` (`ClassCheckTests`); `NameCollision` through `V7.NameRegistry` and `content.CL10.ClassNames` (`ClassNameTests`)."
  - Box 4, `[x]` (only once the lead has posted the D-02 comment on issue #22), adding: "M1-19a: the [plan](../superpowers/plans/2026-12-24-m1-19a-class-records.md)'s D-02 section, Vanguard design 18.1 and issue #22, before the first class record."
  - State the three-PR split under **Delivers**, and mark each carry with the PR that takes it. Remove the Binding Parry carry (M1-16e-2) and the whole "Carried from M1-16b-2" bullet: they move to M2-04 in Step 2; leave one line pointing there. In **Delivers**, amend the first bullet: "`perTargetRoundCount` is engine state (`RoundKeys.Topple`, `RoundKeys.VerbMoved`); its record kind moves to M1-21 with `sharesToppleCount` (M1-19a plan call 4)." Mark as built in M1-19a: AR 17.1 rule 16's class-data half; the class's starting training fields, with "OQ1 (b), taken by delegation"; the content OA record.
- [ ] **Step 2: Extra Attack.** `m2-full-run.md`, M2-04, gains after "Carried from M1-17b":
  - "Carried from M1-19a (Extra Attack is level 5, so M1 never reads it): `Turns.AttacksPerAction` becomes a fold over the unit's class and level; a Binding Parry push that moves the attacker out of reach forces a re-pick of its next attack (M1-16e-2 lead's call 20); the budget stores one `ActionWeapon`, so a second Loading weapon in the same action overwrites the first (M1-16b-2 plan call 12)."
  - "Carried from M1-19a: the by-level lists of `content/classes/` past level 3 (`ClassLevels.Built`), and `rankSchedule`. `content.ABL145.CapOfEight` counts the named pools a class lists; this step adds the offers that create pools (AB 14.5, CL-2). Extra Attack joins the `CREDITS.md` sentence when its record ships (Vanguard design 18.1). The class fields refused in M1-19a (`offerLanes`, `offerExcludes`, `triggerMenu`, `leans`, `level1MechanicIds`, `signatureEvents`, `signatureVerb`, `seedTarget`, `companionMainAbility`, `scalesBy`, `rankOverride`, weapon-training filter expressions) arrive with the step that first reads each. `creationPicks.stance` becomes optional with the first class that has no stance."
  - "Carried from M1-19a: `stance.bar_the_way` gains `setHit` and `slipPast` with the Redoubt clause and the `onSetHit` and `slipPastProvokes` triggers (Vanguard design 7.4, 7.11, 8.2); `StanceTrigger` gains `SlipPast`."
  - "Carried from M1-16b-2 by M1-19a: `weaponAttack` records accept only `{shape: single}`; lift `AbilityRules.CheckWeaponAttack` rules 4-6 when a class `weaponAttack` ability needs its own target spec (M1-16b-2 plan call 6; REC lead's call 1), unless an earlier step writes one."
  - Then correct every line that sends these to M1-19 or M1-20: `m1-vertical-slice.md:783-784` ("Extra Attack stays M1-20" becomes "Extra Attack is M2-04's (level 5)"); `README.md:1092` and `:1883` ("Carried to M1-19" → "M2-04"; `:1883` keeps M1-23 and the multi-target ability); `README.md:1203` ("M1-19 (plan calls 6 and 12)" → "M2-04 (plan calls 6 and 12; moved by M1-19a)"); `README.md:1075` ("Carried to M1-19" → "Carried to M2-04, or to an earlier step that writes a class `weaponAttack` ability; no M1-19 record is one"); and the comments in `Turns.cs` and `RulesContext.cs` ("M2-04 (Extra Attack, level 5) replaces it").
- [ ] **Step 3: The other steps' sections of `m1-vertical-slice.md`.** Add a "Carried from M1-19a" entry to M1-20, M1-21, M1-22 and M1-37, and to M1-19 for its 19b and 19c parts, worded from "Carries out" above. M1-20's includes, as a Done-when line: "`content.DH21.MissingRestDefensiveTool` also reads the ability record: Patch Up's `healRecovery` permille is at most 1000 (DH 21.2)." `AreaCapByLevelCheck.cs`: class ability levels come from M1-20, not M1-19.
- [ ] **Step 4: The roadmap README.**
  - `:156`, the D-02 row, struck through as resolved: "**Resolved 2026-12-24 (M1-19a):** checked against the SRD 5.2.1 PDF before any class record. Patch Up and Onslaught are documented adaptations; Extra Attack matches; the Shove's cost, reach, size limit and outcome match and its contest is the settled adaptation. Vanguard design 18.1."
  - `:463-466` and `:1496`: the content OA record ships since M1-19a and no unit holds it until M1-19b (heroes) and M1-22 (monsters). `:427` and `:478`: "heroes in M1-19" → "M1-19b".
  - The AR 17.1 table: row 15, "the class ceilings are data since M1-19a (`armourTrainingCeiling`, `shieldTraining`)"; row 16, "M1-19a built the class-data half: `armourTrainingCeiling` and `shieldTraining` in `classes/classes.json`, and the load rule that a class never starts above them (`ClassRecordTests.The_training_refusals_name_their_rule`); the training offer kinds and the check M2". Both keep the kind `deferral`, which `AR171CheckTests` reads.
  - A new `### M1-19a notes for owners` before `### AR 17.1 on the M1 data`, in the shape of M1-18c's: what was built; the versions (rules 35, save 24); the plan calls; the carries; and **told to the owner, taken by delegation:** (1) OQ1 (b), a class states its starting training apart from its ceiling, and the Vanguard starts with heavy armour and shields; (2) Onslaught's extra action may be of any kind, unlike the SRD's; (3) a Shove succeeds about 20 points more often than the SRD's at equal numbers for a trained user, 10 for an untrained one; (4) Patch Up, Onslaught and Bar the Way have name-list rows; (5) "Drop prone" and "Shove prone" keep their placeholder names, and the owner may rename them before M1-25 shows them. State that nothing a player sees changes yet.
  - `:4176` and the last line: the next step is M1-19b. Keep "M1-22" in row 15 and "M2" in row 16, and put no `|` inside either cell.
- [ ] **Step 5: The reference docs.** `content/README.md`: one row for each of the four `classes/*.json` files, with fields, prefixes and refusals. `docs/effects-vocabulary.md` section 9: a row "M1-19 Class records" saying that the class layer has its own closed list, `ClassEffectKinds`, and adds no effect vocabulary. VG 13.1 and CL 12.1: an "As built in M1-19a" note with the snake_case ids, `features[]`, the two starting-training fields, the typed `creationPicks`, the fields left to their step, and where `subject` and `trigger` are not yet (plan calls 3, 4, 8-10 and 20). CL 12.2: where each check lives, and that `ClassGatedContent` reads item tags until a record has a requirement field.
- [ ] **Step 6: Look for stale lines.** `grep -rnE "M1-19 \(Extra Attack|Extra Attack stays|until the pool content records arrive|No repository kind is one" src docs/roadmap` prints nothing.
- [ ] **Step 7: Run the verification set.** Expected Core.Tests: **8,678**, unchanged. No generated file moves.
- [ ] **Step 8: Commit** the files above: `M1-19a: close-out docs`.

The lead posts the D-02 section on issue #22 **before** Step 8's commit, so that the ticked box 4 points at a comment that exists, and then opens the PR with the five points told to the owner. The user merges it.
