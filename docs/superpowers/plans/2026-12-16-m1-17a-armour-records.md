# M1-17a Armour and Shield Records Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the M1 armour and shields exist as data, and the AR 17.1 content rules each have an owner. This PR ships:
- the SRD 5.2.1 check of the armour table, recorded in the armour design as AR 15.1, and the credits line for it;
- the `items/armour.json` tuning kind and the `items/averbs.json` armour-verb kind (Supple, Sure-Footed, Ringed; inert);
- typed armour and shield family fields, and the item sub-records `armour{}` and `shield{}`;
- leather, hide, chain shirt, chain mail and the shield as families and items, with SRD flags and strings;
- `ItemFixtures.Shield` and `ItemFixtures.ChainMail` re-pointed to those content records;
- AR 17.1 rules 1–19, each a refusal, a passing check or a named deferral, with the README table "AR 17.1 on the M1 data";
- rules version 21 → 22 (no save bump); the roadmap Implements and Out-of-scope fixes; the M1-17 carry map; the README "M1-17a notes for owners".

**No behaviour changes.** Nothing reads an armour record, an armour verb or the armour tuning yet. `armourClass` stays `10 + Dex` (`src/Core/Stats/StatNumbers.cs:73-74`), and no test number moves.

**Architecture:**
- **This is the first of seven PRs for M1-17** (owner answer 34): 17a records; 17b AC query and Pry; 17c Strength strain, Weighty, Stiff, Clatter; 17d shield bash and shield properties; 17e reaction window with Interpose; 17f Raise and the roll-mode cap (the only save bump); 17g gear prevention, crit cap, close-out.
- **Two new kinds**, both with `ReadByGeneration = false`: `ArmourVerbsKind` (`items/averbs.json`, content ids `averb.*`) and `ArmourKind` (`items/armour.json`, one object, record id `armour`). They sit in `ContentKinds.All` (`src/Core/Content/ContentKind.cs:50-68`) after `EffectsKind` and before `FamiliesKind`, which keeps the ordinal file order (`items/armour.json` < `items/averbs.json` < `items/families.json`).
- **Typed sub-records, not flat fields.** `FamilyDefinition` gains `ArmourFamilyFacts? Armour` and `ShieldFamilyFacts? Shield`; `ItemDefinition` gains `ArmourItem? Armour` and `ShieldItem? Shield`. `FamiliesKind.Read` gets a third branch for the armour and shield categories. The weapon fields, `WeaponStrengthClass` and the `verb.*` resolve stay weapon-only (the M1-16a carry, RM:1824-1828).
- **Code placement:** the new types live in `src/Core/Items/` (`ArmourDefinition.cs`, `ArmourTuning.cs`, `ArmourVerbDefinition.cs`); the checks in `src/Core/Validation/Checks/AR171Checks.cs`, following the `W211Checks.cs` pattern.

**Tech Stack:** C# 12 / .NET 8; `ContentKind`, `ContentJson`, `CanonicalWriter`, `RulesContext`, `IStaticCheck`; xUnit (`tests/Core.Tests`).

**Spec:** `docs/superpowers/specs/2026-11-17-armour-design.md` (AR). This plan implements:
- the header's SRD check (AR:36-41) and AR 15 (AR:1403-1421);
- AR 6.2 values as tuning (AR:538-550, client-agreed);
- AR 8.1 rules 1, 2, 4 and 5 as record shape (AR:688-751);
- AR 10.1–10.2, the shield sub-record and the M1 kind (AR:855-879);
- AR 13.1, 13.3, 13.6, the M1 catalogue (AR:1142-1158, :1197-1202, :1250-1278);
- AR 16.1 and 16.2, the data shape and tuning file (AR:1427-1482);
- AR 17.1, rules 1–19 (AR:1546-1604);
- AR-35, AR-36, AR-45 (AR:1835-1836, :1859).

Other sources: ITEMS 12.3 (`docs/superpowers/specs/2026-11-16-items-inventory-design.md:1337`, `:1354`); the roadmap `docs/roadmap/m1-vertical-slice.md` (RM) M1-17 at :1802-1871; `docs/roadmap/README.md` (RMR), the W 21.1 table at :985-1020 and the M1-16e-4 notes at :2081-2226.

Style and precedent: `docs/superpowers/plans/2026-12-05-m1-16a-weapon-data.md` (data only, the W 21.1 table) and `docs/superpowers/plans/2026-12-12-m1-16e-4-movement-grants.md`. Research notes (not in the repo) are in the controller's scratchpad `m117/`: `synth.md` with its CRITIC, `srd-check.md`, four `area-*.md` files and `answers.md`.

**Owner answers 34–36** (`m117/answers.md`, 2026-12-16; binding):
34. **M1-17 ships as seven PRs, records first:** 17a records (data only); 17b AC query and Pry; 17c Strength strain, Weighty, Stiff, Clatter; 17d shield bash and shield properties; 17e reaction window with Interpose; 17f Raise and the roll-mode cap (the only save bump); 17g gear prevention, crit cap, close-out. Binds the whole plan and Task 7's carry map.
35. **Every M1 armour and shield property and notable ships as a record within M1-17** (the 16e-1 precedent). Each is made live in the PR that builds its rule, or marked inert until a named later step; M1-33 places them in loot. Binds lead's call 2 and Task 7's live map.
36. **Interpose, or any reaction AC bonus, stops Floorer** (answer 24's Graze basis); Binding Parry still needs an actual Parry. Built in 17e; Task 7 records it.

**The SRD 5.2.1 check is done** (`m117/srd-check.md`, the lead, 2026-12-16): SRD 5.2.1 p. 92, "Armor" table and "Armor Training". No divergence needs an owner ruling; every difference is already on AR 15's adapted list, plus hard training, which Task 0 adds to it. The gate "no armour, shield or property record before the check" (AR:36-41) is satisfied once Task 0 is committed, and Task 0 comes first.

Earlier rulings that still bind: M1-13a plan call 14 (owner ruling 3 of 2026-12-03; every content rule is a refusal, a passing check or a named deferral, in a README table a test parses); M1-15a ruling 6 (armour is rest-gated: `Inventory.ArmourChangeAllowed` is always false, `src/Core/Items/Inventory.cs:180-184`); D-27 (no SRD 5.1 statement).

## Global Constraints

- **Analyzers DUN001–DUN012** (no `#pragma`): no floats; `IntMath.FloorDiv`; `checked` arithmetic; no `Dictionary`/`HashSet` in `src/Core`, not even as scratch; ordinal compares (`StringComparison.Ordinal` or `OrdinalIgnoreCase`); sorts only with `StringComparer.Ordinal`. Record lists are in file order; id lists that the code builds are ordinal.
- **Versions, exactly once, in Task 1:** `RulesVersion.Current` 21 → 22 (`src/Core/Run/Versions.cs:33`). The history line goes first in the summary (:20): "Version 22 (M1-17a): armour, shield and armour-verb records and the armour tuning; armour and shield families and items carry typed sub-records; the effect kinds gain `incomingDisadvantage`, `saveAdvantage` and `preventCondition`." `Snapshot.CurrentVersion` stays 20 (`src/Core/Persistence/Snapshot.cs:94`); `GenVersion` stays 1.
- **AR 6.2 values are client decisions** (AR:540, :549-550; AR 16.2 at :1476-1479): `unarmouredBase` 10; light 12/12/12; medium 13/14/15 with `mediumDexCap` 2; heavy 16/17/18. They are written as given and are not an open question.
- **AR 16.1:** "`armourValue`, the Dexterity mode, the threshold, Clatter, Weighty and Stiff are derived from `armour.json`; validation forbids writing them." No record carries them.
- **AR 15:** "**Nothing is written to data before the SRD check**". Task 0 is that record, so it comes first.
- **AR 8.1 rule 1:** armour verbs are passive, never reactions. Every armour verb is original (AR 15).
- **No behaviour change.** Nothing under `src/Core/Stats`, `src/Core/Abilities`, `src/Core/Engine`, `src/Core/Combat`, `src/Core/State`, `src/Core/Persistence`, `src/Core/Conditions` or `src/Core/Queries` is edited. The armour verbs are inert: outside the loaders and the checks, nothing reads `ArmourVerbDefinition`, `ArmourTuning`, `ArmourItem` or `ShieldItem`.
- **Content hashes:** Tasks 1, 2, 3, 4, 5 and 6 change hashed content or canonical shapes. After each, run `dotnet run --project src/Sim -- content-hashes` and `dotnet run --project src/Sim -- stream-handles`, and commit `src/Core/Content/ContentHashes.g.cs` with the task. No stream row is added. The two new canonical fields on families and items change every existing family's and item's bytes once, deliberately. `stream-handles` must leave `src/Core/Random/StreamHandles.g.cs` unchanged: it reads only `content/registry/streams.json` (`src/Sim/Program.cs:37`), which no task edits.
- **Test hygiene:** every Replace-then-Throws test first asserts the text it replaces is there; no assert is weakened to get green; a re-pinned test gets a comment naming its cause; a new row that passes at HEAD is marked **pin: passes at HEAD** with its positive control named.
- **Not touched:** `dungeon-ttrpg/addons/godot_ai/` is not ours. No task stages, edits or reverts anything under it. Every `git add` names its paths.
- **Commits** start `M1-17a: ` and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Review checkpoints:** after Tasks 3, 5 and 7, run the whole suite and `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings). A reviewer subagent checks each task.

## Review Focus

1. **The fixture re-point moves no number.** 23 test files hold `ItemFixtures.Shield` or `ItemFixtures.ChainMail` (listed in the M1-17a notes); each builds its rules on repository content, and none pins a hash, golden or literal for the two ids. After Task 5 they resolve to `item.shield.shield` and `item.armour.chain_mail`. Every test passes unedited except the named re-pins: `WeaponContentTests.cs:198` (Task 5), and the shield and mail lookups in `ItemContentTests.Item_rule_refusals` (moved to `ItemFixtures.Rules().FindItem` in Task 4, so Task 5 needs no edit there). A unit wearing the content mail and holding the content shield keeps AC 10 + Dex. Pinned by `ArmourContentTests.Worn_mail_and_a_held_shield_leave_armourClass_at_ten_plus_Dexterity` (Task 5) and `DerivedNumberTests.Armour_class_unarmoured_is_ten_plus_dexterity` (`tests/Core.Tests/DerivedNumberTests.cs:146-152`, unedited).
2. **`averb.*` and `verb.*` never cross.** An armour family's `verb` resolves only against armour verbs, and a weapon family's only against weapon verbs. The shield bash's `verb` resolves against weapon verbs. A weapon verb still refuses `oncePer: fight`. Pinned by `FamilyRecordTests.Armour_and_shield_family_refusals` (the cross rows, Task 3), `ArmourItemTests.Item_sub_record_refusals` (the bash-verb rows, Task 4) and `VerbRecordTests.A_weapon_verb_refuses_oncePer_fight` (Task 1).
3. **The canonical bytes carry every new field.** Changing any one field of `ArmourFamilyFacts`, `ShieldFamilyFacts`, `ArmourItem`, `ShieldItem`, `ShieldBash`, `ArmourVerbDefinition` or `ArmourTuning` changes the bytes. Pinned by each task's `..._is_in_the_canonical_bytes` test.
4. **The AR 17.1 table is complete.** Each of rules 1–19 has exactly one row. A missing or repeated rule number fails the test. Every deferral names a step, and every check names a registered id. Pinned by `AR171CheckTests.Every_AR_17_1_rule_is_a_refusal_a_check_or_a_named_deferral` (Task 6).
5. **The record's facts equal AR 13.1 and AR 15.1.** Check each family's category, Strength class, verb, `metal` tag and `adapted` flag, the shield's bash, and the display name "Hide Armour". Pinned by `ArmourContentTests.The_five_M1_families_carry_the_AR_13_1_facts` and `.The_display_names_follow_AR_13_1` (Task 5), and `AR171CheckTests.The_M1_data_passes` (Task 6).
6. **Every check's failing fixture loads, and no test fixture collides with shipped content.** The item-equals-family refusal (Task 4) must not swallow rule 1's failing fixtures, and no test inserts an id Task 5 ships. Pinned by `AR171CheckTests.Rule_1_*` going through `ItemFixtures.RepositoryWith` (which asserts the load), `ArmourItemTests.An_item_of_a_family_without_a_verb_loads` (Task 4), and `ArmourItemTests` staying green across Task 5 unedited (its fixture ids are `*.test.*`).

**Test convention for this plan:** never `Assert.Equal` a whole `ShieldItem`, `ShieldBash`, `ArmourVerbDefinition` or `ArmourTuning`: they hold `ImmutableArray`s, which compare by reference. Compare scalar fields, use `.ToArray()` for arrays (as `FamilyRecordTests.cs:54` does), or compare canonical bytes. Load refusals load `ItemFixtures.EditedRepository(...)` with `ContentLoader.Load` inside `Assert.Throws<ContentLoadException>` and assert file and field; `RepositoryWith` is only for fixtures that load. Tasks 1–4 re-pin only `RunConfigTests.cs:195-199`; the kind-order pins in `VerbRecordTests`, `WeaponsTuningTests` and `PropertyRecordTests` pass unedited.

## Lead's calls

These are engineering calls, not owner questions. Task 7 copies them into the README.

1. **Seven PRs, records first** (answer 34). 17a is data only: rules 22, no save bump. Like 16a, every M1-17 PR bumps the rules version once; only 17f bumps the save.
2. **The property records and notables ship in 17d, not 17a** (answer 35). Every M1 armour and shield `prop.*` record and the 11 AR 14.6 notables land in 17d, the PR that lifts the non-weapon `base`/`properties` refusal (`src/Core/Items/ItemsKind.cs:397-406`). Told plainly, this widens answer 34's 17d ("shield properties") to the armour property records too. Reasons:
   - A property record is not inert data. It needs a property table (`armourMinor`, `armourMajor`, `averbSignature`, `shieldMinor`), an eligibility form (armour category, shield kind) and `CheckProperties` beyond `WeaponDefinition` (`ItemsKind.cs:372-375`).
   - Raise needs `grants.ability` widened past `onHit`, and Hailguard a policy with a filter. None of these has a reader in 17a.
   - The notables need the refusal lifted. The refusal's pinned test `ItemPropertiesTests.Properties_on_a_non_weapon_are_refused` (`tests/Core.Tests/ItemPropertiesTests.cs:287-295`) re-pins in the same PR.

   17a writes the live map, record by record (Task 7), and retargets the refusal message to "M1-17d". The test asserts "M1-17", so it still holds.
3. **Two kinds, separate from the weapon verbs.**
   - `ArmourVerbsKind` holds `ArmourVerbDefinition` records. `VerbDefinition` requires the weapon-only `kind`, `trigger` and `modes`, and `VerbsKind` prefixes `verb.` (`src/Core/Items/VerbDefinition.cs:212-232`, :329).
   - `ArmourVerbOncePer {None, Turn, Round, Fight}` is its own enum. Adding `Fight` to the shared `OncePer` (`VerbDefinition.cs:33-47`) would widen the weapon verbs' domain.
4. **`armour.json` holds the AR 16.2 keys M1 reads**, and only those:
   - `unarmouredBase`, `valueByCategory`;
   - `dexMode`, which includes `"unarmoured": "full"` (Critic S14), and `mediumDexCap`;
   - `strengthByClass`, `heavySpeedPenalty`, `strainedSpeedPenalty`, `heavyStealthPenalty`, `stiffCategories`;
   - `shieldAc` (`shield` only: the one M1 kind);
   - `critDowngradeCapPerFight`, `reactionAcBonusesPerAttack`, `gearRollModeEffectsPerAttack`;
   - `sharedVerbAllowlist`, `validation.verbDefencePermille`.

   Strict JSON refuses the rest until their step:
   - `piercing`, `armourReductionCap`, `pittedCap`, `pittedRepairDifficulty` (M2 / Later);
   - `acEnvelope` (M1-22, with rule 15);
   - `validation.controlValue` (Shoulder, M2).

   `RulesContext.Armour` exposes the record, defaulting to `ArmourTuning.Default`, as `Inventory` is exposed. Nothing reads it until 17b.
5. **The allowlist keeps its three elements; only the family ids are rewritten.** AR 16.2's `["armour.chain_shirt", "armour.chain_mail", "averb.ringed"]` (AR:1470) becomes `["family.chain_shirt", "family.chain_mail", "averb.ringed"]`, since `armour.*` ids do not exist. The loader checks the entry's shape (exactly three content ids: [0] and [1] start `family.` and differ, [2] starts `averb.`; refused at `$.sharedVerbAllowlist[i][k]`) and, in Resolve, that its verb names an armour verb. The family ids are not resolved, so a stale `family.` id loads. Its two family ids are checked by rule 1: a stale id cannot hide, because chain shirt and chain mail would then fail rule 1.
6. **Family fields** (the M1-16a carry).
   - `ArmourFamilyFacts {Category, StrengthClass, Verb}` sits on armour families. `ShieldFamilyFacts {StrengthClass}` sits on shield families.
   - `ArmourStrengthClass {None, Heavy, HeavyPlus}` is a new enum: `WeaponStrengthClass` has no `HeavyPlus` (`src/Core/Items/WeaponsTuning.cs:18-28`).
   - `wave`, `tags` and the SRD flags reuse the top-level fields. `wave` and `strengthClass` are required (`none` is explicit). `armourCategory` is required on armour. `verb` is optional at load, so rule 1's failing fixture loads.
   - The only tag an armour or shield family may carry is `metal`.
   - **No `training` key, told plainly.** AR 16.1 lists `training` on the armour and shield families (AR:1429-1438). ITEMS 12.3 says "for armour and shields training also lives on the family" (`items-inventory-design.md:1337`). Here it does live on the family: armour training *is* `armourCategory`, compared against the unit's ordinal (AR 7.2, AR:623-627), and shield training is the `shield` category. A stored `training` would only repeat them. The roadmap's "Armour family `training`…" (RM:1824-1826) copies AR 16.1's illustrative list. If M2 needs a family-specific training, an optional key can be added then.
   - **`defaultMonsterProfile` is not built**, as for weapons (RMR:864). AR 16.1's `defaultMonsterProfile{effects:[averb.*], passive}` (AR:1429-1432) is read only by monster records, so it is carried to M1-22, and the strict family DTO refuses it until then.
7. **Where `shield{}` sits, told plainly** (Critic S9). AR 16.1 puts `shield{}` on the shield **family** (AR:1437-1438). ITEMS 12.3 lists it among the **item** sub-records (`items-inventory-design.md:1354`). The split chosen:
   - `kind` and `bash` go on the item, so a later sibling under the `shield` family cap can differ by kind. Told plainly: a notable inherits its base's sub-record (RMR:1014), so the Reliquary (M2; "built on `item.shield`", AR:881) needs its own base item under `family.shield` or an override rule; M2 decides. The tower shield (Later) is its own family, since `strengthClass` sits on the family.
   - `strengthClass` goes on the family (AR 16.1; ITEMS 12.3 AR-36).
   - `grants` (the tower shield, Later) and `focus` (the Reliquary, M2) are refused by strict JSON.
   - `bash.riderFlag` is refused unless false (W-9).

   A spec note records this split on AR 16.1 (Task 7).
8. **The M1 shield kind is `Shield` only.** `ShieldKind {Shield}`. The reader refuses `buckler` and `reliquary` ("arrives in M2") and `tower` ("arrives Later") at `shield.kind`. A `shield`-kind item requires `bash` (AR 10.2).
9. **An item's sub-record must equal its family's** (AR 16.1, "must equal", AR:1433-1436). This is a load refusal in `ItemsKind.Resolve`, at `armour.armourCategory` or `armour.verb`. The verb half applies only when the family has a verb: a family with none is rule 1's check, so its failing fixture loads (the W 21.1 precedent, `W211Checks.cs:166-175`).
10. **Ids, told plainly.**
    - Families: `family.leather`, `family.hide`, `family.chain_shirt`, `family.chain_mail`, `family.shield`.
    - Items: `item.armour.leather`, `item.armour.hide`, `item.armour.chain_shirt`, `item.armour.chain_mail`, `item.shield.shield`.
    - Armour verbs: `averb.supple`, `averb.sure_footed`, `averb.ringed`.
    - Four specs name the shield item `item.shield` (AR:164, :881, :1823; `2026-11-23-starting-kits-design.md:486`). The code's convention is `item.<category>.<name>` (`content/items/items.json:3-4`), so the shield is `item.shield.shield`.
11. **Display names are AR 13.1's families in NP N3 Title Case** ("Title Case for names and keywords", `2026-11-24-naming-pass-design.md:281`), as the weapon items are ("Light Crossbow", `en.json:111`, from name_list's "Light crossbow"): "Leather", "Hide Armour", "Chain Shirt", "Chain Mail" and "Shield".
    - Hide shows the word "Armour" (AR:1150; NP-13), because "Hide" is the universal action (`content/strings/en.json:76`).
12. **Armour verb records** (AR 16.1, `{text, wave, oncePer, conditionsUsed[], effectKinds[], negates[], previewHint, isReaction:false, hook}`).
    - `text` lives in the strings (`<id>.name`, `<id>.text`), as for the weapon verbs.
    - `previewHint` is required (AR 8.1 rule 4). It takes the closed `ArmourVerbPreviewHint {RollMode, Prevention}`: Supple and Sure-Footed are `rollMode`, Ringed is `prevention`.
    - `hook` is required on a build-wave averb and refused on a later one. Its id must be in the closed `ArmourVerbHooks` table (`hook.averb.ringed`, `hook.averb.supple`, `hook.averb.sure_footed`). No engine code binds these hooks until 17f and 17g.
    - The strict DTO refuses `isReaction` (rule 1: never a reaction), `srd`, `srdSource` and `adapted` (AR 15: every armour verb is original).
13. **Three effect kinds join the shared closed list** (`EffectKind`, `VerbDefinition.cs:117-160`), appended last: `IncomingDisadvantage` (Supple; Sure-Footed's Shove half), `SaveAdvantage` (Sure-Footed's Prone half) and `PreventCondition` (Ringed). `CanonicalWriter.Enum` writes names, so existing bytes do not move. No weapon verb or property declares them. **Owner FYI:** the closed W 20.1 list grew once before, by client ruling 3 (`2026-12-09-open-questions-rulings-design.md:76-86`; W 20.1 at `weapons-design.md:2098-2106`). AR 8.1 rule 8 (the copy rule extends to `averb.*`, AR:739) is owned by 17d: `content.W211.PropertyCopy` (`W211Checks.cs:544-548`) reads the weapon verbs, not the armour verbs, so 17d extends it (or adds an AR171 twin) to compare an armour item's always-on properties against its averb's `effectKinds`, and decides how Forewarned and Ghost Step declare against Supple's `incomingDisadvantage`.
14. **`negates[]` is loaded as distinct free strings, carrying the tags the spec names:** Sure-Footed `["prone", "shove"]` (AR 8.1 rule 10, AR:741-750); Supple `["opportunityAttackZones"]` (AR 12.3, AR:1076: "Supple would negate 'opportunity-attack zones'"); Ringed `[]`. The spelling is provisional until M1-22 fixes the tag vocabulary and rule 5's check.
15. **The validation prices are the three M1 rows of AR 16.2:** Supple 20, Sure-Footed 15, Ringed 10. The loader refuses a price key that names no armour verb, as `WeaponsKind.Resolve` does for rates (`WeaponsTuning.cs:263-281`).
16. **Unarmoured and natural are not records.** Unarmoured means no item in the armour slot. Natural armour is a monster input (17b seam; M1-22 data). `name_list.json` lists both as system terms (:4677, :4686).
17. **No M2 armour stubs.** Rule 1 is about shared verbs, not about counting families as W 21.1 rule 14 is, so it runs over the shipped families (all M1). M2 families and their verbs arrive in M2. This is unlike 16a's ruling 3.
18. **AR 17.1 ownership** (Critic B2; the table is in Task 6): every rule 1–19 has a row.
    - **Checks** for rules 1, 2, 12, 13 and 18: `content.AR171.OneVerb`, `.VerbWave`, `.VerbPrice`, `.VerbName` and `.SrdAdapted`, the last beside `content.W211.SrdSource`.
    - **Rule 10's AC half is a refusal, not a new check.** No record kind can write AC: the strict `PropertyDto` (`src/Core/Items/PropertyDefinition.cs:296`, pinned by `PropertyRecordTests.A_numeric_bonus_key_is_refused`, :213-221), the family, item and averb DTOs. Raise's charged +2 is code read by id in 17f.
    - **Rule 13** is built for its M1 sources: conditions, universal actions, weapon verbs and properties. Its later sources are named deferrals.
    - **Rule 18's second half** needs an armour adapted-family list (Critic S14), as `W211Checks.SrdAdaptedVerbs` is for verbs.
    - **Rules deferred inside M1-17** (11 to 17d; rule 14's property half to 17d and the live PRs) keep Done-when box 2 open until 17g.
19. **The SRD sources** follow 16a: "SRD 5.2.1, Armor table (p. 92): <SRD row name>", with an adapted record's reason after "; adapted: ". The shield is `srd` but not `adapted`: its +2 and its trained-only rule match the SRD. The bash is original (W 19).
20. **The fixtures point at content.** `ItemFixtures.Shield` = `"item.shield.shield"`, `ItemFixtures.ChainMail` = `"item.armour.chain_mail"`, and their `Gear` rows are deleted (`tests/Core.Tests/ItemFixtures.cs:24-25`, :39-40). Every test context that uses them is built on the repository content, so the records resolve.
21. **Next step after merge: M1-17b** (AC query and Pry).

**FYIs for the owner** (Task 7 copies them into the README):
- The armour verbs, the armour tuning and the five records are inert until 17b, the first reader.
- The property records and notables land in 17d, each inert until the PR named in the live map (call 2).
- Answer 34's 17d grows to the armour property records; Fitted and Muffled go live in 17d, one PR after 17c builds Strained and Clatter. 17c's plan settles this: either 17c ships those two records, or their exemptions wait for 17d (live map).
- Three effect kinds join the closed list (call 13).
- There is no stored `training` key, and `shield{}` is split between item and family; both are told plainly (calls 6 and 7).
- Box 2 ("AR 17.1 content rules pass on M1 data") cannot tick in 17a. Rule 11 and rule 14's property half are owned by 17d, and box 2 ticks in 17g.

## Corrections to the research

**Critic items folded in:**
- **B2:** every AR 17.1 rule has an owner (call 18), and the table test fails on a missing rule number (Task 6).
- **S1:** the values question is dropped; the values are AR 6.2's client-agreed numbers (Global Constraints).
- **S2:** the SRD check is done by the lead (`m117/srd-check.md`), so synthesis Q1 is gone and Task 0 records it.
- **S7:** `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_one` (`tests/Core.Tests/RunConfigTests.cs:195-199`) is renamed to `..._twenty_two` (Task 1).
- **S9:** where `shield{}` sits, told plainly (call 7); and there is no training key (call 6).
- **S14:**
  - `dexMode` includes `unarmoured: full` (call 4);
  - the allowlist keeps 3 elements (call 5);
  - the display name shows "Armour" for Hide (call 11);
  - the `item.shield.shield` id is told plainly (call 10);
  - the adapted-family check is `content.AR171.SrdAdapted` (call 18);
  - `stream-handles` runs beside `content-hashes` (Global Constraints).
- **Answered since the synthesis:** Q3 by answer 35 (call 2) and Q5 by answer 36 (17e). **Still open:** Q4 (is Forestroke inside the AR-40 roll-mode cap; recommend outside), asked at the start of 17f; Q6 (the shield bash's place in the OA weapon order; recommend after the improvised blow and before the unarmed strike), asked at the start of 17d. Task 7 copies both into the README notes and the carry map.

**Corrections found while planning:**
- Synthesis Task 4 re-pointed the fixtures before the content existed (its Task 5). Here Task 4 gives the two `Gear` rows interim sub-records, and Task 5 re-points them once the content is in.
- `WeaponContentTests.The_weapon_and_focus_families_are_exactly_the_W_17_catalogue` counts every M1 family (`WeaponContentTests.cs:198`, `Assert.Equal(15, …Count(f => f.Wave == Wave.M1))`). The five M1 armour and shield families break it, so Task 5 filters it to weapon and focus families.
- `ItemContentTests.Item_rule_refusals` reads the shield from `ItemFixtures.All` (`ItemContentTests.cs:141`). Task 4 reads it, and the mail its new row needs, from `ItemFixtures.Rules().FindItem(...)`, which finds the interim fixture in Task 4 and the content record after Task 5.
- Rule 10's AC half is already a refusal (call 18). The critic's proposed `content.AR171.NoAlwaysOnAc` check would find nothing to check.
- Rule 13 is buildable now as a check over the M1 strings, not only as a deferral (call 18).
- AR-45 asks the credits to cover the armour table (AR:1859). `CREDITS.md` names only the weapon table today, so Task 0 adds the armour table.
- "Hide armour" is at AR:1150 (the critic cited :1147).
- The non-weapon refusal is at `ItemsKind.cs:397-406`, and `ContentKinds.All` at `ContentKind.cs:50-68`.

---

### Task 0: The SRD 5.2.1 check in the armour design, and the credits

**Files:**
- Modify:
  - `docs/superpowers/specs/2026-11-17-armour-design.md` (header :36-41; AR 15 :1403-1421; new 15.1 after :1421);
  - `CREDITS.md`.
- Test: `tests/Core.Tests/CreditsTests.cs`.

**Interfaces:**
- Consumes: `m117/srd-check.md`. Its verdicts are restated below, so the task does not depend on that file.
- Produces: the AR 15.1 table, which Task 5's `srdSource` strings and Task 6's `AR171Checks.SrdArmourFamilies` and `AdaptedArmourFamilies` follow.

- [ ] **Step 1: Write the failing test** `CreditsTests.The_credits_name_the_armour_table`: `CREDITS.md` contains "the armour table (the `srd` armour and shield families)". The two existing tests stay unedited, so "Wizards" still occurs once.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter CreditsTests`. Expected: FAIL (no such text).
- [ ] **Step 3: Amend `CREDITS.md`'s sentence** to: "The weapon masteries (the `srd` verbs), the weapon table (the `srd` weapon families) and the armour table (the `srd` armour and shield families) are adapted from SRD 5.2.1."
- [ ] **Step 4: Amend AR.** Mark each change **(M1-17a, SRD check 2026-12-16)**.
  - **Header (:36-41):** append "**Done 2026-12-16 (M1-17a):** checked against the SRD 5.2.1 PDF (Armor table and Armor Training, p. 92). The record is 15.1; no divergence needed an owner ruling."
  - **AR 15's adapted bullet** gains: "hard training (cannot wear, greyed `Untrained`) for the SRD's untrained penalties (Disadvantage on Strength and Dexterity D20 Tests, no spellcasting) (7.2)".
  - **AR 15's credits bullet:** "SRD 5.2" becomes "SRD 5.2.1". Append "(the SRD 5.1 half: none, D-27; `CREDITS.md` names the armour table, M1-17a)".
  - **New 15.1 "SRD 5.2.1 check (2026-12-16)"**, in W 19.1's style (`docs/superpowers/specs/2026-11-17-weapons-design.md:1999-2030`). Its table has the columns `Family | SRD 5.2.1 | Verdict`:
    - Leather | Leather Armor: Light, 11 + Dex | Adapted: 12 + Dex, banded (6.2)
    - Hide | Hide Armor: Medium, 12 + Dex (max 2) | Adapted: 13/14/15 + Dex (max +2), banded; shown "Hide Armour"
    - Chain shirt | Chain Shirt: Medium, 13 + Dex (max 2) | Adapted: 13/14/15 + Dex (max +2), banded
    - Chain mail | Chain Mail: Heavy, 16; Str 13; Stealth Disadvantage | Adapted: 16/17/18, banded; Str 13 as a soft +1 (7.1); Clatter for the Stealth Disadvantage and Weighty (speed −1 always) for the Strength speed reduction (7.3)
    - Shield | Shield: +2; Utilize to don or doff | Match: +2, trained only; the bash is original (W 19)

    Under the table, three notes:
    - "Training is adapted for every category (7.2, AR 15). Stiff (7.3) on medium and heavy armour is an original cost, not an adaptation. Don and doff through the weapon sets is an inventory rule, not a record field, so the shield is not `adapted`."
    - "The magic-item mechanisms are present in SRD 5.2.1: Mithral Armor and Adamantine Armor (any medium or heavy except hide), Arrow-Catching Shield and the Rust Monster. The PR that ships the Fitted and Adamant records (M1-17d) cites Mithral and Adamantine and extends `CREDITS.md` to the adapted magic-item mechanisms (AR-45). Shelter (Arrow-Catching Shield) and Pitted (Rust Monster) cite theirs in M2 and Later."
    - "Every armour verb is original."
- [ ] **Step 5: Run** `dotnet test Dungeon.sln --filter CreditsTests`. Expected: PASS.
- [ ] **Step 6: Commit** `M1-17a: the SRD 5.2.1 check in the armour design, and the credits` (`git add CREDITS.md tests/Core.Tests/CreditsTests.cs docs/superpowers/specs/2026-11-17-armour-design.md`).

### Task 1: Armour verb records, the three effect kinds, rules 22

**Files:**
- Create: `src/Core/Items/ArmourVerbDefinition.cs` (the record, `ArmourVerbOncePer`, `ArmourVerbPreviewHint`, `ArmourVerbHooks`, `ArmourVerbsKind`), `content/items/averbs.json`.
- Modify:
  - `src/Core/Items/VerbDefinition.cs` (`EffectKind`, three members appended, with doc lines; `VerbsKind.ConditionIds` :459 and `EffectKinds` :475 become `internal` for reuse);
  - `src/Core/Content/ContentKind.cs` (`ContentKinds.All`);
  - `content/strings/en.json` (six entries after the `ability.act.*` entries: `<id>.name` with field `name` and `<id>.text` with field `line`);
  - `src/Core/Run/Versions.cs` (:20, :33);
  - `src/Core/Content/ContentHashes.g.cs` (regenerate).
- Test: `tests/Core.Tests/ArmourVerbRecordTests.cs` (new), `tests/Core.Tests/VerbRecordTests.cs`, `tests/Core.Tests/RunConfigTests.cs`.

**Interfaces:**
- Produces:
  - `public sealed record ArmourVerbDefinition(string File, string Id, Wave Wave, ArmourVerbOncePer OncePer, ImmutableArray<string> ConditionsUsed, ImmutableArray<EffectKind> EffectKinds, ImmutableArray<string> Negates, ArmourVerbPreviewHint PreviewHint, string? Hook) : ContentRecord`. Its canonical record has 8 fields, `BeginRecord(8)`: 0 Id, 1 Wave, 2 OncePer, 3 ConditionsUsed (list of strings), 4 EffectKinds (list of enums), 5 Negates (list of strings), 6 PreviewHint, 7 Hook (`OptionalString`); `File` is not written, as in `VerbDefinition` (`VerbDefinition.cs:237-238`).
  - `public enum ArmourVerbOncePer { None, Turn, Round, Fight }`;
  - `public enum ArmourVerbPreviewHint { RollMode, Prevention }`;
  - `internal static class ArmourVerbHooks { ImmutableArray<string> Known }`, ordinal;
  - `ArmourVerbsKind` (`File = "items/averbs.json"`, `ArrayName = "averbs"`, `IdsAreContentIds = true`);
  - `EffectKind.IncomingDisadvantage`, `.SaveAdvantage`, `.PreventCondition`.

**The records** (`content/items/averbs.json`, all wave `M1`):

| id | oncePer | conditionsUsed | effectKinds | negates | previewHint | hook |
|---|---|---|---|---|---|---|
| `averb.ringed` | `fight` | `cond.bleeding` | `preventCondition` | — | `prevention` | `hook.averb.ringed` |
| `averb.supple` | `none` | — | `incomingDisadvantage` | `opportunityAttackZones` | `rollMode` | `hook.averb.supple` |
| `averb.sure_footed` | `none` | `cond.prone` | `incomingDisadvantage`, `saveAdvantage` | `prone`, `shove` | `rollMode` | `hook.averb.sure_footed` |

**Strings:**
- the names are "Ringed", "Supple" and "Sure-Footed" (`name_list.json:4488`, :4515, :4524);
- the texts are AR 13.1's "Verb (canonical text)" cells, copied verbatim (AR:1147, :1150, :1151), with only the first letter capitalised, as the weapon verb lines are (`en.json:214` against W:659):
  - `averb.supple.text`: "Opportunity attacks against you have disadvantage."
  - `averb.sure_footed.text`: "Shove attempts against you have disadvantage, and you have advantage on saves against falling Prone."
  - `averb.ringed.text`: "The first time each fight that Bleeding would land on you, it does not."

- [ ] **Step 1: Write the failing tests** (`ArmourVerbRecordTests`):
  - `The_three_M1_armour_verbs_load_with_their_fields`: each row of the table above, from `ItemFixtures.Repository()`.
  - `Armour_verb_refusals` (theory: from, to, field at `$.averbs[i].<key>`; each first asserts that `from` is present):
    - id `supple` → `id`;
    - `oncePer` "week" → `oncePer`;
    - `previewHint` removed → `previewHint`;
    - `previewHint` "landingSquare" → `previewHint`;
    - `hook` removed on an M1 averb → `hook`;
    - `hook` "hook.verb.push" → `hook`;
    - wave `M2` with a hook → `hook`;
    - `"isReaction": false` added → `isReaction`;
    - `"srd": true` added → `srd`;
    - `"text": "x"` added → `text`;
    - `conditionsUsed` repeated → `conditionsUsed[1]`;
    - `negates` repeated → `negates[1]`;
    - `effectKinds` ["reach"] → `effectKinds[0]`.
  - `A_missing_name_or_text_string_is_refused` (two cases, as `VerbsKind.Resolve` refuses them).
  - `Each_field_is_in_the_canonical_bytes` (theory over the 7 fields after `Id`: wave, oncePer, conditionsUsed, effectKinds, negates, previewHint, hook).
  - `The_kind_is_registered_in_ordinal_order`: content ids, not read by generation, ordinal place in `ContentKinds.All`.
  - `VerbRecordTests.A_weapon_verb_refuses_oncePer_fight`: `verb.cleave`'s `"oncePer": "turn"` → `"fight"` is refused at `$.verbs[i].oncePer`. **pin: passes at HEAD**; its positive control is `The_three_M1_armour_verbs_load_with_their_fields` (Ringed's `fight`).
  - `RunConfigTests`: rename to `Gen_version_is_one_and_rules_version_is_twenty_two`, with `Assert.Equal(22, RulesVersion.Current)`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter "FullyQualifiedName~ArmourVerbRecordTests|FullyQualifiedName~VerbRecordTests|FullyQualifiedName~RunConfigTests"`. Expected: FAIL (types missing).
- [ ] **Step 3: Implement** the record, the kind, the strings, the effect kinds and the version line.
  - The reader follows `VerbsKind` (`VerbDefinition.cs:273-…`). Use `ItemsKind.PrefixedId(…, "averb.")`. `oncePer` defaults to `none`, and the arrays default to empty. Wave parses as `Waves.TryParse`.
  - The hook refusals follow `VerbsKind.Hook` (`:407-433`), against `ArmourVerbHooks.Known`.
  - `conditionsUsed` is not resolved at load, so rule 2's failing fixture loads (Task 6).
  - `conditionsUsed`, `negates` and `effectKinds` refuse a repeat at the later index with a nested loop and `string.Equals(..., StringComparison.Ordinal)` (or enum equality), as `ItemsKind.Tags` does (`ItemsKind.cs:614-631`). This is new code: `VerbsKind.ConditionIds` does not refuse repeats. No `HashSet`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass except `ContentHashTests`. Regenerate with `content-hashes` and `stream-handles`, then re-run: all pass.
- [ ] **Step 5: Commit** `M1-17a: armour verb records (AR 16.1), three effect kinds, rules 22`.

### Task 2: The `armour.json` tuning

**Files:**
- Create: `src/Core/Items/ArmourTuning.cs` (`ArmourTuning`, `SharedVerbPair`, `DexMode`, `ArmourKind`), `src/Core/Items/ArmourDefinition.cs` (the three enums; Tasks 3 and 4 add records), `content/items/armour.json`.
- Modify: `src/Core/Content/ContentKind.cs`; `src/Core/Effects/RulesContext.cs` (the `Armour` property in the constructor :62-96, the copy constructor :101-120, `Empty` :126-141 and `Create` :199-217, as `Inventory` is); `src/Core/Content/ContentHashes.g.cs`.
- Test: `tests/Core.Tests/ArmourTuningTests.cs` (new).

**Interfaces:**
- Consumes: Task 1's `ArmourVerbDefinition`. It also consumes `ArmourCategory`, `ArmourStrengthClass` and `ShieldKind`, which are declared here in `src/Core/Items/ArmourDefinition.cs`; Tasks 3 and 4 add the records beside them.
- Produces:
  - `public enum ArmourCategory { Light, Medium, Heavy }`, `public enum ArmourStrengthClass { None, Heavy, HeavyPlus }`, `public enum ShieldKind { Shield }`, `public enum DexMode { Full, Capped, None }`;
  - `public sealed record SharedVerbPair(string FamilyA, string FamilyB, string Verb) : ICanonical`;
  - `public sealed record ArmourTuning(string File, int UnarmouredBase, ImmutableArray<int> LightValues, ImmutableArray<int> MediumValues, ImmutableArray<int> HeavyValues, DexMode UnarmouredDex, DexMode LightDex, DexMode MediumDex, DexMode HeavyDex, int MediumDexCap, int StrengthHeavy, int StrengthHeavyPlus, int HeavySpeedPenalty, int StrainedSpeedPenalty, int HeavyStealthPenalty, ImmutableArray<ArmourCategory> StiffCategories, int ShieldAcShield, int CritDowngradeCapPerFight, int ReactionAcBonusesPerAttack, int GearRollModeEffectsPerAttack, ImmutableArray<SharedVerbPair> SharedVerbAllowlist, ImmutableArray<VerbRate> VerbDefencePermille) : ContentRecord(File, RecordId)`.
    - Its canonical record has 22 fields: 0 is the record id `armour`, as `WeaponsTuning` writes `Id` first (`WeaponsTuning.cs:167-168`), then the 21 fields in parameter order.
    - `RecordId = "armour"`.
    - `Default` holds call 4's values.
    - `VerbDefencePermille` reuses `VerbRate` (`WeaponsTuning.cs:44`), ordinal by verb.
  - Queries, all pure: `int Value(ArmourCategory category, int level)` (the band by `Bands.Of`, throwing outside 0..12 as `ExploitDiceAt` does); `DexMode DexModeOf(ArmourCategory? category)` (null is unarmoured); `int? Threshold(ArmourStrengthClass strengthClass)`; `int ShieldAc(ShieldKind kind)`.
  - `ArmourKind` (`File = "items/armour.json"`, `ArrayName = "armour"`, `IdsAreContentIds = false`).
  - `public ArmourTuning Armour { get; }` on `RulesContext`.

**The file** (`content/items/armour.json`), the AR 16.2 subset of call 4: `unarmouredBase` 10; `valueByCategory` `{light: [12,12,12], medium: [13,14,15], heavy: [16,17,18]}`; `dexMode` `{unarmoured: full, light: full, medium: capped, heavy: none}`; `mediumDexCap` 2; `strengthByClass` `{none: null, heavy: 1, heavyPlus: 2}`; `heavySpeedPenalty` 1; `strainedSpeedPenalty` 2; `heavyStealthPenalty` 5; `stiffCategories` `[medium, heavy]`; `shieldAc` `{shield: 2}`; `critDowngradeCapPerFight` 2; `reactionAcBonusesPerAttack` 1; `gearRollModeEffectsPerAttack` 1; `sharedVerbAllowlist` `[["family.chain_shirt", "family.chain_mail", "averb.ringed"]]`; `validation.verbDefencePermille` `{averb.supple: 20, averb.sure_footed: 15, averb.ringed: 10}`.

- [ ] **Step 1: Write the failing tests** (`ArmourTuningTests`):
  - `The_repository_armour_file_loads_with_the_AR_16_2_values`: every field as above; the loaded record's canonical bytes equal `ArmourTuning.Default`'s.
  - `Armour_file_refusals` (theory: from, to, field; the `WeaponsTuningTests.Weapons_file_refusals` shape):
    - a missing `unarmouredBase` → `$.unarmouredBase`;
    - an extra `piercing` → `$.piercing`;
    - medium `[13,14]` → `$.valueByCategory.medium`;
    - no `heavy` row → `$.valueByCategory.heavy`;
    - a value of 0 → `$.valueByCategory.light`;
    - `dexMode.medium` "half" → `$.dexMode.medium`;
    - no `dexMode.unarmoured` → `$.dexMode.unarmoured`;
    - `mediumDexCap` −1 → `$.mediumDexCap`;
    - `strengthByClass.none` 0 → `$.strengthByClass.none`;
    - `heavyPlus` null → `$.strengthByClass.heavyPlus`;
    - a negative penalty → `$.heavySpeedPenalty`;
    - `stiffCategories` `[medium, medium]` → `$.stiffCategories[1]`;
    - `shieldAc` with `buckler` → `$.shieldAc.buckler`;
    - an allowlist entry of two ids → `$.sharedVerbAllowlist[0]`;
    - `armour.chain_shirt` → `$.sharedVerbAllowlist[0][0]`;
    - `averb.weave` as the entry's verb → `$.sharedVerbAllowlist[0][2]` (Resolve);
    - a price of 1001 → `$.validation.verbDefencePermille.averb.supple`;
    - a price key `averb.weave` → `$.validation.verbDefencePermille.averb.weave` (Resolve).
  - `Value_by_category_and_level` (theory): light 0→12, 9→12; medium 4→13, 5→14, 12→15; heavy 0→16, 8→17, 9→18; level 13 throws.
  - `Dex_mode_threshold_and_shield_ac`: unarmoured and light `Full`, medium `Capped`, heavy `None`; `Threshold(None)` null, `Heavy` 1, `HeavyPlus` 2; `ShieldAc(Shield)` 2.
  - `Every_field_is_in_the_canonical_bytes` (theory over the 21 fields after `Id`).
  - `Without_an_armour_file_the_default_applies`: `RulesContext.Empty.Armour` and a context with `items/armour.json` removed both equal `Default`.
  - `The_kind_is_registered_in_ordinal_order` (as `WeaponsTuningTests.cs:268-280`).
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter ArmourTuningTests`. Expected: FAIL.
- [ ] **Step 3: Implement** the kind and the record, mirroring `WeaponsKind`: one object; every key required; keyed objects read in file order, so a `"none": null` is told apart from a missing `none`; errors at the raw key. `ArmourKind.Resolve` returns early when the set has no `ArmourTuning` or `!set.IsKindFile(ArmourVerbsKind.File)`, as `WeaponsKind.Resolve` does (`WeaponsTuning.cs:267-272`); otherwise it refuses an allowlist verb naming no `ArmourVerbDefinition` (at `$.sharedVerbAllowlist[k][2]`), then a price key naming none. The two Resolve refusal rows load the edited repository, not the tuning kind alone. Wire `RulesContext.Armour`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`, then regenerate the hashes as in Task 1. Expected: all pass.
- [ ] **Step 5: Commit** `M1-17a: the armour.json tuning (AR 16.2)`.

### Task 3: Armour and shield family fields

**Files:**
- Modify:
  - `src/Core/Items/ArmourDefinition.cs` (the two family records);
  - `src/Core/Items/ItemDefinition.cs` (`FamilyDefinition` :104-148: two trailing fields, `BeginRecord(15)`, doc);
  - `src/Core/Items/ItemsKind.cs` (`FamiliesKind`: doc :11-24, `Read` :50-73, `Resolve` :76-87, `Plain` :90-115, `WeaponOrFocus` :117-165, the DTO :224-239);
  - `src/Core/Content/ContentHashes.g.cs`.
- Test: `tests/Core.Tests/FamilyRecordTests.cs`.

**Interfaces:**
- Consumes: Task 2's enums; Task 1's `ArmourVerbDefinition`.
- Produces:
  - `public sealed record ArmourFamilyFacts(ArmourCategory Category, ArmourStrengthClass StrengthClass, string? Verb) : ICanonical` (3 fields);
  - `public sealed record ShieldFamilyFacts(ArmourStrengthClass StrengthClass) : ICanonical` (1 field);
  - `FamilyDefinition(…, bool Adapted = false, ArmourFamilyFacts? Armour = null, ShieldFamilyFacts? Shield = null)`, with fields 13 and 14 as `OptionalRecord`.

**The reader** (call 6):
- `Read` sends `Armour` and `Shield` to a new `ArmourOrShield` branch.
- That branch requires `wave` and `strengthClass` (parsed as `ArmourStrengthClass`, lower-camel `none|heavy|heavyPlus`), and `armourCategory` on armour.
- It accepts `verb` on armour, as a content id, and `tags` of `metal` only.
- It reads `srd`, `srdSource` and `adapted`.
- It refuses `training`, `improvised`, `focus`, `defaultMonsterProfile` (M1-22, call 6), a `verb` on a shield, and an `armourCategory` on a shield.
- `Plain` and `WeaponOrFocus` also refuse `armourCategory`. `Plain`'s message becomes "`{key}` belongs to a weapon, focus, armour or shield family, not a `{category}` family."
- `Resolve` refuses an armour family's `verb` that names no `ArmourVerbDefinition` ("names no armour verb"). The existing weapon check is unchanged, so an `averb.*` on a weapon family is still "names no verb".

- [ ] **Step 1: Write the failing tests** (`FamilyRecordTests`; the fixture gains a leather row and a shield row in Task 5's shapes, appended after the orb as `[4]` and `[5]` so the existing row indices hold; `Load` is unchanged: it already keeps the repository's `items/averbs.json` and `items/armour.json`, `FamilyRecordTests.cs:227-233`):
  - `An_armour_family_loads_with_category_strength_class_and_an_armour_verb`: leather → `Armour == new(Light, None, "averb.supple")`, `Shield` null, `Training` null, `StrengthClass` null.
  - `A_shield_family_loads_with_its_strength_class_only`: `Shield == new(None)`, `Armour` null.
  - `An_armour_family_without_a_verb_loads` (rule 1 is a check).
  - `Armour_and_shield_family_refusals` (theory: record, from, to, field):
    - armour without `armourCategory` → `.armourCategory`;
    - `armourCategory` "robes" → `.armourCategory`;
    - armour without `wave` → `.wave`;
    - armour without `strengthClass` → `.strengthClass`;
    - armour `strengthClass` "longbow" → `.strengthClass`;
    - armour with `training` → `.training`;
    - armour with `improvised` → `.improvised`;
    - armour with `focus` → `.focus`;
    - armour with `defaultMonsterProfile` → `.defaultMonsterProfile`;
    - armour tag "blade" → `.tags[0]`;
    - armour `"armourValue": 12` → `.armourValue` (rule 3);
    - armour `"strengthThreshold": 1` → `.strengthThreshold` (rule 3);
    - armour verb `verb.push` → `.verb` (Resolve);
    - shield with `armourCategory` → `.armourCategory`;
    - shield with `verb` → `.verb`;
    - shield with `training` → `.training`;
    - the pike with `armourCategory` → `.armourCategory` (**pin: passes at HEAD**: strict JSON refuses the unknown key; after Task 3, `WeaponOrFocus` refuses it by name; positive control `A_weapon_family_loads_with_its_W_20_1_fields`);
    - the pike with `strengthClass` "heavyPlus" → `.strengthClass` (**pin: passes at HEAD**; positive control `A_weapon_family_loads_with_its_W_20_1_fields`);
    - the pike with verb `averb.supple` → `.verb`;
    - the potion with `armourCategory` → `.armourCategory` (**pin: passes at HEAD**, as the pike row; positive control `The_potion_and_key_families_load_with_the_new_fields_absent`).
  - `Family_field_refusals` keeps its Potion rows (:172-173) unedited.
  - `Armour_and_shield_facts_are_in_the_canonical_bytes` (theory): each of the three armour fields, the shield field, and each facts record set to null, changes the bytes.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter FamilyRecordTests`. Expected: FAIL.
- [ ] **Step 3: Implement** the records, the branch, the refusals and `Resolve`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`, then regenerate the hashes (every family's bytes change). Expected: all pass.
- [ ] **Step 5: Commit** `M1-17a: armour and shield family fields (AR 16.1)`.

**Checkpoint A** after Task 3: the whole suite and the client build.

### Task 4: The `armour{}` and `shield{}` item sub-records, and `ItemRules` rules 10 and 11

**Files:**
- Modify:
  - `src/Core/Items/ArmourDefinition.cs` (the three item records);
  - `src/Core/Items/ItemDefinition.cs` (`ItemDefinition` :150-194: two trailing fields, `BeginRecord(14)`);
  - `src/Core/Items/ItemsKind.cs` (`ItemsKind`: doc :254-282; `Read` :303-330; `Resolve` :333-384; the `Notables` message :405; the DTO :745-759 and new DTO classes);
  - `src/Core/Items/ItemRules.cs` (`Check` doc :16-26, `Problem` :65-157);
  - `tests/Core.Tests/ItemFixtures.cs` (the interim blocks on the two `Gear` rows);
  - `src/Core/Content/ContentHashes.g.cs`.
- Test: `tests/Core.Tests/ArmourItemTests.cs` (new; it reuses `PropertyFixtures.InsertOrdinal`, `PropertyFixtures.cs:98`, and needs `StringLine` (:84) made `internal`), `tests/Core.Tests/ItemContentTests.cs` (`Item_rule_refusals`, :137-171).

**Interfaces:**
- Consumes: Task 3's family facts.
- Produces:
  - `public sealed record ArmourItem(ArmourCategory Category, string Verb) : ICanonical` (2 fields);
  - `public sealed record ShieldBash(ImmutableArray<WeaponDice> Dice, DamageType DamageType, string Verb) : ICanonical` (3 fields; `riderFlag` is always false, so it is not stored);
  - `public sealed record ShieldItem(ShieldKind Kind, ShieldBash? Bash) : ICanonical` (2 fields);
  - `ItemDefinition(…, string? Base = null, ArmourItem? Armour = null, ShieldItem? Shield = null)`, with fields 12 and 13 as `OptionalRecord`.

**The rules:**
- **`ItemRules`, after rule 9:**
  - rule 10: `armour{}` is present exactly on armour, at field `armour`;
  - rule 11: `shield{}` is present exactly on a shield, at field `shield`.

  Their messages follow rule 6's (`ItemRules.cs:122-129`).
- **The reader.**
  - `armour {armourCategory, verb}`: both required.
  - `shield {kind, bash?}`:
    - `kind` is refused as "buckler or reliquary arrives in M2", "tower arrives Later", or else as unknown;
    - a `shield` kind without `bash` is refused at `shield.bash`;
    - `bash {dice, damageType, riderFlag?, verb}` reads its dice with `WeaponDice.Read`, as `ItemsKind.Weapon` does (one group, :641-656); `riderFlag: true` is refused at `shield.bash.riderFlag`.
  - Strict JSON refuses `grants`, `focus` and `strengthClass` in `shield{}`, and any value key in `armour{}` (rule 3).
- **`Resolve`**, after the family category check (:348-352), in this order:
  1. `armour.verb` names no armour verb;
  2. `armour.armourCategory` differs from the family's;
  3. `armour.verb` differs from the family's verb, when the family has one (a family with no verb is left to `content.AR171.OneVerb`, so rule 1's failing fixture loads; `W211Checks.cs:166` is the precedent);
  4. `shield.bash.verb` names no weapon verb.
- **The `Notables` message** (:405) becomes: "properties on a non-weapon item arrive with the shield and armour property records (M1-17d)." (call 2).

- [ ] **Step 1: Write the failing tests:**
  - `ArmourItemTests` builds its own fixture records, with ids that never ship, so it stays green unedited after Task 5 (a repeated id is refused by `ContentLoader.RejectDuplicateIds`, `ContentLoader.cs:84-100`). Each edit inserts in ordinal place with `PropertyFixtures.InsertOrdinal`, as `PropertyFixtures.Notable` does (:54-71):
    - in `items/families.json`: `family.test.leather` (armour, light, strengthClass none, verb `averb.supple`, wave M1) and `family.test.shield` (shield, strengthClass none, wave M1); no SRD keys;
    - in `items/items.json`: `item.armour.test_leather` (rarity mundane, size 2, slot armour, not beltable, `armour {light, averb.supple}`) and `item.shield.test_shield` (rarity mundane, size 2, slot offHand, not beltable, `shield {kind: shield, bash {dice: ["1d4"], damageType: bludgeoning, verb: verb.push}}`);
    - in `strings/en.json`: their two `<id>.name` entries, field `name` (`ItemsKind.cs:377-382` refuses an item without one).

    The ids avoid `item.test.shield`, the interim fixture's id until Task 5. Positive tests load with `ItemFixtures.RepositoryWith`; refusal rows load `ItemFixtures.EditedRepository(...)` through `ContentLoader.Load` and assert the `ContentLoadException`. It checks:
    - `An_armour_item_loads_with_its_block`: `Assert.Equal(new ArmourItem(ArmourCategory.Light, "averb.supple"), item.Armour)` (no array, so a whole-record compare is safe);
    - `A_shield_item_loads_with_kind_and_bash`: `Assert.Equal(ShieldKind.Shield, item.Shield!.Kind)`; `Assert.Equal([new WeaponDice(1, 4)], item.Shield.Bash!.Dice.ToArray())`; `Assert.Equal(DamageType.Bludgeoning, item.Shield.Bash.DamageType)`; `Assert.Equal("verb.push", item.Shield.Bash.Verb)`;
    - `An_item_of_a_family_without_a_verb_loads`: the test leather family's `verb` removed; the content loads and the item keeps `averb.supple` (Review Focus 6).
  - `ArmourItemTests.Item_sub_record_refusals` (theory: from, to, field, message fragment; "leather" and "the shield" mean the test records):
    - no `armour` → `armour`;
    - no `shield` → `shield`;
    - `armour` on the shield → `armour`;
    - `armourCategory` "heavy" on leather → `armour.armourCategory`;
    - `verb` `averb.ringed` on leather → `armour.verb`;
    - `verb` `averb.none` → `armour.verb`;
    - `"armourValue": 12` → `armour.armourValue`;
    - `"stealth": -5` → `armour.stealth`;
    - `kind` "buckler" → `shield.kind`, "M2";
    - `kind` "tower" → `shield.kind`, "Later";
    - `bash` removed → `shield.bash`;
    - `"riderFlag": true` → `shield.bash.riderFlag`;
    - dice `["1d5"]` → `shield.bash.dice[0]`;
    - bash `verb` `verb.none` → `shield.bash.verb`;
    - bash `verb` `averb.supple` → `shield.bash.verb`;
    - `"grants": {}` → `shield.grants`;
    - `"strengthClass": "none"` → `shield.strengthClass`.
  - `ArmourItemTests.Each_sub_record_field_is_in_the_canonical_bytes` (theory over `ArmourItem`'s 2 fields, `ShieldItem.Kind`, the bash's 3 fields, and each block set to null).
  - `ItemContentTests.Item_rule_refusals` reads `var shield = ItemFixtures.Rules().FindItem(ItemFixtures.Shield)!;` (replacing the `ItemFixtures.All.Single` at :141, with a comment naming the M1-17a re-point) and `var mail = ItemFixtures.Rules().FindItem(ItemFixtures.ChainMail)!;`, and adds `mail` to the `Assert.All` positive control. These find the interim fixtures now and the content records after Task 5, so Task 5 needs no edit here. It gains three rows: "armour without armour block" (`mail with { Armour = null }`) → `armour`; "shield without shield block" (`shield with { Shield = null }`) → `shield`; "shield block on a weapon" (the longsword `with { Shield = shield.Shield }`) → `shield`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter "FullyQualifiedName~ArmourItemTests|FullyQualifiedName~ItemContentTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** the records, the reader, `Resolve`, rules 10 and 11 and the message. Give the interim fixture blocks, so `RulesContext.SortedItems` (`RulesContext.cs:1421-1435`) still accepts the two `Gear` rows until Task 5:
  - `Gear(Shield, …) with { Shield = new ShieldItem(ShieldKind.Shield, new ShieldBash([new(1, 4)], DamageType.Bludgeoning, "verb.push")) }`;
  - `Gear(ChainMail, …) with { Armour = new ArmourItem(ArmourCategory.Heavy, "averb.ringed") }`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`, then regenerate the hashes (every item's bytes change). Expected: all pass. `ItemPropertiesTests.Properties_on_a_non_weapon_are_refused` passes unedited ("M1-17d" contains "M1-17").
- [ ] **Step 5: Commit** `M1-17a: armour{} and shield{} item sub-records, ItemRules rules 10 and 11`.

### Task 5: The five M1 records, their strings, and the fixture re-point

**Files:**
- Modify:
  - `content/items/families.json` and `content/items/items.json` (rows in id order);
  - `content/strings/en.json` (five entries `{"key": "<item id>.name", "text": "<call 11 name>", "field": "name"}`: the four `item.armour.*` before `item.key.floor.name` (:96), and `item.shield.shield.name` after `item.potion.healing.name` (:97));
  - `tests/Core.Tests/ItemFixtures.cs` (:24-25, :39-40, the class doc :12-15);
  - `tests/Core.Tests/WeaponContentTests.cs` (:198);
  - `src/Core/Content/ContentHashes.g.cs`.
- Test: `tests/Core.Tests/ArmourContentTests.cs` (new).

**Interfaces:**
- Consumes: Tasks 0–4.
- Produces: the content ids of call 10; `ItemFixtures.Shield = "item.shield.shield"` and `ItemFixtures.ChainMail = "item.armour.chain_mail"`.

**The families** (AR 13.1, 13.3, 15.1; all `wave: M1`, `srd: true`):

| id | category | armourCategory | strengthClass | verb | tags | adapted | srdSource |
|---|---|---|---|---|---|---|---|
| `family.chain_mail` | armour | heavy | heavy | `averb.ringed` | metal | yes | "SRD 5.2.1, Armor table (p. 92): Chain Mail; adapted: AC banded by level (AR 6.2), Strength 13 as a soft +1 (AR 7.1), Clatter for Stealth Disadvantage, Weighty speed −1 for the Strength speed reduction (AR 7.3)" |
| `family.chain_shirt` | armour | medium | none | `averb.ringed` | metal | yes | "SRD 5.2.1, Armor table (p. 92): Chain Shirt; adapted: AC banded by level (AR 6.2)" |
| `family.hide` | armour | medium | none | `averb.sure_footed` | — | yes | "SRD 5.2.1, Armor table (p. 92): Hide Armor; adapted: AC banded by level (AR 6.2)" |
| `family.leather` | armour | light | none | `averb.supple` | — | yes | "SRD 5.2.1, Armor table (p. 92): Leather Armor; adapted: AC banded by level (AR 6.2)" |
| `family.shield` | shield | — | none | — | — | no | "SRD 5.2.1, Armor table (p. 92): Shield" |

**The items:** one per family, `rarity: mundane`, `size: 2`, `beltable: false`, with no tags.
- The four armour items: `equip.slot: armour`, with `armour` equal to the family's.
- `item.shield.shield`: `equip.slot: offHand`, `shield {kind: shield, bash {dice: ["1d4"], damageType: bludgeoning, verb: verb.push}}` (AR 10.2).
- The names are call 11's.

- [ ] **Step 1: Write the failing tests** (`ArmourContentTests`, on the repository content):
  - `The_five_M1_families_carry_the_AR_13_1_facts` (theory over the family table).
  - `Each_family_has_one_mundane_item_whose_block_equals_the_familys`.
  - `Every_armour_and_shield_item_is_bulky_and_not_beltable`: size `bulkySize`, slot armour or off hand.
  - `The_shield_bashes_1d4_bludgeoning_with_Push` (field by field, per the test convention).
  - `The_display_names_follow_AR_13_1`: "Leather", "Hide Armour", "Chain Shirt", "Chain Mail" and "Shield"; no armour or shield item name equals `ability.act.hide.name`.
  - `The_srd_sources_cite_the_SRD_5_2_1_armour_table`: each starts "SRD 5.2.1, Armor table (p. 92): "; exactly the four armour families are `adapted`.
  - `The_fixture_shield_and_mail_are_the_content_records`:
    - `ItemFixtures.Shield == "item.shield.shield"`, and the same for `ChainMail`;
    - both are found by `ItemFixtures.Rules().FindItem`;
    - `ItemFixtures.All` holds no armour or shield.
  - `Worn_mail_and_a_held_shield_leave_armourClass_at_ten_plus_Dexterity` (Review Focus 1). Rules `ItemFixtures.Rules()`. State: one party unit `Fixtures.Hero` (`Fixtures.cs:10`) at (0, 0) with `Fixtures.Stats` and Dexterity 2, seeded with the existing helper `ItemFixtures.Seed(rules, s, (ItemFixtures.ChainMail, new ArmourSlot(Fixtures.Hero), 1), (ItemFixtures.Shield, new WeaponSetSlot(Fixtures.Hero, WeaponSetId.A, Hand.Off), 1))` (`ItemFixtures.cs:105-120`; `ItemLocation.cs:50`, :60). Assert `Effects.Number(rules, s, Fixtures.Hero, "armourClass") == 12`, and the same unit unseeded is also 12. **pin: passes at HEAD** (the interim fixtures hold the same ids, and nothing reads armour until 17b); its positive control is `The_fixture_shield_and_mail_are_the_content_records`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter ArmourContentTests`. Expected: FAIL.
- [ ] **Step 3: Add the rows and strings; re-point the fixtures** (call 20): set the two constants and delete the two `Gear` rows. Then re-pin, each with a comment naming the cause:
  - `WeaponContentTests.cs:198` counts `f.Wave == Wave.M1` over weapon and focus families only (still 15).

  (`ItemContentTests` was moved to `FindItem` in Task 4 and `ArmourItemTests` uses `*.test.*` ids, so neither is edited here.)
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`, then regenerate the hashes. Expected: all pass. Any other failure caused by the re-point is a finding: report it rather than editing an assert.
- [ ] **Step 5: Commit** `M1-17a: leather, hide, chain shirt, chain mail and the shield as records; fixtures re-pointed`.

**Checkpoint B** after Task 5: the whole suite, the client build, and `git diff main --stat -- src/Core/Stats src/Core/Abilities src/Core/Engine src/Core/Combat src/Core/State src/Core/Persistence src/Core/Conditions src/Core/Queries` is empty.

### Task 6: The AR 17.1 checks and the README table

**Files:**
- Create: `src/Core/Validation/Checks/AR171Checks.cs`.
- Modify:
  - `src/Core/Validation/StaticChecks.cs:10-44` (5 checks, appended);
  - `content/registry/checks.json` (5 rows in the `content.W211.OneVerb` shape, :234-244, with `owner: armour`);
  - `content/registry/checks.json` position is free: `RepositoryContentTests` compares id-sorted rows;
  - `docs/roadmap/README.md` (the new "### AR 17.1 on the M1 data" section, inserted after the M1-16e-4 notes and directly before "## All steps in order" (:2228); Task 7 places the M1-17a notes between the two);
  - `src/Core/Content/ContentHashes.g.cs`.
- Test: `tests/Core.Tests/AR171CheckTests.cs` (new).

**Interfaces:**
- Consumes: Tasks 1–5; `ItemFixtures.RepositoryWith` (`ItemFixtures.cs:66-71`).
- Produces:
  - `ArmourRecordCheck`: an `IStaticCheck` base in `WeaponRecordCheck`'s shape (`W211Checks.cs:18-36`). It reads `items/families.json` plus the files its subclass names, and reports at `$.families[i]`, `$.averbs[i]` or `$.items[i]`. `ValidationRunner` caches on the digest of `Reads`, so each check lists every file it reads: OneVerb `ArmourKind.File`; VerbWave `ArmourVerbsKind.File` and `conditions/conditions.json`; VerbPrice `ArmourVerbsKind.File` and `ArmourKind.File`; VerbName `ArmourVerbsKind.File` and `strings/en.json`; SrdAdapted nothing more.
  - Five checks:
    - `ArmourOneVerbCheck` (`content.AR171.OneVerb`);
    - `ArmourVerbWaveCheck` (`content.AR171.VerbWave`);
    - `ArmourVerbPriceCheck` (`content.AR171.VerbPrice`);
    - `ArmourVerbNameCheck` (`content.AR171.VerbName`);
    - `ArmourSrdCheck` (`content.AR171.SrdAdapted`).
  - `AR171Checks.SrdArmourFamilies` = `[family.chain_mail, family.chain_shirt, family.hide, family.leather, family.shield]` and `AR171Checks.AdaptedArmourFamilies` = the first four, both ordinal.

**What each check fails** (each reads the production content only; the test fixtures are exempt):
- **OneVerb (rule 1):**
  - an armour family without `verb`, at `$.families[i].verb`;
  - a later armour family, by file order, whose verb an earlier armour family shares, unless the two family ids and the verb match a `sharedVerbAllowlist` entry in either family order. This reports at the later family's `.verb`.
- **VerbWave (rule 2):** an averb of wave ≤ `Waves.Build` whose `conditionsUsed[k]` is neither loaded nor core, at `$.averbs[i].conditionsUsed[k]`. This mirrors `VerbWaveCheck`'s condition half (`W211Checks.cs:184-236`).
- **VerbPrice (rule 12):** an averb with no `validation.verbDefencePermille` key, at `$.averbs[i]`.
- **VerbName (rule 13):** an averb whose `.name` text equals, under `OrdinalIgnoreCase`, the `.name` text of any `cond.*`, `ability.*`, `verb.*` or `prop.*` string, at `$.averbs[i]`.
- **SrdAdapted (rule 18, second half):**
  - a family in `SrdArmourFamilies` without `srd` (`.srd`);
  - one in `AdaptedArmourFamilies` without `adapted` (`.adapted`);
  - an armour or shield family with `adapted` outside that list (`.adapted`);
  - an armour or shield family outside `SrdArmourFamilies` with `srd` (`.srd`).

  `content.W211.SrdSource` already gives srd → srdSource and adapted → srd for every family (`W211Checks.cs:821-870`).

**The README table** (columns `# | AR 17.1 rule | Kind | Where`, one row per rule). The intro paragraph follows the W 21.1 table's (RMR:987-990):

| # | Kind | Where (abridged; the row text names the ids and steps exactly) |
|---|---|---|
| 1 | check + refusal | `content.AR171.OneVerb` against `sharedVerbAllowlist`; the item half (`armour.verb` equals the family's, when the family has one) is a load refusal; unarmoured and natural are not records |
| 2 | check | `content.AR171.VerbWave` |
| 3 | refusal | the strict family, item, averb and tuning DTOs carry no armour value, Dexterity cap, threshold, stealth, speed or Stiff key |
| 4 | deferral | M1-22 (issue loadouts, type spread slots); the AC formula is built in M1-17b, Weighty in M1-17c |
| 5 | deferral | M1-22 (role answer tags); `negates[]` loads on averbs since M1-17a, on properties from M1-17d |
| 6 | deferral | M1-22 (carriers) |
| 7 | deferral | M2 (Reliquary; `shield.kind` refuses `reliquary`) |
| 8 | deferral | M1-22 (the check); the runtime minion switch-off is built in M1-17c |
| 9 | deferral | Later (Pitted) |
| 10 | refusal + deferral | bulky: `ItemRules` rule 3; always-on AC: no record kind has an AC key (`PropertyRecordTests.A_numeric_bonus_key_is_refused`), and Raise's charged +2 is read by id in M1-17f; trinket and piece AC kinds: M2 |
| 11 | deferral | M1-17d (the gear property tables load there) |
| 12 | check | `content.AR171.VerbPrice` |
| 13 | check + deferral | `content.AR171.VerbName` (conditions, universal actions, verbs, properties); armour and shield `prop.*` names M1-17d; affixes M1-22; behaviour profiles M1-23; awareness states M1-35 |
| 14 | refusal + deferral | a build-wave averb without a known hook is refused (`items/averbs.json`); property hooks M1-17d; each record's outcome-change test in the PR that makes it live (M1-17c, M1-17d, M1-17f, M1-17g; the live map in the M1-17a notes); the simulator trigger rate M1-38 |
| 15 | deferral | M1-22 (the envelope and the 6.4 guards need the enemies attack table and monster rows; `acEnvelope` arrives then); class ceilings M1-19 |
| 16 | deferral | M1-19 (class `armourTrainingCeiling` and `shieldTraining` data); the training offer kinds and the check M2 |
| 17 | deferral | M2 (pieces) |
| 18 | check + refusal | `content.W211.SrdSource` and `content.AR171.SrdAdapted` (the AR 15.1 lists); averbs take no `srd` keys (every armour verb is original) |
| 19 | deferral | M1-22 |

Under the table: "Rules 11 and 14 (property half) are owned inside M1-17 (17d and the live PRs), so Done-when box 2 ticks in M1-17g."

- [ ] **Step 1: Write the failing tests** (`AR171CheckTests`; the `W211CheckTests` contract, `W211CheckTests.cs:796` in the 16a plan: run only the check under test, `Assert.Single`, check id, file and field):
  - `Each_check_is_registered_and_passes_on_the_repository_content` (theory over the 5 ids).
  - `The_M1_data_passes`: all 5 checks, plus `content.W211.SrdSource`, are empty on `Catalogue.Content`.
  - **Rule 1:**
    - `Rule_1_an_armour_family_without_a_verb_fails` (only hide's family `verb` removed; the hide item keeps `armour.verb`, which Resolve skips for a verbless family → `$.families[i].verb`);
    - `Rule_1_two_families_sharing_a_verb_fail_unless_allowlisted` (leather's family `verb` and `item.armour.leather`'s `armour.verb` both become `averb.sure_footed` → fails at leather's `$.families[i].verb`, the later of hide and leather by file order);
    - `Rule_1_the_allowlisted_pair_passes_in_either_order` (the entry's two family ids swapped);
    - `Rule_1_a_stale_allowlist_id_fails_the_pair` (`family.chain_shirt` → `family.chainshirt` in `armour.json`).
  - **Rule 2:** `Rule_2_an_armour_verb_naming_an_unloaded_condition_fails` (Ringed's `conditionsUsed` → `cond.helped`); `Rule_2_counts_core_conditions_as_loaded` (`cond.steeled` passes).
  - **Rule 12:** `Rule_12_an_armour_verb_without_a_price_fails` (Supple's price key removed).
  - **Rule 13:**
    - `Rule_13_an_armour_verb_named_like_a_condition_fails` (Supple's name "prone");
    - `Rule_13_an_armour_verb_named_like_a_universal_action_fails` ("Shove");
    - `Rule_13_an_armour_verb_named_like_a_weapon_verb_fails` ("Push").
  - **Rule 18:**
    - `Rule_18_an_adapted_armour_family_without_adapted_fails` (hide);
    - `Rule_18_an_SRD_armour_family_without_srd_fails` (the shield; `srdSource` removed too);
    - `Rule_18_adapted_on_the_shield_fails`.
  - **Rule 10:** `Rule_10_no_armour_record_can_write_AC`: `"armourClass": 2` on the shield family, the shield item's `shield{}` and Supple are each refused at that key (each loads `ItemFixtures.EditedRepository(...)` with `ContentLoader.Load` and asserts the `ContentLoadException`'s file and field).
  - `Every_AR_17_1_rule_is_a_refusal_a_check_or_a_named_deferral`. It parses the README section as `W211CheckTests.Every_W_21_1_rule_is_a_refusal_a_check_or_a_named_deferral` does (:609-655):
    - exactly 19 rows, whose `#` cells are exactly 1 to 19 in order, so a missing or repeated number fails;
    - every Kind is in `refusal`, `check`, `check + refusal`, `refusal + deferral`, `check + deferral` or `deferral`;
    - every `content.(AR171|W211).X` id named is in `StaticChecks.All`, and all 5 `content.AR171.*` ids are named;
    - every row whose Kind contains `check` names an id;
    - every row whose Kind contains `deferral` matches `M1-17[b-g]|M1-19|M1-22|M1-23|M1-35|M1-38|M2|Later`;
    - rows 4–9, 11, 15–17 and 19 are `deferral`, and row 11 names `M1-17d`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter AR171CheckTests`. Expected: FAIL.
- [ ] **Step 3: Implement** the base and the 5 checks; add the registry rows; write the README section; regenerate the hashes.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass, including `RepositoryContentTests.Repository_content_loads_and_passes_validation`, `Every_static_check_reads_only_files_a_kind_reads` and the unchanged W 21.1 table test, which still names 13 ids.
- [ ] **Step 5: Commit** `M1-17a: AR 17.1 rules 1, 2, 12, 13 and 18 as checks, and the README table`.

### Task 7: Spec notes, roadmap, carry map and owner notes

**Files:**
- Modify:
  - `docs/superpowers/specs/2026-11-17-armour-design.md` (16.1 :1427-1452, 16.2 :1454-1482, 17.1 :1546-1548);
  - `docs/superpowers/specs/2026-11-16-items-inventory-design.md` (12.3 :1337, :1354);
  - `docs/superpowers/specs/2026-11-17-armour-design.md` also 10.2 (:855-879), 13.6 (:1250-1278) and the AR-28 row (:1823);
  - `docs/superpowers/specs/2026-11-17-weapons-design.md` (W 20.1, :2098-2106);
  - `docs/superpowers/specs/2026-11-23-starting-kits-design.md` (:486);
  - `docs/roadmap/m1-vertical-slice.md` (M1-17, :1802-1871; the carry lists of M1-19 :1922, M1-22 :2075, M1-23 :2203, M1-33 :2649 (:2693-2697), M1-35 :2800 and M1-38 :2978);
  - `docs/roadmap/README.md` (the new "M1-17a notes for owners" before "### AR 17.1 on the M1 data", after the M1-16e-4 notes at :2081-2226; "Next step to start" :2267-2269);
  - `content/README.md` (the families and items rows :12-13; new rows for `items/armour.json` and `items/averbs.json`, in the `items/weapons.json` and `items/verbs.json` style, :15-16).
- Test: none new. Run the full verification at the end.

- [ ] **Step 1: Spec notes**, each marked **(M1-17a lead's call N)**:
  - **AR 16.1:**
    - no stored `training` (call 6);
    - the `shield{}` split (call 7);
    - `strengthClass` on the family only;
    - averb `effectKinds` use the shared list, which gains three kinds (call 13);
    - the averb DTO takes no `isReaction`, `srd` or `text` (call 12).
  - **AR 16.2:** the allowlist's family ids (call 5); the keys deferred to their steps (call 4).
  - **AR 17.1:** a pointer to the README table.
  - **AR 13.6 and 17.1 rule 1:** unarmoured and natural are not family records: unarmoured is an empty armour slot, natural a monster input (17b seam, M1-22 data) (call 16).
  - **AR 10.2, the AR-28 row, and `starting-kits-design.md:486`:** the shield item id is `item.shield.shield` (call 10).
  - **W 20.1** (`weapons-design.md:2098-2106`): the closed list gains `incomingDisadvantage`, `saveAdvantage` and `preventCondition` for the armour verbs (call 13).
  - **ITEMS 12.3:**
    - :1337 gains "(M1-17a: armour training is the family's `armourCategory`, shield training its `shield` category)";
    - :1354 gains "(M1-17a: `shield{kind, bash}` on the item, `strengthClass` on the family)".
- [ ] **Step 2: The roadmap M1-17 section:**
  - **Implements** (RM:1807-1808) becomes: "AR 6, 7, 8, 10.1–10.5 (M1 rows), 12.1 (the natural-armour seam), 13 (M1 rows), 14.1–14.6 (M1 rows), 15, 16.1–16.3, 17.1, 17.2 (M1 rows); AR-6, AR-7, AR-8, AR-14, AR-33, AR-35, AR-36, AR-40, AR-41, AR-42, AR-45, AR-50, AR-51. AR 12.2–12.3 (level shift and the verified loadouts) are M1-22's." M1-22's Implements (RM:2080) gains "AR 12.2–12.3".
  - A new **Out of scope** line: the buckler and its grip rule; piercing and the reduction cap; Pitted Armour (Later); worn pieces and the location rule; the Reliquary and tower shields; the M2 armour verbs and signatures; Guarding, Bashing Rim and Shelter; Proof; steps 0 and 0b and tier 3b of the window; Pry Deep; Staggered; the AR 16.4 suggested recipient (M1-33).
  - **The split and carry map** "**Split (owner answer 34, 2026-12-16).** M1-17 ships as seven PRs, each with its own plan". Mark 17a **built** with its plan link and "rules 22, no save change". The contents of 17b–17g come from the synthesis table. Each existing Delivers item and carry bullet gets its PR:
    - Delivers:
      - `AC()`, `VisibleAC()`, unarmoured, natural, training and `CanWear` → 17b;
      - the four armour records → 17a;
      - Clatter, Weighty, Stiff → 17c;
      - the verbs → records 17a; switched off when untrained, Strained or a minion 17c; Supple and Sure-Footed live 17f; Ringed live 17g;
      - the shield bash → 17d;
      - Raise → 17f;
      - Interpose → 17e;
      - the roll-mode cap → 17f; the crit cap → 17g.
    - M1-15a:
      - `armour{}` and `shield{}` → 17a (**built**);
      - `CanWear` and `Untrained` for armour → 17b.
    - M1-15b: the shield in the active set → 17b.
    - M1-16a and M1-16c-1:
      - Pry against the shield → 17b;
      - Pry against Interpose, and Pry's box-3 row with an Interposer → 17e (ticks M1-16 box 3);
      - Pry's preview line → 17b;
      - Pry on Skewer's second unit → 17b;
      - the bash mode → 17d;
      - the typed armour family fields → 17a (**built**; no `training` key, told plainly, call 6).
    - Armour `IsStrained` → 17c.
    - The `CanWear` gate on shield moves into a set (OD-9) → 17b (lead's call there).
    - M1-16d-1:
      - the tier 1/3a split → 17e; the window text is corrected there (the code walks one id pass, `Reactions.cs:192-222`);
      - the gear-disadvantage skip → 17f;
      - the bash as the OA pick → 17d (owner Q6, asked at the start of 17d).
    - M1-16e-1:
      - Forestroke and the AR-40 cap → 17f (owner Q4, asked at the start of 17f);
      - properties on shields and armour (lifting the refusal) → 17d;
      - AR-50 → 17d;
      - the 14.5 rows → records 17d (Spiked Boss live 17d; Raise and Hailguard 17f);
      - signature budgets (Hound-Collar Mail) → 17d;
      - AR 8.1 rule 8, the copy rule over `averb.*` → 17d (call 13);
      - AR-45's magic-item half (citations on Fitted and Adamant, and the `CREDITS.md` line) → 17d.
    - M1-16e-2:
      - Wicket Shield → 17d;
      - Interpose and any reaction AC bonus deny Floorer → 17e (**owner answer 36**; Binding Parry stays Parry-only).
    - M1-16e-3: `fightUses` against per-item pools → 17g (with Ringed's pool).
    - Done-when:
      - box 1's rows → 17b, 17c, 17e, 17f, 17g (the AR 17.2 table in 17g);
      - box 2 → the table built in 17a, ticked in 17g.
  - **The live map** (answer 35): each record, the PR that ships it, and the PR that makes it live, or "inert until":

    | Record | Ships | Live |
    |---|---|---|
    | Supple, Sure-Footed | 17a | 17f |
    | Ringed | 17a | 17g |
    | Fitted, Muffled | 17d | 17d: 17c builds Strained and Clatter with no exemption; 17d adds the Fitted and Muffled exemptions and their rule 14 outcome-change tests, one PR after their rule. **For 17c's plan to settle:** ship the two records in 17c instead, or keep this order. |
    | Forewarned, Ghost Step, Low Stance, Raise, Hailguard | 17d | 17f |
    | Shadowed | 17d | 17f (rides Raise's `grants.ability` widening; its pool is a 16e-3 per-item pool until 17g reconciles `fightUses`) |
    | Unbowed, Adamant, Double Ring | 17d | 17g |
    | Spiked Boss, Heavy Push and Driving on a shield, Quickdraw on a shield | 17d | 17d |
    | <element>-proof | 17d | 17d, through the M1-09 resistance ladder (`src/Core/Damage/Ladder.cs`), with its rule 14 outcome-change test; no M1 notable carries one, and M1-33 places theme-authored lines |
    | The 11 AR 14.6 notables | 17d | as their properties; loot channel M1-33 |
- [ ] **Step 2b: The other sections' carries**, each "Carried from M1-17a" (the README AR 17.1 table names them):
  - **M1-19:** class `armourTrainingCeiling` and `shieldTraining` (AR 7.2) replace M1-17b's training default; rule 16's class-data half; the kit names `item.armour.chain_mail` and `item.shield.shield`.
  - **M1-22:** rules 4, 5 (the `negates[]` vocabulary), 6, 8, 15 (with `acEnvelope` in `items/armour.json`) and 19; natural armour on monster rows (AR 12.1–12.3); the armour family's `defaultMonsterProfile` (AR 16.1, call 6).
  - **M1-23:** rule 13's behaviour-profile names. **M1-35:** rule 13's awareness-state names. **M1-38:** rule 14's trigger rate for the armour verbs and properties.
  - **M1-33** (:2693-2697): "M1 armour notables as content" becomes "place the 11 M1 armour and shield notables (records since M1-17d, owner answer 35) in loot channels; the AR 16.4 suggested recipient"; "(with M1-17, whichever adds the records)" becomes "(records in M1-17d)".
- [ ] **Step 3: README:**
  - **"M1-17a notes for owners"**, following the 16e-4 notes' pattern:
    - one paragraph on what shipped;
    - answers 34–36 verbatim;
    - the SRD check, its source, the five rows and "no divergence needed a ruling";
    - lead's calls 1–21, one line each, and the still-open owner questions Q4 (17f) and Q6 (17d);
    - the 23 test files that hold the two fixture ids (Review Focus 1);
    - the FYIs;
    - behaviour changes: none;
    - versions and evidence: rules 22, save 20; `FamilyDefinition` 15 fields and `ItemDefinition` 14; content hashes regenerated; the five-check list; the pin list;
    - the Carries line.
  - **"Next step to start":** "M1-17b (AC query and Pry), once M1-17a is merged."
- [ ] **Step 4: `content/README.md`:**
  - rows 12 and 13 name the armour and shield fields and sub-records, and drop "M1-17 adds the armour fields";
  - two new rows describe `items/armour.json` (call 4's keys, one object, record id `armour`) and `items/averbs.json`.
- [ ] **Step 5: Run** all of these:
  - `dotnet test Dungeon.sln`;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings);
  - `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`, which reports `error DUN001`;
  - `dotnet run --project src/Sim -- content-hashes` and `dotnet run --project src/Sim -- stream-handles`, then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'`;
  - `git diff main --stat -- src/Core/Stats src/Core/Abilities src/Core/Engine src/Core/Combat src/Core/State src/Core/Persistence src/Core/Conditions src/Core/Queries` is empty; paste it into the PR as the "no behaviour change" evidence;
  - `git grep -nE "ArmourVerbDefinition|ArmourTuning|ArmourItem|ShieldItem" -- src` matches only `src/Core/Items/`, `src/Core/Effects/RulesContext.cs` (`Armour`) and `src/Core/Validation/Checks/AR171Checks.cs`, so the verbs are inert.
- [ ] **Step 6: Commit** `M1-17a: spec notes, roadmap carry map and owner notes`.

**Checkpoint C (final):** all of Step 5. Reviewer: all of Review Focus.

## Self-review

- **Scope coverage** (the 17a row with the critic applied):
  - the SRD record (Task 0);
  - `averbs.json` (Task 1);
  - `armour.json` (Task 2);
  - family fields (Task 3);
  - item sub-records (Task 4);
  - the five records, strings and fixtures (Task 5);
  - AR 17.1 and the README table (Task 6);
  - rules 22 (Task 1);
  - roadmap Implements and Out of scope, the carry map, and the owner notes (Task 7).
  - Answer 34 is the split (Task 7), answer 35 the live map and call 2, and answer 36 is recorded for 17e.
- **Critic items:** B2 (call 18, Task 6's parser); S1, S2 (Global Constraints, Task 0); S7 (Task 1); S9 (calls 6 and 7, Task 7 notes); S14 (calls 4, 5, 10, 11 and 18; Global Constraints). The B1, S3–S6, S8 and S10–S13 items belong to 17b–17g, and Task 7's carry map points at their PRs.
- **Type consistency:** these names are used the same everywhere:
  - `ArmourCategory`, `ArmourStrengthClass`, `ShieldKind`, `DexMode`;
  - `ArmourFamilyFacts(Category, StrengthClass, Verb)`, `ShieldFamilyFacts(StrengthClass)`;
  - `ArmourItem(Category, Verb)`, `ShieldItem(Kind, Bash)`, `ShieldBash(Dice, DamageType, Verb)`;
  - `ArmourVerbDefinition`, `ArmourVerbOncePer`, `ArmourVerbPreviewHint`, `ArmourVerbHooks`, `ArmourVerbsKind`;
  - `ArmourTuning`, `SharedVerbPair`, `ArmourKind`, `RulesContext.Armour`;
  - the `content.AR171.{OneVerb, VerbWave, VerbPrice, VerbName, SrdAdapted}` checks; `AR171Checks.{SrdArmourFamilies, AdaptedArmourFamilies}`.
- **Proportion:** no algorithm body. The plan is signatures, record values the spec fixes, refusal paths and assertions.

## Critique disposition

The plan critique (`m117/critique-17a.md`, four lenses) was folded in on 2026-12-16. All 10 BLOCKING-REAL findings are fixed; duplicates got one fix each:
- the averb canonical count (records F1, exec B1): Task 1;
- the `ArmourItemTests` fixture colliding with Task 5 and missing name strings (records F2, content F2, exec B3, B4): Task 4 uses `*.test.*` ids and its own strings;
- whole-record compares of `ImmutableArray` records (records F3): Task 4 and the test convention under Review Focus;
- the item-equals-family refusal swallowing rule 1's fixtures (content F1, exec B2): call 9, Task 4 Resolve, Task 6 rule 1 rows, Review Focus 6;
- the mail lookup the re-point breaks (exec B5, with records F4 and content F3): Task 4 moves both lookups to `FindItem`.

All 17 should-fix findings are applied, and none is rejected. Spec F2 reverses the earlier sentence-case call: the names are N3 Title Case. All 16 notes are applied. For spec F14, Weighty is added to chain mail's adapted reason, and Stiff is stated in 15.1 as an original cost rather than an adaptation.

## Done when

1. `dotnet test Dungeon.sln` is all green, with no test deleted. The re-pins (`WeaponContentTests.cs:198` in Task 5; the shield and mail lookups in `ItemContentTests.Item_rule_refusals` in Task 4) and the renamed `RunConfigTests` method each carry a comment. `ArmourItemTests` is not edited after Task 4.
2. `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings.
3. `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj` reports `error DUN001`.
4. After `content-hashes` and `stream-handles`, `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'` is clean.
5. `RulesVersion.Current == 22`, `Snapshot.CurrentVersion == 20`. The behaviour directories' diff against `main` is empty, and `armourClass` is still `10 + Dex`.
6. AR carries 15.1 and the header's "Done" line; `CREDITS.md` names the armour table.
7. The README has "M1-17a notes for owners" (answers 34–36, the SRD check, calls 1–21, the FYIs) and "AR 17.1 on the M1 data" (19 rows, parsed by its test). The roadmap M1-17 section has the fixed Implements, the Out-of-scope line, the split, every carry assigned to a PR, and the live map. Box 2 stays open, with "ticks in M1-17g". "Next step to start" names M1-17b.
