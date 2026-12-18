# M1-17c Armour Requirements Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** armour's requirements and costs become derived rules. This PR ships:
- armour `IsStrained` (worn armour and the active-set shield; gear Strength counted, condition Strength not), with `Threshold`, `IsStrainedBy`, `StrengthWarning` and `StrainNeed`;
- Weighty (worn heavy armour, speed −1) and Strained (speed −2, once per unit) in the `speed` base;
- `CountsAsHeavy` (its worn-heavy half) and Clatter (−5 on the `stealth` base, so the Stealth check and passive Stealth both pay);
- Stiff (worn medium or heavy armour: disadvantage on Acrobatics checks) at both skill-check chokepoints;
- the armour-verb gate: `VerbStatus`, `VerbOf` and `VerbOn`; a verb is off when there is none, its wave is later, the wearer is a minion, untrained or Strained by that item; `RulesContext.FindArmourVerb`;
- rules 23 → 24, no save bump; the docs, roadmap and README updates and the carries.

**Behaviour changes:** a unit in worn heavy armour moves 1 less; a unit below its armour's or active shield's Strength threshold moves 2 less (once); a unit in worn heavy armour has 5 less Stealth (checks and passive); a unit in worn medium or heavy armour rolls Acrobatics checks with disadvantage. No existing test number moves (Task 3 Step 3 re-proves it). The armour-verb gate changes no outcome: no armour verb has a live reader until 17f and 17g.

**Architecture:**
- **This is the third of seven PRs for M1-17** (owner answer 34). 17a shipped the records, 17b the AC query and the seams; 17c is the first reader of the tuning's requirement keys (`ArmourTuning.StrengthHeavy`, `HeavySpeedPenalty`, `StrainedSpeedPenalty`, `HeavyStealthPenalty`, `StiffCategories`, `src/Core/Items/ArmourTuning.cs:60-65`), which nothing reads at HEAD.
- **One read of "what is worn".** Task 1 extracts `Armour.WornOf` and `Armour.ActiveShieldOf` from `Armour.PartsOf` (`src/Core/Items/Armour.cs:171-220`), so AC, Weighty, Stiff, Clatter, Strain and the verb gate read the monster seam and the inventory the same way.
- **Speed and Stealth stay derived** (AR 16.3, "never a condition", AR 7.1). Two new internal `NumberBaseArgs` members, `ArmourSpeedPenalty` and `ArmourClatter`, read the armour and fold Strength through `NumberExcludingConditions`, so the `_path` cycle guard holds (as 17b's `ArmourParts`, `src/Core/Effects/Registries.cs:76-81`). The speed row (`Registries.cs:110`) becomes a per-unit base; the `stealth` skill row (`src/Core/Stats/StatNumbers.cs:59-68`) subtracts Clatter.
- **Stiff joins `extraDisadvantage`** at `Contests.PrepareSkill` (`src/Core/Stats/Contests.cs:70-74`) and `Resolution.SkillSetup` (`src/Core/Abilities/Resolution.cs:866-874`), before the one D-15 fold (`src/Core/Effects/Effects.cs:178-200`).
- **The verb gate is a query with no live consumer.** `VerbOn` is the contract every `props.averb.*` reader (17d), Supple and Sure-Footed (17f) and Ringed (17g) must gate on.

**Tech Stack:** C# 12 / .NET 8; `RulesContext`, `NumberBaseArgs`, `Effects.Fold`, `Contests`, `Resolution`, `Armour`; xUnit (`tests/Core.Tests`).

**Spec:** `docs/superpowers/specs/2026-11-17-armour-design.md` (AR). This plan implements:
- AR 6.1 (AR:533-539): `CountsAsHeavy` (worn heavy half only; Plated and the `armoured` trait are M2 and M1-22), Stiff reads worn armour only, Weighty is `heavySpeedPenalty(unit)`, and "the `armoured` trait never costs speed";
- AR 7.1 (AR:603-626): `IsStrained` over worn armour and the active-set shield, gear Strength counted and condition Strength not (agreed 2026-12-09, open questions ruling 1, `docs/superpowers/specs/2026-12-09-open-questions-rulings-design.md:56-64`); speed −2 once; the item's verb off; AC and other properties kept; reason `StrengthThreshold`; never a condition; not Fitted (17d);
- AR 7.3 (AR:659-699): Clatter (−5 to the Stealth check and the passive), Weighty (speed −1 for worn heavy armour, monsters included), Stiff (disadvantage on Acrobatics checks); not Muffled or Hushed (17d, M2), not the floor-content requirement or Stiff's named fallback (M2);
- AR 8.1 rule 3 (AR:710-711): a verb is off when untrained, Strained or worn by a minion;
- AR 14.1 (AR:1313): verb signatures are off whenever the verb is off; built as the `Armour.VerbOn` contract that every `props.averb.*` reader (17d) gates on;
- AR 16.3 queries (AR:1626-1628): `CountsAsHeavy(unit)`, `heavySpeedPenalty(unit)`, `IsStrained(unit)`; `StrengthThreshold` is a warning, never a refusal (AR:1631-1632);
- AR 17.2 box 1 "Requirements" (AR:1754-1757): the Strained derivation and its one-penalty rule, Strained as a warning. Not `LocationOccupied` or the reaction-cap suppression (M2; lead's call 19).

And from the weapons design (W): W 10.1, the weapon twins `Weapons.Threshold`, `IsStrained`, `StrengthWarning` (`src/Core/Items/Weapons.cs:242-267`), whose shape the armour queries copy.

Other sources: the roadmap `docs/roadmap/m1-vertical-slice.md` (RM): the 17c bullet (RM:1848-1853), Delivers (RM:1886-1891), the carry RM:1917-1918, the live map (RM:1968-1982), Done-when box 1 (RM:1984-1987), the M1-22 carry (RM:2338-2342); `docs/roadmap/README.md` (RMR): "M1-17b notes for owners" (RMR:2376-2493), the AR 17.1 table (RMR:2494-2524), "Next step to start" (RMR:2564-2565); `docs/roadmap/m2-full-run.md:71-73`.

Style and precedent: `docs/superpowers/plans/2026-12-16-m1-17b-ac-and-pry.md`. Research notes (not in the repo) are in the controller's scratchpad `m117c/`: `synth.md` with its CRITIC section, and `areas.md` (five reports).

**Owner answers 34–36** (`m117/answers.md`, 2026-12-16; binding): 34, M1-17 ships as seven PRs, and 17c is "Strength strain, Weighty, Stiff, Clatter", so no bash, property, Interpose, Raise or prevention work here; 35, every armour verb is switched off here and made live in 17f or 17g; 36 does not touch 17c. The 17c owner answers are below.

## Global Constraints

- **Analyzers DUN001–DUN012** (no `#pragma`): no floats; `IntMath.FloorDiv`; `checked` arithmetic; no `Dictionary`/`HashSet` in `src/Core`; ordinal compares; sorts only with `StringComparer.Ordinal`.
- **Versions, exactly once, in Task 3:** `RulesVersion.Current` 23 → 24 (`src/Core/Run/Versions.cs:33`). The history line goes first in the summary (:20). Task 3 writes its first sentence; Tasks 4, 5 and 6 each append one clause, so after Task 6 it reads exactly: "Version 24 (M1-17c): worn heavy armour costs 1 speed (Weighty); below its Strength threshold (gear counted, conditions not) a wearer is Strained: speed −2 once; heavy armour costs 5 Stealth, passive included (Clatter); worn medium and heavy armour give disadvantage on Acrobatics checks (Stiff); an armour verb is off when untrained, Strained or worn by a minion." Each append replaces the line's final period: Task 3 ends its sentence with ".", and Tasks 4, 5 and 6 each remove that "." and add their clause, which ends with ".". `Snapshot.CurrentVersion` stays 20 (`src/Core/Persistence/Snapshot.cs:94`); `GenVersion` stays 1.
- **No save bump, confirmed against the code:** every new value is derived (AR 16.3; AR 7.1 "never a condition"); `Unit`, `ItemInstance`, `TurnBudget` and `CommandError` gain no member; `RulesContext` gains a content table, which is rules, never state. A Dash grant already paid stays as granted (`Resolution.cs:1908-1916`). Only 17f bumps the save (RM:1825).
- **AR values come from `rules.Armour`:** `Threshold(ArmourStrengthClass)` (`ArmourTuning.cs:136`), `HeavySpeedPenalty`, `StrainedSpeedPenalty`, `HeavyStealthPenalty`, `StiffCategories`. No literal 1, 2, 5 or category list is written in the rule code. The speed base keeps its SM 6 literal 6.
- **Namespace spelling:** inside `Dungeon.Core.Items`, the simple name `Effects` names the namespace, so `Armour.cs` writes `Effects.Effects.NumberExcludingConditions(...)`, as `Weapons.cs:261` does. `Armour.cs` gains `using Dungeon.Core.Stats;` (for `StatIds`, `Ability`, `Skill`). `Registries.cs` (:1-4 has no such using; it fully qualifies `Dungeon.Core.Stats.StatNumbers`) gains `using Dungeon.Core.Stats;` for `StatIds` and `Ability` in `ArmourSpeedPenalty`. `Waves` and `UnitRank` are in `Dungeon.Core` and need no using. `Contests.cs` (:7) and `Resolution.cs` (:18) already alias `Effects`, and both already have `using Dungeon.Core.Items;`. In `RulesContext.cs` the simple name `Armour` binds to the `ArmourTuning Armour` property (:635), so crefs and calls there write `Items.Armour.…` (as :633 does).
- **Tests' `Effects` spelling:** `ArmourStrainTests` and `ArmourCostsTests` declare `using Effects = Dungeon.Core.Effects.Effects;` (as `WeaponQueryTests.cs:13`) and write `Effects.Number`, `Effects.NumberExcludingConditions` and `Effects.Apply`. Files with no alias (`MonsterArmourTests`) write `Effects.Effects.Number`. `HideSearchTests` and `EscapeReleaseTests` already alias it. Seam entries are written `new UnitArmourTraining(unit, ArmourTraining.X, shields)` and `new MonsterArmour(unit, worn, offset, shield)`; a tuple does not convert (`RulesContext.cs:279`).
- **Content is untouched:** no `content/` data or string changes, so `ContentHashes.g.cs` and `StreamHandles.g.cs` do not move. The `StrengthThreshold` label stays "Too heavy to wield well" (`content/strings/en.json:64`; owner answer Q1).
- **Test hygiene:** a re-pinned test gets a comment naming its cause; no assert is weakened to get green; a new row that passes at HEAD is marked **pin: passes at HEAD** with its positive control named. `EffectsKindTests.The_core_registries_hold_the_core_rows` (`tests/Core.Tests/EffectsKindTests.cs:227-240`: `speed` first, 6 under `RulesContext.Empty`) stays unedited.
- **Not touched:** `dungeon-ttrpg/addons/godot_ai/` is not ours. No task stages, edits or reverts anything under it. Every `git add` names its paths; never `git add -A`, `git add .` or `git commit -a`.
- **Commits** start `M1-17c: ` and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Review checkpoints:** after Tasks 3, 5 and 7, run the whole suite and `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings). A reviewer subagent checks each task.

## Review Focus

1. **Speed and `IsStrained` never disagree.** Both go through one `Armour.Strains(int? threshold, long strength)`; the speed base takes the larger of the worn and active-shield thresholds, and folds Strength only when there is one. Pinned by `ArmourCostsTests.Speed_takes_the_strained_penalty_iff_IsStrained` (Task 3), a theory over every strain row of Task 2.
2. **The penalties sit in the base, so the speed fold still orders them.** Penalties, then one halving, then `zero` wins, then the floor 0. Pinned by `ArmourCostsTests.Halve_and_zero_apply_after_the_armour_penalties` (Task 3): chain mail at Str 0 with a `halve` effect → 1; with a `zero` effect → 0.
3. **A non-armour record in the armour slot, or an unknown record, now throws on every speed read.** The throw surface grows from AC (read in attacks) to speed (read by every step, Dash, Stand, Threat and Lunging): `PartyView.Record` (`src/Core/Items/PartyView.cs:296-298`) runs on the armour slot and the active off hand; the `stealth` base (Clatter, Task 4) reads the armour slot too, so every Hide, Search and passive-Stealth read joins the surface. Pinned by `ArmourCostsTests.Speed_throws_as_AC_does_for_a_bad_armour_slot` (Task 3); the full-suite run in Task 3 Step 3 proves no existing test reads speed through such a slot (`InventoryFoldTests.cs:76-84` seeds a dagger there but only folds events).
4. **Stiff joins the one D-15 fold, and only for Acrobatics.** An Acrobatics advantage cancels it to Normal; Athletics in the same armour is Normal. Pinned by `ArmourCostsTests.Stiff_escape_rolls_with_disadvantage`, `.An_acrobatics_advantage_cancels_Stiff` and `.Athletics_escape_is_not_Stiff` (Task 5).
5. **An armour verb is off on every minion, unlike a weapon verb.** Supple is neither a guard verb nor uses a condition, so `Weapons.InertOnMinion` would keep it on; the armour gate turns it off. Pinned by `ArmourVerbTests.A_minion_wearer_has_every_verb_off` (Task 6), which asserts the contrast in the same test.
6. **Natural armour is never Weighty, Stiff, Clatter or Strained; a seam entry decides alone.** Pinned by `ArmourCostsTests.The_monster_seam_reads_as_AC_does` (Task 3), `MonsterArmourTests.The_AR_12_3_rows` (speed column, Task 3) and `ArmourVerbTests.No_worn_armour_has_no_verb` (Task 6).

**Test numbers that move** (the complete list; Task 3 Step 3 re-proves it by running the suite):
- **No existing test number moves.** Every armoured fixture unit has Strength 0 (`tests/Core.Tests/Fixtures.cs:15-16`), so after 17c each chain-mail wearer is Strained at speed 3, with Clatter −5, and Stiff; no existing test reads those values on them. The only movement read on an armoured unit is `PryTests.A_flail_opportunity_attack_is_pried` (`tests/Core.Tests/PryTests.cs:160-169`): F, Str 0 in chain mail, steps one square, still legal at speed 3, and the test asserts only AC. `InventoryReplayTests` and `PartyViewTests` "moves" are `MoveItemCommand`s. Tests that pin speed or Stealth (`MovementCostTests`, `StandTests`, `BasicActionTests`, the Escape, Lunging, Kiter and drag tests, `HideSearchTests`, `HiddenTests`, `DerivedNumberTests`) put no armour on anyone.
- **Renamed:** `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_three` (`tests/Core.Tests/RunConfigTests.cs:194-201`) becomes `..._twenty_four` and asserts 24 (Task 3). `PersistenceTests` reads `RulesVersion.Current` and does not change.
- **Extended, not moved:** `MonsterArmourTests.The_AR_12_3_rows` (`tests/Core.Tests/MonsterArmourTests.cs:136-153`) gains a Strength column and a speed column; its `Foe` helper (:115-128) gains a required `int strength` third parameter, and all five call sites (:151, :152, :166, :171, :188) pass it (Task 3, critic S2).
- **Comment only:** the `ItemFixtures.SceneItems` doc (`tests/Core.Tests/ItemFixtures.cs:173-178`) gains "the ally is Strained at Str 0 (M1-17c)" (Task 7).

## Lead's calls

These are engineering calls, not owner questions. Task 7 copies them into the README.

1. **Weighty and Strained live in the speed base, not in gear effects.** AR 16.3 says derived, never stored, and `EffectSourceKind.Gear` has no producer. The order is penalties, then halve, then `zero`, then floor 0 (`Effects.cs:117-124`; CO 6.7). There is no new floor. The M1 worst case is 6 − 1 − 2 = 3.
2. **Strength for Strain is `NumberExcludingConditions`** (`Effects.cs:39-46`). It leaves out only `Condition`-kind effects, so Ability-kind and Item-kind Strength count: parity with weapons (`Weapons.cs:254-263`) and pack capacity. No M1 gear or condition changes Strength, so tests use fixtures.
3. **17c builds the worn-heavy half of `CountsAsHeavy`** (the inventory's armour slot or the seam's `Worn`), because Clatter needs a reader now. The M1-22 carry (RM:2338-2342) narrows to "the `armoured` trait half of `CountsAsHeavy`"; Plated stays M2. Weighty never calls `CountsAsHeavy`: it reads worn heavy directly, because the trait never costs speed (AR:536-539). Today the two coincide.
4. **The monster seam is read as `PartsOf` reads it.** `entry.Worn` counts toward Weighty, Stiff, Clatter and Strain; `entry.Shield` toward Strain. Natural armour and an all-null entry are never Weighty, Stiff, Clatter or Strained. Rule 19's "no Strained loadout" check stays with M1-22.
5. **An untrained active-set shield still strains.** Weight does not depend on training, and AR 7.1 has no training term. `ActiveShieldOf` therefore has no training term; `PartsOf` keeps its own `IsShieldTrained` test for AC. Unreachable in M1 (every M1 shield is `strengthClass: none`).
6. **Strain is per item for the verb and per unit for speed.** `IsStrainedBy(worn)` turns the armour verb off; speed takes −2 once, from the larger threshold. AR 7.1 says "the item's verb". The two readings agree on M1 content, where only chain mail has a threshold (`content/items/families.json:5`).
7. **An armour verb is off on every minion, unconditionally** (AR 8.1 rule 3), unlike `Weapons.InertOnMinion` (`Weapons.cs:280-288`). Review Focus 5.
8. **Untrained wearers keep Weighty, Stiff, Clatter and AC.** Only the verb is off (AR 8.1 rule 3; M1-17b lead's call 7).
9. **Clatter is one −5 on the `stealth` skill base.** That gives the check and the passive in one edit, and with them the Hide check, the Hide preview (`Preview.cs:212` runs `Resolution.Prepare`), Search against a Hidden wearer (`Resolution.cs:1800`), and later Steal and M1-35's party minimum. No preview work is needed.
10. **Stiff is ORed into `extraDisadvantage` at the two skill chokepoints.** It is outside the AR-40 cap, which covers attacks only (AR 8.1 rule 6). D-15 cancellation applies. Its only live M1 reader is Escape by Acrobatics (`Engine.cs:1482` through `Contests.SkillVsUnit`).
11. **`StrengthThreshold` is reused as is.** The weapon-worded label and the verdict string "Strained: needs Str +{n}" go to M1-25, which first displays armour Strain (owner answer Q1). Core exposes `StrainNeed`. This keeps 17c's content hash stable.
12. **`StrainNeed` returns the threshold, not the gap.** AR 7.1's verdict reads "needs Str +1 (or +2)", the class's number; so Str −1 in chain mail gives 1, not 2. With two unmet items it is the larger.
13. **The verb gate is a query with no live consumer.** The outcome-change tests ride 17f (Supple, Sure-Footed) and 17g (Ringed). 17c adds inertness pins with positive controls: Supple gives no OA disadvantage while `VerbOf` is Supple; Ringed does not resist bleeding while `VerbOf` is Ringed.
14. **Off-reason precedence is NoVerb, LaterWave, Minion, Untrained, Strained.** It affects display only (M1-25). Untrained is never asked when a seam entry exists (M1-17b lead's call 5). There is no `IsMonster` gate (AR:188).
15. **`FindArmourVerb` is added now; the `ArmourVerbs` enumerable is not.** The LaterWave gate needs the record (it mirrors `WeaponAttack.cs:579`), and 17f and 17g need `OncePer`, `Hook` and `PreviewHint`. Nothing reads an enumerable, so it is not built (critic scope trim).
16. **Fitted and Muffled keep the live-map order: both ship and go live in 17d.** 17c cannot ship them without 17d's lift of the non-weapon property refusal (`src/Core/Items/ItemsKind.cs:566-570`). `Armour.Threshold` and `Armour.ClatterOf` are the single points 17d gates.
17. **A weapon-set swap changes speed live** through `Turns.MovementLeft` (`src/Core/Combat/Turns.cs:473-487`); a Dash grant already paid stays fixed (`Resolution.cs:1908-1916`). Unreachable in M1 (no heavy shield). Told plainly.
18. **The `MovementLeft` quirk is accepted and recorded.** `MovementLeft` returns 0 whenever speed is 0, even with a Dash grant (`Turns.cs:478-482`). Armour alone cannot reach 0.
19. **The reaction-cap suppression row of AR 17.2 Requirements is an M2 deferral,** beside `LocationOccupied`. M1 has no reaction-granting armour, shield or trinket property. Carried to m2-full-run.md; told to the owner as FYI (e).
20. **`ActiveShieldOf` reads `Hand.Off` only,** as `PartsOf` does. No ruling covers a shield in `Hand.Main` (it is `WrongHand` there). Told plainly.
21. **17e's Interpose is the class or stance Interpose.** A shield-granted Interpose (the tower shield) is Later; when it lands it reads `IsStrainedBy(shield)` (AR 7.1 "tower shield: Interpose off"). Not carried to 17e.
22. **Strain never turns off a weapon verb and never adds attack disadvantage** ("AC and other properties are kept", AR 7.1). A pin asserts `VisibleAC` is unchanged when Strained.
23. **Next step after merge: M1-17d** (shield bash and properties).

## Corrections to the research

**Critic items folded in:**
- **S1:** `Armour.Strains` is `internal static`, and both `IsStrainedBy` and `NumberBaseArgs.ArmourSpeedPenalty` call it; the args member folds Strength only when there is a threshold (Task 3; Review Focus 1).
- **S2:** `MonsterArmourTests.Foe` gains a required `int strength` third parameter; all five call sites pass it; the new speed column is claw brute 6, soldier 6 (Stiff, not Weighty), pike 5 at Str 2, swarmer 6, whelp 6, sling 6 (Task 3).
- **S3:** the heavy shield is a text overlay on `items/families.json` (`family.shield`'s `"strengthClass": "none"` → `"heavy"`) through `ItemFixtures.RepositoryWith` (`tests/Core.Tests/ItemFixtures.cs:65-70`; the pattern of `ParryTests.cs:63-69`). The LaterWave row overlays `items/averbs.json` (Supple's `"wave": "M1"` → `"M2"`, its `"hook"` dropped, as an inert-wave averb must not carry one, `ArmourVerbDefinition.cs:202-216`). `RepositoryWith` itself asserts `RulesContext.Create` accepts the edit (`ItemFixtures.cs:65-70`); no AR 17.1 check reads a shield's `strengthClass` or an armour family's verb wave (`AR171Checks.cs`; `ItemsKind.cs:109` only checks the verb exists). If either overlay is refused when run, drop that row and say so in the README as untested.
- **S4:** `HeavySpeedPenalty` is `WornOf(...)?.Armour!.Category == ArmourCategory.Heavy ? rules.Armour.HeavySpeedPenalty : 0`, and never calls `CountsAsHeavy`; `LoadOf` uses the same internal `WeightyOf`, pinned by "Weighty equals `HeavySpeedPenalty`" (Task 3).
- **S5:** the architecture guard matches the regex `\.Armour[?!]?\.Verb\b` over `src/**/*.cs` (excluding `bin` and `obj`) and asserts the exact set `["Core/Items/Armour.cs", "Core/Items/ItemsKind.cs", "Core/Validation/Checks/AR171Checks.cs"]`; its comment says an alias escapes a text scan (Task 6).
- **S6:** the reaction-cap deferral is carried to `m2-full-run.md` beside `LocationOccupied`, the 17c bullet says so, an "As built in M1-17c" note goes at AR 17.2, and the owner is told (FYI (e); lead's call 19; Task 7).
- **S7:** Task 7 writes every carry §7 of the synthesis lists: 17d, 17f, 17g, M1-18, M1-19, M1-22, M1-23, M1-25, M1-35, M1-38, M2.
- **S8:** lead's call 21 (tower-shield Interpose is Later; not carried to 17e).
- **S9:** `Threshold` returns null only for an item with neither an `Armour` nor a `Shield` sub-record; an armour or shield item whose family is missing throws `InvalidOperationException` naming the family (Task 2).
- **Nits:** (a) `PartsOf` after Task 1 still reads `MonsterArmourOf` for its natural and all-null branches; only the worn record and the shield come from the new helpers. (b) Task 5's switch to the internal `RollModeOf` overload uses 3-tuples `(user, "skillCheck", (UnitId?)null)`, as at `Resolution.cs:872-873`. (c) lead's call 20. (d) Clatter and Stiff rows are "outcome-change tests", not "rule-14" tests.
- **Scope trims:** `RulesContext.ArmourVerbs` is dropped (call 15). `StrainNeed` is kept, with a test row (Task 2; call 12). The Supple and Ringed pins stay (call 13).
- **Missed sites:** `docs/effects-vocabulary.md` has three sites, :160, :201 and :206 (with :207 inheriting), plus an optional note at :235-236 (Task 7). The 17b carries paragraph names `CountsAsHeavy` for M1-22 (RMR:2484-2490); the 17b history stays, and the new 17c notes and the RM:2340 edit state the narrowing. Review Focus 3 names the off hand as well as the armour slot.
- **Relabels:** lead's call 19 stays a lead's call and is FYI (e); lead's call 3's narrowing of the M1-22 carry is told plainly in the owner notes.

**Wrong citations fixed:**
- There is no `RulesContext.FromContent`. The factory is `RulesContext.Create` (`src/Core/Effects/RulesContext.cs:191-221`); `Empty` is :133-149; the constructor is :65-100 and the copy constructor :107-125.
- A fixture shield family does not "load per `ItemsKind.cs:242-253`": that only parses the key; the overlay is the way (S3).
- `MonsterArmour` is in `src/Core/Items/Armour.cs:39`, not `Training.cs`.
- The `SceneItems` doc is `ItemFixtures.cs:173-178`; the `NumberRule.Speed` fold is `Effects.cs:117-124`; the architecture-test model is `ArchitectureTests.cs:57-76`.

**Corrections found while planning (HEAD 6ac6b44):**
- `NumberBaseArgs` spans `Registries.cs:38-82`; `ArmourParts` is at :81 (not :80); `NumberExcludingConditions` at :69-70.
- The weapon twins are `Weapons.cs:242-267` (`Threshold` :246-247, `IsStrained` :254-263, `StrengthWarning` :266-267); `InertOnMinion` is :280-288; `StrainedReason` is :21.
- `Turns` is `src/Core/Combat/Turns.cs` (`MovementLeft` :473-487, `StandCost` :510-516).
- `Resolution.SkillSetup` is :852-875; its Frighten flag :868-871 and `RollModeOf` call :872-873.
- `Contests.SkillCheck` is :136-138, `SkillVsUnit` :141-143.
- The RMR rows 4 (:2506) and 8 (:2510) already say "Weighty in M1-17c" and "the runtime minion switch-off is built in M1-17c"; Task 7 marks them built rather than adding them.
- No M1-35 line covers Clatter feeding the party-worst passive; Task 7 adds one before RM:3023.
- `RulesContext` has no armour-verb table at HEAD: the averbs are reached only through `ContentSet.Find<ArmourVerbDefinition>` (`ItemsKind.cs:109`, `:521`; `ArmourTuning.cs:268`, `:277`). Task 6 adds `_armourVerbs` from `content.All<ArmourVerbDefinition>()`.
- "Next step to start" is RMR:2564-2565.

## Owner answers

The owner delegated every 17c product question to the recommended answer and accepts this plan by default (2026-12-18).

- **Q1. The `StrengthThreshold` label** (shared by weapons and armour; "Too heavy to wield well", `content/strings/en.json:64`). **Answer (recommended): leave it in 17c.** M1-25, which first shows armour Strain, rewords it to "Too heavy to use well" and adds the verdict string "Strained: needs Str +{n}" (AR 7.1; "Strained" is approved-final at `content/naming/name_list.json:5280`). 17c's content hash stays unchanged.

**FYIs, told plainly (no answer needed):**
- **(a)** The Vanguard (Str +3, chain mail kit) moves 5, not 6: Weighty, the SRD Strength-speed adaptation (AR 15.1, AR:1465). Dash grants 5, and standing costs 2 (`StandCost` is half speed, rounded down).
- **(b)** The Vanguard Hides at −5 in chain mail, and a Hidden Vanguard's passive Stealth is 5 lower against Search (Clatter).
- **(c)** Stiff barely binds in M1: Escape by Acrobatics is its only reader. Slip-past, Planks and Squeezes are M2.
- **(d)** Strained and the verb switch-off have nothing live to act on in M1 play: no M1 hero can strain, armour changes are rest-gated (`Inventory.ArmourChangeAllowed`, `src/Core/Items/Inventory.cs:177-185`), the M1 minion has natural armour, and every armour verb is inert until 17f or 17g. They are built and tested as rules seams.
- **(e)** AR 17.2's Requirements row also names "reaction cap suppression by slot order". It is deferred to M2 beside `LocationOccupied`: M1 has no reaction-granting armour, shield or trinket property (lead's call 19). Box 1 stays unticked.
- **The M1-22 carry is narrowed.** M1-17b carried `CountsAsHeavy` to M1-22 (RM:2340; RMR:2484-2490). 17c builds its worn-heavy half; M1-22 keeps only the `armoured` trait half, and Plated stays M2 (lead's call 3).

---

### Task 1: `WornOf` and `ActiveShieldOf`, and the mover audit (no behaviour change)

**Files:**
- Modify: `src/Core/Items/Armour.cs` (`PartsOf`, :161-220).
- Test: none new; the whole suite is the check.

**Interfaces:**
- Consumes: 17b's `RulesContext.MonsterArmourOf`, `PartyView.Record` (`PartyView.cs:296-298`), `Inventory.At` (`Inventory.cs:37`), `ArmourSlot`, `WeaponSetSlot`.
- Produces:
  - `internal static ItemDefinition? Armour.WornOf(RulesContext rules, GameState s, Unit unit)`: when `MonsterArmourOf(unit.Id)` is an entry, its `Worn` (null for natural and all-null entries); otherwise the armour slot's record through `PartyView.Record`, throwing the existing "worn in the armour slot but not armour" `InvalidOperationException` (Armour.cs:205-206) for a record with no `Armour` sub-record; otherwise null.
  - `internal static ItemDefinition? Armour.ActiveShieldOf(RulesContext rules, GameState s, Unit unit)`: when an entry exists, its `Shield`; otherwise the active set's `Hand.Off` record (looked up through `PartyView.Record`, so an unknown record throws) when it has a `Shield` sub-record; otherwise null. No training term (lead's call 5).
  - `PartsOf` keeps its signature, doc and results. Its seam branch keeps `entry.NaturalOffset` and the all-null case; its worn value reads `WornOf`; its shield part is `ActiveShieldOf(...) is { } sh && (entry exists || IsShieldTrained(...)) ? ShieldAc(sh.Shield!.Kind) : 0`.

- [ ] **Step 1: Record the mover audit** (critic S6 of 17b, closed here): run `git grep -l -E "ArmourSlot|chain_mail|ChainMail|SceneItems|WithMonsterArmour|Hand\.Off" -- tests` and, in each hit, `git grep -n -E "speed|MovementLeft|MoveCommand|Dash|Stand|Stealth|Hide|Search|Acrobatics|Escape"`. Expected: the only movement on an armoured unit is `PryTests.cs:165` (one step at speed 3); no active-set shield strains (every M1 shield is `strengthClass: none`); and no test reads speed or Stealth under a rules context that lacks a seeded record. Any other hit that reads speed or Stealth on an armoured unit is a number this plan missed: stop and report it.
- [ ] **Step 2: Implement** `WornOf` and `ActiveShieldOf` and rewrite `PartsOf` on them. Doc each: "The one read of what `unit` wears (M1-17c lead's call 4): AC, Weighty, Stiff, Clatter, Strain and the verb gate read it."
- [ ] **Step 3: Run** `dotnet test Dungeon.sln`. Expected: all pass with no test edited (`ArmourQueryTests`, `MonsterArmourTests`, `PryTests` unchanged).
- [ ] **Step 4: Commit** `M1-17c: WornOf and ActiveShieldOf, one read of worn armour` (`git add src/Core/Items/Armour.cs`).

### Task 2: The strain queries

**Files:**
- Modify: `src/Core/Items/Armour.cs` (gains `using Dungeon.Core.Stats;`).
- Test: `tests/Core.Tests/ArmourStrainTests.cs` (new).

**Interfaces:**
- Consumes: Task 1's `WornOf`, `ActiveShieldOf`; `ArmourTuning.Threshold(ArmourStrengthClass)`; `RulesContext.FindFamily`; `Weapons.StrainedReason`.
- Produces (all on `Armour`):
  - `public static int? Threshold(RulesContext rules, ItemDefinition item)`: for an item with an `Armour` sub-record, `rules.Armour.Threshold(family.Armour.StrengthClass)`; with a `Shield` sub-record, `rules.Armour.Threshold(family.Shield.StrengthClass)`; throws `InvalidOperationException` naming the family id when that family is missing or lacks the matching facts (S9); null for any other item.
  - `internal static bool Strains(int? threshold, long strength) => threshold is { } t && strength < t;`
  - `public static bool IsStrainedBy(RulesContext rules, GameState s, UnitId unit, ItemDefinition item)`: `Strains(Threshold(item), …)`, folding Strength (`Effects.Effects.NumberExcludingConditions(rules, s, unit, StatIds.Number(Ability.Strength))`) only when the threshold is not null. False for weapons and other items.
  - `public static bool IsStrained(RulesContext rules, GameState s, UnitId unit)`: `IsStrainedBy(WornOf)` or `IsStrainedBy(ActiveShieldOf)`. Throws `ArgumentException` for a unit not in the state.
  - `public static string? StrengthWarning(RulesContext rules, GameState s, UnitId unit, ItemDefinition item)`: `Weapons.StrainedReason` when `IsStrainedBy`, else null. Never a `CommandError`; `CanWear` is unchanged.
  - `public static int? StrainNeed(RulesContext rules, GameState s, UnitId unit)`: the larger threshold among the worn and active-shield items the unit is strained by, else null (lead's call 12).

Fixtures (state them once in the file): `Rules = ItemFixtures.Rules(Def(ConditionStrength, "condition", Add("strength", 2)), Def(GearStrength, "gear", Add("strength", 1)))`, as `WeaponQueryTests.cs:23-31` (`using static Dungeon.Core.Tests.ContestKit;`); `HeavyShieldRules = RulesContext.Create(ItemFixtures.RepositoryWith(("items/families.json", t => t.Replace("\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"none\"", "\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"heavy\"")), ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", StrengthRecords) + "]}")), items: ItemFixtures.All)`, where `StrengthRecords` is the two `Def(...)` strings above (`content/effects/effects.json` is `{"effects": []}` at HEAD, so the edit changes it, as `ItemFixtures.EditedRepository`, :76-103, asserts). Checked at HEAD: the families overlay text matches `content/items/families.json:34` exactly; `ItemsKind.cs:242` parses `heavy` into `ShieldFamilyFacts`; `RulesContext.Validate` (:729) reads only effect, condition and ability records, so `Create` accepts it. A hero H (party, `Fixtures.Stats` with the given Strength, effects applied as `WeaponQueryTests.Calm`, :39-56), an enemy E; items seeded through `ItemFixtures.Seed`.

- [ ] **Step 1: Write the failing tests** (`ArmourStrainTests`):
  - `Thresholds_by_record` (theory): chain mail → 1; chain shirt, hide, leather → null; the shield → null; under `HeavyShieldRules` the shield → 1; the longsword → null.
  - `An_armour_record_with_no_family_throws`: `rules.FindItem(ItemFixtures.ChainMail)! with { Family = "family.test.none" }` → `InvalidOperationException` whose message contains `family.test.none`; the same for the shield.
  - `Strained_reads_Strength_excluding_conditions` (theory; chain mail worn; the `WeaponQueryTests.cs:212-222` rows): Str 0 → true; Str 0 + condition +2 → true; Str 1 → false; Str 0 + gear +1 → false; Str −1 → true. Each row also asserts `IsStrainedBy(chain mail) == IsStrained`.
  - `Only_the_worn_armour_and_the_active_shield_strain` (theory, `HeavyShieldRules`, Str 0): nothing → false; chain mail in the pack → false; the shield in set A off → true; in set B off → false; chain shirt worn and the shield in set A off → true; chain mail worn and the shield in set A off → true.
  - `An_untrained_active_shield_still_strains` (lead's call 5): `HeavyShieldRules.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, Shields: false)])`, the shield in set A off, Str 0 → `IsStrained` true; `Armour.ShieldPart == 0`.
  - `The_monster_seam_strains_by_its_entry` (Str 0): `MonsterArmour(E, chain mail, null, null)` → true; `MonsterArmour(E, null, 0, null)` → false; `MonsterArmour(E, null, null, the heavy shield)` under `HeavyShieldRules` → true; an entry of leather with chain mail seeded in E's armour slot → false (the entry decides alone).
  - `StrengthWarning_is_a_warning_and_CanWear_is_unchanged`: Str 0, chain mail → `"StrengthThreshold"` and `CanWear == None`; Str 1 → null; the longsword at Str 0 → null.
  - `StrainNeed_is_the_unmet_threshold` (lead's call 12): chain mail Str 0 → 1; Str −1 → 1; Str 1 → null; no armour → null.
  - `Strain_keeps_AC` (lead's call 22): Str 0 and Str 1 in chain mail with the shield → equal `VisibleAC` (18). **pin: passes at HEAD** (behaviourally); positive control: `Strained_reads_Strength_excluding_conditions`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter ArmourStrainTests`. Expected: FAIL (methods missing).
- [ ] **Step 3: Implement** the six members, each doc citing AR 7.1 and open questions ruling 1, and saying "never a condition; never a refusal".
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass; no outcome changes yet.
- [ ] **Step 5: Commit** `M1-17c: armour strain queries` (`git add src/Core/Items/Armour.cs tests/Core.Tests/ArmourStrainTests.cs`).

### Task 3: Weighty and Strained speed; rules 24

**Files:**
- Modify: `src/Core/Items/Armour.cs`; `src/Core/Effects/Registries.cs` (gains `using Dungeon.Core.Stats;`; `NumberBaseArgs` :38-82; the speed row :110 and its doc :104-106); `src/Core/Run/Versions.cs` (:20, :33).
- Test: `tests/Core.Tests/ArmourCostsTests.cs` (new); `tests/Core.Tests/MonsterArmourTests.cs` (:115-153, :166, :171, :188); `tests/Core.Tests/RunConfigTests.cs` (:194-201).

**Interfaces:**
- Consumes: Task 1's `WornOf`; Task 2's `Threshold`, `Strains`, `IsStrained`.
- Produces:
  - `internal readonly record struct ArmourLoad(int WeightyPenalty, int? Threshold, int StrainedPenalty)` at namespace level in `Armour.cs`;
  - `internal static ArmourLoad Armour.LoadOf(RulesContext rules, GameState s, Unit unit)`: `WeightyOf`, the larger non-null of `Threshold(WornOf)` and `Threshold(ActiveShieldOf)`, and `rules.Armour.StrainedSpeedPenalty`; it reads no derived number;
  - `internal static int Armour.WeightyOf(RulesContext rules, GameState s, Unit unit)` = `WornOf(...)?.Armour!.Category == ArmourCategory.Heavy ? rules.Armour.HeavySpeedPenalty : 0` (S4);
  - `public static int Armour.HeavySpeedPenalty(RulesContext rules, GameState s, UnitId unit)` = `WeightyOf` (AR 16.3 `heavySpeedPenalty(unit)`; never calls `CountsAsHeavy`);
  - `internal static bool Armour.CountsAsHeavyOf(RulesContext rules, GameState s, Unit unit)` = `WornOf(rules, s, unit)?.Armour!.Category == ArmourCategory.Heavy`: worn heavy only (the inventory or the seam's `Worn`; lead's call 3). Its doc: "17c builds the worn-heavy half; M1-22 adds the `armoured` trait here, so Clatter picks it up; Weighty (`WeightyOf`) must not read this."
  - `public static bool Armour.CountsAsHeavy(RulesContext rules, GameState s, UnitId unit)` wraps `CountsAsHeavyOf`. Both public queries throw `ArgumentException` for a unit not in the state;
  - `internal int NumberBaseArgs.ArmourSpeedPenalty`: `var l = Armour.LoadOf(_rules, State, Unit); bool strained = l.Threshold is not null && Armour.Strains(l.Threshold, NumberExcludingConditions(StatIds.Number(Ability.Strength)));` returns `checked(l.WeightyPenalty + (strained ? l.StrainedPenalty : 0))` (S1);
  - the speed row: `new DerivedNumber("speed", NumberRule.Speed, a => checked(6 - a.ArmourSpeedPenalty), null)`, in place, index 0 (`EffectsKindTests.cs:229-231`).

- [ ] **Step 1: Write the new tests** (no edit to an existing test yet). `ArmourCostsTests` fixtures are Task 2's (`HeavyShieldRules` as there), with `Rules = ItemFixtures.Rules(<Task 2's two Strength Defs>, Def("test.halve.speed", "condition", """{"target": "speed", "halve": true}"""), Def("test.zero.speed", "condition", """{"target": "speed", "zero": true}"""))` (the zero record as `EffectFoldTests.cs:52`'s). With the alias of Global Constraints, speed is `Effects.Number(rules, s, H, "speed")`; in `MonsterArmourTests` (no alias) `Effects.Effects.Number`.
  - `ArmourCostsTests.The_speed_table` (theory): unarmoured 6; leather 6; hide 6; chain shirt 6; chain mail Str 1 → 5; Str 0 → 3; Str 0 + gear +1 → 5; Str 0 + condition +2 → 3; `HeavyShieldRules`: the shield in set A off, Str 0 → 4; in set B off → 6; chain mail and the shield in set A off, Str 0 → 3 (one penalty, AR 7.1). The unarmoured, leather, hide, chain shirt and set-B rows are **pin: passes at HEAD**; positive control: the chain mail rows.
  - `.Speed_takes_the_strained_penalty_iff_IsStrained` (theory over the rows above): `6 - Weighty - speed == (Armour.IsStrained(...) ? rules.Armour.StrainedSpeedPenalty : 0)`, with `Weighty == Armour.HeavySpeedPenalty(...)` (Review Focus 1; S4).
  - `.CountsAsHeavy_is_worn_heavy_only` (theory): chain mail → true (Str 0 and Str 1); chain shirt, hide, leather, none → false; chain mail in the pack → false; seam `Worn` chain mail → true; seam natural → false.
  - `.Halve_and_zero_apply_after_the_armour_penalties` (Review Focus 2): chain mail Str 0 with `test.halve.speed` applied (`Effects.Apply`) → 1 (floor 3/2); chain mail Str 1 with it → 2; chain mail Str 0 with `test.zero.speed` → 0.
  - `.The_monster_seam_reads_as_AC_does` (Review Focus 6): an enemy, Str 0: entry `Worn` chain mail → 3; Str 1 → 5; entry natural −2 → 6; entry chain shirt with the shield → 6; the all-null entry with chain mail in the enemy's armour slot → 6.
  - `.Movement_reads_the_armoured_speed`: H in a fight (`ItemFixtures.Fight`), chain mail Str 1 → `Turns.MovementLeft == 5` and `Turns.StandCost == 2`; Str 0 → 3 and 1.
  - `.Speed_throws_as_AC_does_for_a_bad_armour_slot` (Review Focus 3): the longsword seeded into H's `ArmourSlot` → `InvalidOperationException` naming the record from both `VisibleAC` and the speed read; a state seeded under `ItemFixtures.Rules()` read under `RulesContext.Empty` with an item in the active off hand → `InvalidOperationException` from the speed read.
  - `.Empty_rules_read_six`: `RulesContext.Empty`, `Fixtures.RingState()` → 6. **pin: passes at HEAD**; positive control: `The_speed_table`'s chain mail rows.
  - `MonsterArmourTests`: `Foe(int level, int dex, int strength, params (string Record, ItemLocation At)[] items)` (stats `Fixtures.EnemyStats.Abilities.With(Ability.Dexterity, dex).With(Ability.Strength, strength)`); the call sites at :166, :171, :188 pass 0; the column header comment over the InlineData (:137) gains `str` and `speed`. `The_AR_12_3_rows` gains `int strength` and `long speed` columns after `level`: claw brute 0 → 6; soldier 0 → 6 (Stiff, not Weighty); pike 2 → 5; swarmer 0 → 6; whelp 0 → 6; sling 0 → 6; plus one new row "pike, Str 0" (AC 16, speed 3, the runtime derives what rule 19 will forbid). Assert `Effects.Effects.Number(rules, Foe(level, dex, strength), Enemy, "speed") == speed`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter "FullyQualifiedName~ArmourCostsTests|FullyQualifiedName~MonsterArmourTests"`. Expected: FAIL (members missing; `Foe` arity).
- [ ] **Step 3: Implement, then the numbers-move audit.** Implement `ArmourLoad`, `LoadOf`, `WeightyOf`, `HeavySpeedPenalty`, `CountsAsHeavyOf`, `CountsAsHeavy`, `ArmourSpeedPenalty` and the row; the `DerivedNumbers.Core` doc (:104-106) becomes "`speed` (SM 6, base 6 squares less Weighty and Strained, M1-17c `Armour.LoadOf`)". Run `dotnet test Dungeon.sln` before any bump. Expected: all pass, the new tests included (no existing number moves). Any existing test that fails is a number this plan missed: stop and report it.
- [ ] **Step 4: Re-pin and bump, in one step:**
  - `RunConfigTests` (:194-201): rename to `Gen_version_is_one_and_rules_version_is_twenty_four`, the assert (:200) becomes `Assert.Equal(24, RulesVersion.Current)`, and the comment (:199) becomes "M1-17c: Weighty and Strained speed; Clatter, Stiff and the armour-verb gate".
  - Bump the rules to 24 with the history line's first sentence: "Version 24 (M1-17c): worn heavy armour costs 1 speed (Weighty); below its Strength threshold (gear counted, conditions not) a wearer is Strained: speed −2 once."
- [ ] **Step 5: Run** `dotnet test Dungeon.sln`. Expected: all pass; `EffectsKindTests.cs:227-240` and `PryTests.cs:160-169` unedited.
- [ ] **Step 6: Commit** `M1-17c: Weighty and Strained speed in the speed base; rules 24` (`git add src/Core/Items/Armour.cs src/Core/Effects/Registries.cs src/Core/Run/Versions.cs tests/Core.Tests/ArmourCostsTests.cs tests/Core.Tests/MonsterArmourTests.cs tests/Core.Tests/RunConfigTests.cs`).

**Checkpoint A:** the whole suite and the 0-warning build. Reviewer: Review Focus 1, 2, 3 and 6, lead's calls 1–6, and the moved-numbers list.

### Task 4: Clatter

**Files:**
- Modify: `src/Core/Items/Armour.cs`; `src/Core/Effects/Registries.cs` (`NumberBaseArgs`); `src/Core/Stats/StatNumbers.cs` (the skill row, :59-68, in place); `src/Core/Run/Versions.cs` (:20).
- Test: `tests/Core.Tests/ArmourCostsTests.cs`; `tests/Core.Tests/HideSearchTests.cs` (gains `using Dungeon.Core.Items;`, for `ArmourSlot`).

**Interfaces:**
- Consumes: Task 3's `CountsAsHeavyOf` (AR 6.1 and 7.3: "Clatter applies to `CountsAsHeavy` units").
- Produces:
  - `internal static int Armour.ClatterOf(RulesContext rules, GameState s, Unit unit)` = `CountsAsHeavyOf(rules, s, unit) ? rules.Armour.HeavyStealthPenalty : 0` (17d adds Muffled here, lead's call 16);
  - `public static int Armour.Clatter(RulesContext rules, GameState s, UnitId unit)` (throws `ArgumentException` for a unit not in the state);
  - `internal int NumberBaseArgs.ArmourClatter => Armour.ClatterOf(_rules, State, Unit);` (reads no derived number);
  - the skill row's base (`StatNumbers.cs:66`) becomes `a => checked(a.Number(StatIds.Number(ability)) + (a.Unit.Stats.IsTrained(which) ? a.Number(Proficiency) : 0) - (which == Skill.Stealth ? a.ArmourClatter : 0))`. The ternary keeps the other eight skills from reading the armour. The `passiveStealth` row (:72-73) is not edited: it reads `stealth`.

- [ ] **Step 1: Write the failing tests:**
  - `ArmourCostsTests.Clatter_costs_stealth_and_passive_stealth` (theory, Str 1 so nothing else moves): chain mail → `stealth` −5, `passiveStealth` 5, `Clatter` 5; chain shirt, hide, leather, none → `stealth` 0, `passiveStealth` 10; seam `Worn` chain mail → −5; seam natural → 0; `acrobatics` and `athletics` unchanged in every row.
  - `HideSearchTests.Clatter_lowers_the_Hide_preview_and_check` (the `Shelter` scene, :101-109; P1 seeded with `ItemFixtures.ChainMail` in its `ArmourSlot` through `ItemFixtures.Seed(R, …)`): the preview's single target `Setup == new ContestSetup(-5, 14, RollMode.Normal)` and `Chance == Rational.Of(1, 10)` (faces 19–20).
  - `HideSearchTests.The_same_natural_hides_unarmoured_and_fails_in_chain_mail` (outcome change): with `Seeded(Shelter, …)` find the seed whose unarmoured contest succeeds with `Natural` in 14..18; on that seed, armoured (`ItemFixtures.Seed(R, before, (ItemFixtures.ChainMail, new ArmourSlot(P1), 1)).State`, where `before` is `Seeded`'s returned state; the seed folds only `ItemCreated` and leaves `Rng.Combat` untouched, `ItemFixtures.cs:105-121`): one `SkillContested` with the same `Natural`, `Total == Natural - 5`, `Success == false`, and no `ConditionApplied`.
  - **As built (Task 4):** the seed found is 9 (natural 16: unarmoured 16 hides, armoured 11 fails); the test pins both, so drift fails loudly.
  - `HideSearchTests.Search_meets_a_chain_mail_wearers_lower_passive_Stealth`: `Lurking` (:189-196) with E3 seeded with chain mail → `passiveStealth(E3) == 6`; the Search's E3 contest has `Target == 6` (was 11).
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter "FullyQualifiedName~ArmourCostsTests|FullyQualifiedName~HideSearchTests"`. Expected: the build fails (CS0117: `Armour.Clatter` missing), so no test runs. Stub `Clatter` and `ClatterOf` to return 0 and rerun: the new Clatter rows FAIL and the existing `HideSearchTests` pass.
- [ ] **Step 3: Implement,** and append to the Versions line (replacing its final period): "; heavy armour costs 5 Stealth, passive included (Clatter)." P1 (Shelter) and E3 (Lurking) at Str 0 in chain mail are also Strained; Hide and Search read no speed.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass; no existing Stealth number moves (no existing Hide, Search or Hidden test puts armour on anyone).
- [ ] **Step 5: Commit** `M1-17c: Clatter on the stealth base` (`git add src/Core/Items/Armour.cs src/Core/Effects/Registries.cs src/Core/Stats/StatNumbers.cs src/Core/Run/Versions.cs tests/Core.Tests/ArmourCostsTests.cs tests/Core.Tests/HideSearchTests.cs`).

### Task 5: Stiff

**Files:**
- Modify: `src/Core/Items/Armour.cs`; `src/Core/Stats/Contests.cs` (`PrepareSkill`, :69-74); `src/Core/Abilities/Resolution.cs` (`SkillSetup`, :843-874); `src/Core/Effects/Effects.cs` (doc, :179-181); `src/Core/Run/Versions.cs` (:20).
- Test: `tests/Core.Tests/ArmourCostsTests.cs`.

**Interfaces:**
- Consumes: Task 1's `WornOf`.
- Produces:
  - `public static bool Armour.IsStiff(RulesContext rules, GameState s, UnitId unit)`: `WornOf(...)?.Armour!.Category` is in `rules.Armour.StiffCategories`; natural never (AR 6.1). Throws `ArgumentException` for a unit not in the state, as `Clatter` and `IsStrained` do;
  - `internal static bool Armour.StiffDisadvantage(RulesContext rules, GameState s, UnitId unit, Skill skill) => skill == Skill.Acrobatics && IsStiff(rules, s, unit);`
  - `Contests.PrepareSkill`: the mode becomes `Effects.RollModeOf(rules, s, [(user, "skillCheck", (UnitId?)null), (user, StatIds.RollTarget(skill), (UnitId?)null)], Armour.StiffDisadvantage(rules, s, user, skill))` (the internal overload, `Effects.cs:185-187`); its signature and doc summary keep, plus "Stiff (M1-17c) is one more disadvantage source".
  - `Resolution.SkillSetup`: `extraDisadvantage` becomes Frighten's flag `|| Armour.StiffDisadvantage(rules, s, user, skill.Skill)`; the comment (:866-867) gains "and Stiff (AR 7.3, M1-17c lead's call 10)"; the summary (:847-849) gains "and Stiff (AR 7.3; `Armour.StiffDisadvantage`), for an Acrobatics roll by a unit in worn medium or heavy armour". The internal `RollModeOf` doc (`Effects.cs:179-181`) gains "Stiff (M1-17c)" beside Frighten as a disadvantage-flag source.

Fixture: `StiffR = ItemFixtures.Rules(Def(AcrobaticsEdge, "trait", Roll("acrobaticsCheck", "advantage")))`; the scene and grapple follow `EscapeReleaseTests` (:29-58: P1 held by E3 in round 1 through `Conditions.Run` of `cond.grappled`, entry `ConditionEntry.SkillAction`); P1 seeded with `item.armour.chain_shirt` (medium: Stiff, no Weighty, no Clatter, no Strain). `ArmourCostsTests` copies the scene (`Calm`, `Fight` via `AbilityFixtures.InCombat(…, 1, 2, 3, 4)`, `Grapple`) from `EscapeReleaseTests` rather than sharing it (those helpers are private to its own `R`). It runs the grapple, `Effects.Apply(s, AcrobaticsEdge, P1, new EffectSource(P1))` and every `Engine.Apply` under `StiffR`. The chain shirt goes in after the grapple with `ItemFixtures.Seed(StiffR, held, ("item.armour.chain_shirt", new ArmourSlot(P1), 1))`. For the outcome-change row, loop seeds 1..1999, build both states from the same `Held(seed)`, and stop at the first seed where the unarmoured contest succeeds and the armoured one fails.

- [ ] **Step 1: Write the failing tests** (`ArmourCostsTests`):
  - `IsStiff_reads_worn_medium_and_heavy` (theory): chain mail, chain shirt, hide → true; leather, none → false; chain mail in the pack → false; seam `Worn` hide → true; seam natural → false; untrained in its category (`WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.None, true)])`) chain shirt → true (lead's call 8).
  - `Stiff_escape_rolls_with_disadvantage`: `EscapeCommand(P1, Skill.Acrobatics)` → the `SkillContested` has `Mode == RollMode.Disadvantage`.
  - `Athletics_escape_is_not_Stiff`: `EscapeCommand(P1, Skill.Athletics)` → `Mode == RollMode.Normal`. **pin: passes at HEAD**; positive control: `Stiff_escape_rolls_with_disadvantage`.
  - `An_acrobatics_advantage_cancels_Stiff` (D-15): P1 holds the `AcrobaticsEdge` trait → `Mode == RollMode.Normal`; without the armour → `Advantage`.
  - `Stiff_changes_an_escape_outcome` (outcome change): the first seed (1..2000) whose unarmoured Acrobatics escape succeeds and whose armoured one, same seed, fails; assert the unarmoured result raises `GrappleEscaped` and the armoured one raises none.
  - **As built (Task 5):** the seed found is 3, pinned as `StiffSeed = 3`; the grappled-state helper is `HeldByE3(seed)`, since `ArmourCostsTests` already has a `Held(record, set)` helper.
  - `Stiff_reaches_an_ability_skill_contest`: with `hide = StiffR.FindAbility("act.hide")!` (internal, `RulesContext.cs:706`) and `acro = (SkillResolve)hide.Resolve with { Skill = Skill.Acrobatics }` (`SkillResolve` is a record, `AbilityDefinition.cs:215`), the internal `Resolution.SkillSetup(StiffR, s, P1, null, acro, hide).Mode == RollMode.Disadvantage` for a chain-shirt P1 (no living enemy needed: Hide's scope reads the highest enemy, 0 with none); `SkillSetup(StiffR, s, P1, null, (SkillResolve)hide.Resolve, hide).Mode == RollMode.Normal`. Internals are visible to `Core.Tests` (`src/Core/CoreAssembly.cs:3`).
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter ArmourCostsTests`. Expected: the build fails (CS0117: `Armour.IsStiff` missing). Stub `IsStiff` and `StiffDisadvantage` to return false and rerun: the Stiff rows FAIL, and `Athletics_escape_is_not_Stiff` passes (the pin).
- [ ] **Step 3: Implement,** and append to the Versions line (replacing its final period): "; worn medium and heavy armour give disadvantage on Acrobatics checks (Stiff)."
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass; `EscapeReleaseTests` unedited (nobody there wears armour).
- [ ] **Step 5: Commit** `M1-17c: Stiff at both skill-check chokepoints` (`git add src/Core/Items/Armour.cs src/Core/Stats/Contests.cs src/Core/Abilities/Resolution.cs src/Core/Effects/Effects.cs src/Core/Run/Versions.cs tests/Core.Tests/ArmourCostsTests.cs`).

**Checkpoint B:** the whole suite and the build. Reviewer: Review Focus 4, lead's calls 8–10.

### Task 6: The armour-verb gate

**Files:**
- Modify: `src/Core/Effects/RulesContext.cs` (the field beside `_verbs` :44; the constructor :65-100 gains a trailing `ImmutableArray<ArmourVerbDefinition> armourVerbs`; the copy constructor :107-125 gains `_armourVerbs = other._armourVerbs;` (its comment requires every field the main constructor sets); `Empty` :133-149 passes `ImmutableArray<ArmourVerbDefinition>.Empty`; `Create` :202-218 passes `content.All<ArmourVerbDefinition>()`; `FindArmourVerb` after `FindVerb` :647); `src/Core/Items/Armour.cs`; `src/Core/Items/ArmourVerbDefinition.cs` (the doc's "Inert in M1-17a" sentence, :68-69); `src/Core/Run/Versions.cs` (:20).
- Test: `tests/Core.Tests/ArmourVerbTests.cs` (new); `tests/Core.Tests/ArchitectureTests.cs` (gains `using System.Text.RegularExpressions;`); `tests/Core.Tests/ArmourVerbRecordTests.cs` (the doc at :13, in the `ArmourTuningTests.cs:14` style: append "; switched off by `Armour.VerbStatus` since M1-17c").

**Interfaces:**
- Consumes: Task 1's `WornOf`; Task 2's `IsStrainedBy`; 17b's `IsTrained`, `MonsterArmourOf`; `Waves.IsInert` (`src/Core/Random/Wave.cs:50`); `Unit.Rank`.
- Produces:
  - `public ArmourVerbDefinition? RulesContext.FindArmourVerb(string id)` = `Find(_armourVerbs, id, v => v.Id)`, doc "The armour verb record `id` of `items/averbs.json` (AR 16.1), or null; read by `Armour.VerbStatus` since M1-17c". No `ArmourVerbs` enumerable (lead's call 15).
  - `public enum ArmourVerbOff { None, NoVerb, LaterWave, Minion, Untrained, Strained }`;
  - `public static (ArmourVerbDefinition? Verb, ArmourVerbOff Off) Armour.VerbStatus(RulesContext rules, GameState s, UnitId unit)`, checked in this order (lead's call 14): (1) `NoVerb` when `WornOf` is null or `FindArmourVerb(worn.Armour!.Verb)` is null (Verb null); (2) `LaterWave` when `Waves.IsInert(verb.Wave)`; (3) `Minion` when `unit.Rank == UnitRank.Minion`, for every verb; (4) `Untrained` when there is no `MonsterArmourOf` entry and `!IsTrained(rules, s, unit, worn.Armour.Category)`; (5) `Strained` when `IsStrainedBy(rules, s, unit, worn)` (the item's own threshold, lead's call 6); else `None`. For (2)–(5) `Verb` is the record. Throws `ArgumentException` for a unit not in the state.
  - `public static ArmourVerbDefinition? Armour.VerbOf(RulesContext rules, GameState s, UnitId unit)`: `Verb` when `Off == None`, else null.
  - `public static bool Armour.VerbOn(RulesContext rules, GameState s, UnitId unit, string averbId)`: `VerbOf(...)?.Id` equals `averbId` ordinally. Its doc carries the contract: "Every reader of an armour verb or its `props.averb.*` signature gates on this (17d, 17f, 17g; AR 14.1: verb signatures are off whenever the verb is off). The shield bash gate is not an armour verb: 17d decides it, reading `IsStrainedBy(shield)` for AR 7.1's 'the item's verb is off' and never `Training.IsTrained`."

Fixtures: `ItemFixtures.Rules(...)` with Task 2's Strength records and `Def("test.averb.dis", "condition", Roll("attacksAgainst", "disadvantage"))` (the channel Supple's `incomingDisadvantage` will feed; `ContestTests.cs:24`, :67-69); seam entries written out as Global Constraints says; `LaterR = RulesContext.Create(ItemFixtures.RepositoryWith(("items/averbs.json", t => t.Replace("{\"id\": \"averb.supple\", \"wave\": \"M1\"", "{\"id\": \"averb.supple\", \"wave\": \"M2\"").Replace(", \"hook\": \"hook.averb.supple\"", ""))), items: ItemFixtures.All)` (S3).

- [ ] **Step 1: Write the failing tests** (`ArmourVerbTests`):
  - `FindArmourVerb_reads_the_content_records`: `averb.supple`'s `Hook == "hook.averb.supple"` and `OncePer == None`; `averb.nope` → null; `RulesContext.Empty.FindArmourVerb("averb.supple")` → null; a seam copy (`WithMonsterArmour([])`) still finds it (the copy constructor).
  - `A_trained_unstrained_standard_wearer_has_its_verb_on` (theory; positive control): leather → Supple; hide → Sure-Footed; chain shirt → Ringed; chain mail at Str 1 → Ringed. Each `(record, None)`, `VerbOn(id)` true and `VerbOn("averb.ringed")` false for leather.
  - `No_worn_armour_has_no_verb` (theory): empty slot; chain mail in the pack; seam natural −2; the all-null seam entry with leather seeded in the slot → `(null, NoVerb)`.
  - `A_later_wave_verb_is_off` (`LaterR`): leather → `(supple, LaterWave)`, `VerbOf` null. If the overlay is refused, drop the row and record it in Task 7 as untested.
  - `A_minion_wearer_has_every_verb_off` (Review Focus 5; theory over `UnitRank`): leather, Minion → `(supple, Minion)`; Standard, Elite, Boss → `None`. In the same test: `Weapons.InertOnMinion` of a weapon verb with no guard kind and no conditions (`rules.FindVerb("verb.push")`) is false, while Supple on a minion is off.
  - `Untrained_turns_the_verb_off` (theory): hide under `Light` → `Untrained`; under `Medium`, `Heavy` → `None`; chain mail Str 1 under `Medium` → `Untrained`; leather under `None` → `Untrained`, under `Light` → `None`. Each untrained row also asserts `VisibleAC` equals the trained row's and `IsStiff` is unchanged (lead's call 8).
  - `Strained_turns_the_verb_off_reading_Strength_without_conditions` (chain mail): Str 0 → `Strained`; Str 1 → `None`; Str 0 + gear +1 → `None`; Str 0 + condition +2 → `Strained`.
  - `A_monster_entry_is_never_asked_for_training`: entry `Worn` chain mail, Str 1, `WithArmourTraining([new UnitArmourTraining(E, ArmourTraining.None, false)])` → `None`; the same as a Minion → `Minion`; at Str 0 → `Strained`.
  - `Off_reasons_come_in_a_fixed_order`: chain mail, Str 0, untrained, Minion → `Minion`; untrained and Str 0 → `Untrained`.
  - `Supple_is_inert_until_M1_17f`: H as in `PryTests` (a party hero at Str 2 with a longsword, not Strained); F an enemy with `item.armour.leather` seeded in its `ArmourSlot` (Standard, trained) → `VerbOf(F)` is Supple (gate control); an opportunity attack on F (`WeaponAttack.Plan(…, role: AttackRole.Opportunity)`, as `PryTests.PlanOf`, :75-76) has `Setup.Mode == RollMode.Normal`. Channel control in the same test: with `test.averb.dis` applied to F (`Effects.Apply`), the same plan has `Setup.Mode == RollMode.Disadvantage`, so the Normal assert reads the channel Supple will feed in 17f. Comment: "pin: passes at HEAD behaviourally; positive controls: VerbOf is Supple and the attacksAgainst channel bites; 17f flips it into an outcome-change test."
  - `Ringed_is_inert_until_M1_17g`: a chain-shirt wearer W (Standard, trained) → `VerbOf(W)` is Ringed (gate control). `var (events, _, outcome, ran) = Conditions.Run(rules, s, new ConditionApplication("cond.bleeding", W, new EffectSource(E), ConditionEntry.TriggerAction))` (internal, `Pipeline.cs:226`; `TriggerAction` enters at Blocks and skips only the contest, `Pipeline.cs:174`, so nothing is drawn and the Gear step runs). Assert `ran` contains `PipelineStep.Gear` (the step Ringed will hook in 17g ran), `outcome.Kind == ConditionOutcomeKind.Applied`, and `events` holds no `ConditionResisted`. Comment: "pin: passes at HEAD behaviourally; positive controls: VerbOf is Ringed and the Gear step ran; 17g flips it."
  - **As built (Task 6):** the LaterWave overlay was accepted, so its row runs; `VerbOn` also refuses a null `averbId` (`ArgumentNullException`), since with no verb on a null id would otherwise read as on (documented in Task 7). `A_unit_not_in_the_state_throws` was added.
  - `ArchitectureTests.Only_Armour_reads_an_armour_verb_off_an_item` (S5): root `Path.Combine(RepoRoot.Find(), "src")`, `*.cs`, skipping `{sep}bin{sep}` and `{sep}obj{sep}` (the filter of `ArchitectureTests.cs:57-76`); files whose text matches `Regex(@"\.Armour[?!]?\.Verb\b")`, mapped with `Path.GetRelativePath(root, f).Replace('\\', '/')` and `.Order(StringComparer.Ordinal)` as `Only_Armour_names_the_armourClass_literal` does, equal `["Core/Items/Armour.cs", "Core/Items/ItemsKind.cs", "Core/Validation/Checks/AR171Checks.cs"]`. Comment: "A text scan: an alias such as `var a = item.Armour; a.Verb` escapes it. It also matches a family's `ArmourFamilyFacts.Verb` (`family.Armour?.Verb`, `ItemsKind.cs:109`; `AR171Checks.cs:162`, :171), which is why those two files are listed. `VerbStatus` spells its read `worn.Armour!.Verb`, so Armour.cs is in the set."
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter "FullyQualifiedName~ArmourVerbTests|FullyQualifiedName~ArchitectureTests"`. Expected: FAIL (members missing; the scan sees no `Armour.cs` match yet).
- [ ] **Step 3: Implement.** The `ArmourVerbDefinition` doc's last sentence becomes "Switched off by `Armour.VerbStatus` since M1-17c; no engine code binds a hook until M1-17f and M1-17g." Append to the Versions line (replacing its final period): "; an armour verb is off when untrained, Strained or worn by a minion." Check the full line against Global Constraints. Update the `ArmourVerbRecordTests.cs:13` doc.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass; `ArmourVerbRecordTests` assertions unedited (its doc only).
- [ ] **Step 5: Commit** `M1-17c: the armour-verb gate` (`git add src/Core/Effects/RulesContext.cs src/Core/Items/Armour.cs src/Core/Items/ArmourVerbDefinition.cs src/Core/Run/Versions.cs tests/Core.Tests/ArmourVerbTests.cs tests/Core.Tests/ArchitectureTests.cs tests/Core.Tests/ArmourVerbRecordTests.cs`).

### Task 7: Docs, roadmap, carries and owner notes

**Files:**
- Modify: `docs/effects-vocabulary.md` (:160, :201, :206, :235-236); `src/Core/Items/ArmourTuning.cs` (:42-47 doc); `src/Core/Effects/RulesContext.cs` (the `Armour` doc, :631-634); `tests/Core.Tests/ItemFixtures.cs` (:173-178 doc); `content/README.md` (:12, :13); `docs/superpowers/specs/2026-11-17-armour-design.md`; `docs/roadmap/m1-vertical-slice.md`; `docs/roadmap/m2-full-run.md`; `docs/roadmap/README.md`.

- [ ] **Step 1: Code and content docs:**
  - `effects-vocabulary.md`: :160's "such as `speed`, uses a constant" becomes "such as `attack`, uses a constant (`speed` has read worn armour since M1-17c)" (`attack` keeps a constant base, `StatNumbers.cs:87`); the :201 row's base `6` becomes "6 − Weighty − Strained (M1-17c, `Armour.LoadOf`)"; the :206 row's base gains "; `stealth` less Clatter (M1-17c, `Armour.ClatterOf`)", which `passiveStealth` (:207) inherits; a sentence after :236: "`acrobaticsCheck` also takes Stiff (M1-17c), a disadvantage source outside the effects."
  - `ArmourTuning` doc (:46-47) and `RulesContext.Armour` doc (:631-634): "read by `Armour.PartsOf` since M1-17b" gains "and by the requirement queries (`Armour.LoadOf`, `ClatterOf`, `IsStiff`) since M1-17c". In `RulesContext.cs` the crefs are `<see cref="Items.Armour.LoadOf"/>`, `Items.Armour.ClatterOf` and `Items.Armour.IsStiff` (Global Constraints), or the build warns CS1574.
  - `ItemFixtures.cs:173-178`: append "The ally, Str 0 in chain mail, is Strained at speed 3 (M1-17c); no scene test moves it."
  - `content/README.md`: the `items/armour.json` row (:12) ends "Read by the AC query since M1-17b, and by Weighty, Strained, Clatter and Stiff since M1-17c"; the `items/averbs.json` row (:13) ends "They are switched off by `Armour.VerbStatus` since M1-17c, and inert: no engine code binds their hooks until M1-17f (Supple, Sure-Footed) and M1-17g (Ringed)".
- [ ] **Step 2: AR spec notes,** each "**As built in M1-17c:**", in 17b's pattern (AR:541-545, :653-657, :890-896, :1634-1637):
  - AR 6.1 (after :545): `CountsAsHeavy` is its worn-heavy half; the trait half is M1-22 and Plated M2; Weighty reads worn heavy, never `CountsAsHeavy` (lead's call 3).
  - AR 7.1 (after :626): the strain query set; Strength excluding conditions; per item for the verb, per unit for speed; an untrained active shield still strains; `StrainNeed` is the threshold; the tower-shield Interpose is Later (lead's calls 2, 5, 6, 12, 21).
  - AR 7.3 (after :699): Clatter on the `stealth` base; Stiff at the two chokepoints, outside the AR-40 cap, only Escape reads it in M1 (lead's calls 9 and 10).
  - AR 8.1 (after the end of its numbered list, before "### 8.2", :766-768, so the list is not broken): rule 3 as built: the gate's order; a minion turns off every verb; no live reader until 17f and 17g (lead's calls 7, 13, 14).
  - AR 16.3 (after :1637): `CountsAsHeavy`, `heavySpeedPenalty` and `IsStrained` are built; `StrengthThreshold` stays a warning.
  - AR 17.2 (after :1757): the Requirements row's M1 rows are built; `LocationOccupied` and the reaction-cap suppression are M2 (lead's call 19).
- **As built (Task 7):** the review folds are comment-only fixes in `src/Core/Items/Armour.cs`, which joins the commit: `ActiveShieldOf`'s doc names its real readers (AC and Strain: `IsStrained`, `StrainNeed`, `LoadOf`'s threshold; not Weighty, Stiff, Clatter or the verb gate), `LoadOf`'s doc names `Threshold`'s throw for an armour or shield item whose family is missing, and `VerbOn`'s doc names its null-id refusal. The AR 17.2 note sits as a sub-bullet of the Requirements bullet; the M2-10, M2-12 and M2-13 carries are paragraphs after each step's Depends on, which has no Delivers list.
- [ ] **Step 3: The roadmap M1-17 section:**
  - the 17c bullet (RM:1848-1853): **built**, its plan link, "rules 24, no save change"; "`LocationOccupied` and reaction-cap suppression are M2"; "signatures off: the `Armour.VerbOn` contract; their outcome tests land with Ghost Step and Low Stance (17f) and Double Ring (17g)";
  - Delivers: RM:1888 "Clatter, Weighty, Stiff → **M1-17c** (**built**)"; RM:1889-1891 "switched off when untrained, Strained or a minion **M1-17c** (**built**)";
  - RM:1917-1918 marked **built (M1-17c)**;
  - the live map (RM:1975): delete only the "**For 17c's plan to settle:** …" clause;
  - Done-when box 1 (RM:1984-1987) gains "M1-17c's rows built (`ArmourStrainTests`, `ArmourCostsTests`, `ArmourVerbTests`)"; the box stays unticked.
- [ ] **Step 4: The carries,** each "Carried from M1-17c":
  - **17d** (in the 17d bullet or its carries): Fitted feeds `Armour.Threshold` and Muffled `Armour.ClatterOf`; every `props.averb.*` reader gates on `Armour.VerbOn`; the bash gate reads `IsStrainedBy(shield)` (AR 7.1); whether an untrained shield's bash is off is 17d's call (no AR rule says so); never `Training.IsTrained`.
  - **17f:** Supple and Sure-Footed read `Armour.VerbOf`; `ArmourVerbTests.Supple_is_inert_until_M1_17f` flips into an outcome-change test.
  - **17g:** Ringed reads `Armour.VerbOf`; `Ringed_is_inert_until_M1_17g` flips.
  - **M1-18** (after RM:2034): `ItemEquipped` shows `Armour.StrengthWarning` before equipping.
  - **M1-19** (after RM:2088): the Vanguard's derived speed 5 is shown at hero creation and in the kit.
  - **M1-22** (RM:2338-2342): `CountsAsHeavy` there becomes "the `armoured` trait half of `CountsAsHeavy` (M1-17c built the worn-heavy half); it lands in `Armour.CountsAsHeavyOf`, so Clatter picks it up, and Weighty (`WeightyOf`) must not"; a new line: authored monster speed is before Weighty and Strained (AR 7.3), and rules 4, 8 and 19 become checks over the runtime queries; real ranks feed the minion gate.
  - **M1-23** (before RM:2416): AI move planning reads `speed` or `Turns.MovementLeft`, never a literal 6.
  - **M1-25** (after RM:2548): the unit's Strained icon from `Armour.StrainNeed`; the `StrengthThreshold` label reworded "Too heavy to use well" and the verdict "Strained: needs Str +{n}" (owner answer Q1); Lore and gear-line greying from `VerbStatus().Off`, with Minion and LaterWave reason strings.
  - **M1-35** (before RM:3023): the party-worst passive Stealth reads `passiveStealth`, which carries Clatter.
  - **M1-38** (before its Done when): the "Strained frequency: Rare" report (AR 17.3, AR:1775).
  - **`m2-full-run.md`**: M2-03 "Items, second wave" (after :73): `ActiveReactionProperty` and the `ReactionCap` suppression (AR 5.5, AR 17.2) beside `LocationOccupied`; Plated's speed and `CountsAsHeavy`; Hushed. M2-12 "Layout, terrain and Portals, full" (:220): slip-past routes, Planks and Squeezes as Stiff readers (AR 7.3; FL-7). M2-13 "Condition terrain and hazards" (:238): Stiff's named fallback, disadvantage on Reflex saves against hazards (AR 7.3), if the "Acrobatics checks per floor" report misses. M2-10 "Enemy roster and AI, full" (:190): Steal's Stealth carries Clatter (AR 7.3).
- [ ] **Step 5: README:**
  - **"M1-17c notes for owners"** after the M1-17b notes (before RMR:2494), in their pattern: one paragraph on what shipped; owner answer Q1 and "answers 34–36 bind as listed in the M1-17a notes"; lead's calls 1–23, one line each; the FYIs (a)–(e) and the narrowed M1-22 carry, told plainly; behaviour changes (speed, Stealth, Acrobatics); "no existing test number moved; `RunConfigTests` renamed; `MonsterArmourTests` extended"; versions and evidence (rules 24, save 20; content hashes unchanged); new tests (`ArmourStrainTests`, `ArmourCostsTests`, `ArmourVerbTests`, rows in `HideSearchTests`, `MonsterArmourTests`, `ArchitectureTests`); pins carry their positive control; the LaterWave row's status; the Carries line.
  - The AR 17.1 table: row 4 (RMR:2506) "Weighty in M1-17c" → "Weighty and Strained speed are built (M1-17c)", keeping "M1-22"; row 8 (RMR:2510) "is built in M1-17c" → "is built (M1-17c, `Armour.VerbStatus`)", keeping "M1-22"; row 14 (RMR:2516) drops "M1-17c" from its outcome-change list, keeping M1-17d, M1-17f and M1-17g (the deferral token `AR171CheckTests.cs:264` matches).
  - **"Next step to start"** (RMR:2564-2565): "M1-17d (shield bash and properties: the bash, the gear property tables, every M1 armour and shield `prop.*` record and the 11 AR 14.6 notables, Fitted and Muffled live), once M1-17c is merged."
- [ ] **Step 6: Run** all of these:
  - `dotnet test Dungeon.sln`;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings);
  - `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj` (reports `error DUN001`);
  - `dotnet run --project src/Sim -- content-hashes` and `dotnet run --project src/Sim -- stream-handles`, then `git diff --exit-code -- src/Core/Content/ContentHashes.g.cs src/Core/Random/StreamHandles.g.cs` (Expected: exit 0, no generated file moves; the Step 1–5 edits are not committed yet, so a whole-tree diff would never be clean);
  - `git grep -n -E '\.Armour[?!]?\.Verb\b' -- src` matches only `Core/Items/Armour.cs`, `Core/Items/ItemsKind.cs` and `Core/Validation/Checks/AR171Checks.cs`.
- [ ] **Step 7: Commit** `M1-17c: docs, roadmap carries and owner notes` (`git add docs/effects-vocabulary.md src/Core/Items/ArmourTuning.cs src/Core/Effects/RulesContext.cs tests/Core.Tests/ItemFixtures.cs content/README.md docs/superpowers/specs/2026-11-17-armour-design.md docs/roadmap/m1-vertical-slice.md docs/roadmap/m2-full-run.md docs/roadmap/README.md docs/superpowers/plans/2026-12-18-m1-17c-requirements.md`). The PR body carries the FYIs, the narrowed M1-22 carry and "no existing test number moved".

**Checkpoint C (final):** all of Step 6. Reviewer: all of Review Focus.

## Self-review

- **Scope coverage** (the 17c bullet, RM:1848-1853, with the critic applied): `IsStrained` with gear counted and conditions excluded (Task 2); Strained speed −2 once (Task 3); verb off and the signature contract (Task 6); Weighty (Task 3); Stiff (Task 5); Clatter (Task 4); verbs off when untrained, Strained or a minion (Task 6); box 1's Requirements M1 rows (Tasks 2, 3; `LocationOccupied` and reaction cap M2, Task 7); rules 24 and no save bump (Task 3, Global Constraints); docs and carries (Task 7). No 17d–17g work: no Fitted, Muffled, bash, property, Interpose, Raise or prevention code.
- **Critic items:** S1 (Task 3, Review Focus 1), S2 (Task 3), S3 (Tasks 2 and 6), S4 (Task 3), S5 (Task 6), S6 (lead's call 19, Task 7, FYI (e)), S7 (Task 7 Step 4), S8 (lead's call 21), S9 (Task 2); nits (a)–(d); the four wrong citations; the missed effects-vocabulary and README sites; the throw surface (Review Focus 3); the relabels (FYI (e), the narrowed carry); both scope trims as decided (`ArmourVerbs` dropped, `StrainNeed` kept with `StrainNeed_is_the_unmet_threshold`).
- **Type consistency:** `ArmourLoad(WeightyPenalty, Threshold, StrainedPenalty)`; `ArmourVerbOff { None, NoVerb, LaterWave, Minion, Untrained, Strained }`; `Armour.{WornOf, ActiveShieldOf, Threshold, Strains, IsStrainedBy, IsStrained, StrengthWarning, StrainNeed, LoadOf, WeightyOf, HeavySpeedPenalty, CountsAsHeavyOf, CountsAsHeavy, ClatterOf, Clatter, IsStiff, StiffDisadvantage, VerbStatus, VerbOf, VerbOn}`; `NumberBaseArgs.{ArmourSpeedPenalty, ArmourClatter}`; `RulesContext.FindArmourVerb`. Internal `Unit` forms: `WornOf`, `ActiveShieldOf`, `LoadOf`, `WeightyOf`, `CountsAsHeavyOf`, `ClatterOf`; public forms take `UnitId`.
- **Citations:** every file:line above was re-read at HEAD 6ac6b44 on 2026-12-18.
- **Critique (plan):** folded in; see Critique disposition.
- **Proportion:** no algorithm body beyond `VerbStatus`'s order and the two args members; the rest is signatures, the tuning's values and assertions.

## Critique disposition

The plan critique (`m117c/critique-plan.md`, four lenses: strain and speed, stealth and Stiff, the verb gate, spec and execution; 36 findings, 15 should-fix and 21 notes, none blocking) was folded in on 2026-12-18. Each fix was re-checked against HEAD 6ac6b44 before it was written. None was declined.

- **Should-fix, applied (14):**
  - strain-speed/F1: `Registries.cs` gains `using Dungeon.Core.Stats;` (Global Constraints, Task 3 Files).
  - strain-speed/F2: the tests' `Effects` spelling (Global Constraints "Tests' `Effects` spelling", Task 3 Step 1).
  - strain-speed/F3: the zero fixture `test.zero.speed` replaces Grappled (Task 3; Review Focus 2).
  - strain-speed/F4: the `HeavyShieldRules` effects edit is written out, with the HEAD checks (Task 2 Fixtures).
  - stealth-stiff/CS-1: Tasks 4 and 5 Step 2 expect a compile failure, then stub and rerun.
  - verb-gate/F1: the Ringed pin uses `ConditionEntry.TriggerAction` and asserts the Gear step ran.
  - verb-gate/F2: the Supple pin gains an `attacksAgainst` channel control and named fixtures.
  - spec-exec/F1: the effects-vocabulary sentence names `attack` (still constant), not "no core number". Its line stays :160: the sentence's text is on :160 at HEAD; :159 ends the previous sentence.
  - spec-exec/F2: `CountsAsHeavyOf` is the one worn-heavy test; `ClatterOf` reads it, `WeightyOf` does not; the M1-22 carry says so (Tasks 3, 4, 7).
  - spec-exec/F3: Task 7 Step 6 diffs only the two generated files.
  - spec-exec/F5: each Versions append replaces the final period (Global Constraints; Tasks 4–6).
  - spec-exec/F6: the M2 carries go to M2-03, M2-12, M2-13 and M2-10 by subject.
  - spec-exec/F7: "Next step to start" is RMR:2564-2565 (three sites).
  - spec-exec/F8: the bash gate is 17d's call; the `VerbOn` doc and the 17d carry no longer decide shield training.
- **Merged (2):** spec-exec/F4 (should-fix) into stealth-stiff/CS-1 (the same compile-failure fix); spec-exec/F14 (note) into verb-gate/F1 (both name the entry; `TriggerAction` is chosen over F14's `SkillAction` because it skips the contest, so nothing is drawn and the Gear step still runs, `Pipeline.cs:173-174`).
- **Notes, applied (20):**
  - strain-speed/F5 (`RunConfigTests.cs:194-201`), F6 (`Foe` :115-128, the header comment and the stats expression), F7 (verified; `Hand\.Off` added to the Task 1 audit), F8 (verified, no change).
  - stealth-stiff/CS-2 (the exact skill-row expression), CS-3 (the armoured state built from `Seeded`'s `before`; `HideSearchTests` gains `using Dungeon.Core.Items;`), CS-4 (the Escape scene copied and run under `StiffR`), CS-5 (the `SkillSetup` summary and `RollModeOf` docs; `Effects.cs` joins Task 5's files and commit), CS-6 (`IsStiff` throws for an unknown unit), CS-7 (verified; the Strained note added to Task 4).
  - verb-gate/F3 (seam entries written with `new UnitArmourTraining(...)` and `new MonsterArmour(...)`), F4 (the Regex using, the path mapping and the family-facts comment), F5 (verified; the copy-constructor line made explicit), F6 (the `ArmourVerbRecordTests.cs:13` doc updated and committed).
  - spec-exec/F9 (the three usings), F10 (the halve and zero fixtures live in `ArmourCostsTests.Rules`; `R` → `StiffR` in Task 5; its item (3) is the same fix as strain-speed/F4), F11 (`Items.Armour.…` crefs in `RulesContext.cs`), F12 (AR 14.1 in the spec list and the `VerbOn` doc), F13 (the AR 8.1 note after the list, before 8.2), F15 (Review Focus 3 names the Clatter surface; the audit regex adds `Hand\.Off`).
  - Also fixed while folding: the spec list's AR 17.2 bullet now cites lead's call 19 (was 18).
- **Declined:** none.
