# M1-22a The Monster Records Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the four monsters of the Kennel Wood exist as content records, with their attacks, their names and the table their numbers come from, and the rules can say what each is at every level of its shift and what it costs. Nothing in play changes.

**Architecture:** two new content kinds in `src/Core/Monsters`: `MonsterTuningKind` (`monsters/tuning.json`, one object) and `MonstersKind` (`monsters/monsters.json`). Five weapon-attack records join `abilities/abilities.json`. `RulesContext` holds the tuning and finds a monster by its id. `Monsters.At` derives a monster's stat block, attacks, guile and tint at a level; `MonsterCost.Of` prices it. `content.CL122.ClassGatedContent` reads the new file. No `Unit` field, no spawn, no command and no state changes.

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), xUnit (`tests/Core.Tests`), JSON content (`content/`), a Godot 4 C# client (`dungeon-ttrpg/`, not touched).

**Base:** branch `m1-22a-monster-records`, HEAD `463431d` (`origin/main`). Rules 47 → **48**, save stays **33**, `GenVersion` stays 1. Core.Tests 10,502 → **10,760**; Analyzers.Tests 308, unchanged.

**Split of M1-22, six PRs** (decided by the lead under the owner's standing delegation): **22a (this plan, 9 tasks): the records; no Done-when box.** 22b: the bands, the guards, the level 0 waiver, power and the group rows (boxes 2, 4). 22c: the kit checks, `ThemeSix`, the AC envelope and the armour rules (boxes 1, 3, 5). 22d: the hounds in play (save 34). 22e: the armed foes in play (boxes 7, 9). 22f: the foe that Bar the Way stops, and the close (boxes 6, 8). Task 9 commits the split record, `docs/superpowers/specs/2027-01-01-m1-22-split-design.md`, which gives each carry of M1-22 its PR or its later step.

**Prototype:** every JSON row, text, test and rule below was built and passed, task by task, in a scratch clone of `463431d`, one commit a task, with the full Core.Tests suite at each commit; the document edits of Task 9 were applied there too. The build, the analyzer tests, the three generators, the Godot build and the AnalyzerSmoke failure were run on the last commit. Every mutation in the tables was run and fails at least one test.

**What a player sees:** nothing. Saves and command logs of rules 47 still load: rules 48 marks that the rules load more content, and the save version stays 33.

**Spec** (under `docs/superpowers/specs/` unless said otherwise):

| Short | File | Sections |
|---|---|---|
| ENM | `2026-11-16-enemies-design.md` | 5.1-5.5, 6.2, 7.1, 7.3, 9.1, 9.3, 10.1, 13.3, 15.1, 15.2, 17.1, 19.1 |
| W | `2026-11-17-weapons-design.md` | 15.1, 17, 17.10, 20.1, 21.1 rule 6 |
| AR | `2026-11-17-armour-design.md` | 12.1-12.3 |
| OD | `2026-12-09-open-decisions-rulings-design.md` | 1.2, 1.3, 7 item 5 |
| EP, RS, CL | `2026-11-21-encounter-placement-design.md`, `2026-11-21-run-structure-themes-design.md`, `2026-11-17-classes-concepts-design.md` | 6.17, 7.3; 8.4; 12.2 |
| RM, RMR | `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/README.md` | M1-22, M1-23, M1-24, M1-31, M1-33; the step notes |

## Global Constraints

- **Analyzers DUN001-DUN012 and warnings are errors** in `src/Core`: no `float`/`double`/`decimal`, no `System.Random`, no `Dictionary` or `HashSet`, no `GetHashCode`, no signed `/` (`IntMath.FloorDiv`), ordinal string compares and sorts only, no `#pragma`. Every public member has an XML doc comment.
- **Nothing in play changes.** No edit to `Unit`, `GameState`, `Engine`, `Resolution` or a seam (`WithMonsterProfiles`, `WithMonsterArmour`, `WithArmourTraining` stay as they are until M1-22d). `Snapshot.CurrentVersion` stays 33. If a replay or a persistence test fails for anything but the rules version, stop and report.
- **No tuning field ships without code that reads it.** An unknown JSON key is refused at load. A field of the design for a monster that a later step reads is refused by name, with that step.
- **Ids are snake_case content ids.** JSON rows and player texts are exact, byte for byte: a hash prefix that differs from the table below means that a JSON row, a text or a `WriteCanonical` body differs.
- **A record's refusal names its file, its `$.` path and the value.** The tests pin a part of each text; the tables of the tasks give the rest. Nothing that loads may throw `OverflowException` later: each number that a shift multiplies has an upper bound.
- **A task that changes what a type does also corrects its XML summary and comments,** in the same commit.
- **Diffs** have no context lines. `@@ -a,b +c,d @@` gives the place in the file before and after the task. Find a hunk with old lines by those lines; one with `-a,0` goes directly after line a.
- **Generated files are never edited by hand:** `src/Core/Content/ContentHashes.g.cs`, `src/Core/Random/StreamHandles.g.cs`, `content/naming/*.json`. Never run a generator or a build while tests run in the same tree. A generator says "Unchanged:" when the bytes stay as they are.
- **Never touch `dungeon-ttrpg/`,** above all `dungeon-ttrpg/addons/godot_ai`, which holds the user's uncommitted changes. Stage explicit paths only; never `git add -A`, `git add .` or `git commit -a`; never stash or restore. Never run `dotnet build-server shutdown`. Stop no process you did not start.
- British spelling, LF line endings. No document may say that the owner approved a point of this plan: write "decided by the lead under the owner's standing delegation".
- Every commit command below also takes a second `-m "Co-Authored-By: <your own model> <noreply@anthropic.com>"`.

### The verification set

Every task ends with this, from the repository root, in this order and never in parallel. The expected count and hashes are in the table.

```bash
dotnet run --project src/Sim -- content-hashes      # "Wrote" or "Unchanged:", with the three hashes
dotnet run --project src/Sim -- stream-handles      # "Unchanged: StreamHandles.g.cs from 42 stream rows."
dotnet build Dungeon.sln                            # 0 Warning(s), 0 Error(s)
dotnet test tests/Core.Tests --no-build --logger "trx;LogFileName=core.trx" --results-directory <a scratch folder>   # Failed: 0
dotnet test tests/Analyzers.Tests --no-build        # Failed: 0, Passed: 308
grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts   # no output, exit code 1
dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental   # 0 Warning(s), 0 Error(s)
dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj             # must FAIL with "error DUN001"
```

After the commit, run the two generators again, and `dotnet run --project src/Sim -- name-list` from Task 2 on ("2900 entries", "344 names"), then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'`: exit code 0.

| After task | base | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
|---|---|---|---|---|---|---|---|---|---|---|
| Core.Tests | 10,502 | 10,540 | 10,556 | 10,611 | 10,673 | 10,703 | 10,742 | 10,758 | 10,760 | 10,760 |
| manifest begins | `c58d84c4` | `b6cc79f2` | `ec84ef62` | `6ba87f76` | `6ba87f76` | `6ba87f76` | `d2d266f8` | = | = | = |
| display begins | `d09bae61` | `c9dc3d43` | `dd5b3940` | `4d7d33a8` | `4d7d33a8` | `4d7d33a8` | `5d4c518a` | = | = | = |
| genContent begins | `364abe53` | `ea58925c` | `ea58925c` | `40a3bd1d` | `40a3bd1d` | `40a3bd1d` | `40a3bd1d` | = | = | = |

The last line in full: `manifest d2d266f8b421966ce3520594b69e7ce3, display 5d4c518a65f144f10c349d1459ac0dc6, genContent 40a3bd1d70736f7cbd40b2e955118f0e`.

A **mutation check** makes one change to the code or content, rebuilds, sees the named test fail, and undoes the change. A change under `content/` needs `content-hashes` before the run and again after it is undone. The tables quote the prototype: if your code reads differently, make the change that has the same effect. A mutant that no test kills is a missing test or a needless line.

## Review Focus

Five ways this PR could be wrong while the ordinary tests still pass.

| # | Failure | Test | Task |
|---|---|---|---|
| 1 | A level of a shift has the wrong numbers, above all the die, which the spec said to keep | `MonsterShiftTests.The_numbers_of_each_legal_level`, 11 rows, one for each legal level of each record | 6 |
| 2 | A monster loads that cannot exist at a level of its shift, or whose numbers overflow there | `MonsterShiftTests.A_record_that_a_legal_level_breaks_is_refused`; the "at most" rows of `Tuning_refusals`, `Shape_refusals` and `Attack_and_loadout_refusals` | 1, 3, 4, 6 |
| 3 | A field or a value of a later step loads, or is refused as a typing error, so an author believes it works | `MonsterRecordTests.A_field_of_a_later_step_is_refused_by_name` (11 fields, three values each), `A_value_of_a_later_step_is_refused_by_name` (21 rows), `A_field_that_no_record_has_is_refused` | 4 |
| 4 | Generation reads a monster record or its tuning that its hash does not cover (the gear and the abilities that a record names are not covered: carried to M1-31) | `ContentHashTests.Exactly_these_files_are_read_by_generation`, `Editing_a_monster_or_its_tuning_changes_the_generation_hash`; `Every_field_of_a_record_is_in_the_canonical_bytes` and its tuning twin | 1, 3, 8 |
| 5 | A record names an ability or gear that does not fit it, and M1-22d finds out in play | `MonsterReferenceTests`, one failing row for each rule | 5 |

## The records

What was decided, with the numbers that come out. Every number equals the design's (synthesis 1.9).

| Record | Level: HP | First attack | Guile | Why |
|---|---|---|---|---|
| `monster.kennel_mastiff` | 0: 10; 1: 14; 2: 17 | d4+2; d4+3; d6+3; Bleeding 1 | 10 | ENM 17.1 brute: 130% of the row's HP and 120% of its damage, within the ±15% bands of ENM 6.2; Constitution main, so its attack is 1 lower |
| `monster.huntsman` | 1: 12; 2: 15 | d4+2; d6+2 | 12 | the row itself; AR 12.3's warhammer and shield; never level 0 (its AC 16 leaves the band) |
| `monster.poacher` | 0: 6; 1: 8; 2: 11 | d4+1; d4+2; d4+3 | 13 | ENM 17.1 marksman: 70% and 110%, within the bands; the sling's largest die is d4, so its flat is higher; the knife has the same numbers and rolls Strength 0 |
| `monster.whelp` | 0, 1, 2: 1 | d4+0 | 10 | OD ruling 3: minion, bite, AC 13 |

Costs of the placed groups (Task 7): patrol 7; guard post 10 + 2; K1 7 + 5; lair 10 + 3 + 3 at room level 2, 7 + 3 + 3 = 13 at room level 1.

## Plan calls

Every call is **decided by the lead under the owner's standing delegation**. The owner has ruled on none of them, and each can still be changed.

1. **The die follows the new level's row. This changes a line that was approved on 2026-12-09** (ENM 7.3: "the die is unchanged"). Kept, the level 2 Mastiff would deal 5.5 a hit, under the band's floor of 5.61; with the row's d6 it deals 6.5. The code of M1-16a (`MonsterWeapons.Die`, `NaturalDie`) takes the level, so play and check agree with no new field. The option without the change is a shift of [-1, 0] and a 13-point lair at room level 2 too. *If wrong:* one argument in `Monsters.At`, one record, one spec line.
2. **The lair at room level 1 costs 13 points.** OD section 7 item 5 left the pick to the owner at M1-22, so it is the first point told to the owner. Only M1-31's text changes here. *If wrong:* that text.
3. **The claw's Bleeding is 1.** At 2, the lair at room level 1 takes a level 1 hero of 18 HP and AC 11 from full to 0 HP in round 1 in 0.535% of fights, over the 0.5% row of ENM 6.4. *If wrong:* one number in one record.
4. **Folder `src/Core/Monsters`, namespace `Dungeon.Core.MonsterModel`,** as `ClassModel` and `AbilityModel`: the class `Monsters` needs a namespace of another name. *If wrong:* a rename.
5. **The tuning holds only what this PR reads:** `rows {level, hp, damageTenths, main, secondary}`, `roles {guile}`, `levelCost`. M1-22b adds the AC, attack and difficulty columns, the roles' percentages, the bands, the guards, the power band with the Mastiff's named exception, and the reference hero; M1-22c what its checks read. *If wrong:* fields move between two PRs.
6. **`Monsters.At` takes the rules, not the tuning alone.** A die needs the weapon's record and the weapon tuning. *If wrong:* one parameter.
7. **The ability records come before the monster records,** and each kind sets `ReadByGeneration` when it is made, so no commit has a monster that names a missing ability or a file that generation would read unhashed. The synthesis had both the other way. *If wrong:* nothing; an order of commits.
8. **A minion's HP of 1, guile of -2 and third of the cost are rules in code** (ENM 7.1, 13.3), beside the minion die, which is code already. A minion's role then sets neither. *If wrong:* three fields of the tuning.
9. **`uses`, `cooldown`, `readyAt` are refused as unknown keys,** since they are an ability's fields and not a monster's (ENM 9.3). `limited` and `bonus` are refused by name, for M1-23. *If wrong:* three rows of a table.
10. **`allowedAwareness` arrives with M2-17,** the step that implements EP-9; the synthesis said "M2". **`armour.metal` arrives with the rust rule** (AR 9.4, Later), its only reader; the synthesis named M2-10 in one place and the rust rule in another. *If wrong:* one string each.
11. **A record does not list what every monster may do** (ENM 5.5: Dash, Disengage, Dodge, Search; ENM 9.1: the opportunity attack). Shove, grapple, Hide and Frighten are listed when the kit has them. M1-22d grants the rest in code. *If wrong:* one refusal.
12. **At-wills may cost an attack, an action or nothing.** A bonus-action one is refused until M1-23. *If wrong:* one refusal.
13. **A natural attack declares the ability it rolls,** as a weapon's does (ENM 5.3), so the record shows it. The engine would take Strength without it. *If wrong:* one word in two records.
14. **The Poacher's knife rolls Strength** (ENM 17.1: weak in melee); **the Mastiff's main ability is Constitution,** which gives the brute's attack step without a free attack field (ENM 5.2). *If wrong:* a word each in a record.
15. **`abilities` has full names and a missing one is 0.** `main` and `secondary` name the two that follow the spread; ENM 19.1's sample had no field for them, nor for an attack's weapon and flat. The sample gets the built form. *If wrong:* a key's spelling.
16. **A loadout item with properties is refused.** Issue gear has none (ENM 15.1); the carried notable is M1-33's. A weapon that no attack uses is refused too. *If wrong:* one refusal.
17. **Themes and families are closed lists** (`theme.kennel_wood`; `hound`) until M2-11 has theme records. A typing error in either would otherwise load. *If wrong:* two lists.
18. **The loader looks at every level of the shift,** for what cannot exist at all: an ability outside -3 to 5, or no HP. Whether the numbers are in their bands is a check of M1-22b, and AC and Strength thresholds are M1-22c's. *If wrong:* the rule moves to a check.
19. **Some record fields load before a reader:** `speed`, `size`, `skills`, `armour`, `reaction` (M1-22d, M1-22e), `behaviour` (M1-23), `themes` and `family` (M1-31), `morale` (M2-10). They are fields of the enemies design's record (ENM 5.1, M1) and the loader cross-checks them. Their values are the lead's, but for what OD ruling 3 fixed for the Whelp. The rule "no field without a reader" is kept for the tuning. *If wrong:* columns move to the PR that reads them.
20. **Three names are new:** Hunting Maul, Hunting Sling, Hunting Knife, in name-list section B.8 as rows added by the lead under delegation. The loader needs an attack's name, since the preview and the log show it. Bite and Claw are on the list. RS 8.4 gives the Houndmaster, an M2 leader, a hunting knife that slashes, where the Poacher's is a dagger that pierces; M2-10 names or retypes one. *If wrong:* three strings and three rows.
21. **The test fixture `natural.bite` becomes `natural.test_bite`.** Content now has that id, and a fixture may not repeat one. *If wrong:* nothing.
22. **The costs are not stored and no unit has one yet.** M1-31 freezes a unit's cost at placement. ENM 10.1's budget and fill are M1-31's, and ENM 6.5 is M1-22b's. *If wrong:* nothing here.
23. **A monster's `reaction` is not read by `ClassGatedContent`.** No feature or option can link a reaction, so a failing fixture cannot be written. *If wrong:* one line.
24. **A flat scales by the row's damage per hit, in tenths.** ENM 7.3 names no column. The flat of the column's example would give the level 0 Mastiff d4+1 = 3.5, under its band's floor of 3.57. *If wrong:* one column of the tuning, and the flats of seven rows of a test.
25. **Values that no spec fixes are the lead's:** the trained saves (Huntsman Will; Mastiff, Poacher, Whelp Reflex), the skills, the Whelp's small size and natural offset -1, the Poacher written at level 2 with Wisdom second, and the Huntsman's Dexterity as its secondary ability, where AR 12.3 wrote `other` +1 (the same AC 16 at levels 1 and 2; ENM 5.3 wants the others at 0). *If wrong:* a word or a number in a record.
26. **The designed values of `behaviour` and `morale` are refused by name too,** as the roles and ranks are: `boss` and `fearless` for M1-24, the nine M2 profiles and `steady` for M2-10. One table holds every such value. *If wrong:* rows of a table.
27. **Upper bounds:** HP, and each number of the tuning that rises, at most 10,000; a flat at most 1,000; `speed` 3 to 8 (ENM 5.1's window for the derived speed, which armour can only lower). The first two keep a shift's product an `int`, so nothing that loads can overflow. *If wrong:* five constants.
28. **`genContentHash` covers the records and the tuning, not the gear and the abilities they name.** What generation reads in M1-31, the cost, needs no more. `earliestRoomLevel` will; M1-31's list says so. *If wrong:* more kinds are `ReadByGeneration` now.

## Carries out

Each goes into its step's section in Task 9, in the words given there.

- **To M1-23:** `readyAt`, `turnsTaken`, `uses`, `cooldown`; `limited`, with the ability that a shift of -2 drops (ENM 7.3), and `bonus`; the Mastiff's Charge, with a box; the first reader of `behaviour`.
- **To M1-24:** the rank `boss`, `signature`, the morale `fearless`, the behaviour `boss`; a boss's guile of +2, its HP from `hpByPartySize`, its authored cost; the claw's Bleeding of 1.
- **To M1-27:** the theme's id, `theme.kennel_wood`.
- **To M1-31:** the frozen cost; the 13-point lair, in its box; the first readers of `themes` and `family`; the files that `genContentHash` does not cover.
- **To M1-33:** `notableSlot`, `loadout.carried`.
- **To M2-10:** the other roles and behaviours, `steady`, elites and `promotable`, `traits`, `senses`, `mindless`, `concentrates`, the shield bash, the first reader of `morale`; the Houndmaster's knife; Flushing Shot, with a box.
- **To M2-11:** theme records in place of the closed list. **To M2-17:** `allowedAwareness`.
- **To Later:** `improvised` with Disarmed; `metal` with the rust rule.

The other carries of M1-22 (throw, Parry, Receive, the pike, property carriers and the rest) are written by the PR that the split record names. M1-22b also closes `defaultMonsterProfile`.

## File map

| File | Holds | Task |
|---|---|---|
| `content/monsters/tuning.json`, `src/Core/Monsters/MonsterTuning.cs` (new) | the target table, guile by role, the costs; their loader | 1 |
| `content/abilities/abilities.json`, `content/strings/en.json` | five attacks; all new names and texts | 2, 3, 6 |
| `content/monsters/monsters.json`, `src/Core/Monsters/MonsterDefinition.cs`, `MonstersKind.cs` (new) | the records, their type, their loader | 3-6 |
| `src/Core/Monsters/Monsters.cs` (new) | the numbers at a level | 6 |
| `src/Core/Monsters/MonsterCost.cs` (new) | the cost | 7 |
| `src/Core/Content/ContentKind.cs`, `src/Core/Effects/RulesContext.cs`, `src/Core/Run/Versions.cs` | the kinds, the rules' finders, rules 48 | 1, 3 |
| `src/Core/Validation/Checks/ClassChecks.cs` | `ClassGatedContent` reads monsters | 8 |
| `tests/Core.Tests/Monster{Tuning,Ability,Record,Reference,Shift,Cost}Tests.cs` (new) | their tests | 1-7 |
| `content/README.md`, `docs/roadmap/*.md`, two specs, `docs/superpowers/specs/2027-01-01-m1-22-split-design.md` (new) | the documents | 9 |

The test helpers used below exist: `ClassRecordKit.Swap(file, from, to)` (one edit of a repository file, which must match), `RefusedSaying(file, field, says, edits)` (the load fails at that file and path, with that text), `ItemFixtures.Repository()`, `RepositoryWith(edits)`, `EditedRepository(edits)`.

---

### Task 1: The monster tuning

**Files:**
- Create: `content/monsters/tuning.json`, `src/Core/Monsters/MonsterTuning.cs`, `tests/Core.Tests/MonsterTuningTests.cs`
- Modify: `src/Core/Content/ContentKind.cs`, `src/Core/Effects/RulesContext.cs`, `src/Core/Run/Versions.cs`, `tests/Core.Tests/{ArchitectureTests,ContentHashTests,RunConfigTests}.cs`

**Interfaces:**
- Produces (namespace `Dungeon.Core.MonsterModel`):

```csharp
public enum MonsterRole { Brute, Soldier, Marksman, Swarmer }
public sealed record MonsterRow(int Level, int Hp, int DamageTenths, int Main, int Secondary) : ICanonical;
public sealed record MonsterRoleTuning(MonsterRole Role, int Guile) : ICanonical;
public sealed record MonsterTuning(string File, ImmutableArray<MonsterRow> Rows, ImmutableArray<MonsterRoleTuning> Roles, ImmutableArray<int> LevelCost)
    : ContentRecord(File, RecordId)      // canonical fields: Id, Rows, Roles, LevelCost
{
    public const string RecordId = "monsterTuning";
    public const int MaxCostSpan = 3;
}
public sealed class MonsterTuningKind : ContentKind   // File = "monsters/tuning.json"; ArrayName "rows"; ReadByGeneration true; IdsAreContentIds stays false
// RulesContext:
public MonsterTuning? MonsterTuning { get; }          // null without the file
```

- [ ] **Step 1: Write the failing tests.** Create `tests/Core.Tests/MonsterTuningTests.cs`:

```csharp
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.MonsterModel;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 1: the monster tuning (<c>monsters/tuning.json</c>; ENM 5.3, 6.2, 10.1, 13.3).</summary>
public class MonsterTuningTests
{
    private const string File = MonsterTuningKind.File;

    private static MonsterTuning Tuning => Assert.Single(ItemFixtures.Repository().All<MonsterTuning>());

    // ENM 6.2's HP and damage columns and 5.3's spread, a level a row.
    [Fact]
    public void The_rows_are_the_target_table()
    {
        Assert.Equal(Enumerable.Range(0, 13), Tuning.Rows.Select(r => r.Level));
        Assert.Equal([9, 12, 15, 18, 22, 32, 36, 40, 46, 50, 54, 58, 62], Tuning.Rows.Select(r => r.Hp));
        Assert.Equal([35, 45, 55, 75, 85, 105, 125, 135, 155, 175, 185, 205, 225], Tuning.Rows.Select(r => r.DamageTenths));
        Assert.Equal([2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 5], Tuning.Rows.Select(r => r.Main));
        Assert.Equal([1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 4], Tuning.Rows.Select(r => r.Secondary));
    }

    [Fact]
    public void The_roles_and_the_costs_are_the_specs()
    {
        Assert.Equal(
            [(MonsterRole.Brute, -2), (MonsterRole.Soldier, 0), (MonsterRole.Marksman, 0), (MonsterRole.Swarmer, -2)],
            Tuning.Roles.Select(r => (r.Role, r.Guile)));
        Assert.Equal(Enum.GetValues<MonsterRole>(), Tuning.Roles.Select(r => r.Role)); // a role is its row's index
        Assert.Equal<int>([4, 5, 7, 10, 14, 20, 28], Tuning.LevelCost);
    }

    private const string Row1 = "{\"level\": 1, \"hp\": 12, \"damageTenths\": 45, \"main\": 2, \"secondary\": 1}";
    private const string Row3 = "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 3, \"secondary\": 2}";

    [Theory]
    [InlineData(Row1 + ",", "", "rows", "there are 12 rows")]
    [InlineData(Row1, "null", "rows[1]", "missing")]
    [InlineData("{\"level\": 1,", "{", "rows[1].level", "missing")]
    [InlineData("{\"level\": 1,", "{\"level\": 2,", "rows[1].level", "this is 1")]
    [InlineData("\"hp\": 12, ", "", "rows[1].hp", "missing")]
    [InlineData("\"hp\": 12,", "\"hp\": 9,", "rows[1].hp", "above 9 here")]
    [InlineData("\"hp\": 9,", "\"hp\": 0,", "rows[0].hp", "above 0 here")]
    [InlineData("\"hp\": 62", "\"hp\": 10001", "rows[12].hp", "at most 10000")]
    [InlineData("\"damageTenths\": 225", "\"damageTenths\": 10001", "rows[12].damageTenths", "at most 10000")]
    [InlineData("\"damageTenths\": 45", "\"damageTenths\": 35", "rows[1].damageTenths", "above 35 here")]
    [InlineData("\"damageTenths\": 35", "\"damageTenths\": 0", "rows[0].damageTenths", "above 0 here")]
    [InlineData("\"damageTenths\": 35", "\"damageTenths\": 3.5", "rows[0].damageTenths", "")]
    [InlineData(Row3, "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 1, \"secondary\": 0}", "rows[3].main", "it is 2 to 5 here")]
    [InlineData(Row3, "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 6, \"secondary\": 2}", "rows[3].main", "it is 2 to 5 here")]
    [InlineData(Row3, "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 3, \"secondary\": 3}", "rows[3].secondary", "below the main one")]
    [InlineData(Row3, "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 3, \"secondary\": 0}", "rows[3].secondary", "at least 1")]
    [InlineData(Row1, "{\"level\": 1, \"hp\": 12, \"damageTenths\": 45, \"main\": 2, \"secondary\": 1, \"ac\": 13}", "rows[1].ac", "")] // M1-22b adds it
    [InlineData("\"damageTenths\": 35, \"main\": 2, \"secondary\": 1", "\"damageTenths\": 35, \"main\": 2, \"secondary\": -1", "rows[0].secondary", "at least 0")]
    [InlineData(", \"swarmer\": {\"guile\": -2}", "", "roles.swarmer", "missing")]
    [InlineData("\"swarmer\": {\"guile\": -2}", "\"swarmer\": {}", "roles.swarmer.guile", "missing")]
    [InlineData("\"soldier\": {\"guile\": 0}", "\"soldier\": {\"guile\": 3}", "roles.soldier.guile", "it is -2 to 2")]
    [InlineData("\"soldier\": {\"guile\": 0}", "\"soldier\": {\"guile\": -3}", "roles.soldier.guile", "it is -2 to 2")]
    [InlineData("\"roles\": {", "\"roles\": {\"leader\": {\"guile\": 2}, ", "roles.leader", "")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, 5, 7, 10, 14, 20]", "levelCost", "there are 7, from -3 to +3")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, 5, 7, 10, 14, 20, 28, 40]", "levelCost", "there are 8 costs")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, 5, 5, 10, 14, 20, 28]", "levelCost[2]", "above 5 here")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[0, 5, 7, 10, 14, 20, 28]", "levelCost[0]", "above 0 here")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, 5, 7, 10, 14, 20, 10001]", "levelCost[6]", "at most 10000")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, null, 7, 10, 14, 20, 28]", "levelCost[1]", "missing")]
    public void Tuning_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    [Theory]
    [InlineData("{}", "rows")]
    [InlineData("{\"rows\": null}", "rows")]
    public void A_tuning_without_a_block_is_refused(string text, string field) =>
        RefusedSaying(File, "$." + field, "missing", (File, _ => text));

    [Theory]
    [InlineData("\"roles\": {\"brute\"", "roles")]
    [InlineData("\"levelCost\": [", "levelCost")]
    public void A_null_block_is_refused(string starts, string field) =>
        RefusedSaying(File, "$." + field, "missing", (File, text =>
        {
            int at = text.IndexOf(starts, StringComparison.Ordinal);
            int end = text.IndexOf('\n', at);
            return text[..at] + $"\"{field}\": null" + (text[end - 1] == ',' ? "," : "") + text[end..];
        }));

    [Fact]
    public void Every_field_of_the_tuning_is_in_the_canonical_bytes()
    {
        var t = Tuning;
        var row = t.Rows[0];
        MonsterTuning[] others =
        [
            .. new[] { row with { Level = 9 }, row with { Hp = 1 }, row with { DamageTenths = 1 }, row with { Main = 1 }, row with { Secondary = 0 } }
                .Select(r => t with { Rows = t.Rows.SetItem(0, r) }),
            t with { Roles = t.Roles.SetItem(0, new MonsterRoleTuning(MonsterRole.Soldier, -2)) },
            t with { Roles = t.Roles.SetItem(0, new MonsterRoleTuning(MonsterRole.Brute, -1)) },
            t with { LevelCost = t.LevelCost.SetItem(0, 3) },
        ];
        Assert.Equal(others.Length + 1, others.Append(t).Select(o => Digest.Of(o)).Distinct().Count());
    }

    [Fact]
    public void The_tuning_kind_is_one_object_that_generation_reads()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is MonsterTuningKind);
        Assert.Equal((File, false, true), (kind.FileName, kind.IdsAreContentIds, kind.ReadByGeneration));
    }

    [Fact]
    public void The_rules_hold_the_tuning_and_none_without_its_file()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());
        Assert.NotNull(rules.MonsterTuning);
        Assert.Same(rules.MonsterTuning, rules.WithActionsPerTurn(2).MonsterTuning); // the copy constructor carries it
        Assert.Contains(File, RulesContext.ContentFiles);
        Assert.Null(RulesContext.Empty.MonsterTuning);
    }
}
```

Change the three tests that count files and versions:

```diff
=== tests/Core.Tests/ArchitectureTests.cs
@@ -218 +218 @@
-        Assert.Equal(19, files.Count);
+        Assert.Equal(20, files.Count);
=== tests/Core.Tests/ContentHashTests.cs
@@ -76 +76 @@
-    public void Exactly_the_stream_registry_is_read_by_generation()
+    public void Exactly_these_files_are_read_by_generation()
@@ -78,2 +78,3 @@
-        // Plan call 9: genContentHash covers registry/streams.json and nothing else.
-        Assert.Equal(["registry/streams.json"], ContentKinds.All.Where(k => k.ReadByGeneration).Select(k => k.FileName));
+        // Plan call 9 of M1-05: genContentHash covers what generation reads: the stream registry and, since M1-22a, the monster
+        // tuning (OD-26), which no generation stage reads before M1-31.
+        Assert.Equal(["monsters/tuning.json", "registry/streams.json"], ContentKinds.All.Where(k => k.ReadByGeneration).Select(k => k.FileName));
=== tests/Core.Tests/RunConfigTests.cs
@@ -195 +195 @@
-    public void Gen_version_is_one_and_rules_version_is_forty_seven()
+    public void Gen_version_is_one_and_rules_version_is_forty_eight()
@@ -199,2 +199,2 @@
-        // M1-21f: a dead foe pays experience, and a level-up may follow.
-        Assert.Equal(47, RulesVersion.Current);
+        // M1-22a: the rules load the monster records.
+        Assert.Equal(48, RulesVersion.Current);
```

- [ ] **Step 2: Run them.** `dotnet build Dungeon.sln` fails: `MonsterTuning` and `MonsterTuningKind` do not exist.

- [ ] **Step 3: Write the content.** `content/monsters/tuning.json`. The HP and the damage per hit are ENM 6.2's columns (4.5 is 45), the abilities ENM 5.3's, the guile ENM 13.3's, the costs ENM 10.1's.

```json
{
  "rows": [
    {"level": 0, "hp": 9, "damageTenths": 35, "main": 2, "secondary": 1},
    {"level": 1, "hp": 12, "damageTenths": 45, "main": 2, "secondary": 1},
    {"level": 2, "hp": 15, "damageTenths": 55, "main": 2, "secondary": 1},
    {"level": 3, "hp": 18, "damageTenths": 75, "main": 3, "secondary": 2},
    {"level": 4, "hp": 22, "damageTenths": 85, "main": 3, "secondary": 2},
    {"level": 5, "hp": 32, "damageTenths": 105, "main": 3, "secondary": 2},
    {"level": 6, "hp": 36, "damageTenths": 125, "main": 4, "secondary": 3},
    {"level": 7, "hp": 40, "damageTenths": 135, "main": 4, "secondary": 3},
    {"level": 8, "hp": 46, "damageTenths": 155, "main": 4, "secondary": 3},
    {"level": 9, "hp": 50, "damageTenths": 175, "main": 5, "secondary": 4},
    {"level": 10, "hp": 54, "damageTenths": 185, "main": 5, "secondary": 4},
    {"level": 11, "hp": 58, "damageTenths": 205, "main": 5, "secondary": 4},
    {"level": 12, "hp": 62, "damageTenths": 225, "main": 5, "secondary": 4}
  ],
  "roles": {"brute": {"guile": -2}, "soldier": {"guile": 0}, "marksman": {"guile": 0}, "swarmer": {"guile": -2}},
  "levelCost": [4, 5, 7, 10, 14, 20, 28]
}
```

- [ ] **Step 4: Write the loader,** in the form of `InventoryKind` and `WeaponsKind` (one object, read as one record; a strict DTO with nullable members). Each row is read in the order level, main, secondary, hp, damageTenths. Before row 0 every column counts as 0, so row 0's `main` is 0 to 5 and its `secondary` at least 0.

| Refused at | When | Text |
|---|---|---|
| `$.rows`, `$.roles`, `$.levelCost`, any key | absent or null | `ContentJson.Need`'s "missing" |
| `$.rows` | not 13 rows | `there are 12 rows; there is one for each level 0 to 12.` |
| `$.rows[i].level` | not `i` | `the level is 2; the rows are the levels in order, and this is 1.` |
| `$.rows[i].main` | below the row before, or above `UnitStats.MaxAbility` | `the main ability is 1; it is 2 to 5 here.` |
| `$.rows[i].secondary` | below the row before, or not below `main` | `the secondary ability is 3; it is at least 1 and below the main one here.` |
| `$.rows[i].hp`, `.damageTenths`, `$.levelCost[i]` | not above the one before (0 before the first) | `the value is 9; it is above 9 here.` |
| the same | above 10000 | `the value is 10001; it is at most 10000.` |
| `$.roles.<role>.guile` | outside -2 to 2 | `the adjustment is 3; it is -2 to 2.` |
| `$.levelCost` | not 7 | `there are 6 costs; there are 7, from -3 to +3 levels.` |

The canonical bytes decide the hashes. Write exactly these, the first two as `public void`, the last as `public override void`:

```csharp
// MonsterRow
w.BeginRecord(5); w.Int32(0, Level); w.Int32(1, Hp); w.Int32(2, DamageTenths); w.Int32(3, Main); w.Int32(4, Secondary); w.EndRecord();
// MonsterRoleTuning
w.BeginRecord(2); w.Enum(0, Role); w.Int32(1, Guile); w.EndRecord();
// MonsterTuning
w.BeginRecord(4);
w.String(0, Id);
w.List(1, Rows, (iw, row) => iw.Record(0, row));
w.List(2, Roles, (iw, role) => iw.Record(0, role));
w.List(3, LevelCost, (iw, cost) => iw.Int32(0, cost));
w.EndRecord();
```

- [ ] **Step 5: Wire it.** `ContentKinds.All` gets `new MonsterTuningKind()` after `new WeaponsKind()`. That list and `RulesContext.ContentFiles` are in ordinal order of the file name, and tests assert it. `RulesContext`:

```diff
=== src/Core/Effects/RulesContext.cs
@@ -11,0 +12 @@
+using Dungeon.Core.MonsterModel;
@@ -105 +106,2 @@
-        ImmutableArray<KitDefinition> kits)
+        ImmutableArray<KitDefinition> kits,
+        MonsterTuning? monsterTuning)
@@ -134,0 +137 @@
+        MonsterTuning = monsterTuning;
@@ -170,0 +174 @@
+        MonsterTuning = other.MonsterTuning;
@@ -203 +207,2 @@
-        ImmutableArray<KitDefinition>.Empty);
+        ImmutableArray<KitDefinition>.Empty,
+        monsterTuning: null);
@@ -229,0 +235 @@
+            MonsterTuningKind.File,
@@ -311 +317,2 @@
-            content.All<KitDefinition>());
+            content.All<KitDefinition>(),
+            content.Find<MonsterTuning>(MonsterTuning.RecordId));
@@ -741,0 +749,5 @@
+    /// <summary>
+    /// The monster tuning: the loaded <c>monsters/tuning.json</c> (ENM 6.2, 10.1, 13.3), or null without the file.
+    /// </summary>
+    public MonsterTuning? MonsterTuning { get; }
+
```

`src/Core/Run/Versions.cs`: `RulesVersion.Current = 48`, and in its summary, directly before "Version 47 (M1-21f):", the text `Version 48 (M1-22a): the monster records, their tuning and their attack abilities are content that the rules load; no command reads them, so nothing in play changes. `

- [ ] **Step 6: Run the verification set.** Core.Tests 10,540.

- [ ] **Step 7: Mutations.**

| Change in `MonsterTuningKind` | Fails |
|---|---|
| the row count, the level order, either bound of `main`, either bound of `secondary` (`>=` to `>`), `hp` or `damageTenths` compared with 0, the rising rule without "above", the bound of 10000, the baseline of row 0, either bound of guile, either side of the cost count | `Tuning_refusals`, the row with that field |
| `ReadByGeneration` false | `The_tuning_kind_is_one_object_that_generation_reads`, `ContentHashTests` |
| `RulesContext`: the copy constructor drops the tuning | `The_rules_hold_the_tuning_and_none_without_its_file` |
| `RulesContext.ContentFiles` without the file | `ArchitectureTests` |

- [ ] **Step 8: Commit.**

```bash
git add content/monsters/tuning.json src/Core/Monsters/MonsterTuning.cs src/Core/Content/ContentKind.cs src/Core/Content/ContentHashes.g.cs src/Core/Effects/RulesContext.cs src/Core/Run/Versions.cs tests/Core.Tests/MonsterTuningTests.cs tests/Core.Tests/ArchitectureTests.cs tests/Core.Tests/ContentHashTests.cs tests/Core.Tests/RunConfigTests.cs
git commit -m "The monster tuning, and its kind"
```

---

### Task 2: The attack abilities and their names

**Files:**
- Create: `tests/Core.Tests/MonsterAbilityTests.cs`
- Modify: `content/abilities/abilities.json`, `content/strings/en.json`, `docs/superpowers/specs/2026-11-24-naming-pass-name-list.md`, `content/naming/name_list.json` (generated), `tests/Core.Tests/{AbilityChecksTests,ClassCheckTests,NameListExporterTests,WeaponFixtures}.cs`

**Interfaces:**
- Produces: the ability ids `atk.huntsman_maul`, `atk.poacher_knife`, `atk.poacher_sling`, `natural.bite`, `natural.claw`, each `WeaponAttack` with a `DeclaredAbility`; the strings `ability.<id>.name`.

- [ ] **Step 1: Write the failing tests.** Create `tests/Core.Tests/MonsterAbilityTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Content;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 2: the attack records of the Kennel Wood's four monsters (ENM 5.3, 5.4; W 17.10, 20.1), and their names.</summary>
public class MonsterAbilityTests
{
    private static readonly string[] Ids =
        ["atk.huntsman_maul", "atk.poacher_knife", "atk.poacher_sling", "natural.bite", "natural.claw"];

    public static TheoryData<string> AllIds => [.. Ids];

    private static AbilityDefinition Ability(string id) => ItemFixtures.Repository().Find<AbilityDefinition>(id)!;

    // The weapon or the natural block gives the die, the type and the reach, and the monster's row the flat (ENM 5.3), so a record
    // has no damage part, no range and no number of its own.
    [Theory]
    [MemberData(nameof(AllIds))]
    public void Each_record_is_an_at_will_weapon_attack_of_one_attack(string id)
    {
        var a = Ability(id);
        Assert.Equal((AbilityKind.AtWill, new AbilityCost(CostKind.Attack), true, true), (a.Kind, a.Cost, a.WeaponAttack, a.CombatOnly));
        Assert.Equal(new TargetSpec(TargetShape.Single, 0, 1, 0, false), a.Target);
        Assert.Equal((null, null, null), (a.Pool, a.Resolve, a.Reaction));
        Assert.Empty(a.Damage);
        Assert.Empty(a.ForcedMovement);
    }

    // ENM 5.3: each monster at-will declares its attack ability. The knife rolls Strength: the Poacher's weak melee, and no Exploit.
    [Theory]
    [InlineData("atk.huntsman_maul", Stats.Ability.Strength)]
    [InlineData("atk.poacher_knife", Stats.Ability.Strength)]
    [InlineData("atk.poacher_sling", Stats.Ability.Dexterity)]
    [InlineData("natural.bite", Stats.Ability.Strength)]
    [InlineData("natural.claw", Stats.Ability.Strength)]
    public void Each_record_declares_the_ability_it_rolls(string id, Ability rolls) => Assert.Equal(rolls, Ability(id).DeclaredAbility);

    /// <summary>W 17.10: the claw applies Bleeding on a hit, value 1 and for the condition's own time; no other record applies anything.</summary>
    [Fact]
    public void Only_the_claw_applies_a_condition()
    {
        Assert.Equal<AbilityEffect>([new AbilityEffect("cond.bleeding", 1, null, 0)], Ability("natural.claw").Effects);
        Assert.All(Ids.Where(id => id != "natural.claw"), id => Assert.Empty(Ability(id).Effects));
    }

    [Theory]
    [InlineData("atk.huntsman_maul", "Hunting Maul")]
    [InlineData("atk.poacher_knife", "Hunting Knife")]
    [InlineData("atk.poacher_sling", "Hunting Sling")]
    [InlineData("natural.bite", "Bite")]
    [InlineData("natural.claw", "Claw")]
    public void Each_record_has_its_name(string id, string name)
    {
        var set = ItemFixtures.Repository();
        var entry = set.Find<StringEntry>($"ability.{id}.name")!;
        Assert.Equal((name, StringField.Name), (entry.Text, entry.Field));
        Assert.Contains(set.All<NameListRecord>(), r => r.Name == name || r.Name.StartsWith(name + " (", StringComparison.Ordinal));
    }
}
```

- [ ] **Step 2: Run them.** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~MonsterAbilityTests"`: all 16 fail, as there is no such record.

- [ ] **Step 3: Write the content.** In `content/abilities/abilities.json`, directly before the row `react.interpose`:

```json
  {"id": "atk.huntsman_maul", "kind": "atWill", "cost": "attack", "target": {"shape": "single"}, "weaponAttack": true, "ability": "strength", "combatOnly": true},
  {"id": "atk.poacher_knife", "kind": "atWill", "cost": "attack", "target": {"shape": "single"}, "weaponAttack": true, "ability": "strength", "combatOnly": true},
  {"id": "atk.poacher_sling", "kind": "atWill", "cost": "attack", "target": {"shape": "single"}, "weaponAttack": true, "ability": "dexterity", "combatOnly": true},
  {"id": "natural.bite", "kind": "atWill", "cost": "attack", "target": {"shape": "single"}, "weaponAttack": true, "ability": "strength", "combatOnly": true},
  {"id": "natural.claw", "kind": "atWill", "cost": "attack", "target": {"shape": "single"}, "weaponAttack": true, "ability": "strength", "effects": [{"condition": "cond.bleeding", "value": 1}], "combatOnly": true},
```

In `content/strings/en.json`, directly before `ability.react.interpose.name`:

```json
    {"key": "ability.atk.huntsman_maul.name", "text": "Hunting Maul", "field": "name"},
    {"key": "ability.atk.poacher_knife.name", "text": "Hunting Knife", "field": "name"},
    {"key": "ability.atk.poacher_sling.name", "text": "Hunting Sling", "field": "name"},
    {"key": "ability.natural.bite.name", "text": "Bite", "field": "name"},
    {"key": "ability.natural.claw.name", "text": "Claw", "field": "name"},
```

- [ ] **Step 4: The name list.** In `2026-11-24-naming-pass-name-list.md`: line 8, `three added by the lead under delegation (Patch Up, Onslaught and Bar the Way, 2026-12-24)` becomes `six added by the lead under delegation (Patch Up, Onslaught and Bar the Way, 2026-12-24; Hunting Maul, Hunting Sling and Hunting Knife, 2027-01-01)`; the heading `#### B.8 weapons (174)` becomes `(177)`; after the row of Receive in B.8:

```markdown
- Hunting Maul · ability · approved-final · **final as written** (added 2027-01-01 by the lead under delegation; M1-22a)
- Hunting Sling · ability · approved-final · **final as written** (added 2027-01-01 by the lead under delegation; M1-22a)
- Hunting Knife · ability · approved-final · **final as written** (added 2027-01-01 by the lead under delegation; M1-22a)
```

Run `dotnet run --project src/Sim -- name-list`: 2900 entries, 344 retired names.

- [ ] **Step 5: The tests that the new rows move.** The fixture id changes because content has it now; the index changes because the appended test records stand five rows later.

```diff
=== tests/Core.Tests/AbilityChecksTests.cs
@@ -152 +152 @@
-        Assert.Equal((AbilitiesFile, "$.abilities[24].target"), (failure.File, failure.Field));
+        Assert.Equal((AbilitiesFile, "$.abilities[29].target"), (failure.File, failure.Field));
=== tests/Core.Tests/ClassCheckTests.cs
@@ -139 +139 @@
-                new MissingRestDefensiveToolCheck(), Abilities, "$.abilities[24].heal.permille",
+                new MissingRestDefensiveToolCheck(), Abilities, "$.abilities[29].heal.permille",
@@ -255,3 +255,3 @@
-    [InlineData("[2, 1, 2]", 1, "$.abilities[24].pool.count", "holds 1 at level 2")]
-    [InlineData("[2, 2, 1]", 1, "$.abilities[24].pool.count", "holds 1 at level 3")]
-    [InlineData("[1, 2, 2]", 1, "$.abilities[24].pool.count", "holds 1 at level 1")]
+    [InlineData("[2, 1, 2]", 1, "$.abilities[29].pool.count", "holds 1 at level 2")]
+    [InlineData("[2, 2, 1]", 1, "$.abilities[29].pool.count", "holds 1 at level 3")]
+    [InlineData("[1, 2, 2]", 1, "$.abilities[29].pool.count", "holds 1 at level 1")]
@@ -280 +280 @@
-            Enumerable.Repeat("$.abilities[24].pool.count", failures),
+            Enumerable.Repeat("$.abilities[29].pool.count", failures),
=== tests/Core.Tests/NameListExporterTests.cs
@@ -21 +21 @@
-        Assert.Equal(2897, entries.Length);
+        Assert.Equal(2900, entries.Length);
@@ -34,2 +34,3 @@
-        // Held Ground, Receive (open questions ruling 2), and M1-19a's Patch Up, Onslaught and Bar the Way
-        Assert.Equal(5, Entries.Value.Count(e => e.Note is not null));
+        // Held Ground, Receive (open questions ruling 2), M1-19a's Patch Up, Onslaught and Bar the Way, and M1-22a's three
+        // Hunting weapons
+        Assert.Equal(8, Entries.Value.Count(e => e.Note is not null));
@@ -48 +49 @@
-                ["final"] = 2514,
+                ["final"] = 2517,
=== tests/Core.Tests/WeaponFixtures.cs
@@ -118,2 +118,2 @@
-    /// <summary>A natural attack record (ruling 1): <c>natural.bite</c>, no declared ability, so Strength.</summary>
-    public static readonly AbilityDefinition NaturalBite = MonsterAttack("natural.bite", null);
+    /// <summary>A natural attack record (ruling 1): <c>natural.test_bite</c>, no declared ability, so Strength.</summary>
+    public static readonly AbilityDefinition NaturalBite = MonsterAttack("natural.test_bite", null);
```

- [ ] **Step 6: Run the verification set.** Core.Tests 10,556.

- [ ] **Step 7: Mutations** (in content, with `content-hashes` after each).

| Change | Fails |
|---|---|
| the knife declares `dexterity`; the bite declares nothing | `Each_record_declares_the_ability_it_rolls` |
| the claw's Bleeding is 2 | `Only_the_claw_applies_a_condition` |
| the maul costs `action` | `Each_record_is_an_at_will_weapon_attack_of_one_attack` |
| "Hunting Maul" reads "Hunting Hammer" | `Each_record_has_its_name` |

- [ ] **Step 8: Commit.**

```bash
git add content/abilities/abilities.json content/strings/en.json content/naming/name_list.json src/Core/Content/ContentHashes.g.cs docs/superpowers/specs/2026-11-24-naming-pass-name-list.md tests/Core.Tests/MonsterAbilityTests.cs tests/Core.Tests/AbilityChecksTests.cs tests/Core.Tests/ClassCheckTests.cs tests/Core.Tests/NameListExporterTests.cs tests/Core.Tests/WeaponFixtures.cs
git commit -m "The monsters' attack abilities, and their names"
```

---

### Task 3: The monster records

**Files:**
- Create: `content/monsters/monsters.json`, `src/Core/Monsters/MonsterDefinition.cs`, `src/Core/Monsters/MonstersKind.cs`, `tests/Core.Tests/MonsterRecordTests.cs`
- Modify: `content/strings/en.json`, `src/Core/Content/ContentKind.cs`, `src/Core/Effects/RulesContext.cs`, `src/Core/Validation/INamedRecordSource.cs` (summary), `tests/Core.Tests/{ArchitectureTests,ClassNameTests,ContentHashTests}.cs`

**Interfaces:**
- Consumes: `MonsterRole` (Task 1); the ids of Task 2; `UnitRank`, `UnitSize`, `UnitStats`, `NaturalAttack(DamageType Type, int Reach)`, `MonsterWeapons.NaturalPrefix`, `Armour.NaturalOffsetMin/Max`.
- Consumes, for the loader, whose texts the tests pin:
  - `ContentJson.Need` ("missing"), `Item`, `Member`, `Id` and `ParseLowerEnum<T>` (`unknown MonsterRole "tank".`);
  - `ItemsKind.PrefixedId(file, field, text, prefix)` for the record's id (`monster.`) and each loadout id (`item.`);
  - in `ClassJson`, which is in `src/Core/Classes/ClassEffectKinds.cs`: `Ids(file, field, items, prefix)` for `atWills` (prefix "") and `themes` (prefix `theme.`), which refuses a repeat as `"x" appears twice.`; `Enums<Skill>` and `Distinct` for the skills; `Token(value)` for a lower-camel enum name in a text; `NeedString`; `Named(set, file, at, id, "enemy type")` for `NamedRecords`, over `set.RecordsIn(FileName)` in file order.
- Produces:

```csharp
public enum SpreadSlot { Main, Secondary, Other }
public enum MonsterWeapon { MainHand, Spare }
public enum MonsterBehaviour { Charger, Holder, Kiter, Mob }
public enum MonsterMorale { Skittish, Normal }
public sealed record MonsterAttack(string Ability, int Flat, MonsterWeapon? Item, NaturalAttack? Natural) : ICanonical;
public sealed record MonsterLoadout(string MainHand, string? OffHand, string? Spare, string? Armour) : ICanonical
{
    public string? this[MonsterWeapon weapon] { get; }
}
public sealed record MonsterDefinition(
    string File, string Id, int NativeLevel, int ShiftMin, int ShiftMax, MonsterRole Role, UnitRank Rank, Abilities Abilities,
    Ability Main, Ability Secondary, SpreadSlot DexSlot, int Hp, Save TrainedSave, ImmutableArray<Skill> Skills, int Speed, UnitSize Size,
    int? NaturalArmour, ImmutableArray<MonsterAttack> Attacks, ImmutableArray<string> AtWills, string? Reaction, MonsterLoadout? Loadout,
    MonsterBehaviour Behaviour, MonsterMorale Morale, ImmutableArray<string> Themes, string? Family) : ContentRecord(File, Id);
    // the canonical bytes are in Step 4
public sealed class MonstersKind : ContentKind, INamedRecordSource   // File = "monsters/monsters.json"; ArrayName "monsters"; category "enemy type";
                                                                     // IdsAreContentIds and ReadByGeneration true
// RulesContext:
public MonsterDefinition? FindMonster(string id);
```

- [ ] **Step 1: Write the failing tests.** Create `tests/Core.Tests/MonsterRecordTests.cs`:

```csharp
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.MonsterModel;
using Dungeon.Core.Stats;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 3: the monster records (<c>monsters/monsters.json</c>; ENM 5.1, 19.1): what they hold, and what the file refuses.</summary>
public class MonsterRecordTests
{
    private const string File = MonstersKind.File;
    private const string Strings = "strings/en.json";

    private static MonsterDefinition Monster(string id) => ItemFixtures.Repository().Find<MonsterDefinition>(id)!;

    // --- The four records ---

    [Fact]
    public void The_Kennel_Wood_has_four_monsters() =>
        Assert.Equal(
            ["monster.huntsman", "monster.kennel_mastiff", "monster.poacher", "monster.whelp"],
            ItemFixtures.Repository().All<MonsterDefinition>().Select(m => m.Id));

    [Fact]
    public void The_Kennel_Mastiff()
    {
        var m = Monster("monster.kennel_mastiff");
        Assert.Equal((1, -1, 1, MonsterRole.Brute, UnitRank.Standard), (m.NativeLevel, m.ShiftMin, m.ShiftMax, m.Role, m.Rank));
        Assert.Equal(
            (new Abilities(1, 0, 2, 0, 0, 0), Ability.Constitution, Ability.Strength, SpreadSlot.Other), (m.Abilities, m.Main, m.Secondary, m.DexSlot));
        Assert.Equal((14, Save.Reflex, 6, UnitSize.Medium), (m.Hp, m.TrainedSave, m.Speed, m.Size));
        Assert.Equal<Skill>([Skill.Athletics, Skill.Perception], m.Skills);
        Assert.Equal((-2, null), (m.NaturalArmour, m.Loadout));
        Assert.Equal<MonsterAttack>([new("natural.claw", 3, null, new NaturalAttack(DamageType.Slashing, 1))], m.Attacks);
        Assert.Equal<string>(["natural.claw", "act.shove", "act.shove_prone"], m.AtWills);
        Assert.Null(m.Reaction);
        Assert.Equal((MonsterBehaviour.Charger, MonsterMorale.Skittish, "hound"), (m.Behaviour, m.Morale, m.Family));
    }

    [Fact]
    public void The_Huntsman()
    {
        var m = Monster("monster.huntsman");
        Assert.Equal((1, 0, 1, MonsterRole.Soldier, UnitRank.Standard), (m.NativeLevel, m.ShiftMin, m.ShiftMax, m.Role, m.Rank));
        Assert.Equal(
            (new Abilities(2, 1, 0, 0, 0, 0), Ability.Strength, Ability.Dexterity, SpreadSlot.Secondary), (m.Abilities, m.Main, m.Secondary, m.DexSlot));
        Assert.Equal((12, Save.Will, 6, UnitSize.Medium), (m.Hp, m.TrainedSave, m.Speed, m.Size));
        Assert.Equal<Skill>([Skill.Athletics, Skill.Perception], m.Skills);
        Assert.Null(m.NaturalArmour);
        Assert.Equal(new MonsterLoadout("item.weapon.warhammer", "item.shield.shield", null, "item.armour.chain_shirt"), m.Loadout);
        Assert.Equal<MonsterAttack>([new("atk.huntsman_maul", 2, MonsterWeapon.MainHand, null)], m.Attacks);
        Assert.Equal<string>(["atk.huntsman_maul", "act.shove", "act.shove_prone"], m.AtWills);
        Assert.Equal("react.interpose", m.Reaction);
        Assert.Equal((MonsterBehaviour.Holder, MonsterMorale.Normal, null), (m.Behaviour, m.Morale, m.Family));
    }

    [Fact]
    public void The_Poacher()
    {
        var m = Monster("monster.poacher");
        Assert.Equal((2, -2, 0, MonsterRole.Marksman, UnitRank.Standard), (m.NativeLevel, m.ShiftMin, m.ShiftMax, m.Role, m.Rank));
        Assert.Equal(
            (new Abilities(0, 2, 0, 0, 1, 0), Ability.Dexterity, Ability.Wisdom, SpreadSlot.Main), (m.Abilities, m.Main, m.Secondary, m.DexSlot));
        Assert.Equal((11, Save.Reflex, 6, UnitSize.Medium), (m.Hp, m.TrainedSave, m.Speed, m.Size));
        Assert.Equal<Skill>([Skill.Perception], m.Skills);
        Assert.Null(m.NaturalArmour); // and no armour in the loadout: unarmoured
        Assert.Equal(new MonsterLoadout("item.weapon.sling", null, "item.weapon.dagger", null), m.Loadout);
        Assert.Equal<MonsterAttack>(
            [new("atk.poacher_sling", 3, MonsterWeapon.MainHand, null), new("atk.poacher_knife", 3, MonsterWeapon.Spare, null)], m.Attacks);
        Assert.Equal<string>(["atk.poacher_sling", "atk.poacher_knife"], m.AtWills);
        Assert.Null(m.Reaction);
        Assert.Equal((MonsterBehaviour.Kiter, MonsterMorale.Normal, null), (m.Behaviour, m.Morale, m.Family));
    }

    [Fact]
    public void The_Whelp()
    {
        var m = Monster("monster.whelp");
        Assert.Equal((1, -1, 1, MonsterRole.Swarmer, UnitRank.Minion), (m.NativeLevel, m.ShiftMin, m.ShiftMax, m.Role, m.Rank));
        Assert.Equal(
            (new Abilities(2, 1, 0, 0, 0, 0), Ability.Strength, Ability.Dexterity, SpreadSlot.Secondary), (m.Abilities, m.Main, m.Secondary, m.DexSlot));
        Assert.Equal((1, Save.Reflex, 6, UnitSize.Small), (m.Hp, m.TrainedSave, m.Speed, m.Size));
        Assert.Empty(m.Skills);
        Assert.Equal((-1, null), (m.NaturalArmour, m.Loadout));
        Assert.Equal<MonsterAttack>([new("natural.bite", 0, null, new NaturalAttack(DamageType.Piercing, 1))], m.Attacks);
        Assert.Equal<string>(["natural.bite"], m.AtWills);
        Assert.Null(m.Reaction);
        Assert.Equal((MonsterBehaviour.Mob, MonsterMorale.Skittish, "hound"), (m.Behaviour, m.Morale, m.Family));
    }

    [Fact]
    public void Each_is_of_the_Kennel_Wood() =>
        Assert.All(ItemFixtures.Repository().All<MonsterDefinition>(), m => Assert.Equal<string>(["theme.kennel_wood"], m.Themes));

    // --- Names ---

    [Fact]
    public void The_kind_names_its_records()
    {
        var names = ((INamedRecordSource)ContentKinds.All.Single(k => k is MonstersKind)).NamedRecords(ItemFixtures.Repository());
        Assert.Equal(["Huntsman", "Kennel Mastiff", "Poacher", "Whelp"], names.Select(n => n.DisplayName));
        Assert.All(names, n => Assert.Equal(("enemy type", false), (n.Category, n.Internal)));
        Assert.Equal((File, "$.monsters[1].id", "monster.kennel_mastiff.name"), (names[1].File, names[1].Field, names[1].DisplayKey));
    }

    [Fact]
    public void Each_name_is_the_name_lists_enemy_type()
    {
        var set = ItemFixtures.Repository();
        Assert.All(
            set.All<MonsterDefinition>(),
            m => Assert.Contains(set.All<NameListRecord>(), r => r.Name == set.Find<StringEntry>(m.Id + ".name")!.Text && r.Category == "enemy type"));
    }

    [Fact]
    public void A_retired_enemy_name_on_a_monster_fails_V24()
    {
        Assert.Contains(File, new NameRegistryCheck().Reads);
        var failure = Assert.Single(new R2RetiredReusedCheck().Run(ItemFixtures.RepositoryWith(Swap(Strings, "\"Poacher\"", "\"Doppel\""))));
        Assert.Equal((File, "$.monsters[2].id"), (failure.File, failure.Field));
    }

    [Theory]
    [InlineData("{\"key\": \"monster.whelp.name\", \"text\": \"Whelp\", \"field\": \"name\"},", "")]
    [InlineData("\"text\": \"Whelp\", \"field\": \"name\"", "\"text\": \"Whelp\", \"field\": \"line\"")]
    public void A_monster_without_its_name_is_refused(string from, string to) =>
        RefusedSaying(File, "$.monsters[3].id", "there is no name string \"monster.whelp.name\"", Swap(Strings, from, to));

    // --- The refusals of the shape ---

    private const string Mastiff = "\"id\": \"monster.kennel_mastiff\", ";

    [Theory]
    [InlineData("\"monster.whelp\"", "\"whelp\"", "monsters[3].id", "does not start with \"monster.\"")]
    [InlineData("\"monster.whelp\"", "\"monster.poacher\"", "monsters[3].id", "")]
    [InlineData(Mastiff + "\"nativeLevel\": 1, ", Mastiff, "monsters[1].nativeLevel", "missing")]
    [InlineData(Mastiff + "\"nativeLevel\": 1", Mastiff + "\"nativeLevel\": 13", "monsters[1].nativeLevel", "it is 0 to 12")]
    [InlineData(Mastiff + "\"nativeLevel\": 1", Mastiff + "\"nativeLevel\": -1", "monsters[1].nativeLevel", "it is 0 to 12")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2]", "monsters[2].levelShift", "its lowest and its highest")]
    [InlineData("\"nativeLevel\": 2, \"levelShift\": [-2, 0]", "\"nativeLevel\": 5, \"levelShift\": [-3, 0]", "monsters[2].levelShift[0]", "it is -2 to 0")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [1, 1]", "monsters[2].levelShift[0]", "it is -2 to 0")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2, 3]", "monsters[2].levelShift[1]", "it is 0 to 2")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2, -1]", "monsters[2].levelShift[1]", "it is 0 to 2")]
    [InlineData("\"nativeLevel\": 2", "\"nativeLevel\": 1", "monsters[2].levelShift[0]", "at least 0")]
    [InlineData("\"nativeLevel\": 2, \"levelShift\": [-2, 0]", "\"nativeLevel\": 12, \"levelShift\": [-2, 1]", "monsters[2].levelShift[1]", "at most 12")]
    [InlineData("\"soldier\"", "\"tank\"", "monsters[0].role", "unknown MonsterRole")]
    [InlineData("{\"strength\": 1, \"constitution\": 2}", "{\"strength\": 1, \"constitution\": 6}", "monsters[1].abilities.constitution", "it is -3 to 5")]
    [InlineData("{\"strength\": 1, \"constitution\": 2}", "{\"strength\": -4, \"constitution\": 2}", "monsters[1].abilities.strength", "it is -3 to 5")]
    [InlineData("{\"strength\": 1, \"constitution\": 2}", "{\"str\": 1, \"constitution\": 2}", "monsters[1].abilities.str", "")]
    [InlineData("\"secondary\": \"wisdom\"", "\"secondary\": \"dexterity\"", "monsters[2].secondary", "two abilities")]
    [InlineData("\"dexSlot\": \"main\"", "\"dexSlot\": \"other\"", "monsters[2].dexSlot", "Dexterity's slot main, not other")]
    [InlineData("\"dexSlot\": \"other\"", "\"dexSlot\": \"secondary\"", "monsters[1].dexSlot", "Dexterity's slot other, not secondary")]
    [InlineData("\"main\": \"constitution\", \"secondary\": \"strength\"", "\"main\": \"constitution\", \"secondary\": \"dexterity\"", "monsters[1].dexSlot", "Dexterity's slot secondary, not other")]
    [InlineData("\"hp\": 14", "\"hp\": 0", "monsters[1].hp", "at least 1")]
    [InlineData("\"hp\": 14", "\"hp\": 10001", "monsters[1].hp", "at most 10000")]
    [InlineData("\"hp\": 1,", "\"hp\": 2,", "monsters[3].hp", "a minion has 1 HP")]
    [InlineData("\"trainedSave\": \"will\"", "\"trainedSave\": \"mind\"", "monsters[0].trainedSave", "unknown Save")]
    [InlineData("[\"perception\"]", "[\"lore\"]", "monsters[2].skills[0]", "not trained in lore")]
    [InlineData("[\"perception\"]", "[\"perception\", \"perception\"]", "monsters[2].skills[1]", "appears twice")]
    [InlineData("[\"perception\"]", "[\"perception\", \"stealth\", \"acrobatics\"]", "monsters[2].skills", "at most 2")]
    [InlineData("\"skills\": [\"perception\"], \"speed\": 6", "\"skills\": [\"perception\"], \"speed\": 2", "monsters[2].speed", "it is 3 to 8")]
    [InlineData("\"skills\": [\"perception\"], \"speed\": 6", "\"skills\": [\"perception\"], \"speed\": 9", "monsters[2].speed", "it is 3 to 8")]
    [InlineData("\"size\": \"small\"", "\"size\": \"wee\"", "monsters[3].size", "unknown UnitSize")]
    [InlineData("{\"natural\": -2}", "{\"natural\": -4}", "monsters[1].armour.natural", "it is -3 to 2")]
    [InlineData("{\"natural\": -2}", "{\"natural\": 3}", "monsters[1].armour.natural", "it is -3 to 2")]
    [InlineData("{\"natural\": -2}", "{}", "monsters[1].armour.natural", "missing")]
    [InlineData("\"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.warhammer\"", "\"armour\": {\"natural\": 0}, \"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.warhammer\"", "monsters[0].armour", "not both")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"swarm\"", "monsters[3].behaviour", "unknown MonsterBehaviour")]
    [InlineData("\"behaviour\": \"mob\", \"morale\": \"skittish\"", "\"behaviour\": \"mob\", \"morale\": \"brave\"", "monsters[3].morale", "unknown MonsterMorale")]
    [InlineData("\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": [\"theme.kennel_wood\"]", "\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": []", "monsters[2].themes", "the list is empty")]
    [InlineData("\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": [\"theme.kennel_wood\"]", "\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": [\"theme.warren\"]", "monsters[2].themes[0]", "unknown theme \"theme.warren\"")]
    [InlineData("\"behaviour\": \"mob\", \"morale\": \"skittish\", \"themes\": [\"theme.kennel_wood\"], \"family\": \"hound\"", "\"behaviour\": \"mob\", \"morale\": \"skittish\", \"themes\": [\"theme.kennel_wood\"], \"family\": \"cat\"", "monsters[3].family", "unknown family \"cat\"")]
    public void Shape_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    // --- Defaults ---

    [Fact]
    public void An_absent_speed_is_6_and_an_absent_size_medium()
    {
        var m = ItemFixtures.RepositoryWith(
            Swap(File, "\"skills\": [\"perception\"], \"speed\": 6, \"size\": \"medium\",", "\"skills\": [\"perception\"],")).Find<MonsterDefinition>("monster.poacher")!;
        Assert.Equal((6, UnitSize.Medium), (m.Speed, m.Size));
    }

    // UnitStats wants the trained skills in the enum's order, and the order of the list says nothing.
    [Fact]
    public void The_skills_are_held_in_the_enums_order()
    {
        var m = ItemFixtures.RepositoryWith(Swap(File, "[\"perception\"]", "[\"perception\", \"stealth\"]")).Find<MonsterDefinition>("monster.poacher")!;
        Assert.Equal<Skill>([Skill.Stealth, Skill.Perception], m.Skills);
    }

    // --- The bytes, the kind and the rules ---

    [Fact]
    public void Every_field_of_a_record_is_in_the_canonical_bytes()
    {
        var m = Monster("monster.poacher");
        var a = m.Attacks[0];
        var gear = m.Loadout!;
        var bite = new NaturalAttack(DamageType.Piercing, 1);
        MonsterDefinition[] others =
        [
            m, m with { Id = "monster.other" }, m with { NativeLevel = 3 }, m with { ShiftMin = -1 }, m with { ShiftMax = 1 }, m with { Role = MonsterRole.Brute },
            m with { Rank = UnitRank.Minion }, m with { Main = Ability.Strength }, m with { Secondary = Ability.Strength },
            .. Enum.GetValues<Ability>().Select(x => m with { Abilities = Raised(m.Abilities, x) }),
            m with { DexSlot = SpreadSlot.Other }, m with { Hp = 12 }, m with { TrainedSave = Save.Will }, m with { Skills = [] }, m with { Speed = 5 },
            m with { Size = UnitSize.Small }, m with { NaturalArmour = 0 }, m with { Attacks = [a] }, m with { AtWills = [m.AtWills[0]] },
            m with { Reaction = "react.interpose" }, m with { Loadout = null }, m with { Behaviour = MonsterBehaviour.Mob },
            m with { Morale = MonsterMorale.Skittish }, m with { Themes = [] }, m with { Family = "hound" },
            .. new[] { a with { Ability = "x" }, a with { Flat = 4 }, a with { Item = null }, a with { Natural = bite }, a with { Natural = bite with { Reach = 2 } }, a with { Natural = bite with { Type = DamageType.Slashing } } }
                .Select(x => m with { Attacks = m.Attacks.SetItem(0, x) }),
            .. new[] { gear with { MainHand = "x" }, gear with { OffHand = "x" }, gear with { Spare = "x" }, gear with { Armour = "x" } }
                .Select(x => m with { Loadout = x }),
        ];
        Assert.Equal(others.Length, others.Select(o => Digest.Of(o)).Distinct().Count());

        static Abilities Raised(Abilities a, Ability which) => which switch
        {
            Ability.Strength => a with { Strength = 5 },
            Ability.Dexterity => a with { Dexterity = 5 },
            Ability.Constitution => a with { Constitution = 5 },
            Ability.Intelligence => a with { Intelligence = 5 },
            Ability.Wisdom => a with { Wisdom = 5 },
            _ => a with { Presence = 5 },
        };
    }

    [Fact]
    public void The_kind_has_content_ids_and_generation_reads_it()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is MonstersKind);
        Assert.Equal((File, true, true), (kind.FileName, kind.IdsAreContentIds, kind.ReadByGeneration));
    }

    [Fact]
    public void The_rules_find_a_monster_by_its_id()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());
        Assert.Equal("monster.whelp", rules.FindMonster("monster.whelp")?.Id);
        Assert.Same(rules.FindMonster("monster.whelp"), rules.WithActionsPerTurn(2).FindMonster("monster.whelp"));
        Assert.Null(rules.FindMonster("monster.other"));
        Assert.Null(RulesContext.Empty.FindMonster("monster.whelp"));
    }
}
```

The file has one gap, which Task 4 fills. And the three older tests:

```diff
=== tests/Core.Tests/ArchitectureTests.cs
@@ -218 +218 @@
-        Assert.Equal(20, files.Count);
+        Assert.Equal(21, files.Count);
=== tests/Core.Tests/ClassNameTests.cs
@@ -2,0 +3 @@
+using Dungeon.Core.MonsterModel;
@@ -20 +21 @@
-        var names = ContentKinds.All.OfType<INamedRecordSource>().SelectMany(s => s.NamedRecords(set)).ToList();
+        var names = ContentKinds.All.OfType<INamedRecordSource>().Where(s => s is not MonstersKind).SelectMany(s => s.NamedRecords(set)).ToList();
=== tests/Core.Tests/ContentHashTests.cs
@@ -79,2 +79,2 @@
-        // tuning (OD-26), which no generation stage reads before M1-31.
-        Assert.Equal(["monsters/tuning.json", "registry/streams.json"], ContentKinds.All.Where(k => k.ReadByGeneration).Select(k => k.FileName));
+        // records and their tuning (OD-26), which no generation stage reads before M1-31.
+        Assert.Equal(["monsters/monsters.json", "monsters/tuning.json", "registry/streams.json"], ContentKinds.All.Where(k => k.ReadByGeneration).Select(k => k.FileName));
```

- [ ] **Step 2: Run them.** The build fails: `MonstersKind` does not exist.

- [ ] **Step 3: Write the content.** `content/monsters/monsters.json`:

```json
{"monsters": [
  {"id": "monster.huntsman", "nativeLevel": 1, "levelShift": [0, 1], "role": "soldier", "rank": "standard",
   "abilities": {"strength": 2, "dexterity": 1}, "main": "strength", "secondary": "dexterity", "dexSlot": "secondary",
   "hp": 12, "trainedSave": "will", "skills": ["athletics", "perception"], "speed": 6, "size": "medium",
   "attacks": [{"ability": "atk.huntsman_maul", "item": "mainHand", "flat": 2}],
   "atWills": ["atk.huntsman_maul", "act.shove", "act.shove_prone"], "reaction": "react.interpose",
   "armed": true, "loadout": {"mainHand": "item.weapon.warhammer", "offHand": "item.shield.shield", "armour": "item.armour.chain_shirt"},
   "behaviour": "holder", "morale": "normal", "themes": ["theme.kennel_wood"]},
  {"id": "monster.kennel_mastiff", "nativeLevel": 1, "levelShift": [-1, 1], "role": "brute", "rank": "standard",
   "abilities": {"strength": 1, "constitution": 2}, "main": "constitution", "secondary": "strength", "dexSlot": "other",
   "hp": 14, "trainedSave": "reflex", "skills": ["athletics", "perception"], "speed": 6, "size": "medium", "armour": {"natural": -2},
   "attacks": [{"ability": "natural.claw", "natural": {"type": "slashing", "reach": 1}, "flat": 3}],
   "atWills": ["natural.claw", "act.shove", "act.shove_prone"],
   "armed": false, "behaviour": "charger", "morale": "skittish", "themes": ["theme.kennel_wood"], "family": "hound"},
  {"id": "monster.poacher", "nativeLevel": 2, "levelShift": [-2, 0], "role": "marksman", "rank": "standard",
   "abilities": {"dexterity": 2, "wisdom": 1}, "main": "dexterity", "secondary": "wisdom", "dexSlot": "main",
   "hp": 11, "trainedSave": "reflex", "skills": ["perception"], "speed": 6, "size": "medium",
   "attacks": [{"ability": "atk.poacher_sling", "item": "mainHand", "flat": 3}, {"ability": "atk.poacher_knife", "item": "spare", "flat": 3}],
   "atWills": ["atk.poacher_sling", "atk.poacher_knife"],
   "armed": true, "loadout": {"mainHand": "item.weapon.sling", "spare": "item.weapon.dagger"},
   "behaviour": "kiter", "morale": "normal", "themes": ["theme.kennel_wood"]},
  {"id": "monster.whelp", "nativeLevel": 1, "levelShift": [-1, 1], "role": "swarmer", "rank": "minion",
   "abilities": {"strength": 2, "dexterity": 1}, "main": "strength", "secondary": "dexterity", "dexSlot": "secondary",
   "hp": 1, "trainedSave": "reflex", "skills": [], "speed": 6, "size": "small", "armour": {"natural": -1},
   "attacks": [{"ability": "natural.bite", "natural": {"type": "piercing", "reach": 1}, "flat": 0}],
   "atWills": ["natural.bite"],
   "armed": false, "behaviour": "mob", "morale": "skittish", "themes": ["theme.kennel_wood"], "family": "hound"}
]}
```

In `content/strings/en.json`, directly before `option.vanguard.empower.name`:

```json
    {"key": "monster.huntsman.name", "text": "Huntsman", "field": "name"},
    {"key": "monster.kennel_mastiff.name", "text": "Kennel Mastiff", "field": "name"},
    {"key": "monster.poacher.name", "text": "Poacher", "field": "name"},
    {"key": "monster.whelp.name", "text": "Whelp", "field": "name"},
```

- [ ] **Step 4: Write the record and the loader.** The canonical bytes decide the hashes. Write exactly these (`MonsterDefinition`'s as `public override void`; it needs `System.Linq` and `System.Collections.Immutable`):

```csharp
// MonsterAttack: five fields, since NaturalAttack is not ICanonical
w.BeginRecord(5);
w.String(0, Ability);
w.Int32(1, Flat);
w.OptionalString(2, Item?.ToString());
w.OptionalString(3, Natural?.Type.ToString());
w.OptionalInt32(4, Natural?.Reach);
w.EndRecord();
// MonsterLoadout
w.BeginRecord(4);
w.String(0, MainHand);
w.OptionalString(1, OffHand);
w.OptionalString(2, Spare);
w.OptionalString(3, Armour);
w.EndRecord();
// MonsterDefinition
w.BeginRecord(24);
w.String(0, Id);
w.Int32(1, NativeLevel);
w.Int32(2, ShiftMin);
w.Int32(3, ShiftMax);
w.Enum(4, Role);
w.Enum(5, Rank);
w.List(6, Enum.GetValues<Ability>().Select(a => Abilities[a]).ToImmutableArray(), (iw, score) => iw.Int32(0, score));
w.Enum(7, Main);
w.Enum(8, Secondary);
w.Enum(9, DexSlot);
w.Int32(10, Hp);
w.Enum(11, TrainedSave);
w.List(12, Skills, (iw, skill) => iw.Enum(0, skill));
w.Int32(13, Speed);
w.Enum(14, Size);
w.OptionalInt32(15, NaturalArmour);
w.List(16, Attacks, (iw, attack) => iw.Record(0, attack));
w.List(17, AtWills, (iw, id) => iw.String(0, id));
w.OptionalString(18, Reaction);
w.OptionalRecord(19, Loadout);
w.Enum(20, Behaviour);
w.Enum(21, Morale);
w.List(22, Themes, (iw, id) => iw.String(0, id));
w.OptionalString(23, Family);
w.EndRecord();
```

The JSON keys are those of the file above. `speed` is 6 and `size` medium when absent; an absent ability is 0; `reaction`, `armour`, `loadout` and `family` may be absent; every other key is required. Skills are stored in the enum's order, since `UnitStats` wants them so. `Resolve` asks `ClassJson.NeedString` for `<id>.name` at `$.monsters[i].id`. An attack whose ability's id starts with `MonsterWeapons.NaturalPrefix` has a `natural` block, another an `item`.

A record is read in this order, which decides the failure of a record with two faults: the id; level, shift, role, rank; abilities, main, secondary, dexSlot; hp, save, skills, speed, size; loadout, armour, at-wills, reaction, attacks; behaviour, morale, themes, family.

| Refused at `$.monsters[i]` | When | Text |
|---|---|---|
| `.nativeLevel` | outside 0 to 12 | `the level is 13; it is 0 to 12.` |
| `.levelShift` | not two numbers | `a shift is its lowest and its highest, as [-1, 1].` |
| `.levelShift[0]` | outside -2 to 0, or a level under 0 | `the lowest shift is -3; it is -2 to 0, and the level stays at least 0 (ENM 7.3).` |
| `.levelShift[1]` | outside 0 to 2, or a level over 12 | `the highest shift is 3; it is 0 to 2, and the level stays at most 12 (ENM 7.3).` |
| `.abilities.<ability>` | outside -3 to 5 | `the ability is 6; it is -3 to 5.` |
| `.secondary` | the main one | `the main ability and the secondary one are two abilities.` |
| `.dexSlot` | not where main and secondary put Dexterity | `main and secondary make Dexterity's slot main, not other (AR 12.2).` |
| `.hp` | a minion's not 1; another's under 1; above 10000 | `a minion has 1 HP, not 2 (ENM 7.1).`; `the HP is 0; it is at least 1.`; `the HP is 10001; it is at most 10000.` |
| `.skills[j]`, `.skills` | not Perception, Stealth, Athletics, Acrobatics or Intimidation; more than 2 | `a monster is not trained in lore (ENM 5.1).`; `there are 3 skills; a monster has at most 2 (ENM 5.1).` |
| `.atWills[j]`, `.skills[j]` | twice | `"x" appears twice.` (the helpers' text) |
| `.speed` | outside 3 to 8 | `the speed is 9; it is 3 to 8 before armour (ENM 5.1).` |
| `.loadout` | absent with `armed` true | "missing" |
| `.armour.natural` | outside -3 to 2 | `the offset is -4; it is -3 to 2 (AR 12.1).` |
| `.armour` | the loadout has armour | `the loadout has armour; a monster has natural armour or wears some, not both (AR 12.1).` |
| `.themes`, `.themes[j]`, `.family` | empty; not on the closed list | `the list is empty; a monster has a theme.`; `unknown theme "theme.warren"; the built ones are theme.kennel_wood.` |

What an attack, the gear and a field or value of a later step may be is Task 4's: after this task a rank of `boss` still loads, and `limited` is refused as an unknown key.

- [ ] **Step 5: Wire it.** `ContentKinds.All` gets `new MonstersKind()` directly before `new MonsterTuningKind()`. `RulesContext` gets the array `_monsters` in the same five places as the tuning (constructor, copy constructor, `Empty`, `Create` with `content.All<MonsterDefinition>()`, `ContentFiles` directly before `MonsterTuningKind.File`) and `FindMonster(id) => Find(_monsters, id, m => m.Id)`. The summary of `INamedRecordSource` says: "The class layer's kinds (M1-19a) and the monsters' (M1-22a) are sources; the owning steps add the others."

- [ ] **Step 6: Run the verification set.** Core.Tests 10,611.

- [ ] **Step 7: Mutations,** each in `MonstersKind` unless said otherwise; 30 in the prototype, all killed.

| Change | Fails |
|---|---|
| each bound, alone: native level (2), shift range (4), shift length, shifted level (2), ability (2), speed (2), natural offset (2), HP; the minion's and the other's least HP; main = secondary; `dexSlot`; the skill list, its maximum, its repeat; worn and natural armour; empty themes; the closed list | `Shape_refusals`, the row with that field |
| the skills stay in the authored order | `The_skills_are_held_in_the_enums_order` |
| the name string not asked for | `A_monster_without_its_name_is_refused` |
| `ReadByGeneration` false | `The_kind_has_content_ids_and_generation_reads_it`, `ContentHashTests` |
| `RulesContext`: the copy constructor drops the monsters | `The_rules_find_a_monster_by_its_id` |

- [ ] **Step 8: Commit.**

```bash
git add content/monsters/monsters.json content/strings/en.json src/Core/Monsters/MonsterDefinition.cs src/Core/Monsters/MonstersKind.cs src/Core/Content/ContentKind.cs src/Core/Content/ContentHashes.g.cs src/Core/Effects/RulesContext.cs src/Core/Validation/INamedRecordSource.cs tests/Core.Tests/MonsterRecordTests.cs tests/Core.Tests/ArchitectureTests.cs tests/Core.Tests/ClassNameTests.cs tests/Core.Tests/ContentHashTests.cs
git commit -m "The Kennel Wood's four monsters as records"
```

---

### Task 4: Attacks, gear, and what a later step brings

**Files:**
- Modify: `src/Core/Monsters/MonstersKind.cs`, `tests/Core.Tests/MonsterRecordTests.cs`

**Interfaces:**
- Consumes: `MonsterWeapons.FlatOk`, `WeaponsTuning.Default.ReachMax`.
- Produces: no new public member. After this task each `MonsterAttack` has exactly one of `Item` and `Natural`, an `Item` names a weapon of the loadout, and no record has a rank, role, behaviour or morale that this build lacks.

- [ ] **Step 1: Write the failing tests.** In `MonsterRecordTests`, directly before `// --- Defaults ---`:

```csharp
    private const string Claw = "{\"ability\": \"natural.claw\", \"natural\": {\"type\": \"slashing\", \"reach\": 1}, \"flat\": 3}";
    private const string Maul = "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": 2}";
    private const string Knife = "{\"ability\": \"atk.poacher_knife\", \"item\": \"spare\", \"flat\": 3}";

    [Theory]
    [InlineData("[" + Claw + "]", "[]", "monsters[1].attacks", "a monster has an attack")]
    [InlineData(Claw, Claw + ", " + Claw, "monsters[1].attacks[1].ability", "appears twice")]
    [InlineData("\"atWills\": [\"natural.bite\"]", "\"atWills\": []", "monsters[3].attacks[0].ability", "not one of the monster's at-wills")]
    [InlineData("\"atWills\": [\"natural.bite\"]", "\"atWills\": [\"natural.bite\", \"natural.bite\"]", "monsters[3].atWills[1]", "appears twice")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\"}", "monsters[0].attacks[0].flat", "missing")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": -1}", "monsters[0].attacks[0].flat", "at least 0")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": 1001}", "monsters[0].attacks[0].flat", "at most 1000")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"flat\": 2}", "monsters[0].attacks[0].item", "missing")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"spare\", \"flat\": 2}", "monsters[0].attacks[0].item", "no spare weapon")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"natural\": {\"type\": \"slashing\", \"reach\": 1}, \"flat\": 2}", "monsters[0].attacks[0].natural", "exactly when")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"item\": \"mainHand\", \"flat\": 3}", "monsters[1].attacks[0].item", "exactly when")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"flat\": 3}", "monsters[1].attacks[0].natural", "missing")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"natural\": {\"type\": \"sharp\", \"reach\": 1}, \"flat\": 3}", "monsters[1].attacks[0].natural.type", "unknown DamageType")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"natural\": {\"type\": \"slashing\", \"reach\": 0}, \"flat\": 3}", "monsters[1].attacks[0].natural.reach", "it is 1 to 3")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"natural\": {\"type\": \"slashing\", \"reach\": 4}, \"flat\": 3}", "monsters[1].attacks[0].natural.reach", "it is 1 to 3")]
    [InlineData("\"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.sling\", \"spare\": \"item.weapon.dagger\"},", "\"armed\": true,", "monsters[2].loadout", "missing")]
    [InlineData("\"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.sling\"", "\"armed\": false, \"loadout\": {\"mainHand\": \"item.weapon.sling\"", "monsters[2].loadout", "an unarmed monster")]
    [InlineData("\"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.sling\"", "\"loadout\": {\"mainHand\": \"item.weapon.sling\"", "monsters[2].armed", "missing")]
    [InlineData("{\"mainHand\": \"item.weapon.sling\", ", "{", "monsters[2].loadout.mainHand", "missing")]
    [InlineData("\"mainHand\": \"item.weapon.sling\"", "\"mainHand\": \"sling\"", "monsters[2].loadout.mainHand", "does not start with \"item.\"")]
    public void Attack_and_loadout_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    /// <summary>A field or a value of the design that nothing reads yet is refused by name, whatever it holds, with its step.</summary>
    [Theory]
    [InlineData("limited", "M1-23")]
    [InlineData("bonus", "M1-23")]
    [InlineData("signature", "M1-24")]
    [InlineData("notableSlot", "M1-33")]
    [InlineData("concentrates", "M2-10")]
    [InlineData("mindless", "M2-10")]
    [InlineData("traits", "M2-10")]
    [InlineData("senses", "M2-10")]
    [InlineData("promotable", "M2-10")]
    [InlineData("allowedAwareness", "M2-17")]
    [InlineData("improvised", "the Disarmed step")]
    public void A_field_of_a_later_step_is_refused_by_name(string key, string step)
    {
        foreach (string value in new[] { "null", "false", "[]" })
        {
            RefusedSaying(File, "$.monsters[1]." + key, $"\"{key}\" arrives with {step};", Swap(File, Mastiff, Mastiff + $"\"{key}\": {value}, "));
        }
    }

    [Theory]
    [InlineData("{\"natural\": -2}", "{\"natural\": -2, \"metal\": true}", "monsters[1].armour.metal", "\"metal\" arrives with the rust rule")]
    [InlineData("\"spare\": \"item.weapon.dagger\"", "\"spare\": \"item.weapon.dagger\", \"carried\": null", "monsters[2].loadout.carried", "\"carried\" arrives with M1-33")]
    [InlineData(Knife, "{\"ability\": \"atk.poacher_knife\", \"item\": \"offHand\", \"flat\": 3}", "monsters[2].attacks[1].item", "\"offHand\" arrives with M2-10")]
    [InlineData("\"soldier\"", "\"skirmisher\"", "monsters[0].role", "\"skirmisher\" arrives with M2-10")]
    [InlineData("\"soldier\"", "\"leader\"", "monsters[0].role", "\"leader\" arrives with M2-10")]
    [InlineData("\"soldier\"", "\"hinderer\"", "monsters[0].role", "\"hinderer\" arrives with M2-10")]
    [InlineData("\"soldier\"", "\"lurker\"", "monsters[0].role", "\"lurker\" arrives with M2-10")]
    [InlineData("\"role\": \"brute\", \"rank\": \"standard\"", "\"role\": \"brute\", \"rank\": \"boss\"", "monsters[1].rank", "\"boss\" arrives with M1-24")]
    [InlineData("\"role\": \"brute\", \"rank\": \"standard\"", "\"role\": \"brute\", \"rank\": \"elite\"", "monsters[1].rank", "\"elite\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"boss\"", "monsters[3].behaviour", "\"boss\" arrives with M1-24")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"automaton\"", "monsters[3].behaviour", "\"automaton\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"raider\"", "monsters[3].behaviour", "\"raider\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"protector\"", "monsters[3].behaviour", "\"protector\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"disruptor\"", "monsters[3].behaviour", "\"disruptor\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"commander\"", "monsters[3].behaviour", "\"commander\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"stalker\"", "monsters[3].behaviour", "\"stalker\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"ambusher\"", "monsters[3].behaviour", "\"ambusher\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"opportunist\"", "monsters[3].behaviour", "\"opportunist\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"sentinel\"", "monsters[3].behaviour", "\"sentinel\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\", \"morale\": \"skittish\"", "\"behaviour\": \"mob\", \"morale\": \"fearless\"", "monsters[3].morale", "\"fearless\" arrives with M1-24")]
    [InlineData("\"behaviour\": \"mob\", \"morale\": \"skittish\"", "\"behaviour\": \"mob\", \"morale\": \"steady\"", "monsters[3].morale", "\"steady\" arrives with M2-10")]
    public void A_value_of_a_later_step_is_refused_by_name(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    /// <summary>A later value is one of its own key only: no step brings a morale "boss".</summary>
    [Fact]
    public void A_later_value_under_another_key_is_only_unknown() =>
        RefusedSaying(File, "$.monsters[3].morale", "unknown MonsterMorale \"boss\"", Swap(
            File, "\"behaviour\": \"mob\", \"morale\": \"skittish\"", "\"behaviour\": \"mob\", \"morale\": \"boss\""));

    /// <summary>
    /// ENM 5.2, 20.1: a derived number is never authored. The limits of an ability (<c>uses</c>, <c>cooldown</c>,
    /// <c>readyAt</c>) are an ability's and not a monster's (ENM 9.3).
    /// </summary>
    [Theory]
    [InlineData("ac")]
    [InlineData("attack")]
    [InlineData("difficulty")]
    [InlineData("guile")]
    [InlineData("cost")]
    [InlineData("earliestRoomLevel")]
    [InlineData("uses")]
    [InlineData("cooldown")]
    [InlineData("readyAt")]
    public void A_field_that_no_record_has_is_refused(string key) =>
        RefusedSaying(File, "$.monsters[1]." + key, "", Swap(File, Mastiff, Mastiff + $"\"{key}\": 1, "));
```

- [ ] **Step 2: Run them.** `--filter "FullyQualifiedName~MonsterRecordTests"`: of the 62 new cases 43 fail. The other 19 pass already: the nine of `A_field_that_no_record_has_is_refused`, since the strict reader refuses any unknown key; nine rows of `Attack_and_loadout_refusals` whose refusal Task 3's loader gives ("missing", an unknown name, an id's prefix, a repeated at-will); and `A_later_value_under_another_key_is_only_unknown`, which guards Step 4.

- [ ] **Step 3: The refusals of the attacks and the gear.**

| Refused at `$.monsters[i]` | When | Text |
|---|---|---|
| `.loadout` | present with `armed` false | `an unarmed monster has no gear (ENM 15.2).` |
| `.attacks` | empty | `the list is empty; a monster has an attack.` |
| `.attacks[j].ability` | twice; not in `atWills` | `"x" appears twice.`; `"x" is not one of the monster's at-wills.` |
| `.attacks[j].flat` | under 0; above 1000 | `the flat is -1; a monster's flat is at least 0 (W 21.1 rule 6).`; `the flat is 1001; a monster's flat is at most 1000.` |
| `.attacks[j].item` or `.natural` | an `item` on a `natural.*` ability; a `natural` block on another | `an attack has a natural block exactly when its ability's id starts with "natural.", and a weapon otherwise (W 17.10).` |
| `.attacks[j].item` | the loadout lacks it | `the monster has no spare weapon in its loadout.` |
| `.attacks[j].natural.reach` | outside 1 to `ReachMax` | `the reach is 4; it is 1 to 3.` |

- [ ] **Step 4: What a later step brings.** The text is `"<key or value>" arrives with <step>; nothing reads it yet.` A field is a `JsonElement` member of the DTO, refused when its `ValueKind` is not `Undefined`, so that `null` is refused too; the fields are asked about directly after the record's id. The values stand in one table of key, value and step, which the reader of `role`, `rank`, `behaviour`, `morale` and an attack's `item` asks before `ParseLowerEnum`. The summary of `MonstersKind` gains: "A field or a value of the design that no code reads yet is refused by name, with the step it arrives with."

| Step | Fields | Values |
|---|---|---|
| M1-23 | `limited`, `bonus` | |
| M1-24 | `signature` | rank `boss`; behaviour `boss`; morale `fearless` |
| M1-33 | `notableSlot`, `loadout.carried` | |
| M2-10 | `concentrates`, `mindless`, `traits`, `senses`, `promotable` | rank `elite`; roles `skirmisher`, `leader`, `hinderer`, `lurker`; attack item `offHand`; behaviours `automaton`, `raider`, `protector`, `disruptor`, `commander`, `stalker`, `ambusher`, `opportunist`, `sentinel`; morale `steady` |
| M2-17 | `allowedAwareness` | |
| the Disarmed step | `improvised` | |
| the rust rule | `armour.metal` | |

- [ ] **Step 5: Run the verification set.** Core.Tests 10,673; the hashes of Task 3.

- [ ] **Step 6: Mutations** in `MonstersKind`; 18 in the prototype, all killed.

| Change | Fails |
|---|---|
| no attacks; an attack twice; not an at-will; flat under 0; flat above 1000; item against natural; reach (2); no such weapon; an unarmed monster's loadout ignored | `Attack_and_loadout_refusals` |
| the rule for later fields off; it lets `null` pass | `A_field_of_a_later_step_is_refused_by_name`, `A_value_of_a_later_step_is_refused_by_name` (`armour.metal`, `loadout.carried`) |
| the table of later values not asked; the row `lurker`, `sentinel`, `fearless` or `offHand` missing | `A_value_of_a_later_step_is_refused_by_name` |
| the key of a later value not compared | `A_later_value_under_another_key_is_only_unknown` |

- [ ] **Step 7: Commit.**

```bash
git add src/Core/Monsters/MonstersKind.cs tests/Core.Tests/MonsterRecordTests.cs
git commit -m "What a monster's attacks, gear and later fields may hold"
```

---

### Task 5: What a monster record refers to

**Files:**
- Create: `tests/Core.Tests/MonsterReferenceTests.cs`
- Modify: `src/Core/Monsters/MonstersKind.cs` (`Resolve`), `tests/Core.Tests/FamilyRecordTests.cs`

**Interfaces:**
- Consumes: `ClassJson.NeedRecord<T>(set, file, field, id, ownerFile)`, `ClassJson.NeedString`, `AbilityDefinition.{Kind,Cost,WeaponAttack,DeclaredAbility,Reaction}`, `ItemDefinition.{Weapon,Shield,Armour,Properties,Slot}`.
- Produces: no new member. After this task a loaded monster's every id resolves, so later code may use `!` on them.

- [ ] **Step 1: Write the failing tests.** Create `tests/Core.Tests/MonsterReferenceTests.cs`:

```csharp
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.MonsterModel;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 4: what a monster record may refer to (ENM 5.5, 9.1, 15.1, 15.2): the abilities, the gear and the tuning.</summary>
public class MonsterReferenceTests
{
    private const string File = MonstersKind.File;
    private const string Abilities = "abilities/abilities.json";

    private static (string File, Func<string, string> Edit) MastiffKnows(string id) =>
        Swap(File, "[\"natural.claw\", \"act.shove\", \"act.shove_prone\"]", $"[\"natural.claw\", \"{id}\"]");

    // --- At-wills ---

    [Theory]
    [InlineData("act.nothing", "names no record of abilities/abilities.json")]
    [InlineData("react.interpose", "is reaction, not atWill")]
    [InlineData("ability.item.raise", "is limited, not atWill")]
    [InlineData("act.rally", "arrives with M1-23")]
    [InlineData("act.attack", "attacks has no row for it")]
    [InlineData("act.dash", "every monster may use")]
    [InlineData("act.disengage", "every monster may use")]
    [InlineData("act.dodge", "every monster may use")]
    [InlineData("act.search", "every monster may use")]
    public void An_at_will_no_monster_has_is_refused(string id, string says) =>
        RefusedSaying(File, "$.monsters[1].atWills[1]", says, MastiffKnows(id));

    /// <summary>ENM 5.5: Shove, Grapple, Hide and Frighten are a monster's when its kit declares them.</summary>
    [Theory]
    [InlineData("act.grapple")]
    [InlineData("act.hide")]
    [InlineData("act.frighten")]
    public void A_declared_universal_action_loads(string id) =>
        Assert.Contains(id, ItemFixtures.RepositoryWith(MastiffKnows(id)).Find<MonsterDefinition>("monster.kennel_mastiff")!.AtWills);

    // --- Attacks ---

    [Fact]
    public void An_attack_that_is_no_weapon_attack_is_refused() =>
        RefusedSaying(
            File, "$.monsters[0].attacks[1].ability", "is not a weapon attack",
            Swap(File, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": 2}", "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": 2}, {\"ability\": \"act.shove\", \"item\": \"mainHand\", \"flat\": 2}"));

    // ENM 5.3: each monster at-will declares its attack ability, a natural one too.
    [Fact]
    public void An_attack_that_declares_no_ability_is_refused() =>
        RefusedSaying(
            File, "$.monsters[1].attacks[0].ability", "declares the ability it rolls",
            Swap(Abilities, "\"ability\": \"strength\", \"effects\": [{\"condition\": \"cond.bleeding\"", "\"effects\": [{\"condition\": \"cond.bleeding\""));

    [Fact]
    public void An_attack_without_its_name_is_refused() =>
        RefusedSaying(
            File, "$.monsters[3].attacks[0].ability", "there is no name string \"ability.natural.bite.name\"",
            Swap("strings/en.json", "{\"key\": \"ability.natural.bite.name\", \"text\": \"Bite\", \"field\": \"name\"},", ""));

    // --- The reaction ---

    [Theory]
    [InlineData("react.nothing", "names no record of abilities/abilities.json")]
    [InlineData("react.opportunity", "not a reaction beyond the opportunity attack")]
    [InlineData("act.shove", "not a reaction beyond the opportunity attack")]
    public void A_reaction_no_monster_has_is_refused(string id, string says) =>
        RefusedSaying(File, "$.monsters[0].reaction", says, Swap(File, "\"react.interpose\"", $"\"{id}\""));

    // --- The gear ---

    [Theory]
    [InlineData("\"item.weapon.warhammer\"", "\"item.weapon.nothing\"", "monsters[0].loadout.mainHand", "names no record of items/items.json")]
    [InlineData("\"item.weapon.warhammer\"", "\"item.shield.shield\"", "monsters[0].loadout.mainHand", "is not a weapon.")]
    [InlineData("\"item.weapon.warhammer\"", "\"item.weapon.gatebreaker\"", "monsters[0].loadout.mainHand", "has properties")]
    [InlineData("\"item.shield.shield\"", "\"item.weapon.dagger\"", "monsters[0].loadout.offHand", "is not a shield.")]
    [InlineData("\"item.shield.shield\"", "\"item.shield.wicket_shield\"", "monsters[0].loadout.offHand", "has properties")]
    [InlineData("\"item.armour.chain_shirt\"", "\"item.weapon.dagger\"", "monsters[0].loadout.armour", "is not armour")]
    [InlineData("\"item.weapon.dagger\"", "\"item.armour.hide\"", "monsters[2].loadout.spare", "is not a weapon.")]
    [InlineData("\"item.weapon.warhammer\"", "\"item.weapon.greataxe\"", "monsters[0].loadout.offHand", "takes both hands")]
    [InlineData("\"armour\": \"item.armour.chain_shirt\"", "\"spare\": \"item.weapon.dagger\", \"armour\": \"item.armour.chain_shirt\"", "monsters[0].loadout.spare", "no attack is made with \"item.weapon.dagger\"")]
    [InlineData("{\"ability\": \"atk.poacher_sling\", \"item\": \"mainHand\"", "{\"ability\": \"atk.poacher_sling\", \"item\": \"spare\"", "monsters[2].loadout.mainHand", "no attack is made with \"item.weapon.sling\"")]
    public void Gear_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    // --- The tuning ---

    [Fact]
    public void Monsters_without_the_tuning_are_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(
            () => ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => f.Name != MonsterTuningKind.File)));
        Assert.Equal((File, "$.monsters"), (ex.File, ex.Field));
        Assert.Contains("there is no monsters/tuning.json", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>Both files are optional, as every content kind is: without the monsters the tuning is not missed.</summary>
    [Fact]
    public void Content_without_monsters_needs_no_tuning()
    {
        var set = ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => !f.Name.StartsWith("monsters/", StringComparison.Ordinal)));
        Assert.Null(RulesContext.Create(set).MonsterTuning);
    }
}
```

`FamilyRecordTests.Load` builds content without the items that the monsters hold, so it leaves the monsters out as it does the kits:

```diff
=== tests/Core.Tests/FamilyRecordTests.cs
@@ -409 +409 @@
-        ContentLoader.Load(RepositoryFiles.Where(f => f.Name != ClassModel.KitsKind.File).Select(f => f.Name switch
+        ContentLoader.Load(RepositoryFiles.Where(f => f.Name is not (ClassModel.KitsKind.File or MonsterModel.MonstersKind.File)).Select(f => f.Name switch
```

- [ ] **Step 2: Run them.** `--filter "FullyQualifiedName~MonsterReferenceTests"`: the refusals fail, as such content loads; the three declared actions and the last test pass.

- [ ] **Step 3: Extend `Resolve`.** In this order for each record: the name string (Task 3), the at-wills, the attacks, the reaction, the loadout.

| Refused at | When | Text |
|---|---|---|
| `$.monsters` | there are monsters and no tuning record | `there is no monsters/tuning.json, and a monster's numbers come from it.` |
| `.atWills[j]` | `act.dash`, `act.disengage`, `act.dodge`, `act.search` | `every monster may use "x", so no record lists it (ENM 5.5).` |
| `.atWills[j]` | no record; not `atWill`; a bonus-action cost; a weapon attack with no row in `attacks` | `NeedRecord`'s; `"x" is limited, not atWill.`; `"x" costs a bonus action; a monster's bonus-action ability arrives with M1-23.`; `"x" is a weapon attack, and attacks has no row for it.` |
| `.attacks[j].ability` | no `DeclaredAbility` (only a weapon attack may have one) | `"x" is not a weapon attack that declares the ability it rolls (ENM 5.3).` |
| `.attacks[j].ability` | no name string `ability.<id>.name` | `NeedString`'s |
| `.reaction` | no record; no `reaction` block; a `leaveZone` one | `NeedRecord`'s; `"x" is not a reaction beyond the opportunity attack, which every monster has (ENM 9.1).` |
| `.loadout.<place>` | no item; not `a weapon` (main hand, spare), `a shield` (off hand) or `armour` | `NeedRecord`'s; `"x" is not a weapon.` |
| `.loadout.<place>` | the item has properties | `"x" has properties; issue gear has none, and a carried notable arrives with M1-33 (ENM 15.1).` |
| `.loadout.offHand` | the main weapon's slot is `TwoHand` | `"x" takes both hands.` |
| `.loadout.mainHand`, `.spare` | no attack uses it | `no attack is made with "x".` |

- [ ] **Step 4: Run the verification set.** Core.Tests 10,703; the hashes of Task 3.

- [ ] **Step 5: Mutations.**

| Change in `MonstersKind` | Fails |
|---|---|
| the tuning is not asked for | `Monsters_without_the_tuning_are_refused` |
| the tuning is asked for without monsters | `Content_without_monsters_needs_no_tuning` |
| each at-will rule off: the four actions, the kind, the bonus cost, the missing row | `An_at_will_no_monster_has_is_refused` |
| the declared ability is not asked for | `An_attack_that_declares_no_ability_is_refused` |
| the attack's name is not asked for | `An_attack_without_its_name_is_refused` |
| `leaveZone` passes; a record with no reaction block passes | `A_reaction_no_monster_has_is_refused` |
| each gear rule off: the kind, the properties, two hands, the main hand unused, the spare unused | `Gear_refusals` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Monsters/MonstersKind.cs tests/Core.Tests/MonsterReferenceTests.cs tests/Core.Tests/FamilyRecordTests.cs
git commit -m "What a monster record refers to"
```

---

### Task 6: A monster at each level of its shift

**Files:**
- Create: `src/Core/Monsters/Monsters.cs`, `tests/Core.Tests/MonsterShiftTests.cs`
- Modify: `src/Core/Monsters/MonstersKind.cs` (`Resolve`), `src/Core/Monsters/MonsterDefinition.cs` (the summary names `Monsters.At`), `src/Core/Stats/StatNumbers.cs`, `content/strings/en.json`

**Interfaces:**
- Consumes: `MonsterWeapons.Die(tuning, weapon, level, minion, offHandEmpty)` and `NaturalDie(tuning, level, minion)` (M1-16a), `UnitStats(level, abilities, mainAbility, trainedSave, trainedSkills, hpTier, tableHp)` with `HpTier.Table`, `IntMath.FloorDiv`.
- Produces:

```csharp
public enum LevelTint { Weaker, None, Stronger }
public readonly record struct MonsterAttackNumbers(string Ability, int DieSides, int Flat);
public sealed record MonsterNumbers(UnitStats Stats, ImmutableArray<MonsterAttackNumbers> Attacks, int Guile, LevelTint Tint);
public static class Monsters
{
    public static MonsterNumbers At(RulesContext rules, MonsterDefinition monster, int level);
    public static string? TooltipKey(LevelTint tint);   // monsters.tint.weaker, monsters.tint.stronger, null
    internal static (Abilities Abilities, int Hp) Shifted(MonsterTuning tuning, MonsterDefinition monster, int level);
}
// StatNumbers: private static long ProficiencyOf(int level) becomes
internal static int ProficiencyOf(int level);
```

- [ ] **Step 1: Write the failing tests.** Create `tests/Core.Tests/MonsterShiftTests.cs`:

```csharp
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.MonsterModel;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 5: what a monster record gives at each level of its shift (ENM 5.2, 5.4, 7.3, 13.3).</summary>
public class MonsterShiftTests
{
    private const string File = MonstersKind.File;
    private const string PoacherLevel = "\"id\": \"monster.poacher\", \"nativeLevel\": 2, \"levelShift\": [-2, 0]";
    private const string HuntsmanLevel = "\"id\": \"monster.huntsman\", \"nativeLevel\": 1, \"levelShift\": [0, 1]";

    private static readonly RulesContext Rules = RulesContext.Create(ItemFixtures.Repository());

    private static MonsterNumbers At(string id, int level, params (string File, Func<string, string> Edit)[] edits)
    {
        var rules = edits.Length == 0 ? Rules : RulesContext.Create(ItemFixtures.RepositoryWith(edits));
        return Monsters.At(rules, rules.FindMonster("monster." + id)!, level);
    }

    /// <summary>
    /// Each legal level of each record: its HP, and its first attack's die and flat. The Mastiff's die grows at level 2 (ENM 7.3
    /// as changed by M1-22a): at d4 its 5.5 a hit would be under the row's band. The sling's largest die, and the minion's size
    /// less, keep the others at d4.
    /// </summary>
    [Theory]
    [InlineData("kennel_mastiff", 0, 10, 4, 2)]
    [InlineData("kennel_mastiff", 1, 14, 4, 3)]
    [InlineData("kennel_mastiff", 2, 17, 6, 3)]
    [InlineData("huntsman", 1, 12, 4, 2)]
    [InlineData("huntsman", 2, 15, 6, 2)]
    [InlineData("poacher", 0, 6, 4, 1)]
    [InlineData("poacher", 1, 8, 4, 2)]
    [InlineData("poacher", 2, 11, 4, 3)]
    [InlineData("whelp", 0, 1, 4, 0)]
    [InlineData("whelp", 1, 1, 4, 0)]
    [InlineData("whelp", 2, 1, 4, 0)]
    public void The_numbers_of_each_legal_level(string id, int level, int hp, int die, int flat)
    {
        var n = At(id, level);
        Assert.Equal((level, hp, HpTier.Table), (n.Stats.Level, n.Stats.TableHp, n.Stats.HpTier));
        Assert.Equal((die, flat), (n.Attacks[0].DieSides, n.Attacks[0].Flat));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void The_Poachers_knife_keeps_the_slings_numbers(int level, int flat) =>
        Assert.Equal<MonsterAttackNumbers>([new("atk.poacher_sling", 4, flat), new("atk.poacher_knife", 4, flat)], At("poacher", level).Attacks);

    [Fact]
    public void The_stat_block_is_the_records()
    {
        var s = At("huntsman", 1).Stats;
        Assert.Equal((new Abilities(2, 1, 0, 0, 0, 0), Ability.Strength, Save.Will), (s.Abilities, s.MainAbility, s.TrainedSave));
        Assert.Equal<Skill>([Skill.Athletics, Skill.Perception], s.TrainedSkills);
        Assert.Equal(Ability.Constitution, At("kennel_mastiff", 2).Stats.MainAbility);
    }

    /// <summary>ENM 5.3: the spread's step at level 3 moves the main and the secondary ability, and no other.</summary>
    [Fact]
    public void The_main_and_the_secondary_ability_follow_the_spread()
    {
        var wide = Swap(File, PoacherLevel, "\"id\": \"monster.poacher\", \"nativeLevel\": 2, \"levelShift\": [-2, 2]");
        Assert.Equal(new Abilities(0, 2, 0, 0, 1, 0), At("poacher", 2, wide).Stats.Abilities);
        Assert.Equal(new Abilities(0, 3, 0, 0, 2, 0), At("poacher", 3, wide).Stats.Abilities);
        Assert.Equal((13, 4), (At("poacher", 3, wide).Stats.TableHp, At("poacher", 3, wide).Attacks[0].Flat));
        Assert.Equal((16, 4), (At("poacher", 4, wide).Stats.TableHp, At("poacher", 4, wide).Attacks[0].Flat));
        Assert.Equal((13, 14), (At("poacher", 2, wide).Guile, At("poacher", 3, wide).Guile)); // Wisdom is the secondary ability: 1, then 2
    }

    /// <summary>A record that stands off the spread keeps its distance from it: a secondary of 2 at level 2 is 3 at level 3.</summary>
    [Fact]
    public void A_shift_keeps_the_records_difference_from_the_spread() =>
        Assert.Equal(
            new Abilities(0, 3, 0, 0, 3, 0),
            At(
                "poacher", 3,
                Swap(File, PoacherLevel, "\"id\": \"monster.poacher\", \"nativeLevel\": 2, \"levelShift\": [-2, 2]"),
                Swap(File, "{\"dexterity\": 2, \"wisdom\": 1}", "{\"dexterity\": 2, \"wisdom\": 2}")).Stats.Abilities);

    /// <summary>W 17.1: the warhammer's d10 needs the free hand, so the shield holds the Huntsman's die at d8.</summary>
    [Fact]
    public void A_shield_keeps_a_versatile_weapon_to_its_one_handed_die()
    {
        var seven = Swap(File, HuntsmanLevel, "\"id\": \"monster.huntsman\", \"nativeLevel\": 7, \"levelShift\": [0, 1]");
        Assert.Equal(8, At("huntsman", 7, seven).Attacks[0].DieSides);
        Assert.Equal(10, At("huntsman", 7, seven, Swap(File, "\"offHand\": \"item.shield.shield\", ", "")).Attacks[0].DieSides);
    }

    /// <summary>Each attack is made with its own weapon: at level 5 the row's d8 is the longsword's, and the sling stays at d4.</summary>
    [Fact]
    public void Each_attack_rolls_the_die_of_its_own_weapon()
    {
        var five = Swap(File, PoacherLevel, "\"id\": \"monster.poacher\", \"nativeLevel\": 5, \"levelShift\": [-2, 0]");
        var n = At("poacher", 5, five, Swap(File, "\"item.weapon.dagger\"", "\"item.weapon.longsword\""));
        Assert.Equal([4, 8], n.Attacks.Select(a => a.DieSides));
    }

    /// <summary>ENM 7.1: a minion rolls one size smaller, with a weapon too.</summary>
    [Fact]
    public void An_armed_minion_rolls_a_size_less()
    {
        var four = Swap(File, HuntsmanLevel + ", \"role\": \"soldier\", \"rank\": \"standard\"", "\"id\": \"monster.huntsman\", \"nativeLevel\": 4, \"levelShift\": [0, 1], \"role\": \"soldier\", \"rank\": \"minion\"");
        Assert.Equal(6, At("huntsman", 4, four, Swap(File, "\"hp\": 12", "\"hp\": 1")).Attacks[0].DieSides);
    }

    // --- Guile ---

    [Theory]
    [InlineData("kennel_mastiff", 0, 10)]
    [InlineData("kennel_mastiff", 2, 10)]
    [InlineData("huntsman", 1, 12)]
    [InlineData("poacher", 2, 13)]
    [InlineData("whelp", 1, 10)]
    public void Guile_is_10_and_Wisdom_and_proficiency_and_the_role(string id, int level, int guile) => Assert.Equal(guile, At(id, level).Guile);

    // ENM 13.3's example: a level 5 soldier with Wisdom 0.
    [Fact]
    public void Guile_grows_with_proficiency() =>
        Assert.Equal(13, At("huntsman", 5, Swap(File, HuntsmanLevel, "\"id\": \"monster.huntsman\", \"nativeLevel\": 5, \"levelShift\": [0, 1]")).Guile);

    [Fact]
    public void A_minion_has_the_minions_guile_whatever_its_role() =>
        Assert.Equal(10, At("whelp", 1, Swap(File, "\"role\": \"swarmer\"", "\"role\": \"soldier\"")).Guile);

    // --- The tint ---

    [Theory]
    [InlineData(0, LevelTint.Weaker, "weaker than usual")]
    [InlineData(1, LevelTint.None, null)]
    [InlineData(2, LevelTint.Stronger, "stronger than usual")]
    public void The_tint_says_which_way_the_level_moved(int level, LevelTint tint, string? tooltip)
    {
        Assert.Equal(tint, At("whelp", level).Tint);
        string? key = Monsters.TooltipKey(tint);
        Assert.Equal(tooltip, key is null ? null : ItemFixtures.Repository().Find<StringEntry>(key)!.Text);
    }

    // --- Refusals ---

    /// <summary>AR 12.3: at level 0 the Huntsman's AC leaves the band, so its shift starts at its native level.</summary>
    [Theory]
    [InlineData("huntsman", 0)]
    [InlineData("huntsman", 3)]
    [InlineData("poacher", 3)]
    [InlineData("whelp", -1)]
    public void A_level_outside_the_shift_throws(string id, int level) => Assert.Throws<ArgumentOutOfRangeException>(() => At(id, level));

    [Fact]
    public void Rules_without_the_tuning_throw() =>
        Assert.Throws<InvalidOperationException>(() => Monsters.At(RulesContext.Empty, Rules.FindMonster("monster.whelp")!, 1));

    /// <summary>The loader looks at every level of the shift, not at the native one alone.</summary>
    [Theory]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2, 2]", "{\"dexterity\": 2, \"wisdom\": 1}", "{\"dexterity\": 5, \"wisdom\": 1}", "abilities.dexterity", "at level 3 the ability is 6")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2, 2]", "{\"dexterity\": 2, \"wisdom\": 1}", "{\"dexterity\": 2, \"wisdom\": 5}", "abilities.wisdom", "at level 3 the ability is 6")]
    [InlineData("\"nativeLevel\": 2, \"levelShift\": [-2, 0]", "\"nativeLevel\": 3, \"levelShift\": [-2, 0]", "{\"dexterity\": 2, \"wisdom\": 1}", "{\"dexterity\": 2, \"wisdom\": -3}", "abilities.wisdom", "at level 1 the ability is -4")]
    [InlineData("\"nativeLevel\": 2, \"levelShift\": [-2, 0]", "\"nativeLevel\": 2, \"levelShift\": [-1, 0]", "\"hp\": 11", "\"hp\": 1", "hp", "at level 1 the HP is 0")]
    public void A_record_that_a_legal_level_breaks_is_refused(string from, string to, string from2, string to2, string field, string says) =>
        RefusedSaying(File, "$.monsters[2]." + field, says, Swap(File, from, to), Swap(File, from2, to2));
}
```

- [ ] **Step 2: Run them.** The build fails: `Monsters` does not exist.

- [ ] **Step 3: Write the strings.** In `content/strings/en.json`, directly after `monster.whelp.name`:

```json
    {"key": "monsters.tint.stronger", "text": "stronger than usual", "field": "label"},
    {"key": "monsters.tint.weaker", "text": "weaker than usual", "field": "label"},
```

- [ ] **Step 4: Write `Monsters`.** With `row` and `native` the tuning's rows of the new and the native level:
  - a level outside the record's shift throws `ArgumentOutOfRangeException`; rules without the tuning throw `InvalidOperationException`;
  - the main ability is the record's + `row.Main - native.Main`, the secondary likewise, and no other moves;
  - HP is 1 for a minion, else `FloorDiv(hp * row.Hp, native.Hp)`; a flat is `FloorDiv(flat * row.DamageTenths, native.DamageTenths)`, both `checked`;
  - the die of a loadout weapon is `MonsterWeapons.Die` at the **new** level, with `offHandEmpty` when the loadout has no `OffHand`; a natural one's is `NaturalDie` at the new level;
  - guile is 10 + Wisdom **at the new level** (the shifted score) + proficiency at the new level + the role's adjustment, or -2 for a minion;
  - the tint compares the level with the native one.

- [ ] **Step 5: The loader looks at each level.** At the end of each record's part of `Resolve`, for every level of the shift, through `Monsters.Shifted`: the main and the secondary ability are within `UnitStats.MinAbility` to `MaxAbility` (`$.monsters[i].abilities.<ability>`: `at level 3 the ability is 6; it is -3 to 5.`), and the HP is at least 1 (`$.monsters[i].hp`: `at level 1 the HP is 0; it is at least 1.`).

- [ ] **Step 6: Run the verification set.** Core.Tests 10,742.

- [ ] **Step 7: Mutations.**

| Change | Fails |
|---|---|
| either bound of the shift dropped | `A_level_outside_the_shift_throws` |
| the weapon's die, or the natural die, at the native level | `The_numbers_of_each_legal_level` (Huntsman 2; Mastiff 2) |
| the natural die without the minion step; the weapon's without it | `The_numbers_of_each_legal_level` (Whelp 2); `An_armed_minion_rolls_a_size_less` |
| the off hand always, or never, empty | `A_shield_keeps_a_versatile_weapon_to_its_one_handed_die` |
| every attack made with the main hand | `Each_attack_rolls_the_die_of_its_own_weapon` |
| the flat unscaled; scaled by the HP column | `The_numbers_of_each_legal_level`; `The_main_and_the_secondary_ability_follow_the_spread` |
| the HP unscaled; a minion's scaled | `The_numbers_of_each_legal_level` |
| the main, or the secondary, does not move | `The_main_and_the_secondary_ability_follow_the_spread` |
| guile without the minion rule, the role, Wisdom, or with a proficiency of 2 | `A_minion_has_the_minions_guile_whatever_its_role`; `Guile_is_10_and_Wisdom_and_proficiency_and_the_role`, twice; `Guile_grows_with_proficiency` |
| guile with the record's Wisdom, not the shifted one | `The_main_and_the_secondary_ability_follow_the_spread` |
| either tint dropped | `The_tint_says_which_way_the_level_moved` |
| the loader's look dropped; its low bound; its high bound; only the main, or only the secondary; its HP rule | `A_record_that_a_legal_level_breaks_is_refused` |

- [ ] **Step 8: Commit.**

```bash
git add content/strings/en.json src/Core/Monsters/Monsters.cs src/Core/Monsters/MonstersKind.cs src/Core/Monsters/MonsterDefinition.cs src/Core/Stats/StatNumbers.cs src/Core/Content/ContentHashes.g.cs tests/Core.Tests/MonsterShiftTests.cs
git commit -m "A monster at each level of its shift"
```

---

### Task 7: What a monster costs

**Files:**
- Create: `src/Core/Monsters/MonsterCost.cs`, `tests/Core.Tests/MonsterCostTests.cs`

**Interfaces:**
- Consumes: `MonsterTuning.LevelCost`, `MaxCostSpan`; `ExperienceRules.Split(int band, ImmutableArray<int> costs)` and its constants (M1-21f).
- Produces:

```csharp
public static class MonsterCost
{
    /// The level cost at level - roomLevel; max(2, FloorDiv(that, 3)) for a minion (ENM 7.1, 10.1). ArgumentOutOfRangeException for a
    /// difference of more than 3, and for the ranks elite (M2-10) and boss (M1-24).
    public static int Of(MonsterTuning tuning, int level, UnitRank rank, int roomLevel);
}
```

- [ ] **Step 1: Write the failing tests.** Create `tests/Core.Tests/MonsterCostTests.cs`:

```csharp
using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.MonsterModel;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 6: what a monster costs (ENM 7.1, 10.1), and how the Kennel Wood's groups split their experience by it (ENM 16).</summary>
public class MonsterCostTests
{
    private static readonly MonsterTuning Tuning = ItemFixtures.Repository().All<MonsterTuning>()[0];

    [Theory]
    [InlineData(-3, 4, 2)]
    [InlineData(-2, 5, 2)]
    [InlineData(-1, 7, 2)]
    [InlineData(0, 10, 3)]
    [InlineData(1, 14, 4)]
    [InlineData(2, 20, 6)]
    [InlineData(3, 28, 9)]
    public void The_cost_follows_the_level_against_the_rooms(int difference, int standard, int minion)
    {
        foreach (int room in new[] { 3, 6 })
        {
            Assert.Equal(
                (standard, minion),
                (MonsterCost.Of(Tuning, room + difference, UnitRank.Standard, room), MonsterCost.Of(Tuning, room + difference, UnitRank.Minion, room)));
        }
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(0, 4)]
    public void A_level_more_than_3_from_the_rooms_has_no_cost(int level, int room) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MonsterCost.Of(Tuning, level, UnitRank.Standard, room));

    [Theory]
    [InlineData(UnitRank.Elite)]
    [InlineData(UnitRank.Boss)]
    public void A_rank_without_a_cost_by_level_throws(UnitRank rank) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MonsterCost.Of(Tuning, 1, rank, 1));

    /// <summary>
    /// The Kennel Wood's groups (EP 6.17, 7.3; open decisions ruling 3): a patrol, a level 0 Mastiff; the first guard post, a
    /// Huntsman and a Whelp; K1, a Huntsman and a Poacher at room level 2; and the lair, a Mastiff and two Whelps, which costs 16 at
    /// room level 2 and 13 at room level 1, where the Mastiff is level 0.
    /// </summary>
    [Theory]
    [InlineData(ExperienceRules.Patrol, 1, "monster.kennel_mastiff 0", "7", "70")]
    [InlineData(ExperienceRules.GuardPost, 1, "monster.huntsman 1, monster.whelp 0", "10, 2", "84, 16")]
    [InlineData(ExperienceRules.GuardPost, 2, "monster.huntsman 1, monster.poacher 0", "7, 5", "59, 41")]
    [InlineData(ExperienceRules.Lair, 1, "monster.kennel_mastiff 0, monster.whelp 1, monster.whelp 1", "7, 3, 3", "76, 32, 32")]
    [InlineData(ExperienceRules.Lair, 2, "monster.kennel_mastiff 2, monster.whelp 2, monster.whelp 2", "10, 3, 3", "88, 26, 26")]
    public void A_groups_experience_is_split_by_its_costs(int band, int room, string members, string costs, string shares)
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());
        ImmutableArray<int> cost =
        [
            .. members.Split(", ").Select(member =>
            {
                string[] parts = member.Split(' ');
                var monster = rules.FindMonster(parts[0])!;
                int level = Monsters.At(rules, monster, int.Parse(parts[1])).Stats.Level; // a level of its shift
                return MonsterCost.Of(Tuning, level, monster.Rank, room);
            }),
        ];
        Assert.Equal(costs, string.Join(", ", cost));
        Assert.Equal(shares, string.Join(", ", ExperienceRules.Split(band, cost)));
    }
}
```

- [ ] **Step 2: Run them.** The build fails: `MonsterCost` does not exist.

- [ ] **Step 3: Write `MonsterCost.Of`** as its summary says.

- [ ] **Step 4: Run the verification set.** Core.Tests 10,758; the hashes of Task 6.

- [ ] **Step 5: Mutations.**

| Change | Fails |
|---|---|
| either bound of the difference dropped | `A_level_more_than_3_from_the_rooms_has_no_cost` |
| the difference reversed; the minion's floor of 2 dropped | `The_cost_follows_the_level_against_the_rooms` |
| an elite and a boss priced as a standard | `A_rank_without_a_cost_by_level_throws` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Monsters/MonsterCost.cs tests/Core.Tests/MonsterCostTests.cs
git commit -m "What a monster costs"
```

---

### Task 8: Generation's hash and the class gate

**Files:**
- Modify: `src/Core/Validation/Checks/ClassChecks.cs`, `tests/Core.Tests/{ClassCheckTests,ContentHashTests}.cs`

**Interfaces:**
- Consumes: `MonstersKind.File`, `MonsterDefinition.AtWills`. Produces: no new member; `ClassGatedContentCheck.Reads` ends with `MonstersKind.File`.

- [ ] **Step 1: Write the failing tests.** The at-will of the fixture costs nothing and is linked by a feature used on the own turn: that is the one form that both the class loader and the monster loader accept.

```diff
=== tests/Core.Tests/ClassCheckTests.cs
@@ -4,0 +5 @@
+using Dungeon.Core.MonsterModel;
@@ -54 +55 @@
-            [Classes, OptionsKind.File, PoolsKind.File, StancesKind.File, EmpowerKind.File, SubclassesKind.File, TalentsKind.File, ItemsKind.File],
+            [Classes, OptionsKind.File, PoolsKind.File, StancesKind.File, EmpowerKind.File, SubclassesKind.File, TalentsKind.File, ItemsKind.File, MonstersKind.File],
@@ -580,0 +582,15 @@
+    /// <summary>M1-22a: a monster holds no ability that a class's feature or option links, and the failure is at the at-will.</summary>
+    [Fact]
+    public void A_monster_with_a_classs_ability_fails()
+    {
+        const string Shout = "ability.test.shout";
+        var failure = Assert.Single(new ClassGatedContentCheck().Run(ItemFixtures.RepositoryWith(
+            Append(Abilities, $"  {{\"id\": \"{Shout}\", \"kind\": \"atWill\", \"cost\": \"none\", \"target\": {{\"shape\": \"self\"}}, \"effects\": [\"cond.dodging\"]}}"),
+            Swap(Classes, "\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"]", "\"effectKinds\": [\"action.extra\"]"),
+            OnslaughtLinks(Shout),
+            Ungranted("ability.vanguard.onslaught"),
+            Swap(MonstersKind.File, "[\"natural.claw\", \"act.shove\", \"act.shove_prone\"]", $"[\"natural.claw\", \"{Shout}\"]"))));
+        Assert.Equal((MonstersKind.File, "$.monsters[1].atWills[1]"), (failure.File, failure.Field));
+        Assert.Contains($"\"monster.kennel_mastiff\" names \"{Shout}\" of the class layer", failure.Problem, StringComparison.Ordinal);
+    }
+
=== tests/Core.Tests/ContentHashTests.cs
@@ -90,0 +91,17 @@
+    /// <summary>OD-26, M1-22a: what a monster is and costs is part of <c>genContentHash</c>; its name is not.</summary>
+    [Fact]
+    public void Editing_a_monster_or_its_tuning_changes_the_generation_hash()
+    {
+        var files = ReadRepositoryContent();
+        var before = ContentHashing.Compute(ContentLoader.Load(files));
+
+        Assert.NotEqual(before.GenContent, Edited("monsters/monsters.json", "\"hp\": 14", "\"hp\": 15").GenContent);
+        Assert.NotEqual(before.GenContent, Edited("monsters/tuning.json", "[4, 5, 7,", "[3, 5, 7,").GenContent);
+        var renamed = Edited("strings/en.json", "\"Kennel Mastiff\"", "\"Kennel Dog\"");
+        Assert.Equal((before.Manifest, before.GenContent), (renamed.Manifest, renamed.GenContent));
+        Assert.NotEqual(before.Display, renamed.Display);
+
+        ContentHashSet Edited(string file, string from, string to) => ContentHashing.Compute(ContentLoader.Load(
+            files.Select(f => f.Name == file ? f with { Text = ReplaceFirst(f.Text, from, to) } : f).ToArray()));
+    }
+
```

- [ ] **Step 2: Run them.** `--filter "FullyQualifiedName~ClassCheckTests|FullyQualifiedName~ContentHashTests"`: `Each_check_declares_the_files_it_reads` and `A_monster_with_a_classs_ability_fails` fail. The hash test passes already: it pins what Tasks 1 and 3 built.

- [ ] **Step 3: The check reads the monsters.** The item loop and the monster loop share the local function `Names`; the failure text stays as it is.

```diff
=== src/Core/Validation/Checks/ClassChecks.cs
@@ -10,0 +11 @@
+using Dungeon.Core.MonsterModel;
@@ -587 +588 @@
-/// <c>tags</c>: none is the id of a loaded class, subclass, feature of either, option, pool, stance, talent or Empower line, or
+/// <c>tags</c> and a monster's <c>atWills</c>: none is the id of a loaded class, subclass, feature of either, option, pool, stance, talent or Empower line, or
@@ -604 +605,2 @@
-            ItemsKind.File)
+            ItemsKind.File,
+            MonstersKind.File)
@@ -616 +618,14 @@
-            for (int j = 0; j < item.Tags.Length; j++)
+            Names(ItemsKind.File, item.Id, Member(Item("$.items", i), "tags"), item.Tags);
+        }
+
+        // A monster's reaction needs no look: no feature and no option can link a reaction (ClassJson.NeedTrigger).
+        var monsters = content.RecordsIn(MonstersKind.File);
+        for (int i = 0; i < monsters.Length; i++)
+        {
+            var monster = (MonsterDefinition)monsters[i];
+            Names(MonstersKind.File, monster.Id, Member(Item("$.monsters", i), "atWills"), monster.AtWills);
+        }
+
+        void Names(string file, string record, string field, ImmutableArray<string> ids)
+        {
+            for (int j = 0; j < ids.Length; j++)
@@ -618 +633 @@
-                if (NamedRecords.Contains(classIds, item.Tags[j]))
+                if (NamedRecords.Contains(classIds, ids[j]))
@@ -620,4 +635 @@
-                    fail(
-                        ItemsKind.File,
-                        Item(Member(Item("$.items", i), "tags"), j),
-                        $"\"{item.Id}\" names \"{item.Tags[j]}\" of the class layer; no content is gated by class (CL 12.2).");
+                    fail(file, Item(field, j), $"\"{record}\" names \"{ids[j]}\" of the class layer; no content is gated by class (CL 12.2).");
```

- [ ] **Step 4: Run the verification set.** Core.Tests 10,760.

- [ ] **Step 5: Mutations.**

| Change | Fails |
|---|---|
| the monsters are not read | `A_monster_with_a_classs_ability_fails` |
| the items are not read | `An_item_naming_a_class_layer_id_fails` |
| `MonstersKind.File` not in `Reads` | `Each_check_declares_the_files_it_reads` |
| `MonstersKind.ReadByGeneration` false | `Exactly_these_files_are_read_by_generation`, `Generator_output_matches_the_committed_file` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Validation/Checks/ClassChecks.cs tests/Core.Tests/ClassCheckTests.cs tests/Core.Tests/ContentHashTests.cs
git commit -m "Generation and the class gate read the monsters"
```

---

### Task 9: Close-out docs

**Files:**
- Modify: `content/README.md`, `docs/roadmap/README.md`, `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md`, `docs/roadmap/m4-breadth.md`, `docs/superpowers/specs/2026-11-16-enemies-design.md`, `docs/superpowers/specs/2026-12-09-open-decisions-rulings-design.md`
- Create: `docs/superpowers/specs/2027-01-01-m1-22-split-design.md`

**Interfaces:** none. The spec edit at ENM 7.3 and its pointer in OD 1.2 (c) say plainly that an approved line is changed. Lines of a table row stay one line.

- [ ] **Step 1: Apply the edits.** LEAD: put the PR's link in place of the word `LEAD` in the notes once it exists.

````diff
=== content/README.md
@@ -28,0 +29,2 @@
+| `monsters/monsters.json` | `{"monsters": [...]}`: the monster records (ENM 5.1, 19.1; M1-22a), one `MonsterDefinition` per monster, ids starting `monster.`: `{id, nativeLevel, levelShift [lowest, highest], role, rank, abilities?, main, secondary, dexSlot, hp, trainedSave, skills, speed, size, armour {natural}?, attacks [{ability, item or natural {type, reach}, flat}], atWills, reaction?, armed, loadout {mainHand, offHand?, spare?, armour?}?, behaviour, morale, themes, family?}`. The numbers are those of the native level; `Monsters.At` gives those of each level of the shift. An ability left out of `abilities` is 0. Roles `brute`, `soldier`, `marksman`, `swarmer`; ranks `minion` (1 HP) and `standard`. Each at-will is a record of `abilities/abilities.json`, and each weapon attack among them, which must declare the ability it rolls, has one row in `attacks`. Refused: what every monster may do (Dash, Disengage, Dodge, Search) in `atWills`; the opportunity attack as `reaction`; `armed` that does not match the loadout; an HP above 10000 or a flat above 1000; a speed outside 3 to 8; gear of the wrong kind, with properties, or that no attack uses; an off hand beside a two-handed weapon; natural armour over worn armour; a `dexSlot` that `main` and `secondary` contradict; a level of the shift outside 0 to 12 or 2 from the native one, or one that puts an ability outside -3 to 5 or the HP under 1. Every field or value of a later step is refused with the step's name (roles, ranks, behaviours and morales of the design too). Generation reads the file. Each monster needs the string `<id>.name`, and each weapon attack `ability.<id>.name`. |
+| `monsters/tuning.json` | One JSON object (not a record array): the monster tuning (ENM 5.3, 6.2, 10.1, 13.3; M1-22a), read as one `MonsterTuning` record with id `monsterTuning`: `rows` (13 rows `{level, hp, damageTenths, main, secondary}`, levels 0 to 12 in order; HP and damage per hit, in tenths, rise, to at most 10000; the abilities do not fall, and `secondary` is below `main`, which is at most 5), `roles` (`{guile}`, -2 to 2, for each of the four roles), `levelCost` (7 rising numbers of 1 to 10000: the cost of a monster 3 levels below its room to 3 above). Generation reads the file |
=== docs/roadmap/README.md
@@ -6561,0 +6562,101 @@
+### M1-22a notes for owners
+
+M1-22a ([plan](../superpowers/plans/2027-01-01-m1-22a-monster-records.md)). PR: LEAD. It is the first of six PRs for M1-22.
+
+**What was built.** The four monsters of the Kennel Wood (the Kennel Mastiff, the Huntsman, the Poacher and the Whelp) are content
+records, with their five attacks, their names and the table that their numbers come from. The rules can say what each is at every
+level it may have, and what it costs of a room's budget. **Nothing changes on screen or in play:** no foe is made from a record
+before M1-22d, and none is placed on a floor before M1-31. No box of M1-22 is ticked.
+
+Rules 48, save version 33. Rules 48 marks that the rules load more content. **Saves and command logs of rules 47 still load,** since
+only the save version is compared and it did not move; nothing in them changed.
+
+| Monster | Level | HP | One hit | Guile |
+|---|---|---|---|---|
+| Kennel Mastiff | 0, **1**, 2 | 10, 14, 17 | claw: d4+2, d4+3, d6+3, and Bleeding 1 | 10 |
+| Huntsman | **1**, 2 | 12, 15 | maul: d4+2, d6+2 | 12 |
+| Poacher | 0, 1, **2** | 6, 8, 11 | sling or knife: d4+1, d4+2, d4+3 | 13 |
+| Whelp | 0, **1**, 2 | 1 | bite: d4 | 10 |
+
+The bold level is the one the record is written for. Bleeding 1 is 1 damage at the start of each of the target's turns, for 3 turns.
+
+**Told to the owner, decided by the lead under the owner's standing delegation.** The points below, the plan calls and the
+carries are the lead's decisions. The owner has not ruled on them, and each can still be changed.
+1. **The lair costs 13 points where its room is level 1,** not 14 to 16: a level 0 Mastiff and two Whelps. The open decisions record
+   left this pick to the owner at M1-22 (section 7 item 5). Nothing dearer is legal there, and the lair gives the same 140
+   experience. The other ways are to loosen the 60% guard, or to use only the floor order whose lair is at room level 2. M1-31's box
+   says it now.
+2. **A line agreed on 2026-12-09 is changed: a monster's die follows its level.** Enemies design 7.3 said that the die stays when a
+   monster's level is shifted. With its own d4 a level 2 Mastiff would deal 5.5 a hit, under the allowed floor of 5.61; with that
+   level's d6 it deals 6.5. To keep the old line, the Mastiff would stop at level 1, and the lair at room level 2 would cost 13
+   points too.
+3. **The claw's Bleeding is 1 a turn.** At 2, the lair at room level 1 would take a level 1 hero of 18 HP and AC 11 from full to
+   0 HP in the first round in 0.535% of fights, over the limit of 0.5% (the lead's figure; M1-22b builds the check).
+4. **M1-22 is six PRs:** the records (this one), the guards, the kit checks, the hounds in play, the armed foes in play, and the foe
+   that Bar the Way stops. The [split record](../superpowers/specs/2027-01-01-m1-22-split-design.md) gives each line of the step
+   its PR or its later step.
+5. **Cooldowns, and with them the Mastiff's Charge, move to M1-23.** No monster of M1-22 has a limited ability. The Mastiff is plainer
+   until then.
+6. **The Poacher's Flushing Shot moves to M2-10,** where the enemies design puts it.
+7. **A brute's main ability is Constitution.** So the Mastiff's attack bonus is 1 lower than the Huntsman's.
+8. **The Poacher's knife rolls Strength,** which is 0, so it is weak in melee.
+9. **Three attack names are new:** Hunting Maul, Hunting Sling and Hunting Knife. Bite and Claw were on the name list.
+10. **A shifted monster's flat damage follows the table's damage per hit.** Enemies design 7.3 did not say which column. The flat of
+    the column's example would put the level 0 Mastiff at 3.5 a hit, under its floor of 3.57.
+11. **Values that no design fixes are the lead's:** the trained saves (Will for the Huntsman, Reflex for the others), the skills, the
+    Whelp's small size and its natural armour of -1, the Poacher written at level 2 with Wisdom second, and the Huntsman's Dexterity
+    as its secondary ability. Armour design 12.3 has that slot as `other`; the AC is the same 16.
+12. **Most Poachers will look "weaker than usual".** The record is written at level 2, and the only Poacher that M1 places is level 0,
+    so it shows that tint from M1-25, as the patrol's Mastiff does. Written at level 1 it would lose its level 2.
+13. **The Mastiff is over the power ceiling of enemies design 6.5** once its Bleeding is counted: 1333 at level 0 and 1256 at level 1,
+    against 1200. M1-22b gives it one named exception or changes the record.
+
+Plan calls, in short (the plan gives the reasons):
+1. The code is in `src/Core/Monsters`, namespace `Dungeon.Core.MonsterModel`.
+2. The tuning holds only what this PR reads. M1-22b adds the AC, attack and difficulty columns, the bands, the role shapes, the
+   guards and the reference hero; M1-22c what its checks read.
+3. A minion's guile and its third of the cost are rules in code.
+4. `Monsters.At` takes the rules, since a die needs the weapon and the weapon tuning.
+5. A field of a later step is refused with that step's name; `uses`, `cooldown` and `readyAt` are an ability's fields, and unknown here.
+6. A record does not list what every monster may do (Dash, Disengage, Dodge, Search, the opportunity attack).
+7. A natural attack declares the ability it rolls, as a weapon's does.
+8. Issue gear has no properties.
+9. The loader checks that each level of the shift can exist. Whether its numbers are in their bands is M1-22b's.
+10. Speed, size, skills, armour, behaviour, morale, themes and family are on the records before something reads them (M1-22b to
+    M1-22d, M1-23, M1-31, M2-10), since they are fields of the enemies design's record (ENM 5.1, M1) and the loader cross-checks
+    them. Their values are the lead's, but for what open decisions ruling 3 fixed for the Whelp.
+11. Themes and families are closed lists until M2-11.
+12. The fixture attack `natural.bite` of the tests is now `natural.test_bite`, since the content has that id.
+13. The loaders bound HP, flat damage and the tuning's numbers far above the design's, so that no record can overflow a shift.
+
+Behaviour changes: none in play. New refusals at load: what `content/README.md` lists for the two new files, and
+`content.CL122.ClassGatedContent` fails a monster that has an ability of a class.
+
+Test numbers that moved: Core.Tests 10,502 → 10,760 (by task: 10,540, 10,556, 10,611, 10,673, 10,703, 10,742, 10,758, 10,760, 10,760);
+Analyzers.Tests 308, unchanged. New files: `MonsterTuningTests`, `MonsterAbilityTests`, `MonsterRecordTests`,
+`MonsterReferenceTests`, `MonsterShiftTests`, `MonsterCostTests`. All three content hashes moved; the generation version stays 1,
+as nothing is generated from the records yet. The name list has 2,900 entries (2,897 before), 344 retired.
+
+| Id | Built in M1-22a | Left |
+|---|---|---|
+| ENM 5 | the record; abilities, HP, guile, die and flat damage at each level | the bands and the save lever: M1-22b; the derived numbers on a unit: M1-22d |
+| ENM 6.4, 6.5 | | the guards, power (6.5 in part: conditions are priced in M1-23): M1-22b |
+| ENM 7.1 | minion and standard: HP, die, guile, cost | the kit caps: M1-22c; the shared slot: M1-22d; boss: M1-24; elite: M2-10 |
+| ENM 7.3 | the shift and its tint's two texts | the AC check: M1-22c; the tint on screen: M1-25 |
+| ENM 9 | at-wills and a reaction | the caps: M1-22c; cooldowns: M1-23 |
+| ENM 10.1 | the cost of a unit | the budget and the fill: M1-31 |
+| ENM 15 | the loadout of an armed monster | its use: M1-22e; a carried notable: M1-33; `improvised`: with Disarmed (Later) |
+| ENM 17.1, RS 8.4 | the four records | Charge: M1-23; Flushing Shot: M2-10 |
+| AR 12 | natural armour, the Dexterity slot and the loadouts of AR 12.3 as data (the Huntsman's slot is `secondary`, not `other`) | the AC in play: M1-22d; its envelope: M1-22c |
+
+Carries, each also in its step: M1-22b to M1-22f (in M1-22 and the split record); M1-23 (cooldowns, `limited` with the ability that
+a shift of -2 drops, `bonus`, Charge with a box, the readers of `behaviour`); M1-24 (the boss rank, behaviour and morale,
+`signature`, a boss's guile, HP and cost, the claw's Bleeding); M1-27 (the theme's id); M1-31 (the frozen cost; the 13-point lair, in
+its box; the readers of `themes` and `family`; **the generation hash, which does not cover the items, the weapon tuning and the
+abilities that a monster's dice and effects come from**); M1-33 (`notableSlot`, `loadout.carried`); M2-10 (the other roles,
+behaviours and `steady`, elites, traits, senses, the shield bash, the reader of `morale`, the Houndmaster's knife, Flushing Shot
+with a box); M2-11 (theme records); M2-17 (`allowedAwareness`); Later, with Disarmed (`improvised`) and the rust rule
+(`armour.metal`).
+
+Next step after merge: M1-22b (the guards).
+
@@ -6714 +6815 @@
-**Next step to start:** M1-22, [monsters and the Kennel roster](m1-vertical-slice.md#m1-22-monsters-and-the-kennel-roster), once M1-21f is merged. M1-21 is complete with it.
+**Next step to start:** M1-22b, the guards of [monsters and the Kennel roster](m1-vertical-slice.md#m1-22-monsters-and-the-kennel-roster), once M1-22a is merged.
=== docs/roadmap/m1-vertical-slice.md
@@ -3344,2 +3344,26 @@
-**Delivers:** monster record and derived values, including guile (SM 6;
-moved here from M1-08); ranks; `readyAt`;
+**Delivers:**
+In six PRs ([split record](../superpowers/specs/2027-01-01-m1-22-split-design.md),
+which gives every line below its PR or its later step), decided by the
+lead under the owner's standing delegation.
+**M1-22a
+([plan](../superpowers/plans/2027-01-01-m1-22a-monster-records.md)):**
+the monster records, their tuning and attacks, the level shift and the
+cost (no box; rules 48, save 33: nothing in play changes). **M1-22b:**
+the bands, the guards against the reference hero, the level 0 waiver,
+power and the group rows (boxes 2 and 4), with the Mastiff's one named
+power exception (ENM 6.5 counts its Bleeding tick), and with the reason
+why `defaultMonsterProfile` stays refused, in its refusal and at W 20.1
+and AR 16.1. **M1-22c:** the kit checks,
+`ThemeSix`, the AC envelope and the armour rules (boxes 1, 3 and 5).
+**M1-22d:** the Mastiff and the Whelp in play (no box; a save change).
+**M1-22e:** the Huntsman and the Poacher in play (boxes 7 and 9).
+**M1-22f:** the foe that Bar the Way stops, and the close (boxes 6 and
+8).
+M1-22a sends out of this step, by refusals that name the later step: the
+shield bash, `traits` (the `armoured` trait with them), elites and the
+other roles (M2-10); `metal` (the rust rule) and `improvised` (with
+Disarmed), both Later.
+
+The whole step: monster record and derived values, including guile (SM 6;
+moved here from M1-08); ranks; [`readyAt`, with `turnsTaken`, is moved
+to M1-23 by M1-22a: no record of this step has a limited ability];
@@ -3624 +3648,2 @@
-`uses` and `cooldown`. Carried from M1-13a: the condition `ai` and
+`uses` and `cooldown`, with `readyAt` and `turnsTaken` (moved here from
+M1-22 by M1-22a; a save change). Carried from M1-13a: the condition `ai` and
@@ -3763,0 +3789,12 @@
+- Carried from M1-22a:
+  - the fields `limited` and `bonus` of a monster record, which
+    `MonstersKind` refuses by name until here. `uses`, `cooldown` and
+    `readyAt` are an ability's fields (ENM 9.3) and not a monster's;
+  - the Mastiff's Charge (ENM 17.1, RS 8.4): a limited ability with a
+    cooldown, and the move-then-attack shape that no record has yet
+    (`AbilityRules` refuses a hook on a weapon attack);
+  - the last line of ENM 7.3 (a type shifted by -2 drops its second
+    limited ability) is built with `limited`: `Monsters.At` gives the
+    attacks only;
+  - the first reader of `MonsterDefinition.Behaviour`: the four profiles
+    are on the records.
@@ -3783,0 +3821,2 @@
+- [ ] The Kennel Mastiff's record has Charge, and its cooldown survives a
+  save (test; carried from M1-22a).
@@ -3805,0 +3845,8 @@
+Carried from M1-22a: what `MonstersKind` refuses by name on a monster
+record until here: the rank `boss`, the field `signature`, the morale
+`fearless` and the behaviour `boss` (ENM 14.2, 17.3). Also a boss's guile
+adjustment of +2, which goes before its role's in `Monsters.At` (ENM
+13.3); its HP, which is `hpByPartySize` and not the record's `hp` (ENM
+17.5); and its cost, which is authored (`MonsterCost.Of` throws for the
+rank). Old Ragged's claw may use `natural.claw` only with its Bleeding of
+1; another value is another ability record.
@@ -4207,0 +4255,3 @@
+- Carried from M1-22a: the theme's id is `theme.kennel_wood`, as the
+  `themes` of the monster records name it (`MonstersKind` holds the
+  closed list until M2-11).
@@ -4401,0 +4452,13 @@
+- Carried from M1-22a: a unit's cost is `MonsterCost.Of` at its home
+  room's level, frozen at placement (ENM 10.1). The lair at room level 1
+  is a level 0 Mastiff with two level 1 Whelps, 13 points, under the
+  fill of 14: no legal fill costs more there. It is worth the same 140
+  experience. `themes` and `family` on the monster records get their
+  first reader here (the theme's roster; a Pack is one family, EP 6.1);
+  the theme's id is `theme.kennel_wood`.
+- Carried from M1-22a: `genContentHash` covers `monsters/monsters.json`
+  and `monsters/tuning.json` only. A monster's dice come from
+  `items/items.json` and `items/weapons.json`, and its attacks' effects
+  from `abilities/abilities.json`. Once placement reads
+  `earliestRoomLevel` (M1-22b), which depends on them, this step adds
+  those kinds to the hash or freezes the value another way.
@@ -4410,2 +4473,3 @@
-- [ ] The lair is a Dormant Pack filled 14-16 in both floor orders (the
-  two legal floor-1 room orders, FL line 886) (test).
+- [ ] The lair is a Dormant Pack filled 14-16, or 13 at room level 1, in
+  both floor orders (the two legal floor-1 room orders, FL line 886)
+  (test; the 13 from M1-22a).
@@ -4576,0 +4641,4 @@
+- Carried from M1-22a: the fields `notableSlot` and `loadout.carried` of
+  a monster record, which `MonstersKind` refuses by name until here (ENM
+  15.1, 15.3). A loadout item with properties is refused too: issue gear
+  has none.
=== docs/roadmap/m2-full-run.md
@@ -698,0 +699,8 @@
+Carried from M1-22a: what `MonstersKind` refuses by name on a monster record until here: the roles skirmisher, hinderer, leader
+and lurker; the rank elite (its cost too: `MonsterCost.Of` throws) and `promotable`; `traits`, `senses`, `concentrates` and
+`mindless` (whose guile goes after a boss's and before the role's, ENM 13.3); an attack with the `offHand` item (a shield bash, AR 10.5); the morale `steady`; and the behaviours
+automaton, raider, protector, disruptor, commander, stalker, ambusher, opportunist and sentinel (ENM 17.3). `morale` is on the
+records and gets its first reader here. The Poacher's Flushing Shot, a limited area (ENM 17.1: M2), is this step's. The
+Houndmaster's hunting knife (RS 8.4, slashing) has the printed name of the Poacher's knife attack (Hunting Knife: a dagger,
+piercing); this step names or retypes one.
+
@@ -705,0 +714 @@
+- [ ] The Poacher's record has Flushing Shot (test; carried from M1-22a).
@@ -719,0 +729,4 @@
+Carried from M1-22a: the themes and the families a monster record may
+name are closed lists in `MonstersKind` (`theme.kennel_wood`; `hound`).
+The theme records of this step replace the first.
+
@@ -859,0 +873,3 @@
+Carried from M1-22a: `allowedAwareness` on the monster records (EP-9),
+which `MonstersKind` refuses by name until here.
+
=== docs/roadmap/m4-breadth.md
@@ -87 +87,5 @@
-on a soldier is the role's Interpose (AR 10.3; carried from M1-17e).
+on a soldier is the role's Interpose (AR 10.3; carried from M1-17e);
+Disarmed, and with it a monster's `improvised` attack at −30% (ENM 15.5;
+W 13, 16); the rust rule (AR 9.4), which reads `metal` on a monster's
+natural armour. `MonstersKind` refuses both fields by name until then
+(carried from M1-22a).
=== docs/superpowers/specs/2026-11-16-enemies-design.md
@@ -729,2 +729,14 @@
-  as `FloorDiv(value × newRow, nativeRow)` (3.1), and the die is
-  unchanged;
+  as `FloorDiv(value × newRow, nativeRow)` (3.1). Flat damage takes the
+  ratio of the "damage per hit" column, held in tenths **(M1-22a,
+  2027-01-01: the column is the lead's reading under the owner's standing
+  delegation; this section named none, and the flat of the column's
+  example would put a level 0 Kennel Mastiff at d4+1 = 3.5, under its
+  band's floor of 3.57)**. A minion's HP stays 1 (7.1);
+- **the die follows the new level's row**, as at any level: the smaller
+  of the weapon's and the row's (5.4), a size less for a minion.
+  **(Changed 2027-01-01, M1-22a: the line agreed on 2026-12-09 read "the
+  die is unchanged". Decided by the lead under the owner's standing
+  delegation. Reason: with its native d4 a level 2 Kennel Mastiff deals
+  5.5 a hit, under the band's floor of 5.61; with the row's d6 it deals
+  6.5. To keep the old line, the Mastiff's shift would be [-1, 0], and
+  the lair at room level 2 would cost 13 points.)**
@@ -3691 +3703,27 @@
-Illustrative:
+**As built in M1-22a** (`content/monsters/monsters.json`; every field is
+in [`content/README.md`](../../../content/README.md)):
+
+```json
+{ "id": "monster.huntsman", "nativeLevel": 1, "levelShift": [0, 1],
+  "role": "soldier", "rank": "standard",
+  "abilities": { "strength": 2, "dexterity": 1 },
+  "main": "strength", "secondary": "dexterity", "dexSlot": "secondary",
+  "hp": 12, "trainedSave": "will", "skills": ["athletics", "perception"],
+  "speed": 6, "size": "medium",
+  "attacks": [{ "ability": "atk.huntsman_maul", "item": "mainHand", "flat": 2 }],
+  "atWills": ["atk.huntsman_maul", "act.shove", "act.shove_prone"],
+  "reaction": "react.interpose", "armed": true,
+  "loadout": { "mainHand": "item.weapon.warhammer", "offHand": "item.shield.shield", "armour": "item.armour.chain_shirt" },
+  "behaviour": "holder", "morale": "normal", "themes": ["theme.kennel_wood"] }
+```
+
+It differs from the sample below: `main` and `secondary` name the two
+abilities of the spread (5.3); `attacks` gives each weapon at-will its
+weapon and its flat damage (5.3), or `natural {type, reach}`;
+`loadout.spare` is a second weapon; `armour {natural}`, `size` and
+`family` are the fields of 5.1; abilities have their full names, and one
+left out is 0. The fields of a later step are refused by name until it
+reads them **(M1-22a, decided by the lead under the owner's standing
+delegation)**.
+
+Illustrative, with the fields of later steps:
=== docs/superpowers/specs/2026-12-09-open-decisions-rulings-design.md
@@ -128 +128,2 @@
-  725-728). A shift whose AC leaves the band is illegal (ENM lines
+  725-728). [Changed by M1-22a, 2027-01-01, by the lead under the owner's
+  standing delegation: the die follows the new row too, ENM 7.3.] A shift whose AC leaves the band is illegal (ENM lines
@@ -614 +615,2 @@
-   picks at M1-22.
+   picks at M1-22. [M1-22a, 2027-01-01: the lead took the 13-point lair
+   under the owner's standing delegation; the owner has not ruled on it.]
````

- [ ] **Step 2: The split record.** Create `docs/superpowers/specs/2027-01-01-m1-22-split-design.md`:

```markdown
# The Split of M1-22: Design

Date: 2027-01-01
Status: decided by the lead under the owner's standing delegation. The
owner has ruled on none of it, and each point can still be changed. Each
is told to the owner in the PR that builds it.
Parents: [M1-22](../../roadmap/m1-vertical-slice.md#m1-22-monsters-and-the-kennel-roster),
the enemies design (ENM), the weapons design (W), the armour design (AR),
the [open decisions rulings](2026-12-09-open-decisions-rulings-design.md)
(OD). Other abbreviations are the roadmap index's.

This record says which PR of M1-22 takes each Delivers and "Carried from"
line of the step, which later step takes the rest, and what binds the
later PRs' plans. An approved design or a ruling of the owner goes before it.

## 1. The six PRs

| PR | Branch | Scope | Rules, save | Boxes |
|---|---|---|---|---|
| M1-22a | `m1-22a-monster-records` | the records, the tuning, the level shift, the cost | 48, 33 | none |
| M1-22b | `m1-22b-monster-guards` | the bands, the guards against the reference hero, the level 0 waiver, power, the group rows | no bump | 2, 4 |
| M1-22c | `m1-22c-kit-checks` | the kit caps, `ThemeSix`, the AC envelope and the armour rules, the README tables | no bump | 1, 3, 5 |
| M1-22d | `m1-22d-hounds` | the Mastiff and the Whelp in play | next, 34 | none |
| M1-22e | `m1-22e-armed-foes` | the Huntsman and the Poacher in play | next, no new shape | 7, 9 |
| M1-22f | `m1-22f-stopped-foe` | the foe that Bar the Way stops, and the close | next, no new shape | 6, 8 |

Boxes are the Done-when boxes of M1-22, counted from the top. A version
number is the next free one when the PR is made. The save version rises
only for a changed shape; the rules version when a reachable outcome or
the content that the rules load changes.

## 2. Decisions

1. **The die of a shifted monster follows the new level's row.** This
   changes an approved line of ENM 7.3, which says so now.
2. **The lair at room level 1 costs 13 points** (OD section 7 item 5 left
   the pick to the owner at M1-22).
3. **The claw's Bleeding is 1.** At 2 the lair at room level 1 takes a
   hero of 18 HP and AC 11 to 0 HP in round 1 in 0.535% of fights, over
   the 0.5% row of ENM 6.4.
4. **`readyAt`, `turnsTaken`, `uses` and `cooldown` move to M1-23,** and
   with them the Mastiff's Charge.
5. **The Poacher's Flushing Shot moves to M2-10** (ENM 17.1).
6. **Box 6 is met on fixture foes** (22f): no M1 monster holds Driving,
   Kiter's Step or Lunging. Such a fight is not saved.
7. **Pry's line asks for an attack left that could gain from it** (22e).
8. **A brute's main ability is Constitution;** the Poacher's knife rolls
   Strength.
9. **A hero makes no opportunity attack on a Whelp** (22d): `nonMinion`,
   VG 7.4 and 7.12. The player can change no policy before M1-25.
10. **Improvised attacks at -30%, throw, Parry, Receive, the pike, the
    bash and property carriers** go to the steps of section 4.
11. **A tuning field that nothing reads is not loaded.** Each PR adds the
    fields that its own code or checks read.

## 3. What binds the later PRs

- **22b, power.** ENM 6.5 passes on power, `isqrt(threat x 1000)`, and
  800 to 1200 is a band on power: the field and the texts say `power`.
  The tick of Bleeding counts as expected damage (CO 17.3). With it the
  Mastiff has 1333 at level 0, 1256 at level 1 and 1189 at level 2, and
  no legal number of its record repairs the first two. So the tuning
  gets **one named exception** for it, with the measured power of each
  level; the check fails if the measured value differs from the recorded
  one, or if an exception is not needed.
- **22b, guards.** Advantage is run for every melee attack of a type
  whose theme has a kit with Shove for Prone, since Prone hands advantage
  to later units (ENM 6.4). The group rows run at AC 15 and at AC 11, with
  the Bleeding tick.
- **22b, zero margins.** The level 2 Mastiff's critical hit takes exactly
  60.0%, and the AC envelope at levels 1 and 2 is met exactly at 35% and
  15% (22c). The test names say so.
- **22c, `ThemeSix`.** ENM 9.2 counts the riders of a theme's damage
  types. They are M2, so the check's text says that they join in M2-01.
- **22d, the shared minion slot.** The slot is sorted as one entry and
  then expanded in unit order. The slot whose turn id is live is saved
  (save 34), so a death inside it starts no new turn id.
- **22d, the lookups.** Attacks, AC, strain, pools and the preview move
  from the test seams to the records together.
- **22e, Pry.** `EmpowerReplayTests` looks for seeds with Pry's line, so
  its fixtures may move.
- **22f, Kiter's Step.** A foe's keeps the record's policy, `always`. The
  two tests that pin the party-only gates
  (`KitersStepTests.Monsters_never_step` and Lunging's row "a monster
  user") change in the same commit.
- **22f, the close.** ENM 6.5 is covered in part (conditions but Bleeding
  are priced in M1-23), and 10.1 for the costs alone (the budget and the
  fill are M1-31's).

## 4. Every Delivers line and carry

22a to 22f are the PRs; any other id is the later step that takes the
line. The PR that sends a line away writes it there. "13a" is the step
that the line is carried from, M1-13a.

| # | Item (source) | Where |
|---|---|---|
| 1 | Monster record, derived values, guile | 22a |
| 2 | Ranks | minion and standard 22a, 22d; boss M1-24; elite M2-10 |
| 3 | `readyAt` | **M1-23**, with `uses`, `cooldown`, `turnsTaken`: no M1-22 record has a limited ability |
| 4 | Guard checks against the reference hero | 22b |
| 5 | Mastiff, Huntsman, Poacher, Whelp as content | 22a |
| 6 | Level shift: derivation; AC recheck; guards at each level; `earliestRoomLevel`; tint data | derivation and tint data 22a; AC 22c; guards and `earliestRoomLevel` 22b |
| 7 | 13a: the Bleeding claw | the record 22a; in play 22d |
| 8 | 13a: stun or Frightened in object form | M1-24: only Old Ragged has one; its list names it |
| 9 | 13a: CO 20.1 depth-gate placement; trait immunities; per-theme and per-enemy budgets | 22c (traps M1-30); M2-10 (no trait field); 22c (boss phases M1-24) |
| 10 | 14a: the universal actions; Shove and the rest only when declared | 22d |
| 11 | 14a, 14b, 19b, 20c: `nonMinion` on the opportunity attack and Bar the Way | 22d |
| 12 | 14b: the opportunity-attack and Disengage grants; no "ask me" | 22d |
| 13 | 16a: W rule 6's guard half and band; `defaultMonsterProfile` | 22b; `defaultMonsterProfile` stays refused, since every record authors its attacks (its refusal text, W 20.1 and AR 16.1 say so in 22b) |
| 14 | 16a: rule 7's counting | 22c (guard verbs: a fixture) |
| 15 | 16a: at-will and item link; minion die; training from the loadout; AB 14.5 | the link 22a; the die built (M1-16a); training 22d; AB 14.5 22c |
| 16 | 16a: Strength thresholds bind at authoring | 22c (AR 17.1 rule 19) |
| 17 | 16a, 16d-1: improvised -30%, haft fallback with several profiles | the fallback by construction (shown in 22c's README table). The number: the Disarmed step (Later, ENM 15.5); the haft: the first pike, M2-10 |
| 18 | 16a: `selfAdvantage` for Aim, Lunge | 22b reads it; M1-23 sets it with Charge |
| 19 | 16a: W test 10 exceptions; test 31's shared slot | M2-03 (hand-crossbow `pointBlank`, Seeking), M2-02 (Downed, Asleep, Blinded); the slot 22d |
| 20 | 16a: the level 0 waiver; `dexterityRolled: false` for naturals | 22b |
| 21 | 16c-1: verbs on profiles; the greyed inert verb | 22e (Push); greyed: M2-10's first armed minion |
| 22 | 16b-2: natural type and reach from the record; at-will cost; `WithMonsterProfiles` replaced | type, reach and cost (`attack`) 22a; the seam replaced 22d |
| 23 | 16b-2: throw, Loading on profiles | M2-10 (skirmisher; crossbow marksman) |
| 24 | 16d-1: monster Parry | M2-10 (the leader's longsword, W 15.3) |
| 25 | 16d-1: real opportunity-attack order; launcher at distance 1 | 22d; 22e (the Poacher has its knife) |
| 26 | 16d-1: a claw's extras on an opportunity attack | 22d: none |
| 27 | 16d-1: pike distance-1 threat; 16d-2: Receive on profiles, a parried Receive's replay row, the 50%/70% round guard | M2-10's pike soldier: not in the Kennel roster (RS 8.4 allows it only promoted or from F2) |
| 28 | 16d-2: client `WalkTo` | nothing owed |
| 29 | 16d-2: Limited profiled abilities on an opportunity attack | 22d (at-wills only) |
| 30 | 16e-1, 16e-2, 16e-4: monster carriers of properties and signatures | M1-33 for the one enemy-carried notable of floor 1 (ENM 15.3), with AR rule 6; the rest M2-18, their use M2-10 |
| 31 | 16e-4, 20c: Lunging, Kiter's Step, Driving on a stopped foe | 22f, fixtures (the box demands it) |
| 32 | 20d: a record's parts on a Cleave | 22f: confirmed as built; the real record M2-10 (greataxe brute, W 15.3) |
| 33 | 17a: AR rules 4, 5, 8, 15, 19 | 22c |
| 34 | 17a: AR rule 6; rule 13's affix half | M1-33; M2-10 (no affix record in M1) |
| 35 | 17a, 17b: natural armour; `WithMonsterArmour`, `WithArmourTraining` replaced; `OffHandEmpty` | 22d |
| 36 | 17b, 17c, 17d-1: `metal`; the `armoured` trait, Clatter, Muffled wins | `metal`: the rust rule (Later); the trait: M2-10, with Plated |
| 37 | 17b: level-shift AC rechecks; the gear line | 22c; M1-25 (already in its list) |
| 38 | 17c: authored speed before Weighty and Strained; ranks feed the verb gate | 22d |
| 39 | 17d-1: AR 8.1 rule 10's role check | 22c |
| 40 | 17d-2: the authored bash at-will | M2-10; stays refused for a record unit (AR 10.5: the M1 soldier "has none") |
| 41 | 17e: the Huntsman's Interpose; the 17.1 checks; the filter refusal | the grant 22e (the record names it since 22a); the checks 22c; the filter 22d |
| 42 | 17g-1: a monster's Ringed `uses:1` | M2-01, the first party Bleeding: nothing in M1 can trigger it, and AR 6.4 leaves it off the gear line |
| 43 | 17g-1: the first Bleeding source | as row 7 |
| 44 | 19a, 19b: Fortitude against the Shove, grapple and Escape; `ClassGatedContent`; training rows | the saves 22a; the class gate 22a; training 22d |
| 45 | 19c: `LowestLegalPartyAc` as data | 22c |
| 46 | 20e: Pry's line with a real shield; whether it needs an attack left; Pry on an unarmed attack | 22e; kept as built, with a note against W 7.2 rule 5 |
| 47 | 20a-2: the at-will rule, area levels, the `act.` prefix | the rule and the levels 22c; the prefixes `natural.` and `atk.` 22a |
| 48 | 21a: a monster's own Prone and Topple's count | M2-10: M1's only monster Prone is the universal Shove, which does not share it |
| 49 | 21d: a monster that cannot fall Prone | M2-10: none ships |
| 50 | 21f: the frozen cost behind a share | 22a; M1-31 sets the shares |

## 5. The build-fail list of ENM 20.1 (box 1)

| Rows | Where |
|---|---|
| 1 | 22a (the strict loader) |
| 2 | 22b (HP, attack, save), 22c (AC) |
| 3 for one unit; 9 with the Bleeding tick | 22b |
| 5, 6, 7, 8's theme limit of six, 13's rank rules, 26 but AR 17.1 rule 6 | 22c |
| 18 | met by construction |
| 3's encounter rows, 4, 13's solo caps, 22, 23, 25, 28 | M1-31 (the simulated rows M1-38) |
| 7's timing minimums, 9's other conditions | M1-23 |
| 3's boss rows, 14b, 15a, 16 | M1-24 |
| 24 | M1-30 |
| 19, 20, 26's AR 17.1 rule 6 | M1-33 |
| 8's traits, 10, 11, 12, 14a, 17, 21 | M2-10 |
| 15b, the rest of V1 to V7 | M2-11 |
```

- [ ] **Step 3: Check the documents.** The link to the split record resolves. No line says that the owner approved a point of this PR: read the output of `git diff | grep -niE "owner|approved"`. Links resolve: `docs/superpowers/plans/2027-01-01-m1-22a-monster-records.md` is committed with this task if the lead has not committed it.

- [ ] **Step 4: Run the verification set.** Core.Tests 10,760; no hash moves.

- [ ] **Step 5: Commit.**

```bash
git add content/README.md docs/roadmap/README.md docs/roadmap/m1-vertical-slice.md docs/roadmap/m2-full-run.md docs/roadmap/m4-breadth.md docs/superpowers/specs/2026-11-16-enemies-design.md docs/superpowers/specs/2026-12-09-open-decisions-rulings-design.md docs/superpowers/specs/2027-01-01-m1-22-split-design.md
# and, if the lead has not committed it: git add docs/superpowers/plans/2027-01-01-m1-22a-monster-records.md
git commit -m "M1-22a's documents"
```

## After the last task (LEAD)

- The PR's text lists first the 13-point lair, then the changed line of ENM 7.3 with its reason and the option without the change, then the Mastiff over the power ceiling, then the rest of "Told to the owner".
- The PR's link goes into the README notes (marked LEAD there).
