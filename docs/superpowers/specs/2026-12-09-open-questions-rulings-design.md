# Open Questions Rulings: Design (M1-15b and M1-16a owner questions; roadmap decisions D-02, D-25, D-27, D-28)

Date: 2026-12-09
Status: Approved, 2026-12-09. The client accepted the lead recommendations for these questions on 2026-12-09.
Parents: the open decisions table of the roadmap index
(`docs/roadmap/README.md` lines 146-184), the M1-15b notes for owners
(lines 655-809), the M1-16a notes for owners (lines 811-934),
`docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md` and
the approved designs they cite. Abbreviations as in the roadmap index
(section "Reading design references"); NP appendix is
`2026-11-24-naming-pass-name-list.md`.

Marker used in owning designs: **(agreed 2026-12-09, open questions ruling n)**, where n is the ruling's number below.

How the rulings were made: the lead read each question against the
designs and the code on main (commit `b266a6e`, after M1-16a merged) and
recommended one answer; the client accepted all of them on 2026-12-09.
Ruling 14 rests on a check of the SRD 5.2.1 text, made the same day
(1.13). Details the client's answers leave open are marked **(lead's
call)** and listed in 8; they were not put to the client separately.

Numbering: rulings 1 to 15 follow the order the questions were put.
**Item 11 (M1-16a owner question (g): where a mid-fight pickup goes,
ITEMS 7.1 against AB 7.2 and ENM 15.8) is not ruled here**; it is under
research, and its number is kept free. Sections 2 to 5 are left out on
purpose, so that the change rows (6), Told plainly (7) and Lead calls
(8) have the same numbers as in the earlier rulings records.

Where to look: all line numbers refer to main at `b266a6e`.

---

## 0. Summary

| # | Question (source) | Ruling | Built by |
|---|---|---|---|
| 1 | Strained threshold Strength, with or without gear (M1-16a (a)) | With gear, excluding conditions, as pack capacity. W 10.1 wins; AR 7.1 is amended to match | M1-16b (weapons), M1-17 (armour) |
| 2 | "Receive" has no approved-final name row (M1-16a (b)) | Add one; the name list is exported from the NP appendix, so the row goes there | The next step that touches naming (OQ-6) |
| 3 | Six M1 verbs declare no effect kind (M1-16a (c)) | Add kinds (`condition`, `secondTarget`, `extraAttack`, and one for Graze) so W 21.1 rule 10's copy rule sees all six; W 20.1 amended | M1-16c (data), M1-16e (rule 10 on real records) |
| 4 | CO words Topple as automatic (M1-16a (d)) | CO 18.4 amended: Topple is optional, on by default (M1-16a ruling 7) | Text only |
| 5 | W 6.4 in M1-16's Implements (M1-16a (e)) | Dropped; it moves to the step that first reads it, M2-G4 (**lead's call** on the step) | M2-G4 |
| 6 | W 21.2 items naming non-M1 content (M1-16a (f)) | They do not count toward M1-16 Done-when box 1; each carries to its own wave | Each item's own step |
| 7 | Does the W-17 level 0 waiver cover verb terms? (M1-16a (h)) | Yes: the whole weapon at d4 flat 0, verb terms included; Exploit is never waived | M1-22 |
| 8 | Pickup merging into stacks on an over-capacity belt (M1-15b, ITEMS) | Keep as built: the merge still happens | Built (M1-15b) |
| 9 | Do conditions deny pickup? (M1-15b, conditions) | Incapacitated and Surprised deny the free interaction (pickup now; Hand over and Take from Downed in M2); `denies` gains it | M1-25 at the latest (**lead's call**) |
| 10 | Pickup of a failsafe in combat (M1-15b, ITEMS and CN) | Refused, as CN 14.5 | M1-25 at the latest (**lead's call**); tested by M2-03 |
| 12 | D-28: which step builds the property engine? | A new step, **M1-16e Weapon property engine**, after M1-16d and before M1-22 | M1-16e |
| 13 | D-25: does M1 ship the party's flee? | No: the M1 solo run is win or die. The flee-pile rows wait for M2, in a new step **M2-25 Party flee** (**lead's call**: no M2 step fits) | M2-25 |
| 14 | D-27: the SRD 5.1 attribution for rarity names | None. The six rarity names appear in SRD 5.2.1, so only the 5.2.1 statement ships. The condition is met (1.13) | Built (M1-16a `CREDITS.md`) |
| 15 | D-02: the SRD 5.2.1 check of class wording | Confirmed required, not a choice; a Done-when box of M1-19 | M1-19 |

---

## 1. Rulings

### 1.1 Ruling 1: Strained reads Strength with gear

The weapon and armour Strength thresholds read Strength **with gear
counted and conditions excluded**, as pack capacity does (ITEMS 5.4).
W 10.1 already says "excluding conditions" and M1-16a built
`Weapons.IsStrained` that way (README line 888); AR 7.1's "(no
conditions, no gear)" changes to match. No M1 gear changes Strength, so
nothing plays differently. Source: README lines 908-910; W 10.1; AR 7.1;
ITEMS 5.4.

### 1.2 Ruling 2: a final name row for Receive

"Receive" gets its own approved-final row. Today the only row is the
rename row `weapons:15` ("Set", renamed → Receive) at
`content/naming/name_list.json` lines 5538-5546. That file is generated
from the NP appendix (`NameListExporter`, with a drift test), so the row
is added to NP appendix B.8 and the JSON is regenerated (OQ-6, OQ-7).
Source: README line 911.

### 1.3 Ruling 3: effect kinds for the six blind verbs

W 20.1's closed list of effect kinds gains `condition`, `secondTarget`
and `extraAttack`, plus `missDamage` for Graze (**lead's call**). The
verbs declare: Topple `condition`; Cleave and Skewer `secondTarget`;
Nick `extraAttack`; Aim `advantage` (it counts as advantage for
Exploit, W 6.3; **lead's call**); Graze `missDamage`. W 21.1 rule 10's
copy rule can then see every M1 verb. The per-verb `effectKinds` stay
provisional until M1-16c and M1-16d (W 20.1). Source: README lines
912-914; W 20.1 (lines 2001-2019); `content/items/verbs.json`, where
these six declare none today.

### 1.4 Ruling 4: Topple is optional in CO

CO 18.4's Prone entry (lines 2088-2092) is amended so Topple reads as
the optional verb M1-16a ruling 7 made it: on by default, declined by
the opt-out input (M1-16c). Its bounds are unchanged. Source: README
line 915; W 7.1 (lines 666-669).

### 1.5 Ruling 5: W 6.4 leaves M1-16

W 6.4 (Dexterity parity) is dropped from M1-16's Implements list. No M1
code reads it: its targets are measured by "the M2 parity run" (W 6.4,
"Pending" paragraph). It moves to M2-G4, whose Done-when already reads
the parity verdicts (**lead's call** on the step). W 6.4 itself is not
amended. Source: README line 916; m1-vertical-slice.md line 750.

### 1.6 Ruling 6: non-M1 W 21.2 items do not count for M1-16

W 21.2 items that name non-M1 content do not count toward M1-16
Done-when box 1. Each carries to its own wave: Vex, Hook, Executioner's
Stroke, Ready Shot, the staff and the hand crossbow to M2 (W 7.1, 18.2,
18.3, 17); Notched to Later (W 21.1 rule 17). Four names in the list are M1
wave in the designs, and carry to M1-16e instead (7 item 4): Thunderous
(W 18.3) and Kiter's Step (W 18.2) are M1 properties, and Keep Back and
Settled Aim are verb signatures (W 18.4), which D-28 counts as M1.
Test 31's shared minion slot stays an M1-22 carry. Source: README lines
917-919; W 21.2 (lines 2126-2162).

### 1.7 Ruling 7: the level 0 waiver covers the whole weapon

The W-17 waiver (W 15.1: a level 0 minion "rolls d4 with flat 0 and
passes the band") covers the whole weapon at d4 flat 0, verb terms
included (a Cleave or Skewer second target, Graze). **Exploit is never
waived**, so a Dexterity-rolled level 0 minion still fails its band (the
light crossbow minion). M1-22 changes `MonsterWeapons.InBand`, and the
pinned test
`MonsterWeaponTests.A_level_0_Strength_spear_minion_at_d4_flat_0_is_not_waived_pending_owner_question_h`
(line 132) flips there. Source: README lines 922-929; W 15.1 (lines
1319-1322, 1391-1396); ENM 5.4 (lines 303-305).

### 1.8 Ruling 8: an over-capacity belt still merges

Keep as built: on a belt that is over capacity, pickup still tops up
matching stacks, because belt capacity counts stacks and a merge adds
none; only the free-slot step is skipped. Retrieve still refuses
`OverCapacity`. `PickUpTests.An_over_capacity_belt_still_takes_doses_into_matching_stacks`
stays. Source: README lines 739-745; ITEMS 7.1 (line 500), 6.2.

### 1.9 Ruling 9: Incapacitated and Surprised deny free interactions

An Incapacitated unit (Stunned, Held, Asleep, Frozen, Petrified, and in
M2 Downed and Banished) and a Surprised unit have no free interaction:
no pickup now, and in M2 no Hand over or Take from a Downed ally. The
condition `denies` field (CO 7.2) gains a free-interaction denial.
Whether the parents of Incapacitated each declare it or inherit it
through `implies` is the building step's call; the lockout test still
reads only the action and bonus action (**lead's call**).
`PickUpTests.A_stunned_unit_can_pick_up_in_M1` (line 315) flips in the
step that builds it, M1-25 at the latest (**lead's call**). Source:
README lines 746-750; CO 7.2 (lines 547-548), 18.2 (lines 1751-1770).

### 1.10 Ruling 10: no failsafe pickup in combat

Pickup refuses a failsafe (category `talisman`) in combat, `InCombat`,
matching CN 14.5 ("the phial changes place only out of combat") and
Retrieve's check. Unreachable in M1 (no failsafe content); built with
ruling 9 and tested with the phial in M2-03. Source: README lines
751-754; CN 14.5 (lines 1128-1137); ITEMS 7.1 (lines 500-503).

### 1.11 Ruling 12: M1-16e builds the property engine (D-28)

A new roadmap step, **M1-16e Weapon property engine**, after M1-16d and
before M1-22, builds the M1 property records (Thunderous, Forestroke,
Quickdraw, Parrying, Lunging, Kiter's Step, Ricochet, Long Haft,
Far-flight, Converted, Edge, the M1 verb signatures; W 18), W 21.1
rules 10 and 11 on real records, rule 3's property-raised reach and
rule 12's property type choice. The name follows M1-16's lettered
split (owner ruling 1 of 2026-12-05). Source: README line 182;
m1-vertical-slice.md lines 858-863, 935-937, 951-954.

### 1.12 Ruling 13: M1 ships no party flee (D-25)

The M1 solo run is win or die: no flee command, and `CombatEndReason`
keeps only `Win`. The rows that need a flee wait for M2: the
`claimed` → `pile` row of ITEMS 18.1, the flee clause of ITEMS 7.1 and
19.2, and the flee pile of ITEMS 9. No M2 step names flee, so
`m2-full-run.md` gains **M2-25 Party flee** (**lead's call**). Source:
README line 179; ITEMS 7.1 (line 500), 9 (lines 714-716), 18.1 (line
1980), 19.2 (lines 2272-2273); MAIN 4.3 (lines 240-242).

### 1.13 Ruling 14: no SRD 5.1 attribution (D-27)

No SRD 5.1 statement ships; only the SRD 5.2.1 statement does, which
`CREDITS.md` already carries word for word. The ruling was conditional
on SRD 5.2.1 using the rarity names, and it does. The check, made
2026-12-09 on the official PDF
(`https://media.dndbeyond.com/compendium-images/srd/5.2/SRD_CC_v5.2.1.pdf`,
listed at `https://www.dndbeyond.com/srd`): the Magic Items chapter,
"Magic Item Rarity" (pp. 205-206), says "Every magic item has a rarity"
and gives the table "Magic Item Rarities and Values": Common, Uncommon,
Rare, Very Rare, Legendary, Artifact. Item type lines use the same names
("Wondrous Item, Uncommon"; "Dragon Orb / Wondrous Item, Artifact").
SRD 5.2.1's legal page (p. 1) asks: "Please do not include any other
attribution to Wizards or its parent or affiliates other than that
provided above." The **condition is met, so the ruling stands
unconditionally**. `CreditsTests.The_credits_add_no_other_Wizards_attribution`
now pins the ruled state. Source: README line 181; W 19, W-14; ITEMS
12.5; MAIN 2.

### 1.14 Ruling 15: the D-02 check is required (D-02)

The SRD 5.2.1 check of class wording (Patch Up, Onslaught, Extra
Attack, Shove) is a required task before any class record is written,
not a choice. It becomes a Done-when box of M1-19, which already lists
D-02 as a precondition (line 1038). The crit-wording half was done for
M1-09 on 2026-11-27 (M1-09 plan, "D-02: the SRD 5.2.1 crit check"), so
the row now blocks M1-19 only. Source: README line 156.

---

## 6. Change rows

Rows OQ-1 to OQ-40 (OQ = open questions ruling change row) list every
edit. Each design edit carries the marker. A row marked **(lead's
call)** puts into the documents a call listed in 8. The owner applies
the code and test rows in the step named; the document rows can be
applied on one follow-up branch.

| Row | Target | Change | Ruling |
|---|---|---|---|
| OQ-1 | W 10.1, the Strength bullet (lines 1153-1154) | "The threshold reads **Strength excluding conditions**" → "reads **Strength with gear counted, excluding conditions**"; keep the reason and "(as capacity does, items design 5.4)" | 1 |
| OQ-2 | AR 7.1, `IsStrained` bullet (lines 600-603); AR 17.2, Requirements bullet (lines 1635-1636) | "(no conditions, no gear)" → "(gear counted, no conditions; as weapons 10.1 and items design 5.4)". 17.2: "no gear or condition Strength" → "gear Strength counted, condition Strength not" | 1 |
| OQ-3 | `m1-vertical-slice.md`, M1-16b carries (lines 876-877); M1-17 Delivers (lines 969-983) | M1-16b: "the W 10.1 versus AR Strength question (call 7; README owner question (a))" → "the Strained Strength (with gear, excluding conditions; open questions ruling 1)". M1-17: add "armour `IsStrained` reads Strength with gear, excluding conditions (AR 7.1; open questions ruling 1)" | 1 |
| OQ-4 | NP appendix B.8 (header line 631, "(173)"; the list ends before line 807); appendix intro (line 8) | Add "- Receive · verb or action · approved-final · **final as written** (agreed 2026-12-09, open questions ruling 2)" as the last line of B.8, so no existing `weapons:n` id shifts (**lead's call**); "(173)" → "(174)". Line 8: after "All 2,893 harvested entries" add "and one row added by ruling (Receive, 2026-12-09)". NP 8.2's counts stay the harvest's | 2 |
| OQ-5 | `content/naming/name_list.json` (generated); `tests/Core.Tests/NameListExporterTests.cs` lines 21 and 47 | Regenerate with `src/Sim/Tools/NameListExporter.cs` (adds `weapons:173`, Receive, final); `retired_names.json` should not change. Test: 2893 → 2894 entries, `final` 2510 → 2511. Regenerate the content hashes if the file is in the manifest; run the naming checks. | 2 |
| OQ-6 | README, M1-16a owner questions (a), (b) (lines 908-911); call line 888 | Mark each "Ruled 2026-12-09 (open questions rulings 1 and 2; link 1.1, 1.2 of this record)" | 1, 2 |
| OQ-7 | W 20.1, verb records and property records bullets (lines 2001-2019) | The closed list gains `condition`, `secondTarget`, `extraAttack` and `missDamage` (**lead's call** on `missDamage`). Verb records declare: Topple `condition`; Cleave, Skewer `secondTarget`; Nick `extraAttack`; Aim `advantage` (**lead's call**); Graze `missDamage`. Still provisional until M1-16c and M1-16d. W 21.1 rule 10 unchanged | 3 |
| OQ-8 | `src/Core/Items/VerbDefinition.cs` lines 103-107 (`EffectKind` and its comment); `content/items/verbs.json` (the six records) | Add the four members; drop "owner question (c) asks" from the comment; declare the kinds of OQ-7. Rules version bump; regenerate content hashes. Owner: M1-16c | 3 |
| OQ-9 | README owner question (c) (lines 912-914); `m1-vertical-slice.md` M1-16c carries (lines 898-900) | (c): "Ruled 2026-12-09 (open questions ruling 3)". M1-16c: add "the effect kinds of open questions ruling 3 (W 20.1)" | 3 |
| OQ-10 | CO 18.4, Prone, Sources (lines 2088-2092) | "the Topple verb (tagged `trip`)" → "the Topple verb (tagged `trip`; optional, on by default; weapons 7.1)"; "Topple applies at most once per round" → "Topple, when not declined, applies at most once per round" | 4 |
| OQ-11 | README owner question (d) (line 915) | "Ruled 2026-12-09 (open questions ruling 4): CO 18.4 amended" | 4 |
| OQ-12 | `m1-vertical-slice.md`, M1-16 Implements (line 750) | "W 6.1–6.4, 6.6" → "W 6.1–6.3, 6.6" | 5 |
| OQ-13 | `m2-full-run.md`, M2-G4 Done-when (lines 438-441); README owner question (e) (line 916) | M2-G4: add "W 6.4's parity targets read (open questions ruling 5)" (**lead's call**). (e): "Ruled 2026-12-09: dropped; read in M2-G4" | 5 |
| OQ-14 | `m1-vertical-slice.md`, M1-16 Done-when box 1 (line 851) | Add: "W 21.2 items naming non-M1 content do not count toward this box (open questions ruling 6): Vex, Hook, Executioner's Stroke, Ready Shot, the staff and the hand crossbow carry to M2; Notched to Later; Thunderous, Kiter's Step, Keep Back and Settled Aim to M1-16e" | 6 |
| OQ-15 | `m1-vertical-slice.md`, M1-16 carries to M2 (lines 936-949); README owner question (f) (lines 917-919) | M2 list: add "the W 21.2 items naming Vex, Hook, Executioner's Stroke, Ready Shot and the hand crossbow (open questions ruling 6)"; Later: Notched. (f): "Ruled 2026-12-09 (open questions ruling 6)" | 6 |
| OQ-16 | W 15.1, Minions bullet (lines 1319-1322) and dagger-minion worked check (lines 1391-1396); W-17 row (line 2304); ENM 5.4 (lines 303-305) | After "passes the band" add "whatever its verb terms add (a Cleave or Skewer second target, Graze); Exploit is never waived, so a Dexterity-rolled level 0 minion still fails" | 7 |
| OQ-17 | `m1-vertical-slice.md`, M1-22 carry (lines 1187-1189) and Done-when (after line 1194); README owner question (h) (lines 922-929) | Carry: "README owner question (h): ..." → "the level 0 waiver over the whole weapon, verb terms included, Exploit never (open questions ruling 7)". Done-when: add "the pinned (h) test is flipped and renamed". (h): "Ruled 2026-12-09" | 7 |
| OQ-18 | `src/Core/Items/MonsterWeapons.cs` (`InBand`); `tests/Core.Tests/MonsterWeaponTests.cs` line 132 | Waive the whole level 0 minion weapon at d4 flat 0 except Exploit; flip the test and rename it (for example `A_level_0_Strength_spear_minion_at_d4_flat_0_is_waived`). Owner: M1-22 | 7 |
| OQ-19 | ITEMS 7.1, pickup row (line 500); README ITEMS question (lines 739-745) | After "unless the belt is over capacity (6.2)" add "; an over-capacity belt still takes doses into matching stacks, since a merge adds no stack". README: "Ruled 2026-12-09: kept as built (open questions ruling 8)" | 8 |
| OQ-20 | CO 7.2, composite lockout (lines 547-548) | `denies` gains `freeInteraction` (the turn's free interaction: pickup; Hand over and Take from a Downed ally, M2). The lockout test still reads only action and bonus (**lead's call**) | 9 |
| OQ-21 | CO 18.2, Incapacitated effect (line 1752) and Surprised effect (lines 1762-1763) | Incapacitated: "no action, bonus action or reaction" → "no action, bonus action, reaction or free interaction". Surprised: "no movement, action, bonus action or reaction" → "no movement, action, bonus action, reaction or free interaction" | 9 |
| OQ-22 | ITEMS 7.1, pickup, Hand over and Take from a Downed ally rows (lines 500-502); README conditions question (lines 746-750) | Each row: "not while Incapacitated or Surprised (conditions 7.2, 18.2)". README: "Ruled 2026-12-09 (open questions ruling 9)" | 9 |
| OQ-23 | `src/Core/Conditions/ConditionDefinition.cs` line 382 (`Denies`); `ConditionsKind.cs` line 750 (`DeniesDto`); `src/Core/Abilities/AbilityUse.cs` line 277; `src/Core/Items/CombatItems.cs` lines 192 and 237; condition records; `tests/Core.Tests/PickUpTests.cs` line 315 | `Denies` gains the free-interaction flag, read for `CostKind.Free`; pickup gets the denial step; the test flips. Rules version bump; content hashes. Owner: the step that builds it, M1-25 at the latest (**lead's call**); listed in M1-15's carries (lines 663-670) and M1-25's Delivers | 9 |
| OQ-24 | CN 14.5 (lines 1130-1137); ITEMS 7.1 pickup row (line 500); README ITEMS and CN question (lines 751-754) | CN 14.5: "cannot be handed over, taken from a Downed ally or Retrieved" → "cannot be handed over, taken from a Downed ally, Retrieved or picked up". ITEMS 7.1: "Never a failsafe in combat (consumables 14.5)". README: "Ruled 2026-12-09 (open questions ruling 10)" | 10 |
| OQ-25 | `CombatItems.cs` (pickup checks); `PickUpTests.cs`; `m2-full-run.md` M2-03 Done-when (lines 77-81) | Pickup refuses a failsafe in combat with `InCombat`; its place in the refusal order is the building step's call. Owner: with OQ-23. M2-03: "the phial cannot be picked up in combat" with the Reprieve Phial tests | 10 |
| OQ-26 | README D-28 row (line 182) | Strike through; "Resolved 2026-12-09 (client): a new step, M1-16e Weapon property engine, after M1-16d and before M1-22"; link 1.11 | 12 |
| OQ-27 | `m1-vertical-slice.md`, M1-16 split list (after line 844) | Add "**M1-16e, weapon property engine:** the M1 property records (W 18.2, 18.3 M1 rows; 18.4 M1 verb signatures); W 21.1 rules 10 and 11 on real records; rule 3's property-raised reach (Long Haft); rule 12's property type choice; the W 21.2 items of ruling 6 (Thunderous, Kiter's Step, Keep Back, Settled Aim). Depends on M1-16d" | 12 |
| OQ-28 | `m1-vertical-slice.md`, M1-16 Done-when box 2 (lines 858-863), carries (lines 935-937), roadmap gaps (lines 951-954); M1-22 Depends on (line 1150) | "D-28" → "M1-16e" in box 2 and the carries; drop the property-engine bullet from the gaps. M1-22 Depends on: add M1-16e (**lead's call**) | 12 |
| OQ-29 | README W 21.1 table rows 3, 10, 11, 12 (lines 978, 985-987), line 994, M1-16a carries (line 933) | "D-28" or "the property-engine step" → "M1-16e" | 12 |
| OQ-30 | `tests/Core.Tests/W211CheckTests.cs` line 479, comments at lines 15, 150, 281, 297; `src/Core/Validation/Checks/W211Checks.cs` lines 225, 259, 480; `src/Core/Items/WeaponPropertyRules.cs` line 8 | Regex `M1-22|D-28|M2|Later` → add `M1-16e` (needed once OQ-29 lands); comments "D-28" → "M1-16e" | 12 |
| OQ-31 | README D-25 row (line 179) | Strike through; "Resolved 2026-12-09 (client): M1 ships no party flee (solo run: win or die); the flee rows wait for M2-25"; link 1.12 | 13 |
| OQ-32 | `m2-full-run.md`, after M2-24 (before line 414); README M2 list (lines 1019-1027) | New step **M2-25 Party flee** (**lead's call**). Goal: the party can flee a fight. Implements: MAIN 4.3 (combat ends when no hostile is aware); ITEMS 7.1 flee clause, 9 (flee pile), 18.1 `claimed` → `pile`, 19.2 flee test; ENM 15.6 "Party flees" (line 2926); DH 11.4 body after a flee (lines 951-953). Depends on: M2-22. Done-when: ITEMS 19.2's "flee sends claimed items to the pile". README list: add "M2-25 Party flee" | 13 |
| OQ-33 | `m1-vertical-slice.md`, M1-15 carries (lines 663-666), M1-33 (line 1539 and lines 1557-1560) | "no step builds flee, raised as D-25" → "M1 ships no flee (open questions ruling 13); built in M2-25". Line 1539: "leftovers and flee piles" → "leftovers; the flee-pile marker kind only, since no flee pile arises in M1" (**lead's call**) | 13 |
| OQ-34 | ITEMS 7.1 (line 500), 18.1 (line 1980), 19.2 (lines 2272-2273); README M1-15b carries (lines 801-802); MAIN 4.3 (lines 240-242) | "carried to M1-33" → "M2-25; M1 ships no party flee (open questions ruling 13)". MAIN 4.3: after "fleeing by breaking line of sight is possible" add "(from M2; the M1 slice is win or die)" | 13 |
| OQ-35 | README D-27 row (line 181); README M1-16a ruling 11 (line 840) | Strike through; "Resolved 2026-12-09 (client): no SRD 5.1 statement. All six rarity names (Common, Uncommon, Rare, Very Rare, Legendary, Artifact) appear in SRD 5.2.1 ('Magic Item Rarities and Values', pp. 205-206), which asks that no other attribution to Wizards be added". Line 840: "is open decision D-27" → "is not added (D-27, ruled 2026-12-09)" | 14 |
| OQ-36 | W 19, first bullet (lines 1880-1884); W-14 row (line 2329) | "and the **SRD 5.1** one (rarity names, settled items design 12.5)" → "only; the rarity names are in SRD 5.2.1 too, so no SRD 5.1 statement ships". W-14: drop "and SRD 5.1 (rarity names)" and "(5.1 half pending D-27)" | 14 |
| OQ-37 | ITEMS 12.5 (line 1381); MAIN 2, "Protected content" (lines 103-112) | ITEMS: "Rarity uses SRD 5.1 tier names (CC-BY-4.0, attributed)" → "Rarity uses the SRD tier names, which SRD 5.2.1 also uses (CC-BY-4.0, covered by the 5.2.1 statement)". MAIN 2: drop "and SRD 5.1 (rarity names)" and the pending-D-27 sentence | 14 |
| OQ-38 | `m1-vertical-slice.md`, M1-37 (line 1752) and M1-39 (line 1810); `tests/Core.Tests/CreditsTests.cs` lines 5-9 (comment) | Drop "The SRD 5.1 half waits for D-27." Comment: the second test pins the ruled state (D-27, 2026-12-09), not a pending one | 14 |
| OQ-39 | README D-02 row (line 156) | Blocks: "M1-09, M1-19" → "M1-19"; add "Confirmed 2026-12-09 (client, open questions ruling 15): a required task, a Done-when box of M1-19. The crit-wording half was done for M1-09 on 2026-11-27 (M1-09 plan)" | 15 |
| OQ-40 | `m1-vertical-slice.md`, M1-19 Done-when (lines 1059-1064) | Add "[ ] D-02: the wording of Patch Up, Onslaught, Extra Attack and Shove checked against SRD 5.2.1 before any class record is written, recorded in the plan and on the issue, as M1-09 recorded the crit check" | 15 |

---

## 7. Told plainly

1. **Rulings 1, 4 and 8 change no M1 behaviour.** No M1 gear raises
   Strength, Topple was already optional in W 7.1, and the over-capacity
   merge is unreachable in M1 (belt capacity is fixed until M2).
2. **Ruling 2 cannot be done by editing the JSON.** `name_list.json` is
   exported from the NP appendix, and `NameListExporterTests` pins the
   counts. The appendix will hold one row that was not harvested;
   OQ-4 says so beside the count.
3. **Two of ruling 3's kinds are the lead's.** The question named
   `condition`, `secondTarget` and `extraAttack`, which cover four
   verbs. Aim (`advantage`) and Graze (`missDamage`) are filled by the
   lead. Rule 10 only bites on real property records, so the kinds
   matter from M1-16e.
4. **Ruling 6's list names four M1 items.** Thunderous and Kiter's Step
   are M1 properties (W 18.3, 18.2), and Keep Back and Settled Aim are
   verb signatures, which D-28 lists as M1. Their own wave is M1, so they
   carry to M1-16e, not M2.
5. **Ruling 7 keeps the light crossbow minion illegal at level 0.** It
   is Dexterity-rolled, and Exploit is never waived. The waiver now
   frees the level 0 handaxe, greataxe, spear and Strength-above-0
   greatsword minions that the built reading fails.
6. **Incapacitated is never stored** (CO 18.2: a derived flag), so the
   free-interaction denial must come from its parents or from
   `implies`. Downed (M2) implies it, which already covers a Downed unit
   handing items over.
7. **Rulings 9 and 10 have no fixed step.** The client's answer says
   "the step that builds it"; the lead names M1-25 as the latest,
   because it shows the pickup command and its greyed reasons.
8. **Ruling 13 reaches past the flee pile.** MAIN 4.3 ends combat when
   no hostile is aware of the party, which is how a party flees. With no
   flee in M1, M1-35's fight end is a win only, and DH 11.4's "after any
   other combat end" never happens in M1.
9. **The SRD check behind ruling 14 is on file.** The PDF and its text
   were saved for this session only; the citations in 1.13 are enough to
   repeat the check. One web snippet listed only Common to Legendary;
   the SRD table itself includes Artifact. SRD 5.2.1 also allows a
   "compatible with fifth edition" or "5E compatible" statement; this
   record does not add one.
10. **Shove already shipped without a recorded SRD check.** M1-14a built
    it and its plan cites no SRD 5.2.1 check. M1-19's D-02 check may
    change the wording of a record that already exists.
11. **Item 11 is still open.** The mid-fight pickup contradiction (ITEMS
    7.1 against AB 7.2 and ENM 15.8) stays live until its research
    reports, and becomes reachable once real weapon records reach a
    fight (M1-16b). **Superseded 2026-12-09:** ruled by open decisions
    ruling 1.

---

## 8. Lead calls

These fill gaps the client's answers leave. They were not put to the
client separately; each is marked **(lead's call)** where it appears.

1. Graze declares a new kind, `missDamage`, and Aim declares
   `advantage` (1.3; OQ-7).
2. W 6.4 moves to M2-G4 (1.5; OQ-13).
3. The free-interaction denial does not count toward the lockout test
   (1.9; OQ-20).
4. Rulings 9 and 10 are built by M1-25 at the latest (1.9, 1.10;
   OQ-23, OQ-25).
5. M1-22 depends on M1-16e (OQ-28).
6. Party flee is a new step, M2-25, after M2-22 (1.12; OQ-32).
7. M1-33 ships the flee-pile marker kind with no flee piles (OQ-33).
8. The Receive row goes at the end of NP appendix B.8, so no existing
   id shifts (OQ-4).
