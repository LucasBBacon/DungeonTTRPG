# M1-16a Weapon Data and Content Rules Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the weapons exist as data, and the content rules hold. This step ships:
- the SRD 5.2.1 check, recorded in the weapons design, and the SRD 5.2.1 attribution in the credits;
- the item `weapon{}` block, the weapon family fields and the `weapons.json` tuning;
- the 11 M1 verbs as data records, plus data-only stub records for the four M2 verbs the stub families name (Hook, Vex, Flourish, Puncture; call 4);
- the 15 M1 families, each with one mundane item, plus wave-gated stub records for every M2 and Later family and focus;
- `ItemRules.IsLight` reading `weapon.light`;
- the W 21.1 content rules 1–16, each as a load refusal, a static check or a named deferral;
- the pure weapon queries and the W-17 one-die derivation, which no combat code reads yet.

**No combat behaviour changes.** No attack reads a weapon yet, and the combat goldens do not move.

**Architecture:**
- **This is the first of four plans for roadmap step M1-16** (owner answer 1 of 2026-12-05):
  - **16a**, this plan: weapon data and content rules;
  - **16b**: the weapon attack;
  - **16c**: verbs and dual wielding;
  - **16d**: threat and reactions.
- **Code placement.** Every new type lives in `src/Core/Items/`, beside M1-15's item model. The W 21.1 static checks live in `src/Core/Validation/Checks/W211Checks.cs`. They follow the `content.CO201.*` precedent: they run on the production `content/` only, and the README holds a table that maps every rule.
- **Two new content kinds:** `items/verbs.json` (`VerbsKind`) and `items/weapons.json` (`WeaponsKind`). `FamiliesKind` and `ItemsKind` grow. `RulesContext` gains `Weapons`, `FindVerb` and `Verbs`.
- **Versions:** rules version 12 (from 11); save version stays 15. The content hashes are regenerated.

**Tech Stack:** C# 12 / .NET 8; `ContentKind`, `ContentJson`, `RulesContext`, `IStaticCheck`, `CanonicalWriter`, `Effects.NumberExcludingConditions`, `Inventory`; xUnit.

**Spec:** [`docs/superpowers/specs/2026-11-17-weapons-design.md`](../specs/2026-11-17-weapons-design.md) (W) and [`docs/roadmap/m1-vertical-slice.md`, M1-16](../../roadmap/m1-vertical-slice.md#m1-16-weapons-and-attacks) (RM:744-812). This plan implements:
- **W 6.2:** ability eligibility, as a query only;
- **W 9.3:** the thrown die, as a query only;
- **W 10:** the threshold and the Strained warning query; training on the family;
- **W 11.1:** `light` as a field;
- **W 11.2:** the versatile die, as a query only;
- **W 13:** the improvised and unarmed profiles;
- **W 15.1 / W-17:** the one-die derivation and the band value;
- **W 17.1–17.8:** content;
- **W 19:** licensing;
- **W 20.1–20.2:** data;
- **W 21.1:** rules 1–16.

It also carries the M1-15a carry "`light` moves into `weapon{}`" and the data half of the M1-15b carry "the `StrengthThreshold` warning query".

## Rulings that bind this step

Owner, M1-16 answers (2026-12-05):
1. **Four PRs.** 16a covers weapon data and content rules, 16b the weapon attack, 16c verbs and dual wielding, and 16d threat and reactions. The attack, verb and reaction questions are asked at the start of each later step.
2. **The SRD check comes first.** Every SRD-derived die, name and mastery is checked against the public SRD 5.2.1, and the checked table is recorded in the spec. Mismatches went back to the owner before any content is written (rulings 5–7). The check settles the adapted verb list.
3. **Rule 14 uses stub records.** M2 and Later families from the W 17 catalogue ship as wave-gated, data-only stub family records: `wave`, `tags` and `training`, with no items. Focus stubs carry a minimal `focus{}`.
4. **Rules 6–11 are split and carried.** 16a builds and tests the runnable halves:
   - rule 6: flat ≥ 0, and the W-17 die derivation;
   - rules 9–11: on fixture records.

   Two halves are carried to M1-22 by name, with a Done-when note: rule 6's guard half and rule 7's counting.
5. **Trident.** It keeps 1d6 / v1d8 as a documented adaptation: `srd` plus `adapted`, citing the SRD Trident row, with the note "one die step lower (9.3, Appendix A)". W 9.3 is reworded.
6. **Push** keeps 1 square, as a documented adaptation. W 19 adds "one square instead of up to two".
7. **Topple and Cleave become optional ("may"), default on, like Push.** The verb record carries an optional flag. The opt-out input arrives with the attack and verb input, in 16c or later. Topple is relabelled "adapted".
8. **`either` is retired for weapons** (owner, 2026-12-05, item (g)). Weapons use `mainHand` or `twoHanded`, and the `light` field governs the off hand. The ITEMS 12.3 and 12.10 amendments are plain amendments, no longer pending.
9. **Stubs carry the settled facts** (owner, 2026-12-05, item (h)). A stub carries the W 13 improvised die, the M1 verb where W 17 names one, and the `srd` and `adapted` flags (trident, heavy crossbow). Rules 1 and 15 run over every family, with no stub exemptions.
10. **Credits** (owner, 2026-12-05, item (f)). `CREDITS.md` ships at the repository root now, with its test. The in-game display is a named carry to M1-37 / M1-39.
11. **D-27** (owner, 2026-12-05). Only the SRD 5.2.1 statement ships. The SRD 5.1 rarity-name statement is recorded as open decision D-27.

Defaults taken from the SRD reconciliation (no question asked):
- The SRD 5.2.1 attribution statement ships verbatim. "SRD 5.2" becomes "SRD 5.2.1" in W 7.1, W 19 and W-14.
- These are documented as adaptations in W 19 and W 10.1:
  - Heavy on launchers;
  - the Cleave, Graze and Vex reasons;
  - the Sabre→Scimitar and Staff→Quarterstaff citation rows;
  - bolas, the shield bash, `pointBlank`, `minReach` and the haft strike are not `srd`.
- The authoritative adapted list (srd.md §3): Push, Topple, Cleave, Vex and Graze are adapted. Nick is not.

Earlier rulings that still bind:
- **M1-15b ruling 7:** `StrengthThreshold` is a warning, never a refusal. It has a greyed row and a string, and no `CommandError` member. `NamingChecksTests.Strength_threshold_has_a_greyed_row_and_string` (NamingChecksTests.cs:474-487) stays green unedited.
- **M1-15a ruling 1:** the weapon sets are A and B, and `Unit.ActiveSet` says which one is active.
- **M1-13a plan call 14** (owner ruling 3 of 2026-12-03): every bullet of a design's content-validation list is a load refusal, a static check that passes on `content/`, or a named deferral. A README table maps them, and a test parses that table. 16a applies this pattern to W 21.1.

## Global Constraints

- **W 3.2:** "Integer arithmetic only, with `FloorDiv`; all rounding is down; percentages are permille integers; nothing derived is stored."
- **W 20.1:** "**The attack ability is derived, never stored**". "Training and the Strength threshold are read from the family; a weapon or focus item record writes neither (W-6)."
- **W 20.3:** "**Nothing new is stored on an item instance.** Strained, the attack ability, versatile dice and verb availability are queries."
- **W 10.1:** "A family declares only its `strengthClass` (`heavy`, `longbow` or `none`); the threshold comes from `weapons.json` (20.2) and is never written on the family or the item." "The threshold reads **Strength excluding conditions**".
- **W 10.2:** "Chassis facts (`heavy`, `light`, `finesse`, reach) are fields, never group tags".
- **W 7.4:** "The UI and data say "verb" (`verb.push`), never "mastery"".
- **W 19:** "**Nothing is written to data before the SRD check** in the header." Task 1 is that check, so it comes first.
- **W 22, M1:** the 15 families are dagger, rapier, longsword, greatsword, handaxe, greataxe, mace, greatclub, warhammer, flail, pike, spear, longbow, light crossbow and sling. The 11 verbs are Push, Topple, Cleave, Skewer, Nick, Lunge, Aim, Parry, Receive, Graze and Pry.
- **Determinism:** the DUN001–DUN012 analyzers stay green:
  - no floats;
  - `IntMath.FloorDiv` for every signed `/`;
  - `checked(...)` arithmetic;
  - no enumeration of a Dictionary or HashSet;
  - sorts only with `StringComparer.Ordinal` or a `[TotalComparer]`.

  Record lists are ordinal by id.
- **No behaviour change:** `src/Core/Persistence/`, `src/Core/State/`, `src/Core/Abilities/Resolution.cs`, `src/Core/Engine/` and `src/Core/Combat/` are not edited. Elsewhere in `src/Core/Abilities`, the only edits are call 11's message and comment texts and Task 4's move of `Dice` and `Digits` into `ContentJson` (call 1).
- **Out of scope**, carried by name in Task 10:
  - everything in 16b–16d;
  - unit-level weapon training (M1-19, and Q7 at the start of 16b);
  - `defaultMonsterProfile` and the real monster rows (M1-22);
  - property records (rules 10 and 11 on real data);
  - the stubs' dice, items and M2 verbs (M2).

## Plan-level calls (mine, flagged for review)

1. **Files, kinds and the rules context.**
   - **New content files:**
     - `content/items/verbs.json`, kind `VerbsKind`, with `IdsAreContentIds = true` and ids starting `verb.`;
     - `content/items/weapons.json`, kind `WeaponsKind`. It is one object, like `inventory.json`, with record id `"weapons"` and `IdsAreContentIds = false`.

     Both kinds have `ReadByGeneration = false`, so `genContentHash` must not change. `ContentKinds.All` (ContentKind.cs:50-66) gains them after `ItemsKind`, which keeps the ordinal file order (`items/items.json` < `items/verbs.json` < `items/weapons.json`).
   - **`RulesContext`** gains `public WeaponsTuning Weapons { get; }`, set to the loaded record or else `WeaponsTuning.Default`, as `Inventory` is (RulesContext.cs:171, 219). It also gains:
     - `public VerbDefinition? FindVerb(string id)`;
     - `public ImmutableArray<VerbDefinition> Verbs`, ordinal by id.

     The constructor (RulesContext.cs:48-77), the stop-short copy constructor (:82-99), `Empty` (:105-117) and `Create` (:158-187) all set these fields. The copy constructor's comment demands it.
   - **Dice parsing.** The private `AbilitiesKind.Dice` (AbilitiesKind.cs:283-294) moves to `ContentJson.Dice(ContentFile file, string field, string text) : (int Dice, int Sides)`. It calls two other private helpers of `AbilitiesKind`:
     - `Digits` (:395), which `AbilitiesKind` also uses for `move:N` (:107), moves to `ContentJson` as `internal static int? Digits(string s, int maxLength)`, and `AbilitiesKind:107` calls it there;
     - `Fail` (:416) is inlined in the moved `Dice` as `new ContentLoadException(file.Name, field, ...)`.

     `AbilitiesKind` calls both from `ContentJson`. Their messages and paths do not change, so `AbilityRecordTests` stays green unedited (apart from call 11's InlineData). Weapon and improvised dice use `ContentJson.Dice`, then refuse sides outside {4, 6, 8, 10, 12} at the same path. There is no second parser (no `WeaponDice.TryParse`).
2. **The `weapon{}` block, and `light` as a field** (`src/Core/Items/WeaponDefinition.cs`, `ItemDefinition.cs`, `ItemsKind.cs`, `ItemRules.cs`).
   - **Types:**
     - `public readonly record struct WeaponDice(int Count, int Sides)`. `ToString()` gives `"1d8"`, formatting both ints with `CultureInfo.InvariantCulture` (DUN005), as `ContentJson.Item` does. Sides must be one of 4, 6, 8, 10 or 12.
     - `public enum WeaponHands { OneHanded, Versatile, TwoHanded }`.
     - `public sealed record WeaponDefinition(ImmutableArray<WeaponDice> Dice, WeaponDice? VersatileDice, DamageType DamageType, DamageType? AltDamageType, bool RiderFlag, WeaponHands Hands, bool Light, bool Finesse, int? Reach, int? MinReach, int? Range, int? ThrownRange, bool Loading, bool PointBlank, string Verb) : ICanonical`. Its canonical record has 15 fields, ordinals 0..14 in parameter order.
   - **Canonical encodings** (one rule for every new record in calls 2–5). `OptionalRecord<T>` needs `T : class, ICanonical` and `CanonicalWriter` has no optional enum (CanonicalWriter.cs:216-217), so:
     - a die is `String(d.ToString())`, and a list of dice is `List(..., (iw, d) => iw.String(0, d.ToString()))`;
     - every nullable enum or nullable die is `OptionalString(x?.ToString())`, the `Kind` precedent (ItemDefinition.cs:151);
     - nested records (`ImprovisedAttack`, `FocusFacts`, `VerbPolicy`, `RowDie`, `VerbRate`) are `ICanonical` classes, written with `Record` / `OptionalRecord` / `List`, as `StackBytes` is.

     Each record test pins that changing any one field changes the bytes.
   - **`ItemDefinition` gains a trailing `WeaponDefinition? Weapon = null`.** `WriteCanonical` becomes `BeginRecord(10)`, with field 9 `OptionalRecord(9, Weapon)`. The 10 existing `ItemDefinition` constructor calls and the one `FamilyDefinition` call (ItemsKind.cs:42) compile unchanged. The canonical bytes of every item change, so `manifestHash` changes in Task 5.
   - **JSON shape** (`ItemDto` gains `weapon`). Example:

     `{"dice": ["1d8"], "versatileDice": "1d10", "damageType": "slashing", "hands": "versatile", "reach": 1, "verb": "verb.parry"}`.

     Required keys: `dice`, `damageType`, `hands`, `verb`. Optional keys and their defaults:
     - `versatileDice`, `altDamageType`, `reach`, `minReach`, `range` and `thrown` (`{"range": N}`): null;
     - `riderFlag`, `light`, `finesse`, `loading` and `pointBlank`: false.

     A melee weapon with `reach` and no `minReach` reads `minReach` 1 (W 20.1: "`minReach` is 2 for the pike, else 1").

     The DTO is strict, so `strengthClass`, `training`, `ability` and every other key is refused at `$.items[i].weapon.<key>`. This is how W 21.1 rule 5's "stores an attack ability" and rule 8's "writes a Strength threshold or training" become load refusals. Remove `strengthClass` from W 20.1's example (Task 10).
   - **Load refusals in `ItemsKind.Read`,** each at `$.items[i].weapon.<field>`:
     - `dice` is empty, or a die is not NdS with S in {4, 6, 8, 10, 12};
     - `versatileDice` is present exactly when `hands` is `versatile`;
     - exactly one of `reach` and `range` is present;
     - `minReach` appears only with `reach`, and `reach`, `minReach`, `range` and `thrown.range` are each ≥ 1;
     - `thrown` appears only with `reach`;
     - `loading` and `pointBlank` are true only with `range`;
     - `altDamageType` differs from `damageType`.

     `ItemsKind.Resolve` adds three refusals:
     - `weapon.verb` names no verb record (`$.items[i].weapon.verb`);
     - the item's family is a weapon family whose `wave` is later than `Waves.Build` (`$.items[i].family`, message "the family ... is a <wave> stub; its step fills it");
     - the item's family is a focus family (`$.items[i].family`; focus items are M2).

     W 21.1 rule 3 (reach above `reachMax`, `minReach` above reach) is left to the static check, so its failing fixture loads.
   - **`ItemRules.Problem`.** Rules 1–5 keep their order and messages. Rule 6 is replaced, and rules 7–9 are new:
     - **6, field `weapon`:** an item has `Weapon` if and only if its category is `Weapon`.
     - **7, field `tags`:** no weapon or focus item has a chassis-fact tag: `light`, `heavy`, `finesse` or `reach` (W 10.2 is about weapon chassis; armour and trinkets are not touched).
     - **8, field `equip.slot`:** a weapon's slot is `TwoHand` if and only if `Weapon.Hands == TwoHanded`, and `MainHand` otherwise.
     - **9, field `weapon.light`:** `Weapon.Light` is never set on a `TwoHanded` weapon.

     `SlotFits` (ItemRules.cs:128-136) drops `Either` for weapons, so a weapon in `either` fails rule 2 (`equip.slot`). This retires `either` for weapons (cross-spec B7; ruling 8), and Task 10 records the ITEMS 12.3 and 12.10 amendments. The `EquipSlot.Either` member stays; no category uses it now.
   - **`IsLight`.** `ItemRules.IsLight(item)` becomes `item.Category == ItemCategory.Weapon && item.Weapon?.Light == true`. `ItemRules.LightTag` is deleted. Its readers, `Inventory.CheckSet` (Inventory.cs:169) and `FitsOff` (:200), do not change.
3. **Family fields** (`ItemDefinition.cs`, `ItemsKind.FamiliesKind`).
   - **`FamilyDefinition` gains trailing optional fields:** `Wave? Wave = null`, `WeaponTraining? Training = null`, `WeaponStrengthClass? StrengthClass = null`, `string? Verb = null`, `ImprovisedAttack? Improvised = null`, `FocusFacts? Focus = null`, `bool Srd = false`, `string? SrdSource = null`, `bool Adapted = false`. `WriteCanonical` becomes `BeginRecord(13)`, with fields 4..12 in this order.
   - **New types:**
     - `public enum WeaponTraining { Simple, Martial, Exotic }`;
     - `WeaponStrengthClass { None, Heavy, Longbow }`, declared in `WeaponsTuning.cs` by Task 2 (not here);
     - `public sealed record ImprovisedAttack(ImmutableArray<WeaponDice> Dice, bool HaftStrike) : ICanonical`. It is always bludgeoning, reach 1 and Strength (W 13), so those are not stored;
     - `public enum FocusTradition { Arcane, Divine, Presence, Any }`;
     - `public enum FocusHands { Off, Main, Two }` (W-6's off, main, two);
     - `public sealed record FocusFacts(FocusTradition Tradition, FocusHands Hands) : ICanonical`.

     `focusVerb` and the focus `weapon` are M2.
   - **JSON keys:** `wave` (`"M1"`, `"M2"`, `"Later"`, read with `Waves.TryParse`), `training`, `strengthClass`, `verb`, `improvised` (`{"dice": ["1d6"], "haftStrike": true}`; `haftStrike` defaults to false), `focus` (`{"tradition", "hands"}`), `srd`, `srdSource`, `adapted`.
   - **The family's `verb`** is the single verb its items carry. W 7.1 says "Family records reference a verb", and rule 1 compares the two.
   - **`strengthClass` lives on the family only** (cross-spec B7). W:1876 is fixed in Task 10.
   - **Load refusals in `FamiliesKind.Read`,** at `$.families[i].<key>`:
     - a weapon or focus family without `wave`;
     - a weapon family without `training`;
     - any of the new keys on a family whose category is neither weapon nor focus (for now; M1-17 adds the armour fields);
     - `focus` on a weapon family;
     - a weapon or focus family tag outside the W 10.2 group list (`blade`, `axe`, `impact`, `flexible`, `polearm`, `spear`, `launcher`, `bow`, `crossbow`, `thrown`, `focus`);
     - a `bow` or `crossbow` tag without `launcher`;
     - a bad `improvised` die;
     - unknown keys (strict JSON), including `strengthThreshold` and `ability`.

     Inside `focus{}`, `tradition` and `hands` are required (refused at `.focus.tradition` and `.focus.hands`); `focus` itself is optional on a focus family, and rule 9's check enforces it, so its failing fixture loads.

     `FamiliesKind.Resolve` (new) refuses a `verb` that names no verb record.

     **Weapon-only for now.** AR 16.1 gives armour families `training`, `wave`, `strengthClass` (`none | heavy | heavyPlus`) and an `averb.*` verb. 16a's refusal of the new keys on other categories, `WeaponStrengthClass` and the `verb.*`-only resolve are weapon-only; M1-17 gives armour families their own typed fields (carried in Task 10).
   - **Optional in the loader, enforced by checks.** `verb`, `strengthClass` and `improvised` are optional in the loader. The checks enforce them: rule 1 (`verb`) and rule 15 (`improvised`) on every weapon family, of any wave; rule 8 (`strengthClass`) on **built-wave** families, those whose `wave ≤ Waves.Build`. This lets each failing fixture load.
   - **Stubs** are families whose `wave > Waves.Build`. They carry `wave`, `tags` and `training` (ruling 3). Under ruling 9, they also carry the facts the spec already settles:
     - every weapon stub carries its W 13 `improvised` die, so rule 15 holds over all families with no exemption;
     - every weapon stub carries its W 17 `verb`: an M1 verb (battleaxe and halberd Cleave, maul and bolas Topple, glaive Graze, javelin Pry, hand crossbow Lunge) or a data-only stub verb record (call 4: shortsword and shortbow Vex, sabre Flourish, sickle, whip and trident Hook, war pick and heavy crossbow Puncture), so rule 1 runs literally over every family;
     - the trident and the heavy crossbow carry `srd`, `srdSource` and `adapted`, which Task 1 writes into W 19.

     Focus stubs carry `focus{}` and a 1d4 `improvised` bash (rule 9). Rules 1 and 15 run over every family, stubs included (ruling 9). Stubs are exempt from rule 8, and an item naming one is refused (call 2). Rule 2's family-wave half reads stubs too (against their stub verbs).
   - **`defaultMonsterProfile {effects, atWill, normal, minFloor}` is not built.** Its `atWill` and `normal` fields are undefined, and only monster records read it, so it is carried to M1-22.
4. **Verb records** (`src/Core/Items/VerbDefinition.cs`).
   - **The record:** `public sealed record VerbDefinition(string File, string Id, VerbKind Kind, Wave Wave, OncePer OncePer, VerbTrigger Trigger, ImmutableArray<VerbDelivery> Modes, bool OwnTurnOnly, bool StrengthOnly, bool VerbSourcedMove, VerbPreviewHint PreviewHint, ImmutableArray<string> ConditionsUsed, ImmutableArray<EffectKind> EffectKinds, bool IsReaction, VerbPolicy? Policy, bool Optional, bool Srd, string? SrdSource, bool Adapted) : ContentRecord(File, Id)`. Its canonical record has 18 fields, ordinals 0..17 in parameter order, with the id first.
   - **The enums**, written lower-camel in JSON:
     - `VerbKind { Position, ReachOut, Tempo, Guard, Penetrate }`;
     - `OncePer { None, Turn, Round }`;
     - `VerbTrigger { OnHit, OnMiss, OnAttack, OffHandAttack, EnemyMeleeRoll, EnemyEntersZone }`;
     - `VerbDelivery { Melee, Thrown, Launcher }`: "melee" includes reach, and 16b maps the W 7.5 attack modes onto deliveries;
     - `VerbPreviewHint { None, LandingSquare, SecondTarget, QualifyingSquares, PlantedBadge, ZoneRing, WardAc }` (W 7.2 rule 7);
     - `EffectKind { Advantage, ExtraDice, ForcedMove, SelfMove, ReachUp, RangeUp, AcIgnore, Reaction, TypeChange, Rider }`: the 10 kinds W 20.1 names "for example". The code enum is closed (a new member is a rules-version change), but W 20.1 is **not** amended to "exactly these 10"; whether to add kinds such as `condition`, `secondTarget` and `extraAttack` is owner question (c);
     - `VerbTargetFilter { None, NonMinion }`.

     `public sealed record VerbPolicy(ReactionMode Kind, VerbTargetFilter Filter) : ICanonical` reuses `AbilityModel.ReactionMode` (AbilityDefinition.cs:250).
   - **Load refusals in `VerbsKind`:**
     - an id without the `verb.` prefix;
     - `policy` present without `isReaction`, or the reverse;
     - a trigger of `enemyMeleeRoll` or `enemyEntersZone` without `isReaction`, or the reverse;
     - `modes` empty or repeated;
     - `optional` on a trigger other than `onHit`;
     - `verbSourcedMove` without `forcedMove` in `effectKinds`;
     - unknown keys (strict JSON).

     `VerbsKind.Resolve` refuses a verb without a `<id>.name` string (field `name`) or a `<id>.text` string (field `line`) in `strings/en.json`.
   - **What is not in the loader:**
     - **`conditionsUsed`** ids are deliberately not resolved at load. Rule 2 checks them, so its failing fixture loads.
     - **`text`** is the strings entry `<id>.text`, not a record field. Display text belongs to the strings table and the display hash.
     - **`hook`** (W 20.1) is not built. Hook ids enter `HookRegistry` with 16c's verb code, and the field is carried there by name.
   - **`optional`** is ruling 7's flag: true for Push, Topple and Cleave. "Default on" means the verb fires unless a later input opts out (16c).
   - **Provisional fields.** Ruling 1 asks the verb questions at the start of 16c, so `trigger`, `modes`, `previewHint`, `policy`, `ownTurnOnly`, `optional` semantics and the per-verb `effectKinds` are **provisional until 16c / 16d** and may be reshaped there (with a rules-version bump) without a compatibility promise. The README notes say so. `policy.filter: nonMinion` ships as data with no reader; moving `nonMinion` from M1-22 still needs owner sign-off (critique C10, carried to 16d).
   - **Stub verbs** (controller plan call, consistent with rulings 3 and 9). `verbs.json` also ships wave-gated, data-only records for every M2 or Later verb that a stub family names in W 17: `verb.hook` (sickle, whip, trident), `verb.vex` (shortsword, shortbow), `verb.flourish` (sabre) and `verb.puncture` (war pick, heavy crossbow), 4 in all, 15 verbs with the M1 11. Each has the wave W 7.1 gives (all `M2`), `srd` and `adapted` per the SRD table (Vex only; Hook, Flourish and Puncture are original), and the minimum a record needs: `kind`, `wave`, defaults for every other field, empty `effectKinds` and `conditionsUsed`, no `policy`, `trigger` `onHit` and `modes` `all` as placeholders (Flourish: `onHit`, `melee`). They carry no behaviour: no reader, and their real fields arrive with their M2 step. Each still needs its `<id>.name` and `<id>.text` strings (W 7.1 text, stripped as below). Each stub family carries its W 17 verb, so rule 1 runs over every family with no exemption. Rule 2's conditions half is exempt for them (wave above `Waves.Build`, as already written), and its family-wave half reads stubs against these records.
   - **`oncePer: turn`** on Lunge stands for "each target once per turn" (W 7.6; `lungeUsedTargets`, W 20.3), not one Lunge per turn; 16c reads it that way.
   - **JSON keys** are the table's column names in lower camel (`id`, `kind`, `wave`, `oncePer`, `trigger`, `modes`, `ownTurnOnly`, `strengthOnly`, `verbSourcedMove`, `previewHint`, `conditionsUsed`, `effectKinds`, `isReaction`, `policy {kind, filter}`, `optional`, `srd`, `srdSource`, `adapted`). Booleans default to false and arrays to empty. Example: `{"id": "verb.parry", "kind": "guard", "wave": "M1", "oncePer": "none", "trigger": "enemyMeleeRoll", "modes": ["melee", "thrown", "launcher"], "previewHint": "wardAc", "effectKinds": ["reaction"], "isReaction": true, "policy": {"kind": "ifItChangesOutcome", "filter": "nonMinion"}}`.
5. **The `weapons.json` tuning** (`src/Core/Items/WeaponsTuning.cs`, holding the record and `WeaponsKind`).
   - **The record:** `public sealed record WeaponsTuning(string File, ImmutableArray<int> ExploitDiceByBand, bool PrecisionEnabled, ImmutableArray<int> PrecisionByBand, ImmutableArray<RowDie> MonsterRowDie, int StrengthHeavy, int StrengthLongbow, int ForcedMoveCapPerHit, int ReachMax, int HookShiftSteps, int AltDamageTypeFamiliesMax, int NotchedRepairDifficulty, int ExploitAdvantageRatePermille, int ExploitAdvantageRateSelfPermille, ImmutableArray<VerbRate> SecondTargetRatePermille) : ContentRecord(File, RecordId)`, with:
     - `RecordId = "weapons"`;
     - `public sealed record RowDie(int FromLevel, int Sides)`;
     - `public sealed record VerbRate(string Verb, int Permille)`, ordinal by verb.
   - **Members:**
     - `public static WeaponsTuning Default` holds the W 20.2 values;
     - `public int ExploitDiceAt(int level)` returns `ExploitDiceByBand[0]` at levels 0–4, `[1]` at 5–8, `[2]` at 9–12 (W 6.3); throws `ArgumentOutOfRangeException` outside 0..12;
     - `public int? Threshold(WeaponStrengthClass c)` returns `Heavy` → `StrengthHeavy`, `Longbow` → `StrengthLongbow`, `None` → null;
     - `public int RowDieSides(int level)` returns the sides of the last row whose `FromLevel ≤ level`, and throws `ArgumentOutOfRangeException` for a negative level.
   - **The file** (W 20.2, verbatim values):

     ```json
     { "exploitDiceByBand": [1, 2, 3],
       "precisionLaunchers": { "enabled": false, "byBand": [1, 2, 3] },
       "monsterRowDie": { "0": "d4", "2": "d6", "4": "d8", "7": "d10", "10": "d12" },
       "strengthByClass": { "heavy": 1, "longbow": 0, "none": null },
       "forcedMoveCapPerHit": 3, "reachMax": 3, "hookShiftSteps": 2,
       "altDamageTypeFamiliesMax": 2, "notchedRepairDifficulty": 13,
       "validation": { "exploitAdvantageRatePermille": 250,
                       "exploitAdvantageRateSelfPermille": 1000,
                       "secondTargetRatePermille": { "verb.skewer": 300, "verb.cleave": 400 } } }
     ```
   - **Canonical ordinals:** the id first, then the record's parameters in order (`ExploitDiceByBand` 1 … `SecondTargetRatePermille` 14).
   - **Reading the keyed objects.** `monsterRowDie` (level keys), `strengthByClass` and `validation.secondTargetRatePermille` (verb-id keys) are `JsonElement` members of the DTO, walked with `EnumerateObject()` in file order, the precedent at ConditionsKind.cs:238-251 and :707-712. A `Dictionary` DTO is not used: enumerating it is DUN006, it loses the file order that "strictly ascending" needs, and it cannot tell `"none": null` from a missing `none`. Presence is tested with `TryGetProperty` and null with `ValueKind`; level keys parse with `ContentJson.Digits`. Repeated keys are already refused by `JsonStrict.FirstDuplicate`. Error paths append the raw key: `$.monsterRowDie.4`, `$.strengthByClass.none`, `$.validation.secondTargetRatePermille.verb.none` (a dotted key is appended as is; the path is for people, not parsed). `RowDie` is built in `FromLevel` order, `VerbRate` ordinal by verb.
   - **Refusals,** at `$.<key>`. Every key is required, and no other is allowed.
     - `exploitDiceByBand` and `precisionLaunchers.byBand` have exactly 3 entries, each ≥ 1.
     - `precisionLaunchers.enabled` must be `false`, with the message "changes only through the W 6.5 gate" (the `packInCombat` precedent).
     - `monsterRowDie` keys are whole levels, strictly ascending from `"0"`. Values are `d4`..`d12`, strictly ascending.
     - `strengthByClass` has exactly `heavy`, `longbow` and `none`, and `none` is null.
     - `forcedMoveCapPerHit`, `reachMax`, `hookShiftSteps` and `notchedRepairDifficulty` are each ≥ 1. `altDamageTypeFamiliesMax` is ≥ 0.
     - Each rate is 0..1000.
     - `WeaponsKind.Resolve` refuses a `secondTargetRatePermille` key that names no verb.
   - **The save.** A save records the file's hash through the manifest hash, exactly as for `inventory.json` (W 20.2). The save format is unchanged.
6. **W 21.1 on the M1 data.** Each rule is a load refusal, a static check or a named deferral. Each check has the id `content.W211.*`, an entry in `StaticChecks.All`, and a row in `content/registry/checks.json` of the CO201 shape (checks.json:168-178): `{"id", "owner": "weapons", "phase": "s", "deps": [], "uses": [], "class": "build", "action": "fail the build", "wave": "M1", "ciTier": "pr"}`.

   | # | Kind | Where |
   |---|---|---|
   | 1 | check | `content.W211.OneVerb`: a weapon family, of any wave, without `verb`, or an item whose `weapon.verb` differs from its family's |
   | 2 | check | `content.W211.VerbWave`: a weapon family, stubs included, whose `wave` is earlier than its verb's; a verb of wave ≤ `Waves.Build` whose `conditionsUsed` names a condition that is neither in `conditions/conditions.json` nor in `Conditions.CoreDefinitions` (conditions carry no `wave`; `content/` holds only Build-wave conditions, CO 18.1) |
   | 3 | check + deferral | `content.W211.Reach`: `reach > rules.Weapons.ReachMax`; `minReach > reach`; `minReach > 1` on a family without `improvised`; `reach == 3` with `minReach == 1`. Deferred: reach 3 made *reachable* by a property (Long Haft) → the property engine, D-28 |
   | 4 | refusal | `ItemRules` rule 3 (bulky size for `TwoHand`) and rule 8 (`twoHanded` ⇔ `TwoHand`) |
   | 5 | check + refusal | `content.W211.LauncherRange`: `range` on an item ⇔ `launcher` on its family; also `thrown{}` ⇔ the `thrown` tag (plan call 6, W 10.2). A stored attack ability is refused by the strict DTOs |
   | 6 | deferral | M1-22 runs it on monster records. 16a builds `MonsterWeapons.Die`, `BandEvPermille`, `FlatOk` and `InBand`, tested on fixtures (ruling 4). The Precision term ("if on", W 6.5) is not built: `precisionLaunchers.enabled` is refused unless false, and the term is carried to 16b with W 21.2 test 4 |
   | 7 | deferral | M1-22 counts guard and condition verbs under ENM 9.1–9.2. 16a builds `Weapons.InertOnMinion` |
   | 8 | refusal + check | Strict DTOs refuse a threshold or training on an item, and a threshold on a family. `content.W211.StrainedNamed`: a built-wave weapon family without `strengthClass`, or a non-null threshold while `naming/greyed_reasons.json` has no `StrengthThreshold` row |
   | 9 | check | `content.W211.FocusShape`: a focus family without `focus` or without `improvised` |
   | 10 | deferral | Property records do not exist. 16a builds `WeaponPropertyRules.Rule10` on fixture `PropertyFacts`; the check lands with the property records, which no roadmap step owns yet (open decision D-28, "the property-engine step"). The focus-verb half waits for `focusVerb` (M2) |
   | 11 | deferral | The same: `WeaponPropertyRules.Rule11` (D-28) |
   | 12 | check + deferral | `content.W211.AltTypeCap`: more than `AltDamageTypeFamiliesMax` families with an item whose `altDamageType` is set. Deferred: a type choice from a property → D-28 |
   | 13 | check | `content.W211.StrictDominance` (call 6a) |
   | 14 | check | `content.W211.GroupTagFamilies`: a top-level tag (the group list minus `bow` and `crossbow`) borne by fewer than 3 weapon or focus families, all waves counted |
   | 15 | check | `content.W211.Improvised`: a weapon family, of any wave, without `improvised` |
   | 16 | check | `content.W211.SrdSource`: a family or verb with `srd` and no `srdSource`; `adapted` without `srd`; a verb in `W211Checks.SrdAdaptedVerbs` = [`verb.cleave`, `verb.graze`, `verb.push`, `verb.topple`, `verb.vex`] (W 19 as amended) that lacks `srd` or `adapted`; an M1 verb outside `W211Checks.SrdVerbs` (the adapted list plus `verb.nick`) that carries `srd` |
   | 17 | deferral | Later (Notched) |

   Values the checks do not pin are review-checklist items in the README note under the table: the W 13 and W 14 improvised dice (one size smaller, d4 floor; 1d4 for launchers and foci), `riderFlag` false on every mundane base (W 12), and "reach weapons carry no Topple" (W 8, W:1037-1039). Task 6's content tests pin them on today's data.

   - **6a. Strict dominance.** For two families A ≠ B, each with at least one item, take the first item of each by id. A is dominated when all of these hold:
     - A's verb, `hands`, `dice` and `versatileDice` equal B's;
     - A's feature set is a strict subset of B's.

     The feature set is {`light`, `finesse`, `thrown`, `reach ≥ 2`, `pointBlank`, not `loading`, `minReach == 1`, threshold null}. Training is ignored (W 21.1, "as seen by a unit trained in both").
   - **6b. The rule 10 and 11 fixtures** (`src/Core/Items/WeaponPropertyRules.cs`):
     - `public sealed record PropertyFacts(string Id, bool BareNumber, bool AlwaysOn, ImmutableArray<EffectKind> EffectKinds, bool TypeProperty, bool Quickdraw)`;
     - `public static string? Rule10(PropertyFacts property, VerbDefinition? itemVerb)`: a bare number fails, and so does an always-on property sharing an effect kind with the item's verb;
     - `public static string? Rule11(ImmutableArray<PropertyFacts> itemProperties)`: Quickdraw together with any type property fails.
   - **Check shape.** Each check reads only files a content kind reads (`Every_static_check_reads_only_files_a_kind_reads`), and exactly the files it names (`items/families.json`, `items/items.json`, `items/verbs.json`, `items/weapons.json`, `conditions/conditions.json`, `naming/greyed_reasons.json`). Reach and the type cap read the loaded `WeaponsTuning`, or `Default` when no file is loaded. Each failure is reported at the record's JSON path.
   - **Shared base.** The checks share an abstract base `WeaponRecordCheck`, built like `ConditionRecordCheck` (Co201Checks.cs:21-60).
7. **The weapon queries** (`src/Core/Items/Weapons.cs`, pure). No combat code reads them in 16a.
   - **The attack ability (W 20.1).** "Launcher" means `Range != null`; rule 5 ties that to the `launcher` tag.
   - **The Strength the threshold reads.** W 10.1 is followed literally: `Effects.Effects.NumberExcludingConditions(rules, s, unit, StatIds.Number(Ability.Strength))` (from `Dungeon.Core.Items`, `Effects` alone binds to the namespace; Inventory.cs:67 writes it the same way). It returns `long`; compare as `long`. Gear counts, as pack capacity does (ITEMS 5.4). Cross-spec B2 recommends AR 7.1's "no gear" Strength instead. No M1 gear changes Strength, so nothing behaves differently either way. This is flagged as an owner question in Task 10.
   - **Training.** Unit training does not exist (M1-19), so 16a reads only the family's `Training`. The unit-side query is carried to 16b (Q7).
   - **Improvised dice.** A versatile family's improvised dice step down from its one-handed `dice`, never the versatile die (w-families Q7).
   - **Unarmed** is `Weapons.Unarmed`, a code constant: 1 + Strength, bludgeoning, reach 1 (W 13). Nothing about it is stored.
8. **W-17 and the band value** (`src/Core/Items/MonsterWeapons.cs`, pure).
   - **The die.** "The weapon's largest die" is the largest `Sides` of the dice the grip uses: `versatileDice` when the weapon is versatile and the off hand is empty, else `dice`. W 17.1 gives the longsword leader "d8 with a shield, d10 two-handed, both row-capped", and W 6.3 makes the Exploit die the die "after every size change (versatile grip ...)". This overrides the w-families Q15 suggestion. M1 rows are d4 or d6, so the grip never decides in M1.
   - **The band value** is integer permille, at the row's level:
     - the die average is `(sides + 1) × 500`;
     - the flat is `flat × 1000`;
     - Exploit is `ExploitDiceAt(level) × FloorDiv(rate × (sides + 1), 2)` (1 die at levels 0–4, 2 at 5–8, 3 at 9–12; W 6.3);
     - a second target is `FloorDiv(rate × (sides + 1), 2)` with the verb's rate;
     - Graze is `FloorDiv(strength × (1000 − hit) × 1000, hit)`.

     All of it is `checked`. The rate for Exploit is the caller's `selfAdvantage` choice: M1-22 sets it when the unit's kit gives itself advantage (Lunge, Help, Charge, its own Prone source) or carries Aim (W 6.3, W:500-502). The Precision term is not built (call 6, row 6).
   - **The band bounds** are the ENM 6.2 row band, an input. No ENM tuning exists in `src/Core`, so 16a tests the bounds on fixture bands, and M1-22 supplies the table.
   - **The W-17 waiver** passes exactly "a level 0 minion rolling d4 with flat 0" (W:1302-1305): `level == 0 && minion && dieSides == 4 && flat == 0 && evPermille == 2500`. A Dexterity-rolled one (Exploit, 3125) is not waived, so the band check catches it (W:1360-1364).
9. **Credits.** No credits file exists, and the specs name no path. Create `CREDITS.md` at the repository root (the test reads it through `RepoRoot.Find()`). It carries the SRD 5.2.1 statement word for word.
   - **The shipped build.** The Godot project is `dungeon-ttrpg/`, so a root file is not in an export. Where the in-game credits live is a named carry (ruling 10) to M1-37 (interface) / M1-39 (release set): "the SRD 5.2.1 statement is visible in the shipped build, read from the same text `CreditsTests` checks".
   - **The SRD 5.1 statement** for the rarity names is **not added yet**. W 19 and W-14 say the credits ship it; SRD 5.2.1 asks that no other attribution to Wizards be added, and the 5.1 text has not been checked against its source. So this is a new open decision, **D-27**, which blocks only the 5.1 half. W 19's bullet is not rewritten: Task 1 appends "(5.1 statement pending D-27)". `The_credits_add_no_other_Wizards_attribution` pins today's state and changes with the ruling.
10. **Versions and evidence.**
    - **Rules version 12** (`src/Core/Run/Versions.cs:32`, plus a history line in the doc comment at :19-31): the item schema, the weapon tuning, verb records, and `light` read from `weapon{}`. Move the pin at `RunConfigTests.cs:198` to 12 and rename the test `Gen_version_is_one_and_rules_version_is_twelve`.
    - **Save version stays 15.** No `GameState`, `Unit` or DTO field changes; the evidence is that `git diff main -- src/Core/Persistence src/Core/State` is empty.
    - **Content hashes.** `manifestHash` and `displayHash` change; `genContentHash` must not. Every task that changes canonical bytes or content (Tasks 2–7b) regenerates them with `dotnet run --project src/Sim -- content-hashes` and lists `src/Core/Content/ContentHashes.g.cs` in its Files.
    - **Combat goldens.** These must pass unedited, and the evidence is that `git diff main -- <file>` is empty for each:
      - `CombatScenarioTests.A_scripted_fight_replays_identically` (Seed7Final, CombatScenarioTests.cs:202);
      - `DamageReplayTests.A_scripted_attack_and_damage_sequence_replays_identically` (Seed7FinalHp, :64);
      - `DamageReplayTests.Reserving_h_roll_moves_no_combat_draw` (Seed7CombatCounter, :84);
      - `ContestReplayTests.The_seed_7_contest_dice_are_pinned` (:97);
      - `DecisionTests.Shrine_step_for_seed_7_is_pinned` and `Shrine_step_for_seed_12345_is_pinned` (:54-);
      - `OpenerTests.Golden_N_initiative_dice_then_the_opener_roll` (:239-242);
      - `RunStreamsTests.Seed_7_derives_the_pinned_keys_at_counter_zero`.
11. **The `onHit` re-carry** (critique B2). The cost message "reserved to M1-16" (AbilityRules.cs:275, AbilitiesKind.cs:19 and :101, AbilityDefinition.cs:57) becomes "reserved to M1-16b". `AbilityRecordTests.A_reserved_cost_is_refused_naming_its_step`'s InlineData (:151) moves to `"M1-16b"`. `missedBy` and `attackAgainstOther` exist only in the M1-11 plan's carry list, and are re-carried to 16b by name in Task 10. The other "M1-16" texts are split too:
    - the runtime message at AbilityUse.cs:281 becomes "(M1-16b, M1-20)";
    - the comment at AbilityDefinition.cs:47 gives the attacks-per-action counter to "M1-16b";
    - the comment at `src/Core/Queries/Threat.cs:61` ("1 until M1-16's weapons") becomes "M1-16d's".

    These are message and comment edits only; the goldens are unaffected. With Task 4's `Dice` move, they are the only edits to `src/Core/Abilities`. They land in Task 10 (Step 0), apart from the weapon work.

## Review Focus

1. **The light rewire keeps every W 11.1 verdict.**
   - The 49-cell `CheckSet` table is pinned in its own green commit on today's code (Task 5 Step 0), and the rewire commit leaves that file unchanged.
   - Only dagger and handaxe may sit off, and only beside a light main.
   - The real content gives the same results: the sling and the rapier are refused in the off hand.
2. **Stub families cannot be half-built by accident.**
   - An item naming an M2 stub family is refused at load.
   - Rule 1 and rule 15 run over every family, stubs included (`Rule_1_runs_over_stubs`, `Rule_15_...` for a stub); rule 2's family-wave half reads stubs too (`Rule_2_reads_stubs`).
   - Removing one stub (the whip) fails rule 14 for `flexible`.
3. **Strength at the threshold edge.**
   - A heavy weapon at Strength +1 is not Strained, and at 0 it is.
   - A longbow at 0 is not Strained, and at −1 it is.
   - A `none` weapon at −3 is never Strained.
   - A +2 condition does not lift a Strength-0 greatsword wielder.

   (The gear case pins open owner question (a), so it is not part of this focus.)
4. **Rule 14 counts the right things.**
   - Subtags (`bow`, `crossbow`) are never counted.
   - A family with two top-level tags (halberd: `polearm`, `axe`; pike: `polearm`, `spear`) counts once under each.
   - Focus families count under `focus`.
5. **Load versus check placement.** Every W 21.1 failing fixture loads (the fixture helper asserts `RulesContext.Create` succeeds), and the check under test reports its failure at the stated path. A rule that slips into the loader would make its check test vacuous.
6. **Nothing else moves.** Only `Manifest` and `Display` change in `ContentHashes.g.cs`; the goldens of call 10 and `src/Core/{Persistence,State,Engine,Combat}` and `Resolution.cs` have an empty diff against `main`.

---

## Task 1: The SRD 5.2.1 check in the spec, and the credits

**Files:**
- Create: `CREDITS.md`.
- Modify:
  - `docs/superpowers/specs/2026-11-17-weapons-design.md`: header W:50-55; 7.1 W:643-659; 9.3 W:1081-1087; 10.1 W:1124-1142; 19 W:1848-1864; 23 W:2131; W-14 W:2202; Appendix A W:2305;
  - `docs/superpowers/specs/2026-11-15-dungeon-rpg-design.md:103` (W-14's target).
- Test: `tests/Core.Tests/CreditsTests.cs` (new).

**Interfaces:**
- Consumes: the scratchpad SRD reconciliation (srd.md). Its verdicts are restated below, so the task does not depend on that file.
- Produces: the amended W 7.1 verb texts, which Task 3 copies into `strings/en.json`, and the W 19 adapted list, which Task 7b's rule 16 reads.

- [ ] **Step 1: Write the failing tests** (`CreditsTests`):
  - `The_credits_carry_the_SRD_5_2_1_statement_word_for_word`. `CREDITS.md` contains, exactly, with whitespace collapsed to single spaces before comparing:

    `This work includes material from the System Reference Document 5.2.1 ("SRD 5.2.1") by Wizards of the Coast LLC, available at https://www.dndbeyond.com/srd. The SRD 5.2.1 is licensed under the Creative Commons Attribution 4.0 International License, available at https://creativecommons.org/licenses/by/4.0/legalcode.`
  - `The_credits_add_no_other_Wizards_attribution`: "Wizards" occurs exactly once in `CREDITS.md`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter CreditsTests`. Expected: FAIL (no file).
- [ ] **Step 3: Write `CREDITS.md`.** It has a heading, a sentence that the weapon masteries and weapon table are adapted from SRD 5.2.1, and the statement in a block quote.
- [ ] **Step 4: Amend W.** Mark each change **(M1-16a, owner 2026-12-05)**, or **(M1-16a, SRD check 2026-12-05)** for the defaults.
  - **Header (W:50-55):** "SRD 5.2" becomes "SRD 5.2.1" at W:50 and W:52; append "**Done 2026-12-05 (M1-16a):** checked against the SRD 5.2.1 PDF (Weapons table, p. 91; Properties and Mastery Properties, pp. 89–90). The record is 19.1; the owner ruled the three undocumented mismatches (trident, Push's distance, Topple and Cleave as optional)."
  - **7.1 Source column:**
    - Push, Cleave, Vex and Graze: "SRD 5.2.1, adapted";
    - Topple: "SRD 5.2.1, adapted" (ruling 7);
    - Nick: "SRD 5.2.1".
  - **7.1 Text column:**
    - Topple: "On a hit, you *may* have the target make a Fortitude save against your ability difficulty or fall Prone (tag `trip`)."
    - Cleave: "Once per turn, after a melee hit, you *may* make one attack roll against a different hostile adjacent to the first target and within your reach. Damage is the weapon's dice only (Strength only if negative)."
    - Add one sentence under the table: "Push, Topple and Cleave are optional and on by default; the input to decline arrives with the attack and verb input (M1-16c or later)."
  - **9.3:** replace the die-step bullet's middle sentence with: "The spear (1d6 / v1d8) is one step below the longsword (1d8 / v1d10), and the javelin (1d6) below the one-handed d8 families. The trident (1d6 / v1d8) is one die step lower than the SRD 5.2.1 Trident (1d8 / v1d10), a documented adaptation (19; Appendix A)."
  - **10.1:** add a bullet: "**Heavy on launchers departs from SRD 5.2.1**, whose Heavy property checks Dexterity for a ranged weapon: here the heavy crossbow checks Strength +1, and the longbow drops Heavy for the `longbow` class (Strength 0). A documented adaptation (19)."
  - **19:** "SRD 5.2" becomes "SRD 5.2.1" throughout. Then:
    - **The credits bullet** keeps its text, with "SRD 5.2" → "SRD 5.2.1", and gains: "(M1-16a: `CREDITS.md` ships the 5.2.1 statement; the 5.1 statement is pending D-27, since SRD 5.2.1 asks that no other attribution to Wizards be added.)" W-14 gets the same "(5.1 half pending D-27)".
    - **The adapted list** is replaced by the authoritative one, each reason listed:
      - **Push:** one square instead of up to two; the size limit is relative (no more than one size larger than you) instead of Large or smaller; bounded by 7.2.
      - **Topple:** a Fortitude save instead of Constitution; the ability difficulty (the class's main ability) instead of the attack's ability; once per round per target, never against a Prone target, shares the rider save slot, never on reactions (7.2).
      - **Cleave:** hostile targets only; Strength (only if negative) instead of the attack's ability modifier; no Exploit, Precision or verb on the second attack (7.6).
      - **Vex:** Helped (the next attack roll or skill check), not advantage against that creature; only on a hit without advantage (it does not chain); once per turn.
      - **Graze:** Strength attacks only, positive modifier only; once per turn; not on a miss caused by a reaction (AR-42); minions take none; no rider or verb.
      - **Nick** is not adapted.
    - **The family bullet** reads: SRD-named families cite the SRD 5.2.1 Weapons table. The Sabre cites the Scimitar row, and the Staff the Quarterstaff row. The trident carries `srd` and `adapted` ("one die step lower (9.3, Appendix A)"). The longbow and the heavy crossbow carry `adapted` for Heavy (10.1). The bolas, the shield bash, `pointBlank`, `minReach` and the haft strike are original and never carry `srd`.
  - **New 19.1 "SRD 5.2.1 check (2026-12-05)"**, with two compact tables:
    - **Families.** One row lists the families that match on die, type and SRD properties: dagger, shortsword, rapier, longsword, greatsword, sickle, handaxe, battleaxe, greataxe, mace, greatclub, warhammer, maul, war pick, flail, whip, pike, glaive, halberd, spear, javelin, light crossbow, shortbow, sling and hand crossbow. Then one row each:
      - Sabre (matches the Scimitar, 1d6 S);
      - Staff (matches the Quarterstaff, 1d6 / v1d8 B);
      - Trident (SRD 1d8 / v1d10; adapted, ruling 5);
      - Longbow (die matches; SRD Heavy dropped; adapted);
      - Heavy crossbow (die matches; Heavy on Strength, not Dexterity; adapted);
      - Bolas and the shield bash (not in the SRD).

      Under the table: "Ranges are one ring, illustrative, never claimed from the SRD (9.1). A family verb that differs from the SRD mastery for that weapon is deliberate (2, non-goals) and needs no flag. Finesse folds into `light` (6.2)."
    - **Verbs.** One row per SRD verb:
      - Push: adapted, 1 square (ruling 6);
      - Topple: adapted (ruling 7);
      - Cleave: adapted (ruling 7);
      - Nick: matches;
      - Vex: adapted;
      - Graze: adapted.

      Sap and Slow are SRD names that are unused.
  - **23 (W:2131):** append "Resolved 2026-12-05 (19.1)."
  - **Appendix A (W:2305):** append "The trident is one die step below the SRD 5.2.1 Trident (19.1)."
  - **W-14 (W:2202), and main design :103:** "SRD 5.2" becomes "SRD 5.2.1".
- [ ] **Step 5: Run** `dotnet test tests/Core.Tests --filter CreditsTests`. Expected: PASS. Also `git grep -n "SRD 5.2[^.]" -- docs/superpowers/specs/2026-11-17-weapons-design.md` shows exactly three matches, left as history: the non-goals bullet "Fidelity to the SRD 5.2 weapon table", decision-table row 3, and the framework-comparison row "5E SRD 5.2". (Step 4 shifts their line numbers, so match by content.)
- [ ] **Step 6: Commit**

```bash
git add CREDITS.md tests/Core.Tests/CreditsTests.cs docs/superpowers/specs/2026-11-17-weapons-design.md docs/superpowers/specs/2026-11-15-dungeon-rpg-design.md
git commit -m "M1-16a: the SRD 5.2.1 check in the weapons design, and the credits

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

## Task 2: The `weapons.json` tuning

**Files:**
- Create: `src/Core/Items/WeaponsTuning.cs`, `content/items/weapons.json`.
- Modify:
  - `src/Core/Content/ContentKind.cs:50-66`;
  - `src/Core/Effects/RulesContext.cs` (the `Weapons` field and property, in all four places of call 1);
  - `src/Core/Content/ContentHashes.g.cs` (regenerate);
  - `content/README.md` (a row for `items/weapons.json`, in the `inventory.json` row's style).
- Test: `tests/Core.Tests/WeaponsTuningTests.cs` (new).

**Interfaces:**
- Consumes: nothing new. Declare `WeaponStrengthClass` here, in `WeaponsTuning.cs`; Task 4 uses it.
- Produces:
  - `WeaponsTuning`, `WeaponsTuning.Default`, `WeaponsTuning.RecordId`, `Threshold(WeaponStrengthClass) : int?`, `RowDieSides(int) : int`, `ExploitDiceAt(int) : int`;
  - `RowDie`, `VerbRate`, `WeaponsKind` (`File = "items/weapons.json"`);
  - `RulesContext.Weapons`.

- [ ] **Step 1: Write the failing tests** (`WeaponsTuningTests`):
  - `The_repository_weapons_file_loads_with_the_W_20_2_values`:
    - every field equals call 5's file;
    - `SecondTargetRatePermille` is [(`verb.cleave`, 400), (`verb.skewer`, 300)] in ordinal order;
    - the loaded record equals `WeaponsTuning.Default` (compare the canonical bytes).
  - `Weapons_file_refusals` (theory: from, to, field):
    - a missing key → `$.reachMax`;
    - an extra key → `$.extra`;
    - `exploitDiceByBand` [1, 2] → `$.exploitDiceByBand`;
    - `enabled` true → `$.precisionLaunchers.enabled`;
    - `monsterRowDie` starting at `"1"` → `$.monsterRowDie`;
    - `"d7"` → `$.monsterRowDie.2`;
    - a non-ascending die → `$.monsterRowDie.4`;
    - `"none": 0` → `$.strengthByClass.none`;
    - no `longbow` key → `$.strengthByClass.longbow`;
    - no `none` key → `$.strengthByClass.none` (missing is told apart from null);
    - `reachMax` 0 → `$.reachMax`;
    - a rate of 1001 → `$.validation.exploitAdvantageRatePermille`.
  - `Threshold_by_class`: `Heavy` → 1, `Longbow` → 0, `None` → null.
  - `RowDieSides_by_level` (theory): 0→4, 1→4, 2→6, 3→6, 4→8, 6→8, 7→10, 9→10, 10→12, 12→12, 20→12; −1 throws.
  - `ExploitDiceAt_by_level` (theory): 0→1, 4→1, 5→2, 8→2, 9→3, 12→3; −1 and 13 throw.
  - `Without_a_weapons_file_the_default_applies`: `RulesContext.Empty.Weapons` and a context built from content with no `items/weapons.json` are both `Default`.
  - `The_weapons_kind_is_not_a_content_id_kind_and_not_read_by_generation`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter WeaponsTuningTests`. Expected: FAIL (types missing).
- [ ] **Step 3: Implement call 5,** and call 1's kind registration and `RulesContext.Weapons`. The unknown-verb refusal is added in Task 3, once verbs exist.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass except `ContentHashTests`, which reports the new file. Run `dotnet run --project src/Sim -- content-hashes` and re-run: all pass.
- [ ] **Step 5: Commit** `M1-16a: the weapons.json tuning (W 20.2)`.

## Task 3: Verb records

**Files:**
- Create: `src/Core/Items/VerbDefinition.cs` (the record, its enums, `VerbPolicy` and `VerbsKind`), `content/items/verbs.json`.
- Modify:
  - `content/strings/en.json` (30 entries);
  - `src/Core/Content/ContentKind.cs`;
  - `src/Core/Effects/RulesContext.cs` (`FindVerb`, `Verbs`);
  - `src/Core/Items/WeaponsTuning.cs` (`WeaponsKind.Resolve`: a rate key that names no verb);
  - `src/Core/Content/ContentHashes.g.cs` (regenerate);
  - `content/README.md` (a row for `items/verbs.json`).
- Test: `tests/Core.Tests/VerbRecordTests.cs` (new).

**Interfaces:**
- Consumes: Task 1's W 7.1 texts; Task 2's `WeaponsKind`; `ReactionMode`.
- Produces:
  - `VerbDefinition`, `VerbKind`, `OncePer`, `VerbTrigger`, `VerbDelivery`, `VerbPreviewHint`, `EffectKind`, `VerbTargetFilter`, `VerbPolicy`;
  - `VerbsKind` (`File = "items/verbs.json"`);
  - `RulesContext.FindVerb(string) : VerbDefinition?`, `RulesContext.Verbs`.

The content (W 7.1, W 20.1 and call 4). The 11 verbs in the table have wave `M1`; the 4 stub verbs below the table have wave `M2`. "All" in `modes` means [`melee`, `thrown`, `launcher`]; W 20.1 restricts only Cleave (`melee`), and Lunge is `all` because the hand crossbow carries it (W 17.7, W 7.6). The `srdSource` text is "SRD 5.2.1, Weapon Mastery Properties (p. 90): <Name>".

**The `.text` stripping rule.** `verb.<x>.text` is the W 7.1 Text column after Task 1 with: `*`, `**` and backticks removed; parenthesised spec markers removed (section references such as "(7.6)", change and decision markers such as "(W-7)", "(change AR-42)", "(agreed)", and "exact test in 7.6"); game terms kept (Prone, Fortitude, Strength). Tag names such as "(tag `trip`)" are markers and are removed.

| id | kind | oncePer | trigger | modes | ownTurnOnly | strengthOnly | verbSourcedMove | previewHint | conditionsUsed | effectKinds | isReaction / policy | optional | srd | adapted |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| verb.push | position | round | onHit | all | – | – | yes | landingSquare | – | forcedMove | – | yes | yes | yes |
| verb.topple | position | round | onHit | all | – | – | – | none | cond.prone | – | – | yes | yes | yes |
| verb.cleave | reachOut | turn | onHit | melee | – | – | – | secondTarget | – | – | – | yes | yes | yes |
| verb.skewer | reachOut | turn | onHit | all | – | – | – | secondTarget | – | – | – | – | – | – |
| verb.nick | tempo | turn | offHandAttack | melee, thrown | – | – | – | none | – | – | – | – | yes | – |
| verb.lunge | tempo | turn | onAttack | all | yes | – | – | qualifyingSquares | – | advantage | – | – | – | – |
| verb.aim | tempo | turn | onAttack | all | yes | – | – | plantedBadge | – | – | – | – | – | – |
| verb.parry | guard | none | enemyMeleeRoll | all | – | – | – | wardAc | – | reaction | yes / ifItChangesOutcome, nonMinion | – | – | – |
| verb.receive | guard | none | enemyEntersZone | all | – | – | – | zoneRing | – | reaction | yes / always, nonMinion | – | – | – |
| verb.graze | penetrate | turn | onMiss | all | – | yes | – | none | – | – | – | – | yes | yes |
| verb.pry | penetrate | none | onAttack | all | – | – | – | none | – | acIgnore | – | – | – | – |

**The stub verbs** (call 4), wave `M2`, `oncePer` none, `strengthOnly`, `ownTurnOnly`, `verbSourcedMove` and `optional` false, `previewHint` none, no `conditionsUsed`, no `effectKinds`, not a reaction:

| id | kind | trigger | modes | srd | adapted |
|---|---|---|---|---|---|
| verb.hook | position | onHit | all | – | – |
| verb.vex | tempo | onHit | all | yes | yes |
| verb.flourish | tempo | onHit | melee | – | – |
| verb.puncture | penetrate | onHit | all | – | – |

- [ ] **Step 1: Write the failing tests** (`VerbRecordTests`):
  - `Exactly_the_11_M1_verbs_and_the_4_stub_verbs_ship`: ids equal the two tables', in ordinal order, 15 in all; the 11 have wave `M1` and the 4 wave `M2`.
  - `A_stub_verb_loads_and_carries_no_behaviour_fields_beyond_the_minimum`: for each of the 4, every field other than `id`, `kind`, `wave`, `trigger`, `modes`, `srd`, `srdSource` and `adapted` is its default (empty arrays, no policy, all booleans false, `previewHint` none).
  - `Each_verb_matches_W_7_1` (theory over the table): every field.
  - `Each_verb_has_its_name_and_W_7_1_text`. `verb.<x>.name` is the 7.1 name (field `name`), and `verb.<x>.text` is the 7.1 Text column after Task 1, after the stripping rule above (field `line`). One InlineData pins a text that had markers: Graze's, with "(W-7)" / "(change AR-42)"-style markers gone. For example, `verb.push.text` is "On a hit, you may push the target 1 square straight away. It cannot push a unit more than one size larger than you."
  - `Verb_file_refusals` (theory, field):
    - id `push` → `$.verbs[0].id`;
    - `policy` without `isReaction` → `$.verbs[0].policy`;
    - `isReaction` without `policy` → `$.verbs[0].isReaction`;
    - trigger `enemyMeleeRoll` without `isReaction` → `$.verbs[0].trigger`;
    - `modes` [] → `$.verbs[0].modes`;
    - repeated mode → `$.verbs[0].modes[1]`;
    - `optional` on `onMiss` → `$.verbs[0].optional`;
    - `verbSourcedMove` without `forcedMove` → `$.verbs[0].verbSourcedMove`;
    - effect kind `"stun"` → `$.verbs[0].effectKinds[0]`;
    - key `hook` → `$.verbs[0].hook`;
    - key `mastery` → `$.verbs[0].mastery`.
  - `A_verb_without_a_name_or_text_string_is_refused` (two cases, at `$.verbs[0].id`).
  - `A_second_target_rate_naming_no_verb_is_refused` (`$.validation.secondTargetRatePermille.verb.none`).
  - `FindVerb_and_Verbs`: a hit, a miss (null), and the ordinal order.
  - `Condition_ids_are_not_resolved_at_load`: a fixture verb naming `cond.none` loads (rule 2 owns it, Task 7a).
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter VerbRecordTests`. Expected: FAIL.
- [ ] **Step 3: Implement call 4.** Write `verbs.json` and the strings, then regenerate the content hashes.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass. `NamingChecksTests` stays green.
- [ ] **Step 5: Commit** `M1-16a: verb records as data (W 7.1, 20.1)`.

## Task 4: Family fields

**Files:**
- Create: `src/Core/Items/WeaponDefinition.cs` (this task: `WeaponDice`, `WeaponTraining`, `ImprovisedAttack`, `FocusTradition`, `FocusHands`, `FocusFacts`; Task 5 adds the rest).
- Modify:
  - `src/Core/Items/ItemDefinition.cs:104-125` (`FamilyDefinition`);
  - `src/Core/Items/ItemsKind.cs:13-65` (`FamiliesKind.Read`, the new `Resolve`, `FamilyDto`);
  - `src/Core/Content/ContentJson.cs` (`Dice` and `Digits` move here, call 1);
  - `src/Core/Abilities/AbilitiesKind.cs:107, 266, 283-294, 395-414, 416` (call the moved `Dice` and `Digits`; `Fail` is inlined in the moved `Dice`);
  - `src/Core/Items/ItemsKind.cs:9-12` (the `FamiliesKind` doc lists the new fields);
  - `src/Core/Content/ContentHashes.g.cs` (regenerate);
  - `content/README.md` (rewrite the `items/families.json` row).
- Test: `tests/Core.Tests/FamilyRecordTests.cs` (new).

**Interfaces:**
- Consumes: Task 2's `WeaponStrengthClass`; Task 3's verbs; `Wave`, `Waves`.
- Produces:
  - `FamilyDefinition`'s new members (call 3);
  - `WeaponDice`;
  - `WeaponTraining`, `ImprovisedAttack`, `FocusTradition`, `FocusHands`, `FocusFacts`;
  - `ContentJson.Dice`, `ContentJson.Digits`;
  - `public static ImmutableArray<string> FamiliesKind.GroupTags` (the 11, ordinal) and `FamiliesKind.TopLevelGroupTags` (the 9).

- [ ] **Step 1: Write the failing tests** (`FamilyRecordTests`):
  - `A_weapon_family_loads_with_its_W_20_1_fields`. The pike JSON from Task 6's table round-trips to every field, and its canonical bytes differ when any one field changes (theory over the 9 new fields).
  - `A_focus_stub_loads_with_focus_and_bash`. The orb is `M2`, `focus{arcane, off}`, `improvised` [1d4].
  - `The_potion_and_key_families_load_with_the_new_fields_absent`: both still load, and every new field is null or false.
  - `Family_field_refusals` (theory, field):
    - a weapon family without `wave` → `$.families[0].wave`;
    - `"wave": "m2"` → `.wave`;
    - a weapon family without `training` → `.training`;
    - `"training": "expert"` → `.training`;
    - `"strengthClass": "medium"` → `.strengthClass`;
    - `strengthThreshold` key → `.strengthThreshold`;
    - `ability` key → `.ability`;
    - `training` on the potion family → `.training`;
    - `focus` on a weapon family → `.focus`;
    - tag `heavy` → `.tags[1]`;
    - tag `sword` → `.tags[0]`;
    - `bow` without `launcher` → `.tags`;
    - `improvised` dice `1d5` → `.improvised.dice[0]`;
    - `focus.tradition` `"fire"` → `.focus.tradition`;
    - `focus` without `hands` → `.focus.hands`;
    - a verb naming no verb → `.verb`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter FamilyRecordTests`. Expected: FAIL.
- [ ] **Step 3: Implement call 3,** and move `Dice` and `Digits` (call 1).
- [ ] **Step 4: Run** `dotnet run --project src/Sim -- content-hashes`, then `dotnet test Dungeon.sln`. Expected: all pass (the families' canonical bytes changed). `AbilityRecordTests` stays green unedited.
- [ ] **Step 5: Commit** `M1-16a: weapon family fields: wave, training, strengthClass, verb, improvised, focus, srd`.

## Task 5: The `weapon{}` block, `light` as a field, and rules version 12

**Files:**
- Modify:
  - `src/Core/Items/WeaponDefinition.cs` (`WeaponHands`, `WeaponDefinition`);
  - `src/Core/Items/ItemDefinition.cs:127-159` (`Weapon`);
  - `src/Core/Items/ItemsKind.cs:67-200` (`ItemDto.Weapon`, the `Read` refusals, the `Resolve` refusals; the doc at :67-73);
  - `src/Core/Items/ItemRules.cs`: the class doc (:7-10), the `Check` doc (:16-22), `:13-14` (delete `LightTag`), `:38-43` (`IsLight`), the `Problem` doc (:59: its field list gains `weapon` and `weapon.light`), `:118-123` (rules 6–9), `:128-136` (`SlotFits`);
  - `src/Core/Run/Versions.cs:19-32`;
  - `src/Core/Content/ContentHashes.g.cs` (regenerate: every item's canonical bytes change);
  - `content/README.md` (rewrite the `items/items.json` row: the `weapon{}` block, rules 6–9, `light` as a field, `weapon` no longer a later field);
  - `tests/Core.Tests/ItemFixtures.cs:30-40, :152-154`;
  - `tests/Core.Tests/ItemContentTests.cs:116-158, :177-186, :221-238`;
  - `tests/Core.Tests/RunConfigTests.cs:195-198` (pin and name).
- Test: `tests/Core.Tests/WeaponSetVerdictTests.cs` (new, Step 0), `tests/Core.Tests/WeaponRecordTests.cs` (new), `ItemContentTests` (edits above).

**Interfaces:**
- Consumes: Tasks 3 and 4.
- Produces:
  - `WeaponHands`, `WeaponDefinition`, `ItemDefinition.Weapon`;
  - the new `ItemRules.IsLight`;
  - `ItemFixtures.Weapon(string id, EquipSlot slot, int size, WeaponDefinition weapon) : ItemDefinition`.

  The fixture weapons:
  - longsword: 1d8 / v1d10 slashing, versatile, reach 1, `verb.parry`, `MainHand`, size 1;
  - dagger: 1d4 piercing, oneHanded, light, reach 1, thrown 5, `verb.nick`, `MainHand`, size 1;
  - handaxe: 1d6 slashing, oneHanded, light, reach 1, thrown 5, `verb.cleave`, `MainHand`, size 1;
  - greataxe: 1d12 slashing, twoHanded, reach 1, `verb.cleave`, `TwoHand`, size 2.

  None carries a tag. The dagger and handaxe move from `either` to `mainHand` (call 2 retires `either` for weapons); `FitsMain` and `FitsOff` never read `either` (Inventory.cs:187-201), so no verdict changes.

- [ ] **Step 0: Pin the `CheckSet` verdicts before the rewire** (Review Focus 1). Before any `ItemRules`, `ItemFixtures` or `WeaponDefinition` edit, write `WeaponSetVerdictTests.CheckSet_verdicts_survive_the_light_rewire`. It seeds all 49 (main, off) pairs over {null, longsword, dagger, handaxe, greataxe, shield, orb} using today's fixture ids (`ItemFixtures.Longsword` and the rest, not `ItemFixtures.Weapon`), and asserts a literal 49-cell table. Fill the table from a run on the unmodified code. The expected shape, for review:
  - `None`, 17 cells: main in {null, longsword, dagger, handaxe, greataxe} with off null; main in {null, longsword, dagger, handaxe} with off shield or orb; dagger or handaxe paired with dagger or handaxe;
  - `WrongHand`: every (shield or orb, any) cell, since both are off-hand items and `FitsMain` refuses them first; and a longsword or greataxe in the off hand;
  - `HandBlocked`: the rest (greataxe with any fitting off, a light off beside a non-light or empty main).

  Run `dotnet test tests/Core.Tests --filter WeaponSetVerdictTests`: PASS (a regression guard). Commit it alone: `M1-16a: pin the CheckSet verdicts before the light rewire`. The rewire commit must leave this file unchanged; `git diff <step-0 commit>..HEAD -- tests/Core.Tests/WeaponSetVerdictTests.cs` is empty in the PR evidence. `WeaponSetRulesTests.CheckSet` (15 W 11.1 verdicts) also stays green unedited.
- [ ] **Step 1: Write the failing tests:**
  - `WeaponRecordTests`:
    - `A_weapon_item_loads_with_its_weapon_block`: the longsword JSON gives every field; omitted optional keys give call 2's defaults, and `MinReach` is 1.
    - `Weapon_block_refusals` (theory, field under `$.items[0].weapon`):
      - `dice` [] → `.dice`;
      - `"2d7"` → `.dice[0]`;
      - `versatileDice` on `oneHanded` → `.versatileDice`;
      - `versatile` without `versatileDice` → `.versatileDice`;
      - `reach` and `range` both → `.range`;
      - neither → `.reach`;
      - `minReach` with `range` → `.minReach`;
      - `reach` 0 → `.reach`;
      - `thrown` with `range` → `.thrown`;
      - `loading` without `range` → `.loading`;
      - `pointBlank` without `range` → `.pointBlank`;
      - `altDamageType` equal to `damageType` → `.altDamageType`;
      - `"hands": "both"` → `.hands`;
      - key `strengthClass` → `.strengthClass`;
      - key `ability` → `.ability`;
      - key `training` → `.training`.
    - `A_weapon_naming_no_verb_is_refused` (`$.items[0].weapon.verb`).
    - `An_item_of_a_later_wave_stub_family_is_refused` (`$.items[0].family`) — Review Focus 2.
    - `An_item_of_a_focus_family_is_refused`.
  - `ItemContentTests`:
    - `Item_rule_refusals` gains these InlineData rows:
      - "weapon without weapon block" → `weapon`;
      - "shield with weapon block" → `weapon`;
      - "light tag" → `tags`;
      - "heavy tag" → `tags`;
      - "dagger in either hand" → `equip.slot`;
      - "greataxe in the main hand at size 1" → `equip.slot`;
      - "light two-hander" → `weapon.light`.

      The existing rows keep their fields. Only the fixture source changes (call 2's rule order).
    - `An_item_with_a_later_field_is_refused` replaces `InlineData("weapon", "{}")` with `InlineData("focus", "{}")`.
    - `IsLight_reads_the_weapon_light_field` replaces `IsLight_reads_the_light_tag`. Dagger and handaxe are true; longsword, greataxe, shield and potion are false; a `Light = true` fixture with no tags is true.
    - `Chassis_tags_and_light_two_handers_are_refused` replaces `A_light_tag_on_a_two_hander_or_a_shield_is_refused`, with the same shape: the field, and `RulesContext.Create` throwing for a fixture.
  - `RunConfigTests`: the pin becomes 12, and the test is renamed `Gen_version_is_one_and_rules_version_is_twelve`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "WeaponRecordTests|ItemContentTests|RunConfigTests"`. Expected: FAIL.
- [ ] **Step 3: Implement call 2.** Then:
  - set `RulesVersion.Current = 12`, with the history line "Version 12 (M1-16a): weapon, family, verb and weapons-tuning records; a weapon is light by its `weapon.light` field";
  - update `ItemFixtures.All`;
  - rewrite `ItemRules`' docs for rules 6–9 and the `Problem` field list;
  - rewrite the `items/items.json` row of `content/README.md`.
- [ ] **Step 4: Run** `dotnet run --project src/Sim -- content-hashes` (the item records' canonical bytes changed; only `Manifest` changes), then `dotnet test Dungeon.sln`. Expected: all pass. These stay green **unedited**: `WeaponSetVerdictTests` (Step 0), `WeaponSetRulesTests`, `InventoryFoldTests`, `ItemModelTests`, `ItemPersistenceTests`, `CapacityTests`, `CommandLogTests`, `ItemLocationTests`, `InventoryReplayTests`, `PartyViewTests`, `SwapWeaponSetsTests`, `RetrieveTests`, `PickUpTests` and `DeathDropTests`.
- [ ] **Step 5: Commit** `M1-16a: the weapon{} block; light is a field; rules version 12`.

## Task 6: The M1 families, their items and the stubs

**Files:**
- Modify: `content/items/families.json`, `content/items/items.json`, `content/strings/en.json` (15 item names), `src/Core/Content/ContentHashes.g.cs` (regenerate).
- Test: `tests/Core.Tests/WeaponContentTests.cs` (new).

**Interfaces:**
- Consumes: Tasks 2–5.
- Produces: the content ids `family.<f>` and `item.weapon.<f>`, where `<f>` is the row's id below. Multiword ids use `_`, for example `light_crossbow`.

**The 15 M1 families** (W 17.1–17.7; wave `M1`; `srd: true` with `srdSource` "SRD 5.2.1, Weapons table (p. 91): <Name>"; `adapted` only on the longbow). An adapted record has no note field, so its reason goes in `srdSource`: the longbow's is "SRD 5.2.1, Weapons table (p. 91): Longbow; adapted: Heavy as Strength class longbow (10.1)", and the trident and heavy crossbow stubs below follow the same form. Each has one item `item.weapon.<f>`:
- rarity `mundane`;
- slot `twoHand` and size 2 when the hands are `twoHanded`, otherwise `mainHand` and size 1;
- `beltable: false`, no tags;
- `riderFlag`, `pointBlank` and `altDamageType` absent;
- `weapon.verb` equal to the family's verb.

Its name string `item.weapon.<f>.name` is the family name in title case ("Light Crossbow").

| f | Training | Tags | dice | versatile | Type | hands | light | finesse | reach / minReach | range | thrown | loading | strengthClass | verb | improvised |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| dagger | simple | blade, thrown | 1d4 | – | piercing | oneHanded | yes | – | 1 / 1 | – | 5 | – | none | verb.nick | 1d4 |
| rapier | martial | blade | 1d8 | – | piercing | oneHanded | – | yes | 1 / 1 | – | – | – | none | verb.lunge | 1d6 |
| longsword | martial | blade | 1d8 | 1d10 | slashing | versatile | – | – | 1 / 1 | – | – | – | none | verb.parry | 1d6 |
| greatsword | martial | blade | 2d6 | – | slashing | twoHanded | – | – | 1 / 1 | – | – | – | heavy | verb.graze | 2d4 |
| handaxe | simple | axe, thrown | 1d6 | – | slashing | oneHanded | yes | – | 1 / 1 | – | 5 | – | none | verb.cleave | 1d4 |
| greataxe | martial | axe | 1d12 | – | slashing | twoHanded | – | – | 1 / 1 | – | – | – | heavy | verb.cleave | 1d10 |
| mace | simple | impact | 1d6 | – | bludgeoning | oneHanded | – | – | 1 / 1 | – | – | – | none | verb.topple | 1d4 |
| greatclub | simple | impact | 1d8 | – | bludgeoning | twoHanded | – | – | 1 / 1 | – | – | – | none | verb.topple | 1d6 |
| warhammer | martial | impact | 1d8 | 1d10 | bludgeoning | versatile | – | – | 1 / 1 | – | – | – | none | verb.push | 1d6 |
| flail | martial | flexible | 1d8 | – | bludgeoning | oneHanded | – | – | 1 / 1 | – | – | – | none | verb.pry | 1d6 |
| pike | martial | polearm, spear | 1d10 | – | piercing | twoHanded | – | – | 2 / 2 | – | – | – | heavy | verb.receive | 1d6, haftStrike |
| spear | simple | spear, thrown | 1d6 | 1d8 | piercing | versatile | – | – | 1 / 1 | – | 5 | – | none | verb.skewer | 1d4 |
| longbow | martial | launcher, bow | 1d8 | – | piercing | twoHanded | – | – | – | 14 | – | – | longbow | verb.aim | 1d4 |
| light_crossbow | simple | launcher, crossbow | 1d8 | – | piercing | twoHanded | – | – | – | 12 | – | yes | none | verb.skewer | 1d4 |
| sling | simple | launcher | 1d4 | – | bludgeoning | oneHanded | – | – | – | 8 | – | – | none | verb.push | 1d4 |

**The stubs** (rulings 3 and 9; call 3). No items and no `strengthClass`. Every weapon stub carries its W 13 `improvised` die (each W 17 die one size smaller, d4 floor; launchers 1d4). Every stub carries its W 17 `verb`, an M1 verb or one of the 4 data-only stub verbs of call 4. Only the trident and the heavy crossbow carry `srd`, `srdSource` and `adapted` (W 19 as Task 1 amends it); the other stubs' SRD flags are M2.

Weapon stubs, as wave, training, tags, improvised, verb:
- shortsword: M2, martial, blade, 1d4, `verb.vex`;
- sabre: M2, martial, blade, 1d4, `verb.flourish`;
- sickle: M2, simple, blade, 1d4, `verb.hook`;
- battleaxe: M2, martial, axe, 1d6, `verb.cleave`;
- maul: M2, martial, impact, 2d4, `verb.topple`;
- war_pick: M2, martial, impact, 1d6, `verb.puncture`;
- whip: M2, martial, flexible, 1d4, `verb.hook`;
- bolas: Later, exotic, flexible + thrown, 1d4, `verb.topple`;
- glaive: M2, martial, polearm, 1d8, `verb.graze`;
- halberd: M2, martial, polearm + axe, 1d8, `verb.cleave`;
- trident: M2, martial, spear + thrown, 1d4, `verb.hook`; `srd`, `adapted`, `srdSource` "SRD 5.2.1, Weapons table (p. 91): Trident; adapted: one die step lower (9.3, Appendix A)";
- javelin: M2, simple, spear + thrown, 1d4, `verb.pry`;
- shortbow: M2, simple, launcher + bow, 1d4, `verb.vex`;
- hand_crossbow: M2, martial, launcher + crossbow, 1d4, `verb.lunge`;
- heavy_crossbow: M2, martial, launcher + crossbow, 1d4, `verb.puncture`; `srd`, `adapted`, `srdSource` "SRD 5.2.1, Weapons table (p. 91): Heavy Crossbow; adapted: Heavy checks Strength, not Dexterity (10.1)".

Before writing, recheck each stub's die and verb against its W 17 row (the dice above follow W 13 from the W 17 table; a mismatch is fixed from W 17, not here).

Focus stubs (category `focus`, tag `focus`, `improvised` [1d4]), as wave and `focus{tradition, hands}`:
- staff: M2, {any, two}, also `training: simple`;
- orb: M2, {arcane, off};
- rod: M2, {arcane, main};
- tome: M2, {arcane, off};
- holy_symbol: M2, {divine, off};
- tipstaff: M2, {presence, off};
- instrument: Later, {presence, two}.

- [ ] **Step 1: Write the failing tests** (`WeaponContentTests`, on `Catalogue.Content` and `Catalogue.Rules`):
  - `Every_M1_family_matches_W_17` (theory, one row per table row): every family and item field.
  - `Every_M1_family_has_one_mundane_item` (id, slot, size, beltable, tags, name string).
  - `The_stubs_carry_the_listed_fields` (theory over the 22 stubs): the fields above, and no `strengthClass`; no item names the family.
  - `Top_level_group_tags_count_across_waves`: blade 7, axe 4, impact 5, flexible 3, polearm 3, spear 4, launcher 6, thrown 6, focus 7. `bow` and `crossbow` are not counted (Review Focus 4).
  - `The_srd_flags_follow_the_W_19_check`. The 15 M1 families have `srd` and a `srdSource` naming their SRD row; only the longbow, the trident and the heavy crossbow are `adapted`; among the stubs, only those two carry `srd`.
  - `Improvised_dice_follow_W_13` (theory over every weapon family): one size smaller than the largest `dice` entry, d4 floor, 1d4 for launchers; the pike carries `haftStrike`. This pins the review-checklist values of call 6.
  - `No_two_M1_launchers_share_a_verb` (W 17.7: Aim, Skewer, Push).
  - `The_repository_content_keeps_every_W_11_1_verdict` (Review Focus 1, on real records):
    - the sling, the rapier and the longsword are `WrongHand` in the off hand;
    - dagger + handaxe are `None` in either order;
    - pike + dagger is `HandBlocked`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter WeaponContentTests`. Expected: FAIL.
- [ ] **Step 3: Write the content.** Regenerate the hashes with `dotnet run --project src/Sim -- content-hashes`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass. Check `ContentHashes.GenContent` against `main` with `git diff main -- src/Core/Content/ContentHashes.g.cs`: only `Manifest` and `Display` change.
- [ ] **Step 5: Commit** `M1-16a: the 15 M1 weapon families and their items, with wave-gated stubs`.

## Task 7a: The W 21.1 checks, first half (rules 1, 2, 3, 4, 5, 8, 15)

**Files:**
- Create: `src/Core/Validation/Checks/W211Checks.cs` (the `WeaponRecordCheck` base and this half's checks).
- Modify:
  - `src/Core/Validation/StaticChecks.cs:10-31` (6 checks);
  - `content/registry/checks.json` (6 rows, call 6's shape);
  - `tests/Core.Tests/ItemFixtures.cs` (`RepositoryWith`);
  - `src/Core/Content/ContentHashes.g.cs` (regenerate).
- Test: `tests/Core.Tests/W211CheckTests.cs` (new).

**Interfaces:**
- Consumes: Tasks 2–6.
- Produces:
  - `WeaponRecordCheck`; the check classes `OneVerb`, `VerbWave`, `Reach`, `LauncherRange`, `StrainedNamed`, `Improvised`, each with a parameterless constructor and the id `content.W211.<Name>`;
  - `ItemFixtures.RepositoryWith(params (string File, Func<string, string> Edit)[] edits) : ContentSet`.

**The test contract (both halves).** Fixtures load the repository content with files' text replaced, the way `ItemFixtures.Repository` replaces the effects file. The helper asserts that the edited content loads and that `RulesContext.Create` succeeds (Review Focus 5). Each test runs **only the check under test** (`new XCheck().Run(set)`), so a fixture that also trips another W 21.1 check does not matter. It asserts exactly one failure (`Assert.Single`), its check id, its file and its field. The named exceptions are rule 14's all-stubs case (`Assert.Equal(5, …)`) and rule 16's two-case theory. A fixture that adds a verb also adds its `verb.<x>.name` and `verb.<x>.text` strings to `strings/en.json`; one that adds an item also adds `<id>.name`.

- [ ] **Step 1: Write the failing tests** (`W211CheckTests`):
  - `Each_check_is_registered_and_passes_on_the_repository_content` (theory over this half's 6 ids): it is in `StaticChecks.All`, has a row, and `Run(Catalogue.Content)` is empty.
  - **Rule 1:**
    - `Rule_1_a_built_family_without_a_verb_fails` (the mace's `verb` removed; field `$.families[i].verb`);
    - `Rule_1_an_item_with_another_verb_than_its_family_fails` (the mace item says `verb.push`; `$.items[i].weapon.verb`);
    - `Rule_1_runs_over_stubs` (a stub is read like a built family: the battleaxe stub's `verb` removed fails at `$.families[i].verb`).
  - **Rule 2:**
    - `Rule_2_a_family_earlier_than_its_verb_fails` (a fixture `verb.test` of wave `M2`, with its two strings, on the mace family and the mace item);
    - `Rule_2_a_verb_naming_an_unloaded_condition_fails` (Topple's `conditionsUsed` set to `cond.helped`);
    - `Rule_2_counts_core_conditions_as_loaded` (Topple's `conditionsUsed` set to `cond.steeled` passes);
    - `Rule_2_reads_stubs` (the battleaxe stub, wave M2, naming the M1 `verb.cleave`, passes; so does a stub naming the stub verb `verb.hook`; a stub of wave M2 naming a fixture verb of wave `Later` fails).
  - **Rule 3:**
    - `Rule_3_reach_above_reachMax_fails` (the pike's reach set to 4);
    - `Rule_3_minReach_above_reach_fails`;
    - `Rule_3_minReach_2_without_an_improvised_close_attack_fails` (the pike's `improvised` removed; only the Reach check runs);
    - `Rule_3_reach_3_with_minReach_1_fails`.
  - **Rule 4:** `Rule_4_a_two_hander_that_is_not_bulky_is_refused`. A load refusal: the greataxe at size 1 fails at `size`; the greataxe in `mainHand` at size 1 fails at `equip.slot`.
  - **Rule 5** (on the sling, whose only tag is `launcher`; removing `launcher` from the longbow or light crossbow would leave `bow` or `crossbow` alone, a load refusal):
    - `Rule_5_a_launcher_without_range_fails` (the sling item given `reach: 1` instead of `range`);
    - `Rule_5_range_without_the_launcher_tag_fails` (`launcher` removed from `family.sling`);
    - `Rule_5_thrown_without_the_thrown_tag_fails`;
    - `Rule_5_a_stored_attack_ability_is_refused` (`weapon.ability` and `families[i].ability`, load refusals).
  - **Rule 8:**
    - `Rule_8_a_strength_class_with_no_Strained_row_fails` (`naming/greyed_reasons.json` without `StrengthThreshold`);
    - `Rule_8_a_built_family_without_a_strength_class_fails`;
    - `Rule_8_a_threshold_or_training_written_on_a_record_is_refused` (three load refusals).
  - **Rule 15:** `Rule_15_a_weapon_family_without_improvised_fails`, for a built family (the mace) and for a stub (the whip).
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter W211CheckTests`. Expected: FAIL.
- [ ] **Step 3: Implement the base and this half's checks (call 6).** Add the 6 registry rows and regenerate the hashes.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass, including `RepositoryContentTests.Repository_content_loads_and_passes_validation` and `Every_static_check_reads_only_files_a_kind_reads`.
- [ ] **Step 5: Commit** `M1-16a: W 21.1 rules 1-5, 8 and 15 as checks and refusals`.

## Task 7b: The W 21.1 checks, second half (rules 9–16), and the README table

**Files:**
- Create: `src/Core/Items/WeaponPropertyRules.cs`.
- Modify:
  - `src/Core/Validation/Checks/W211Checks.cs` (this half's checks, `SrdAdaptedVerbs`, `SrdVerbs`);
  - `src/Core/Validation/StaticChecks.cs` (5 checks);
  - `content/registry/checks.json` (5 rows);
  - `docs/roadmap/README.md` (a new section "### W 21.1 on the M1 data", after "### CO 20.1 on the M1 data" (:808), holding call 6's table with the columns `# | W 21.1 rule | Kind | Where`; `Kind` is `refusal`, `check`, `refusal + check`, `check + refusal`, `check + deferral` or `deferral`; and the review-checklist note of call 6);
  - `src/Core/Content/ContentHashes.g.cs` (regenerate).
- Test: `tests/Core.Tests/W211CheckTests.cs`.

**Interfaces:**
- Consumes: Task 7a.
- Produces:
  - the check classes `FocusShape`, `AltTypeCap`, `StrictDominance`, `GroupTagFamilies`, `SrdSource`;
  - `W211Checks.SrdAdaptedVerbs`, `W211Checks.SrdVerbs`;
  - `PropertyFacts`, `WeaponPropertyRules.Rule10`, `Rule11`.

**Failure paths** not given by a single record: rule 12 reports at `$.items[i].weapon.altDamageType` of the first item, by id, whose family goes over the cap; rule 14 reports at `$.families[i].tags` of the first family, by id, bearing the short tag, or at `$.families` when no family bears it.

- [ ] **Step 1: Write the failing tests** (`W211CheckTests`, same contract):
  - `Each_check_is_registered_and_passes_on_the_repository_content` gains this half's 5 ids.
  - **Rule 9:**
    - `Rule_9_a_focus_without_a_tradition_fails` (the orb's whole `focus` key removed, since `tradition` is required inside `focus{}`; `$.families[i].focus`);
    - `Rule_9_a_focus_without_a_bash_fails`.
  - **Rule 10:** `Rule_10_on_fixtures`:
    - a bare-number property fails;
    - an always-on `forcedMove` property on a Push item fails;
    - a `charge` (not always-on) `forcedMove` property passes;
    - an always-on `advantage` property on a Push item passes.
  - **Rule 11:** `Rule_11_on_fixtures`:
    - Quickdraw with a type property fails;
    - Quickdraw alone passes;
    - two type properties pass.
  - **Rule 12:** `Rule_12_a_third_alt_type_family_fails` (three M1 items given `altDamageType`; two pass).
  - **Rule 13:**
    - `Rule_13_a_strictly_dominated_family_fails`. A fixture `family.club` (wave M1, simple, tag impact, `verb.topple`, `strengthClass: none`, `improvised` [1d4]) with one item `item.weapon.club` (category weapon, rarity mundane, `mainHand`, size 1, `beltable: false`, `weapon {dice ["1d6"], damageType bludgeoning, hands oneHanded, reach 1, verb verb.topple}`, and its `item.weapon.club.name` string), beside the mace with the mace item made `light`: the club fails at `$.families[i]`;
    - `Rule_13_training_does_not_distinguish`. The same club, `martial`, still fails;
    - `Rule_13_a_different_die_passes`.
  - **Rule 14** (Review Focus 2 and 4):
    - `Rule_14_a_top_level_tag_with_two_families_fails` (the whip stub removed; `flexible`);
    - `Rule_14_subtags_are_not_counted` (`bow` alone on 1 family passes);
    - `Rule_14_counts_stubs_across_waves` (the repository passes only with the stubs: with all stubs removed it reports exactly 5 failures, axe, flexible, polearm, spear and focus, the last at `$.families`).
  - **Rule 16:**
    - `Rule_16_srd_without_srdSource_fails` (theory, two cases: a family, a verb);
    - `Rule_16_an_SRD_adapted_verb_without_adapted_fails` (Topple's `adapted` removed);
    - `Rule_16_an_SRD_adapted_verb_without_srd_fails` (both `srd` and `adapted` removed from Push);
    - `Rule_16_an_original_verb_with_srd_fails` (Skewer given `srd` and a `srdSource`);
    - `Rule_16_adapted_without_srd_fails`.
  - `Every_W_21_1_rule_is_a_refusal_a_check_or_a_named_deferral`. It parses the README section the way `Co201CheckTests.Every_CO_20_1_bullet_is_a_refusal_a_check_or_a_named_deferral` (Co201CheckTests.cs:269-303) does:
    - there are 17 rows, numbered 1–17;
    - every `content.W211.*` id named is in `StaticChecks.All`, and all 11 are named;
    - every row whose Kind contains `deferral` matches `M1-22|D-28|M2|Later`;
    - rows 6, 7, 10 and 11 are deferrals, rows 3 and 12 are `check + deferral`, and row 17 is `Later`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter W211CheckTests`. Expected: FAIL (the new tests only).
- [ ] **Step 3: Implement the rest of call 6.** Add the 5 registry rows and regenerate the hashes. Write the README table, with the ruling 4 note under it: "Rules 6 (guard half) and 7 (counting) run on real records in M1-22; 10 and 11 when property records exist (D-28)", and the review-checklist note.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-16a: W 21.1 rules 9-16, the property-rule fixtures and the README table`.

## Task 8: The weapon queries

**Files:**
- Create: `src/Core/Items/Weapons.cs`.
- Test: `tests/Core.Tests/WeaponQueryTests.cs` (new).

**Interfaces:**
- Consumes:
  - Tasks 2–6;
  - `Inventory.At`, `Inventory.Active`;
  - `WeaponSetSlot(UnitId, WeaponSetId, Hand)` (ItemLocation.cs:50);
  - `Effects.NumberExcludingConditions` (Effects.cs:45);
  - `StatIds.Number(Ability.Strength)`.
- Produces (all `public static` on `Weapons`, which 16b–16d read):
  - `ItemDefinition? Held(RulesContext rules, GameState s, UnitId unit, Hand hand)`: the weapon record in that hand of the unit's active set, or null (empty, or not a weapon). It never throws for a unit without sets; it throws `ArgumentException` for an unknown unit.
  - `FamilyDefinition FamilyOf(RulesContext rules, ItemDefinition weapon)`: throws `ArgumentException` if the item is not a weapon or its family is missing.
  - `ImmutableArray<Ability> AttackAbilities(ItemDefinition weapon)`: `[Dexterity]` if `Range != null`; `[Strength, Dexterity]` if light or finesse; else `[Strength]`.
  - `ImmutableArray<WeaponDice>? DamageDice(RulesContext rules, GameState s, UnitId unit, Hand hand)`: null if `Held` is null. The `versatileDice` only for `Hand.Main` with `Hands == Versatile` and the active set's off hand empty; otherwise `Dice`.
  - `ImmutableArray<WeaponDice>? ThrownDice(ItemDefinition weapon)`: `Dice` if `ThrownRange != null`, else null.
  - `(int Min, int Max)? Reach(ItemDefinition weapon)`: `(MinReach, Reach)` for melee, null for a launcher.
  - `int? Threshold(RulesContext rules, ItemDefinition weapon)`: `rules.Weapons.Threshold(FamilyOf(...).StrengthClass ?? WeaponStrengthClass.None)`.
  - `bool IsStrained(RulesContext rules, GameState s, UnitId unit, ItemDefinition weapon)`: Strength excluding conditions (a `long`, call 7) < the threshold.
  - `const string StrainedReason = "StrengthThreshold"`, and `string? StrengthWarning(RulesContext rules, GameState s, UnitId unit, ItemDefinition weapon)`, which returns `StrainedReason` or null.
  - `ImprovisedAttack Improvised(RulesContext rules, ItemDefinition weapon)`: the family's `Improvised`; throws if absent.
  - `public sealed record UnarmedStrike(int Base, DamageType Type, int Reach)` and `static readonly UnarmedStrike Unarmed = new(1, DamageType.Bludgeoning, 1)`.
  - `bool InertOnMinion(VerbDefinition verb)`: `Kind == Guard || !ConditionsUsed.IsEmpty` (rule 7's half).

- [ ] **Step 1: Write the failing tests** (`WeaponQueryTests`). The rules are `ItemFixtures.Rules(Def(ConditionStrength, "condition", Add("strength", 2)), Def(GearStrength, "gear", Add("strength", 1)))`, as in `CapacityTests.cs:19-34`: the repository content (Task 6's weapons, by `item.weapon.<f>`) plus `ItemFixtures.All` (the shield, by `ItemFixtures.Shield`) plus the Strength effect records. `Catalogue.Rules` has no fixture items or Strength records, so it is not used here. Items are seeded through `ItemFixtures.Seed`.
  - `Attack_abilities_follow_W_20_1` (theory):
    - dagger, rapier, handaxe → [Str, Dex];
    - longsword, greatsword, spear, pike, mace → [Str];
    - longbow, light crossbow, sling → [Dex].
  - `Versatile_is_derived_from_the_off_hand` (W 21.2 test 13):
    - a longsword alone in main → [1d10];
    - longsword + shield → [1d8];
    - warhammer alone → [1d10];
    - spear alone → [1d8];
    - greatsword → [2d6];
    - dagger + handaxe: the main gives [1d4] and the off gives [1d6] (never versatile);
    - an empty main gives null.
  - `Thrown_dice_are_the_one_handed_dice`: dagger [1d4], handaxe [1d6], spear [1d6]; longsword and longbow null.
  - `Reach_and_minimum_reach`: pike (2, 2), longsword (1, 1), longbow null.
  - `Strained_reads_Strength_excluding_conditions` (W 21.2 test 12):
    - a greatsword at Str 0 is strained;
    - Str 0 plus a +2 condition is still strained;
    - Str 1 is not;
    - Str 0 plus +1 gear is not. This InlineData is named `..._pending_owner_question_a` and carries a comment: it flips if the owner picks AR 7.1's "no gear" Strength (call 7).
  - `Strength_thresholds_by_class` (Review Focus 3; theory):
    - heavy: Str 1 not strained, Str 0 strained;
    - longbow: Str 0 not strained, Str −1 strained;
    - none: the longsword at Str −3 not strained.
  - `The_Strained_warning_is_StrengthThreshold_and_never_a_CommandError`: the warning is `"StrengthThreshold"` when strained and null otherwise; `Enum.IsDefined(typeof(CommandError), "StrengthThreshold")` is false; a greyed row with id `Weapons.StrainedReason` exists.
  - `Improvised_and_unarmed_profiles` (data half of W 21.2 test 16):
    - greatsword [2d4], not a haft strike;
    - pike [1d6], haft strike;
    - longbow [1d4];
    - longsword [1d6];
    - `Unarmed` = (1, Bludgeoning, 1).
  - `Held_reads_the_active_set` (edge holders):
    - the main and off weapons of set A;
    - after folding `WeaponSetsSwapped`, set B's;
    - an empty hand gives null;
    - a shield in off gives null for `Hand.Off`;
    - an enemy with no items gives null, without throwing;
    - an unknown unit throws.
  - `Condition_and_guard_verbs_are_inert_on_minions`: topple, parry and receive are true; the other 8 are false.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter WeaponQueryTests`. Expected: FAIL.
- [ ] **Step 3: Implement call 7.**
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-16a: the weapon queries: attack abilities, versatile and thrown dice, reach, Strained warning, improvised and unarmed`.

## Task 9: W-17, the one-die rule and the band value

**Files:**
- Create: `src/Core/Items/MonsterWeapons.cs`.
- Test: `tests/Core.Tests/MonsterWeaponTests.cs` (new).

**Interfaces:**
- Consumes: Task 2's `RowDieSides` and rates; Task 5's `WeaponDefinition`; `IntMath.FloorDiv`.
- Produces (all `public static` on `MonsterWeapons`, which M1-22 reads):
  - `int SmallerDie(int sides)`: 12→10→8→6→4, and 4 stays 4. Throws for any other value.
  - `int Die(WeaponsTuning tuning, WeaponDefinition weapon, int level, bool minion, bool offHandEmpty)`: `min(max Sides of the grip's dice, RowDieSides(level))`, then `SmallerDie` if `minion`. The grip's dice are `VersatileDice` when `Hands == Versatile` and `offHandEmpty`, else `Dice` (call 8).
  - `long BandEvPermille(WeaponsTuning tuning, int level, int dieSides, int flat, string? verb, bool dexterityRolled, bool selfAdvantage, int strength, int hitPermille)`, per call 8:
    - the flat term `flat × 1000`;
    - Exploit only when `dexterityRolled`, `ExploitDiceAt(level)` dice, at `ExploitAdvantageRateSelfPermille` if `selfAdvantage`, else `ExploitAdvantageRatePermille`;
    - the second target when `verb` has a `SecondTargetRatePermille` entry;
    - Graze when `verb == "verb.graze"`, `!dexterityRolled` and `strength > 0`.

    It throws `ArgumentOutOfRangeException` for `hitPermille` outside 1..1000. `hitPermille` is read only by Graze; the non-Graze tests pass 650.
  - `bool FlatOk(int flat)`: flat ≥ 0 (rule 6's first half).
  - `bool InBand(long evPermille, long lowPermille, long highPermille, int level, bool minion, int dieSides, int flat)`: inside the band inclusive, or the W-17 waiver (`level == 0 && minion && dieSides == 4 && flat == 0 && evPermille == 2500`; call 8).

- [ ] **Step 1: Write the failing tests** (`MonsterWeaponTests`). Weapons are read from `Catalogue.Rules`:
  - `One_die_is_the_smaller_of_weapon_and_row` (theory; `offHandEmpty` false unless stated):
    - pike L1 → 4;
    - warhammer L4 → 8;
    - greataxe L10 → 12;
    - greatsword L10 → 6 (one die, the largest of 2d6);
    - longsword L7 with a shield → 8; longsword L7 two-handed (off hand empty) → 10 (W 17.1);
    - longsword L4 two-handed → 8 (row-capped);
    - dagger L12 → 4;
    - sling L0 → 4.
  - `Minions_roll_one_size_smaller_with_a_d4_floor` (W 21.2 test 25):
    - longsword L2 minion → 4 (W:1365-1368);
    - dagger L0 minion → 4;
    - greataxe L4 minion → 6;
    - spear L1 minion → 4.
  - `Band_EV_matches_the_W_15_1_worked_checks` (W:1341-1364):
    - pike soldier, d4 flat 2, Str → 4500;
    - sling marksman L1, d4 flat 2, Dex → 5125;
    - L0, d4 flat 1, Dex → 4125;
    - dagger minion L1, d4 flat 0: Str → 2500, Dex → 3125.
  - `Band_EV_prices_second_targets_Graze_and_self_advantage`:
    - Skewer d4 flat 0 Str → 3250;
    - Cleave d6 flat 0 Str → 4900;
    - Graze d6 flat 1 Str 3 hit 650 → 6115 (3500 + 1000 + FloorDiv(3 × 350 × 1000, 650) = 1615);
    - Graze at Str 0 → 4500;
    - a Dex-rolled Graze adds nothing;
    - self-advantage Dex d4 flat 0 → 5000 (the Aim or Lunge rate, which M1-22 sets for those kits);
    - Exploit scales with level: Dex d4 flat 0 at L5 → 2500 + 2 × 625 = 3750; at L9 → 2500 + 3 × 625 = 4375;
    - hit 0 throws.

    All oracles above are at level 0–4 unless stated.
  - `A_negative_flat_fails_rule_6`: `FlatOk(-1)` is false; `FlatOk(0)` is true.
  - `Band_membership_and_the_level_0_waiver`. Fixture bands, in permille (W 15.1: target ±15%):
    - L0 minion band 1487–2013: Str d4 flat 0 at 2500 → true (waiver); Dex d4 flat 0 at 3125 → false (no waiver with Exploit); d4 flat 1 at 3500 → false;
    - L1 minion band 1912–2588: Str 2500 → true; Dex 3125 → false;
    - L1 soldier band 3442–4658: pike 4500 → true.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter MonsterWeaponTests`. Expected: FAIL.
- [ ] **Step 3: Implement call 8.**
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`, then `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`. Expected: all tests pass, and AnalyzerSmoke reports `error DUN001` (the analyzers are live). Core builds with 0 analyzer warnings.
- [ ] **Step 5: Commit** `M1-16a: W-17 one-die derivation and band value (W 15.1), on fixtures`.

## Task 10: Docs, roadmap evidence, carries and owner notes

**Files:**
- Modify:
  - Step 0 (call 11): `src/Core/Abilities/AbilityRules.cs:275`, `AbilitiesKind.cs:19, :101`, `AbilityDefinition.cs:47, :57`, `AbilityUse.cs:281`, `src/Core/Queries/Threat.cs:61`, `tests/Core.Tests/AbilityRecordTests.cs:151`;
  - `docs/superpowers/specs/2026-11-17-weapons-design.md` (W 20.1, 21.1, 22);
  - `docs/superpowers/specs/2026-11-16-items-inventory-design.md` (12.3 :1328 and :1333; 12.10 :1547; ruling 8);
  - `docs/effects-vocabulary.md:379, :398`;
  - `docs/roadmap/m1-vertical-slice.md` (M1-16 at :744-812; :550; the carry lists of M1-17, M1-22, M1-37 and M1-39);
  - `docs/roadmap/README.md` (:521; the open decisions; a new "M1-16a notes for owners" after :807; the next-step line at :878).
- Test: `AbilityRecordTests` (Step 0). Run the full verification at the end.

- [ ] **Step 0: The `onHit` re-carry (call 11).** Change `AbilityRecordTests.A_reserved_cost_is_refused_naming_its_step`'s InlineData (:151) to `("onHit", "M1-16b")`; run `dotnet test tests/Core.Tests --filter AbilityRecordTests`: FAIL. Make call 11's message and comment edits; re-run: PASS. Run `dotnet test Dungeon.sln`: all pass. Commit `M1-16a: onHit and the other M1-16 texts name their sub-step`.
- [ ] **Step 1: Amend W,** marking each change **(M1-16a, owner 2026-12-05)** or **(M1-16a plan call N)**:
  - **20.1:**
    - `strengthClass` is removed from the `weapon{}` example (W:1876; call 3), and the weapon bullet's "`strengthClass` is `heavy`, `longbow` or `none`" sentence (about W:1889-1890) moves to the family bullet;
    - the family record gains `verb`, `improvised {dice, haftStrike}`, `focus{tradition, hands}` on focus stubs, `srd`, `srdSource` and `adapted`; an adapted record's reason is written in its `srdSource`;
    - verb records gain `optional` (ruling 7); `text` lives in the strings table (`<id>.text`), and `hook` arrives with 16c (call 4); the verb fields other than `kind`, `wave`, `srd`, `srdSource` and `adapted` are provisional until 16c / 16d (call 4);
    - `defaultMonsterProfile` waits for M1-22;
    - `modes` are deliveries (`melee`, which includes reach, `thrown` and `launcher`).

    The `effectKinds` sentence is **not** amended (owner question (c)).
  - **21.1:**
    - rules 1, 2 (its family-wave half) and 15 read every weapon family, stubs included; rule 8 reads built-wave families; stubs are catalogue entries for rule 14 (call 3; ruling 9);
    - rule 16's adapted list points to 19;
    - a pointer to the README table.
  - **22:** "The M1 data ships wave-gated stub records for every M2 and Later family (ruling 3)."

  W 6.4 is **not** amended: whether M1-16 drops 6.4 from its Implements list (RM:750) is owner question (e) (critique A5).
- [ ] **Step 2: Record the ITEMS amendments** (call 2; W-6; ruling 8). Each is marked "(M1-16a, owner 2026-12-05)":
  - 12.10: the longsword example's `equip.slot` becomes `mainHand` (:1547);
  - 12.3 `tags[]` row (:1328): "a weapon is light by its `weapon.light` field (M1-16a); chassis tags are refused";
  - 12.3 `equip.slot` row (:1333): "`either` is not used by any category (M1-16a)".
- [ ] **Step 3: `effects-vocabulary.md`:** `onHit` becomes M1-16b (:379, call 11); the M1-16 row (:398) points its verb hooks to M1-16c and its `rollMode` to M1-16b.
- [ ] **Step 4: Update the roadmap M1-16 section:**
  - **A "Split (owner answer 1, 2026-12-05)" list.** 16a, 16b, 16c and 16d, each with its contents and its Done-when share, from the synthesis §2 table, with one correction (critique A7): W 21.2 tests 3 ("Exploit ... on reactions") and 31 ("turn ids across reactions") go to **16d**, since weapon reactions arrive there.
  - **Done-when evidence:**
    - **Box 2** is ticked with: "M1-16a: `W211CheckTests`, `WeaponRecordTests`, `FamilyRecordTests`, the README W 21.1 table; rule 6's guard half and rule 7's counting run on real records in M1-22, rules 10 and 11 when property records exist (owner answer 4, D-28). Partial halves, each a named deferral in the table: rule 3's property-raised reach and rule 12's property type choice (D-28), rule 6's Precision term (16b, test 4), rule 10's focus verb (M2)."
    - **Boxes 1 and 3** stay open. Under box 1, list 16a's share: tests 12, 13 (data), 15 and 25 (pure) and 16 (data), naming `WeaponQueryTests` and `MonsterWeaponTests`.
  - **The wording fix.** RM:783 and RM:550 become "Push on reactions (Topple never fires on a reaction, W 7.2 rule 3; CO:2091-2092)".
  - **Carries,** by name, into the owning section's carry list:
    - **M1-16b:**
      - the attack command (Q2) and the opener and targeting machinery reuse (critique B6);
      - the derived ability choice;
      - the min-1-per-part question (critique C1);
      - Exploit and `turnId`;
      - ranged in melee, thrown, Loading;
      - Strained disadvantage;
      - unit training and proficiency (Q7; critique C7), and the W 10.1 versus AR Strength question (call 7);
      - improvised, unarmed and haft attacks;
      - own-turn reach and `minReach`;
      - the attacks-per-action counter and its six `ActionsUsed` readers (critique A3);
      - `weaponAttack: true` (critique B3);
      - `AttackDeclared` and `ExploitApplied`, with their quiet client cases and `CommandLog` allow-lists (critique B5);
      - `onHit`, `missedBy`, `attackAgainstOther` (critique B2);
      - W 21.2 test 4 (Precision on, by a tuning fixture), with the Precision term of `BandEvPermille`, and the runtime half of test 15;
      - attacks read `Unit.ActiveSet` (the M1-15b carry);
      - a weapon die-count bound at `.dice[i]` that keeps Exploit and crit doubling inside the M1-11 damage-part bound of 20 dice (code-carries §7);
      - the ability-choice seam reads the true state; party knowledge is M1-34 (synth §4).
    - **M1-16c:**
      - the verb pipeline steps 6, 9, 10 and 12, and `VerbFired`;
      - `hook` ids;
      - the opt-out input for Push, Topple and Cleave (ruling 7);
      - the provisional verb fields of call 4 (trigger, modes, preview hint, policy, `ownTurnOnly`, `optional`, `effectKinds`), reshaped if the 16c answers need it;
      - Nick and the attack counter (cross-spec B9);
      - the hand swap and its ITEMS 18.1 row (cross-spec B10);
      - the Cleave anchor (critique C6);
      - Graze's damage path (critique C5);
      - Skewer test 19, and Skewer's SK-2 next-square rule (synth §4);
      - Shove's Prone does not share Topple's count (N2, synth §4);
      - the secondary-target F1 / boss-group guard (B11, synth §4);
      - Topple's Prone as the first real Prone source, and the verb-moved mark (the M1-13a and M1-13b carries);
      - the opener and `turnId` (Q8): settled by RR10 4.1 except Aim and Lunge on the opener (critique D1).
    - **M1-16d:**
      - per-holder reach and threat (the `Threat.cs:61` comment);
      - the OA weapon choice and the `leaveZone` record (critique A4: `OpportunityRecordTests.cs:40, :59-63`; a record storing `resolve.attack` against rule 5);
      - Receive and its exemptions (critique B4, C3, C4);
      - the Parry window (cross-spec B1), and whether Parry's "melee attack roll" includes reach attacks and monster melee at-wills (critique C8);
      - the held-event set, its DTO and the digest if an ask-me Parry suspends after `AttackDeclared` (critique B5; `MoveFramePersistenceTests`, the `StandTests` guard);
      - `effects-vocabulary.md:382` (`nonMinion`) and the AB 7.3 named exception that goes with the Parry window (critique B8);
      - W 9.5 settles Q4's launcher case; unarmed threat is an amendment (critique D3);
      - W 21.2 tests 3 and 31 (critique A7);
      - Push on reactions with the segment end;
      - the move frame and its hardening;
      - `nonMinion` (critique C10: needs owner sign-off to move it from M1-22; 16a ships it as data with no reader).
    - **M1-17:**
      - Pry against the shield bonus; the shield bash mode;
      - armour family `training`, `wave`, `strengthClass` (`heavyPlus`) and `verb` (`averb.*`) share the family record; 16a's new-key refusal, `WeaponStrengthClass` and the `verb.*`-only resolve are weapon-only (call 3).
    - **M1-22:**
      - rule 6's guard half and the band on real rows, with the ENM 6.2 band table;
      - rule 7's counting;
      - `defaultMonsterProfile`;
      - the monster at-will ↔ item link (cross-spec B4);
      - monsters are bound by Strength thresholds at authoring (W:1142);
      - improvised attacks for monsters at the enemies 15.5 −30% (W:1269);
      - `selfAdvantage` set for kits with Aim, Lunge or another own advantage source (call 8);
      - the W 21.2 test 10 exceptions with no M1 content (hand-crossbow `pointBlank`, Seeking; Downed, Asleep and Blinded) and the shared minion slot, as named deferrals (to M2 where the content is M2) (critique A7).
    - **M1-37 / M1-39:** the SRD 5.2.1 statement is visible in the shipped build, from the text `CreditsTests` checks (call 9; ruling 10).
    - **D-28 (the property-engine step):** rules 10 and 11 on real property records; rule 3's property-raised reach; rule 12's property type choice.
    - **M2:**
      - the stubs' dice and items, and the SRD flags of the stubs other than the trident and heavy crossbow;
      - the behaviour of Hook, Vex, Flourish and Puncture (16a ships them as data-only stub verb records);
      - focus items with `focusVerb`;
      - condition records' `wave` for rule 2 (critique B7);
      - W 21.2 test 30 (staff);
      - test 6 (Topple and the rider save slot; riders are M2);
      - "W 11.2 grips beyond the blocked off hand", re-carried explicitly (the buckler is M2; critique B8).
    - **Test 20** (the shift path) is recorded as covered by M1-13b's `ForcedPlanTests.cs:198, 240, 252, 272`.
  - **Roadmap gaps** (critique B7, cross-spec S1). No step builds:
    - the M1 property engine (Thunderous, Forestroke, Quickdraw, Parrying, Lunging, Kiter's Step, Ricochet, Long Haft, Far-flight, Converted, Edge, the M1 verb signatures);
    - the M1-wave W 21.3 simulator reports (damage per round by family, verb trigger rate, lockout watch, Receive stalls, swaps per fight);
    - a `wave` on condition records.
- [ ] **Step 5: README:**
  - **:521:** "push and Topple on reactions" becomes "Push on reactions (Topple never fires on one, W 7.2 rule 3)".
  - **Open decisions:**
    - a struck row ~~D-26~~ "Weapon SRD 5.2.1 check before any weapon or verb record (W header, 19) — **Resolved 2026-12-05 (M1-16a):** checked, rulings 5–7, W 19.1";
    - **D-27** "The SRD 5.1 attribution for rarity names (W 19, W-14): add it beside the 5.2.1 statement, or not, given SRD 5.2.1's 'no other attribution' request" (ruling 11, call 9); an open decision, ruled by the owner as above;
    - **D-28** "The property-engine step: no roadmap step builds the M1 property records; W 21.1 rules 10 and 11 (and the property halves of rules 3 and 12) wait for it" (critique B7).
  - **The "M1-16a notes for owners" section,** following the 15b pattern:
    - rulings 1–7;
    - calls 1–11;
    - the record shapes, with the provisional verb fields (call 4);
    - the stub model (ruling 9), and the "built-wave" reading of rule 8;
    - Stub verbs (M2/Later) ship as data-only records so rule 1 runs over every family (plan call 4);
    - `either` retired (ruling 8);
    - the versions line (rules 12, save 15; content hashes regenerated; `genContentHash` unchanged);
    - the golden list from call 10, with "unchanged" evidence;
    - the owner questions:
      - (a) W 10.1 Strength with gear, against AR 7.1 without (call 7; cross-spec B2; the AB 7.2 weapon-Strained row);
      - (b) "Receive" has no approved-final name row (`naming/name_list.json:5544` is a rename row; cross-spec N1);
      - (c) the `effectKinds` list: six M1 verbs (Topple, Cleave, Skewer, Nick, Aim, Graze) declare none of W 20.1's 10 example kinds, so rule 10's copy rule is blind for them. Add kinds such as `condition`, `secondTarget` and `extraAttack`, or accept the blind spot;
      - (d) CO 18.4 and CO:2088-2092 still word Topple as automatic (ruling 7), for the conditions owner;
      - (e) drop W 6.4 from M1-16's Implements list (RM:750): no M1 code reads it (critique A5);
      - (f) C9: how W 21.2 items naming non-M1 content (Vex, Executioner's Stroke, Notched, Thunderous, Hook, Keep Back, Kiter's Step, Ready Shot, Settled Aim, the staff, the hand crossbow, the shared minion slot) count toward Done-when box 1;
      - (g) the M1-15b ruling 4 contradiction (a mid-fight pickup goes to the spare set: ITEMS 7.1 against AB 7.2 and ENM 15.8), live once real weapon records ship (code-carries §7).
  - **The next-step line:** "M1-16b (the weapon attack), once M1-16a is merged."
- [ ] **Step 6: Run** all of these:
  - `dotnet test Dungeon.sln`;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental`, which must give 0 warnings;
  - `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`, which must report `error DUN001`;
  - `dotnet run --project src/Sim -- content-hashes` and `dotnet run --project src/Sim -- stream-handles`, then `git diff --exit-code -- src/Core/Content/ContentHashes.g.cs src/Core/Random/StreamHandles.g.cs`, which must exit 0 (no drift);
  - `git diff main --stat -- tests/Core.Tests/CombatScenarioTests.cs tests/Core.Tests/DamageReplayTests.cs tests/Core.Tests/ContestReplayTests.cs tests/Core.Tests/DecisionTests.cs tests/Core.Tests/OpenerTests.cs tests/Core.Tests/RunStreamsTests.cs src/Core/Persistence src/Core/State src/Core/Engine src/Core/Combat src/Core/Abilities/Resolution.cs`, which must be empty. Paste it into the PR as the "goldens unchanged" evidence, with the Task 5 Step 0 `WeaponSetVerdictTests` diff.
- [ ] **Step 7: Commit** `M1-16a: docs, roadmap evidence, carries and owner notes`.
