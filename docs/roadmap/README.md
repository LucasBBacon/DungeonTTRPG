# Implementation Roadmap

The build order for the game, from the finished M0 skeleton to M4. Each
step is one testable capability with explicit completion conditions.

The approved designs in [`docs/superpowers/specs`](../superpowers/specs)
say **what** the game is. This roadmap says **in what order to build it
and when each piece is finished**. It adds no rules. Where the designs
leave a gap that blocks a step, it is listed under
[Open decisions](#open-decisions) instead of being decided here.

Design of this roadmap: [`2026-11-24-implementation-roadmap-design.md`](../superpowers/specs/2026-11-24-implementation-roadmap-design.md).

## Contents

| File | Milestone | Question it answers |
|---|---|---|
| [m0-skeleton.md](m0-skeleton.md) | M0 Skeleton (complete) | Does the core and display split work? |
| [m1-vertical-slice.md](m1-vertical-slice.md) | M1 Vertical slice | Is the loop fun? Does the effects system hold? |
| [m2-full-run.md](m2-full-run.md) | M2 Full run | Does a 1–2 hour run hold together? |
| [m3-between-runs.md](m3-between-runs.md) | M3 Between runs | Do players come back? |
| [m4-breadth.md](m4-breadth.md) | M4 Breadth | Is every run different? |

## Rules

1. **One step at a time.** Steps run strictly in the order listed below.
   No step starts until the step before it is done.
2. **Done means done.** A step is done only when every "Done when" box is
   ticked and the [definition of done](#definition-of-done) holds.
3. **Status lives in GitHub.** These files never record progress (except
   M0, kept as a record). Each step has one GitHub issue.
4. **Plan just in time.** A step's detailed task plan is written when the
   step starts, against the code as it then is.
5. **The designs win.** If a step here disagrees with an approved design,
   the design is right; fix this roadmap in the same pull request.

## Working a step

1. Check the step's **Depends on** steps are closed and any listed
   decision is resolved.
2. Open (or pick up) the step's GitHub issue.
3. Read every design section in **Implements**.
4. Write the task plan with the writing-plans skill, saved as
   `docs/superpowers/plans/YYYY-MM-DD-<step-id>-<name>.md`, and link it
   from the issue.
5. Build it on a short-lived branch; one pull request per step (or a few,
   if the plan splits it).
6. Tick each "Done when" box in the issue as it is proven, with the
   evidence (test name, CI run, screenshot).
7. Close the issue when all boxes are ticked and CI is green on `main`.

### GitHub conventions

- **Issue title:** `<step id> <step name>`, e.g. `M1-02 Key algebra`.
- **Issue body:** a link to the step's heading in this folder, then the
  "Done when" list copied as a task list, then a link to the task plan.
- **Labels:** the milestone (`M1` …) and `roadmap-step`.
- **GitHub milestones:** one per roadmap milestone, closed by its `-END`
  step.
- **Project board (optional):** columns Ready / In progress / Verifying /
  Done. Only one step is ever in "In progress".

## Definition of done

Every step, in addition to its own "Done when" list:

- [ ] `dotnet test Dungeon.sln` passes in CI on Ubuntu and Windows.
- [ ] `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj` succeeds.
- [ ] No rule logic in the display layer (the CI grep, and later the V19s
  display rows).
- [ ] Every new rule has a unit test; every new random draw goes through
  a registered stream (from M1-03 onward).
- [ ] Content added by the step passes content validation.
- [ ] Changes visible in Godot have been checked by hand on Windows and
  Linux, noted in the issue.
- [ ] Reviewed by the other developer (MAIN 8).
- [ ] Any gap found in the designs is recorded in `docs/` or added to
  [Open decisions](#open-decisions).

## Step format

```
### <ID> <Name>
Goal:          one sentence
Implements:    design sections and change IDs
Depends on:    earlier steps and open decisions
Delivers:      what exists when it is done
Done when:     checkable conditions (tests, validators, CI, manual checks)
Out of scope:  what a reader might expect here but belongs elsewhere
```

IDs never change. If a step must be split later, keep its ID on the first
part and add a letter to the rest (`M1-27a`).

## Reading design references

References read `<doc> <section>`, e.g. `FL 6.1` is section 6.1 of the
floor layout design. Change IDs (`SV-1`, `CH-7`) are the rows each design
applied to the others; search the specs folder for the ID to find every
place it touches. All files are in `docs/superpowers/specs/` unless noted.

| Short | Document |
|---|---|
| MAIN | `2026-11-15-dungeon-rpg-design.md` |
| SM | `2026-11-16-character-stat-model-design.md` |
| AB | `2026-11-16-ability-resource-model-design.md` |
| CO | `2026-11-16-conditions-design.md` |
| ENM | `2026-11-16-enemies-design.md` |
| ITEMS | `2026-11-16-items-inventory-design.md` |
| AR | `2026-11-17-armour-design.md` |
| CL | `2026-11-17-classes-concepts-design.md` |
| CN | `2026-11-17-consumables-design.md` |
| DH | `2026-11-17-death-healing-design.md` |
| TK | `2026-11-17-trinkets-design.md` |
| W | `2026-11-17-weapons-design.md` |
| SH | `2026-11-18-shade-class-design.md` |
| VG | `2026-11-18-vanguard-class-design.md` |
| ARC | `2026-11-20-arcanist-class-design.md` |
| CMP | `2026-11-20-companions-design.md` |
| HR | `2026-11-20-herald-class-design.md` |
| EP | `2026-11-21-encounter-placement-design.md` |
| FL | `2026-11-21-floor-layout-design.md` |
| HZ | `2026-11-21-hazards-design.md` |
| ROOM | `2026-11-21-room-terrain-design.md` (change IDs `TR-`) |
| RS | `2026-11-21-run-structure-themes-design.md` (change IDs `RT-`) |
| TL | `2026-11-21-traps-locks-design.md` |
| BR | `2026-11-22-boss-rooms-design.md` |
| EV | `2026-11-22-events-design.md` |
| IR | `2026-11-22-item-rolls-design.md` |
| LE | `2026-11-22-loot-economy-design.md` |
| LP | `2026-11-22-loot-sources-design.md` |
| CH | `2026-11-23-camp-hub-design.md` |
| XI | `2026-11-23-exploration-information-design.md` |
| HL | `2026-11-23-heirlooms-curses-design.md` |
| SV | `2026-11-23-seeds-validation-design.md` |
| SK | `2026-11-23-starting-kits-design.md` |
| CA | `2026-11-24-charm-abilities-design.md` |
| NP | `2026-11-24-naming-pass-design.md` and `-name-list.md` |
| CC | `../reviews/2026-11-23-cross-document-comparison.md` |

Validators are named `Vn` (V1–V24) with phases `s` (static), `g`
(generation), `r` (runtime) and `t` (test); SV 5 defines them. Names in
code use the naming pass names (NP), not older names that may still
appear in a design's history.

## Open decisions

Gaps found while building this roadmap. Each blocks the step named. Resolved rows are struck through and point to their ruling. The
designs either say nothing, or two designs disagree. The owner rules; the
ruling is recorded in the owning design and the row is struck through
here.

| ID | Blocks | Question | Source |
|---|---|---|---|
| ~~D-01~~ | ~~M1-01~~ | **Resolved 2026-11-24 (client):** MAIN 6.1 amended to name `dungeon-ttrpg/`; `content/` and `src/Sim` are created by M1-01. See the [rulings record](../superpowers/specs/2026-11-24-m1-scope-rulings-design.md) 1. | MAIN 6.1 |
| ~~D-02~~ | ~~M1-19~~ | **Resolved 2026-12-24 (M1-19a):** checked against the SRD 5.2.1 PDF before any class record. Patch Up and Onslaught are documented adaptations; Extra Attack matches; the Shove's cost, reach, size limit and outcome match and its contest is the settled adaptation. Vanguard design 18.1; [issue #22](https://github.com/LucasBBacon/DungeonTTRPG/issues/22#issuecomment-8015827268). See the [M1-19a notes](#m1-19a-notes-for-owners). Was: SRD 5.2.1 check of class wording (Patch Up, Onslaught, Extra Attack, Shove, crit wording) before any class record is written. A required check, not a choice; recorded here so it is not skipped. **Confirmed 2026-12-09 (client, open questions ruling 15):** a required task, a Done-when box of M1-19. The crit-wording half was done for M1-09 on 2026-11-27 (M1-09 plan). See the [open questions rulings record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.14. | CL front matter; VG 18; DH header |
| ~~D-03~~ | ~~M1-21~~ | **Resolved 2026-11-24:** the floor-1 Forecourt Top-up (RS 9.4, RT-8) and its F1 guard (BR-3) move from M2 to M1, with level scaling; every M1 hero meets Old Ragged at level 3. No numbers change. Built in M1-21 (rule) and M1-35 (trigger and guard). See the [rulings record](../superpowers/specs/2026-11-24-m1-scope-rulings-design.md) 2. | RS 9.4; BR 4.2.1; DH 21.1; VG-24 |
| ~~D-04~~ | ~~M1-22, M1-31~~ | **Resolved 2026-12-09 (client): the Kennel Whelp** (hound family, swarmer, `natural.bite` d4, AC 13, native level 1, shift −1 to +1); one attack in M1, Help in M2. See the [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.3. Was: base type of the M1 generic minion (EP names only "the ENM 21 minion template"). | EP 7.3; ENM 9.5 |
| ~~D-05~~ | ~~M1-27~~ | **Resolved 2026-12-09 (client): GS4**, draw-free, before terrain; the arena is not a fight-room slot; the M1 Den has a fixed Mirror. See the [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.4. Was: arena stamp position: GS4 (before terrain) needs BR and ROOM to confirm; otherwise adopt the fallback (stamp after GS6). The choice changes stage placement and digests; draw counts are fixed. It must be fixed before goldens. | SV-9; CC-68 |
| ~~D-06~~ | ~~M1-30~~ | **Resolved 2026-12-09 (client):** no trap placed on floor 1; one plain locked pen gate (Force; the third try opens) on optional content; no key; the pen box unlocked; Keybearers to M2. TL 6.20 is M2. See the [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.5. Was: floor-1 traps, locks and keys in the slice. TL staging calls traps optional, but TL 6.20 gives floor 1 one or two traps and locks, and DH-32 needs trap ids. Does M1 ship the lesson trap, and any key? Two further questions from the M1-10 rulings ([record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 7 item 3): (i) are known traps pathing hazards in M1, or only from M2 (TL 12 against CO 11.3 and TL 14)? (ii) how does a known lesson trap spring in M1, when every way to spring a known trap is M2 (TL 0.3 row 9) yet M1-30's goal names lesson traps? From the M1-11 rulings ([record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1.1 and 2.2): a damaging F1 trap needs D-22 and D-23 beside D-06 (co-gates); TL 12's M1 traps deal none (**lead's call**). | TL 6.20, 12; DH-32 |
| ~~D-07~~ | ~~M1-31~~ | **Resolved 2026-12-09 (client):** a lone Mastiff Picket at −1 in Patrol File; the first fight Posted; start shape = formation; the lair a Dormant Pack on its Crescent in a Dormant pose. See the [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.7. Was: M1 patrol composition (the Kennel patrol uses M2 types) and plain start shapes for the lair and first fight (the designs use M2-only Revel and activities). | EP 6.17, 7.3, 12 |
| ~~D-08~~ | ~~M1-33~~ | **Resolved 2026-11-24:** no boss reward card in M1 (kind, field, ledger line and stream reserved and inert); coin drops as approved with no sink; LE-14 is one floor-commit routine (WO1 in M1, WO5 in M2); taking the floor-1 stairs runs the full warning and Scrap and is victory (`route.floorCount` = 1). See the [rulings record](../superpowers/specs/2026-11-24-m1-scope-rulings-design.md) 3. | LE 6.3, 6.10, 11; LP 4.1; ITEMS 9, 20; SV 4.8.3 |
| ~~D-09~~ | ~~M1-13~~ | **Resolved 2026-12-03:** a collision deals a flat 2 bludgeoning in M1, with no roll. 2/3/3 by pusher level is the base band for non-verb pushes (ROOM 3.4/11.1, VG 10.1), not the Wrecker's; it arrives in M2 with its L5+ boundaries. Built in M1-13b. | VG 11; CO 10.1 |
| ~~D-10~~ | ~~M1-30, M1-33, M1-39~~ | **Resolved 2026-12-09 (client):** closed now with generous reserves; owners have until the start of M1-30 (HZ, TL) and M1-33 (LP), and silence counts as a refusal; `hzTagMax` = `maxFightSlots` + 1 (the +1 is padding, not the arena). See the [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.6. Was: owner deliverables before M1 goldens: HZ `hzTagMax`; TL `traps` and `trapsResolve` draw formulas; LP V15 M1 rows; phial pre-roll 3 draws confirmed; IR filter-first; DH reshuffle; SV-5 and SV-8 applied. Each has a fallback in SV 14.2 except as noted there. | SV 4.5, 7, 14.2 |
| ~~D-11~~ | ~~M1-34~~ | **Resolved 2026-12-09 (client):** three looks in M1 (Fresh, Persisting, Short); Core derives all four states from raw facts; Old drawn as Persisting with age in hover. The patrol (D-07) is live; the Keybearer pip (D-06) is M2. See the [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.9. Was: which Afterimage states (Fresh, Persisting, Old, Short) are "basic" in M1. | XI 4.2 |
| ~~D-12~~ | ~~M1-04~~ | **Resolved 2026-11-28 (client):** content record ids are `[a-z0-9_.:-]`; stream and domain labels (code constants passed to `LabelId`) may also use capitals, `[A-Za-z0-9_.:-]`, so every SV 4.1 vector stays valid. Recorded in SV 4.1 K-rule 3. | SV 4.1 K-rule 3, 4.3 |
| ~~D-13~~ | ~~M1-33~~ | **Resolved 2026-12-09 (client):** five inert `lineRoll` rows in M1-33, the full source list written down; the boss channel draw-free, with no label and no row; the bossCard entry reading goes to the IR owner before M2. See the [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.8. Was: the `lineRoll:{source}` source kinds (IR) and the `loot/floor` boss-channel block label (LE) are not named; M1-05 registers neither. | SV 4.3; IR; LE |
| D-14 | M2-23 | V19s `CoreNoProfileRef` (SV 4.6): an analyzer rule that Core cannot reference Profile types. M1-06 builds no rule because no Profile type exists yet; the step that introduces the profile adds it. | SV 4.6, 5.2 V19s |
| ~~D-15~~ | ~~M1-07~~ | **Resolved 2026-11-28 (client):** advantage netting follows the 5E rule: any number of advantage sources give advantage, any number of disadvantage sources give disadvantage, and one of each cancels to a normal roll, whatever the counts. Weapons 7.5 ("net them (one cancels one)") is amended to fold them as conditions 6.7 does, and Overlap and Vex read the folded mode. Recorded in [`docs/effects-vocabulary.md`](../effects-vocabulary.md). | CO 6.7; W 7.5 |
| ~~D-16~~ | ~~M1-14~~ | **Resolved 2026-12-04 (owner): neither.** Rally has no roll and needs no training; it applies the `rally` cure directly. A party unit may Rally itself, and the limit is once per unit per fight (the CO and AB wording changes from "once per ally" to "once per unit"). Built in M1-14a (`act.rally`); see the [M1-14a notes](#m1-14a-notes-for-owners). | SM 7.1; CO 18.1; AB |
| ~~D-17~~ | ~~Later: Bolstered (temporary HP), [m4-breadth Later list](m4-breadth.md#later-not-scheduled)~~ | **Resolved 2026-11-27 (client): the deferral stands.** M1-10 keeps the reduced test (HP 5 + undetected trap 10 → HP 1, `DamageClamped{undetectedTrap}`, save chain not reached). The Later entry Bolstered owns the full test: HP 5 + temporary HP 3 + undetected trap 10 → temporary HP absorbs 3, total 7, the floor clamps to temporary HP 0 and HP 1, `DamageClamped{undetectedTrap}`, save chain not reached. Before Bolstered is built, the DH owner rules: (a) whether the mixed-event check should be independent of part order; (b) whether it counts temporary HP; (c) what the combat log shows. See the [rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 1. | DH 10.4, 14, 15.2, 21.4 |
| ~~D-18~~ | ~~M1-13~~ | **Resolved 2026-11-27 (client): subtract, not rescale.** Movement left = max(0, current speed + granted movement − movement used), rechecked before every step, and 0 while current speed is 0 (2.1). Dash (M1-14) adds granted movement equal to the current speed at the Dash; Bar the Way (M1-20) sets a per-turn stopped marker a later speed raise cannot undo (2.2). Stand gap: if movement left is less than the stand cost, standing costs the action, and with the action spent the stand is refused (M1-13; 2.3). The M1-10 code already subtracts. See the [rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 2. | AB 14.2; CO 6.7 |
| ~~D-19~~ | ~~M1-11, M1-35~~ | **Resolved 2026-11-27 (client).** (a) TL-19's condition end is M2; M1 ships no trap that can apply a condition, and M1-30 builds only the push stop before F1 trigger squares plus a guard check, so it no longer waits on D-19 ([record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 3). (b) Declaring an opener runs the full combat start first, initiative included; the opener resolves before any turn starts and is charged to the striker's round-1 turn (action and once-per-round spends charged; movement and bonus action kept); its command takes no out-of-combat tick. Built in M1-11; M1-35 adds membership ([record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 4 and 5). | CO 5.5, 11.6; TL-19; DH 10.4, 20.5; EP 6.8.2 |
| D-20 | M2-02 | Rulings RT-14 / HZ-6 (Teetering in the theme six), RT-16 / TL-39 (trap conditions from the theme six), EV-11 (Grace durations). | CO; RS; EV |
| D-21 | M2-10 | Rulings EP-6 (Billets), BR-6 (Rhythm), BR-7, TR-15, TL-16 (AI terms). | ENM; EP; BR |
| ~~D-22~~ | ~~The first content with a half-on-success save~~ | **Resolved 2026-11-28 (client): halve each part before the ladder (DH 20.3 step 2), round down, minimum of 1; effects failure only unless marked; riders kept (AB 9.2).** The ruling covers traps, locks, hazards, Keg `reflexHalf` (ROOM 11.1) and death bursts, not only abilities. M1-11 refuses `half` at load until the D-22 step; built by M2-03 with D-23 as one refactor (**lead's call**). See the [rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1. | AB 14.1; DH 20.3 |
| ~~D-23~~ | ~~M1-35~~ | **Resolved 2026-11-28 (client): M1 keeps `NotInCombat`; from the D-23 wave, the keyed `checks` set `h:roll` (SV 4.3).** Drawing `combat` out of combat would break V19t `ExplorationCombatIsolation` (SV 1002), so M1-11's `NotInCombat` refusal stays and flat-damage abilities still work (M1-11 plan call 5). The ruling also covers trap damage dice, rider saves, concentration checks and item-use checks. M1-35 is unblocked (its Depends-on never listed D-23). See the [rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 2. | SV 4.3, V19t; AB 6.8; DH 10.4 |
| ~~D-24~~ | ~~M1-14b~~ | **Resolved 2026-12-04 (owner; was M1-13a owner question O4): while its source is in sight, a Frightened mover provokes no opportunity attack from anyone.** O4 asked whether Frightened's "no opportunity attacks" means the Frightened unit makes none; the ruling is the exemption above. Built in M1-14b with opportunity attacks (`Conditions.FearExempt`, read by `Queries.Provokers`); see the [M1-14b notes](#m1-14b-notes-for-owners). | CO 18.1; W 8 |
| ~~D-25~~ | ~~M1-33~~ | **Resolved 2026-12-09 (client): M1 ships no party flee (solo run: win or die); the flee rows wait for [M2-25](m2-full-run.md#m2-25-party-flee).** See the [open questions rulings record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.12. Was: no step builds the party's flee. M1-33 delivers flee piles and ITEMS 7.1 sends claimed items to the flee pile when the party flees, but M1 has no flee command (`CombatEndReason` has only `Win`). Which step builds flee, and does M1 ship it? Until then the claimed→pile row of ITEMS 18.1 and the flee clause of ITEMS 19.2 are unbuilt (raised by M1-15b; see the [M1-15b notes](#m1-15b-notes-for-owners)). | ITEMS 7.1, 9, 18.1, 19.2 |
| ~~D-26~~ | ~~M1-16~~ | **Resolved 2026-12-05 (M1-16a):** weapon SRD 5.2.1 check before any weapon or verb record (W header, 19): checked, owner rulings 5–7, recorded in W 19.1. See the [M1-16a notes](#m1-16a-notes-for-owners). | W header, 19 |
| ~~D-27~~ | ~~M1-37, M1-39 (the SRD 5.1 half of the credits)~~ | **Resolved 2026-12-09 (client): no SRD 5.1 statement.** All six rarity names (Common, Uncommon, Rare, Very Rare, Legendary, Artifact) appear in SRD 5.2.1 ('Magic Item Rarities and Values', pp. 205-206), which asks that no other attribution to Wizards be added. See the [open questions rulings record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.13. Was: the SRD 5.1 attribution for rarity names (W 19, W-14): add it beside the 5.2.1 statement, or not, given SRD 5.2.1's request that no other attribution to Wizards be added? M1-16a ships only the 5.2.1 statement in `CREDITS.md` (owner ruling 11 of 2026-12-05; M1-16a plan call 9), and `CreditsTests.The_credits_add_no_other_Wizards_attribution` pins that state until the owner rules. | W 19, W-14; ITEMS 12.5; MAIN 2 |
| ~~D-28~~ | ~~W 21.1 rules 10 and 11 on real records; the property halves of rules 3 and 12~~ | **Resolved 2026-12-09 (client): a new step, [M1-16e Weapon property engine](m1-vertical-slice.md#m1-16e-weapon-property-engine), after M1-16d and before M1-22.** See the [open questions rulings record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.11. Was: the property-engine step: no roadmap step builds the M1 property records (Thunderous, Forestroke, Quickdraw, Parrying, Lunging, Kiter's Step, Ricochet, Long Haft, Far-flight, Converted, Edge, the M1 verb signatures). W 21.1 rules 10 and 11, rule 3's property-raised reach and rule 12's property type choice wait for it; M1-16a builds `WeaponPropertyRules.Rule10` and `Rule11` on fixtures. Which step owns it? (M1-16a critique B7.) | W 18, 21.1 |
| ~~D-29~~ | ~~M1-22, M1-31~~ | **Resolved 2026-12-09 (client): level shift (ENM 7.3) comes into M1**, with its tint and arrow cue; the AC band check applies. Was: one record has one level in M1, so the patrol and the lair cannot both be Mastiffs (raised by the open decisions cross-check). See the [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.2. | ENM 5.1, 7.3; AR 12.3 |
| D-30 | M3-06 | How many class and aspect unlocks ship in M3. | CL 9.4 |
| D-40 | M4-02 | Multiclass model: (a) level split or (b) cross-training card. | CL 7.7 |

### M1-11 notes for owners

Plan calls, not decisions; none needs a ruling before its step.

- An opener that costs a bonus action or movement charges that cost, not the action (plan call 6; record 4.1 covers only action openers).
- "A hostile ability" for the own-save window means a user of another faction (plan call 10).
- The Vanguard's `ifKills` option policy (VG 6.4 rule 5) is not one of AB 7.3's four (M1-20d: a separate enum, `OnHitPolicy`).
- The M1 Mastiff's bleeding claw must be an applied effect, not an AB 9 rider (for M1-22).
- Damage-part bound: each damage part is at most 20 dice, 1 to 100 sides and |flat| at most 9999, plus an exactness bound on the whole damage list. It is a content limit chosen so the exact preview never overflows; the largest design dice are 8d8.
- The greyed-reason English strings in `content/strings/en.json` are placeholder wording for the owner and naming pass.
- Out of combat, the action bar's `CheckUsable` accepts an ability usable on either the tick view or the opener view.

### M1-12a notes for owners

Owner rulings of 2026-11-28 and plan calls, for the owners to read; the plan is
`docs/superpowers/plans/2026-11-28-m1-12a-condition-clock.md`.

- Ruling 2: a hard instance already held when Unyielding lands ends at the end of the turn in which Unyielding is granted, and Steeled follows (a change to CO 5.7's "runs its course"; CO 24 change row).
- Ruling 3: an ability's own hit, or the target's failed save, is the contest for a non-rider condition it carries; no extra roll (built in M1-12b).
- Ruling 4: a data trigger's `applyEffect` may apply a condition, entering the CO 9.2 pipeline at step 2; a hard condition on a `combatStarted` trigger is refused at load; CO 9.2 gains a "Trigger action" row (M1-12b). CO 5.4 item 7 is read as including data `turnStarted` triggers, which fire inside the turn-start step before the lost-turn check (built in M1-12a).
- Out of combat, no `TurnStarted` is emitted and the lost-turn check is skipped.
- The 3-per-tick phase reading (plan call 1): out of combat each tick advances the phase counter three times, shared by every unit. The out-of-combat Steeled extra-tick reading (call 5) is also a plan call.
- CO 8's "every end emits" excludes a dead holder's own instances (call 7).
- New data terms: the `combatStartEnds` flag (CO 8's "by flag" `combatStart` end) and the `engineState` tag. M1-13's Surprised and Asleep must carry them.
- The monster out-of-combat tick floor reuses `ClampReason.OutOfCombat`.
- A combat-start end (and anything its sustained cascade ends in that step) takes reason `CombatStart`, so no Steeled follows (CO 7.2's `combatStart` exception).
- Repeat saves emit the existing `SaveRolled` event.
- The duration switch at combat start compares effective ends, with windows counted as 1 turn, decay as its value and charges as their fallback.
- Environment-sourced windows end `SourceGone` at the round end in combat and at the tick end out of combat.
- CO 5.3 band readings: an uncapped trigger is allowed except on hard; the sustained maximum equals the tier cap; a party-facing hard allows more than "turns:1 or a trigger with cap 1" (sustained max 1, windows, charges, decay), **flagged for the CO owner**; a record's band is checked enemy-facing at load and party-facing at insert on a party holder.
- Steeled's source is the holder itself; Unyielding is granted when the lost-turn count reaches exactly 2.
- Carried to M1-12b (also in M1-12's roadmap entry), all closed there: ~~a fight won by a trigger answering a round-end event is not yet stopped before the next `TurnStarted`~~ (`EventEndTests`); ~~the party band of an out-of-combat list on a party holder~~ (`PipelineTests`, `CombatStartConditionTests`); ~~the condition events raise no rule event yet~~ (`EventEndTests`).

### M1-12b notes for owners

Owner rulings of 2026-11-28, plan calls and calls made while building, for the owners to read; the plan is
`docs/superpowers/plans/2026-11-28-m1-12b-pipeline-guards.md`.

- Ruling 1: save version 10 adds the lockout mark (`MarkedHard`), a saved floor (default 1) and a saved unit rank (`Minion`, `Standard`, `Elite`, `Boss`; default `Standard`). M1-22 fills rank from monster data; the floor commit advances the floor.
- Ruling 2: damage-side relations are deferred to M2: per-part `damageType`, `damage` cure ends, and transforms triggered by a damage part. A `transform.by.damageType` is refused at load ("damage-triggered transforms arrive with M2"). M1-12b builds the condition-incoming transform and the one-transform rule.
- Ruling 3: CO 20.2's third property is tested as "a party unit gains no hostile turn-part major in its next turn". A party unit can still carry one applied in its own Act phase into the next turn (CO 24 change C19).
- Ruling 4: `oneOf` never completes a lockout; "completes" means both turn parts are denied with the incoming condition and not without it; hostility, the depth gate and the per-fight cap key on the incoming condition's source; CO 5.2's own-turn rule applies to a marked lockout; a trigger-applied condition is sourced from the trigger's holder (CO 24 change C20).
- A CO 6.3 refresh is not an end: the replacement emits no `ConditionEnded`, grants no Steeled and runs no `onEnd`; a sustained dependent follows the new instance (plan call 6). A higher value replaces; an equal one only with a later effective end. A refresh keeps the lockout mark.
- The recorded difficulty (plan call 8): a save ability records the use's save difficulty; any other ability the user's ability difficulty; a trigger action its holder's at the firing; `then`, `onApply` and `onEnd` inherit the parent's; engine grants record none.
- Event-driven ends (plan call 11): a `charges` term is spent, and a `trigger` term ends, on the holder's event, after that event's firings. An instance answers only events queued after its own `ConditionApplied`. Ends are not firings and do not count against the firing bound.
- The birth rule (final-review ruling F6): an instance's birth is the first `ConditionApplied` in the command's queue with its seq, whatever its `New`, so a CO 6.3 replacement (a fresh seq, `New: false`) is born at its refresh. A raise keeps its seq: an instance raised in the command answers only events after its raise, and never the raise itself. An instance with no `ConditionApplied` in the queue answers every event. A trigger is re-checked for suppression before each firing (F7).
- The step-2 guard order (plan call 13): Steeled, exclusivity, the depth gate, the party-facing band, the lockout under Unyielding, Unyielding's one turn-part major at a time, composure, relation `blocks`, then the out-of-combat repeat save and a gone `sourceTied` source. The first that applies names the reason, so a lockout completer on a Steeled unit reports `Steeled`, and a Daze still lands on a Stunned unit.
- Composure is a third core condition, `cond.composed` (plan call 15), granted when a turn-part major ends in a fight on a party unit or an Unyielding one (not at combat start or end), and gone at the end of the holder's next turn-end step. It is never suppressed, like Steeled.
- `denies` is enforced when an ability is paid for (plan call 22): `ActionDenied`, `BonusActionDenied`, and `oneOf` refuses the second part. `denies` itself does not touch movement; since M1-13a an own move is refused by a held `noOwnMovement` flag (`MovementDenied`, in and out of combat) and by Frightened's rule, a step closer to a seen `fearMovement` source (`MovingTowardFear`).
- Composure is granted to an Unyielding enemy too (plan call 15 with CO 12.3's group immunity), and blocks any source's turn-part major there.
- `onEnd` runs at a `CombatEnd` end unless its `except` list names it; flagged for the CO owner.
- A talisman's application skips everything after its insert (no `onApply`), but a lockout it completes is still marked.
- A re-check resist names the downgraded condition (a Stun on an Unyielding, composed unit is resisted as a Daze, `Composure`); for M1-25's wording.
- A downgrade lands on its own record: a duration override or value given for the hard condition is dropped.
- An implied condition (`implies`) acts only as modifiers and flags, one level deep; its own ticks, triggers and relations never act. Content that relies on them is silently dead.
- An `override` sidesteps composure: when an incoming turn-part major overrides a held one, the end grants composure after the incoming condition has passed step 2, so it still lands (the guard run after step 8, F1 below, skips composure to keep this). **Flagged for the CO owner** (CO 24 change C19 reads the third property as "gains no hostile turn-part major in its next turn").
- Step-order fixes from the final review: (F1) when step 8's cancel or override ends change the world (an `onEnd`, a Steeled grant, a removed lockout part), the guard list runs again on the re-prepared application, hard-like recomputed, before stacking; a refusal resists with its reason and keeps step 8's events and state, and step 9's lockout mark uses the same computation. (F2) Step 8's ends carry the application's damage event to their `onEnd` applications (used when a transform is in play), so a transform result never sets off a second transform; one made there is reported in the outcome. (F3) CO 5.4's order stays (`onEnd`, then Steeled), but the `onEnd` of a hard-like end sees the pending Steeled: guard 1 and the step-6 dry run treat the holder as Steeled.
- Guard fixes from the final review: a refresh that would replace a marked-hard part is hard-like, so Steeled, exclusivity (not counting the part it replaces) and the depth gate apply (F4); a transform source step 9 will consume is not in the lockout set (F5).
- Load fixes from the final review: two hard records may suppress each other, since exclusivity never lets one holder hold both (CO 19's Petrified and Banished; F8); a transform `fallback` naming a hard condition is refused, since a fallback is never downgraded (F9).
- A staged `then` applies before the cap when both come due.
- A lockout mark comes only from a harmful non-hard part that denies the action or the bonus action.
- An `onApply` to a gone source, or to the environment, is skipped. A transform's fallback still meets guards 1 to 4. Any matched transform uses the damage event's one transform. A "none" downgrade or fallback is resisted naming the incoming condition. An override that breaks the party band is resisted `PartyFacing`.
- D-23: a condition whose terms roll a repeat save is resisted `OutOfCombat` out of combat, since no roll is made there.
- The resist reasons `WardBlocked`, `Immune` and `TrinketProperty` are reserved for the ward (M2), tag immunity and trinkets, and are never emitted yet. `ArmourVerb` was reserved for the gear step too; it is emitted since M1-17g-1 (Ringed, Double Ring and Unbowed, with `ArmourVerbFired`).
- Per-part `damageType` cures and transforms wait for M2 (ruling 2).
- `Would` does not always match resolution: an ability use applies its conditions after its damage and after earlier targets' conditions, so a `Would` asked before the use can differ. M1-25's preview field must ask at the right point.

### M1-13a notes for owners

Owner rulings of 2026-12-03, plan calls and calls made while building, for the owners to read; the plan is
`docs/superpowers/plans/2026-12-03-m1-13a-condition-catalogue.md`.

- Ruling 1: a collision deals a flat 2 bludgeoning in M1, with no roll; 2/3/3 by pusher level is the base band for
  non-verb pushes, arriving in M2 (D-09, struck through above). Built in M1-13b.
- Ruling 2: M1-13 is two plans and two PRs. M1-13a is the catalogue and engine hooks (rules version 6); M1-13b is
  movement cost, Stand, forced movement and drags (rules version 7, save version 11).
- Ruling 3: "display" means a core held-conditions query (the ring shape for Steeled, Unyielding and composure) plus an
  approved name string for every M1 id. The `display`, `ai` and `controlRank` keys stay reserved; CO 20.1's "lacks AI,
  `controlRank` or display data, or a boss lacks `resolveThreshold`" is a named deferral to M1-23, M1-24 and M1-25.
- Ruling 4: Hidden is whole-unit for now. One instance hides the unit from every enemy; it ends on a harmful use, on
  Incapacitated, or at its turn end with an enemy within 3 squares that can see it. While it holds, enemies'
  single-target abilities are refused and its attacks have advantage. M1-35 decides the per-observer model (CO 24 C21).
- The `when` gate (plan call 3): a condition's roll-mode modifier may carry `adjacent`, `notAdjacent`,
  `targetIsNotSource` or `sourceInSight`, read per instance against the roll's other party and the instance's source.
  With no other party (saves, skill checks) the first three do not apply.
- Denials (plan call 5): `noReaction` refuses reactions; `noOwnMovement` refuses an own move (`MovementDenied`, in and
  out of combat); `autoFail.<save>` fails the save with no draw (`SaveAutoFailed`, preview chance 0); Frightened refuses
  a step closer to a seen source (`MovingTowardFear`).
- Waiting while denied movement (final-review ruling): out of combat, a move refused only by `MovementDenied` or
  `MovingTowardFear` (its square otherwise open) still runs the tick as a wait. The unit stays where it is, `MoveDenied`
  stands in place of `UnitMoved`, and every turn-start and turn-end step runs, so a unit can wait out a Stun that is not
  `combatOnly` (no softlock for a lone Stunned hero). In combat these moves are still refused. The owner may prefer a
  separate Wait command, or ending hard instances at combat end.
- Incapacitated on gain (plan call 6): becoming Incapacitated ends the unit's Hidden, its Dodging and the grapples it
  holds, in seq order; a refresh is not a gain.
- The ability `effects` object form (plan call 8): `{condition, value?, duration?, worsen?}`; `worsen` only on a limited
  ability, and Grappled with Prone only on a limited one. A use is harmful when its own events show an attack roll, a
  save, damage, or a harmful condition applied or resisted, against a unit of another faction (damage and resisted
  conditions were added at review: CO's "harmful use" means the act, not the roll).
- The tick batch (plan call 10): one `Harm.Deal` per unit, capped at max(a quarter of max HP, the largest single tick),
  reduced from the last tick backwards. "One concentration event" reads as one `DamageDealt` per batch; no
  `damageTaken` rule event is added.
- Cures (plan call 11): `Cures.Apply` ends instances whose `cures` name the cure, reason `Cured`. `Healing.Gain` heals
  and then applies the `heal` cure; "gain" means Healed > 0, so an overheal gains nothing. Since M1-18a it refuses an
  ended run (it throws) and reports every heal as `HealApplied`.
- The Surprised grant (plan call 12): combat-start step 3, before initiative, for a surprised set that callers pass
  empty until M1-35. A unit already under hard control is resisted `AlreadyControlled`. Surprised's source is the unit
  itself. Asleep → Surprised is Later.
- Hidden's turn-end check is skipped out of combat (CO 5.4's check is a fight rule; M1-35 owns awareness), so Hidden
  lasts between fights until M1-35.
- `TargetHidden` refuses single-target openers too. A downed (0 HP) unit does not see.
- Known gap, fixed in M1-13b: a resumed "ask me" use missed harm done to targets before the suspension, so a Hidden
  party unit could stay Hidden after it. The fix is a `Harmful` bit on `AbilityFrame` (save version 11, M1-13b Task 5).
  It could not happen before M1-14's Hide.
- `cond.grappling` carries no `engineState` tag. The content budget counts Surprised and Steeled (not Composure,
  Grappling, Incapacitated or Unyielding); M1 counts 10 families.
- `cond.composed`'s approved name is "Party composure".
- The CO 20.1 checks are listed in [CO 20.1 on the M1 data](#co-201-on-the-m1-data).

### M1-13b notes for owners

Plan calls and calls made while building, for the owners to read; the plan is
`docs/superpowers/plans/2026-12-04-m1-13b-forced-movement.md`. Rules version 7, save version 11.

- Step cost: a step costs 1, a crawl (Prone's `crawling` flag) or a drag costs 2, and costs never multiply, so a square
  never costs more than 2. Movement left is rechecked before every step; a crawl with 1 left is refused
  `NoMovementLeft`. Forced movement leaves movement used unchanged.
- Out-of-combat speed 0 (plan call 3): out of combat a move spends nothing, but a unit whose current speed is 0 is
  refused `NoMovementLeft`, and the out-of-combat wait (M1-13a) treats that refusal as a wait. Without it a Grappled
  unit could walk away out of combat and escape for free.
- Stand (plan call 4): `StandCommand`; `UnitStood` gains a `Route` (`Movement`, `Action`, `Free`). The cost is half the
  current speed, rounded down, minimum 1, taken from the current speed. With less movement left than the cost, standing
  takes the action instead (movement unchanged); with the action spent it is refused `NoActionLeft`. Refusals, in
  order: `NotProne`, then `MovementDenied` (a Stunned or Surprised Prone unit is refused `MovementDenied`, not
  `ActionDenied`). A Grappled Prone unit (speed 0) stands by the action. `Free` is reserved for M1-14's Escape.
  Out of combat Stand is a tick with no cost; a speed-0 Prone unit stands free there too (**flagged for the owner**:
  you may prefer it refused out of combat, like a move).
- Route order (plan call 4): `CheckMove` refuses in the order direction, unit, turn, `MovementDenied`,
  `MovingTowardFear`, `NothingToDrag` (a drag only), movement, square, `DragBlocked` (a drag only).
- D-18 (client, 2026-11-27) RR 2.2's wording of Dash and the stand gap is superseded by M1-13a owner ruling 2: the
  stand gap and the cost live here in M1-13b, and Dash (M1-14) only writes `MovementGranted`.
- The plan (plan call 7): `ForcedMovement.Plan` cancels push against pull square for square, drops a shift combined
  with a push or pull, and cuts the total to 3 squares from the last part. Its Kind is the first contributing part's.
- Straight-line reading (plan call 7, **flagged for the owner**): CO 10.1's tie rule ("the square on the straight line
  from the source is used, then the fixed square order") is read as the candidate **nearest the straight line**, then
  the fixed row-major order, not "exactly on the line, else fixed order". The pick is final: a blocked pick stops the
  move, with no sliding. A worked example is a test.
- No player or AI pick of tied squares in M1-13b: CO 10.1 lets the player or AI pick another tied square, but no
  command carries that input yet, so every pick uses the default. Carried to M1-25 (player) and M1-23 (AI).
- Shift (W 7.6): a shift moves along the ring of 8 squares around the source, up to its squares, and ends on the first
  reachable ring square in fixed row-major order (not the square farthest along the ring). A shift of a unit that is not
  adjacent to the source is `NotMoved`. A shift never collides.
- Collisions (D-09, plan call 8): a flat 2 bludgeoning, one named constant, no roll. A collision happens only when
  the move is stopped early (a wall, the edge, a corner cut or a unit) and a contributing part is not verb-sourced; a
  shift, a stop-short and a pull that reaches the source do not collide, and a push of 0 squares into a wall does.
  `Collided.At` is the moved unit's square (the blocking square may be off the map). The collision damage is its own
  `DamageDealt`, identified by the `Collided` event before it; a cause field is carried to M1-25. The moved unit takes
  it first, then the struck unit if it still stands.
- A harmful push (plan call 8): `IsHarmful` counts a `ForcedMoved` caused by the user against another faction, so a
  push ends the user's Hidden. `ForcedMoved` and `Collided` raise no rule event. Forced entry onto a shrine raises no
  boon. Forced movement never provokes.
- Stop-short seam (plan call 9): `StopShort.Before` with `StopShortReason` (`Hazard`, `TrapTrigger`, `ArenaLock`). Its
  only M1-13b source is the data-only `RulesContext.StopShortSquares` (reason `Hazard`); the tile, M1-30's trap
  triggers and M1-35's arena lock plug in later. A stop-short is not a collision. Rough tiles (the cost slot) are M2.
- Drags (plan call 5): `MoveCommand(Unit, Dir, Drag)`. A drag costs 2 and moves the held unit into the holder's old
  square, then runs `CheckSeparation` once. A drag with no held unit at distance 1 (none, a self-grapple or a
  non-adjacent one) is refused `NothingToDrag`; a follow step the held unit cannot take is `DragBlocked`. A step
  without `Drag` still separates the pair. An out-of-combat drag drags. The held unit's budget is unchanged.
- The held-set guard (plan call 11): the held-event set is not widened. Nothing raises `UnitStood` or `GrappleEscaped`
  inside a suspended use, because Stand is its own command. A guard test
  (`StandTests.The_held_set_refuses_UnitStood_and_GrappleEscaped_and_covers_every_use_raisable_rule_event`) checks that
  frame validation, the held DTO and the digest refuse both, and that the use-raisable rule events are a subset of the
  held types. The carry stays on M1-14. [M1-21b: a heal with a talent (Grim Resolve on Patch Up) raises `UnitStood` too,
  but a use that heals never suspends, so the held set stays as it is]
- Openers and collisions (final review): out of combat, a use whose planned forced move would collide with a unit of
  another faction is an opener, as a use on that unit would be (`AbilityUse.Opens`, through the same
  `Resolution.ForcedPlanOf` that `Land` uses). A verb-only stop at a unit collides with no one and opens nothing. Owner
  check: a planned collision opens combat before the roll, so a push that then misses or is saved still starts the
  fight, as targeting a foe does. Carry to M1-25: `Opens` plans each target on the state before the use, so a future
  multi-target push where an ally moves out of the way first could still strike a foe without opening. No M1 content
  has forced movement yet.
- Versions: rules version 7 (per-step movement cost and granted movement; Stand; forced movement, collisions and
  drags) and save version 11 (`budget.movementGranted`, the opener charge's granted value, which must be 0, and the
  frame's `harmful` bit). The content hashes were regenerated when Prone gained its `crawling` flag.

### M1-14a notes for owners

Owner rulings of 2026-12-04, plan calls and calls made while building, for the owners to read; the plan is
`docs/superpowers/plans/2026-12-04-m1-14a-actions.md`. Rules version 8, save version 12.

- Ruling 1: M1-14 is two plans and two PRs. M1-14a is the actions and the skill contest (rules version 8, save version
  12); M1-14b is threatened zones, opportunity attacks, Disengage and "ask me" opportunity attacks (rules version 9,
  save version 13).
- Ruling 2 (D-16, struck through above): Rally has no roll and needs no training; it applies the `rally` cure directly.
  A unit may Rally itself, once per unit per fight. AB 7.2 and the CO `rally` cure row now say "once per unit".
  **Owner follow-up:** other designs still restate "once per ally per fight" and were left unchanged (a design call, as
  self-Rally is now allowed): `classes-concepts-design.md` :519, :589, :1561, :1966, :2282; `herald-class-design.md`
  :255, :1002, :2994; `companions-design.md` :260.
- Ruling 3: Help moves to M2 with Helped and is struck from M1-14. Slip past, Study an enemy and Treat are M2 too.
- Ruling 4 (D-24, O4): while its source is in sight, a Frightened mover provokes no opportunity attack from anyone.
  Built in M1-14b.
- Ruling 5: one grapple per holder. A second grapple is refused `AlreadyGrappling` before any roll; a content grab from
  a unit that already grapples still rolls and deals damage, and only the grab is resisted `AlreadyGrappling`
  (`ConditionResistReason.AlreadyGrappling`). Multi-grabs, and with them the multi-grapple drag, are Later. Built
  call: a re-grab of the **same** pair is also resisted `AlreadyGrappling`, not `AlreadyPresent` (the one-grapple check
  runs before the guards; the outcome is the same, only the reason label differs).
- Ruling 6: the opportunity attack (M1-14b) comes from a held OA reaction record; the "ask me" move frame is M1-14b's.
- Ruling 7: Hide is refused `SeenByEnemy` while any living enemy can see the unit; otherwise it is one Stealth roll
  against the highest enemy passive Perception. Search makes one Perception roll per hidden enemy in sight, in unit-id
  order; each success ends that unit's Hidden. Search is never refused for having nothing to find.
- Unit state (plan call 1, save version 12): `Unit.Size` (`UnitSize`, Medium by default), `FrightenedBy` (the sources
  whose Frightened has ended on this unit this fight) and `Rallied` (the units this unit has Rallied this fight). Both
  sets are id-sorted with no duplicates, cleared at combat start and at combat end, saved, digested and validated; load
  refuses an unsorted or duplicated set, an unknown size, and a non-empty set outside combat. A source that has left
  the state may stay in `FrightenedBy` until the fight ends; load does not check membership.
- Ability records (plan call 2): `TargetShape.Self` (the command form `SelfTarget`, logged as `"self": true`), the
  `who` filter (`any`, `foe`, `allyOrSelf`; `allyOrSelf` lets a single target be the user), `SkillResolve` (skill,
  defence, scope `target`, `hide` or `search`, `trainedOnly`, `sizeRule`), the `dash` and `rally` hooks, and
  `combatOnly`. The `attack` cost is paid exactly as `action` (one attack per Attack action at levels 1–3); an
  attacks-per-action counter is carried to M1-16.
- The skill contest (plan call 3) runs through the shared ability pipeline. Success counts as landed, failure as not
  landed. It opens no reaction window (it is neither an attack roll nor a save) and raises `SkillContested`, which
  raises no rule event. A failed or successful contest of scope `target` on a unit of another faction is harmful, so it
  ends the user's Hidden; Hide and Search never are. Frighten's repeat rule: a source already in the target's
  `FrightenedBy` rolls with disadvantage, folded once with the other sources (D-15), so with an advantage source too it
  rolls Normal. The save-advantage half of the repeat rule and boss Frighten persistence across fights are M1-24's.
  Built calls: `CombatDraw.D20` returns the roll **and** the next state (a bare roll would lose the stream advance), and
  `SkillSetup` takes a nullable `against` (Hide rolls against no unit).
- The out-of-combat guarantee (RR11 6.3): every contest d20 (`Contests.Attack`, `Contests.Draw` and the ability draw)
  goes through `CombatDraw.D20`, which throws when no fight is on. Out of combat, every Dash, Dodge, drop prone, Hide,
  Search and Rally, and a Shove or grapple on an ally, is refused `NotInCombat` at no cost; a Frighten on an ally is
  `InvalidTarget`. A Shove, grapple or Frighten on a foe opens the fight, and its contest draws after `CombatStarted`.
  Escape and Release are refused `NotInCombat` out of combat.
- Refusals (plan call 4), in order after `NotInCombat`: `TargetTooLarge` (more than one size larger), `Untrained`,
  `AlreadyGrappling`, `AlreadyGrappled` (both for the grapple action only), `SeenByEnemy`, `AlreadyHidden`,
  `AlreadyProne`, `AlreadyRallied`, `NothingToCure`; `NotGrappled` and `NotGrappling` for Escape and Release. Every
  `CommandError` but the protocol errors (`DecisionPending`, `NoDecisionPending`, `WrongDecision`, `RunEnded`) now has a
  greyed row and string, the twelve older ones included.
- The actions (plan call 5): `act.dash`, `act.dodge`, `act.drop_prone`, `act.shove`, `act.shove_prone`, `act.grapple`,
  `act.hide`, `act.search`, `act.frighten` and `act.rally`, all at-will and `combatOnly`. Dash adds the current speed at
  the Dash to granted movement. Shove and grapple target any faction; Frighten foes only; Rally the user or an ally.
  No unit was granted them then. [M1-19b: a created hero holds them since M1-19b; a run start creates the hero and gives
  the kit, 15 coin and 2 supply since M1-19c; only tests call it until the demo (M1-25) and generation (M1-27). Monsters:
  M1-22.]
- **Rally's range (lead's call in plan call 5, flagged for the owner):** 6 squares with line of sight, mirroring Frighten. No design
  gives Rally a range.
- **Names (flagged for the owner):** "Drop prone" (`act.drop_prone`) and "Shove prone" (`act.shove_prone`) have no
  approved entry in `content/naming/name_list.json`. Their `en.json` strings are placeholders until the owner approves
  names; none was added to the name list.
- Escape and Release (plan call 7) are commands, `EscapeCommand` (log type `escape`, field `skill`: Athletics or
  Acrobatics) and `ReleaseCommand` (`release`). Escape takes the action and rolls against 10 + the holder's Fortitude.
  On a success it raises `GrappleEscaped` and, if the unit is Prone, `UnitStood(Free)`; the ends of Grappled, Grappling
  (through its link) and Prone come after them, through the trigger dispatcher. Movement used is unchanged, so movement
  left becomes speed minus movement used. It never applies the `escape` cure. Release is free and ends both halves.
  Neither is raisable inside a suspended use, so the held-event set is not widened and the M1-13 carry is closed.
  Built call: the RR10 test "the grant counts again after Escape" Dashes before the grab, not while Grappled, since a
  Dash at speed 0 grants 0 (D-18) and Escape needs the action.
- **Escape does not end Hidden (flagged for the owner).** Escape is a dedicated command, not an ability use, so its
  contest against the holder does not end the escaper's Hidden, though a `target` contest against a foe does for an
  ability. Rule on whether it should.
- Hide with no living enemy rolls against 0 (unreachable in a fight, which needs an enemy; no named error). Search
  shows no chance in the preview: the preview has no target rows, and a chance would leak the hidden units it rolls
  against.
- Dodging (`untilSourceTurnStart`) is a window, not `combatOnly`: out of combat it ends at the next tick, so a fight
  won during a Dodge leaves it for one tick.
- Versions: rules version 8 ("M1-14a universal and skill actions: self targets, skill contests, the attack cost, Escape
  and Release") and save version 12 ("unit size, the Frighten repeat set and the Rally record"). The content hashes were
  regenerated with the action records and with the greyed rows.

### M1-14b notes for owners

Owner rulings of 2026-12-04 and answers of 2026-12-05, plan calls and calls made while building, for the owners to
read; the plan is `docs/superpowers/plans/2026-12-05-m1-14b-opportunity.md`. Rules version 9, save version 13.

- Rulings 1, 4 and 6 of 2026-12-04 (see the [M1-14a notes](#m1-14a-notes-for-owners)) bind this step: M1-14b is
  threatened zones, opportunity attacks (OAs), Disengage and "ask me" OAs; O4 is D-24 (struck through above); the OA
  comes from a held OA reaction record at reach 1, and the "ask me" move frame is M1-14b's.
- Answer Q1 (2026-12-05), the drag: when a grappler drags its Grappled unit, the dragged unit gets no OA on its holder
  for that step. Other hostiles still get OAs on the holder, because the holder's drag step is its own movement.
- **Answer Q2 (2026-12-05), the record: no content OA record ships, so in a real game no unit makes OAs yet.** M1-14b
  builds the trigger, the load rules, the engine path and the move frame, and tests them with fixture records
  (`AbilityFixtures.Opportunity`). Heroes get the record in M1-19b and monsters in M1-22, by then from M1-16's weapon
  choice. [The content record, `react.opportunity`, ships since M1-19a. A created hero holds it since M1-19b; a run start
  creates the hero and gives the kit, 15 coin and 2 supply since M1-19c; only tests call it until the demo (M1-25) and
  generation (M1-27). So still no unit makes OAs in a real game.]
- The `leaveZone` trigger (plan call 1): `ReactionTrigger.LeaveZone`, JSON `leaveZone` (VG:840-852). A `leaveZone`
  record must have an attack `resolve` and damage, `bonus` 0, no `effects` and no forced movement, and no `target`
  (as every reaction). It may not use `ifItChangesOutcome`, which needs a roll to judge (AB 7.3): `AbilityRules`
  refuses it at load, and setting it is refused with the new `CommandError.PolicyNeedsRoll` (greyed row "Needs a roll
  to judge") at no cost. `content.ABL145.ReactionHasPolicy` now demands a bonus of 1 or more only of wards
  (`attackRoll`, `ownSave`). A unit may hold several `leaveZone` records; each is a candidate, walked in ordinal order,
  and all share the one reaction.
- Disengage (plan call 2): `act.disengage` (action, `self`, hook `disengage`, `combatOnly`; "Disengage" is approved in
  `name_list.json`). `ActionHook.Disengage` sets a new trailing `TurnBudget.Disengaged` bit,
  cleared with the budget at the unit's own turn start and at fight start and end, so it lasts the rest of the turn. A
  second Disengage in a turn is `NoActionLeft` at no cost, like a second Dash. The bit is never carried in an opener
  charge; it is saved in `BudgetDto` and digested in `BudgetRecord`. No unit was granted it then.
  [M1-19b: a created hero holds it since M1-19b; a run start creates the hero and gives the kit, 15 coin and 2 supply since
  M1-19c; only tests call it until the demo (M1-25) and generation (M1-27). Monsters: M1-22.]
- Who provokes (plan call 3): `Queries.Provokers(rules, s, mover, dir, drag)` in `src/Core/Queries/Threat.cs`, the
  rules-true set in unit-id order: a living unit of the other faction holding a legal `leaveZone` reaction (reaction
  unused, no `noReaction`, pool spendable: `Reactions.Legal`, now internal), whose zone (Chebyshev 1, seen) holds the
  mover's square and not the square it steps to; on a drag, not the dragged unit (Q1). It is empty when the mover is
  exempt: Hidden (M1-13a ruling 4), `Disengaged`, or O4. It reads no policy, draws nothing and ignores party knowledge,
  so the player-facing preview must filter it (carried to M1-25). The "not seen" half of the `to` test follows W 8
  literally but is dormant at reach 1 (a distance-1 `to` from an in-zone `from` is always seen); reach 2+ wakes it in
  M1-16.
- The O4 reader (plan call 4; D-24): `Conditions.FearExempt` holds when the mover has an unsuppressed `fearMovement`
  instance whose source is a present unit it can see from its own square (`StepTowardFear` without the distance test).
  No `ConditionFlags` member was added, so the conditions canonical golden did not move; the `fearMovement` row in
  [`effects-vocabulary.md`](../effects-vocabulary.md) says the flag carries all of Frightened's source rules.
- The OA's resolution (plan call 5): `Resolution.Opportunity` takes the reaction, rolls through
  `Contests.PrepareAttack` and `CombatDraw.D20`, lands on a hit (damage, death, `RunEnded`), and ends the reactor's
  Hidden unless the run ended. It opens no ward window (reactions do not nest, AB 7.3; W:1010-1011), pays nothing and
  raises no `AbilityUsed`, `AbilityCostPaid`, `TargetsLocked` or `AbilityResolved` (`abilityResolved` means "own action
  resolved", AB:1235). Its events: `OpportunityAttacked(Reactor, Mover, AbilityId)`, a marker that is **not** a rule
  event, then `ReactionTaken`, `AttackRolled`, on a hit `DamageRolled`, `DamageDealt` and any `UnitDied`/`RunEnded`, then
  the reactor's Hidden `ConditionEnded`. The roll mode is the usual fold (a crawling mover gives advantage, a Dodging
  one disadvantage, a Hidden reactor advantage, a Frightened reactor with its source in sight disadvantage).
- The move (plan call 6): `ApplyMove` is check, then provoke (`Engine.Provoke`), then step (`Engine.Step`). A refused
  step provokes and draws nothing. The walk visits the provokers fixed at the step's start, in id order, stops when the
  mover is gone or the run ended, re-checks each provoker, and judges its candidates by policy: `always` fires;
  `whilePoolAtLeastHalf` fires while `Reactions.PoolAtLeastHalf` holds; `askMe` on a party provoker suspends; any other
  mode counts as `never`. A killed mover ends the command with no `UnitMoved`, no movement spent and no shrine check.
  Triggers dispatch only at the command's end, after the step, for automatic OAs too, so "never" equals "ask me, then
  decline" and "always" equals "ask me, then take". `Engine.Step` runs alone for the M1-23 planner. No 14b OA can
  displace or slow the mover, so `Step`'s re-check cannot fail and throws if it does: that throw marks W 8's
  segment-end seam, carried to M1-16. Only the mover's own `MoveCommand` step provokes: push, pull, shift, a drag's
  follow, Stand and Escape never do, and out of combat nothing provokes (`ApplyMove` is combat-only).
- The "ask me" move frame (plan call 7): `MoveFrame(Mover, Dir, Drag, Reactor, Candidate, Held)` in
  `GameState.Moving`, beside the M1-11 `Resolution`; at most one is set, and one is set exactly while a `Reaction`
  decision is pending. The decision is asked before any d20, on the reactor's square. Take resolves the OA and walks
  on; decline walks to the reactor's next candidate, then the next provoker. A reactor that declined is asked again on a
  later leaving step. Monsters are never asked (AB:593): `askMe` on a non-party unit counts as `never`.
- Persistence (plan call 8): save version 13 covers `budget.disengaged` and `StateDto.moving` (a required nullable,
  with `MoveFrameDto`); `StateRecord` is now 20 fields, the move frame digested as field 19. `CheckRunState` validates
  the frame's rules-free part (17 refused shapes); the rules-dependent part (the candidate is a `leaveZone` reaction,
  the reactor's zone holds the leaving step, the mover is not exempt) throws on resume, as `Continue` does.
- Built call (ledger R1, pre-flight): Task 4 names the provoke and step halves, which stay internal:
  `Engine.Provoke(rules, s, move, provokers, from, after, events)` and `Engine.Step(rules, s, move)`.
- Built call (Task 5 ruling): `Provoke` takes the `MoveCommand`, not just the mover, because the frame needs its
  direction and drag bit.
- **Built call (Task 5), flagged for M1-16:** a resumed move frame recomputes the provokers after the reactor
  (`Queries.Provokers` on the resumed state) instead of storing them. That equals the step-start set only while no
  reaction moves a unit or changes the mover's exemption, which holds in 14b. M1-16's Push on reactions (Topple never fires on one, W 7.2 rule 3) must
  store the list in the frame or re-verify it.
- **Hardening note (Task 6 review), for M1-16:** the resume checks after a loaded frame do not re-check the Q1
  dragged-unit exclusion, the reactor's `Hp > 0` or `CheckMove`. A hand-made save with `Drag` set and the dragged unit
  as reactor would resolve an OA that Q1 forbids. No save the engine writes reaches it. When M1-16 touches the resume
  checks, it should also require that `Queries.Provokers` holds the reactor and that `CheckMove` passes.
- Built call (ledger R2): the move frame's held set is the suspended use's held set. In 14b `Provoke` holds only
  `ConditionEnded` (a reactor's Hidden ending), and `MoveFramePersistenceTests` pins that set.
- Built calls in tests: a Grappled mover (speed 0) is refused `NoMovementLeft`, not `MovementDenied` (Surprised covers
  `MovementDenied`); when an OA kills a non-hero mover, its turn ends and the next unit's turn start refreshes that
  unit's reaction, so "the second provoker spent nothing" is read as the absence of its `ReactionTaken`. The plan's
  test name `whilePoolAtLeastHalf_with_an_empty_pool` was wrong, since an empty pool fails `Legal`; the test pins a
  below-half but spendable pool and is named
  `ThreatTests.A_holder_whose_only_OA_is_whilePoolAtLeastHalf_with_a_below_half_pool_is_still_a_provoker` (Task 3 ruling). The "reference-equal
  before and after" half of the id-order test holds by construction (the state is immutable) and stays as
  documentation; the real "draws nothing" proof is the engine-level test that a refused or exempt step leaves the
  combat counter unchanged (Task 3 ruling). Ledger R3:
  `MoveFramePersistenceTests.A_second_ask_in_the_same_step_carries_the_held_events_and_they_dispatch_once` saves and
  loads between two asks in one step, the only path that exercises a non-empty `Held`.
- Client: `OpportunityAttacked` has a quiet case in `GameController.Play`. `DamageDealt`, `AttackRolled` and
  `ReactionTaken` still fall to the default warning; the demo has no monsters, so HP display stays a client carry.
- Versions: rules version 9 ("threatened zones and automatic opportunity attacks on a unit's own step; Disengage") and
  save version 13 (`budget.disengaged` and `moving`). The content hashes were regenerated with `act.disengage` and the
  `PolicyNeedsRoll` greyed row.

### M1-15a notes for owners

Owner rulings of 2026-12-05, plan calls and calls made while building, for the owners to read; the plan is
`docs/superpowers/plans/2026-12-05-m1-15a-inventory.md`. Rules version 10, save version 14.

- Ruling 1: weapon sets are A and B. A location names the set (A or B) and the hand (main or off), and
  `Unit.ActiveSet` says which set is active; "active" and "spare" are queries (`Inventory.Active`, `Inventory.Spare`).
  The swap moves no item and emits `WeaponSetsSwapped{unit}` (M1-15b). ITEMS 18.1 now says `weaponSet(unit, A|B,
  main|off)`.
- Ruling 2: "replay rebuilds inventory from events" means an event fold. `InventoryFold.Apply(state, event)` is the
  only writer of `Items`, `NextItemId` and `Coin`; the handler emits events and folds them.
- Ruling 3: the content is `items/inventory.json`, the family and item schemas, and two real records, the Healing
  Potion (`item.potion.healing`) and the floor key (`item.key.floor`). Gear in tests is fixture records
  (`ItemFixtures`); weapon, armour and shield records arrive with M1-16 and M1-17.
- Ruling 4: M1-15 is two plans and two PRs. M1-15a is the data, the instances, the fold and the out-of-combat party
  view; M1-15b is the in-combat commands.
- Ruling 5: the new greyed reason `InCombat` ("Not during combat") carries ITEMS's "not allowed in combat" sense; the
  older `NotInCombat` keeps its AB sense ("Only in combat"). ITEMS 7.1 and 7.3 say `InCombat` now. Built call: the
  trader line of ITEMS 10.9 ("greyed: `NotInCombat`") had the same sense and was amended to `InCombat` too. Owner
  follow-up (not amended here): CONSUMABLES lines 589 and 1132 and the EVENTS design line 517 ("the ITEMS 10.9
  NotInCombat precedent") still say `NotInCombat` in the "not allowed in combat" sense; they move to `InCombat` when
  those systems are built (M1-15b for the consumables).
- Ruling 6: armour changes out of combat are refused `RestOnly` until M1-18's short rest. The gate is one function,
  `Inventory.ArmourChangeAllowed`, which returns false; M1-18 makes it read the rest. [Built in M1-18c: it is true from
  a completed rest until the next tick or fight.]
- Content (plan call 1): three content kinds, `InventoryKind` (`items/inventory.json`, ITEMS 5.1's M1 keys; any
  `packInCombat` but `action` is refused as needing client approval), `FamiliesKind` and `ItemsKind` (strict: every
  later field is refused until its step adds it). `ItemRules.Check` validates each record (kind only on consumables,
  slot by category, size, beltable, tags, and `light` only on a `mainHand` or `either` weapon). Until M1-16's
  `weapon{}`, a weapon is light if and only if its tags hold `light` (`ItemRules.IsLight`). Stack size is
  `ItemRules.StackMaxOf` (by kind or category; gear is 1). `RulesContext` gains `Inventory`, `FindItem`,
  `FindFamily` and fixture items.
- Instances (plan call 2): `ItemInstance(Id, Record, Location, StackMax, Spent, EverHeld, Origin)`, with `Count =
  StackMax − Spent`. The instance stores the `stackMax` in force at its creation (SV-15). `Spent` is the stack pool's
  one counter; M2's wand and trinket pools turn it into per-pool counts. Locations are a closed set of records:
  `WeaponSetSlot`, `ArmourSlot`, `BeltSlot`, `PackSlot` and `PartyKeys`. `GameState` gains `Items` (sorted by id),
  `NextItemId` and `Coin`; `Unit` gains `ActiveSet`. `GameState.CheckItems` checks the structure on load; legality
  (beltable, capacity, set contents) is a query, asserted by tests. Built call (pre-flight ruling P1): the slot rule is
  one helper, `ItemLocation.SameSlot`, used by `CheckItems` and the fold.
- Persistence (plan call 3): save version 14 covers `items`, `nextItemId`, `coin` and each unit's `activeSet`. A
  location writes only the fields its kind uses; a field its kind does not use, a missing one or an unknown kind is a
  format error. The digest's `StateRecord` is 23 fields and `UnitRecord` 18.
- Events and the fold (plan call 4): `ItemCreated`, `ItemMoved`, `ItemMerged` and `CoinChanged{delta, source}`. None
  is a rule event, so none fires triggers or is held. The fold throws when an event does not fit the state; slot
  overlap is checked on the final state, since an exchange passes through a state where two items name one slot. The
  transition table (`Transitions.Allows`) has 15a's rows only: out of combat, `ItemMoved` between weapon sets, belts and
  packs, and `ItemMerged` between belts and packs; nothing in combat, and nothing touches armour or the key ring.
  ITEMS 18.1 now has the merge row: a source whose count reaches 0 is deleted. Built call (P2): the test fixture
  `ItemFixtures.Seed` makes seeded items through `ItemCreated` folds, with `EverHeld` true, since they sit in party
  places.
- Capacity (plan call 5): pack capacity is the new derived number `packSlots`, `max(packMin, packBase + Strength
  excluding conditions)`, through `Effects.NumberExcludingConditions`: gear, level and offers count, and a condition
  does not. Belt capacity is `min(beltSlots, beltSlotsMax)`; belt grants are M2's. Capacity, used slots and the
  over-capacity flags are derived, never stored. `Inventory.CheckSet` is W 11.1 on a set's final contents, with one of
  two reasons: `WrongHand` (the item cannot be held in that hand) or `HandBlocked` (the other hand forbids it). W 11.1
  now names the two codes.
- The party view (plan call 6): `MoveItemCommand(Item, ItemPlace To)`, with no actor and no tick: it changes only item
  state and draws nothing. Out of combat it moves any party unit's item to any party unit's place. A pack destination
  fills matching stacks first (lowest index, then id), and any remainder takes the next pack index if it fits, or
  stays at its source. A one-slot destination (a hand, the armour slot or a belt slot) takes the item if it is empty,
  merges into a matching belt stack with room, and otherwise exchanges (the occupant goes to the item's old place).
  Stacks merge only with the same record and the same stored `stackMax` (ITEMS 12.8 now says so), and a stackable
  leaving or entering a hand always moves whole. Refusals, in this order and at no cost: `UnknownItem`, `UnknownUnit`,
  `InCombat`, `InvalidTarget`, `RestOnly`, `NotBeltable`, `WrongHand`/`HandBlocked` (the destination set, then the
  source set), `OverCapacity`, `BeltFull`, `PackFull`. [Since M1-18c `Untrained`, for armour entering an armour slot,
  comes between `InvalidTarget` and `RestOnly`.]
- **The over-capacity pack (owner ruling, 2026-12-05).** An item in an over-capacity pack (after a capacity loss,
  ITEMS 5.4) can leave by any move: to an empty place, into a matching belt stack, into another unit's pack with
  room, or by an exchange that does not grow the pack (the occupant costs the same or less than the item: a longsword
  out and a handaxe in keeps the pack over; a shield out and an orb in brings it under). An exchange that would grow
  an over-capacity pack (a dagger out, a greataxe in) is refused `OverCapacity`, and nothing may move into one
  otherwise. A pack under capacity still refuses an exchange that would push it over (`PackFull`). Plan call 6 had
  counted the occupant's pack as a receiving place measured before the command, which refused even equal swaps;
  that could strand a held weapon while 15a has no drop. Built in `PartyView.CheckRoom`; pinned by
  `PartyViewTests.An_exchange_out_of_an_over_capacity_pack_is_refused_only_when_it_grows_the_pack`.
- New `CommandError` members and their greyed rows (`"doc": "items"`, strings `items.greyed.<Id>`): `WrongHand` ("Can't
  be held there"), `HandBlocked` ("The other hand is in the way"), `UnknownItem` ("Unknown item"), `InCombat` ("Not
  during combat"), `RestOnly` ("Only at a rest"), `NotBeltable` ("Can't go on the belt"), `BeltFull` ("Belt full"),
  `PackFull` ("Pack full"), `OverCapacity` ("Over capacity") and `LocationOccupied` ("That place is taken", the
  worn-items reason, reserved for M2 and returned by nothing yet). The parity test now reads each row's `doc`. Built
  call: `WrongHand` and `HandBlocked` were added first (Task 5's `CheckSet` needed them), so the enum appends them
  before the other eight; nothing persists a `CommandError` by number.
- Command log: `MoveItemCommand` is logged as type `moveItem` with `item`, `place` (`weaponSet`, `armour`, `belt` or
  `pack`) and `owner`, and with `set` (`A` or `B`), `hand` (`Main` or `Off`) and `index` written exactly when they differ
  from `A`, `Main` and 0, whatever the place kind (as `drag` is). A mismatch with the kind is the engine's
  `InvalidTarget`, not a log error. These fields on another command type, or another type's fields on a `moveItem`,
  are a format error.
- What 15a proves (plan call 7): `InventoryReplayTests` runs a scripted out-of-combat sequence (seeded through
  `ItemCreated` and `CoinChanged` folds, then merges, an exchange, partial pack moves and refusals, with a save and load
  in the middle), folds every event onto the initial state and gets the final inventory; every step leaves both stream
  counters, `Tick`, `Phase` and `NextEventSeq` unchanged. `InventoryAssert.Holds(rules, before, after)` checks ITEMS
  19.2's invariants after every step of the script and of 20 seeded random sequences of 60 commands, accepted and
  refused (every fourth seed starts with a pack over capacity after a gear Strength effect is removed; the generator
  is a test-side integer hash, never the game's streams). M1-15b reuses `Holds` for every in-combat command.
- **Forward risk for M1-18:** if `ArmourChangeAllowed` returned true today, the handler would emit `ItemMoved` for
  armour, which the fold refuses (the table has no armour rows). It is unreachable in 15a. M1-18 must route armour
  through `ItemEquipped`; a comment in `PartyView` says so. [Built in M1-18c: every armour move is an `ItemEquipped`.]
- Client: nothing new. The item events have no quiet cases yet (M1-15b), and no client screen sends `MoveItemCommand`.
- Carries: M1-15b (set swap, Retrieve, pickup, `ground`, `claimed`, `carried(monster)`, the holder-death drop, the
  remaining greyed reasons, the full 19.2 property tests, the client's quiet cases); M1-16 (`light` into `weapon{}`);
  M1-17 (armour and shield records); M1-18 (`ItemEquipped`, the armour gate, drinking, supply); M1-19 (kit issue's
  events, built in M1-19c); M1-33 and M1-37 (`MarkerCreated`, moved from M1-15 to M1-33; `ItemTaken`, `ItemLeft`, Equip now,
  `basePrice`, loot fields); M2 (`ItemRevealed`, `ItemSold`, `ItemBought`, `ItemSplit`, Hand over, Administer, Take
  from Downed, trinkets). Each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md).
- Versions: rules version 10 ("item instances and the out-of-combat party view's MoveItem command") and save version
  14 (`items`, `nextItemId`, `coin` and `activeSet`). The content hashes were regenerated with the three item files,
  the item strings and the greyed rows.

### M1-15b notes for owners

Owner rulings of 2026-12-05, plan calls and calls made while building, for the owners to read; the plan is
`docs/superpowers/plans/2026-12-05-m1-15b-combat-items.md`. Rules version 11, save version 15. ITEMS 7.1, 7.2, 7.3,
18.1, 18.3 and 19.2 and consumables 14.5 are amended, each change marked **(M1-15b, owner 2026-12-05)** or **(M1-15b
plan call N)**.

- Ruling 1: the fight id is a counter, `GameState.FightCount`. It starts at 0 and `Turns.BeginCombat` raises it by 1
  (it draws nothing); while `Combat` is set, the current fight's id is `FightCount`. `CombatState` is unchanged.
- Ruling 2: the fold tracks combat across a stream. `InventoryFold.ApplyAll` seeds an in-combat flag from the state,
  sets it on `CombatStarted`, clears it on `CombatEnded`, and passes it to each item event's transition check. No
  event's shape changed for this. `InventoryFold.Apply(state, event)` still reads `state.CombatActive`.
- Ruling 3: a party unit other than the hero that dies drops everything it holds, claimed items included, to the
  ground with `ItemDropped{death}`, just as a monster does. ITEMS 18.1 gains the death rows from the party places
  (weapon sets, armour, belt, pack, claimed) to `ground`; flagged for the ITEMS owner.
- Ruling 4: a mid-fight pickup puts only weapons in the spare set (the literal ITEMS 7.1). Shields, foci, armour,
  non-beltable consumables and anything else are claimed. **Contradiction for the AB and ENM owners:** AB 7.2
  (AB:496) and ENM 15.8 (ENM:2993-2994) send any pickup to "an empty spare set". ITEMS owns the row; ITEMS 7.1 records the
  contradiction. **Confirmed 2026-12-09 (open decisions ruling 1):** AB 7.2, ENM 15.8, I-8 and W 3.1 corrected.
- Ruling 5: pickup and Retrieve top up matching belt stacks (ITEMS 6.2, 7.1), with new in-combat merge rows in ITEMS
  18.1. A partial Retrieve still costs the action; a Retrieve that would move no dose is refused `BeltFull`.
- Ruling 6: Retrieve out of combat is free. `RetrieveCommand(Item, ItemPlace To)` names its destination as
  `MoveItemCommand` does (a belt index, or the spare set and a hand) and shares the party view's placement checks
  (`PartyView.Matches`, `PartyView.CheckSet`).
- Ruling 7: `HardRequirement` is a `CommandError` with a greyed row and string, returned by nothing (the
  `LocationOccupied` precedent). `StrengthThreshold` is a greyed row and string only, with no `CommandError` member: it
  is a warning (AR 16.3, W 10.1), and M1-16 builds the warning query.
- Ruling 8: a holder drops on death whenever it dies; out of combat the ground item's fight id is 0. The drop square
  is the holder's square if it is passable, else the nearest passable square by grid distance, then by the direction
  order N, NE, E, SE, S, SW, W, NW, then by square index (ENM 15.6). In M1 "safe" means passable (in bounds and not a
  wall); M1-30 adds the hazard test.
- Locations (plan call 1): `LocationKind` appends `Ground`, `Claimed` and `Carried`, with the records
  `GroundSpot(Square, FightId)` (no holder), `ClaimedBy(Unit, FightId)` and `CarriedBy(Monster)`. None has slots, so
  any number of items share a square or a holder. `GameState.CheckItems` now takes the map and the fight count and
  refuses a ground square out of bounds or on a wall, a ground fight id outside `0..fightCount`, a claimed fight id
  outside `1..fightCount`, a carried holder that is not an existing enemy, any other held kind whose holder is not an
  existing party unit, and a negative fight count. `Inventory.InPartyPlace` (moved from `PartyView`) is true only for
  weapon sets, armour, belt and pack, so `MoveItemCommand` on a ground, claimed or carried item is `InvalidTarget` and
  never throws. `Inventory.IsSpareEmpty` is ITEMS 5.2's "empty only when both hands are empty".
- **Known gap (plan call 1): no load check ties `Combat != null` to `FightCount ≥ 1`.** About 80 existing tests build a
  fight by hand with `FightCount` 0 and hold no claimed or ground items; core code never clamps or defaults a fight id.
  A hand-made save with a fight on and `fightCount` 0 loads, and a pickup claim in it would write fight id 0, which
  the next load refuses. No save the engine writes reaches it (`Turns.BeginCombat` raises the count, and the 15b tests
  use `ItemFixtures.Fight`, which does too). Closing it means migrating those tests to `ItemFixtures.Fight`.
- The transition table (plan call 2) is now rows of (from kinds, to kinds, phase, event), with the new events
  `Dropped` and `Claimed`: in combat, pack to belt or weapon set (`Moved`) and pack to belt (`Merged`) for Retrieve;
  ground to belt or weapon set (`Moved`), ground to belt (`Merged`) and ground to claimed (`Claimed`) for pickup; in any
  phase, carried, weapon set, armour, belt, pack and claimed to ground (`Dropped`) for the death drop. Every other
  combination is forbidden, and `PartyKeys` is in no row. Armour leaves its slot only by a death drop.
- **The set swap** (plan call 4): `SwapWeaponSetsCommand(Unit)`. Refusals, in order and at no cost: `UnknownUnit`,
  `InvalidTarget` (not a party unit), then in combat only `NotYourTurn`, the bonus-action denial of a held condition
  (`BonusActionDenied`) and `NoBonusActionLeft`. It emits `WeaponSetsSwapped{unit}`, which the fold applies by
  flipping `Unit.ActiveSet` (ruling 2 of M1-15a widened to `ActiveSet`). In combat it spends the bonus action (the
  handler writes the budget, as `ApplyStand` does; no cost event); out of combat it is free. Swapping to an empty set
  is allowed.
- **Retrieve** (plan call 5): `RetrieveCommand(Item, ItemPlace To)`, from `To.Owner`'s pack to its belt or its spare
  set. Refusals, in order and at no cost: `UnknownItem`; `UnknownUnit` (the owner); `InvalidTarget` (the owner is not a
  party unit, the item is not in the owner's pack, the place is not a belt or weapon set, a field the kind does not
  read is non-default, the belt index is negative, the set is not the spare, or the spare set is not empty: Retrieve
  never exchanges, and `LocationOccupied` stays reserved); **the failsafe check**: in combat, a failsafe (category
  `talisman`) is refused `InCombat`, before the turn checks, because ITEMS 7.1, AB 7.2 and consumables 14.5 all say
  it is never retrieved in combat; then in combat only `NotYourTurn`, the action denial (`ActionDenied`) and
  `NoActionLeft`; `NotBeltable`; `WrongHand` or `HandBlocked` on the spare set's final contents; then, for a belt only,
  `OverCapacity` (the belt is over before the command) and `BeltFull` (an index at or past the capacity, or a slot
  holding a non-matching item or a matching stack with no room). Cost: the action in combat (`packInCombat: action`),
  free out of combat. **Retrieve merges only into the named slot:** a belt slot holding a matching stack takes
  `ItemMerged` of as many doses as it has room for, and the remainder stays in the pack, even when another belt slot
  holds a matching stack with room. This is the party view's one-slot rule (M1-15a); ITEMS 6.2's "fill matching stacks
  first, lowest index first" applies to pickup's automatic destination. Otherwise the item moves whole with
  `ItemMoved`.
- **Pickup** (plan call 6): `PickUpCommand(Unit, Item)`, in combat only, for party units only (ENM:2901). Refusals, in
  order and at no cost: `UnknownItem`, `UnknownUnit`, `NotInCombat` (ITEMS 7.1's "n/a" out of combat), `NotYourTurn`,
  `InvalidTarget` (not a party unit, the item is not on the ground, or it is a key: keys are M2-14's (D-06)),
  `NotAdjacent` (Chebyshev distance over 1, with no line-of-sight test) and `NoFreeInteraction`. Cost: the turn's free
  interaction. It never refuses for room or requirements (ITEMS 7.1, 12.9). Destination, automatic: a beltable item
  first fills the unit's matching belt stacks (lowest index, then id; `ItemMerged`), then any remainder takes the
  lowest free belt index below the capacity unless the belt is over capacity (`ItemMoved`); a weapon takes the empty
  spare set's main hand (`ItemMoved`); whatever is still on the ground is claimed whole (`ItemClaimed` to
  `claimed(unit, FightCount)`), so no `ItemSplit` is needed. Ground items from an earlier fight, fight id 0 included,
  can be picked up.
- **Wording amendment for the ITEMS owner (plan call 6):** ITEMS 7.1's "A consumable goes to a free belt slot or a
  matching stack" now reads "A beltable item": any consumable but a remedy, and every scroll, wand and talisman
  (`ItemRules` rule 4). ITEMS 5.2 makes the belt the only in-combat place for all four, so the beltable scroll, wand
  and talisman are read as consumables here; a remedy is claimed.
- **Owner question for the ITEMS owner (controller ruling while building, Task 6):** on a belt that is over capacity,
  pickup still merges doses into matching stacks; only the free-slot placement is skipped. Belt capacity counts
  stacks, so a merge adds none, and plan call 6 places "unless over capacity" on the free-slot step only. Retrieve, by
  contrast, refuses `OverCapacity` outright on an over-capacity belt. Unreachable in M1, where belt capacity is fixed
  (`min(beltSlots, beltSlotsMax)`, belt grants are M2's). Should pickup refuse to merge too? The cost of "yes" is a
  one-line guard in `CombatItems.Destination` and a flipped test
  (`PickUpTests.An_over_capacity_belt_still_takes_doses_into_matching_stacks`). **Ruled 2026-12-09: kept as built (open
  questions ruling 8; [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.8).**
- **Owner question for the conditions owner (plan call 6):** pickup has no condition-denial step.
  `AbilityUse.Denied` returns nothing for `CostKind.Free`, and `Denies` has no free-interaction field, so in M1 an
  Incapacitated unit (Stunned, Held, Asleep, Frozen, Petrified) or a Surprised one can still pick up on its turn
  (`PickUpTests.A_stunned_unit_can_pick_up_in_M1` pins this and points here). Should `Denies` gain a free-interaction
  flag, or should Incapacitated imply no free interaction? The answer also covers M2's Hand over and Take from Downed.
  **Ruled 2026-12-09 (open questions ruling 9; [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.9):** Incapacitated and Surprised deny the free
  interaction, and `denies` gains it; built by M1-25 at the latest (**lead's call**).
- **Owner question for the ITEMS and consumables owners (found while documenting):** ITEMS 7.1 and consumables 14.5
  forbid a failsafe only for Hand over, Take from Downed and Retrieve in combat, so a failsafe on the ground (dropped by
  a dead ally) can be picked up to the belt in combat, although 14.5 says the phial changes place only out of combat.
  Unreachable in M1 (no failsafe content; the phial is M2). Should pickup refuse a failsafe in combat? **Ruled
  2026-12-09 (open questions ruling 10; [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.10):** refused, as CN 14.5; built with ruling 9, tested by
  M2-03.
- **The holder-death drop** (plan call 7): in `Harm.Deal`'s non-hero branch, after `UnitDied` and before the removal,
  every item whose location's holder is the dying unit (carried, every party place, claimed) gets one
  `ItemDropped(item, unit, from, GroundSpot(square, fightId), Death)`, in id order, each folded at once. The events
  come in the order `UnitDied`, the drops, then the removal's source-tied ends. The drop happens while `Combat` is
  still set (the win check comes later, in the settle loop), so a fight won by that kill drops with the fight's id.
  The fight id is `FightCount` in combat and 0 out of it. `PartyKeys` items have no holder and stay. The hero's death
  ends the run and drops nothing (DH 20.3 step 7). A party unit cannot die out of combat in M1 (the `OutOfCombat` floor
  stops its HP at 1 while no fight is on), so only monsters make fight-id-0 death drops in M1. **Ring order beyond ring
  1 (plan call 7):** `Drops.Square` searches rings at Chebyshev distance 1, 2, …; within a ring the lowest direction
  whose offset equals the signs of the square's offset wins, so (+1,−2) and (+2,−1) are both NE and (0,−2) is N, then
  the lowest square index. ENM 15.6 names directions for ring 1 only, so this is a plan-level reading, recorded in
  ITEMS 18.1 for the ENM owner. In M1 a dying unit always stands on a walkable square, so only the `Drops_Square`
  test reaches the ring search. A map with no walkable square throws.
- **Note for the ENM owner:** ENM 19.3 (ENM:3748) lists `ItemDropped {unit, item, square, reason}`. The built event is
  `ItemDropped(Item, Unit, From, To = ground(square, fightId), Reason)`, with `DropReason { Death }` (M2 appends
  `Routed`, `Yield`, `Disarmed`); the source location and the fight id are there so a replay rebuilds the state
  (ITEMS 18.3). `ItemClaimed(Item, From, To = claimed(unit, fightId))` and `WeaponSetsSwapped(Unit)` complete the new
  events. None is a rule event.
- Saves (plan call 3): save version 15 adds `fightCount` (required) and the location kinds `ground` (`x`, `y`,
  `fightId`), `claimed` (`unit`, `fightId`) and `carried` (`unit`). Each kind writes only the fields it uses, and a
  field its kind does not use is a format error, so the 15a kinds now refuse `x`, `y` and `fightId` too. Version 14
  saves are refused. The digest's `StateRecord` is 24 fields (field 23 `FightCount`) and `LocationRecord` 8 (fields 5
  `x`, 6 `y`, 7 `fightId`, each written where the kind uses it).
- Rules version 11: the weapon-set swap and Retrieve, in and out of combat, pickup in combat, and the holder-death
  drop. None of the three commands takes a tick or draws from a stream: `Tick`, `Phase` and both stream counters are
  unchanged, and a refusal returns the same state with no events.
- Command log: `swapWeaponSets` writes `unit`; `retrieve` writes `item`, `place` (`belt` or `weaponSet`), `owner`,
  and `set`, `hand` and `index` exactly when they differ from `A`, `Main` and 0 (the 15a rule); `pickUp` writes `unit`
  and `item`. `CommandLog.FromDto`'s item-field guard is a per-type allow-list: `moveItem` and `retrieve` accept the
  place fields, `pickUp` accepts `item`, and every other type refuses all of them. Each new type refuses every field
  it does not read (`dir`, `decision`, `option`, `skill`, `ability`, `mode`, `drag`, and `unit` on `retrieve`).
- New `CommandError` members, appended after `LocationOccupied`: `NotAdjacent` ("Not next to it") and
  `HardRequirement` ("Requirement not met"; reserved, returned by nothing). One more greyed row has no member:
  `StrengthThreshold` ("Too heavy to wield well"). All three rows use `"doc": "items"` and the strings
  `items.greyed.<Id>`. The content hashes were regenerated.
- What 15b proves (plan call 8): `InventoryAssert.Holds` now also checks that every key is on the key ring, on the
  ground or carried; that in combat no pack's contents change except by Retrieve or a death drop; that no armour
  moves except by a death drop; and the fight-id bounds. A death drop counts as one only when the holder is gone, the
  item is on the ground, and its fight id is the current fight's, or 0 out of combat.
  `InventoryReplayTests.Random_sequences_over_every_item_command_keep_the_invariants` mixes every item command,
  `EndTurnCommand`, fixture kills and combat starts over fixed seeds, checks `Holds` and the fold after every step,
  and fails naming any path it never reached. `Folding_a_whole_fight_from_an_empty_inventory_rebuilds_items_and_active_sets`
  replays a scripted fight (a monster's drop, pickups, a Retrieve, a swap, a save and load, an ally's death, the win,
  an out-of-combat move) by folding every event.
- Client: `GameController` gives `ItemCreated`, `ItemMoved`, `ItemMerged`, `CoinChanged`, `ItemDropped`,
  `ItemClaimed` and `WeaponSetsSwapped` quiet cases; no client screen sends the new commands (M1-25).
- Carries, each listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md): M1-33 (the claimed→pile row, the
  flee pile and 19.2's flee clause; M2-25; M1 ships no party flee (open questions ruling 13)); M1-33 and M1-37 (the rows from `ground` and
  `claimed` to the summary, and the ENM 15.8 auto-gather); M2-14 (key pickup and drop, and hazards in
  `Drops.Square`; D-06); M1-16 (the `StrengthThreshold` warning query, and attacks reading `ActiveSet`); M1-17 (shield AC
  from the active set); M1-25 (the pickup and Retrieve UI, and a ground-pile marker). M2: routed, yield and disarmed
  drops, Hand over, Administer, Take from Downed, `ItemSplit` and Steal.
- Follow-up from M1-15a: consumables 14.5 now says `InCombat` for the phial's in-combat Retrieve refusal. Consumables
  line 589 and the EVENTS design line 517 still say `NotInCombat` in the "not allowed in combat" sense; they move when
  those systems are built.

### M1-16a notes for owners

Owner rulings of 2026-12-05, plan calls and calls made while building, for the owners to read; the plan is
`docs/superpowers/plans/2026-12-05-m1-16a-weapon-data.md`. Rules version 12, save version 15. W 19, 20.1, 21.1 and 22,
ITEMS 12.3 and 12.10, `effects-vocabulary.md` and MAIN 2 are amended, each change marked **(M1-16a, owner
2026-12-05)** or **(M1-16a plan call N)**. M1-16a ships weapon data and content rules only: no attack reads a weapon
yet, and no combat behaviour changes.

Rulings (owner, 2026-12-05):
- Ruling 1: M1-16 is four PRs: 16a weapon data and content rules, 16b the weapon attack, 16c verbs and dual wielding,
  16d threat and reactions. The attack, verb and reaction questions are asked at the start of each later step.
  The M1-16b questions were ruled 2026-12-09 ([M1-16b rulings record](../superpowers/specs/2026-12-09-m1-16b-rulings-design.md)).
  16b ships as two PRs, 16b-1 and 16b-2, under one save bump (owner answer, 2026-12-09).
- Ruling 2: the SRD check came first. Every SRD-derived die, name and mastery was checked against the public SRD
  5.2.1, and the table is in W 19.1 (D-26, struck through above). The check settled the adapted verb list: Push,
  Topple, Cleave, Vex and Graze are adapted; Nick is not.
- Ruling 3: W 21.1 rule 14 counts wave-gated stub family records. Every M2 and Later family of the W 17 catalogue
  ships as a data-only stub (`wave`, `tags`, `training`; focus stubs a minimal `focus{}`), with no items.
- Ruling 4: rules 6–11 are split. 16a builds and tests the runnable halves (rule 6's flat and the W-17 die and band
  value on fixtures; rules 9–11 on fixtures); rule 6's guard half and rule 7's counting go to M1-22.
- Ruling 5: the trident keeps 1d6 / v1d8, `srd` plus `adapted`, citing the SRD Trident row ("one die step lower
  (9.3, Appendix A)").
- Ruling 6: Push keeps 1 square, a documented adaptation (W 19).
- Ruling 7: Topple and Cleave become optional ("may"), on by default like Push; the verb record carries `optional`.
  The opt-out input arrives with the attack and verb input (M1-16c or later). Topple is relabelled adapted.
- Ruling 8: `either` is retired for weapons. A weapon is `mainHand` or `twoHand`, and `weapon.light` governs the off
  hand (ITEMS 12.3 and 12.10 amended).
- Ruling 9: stubs carry the settled facts: the W 13 improvised die, the W 17 verb (an M1 verb, or a data-only M2 stub
  verb record), and `srd` and `adapted` on the trident and heavy crossbow. Rules 1 and 15 run over every family.
- Ruling 10: `CREDITS.md` ships at the repository root with `CreditsTests`; the in-game display is carried to M1-37
  and M1-39.
- Ruling 11: only the SRD 5.2.1 statement ships; the SRD 5.1 rarity-name statement is not added (D-27, ruled 2026-12-09).

Plan calls (lead's calls, flagged for review):
- Call 1 (files and kinds): two new content kinds, `items/verbs.json` (`VerbsKind`, ids `verb.*`) and
  `items/weapons.json` (`WeaponsKind`, one object, record id `weapons`), neither read by generation, so
  `genContentHash` does not move. `RulesContext` gains `Weapons` (the loaded tuning, else `WeaponsTuning.Default`),
  `FindVerb` and `Verbs`. The dice parser moved from `AbilitiesKind` to `ContentJson.Dice`, with no second parser.
- Call 2 (the `weapon{}` block): `ItemDefinition.Weapon` (`WeaponDefinition`: dice, versatile dice, damage type and
  alternate type, rider flag, hands, light, finesse, reach, `minReach`, range, thrown range, loading, `pointBlank`,
  verb). The strict DTO refuses `strengthClass`, `training` and `ability` on an item (W 21.1 rules 5 and 8). `ItemRules`
  rule 6 is "a weapon item has `weapon` exactly when its category is weapon"; rule 7 refuses chassis tags (`light`,
  `heavy`, `finesse`, `reach`) on weapon and focus items; rule 8 ties `twoHanded` to `twoHand`; rule 9 refuses
  `light` on a two-handed weapon. `ItemRules.IsLight` reads `weapon.light`, and `LightTag` is gone.
- Call 3 (family fields): `wave`, `training`, `strengthClass` (family only), `verb`, `improvised {dice, haftStrike}`,
  `focus {tradition, hands}`, `srd`, `srdSource`, `adapted`. An item naming a stub family, or a focus family, is
  refused at load. The new keys are weapon and focus only for now; armour families get their own typed fields in
  M1-17. `defaultMonsterProfile` is not built (M1-22).
- Call 4 (verb records): the 11 M1 verbs, plus data-only stub records for the four M2 verbs the stub families name
  (`verb.hook`, `verb.vex`, `verb.flourish`, `verb.puncture`), so rule 1 runs literally over every family; 15 verbs in
  all. Each verb has `<id>.name` and `<id>.text` strings; `text` is not a record field. **The verb fields other than
  `kind`, `wave`, `srd`, `srdSource` and `adapted` are provisional until M1-16c and M1-16d:** `trigger`, `modes`
  (deliveries: `melee`, which includes reach, `thrown`, `launcher`), `previewHint`, `policy`, `ownTurnOnly`,
  `optional` semantics and the per-verb `effectKinds`. They may be reshaped there with a rules-version bump and no
  compatibility promise. `policy.filter: nonMinion` ships as data with no reader. `hook` is not built (M1-16c).
- Call 5 (the tuning): `weapons.json` holds the W 20.2 values verbatim; `precisionLaunchers.enabled` is refused unless
  false ("changes only through the W 6.5 gate").
- Call 6 (W 21.1): the table [below](#w-211-on-the-m1-data); the checks share `WeaponRecordCheck`, and
  `StrictDominanceCheck` reads the first item of each family (training ignored).
- Call 7 (queries, `Weapons`): the attack ability, versatile and thrown dice, reach, the Strained warning, improvised
  and unarmed profiles, `InertOnMinion`. No combat code reads them yet. Training is read from the family only.
- Call 8 (`MonsterWeapons`): the W-17 die (the largest die of the grip in use), the band value in permille, the flat
  check, the band check and the level-0 minion waiver; the Precision term is built in M1-16b-1 (`PrecisionAt`, `BandEvPermille`'s launcher input).
- Call 9 (credits): `CREDITS.md` at the repository root, the SRD 5.2.1 statement word for word.
- Call 10 (versions and evidence): below.
- Call 11 (the `onHit` re-carry): the "M1-16" texts in `src/Core/Abilities` and `Threat.cs` now name 16b (the `onHit`
  cost, the attacks-per-action counter) or 16d (per-holder reach); message and comment edits only.

Record shapes and stubs:
- Stubs are families whose `wave` is later than the build wave. Rules 1, 2 (its family-wave half) and 15 read every
  weapon family, stubs included; **rule 8 reads built-wave families only** (`wave` at most `Waves.Build`), since a
  stub's `strengthClass` arrives with its items. Stubs count for rule 14.
- Stub verbs (M2/Later) ship as data-only records so rule 1 runs over every family (plan call 4).
- `either` is retired for weapons (ruling 8). The `EquipSlot.Either` member stays; no category uses it now.

Calls made while building, flagged for review:
- The staff stub carries `verb.parry` (W 17.8; ruling 9). Its `srd` flags (the SRD Quarterstaff row) wait for M2 with
  the other stubs' flags; so do the sabre's (the SRD Scimitar row).
- Any item in the active set's off hand, not only a weapon, blocks the versatile die (`Weapons.DamageDice`; W 11.2).
- The Strained warning reads Strength excluding conditions, with gear counted (owner question (a); ruled 2026-12-09,
  open questions ruling 1).
- `WeaponContentTests.No_reach_weapon_carries_Topple` pins the W 8 review-checklist value under the W 21.1 table.
- Parry's and Receive's `<id>.text` strings say their policy and target filter in plain English ("by default", "Not
  against minions") rather than W 7.1's `ifItChangesOutcome`, `always` and `nonMinion`; `VerbRecordTests` refuses a
  record field or enum value in any verb text.

Versions and evidence:
- Rules version 12 (the item schema, the weapon tuning, verb records, and `light` read from `weapon{}`); save version
  15, unchanged: `git diff main -- src/Core/Persistence src/Core/State` is empty. The content hashes were regenerated:
  `Manifest` and `Display` changed, `genContentHash` did not.
- The combat goldens pass unedited, and `git diff main` is empty for each: `CombatScenarioTests`
  (`A_scripted_fight_replays_identically`), `DamageReplayTests` (`A_scripted_attack_and_damage_sequence_replays_identically`,
  `Reserving_h_roll_moves_no_combat_draw`), `ContestReplayTests.The_seed_7_contest_dice_are_pinned`, `DecisionTests`
  (`Shrine_step_for_seed_7_is_pinned`, `Shrine_step_for_seed_12345_is_pinned`),
  `OpenerTests.Golden_N_initiative_dice_then_the_opener_roll` and
  `RunStreamsTests.Seed_7_derives_the_pinned_keys_at_counter_zero`; so is `src/Core/{Persistence,State,Engine,Combat}`
  and `src/Core/Abilities/Resolution.cs`. The 49-cell `WeaponSetVerdictTests` table was pinned in its own commit
  before the light rewire and is unchanged since.

Owner questions:
- (a) W 10.1 reads Strength **with** gear for the threshold (excluding conditions, as pack capacity does), while AR
  7.1 reads Strength without gear (call 7; cross-spec B2). No M1 gear changes
  Strength, so nothing behaves differently yet. Which one? **Ruled 2026-12-09 (open questions ruling 1; [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md)
  1.1):** with gear, excluding conditions; AR 7.1 is amended to match.
- (b) "Receive" has no approved-final name row: `naming/name_list.json:5544` is a rename row (cross-spec N1). **Ruled
  2026-12-09 (open questions ruling 2; [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.2):** a row is added to NP appendix B.8.
- (c) The `effectKinds` list: six M1 verbs (Topple, Cleave, Skewer, Nick, Aim, Graze) declare none of W 20.1's 10
  example kinds, so rule 10's copy rule is blind for them. Add kinds such as `condition`, `secondTarget` and
  `extraAttack`, or accept the blind spot? W 20.1's sentence is not amended until this is answered. **Ruled 2026-12-09
  (open questions ruling 3; [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.3):** W 20.1 gains `condition`, `secondTarget`, `extraAttack` and
  `missDamage`.
- (d) For the conditions owner: CO 18.4 and CO:2088-2092 still word Topple as automatic; ruling 7 makes it optional.
  **Ruled 2026-12-09 (open questions ruling 4; [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.4):** CO 18.4 amended.
- (e) Drop W 6.4 from M1-16's Implements list (RM:750)? No M1 code reads it (critique A5). W 6.4 is not amended.
  **Ruled 2026-12-09 (open questions ruling 5; [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.5):** dropped; read in M2-G4.
- (f) C9: how do W 21.2 items naming non-M1 content (Vex, Executioner's Stroke, Notched, Thunderous, Hook, Keep Back,
  Kiter's Step, Ready Shot, Settled Aim, the staff, the hand crossbow) count toward Done-when box 1? (The shared minion
  slot of test 31 is not non-M1 content: it is a named M1-22 carry.) **Ruled 2026-12-09 (open questions ruling 6;
  [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.6):** they do not count toward box 1; each carries to its own wave (Thunderous, Kiter's Step,
  Keep Back and Settled Aim to M1-16e).
- (g) The M1-15b ruling 4 contradiction (a mid-fight pickup goes to the spare set: ITEMS 7.1 against AB 7.2 and ENM
  15.8) is live once real weapon records ship (code-carries §7). **Ruled 2026-12-09 (open decisions ruling 1; [record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.1):** only a weapon goes to the spare set; M1-15b ruling 4 stands.
- (h) The W-17 level 0 waiver (W 15.1: a level 0 minion "rolls d4 with flat 0 and passes the band"): does it cover
  the verb terms (a Cleave or Skewer second target, Graze), or only the bare die? As built (plan call 8),
  `MonsterWeapons.InBand` waives only a band value of exactly 2.5, so a level 0 handaxe, greataxe, spear or
  Strength-above-0 greatsword minion at d4 flat 0 fails the band (a spear minion is 3.25). (A light crossbow minion
  fails either way: it is Dexterity-rolled, and Exploit is never waived.)
  `MonsterWeaponTests.A_level_0_Strength_spear_minion_at_d4_flat_0_is_not_waived_pending_owner_question_h` pins the
  built reading. M1-22 consumes the answer. **Ruled 2026-12-09 (open questions ruling 7; [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) 1.7):** the
  whole weapon at d4 flat 0, verb terms included; Exploit is never waived. M1-22 flips the test.

Carries, each listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md#m1-16-weapons-and-attacks): M1-16b,
M1-16c and M1-16d (the split list in M1-16); M1-17 (Pry and the shield, the shield bash, armour family fields); M1-22
(rule 6's guard half, rule 7's counting, `defaultMonsterProfile`, the monster rows, test 31's shared minion slot,
owner question (h)); M1-37 and M1-39 (the SRD 5.2.1 statement in the shipped build); M1-16e (the property engine); M2
(the stubs' dice, items, verbs and SRD flags, among them the staff's Quarterstaff and the sabre's Scimitar citations).

### CO 20.1 on the M1 data

M1-13a plan call 14 (owner ruling 3 of 2026-12-03): every CO 20.1 bullet is a load refusal, a static check that passes on
`content/`, or a named deferral. The `content.CO201.*` checks run on the production content only; the test fixtures
are exempt. Two more checks back the rows: `content.CO201.M1WaveLimits` (CO 18.1: no `saveEnds`, `charges`, `decay` or
`staged` duration, and no cancel, override, transform or suppress relation, in `content/`, the duration overrides of
the ability `effects` object form in `abilities/abilities.json` included) and
`content.CO201.ConditionNames` (a `<id>.name` name string for every condition id, its text an approved-final name in `naming/name_list.json`). `Co201CheckTests` parses this table.

| # | CO 20.1 bullet | Kind | Where |
|---|---|---|---|
| 1 | A condition or an application-level override breaks its tier band, the party-facing limits, save-ends caps, decay starts, charges fallbacks or the out-of-combat limit | refusal | only the enemy-facing side fails the build: `ConditionRules.CheckBand` and `CheckOutOfCombat` refuse at load and on a duration override; the party-facing side is not a build failure, it is resisted `PartyFacing` at insert |
| 2 | Monster or trap hard control, or a hard-capable property, placed where the depth gates forbid it | deferral | M1-22 (monster and trap placement data); the runtime depth gate (guard 3) is built |
| 3 | A terrain square applies a hard condition | deferral | M2 (no condition terrain in M1, CO 21) |
| 4 | A staged duration on any condition but Calcifying | check | `content.CO201.StagedOnlyCalcifying` |
| 5 | A save-ends save the condition auto-fails | check | `content.CO201.SaveEndsNotAutoFailed`, on the condition records and on each ability `effects` duration override in `abilities/abilities.json`, read against the condition it names (CO 17.1) |
| 6 | A hard condition has other than exactly one downgrade | refusal | `boss.downgrade` required on every hard record but an `engineState` one, refused on any other, and resolved by the rules context |
| 7 | A hard condition from an at-will, a reaction or a terrain square | refusal | the rules context refuses a hard condition on an at-will or reaction ability; terrain squares are M2 |
| 8 | `worsen` on an ability that is not limited or on cooldown | refusal | the ability `effects` object form refuses `worsen` on an ability that is not limited (M1-13a Task 4) |
| 9 | A cancel not declared on both sides, or a relation partner that does not resolve | refusal | the rules context's relation checks; `content.CO201.M1WaveLimits` keeps cancels out of M1 content |
| 10 | A transform with no fallback, or two relations covering the same pair | refusal | `ConditionsKind` refuses a transform without a fallback and a repeated kind and partner; the rules context the cross-record pairs |
| 11 | A tag not in the registry | refusal | `ConditionsKind` refuses an unregistered tag (`Conditions.Tags`), relation selector tags included, and an unknown cure (`Conditions.CureIds`) |
| 12 | A trait set breaks the tag immunity budget | deferral | M1-22 (monster traits; no M1 trait grants tag immunity) |
| 13 | Agency in party-facing content | deferral | M2 (the agency conditions arrive in M2; no M1 record carries `agency`) |
| 14 | A lingering condition denies a turn part | refusal | `ConditionsKind` refuses a lingering record with `denies` |
| 15 | A harmful condition longer than 1 turn with no in-fight end besides waiting | check | `content.CO201.InFightEnd` |
| 16 | A content budget is broken, each `family` once | check | `content.CO201.ConditionBudget` (32 families); the per-theme and per-enemy budgets are M1-22 |
| 17 | A terrain square's condition does not resolve, has no trigger or exceeds its floor's band | deferral | M2 (no condition terrain in M1) |
| 18 | Condition ids are not unique | refusal | the content loader's unique ids and `RulesContext.CheckConditionIds` |
| 19 | A condition lacks AI, `controlRank`, `denies` or display data, or a boss lacks `resolveThreshold` | deferral | M1-23 (`ai`, `controlRank`), M1-24 (`resolveThreshold`), M1-25 (`display`); the keys are refused at load until then. `denies` passes: CO 17.1 makes it optional, so a missing `denies` means "denies nothing", and the loader reads it as `Denies.None`. The names are `content.CO201.ConditionNames` |

### W 21.1 on the M1 data

M1-16a plan call 6 applies M1-13a plan call 14 (owner ruling 3 of 2026-12-03) to the weapons design: every W 21.1 rule
is a load refusal, a static check that passes on `content/`, or a named deferral. Each `content.W211.*` check is in
`StaticChecks.All` and has a row in `content/registry/checks.json`; its failing fixture still loads, so the check is
what catches it. `W211CheckTests` parses this table.

| # | W 21.1 rule | Kind | Where |
|---|---|---|---|
| 1 | A weapon family has other than one verb | check | `content.W211.OneVerb`: a weapon family of any wave, stubs included, without `verb`, or an item whose `weapon.verb` differs from its family's |
| 2 | A verb references a condition of a later wave than its own, or a family's `wave` is earlier than its verb's | check | `content.W211.VerbWave`: a weapon family, stubs included, earlier than its verb; a verb of wave ≤ `Waves.Build` naming a condition neither in `conditions/conditions.json` nor among the core definitions |
| 3 | Reach above 3, `minReach` above reach, `minReach` above 1 without a close attack, or reach 3 reachable with `minReach` 1 | check | `content.W211.Reach`, against `reachMax` in `items/weapons.json`; a base reach above 2 also fails (W 8: reach 3 comes only from the Long Haft property on a `minReach` 2 weapon), and so does reach 3 or more with `minReach` 1; with properties, the effective reach after each `reachUp` record (Long Haft: +1, at most 2, or 3 on `minReach` 2) fails at `properties.fixed[k]` when that record raised it above `reachMax` or to 3 or more with `minReach` 1 |
| 4 | A two-handed weapon is not bulky | refusal | `ItemRules` rule 3 (bulky size for `twoHand`) and rule 8 (`twoHanded` ⇔ `twoHand`) |
| 5 | A family with `range` lacks the `launcher` tag or the reverse, or a record stores an attack ability | check + refusal | `content.W211.LauncherRange` (`range` ⇔ `launcher`, `thrown{}` ⇔ the `thrown` tag); the strict item and family DTOs refuse an `ability` key; a `weaponAttack` record that declares `ability` is refused when held by a unit with no monster profile (`AbilityUse.Usable`, `InvalidOption`; `MonsterAttackTests.A_hero_held_weapon_attack_that_declares_an_ability_is_refused`) |
| 6 | A monster weapon's flat or band EV is out of band, or a non-boss unit fails the 6.4 or Receive guards | deferral | M1-22 runs it on monster records; 16a builds `MonsterWeapons.Die`, `BandEvPermille`, `FlatOk` and `InBand` on fixtures (ruling 4); the Precision term is built in M1-16b-1 (`PrecisionAt`, `BandEvPermille`'s launcher input) |
| 7 | A condition or guard verb on a minion is not inert, or not counted under ENM 9.1–9.2 | deferral | M1-22 counts guard and condition verbs; 16a builds `Weapons.InertOnMinion` |
| 8 | A soft threshold does not name the Strained penalty, or a record writes a threshold or training | refusal + check | the strict DTOs refuse a threshold or training on an item and a threshold on a family; `content.W211.StrainedNamed`: a built-wave weapon family without `strengthClass`, or a threshold with no `StrengthThreshold` greyed reason |
| 9 | A focus lacks a tradition or an improvised bash | check + refusal | `content.W211.FocusShape`: a focus family without `focus{}` (its tradition) or without `improvised` (its bash); the family loader refuses a `focus{}` without `tradition` or `hands` |
| 10 | A property is a bare number, or an always-on property copies an effect kind of the item's verb | refusal + check + deferral | the strict `PropertyDto` has no to-hit, damage or AC key (a bare number cannot be written); `content.W211.PropertyCopy`: an always-on property (no `charge` tag and no `window`; M1-17d-1 owner answer Q-W) on an item declares an effect kind the item's verb declares; signatures declare only what they add (M1-16e-1 lead's call 5); the focus-verb half waits for `focusVerb` (M2); it also walks armour (AR 8.1 rule 8) and shields since M1-17d-1 |
| 11 | Quickdraw shares an item with a `type` property | check | `content.W211.QuickdrawType`: Quickdraw and a `type`-tagged property on one item; the loader accepts it so the check catches it; the set-level rule (`QuickdrawTypeConflict`) is built in M1-16e-3 as a warning id (`Weapons.QuickdrawConflictReason`, `QuickdrawTests.A_type_conflict_set_costs_the_bonus_and_reports_QuickdrawTypeConflict`); Spiked Boss joins it (M1-17d-1: the check walks every weapon, shield and armour item) |
| 12 | More than two families have a per-attack type choice | check | `content.W211.AltTypeCap`, against `altDamageTypeFamiliesMax`, counting `altDamageType` and a fixed property whose `typeChange` lists 2 or more types; Converted and Edge name one type, so they are not choices |
| 13 | A family is strictly dominated by another, training ignored | check | `content.W211.StrictDominance` (plan call 6a) |
| 14 | A top-level group tag has fewer than 3 families across waves | check | `content.W211.GroupTagFamilies`: weapon and focus families, stubs counted, subtags `bow` and `crossbow` not |
| 15 | A weapon family lacks `improvised` | check | `content.W211.Improvised`, over every weapon family, stubs included |
| 16 | A record flagged `srd` lacks `srdSource`, or an adapted verb lacks `adapted` | check | `content.W211.SrdSource`, with `W211Checks.SrdAdaptedVerbs` (Cleave, Graze, Push, Topple, Vex) and `W211Checks.SrdVerbs` (those and Nick); since M1-17d-1 it also reads every property record, and since M1-18a every item record (srd needs srdSource, adapted needs srd) |
| 17 | A Notched source is on floor 1 or not visible from its type | deferral | Later (Notched) |

Rules 6 (guard half) and 7 (counting) run on real records in M1-22.

The weapon-block halves read base items only, since a notable takes its base's `weapon{}`: rules 1 (item half), 3 (base
half), 5, 12 (`altDamageType` half) and 13. So a base edit fails once, at the base. The property halves of rules 3,
10, 11 and 12 read every weapon item, the 12 M1 notables included (M1-16e-1 lead's calls 14 and 15).

Review checklist (values the checks do not pin; `WeaponContentTests` pins them on today's data): the W 13 and W 14
improvised dice (one size smaller than the weapon's one-handed die, d4 floor; 1d4 for launchers and foci); `riderFlag`
false on every mundane base (W 12); and no reach weapon carries Topple (W 8).

### M1-16b-1 notes for owners

M1-16b-1 ([plan](../superpowers/plans/2026-12-09-m1-16b-1-attack-groundwork.md)) is the pure and loader half of the weapon attack. Owner answers, 2026-12-09:
- 16b ships as two PRs with one save bump: 16b-1 is pure and loader work with no save change; 16b-2 carries all state (`turnId`, the open Attack action, `act.attack`, the `onHit` decision).
- The step-7 `onHit` choice is offered on an opener as a pending decision. Built in 16b-2, carried there.
- AI scoring of improvised and unarmed attacks is carried to M1-23. 16b makes both modes legal and previewable.
- Item 4, settled without the owner: a `natural.*` attack never takes Exploit, even when its template declares Dexterity. 16b-2's Exploit gate tests `natural.*` by id, not by the roll ability, and M1-22 passes `dexterityRolled: false` for such a template.

Plan calls:
1. No rules version bump: nothing in combat reads the new queries yet, and the new load refusals reject no shipped record.
2. The family improvised dice list also refuses more than one group (WA-53 names only the item `dice`).
3. `PrecisionAt(level)` returns 0 when `PrecisionEnabled` is false, after the level check (0..12).
4. `BandEvPermille` adds Precision only for a Dexterity-rolled launcher attack: `PrecisionAt(level) x 1000`, flat and not doubled, with the `launcher` parameter after `dexterityRolled`.
5. `AttackMode` holds the four input modes only (`Melee`, `Throw`, `Improvised`, `Unarmed`); 16b-2 serializes the lower-camel names, never the ordinal.
6. `Training.IsTrained` takes the family; a `natural.*` attack has no family, so 16b-2's attack builder answers "trained" for it.
7. A family with no `training` throws `ArgumentException`; every weapon family has one (W 20.1).

No version, save, digest, content-hash or golden change. Recorded command logs and saves stay valid. No combat code reads the new queries until 16b-2.

### M1-16b-2 notes for owners

M1-16b-2 ([plan](../superpowers/plans/2026-12-09-m1-16b-2-weapon-attack.md)) is the weapon attack and all M1-16b state,
bound by the [M1-16b rulings record](../superpowers/specs/2026-12-09-m1-16b-rulings-design.md) (rulings 1–6, its code
rows and lead's calls 1–17). Owner answers, 2026-12-09:
1. One PR carries all 16b state under one save bump (15 → 16) and one rules bump (12 → 13).
2. The step-7 `onHit` choice is offered on an opener as a pending decision; the before-round-1 check widens to the new
   kind. Fixture-only in 16b.
3. AI scoring of improvised and unarmed attacks is M1-23's (the carry already there); 16b-2 makes both modes legal and
   previewable.
4. A `natural.*` attack never takes Exploit, even when its record declares Dexterity: the Exploit gate tests the
   `natural.` id prefix, not the roll ability.
5. `act.attack` may target any unit, allies included: its target spec omits `who`, as `act.shove` does. Out of combat,
   `combatOnly` still refuses an attack on an ally (`NotInCombat`).
6. Only party users are asked the own-turn step-7 `onHit` choice. A foe's own-turn step 7 is skipped (`never`) until
   M1-23's scorer answers it (carried to M1-23).
7. At most one `onHit` ability is taken per hit, offered in ordinal id order. **Provisional:** reread in M1-16e and
   M1-20 (carried there). [Reread in M1-20d, and kept by the lead; the answer stays the owner's to change.]

Plan calls (one line each; the plan has the detail):
1. `AttackKind { Melee, Reach, Throw, Launcher, Improvised, Unarmed }` is derived from the mode input, the weapon and the
   distance; `AttackMode` stays the four-value input. 16c and 16d append kinds.
2. At distance 1 a pike gives the haft strike on both the `melee` and `improvised` inputs; `TooClose` comes only from a
   `minReach` 2 weapon with no `haftStrike` (a fixture: no shipped weapon is one).
3. A null mode means `Melee`, normalised once; an undefined mode throws `ArgumentOutOfRangeException`; a mode on a
   non-`weaponAttack` ability is `InvalidOption`; a weaponless `melee` is `NoWeapon`, with no silent unarmed fallback.
4. The refusal order: `NoWeapon` and `LoadingSpent` come before the target shape, then `TooClose`, `OutOfRange` and the
   rest; neither ever greys the bar (`CheckUsable` stays mode-free).
5. `act.attack` omits `who` (owner answer 5) and is `combatOnly`.
6. **Departure, flagged:** a `weaponAttack` record accepts only `{shape: single}` with no `range` and no `count`, against
   REC lead's call 1 / WA-13 ("target spec allowed"); the cost is `attack`, `action` or `bonus`; the declared ability
   is Strength or Dexterity. M1 has no multi-target or ranged weaponAttack content; widening later needs no save change.
   Carried to M2-04, or to an earlier step that writes a class `weaponAttack` ability; no M1-19 record is one.
7. Names: the record field `AbilityDefinition.DeclaredAbility` (JSON `ability`), the frame field
   `AbilityFrame.AttackAbility`, the command field `UseAbilityCommand.Mode` (log and frame key `attackMode`).
8. The derived-part bound is checked twice: at load and at build time on the plan's parts (throws
   `InvalidOperationException`). The load check (final review RC-1) runs in `RulesContext`, and again when the profiles
   or the weapons tuning change: the stored parts behind every part 0 die the loaded weapons, improvised dice, unarmed
   strike and monster profiles give, at flat ±`MaxPartFlat`, with every Exploit die count, so build never throws. It
   replaced the `[20d12 + MaxPartFlat, 20d12, ..stored]` stand-ins, which a negative flat or a 1-die Exploit could beat.
9. The ability choice: faces scaled to 400, hits include crits, raw linear averages (no min-1 clamp, no ladder), Exploit
   counted only when unspent under folded advantage, ties to Dexterity; profiles and pinned resumes skip it.
10. Part order `[part0, exploit?, ..record.Damage]`: every flat on part 0; Exploit is dice-only with part 0's type and die.
11. The open Attack action: closed is `(AttacksUsed, AttacksAllowed) = (0, 0)`, open is `1 ≤ used < allowed`; charges
    hold cost bits only; the opener closes the action; `oneOf` refuses a continuing attack after a bonus action;
    `TurnBudget.MaxAttacksPerAction` is 4.
12. **Reading, flagged:** the budget holds `ActionWeapon` and `BonusWeapon` (`int?`), written only for a Loading
    weapon's launcher shot, so **Loading limits shots, not blows**: an improvised blow with a crossbow is not
    Loading-limited (W 9.3, which REC lead's call 8 does not state). One stored id means a second Loading weapon in the
    same action overwrites the first (carried to M2-04).
13. **Departure (harmless), flagged:** `GameState.TurnId` (a `long`) rises at every `StartTurn` (a lost turn included)
    and in `Turns.FightReady`, which also runs at a declaration with no opener; W 20.3 (REC lead's call 5, WA-47) names
    only the opener. Only monotonicity matters.
14. `Unit.LastUsed`: string keys from `TurnKeys.All = ["exploit"]`, absence means never used, ids `0..TurnId`, never
    cleared; spent iff the key's entry equals the current `TurnId`.
15. Test seams live on `RulesContext` in one private record (stop-short squares, untrained units, attacks per action
    1..4, actions per turn 1..2, weapons tuning, monster profiles keyed by unit and ability id); none is saved.
16. Spelling: modes lower-camel through `AttackModes`; the frame's `attackAbility` PascalCase; `DecisionKind` by name.
17. Step 7 reuses `GameState.Resolution` and `AbilityFrame`; the frame's `Window` is nullable, null only for OnHit; a
    Reaction frame holds the pre-window setup, an OnHit frame the post-window setup that hit.
18. **Provisional, flagged (owner answer 7):** the step-7 walk offers `[0 decline, 1 take]` over held `onHit` abilities
    in ordinal order, **at most one taken per hit**; on the user's own turn or an opener, `never` off-turn until M1-16d.
    CL 8.3 caps only Techniques at one per hit, and W 7.5 step 7 says "charge properties" (plural). The spend raises
    `AbilityCostPaid` with no second `AbilityUsed`; an opener's turn-pool spend merges into `Unit.Opener.TurnPools`.
19. **Departure, flagged (owner answer 6):** only party users are asked the `onHit` choice; ruling 4 and WA-25 name no
    faction, so this narrows ruling 4 for M1. A foe's own-turn step 7 is `never` (carried to M1-23).
20. Steps 7 and later run only for `weaponAttack`, never for an `AttackResolve` record, so every existing event pin
    stays green.
21. The frame's weapon is always a held instance (null for unarmed and profile attacks); every resume re-derives the
    source and throws if its instance differs.
22. `ExploitApplied(Source, Dice, DieSides, ViaAim)`, raised after the landing iff Exploit dice were rolled and the run
    has not ended, even if the target died; the `exploit` key is written on such a hit before the damage roll.
23. `AttackDeclared.Weapon` is the item record id: null for unarmed and `natural.*`.
24. Weapon attacks open the existing `AttackRoll` window; `Resolution.Prepare` throws for a `weaponAttack` permanently.
25. Profiles: a declared ability is required except on `natural.*` (Strength by default), no choice, `Melee` only, no
    auto-haft, no Loading, Strained and training judged by the item, Precision on Dexterity launchers, the flat from the
    profile with no ability term; `act.attack` never reads a profile.
26. Warnings: `Weapons.StrainedReason` (`StrengthThreshold`) and the new `Weapons.UntrainedReason` (`UntrainedWeapon`)
    ride in the preview's warnings and never refuse.
27. Client: quiet `GameController.Play` cases for `AttackDeclared` and `ExploitApplied`; `DecisionPanel` labels
    ("Boon n"; "Decline"/"Take" for Reaction and OnHit).
28. Precision on is tested through `WithWeaponsTuning`; the loader still refuses `precisionLaunchers.enabled`.
29. Tests use real `item.weapon.*` records; a weapon no M1 record matches (the haft-less pike, the thrown rapier) is an
    `ItemFixtures.RepositoryWith` edit; `WeaponFixtures` and `PreviewKit` are shared.
30. The off-turn step-7 guard is tested by calling `Resolution.Use` directly.
31. A thrown weapon stays with the thrower (W 9.3): a throw moves no item, on a hit or a miss.
32. A focus in the main hand gives `NoWeapon` for `melee`, `throw` and `improvised` (the focus bash is M2; no M1 focus
    item exists).

Calls made while building, flagged for review:
- **A taken `onHit` is paid before the damage.** It is chosen at W 7.5 step 7, before the damage roll (step 8). If the
  damage kills the target, the `onHit`'s effects (step 11) never land, but its cost is still paid. This follows W 7.5's
  order. Carried to M1-16e and M1-20, to reread when real `onHit` abilities exist.
- The frame's mode and the ability's `weaponAttack`-ness are checked when the decision is answered (`Continue` throws),
  not at `Snapshot.Load`, which has no rules context: a crafted save with a mismatched frame loads, then throws when
  answered.
- An `onHit` frame loads when its user holds the turn (never before round 1, as `CombatState.HoldsTurn` reads it) or,
  before round 1, is the opener; an opener's ask loads through the opener path only.
- A launcher's `throw` input keeps its `NoWeapon` refusal although the loader makes it unreachable (defence in depth).
- `FrameRecord` was first built with fields 20–23 written only for a weapon frame; that was reversed in review (the
  encoding was not injective over loadable states). The record is a fixed 24 fields.

Versions and evidence:
- Save version 16 and rules version 13, both bumped once (Task 2); later format changes extended the v16 history line in
  place. **Recorded version-15 saves and logs are refused.** `GenVersion` stays 1.
- Digest record field counts: `StateRecord` 25 (`turnId`), `UnitRecord` 19 (`lastUsed`), `BudgetRecord` 12 (the
  attack counters and the two weapon ids), `FrameRecord` 24 (mode, weapon, attack ability, aim). `FrameRecord` field 9
  is now `OptionalString` (tag `01` and the name for a Reaction frame, `00` for OnHit; Task 16), so every Reaction
  frame's digest bytes moved; no test pins one.
- Content hashes regenerated: `Manifest` and `Display` moved (the new `CommandError` greyed rows, the `UntrainedWeapon`
  warning, `act.attack` and their strings); `GenContent` did not.
- **Goldens moved: none.** `git diff 4cbc4d9..HEAD` is empty for `OpenerTests.cs` (`Seed7OpenerD20 = 3`),
  `CombatScenarioTests.cs`, `DamageReplayTests.cs`, `ContestReplayTests.cs` and `DecisionTests.cs`, and each passes
  unedited.
- The intended interim steps between Tasks 7 and 18 no longer exist at the end of the PR: the
  `NotSupportedException`s for weapon targeting, the preview, resolution and suspension; `WeaponAttack.Ready`'s
  `InvalidOption` for a `natural.*` id or a declared ability (replaced by the profile branch); and the unsupported-kind
  throw for an OnHit answer. `Resolution.Prepare`'s `InvalidOperationException` for a weapon attack stays (plan call
  24).
- W 21.2 test 22's versatile-Exploit half: no M1 hero weapon is both versatile and Dexterity-rollable, so it is pinned on
  a monster profile (`MonsterAttackTests.A_Dexterity_profile_takes_Exploit_on_its_versatile_die`).
- Re-pinned literals, by test (no assertion changed but the literal):
  - Task 2, the save version 15 → 16 (newer-version literals 16 → 17, the "reads version" messages, the header pin):
    `AbilityShapeTests.A_self_use_round_trips_through_the_command_log_and_a_frame`;
    `AskMeTests.A_v8_shrine_decision_still_loads`; `CombatStartTests.A_v7_save_is_refused` and
    `Snapshot_v8_round_trips_the_marker_and_the_mark`; the `CommandLogTests.Log` helper (every test in the class);
    `DisengageTests.A_budget_with_Disengaged_saves_loads_and_digests_differently` and `A_v12_save_is_refused`;
    `HeldEventsTests.A_v8_save_is_refused` and `Held_events_round_trip_and_reach_the_digest`;
    `HitPointStateTests.A_v5_save_is_refused` and `Hp_and_the_hp_basis_survive_save_and_load`;
    `ItemPersistenceTests.A_v13_save_is_refused` and `A_version_14_save_is_refused`;
    `LockoutStateTests.A_v9_save_is_refused`; `MovementCostTests.A_v10_save_is_refused` and
    `MovementGranted_round_trips_and_reaches_the_digest`; `PersistenceTests.Load_rejects_malformed_input`,
    `Load_rejects_newer_version`, `M0_snapshot_and_log_are_refused_as_version_1`,
    `Load_rejects_an_out_of_range_run_seed`, `Save_is_single_line_json_with_version_first_and_plain_map_rows`,
    `Newer_version_is_reported_before_content_is_validated`, `Load_rejects_duplicate_and_missing_properties`,
    `Command_log_load_rejects_duplicate_properties`, `Version_too_large_for_an_int_is_still_a_newer_version`,
    `Command_log_load_rejects_malformed_input`, `Command_log_load_rejects_newer_version`,
    `A_version_2_save_is_a_version_error`, `A_version_3_save_is_a_version_error`, `A_version_4_save_is_a_version_error`
    and `The_header_reads_without_loading_the_state` (`Assert.Equal(16, header.SaveVersion)`);
    `ReactionTests.The_policy_log_tag_has_only_its_fields`; `RunStateTests.A_v6_save_is_refused` and
    `The_run_state_survives_save_and_load`; `TurnTests.An_end_turn_with_missing_or_foreign_fields_is_refused`;
    `UnitStateTests.A_v11_save_is_refused`; `UseAbilityTests.Each_log_tag_rejects_foreign_fields`.
  - Task 2, the rules version: `RunConfigTests.Gen_version_is_one_and_rules_version_is_twelve` renamed
    `..._thirteen`, asserting 13.
  - Task 2, the state tail `"fightCount":N}` gains `,"turnId":0`: `ItemPersistenceTests.A_new_state_round_trips_with_no_items`,
    `A_state_with_items_coin_and_active_set_B_round_trips` and `Ground_claimed_and_carried_items_round_trip`.
  - Task 3, the budget tail gains `"attacksUsed":0,"attacksAllowed":0,"actionWeapon":null,"bonusWeapon":null`:
    `CombatStartTests.Snapshot_v8_round_trips_the_marker_and_the_mark` (the opener JSON),
    `DisengageTests.A_budget_with_Disengaged_saves_loads_and_digests_differently`,
    `DisengageTests.An_opener_charge_carrying_Disengaged_is_refused` and
    `MovementCostTests.An_opener_charge_with_granted_movement_is_refused` (the `Charged` const). Its fix round added an
    `Assert.Contains` guard to `MovementCostTests.A_negative_movementGranted_is_refused`.
  - Task 5, `"activeSet":"B"}` → `"activeSet":"B","lastUsed":[]}`:
    `ItemPersistenceTests.A_state_with_items_coin_and_active_set_B_round_trips`.
  - Task 15, the frame tails gain `,"attackMode":null,"weapon":null,"attackAbility":null,"aim":false}`:
    `AbilityShapeTests.A_self_use_round_trips_through_the_command_log_and_a_frame` (its three Replace-then-Throws now
    guarded by `Assert.Contains`) and `HiddenTests.Harmful_round_trips_and_reaches_the_digest`.

Carries, each listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md): M1-16c (the off-hand trigger's own
record of an Attack-action attack), M1-16d (`Resolution.Opportunity` through `WeaponAttack`), M1-16e (`CheckOnHit` rules
3 and 7 for Thunderous; plan call 18; the paid-before-damage order), M2-04 (plan calls 6 and 12; moved by M1-19a), M1-20 (`CheckOnHit`
rule 6 for Hew; plan call 18; the paid-before-damage order), M1-22 (the natural attack's type and reach source; throw,
Loading and the haft strike on profiles; the monster at-will cost; the profile seam), M1-23 (a foe's step-7 choice).

### M1-16c-1 notes for owners

M1-16c-1 ([plan](../superpowers/plans/2026-12-09-m1-16c-1-verb-groundwork.md)) is the verb groundwork: verb data, the
query that tells whether a weapon attack's verb is on, Graze (W 7.5 step 6) and Skewer (step 12). It has a rules bump
(13 → 14) and no save change (save version stays 16). Owner answers, 2026-12-09:
1. M1-16c ships as two PRs. 16c-1 is this one. 16c-2 carries all new saved state under one save bump.
2. Off-hand and Nick: only an Attack-action attack with the main-hand light weapon unlocks them (16c-2).
3. Cleave's second target is picked automatically in M1 (16c-2).
4. **Cleave and Skewer fire on a kill.** The anchor is the square where the first target fell, or the target's square
   after step 10 if it still stands.
5. The opener counts as an own turn, and nothing is carried from it (16c-2).

Plan calls (lead's calls, one line each; the plan has the detail):
1. `VerbHooks` is a closed table of the hook ids. A verb record's `hook` must be in it, and its trigger must match the
   verb's.
2. `oncePer` has three readings. `none` has no limit of its own. `turn` is the wielder's `verb.<id>` key against
   `GameState.TurnId` (Graze, Skewer, and later Cleave). `round` is per-target round state, read in 16c-2 (Topple, and
   Push's verb-moved mark).
3. A verb's once-per-turn key is the string `verb.<id>` in `Unit.LastUsed` (`verb.graze`, `verb.skewer`). A key is
   written only when the verb fires, so a verb that did not fire spends nothing.
4. `VerbResult` has two members for now (`Applied` and `Missed`); 16c-2 adds the rest.
5. `AttackPlan.Verb` reports any non-off verb, whatever its trigger. The preview and resolution both read that field,
   so they cannot disagree on whether a verb is on.
6. Graze's `VerbFired` comes at the end of step 6, after its damage events. W 7.5 step 6 stops before step 15 is
   reached, so this is a call.
7. Skewer spends its key on reaching an eligible unit, hit or miss.
8. A Hidden unit, or a unit not in `Combat.Order`, stops Skewer's line, and no key is spent. A Hidden unit counts as
   unseen, so the line leaks no knowledge. The declined alternative was to hit it, as W 7.6's square-sight test
   literally allows, and end its Hidden.
9. Skewer raises no `AttackDeclared` or `AttackRolled` for the second unit. It reuses the primary's roll against the
   second unit's AC (a natural 20 hits, without a crit), and `VerbFired.Result` carries the hit or miss. The second
   unit also gets no reaction window (no ward, Parry or Interpose), no step 7, no verb and no effects. This is the real
   departure from the spec: W 7.5 step 12's "a secondary attack re-enters the pipeline at step 2" is read as applying to
   Cleave only, since Skewer reuses the step-4 roll (`Resolution.Skewered`).
10. The preview does not model a run end. A Graze or Skewer line shows its damage as if the run goes on.
11. Pry does nothing until M1-17.

From the spec, not a lead's call: Graze deals the Strength modifier only when it is positive (W 7.1). For a monster that
is its own Strength (W 15.2).

What players see:
- A greatsword miss can still deal Strength damage.
- A spear, thrown spear or light crossbow hit also damages the foe behind the target if the same roll meets or beats that
  foe's AC (a natural 20 always hits), even when the first target dies.

Correction: M1-13a and M1-13b called Topple "the first real Prone source". `act.shove_prone` already applies Prone, so
Topple will be the first **verb** Prone source (M1-16c-2).

Versions and evidence:
- Rules version 14, bumped once (Task 1). The save version stays 16, and the digest field counts stay `StateRecord` 25,
  `UnitRecord` 19, `BudgetRecord` 12 and `FrameRecord` 24.
- `Unit.LastUsed` keys are `TurnKeys.All`: `exploit`, `verb.graze` and `verb.skewer`.
- Box 3 for Graze and Skewer is in `WeaponPreviewTests`.

Carries, each listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md): M1-16c-2 (test 18's Skewer-after-push
half), M1-16d (Graze, Skewer and Exploit on opportunity attacks; `VerbOf`'s reaction input; whether Skewer's second unit gets a
reaction window is decided with M1-16d's reactions, and 16c-1 gives it none), M1-17 (Pry against the shield
bonus and Interpose), M1-22 (verbs on `natural.*` and profile attacks), M1-35 (the boss-group guard in
`Skewer.SecondaryEligible`), M2 (room terrain and riders for Skewer).

### M1-16c-2 notes for owners

M1-16c-2 ([plan](../superpowers/plans/2026-12-10-m1-16c-2-verb-state.md)) is the verb state half: Topple (W 7.5 step 9),
Push (step 10), Cleave (step 12), Aim and Lunge (step 2), Nick, the verb opt-out, the off-hand attack and the hand swap.
All new saved state ships under one save bump (16 → 17) and one rules bump (14 → 15), both in Task 1. Owner answers 1–5
of 2026-12-09 and 6–7 of 2026-12-10 (binding):
1. M1-16c ships as two PRs; 16c-2 is one PR with all new state under one save bump.
2. The off-hand and Nick trigger is an Attack-action attack made with the main-hand light weapon, melee or thrown;
   Shove, grapple, improvised and unarmed attacks do not count.
3. Cleave's second target is picked by the game, in a fixed order around the first target (the player's pick is
   M1-25's, the AI's M1-23's).
4. Cleave and Skewer fire on a kill. The anchor is the square where the first target fell, or its square after step 10
   if it still stands.
5. The opener counts as an own turn: Aim applies, and again on round 1's first attack. Lunge never applies on it, and
   the opener never unlocks the off-hand attack or Nick, in the opener or in round 1.
6. **Opener round marks.** Topple and Push once-per-round marks set during the opener are cleared when round 1 starts,
   so round 1 is fresh.
7. **The off-hand unlock survives a swap.** It survives a weapon-set swap and the hand swap: an earlier light main-hand
   Attack-action attack this turn still unlocks the new set's light off-hand (W 11.3, "after at least one Attack-action
   attack this turn").

Lead's calls (one line each; the plan has the detail):
1. Each attack's one `VerbFired` is raised at step 15 through one pending slot in `LandWeapon` (W 7.5 step 15, W 20.3).
   Declined: raising it at each verb's step, which would need a W amendment.
2. Round state is stamps: `Unit.RoundMarks` holds `RoundKeyUse(Key, Round)`, live while `Round == Combat.Round`, cleared
   at combat start, at round 1's start (owner answer 6) and at combat end. Declined: a key set cleared at every round
   wrap; `CombatState` id lists.
3. The own-turn id lists (`TurnStartAdjacent`, `LungeUsed`) live on `CombatState`, for the turn holder only, reset in
   `StartTurn`. Declined: two `Unit` lists (`UnitRecord` +2).
4. Aim's and Lunge's `VerbFired` come at the attack's tail: on a hit through the step-15 slot, on a miss at the end of
   step 6 (the Graze precedent); `Applied` means "qualified". Declined: raising it right after `AttackDeclared`;
   raising none.
5. Nick raises no `VerbFired`; its only effect is the cost (`AbilityCostPaid.Charged == default`). Declined: a Nick fact
   carried in `InFlight`.
6. The opt-out is one bool, `DeclineVerb`, on `UseAbilityCommand`: `InvalidOption` when the ability is not a weapon
   attack or the weapon has no optional verb; a no-op when the verb is optional but off for this attack; the log writes
   only `true`; the preview's `Declinable` does not depend on the input. Declined: accepting it anywhere as a no-op;
   refusing it whenever the verb is off; a `VerbDeclined` preview field.
7. Cleave re-enters at step 2 with its own reaction window, which may ask (the frame gains `Secondary` and
   `PrimaryExploit`); no step 7 [since M1-20d the hit asks its own step 7 on the user's own turn, for the abilities the
   user holds: M1-20d call 12]; weapon dice plus `min(0, Strength)` only; the key is spent when the roll is made; one
   `verb.cleave` key per wielder, so a handaxe pair cleaves once per turn. Candidates walk `Areas.BurstSquares(1,
   anchor)` row-major. Declined: a window run by policy only (breaks W 7.6 for ask-me units); raising `ExploitApplied`
   before step 12.
8. Attack facts have one write site, `Resolution.RecordAttackFacts`, after the last `Replan`, guarded by `HoldsTurn`;
   they count every own-turn weapon `AttackDeclared` (primary, off-hand, Nick, Cleave follow-up). **Reading of "attack"
   for Aim and Lunge (W 7.6 :983-992), flagged:** an attack is a weapon `AttackDeclared`; an `attack`-cost skill
   contest (Shove, Shove prone, grapple) is not one, so it neither spends Aim nor uses up a target's Lunge, the line
   owner answer 2 draws for the trigger (AB 7.1 WA-34). Declined: counting every `attack`-cost use.
9. No `SquaresMoved <= MovementUsed` load check, since Flourish, Driving and Lunging count steps that spend no speed;
   only `>= 0` is checked.
10. **The real departure from W, flagged.** The off-hand attack is a derived ability, `act.offhand` (cost `bonus`); its
    hand travels on `AttackSource.Hand` and its role on `AttackDeclared.Role`. Off-hand is a role, not an `attackMode`
    value: W 7.5 step 1 (:813-818) lists off-hand among an attack's modes, and W 20.3 :2133 fixes
    `AttackDeclared{source, target, attackMode, rollMode, aim, ability, weapon}`; here `attackMode` stays the delivery
    (melee or throw), and 16d appends opportunity and Receive roles. A W reading for the weapons owner. This amends RMR
    16b-2 plan call 1 ("16c and 16d append kinds"): a new `enum AttackRole`, so `AttackKind` keeps its members. The
    `offHand` key is written in `Pay`; Nick is automatic; neither form closes an open Attack action (Nick's attack is
    added to the action, WA-37, and lapses when another action starts, REC ruling 5). Declined: a hand input on
    `UseAbilityCommand` (log and frame fields); `AttackKind.OffHand` (loses the melee/throw delivery).
11. The hand swap is a `SwapHandsCommand` that raises two `ItemMoved`, plus an in-combat `WeaponSet → WeaponSet` row in
    `Transitions`; refusals follow Retrieve's order. Declined: a new `WeaponHandsSwapped` event, which needs a client
    case.
12. Topple: `ConditionEntry.Verb` enters at the blocks; no own-save window (M2); `VerbResult` gains `Resisted` and
    `Blocked`; no `VerbFired` when the verb is off, declined, dropped, too large or has no candidate; the mark is written
    on the attempt, pass or fail.
13. Push: the verb-moved drop runs first, inside `ForcedMovement.Contributing`; a fully dropped list skips `Resolve`
    (no `ForcedMoved`); `VerbSourced` comes from `verbSourcedMove`; `VerbFired` only when the verb part contributed.
    Declined: `ForcedMoved(..., 0, NotMoved)` for a dropped list.
14. Lunge reads `ownTurnOnly` too: `(!Verb.OwnTurnOnly || OwnTurn) && HoldsTurn`, the second term being owner answer
    5's opener exclusion; 16d's reaction input switches Aim and Lunge off through the field.
15. The preview assumes the primary survives step 8: the Skewer and Cleave anchors, the Push landing and the Topple and
    Push lines come from the step-10 landing of `ForcedPlanOf` on the paid state. Topple's odds are exact only because no
    M1 condition changes Fortitude or ends on damage; riders carry to M2.
16. Shapes first: every saved shape is in Task 1. Declined: adding each field with its writer, re-pinning the tails 4–5
    times.
17. Test homes: per-verb suites plus `VerbPipelineOrderTests`; bounds rows stay in their verb's suite.
18. `ExploitApplied.ViaAim = plan.Aim && plan.Setup.Mode != Advantage`: Exploit would not have applied without Aim.
19. No UI in 16c-2: the decline toggle, the off-hand and hand-swap buttons and the hint overlays carry to M1-25; the AI
    opt-out and Cleave pick to M1-23; no new `GameEvent` type, so `GameController` needs no case.
20. Two new player-visible strings, `ab.greyed.OffHandNotReady` "Attack first" and `ab.greyed.OffHandUsed` "Already
    used this turn", and the button name `ability.act.offhand.name` "Off-hand attack".

Also: Hidden stops Cleave as it stops Skewer (16c-1 plan call 8): a Hidden unit is never a Cleave candidate.

Calls made while building, flagged for review:
- `AbilityUse.Opens` still reads only the record's own forced movement, so an opener whose weapon attack carries both a
  record push and a Push weapon can misjudge a collision. Fixture-only in M1 (Task 7). (Closed in M1-16e-3 with pins
  only, lead's call 24: `act.attack` is single-target and `combatOnly`, out of combat an attack on an ally is
  `NotInCombat`, and the step-7 charge is chosen after the roll, so `Opens` never plans it;
  `ForcedResolveTests.An_out_of_combat_Thunderous_attack_on_an_ally_is_NotInCombat`.)
- `ForcedMovement.Contributes` (index-based) was added because the contributing list cannot identify the verb part
  (Task 7).
- The preview's Cleave line uses the Cleave plan's own roll setup, not a forced normal roll (Task 10).
- A unit with a monster attack profile has no off-hand: `act.offhand` is `NoWeapon` for it, refused before
  `OffHandNotReady` (Tasks 12 and 13).
- The in-combat `WeaponSet → WeaponSet` fold row is broader than the swap: commands are the validation boundary, so a
  hand-crafted log could fold another set-to-set move (Task 14).
- Test-only: `test.topple.mighty` gives a hero Athletics +100 so a shove prone can follow a Topple attempt (Task 6); the
  W 21.2 property generator gained trailing draws and fixed rows so Aim, Lunge and Cleave cases are reachable (Tasks 9
  and 15).

From the spec, not calls:
- A contributing verb part that moves 0 squares still marks its target (W 7.2 rule 4).
- Push cannot move a unit more than one size larger than the wielder (W 7.1 :659).
- Topple's DC is the wielder's ability difficulty, against a Fortitude save (W 19 :1943-1945).
- The Cleave and Skewer anchor on a kill is where the first target fell (owner answer 4).

Behaviour changes:
- The M1-13b fixture `test.forced.verb_shove` now marks its target in combat (the verb-moved mark), so a second verb
  shove on the same unit in the same round is dropped (`ForcedResolveTests.A_second_verb_shove_in_the_same_round_does_not_move`).
- RNG drift: one d20 per mace or greatclub hit that attempts Topple, and a d20 plus dice per Cleave.

What players see:
- A mace or greatclub hit can knock the target Prone (a Fortitude save), once per target per round.
- A warhammer or sling hit pushes the target 1 square, once per target per round.
- A greataxe or handaxe hit can also strike a second foe beside the first.
- A longbow's first shot before moving gets Exploit even without advantage.
- A rapier gets advantage after moving 2 squares to a foe it was not next to.
- Push, Topple and Cleave can be declined (no UI until M1-25).
- After a light main-hand attack, an off-hand attack costs the bonus action, or nothing with a dagger (Nick).
- The two weapons of a set can trade hands.
- New strings: "Attack first" and "Already used this turn" (the off-hand's greyed reasons) and "Off-hand attack"
  (`act.offhand`).

Versions and evidence:
- Save version 17 and rules version 15, both bumped once (Task 1). **Recorded version-16 saves and logs are refused.**
  `GenVersion` stays 1.
- Digest record field counts: `UnitRecord` 20 (`roundMarks`), `BudgetRecord` 15 (`squaresMoved`, `attacksDeclared`,
  `lightAttackAction`), `CombatRecord` 7 (`turnStartAdjacent`, `lungeUsed`), `FrameRecord` 27 (`declineVerb`,
  `secondary`, `primaryExploit`); `StateRecord` 25 and `HeldRecord` 14 unchanged.
- `TurnKeys.All` is `exploit`, `offHand`, `verb.cleave`, `verb.graze`, `verb.skewer`; `RoundKeys.All` is `topple`,
  `verbMoved`.
- Box 3 for every 16c-2 verb and the off-hand attack is in `WeaponPreviewTests`.

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) (M1-16d, M1-16e, M1-20, M1-23,
M1-25, M2).

### M1-16d-1 notes for owners

M1-16d-1 ([plan](../superpowers/plans/2026-12-10-m1-16d-1-threat-reactions.md)) is the threat and weapon reaction
half of M1-16d: per-holder reach and threat, the opportunity-attack (OA) weapon pick, OAs as real weapon attacks,
verbs on reactions, Parry and the move-frame hardening. One rules bump (15 → 16, Task 3). The save stays at 17.

Owner answers of 2026-12-10 (binding; 1–7 are the 16c answers above):
8. M1-16d ships as two PRs. 16d-1 (this one) has no save bump; 16d-2 (save 18) has Receive and the off-turn `onHit`
   policy.
9. An empty-handed unit still threatens adjacent squares. Its OA is an unarmed strike: 1 + Strength, bludgeoning.
10. `nonMinion` applies from 16d: a minion's attack is never parried, and the reaction stays unspent. The Receive half
    is built in 16d-2 (a minion entering is never struck; the reaction is kept); the player-facing filter setting is
    M1-25's.
11. Parry may answer an attack that is itself a reaction, the one named exception to "reactions do not nest". There it
    is decided automatically: an ask-me Parry acts as `ifItChangesOutcome`.
12. Receive's exemptions: built in 16d-2 (fleeing fear, Hidden, Disengage).
13. The off-turn `onHit` policy: `never` and `always` built in 16d-2, `ifKills` and `ask` in M1-16e.
14. Parry's "melee" means every close attack: adjacent and reach weapons, improvised and unarmed blows, and monster
    claws and bites.
15. A monster whose only weapon profile has minimum reach 2 still threatens distance 1 (M1's pike soldier). Like a
    hero's pike, it uses a haft strike there, or the unarmed punch if no haft strike applies.

Lead's calls (one line each; the plan has the detail):
1. The move frame is hardened by re-verifying, not storing: each provoker is re-checked through one predicate,
   `Threat.Provokes`, when its turn comes and on resume. Declined: storing the later provokers in `MoveFrame` (a save
   change).
2. Parry is verb-native: live from the active set's weapon, its policy keyed by `"verb.parry"` in `Unit.Reactions`, and
   an ask-me frame's `Candidate` is `"verb.parry"`. Declined: a derived `act.parry` ability record (duplicated policy,
   no hero Parry until M1-19, a new load rule).
3. The attack role lives in memory only (`InFlight.Role`), never saved, since a reaction attack never suspends.
   Declined: deriving the role from `use.Ability.Reaction`, which the surrogate does not have.
4. The OA's ability is a stripped surrogate (`act.attack`, `act.offhand` or a monster at-will with damage, effects and
   forced movement emptied); a claw's extras are dropped on an OA. Declined: threading a hand override through
   `Ready`, `Source`, `Plan`, `FrameOf` and `CleaveCandidate`.
5. The OA weapon order (W 8; answer 9): main hand, off hand, then at distance 1 the haft, an improvised blow, the
   unarmed strike. A monster takes its first reaching profile; M1-22 owns the real monster order.
6. A monster falls back at distance 1 like a hero, following owner answer 15: a pike-profile monster threatens
   distance 1 with its haft, or with the unarmed punch. It reverses the synthesis's "no threat at 1". The haft die is
   capped at the monster's row die (final ruling TP-1): the family's improvised die or the profile's own die, whichever
   is smaller, minion step-down included.
7. The off-hand flat is keyed on the role, and `Plan`'s role defaults from the ability, so an off-hand OA adds the
   full ability modifier. Declined: keying on the hand (an off-hand OA would lose its modifier); defaulting to
   `Primary` (every off-hand caller that passes no role would break).
8. "Displaced" means the position changed: a 0-square blocked push does not end the step. No segment state, no
   segment event.
9. Monster Parry: never in 16d (a unit with a monster attack profile never parries). Carried to M1-22.
10. No opt-out on reactions: Push and Cleave fire on automatic and asked OAs when they qualify (see behaviour
    changes).
11. The `nonMinion` filter is data only and is applied before any ask; a minion wielder never parries either
    (W 21.1 rule 7). The per-unit override is M1-25's.
12. Parry's place in the window is AR 10.4's, not a call: it is a pool-free tier-1 reaction. Only the order inside
    tier 1 is a call: Parry first, then pool-free ability wards in id order.
13. Parry's `modes` become `["melee"]`, read as the incoming roll's delivery (every close roll); it answers only an
    attacker of another faction and raises `ReactionTaken(defender, "verb.parry")`, no `VerbFired`.
14. `ParryBonus = 2` is a constant, and Parry fires through `Reactions.GuardFires`, sharing the outcome test with
    ability wards.
15. The policy reader accepts reaction verb ids, whether or not the unit holds the weapon now (a setting lasts for the
    run). `setReactionPolicy` in the command log already accepts any id.
16. Only Parry answers a reaction attack: on an OA roll the window walks Parry only. Declined: letting automatic
    ability wards answer too (a second, unnamed exception).
17. A Cleave that follows an OA opens a Parry-only automatic window on its second target. Declined: the synthesis's
    "no window".
18. Skewer's second unit gets no window on any attack (W 7.6 :961). No code change.
19. An itemless 14b fixture unit's OA is now the unarmed strike (1 + Strength bludgeoning, no dice); only
    `OpportunityAttackTests` re-pins.
20. No new `GameEvent` and no client event case: `AttackDeclared`, `ReactionTaken` and `VerbFired` cover it.
21. Nick is off on reactions (W 7.2 rule 3; W 11.3): `VerbOf(reaction: true)` returns null for Topple, Aim, Lunge and
    Nick.
22. A folded Parry previews as one warded setup (target + 2) under `always` and `ifItChangesOutcome`; a party ask-me
    Parry previews as `ifItChangesOutcome`. Ability wards stay out of the preview.

The opportunity-attack record (`leaveZone`) is a policy carrier: `weaponAttack: true`, no `ability`, no damage, no
effects, reaction bonus 0, policy `always`, `whilePoolAtLeastHalf` or `never`, never `ifItChangesOutcome`; what it hits
with is the weapon pick (`AbilityRules.CheckLeaveZone`).

Behaviour changes:
- An itemless fixture unit's OA is now an unarmed strike: 1 + Strength bludgeoning, no dice, so one draw fewer per OA
  hit (it was the record's 1d4 piercing).
- Every OA raises `AttackDeclared` (role `Opportunity`).
- Parry can now change outcomes for a target holding a Parry weapon. The Task 8 audit found no existing test that
  reaches an offered Parry, so no existing test was re-pinned for it.
- RMR 14b's "It opens no ward window" (the M1-14b notes, plan call 5) still holds for ability wards; it is amended for
  Parry, which answers an OA automatically (owner answer 11).
- Lead's call 10: on reaction attacks Push and Cleave are not optional. This departs from W 7.1's "optional" until
  M1-25 adds a third ask option. Automatic OAs fire Push and Cleave when they qualify.
- A monster pike profile now haft-strikes at distance 1 on its own turn too (it was `TooClose`), as a hero's pike does
  (owner answer 15). Its haft die is capped at the monster's row die: the family's improvised die or the profile's own
  die, whichever is smaller, minion step-down included (W 13 :1324; the full monster improvised −30% is M1-22's). So a
  level 0-1 pike soldier, or a level 2-3 minion, hafts for d4, not d6.

What players see:

The opportunity-attack lines apply once a unit holds the OA record, which ships as content since M1-19a
(`react.opportunity`): a created hero holds it since M1-19b; a run start creates the hero and gives the kit, 15 coin and 2
supply since M1-19c; only tests call it until the demo (M1-25) and generation (M1-27). Monsters get the record in M1-22.
Until then no unit in play makes one. Parry on own-turn and Cleave attacks is live in play now, for a hero holding a
longsword.

- A pike threatens 2 squares, and its haft 1.
- Stepping away from a pike's reach draws an attack.
- A bare-handed or bow-only fighter still swings at a foe leaving.
- OAs graze, skewer, push and cleave, but never topple, aim, lunge or nick.
- A warhammer OA can stop a foe's step.
- A longsword wielder parries (+2 AC) a close attack when it changes the outcome, never against minions, and
  automatically against opportunity attacks.
- The reaction-settings screen can set Parry. Coming with M1-25: there is no settings screen yet.

Versions and evidence:
- Rules version 16 (Task 3); save version 17, unchanged. `GenVersion` stays 1.
- Digest record field counts are unchanged (`StateDigestTests` untouched).
- Box 3 for OAs is `WeaponPreviewTests.Opportunity_preview_equals_resolution`.

Open (to be asked separately; not 16d-1's):
- **The two open 16c-2 questions.** Does a Cleave second attack keep a Hidden attacker's advantage? Do spell attacks
  spend Aim or use up Lunge? Both are own-turn rules that nothing here reads. A Cleave after an OA from Hidden inherits
  whatever the own-turn answer is.

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) (M1-16d-2, M1-16e, M1-17, M1-22,
M1-23, M1-25, M2).

### M1-16d-2 notes for owners

M1-16d-2 ([plan](../superpowers/plans/2026-12-10-m1-16d-2-receive.md)) is the second half of M1-16d: Receive and the
off-turn `onHit` policy. A unit holding a usable Receive weapon (in M1, the pike) strikes a hostile that enters its
threatened zone from outside by its own movement. The strike comes after the step and before the next step, and it
shares the round's one reaction with the opportunity attack (OA). A party unit can also set an off-turn `onHit` policy
(`never` or `always`). One rules bump (16 → 17) and one save bump (17 → 18), both in Task 1.

Owner answers of 2026-12-10 that bind here (8-15 are listed in the 16d-1 notes above; 16 and 17 are new):
10. `nonMinion` for Receive: a minion entering a pike's reach is never struck, and the reaction is kept unspent.
11. Parry answers a Receive automatically: an ask-me Parry acts as `ifItChangesOutcome` (already built in 16d-1).
12. Receive uses the OA's exemptions: fleeing fear (Frightened), Hidden and Disengage.
13. The off-turn `onHit` policy is `never` and `always` only; `ifKills` and `ask` come with M1-16e.
16. A Frightened unit's step is judged from the square where the step began. If it could see its fear source there, the
    step is fleeing and no pike Receives it, wherever it lands. This is the square the OA uses.
17. "A Receive hit that pushes the mover" (the W 21.2 replay row) moves to M1-16e, where it is built with Keep Back.

Lead's calls (one line each; the plan has the detail):
1. The move frame stores its phase (`MoveFrame.Phase`: `Leave` or `Enter`). In 16d-2, `Enter` holds exactly when the
   frame's candidate is `verb.receive`. Declined: working the phase out from the candidate (Kiter's Step in 16e would
   make that ambiguous and force a save bump).
2. The Enter frame re-verifies, as the Leave frame does: it stores no start square and no list of later receivers. On
   resume the start square is rebuilt from the step's direction and checked again. Declined: storing `From`.
3. A displacing Receive, the mover's death or the run's end ends the enter walk and skips the shrine. The step's
   `UnitMoved`, movement and own-square count stand. No 16d-2 content can push on a Receive.
4. The stage order of a combat step is W 8's: the move check, the leave walk (OAs), the step itself, the enter walk
   (Receive), then the shrine.
5. One predicate, `Threat.Receives`, serves the query, the enter walk and the Enter resume. A dragged unit never
   Receives its dragger (this extends the OA's 14b owner Q1).
6. The exemptions are the OA's, judged on the square where the step began (owner answers 12 and 16), through a new
   `Conditions.FearExempt` overload that takes a square.
7. The Receive weapon is "this weapon" (W 7.1): the Receive hand's own attack, or its haft strike at distance 1; never
   an improvised blow, a throw, a launcher shot or the unarmed strike. A pike Receives at 2 with 1d10 piercing. The haft
   branch exists for parity with the OA pick: no legal M1 step reaches a distance-1 Receive (a brute-force check of
   540,000 steps against the engine's corner rule found none), so it is pinned at the query only. Untrained or Strained
   pikes threaten but do not Receive.
8. Monster Receive is M1-22's. A profile-less unit of any faction holding a pike Receives (the tests use one).
9. Policy in the enter walk: `always` fires; a party `askMe` pauses before any d20; anything else skips and spends
   nothing. This is the OA rule, not Parry's.
10. No new events. A Receive is `ReactionTaken(reactor, "verb.receive")` plus the attack's own events.
11. `Reactions.TakeGuard` is shared by Parry and Receive: it checks the guard is live and the reaction unused, then sets
    `ReactionUsed`.
12. `Queries.Receivers` is public and reads the state after the step. Declined: a pre-step variant (it would have to
    move the mover and the dragged unit in its head).
13. The off-turn charge is its own reader (`OffTurnCharge`), taken inline in `Struck`; the own-turn ask (`NextOnHit`)
    is unchanged. Declined: changing `NextOnHit` (it would pause inside a move frame).
14. "Condition-applying" means any effect of the condition kind. Such an ability is skipped whole on a reaction, and
    the reader goes on to the next payable charge.
15. `OnHitPolicy` holds only `Never` and `Always` (owner answer 13). Declined: adding `IfKills` and `Ask` now, behind a
    refusal no player could reach. [`IfKills` since M1-20d; `Ask`: M1-25.]
16. Party only: the command refuses `Always` on a non-party unit with the new `OnHitPolicyIsPartyOnly`, and the state
    check refuses it too. Declined: reusing `AskMeIsPartyOnly` (a wrong label). M1-23 lifts this.
17. The policy lasts for the run (AB 7.3): it is not cleared when a fight starts or ends.
18. The command log line reuses the `mode` key: `{"type":"setOnHitPolicy","unit":1,"mode":"Always"}`. Declined: a new
    `policy` key.
19. Box 3: `PreviewReaction` accepts `Receive` with the step's start square, where fear is judged. Declined: judging
    fear on the entered square, which would disagree with play round a corner.
20. The reaction preview's refusal order changes (Task 8): `NotInCombat` first after `UnknownUnit`, and a downed
    reactor is `ReactionOnly`. It has its own pins and a behaviour line below.
21. The `zoneRing` reader (`Queries.ReceiveRing`) is built now; drawing it is M1-25's. Declined: moving all of
    `zoneRing` to M1-25 (it would break the roadmap's done-when text).
22. The replay harness gains a non-condition `onHit` fixture (`TraitCharge`), since the guard skips the Clumsy fixture
    on a reaction.
23. "A Receive hit that pushes the mover" moves to M1-16e with Keep Back (owner answer 17). Keep Back is the only M1 way
    a Receive pushes; `onHit` forced movement is refused at load until 16e.
24. Test 31's Receive half is the Exploit turn-key rows only: a weapon has one verb, and the pike's is Receive.
25. Exploit on a Receive is tested with a "finesse pike" fixture held by a Hidden reactor, because the real pike is not
    finesse and cannot Exploit.
26. A Cleave's second hit takes no charge, on any turn. [Since M1-20d only off its own turn; on its own turn the hit
    asks: M1-20d call 12. Off-turn: M1-23.]
27. Box 3 ignores the off-turn charge: it shows the attack as if the policy were `never`. One row shows the gap on
    purpose. The "will spend charge X" line is M1-25's.
28. The Enter resume checks the rebuilt start square first: on the map, walkable, and (when dragging) where the
    dragged unit stands.
29. An off-turn charge paid from a turn pool stays spent until the reactor's own turn starts.
30. A Receive that leaves a resolution frame open throws, so at most one of `Resolution` and `Moving` is ever set.
31. One client line, against the plan's "no client change": `GameController.WalkTo` also stops when the run has ended
    (`_state.Ended is not null`). A Receive comes after the step has landed, so one that kills the last hero ends the
    run with the hero on the entered square, and the walk must not send another move. No enemy holds a pike before
    M1-22, so the case first arises there; the plan's M1-22 carry for it is dropped.
32. Next step after merge: M1-16e.

FYIs (no answer needed):
- Fear is built as owner answer 16 says. A unit that could see its fear source when the step began is not struck,
  wherever it lands.
- As for OAs, a unit being dragged never Receives its dragger (call 5 extends 14b owner Q1).
- A pike's haft strike would Receive at distance 1, and a pike with no haft strike would not. But no legal M1 step
  enters distance 1 from outside a pike's zone (the engine refuses a step that cuts a wall's corner), so in play a pike
  Receives only at 2. 16e's Short Grip revisits this.
- Under `always`, an off-turn charge is spent even when the weapon damage alone kills (its effect is then lost). This
  is the literal `always`, and it is the input to the 16e `ifKills` ruling.
- A condition-applying charge never fires on an OA or a Receive (VG 6.4 rule 5). Thunderous needs a 16e ruling on
  whether the guard skips the whole charge or only its condition.
- Receive is live in play from 16d-2 for any hero with a pike (OAs need a holder of `react.opportunity`). It pauses an enemy's
  move only when set to "ask me", between steps.
- Monster pike soldiers get Receive in M1-22.
- A parried Receive cannot happen in play before M1-22: a party pike Receives only enemies, and no enemy can hold a
  weapon set yet. Its replay row waits for M1-22.

Behaviour changes:
- Receive is the first threat reaction live in play. It is verb-native, and no hero in play holds an OA
  record [M1-19b: a created hero holds it since M1-19b; a run start creates the hero and gives the kit, 15 coin and 2 supply
  since M1-19c; only tests call it until the demo (M1-25) and generation (M1-27)]: a
  pike hero strikes entering foes by default.
- A party unit can set its off-turn charge policy. Under `always`, an OA or Receive hit spends the first payable charge
  inline. Off its own turn the charge also pays on an attack that is not a reaction (no M1 path makes one); only
  reaction attacks skip condition-applying charges.
- Box 3 (the reaction preview, OA and Receive) now refuses out of combat with `NotInCombat`, checked first after
  `UnknownUnit`, and refuses a downed reactor with `ReactionOnly` (lead's call 20).
- `PreviewReaction` takes the step's start square for Receive.
- Box 3 does not show the off-turn charge (lead's call 27).
- An off-turn charge paid from a turn pool stays spent until the reactor's own turn (lead's call 29).
- The client's click walk stops when the run has ended (lead's call 31).

What players see:
- A pike strikes a foe stepping into its reach, once a round, sharing your reaction with opportunity attacks.
- Disengaging, hidden or fleeing-in-fear foes are not struck.
- Minions are never struck, and your reaction is kept.
- A longsword foe can Parry your Receive (once foes hold weapons, M1-22).
- Your Receive and off-turn charge settings come with M1-25's screen.

Versions and evidence:
- Rules version 17 and save version 18, both bumped once (Task 1). **Recorded version-17 saves and logs are refused.**
  `GenVersion` stays 1.
- Digest record field counts: `UnitRecord` 21 (`offTurnOnHit`), `MoveFrameRecord` 7 (`phase`); `UnitDto` 21 and
  `MoveFrameDto` 7; `StateRecord` 25 unchanged.
- `CommandError.OnHitPolicyIsPartyOnly` is appended. The command log type is `setOnHitPolicy`, reusing `mode`.
- Content hashes are regenerated for `greyed_reasons.json` and `en.json`.
- Box 3 for Receive is `WeaponPreviewTests.Receive_preview_equals_resolution`.
- Rows dropped in execution, because no legal M1 step reaches a distance-1 Receive (call 7): Task 5's
  `A_haft_Receive_at_1_is_bludgeoning` and Task 9's `pike haft` preview property row. The haft pick is pinned at the
  query (`ReceiveWeaponTests.A_pike_receives_with_the_haft_at_1`,
  `ReceiversTests.Entering_at_1_past_a_wall_corner_receives_with_the_haft`). Task 10's
  `A_parried_Receive_replays_identically` was dropped too: it waits for M1-22 (see the FYIs).

Open (to be asked separately; not 16d-2's):
- **The two open 16c-2 questions.** Does a Cleave second attack keep a Hidden attacker's advantage? Do spell attacks
  spend Aim or use up Lunge?

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) (M1-16e, M1-22, M1-23, M1-25; the
W 21.3 simulator gap).

### M1-16e-1 notes for owners

M1-16e-1 ([plan](../superpowers/plans/2026-12-12-m1-16e-1-property-records.md)) is the first of four PRs for M1-16e.
Every M1 weapon property and verb signature is now a `prop.*` record in `items/properties.json`. The 12 shippable M1
notables are item records. W 21.1 rules 3, 10, 11 and 12 run as real checks on them. Five properties act in play: Long
Haft, Converted, Far-flight, Settled Aim and Quick Lunge. One rules bump (17 → 18), in Task 2. The save version stays
18: no saved shape changes.

Owner answers of 2026-12-12 (18-23 are new; 1-17 bind as before and are listed in the notes above). They bind here and
in M1-16e-2 to M1-16e-4:
18. Build behaviour only for what M1 play reaches. Every M1 property and signature has a record. Edge, Parrying,
    Ricochet, Fan Throw, Lunge Guard, Deflect and Driving Graze go to M2, and Reaping to M3. The loader refuses any M1
    item that holds one of these. Applied in M1-17e (OQ2).
19. The 12 shippable notables ship as item records now, with no loot channel. M1-33 places them.
20. Thunderous on a reaction attack: the whole charge is skipped. Built in M1-16e-3.
21. `ifKills` goes to M1-20 with Hew [built in M1-20d] ("take the charge only when its own damage could turn the hit
    into a kill"). The off-turn `ask` goes to M1-25.
22. Lunging is a turn-scoped free 2-square grant. Built in M1-16e-4 (owner answers 31 and 32 add the named target, its
    lock and the target's Receive).
23. M1-16e ships as four PRs. This one has the records, the notables, rules 3, 10, 11 and 12, and Long Haft,
    Converted, Far-flight, Settled Aim and Quick Lunge. Rules 18, no save bump.

Lead's calls promoted by the owner (binding):
- Q5: W 7.5 is followed literally. A taken `onHit` is chosen and paid before the damage roll. M1-20 keeps the reread
  [reread in M1-20d, call 7: nothing changes].
- Keep Back (M1-16e-3) follows the off-turn policy. Under the default `Never` it stays silent.
- Rule 10 is handled with no spec change (lead's call 5).

Lead's calls (one line each; the plan has the detail):
1. Properties are item-record data in M1: `properties: {fixed: [ids]}` (ITEMS 12.3). The strict DTO refuses `rollable`
   and `hiddenMax` until M2.
2. One kind, `items/properties.json`, holds all three W 18 tables through `table: weaponMinor | weaponMajor | verb`. A
   `verb` record names its verb. In ordinal file order the kind sits between `items/items.json` and `items/verbs.json`.
3. The record keeps ITEMS 12.4's `id`, `value`, `test[]` and `bands {b1, b2, b3}`. It leaves out `obvious` and `tags[]`,
   which nothing reads, and it holds no pool (M1-16e-3 puts pools on the item) (M1-16e-3, owner answer 28: the pool
   declaration is on the property record; spent counts are on the item). It adds `table`, `verb`, `wave`, `eligible`,
   `effectKinds` and one typed descriptor per behaviour. Declined: conforming fully to ITEMS 12.4 (it would add fields
   that no rule reads).
4. Rule 10's halves take one route each. The bare-number half is a load refusal: the strict `PropertyDto` has no
   to-hit, damage or AC key, so `PropertyFacts.BareNumber` is removed. The copy half is `content.W211.PropertyCopy`.
   The focus-verb half waits for M2. Declined: a bare-number check (no fixture that loads could make it fail).
5. Rule 10 with no spec change. A signature that only tunes its own verb declares `effectKinds: []`. One that adds
   something declares only that (Binding Parry and Driving Graze `forcedMove`; Driving `selfMove`).
6. Always-on means "no `charge` tag". There is no `activation` field and no new `EffectKind` member.
7. The tags and kinds of each record are in the plan's Task 2 table. Only `type` (rule 11) and `charge` (call 6) change
   any outcome.
8. Rule 11 is a check only: `content.W211.QuickdrawType`. The loader accepts Quickdraw beside a `type` property, so the
   check's fixture loads and the check fails the build. Declined: a load refusal (the check could then never fail). The
   equip-time rule (`QuickdrawTypeConflict`) is M1-16e-3's (built there as a warning id,
   `Weapons.QuickdrawConflictReason`).
9. Long Haft is eligible on `familyTags: [polearm, spear]`. `reach` is not a tag.
10. Rule 3's property half applies each `reachUp` record in listed order. It fails at `properties.fixed[k]` only when
    record k raised the reach above `reachMax`, or to 3 or more with `minReach` 1. A base reach that already fails is
    reported once, by the base half.
11. Type properties are one record per named type (`prop.converted_<type>`, `prop.edge_<element>`), with
    `typeChange {mode: whole | largestDie, damageTypes}`. Rule 12 counts a property as a per-attack type choice when it
    lists 2 or more types. Every M1 record lists 1, so the repository count stays 0. Declined: a `typeChoice` flag (a
    second field that says what the type count already says).
12. Properties carried out of M1 are refused through a code list, `PropertyRules.NotInM1` (13 ids: the six Edge
    records, Parrying, Ricochet, Fan Throw, Lunge Guard, Deflect, Driving Graze, Reaping). There is no item wave: the
    wave gate compares the property's `wave` with the family's. Declined: a record field marking a property as unbuilt
    (a field that no rule reads; the 16d-2 call 15 precedent).
13. Properties pending M1-16e-2 to M1-16e-4 load and stay inert until their PR: Quickdraw, Forestroke, Thunderous,
    Lunging [built in M1-16e-4], Kiter's Step [built in M1-16e-4], Heavy Push, Driving, Floorer, Wide Cleave, Long
    Skewer, Paired Throw, Binding Parry, Short Grip and Keep Back.
14. A notable carries `base` and takes its base's `weapon{}` (ITEMS 12.3). On a weapon item, `base` is present exactly
    when the rarity is not mundane. The base is a mundane weapon of the same family with no `base` of its own. A notable
    writes no `weapon` key: the loader copies its base's block, so the two cannot differ. Declined: restating the block
    with an equality refusal (every fixture that edits a base line would become a load refusal).
15. The weapon-block halves read base items only (`WeaponRecordCheck.BaseWeaponItems`): rules 1 (item half), 3 (base
    half), 5, 12 (`altDamageType` half) and 13. The property halves of rules 3, 10, 11 and 12 read every weapon item.
    So a base edit fails once, at the base.
16. Rarity budgets are a code table, `PropertyRules.Budget`: Mundane 0, Common 1, Uncommon 2, Rare 3, Very rare 4. They
    apply to weapon items only.
17. Long Haft acts only through `Weapons.Reach(RulesContext, ItemDefinition)`. The one-argument form is now
    `Weapons.BaseReach`, and no rule reads it. Declined: keeping a one-argument `Reach` (a caller could read the base
    reach by mistake). `ReachMax` stays 3.
18. Far-flight reads the wielder's band: launcher range +4 / +6 / +8, capped at 20; thrown range +3 / +4 / +5, with no
    cap (W 18.2). A monster carrier gets it through the profile path; none exists in M1.
19. Converted changes the weapon's own damage type, through `Weapons.DamageTypeOf`. An improvised blow and a haft
    strike stay bludgeoning: they are not the weapon's damage (W 13).
20. Settled Aim and Quick Lunge read the attack's item: Aim, Lunge and the `LungeUsed` mark. A signature is off when its
    verb is off (W 18.4). So `WeaponAttack.AimMaxMovedFor` and `LungeMinMovedFor` take the attack's verb as a third
    input, and give the signature's value only when that verb is on (the plan gave them two inputs; the third was added
    in execution to keep the gate in one place). A plain rapier, and an untrained Courtier's Rapier, keep 2.
21. `Bands.Of(level)` (b1 levels 0-4, b2 5-8, b3 9-12) replaces the two inline band expressions in `WeaponsTuning`.
    b3-only behaviour is carried (M1 heroes are levels 1-3).
22. RM:2385 is re-pointed: M1-33 places the weapon notables; the records ship here.
23. Next step after merge: M1-16e-2 (stateless verb signatures).

FYIs (no answer needed):
- Rule 10 is handled with no spec change: signatures declare only what they add.
- The notables ship as records with no channel. Their M1-16e-2 to M1-16e-4 properties are inert until those PRs.
- The property record leaves out ITEMS 12.4's `obvious` and `tags[]` until M2 reads them, and holds no pool (M1-16e-3
  puts pools on the item) (M1-16e-3, owner answer 28: the pool declaration is on the property record; spent counts are
  on the item).
- Rarity budgets (Mundane 0, Common 1, Uncommon 2, Rare 3, Very rare 4) are a code table, `PropertyRules.Budget`. ITEMS
  12.5 puts them under the `rarity` key in `inventory.json`; they move there with the rarity tuning (M1-33 or M2).
- A notable writes no `weapon{}`; it takes its base's (unlike the ITEMS 12.10 example).
- Keep Back (M1-16e-3) follows the off-turn policy, so under the default `Never` it stays silent until the player
  chooses `Always`.

Behaviour changes:
- A Long Haft pike (Doorwarden's Pike) threatens, makes opportunity attacks, Receives and attacks at distance 3. It
  still hafts at 1. A Long Haft spear reaches 2. Every reader goes through `Weapons.Reach(rules, item)`.
- Far-flight adds range by the wielder's band (lead's call 18).
- Converted turns the weapon's own damage: Skullsplitter deals bludgeoning, its Exploit and verb parts too.
- Settled Aim: Fowler's Longbow still aims after moving 1 square (not 2).
- Quick Lunge: Courtier's Rapier lunges after 1 square, and marks the target as lunged.
- No notable is reachable in play until M1-33.

What players see:
- Nothing yet: no notable has a channel.
- Later, once M1-33 places them: "Doorwarden's Pike strikes at 3"; "Magpie's Knife throws to 8".

Versions and evidence:
- Rules version 18, bumped once (Task 2). Save version stays 18; `GenVersion` stays 1. No `GameState`, `Unit`,
  `ItemInstance`, `StateDigest` or `CommandLog` change.
- Canonical record field counts: `ItemDefinition` 12 (`properties`, `base`); `PropertyDefinition` 14. 17 content kinds
  (`PropertiesKind` between `ItemsKind` and `VerbsKind`).
- Two new checks, `content.W211.PropertyCopy` and `content.W211.QuickdrawType`, in `StaticChecks.All` and
  `content/registry/checks.json`: 13 `content.W211.*` checks. The W 21.1 table above shows rules 3, 11 and 12 as
  `check` and rule 10 as `refusal + check + deferral`.
- Content hashes are regenerated for `items/properties.json`, `items/items.json`, `registry/checks.json` and
  `strings/en.json`.
  `genContentHash` does not move (generation does not read the property records).
- Pins: `PropertyRecordTests`, `ItemPropertiesTests`, `NotableTests`, `W211CheckTests` (rules 3, 10, 11 and 12, and
  `Base_weapon_items_leave_out_the_notables`); Long Haft in `ThreatTests`, `OpportunityWeaponTests`,
  `ReceiveWeaponTests`, `ReceiveRingTests` and `WeaponTargetingTests`; Far-flight in `WeaponTargetingTests`;
  Converted in `ConvertedTests`; Settled Aim in `AimTests`; Quick Lunge in `LungeTests` and `MovementFactsTests`. Each
  behaviour has a counter in `WeaponPreviewTests.Weapon_preview_odds_are_exact`.

Open (to be asked separately; not 16e-1's):
- **The two open 16c-2 questions.** Does a Cleave second attack keep a Hidden attacker's advantage? Do spell attacks
  spend Aim or use up Lunge?

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) (M1-16e-2 to M1-16e-4, M1-17,
M1-18, M1-20, M1-22, M1-23, M1-25, M1-33; M2 and M3 in the M1-16e list).

### M1-16e-2 notes for owners

M1-16e-2 ([plan](../superpowers/plans/2026-12-12-m1-16e-2-signatures.md)) is the second of four PRs for M1-16e. Eight
verb signatures now act: Heavy Push b1, Wide Cleave b1, Floorer, Long Skewer b1, Binding Parry, Paired Throw, Short Grip
(with the `ReceiveRing` distance-1 rows) and Driving. An item holding two whole-weapon type changes is refused at load.
One rules bump (18 → 19), in Task 1. The save version stays 18: no saved shape changes.

Owner answers of 2026-12-12 (24 and 25 are new; 1-23 bind as before and are listed in the notes above):
24. Floorer and Parry: if a Parry was applied to the attack, Floorer does not fire. This is Graze's test for a miss a
    reaction caused (W 7.6). Floorer's test is: not parried, not a natural 1, and the roll missed by no more than its
    margin (2). So Floorer and Binding Parry never fire on the same attack.
25. Short Grip at distance 1: the main weapon is used whenever it can reach (W 8). The thrust, at disadvantage, is the
    pick at distance 1 on the holder's own turn, for opportunity attacks and for Receive. On the holder's own turn the
    haft stays one input away (the Improvised mode). Revisit with the M1-25 attack UI.

Earlier answers that bind here: 3 (Cleave's second target is picked automatically; extended by call 11), 4 (Cleave and
Skewer anchor where the first target fell), 5 (the opener counts as an own turn), 6 (round marks set on the opener are
cleared when round 1 starts), 10 (`nonMinion`: a minion's attack is never parried), 11 (Parry may answer a reaction
attack, decided automatically), 14 (Parry's "melee" means every close attack), 18 (build only what M1 play reaches), 19
(no loot channel; M1-33 places the notables) and 23 (M1-16e ships as four PRs).

Lead's calls (one line each; the plan has the detail):
1. Heavy Push's and Binding Parry's pushes are verb-sourced (W 7.2 rule 4 names both). Once per round per target, no
   collision from these parts alone, and a contributing part marks the target verb-moved, even a 0-square part.
2. Floorer runs step 9's Topple from the miss branch, not at step 6a. 6a has no save slot and Topple's whole effect is a
   save. No damage, no step 7, 10 or 12, no Exploit spend; the miss is not a hit for any rule. Declined: Floorer at 6a.
3. The miss branch of `Struck` runs in a fixed order: record the attack facts, Graze, Floorer's Topple, Binding Parry's
   push, then the one closing `VerbFired`. `CleaveStruck` gets Binding Parry's push only, and only on a miss.
4. Floorer sets Topple's round mark, before the save, pass or fail. A Prone target or a live mark refuses it.
5. Floorer's test is owner answer 24: `FloorerQualifies(result, parried, margin)`. The natural-1 exclusion began as a lead's
   call (Critic S9) that answer 24 confirmed; Graze, by contrast, allows a natural 1. Floorer reads only Parry in
   16e-2; M1-17's Interpose must also deny it (carried).
6. `parried` is threaded explicitly into `Struck`, `CleaveStruck`, `DecideWeapon` and `DecideCleave` by every caller; it
   is never inferred from events.
7. Binding Parry resolves at the enemy attack's step 6b point (`BindingParried`): "successful" means a Parry was applied
   and the roll missed. It reads the parrying hand's own item and skips when either unit is gone. A `countsAsParry` ward
   is M2. Declined: resolving it inside the reaction window (it would come before `AttackRolled` and break the
   window's "raises no event" contract).
8. Binding Parry pushes with `ForcedMovement` (`UnitMoved` per square, then `ForcedMoved` with the parrier as causer). A
   dropped part raises nothing. No `VerbFired` for Parry. No preview change: monsters never parry. The Parry line's
   `Landing` is carried to M1-23.
9. Binding Parry has no size limit. The limit is Push's own sentence; Binding Parry's text is silent. Pinned by a Huge
   attacker row. Cost if wrong: one `TooLarge` guard. It cannot matter in M1 (heroes are Medium; every M1-M2 boss is at
   most Large). Declined: a size limit (no text asks for one). M1-16e-3's Keep Back takes the same reading.
10. Heavy Push b1 is one verb part of 2 squares at every band in M1; the b3 "choose 1-3" is a player choice with no input
    yet. The cut to 3, the verb-moved drop and the size limit apply unchanged. The reader keys off the attack's push verb
    and source item, so M1-17's shield-bash Push can reuse it.
11. Wide Cleave order: the anchor's ring, then the wielder's ring, each row-major, first match. It extends owner answer 3
    without reordering it. With reach 1 (every M1 Cleave family) this means "any hostile adjacent to you"; the anchor-first
    order only breaks ties. Worked example: hero (1,1), first target (2,1), A (0,0), B (2,2): Wide Cleave picks B, while
    one merged row-major walk would pick A. Declined: one merged row-major walk. It applies on an opportunity-attack
    Cleave too.
12. Long Skewer walks the true centre line (`Skewer.Line`: the squares the line from the centre of the wielder through the
    centre of the target enters, with W 7.6's corner rule). "Ally" is any unit of the wielder's faction. A skipped square
    must be walkable and seen; the skipped ally takes nothing and is named nowhere. Declined: repeating the first step
    vector.
13. Four verb-gated ints sit on `PropertyDefinition`: `pushSquares` (`verb.push`, Heavy Push 2), `toppleMissBy`
    (`verb.topple`, Floorer 2), `skewerAllySkips` (`verb.skewer`, Long Skewer 1) and `parryPush` (`verb.parry`, Binding
    Parry 1). Each is refused off its verb and outside 1 to 3. Wide Cleave, Paired Throw, Short Grip and Driving are code
    ids in `PropertyRules`. Declined: code ids for the numbered signatures (the numbers belong on the record).
14. One pure reader per signature beside `AimMaxMovedFor`: `PushSquaresFor`, `ToppleMissByFor`, `SkewerAllySkipsFor`,
    `ParryPushFor`, `WideCleaveFor`, `PairedThrowFor`, `DrivingFor`, each giving its value only while the attack's verb is
    on. `ShortGripFor` is the exception: it is read through `GuardHand`, because Short Grip is decided before the verb is
    known.
15. Floorer's preview line decides Parry per face: `Ratio(normal + crits + nearMisses, faces) × P(save fails)`, with
    `AbilityUse.NearMissFaces` counting near-miss faces where Parry does not fire. With margin 0 the line is unchanged.
16. Paired Throw drops only the adjacent-hostile disadvantage, and only for the off-hand Nick throw while Nick applies.
    A bonus-action off-hand throw after Nick has lapsed, and a main-hand throw, keep it. Seeking is M2. W 9.2 gets an
    exception note.
17. Short Grip never lowers `minReach`. With it on, `Melee()` inside `minReach` returns the weapon's own thrust (kind
    `Melee`, range 1 to the reach's max, its own die) at one extra disadvantage. The opportunity-attack and Receive picks
    keep their order, so the thrust is their pick at 1. The haft stays reachable as an Improvised attack. Declined: a
    preview warning (the disadvantage already shows in the roll mode, as the adjacent-hostile one does).
18. Driving: step 14 of `LandWeapon`, after a Push that moved the target at least 1 square. It spends no movement. No step
    on a reaction, off the wielder's turn, from a vacated square not adjacent, or when the step is refused by bounds,
    walls or a corner cut (`Occupied` passes: the target leaves at step 10); nor when the wielder is `noOwnMovement`,
    crawling, at speed 0 or holding a grapple, or when the step goes toward a feared source (`StepTowardFear`). It raises
    one `UnitMoved`, counts as an own-turn step in combat, and triggers no opportunity attack, Receive, shrine decision
    or Kiter's Step. It is unreachable out of combat. On the opener the step counts 0. `strings/en.json` Driving drops
    "may"; Floorer's string states answer 24. The opt-out is the push opt-out until M1-25. The preview's Push line gains `Drive`.
19. An item holding two whole-weapon type changes is refused at load (`ItemsKind.CheckProperties`, after eligibility and
    before the budget): the PR #122 deferred minor. `whole` with `largestDie` is left to M2 with Edge. Code-built fixture
    items bypass the refusal; the `DamageTypeOf` doc says so.
20. Multi-target and same-action re-picks are carried: a Binding Parry push can move the attacker out of reach of its
    next attack (a later locked target, or Extra Attack's next attack). Carried to M2-04, M1-23 and the first
    multi-target weapon ability (M2, Fan Throw).
21. Box-3 reach: the `toppler` and `pusher` gates widen from four item ids to families (mace, greatclub; warhammer,
    sling), so the Prone, round-mark, verb-moved and Huge rows reach Bonebreaker, Thudding Greatclub, Gatebreaker and the
    Driving fixtures. Two trailing draws make the wielder ring and the ally pass-over reachable.
22. Next step after merge: M1-16e-3 (item pools and charge properties).

FYIs (no answer needed):
- A Binding Parry push on an enemy's opportunity attack during the hero's move marks that enemy verb-moved. The hero's own
  Push on it later that round is then dropped (W 7.2).
- Floorer and Binding Parry never fire on the same attack (answer 24).
- Floorer reads only Parry in 16e-2. M1-17's Interpose must also deny it (answer 24's Graze basis); carried. Built in
  M1-17e (owner answer 36: any fired reaction AC bonus denies Floorer).
- Binding Parry's push has no size limit (call 9). It cannot matter in M1.
- The Short Grip thrust (1d10 at disadvantage) is usually worse than the haft (1d6, normal roll): at +4 against AC 13,
  about 2.7 against 3.3 expected damage. It is the default everywhere (answer 25). On the holder's own turn the haft is one
  input away.
- Wide Cleave b1 with reach 1 means "any hostile adjacent to you"; the anchor-first order only breaks ties (call 11).
- Driving never triggers an opportunity attack, a Receive or a shrine, and it spends no movement.
- `hook.verb.topple` is `OnHit` (`VerbHooks.cs`), but Floorer fires on a miss. Nothing reads the trigger for Topple today;
  a later reader must not assume Topple only fires on a hit.
- Code-built fixture items bypass the two-type refusal.
- None of the eight is reachable in play before M1-33 (no loot channel, answer 19). Paired Throw, Short Grip and Driving
  sit on no item at all, so they stay unreachable for all of M1 unless M1-33 authors an item with them; rolled lines are M2.
- The Godot client needs no change: no new `GameEvent` exists.

Behaviour changes:
- Gatebreaker pushes 2 squares on a hit.
- Wolfcleaver cleaves a hostile adjacent to its wielder, not only to the first target.
- Bonebreaker topples on a miss by 2 or less, unless the attack was parried or the roll was a natural 1.
- Corridor Crossbow's skewer passes one ally.
- Vowkeeper's Parry pushes the attacker 1 when a Parry was applied and the attack missed.
- Paired Throw, Short Grip and Driving act on fixtures: a Nick off-hand throw has no adjacent disadvantage; a Short Grip
  pike thrusts at distance 1 with disadvantage (and Receives and opportunity-attacks with it); a push steps the wielder
  into the vacated square on their own turn.
- An item holding two whole-weapon type changes (two Converted records) is refused at load; no content item does (the PR
  #122 deferred minor, lead's call 19).
- No notable is reachable in play until M1-33.

What players see:
- Nothing yet: no notable has a channel.
- Later, once M1-33 places them: "the Gatebreaker drives the hound back 2 squares".

Versions and evidence:
- Rules version 19, bumped once (Task 1). Save version stays 18; `GenVersion` stays 1. No `GameState`, `Unit`,
  `ItemInstance`, `StateDigest` or `CommandLog` change.
- `PropertyDefinition` canonical record: 18 fields (four new verb-gated ints).
- Content hashes are regenerated for `items/properties.json` and `strings/en.json`. `content/README.md` is not in the
  manifest.
- Box-3 counters in `WeaponPreviewTests.Weapon_preview_odds_are_exact`: `withHeavyPush`, `withWideCleave`,
  `withLongSkewer`, `withFloorer`, `withShortGrip` and `withDrive`; dedicated parity rows for Binding Parry and Paired
  Throw.
- Pins: `PushTests`, `WideCleaveTests`, `SkewerTests`, `FloorerTests`, `BindingParryTests`, `NickTests`, `ShortGripTests`,
  `ReceiveRingTests`, `DrivingTests` and `PropertyRecordTests`.

Open (to be asked separately; not 16e-2's):
- **The two open 16c-2 questions.** Does a Cleave second attack keep a Hidden attacker's advantage? Do spell attacks
  spend Aim or use up Lunge?

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) (M1-16e-3, M1-16e-4, M1-17,
M1-22, M1-23, M1-25, M1-30, M1-35; M2 and M3 in the M1-16e list) and in M2-04 (moved from M1-19 by M1-19a).

### M1-16e-3 notes for owners

M1-16e-3 ([plan](../superpowers/plans/2026-12-12-m1-16e-3-pools-charges.md)) is the third of four PRs for M1-16e. Item
instances now carry per-property pool spends. `fight` pools refill at combat start; `rest` pools are spent and stay
spent until M1-18 [M1-18b: a short rest refills them]. Four charge properties act: Thunderous (push 2, then a Fortitude
save or Dazed), Keep Back (a reaction hit pushes 1), Quickdraw (the first in-combat swap into the set is free) and
Forestroke (the item's first attack each fight has advantage). An `onHit` ability may carry a save and forced movement.
One rules bump (19 → 20) and one save bump (18 → 19), both in Task 1. One PR (owner answer 29).

Owner answers of 2026-12-12 (26-29 are new; 1-25 bind as before and are listed in the notes above):
26. Forestroke is the first attack made with the Forestroke item each fight. It uses the item's `fight` pool (1 use).
    The opener and reactions (OA, Receive) are included. It is per item, so a set swap to a second Forestroke item gets
    advantage again. This is a reading of owner answer 26, not a new rule: a blow that uses the item as an improvised
    weapon is not an attack made with it as the weapon its properties describe. Cost if wrong: drop the kind test in
    `ForestrokeOf` (one line) and the `An_improvised_blow_neither_has_nor_spends_it` pin.
27. Quickdraw is automatic. The first in-combat swap into the Quickdraw set is free (no bonus action) and spends
    Quickdraw. Bonus-action denials (Dazed, Stunned, Surprised) still refuse. The hand swap never uses it. No command
    field.
28. The pool declaration lives on the property record (`pool {refill, uses}`, `bands.bN.uses`, `grants`). Spent counts
    live on each item instance. ITEMS 12.3 and 12.4 carry a spec note.
29. One PR: rules 20, save 19. M1-16e-4 stays rules 21, save 20.

Earlier answers that bind here: 5 (the opener counts as an own turn), 13 and 21 (the off-turn policy is `never |
always`; `ask` and `ifKills` are deferred), 17 (the Receive-push replay row is built with Keep Back), 18 (build only
what M1 reaches), 19 (notables have no channel), 20 (Thunderous on a reaction attack: the whole charge is skipped), 22
(Lunging is M1-16e-4's) and 23 (M1-16e-3 is per-item charges). The promoted calls Q5 (a taken `onHit` is paid before
damage) and Keep Back's policy (it follows the off-turn policy) bind too.

Lead's calls (one line each; the plan has the detail):
1. The spent counter is a new field, `ItemInstance.Pools` (`PoolSpend` entries, ordinal by pool id, each at least 1),
   with `Unit.Spent`'s invariants; `int Spent` stays the stack pool. Declined: the ITEMS 18.1 map now (M2).
2. The pool key is the property id: a property appears at most once per item, and the id serves M2 rolled lines.
3. The declaration is on the property record (owner answer 28): `pool {refill, uses?}`, `grants {ability,
   reactionOnly?}`, band-scaled maxes in `bands.bN.uses`, read at the holder's band. Declined: ITEMS 12.3 `pools[]` per
   item record.
4. `refill` is `fight | rest` in M1 (`camp` and `never` are refused until a record needs them); a `fight` pool on a
   `weaponMajor` record is refused (AB 6.2); `uses` is at least 1, flat or in bands, never both. "Has a pool" is
   `Pool is not null`, never the `charge` tag.
5. The fight refill is silent, in `Turns.FightReady` (`ItemPools.Refilled(rules, s, RefillTag.Fight)`), on every
   instance, so the opener's view and the fight agree. Declined: an `ItemRecharged{fight}` event (`ItemRecharged` stays
   camp's).
6. Spends are one folded event, `ItemChargeSpent(Unit, Item, Pool)`. Legality is `ItemPools.CheckSpend`'s, at emission;
   the fold checks only existence, holder and a content pool id.
7. The attack's source instance pays for Thunderous, Keep Back and Forestroke; Quickdraw's payer is the destination
   set's Quickdraw item, main hand first, then the lower id.
8. `NextOnHit` and `OffTurnCharge` walk one ordinal, distinct union of the unit's abilities and the source instance's
   grants; an id both held and granted is paid by the unit. Declined: item abilities always first or always last.
9. Keep Back's push is verb-sourced (W 7.2 rule 4): once per round per target, no collision alone.
10. Neither Thunderous nor Keep Back has a size limit; the limit is Push's own sentence (extends M1-16e-2 call 9).
11. A predictably void charge is not offered (Keep Back on a mover already verb-moved this round); a charge on a hit
    that kills is still paid (Q5). A grant that could never act is refused at load. Declined: always spend.
12. Charge gates (`ItemPools.Grants`): the property is on the source instance used as a weapon (`Melee`, `Reach`,
    `Throw`, `Launcher`, no monster profile; an improvised blow takes no charge and no Forestroke); a `verb` property
    only while its verb is on; `reactionOnly` only on OA and Receive; never on a Cleave second attack; party users only.
13. Thunderous's step 10 places parts in W 7.2 order, and `WeaponAttack.StepTenOf` returns Push's part index, so a
    charge part is never taken for Push's.
14. A taken charge with a resolve reserves step 9's save slot, so Thunderous on a hit gives up that hit's Topple. The
    preview is the decline path and still shows Topple: a stated gap.
15. Thunderous's step 11 (`ChargeSave`): one Fortitude save against the user's ability difficulty, then each condition
    through `Conditions.Run` with `ConditionEntry.AbilityUse`. Declined: `ConditionEntry.Verb`, and reusing
    `Decide`/`Saved` (they cancel the push on a pass).
16. `CheckOnHit` rule 3 is lifted for `SaveResolve` only; rule 7 is removed. Attack and skill resolves stay refused.
17. The reaction skip (answer 20) is already met by `AppliesCondition`; one pin under `Always`.
18. Two ability records: `ability.item.thunderous` (save Fortitude, push 2 not verb-sourced, `cond.dazed`) and
    `ability.item.keep_back` (push 1, verb-sourced), both `limited`, `onHit`, no unit pool and no name string.
19. Keep Back and the walk: a displacing Receive ends the enter walk and skips the shrine; a displacing OA cancels the
    step. The guards are one predicate, `Engine.StillOn`, for M1-16e-4's Kiter's Step.
20. The saved `onHit` frame check accepts a candidate the user holds or one its frame's weapon (in a hand of the active
    set) could grant; `ContinueOnHit` re-checks the grant with rules.
21. Forestroke (answer 26) is a step-2 roll-mode source (`ForestrokeOf`), spent in `RecordAttackFacts` after every
    `Replan`, even when the roll folds to normal or already has advantage. It works untrained or Strained.
22. Quickdraw (answer 27): "free" means no bonus action, with the denial kept. The refusal order is `NotYourTurn`,
    `BonusActionDenied`, then `NoBonusActionLeft` only when no Quickdraw pays. Out of combat nothing is spent.
23. `QuickdrawTypeConflict` is a warning id (`Weapons.QuickdrawConflictReason`), not a refusal: the swap costs the bonus
    action and spends nothing. It shows even when the Quickdraw charge is already spent. Declined: a `CommandError`.
24. The `Opens` carry closes with pins only: `act.attack` is single-target and `combatOnly`, out of combat an attack on
    an ally is `NotInCombat`, and the step-7 choice comes after the roll
    (`ForcedResolveTests.An_out_of_combat_Thunderous_attack_on_an_ally_is_NotInCombat`).
25. `ItemInstance` equality compares `Pools` in order; `GetHashCode()` is the id (DUN004).
26. Pools are per item, not per (unit, property): two Forestroke items give two advantaged attacks a fight. M1-17
    reconciles armour 16.3 `fightUses` (carried).
27. README history stays history: older notes gain a bracketed pointer to answer 28, not a rewrite.
28. Next step after merge: M1-16e-4 (movement grants).

Rulings made while building (each in the plan's ledger):
- Camp also refills item `rest` pools (`ItemPools.Refilled` with `RefillTag.Camp`), as `Pools.Refilled` does for unit
  pools; nothing calls it in M1. Cost if wrong: M1-18 adjusts one line.
- A Strained Wolfcleaver's attack still spends Forestroke (answer 26: the first attack made with the item, Strained or
  not; Wide Cleave is off, Forestroke is not).
- `QuickdrawTypeConflict` is reported even when the Quickdraw charge is spent: the conflict is the set's content, not
  its pool.
- Keep Back raises no `VerbFired` and no Driving step
  (`KeepBackTests.Keep_Back_raises_no_VerbFired_and_does_not_drive`).

FYIs (no answer needed):
- Thunderous on the Thudding Greatclub gives up that hit's Topple (W 7.5 step 9).
- Rest pools never refill in M1, so Thunderous is once per run (twice at b3) and Keep Back twice, until M1-18. [Since
  M1-18b a short rest refills them. A real run has no supply until M1-19, so there the counts still hold per run.]
  [M1-19c: a run start gives 2 supply and the kit's 2 potions; the demo has neither until M1-25.]
- Keep Back sits on no M1 item, and `QuickdrawTypeConflict` cannot arise on M1 content. Both are fixture-only.
- Under the default `Never`, Keep Back stays silent until the player chooses `Always` (Q7).
- A Keep Back push ends the mover's enter walk: later receivers lose their strike (call 19). On an OA it cancels the
  step, which mainly reroutes the foe.
- Forestroke is spent on an OA or Receive that is the item's first attack, and on an opener; round 1 does not get it
  again (unlike Aim, answer 5). A swap to a second Forestroke item gets advantage again (answer 26).
- Quickdraw spends on the first in-combat swap into its set even when the bonus action was unused (answer 27).
- A charge that would do nothing (Keep Back on a mover already verb-moved this round) is not spent (call 11). A charge
  on a hit that kills is still spent (Q5).
- An improvised blow with a charge item takes no charge and no Forestroke (call 12).
- No preview or client view shows the free Quickdraw swap or `QuickdrawTypeConflict` yet; carried to M1-25.

Behaviour changes:
- The Thudding Greatclub asks Thunderous on its owner's turn (push 2, then a Fortitude save or Dazed).
- The Wolfcleaver's first attack each fight has advantage.
- Doorwarden's Pike, Vowkeeper and the Corridor Crossbow swap in free once a fight.
- Keep Back acts on fixtures.
- No notable is reachable in play until M1-33.

Versions and evidence:
- Rules version 20 and save version 19, each bumped once (Task 1); `CommandLog` shares the save version. `GenVersion`
  stays 1; no command field changes.
- `ItemInstance` gains `Pools`; the saved item gains `pools`; the `ItemRecord` digest has 9 fields. `PropertyDefinition`
  canonical record: 20 fields (`pool`, `grants`); `PropertyBand` gains `uses`.
- Content hashes are regenerated for `items/properties.json`, `abilities/abilities.json`, `naming/greyed_reasons.json`
  and `strings/en.json` (with `prop.thunderous.text` now naming its b3 uses). `content/README.md` is not in the
  manifest.
- Box-3 counters and gap rows in `WeaponPreviewTests`: `withForestroke` (it requires the `ItemChargeSpent`),
  `Only_greatclub_cases_suspend_on_OnHit`, `A_taken_Thunderous_differs_from_the_preview` and
  `A_reaction_preview_ignores_Keep_Back`.
- Pins: `ItemPoolStateTests`, `ItemPoolTests`, `StepTenTests`, `OnHitFrameTests`, `HeldChargeTests`,
  `ThunderousTests`, `KeepBackTests`, `ReactionReplayTests`, `ForestrokeTests`, `QuickdrawTests` and
  `ForcedResolveTests`.
- The Godot client gains one case: `ItemChargeSpent` in `GameController.cs`'s event switch (no display).

Open (to be asked separately; not 16e-3's):
- **The two open 16c-2 questions.** Does a Cleave second attack keep a Hidden attacker's advantage? Do spell attacks
  spend Aim or use up Lunge?

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) (M1-16e-4, M1-17, M1-18, M1-20,
M1-22, M1-23, M1-25, M1-33; M2).

### M1-16e-4 notes for owners

M1-16e-4 ([plan](../superpowers/plans/2026-12-12-m1-16e-4-movement-grants.md)) is the fourth and last PR for M1-16e.
Two movement properties act. Kiter's Step is a party reaction: after a hostile's own step makes it adjacent, the holder
steps 1 square without provoking. Lunging is a free command that names a target and spends a charge for a turn-scoped
free 2-square move; the target makes no OA on a granted step, and once a granted square is used the holder's weapon
attacks must target it until the grant ends. Both take `rest` pools on their property records. The W 21.2 replay row
"Kiter's Step on a split move" is built. One rules bump (20 → 21) and one save bump (19 → 20), both in Task 1. One PR
(owner answer 29).

Owner answers of 2026-12-12 (30-33 are new; 1-29 bind as before and are listed in the notes above):
30. Kiter's Step defaults to `always` (AB 7.3: every reaction resolves automatically by default). The player can set
    `never` or `askMe` (party). Built in M1-16e-4.
31. Lunging names a target when taken. Once a granted square has been used, a weapon attack at any other unit is
    refused until the grant ends (at the holder's next weapon attack, or turn end). Before any granted square is used,
    the restriction does not apply. Built in M1-16e-4.
32. Lunging's target still Receives the lunger. Only its opportunity attack is suppressed, and only on granted steps.
    Built in M1-16e-4.
33. The Lunging lock lifts when the target dies or leaves the fight, and holds when the target becomes Hidden. Built in
    M1-16e-4.

Earlier answers that bind here: 22 (Lunging is a turn-scoped free 2-square grant that ends at the holder's next
attack; the target makes no OA; one saved field), 29 (16e-4 is rules 21, save 20; one PR), 18 (build only what M1
reaches), 19 (notables have no loot channel) and 28 (pools are declared on the property record, spends live on the
instance).

Lead's calls (one line each; the plan has the detail):
1. One PR, one bump (answer 29): rules 21 and save 20, both in Task 1. Save 20 is for `combat.lunging` and the
   `lunging` log type; Kiter's Step needs no save shape (the frame's `Phase` and `Candidate` carry it).
2. Pools on the records (answer 28): Kiter's Step `rest` 1 / 1 / 2 and Lunging `rest` 1 / 2 / 2 by band, Thunderous's
   shape. Neither gets `grants` (`NeedGrant` takes only `onHit` abilities).
3. Ids and squares by code: `PropertyRules.KitersStepId`, `LungingId`, `LungingSquares = 2` (the Driving, Forestroke
   and Quickdraw precedent).
4. The strings name the higher bands and the lock, as Thunderous's does.
5. Both are party-only and work untrained or Strained. One payer reader, `ItemPools.HeldPayer` (the set's main hand,
   then its off hand), shared with Quickdraw's `SwapCost`.
6. The Kiter trigger is a hostile's own combat step through `ApplyMove` that makes it adjacent (W 8 "by its own
   movement", the step model). Drag and crawl steps count; forced movement, shifts, pushes, a drag-follow, Driving and a
   tick never do.
7. The only mover exemption is Hidden: the holder cannot react to what it does not see. Declined: Disengage and fear
   exemptions (they exempt from strikes; Kiter's Step strikes nothing) and a `nonMinion` filter.
8. Holder gates (`Threat.KiterOffered`): party; HP above 0; reaction unused; no `noReaction`; a payer in the active
   set; Driving's step gates; a legal square. Declined: reusing `Reactions.TakeGuard` (verb-specific).
9. The square is picked automatically until M1-25 (no other hostile adjacent first, then nearest the mover-archer
   line, then row-major); no square, no offer, nothing spent. Declined: direction options on the decision.
10. The step (`Engine.KiterStepped`): `ReactionTaken`, `ItemChargeSpent`, `UnitMoved`, then separation; it sets
    `ReactionUsed` and nothing else (no movement, not "moved", no reactions, no shrine). No new event.
11. Order: `Moved` → Receive walk → Kiter walk → shrine, in `Walked` and in the Receive resume. Each holder is
    re-checked (`StillOn`, then the whole offer); the walk waits while an ask is pending.
12. The policy lives in data: a new `reaction {policy}` descriptor (field 21), keyed by the property id in
    `Unit.Reactions`; a property with no descriptor is not a reaction. Declined: a code constant for the default; an
    `ability.item.kiters_step` record through `grants`.
13. The ask-me frame is an Enter `MoveFrame` whose `Candidate` is `prop.kiters_step`, options `[0, 1]`; the property,
    pool, square and trigger are re-checked in `ResolveMoveKiter`. Declined: an item test in `CheckMoving`.
14. Kiter's Step is fixture-only (`ChargeFixtures.KitersCrossbow`): no M1 item carries it. Carried to M1-33.
15. Lunging is a free command, `LungingCommand(Unit, Target)`, log type `lunging` with `targets`; out of combat it is
    `NotInCombat`. Declined: an `act.lunging` ability; a path on the attack command.
16. The saved field is `CombatState.Lunging : LungingGrant? (Target, Used)`, holder-only turn state reset at
    `StartTurn`; `Used` runs 0 to 2 and a fully used grant stays live for the lock. Declined: `TurnBudget` fields.
17. Granted steps (`Lunging.GrantedStep`) raise `Used` instead of `MovementUsed` and still count as moved; a step
    costing more than is left is paid from movement, with no split; Stand and `move:N` never spend the grant.
18. The target's OA exemption is one conjunct in `Threat.Provokes`, read on the pre-step state; it covers the leave
    walk, the Leave resume and `Queries.Provokers`.
19. Activation refusals in order: `UnknownUnit`, `InvalidTarget` (non-party user), `NotInCombat`, `NotYourTurn`,
    `LungingActive`, `NoUsesLeft`, `MovementDenied`, `NoMovementLeft`, then the target's `UnknownUnit`,
    `InvalidTarget`, `TargetHidden`. No range or sight check.
20. On take: `ItemChargeSpent`, then `LungingGranted` (not a rule event; the client's `return false` case). An unused
    grant stays paid (Q5).
21. The grant ends at the holder's next own-turn weapon attack, in `RecordAttackFacts`, or at turn end; skill contests
    do not end it.
22. The lock (`Lunging.LocksAttack`, refused as `LungingTargetOnly` in `AbilityUse.Targetable`) covers own-turn
    declared weapon attacks while `Used > 0` and the target is in the state with HP above 0. Never a Cleave second, a
    reaction, a Shove or a grapple.
23. The target still Receives (answer 32): `Threat.Receives` is unchanged.
24. Interplay: granted steps feed `SquaresMoved` (Aim, Lunge); Driving never spends the grant; a swap or drop keeps
    it; the planner's `Engine.Step` is safe because the command is party-only.
25. Next step after merge: M1-17, once every M1-16e box and M1-16 boxes 1 and 3 are ticked; otherwise the open box.
    The check is below.

Rulings made while building (each in the plan's ledger):
- `LungingGranted` is folded in `Lunging.cs`, not in the inventory fold, because it writes combat state.
- An enemy holding a weapon-set item is not a legal save. Task 8 therefore dropped one save round-trip (the persistence
  of `Used` is pinned by `RoundMarkStateTests.The_grant_round_trips_and_reaches_the_digest`), and the replay rows'
  foes attack unarmed (`ReactionReplayTests`).
- A displacing OA (a Keep Back push on the step's own destination) cancels the step, so no Kiter's Step follows
  (`KitersStepTests.A_displacing_OA_cancels_the_step_so_no_trigger`). Other Task 5 scene adaptations kept the rows'
  intent.
- A Hidden Lunging target is refused as `TargetHidden`, which `Targetable` checks before the lock; every other unit is
  refused as `LungingTargetOnly`. Together there is no legal weapon attack (answer 33b;
  `LungingTests.A_Hidden_target_keeps_the_lock`).
- `KiterWalk` also returns while a decision is pending, beside `Moving` (belt and braces: never overwrite an ask).
- The Lunging string reads "your next weapon attack must be against it" (it said "next attack"; the lock covers
  only weapon attacks, call 22).

FYIs (no answer needed):
- Kiter's Step sits on no M1 item. It is fixture-only until M1-33 or M2's rolled lines (call 14). Forager's Spear has
  no loot channel until M1-33 (answer 19).
- `rest` pools never refill in M1 (M1-18), so at b1 each property is once per run. [Since M1-18b a short rest refills
  them. A real run has no supply until M1-19, so there each is still once per run.]
  [M1-19c: a run start gives 2 supply and the kit's 2 potions; the demo has neither until M1-25.]
- The Kiter square is picked automatically until M1-25. The order is: a square with no other hostile adjacent first,
  then the one nearest the line from the mover through the archer, then row-major (call 9).
- Kiter's Step is not triggered by Driving, forced movement, an ally's push, a Hidden mover or another reaction (calls
  6 and 7).
- A Disengaged or frightened mover does trigger it. W:1028's "Disengage prevents both" covers the OA and Receive,
  which strike; Kiter's Step strikes nothing.
- Kiter's Step onto a shrine square raises no shrine decision (call 10, the Driving precedent).
- `whilePoolAtLeastHalf` equals `always` for Kiter's Step in M1 (call 12).
- Lunging's OA clause acts only when the lunger leaves the target's zone (call 18). The target still Receives (answer
  32).
- Swapping or dropping the Lunging item keeps a live grant (call 24).
- Once a granted square is used, every own-turn weapon attack must target the named unit until the grant ends. A dead
  or departed target lifts the lock; a Hidden one does not (answer 33, call 22).

Behaviour changes:
- Forager's Spear can lunge; Kiter's Step acts on fixtures. Neither is reachable in play until M1-33.

Versions and evidence:
- Rules version 21 and save version 20, each bumped once (Task 1); `CommandLog` shares the save version. `GenVersion`
  stays 1.
- `CombatState` gains `Lunging`; the saved fight gains `lunging`; the `CombatRecord` digest has 8 fields.
  `PropertyDefinition` canonical record: 21 fields (`reaction`). `CommandError` gains `LungingActive` and
  `LungingTargetOnly`; the log gains `lunging`; `GameEvent` gains `LungingGranted`.
- Content hashes are regenerated for `items/properties.json`, `strings/en.json` (both texts) and
  `naming/greyed_reasons.json`. `content/README.md` is not in the manifest.
- Pins: `KitersStepTests`, `AskMeMoveTests`, `MoveFramePersistenceTests`, `LungingTests`, `ItemPoolTests`,
  `PropertyRecordTests`, `ReactionTests`, `RoundMarkStateTests`, `CommandLogTests`, `DrivingTests`,
  `MovementFactsTests` and `ReactionReplayTests` (`Kiters_Step_on_a_split_move_replays_identically`,
  `A_granted_Lunging_move_past_an_OA_replays_identically`).
- The Godot client gains one case: `LungingGranted` in `GameController.cs`'s event switch (no display).

M1-16 Done-when check (lead's call 25; Critic S3). M1-16e's two boxes are ticked. M1-16 box 1 (W 21.2 unit tests):
every share listed under it is marked built (M1-16a, 16b-1, 16b-2, 16c-1, 16c-2, 16d-1, 16d-2, and Settled Aim,
Thunderous, Keep Back and now Kiter's Step through M1-16e), but W 21.2 test 31's "shared minion slot" half is carried
to M1-22, so the box stays open. M1-16 box 3 (preview equals resolution): the attack, the verbs, OAs, Parry and
Receive are built, but Pry's preview line and box-3 row are carried to M1-17, so the box stays open. Neither box can
close inside M1-16: each waits on a later step's content.

Open (to be asked separately; not 16e-4's):
- **The two open 16c-2 questions.** Does a Cleave second attack keep a Hidden attacker's advantage? Do spell attacks
  spend Aim, use up Lunge, or end a Lunging grant? (Call 21 ends the grant only on a weapon attack, per answer 31.)

Answered after the PR (2026-12-13): **M1-16's open boxes.** The owner carries both forward: box 1's share (W 21.2
test 31's shared-minion-slot half) to M1-22 and box 3's share (Pry's preview row) to M1-17. M1-17 starts next; the two
boxes tick when those steps land.

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) (M1-18, M1-20, M1-22, M1-23,
M1-25, M1-30, M1-33, M1-35; M2).

### M1-17a notes for owners

M1-17a ([plan](../superpowers/plans/2026-12-16-m1-17a-armour-records.md)) is the first of seven PRs for M1-17, and it
ships data only. The SRD 5.2.1 check of the armour table is recorded as AR 15.1, and `CREDITS.md` names the armour
table. Two new tuning and record kinds ship: `items/armour.json` (the AR 16.2 keys M1 reads) and `items/averbs.json`
(Supple, Sure-Footed and Ringed). Armour and shield families gain typed fields, and items gain the `armour{}` and
`shield{}` sub-records. Leather, hide, chain shirt, chain mail and the shield ship as families and items with their SRD
flags and strings. `ItemFixtures.Shield` and `ItemFixtures.ChainMail` now name those content records. AR 17.1 rules
1–19 each have an owner in the table [below](#ar-171-on-the-m1-data). Nothing reads an armour record, an armour verb or
the armour tuning yet: `armourClass` stays 10 + Dex, and no test number moves. One rules bump (21 → 22), no save bump.

Owner answers of 2026-12-16 (34-36 are new; 1-33 bind as before and are listed in the notes above):
34. **M1-17 ships as seven PRs, records first:** 17a records (data only); 17b AC query and Pry; 17c Strength strain,
    Weighty, Stiff, Clatter; 17d shield bash and shield properties; 17e reaction window with Interpose; 17f Raise and
    the roll-mode cap (the only save bump); 17g gear prevention, crit cap, close-out. (Amended 2026-12-18 by QS: 17d
    ships as 17d-1 and 17d-2, so eight PRs. Amended again 2026-12-18 by owner answer OQ1 of M1-17f-1, delegated: 17f
    ships as 17f-1, Raise and the off-cap verbs, the only save bump, and 17f-2, the roll-mode cap, so nine PRs. Amended
    again 2026-12-18 by owner answer OQ1 of M1-17g-1, delegated: 17g ships as 17g-1, gear prevention, and 17g-2,
    Adamant, the crit cap and close-out, so ten PRs.)
35. **Every M1 armour and shield property and notable ships as a record within M1-17** (the 16e-1 precedent). Each is
    made live in the PR that builds its rule, or marked inert until a named later step; M1-33 places them in loot.
36. **Interpose, or any reaction AC bonus, stops Floorer** (answer 24's Graze basis); Binding Parry still needs an
    actual Parry. Built in M1-17e (Floorer reads any fired reaction AC bonus).

The SRD check (lead, 2026-12-16). Source: the SRD 5.2.1 PDF (CC-BY-4.0), p. 92, the "Armor" table and "Armor
Training". The record is AR 15.1. Five rows:
- Leather Armor (Light, 11 + Dex): adapted, 12 + Dex, banded.
- Hide Armor (Medium, 12 + Dex, max 2): adapted, 13/14/15 + Dex (max +2), banded; shown "Hide Armour".
- Chain Shirt (Medium, 13 + Dex, max 2): adapted, 13/14/15 + Dex (max +2), banded.
- Chain Mail (Heavy, 16; Str 13; Stealth Disadvantage): adapted, 16/17/18 banded; Str 13 as a soft +1; Clatter for the
  Stealth Disadvantage and Weighty for the Strength speed reduction. Its `srdSource` spells the penalty "speed -1" with
  an ASCII hyphen, since rules strings are ASCII (SV 4.6).
- Shield (+2; Utilize to don or doff): a match, +2 and trained only; the bash is original (W 19).

Training is adapted for every category (hard training replaces the SRD's untrained penalties), and AR 15's adapted
list now says so. The magic-item mechanisms (Mithral, Adamantine, Arrow-Catching Shield, the Rust Monster) are in SRD
5.2.1; each is cited when its record ships (Fitted and Adamant in M1-17d). No divergence needed a ruling.

Lead's calls (one line each; the plan has the detail):
1. Seven PRs (eight since the 17d split, M1-17d-1 notes; nine since the 17f split, M1-17f-1 notes; ten since the 17g split, M1-17g-1 notes), records first (answer 34). 17a is data only: rules 22, no save bump. Every M1-17 PR bumps the rules
   version once per PR (17d-1 to 25, 17d-2 to 26, 17f-1 to 28, 17f-2 to 29, 17g-1 to 30, 17g-2 to 31); only 17f-1 bumps the save (to 21).
2. The armour and shield property records and the 11 AR 14.6 notables ship in 17d, the PR that lifts the non-weapon
   `base`/`properties` refusal (answer 35). This widens answer 34's 17d ("shield properties") to the armour property
   records too. The refusal's message now names M1-17d.
3. Two kinds, separate from the weapon verbs: `ArmourVerbsKind` (`ArmourVerbDefinition`, ids `averb.*`) and
   `ArmourKind`; `ArmourVerbOncePer` is its own enum, so the weapon `OncePer` gains no `Fight`.
4. `items/armour.json` holds only the AR 16.2 keys M1 reads. `piercing`, `armourReductionCap`, `pittedCap`,
   `pittedRepairDifficulty`, `acEnvelope` and `validation.controlValue` are refused until their step.
   `RulesContext.Armour` exposes it (default `ArmourTuning.Default`); nothing reads it until 17b.
5. The allowlist keeps its three elements, with family ids: `["family.chain_shirt", "family.chain_mail",
   "averb.ringed"]`. The loader checks the shape and the verb; rule 1's check reads the family ids.
6. Family fields: `ArmourFamilyFacts {Category, StrengthClass, Verb}` and `ShieldFamilyFacts {StrengthClass}`;
   `ArmourStrengthClass {None, Heavy, HeavyPlus}`; only the `metal` tag. No `training` key, told plainly: armour
   training is the `armourCategory`, shield training the `shield` category. `defaultMonsterProfile` waits for M1-22.
7. `shield{}` is split, told plainly: `kind` and `bash` on the item, `strengthClass` on the family; `grants` and
   `focus` are refused, and so is `bash.riderFlag` unless false (W-9).
8. The M1 shield kind is `shield` only: `buckler` and `reliquary` are refused ("arrives in M2"), `tower` ("arrives
   Later"); a `shield`-kind item requires `bash`.
9. An item's `armour{}` must equal its family's (AR 16.1), refused at load at `armour.armourCategory` or
   `armour.verb`; the verb half applies only when the family has a verb.
10. Ids: `family.leather`, `.hide`, `.chain_shirt`, `.chain_mail`, `.shield`; `item.armour.<name>` and
    `item.shield.shield` (five sites in three specs said `item.shield`: the armour design 3.3 F1, 10.2 and AR-28,
    starting kits :486 and enemies :3695; each now names the real id); `averb.supple`, `averb.sure_footed`,
    `averb.ringed`.
11. Display names in NP N3 Title Case: "Leather", "Hide Armour", "Chain Shirt", "Chain Mail" and "Shield". Hide shows
    "Armour" because "Hide" is the universal action.
12. Armour verb records: `text` lives in the strings; `previewHint` is required (`rollMode` for Supple and
    Sure-Footed, `prevention` for Ringed); `hook` is from the closed `ArmourVerbHooks` table; `isReaction`, `srd`,
    `srdSource` and `adapted` are refused.
13. Three effect kinds join the shared closed list, appended last: `incomingDisadvantage`, `saveAdvantage` and
    `preventCondition`. No weapon verb or weapon-table property declares them (armour properties may, from M1-17d-1).
    AR 8.1 rule 8 (the copy rule over `averb.*`) is built in M1-17d-1 (`content.W211.PropertyCopy`).
14. `negates[]` is distinct free strings: Sure-Footed `["prone", "shove"]`, Supple `["opportunityAttackZones"]`,
    Ringed `[]`. The spelling is provisional until M1-22.
15. Validation prices: Supple 20, Sure-Footed 15, Ringed 10. A price key naming no armour verb is refused.
16. Unarmoured and natural are not records: unarmoured is an empty armour slot, natural a monster input (17b seam,
    M1-22 data).
17. No M2 armour stubs: rule 1 runs over the shipped (M1) families.
18. AR 17.1 ownership: checks `content.AR171.OneVerb`, `.VerbWave`, `.VerbPrice`, `.VerbName` and `.SrdAdapted`, and
    `.PropName` (rule 13's `prop.*` half, added in the final review); rule 10's AC half is a refusal (no record kind has
    an AC key); rule 13's `prop.*` and `averb.*` halves are built for all their M1 sources; the rest are
    named deferrals ([table](#ar-171-on-the-m1-data)).
19. SRD sources follow 16a: `SRD 5.2.1, Armor table (p. 92): <SRD row name>`, with an adapted record's reason after
    `; adapted: `. The shield is `srd` but not `adapted`.
20. The fixtures point at content: `ItemFixtures.Shield` = `item.shield.shield`, `ItemFixtures.ChainMail` =
    `item.armour.chain_mail`; their `Gear` rows are deleted.
21. Next step after merge: M1-17b (AC query and Pry).

Still-open owner questions (asked at the start of their PR, not now):
- **Q4 (17f):** is Forestroke inside the AR-40 roll-mode cap? Recommended: outside. Answered 2026-12-18 (M1-17f-1
  notes; delegated to the recommended answer): outside the cap and outside the charged exclusion; `ForestrokeOf` and its
  spend do not change, and the four Forestroke pins are M1-17f-2's.
- **Q6 (17d-2):** where does the shield bash sit in the OA weapon order? Recommended: after the improvised blow and before
  the unarmed strike. Answered 2026-12-18 (M1-17d-1 notes): option (b), the bash after the haft and before the
  improvised blow; this replaces the earlier recommendation (after the improvised blow). Built in M1-17d-2.

Rulings made while building (each in the plan's ledger):
- Display names are Title Case ("Hide Armour"): NP N3 governs the case; NP-13 settled the "armour" form.
- Chain mail's `srdSource` uses the ASCII "-1", not U+2212: the loader requires ASCII rules strings (SV 4.6).
- `defaultMonsterProfile` is refused on every family, an explicit `null` included (Task 3 review).
- `ShieldKind` has one member, so its canonical-bytes test shows the field is written by an undefined value throwing
  in `CanonicalWriter.Enum`.
- The averb kind sits before the families kind, so `ArmourVerbRecordTests`' kind-order test is re-pinned with a
  comment (Task 2).

The 23 test files that held the two fixture ids before 17a, each built on repository content and passing unedited
except the named re-pins (Review Focus 1): `CapacityTests`, `CommandLogTests`, `DeathDropTests`, `DualWieldTests`,
`HandSwapTests`, `InventoryReplayTests`, `ItemContentTests`, `ItemLocationTests`, `ItemModelTests`,
`ItemPersistenceTests`, `MonsterAttackTests`, `OffHandAttackTests`, `OpportunityWeaponTests`, `PartyViewTests`,
`PickUpTests`, `RetrieveTests`, `WeaponAttackTests`, `WeaponPreviewTests`, `WeaponQueryTests`,
`WeaponResolutionTests`, `WeaponSetRulesTests`, `WeaponSetVerdictTests` and `WeaponTargetingTests`.
`ArmourContentTests` (new in 17a) is the 24th.

FYIs (no answer needed):
- The armour verbs, the armour tuning and the five records are inert until 17b, the first reader.
- The property records and notables land in 17d, each inert until the PR named in the live map (call 2).
- Answer 34's 17d grows to the armour property records. Fitted and Muffled go live in 17d, one PR after 17c builds
  Strained and Clatter. 17c's plan settles this: either 17c ships those two records, or their exemptions wait for 17d
  (the live map in [m1-vertical-slice.md](m1-vertical-slice.md#m1-17-armour-ac-and-shields)).
- Three effect kinds join the closed list (call 13); W 20.1 is amended.
- There is no stored `training` key, and `shield{}` is split between item and family; both are told plainly (calls 6
  and 7) and noted on AR 16.1 and ITEMS 12.3.
- Box 2 ("AR 17.1 content rules pass on M1 data") cannot tick in 17a. Rule 11 and rule 14's property half are owned by
  17d (17d-1 since the split), and box 2 ticks in 17g.

Behaviour changes: none. `git diff` against the base is empty for `src/Core/Stats`, `Abilities`, `Engine`, `Combat`,
`State`, `Persistence`, `Conditions` and `Queries`; outside the loaders, `RulesContext.Armour` and the AR171 checks,
nothing reads `ArmourVerbDefinition`, `ArmourTuning`, `ArmourItem` or `ShieldItem`.

Versions and evidence:
- Rules version 22 (Task 1; the history line names the records, the sub-records and the three effect kinds). Save
  version 20, unchanged; `GenVersion` 1.
- `FamilyDefinition`'s canonical record has 15 fields (`armour`, `shield`), `ItemDefinition`'s 14 (`armour`,
  `shield`); every existing family's and item's bytes changed once, deliberately. Content hashes are regenerated;
  `stream-handles` leaves `StreamHandles.g.cs` unchanged. `content/README.md` is not in the manifest.
- Six checks, each in `StaticChecks.All` and `content/registry/checks.json`: `content.AR171.OneVerb`,
  `content.AR171.VerbWave`, `content.AR171.VerbPrice`, `content.AR171.VerbName`, `content.AR171.PropName` and
  `content.AR171.SrdAdapted`.
- Pins (passing at HEAD, each with its positive control named): `VerbRecordTests.A_weapon_verb_refuses_oncePer_fight`;
  `ArmourContentTests.Worn_mail_and_a_held_shield_give_eighteen_at_level_one` (17a's
  `..._leave_armourClass_at_ten_plus_Dexterity`, asserting 12; renamed and re-pinned 12 → 18 in M1-17b);
  `AR171CheckTests` (`Rule_1_the_allowlisted_pair_passes_in_either_order`, `Rule_2_counts_core_conditions_as_loaded`,
  `Rule_10_no_armour_record_can_write_AC`); the weapon and potion rows of
  `FamilyRecordTests.Armour_and_shield_family_refusals`. `DerivedNumberTests.Armour_class_unarmoured_is_ten_plus_dexterity`
  is unedited.
- Re-pins, each with a comment: `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_three` (renamed to
  `..._twenty_two` in 17a, and to `..._twenty_three` in M1-17b);
  `ArmourVerbRecordTests`' kind order (Task 2); `WeaponContentTests` (~:198, the W 17 count filtered to weapon and focus
  families, Task 5); the shield and mail lookups in `ItemContentTests.Item_rule_refusals` (Task 4).

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md): M1-17b to M1-17g (the split, the
carry map and the live map in M1-17); M1-19b (class training data, built), M1-19a
(rule 16's class half, built) and M1-19c (the kit's content ids, built); M1-22
(rules 4, 5, 6, 8, 15 and 19, rule 13's affix names, natural armour on monster rows, `defaultMonsterProfile`, AR 12.2–12.3); M1-23 and M1-35
(rule 13's behaviour-profile and awareness-state names); M1-33 (the armour and shield notables in loot, the AR 16.4
suggested recipient); M1-38 (rule 14's trigger rate); M2 (the buckler, Reliquary and the other Out-of-scope items).

### M1-17b notes for owners

M1-17b ([plan](../superpowers/plans/2026-12-16-m1-17b-ac-and-pry.md)) is the second of seven PRs for M1-17, and the
first reader of 17a's records. Armour class is now a query: `armourClass` stays the visible AC, and its base is worn or
natural armour by the wearer's band (else `unarmouredBase`), plus Dexterity by the category's mode, plus the active-set
shield when the unit is trained (`Armour.PartsOf`, `Armour.VisibleAC`); `Armour.AC(unit, attack)` drops the shield part
when the attack has Pry. Two rules seams ship: armour and shield training (`WithArmourTraining`, default
`(heavy, true)` for every unit) with `Armour.CanWear` and `CommandError.Untrained`, and monster and natural armour
(`WithMonsterArmour`). A shield entering a weapon set needs shield training (OD-9). Pry (the flail) drops the target's
shield part, computed once per plan from its verb; Skewer's second unit reads the same helper. Pry has a preview line
and a `VerbFired`, and M1-16 box 3 gains its shield-half rows. One rules bump (22 → 23), no save bump.

Owner answers of 2026-12-16: 34–36 bind as listed in the M1-17a notes above.
34. M1-17 ships as seven PRs, records first; 17b is the AC query and Pry, with no Interpose, Raise, Fortified, Strained,
    Stiff or bash work.
35. Every M1 armour and shield property and notable ships as a record within M1-17; 17b makes none live, and the armour
    verbs stay inert.
36. Interpose, or any reaction AC bonus, stops Floorer; built in 17e. 17b does not touch the reaction window.

Lead's calls (one line each; the plan has the detail):
1. AC shape: `armourClass` stays visible AC (base = value + Dex term + shield part, traits and conditions folded on
   top); `AC = VisibleAC − (Pry ? ShieldPart : 0)`; the reaction term stays in the window.
2. Critic B1: one internal `NumberBaseArgs.ArmourParts` that reads no derived number; Dexterity is still read through
   `a.Number`, so the cycle guard holds.
3. Naming: the static class is `Armour` (`Dungeon.Core.Items`), the args member `ArmourParts`; the literal
   `"armourClass"` lives only in `Armour.cs` (`Armour.NumberId`).
4. The medium Dexterity cap applies to folded Dexterity, conditions included; a negative applies under medium; heavy is
   0 either way.
5. The training seam defaults to `(heavy, true)` for every unit, party and enemy; it is separate from `UntrainedUnits`
   (weapons); a unit with a monster armour entry is never asked.
6. An untrained shield gives 0 AC but still fills the off hand, so it still blocks the versatile die and light + light.
7. Untrained worn armour still gives its value (AR 6.1 has no training term; 17c turns its verb off), unlike the
   shield, whose AC is trained-only.
8. `CanWear(rules, s, unit, item)` has no slot parameter until M2; it reuses `Untrained`; a non-armour, non-shield item
   is always `None`.
9. OD-9: the gate sits in `PartyView.CheckSet` (MoveItem and Retrieve, both sets), shields only, entering items only;
   `Untrained` comes before `WrongHand` and `HandBlocked`; no gate on `SwapHands` or `SwapWeaponSets` (OD-10, M2).
10. The monster seam is keyed by unit, never faction: worn and shield items plus a natural offset (−3..+2), no `metal`;
    an entry decides alone; without one the inventory is read for any faction.
11. Pry's source: `Plan` computes `AcAttack.Of(frame.Verb)` once, after the Cleave null, passes it to every `OptionOf`
    (and `ChoiceValue` passes it too), and stores `Ac` and `Pried` on the plan; the decline never recomputes it.
12. Pry's line (`verb.pry`): only when `Pried > 0`; chance 1, no parts; its setup is the unpried one, so its target is
    the visible AC; it sits after Aim's or Lunge's and before Parry's; the hint stays `none`. Amended in M1-17e (OQ1
    (a)): Pry also shows and fires against an Interposer it skips.
13. Pry raises `VerbFired(verb.pry, Applied)` on the target when `Pried > 0`, on a hit and on a miss, through
    `Resolution.Qualified`. Amended in M1-17e (OQ1 (a)): Pry also shows and fires against an Interposer it skips.
14. Skewer's second unit reads `WeaponAttack.SecondAc` (from `plan.Ac`) in both the preview and the resolution; Pry
    there is unreachable in M1 (one verb per weapon, and the flail is the only M1 Pry family).
15. The reaction window is not touched: Pry does not skip Parry; Pry against Interpose is 17e. Built in M1-17e (Pry
    skips Interpose).
16. No `Replan` hardening: a shield cannot move during a suspension in M1 (a risk named for 17e and 17f). Built in
    M1-17e: `Replan` checks the frame's target and bonus; a gone bash shield throws in `FrameOf`; 17f rules on Raise.
    Ruled in M1-17f-1 (lead's call 15): no code change, since Raise cannot change during a suspension.
17. A source-scan guard: only `src/Core/Items/Armour.cs` names the quoted literal `"armourClass"`
    (`ArchitectureTests.Only_Armour_names_the_armourClass_literal`).
18. Plated's `traits` term is pinned with a `trait`-kind fixture, not built (Plated is M2).
19. AR 6.4 is not built: bands change only at levels 5 and 9, which M1 never reaches (carried to M2-04, M1-37, M1-22
    and M1-25).
20. No `WornCategory` query: nothing in 17b reads it; 17c's Stiff reads the armour slot itself.
21. Next step after merge: M1-17c (requirements).

Rulings made while building (each in the plan's ledger):
- An all-null monster entry is accepted and reads as unarmoured with no shield: 10 + Dex, `ShieldPart` 0 (Task 2's
  carry, pinned in `MonsterArmourTests.The_seam_wins_over_the_inventory`).
- The Pry replay (`ReactionReplayTests.An_ask_me_Parry_on_a_Pry_strike_replays_identically`) arms the foe through a
  `MonsterAttackProfile` carrying the flail, not a flail in its hands: `Snapshot.Load` refuses a weapon-set place held
  by a non-party unit, so a held flail plays live but cannot be saved. The hero holds a longsword and the trained
  shield, Parry on ask me; the strike suspends on the pried target (visible AC − 2), and the tail replayed from the
  saved frame holds exactly one Pry `VerbFired`. It covers a monster-profile Pry strike; a party-held flail runs the
  same `Plan` code.
- The three new box-3 seeds, 9 (Parry `always`), 40 (`ifItChangesOutcome`) and 72 (no Parry), all reach Pry's line as
  planned, so no seed search was needed. The odds gate counts 4 cases with Pry and 2 with Pry and Parry (seeds 1, 9,
  40 and 72). F's new set-A shield draw can shift the existing `VerbRows` odds; that was not measured, because the gate's
  oracle is preview equals resolution, not fixed odds, and every existing row still passes it.
- Stale comments naming only Aim and Lunge now name Pry too (`Resolution.Struck`, the `VerbPreview` doc).

FYIs (no answer needed):
- (a) Every unit is trained in heavy armour and shields until M1-19 [M1-19b: a unit with a class has its
  class record's training; a classless unit keeps this default]. An untrained shield gives no AC and cannot be moved
  into a set; untrained worn armour still gives its value (call 7).
- (b) AC now rises for armour and shield holders. One test number moved, 12 → 18.
- (c) Pry on Skewer's second unit is unreachable in M1 (call 14).
- (d) AR 6.4's level-up line and card ladder are carried, because they cannot fire in M1 (call 19).
- (e) Pry now raises a `VerbFired` (call 13). `LandWeapon` keeps one pending `VerbFired` and Pry's takes it first, so a
  later weapon pairing Pry with Push, Topple or Skewer must emit both; carried to M2 (the javelin).
- (f) M1-16 box 3 stays unticked: 17b builds the shield half; 17e adds the Interposer row and ticks it. Built in
  M1-17e (the seven Interposer `VerbRows`; box 3 ticked).

Behaviour changes: a unit wearing armour, or holding a trained shield in its active set, has a higher AC; a flail
attack against a unit with a trained shield in its active set meets 2 less (and shows Pry's line and raises its
`VerbFired`). No other number moves: every existing armoured or shielded unit is an attacker or is never attacked, and
every tuned defender is delta-tuned against the number itself.

Test numbers that moved (the complete list):
- `ArmourContentTests.Worn_mail_and_a_held_shield_give_eighteen_at_level_one` (17a's
  `..._leave_armourClass_at_ten_plus_Dexterity`): the geared assert 12 → 18 (heavy 16 at band 0, Dex ignored, trained
  shield in set A +2); the bare assert stays 12. Renamed, with its cause comment.
- `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_three` (was `..._twenty_two`): 22 → 23, renamed.
- Comment only: `VerbRecordTests` (Pry's line has no hint; its setup is the visible-AC setup).
- Widened for the new event, no value moved: `WeaponPreviewTests.Preview_equals_resolution`'s qualifier loop gains
  `verb.pry` (line iff `VerbFired`), its two miss-branch filters admit `verb.pry`, and `Weapon_preview_odds_are_exact`
  gains the Pry counters (`withPry >= 3`, `withPryAndParry >= 2`).
- Unedited and passing: `DerivedNumberTests.Armour_class_unarmoured_is_ten_plus_dexterity`, `EffectsKindTests`' AC
  rows, every delta-tuned AC fixture, every attacker-side shield, every inventory-only mail or shield, the Skewer
  oracles, golden digests.

Versions and evidence:
- Rules version 23 (Task 3; the history line names the AC query, Pry and the shield-training gate). Save version 20,
  unchanged; `GenVersion` 1. No content file changed: `content-hashes` and `stream-handles` leave
  `ContentHashes.g.cs` and `StreamHandles.g.cs` unchanged.
- New tests: `ArmourTrainingTests`, `MonsterArmourTests`, `ArmourQueryTests`, `PryTests`, `PryLineTests`; rows in
  `PartyViewTests`, `RetrieveTests`, `SwapWeaponSetsTests`, `HandSwapTests`, `SkewerTests`, `ArchitectureTests`,
  `WeaponPreviewTests` (seeds 9, 40 and 72) and `ReactionReplayTests`. Pins passing at HEAD carry a comment naming
  their positive control.

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) as "Carried from M1-17b": M1-17c
(Strained, Weighty, Stiff, Clatter; `CanWear`'s `Untrained` half is built); M1-17e (the Interposer row, which ticks
M1-16 box 3); M1-18 (`ItemEquipped` calls `CanWear`; `Untrained` against `RestOnly`); M1-19 (starting training replaces
the seam default; kit issue asserts `CanWear` [built in M1-19c]; the owner is asked for a class's starting `armourTraining` [answered by
delegation in M1-19a: the class record's `armourTraining` and `shields`; since M1-19b a unit with a class
reads them, and a classless unit keeps the seam default]); M1-22
(monster rows replace both seams for monsters, `metal`, `CountsAsHeavy`, the level-shift rechecks, the `OffHandEmpty`
cross-check, AR 6.4's monster gear line); M1-25 (visible AC, Pry's line, the swap's AC change and `Untrained` greyed in
the client); M1-37 (AR 6.4's card band ladder); M2-03 (`CanWear`'s slot and `LocationOccupied`; the swap gate beside
OD-10) and M2-04 (AR 6.4's level-up line) in [m2-full-run.md](m2-full-run.md).

### M1-17c notes for owners

M1-17c ([plan](../superpowers/plans/2026-12-18-m1-17c-requirements.md)) is the third of seven PRs for M1-17, and the
first reader of the tuning's requirement keys. Armour now has costs, all derived and never stored. A unit is Strained
(`Armour.IsStrained`) when its Strength, gear counted and conditions not, is below the threshold of its worn armour or
its active set's shield (`Armour.Threshold`; `IsStrainedBy`, `StrengthWarning` and `StrainNeed` go with it). Worn heavy
armour costs 1 speed (Weighty), and a Strained unit loses 2 more, once; both sit in the `speed` base (`Armour.LoadOf`).
Worn heavy armour costs 5 Stealth, so the Stealth check and passive Stealth both pay (Clatter, on the `stealth` base;
`Armour.CountsAsHeavy` is built for worn heavy armour). Worn medium or heavy armour gives disadvantage on Acrobatics
checks (Stiff, `Armour.IsStiff`) at both skill-check chokepoints. The armour-verb gate is built (`Armour.VerbStatus`,
`VerbOf`, `VerbOn`, `RulesContext.FindArmourVerb`): a verb is off when there is none, its wave is later, or the wearer
is a minion, untrained or Strained by that armour. Nothing reads the gate yet. One rules bump (23 → 24), no save bump.

Owner answers of 2026-12-18: the owner delegated every 17c question to the recommended answer and accepted the plan by
default. Answers 34–36 bind as listed in the M1-17a notes above.
- Q1. The `StrengthThreshold` label ("Too heavy to wield well", shared by weapons and armour) stays as it is in 17c.
  M1-25, which first shows armour Strain, rewords it to "Too heavy to use well" and adds the verdict string "Strained:
  needs Str +{n}". 17c's content hashes are unchanged.

Lead's calls (one line each; the plan has the detail):
1. Weighty and Strained live in the `speed` base, not in gear effects: penalties, then one halving, then `zero`, then
   the floor 0. No new floor; the M1 worst case is 6 − 1 − 2 = 3.
2. Strength for Strain is `NumberExcludingConditions`: ability-kind and item-kind Strength count, condition Strength
   does not (parity with weapons and pack capacity).
3. 17c builds the worn-heavy half of `CountsAsHeavy`, because Clatter needs a reader now; the `armoured` trait half is
   M1-22 and Plated M2. Weighty reads worn heavy directly, never `CountsAsHeavy`.
4. The monster seam is read as `PartsOf` reads it: `Worn` counts toward Weighty, Stiff, Clatter and Strain, `Shield`
   toward Strain; natural armour and an all-null entry are never Weighty, Stiff, Clatter or Strained.
5. An untrained active-set shield still strains: weight does not depend on training (unreachable in M1).
6. Strain is per item for the verb (`IsStrainedBy(worn)`) and per unit for speed (−2 once, from the larger threshold).
7. An armour verb is off on every minion, unconditionally, unlike a weapon verb (`Weapons.InertOnMinion`).
8. Untrained wearers keep Weighty, Stiff, Clatter and AC; only the verb is off.
9. Clatter is one −5 on the `stealth` skill base, so the Hide check, its preview, Search against a Hidden wearer and,
   later, Steal and M1-35's party minimum all pay; no preview work was needed.
10. Stiff is ORed into `extraDisadvantage` at `Contests.PrepareSkill` and `Resolution.SkillSetup`, before the one D-15
    fold; outside the AR-40 cap; its only live M1 reader is Escape by Acrobatics.
11. `StrengthThreshold` is reused as is (owner answer Q1); core exposes `StrainNeed` for M1-25.
12. `StrainNeed` returns the threshold, not the gap: Str −1 in chain mail gives 1; with two unmet items, the larger.
13. The verb gate is a query with no live consumer; Supple and Ringed carry inertness pins with positive controls, and
    the outcome-change tests ride 17f and 17g.
14. Off-reason precedence is NoVerb, LaterWave, Minion, Untrained, Strained (display only); a seam entry is never asked
    about training; no `IsMonster` gate.
15. `RulesContext.FindArmourVerb` is added now; an `ArmourVerbs` enumerable is not (nothing reads one).
16. Fitted and Muffled keep the live-map order: both ship and go live in 17d, at `Armour.Threshold` and
    `Armour.ClatterOf`.
17. A weapon-set swap changes speed live through `Turns.MovementLeft`; a Dash grant already paid stays fixed
    (unreachable in M1: no heavy shield).
18. The `MovementLeft` quirk is accepted: it returns 0 whenever speed is 0, even with a Dash grant; armour alone cannot
    reach 0.
19. The reaction-cap suppression row of AR 17.2 Requirements is an M2 deferral beside `LocationOccupied` (FYI (e)).
20. `ActiveShieldOf` reads `Hand.Off` only, as `PartsOf` does; no ruling covers a shield in `Hand.Main`.
21. 17e's Interpose is the class or stance Interpose; a shield-granted Interpose is Later and will read
    `IsStrainedBy(shield)` (not carried to 17e). Corrected in M1-17e: no M1 class or stance has Interpose; the M1
    Interposer is the soldier's role Interpose.
22. Strain never turns off a weapon verb and never adds attack disadvantage; `VisibleAC` is unchanged when Strained
    (pinned).
23. Next step after merge: M1-17d (shield bash and properties).

Rulings made while building (each in the plan's ledger):
- Task 1's mover audit grep misses `WeaponFixtures.Step` movers (`PryTests.A_flail_opportunity_attack_is_pried`); the
  full-suite run, not the grep, proved that no existing number moved.
- Both content overlays were accepted by `RulesContext.Create`: the heavy shield (`family.shield` at `strengthClass:
  heavy`) and the LaterWave row (Supple at wave M2, its hook dropped). No row was dropped, and nothing is untested.
- Two outcome-change tests pin their seeds so drift fails loudly: Clatter in
  `HideSearchTests.The_same_natural_hides_unarmoured_and_fails_in_chain_mail` (seed 9, natural 16: 16 hides
  unarmoured, 11 fails in chain mail), and Stiff in `ArmourCostsTests.Stiff_changes_an_escape_outcome` (seed 3: the
  unarmoured escape succeeds, the chain-shirt escape does not).
- `Armour.VerbOn` refuses a null id (`ArgumentNullException`): with no verb on, a null id would otherwise read as on.
- Doc fixes: `ActiveShieldOf`'s reader list names only AC and Strain (Weighty, Stiff, Clatter and the verb gate read
  only `WornOf`), and `LoadOf`'s doc names `Threshold`'s throw for an armour or shield item whose family is missing.

FYIs (no answer needed):
- (a) The Vanguard (Str +3, chain mail kit) moves 5, not 6: Weighty, the SRD Strength-speed adaptation (AR 15.1). Dash
  grants 5, and standing costs 2 (`StandCost` is half speed, rounded down).
- (b) The Vanguard Hides at −5 in chain mail, and a Hidden Vanguard's passive Stealth is 5 lower against Search
  (Clatter).
- (c) Stiff barely binds in M1: Escape by Acrobatics is its only reader. Slip-past, Planks and Squeezes are M2.
- (d) Strained and the verb switch-off have nothing live to act on in M1 play: no M1 hero can strain, armour changes
  are rest-gated (`Inventory.ArmourChangeAllowed`), the M1 minion has natural armour, and every armour verb is inert
  until 17f or 17g. They are built and tested as rules seams. [Since M1-18c armour can change, but only after a
  completed rest, and a member can put on armour that strains it.]
- (e) AR 17.2's Requirements row also names "reaction cap suppression by slot order". It is deferred to M2 beside
  `LocationOccupied`: M1 has no reaction-granting armour, shield or trinket property (call 19). Box 1 stays unticked.
- The M1-22 carry is narrowed. M1-17b carried `CountsAsHeavy` to M1-22 (its carries paragraph above). 17c builds its
  worn-heavy half; M1-22 keeps only the `armoured` trait half, and Plated stays M2 (call 3).

Behaviour changes: a unit in worn heavy armour moves 1 less; a unit below its armour's or active shield's Strength
threshold moves 2 less (once); a unit in worn heavy armour has 5 less Stealth, checks and passive; a unit in worn
medium or heavy armour rolls Acrobatics checks with disadvantage. Bad records widen the throw surface: a non-armour or
unknown record in the armour slot, or an unknown record in the active off hand, now throws on speed reads (and the
armour slot on Stealth reads and on Acrobatics checks, the only skill Stiff reads), as it already did on AC; no
existing test reaches one.

Test numbers that moved: none. No existing test number moved. Every armoured fixture unit has Strength 0, so each
chain-mail wearer is now Strained at speed 3 with Clatter and Stiff, and no existing test reads those values on them
(the full suite proved it before the bump).
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_four` (was `..._twenty_three`): 23 → 24.
- Extended, not moved: `MonsterArmourTests.The_AR_12_3_rows` gains Strength and speed columns (claw brute 6, soldier
  6, pike 5 at Str 2, swarmer 6, whelp 6, sling 6) and a "pike, Str 0" row (AC 16, speed 3); its `Foe` helper takes a
  Strength argument at every call site.
- Comment only: the `ItemFixtures.SceneItems` doc (the ally is Strained at speed 3), `ArmourVerbRecordTests`' doc.
- Unedited and passing: `EffectsKindTests.The_core_registries_hold_the_core_rows` (`speed` 6 under
  `RulesContext.Empty`), `PryTests`, `EscapeReleaseTests`, every speed and Stealth test.

Versions and evidence:
- Rules version 24 (the history line names Weighty, Strained, Clatter, Stiff and the verb gate). Save version 20,
  unchanged; `GenVersion` 1. No content file changed: `content-hashes` and `stream-handles` leave
  `ContentHashes.g.cs` and `StreamHandles.g.cs` unchanged.
- New tests: `ArmourStrainTests`, `ArmourCostsTests`, `ArmourVerbTests`; rows in `HideSearchTests` (Clatter on the
  Hide preview and check, the outcome change, Search against a chain-mail wearer), `MonsterArmourTests` (the speed
  column) and `ArchitectureTests` (`Only_Armour_reads_an_armour_verb_off_an_item`: only `Armour.cs`, `ItemsKind.cs`
  and `AR171Checks.cs` read `.Armour.Verb`). Pins passing at HEAD carry a comment naming their positive control. The
  LaterWave row runs (its overlay loads), so it is tested.

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) as "Carried from M1-17c":
M1-17d-1 (Fitted at `Armour.Threshold`, Muffled at `Armour.ClatterOf`, the `VerbOn` contract); M1-17d-2 (the bash
gate reads `IsStrainedBy(shield)`; an untrained shield's bash); M1-17f (Supple and Sure-Footed
read `VerbOf`; `Supple_is_inert_until_M1_17f` flips; Sure-Footed built in M1-17f-1, Supple is M1-17f-2's); M1-17g (Ringed reads `VerbOf`; `Ringed_is_inert_until_M1_17g`
flips); M1-18 (`ItemEquipped` shows `StrengthWarning`); M1-19c (the Vanguard's speed 5 at hero creation and in the
kit, built); M1-22 (the `armoured` trait half of `CountsAsHeavy`, authored speed before Weighty and Strained, rules 4, 8 and
19 over the runtime queries, real ranks for the minion gate); M1-23 (AI move planning reads `speed`, never a literal
6); M1-25 (the Strained icon from `StrainNeed`, the reworded label and verdict, greying from `VerbStatus`); M1-35 (the
party-worst passive Stealth carries Clatter); M1-38 (the "Strained frequency: Rare" report); M2-03 (the reaction-cap
suppression beside `LocationOccupied`, Plated, Hushed), M2-10 (Steal carries Clatter), M2-12 (slip-past, Planks and
Squeezes read Stiff) and M2-13 (Stiff's named fallback) in [m2-full-run.md](m2-full-run.md).

### M1-17d-1 notes for owners

M1-17d-1 ([plan](../superpowers/plans/2026-12-18-m1-17d-1-gear-properties.md)) is the first of two PRs for M1-17d and
the fourth of eight for M1-17. Armour and shields now carry properties. The property record gains four gear tables
(`armourMinor`, `armourMajor`, `averb`, `shieldMinor`) with `hook`, `negates`, a fight-start `window`, a `resist`
descriptor, the `resistance` effect kind and the SRD fields; the 18 M1 armour and shield records load, and Quickdraw
is eligible on shields (AR-50). The item loader lets an armour or shield item take a base and properties by table and
eligibility, and a signature carries one authored line outside its budget; the 11 AR 14.6 notables load, Hound-Collar
Mail among them. AR 17.1 rule 11 is a check (`content.AR171.OneTable`), rule 14's hook half a load refusal, AR 8.1
rule 8 widens `content.W211.PropertyCopy`, W 21.1 rule 11 walks shields, and SRD flags are checked on properties.
Fitted, Muffled and the six element-proof records are live, and so are Quickdraw on a shield and the Spiked Boss set
conflict; every other record is pinned inert, naming its PR. `CREDITS.md` names the magic-item mechanisms (AR-45).
One rules bump (24 → 25), no save bump. The shield bash is M1-17d-2.

Owner answers of 2026-12-18: the owner delegated every 17d question to the recommended answer. Each answer below is
that delegated answer, stated plainly. Answers 34–36 bind as listed in the M1-17a notes, with 34's count amended by
QS.
- QS. May 17d ship as two PRs? Yes. M1-17d ships as 17d-1 (records and the live armour properties, rules 25) and
  17d-2 (the shield bash, rules 26). This amends answer 34's count of seven PRs to eight.
- Q6 (needed by 17d-2; recorded now). Where does the bash sit in the OA pick? Option (b): main hand, off-hand weapon,
  the haft (distance 1), the shield bash (distance 1, shield-trained), the improvised blow, then the unarmed strike. W
  8 binds the order to owner answer 9 (W:1034-1037). 17d-1 changes no OA pick.
- Q-W. Forewarned's window. Option (a): `window: "fightStart"`, and `AlwaysOn` is no `charge` tag and no window.
  Tumbler's Leathers and Ironwood Vest stay as authored. AR 8.1 rule 6 lists Forewarned among the unlimited passives
  for the AR-40 priority; W 18.1 ties the copy-rule exemption to limited abilities; the window makes Forewarned limited
  for the copy rule only. Options (b), narrowing AR 8.1 rule 8, and (c), re-authoring the two notables, were not taken.
- Q3 is a lead's call, not a question. The element-proof display names are provisional and use the closed compound
  spelling of the approved example: Fireproof, Coldproof, Acidproof, Lightningproof, Radiantproof, Necroticproof. They
  are flagged for the damage-type theming pass (naming pass :609, :1247, :1342); `name_list.json` is not edited.

Lead's calls (one line each; the plan has the detail):
1. Table names: `PropertyTable` appends `ArmourMinor`, `ArmourMajor`, `Averb`, `ShieldMinor` (JSON `armourMinor`,
   `armourMajor`, `averb`, `shieldMinor`); gear eligibility is data on `eligible`.
2. `hook` is required on a build-wave gear record and refused on the weapon tables; the six proof records share
   `hook.prop.proof`.
3. Six `prop.proof_<element>` records, the `resistance` effect kind appended last (W 20.1 amended) and a `resist
   {damageType}` descriptor for the six AR 14.3 elements; live through worn armour only, never a shield.
4. AR 17.1 rule 11: both always on, equal non-empty kind sets, the same signature verb or none, equal descriptor
   payloads, intersecting eligible categories; the id-in-two-tables half holds by construction.
5. The signature line: `"signature": true` with one value-1 `properties.authored` outside `Budget(rarity)`;
   `oncePerRun`, the echo check and the cache placement are M1-33.
6. Fitted and Muffled never share an item: a symmetric load refusal (`notWith`), not a static check.
7. Adamant's "not plate" is carried to M2 (no plate family); Hailguard's `tower` is Later.
8. AR 8.1 rule 8 widens `content.W211.PropertyCopy` (same id), reading each item's verb through `Armour.DeclaredVerb`.
9. Quickdraw's widening is data, `"eligible": {"shields": true}`; `shields` refuses the weapon keys beside it.
10. Descriptors wait for their live PR: the policy and `nonMinion` filter, `grants` for Raise and Shadowed, Double
    Ring's pool, Raise's charged-AC kind. Declared pools are inert with no spender. Built in M1-17f-1: the `grants` for
    Raise and Shadowed (`ItemPools.GearGrants`), and Raise's kind as `chargedAc`, legal only on a `shieldMinor` record.
11. Muffled silences the unit's Clatter, not the armour's: when M1-22's `armoured` trait joins `CountsAsHeavyOf`,
    Muffled still wins.
12. Properties keep working when the verb is off; only signatures go off with it (W 10.2; AR 7.1). AR:965 explains the
    Reliquary's focus exception, not a gate on a plain shield's properties.
13. SRD flags on properties are a check, not a refusal (`content.W211.SrdSource`, `content.AR171.SrdAdapted`).
14. No `Armour.SignatureOn` and no averb-table architecture test in 17d-1: nothing reads a signature yet (17f). Built
    in M1-17f-1: `Armour.SignatureOn` and `ArchitectureTests.Only_SignatureOn_reads_an_averb_signature`; Low Stance
    is its first reader.
15. Spiked Boss, Heavy Push and Driving on a shield ship here and go live in 17d-2; each is pinned inert naming
    M1-17d-2. Quickdraw on a shield and the Spiked Boss set conflict are live here.
16. The conflict label says "item": "Quickdraw is off while this set holds a type-changing item".
17. Forewarned's window is `window: "fightStart"` (Q-W); 17f reads it for `forewarnedOpen`.
18. No save bump: 17d-1 adds no state; `GenVersion`, `GenContent` and the stream handles do not move.
19. Next step after merge: M1-17d-2 (the shield bash).

Rulings made while building (each in the plan's ledger):
- `PropertyRecordTests.A_weapon_table_record_is_always_on_exactly_without_charge` (Task 1) sweeps the weapon tables
  only and asserts their 34 records: Forewarned's window is on a gear record (Task 2).
- The `FamilyRecordTests` fixture gains `family.hide` as its last family, because Unbowed's `notFamilies` names it; no
  path index moved.
- `Armour.Threshold` returns null for a Fitted item before the missing-family throw; a loaded item never reaches that
  throw, so only a hand-built record reads no threshold instead of throwing.
- `Armour.IsProofAgainst` returns false for a unit not in the state (its siblings throw); `Ladder.StepFor`'s immunity
  read throws first, so no caller reaches it.
- `shields` and `signature` are checked by presence, so `false` is refused where the key may not sit.
- Seeds found by search and asserted: Muffled Hauberk hides on seed 9 (natural 16, as 17c recorded), and Low Stance's
  inert shove is seed 3.
- The SRD pages were read off the SRD 5.2.1 PDF: Mithral Armor p. 231 (Fitted), Adamantine Armor p. 209 (Adamant).
- The second whole-type-change refusal says "item", not "weapon" (a shield can hold a type change):
  `"<id>" is a second whole-item type change; "<first>" already sets this item's damage type (W 18.2 Converted).`

FYIs (what changes for players):
- Fitted lifts strain. A Fitted heavy armour has no Strength threshold: its wearer is not Strained by it (no speed −2,
  its verb stays on). Weighty, Clatter and Stiff stay. No M1 notable carries Fitted.
- A Muffled Hauberk hides without Clatter. Its wearer's Hide check and passive Stealth carry no −5; it still counts as
  heavy, is Weighty and Stiff.
- An element-proof item halves its element, in the preview and in resolution, through the M1-09 ladder (two
  resistances count once; a weakness cancels it; immunity wins). No M1 notable carries one, and no M1 source deals
  elemental damage yet.
- A Quickdraw shield swaps free, once per fight, like a Quickdraw weapon in the destination set (the main hand pays
  first). No M1 notable shield carries Quickdraw.
- Vowkeeper beside Hailstruck Shield is a `QuickdrawTypeConflict`: Spiked Boss is a `type` property, so the swap into
  that set costs the bonus action and spends nothing.
- Every notable's other properties are inert until 17d-2, 17f or 17g: Spiked Boss's piercing bash and Wicket Shield's
  Heavy Push (17d-2); Forewarned, Ghost Step, Low Stance, Raise, Hailguard and Shadowed (17f); Unbowed, Adamant and
  Double Ring (17g). Each has a pin naming its PR.
- The SRD adaptations of Fitted and Adamant (Adamant on hide and as a per-rest charge, against the SRD's "medium or
  heavy except hide", AR:1531-1536) are recorded as `adapted`; the owner may overrule.

Behaviour changes: a Fitted heavy-armour wearer is never Strained by that armour (speed 5, not 3, at Str 0 in chain
mail; its verb stays on); a Muffled wearer pays no Clatter (the Hide check and passive Stealth); a wearer of worn
element-proof armour takes half from that element (preview and resolution); a set whose off hand holds a Quickdraw
shield swaps free once per fight; Vowkeeper beside Hailstruck Shield reports `QuickdrawTypeConflict`. No existing
seeded outcome moved: no existing state wears a notable. The throw surface widens to typed damage: `Ladder.StepFor`
reads `Armour.WornOf`, so a non-armour record in an armour slot throws on every typed damage read and preview, as it
already did on AC and speed; no existing test reaches one.

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_five` (was `..._twenty_four`): 24 → 25.
- Counts: `PropertyRecordTests.Every_M1_property_loads` 34 → 52, its `Ids` list +18, its value-1 `Assert.All` exempts
  `prop.muffled` and the six `prop.proof_*` beside `prop.thunderous`, and a new count gives 8 value-2 records;
  `PropertyRecordTests.The_charge_records_declare_their_pools` holders gain Adamant, Hailguard, Raise, Shadowed and
  Unbowed; `ArmourContentTests.Every_armour_and_shield_item_is_bulky_and_not_beltable` 5 → 16;
  `AR171CheckTests.Every_AR_17_1_rule_is_a_refusal_a_check_or_a_named_deferral` 6 → 7 AR171 ids, 11 off the deferred
  list, row 11 re-pinned to `content.AR171.OneTable`.
- Re-pinned: `AR171CheckTests.Rule_1_two_families_sharing_a_verb_fail_unless_allowlisted` gains a third edit (Tumbler's
  Leathers' Ghost Step follows the verb to Low Stance);
  `PropertyRecordTests.A_weapon_table_record_is_always_on_exactly_without_charge` reads the weapon tables only (34
  records; ruling above).
- Filtered, not moved: `NotableTests.There_are_twelve_notables` and `.No_notable_holds_a_property_carried_out_of_M1`
  and `WeaponContentTests` filter `Category == Weapon` and keep 12;
  `ArmourContentTests.Each_family_has_one_mundane_item_whose_block_equals_the_familys` filters `Base is null`.
- Extended: `PropertyRecordTests.Every_field_changes_the_canonical_bytes`;
  `WeaponRecordTests.Properties_and_base_change_the_canonical_bytes`; `AR171CheckTests.CheckIds`; `CreditsTests` +1.
- Doc comment only: `ArchitectureTests.Only_Armour_reads_an_armour_verb_off_an_item` (it records
  `Armour.DeclaredVerb`; the asserts are unedited).
- Reworded: `NamingChecksTests.Quickdraw_type_conflict_has_a_greyed_row_and_string` ("type-changing item");
  `ItemPropertiesTests.A_second_whole_type_change_is_refused` ("second whole-item type change").
- Comment only: `ItemPropertiesTests.The_repository_potion_is_common_without_a_base_and_loads`; the
  `PropertyRecordTests` class doc (52 records).
- Fixture only: `FamilyRecordTests` (ruling above).
- Unchanged and still green: `ItemPropertiesTests.Properties_on_a_non_weapon_are_refused`,
  `ArmourVerbTests.Supple_is_inert_until_M1_17f` and `Ringed_is_inert_until_M1_17g`, every `OpportunityWeaponTests`
  row.

Versions and evidence:
- Rules version 25 (the history line names the gear tables, the records, the item loader, the notables, Fitted,
  Muffled and element-proof). Save version 20, unchanged; `GenVersion` 1. `ContentHashes.g.cs` `Manifest` and
  `Display` were regenerated in the tasks that moved content; `GenContent` and `StreamHandles.g.cs` are unchanged (no
  `registry/streams.json` edit).
- New tests: `ArmourPropertyRecordTests`, `GearItemPropertyTests`, `SignatureBudgetTests`, `ArmourNotableTests`,
  `ArmourProofTests`, `ArmourPropertyInertTests`; rows in `PropertyRecordTests` (the gear records and refusals),
  `AR171CheckTests` (rule 11, rule 18 on properties), `W211CheckTests` (rule 10 on armour and shields, rule 11 on a
  shield, rule 16 on properties), `ArmourStrainTests` (Fitted), `ArmourCostsTests` (Muffled), `HideSearchTests` (the
  Muffled Hauberk), `QuickdrawTests` (Quickdraw on a shield, the Spiked Boss conflict), `ContentLoaderTests` (a
  repeated `prop.*` id) and `CreditsTests` (AR-45). Pins passing at HEAD carry a comment naming their positive
  control.

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) as "Carried from M1-17d-1":
M1-17d-2 (the bash; flip `The_bash_properties_are_inert_until_M1_17d_2`; critic B2, S3, S4 and S12 of the 17d
synthesis; `WeaponPreviewTests` `AssertDeclinedVerb` and `The_property_covers_every_kind` read `.Weapon!.Verb`; the
synthesis's lead's calls L14–L17); M1-17f (Forewarned reads `window`; `grants` for Raise and Shadowed; Hailguard's
policy and `nonMinion` filter; Raise's charged-AC kind; Ghost Step and Low Stance through `Armour.VerbOn`, with
`Armour.SignatureOn` and its architecture test; flip the 17f pins; built in M1-17f-1 for the grants, Raise's kind, Low
Stance and `SignatureOn`; Forewarned, Hailguard and Ghost Step are M1-17f-2's); M1-17g (Unbowed, Adamant and their policy; Double
Ring's pool reconciled with Ringed's; flip the 17g pins); M1-22 (rule 5's `negates[]` role check; the `armoured` trait
joins `CountsAsHeavyOf` and Muffled still wins); M1-33 (notable placement, Hound-Collar Mail's cache, `oncePerRun`
and the echo check); M2-03 (Adamant's `notFamilies: ["family.plate"]`, the buckler and reliquary kinds, the M2 gear
rows, the piercing reduction after Spiked Boss; Later: `tower` for Hailguard, Blued).

### M1-17d-2 notes for owners

M1-17d-2 ([plan](../superpowers/plans/2026-12-18-m1-17d-2-shield-bash.md)) is the second of two PRs for M1-17d and
the fifth of eight for M1-17. The shield bash is built. `act.attack` takes `bash` as an input mode (`AttackMode.Bash`
and `AttackKind.Bash`, appended last): the source is the active set's off-hand shield (`Armour.BashShield`), the roll
is Strength plus proficiency by shield training, the damage the shield's 1d4 plus Strength, never Exploit, and a hit
fires the shield's Push, an optional verb; Parry answers the bash as every close attack. The damage type goes through
`Properties.TypeOf`, which now holds the Converted and Spiked Boss rule. Shield training (`Armour.IsShieldTrained`)
gates the proficiency and the Push, shield strain (`Armour.IsStrainedBy`) the Push only, and the preview warns for
both. A hero's opportunity attack is a shield bash after the haft and before the improvised blow (owner answer Q6
(b)). Spiked Boss (Hailstruck Shield bashes piercing), Heavy Push (Wicket Shield pushes 2) and Driving on a shield are
live, each with an outcome-change test, and the 17d-1 inertness pin is deleted. One rules bump (25 → 26), no save bump.

Owner answers (delegated): the owner delegated every 17d question to the recommended answer (2026-12-18); no new
question was asked.
- Q6. Where does the bash sit in the OA pick? Option (b), recorded as already answered in the M1-17d-1 notes and built
  here: main hand, off-hand weapon, the haft (distance 1), the shield bash (distance 1, shield-trained), the improvised
  blow, then the unarmed strike. W 8 binds the order to owner answer 9 (W:1034-1037).
- The string "Not trained with shields" (`UntrainedShield`) is an FYI for the M1-25 reword, not a question (the
  `UntrainedWeapon` precedent).

Lead's calls (one line each; the plan has the detail):
1. The hand: no `HandOf` overload; the bash source hard-codes `Hand.Off`, and the ability's hand stays Main (`RoleOf`
   gives Primary, it pays as `act.attack`, the off-hand flat `min(0, Str)` never applies).
2. Which abilities may bash: a main-hand weapon-attack ability of attack cost (`ability.Cost.Kind == CostKind.Attack`)
   with no monster profile and no declared ability; `Ready`'s attack-cost gate refuses an action- or bonus-cost one
   `InvalidOption` (AR 10.2's "replaces one attack"), so no M1-20 carry is needed. `act.offhand` with Bash is
   `InvalidOption`.
3. Monsters and seam units (departs from the 17d-1 carry, which read as "a seam unit bashes, trained"): `Ready` refuses
   the bash `InvalidOption` for `IsMonster || MonsterArmourOf is not null`, and `BashShield` excludes the seam as a
   backstop (AR 10.5; the seam's shield has no inventory instance). An unprofiled enemy with a shield bashes.
4. No bashing shield in the active set (an empty off hand, a weapon there, or a shield only in set B) is `NoWeapon`.
5. Spiked Boss: the type goes through `Properties.TypeOf(rules, item, baseType)`, fixed in `Source`, so it stays on
   when the bash is untrained or Strained; there is no `Armour.BashDamageType`.
6. Training: an untrained bash is legal (Strength, no proficiency, the Push and its signatures off, Spiked Boss on),
   read through `Armour.IsShieldTrained`, never `Training.IsTrained`; unreachable in play (OD-9).
7. Strain: a Strained bash turns its verb off through `Armour.IsStrainedBy(shield)` (AR 7.1); `Frame.Strained` stays
   false (W 10.1's disadvantage is for weapons only); tested on the `HeavyShieldEdit` overlay.
8. `Declinable` reads the bash's own verb; an untrained or Strained bash stays declinable as a no-op.
9. The OA pick (Q6 (b)): the bash sits between the haft and the improvised blow, gated by `IsShieldTrained` only, so a
   Strained but trained shield is still picked and an untrained one falls through.
10. Parry: `IsMeleeRoll` gains Bash, so Parry answers a bash on the unit's own turn and as an opportunity attack.
11. Preview: a new greyed row `UntrainedShield`, "Not trained with shields"; strain reuses `StrengthThreshold` through
    `Armour.StrengthWarning`; `WeaponAttackPreview.Strained` stays false.
12. `DerivedDice` gains the bash dice, never with Exploit.
13. `Bash` is appended last in `AttackMode` and `AttackKind`, and the new `OaRowSpecs` rows last.
14. No UI or AI yet: the default mode stays Melee; choosing the bash is M1-23 (AI) and M1-25 (UI).
15. Haft before bash is unreachable in M1 (every haft is a two-handed pike); the order is set by code position.
16. Driving on an opener bash steps, as the weapon does; it never steps on an opportunity attack.
17. The bash is a weapon attack for every own-turn attack fact (extends "like Shove", which governs the cost only): it
    raises `AttacksDeclared` (ending Aim's first-attack window), adds its target to `LungeUsed` once enough squares are
    moved, ends a Lunging grant and is bound by a Lunging lock.
18. The exception type for a bad off-hand record changes: `Ready(Bash)` and `Threat.InZone` reach `PartyView.Record`,
    which throws `InvalidOperationException` where `Weapons.Held` throws `ArgumentException`; no test seeds one.
19. No save bump: no `GameState`, `Unit`, `ItemInstance` or frame member is added; the mode is written by name.
20. Next step after merge: M1-17e (the reaction window with Interpose).

Rulings made while building (each in the plan's ledger):
- `LungingTests.Walking`, the shared scene helper, asserted `Weapons.IsStrained` for any off-hand item, which throws
  once the off hand holds a shield; it now reads `Armour.IsStrainedBy` for a non-weapon off-hand item (Task 2; test
  fixture only).
- `OpportunityWeaponTests.A_shield_bash_OA_pushes_the_mover_and_ends_its_move` asserts the push size (the mover's
  `ForcedMoved` has `Squares == 1`) and that no move of the mover follows the Push, not the exact squares (Task 6);
  `ShieldBashPropertyTests.A_Wicket_bash_OA_pushes_2` pins the squares. `ParryTests`' bash OA twin drops the HP and
  position asserts, as a parried bash changes neither (Task 6).

FYIs (what changes for players):
- A trained hero with a shield and no main-hand melee weapon now makes a shield bash as its opportunity attack: Str +
  proficiency to hit, 1d4 + Str bludgeoning (was 1 + Str), and on a hit it pushes the mover a square, which ends its
  move.
- Sling plus shield: the opportunity attack bashes instead of clubbing with the sling.
- Wicket Shield pushes 2 squares, on the unit's own turn and on an opportunity attack.
- Hailstruck Shield bashes for piercing.
- A Driving shield (no shipped item yet): the wielder steps into the vacated square on its own turn, never on an
  opportunity attack.
- The bash as an attack choice: the engine and log accept it now. It replaces one attack in the Attack action, like
  Shove, but it is a weapon attack for every other rule: it counts as an attack declared (it ends Aim's first-attack
  window), ends a Lunging grant, and is bound by a Lunging lock (after a Lunging step, a Forager's Spear holder may bash
  only the grant's target). It is never an off-hand attack and never takes Exploit. Its Push can be declined. Parry can
  answer it.
- Not choosable yet: no UI or AI choice until M1-25 and M1-23.
- Threat is unchanged: who threatens and who provokes stay the same, as do Disengage, Receive and monsters.

Behaviour changes: a trained hero with a shield and no main-hand melee weapon now makes a shield bash as its
opportunity attack (1d4 + Str bludgeoning, where it was 1 + Str, and a hit pushes the mover one square, which ends its
move); a sling-and-shield holder bashes instead of clubbing with the sling; `attackMode: "bash"` was refused and is now
accepted. No existing seeded outcome moved: no kit, encounter, golden or replay holds a shield (the full suite re-proves
it).

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_six` (was `..._twenty_five`): 25 → 26;
  `DualWieldTests.An_improvised_unarmed_or_bash_off_hand_attack_is_refused` (was
  `An_improvised_or_unarmed_off_hand_attack_is_refused`), 2 → 3 rows.
- Counts: `WeaponPreviewTests.Preview_equals_resolution` (and every theory over `Cases()`) 1,109 → 1,381 (34 items × 5
  modes × 8 seeds + 21 `VerbRows`); `WeaponPreviewTests.Opportunity_preview_equals_resolution` (`OpportunityRows`) 152 →
  184 (19 → 23 rows × 8); `MonsterAttackTests.A_profile_throws_nothing` 3 → 4;
  `CommandLogTests.An_attack_mode_round_trips_through_the_log` 4 → 5 and `A_verb_opt_out_round_trips_through_the_log` 2
  → 3; `WeaponTargetingTests.NoWeapon_matrix` 11 → 15;
  `MovementFactsTests.Only_a_light_main_hand_Attack_action_attack_sets_the_trigger` 10 → 11 (the `("bash", 0, 1)` row);
  `WeaponQueryTests.Attack_abilities_by_mode` (`ModeRows`) 11 → 13; `ParryTests.Parry_answers_every_close_attack`
  (`CloseRows`) 5 → 6; `OptOutTests.OffOptional` 2 → 4; `VerbAvailabilityTests.Cases` +5; new theory
  `WeaponPreviewBasicsTests.A_bash_warns_for_an_untrained_or_strained_shield` (6 rows).
- Re-pinned (Task 2): `WeaponPreviewTests.AssertDeclinedVerb` and `The_property_covers_every_kind` read the declined
  verb through `Armour.DeclaredVerb(item)` (a shield has no `weapon` block); `seenOk` and `seenOutOfRange` gain
  `AttackKind.Bash`; `Generate` adds the shield seam for an untrained Bash case and widens `pusher` to Bash cases (gates,
  not draws, so no seed moved); `ArmourPropertyInertTests.The_bash_properties_are_inert_until_M1_17d_2` lost its
  `Enum.GetNames<AttackMode>()` assert until Task 6 deleted it.
- Re-pinned (Task 6): `OpportunityWeaponTests.An_empty_hand_picks_the_unarmed_strike` drops its shield scene, 3 → 2
  scenes (the shield scene now picks the bash), and its class summary. The Task 6 audit found no other existing test
  moving.
- Deleted (Task 6): `ArmourPropertyInertTests.The_bash_properties_are_inert_until_M1_17d_2` (3 rows) and its section;
  the constants `DrivingShield`, `WicketShield` and `Gatebreaker` and the `Notable(DrivingShield, …)` edit; the class
  summary lists Spiked Boss, Heavy Push and Driving on a shield among the live ones (`ShieldBashPropertyTests`).
  `HailstruckShield` stays (the Hailguard pin uses it).
- Recomposed, asserts unedited (Task 1): `ArmourStrainTests.HeavyShieldRules` and `FittedHeavyShieldRules` and
  `ArmourCostsTests.HeavyShieldRules` build from `ArmourFixtures.HeavyShieldEdit`.
- Fixture only (Task 2): `LungingTests.Walking` (ruling above).
- Unchanged and still green: `ConvertedTests` (`Weapons.DamageTypeOf` delegates to `Properties.TypeOf`);
  `ReceiveWeaponTests.Receive_weapon_implies_the_zone` (still counts 3, with two more scenes);
  `WeaponDerivedBoundTests`; `ArchitectureTests.Only_Armour_reads_an_armour_verb_off_an_item`.

Versions and evidence:
- Rules version 26 (the history line names the bash mode, its Strength roll, the die and type after Spiked Boss, the
  Push off when untrained or Strained, and the OA pick). Save version 20, unchanged; `GenVersion` 1.
  `ContentHashes.g.cs` `Manifest` and `Display` were regenerated in Task 5 (the `UntrainedShield` greyed row and its
  string); `GenContent` and `StreamHandles.g.cs` are unchanged.
- New tests: `ShieldBashTests` (23 cases: `Properties.TypeOf`, `Armour.BashShield`, the source, roll, cost, refusals
  and the untrained bash), `ShieldBashPropertyTests` (16 cases: Spiked Boss, Heavy Push and Driving through the bash,
  each with a plain-shield control, and the Wicket OA), `ArmourFixtures` (`HeavyShieldEdit`); rows in the files listed
  under Test numbers that moved, and new facts in `OpportunityWeaponTests` (the Q6 (b) pick), `LungingTests`,
  `WeaponFrameTests` (save and load across a suspended bash), `WeaponTargetingTests`, `WeaponPreviewBasicsTests`,
  `OptOutTests`, `ParryTests`, `ReactionReplayTests`, `ThreatTests`, `ReceiveWeaponTests` and `NamingChecksTests`. Pins
  passing at HEAD carry a comment naming their positive control.

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) as "Carried from M1-17d-2", or
beside the step's own carry: M1-17e (the `Replan` recheck also covers a suspended shield bash, whose frame holds the
shield instance; built in M1-17e (the guard; a gone bash shield already throws in `FrameOf`, pinned)); M1-22 (AR 10.5's
authored bash at-will, with `Profiled` support for a shield profile item); M1-23 (AI bash scoring and choice, priced by
the forced-movement scorer); M1-25 (the bash in the attack UI; the "Not trained with shields" reword); M1-38 (the "Bash
use rate: Low but non-zero" report); M2-03 (the focus bash, Bashing Rim's Stagger on `AttackKind.Bash`, the Grants and
Forestroke exclusion) in [m2-full-run.md](m2-full-run.md).

### M1-17e notes for owners

M1-17e ([plan](../superpowers/plans/2026-12-18-m1-17e-interpose.md)) is the sixth of eight PRs for M1-17. The AR 10.4
reaction window is built with Interpose as its ally tier. `Reactions.Window` walks the tiers: tier 1 (Parry, then the
target's pool-free wards in ordinal order), tier 2 on an attack roll (the target's adjacent same-faction allies'
Interpose, units by ascending id, each unit's abilities in ordinal order; one helper, `Reactions.AllyCandidates`, lists
them for resolution and the preview), then tier 3a (the target's pool-paid wards); an own save walks tier 1 then 3a. A
resumed window derives its cursor from the asked candidate's pool, so no frame field is added. The new trigger
`allyAttackRoll` and the record `react.interpose` (+2 AC, `ifItChangesOutcome`, pool-free) ship live on fixtures; no M1
hero, class or item holds Interpose, so M1 play is unchanged until M1-22 places the soldier. Pry skips tier 2 and says so.
`WindowFired(Id, By)` replaces the `parried` bool: any fired reaction AC bonus denies Floorer (owner answer 36), while
Binding Parry stays Parry-only. The preview folds Parry and tier-2 Interpose, with one line per candidate
(`VerbPreview.Reactor` names the Interposer), and the Cleave line folds its second target on the state the primary's
window leaves. The seven Interposer box-3 rows tick M1-16 box 3. `Replan` now throws when a resumed attack's target or
bonus moved. One rules bump (26 → 27), no save bump.

Owner answers (delegated): the owner delegated both 17e questions to the recommended answer; no new question was asked.
- OQ1: (a). When a flail attacks a shieldless target and Pry only denies an adjacent Interposer, Pry shows its preview
  line and raises `VerbFired(verb.pry, Applied)`. Both are decided on the paid state before the roll
  (`AttackPlan.PriedInterpose`, lead's call 17). **This amends 17b lead's calls 12 and 13**, which required
  `Pried > 0`: Pry also shows and fires against an Interposer it skips (both calls are marked in the M1-17b notes).
- OQ2: (a). M1's Interpose is the soldier's role Interpose. `react.interpose` ships now, live on fixtures, and is not
  shield-bound; M1-22 places it. A party ally's "ask me" Interpose is accepted by `SetReactionPolicyCommand` and decided
  as `ifItChangesOutcome`, with no prompt, until the M2 prompt (Shieldwall, Gatekeeper). This departs from AB 7.3 and AR
  10.4 window step 2 ("ask me" prompts the player), by the owner's answer. Owner answer 18 is applied here.
- FYI: OQ2 (c), shield-bound Interpose, was settled by spec, not offered: AR 10.3 names the soldier's role Interpose, and
  the Shusher holds a glaive with Interpose (RT:2173).
- FYI: `prop.floorer.text` is reworded now, because the rule changed: "Topple also applies on a miss by 2 or less (not a
  natural 1, and not when a reaction raised its AC against the attack)." M1-25 owns the final wording.

Lead's calls (one line each; the plan has the detail; calls 3, 6, 7, 13, 14, 15, 17 and 20 depart from the research):
1. A new trigger, `allyAttackRoll`, appended last, not a `scope` field: Interpose stays off its holder's own walk, and
   `WithBonus` and `ChangesOutcome` branch on `IsAcWindow` (`AttackRoll` or `AllyAttackRoll`), so the +2 lands on the
   target's AC, never on the attacker's bonus.
2. Tier order: attack rolls walk tier 1 (Parry, then pool-free wards), tier 2 (units by id, then abilities by ordinal),
   then tier 3a (pool-paid wards); own saves walk 1 then 3a (outside the roadmap bullet; same walk, no content).
3. Tier-2 gates: the attacker is present and of another faction; the Interposer is not the target, is of its faction
   and at distance 1, and `Legal`; no sight, shield or Hidden gate. Departs from the research: tier 2 also answers a
   non-weapon ability's attack roll (AR 10.4 names attack rolls); the ability preview does not fold it (unreachable in
   M1; carried to M2-05).
4. Pry skips tier 2 by tier rule (AR:1120), reading `plan.Ac.Pry`, not `Pried > 0`; no `ignoredBy` field until Pry Deep
   (M2).
5. `WindowFired(Id, By)` replaces `parried`: `Warded` (any id) feeds Floorer, `Parried` (`verb.parry`) feeds Binding
   Parry, `By` names the `ReactionTaken` reactor; "applied" means fired. `CleaveStruck` keeps its `bool parried`.
6. The preview folds Parry and tier-2 Interpose only. Departs from the research (its L7 dropped, critic S4): the
   target's own ability wards stay unfolded (AB 8.3); parity is scoped to targets with no ability ward (unreachable in
   M1); the ward fold is carried to M2-05.
7. The Cleave line folds U on one state, the one the primary's window leaves on a face where the primary hits: the paid
   state with the first `always` candidate taken, or the paid state. Departs from the research (critic B1; replaces its
   L8). The primary is assumed alive at its landing; after a reaction attack U's fold is Parry-only; `AssertCleave` skips
   its compare when the primary died and was a legal Interposer for U (carried to M1-25).
8. An `allyAttackRoll` record with a pool is refused at load: allies' charges (Guarding) are M2.
9. `Replan` is hardened: it takes the frame's recorded setup and throws when the replanned target or bonus differs, on
   `Continue`'s paths (`DecideWeapon`, `DecideCleave`, the pre-window replan), not on `ContinueOnHit`. A gone bash
   shield already throws in `FrameOf` ("has no source (NoWeapon)"); it is pinned. 17f's Raise trips the guard by design
   and must rule on it.
10. `reactionAcBonusesPerAttack` stays unread: the first candidate to fire closes the window, so at most one bonus
    applies.
11. The `prop.floorer.text` reword ships now (an FYI for M1-25).
12. An `always` Parry that pre-empts Interpose shows as a chance-0 Interpose line (AR:1142-1144); the wording is M1-25's.
13. The Interposer rows are a seed band, not a `Cases()` column: Melee rows with seed 500-599 (the Bonebreaker row's
    622 stays out). In the band only, after the draws, `outOfCombat`, `untrained`, `decline`, `prone` and
    `toppleMarked` are false, `distance` is 1 and `hostile` is true. Departs from the research (critic S1; its gate
    `seed >= 500` would catch 622).
14. `Fold` throws `InvalidOperationException` when a folded candidate's bonus is not `WeaponAttack.ParryBonus`, which
    keeps the single warded setup exact. Departs from the research (no per-face count; carried to M2-05).
15. `AllyCandidates` is the one tier-2 list; it reads "ask me" as `ifItChangesOutcome` (OQ2), and tier 2 fires through
    `GuardFires`, the same outcome compare as a ward. Departs from the research: the private `Fires` takes no new
    `ReactionMode` parameter.
16. `VerbPreview.Reactor` (a new optional last member) is set on Interpose lines only; an Interpose line's `Verb` is
    `react.interpose` and its `Setup` the plain setup, as Parry's is.
17. `AttackPlan.PriedInterpose` holds when Pry applies, the role is not a reaction, and `AllyCandidates` is non-empty on
    the paid state (policy-free: a `never` Interposer still counts). `Qualified` and the Pry line read
    `Pried > 0 || PriedInterpose`. Departs from the research (critic S6; OQ1 (a)); it amends 17b calls 12 and 13.
18. `Continue`'s decline branch replans before the window, so a resumed window keeps Pry's skip; Parry is never
    re-walked on a resume, and a reaction attack never suspends.
19. The frame-window load check: the null-window message stays "Invalid frame: unknown reaction window."; any window
    other than `attackRoll` or `ownSave` is refused with "Invalid frame: a reaction window is attackRoll or ownSave."
20. The ask-me ally scene is separate from the attacking scene: where F strikes H, H is unarmed or its Parry is `never`,
    so H's tier-1 Parry cannot mask tier 2. Not in the research; the plan critique added it, because H's data-default
    Parry (`ifItChangesOutcome`, content/items/verbs.json) would otherwise answer first in tier 1 and mask tier 2.
21. Next step after merge: M1-17f (Raise and the roll-mode cap, the only save bump).

Corrections to earlier notes:
- 17b calls 12 and 13 are amended by OQ1 (a) (above); call 15 (Pry against Interpose) and call 16 (`Replan`) are
  built.
- 17c call 21, "the class or stance Interpose", is corrected: no M1 class or stance has Interpose; the M1 Interposer is
  the soldier's role Interpose.
- Owner answer 36 was already red at main: a fired ability ward did not set `parried`. Task 2's rows rest on it.

Rulings made while building (each in the plan's ledger):
- The content `Manifest` hash does not move on a string reword; only `Display` does (strings are display fields). The
  plan's wording was wrong and the code right (Task 2).
- A 0-HP ally cannot Interpose: a non-hero at 0 HP is removed and the hero's 0 HP ends the run, so no 0-HP unit stands
  in a window state; incapacitated, dazed and surprised units hold `noReaction`, which `Legal` reads (Task 4).
- `BindingParryTests.An_Interpose_turned_miss_does_not_push` was planned as a pin that passes once it compiles; it was
  red until tier 2, because it asserts the Interpose `ReactionTaken` (Task 4; its comment says so).

FYIs (what changes for players once M1-22 places soldiers):
- An enemy next to a soldier gets +2 AC against a party attack roll that would otherwise just hit, melee or ranged, once
  per soldier reaction.
- The flail's Pry walks past that +2 and says so.
- Floorer cannot floor a miss a reaction caused.
- The attack preview gains an Interpose line naming the Interposer. An `always` Parry that closes the window first shows
  that Interpose at 0%.
- Interpose never answers an opportunity attack or a Receive, nor the Cleave that follows one.

Behaviour changes: in M1 play nothing visible changes until M1-22 places the soldier. On fixtures: a pool-free ward now
fires before a pool-paid ward that sorts ahead of it by id; a fired ability ward now denies Floorer; an adjacent
same-faction unit holding `react.interpose` adds +2 to the target's AC against another faction's attack roll that would
otherwise just hit, a non-weapon ability's attack roll included; a flail's Pry skips that Interpose and shows its Pry line
and `VerbFired` even against a shieldless target. `prop.floorer.text` is reworded. An edited save whose frame window is
`leaveZone` or `allyAttackRoll` is now a format error. A resumed weapon attack whose replanned target or bonus moved now
throws a descriptive `InvalidOperationException` (before, it resolved); a resumed bash whose shield is gone already threw
one, and is now pinned. No existing seeded outcome moved: no golden scene holds a ward or an Interposer (the full suite
re-proves it).

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_seven` (was `..._twenty_six`): 26 → 27.
- Counts: `WeaponPreviewTests.Preview_equals_resolution` (and every theory over `Cases()`) 1,381 → 1,388 (34 items × 5
  modes × 8 seeds + 28 `VerbRows`, of which 7 are new); `WeaponPreviewTests.Floorer_preview_is_exact` 9 → 18
  (`FloorerRows` gains an `interpose` column 0/1); `AskMeTests.Bad_frames_are_format_errors` +2 rows (`leaveZone`,
  `allyAttackRoll`).
- New tests in existing classes: `ReactionTests` +2 facts and the 3-row
  `The_resume_cursor_is_derived_from_the_candidates_pool`; `FloorerTests` +4; `AbilityRecordTests` +2;
  `AbilityChecksTests` +1; `GrazeTests` +1; `BindingParryTests` +1; `PryLineTests` +1; `ReactionReplayTests` +3;
  `WeaponFrameTests` +1 theory (2 rows) and +1 fact.
- New files: `InterposeTests` (Tasks 3 and 4, and the final review's 2-row
  `Interpose_answers_a_non_weapon_abilitys_attack_roll`, lead's call 3) and `InterposePreviewTests` (Task 5).
- Re-pinned: `ReactionTests.An_illegal_candidate_passes_the_window_to_the_next` (CampWard illegal, then TurnWard; green
  either way); `IncapacitationTests` (`.Fired.Id`, `Assert.Null(fired.Id)`, the `WindowAttack` argument); in
  `WeaponPreviewTests` (Task 5) the fold-shaped `Preview_equals_resolution` and `AssertCleave` asserts,
  `AssertToppleAndPush` taking `warded`, the Graze plain setup and the Floorer counter, `AssertToppleLine`,
  `AssertCleaveLine` and `Floorer_preview_is_exact`, and (Task 6) `Generate`'s Parry setting written through
  `Reactions.With`; `ReactionTests.The_preview_leaves_ability_wards_out` (comment only).
- Deleted: none (`AbilityUse.Warded`, a private helper, is replaced by `Fold`).
- Unchanged and still green: `OnHitFrameTests.Bad_OnHit_frames_are_format_errors` (the null-window row keeps "unknown
  reaction window"); `Opportunity_preview_equals_resolution` (184) and the Receive rows;
  `Each_frame_field_reaches_the_digest`; the golden digests and replays.

Versions and evidence:
- Rules version 27 (the history line names the tiers, Interpose and its trigger, Pry's skip and the Floorer denial).
  Save version 20, unchanged; `GenVersion` 1. `ContentHashes.g.cs` `Display` was regenerated in Task 2 (the
  `prop.floorer.text` reword), and `Manifest` and `Display` in Task 3 (`abilities.json` and
  `ability.react.interpose.name`); `StreamHandles.g.cs` is unchanged.
- Core.Tests 7,723 → 7,804; Analyzers.Tests 308.
- The seven Interposer `VerbRows` (fixed seeds, found by a throwaway replay of the draws): flail 500 (Pry skips I) and
  502 (Pry fires against I alone), mace 509 (I takes) and 501 (an `always` Parry pre-empts I, chance 0),
  bonebreaker_mace 511 (I turns a would-be floor into a warded miss; the only such seed in the band), handaxe 511 and
  502 (the Cleave second at AC + 2). `Weapon_preview_odds_are_exact` counts 3 rows with Interpose, 1 with Interpose
  after Parry, 2 with Pry and an Interposer, and 2 with a Cleave Interpose, each bound at least 1.

Carries: each is listed in its step in [m1-vertical-slice.md](m1-vertical-slice.md) as "Carried from M1-17e": M1-17f
(the gear-disadvantage skip across every tier; the `Replan` guard against Raise and other charged AC); M1-22 (the
Huntsman's `react.interpose`, the enemies 17.1 checks, no minion Interposer, the reaction filter refusal); M1-23 (AI
prices the Interpose-folded preview; the party suggestion values Pry); M1-25 (the Interpose line and pre-emption text,
the `prop.floorer.text` wording, the Cleave line's surviving-primary assumption, the ally prompt UI and `DecisionPanel`);
M1-34 (fold an enemy's Interpose only once seen, AB 8.3); M2-03 (the ally ask-me prompt and `nonMinion`, Staggered,
steps 0, 0b and 3b, Guarding, Pry Deep) and M2-05 (the non-weapon attack preview's fold, the ward fold) in
[m2-full-run.md](m2-full-run.md); Later (the tower shield's Interpose, with the tower shield, AR 10.2) in
[m4-breadth.md](m4-breadth.md).

### M1-17f-1 notes for owners

M1-17f-1 ([plan](../superpowers/plans/2026-12-18-m1-17f-1-raise.md)) is the seventh of nine PRs for M1-17 (owner answer
OQ1 below splits 17f in two). It makes live the four M1 gear records that sit outside AR 8.1's roll-mode cap. **Raise**
(`prop.raise`, Toll-Taker's Shield) is a bonus action that spends one charge (1 / 1 / 2 per rest) and adds +2 to the
shield part of AC until the holder's next turn starts; Pry ignores it, because it is part of the shield part.
**Shadowed** (`prop.shadowed`, Duskleather Jerkin) is Hide as a bonus action, once a fight. **Sure-Footed**
(`averb.sure_footed`, hide) gives a Shove against the wearer disadvantage and the wearer advantage on Topple's save
against falling Prone. **Low Stance** (`prop.low_stance`, Boar-Hide Coat) means a Shove never pushes the wearer. To carry
them, the turn budget gains its `Raised` bit (the only save bump), gear properties may grant self abilities paid from the
item's pool (`ItemPools.GearGrants`), and `Armour.SignatureOn` becomes the one gate for armour-verb signatures. One rules
bump (27 → 28) and one save bump (20 → 21). The roll-mode cap is M1-17f-2.

Owner answers (delegated): the owner said to take the recommended answer on design questions; these are the answers
taken.
- Q4 (asked in the M1-17a notes): Forestroke sits outside the AR-40 cap and outside the charged exclusion. `ForestrokeOf`
  and its spend do not change; the RM Forestroke carry closes as moot; the four Forestroke pins are M1-17f-2's.
- OQ1: 17f ships as two PRs, which amends answer 34 to nine PRs. M1-17f-1, Raise and the off-cap verbs: rules 27 → 28,
  save 20 → 21, the only save bump. M1-17f-2, the roll-mode cap: rules 28 → 29, no save change.
- OQ2 (17f-2; recorded now): the window shuts only when the final mode is Disadvantage and a gear effect applied; on
  Advantage → Normal it stays open. This is option (b), the literal AR 8.1 rule 6 text. Bound 11 is not at stake: a
  normal roll plus one reaction is inside the 15% charged envelope.
- OQ3 (17f-2; recorded now): Hailguard's "ask me" is accepted and decided as `always`, with no prompt until M2. This is a
  **new departure from AB 7.3**, not the 17e OQ2 precedent (which decided `ifItChangesOutcome`). The `nonMinion` filter
  is fixed in M1; a filter override is carried to M1-25.

Lead's calls (one line each; the plan has the detail):
1. `Raised` is a budget bit (`TurnBudget.Raised`, appended last; `BudgetDto` order 15, digest field 15), not a unit field
   or a condition (AR 14.5). Every own-turn start, the fight's start and end and the tick already write a fresh budget,
   so "until the start of your next turn" is the existing reset.
2. Two load refusals guard it: an opener charge never sets `Raised` ("…an opener never raises."), and a unit is never
   raised outside combat ("Invalid run: unit {id} is raised outside combat."). No "Raised implies BonusUsed" check.
3. One grant type, `GearGrant(Ability, Instance, Property)`. `ItemPools.GearGrants` lists the active set's shield's
   `shieldMinor` grants, then the worn armour's `armourMinor` and `armourMajor` grants, each in ordinal property-id order
   and filtered by table, whatever the pool holds; it is empty for a `MonsterArmours` seam unit.
4. `ItemPools.GearGrantor` is not `HeldPayer`: it returns the granting instance whatever its pool holds, so a spent pool
   reaches `NoUsesLeft` rather than a free use. A held ability wins; the grantor is consulted only when the unit does
   not hold the id.
5. `NeedGrant`'s gear branch (`armourMinor`, `armourMajor`, `shieldMinor`): the grant names a self ability that is not
   onHit and not a reaction, and that acts (effects, a resolve, forced movement or a hook). The weapon tables and `averb`
   keep the onHit rule.
6. The gear spend sits in `Resolution.Use`, after `AbilityCostPaid`: `AbilityUsed`, `AbilityCostPaid`, `ItemChargeSpent`,
   `TargetsLocked`, …. `PayCharge` is not called. No opener pays a gear grant (every 17f-1 grant is `combatOnly` and
   self).
7. Raise's `Untrained` refusal is a top-level check in `Targetable`, keyed on the `raise` hook. A shield in the spare set,
   or no shield, gives `UnknownAbility`, because the grant is derived.
8. No "already raised" refusal: a second Raise in a turn is `NoBonusActionLeft`.
9. `EffectKind.ChargedAc` is appended, legal only on a `shieldMinor` property record; refused on other tables ("chargedAc
   is a shield charge; only a shieldMinor record declares it (AR 17.1 rule 10).") and on every verb ("chargedAc is a
   shield property's kind, never a verb's."). Nothing reads it at runtime in 17f-1.
10. Raise's +2 is part of the shield part (`Armour.RaiseBonus` = 2 in `Armour.PartsOf`), gated on a held shield part
    above 0. So Pry drops it, and a raised Skewer second unit gets it through `WeaponAttack.SecondAc`.
11. The Fortified half of AR 6.1's `max(Fortified, Raise)` is a named deferral: no M1 content defines Fortified.
12. No new preview draw and no `VerbRows` band: Raise reaches the preview through `PartsOf`, Sure-Footed through
    `SkillSetup` and `ToppleSave`. `Armour.ChargedBonus` is 17f-2's.
13. No display strings for the granted abilities: "Raise" and "Shadowed" would collide with their property names under
    AR 17.1 rule 13, and the UI names a gear grant by its property. The `Display` hash does not move.
14. Shadowed is a copy of `act.hide` at bonus cost. Hide's refusals apply unchanged; an untrained or Strained wearer may
    use it (a property survives the verb's switch-off); its `fight` pool refills at the fight's start only.
15. `Replan` needs no code change: Raise cannot change during a suspension (every command but the answer is refused
    `DecisionPending`, and no 17f-1 reaction moves gear or a budget). This closes the 17e carry (17b call 16, 17e call
    9) by name; `Replan`'s doc names M2's early Raise ends (Disarm, Staggered) and Fortified as by-design trips.
16. `Armour.SignatureOn` is the one reader of an `averb` signature, pinned by
    `ArchitectureTests.Only_SignatureOn_reads_an_averb_signature`. Only `PropertyRules.LowStanceId` lands now; the Ghost
    Step, Forewarned and Hailguard ids are 17f-2's.
17. `ArmourVerbIds` (`Supple`, `SureFooted`) sits beside `VerbIds`; `Supple` has no reader until 17f-2.
18. "Shove attempts" are `act.shove` and `act.shove_prone`. Low Stance stops only `act.shove`'s push. A weapon Push and
    Keep Back are not Shoves.
19. Low Stance does not refuse the Shove: the contest rolls and the action is spent; on a win the push plan is empty
    (`Resolution.ForcedPartsOf`, read by the ability overload of `ForcedPlanOf` and by `Land`).
20. Sure-Footed's Prone-save advantage is wired at `WeaponAttack.ToppleSave` only (Topple and Floorer; the preview
    follows). The ability-save sites are dormant for Prone in M1 and are carried.
21. The granted abilities are not in `Unit.Abilities`, so an ability bar must read `ItemPools.GearGrants` (carried).
22. Next step after merge: M1-17f-2, the roll-mode cap.

Corrections:
- To the research (each in the plan): `HeldPayer` is not the grantor (call 4); the `PropertyRules` ids for Ghost Step,
  Forewarned and Hailguard must not land in 17f-1, as each would break its `Unread` row, and Raise and Shadowed need no id;
  no ability name strings (call 13); the Shadowed row is AR 14.2 and the Low Stance row AR 14.4; the Raised digest row
  lives in `RaisedBudgetTests`, because the `StateDigestTests` scenes are out of combat; the "not already raised"
  legality and its greyed reasons are dropped (call 8).
- To earlier notes: 17b call 16 and 17e call 9 ("17f rules on Raise") are ruled by call 15; 17d-1 calls 10 and 14 are
  built (the grants, Raise's kind, `SignatureOn` and its architecture test); the RM Forestroke carry is closed by Q4.

Rulings made while building (each in the plan's ledger):
- The outside-combat `Raised` refusal is a load check: it is asserted through `GameState.CheckRunState` and
  `Snapshot.Load`, not `GameState.Create`, which runs no load checks. The plan's Review Focus 5 wording ("on `GameState`
  build") holds only for `CheckRunState` (Task 1).
- `content/README.md` row 16's Shadowed edit landed with Shadowed (Task 4), one task earlier than the plan scheduled,
  because the row would otherwise have been false; Task 7 kept it and added Low Stance.
- Deviations accepted in review: `SignatureOn` throws `ArgumentNullException` on a null id, as `VerbOn` does (Task 6);
  `LowStanceOn`'s doc names `prop.low_stance` as text, not a `cref` to `PropertyRules.LowStanceId`, because the
  architecture test rightly fails a read of the id on a line without `SignatureOn(` (Task 7).

Behaviour changes:
- In M1 play: a hero holding the Toll-Taker's Shield (trained, active set) can Raise; a hero wearing the Duskleather
  Jerkin can Hide as a bonus action once a fight; a Shove against a trained, unstrained, non-minion hide wearer rolls
  with disadvantage; Topple's save against such a wearer rolls with advantage, and the preview shows it; a Shove that
  beats a Boar-Hide Coat wearer moves it nowhere.
- On fixtures: a shield or armour property may grant a self ability with a pool. A gear grant that names an onHit
  ability, a non-self ability, or a self ability with no hook, effects, resolve or forced movement is a load error.
- Saves: a save written before this PR is a version error (save 21). An edited save whose budget lacks `raised` is a
  format error, and so is a state whose opener charge sets `raised` or that holds a raised unit outside combat.
- `chargedAc` is a new effect kind, legal only on a `shieldMinor` property record.

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_eight` (was `..._twenty_seven`): 27 → 28;
  `ArmourPropertyInertTests.Low_Stance_is_inert_until_M1_17f` → `Low_Stance_stops_the_Shove_push`, flipped (Task 7).
- Counts: `PersistenceTests.Older_versions_are_a_version_error` +1 row (version 20);
  `ArmourPropertyInertTests.Gear_records_have_no_reader_until_their_live_PR` 9 → 6 rows (`prop.raise`, `prop.shadowed`,
  `prop.low_stance` dropped; the three remaining 17f rows now say "M1-17f-2"); `WeaponPreviewTests.Preview_equals_resolution`
  stays at 1,388 (no `VerbRows` band).
- New tests in existing classes: `PropertyRecordTests` +3 facts (the gear branch) and +1 theory of 2 rows (`chargedAc`
  off a `shieldMinor` record); `AbilityShapeTests` +1; `ArmourPropertyRecordTests` +1 (`ChargedAc_is_the_last_effect_kind`);
  `ArmourVerbRecordTests` +1; `VerbRecordTests` +1; `SkewerTests` +1; `ArmourPropertyInertTests` +1
  (`The_gear_grants_are_read_through_their_records`); `ArchitectureTests` +1.
- New files: `RaisedBudgetTests` (5), `GearGrantTests` (8), `RaiseTests` (15: 12 facts and a 3-row theory),
  `ShadowedTests` (6), `RaiseReplanTests` (4), `SignatureOnTests` (5) and `SureFootedTests` (9, with a 2-row Topple
  theory).
- Re-pinned: the save-version literal `\"version\":20` → `\"version\":21` across the suite (Task 1; the newer-version
  rows moved to 22 first, then 20 → 21, then the message literals and the header; the duplicate-key row became
  `\"version\":22,\"version\":21`; the new `Older_versions` row is the one 20 left); hand-written budget JSON gained `,"raised":false` (`CombatStartTests`,
  `DisengageTests`, `MovementCostTests`, `TurnBudgetStateTests`); `DisengageTests.An_unknown_hook_message_names_disengage`
  ("…disengage and raise."); `ArmourPropertyRecordTests`' Raise and Shadowed `Grants`; the Low Stance seed (Task 6:
  Sure-Footed is live, so the coat Shove rolls with disadvantage and its first winning seed moved from 3 to 9; the
  literal is dropped for a search with `Assert.NotEqual(0UL, seed)` and a `Disadvantage` mode assert); the
  `ArmourPropertyInertTests` and `ArmourVerbTests` class docs.
- Deleted: none.
- Unchanged and still green: `Every_M1_property_loads` (52); `Every_field_changes_the_canonical_bytes`; the golden
  digests and replays (no golden scene holds a raised unit or a hide wearer); `Supple_is_inert_until_M1_17f`,
  `Forewarned_is_inert_until_M1_17f` and the Hailguard pin (17f-2's).

Versions and evidence:
- Rules version 28 (the history line names Raise, Shadowed, Sure-Footed, Low Stance and the gear grants). Save version
  21 (budgets carry `raised`); `GenVersion` 1. `ContentHashes.g.cs` `Manifest` was regenerated in Tasks 3 and 4
  (`abilities.json`, `properties.json`); `Display` and `StreamHandles.g.cs` are unchanged.
- Core.Tests 7,804 → 7,866; Analyzers.Tests 308.

Carries: the M1-17f-2 ones are in its bullet in [m1-vertical-slice.md](m1-vertical-slice.md), and the M1-25 ones are
listed there as "Carried from M1-17f-1"; the last two have no planned step yet and are held here:
- To M1-17f-2: the AR-40 cap (Supple, Ghost Step, Forewarned with `forewarnedOpen` derived, Hailguard); the charged
  exclusion (`Armour.ChargedBonus`) and the window skip (OQ2 (b)), across every tier of the window (tier 1, the allies'
  tier 2 and tier 3a), as the 17e carry says; B3, Hailguard's policy readers (`Reactions.Mode` throws on a null
  `property.Reaction`, and `CheckPropertySetting` the same); OQ3's `always`; the four Forestroke pins; the second-unit
  gear cap; the Supple and Forewarned inert-pin controls; the preview gear lines; the `PropertyRules` ids for Ghost
  Step, Forewarned and Hailguard.
- To M1-25: the `nonMinion` filter override (OQ3); the ability bar lists gear grants through `ItemPools.GearGrants`
  (call 21).
- To the step that lands Fortified: the `max(Fortified, Raise)` half of AR 6.1 (call 11).
- To the first record that applies Prone on a save: Sure-Footed's save advantage at the ability-save sites
  (`Resolution.Prepare`'s save and `ChargeSave`; call 20).

### M1-17f-2 notes for owners

M1-17f-2 ([plan](../superpowers/plans/2026-12-18-m1-17f-2-cap.md)) is the eighth of nine PRs for M1-17 (owner answer OQ1
of M1-17f-1 splits 17f in two). It makes AR 8.1 rule 6, the roll-mode cap (AR-40), live with its four M1 gear sources.
**Supple** (`averb.supple`, all leather) gives an opportunity attack against the wearer disadvantage; **Ghost Step**
(`prop.ghost_step`, Tumbler's Leathers) widens it to Receive attacks; **Forewarned** (`prop.forewarned`, Ironwood Vest,
Tumbler's Leathers, Hound-Collar Mail) gives every attack roll against the wearer disadvantage until the wearer's first
turn; **Hailguard** (`prop.hailguard`, Hailstruck Shield; 1 / 1 / 2 per rest) gives a ranged weapon attack by a
non-minion against the holder disadvantage and spends a charge only when it applies. At most one gear effect applies to
an attack, the first by priority (Supple, Ghost Step, Forewarned, then Hailguard), and only when it changes the mode.
None applies while the target's AC holds Raise's +2 (the charged exclusion), and when gear leaves the roll at
Disadvantage the reaction window offers nothing (the window skip). Hailguard carries an automatic `policy{kind,filter}`,
and its policy readers make `SetReactionPolicy` accept it. The preview gains the gear line; Forestroke stays outside the
cap, with four pins. One rules bump (28 → 29) and no save change. Gear prevention and the crit cap are M1-17g.

Owner answers (delegated; recorded in the M1-17f-1 notes and repeated here):
- Q4: Forestroke is outside the AR-40 cap and outside the charged exclusion. `ForestrokeOf` and its spend do not change;
  the four Forestroke pins are written (`ForestrokeTests`).
- OQ2 (b): the window shuts only when the final mode is Disadvantage **and** a gear effect applied. On Advantage → Normal
  it stays open.
- OQ3 (a): Hailguard's "ask me" is decided as `always`, with no prompt, until M2. This is a **new departure from AB 7.3**,
  not the 17e OQ2 precedent (which decided `ifItChangesOutcome`). The `nonMinion` filter is fixed in M1; its override is
  carried to M1-25.

FYIs for the owner (lead's calls the delegation covers; each is player-visible):
- Call 3: on a cancelling Normal (advantage and disadvantage both present, D-15), Hailguard keeps its charge. This reads
  AR 14.5's "whose net mode would not already be disadvantage" under AR 8.1 rule 6 ("changes the roll mode") and D-15:
  on a roll already cancelled to normal, Hailguard changes nothing, so it does not qualify and is not spent. Reopen only if
  the owner prefers AR 14.5's literal text.
- Call 8: a friendly-only out-of-combat attack (no fight opens, `AbilityUse.Opens`) also rolls at disadvantage against a
  Forewarned wearer, though AR 16.3 sets the flag only at fight start.
- Call 7: the charged exclusion reads the AC term (AR 8.1) over W 7.5 step 2's "has Raise", so under Pry a raised
  target's Supple, Ghost Step or Forewarned applies.
- Call 10: Forewarned works for an untrained, Strained or minion wearer.
- Call 15: Hailguard has no faction gate, so a friendly ranged attack against its holder (by a non-minion) gets
  disadvantage and spends a charge; the remedy is `never`.
- Call 3 with OQ2 (b): a Strained or ranged-in-melee attacker (base Disadvantage) leaves the window open, while an
  unpenalised one shuts it.
- An `always` Hailguard that shuts the window can cost an adjacent ally's Interpose; the remedy is `never`.
- Call 18: in M1 practice the charged exclusion only suppresses Supple and Ghost Step.

Lead's calls (one line each; the plan has the detail):
1. Gear reads target-side gear only. Attacker penalties (Strained, ranged in melee, Short Grip) and attacker advantages
   (Lunge, Forestroke) stay ordinary fold sources (W 7.5 step 2).
2. Forestroke is outside the cap and the exclusion (owner answer Q4): `ForestrokeOf` and its spend do not change.
3. A gear effect qualifies only when it changes the mode: `Contests.AttackRollMode(..., extraDisadvantage: true, ...)`
   differs from the fold without it, which is "no disadvantage source is already in the fold" (D-15). It applies to every
   candidate, so a base Disadvantage has no gear and its window stays open. It amends AR 14.5's literal text (the FYI
   above; AR 14.5's "As built" note).
4. The cap is decided once per plan: `WeaponAttack.GearOf` is shared by `Plan` and `ChoiceValue`, and
   `Contests.AttackRollMode` is the one owner of the attack's fold pairs. Its result joins `OptionOf`'s
   `extraDisadvantage`, so Exploit and the ability choice read the post-gear mode.
5. Priority: Supple, then Ghost Step, then Forewarned (body armour), then Hailguard (shield). Slot-order ties never decide
   anything in M1 (one slot per tier), so they are an M2 deferral. `ArmourTuning.GearRollModeEffectsPerAttack` stays
   unread (the cap is fixed at one).
6. Ghost Step is Supple widened to Receive and is attributed `averb.supple`; role Receive plus `averb.supple` identifies
   it. `prop.ghost_step` is read once, through `Armour.GhostStepOn` (the `LowStanceOn` shape).
7. The charged exclusion reads the AC term: `Armour.ChargedBonus(target, ac) > 0`. Under Pry it is 0, so gear applies.
   Fortified's term is the 17f-1 call 11 deferral.
8. `Turns.FirstTurnPending` is true when `Combat` is null, so an opener's preview (`CombatStartView`) and its resolution
   (after `BeginCombat`) agree. Owner FYI above.
9. An opener's own action ends its Forewarned, and a lost first turn ends it too: `FirstTurnPending` is false while the
   unit carries the opener mark (owner answer 2 makes the opener the striker's own turn), and the index test closes it
   once the unit has held its turn (reversed during the plan critique; see "Rulings made while building").
10. Forewarned is a property, so it survives an untrained, Strained or minion wearer; Supple and Ghost Step go off with
    the verb (`VerbOn`, `VerbStatus`).
11. `AttackPlan.WindowShut` is computed (`Gear is not null && Setup.Mode == Disadvantage`). `WindowAttack.GearShut`
    triggers one early return in `Reactions.Window`, before Parry, guarded by `IsAcWindow`, so an own save still walks.
12. Supple never applies to a Cleave second; a Skewer second unit gets no gear (it shares the primary's roll). The cap
    covers weapon attacks only: the non-weapon window passes `false` (carried to M2-05).
13. The decline resume passes `replanned.WindowShut`, with no throw (a shut window never asks, so a suspended frame
    resumes with `false`). `Replan`'s same-mode, different-gear blind spot is documented as unreachable in M1: every gear
    input is frozen while a decision is pending.
14. Hailguard's policy is a new `policy{kind,filter}` on `PropertyDefinition` (`VerbPolicy`, appended last; canonical
    field 28), not `reaction{}`, so it stays out of the reaction caps. `ReadPolicy` refuses six shapes (both `reaction`
    and `policy`; a non-gear table; no pool; `askMe`; `ifItChangesOutcome`; a missing or unknown filter), in that order.
15. Hailguard has no reaction economy, no incapacitation gate, no faction gate and no training gate. It is read from the
    active set's off hand only (never `HeldPayer`), and never for a `MonsterArmours` seam unit.
16. Hailguard spends in `Resolution.RecordAttackFacts`, after Forestroke's block and before the turn guard, from the
    plan's `GearMode.Instance`, so an opener and a reaction spend too, on a hit and on a miss; Forestroke's event comes
    first. `HailguardOf` keeps a `role != Cleave` guard, as `ForestrokeOf` does.
17. "Raise suppresses Hailguard, not spent" is unreachable on M1 content (no shield holds both), so it is pinned on the
    test shield `item.shield.test_raise_hailguard`.
18. Forewarned under Raise is unreachable in M1 (a raised unit has had its first turn), so its rows are hand-set.
19. No new events, decisions or errors: `AttackDeclared.RollMode` records the mode and `ItemChargeSpent` the spend.
20. The preview gear line: `VerbPreview(g.Id, …)` with chance 1, no parts, `Reactor` null, and the plan's setup at the
    pre-gear mode; after Aim's, Lunge's and Pry's lines and before the window lines. `Preview.Fold` reads
    `plan.WindowShut`, and `WeaponAttackPreview.GearShut` (appended last) is `plan.WindowShut`.
21. Pry's `PriedInterpose` line stays policy-free under a gear-shut window (17e call 17).
22. Hooks stay table-only, so the hook half of the `Unread` scan stays green; the armour-verb hooks wait for M1-17g.
23. No display string: "Parry not offered: Supple already applies" (AR:845) is M1-25's, composed from `GearShut`, the
    gear line's id and `ParryOffered`. `Display` does not move.
24. New test files by subject: `GearCapQueryTests`, `RollModeCapTests`, `ForewarnedTests`, `HailguardTests`,
    `WindowSkipTests`.
25. The preview gear band is Melee seeds 700-707, set from a fixed table with the incidental draws forced off (no seed
    search); its two draws trail `interposeAt`, so no existing seed moves.
26. Next step after merge: M1-17g (gear prevention, the crit cap, close-out).

Corrections:
- To the research (each in the plan): the synthesis's `baseMode != Disadvantage` test is wrong under D-15 and is
  replaced by call 3; `FirstTurnPending` takes a `GameState` and is true with no fight (call 8); `WindowShut` is OQ2 (b),
  not `Gear is not null`; `ChoiceValue` must see `Plan`'s gear (call 4); 17d-1 built no Hailguard policy (only the verb
  `VerbPolicy` existed), so the property descriptor, loader and canonical field are 17f-2's; B3 was half built
  (`CheckPropertySetting` already refused `IfItChangesOutcome`); Hound-Collar Mail carries Forewarned too; the band's
  "Ironwood + Toll-Taker's, raised" row is an illegal state, dropped and rebuilt as reachable Opportunity rows; the
  `Replan` positive control is hand-set (call 18); Forestroke pin 4 is rebuilt reachable (an OA against a mover that
  raised on its own turn and wears leather).
- To earlier notes: the M1-17f-1 carries to M1-17f-2 are built (the cap, the charged exclusion, the window skip across
  every tier, B3, OQ3's `always`, the four Forestroke pins, the second-unit gear cap, the inert-pin controls, the preview
  gear lines, the `PropertyRules` ids); AR 14.5's "net mode would not already be disadvantage" is read by call 3.

Rulings made while building:
- Lead's call 9 was reversed during the plan critique. An opener is the striker's own turn (owner answer 2), so
  `FirstTurnPending` is false while the opener mark is set: an opener is no longer Forewarned (the draft let the opener
  keep it). Pinned by `GearCapQueryTests.FirstTurnPending_rows` ("the opener") and
  `ForewarnedTests.An_opener_is_no_longer_Forewarned`. Cost if wrong: an opener loses Forewarned one turn early.
- The six Hailguard policy refusals are documented in `content/README.md`'s reaction-refusal paragraph, not in its main
  "Refused at" list, which matches the order the loader checks them in (Task 3).
- `HailguardTests`' incapacitated row uses the fixture condition `test.hail.incapacitating`. In M1 only `cond.stunned`
  implies incapacitation, and its advantage would cancel the gear (Task 4).
- The save-resume window row (`WindowSkipTests.A_Forewarned_Advantage_to_Normal_attack_resumes_across_a_save`) takes its
  advantage from a test condition (`RollModeCapTests.Adv`). `Snapshot.Load` refuses an enemy holding a weapon set, so
  Forestroke across a save is not reachable and not pinned; the live theory pins it (Task 5).
- The `WindowSkipTests` fallback: Strike and ShieldWard are rebuilt on `ChargeFixtures` inside `WindowSkipTests`
  (Task 5).
- The preview harness `AssertToppleLine` now passes `Armour.SaveAdvantageAgainst`, as `ToppleSave` does. This fixes a
  harness defect the band's hide vest exposed; the value is false for every earlier case (Task 6).

Behaviour changes:
- In M1 play: an opportunity attack against a trained, unstrained, non-minion leather wearer rolls with disadvantage
  (Supple), and a Receive against a Tumbler's Leathers wearer too (Ghost Step); every attack roll against a Forewarned
  wearer before that wearer's first turn rolls with disadvantage (an opener against the wearer included), whether the wearer is trained, Strained or a minion (an
  opener is the striker's own turn, so it ends the striker's own Forewarned); a ranged weapon attack by a non-minion
  against a Hailstruck Shield holder rolls with disadvantage and spends a charge, on a hit or a miss; a gear effect that
  cancels an attacker's advantage also cancels its Exploit dice (unless aimed); none of these applies while the target's
  AC holds Raise's +2 (Pry drops the +2, so gear applies under Pry); when gear leaves the roll at Disadvantage, the
  target's Parry, its wards and its allies' Interpose are not offered, prompted or spent, and on Advantage → Normal the
  window stays open; `SetReactionPolicy(unit, "prop.hailguard", mode)` is accepted (it was `NotAReaction`).
- On fixtures: a gear property (`armourMinor`, `armourMajor`, `shieldMinor`) with a pool may carry
  `policy {kind, filter}`; six shapes are load errors (call 14).
- Saves: none. A save written by M1-17f-1 loads.

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_twenty_nine` (was `..._twenty_eight`): 28 → 29;
  `ArmourVerbTests.Supple_is_inert_until_M1_17f` → `Supple_gives_an_opportunity_attack_disadvantage`,
  `ArmourPropertyInertTests.Forewarned_is_inert_until_M1_17f` → `Forewarned_gives_disadvantage_until_the_first_turn` and
  `Hailguard_is_inert_until_M1_17f` → `Hailguard_gives_a_ranged_shot_disadvantage`, each flipped.
- Counts: `ArmourPropertyInertTests.Gear_records_have_no_reader_until_their_live_PR` 6 → 3 rows (`prop.forewarned`,
  `prop.ghost_step`, `prop.hailguard` dropped); `WeaponPreviewTests.Preview_equals_resolution` 1,388 → 1,396 (+8
  `VerbRows`, the gear band); `Opportunity_preview_equals_resolution` 184 → 232 (+6 `OaRowSpecs` × 8);
  `Receive_preview_equals_resolution` 56 → 88 (+4 `RxRowSpecs` × 8); `Floorer_preview_is_exact` stays at 18.
- New tests in existing classes: `ArmourVerbTests` +1 theory (`Supple_rows`, 6 rows); `PropertyRecordTests` +1 theory
  (`A_gear_policy_is_refused`, 7 rows) and +1 fact; `ReactionTests` +1 theory (`Hailguard_setting_rows`, 7 rows) and +2
  facts (Task 3), and +1 theory (`A_gear_shut_window_fires_no_ward`, 2 rows) and +1 fact (Task 5); `ParryTests` +2;
  `InterposeTests` +1; `InterposePreviewTests` +1; `ReactionReplayTests` +1
  (`A_Forewarned_strike_replays_identically`); `WeaponPreviewTests` +1 (`The_gear_band_rows_have_their_outcomes`);
  `ForestrokeTests` +4 (the Forestroke pins).
- New files: `GearCapQueryTests` (21), `RollModeCapTests` (15), `ForewarnedTests` (12), `HailguardTests` (27) and
  `WindowSkipTests` (14).
- Re-pinned (count unchanged): `ArchitectureTests.Only_SignatureOn_reads_an_averb_signature` (`guarded` is
  `["GhostStepId", "LowStanceId"]`, plus a Ghost Step `Single`); `ArmourPropertyInertTests.The_source_scan_finds_the_live_readers`
  (+3 asserts); `ArmourPropertyRecordTests` (Hailguard's `Policy`); `PropertyRecordTests.Every_field_changes_the_canonical_bytes`
  (the `Policy` element); the Opportunity and Receive harness Parry asserts (`&& !attack.GearShut`); the
  `ArmourVerbTests` and `ArmourPropertyInertTests` class docs and the scan comment.
- Deleted: none.
- Unchanged and still green: `Every_M1_property_loads` (52); `RaiseReplanTests`; the golden digests and replays (no golden
  scene holds a leather, Ironwood, Tumbler's, Hound-Collar or Hailstruck target).

Versions and evidence:
- Rules version 29 (the history line names the cap, its four sources, the automatic gear policy, the charged exclusion
  and the window skip). Save version 21, unchanged; `GenVersion` 1. `ContentHashes.g.cs` `Manifest` was regenerated in
  Task 3 (`BeginRecord(29)` and the `properties.json` policy key); `Display`, `GenContent` and `StreamHandles.g.cs` are
  unchanged.
- Core.Tests 7,866 → 8,076; Analyzers.Tests 308.

Carries: the M1-17g and M1-25 ones are also in their bullets in [m1-vertical-slice.md](m1-vertical-slice.md) ("Carried
from M1-17f-2"); the Fortified, M2 and M2-05 ones have no step in that file and are held here:
- To M1-25: the gear-line display and "Parry not offered: Supple already applies" (call 23); the `GearShut` UI;
  Hailguard's policy UI and the `nonMinion` override (already carried from M1-17f-1); showing a Receive gear line
  (`averb.supple` on a Receive) as Ghost Step (call 6).
- To M1-17g: the crit cap, gear prevention, Ringed and `ArmourVerbFired`; `fightUses` reconciled with Forewarned's
  window; the armour-verb hooks (call 22); the README "AR 17.2 on the M1 data" table, with the Roll-mode cap row's M1
  mapping (M1-17's box 1). Also: Unbowed's and Adamant's `policy` reuse the 17f-2 descriptor, and `CheckPropertySetting`
  will accept a party unit's `AskMe` on them; how to decide it needs its own ruling (OQ3 covered Hailguard only).
- To the step that lands Fortified: Fortified's term in `Armour.ChargedBonus` (the charged exclusion), beside 17f-1's
  `max(Fortified, Raise)` (17f-1 call 11).
- To M2: Weave, Overlap and the once-per-round tier; slot-order ties (trinkets); cover under the charged exclusion;
  `FirstTurnPending` if mid-fight joins arrive; a real "ask me" prompt for Hailguard; `ifItChangesOutcome` for post-roll
  gear (Adamant); `GearRollModeEffectsPerAttack` read, or any value but 1 refused (call 5).
- To M2-05: the cap and the window skip on non-weapon attack rolls (call 12); Forewarned's "attack rolls" text covers
  spell attacks.

### M1-17g-1 notes for owners

M1-17g-1 ([plan](../superpowers/plans/2026-12-18-m1-17g-1-prevention.md)) is the ninth of ten PRs for M1-17 (owner
answer OQ1 of M1-17g-1 splits 17g in two). It makes the AR-51 gear-prevention step of the CO 9.2 pipeline live, with
its three M1 sources. **Ringed** (`averb.ringed`, chain shirt and chain mail): the first Bleeding each fight that would
land on the wearer does not; **Double Ring** (`prop.double_ring`, Linkmender's Shirt): Ringed twice per fight (three
times at band 3); **Unbowed** (`prop.unbowed`, Kneeguard Mail, Linkmender's Shirt, Hound-Collar Mail; 1 / 1 / 2 per
rest): Prone that would land on the wearer does not, spending a charge. The gear step (`Pipeline.Gear`) runs between the
contest and the ward, and again at the step-7 re-check; each stop spends one use and emits the new `ArmourVerbFired`,
the first emitter of `ConditionResistReason.ArmourVerb`. `fightUses` is reconciled as per-item pools, and Ringed's
`fight` key on the worn armour refills at fight start. Unbowed carries the 17f-2 automatic `policy{kind,filter}`
(`always`, `nonMinion`). The armour-verb and gear-property hooks are closed as bound labels (`GearHookBindingTests`).
The Topple preview shows Unbowed's stop, and two replay rows pin it all. One rules bump (29 → 30) and no save change.
Adamant and the crit cap are M1-17g-2.

Owner answers (delegated, each taking the recommended answer):
- OQ1 (a): M1-17g ships as 17g-1 (gear prevention: rules 30, no save change) and 17g-2 (Adamant and the crit-cap order,
  crit preview parity, the README "AR 17.2 on the M1 data" table and its guard test, Done-when boxes 1 and 2,
  close-out: rules 31, no save change). **OQ1 amends answer 34 from nine PRs to ten; the 'only save bump' clause (17f-1)
  is kept.** Recorded at answer 34 above, in [m1-vertical-slice.md](m1-vertical-slice.md#m1-17-armour-ac-and-shields)
  and on issue #20.
- OQ2 (a): a party unit's "ask me" on Unbowed and Adamant is accepted and decided as `always`, with no prompt, until
  M2, extending 17f-2's OQ3 (a) for Hailguard. `never` and `whilePoolAtLeastHalf` are accepted as for Hailguard. A
  further recorded departure from AB 7.3; one M2 carry covers a real ask-me prompt for all three.
- OQ3 (b): Unbowed and Adamant use the `nonMinion` filter, fixed in M1. This rests on a reading: AR 14.2's rows
  (AR:1651, :1653) name no filter (only Hailguard's, AR:1754, does), while AR 14.6's deferred-descriptor list
  (AR:1861-1862) attaches `nonMinion` to all three gear policies, read per item. So a minion's application or crit does
  not spend a scarce per-rest charge, and all three gear policies behave alike. Reversible (an owner FYI below).
- OQ4 (a): the crit-downgrade per-fight counter is not built in M1. Its M1-data pin is 17g-2's (`CritCapTests`); the
  counter is M2. It is recorded here because it binds Adamant.
- OQ2 and OQ3 already bind Adamant before it ships in M1-17g-2; OQ4's pin is 17g-2's (the counter is M2).

FYIs for the owner (lead's calls the delegation covers; each is player-visible):
- Call 3: Drop prone (the wearer's own ability) never spends Unbowed; a wearer's own held trigger that applies Bleeding
  or Prone to it still meets gear (a trigger action is sourced from the trigger's holder).
- Call 4: a Shove on an already-Prone wearer spends nothing; Ringed blocks a new Bleeding, not a raise of one already
  held.
- Call 5: an ally's (non-minion) Shove-to-Prone spends Unbowed; the remedy is `never`.
- Call 15: Unbowed works for an untrained, Strained or minion wearer; Ringed and Double Ring switch off with the verb.
- Call 9: a Ringed or Double Ring use spent outside a fight refills at the next fight start.
- Call 12: the Topple preview shows 0 against a charged Unbowed wearer, with a separate Unbowed line.
- OQ3 (b): a minion's Shove-to-Prone floors an Unbowed wearer and spends nothing.
- `whilePoolAtLeastHalf` behaves exactly like `always` on Unbowed's 1 / 1 / 2 pool.
- No M1 content applies Bleeding (the Mastiff's claw is M1-22), so Ringed and Double Ring are invisible in play until
  then.

Lead's calls (one line each; the plan has the detail):
1. The gear step is `Pipeline.Gear(p)`: a `StepResult` with `Stop: ArmourVerb`, the events and the spent `State` when a
   candidate fires, else `StepResult.Continue`. The pure reader `Armour.GearPreventionOf` and the spender
   `Armour.SpendGearPrevention` live in Armour.cs; the pipeline and the preview never name a gear id.
2. The step-7 re-check runs the gear step after `Blocks`, unless the application's entry skips it (an `onApply`/`onEnd`
   relation or a staged last stage, `EntryTable.Of`). Unreachable on M1 data, so pinned with a fixture transform.
3. An application of the wearer's own ability on itself never meets gear (`Entry == AbilityUse && Source.Unit ==
   Target`); a held trigger's action and a null source are unfiltered.
4. Gear prevents only a new instance: it does not fire while the target already holds the condition (`Conditions.Held`).
5. No faction gate; Ringed and Double Ring have no policy and no filter ("`fight` uses always fire", AR 14.1).
6. `fightUses` is the per-item pool, equal to per (unit, property) in M1; out of combat Forewarned reads as on, while a
   spent `fight` pool stays spent until the next fight start. Re-confirmed at M1-18. [M1-18c: equal inside a fight,
   because armour cannot change in one and every fight start refills every instance; between fights two pieces have two
   pools.]
7. The Ringed key is one counter per armour instance: `prop.double_ring` when Double Ring's signature is on, else
   `averb.ringed`. Double Ring's native `fight` pool (2 / 2 / 3) replaces Ringed's 1; `ItemPools.Refilled` gains the
   armour-verb `oncePer: fight` branch, and `averb.ringed`'s maximum of 1 is read in Armour.cs.
8. A `MonsterArmours` seam unit has no gear prevention (no instance); its Ringed `uses: 1` is carried to M1-22.
9. No combat gate: a Ringed use spent out of combat refills at the next `FightReady`. Unreachable in M1.
10. Events in order: `ItemChargeSpent`, `ArmourVerbFired(Unit, Source, ConditionId)`, then the driver's
    `ConditionResisted{ArmourVerb}`. `Source` is the spent key; there is no `result` (AR 16.3's "As built" note). It
    raises no rule event, so it is never held in a suspended frame.
11. Hooks are closed as declared labels: every `ArmourVerbHooks.Known` and `PropertyHooks.Known` id binds by id, by
    descriptor, or is pending (Adamant, M1-17g-2), pinned by `GearHookBindingTests`. No dispatch registry. This closes
    17f-2 call 22.
12. The Topple preview: the Topple line goes to chance 0 when Unbowed would fire on the paid state, and an Unbowed
    prevention line follows with the spend chance (P(hit or Floorer near miss) × P(save fails)), no parts, `Reactor`
    null. `WeaponAttack.ToppleSave` is unchanged.
13. Two replay rows, each with the hero as the wearer: an Unbowed Topple by a profiled foe, and a Ringed stop across two
    fights. Splits at command boundaries only.
14. Candidates in CO 9.2 order: the armour verb (Ringed / Double Ring), then the body armour's property (Unbowed). At
    most one exists per application in M1; Linkmender's Shirt holds both and is pinned. Slot-order ties are M2.
15. Unbowed is a property, so it survives an untrained, Strained or minion wearer; Ringed and Double Ring go off with the
    verb.
16. Ringed's condition is read from its record's `conditionsUsed`; Unbowed's is `Conditions.ProneId` (its `negates` is
    a provisional free tag until M1-22).
17. One rules bump, in Task 2; Tasks 3-5 replace the history clause. No save change: every spend is on
    `ItemInstance.Pools`, saved since version 19.
18. An id lands with its scan rows: `DoubleRingId` in Task 3, `UnbowedId` in Task 4.
19. AR 17.2's "Gear prevention" row (its M1 half) is mapped in box 1 and an AR 17.2 "As built" note; the README
    "AR 17.2 on the M1 data" table is 17g-2's. Only rule 14's 'Where' cell of the AR 17.1 table is repointed.
20. Docs that said pools are "keyed by property id" are reworded (`ItemChargeSpent`, `ItemPools` and `Refilled`, and
    `content/README.md`'s properties row).
21. `Conditions.Held` becomes `internal`, so Armour.cs reads "already holds" through the pipeline's own query.
22. Next step after merge: M1-17g-2 (Adamant, the crit cap, close-out).

Corrections:
- To the research (each in the plan): the synthesis's "filter `none`" for Unbowed is replaced by OQ3 (b) (a minion's
  Topple cannot reach Unbowed anyway, since verbs are off on a minion; the filter bites on a minion's Shove-to-Prone);
  the synthesis landed the `PropertyRules` ids too early (they move with their scan rows); its "exhaustive event-type
  test lists" do not exist (only the Godot case is needed); `GearPrevention` carries `(Armour, Pool)` only; the
  synthesis's Unbowed scenes put the wearer on an enemy, which fails the armour-slot load check, so every scene has a
  party wearer; `AssertToppleAndPush`'s save-equals-Prone asserts break on an Unbowed row and mirror Unbowed now.
- To earlier notes: the M1-13 note "the resist reason `ArmourVerb` is reserved for the gear step" is updated (it is
  emitted since M1-17g-1). The M1-17f-2 carries to M1-17g are split: gear prevention, Ringed and `ArmourVerbFired`,
  `fightUses`, the armour-verb hooks (17f-2 call 22) and the Unbowed `policy` ruling (OQ2, OQ3) are built here; the
  crit cap, Adamant's `policy` and the README "AR 17.2 on the M1 data" table go to M1-17g-2.

Rulings made while building:
- OQ1-OQ4 were delegated, and the recommended answer was taken for each. OQ3 (b) rests on the reading above (AR 14.2's
  rows name no filter; AR 14.6, AR:1861-1862, attaches `nonMinion` to all three). Cost if wrong: a minion's Shove-to-Prone (and,
  from 17g-2, a minion's crit) would spend a charge; reversible by changing the record's `filter`.
- The Unbowed preview band rows 5-7 (seeds 708-710) pin F's AC to 6, and row 6 (709) is Frail. On the verbatim seeds
  the attacks missed or the save passed, so the rows did not reach a spend. These are gates, not draws, so no seed moves
  (Task 5). Row 709 is the pre-spent row: F's charge is already spent, so its failed save floors F and spends nothing;
  710 is the Bonebreaker Floorer near miss under auto-fail.
- Unbowed's policy switch copies `HailguardOf`'s (two copies in Armour.cs, as the plan placed them; Task 4). Carried to
  M1-17g-2: extract a shared helper when Adamant adds a third copy (built: `Armour.GearPolicyFires`, M1-17g-2 Task 1).

Behaviour changes:
- In M1 play: a failed Topple save (or a Floorer near miss, or an auto-failed save) against an Unbowed wearer with a
  charge does not floor it, and spends one charge; a passed save spends nothing; a won Shove-to-Prone against an
  Unbowed wearer likewise, unless the shover is a minion (OQ3 (b)); Drop prone (the wearer's own ability) is never
  stopped, and a Prone wearer spends nothing; `SetReactionPolicy(unit, "prop.unbowed", mode)` is accepted (it was
  `NotAReaction`), and "ask me" acts as `always`; the Topple preview line against a charged Unbowed wearer shows chance
  0, followed by an Unbowed line; Ringed and Double Ring are live, but no M1 content applies Bleeding, so players do not
  see them yet.
- On fixtures: any Bleeding that would land on a trained, unstrained, non-minion chain wearer is stopped once per fight
  (Double Ring 2 / 2 / 3).
- Saves: none. A save written by M1-17f-2 loads.

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty` (was `..._twenty_nine`): 29 → 30;
  `ArmourVerbTests.Ringed_is_inert_until_M1_17g` → `Ringed_stops_the_first_Bleeding_each_fight` and
  `ArmourPropertyInertTests.Unbowed_is_inert_until_M1_17g` → `Unbowed_stops_Prone_and_spends_a_charge`, each flipped.
- Counts: `ArmourPropertyInertTests.Gear_records_have_no_reader_until_their_live_PR` 3 → 1 row (`prop.double_ring` and
  `prop.unbowed` dropped; `prop.adamant` stays for 17g-2); `WeaponPreviewTests.Preview_equals_resolution` 1,396 → 1,399
  (+3 `VerbRows`, the Unbowed band, seeds 708-710); `Opportunity_preview_equals_resolution` (232),
  `Receive_preview_equals_resolution` (88) and `Floorer_preview_is_exact` (18) unchanged.
- New tests in existing classes: `ItemPoolTests` +1 theory (3 rows); `ReactionTests` +1 theory
  (`Unbowed_setting_rows`, 8 rows) and +1 fact; `WeaponPreviewTests` +1 (`The_Unbowed_band_rows_have_their_lines`);
  `ReactionReplayTests` +2 (`An_Unbowed_Topple_replays_identically`, `A_Ringed_stop_replays_across_two_fights`).
- New files: `RingedTests` (19), `UnbowedTests` (22) and `GearHookBindingTests` (1).
- Re-pinned (count unchanged): `ArchitectureTests.Only_SignatureOn_reads_an_averb_signature` (`guarded` is
  `["DoubleRingId", "GhostStepId", "LowStanceId"]`, plus a Double Ring `Single`);
  `ArmourPropertyRecordTests.The_descriptors_match_AR_14` (Double Ring's pool and bands; Unbowed's `Policy`);
  `ArmourPropertyInertTests.The_source_scan_finds_the_live_readers` (+2 asserts);
  `PropertyRecordTests.The_charge_records_declare_their_pools` (`prop.double_ring` joins `holders`); the
  `WeaponPreviewTests` Topple harness (`AssertToppleLine`, `AssertToppleAndPush` and the per-line switch read the
  Unbowed line); the `ArmourVerbTests` and `ArmourPropertyInertTests` class docs and the scan comment.
- Deleted: none.
- Unchanged and still green: `Every_M1_property_loads` (52); the 17f-2 gear band (700-707); the golden digests and
  replays (no content kit, Sim scene or Godot scene wears armour, and no M1 content applies Bleeding).

Versions and evidence:
- Rules version 30 (the history line names the gear step and its re-check, Ringed, Double Ring and Unbowed, the
  per-armour fight key, the automatic policy, the self-ability and already-held exclusions, `ArmourVerbFired` and the
  Topple preview's stop). Save version 21, unchanged; `GenVersion` 1. `ContentHashes.g.cs` `Manifest` was regenerated
  in Task 3 (Double Ring's pool and bands) and Task 4 (Unbowed's policy); `Display`, `GenContent` and
  `StreamHandles.g.cs` are unchanged.
- Core.Tests 8,076 → 8,134; Analyzers.Tests 308.

Carries: the M1-17g-2, M1-18, M1-22, M1-23 and M1-25 ones are also in their bullets in
[m1-vertical-slice.md](m1-vertical-slice.md) ("Carried from M1-17g-1"); the M2 ones have no step in that file and are
held here:
- To M1-17g-2 (**built** in M1-17g-2): Adamant with OQ2 (a) and OQ3 (b) as recorded here (`policy {always,
  nonMinion}`; flip `ReactionTests.Unbowed_setting_rows`' `prop.adamant` row; `GearHookBindingTests`' pending row → by
  id; the last `Unread` row); a shared policy-switch helper once Adamant adds a third copy beside `HailguardOf` and
  Unbowed's; the crit-cap order and OQ4's M1-data pin; crit preview parity; the README "AR 17.2 on the M1 data" table
  (absorbing box 1's 17e, 17f-2 and 17g-1 mappings); boxes 1 and 2; close-out.
- To M1-25: the display of `ArmourVerbFired` and `ConditionResisted{ArmourVerb}`; the `prevention` preview hint and
  "will prevent" lines for Ringed and Unbowed (on Shove-to-Prone too, whose preview shows only the contest); the spent
  state of Ringed, Double Ring and Unbowed on the gear line; Unbowed's policy UI (with Hailguard's) and a player filter
  override.
- To M1-22: the `MonsterArmours` seam's Ringed `uses: 1` (AR 8.1 rule 5; call 8); the first Bleeding source (the
  Mastiff), and with it Ringed on the monster gear line (AR 6.4).
- To M1-23: AI candidate scoring reads the Topple preview's Unbowed line and gear spent-state (AR-25).
- To M1-18: the short rest refills Unbowed's `rest` pool (the reader is built, `ItemPools.Refilled`); when armour
  changes at rest open (Inventory.cs:176-178), re-confirm that per item equals per (unit, property) for `fight` pools
  (call 6). [Re-confirmed in M1-18c, inside a fight: `ArmourChangeStateTests.Two_Ringed_mails_give_one_stop_in_a_fight`.]
- To M2: the ward step's "no ward spent" half; trinket prevention (`TrinketPropertyFired`,
  `ConditionResistReason.TrinketProperty`, the per-round limits) and ally preventions; a real ask-me prompt for
  Hailguard, Unbowed and Adamant; `ifItChangesOutcome` for post-roll gear (Unbowed after a save); slot-order ties
  between gear candidates; tag immunity (step 2, before gear).

### M1-17g-2 notes for owners

M1-17g-2 ([plan](../superpowers/plans/2026-12-19-m1-17g-2-close.md)) is the last of ten PRs for M1-17 (answer 34 as
amended by OQ1 (a) of M1-17g-1). It makes **Adamant** (`prop.adamant`; Ironwood Vest, Hound-Collar Mail; 1 / 1 / 2 per
rest) live at W 7.5 step 6 (AR 8.1 rule 7, its M1 step 3): a critical hit against a wearer with a charge left becomes a
normal hit (it still hits; its dice are not doubled) and spends one charge. Around it, one shared policy switch
(`Armour.GearPolicyFires`) now serves Hailguard, Unbowed and Adamant; the weapon preview folds a guarded crit and shows
an Adamant line; one replay row pins a suspended Adamant crit; and the README "AR 17.2 on the M1 data" table maps AR
17.2 clause by clause, guarded by `AR172TableTests`. Answer 34's "crit cap" ships as the rule-7 order
(`Armour.CritDowngraders`) plus OQ4 (a)'s M1-data pin (`CritCapTests`); the per-fight counter is M2. One rules bump
(30 → 31) and no save change. Done-when boxes 1 and 2 are ticked, and M1-17 is complete.

Owner answers (recorded in M1-17g-1 and applied here; delegated, each taking the recommended answer):
- OQ2 (a): "ask me" on Adamant is accepted and decided as `always`, with no prompt, until M2.
- OQ3 (b): Adamant's policy is `{"kind": "always", "filter": "nonMinion"}`: a minion's crit neither meets nor spends
  it.
- OQ4 (a): no `critDowngradesThisFight` counter in M1. The cap is held by an M1-data pin (`CritCapTests`), and the
  at-cap rows ("no Adamant charge at the cap", "the third downgrade refused") are named M2 deferrals.

FYIs for the owner (lead's calls the delegation covers; each is player-visible):
- In M1 the guard is felt only as an enemy crit on the hero: only a party unit can wear armour in a loadable state, and
  seam monsters get no guard. One charge per rest at levels 1-3 (two only at band 3).
- A minion's crit neither meets nor spends it (OQ3 (b)).
- A non-minion ally's crit spends it: there is no faction gate; the remedy is `never`.
- A Raised, untrained, Strained or minion wearer still downgrades (Adamant is a property, not a verb).
- "Ask me" acts as `always`, and `whilePoolAtLeastHalf` equals `always` on the 1 / 1 / 2 pool.
- The preview's Adamant line and the Str/Dex valuation (call 7) matter only for friendly fire and M1-23's scoring.
- A downgraded natural 20 on a Skewer primary still auto-hits the second unit (call 10).
- A natural 20 with nothing to double still spends a charge (call 21).
- The cap is not counted, because M1 data cannot reach it (pinned by `CritCapTests`). The at-cap rows may stay
  unreachable in M2 too: Proof is plate's verb, Adamant is "not plate", and a unit wears one body armour.
- Fortified is Later (CO:2805), so no M1 step lands it.

Lead's calls (one line each; the plan has the detail):
1. Decide in the plan, apply at step 6, spend at the landing: `AttackPlan.CritGuard` is read once in `Plan`;
   `WeaponAttack.AtStepSix` downgrades in `Struck`, in `ContinueOnHit` after its `Replan`, and in `CleaveStruck`;
   `Resolution.CritGuardSpent` spends in `LandWeapon` after `RecordAttackFacts` and in `CleaveStruck`. Weapon attacks
   only; the non-weapon `Decide` path is M2-05.
2. `CritGuard(Armour, Pool)` is a distinct record; `GearPrevention` and `SpendGearPrevention` stay the CO 9.2 step's.
3. The sources are an explicit code list in rule-7 order, `Armour.CritDowngraders = [PropertyRules.AdamantId]`: not
   `effectKinds`, not the hook, not name matching.
4. `GearPolicyFires` is private in Armour.cs, with three callers (`HailguardOf`, Unbowed's branch, `CritGuardOf`); it
   returns false for a record with no policy.
5. No new event: the marker is `ItemChargeSpent` on the guard's pool plus `AttackRolled{Crit: false}`; no Godot case.
6. `ReadPolicy`'s and `CheckSetting`'s `ifItChangesOutcome` texts stay: the guard is decided before the roll, in the
   plan.
7. `ChoiceValue`/`Value` share the guard: a guarded crit term is 0 (W 6.2's "highest expected damage").
8. The preview's Adamant line is `VerbPreview(guard.Pool, null, P(natural 20), [], 0)`, after the window lines and
   before Graze; a Cleave second is folded with no line; Skewer is unchanged.
9. A downgrade rolls n dice, not 2n; later draws shift deterministically.
10. A downgraded natural 20 on a Skewer primary still auto-hits the second unit (it reads the face, not `Crit`).
11. The OQ4 pin is a test (`CritCapTests`), not a `content.AR171` check; no unread-tuning source scan.
12. Crit preview parity: band rows 711-716, one OA row, one Receive row, `AssertCritGuardParity` in all three
    harnesses, a `case PropertyRules.AdamantId:` odds arm, and the Cleave brute force folding a guarded second.
13. The replay splits at a Parry-ask frame with an enemy attacker; `A_Forewarned_strike_replays_identically`'s
    predicate is tightened to a seed where Forewarned's disadvantage turned a hit into a miss.
14. The `Unread` theory is deleted and `GearHookBindingTests` drops its `Pending` kind.
15. One copy of the AR 17.2 mapping: the 5-column README table, with box 1 cut to a pointer; `AR172TableTests`
    resolves every name.
16. Fortified is relabelled "Later (CO:2805)", and "no crit rider" is an M2 deferral.
17. Ghost Step's rule-14 evidence is indirect (`HailguardTests.Ghost_Step_outranks_Hailguard_on_a_Receive`, the
    ghost-step row of `RollModeCapTests.The_charged_exclusion_suppresses_gear`, the `ArmourVerbTests.Supple_rows`
    control); no new fact.
18. Box 1 ticks with M2 or Later deferrals only (Implements' "17.2 (M1 rows)" and open-questions ruling 6); clauses
    6.3 and 6.4 cite owner answer OQ4 (a).
19. The M1-17 carries stay in the README notes, listed once below; nothing moves into `m2-full-run.md` or
    `m4-breadth.md`.
20. OQ3 (b) overrides the research's "filter none": `CritGuardOf` applies `Reactions.Filtered` through
    `GearPolicyFires`.
21. A natural 20 with nothing to double still spends a charge (`A_natural_20_with_nothing_to_double_still_spends`).
22. Next step after merge: M1-18 (Healing, rests and supply).

Corrections to the research (each in the plan):
- The vest twin in `RollModeCapTests.ChoiceValue_reads_the_gear_Plan_reads` breaks under call 7, and no
  resolution-side sweep can find it; it is re-pinned with F's Adamant spent, and the sweep gained a `CritGuardOf` pass.
- The research's `GearPrevention? CritGuard` is replaced by the distinct `CritGuard`; the `GearPrevention` doc keeps
  its CO 9.2 meaning.
- "+6 `Adamant_setting_rows`" is net +5: `Unbowed_setting_rows`' `prop.adamant` row is deleted, not flipped.
- The band rows need more than a `StateSeed` column: `GearBand` gains `StateSeed`, `MinionH` and `Adamant`, with
  band-only gearRoll 8 and 9; row 714 asserts only the guard (a minion H turns off H's verb lines too).
- The research's player FYIs overstated what M1 shows: in M1 the guard is felt only as an enemy crit on the hero.
- Citations were corrected at HEAD; the "move the carries", the AR171 regex tightening and an M1-22 "seam monsters get
  no Adamant" carry are out (the 17g-1 seam carry covers the last).

Rulings made while building:
- `AdamantTests.Adamant_policy_rows`' "ask me" row swaps the cast: F is a party hero in the vest and H a foe.
  `GameState.Create` refuses "ask me" on an enemy unit, so this is M1's real OQ2 (a) case; the other rows keep F an
  enemy wearer, in memory only. Cost if wrong: none.
- The crit preview band rows 711-716 all use state seed 6 (the first combat d20 is 20), found once by a bounded search;
  no existing seed moved and no gate-only ruling was needed.
- `CritCapTests`' sum helper takes a `ContentSet`, because `RulesContext` exposes no property list. The
  `ReactionAcBonusesPerAttack` doc now says the one-bonus-per-attack rule is structural in M1: `Reactions.Window`
  closes on the first reaction that fires. Cost if wrong: none.
- `A_Forewarned_strike_replays_identically`'s seed moved from 1 to 3 under the tightened predicate (the plain die would
  have hit).

Behaviour changes:
- In M1 play: a natural 20 by a non-minion against the hero in the Ironwood Vest or Hound-Collar Mail with a charge
  left hits with normal dice, shows `AttackRolled{Crit: false}`, and spends one charge (one per rest at levels 1-3). A
  minion's natural 20 still doubles and spends nothing. `SetReactionPolicy(unit, "prop.adamant", mode)` is accepted
  (it was `NotAReaction`); "ask me" acts as `always`.
- In the preview, against a charged wearer (seen in M1 only in friendly-fire previews and, from M1-23, AI scoring):
  the expected damage counts a natural 20 as a normal hit; an Adamant line shows the spend chance; the hit chance is
  unchanged.
- The Str/Dex ability choice values a guarded crit as a normal hit (call 7).
- Saves: none. A save written by M1-17g-1 loads.

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty` → `..._thirty_one`: 30 → 31.
- Deleted: `ArmourPropertyInertTests.Gear_records_have_no_reader_until_their_live_PR` and its `Unread` data (1 row);
  `ReactionTests.Unbowed_setting_rows`' `prop.adamant` row and its pin comment; `GearHookBindingTests.Pending` and its
  `case` (no count change).
- Counts: `WeaponPreviewTests.Preview_equals_resolution` 1,399 → 1,405 (+6 `VerbRows`, rows 711-716);
  `Opportunity_preview_equals_resolution` 232 → 240; `Receive_preview_equals_resolution` 88 → 96;
  `ReactionTests.Unbowed_setting_rows` 8 → 7 rows; `Floorer_preview_is_exact` (18) unchanged.
- New tests in existing classes: `ReactionTests` +1 theory (`Adamant_setting_rows`, 6 rows) and +1 fact
  (`Mode_reads_Adamants_policy`); `ArmourPropertyInertTests` +1 (`Adamant_turns_a_crit_into_a_hit_and_spends_a_charge`);
  `WeaponPreviewTests` +2 (`The_Adamant_band_rows_have_their_lines`, `Cleave_preview_folds_a_guarded_second`);
  `ReactionReplayTests` +1 (`An_Adamant_crit_replays_identically`).
- New files: `AdamantTests` (23), `CritCapTests` (2) and `AR172TableTests` (2).
- Re-pinned (count unchanged): `RollModeCapTests.ChoiceValue_reads_the_gear_Plan_reads` (F's Adamant spent);
  `ArmourPropertyRecordTests.The_descriptors_match_AR_14` (Adamant's `Policy`);
  `ArmourPropertyInertTests.The_source_scan_finds_the_live_readers` (+1 assert) and the class docs;
  `GearHookBindingTests`' Adamant row (by id) and class doc; the `Weapon_preview_odds_are_exact` switch and brute
  recompute; `ReactionReplayTests.A_Forewarned_strike_replays_identically`'s predicate (seed 1 → 3).
- Unchanged and still green: the golden digests, Sim scenes and Godot scenes (none wears armour);
  `Every_M1_property_loads` (52); `ArchitectureTests` (`guarded` stays `["DoubleRingId", "GhostStepId",
  "LowStanceId"]`); `PropertyRecordTests`' "nothing to judge" substring.

Versions and evidence:
- Rules version 31 (the history line names Adamant's downgrade and spend, its automatic `nonMinion` policy, the ability
  choice's valuation and the preview fold and line). Save version 21, unchanged; `GenVersion` 1. `ContentHashes.g.cs`
  `Manifest` was regenerated in Task 2 (Adamant's policy); `Display`, `GenContent` and `StreamHandles.g.cs` are
  unchanged.
- Core.Tests 8,134 → 8,192; Analyzers.Tests 308.

Carries: the M1-18, M1-23, M1-25 and M1-34 ones are also in their bullets in
[m1-vertical-slice.md](m1-vertical-slice.md) ("Carried from M1-17g-2"):
- To M1-18: the short rest refills Adamant's `rest` pool beside Unbowed's. When armour changes at rest open
  (Inventory.cs:176-178), re-confirm that no rest runs while `CombatActive` and that `CritCapTests`' argument still
  holds. [Re-confirmed in M1-18c:
  `ArmourChangeStateTests.No_command_brings_in_a_second_armours_charges_during_a_fight`.]
- To M1-23: AI scoring reads the Adamant-folded expected damage and the spent state.
- To M1-25: the Adamant line and its spent state; Adamant's policy UI (with Hailguard's and Unbowed's) and the
  `nonMinion` override; a Cleave-second Adamant line.
- To M1-34: the AB 8.3 party-knowledge filter for an enemy's gear lines (moot in M1).

M1-17 carries forward (the M2, M2-05 and Later carries of M1-17 held only in README notes, listed once and grouped;
lead's call 19):
- To M2-03, owner question: build `critDowngradesThisFight` (reading `CritDowngradeCapPerFight`; a save bump) with "no
  Adamant charge at the cap" and "the third downgrade refused", or keep and extend `CritCapTests`' pin.
- To M2: Proof and Twice-Proof before Adamant; crit riders under a downgrade; post-roll `ifItChangesOutcome` for gear
  (Adamant, Unbowed after a save; a downgrade rolls n dice, not 2n, so a post-roll decision shifts later draws in a
  replay); a real ask-me prompt for Hailguard, Unbowed and Adamant; piercing in a replay row; Weave, Overlap and the
  once-per-round tier; slot-order ties; cover under the charged exclusion; `FirstTurnPending` with mid-fight joins;
  `GearRollModeEffectsPerAttack` read or refused; "no ward spent"; trinket and ally prevention; tag immunity.
- To M2-05: the crit downgrade, the roll-mode cap and the window skip on non-weapon attack rolls; Forewarned's "attack
  rolls" text covers spell attacks (17f-2 call 12).
- To Later (Fortified, CO:2805): Fortified's free uncounted downgrade, `max(Fortified, Raise)` (17f-1 call 11) and
  Fortified's `ChargedBonus` term.
- To the first record that applies Prone on a save (17f-1, no step named): Sure-Footed's save advantage at the
  ability-save sites.

M1-17 Done-when check:
- Box 1 is ticked: every AR 17.2 clause is a built test or an M2 or Later deferral in the
  [AR 17.2 table](#ar-172-on-the-m1-data), and `AR172TableTests` resolves every name. The justification is Implements'
  "17.2 (M1 rows)" and open-questions ruling 6; clauses 6.3 and 6.4 cite owner answer OQ4 (a).
- Box 2 is ticked: rule 11 was built in M1-17d-1, and rule 14's property half is complete with Adamant.
  `GearHookBindingTests` has no pending row and the `Unread` theory is gone. Ghost Step's evidence is indirect (call
  17). The [AR 17.1 table](#ar-171-on-the-m1-data)'s remaining named deferrals (M1-19 [built in M1-19a], M1-22, M1-23,
  M1-35, M1-38, M2 and Later) stay: rules 4, 5, 6, 8, 13 (its affix, profile and awareness halves), 14 (the simulator rate), 15 and 19,
  part of 16, and the deferral half of 10; rules 7 and 17 are M2, part of 16 is M2 and rule 9 is Later. They are outside the box's
  own scope (rules 11 and 14's property half are owned inside M1-17), as the W 21.1 box was ticked with M1-22
  deferrals. This differs from the M1-16 box 1 case, whose carry lay inside its own scope.
- Nothing from M1-17 blocks M1-18. Next step after merge: M1-18 (Healing, rests and supply), call 22.

### M1-18a notes for owners

M1-18a ([plan](../superpowers/plans/2026-12-23-m1-18a-drinking.md)) is the first of three PRs for M1-18 (lead's call 1).
A party unit can drink a Healing Potion from its own belt, in and out of combat, and heals exactly its Recovery (CN
7.2). In combat the drink costs the bonus action; out of combat it takes one tick. One new command (`DrinkCommand`, logged
as `drink`) runs through one new file (`Drinking`: check, resolve and preview). Items change only through two new folded
events, `ItemUsed` and `ItemDestroyed{usedUp}`, and HP only through `Healing.Gain`, which now reports every heal as
`HealApplied` and refuses an ended run. What a potion does is data: a `use` block on its item record. One rules bump
(31 → 32) and one save bump (21 → 22). M1-18's Done-when box 1 is ticked; boxes 2 and 3 are M1-18b's.

Owner answers:
- OQ1 (a): a unit at full HP may not drink. The refusal is `FullHealth`, "Already at full health". The check reads the
  stored state, so a Bleeding unit at full HP out of combat is refused too, although Bleeding would hurt it at the start
  of that tick.
- OQ2 (a), for M1-18c and recorded here: after a rest completes, armour may change until the party's next tick or a
  fight. The text that favoured option (b) is AB 11.4 (AB:1055): "A short rest is one screen with one confirmation."

FYIs for the owner (no answer needed):
- A Bleeding unit at full HP out of combat is refused (OQ1 (a) reads the stored state).
- Drinking when only slightly hurt is allowed. The excess is wasted and reported as overheal.
- An out-of-combat drink takes a tick, and Bleeding ticks before the heal.
- Even out of combat a hero drinks only from its own belt. The party view moves a potion there for free.
- No real run has a potion until M1-19's kit, so nothing changes in the demo. Supply does not exist until M1-18b, and a
  real run starts with none until M1-19. [M1-19c: a run start gives 2 supply and the kit's 2 potions; the demo has neither until M1-25.]
- Saves and command logs written before this PR are refused.
- For the next two PRs: a rest with nothing to regain will be allowed; until M1-35 any living enemy in line of sight
  blocks a rest; an interrupted rest keeps its elapsed ticks.

Lead's calls (one line each; the plan has the detail):
1. M1-18 ships as three PRs: 18a drinking (rules 32, save 22, box 1), 18b supply and the short rest (33 / 23, boxes 2
   and 3), 18c armour at a rest and the close-out (34 / 24).
2. `DrinkCommand` targets the drinker only. Administer and throw get their own commands in M2.
3. Out of combat a drink takes one tick, and the potion must still be on the drinker's own belt.
4. A new reason, `NotOnBelt`: the item is in a pack, in a hand, on the ground or on an ally's belt.
5. `Healing.Gain` raises `HealApplied` for every heal, a heal of 0 included. M1-21's level-up HP is not a `HealApplied`
   source (DH 7.4).
6. `Healing.Gain` throws on an ended run, as `Harm.Deal` does. This settles M1-13a's carry (plan call 11 there).
7. Using up a stack is a from-only transition table (`Transitions.AllowsAt`), because "deleted" is not a location.
8. In M1 `use.effect` is written inline on the item; CN 18.3's `use.ability` form arrives in M2. `permille` names a
   tuning key, never a number.
9. The save version rises although only the command log changes: snapshots and logs share `Snapshot.CurrentVersion`, so
   an older build fails with a version error, not with "unknown command type".
10. The SRD fields (`srd?`, `srdSource?`, `adapted?`) go on the item record, checked by the existing
    `content.W211.SrdSource`. On `family.potion` they would mark every later potion as SRD-derived, original ones
    included.
11. The SRD check that CN 17 asks for is done: read on 2026-12-23 from the official SRD 5.2.1 PDF, p. 99, Adventuring
    Gear, "Potion of Healing" (a Bonus Action to drink it or to administer it within 5 feet; 2d4 + 2). The name and the
    bonus action match. Healing Recovery with no roll is our adaptation. `CREDITS.md` names the potion.

Corrections to the research (each in the plan):
- Two more tests moved than expected: `ItemPropertiesTests.Properties_on_a_non_weapon_are_refused` and
  `GearItemPropertyTests.A_non_gear_item_with_a_base_properties_or_signature_is_refused` both edited the potion's line by
  its ending, which moved when the line gained `use`.
- A test row's constant text cannot hold the save version's number, so the version sweep uses a text token (`SaveText`).
  A save bump now edits one pin (in M1-18a `PersistenceTests.The_save_version_is_twenty_two`; each bump renames it) and
  adds one older-version row.

Rulings made while building:
- `DrinkCommandTests.A_drink_the_turn_start_steps_make_invalid_is_refused_and_costs_nothing` is kept. A tick checks the
  drink again after its turn-start steps. Shipped M1 content cannot reach a refusal there, but any later turn-start
  trigger can. The test uses a fixture trait. Cost if wrong: one spare test.
- Box 1's test was proved by a mutation: adding the Medicine rest bonus to the heal fails exactly the four
  Medicine-trained rows of `DrinkingTests.A_potion_heals_exactly_Recovery`.

Behaviour changes:
- `drink` exists. Its refusals, first reason wins: `RunEnded`, `DecisionPending`, `UnknownItem`, `UnknownUnit`,
  `InvalidTarget` (not a party unit, below 1 HP, or an item with no use), `NotOnBelt`; then in combat `NotYourTurn`,
  `BonusActionDenied`, `NoBonusActionLeft`, or out of combat `BonusActionDenied`; then `FullHealth`. A refusal costs
  nothing.
- In combat a drink does not close an open Attack action (AB 7.1).
- Out of combat the tick's turn-start steps run first: Bleeding ticks, then the heal, then Bleeding ends. The preview
  (`Drinking.Preview`) shows the numbers before that damage.
- The last dose removes the stack and frees the belt slot.
- Saves and logs of version 21 are refused (M1 practice; migration is M2).

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty_one` → `..._thirty_two`: 31 → 32.
- Re-pinned (count unchanged; each heal now reports `HealApplied`): `CureTests.Any_HP_gain_ends_heal_cured_instances_Cured`,
  `CureTests.A_heal_that_gains_nothing_leaves_them` and `CatalogueTests.A_hit_point_gain_ends_Bleeding_Cured`.
- Deleted: the `use` row of `ItemContentTests.An_item_with_a_later_field_is_refused`, since `use` now loads.
- New files: `DrinkingTests` (41), `DrinkCommandTests` (21), `CommandCoverageTests` (1: each of the 16 command types has a
  log sample) and `EventCoverageTests` (1: each of the 51 event types is folded or listed as not folded).
- New in existing classes: `CommandLogTests` +13, `InventoryFoldTests` +12, `CureTests` +3, `PersistenceTests` +3,
  `CreditsTests`, `W211CheckTests`, `TransitionTableTests` and `ReactionReplayTests` +1 each. `ItemContentTests` is a net
  +35.
- The random item harness (`InventoryReplayTests`) drinks too, with no new test case: one tick out of combat, no draw, and
  one dose per `ItemUsed`. It must reach a drink in combat, out of combat and by the ally.

Versions and evidence:
- Rules version 32, save version 22, `GenVersion` 1. `ContentHashes.g.cs`: `Manifest` and `Display` moved; `GenContent`
  and `StreamHandles.g.cs` did not.
- Core.Tests 8,192 → 8,326 (by task: 8,196, 8,199, 8,236, 8,249, 8,288, 8,313, 8,316; the final review's fixes 8,326);
  Analyzers.Tests 308.

Carries: each is also in its step in [m1-vertical-slice.md](m1-vertical-slice.md) or [m2-full-run.md](m2-full-run.md)
("Carried from M1-18a"):
- To M1-18b and M1-18c: their designs, in full, under
  [M1-18](m1-vertical-slice.md#m1-18-healing-rests-and-supply).
- To M1-19: the kit creates its potions and armour in place; the starting supply. [built in M1-19c]
- To M1-20: Patch Up's own `HealSource`. [M1-20b: built as the shared `HealSource.Ability`, not Patch Up's own, since a
  gear grant's heal acts too; `AbilityUsed.AbilityId` names the ability (plan call 10)]
- To M1-21: the level-up HP ends heal-cured conditions without reporting a heal. [built in M1-21f]
- To M1-23, a question: should enemies' item pools refill at the party's rest? [No: the specs settle it; see the M1-18b
  notes.]
- To M1-25: the Drink button, the heal preview and the displays of the three new events.
- To M1-33: found supply; "per item equals per (unit, property)" for `rest` pools once Equip now exists.
- To M1-35: the real awareness rule in place of M1-18b's stand-in, and an interrupted-rest replay.
- To M1-37: the rest screen, the armour panel and supply on the party bar.
- To M2-02, M2-03, M2-10 and M2-20: Downed units and healing blocks; Administer, throwing and Hand over; monsters that
  drink; selling and bartering.

M1-18 Done-when check:
- Box 1 is ticked: `DrinkingTests.A_potion_heals_exactly_Recovery` heals exactly Recovery at levels 1, 3, 5 and 10, with
  and without Medicine training.
- Boxes 2 (replay across a rest) and 3 (an interrupted rest) stay open for M1-18b, which builds the rest.
- Next step after merge: M1-18b (supply and the short rest).

### M1-18b notes for owners

M1-18b ([plan](../superpowers/plans/2026-12-23-m1-18b-short-rest.md)) is the second of three PRs for M1-18. The party
can spend 1 supply on a short rest of 20 ticks. When it completes, every living member heals its Recovery plus the
party's best Medicine bonus, and `rest` pools refill, on units and on items. If an enemy comes into view or a fight
begins, the rest stops: no supply is spent and nothing is gained. There is one new command (`ShortRestCommand`, logged
as `shortRest`) and one new number in the saved state (supply). One rules bump (32 → 33) and one save bump (22 → 23).
M1-18's Done-when boxes 2 and 3 are ticked. M1-18 stays open for M1-18c.

Owner answers: none was needed. OQ2 (a) of M1-18a (armour may change after a completed rest) is built in M1-18c.

FYIs for the owner (no answer needed):
- A real run has 0 supply until M1-19 hands out the starting 2, so every rest there is refused and the demo does not
  change. [M1-19c: a run start gives 2 supply and the kit's 2 potions; the demo has neither until M1-25.]
- A rest with nothing to regain is allowed, and it spends the supply.
- Until M1-35, any living enemy in line of sight of any living party member blocks a rest, at any distance, even if the
  party is Hidden.
- An enemy that comes into view interrupts the rest, on tick 20 too. No fight starts by itself: that is M1-35's.
- An interrupted rest keeps the ticks that passed and what they did, such as Bleeding damage and expired conditions.
- The preview shows the numbers before any damage the ticks do. Example: a hero at 5 HP with Bleeding 1 is shown 15 and
  ends at 12.
- A rest refills the `rest` pools of every item, on the ground and in enemy hands too, as a fight's start does for
  `fight` pools. For enemies the specs say otherwise: a monster's pool becomes a number of uses for its whole life,
  never refilled (weapons design 15.2, AB 12.1, enemies design change W-5). No M1 path reaches the difference, because
  a fight ends only when no enemy is left. M1-23 excludes enemy-held items from both refills.
- Saves and command logs written before this PR are refused.

Lead's calls (one line each; the plan has the detail):
1. What a rest gives was built before the command, so no commit has a rest that passes time and gives nothing.
2. The save version rose with the supply field, the rules version with the command. The `shortRest` log line shares
   save version 23.
3. `Rests.Preview` is added; the carried design had only the check. It shows each member's HP after and the supply
   left. It never plays the ticks out, because from M1-35 that would reveal patrols.
4. A fight that begins and is won inside one tick still interrupts, so the rest also compares the fight count.
5. `RestInterrupted` reports whole ticks passed. It can be 0, when a fight begins in the first tick's turn-start steps.
6. The two new reasons belong to the ability model (doc `ab`), which owns the rest and supply.
7. The tick split is tested against a tick written out separately in the tests (`TickReference`), because a real wait
   move runs the same code as a rest tick.

Corrections to the research (the carried design):
- It read "a fight began" from the fight being active. That misses a fight already won (call 4).
- Its comparison with 20 real wait moves is not an independent check, for the reason in call 7. Both comparisons are
  kept.
- Its refusal list left out `RunEnded` and `DecisionPending`. The check returns both first, so a caller other than the
  engine gets the same answer.

Rulings made while building:
- `Awareness.AnyHostileAware` and `AbilityUse.SeenByEnemy` (Hide's check) contain the same loop. It stays duplicated
  until M1-35, which replaces the first; sharing it would tie Hide to a stand-in. Cost if wrong: one repeated loop.
- Three tests were added beyond the plan:
  - `RestsTests.A_hidden_member_in_view_still_blocks` pins that Hidden is ignored for now.
  - `RestsTests.An_untrained_member_adds_nothing`: the planned row could not notice a missing training check, because
    an untrained member's bonus is already 0. This test gives that member a bonus from an effect.
  - `ShortRestCommandTests.A_fight_the_completion_starts_is_settled`: without it, no test noticed when the settle step
    after the completion was removed.
- Two deliberate faults failed no test, because neither can change a result:
  - Awareness without its "is a party member" filter: with two factions and a line of sight that is the same both ways,
    the same pairs are found.
  - The interruption check without "a fight is active": no fight is active when a rest starts, and every fight start
    raises the fight count, which is also checked. Both checks stay.
- The rest refill keeps covering every item instance, as the fight refill does, and M1-23 narrows both. Cost if wrong:
  M1-23 changes one filter it must write anyway.
- The tests pin that a spent item on the ground refills. They do not pin an enemy-held one, because M1-23 will change
  that. Cost if wrong: the enemy-held refill stays untested until then.
- The final review covered the whole branch in four areas and found no bugs; its one important finding, the patrol
  warning carried to M1-35 instead of M2-22, is fixed, with the minor ones.

Behaviour changes:
- `shortRest` exists. Its refusals, first reason wins: `RunEnded`, `DecisionPending`, `InCombat`, `HostileAware` ("An
  enemy can see you"), `NoSupply` ("No supply"). A refusal costs nothing.
- A completed rest, in order: the ticks, 1 supply spent, the heals in unit order, the `rest` pools, `RestCompleted`. A
  heal ends the conditions that a heal cures, such as Bleeding.
- The limit of 64 trigger firings applies to each tick of a rest and to its completion, not to the whole rest. For
  every other command it is unchanged.
- `items/inventory.json` gains `supplyCap` 3 and `supplyStart` 2. A save with more supply than the cap loads and keeps
  it.
- Every other command behaves as before.
- Saves and logs of version 22 are refused (M1 practice; migration is M2).

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty_two` → `..._thirty_three`: 32 → 33;
  `PersistenceTests.The_save_version_is_twenty_two` → `..._twenty_three`: 22 → 23; and
  `ItemModelTests.A_new_state_has_no_items_next_id_1_coin_0_and_every_unit_on_set_A`, which now says `supply_0` too.
- Re-pinned, because a save now ends with `supply`: three rows of `ItemPersistenceTests` and
  `TurnIdTests.TurnId_round_trips_and_reaches_the_digest`.
- Extended lists: `CommandCoverageTests` (16 → 17 command types), `EventCoverageTests` (51 → 54 event types) and the
  item event list of `InventoryFoldTests`.
- New files: `RestsTests` (39), `ShortRestCommandTests` (22), `SupplyTests` (6) and `TickSplitTests` (6), with the
  helpers `RestFixtures` and `TickReference`.
- New in existing classes: `CommandLogTests` +13, `ItemContentTests` +6, `ItemPersistenceTests` +4, and
  `InventoryFoldTests`, `PersistenceTests` and `ReactionReplayTests` +1 each.
- The random item harness (`InventoryReplayTests`) rests too, with no new test case. It must reach a completed rest,
  one that refills a spent pool, and the refusals `InCombat`, `HostileAware` and `NoSupply`. It never reaches an
  interrupted rest; `ShortRestCommandTests` covers those.

Versions and evidence:
- Rules version 33, save version 23, `GenVersion` 1. `ContentHashes.g.cs`: `Manifest` and `Display` moved; `GenContent`
  and `StreamHandles.g.cs` did not.
- Core.Tests 8,326 → 8,425 (by task: 8,332, 8,350, 8,358, 8,389, 8,424, 8,425); Analyzers.Tests 308.

Carries: each is also in its step in [m1-vertical-slice.md](m1-vertical-slice.md), [m2-full-run.md](m2-full-run.md) or
[m3-between-runs.md](m3-between-runs.md) ("M1-18b"):
- To M1-18c: where a completed rest is recorded, and an armour change in box 2's replay row.
- To M1-19: the starting supply. [built in M1-19c]
- To M1-23: exclude enemy-held items from the fight refill and the rest refill.
- To M1-25: the Rest button and the displays of the three new events.
- To M1-33: found supply.
- To M1-35: real awareness, for the check and the interruption; the order of the events when a fight interrupts; a fix
  to the tick's first half before a fight can start there; an interrupted-rest replay.
- To M1-37: the rest screen and supply on the party bar.
- To M2-02: `untilRest`, Weary, get up, Treat and Slot Renewal. To M2-16 and M3-07: the room bans. To M2-20: the camp's
  supply. To M2-22: the patrol warning beside the rest preview.

M1-18 Done-when check:
- Box 2 is ticked: `ReactionReplayTests.A_rest_between_two_fights_replays_identically` plays a fight, a drink, a rest
  and a second fight, and saves and reloads at every point. The second fight spends the pool that the rest refilled;
  without the rest it cannot.
- Box 3 is ticked: `ShortRestCommandTests.An_interrupted_rest_equals_the_same_number_of_bare_ticks`, at ticks 3 and 20.
  An interrupted rest leaves exactly the state that the same number of plain ticks leaves. The box's text now says so.
- Next step after merge: M1-18c (armour at a rest, and M1-18's close-out).

### M1-18c notes for owners

M1-18c ([plan](../superpowers/plans/2026-12-23-m1-18c-armour-at-a-rest.md)) is the last of three PRs for M1-18. After a
completed short rest, and until the next tick or fight, the party can put armour on, take it off and exchange it. The
command is the party view's `MoveItemCommand`, which could already name an armour place; the change is one new folded
event, `ItemEquipped`. A completed rest stores a mark (its tick and the fight count) in the saved state, and armour may
change while both still match, so nothing has to close the window. A public preview, `PartyView.PreviewMove`, gives the
refusal and warns about armour that would strain its wearer. One rules bump (33 → 34) and one save bump (23 → 24).
M1-18's three Done-when boxes still hold, and M1-18 closes when this PR is merged.

Owner answers: none was needed. This PR builds OQ2 (a) of M1-18a. The design text that favoured the rejected option (b),
AB 11.4, now records the answer.

FYIs for the owner (no answer needed):
- One step or one drink after a rest, and the armour can no longer change. The UI must say so (M1-37).
- Armour a unit is not trained in says "Not trained" even when no rest has been taken, because a rest would not help.
- Armour that is too heavy can be put on. The preview warns, and the wearer is Strained: the armour's verb is off and it
  slows the wearer.
- Between fights two Ringed armours give two stops: a rest does not refill a `fight` pool, but the second piece has its
  own. The next fight's start refills both, and in a fight only one is worn.
- A real run has no supply until M1-19, so there the window never opens and the demo does not change.
  [M1-19c: a run start gives 2 supply and the kit's 2 potions; the demo has neither until M1-25.]
- Saves and command logs written before this PR are refused.

The window:

| What happens after the rest | Window |
|---|---|
| An item move (armour included), a set swap, a hand swap, Retrieve, a policy setting, a save and load | stays open |
| Any refused command, a refused second rest included | stays open |
| A step, an ability out of combat, standing up, a drink | one tick: shut |
| A move denied by a condition (Grappled) | a wait tick: shut |
| A fight, begun by an opener or a trigger, even one won on the same tick | the fight count rises: shut |
| A second rest that is interrupted after at least one tick | shut by its ticks; the old mark stays |
| A second rest that completes | open again, with a new mark |

Lead's calls (one line each; the plan has the detail):
1. `RestCompleted` gains the mark (`RestMark Mark`), so the event reports what the rest stored.
2. `PreviewMove` returns a list of warnings, each naming the unit and the item, because an exchange between two members
   can strain either or both. `PartyView` is public for it; `Apply` stays internal.
3. `InvalidTarget` also covers armour that lies on a belt or in a hand and is sent to an armour slot. No command puts it
   there, but a save can. It can still go to a pack, and on from there.
4. The gate opened in the same commit as the new handler. With the old handler, armour would have moved with
   `ItemMoved`, which the fold refuses by throwing.
5. The load check of the mark has only the bounds of the carried design: neither number is negative or above the run's
   own. A mark that matches the state during a fight loads, and the fight keeps the window shut.
6. A party unit at 0 HP is not special: the party view never reads HP. In M1 such a unit exists only in fixtures; M2-02
   decides for Downed.

Rulings made while building:
- The text of `RestOnly` stays "Only at a rest". It is short and roughly true, and this PR changes no content. M1-37 owns
  the wording. Cost if wrong: one string.
- The rest sets the mark before its completion events are dispatched. So a trigger of the completion sees the window
  open, and a fight that such a trigger starts shuts it.
- Known gaps, where no test would notice a fault:
  - whether the preview reads Strength before or after the move: no M1 armour changes Strength, so both give the same
    warning;
  - that a shield or weapon entering a hand is not warned about;
  - a rest's order against an armour change: no M1 armour changes maximum HP, Recovery, Strength or room, which
    `ArmourChangeStateTests.No_M1_armour_changes_HP_Recovery_Strength_or_room` pins, so the order cannot matter yet.

Behaviour changes:
- In the window `MoveItemCommand` moves armour: from any member's pack or body onto any member, and off into any member's
  pack. Outside the window it is refused `RestOnly`, as before.
- An exchange is two events, the displaced piece first. The displaced piece goes where the new one was, so an exchange
  needs no room. Taking armour off needs 2 free pack slots.
- An armour change takes no tick, draws nothing and changes nothing but where the items are. Spent charges stay on their
  piece. AC, speed, Stiff, Clatter, Strained, the worn verb and granted abilities follow the armour slot.
- An item that is not armour, sent to the armour slot, is now `InvalidTarget` (was `RestOnly`).
- Armour sent to a unit not trained in its category is `Untrained`, outside the window too (was `RestOnly`). In an
  exchange between two members, the displaced piece is checked for its new wearer as well.
- Saves and logs of version 23 are refused (M1 practice; migration is M2).

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty_three` → `..._thirty_four`: 33 → 34;
  `PersistenceTests.The_save_version_is_twenty_three` → `..._twenty_four`: 23 → 24; and
  `ItemModelTests.A_new_state_has_no_items_next_id_1_coin_0_supply_0_and_every_unit_on_set_A`, which now says
  `no_rest_mark` too.
- Replaced: `WeaponSetRulesTests.Armour_change_is_never_allowed_in_15a` →
  `Armour_may_change_from_a_completed_rest_to_the_next_tick_or_fight` (5 rows).
- Re-pinned, because a save now ends with `rested`: the save-text endings in `ItemPersistenceTests` and
  `TurnIdTests.TurnId_round_trips_and_reaches_the_digest`.
- `PartyViewTests`: a sword sent to the armour slot moved from the `RestOnly` rows to the `InvalidTarget` rows, and a
  potion joined it.
- Extended lists: `EventCoverageTests` (54 → 55 event types), the item event list of `InventoryFoldTests`, and the sweep
  of `TransitionTableTests` (4 → 5 events).
- New files: `ArmourChangeTests` (18) and `ArmourChangeStateTests` (5).
- New in existing classes: `InventoryFoldTests` +12, `ItemPersistenceTests` +11, `TransitionTableTests` +5,
  `WeaponSetRulesTests` +4, and `PartyViewTests`, `PersistenceTests` and `RestsTests` +1 each.
- `ReactionReplayTests.A_rest_between_two_fights_replays_identically` (box 2's row) changes armour twice between the rest
  and the next step, and saves and reloads between the two.
- Both random harnesses of `InventoryReplayTests` change armour in the window, with no new test case. They must reach
  armour put on, taken off and exchanged. The party-view one runs 40 seeds (was 20). The one over every item command
  also checks that nothing but a completed rest changes the mark.

Versions and evidence:
- Rules version 34, save version 24, `GenVersion` 1. No content changed, so `ContentHashes.g.cs` and
  `StreamHandles.g.cs` did not move.
- Core.Tests 8,425 → 8,483 (by task: 8,438, 8,455, 8,476, 8,478, 8,483); Analyzers.Tests 308.
- Final review: no bugs found; test gaps closed with asserts in existing tests (no new test case), and docs corrected.

Carries: each is also in its step in [m1-vertical-slice.md](m1-vertical-slice.md) or [m2-full-run.md](m2-full-run.md)
("M1-18c"):
- To M1-19: nothing new. Its carry about kit armour now reads "is refused": an `ItemEquipped` whose `From` equals its
  `To` throws in the fold. [built in M1-19c]
- To M1-25: the display of `ItemEquipped`.
- To M1-33 and M1-37: Equip now, and Take when it equips armour, need their own way past `RestOnly`; so does the armour
  that Equip now displaces, which may go to the leftovers.
- To M1-37: the armour panel, whose piece an `Untrained` exchange means, what it says about the end of the window, and
  the text of `RestOnly`.
- To M2-02: a Downed member's armour at a rest.
- To M2-03: trinkets share the rest gate; the first worn item that changes maximum HP, Recovery, Strength or room;
  Hungering.
- To M2-16: a second Ringed armour against a Sanctum boss.
- To M2-18: the sundries, the off-path lean and the offensive flasks included, and found supply on floors 2-5. To M2-20:
  the camp's potion, `pegMarginPermille` and the camp's armour window.

M1-18 Done-when check (the whole step):
- Box 1 holds: `DrinkingTests.A_potion_heals_exactly_Recovery` (M1-18a).
- Box 2 holds: `ReactionReplayTests.A_rest_between_two_fights_replays_identically` (M1-18b), which now changes armour
  after the rest too.
- Box 3 holds: `ShortRestCommandTests.An_interrupted_rest_equals_the_same_number_of_bare_ticks` (M1-18b).
- Every id on the step's Implements line is built or has a later step that owns it, or is marked Later in its design. Where
  no step named a part, the final review added it to a carry (M2-03, M2-18, M2-20):

| Id | Built | Left for a later step |
|---|---|---|
| CN 7.2 | the potion (M1-18a), on the Recovery formula of M1-09 | monsters that drink: M2-10 |
| CN 8 | the belt and stack limits (M1-15a), which drinking respects | scrolls and wands: M2-03; camp stock: M2-20 |
| CN 10 | nothing here: it lists where consumables come from | the kit: M1-19c (built); floor 1's containers: M1-33; sundries, both the healing and the offensive minimum: M2-18; the camp: M2-20 |
| CN 18.1 | `potionPermille` (M1-18a) | `monsterPotionPermille`: M2-10; the throw, scroll, wand and `talisman` keys: M2-03; the sundry keys, `healingOffPathPermille` and `tier4ScrollsPerRunBeforeFinalBoss`: M2-18; `supplyMainPathMin`: M1-33 on floor 1, M2-18 on floors 2-5; `heroKitPotions`: M1-19c (built); `recruitKitPotions`: M2-21; `campHeroPotionTopUp` and `pegMarginPermille`: M2-20 |
| DH 8 | Recovery (M1-09); the Medicine bonus at a rest (M1-18b) | |
| DH 11.3 | the order for living members (M1-18b), then the rest mark (M1-18c) | get up, Treat, Slot Renewal: M2-02; the room bans: M2-16, M3-07 |
| DH 12.1 | the short rest and the potion | Patch Up: M1-20b (built); Administer, throwing and scrolls: M2-03; getting up: M2-02; the camp: M2-20; the other classes' heals: M2-05 to M2-08; Hungering: M2-03; Regenerating: Later |
| AB 15 | the rest, its refusals, its completion and the supply counter (M1-18b) | the starting supply: M1-19c (built); the button: M1-25; found supply: M1-33 on floor 1, M2-18 on floors 2-5; real awareness: M1-35; the room bans: M2-16, M3-07; the camp's supply: M2-20; the patrol warning: M2-22 |
| DH-37, HE-1 | nothing here | the hero kit's 2 potions: M1-19c (built); a recruit's 1: M2-21; the hero's camp top-up of 1 (DH-37, with HE-5): M2-20 |
| DH-39 | the Recovery formula (M1-09), which the potion reads (M1-18a) and the rest too (M1-18b) | |
| DH-40 | nothing here | floor 1's guaranteed potion: M1-33 (with HE-3); the sundries, with the off-path lean for random potions: M2-18; the camp-issue potion: M2-20 |

- Next step after merge: M1-19 (class records and hero creation), in three PRs. Its precondition, D-02 (the SRD 5.2.1
  check of the class wording), was met by M1-19a. [M1-19a, M1-19b and M1-19c are built; M1-19 is complete.]

### M1-19a notes for owners

M1-19a ([plan](../superpowers/plans/2026-12-24-m1-19a-class-records.md), PR https://github.com/LucasBBacon/DungeonTTRPG/pull/139)
is the first of three PRs for M1-19. The
Vanguard exists as content: its class record, its three pools, its three Techniques, its stance Bar the Way and the
opportunity attack load, are checked and are named. Four new files under `content/classes/` hold them, read by
`src/Core/Classes/`. The SRD 5.2.1 check of the class wording (D-02) was done and recorded before any of these records
was written. **Nothing changes in play: no unit has a class until M1-19b.** [M1-19b: a unit can have one;
a run start creates the hero and gives the kit, 15 coin and 2 supply since M1-19c; only tests call it until the demo (M1-25)
and generation (M1-27).] One rules bump (34 → 35), no save bump (24).
M1-19's Done-when boxes 1 and 4 are ticked. M1-19 stays open for M1-19b (the hero: class, training, granted actions,
creation) and M1-19c (the kit and run start). [Both are built; boxes 2 and 3 are ticked by M1-19c, and M1-19 is complete.]

**Told to the owner, taken by delegation (2026-12-24).** Each can still be changed:
1. **Starting armour training has its own class fields** (OQ1, answer (b)). No design said where a class's starting
   training is written. The record states it (`armourTraining`, `shields`) apart from the most the class can ever be
   trained in (`armourTrainingCeiling`, `shieldTraining`). The Vanguard starts trained in heavy armour and shields, which
   is also its ceiling. A class that starts above its ceiling is refused at load.
2. **Onslaught's extra action may be of any kind** (D-02, adaptation 1). The SRD's Action Surge bars the Magic action. Here
   the rule of one camp spend a turn already bars scrolls, wands and slot spells on an Onslaught turn [built for unit
   pools in M1-20b; scrolls and wands: M2-03; one that opens the fight: M2-03, M2-04]; an at-will cantrip is allowed. It
   has no effect in M1, where a Vanguard has no spells.
3. **A Shove succeeds more often than the SRD's** (D-02, adaptation 2). At equal numbers the SRD's form succeeds 60% of the
   time; ours succeeds 80% for a user trained in Athletics and 70% for one who is not. Our contest was already settled and
   is kept; M1-22 sets monster Fortitude knowing the gap.
4. **Patch Up, Onslaught and Bar the Way have name-list rows**, by the method of open questions ruling 2. Until now they
   existed only as the results of renames.
5. **"Drop prone" and "Shove prone" stay as names.** You may change them before M1-25 shows them to a player.
6. **M1 does not offer rearranging the ability array at creation.** The stat model (5.1) lets a player rearrange the
   class's suggested array. M1-19's roadmap scope is the "default ability array", and the lead decided that M1 stays
   there: a hero starts with the suggested array. The class record accepts any arrangement of the spread as its suggested
   array, and M1-19b must not tie a hero's array to the suggested one [M1-19b: it does not]. The rearranging comes in M2-09, with the creation warnings that go with it (starting kits 4.6, SK-9).

FYIs for the owner (no answer needed):
- The D-02 record is in three places with the same findings: the plan, Vanguard design 18.1 and
  [issue #22](https://github.com/LucasBBacon/DungeonTTRPG/issues/22#issuecomment-8015827268). Extra Attack matches the
  SRD. Patch Up and Onslaught are documented adaptations. The Shove's cost, reach, size limit and outcome match.
- `CREDITS.md` names the Shove. Patch Up and Onslaught join it with their ability records (M1-20).
  [built in M1-20a-1]
- Extra Attack comes at level 5, which M1 never reaches, so it and what waited for it moved from M1-19 to M2-04.

What the Vanguard record says:

| Part | Content |
|---|---|
| Chassis | Strength +3, Dexterity -1, Constitution +2, Intelligence 0, Wisdom +1, Presence +1; `sturdy` HP; Fortitude; simple and martial weapons; 2 skills of Athletics, Intimidation, Medicine, Perception and Lore |
| Pools at levels 1 to 3 | `pool.second_wind` (Patch Up) 1 a rest; `pool.surge` (Onslaught) 1 a camp; `pool.techniques` 2 a rest |
| Features at level 1 | Patch Up; Techniques, with the options Press, Hew and Empower at rank 1; Onslaught; Momentum |
| Stance | Bar the Way, keyed to `leaveZone` only |
| Granted actions | the 13 `act.*` universal and skill actions and `react.opportunity` |
| Default picks | Athletics and Medicine; Bar the Way; Drive Through at level 2; Weaponmaster at level 3 |

The checks. A broken reference or an impossible value is refused at load; a record that loads but breaks a design rule fails
one of these (six in M1-19a; six more in M1-20a-2, in [its notes](#m1-20a-2-notes-for-owners)):

| Check | Fails when |
|---|---|
| `content.DH21.MissingRestDefensiveTool` | a class does not have exactly one feature tagged `restDefensiveTool`, or that feature does not heal its own user (`heal.recovery`) from a pool that refills at a rest; since M1-20a-2 also the level, the pool's size and the linked heal |
| `content.ABL145.CapOfEight` | a class lists more than 8 named pools (a `turnAllowance` does not count) |
| `content.ABL145.ClassPools` | a class has no `rest` pool or no `camp` pool; since M1-20a-2 also a pool that no feature spends or that holds 0, or a linked ability that costs more than its pool holds |
| `content.CL122.ForbiddenClassGrant` | a feature, an option rank or a stance names an effect kind that no class may grant (CL 6.3); since M1-20a-2 also an Empower line; since M1-21a also a talent or a subclass's feature, and a talent whose `ends` names an engine state, which the condition budget leaves out |
| `content.CL122.ClassGatedContent` | an item's tag is the id of a class or of something in the class layer |
| `content.CL10.ClassNames` | a class-layer name equals another class-layer name or any other string of field `name` in `strings/en.json` (an ability, a verb, a condition, a family, an item, a property, and whatever a later step adds); case and extra spaces do not count |

Plan calls (one line each, numbered as in the plan, which has the detail):
1. Starting training has its own fields (point 1 above).
2. Content pools hold 0 for every unit until M1-19b looks up the unit's class. [M1-19b: it does; a pool holds its record's
   maximum for a unit whose class lists it, and 0 for any other.]
3. `pool.second_wind` and `pool.surge` keep the design's old ids. Ids are never displayed.
4. No `counts.json`: `perTargetRoundCount` is engine state already (`RoundKeys.Topple`); its record comes with
   `sharesToppleCount` (M1-21). [M1-21a: the mark is built; no record of the count is]
5. `turnAllowance` is a pool kind with no record yet; M1-21 ships the first. [built in M1-21a]
6. Stances have their own trigger list, `leaveZone` and `setHit`. `slipPast` is refused until M2.
7. Class effect kinds are one closed list with a forbidden part. An unknown kind is a load refusal; a forbidden one loads,
   so the check is what catches it.
8. `creationPicks` is an object with `skills` and `stance`, not a list of typed picks.
9. `weaponTraining` accepts `all` and `none`; filter expressions wait for a class that needs one (M2).
10. A class field that nothing in M1-19 reads is refused, not ignored, until the step that reads it.
11. The ladder's talents and subclass are ids whose records M1-21 ships. Only their strings exist and are checked.
    [records since M1-21a]
12. The code namespace is `Dungeon.Core.ClassModel`.
13. `MissingRestDefensiveTool` checks the declared feature. The amount healed is on the ability record (M1-20). [the amount is
    on the record since M1-20a-1; the check reads it since M1-20a-2]
14. `ClassGatedContent` reads item tags, the only place a record can name a class today. No item has a tag yet.
15. `ClassPools` is built although the Done-when box does not name it.
16. `NameCollision` is `V7.NameRegistry` and `content.CL10.ClassNames`: the first compares no names.
17. The three name-list rows go last in B.13 (point 4 above).
18. No `srd` flags on ability records: D-02 is recorded in documents instead.
19. `react.opportunity` ships now and no unit holds it. [M1-19b: a created hero holds it.]
20. `subject` is on class features only and `trigger` on nothing; the rest arrive with the ability records (M1-20).
    [built in M1-20a-1]
21. A subclass is chosen at level 3 and only there.
22. An option rank may name a class level above 3.
23. Every class has at least one stance, until the first M2 class without one.
24. No test pins that class-layer names are final.
25. Refusal tests check the text of the problem, not only the field.
26. A class with no grants loads, and nothing fails it until M1-20 checks the at-wills.
    [M1-20a-2: `content.ABL145.ClassAtWills`]

Rulings made while building:
- `MissingRestDefensiveTool` requires a self `heal.recovery` on the rest tool and allows other effect kinds beside it,
  because DH 21.2 asks that the tool exists, not that it does nothing else. Cost if wrong: a later class could pass with a
  tool that also does something unwanted. `ForbiddenClassGrant` still guards the kinds.

Behaviour changes:
- None in play. The pool table has three more rows, each 0 for every unit. [M1-19b: each now holds its record's
  maximum for a unit whose class lists it, and 0 for any other.]
- The opportunity-attack record ships (`react.opportunity`: a `leaveZone` weapon reaction with the policy `always`). It
  works for a unit that holds it, and none does until M1-19b (heroes) and M1-22 (monsters). [M1-19b: a created hero holds
  it; a run start creates the hero and gives the kit, 15 coin and 2 supply since M1-19c; only tests call it until the demo
  (M1-25) and generation (M1-27).]
- `V7.NameRegistry`, `V24.R1ExactEquality` and `V24.R2RetiredReused` had no names from the content before. They now read
  the classes, features, options and stances, and so also `strings/en.json`.

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty_four` → `..._thirty_five`: 34 → 35.
- `NameListExporterTests`: 2,894 → 2,897 entries, 2 → 5 with a note, 2,511 → 2,514 final.
- New files: `PoolRecordTests` (25), `OptionRecordTests` (30), `StanceRecordTests` (11), `ClassRecordTests` (75),
  `ClassCheckTests` (44) and `ClassNameTests` (11), with the helper `ClassRecordKit`.
- New in existing classes: `CreditsTests` and `OpportunityAttackTests` +1 each.

Versions and evidence:
- Rules version 35, save version 24, `GenVersion` 1. `ContentHashes.g.cs`: `Manifest` and `Display` moved; `GenContent`
  and `StreamHandles.g.cs` did not.
- Core.Tests 8,483 → 8,681 (by task: 8,484, 8,509, 8,550, 8,625, 8,668, 8,678, 8,678; final review fixes: 8,681);
  Analyzers.Tests 308.

Carries: each is also in its step in [m1-vertical-slice.md](m1-vertical-slice.md) or [m2-full-run.md](m2-full-run.md)
("M1-19a"):
- To M1-19b: a unit's class id, and pool maximums from it; the grants; training from the class record; creation, which must not
  tie a hero's array to the suggested one; the
  SRD 5.2.1 check of the other universal actions before a hero is granted them. [M1-19b: built, see
  [its notes](#m1-19b-notes-for-owners).]
- To M1-19c: the shape of the V21 kit checks. [built in M1-19c]
- To M1-20: the ability records of Patch Up, Onslaught and the Techniques; the limit on Patch Up's heal; rank and feature
  texts; `hewUseCap`; the Empower lines; the rest of `subject` and `trigger`; the at-will check; the class-only ability ids
  in `ClassGatedContent`; the credits line. [M1-20a-1: built, but for Onslaught's record (M1-20b, built), the checks
  (M1-20a-2, built) and the Empower lines' own `subject` and `trigger` (M2-04)]
- To M1-21: the talent and subclass records; the turn allowances; the `perTargetRoundCount` record kind. [M1-21a: built,
  but for the last, which has no reader]
- To M1-22: the Shove's odds; `react.opportunity` for monsters.
- To M1-22, M1-30, M1-31, M1-33, M2-11, M2-14, M2-17 and M2-18: requirement and gate fields in `ClassGatedContent`.
- To M1-37: the creation screen shows the suggested array only (point 6 above).
- To M2-04: Extra Attack, with the Binding Parry re-pick and the second Loading weapon; levels past 3 and `rankSchedule`;
  pools that offers create; the class fields refused now; Bar the Way's other two triggers; a class without a stance; the
  target spec of `weaponAttack` records.
- To M2-06, M2-07 and M2-08: the rest tool of each class (at most 500 permille, or the approved defensive list).
- To M2-09: rearranging the ability array at creation, with its warnings.

Final review: it found no bugs in what ships. One fix wave closed these gaps:
- `content.CL10.ClassNames` compares every name string that is not the class layer's, where it had a fixed list of key
  prefixes that a later kind of record could miss. It also ignores extra spaces.
- A feature id that an earlier class uses is refused at load.
- The refusal text for the subclass level reads the constant, and the test of class-gated items asserts the check's id.
- The notes, the roadmap, the design notes and `content/README.md` were corrected. The array decision is now told to the
  owner (point 6), and the name-list rows no longer say that the owner agreed them.

A scoped re-review of the fixes found five wording points in the docs, fixed in the commit after 312b47d.

Deferred:
- An unknown pool on an option can be reported at the class's feature in `classes.json`, not at the option in
  `options.json`. The refusal is right; the file it names is not the one to edit.
- `ClassGatedContent` does not read family tags, and key and consumable families accept any tag: the first step that ships
  key or consumable tags. No step is named for it, so it is recorded here only.
- `MissingRestDefensiveTool` passes a rest tool whose pool holds 0, or one that arrives after level 1: M1-20a-2, with the
  ability records. [built in M1-20a-2]
- `ClassPools` passes a listed pool that nothing spends or that holds 0: M1-20a-2, with the ability records.
  [built in M1-20a-2]
- `MissingRestDefensiveTool` has no test for other effect kinds beside the heal. It reports a wrong subject at
  `effectKinds`, and gives one text for a missing pool and for a wrong refill: M1-20a-2, which extends the check.
  [built in M1-20a-2]
- `ClassNames` has no test for a talent that two ladder rows offer, for a string that is not of field `name`, or for two
  equal class-layer names other than a ladder's and a feature's: M1-21, when the ladder's records arrive.
  [built in M1-21a]
- `ClassNames` names only the other layer's string when a name also clashes inside the class layer, and it keeps its own
  list of the class layer's kinds: M1-21. [built in M1-21a]
- The name lookups of the class layer rely on the load having checked that the strings exist.
- The class checks have no test for two failures on one class, a second class, a forbidden kind on another feature, or a
  rest pool edited in `pools.json`: the first M2 class (M2-06) for the second class.
- Some reader paths of the four class files have no refusal test (a null row, a missing object, an unknown token, a string
  of the wrong field), and some refusal tests do not check the token that the text prints.
- An explicit empty `options` list on a feature counts as absent, while an empty `effectKinds` is refused.
- The refusal text for an option rank's level states the rule as a fact, not as a problem.
- A fixture pool that repeats a content pool's id is refused with a text that blames the `pools` parameter: M1-19b, which
  reworks the pool maximums. [M1-19b: fixed; `PoolRecordTests.A_fixture_pool_repeating_a_content_id_names_the_content_file`.]
- Code shape: `ClassesKind.cs` is long, `ClassJson` lives in `ClassEffectKinds.cs`, and one loop in `PoolRecord.cs` has a
  condition that does not change inside it.
- The first failing run of most test classes was a compile failure, not a failed assertion.

M1-19 Done-when check:
- Box 1 is ticked: the six checks above are registered and pass on `content/`
  (`ClassCheckTests.Each_class_check_is_registered_and_passes_on_the_repository_content`), and each has failing fixtures
  (`ClassCheckTests`, `ClassNameTests`).
- Box 4 is ticked: D-02, as recorded above.
- Boxes 2 and 3 (the V21 kit checks; the starting coin) are M1-19c's. [Ticked by M1-19c.]
- Next step after merge: M1-19b (the hero). [Built, and so is M1-19c; M1-19 is complete.]

### M1-19b notes for owners

M1-19b ([plan](../superpowers/plans/2026-12-24-m1-19b-the-hero.md), [PR #140](https://github.com/LucasBBacon/DungeonTTRPG/pull/140)) is the second of three PRs
for M1-19. A unit can have a class (`Unit.Class`). Its class pools, its weapon, armour and shield training follow the class
record. `HeroCreation` checks the player's choices and builds a level-1 Vanguard with 14 granted abilities (13 actions and
the opportunity attack), and lists what the class gives at levels 1 to 3. **Nothing changes in play: no run creates a hero
until M1-19c, and the Godot demo keeps its classless hero until M1-25.** [M1-19c: a run start creates the hero and gives the
kit, 15 coin and 2 supply since M1-19c; only tests call it until the demo (M1-25) and generation (M1-27).] One rules bump (35 → 36), one save bump (24 → 25).
M1-19 stays open for M1-19c (the kit and run start); no Done-when box is ticked here. [M1-19c is built, boxes 2 and 3 are
ticked, and M1-19 is complete.]

**Told to the owner.** The lead decided everything in this list on 2026-12-24 under the owner's standing delegation: the
three adaptations of the SRD (points 1 to 3), points 4 to 7, the plan calls and the carries. The owner has not ruled on any
of it, and each can still be changed.
1. **A grapple needs no free hand** (SRD check, adaptation 3). The SRD asks for one, and no design had stated the
   difference. With that rule a Vanguard could not grapple with either starting weapon set. To be looked at again with the
   Wrecker's Throw.
2. **A Dodge works against attackers the hero cannot see, and at speed 0** (adaptation 4). The SRD's does neither. The
   conditions design already states the rule; only the note of the difference is new.
3. **A unit at speed 0 may drop prone** (adaptation 5). The SRD does not allow it. This is new here as a recorded
   difference: it rests on the conditions design, which says that dropping prone deliberately is free and names no speed
   condition. Only the other half was agreed before: on 2026-11-27 (D-18), that a unit at speed 0 gets up with its action,
   which the SRD does not allow either.
4. **Lore is offered as one of the five skills**, as the design writes it. Nothing in M1 uses it; the note that says so is
   the creation screen's (M1-37).
5. **The hero has no name in M1.** If it is to have one, that is M1-37's.
6. **A created hero's opportunity attack is on by default** (`always`). The player can set `never` or "ask me". It does not
   skip minions until M1-22.
7. **The "speed 5" line at creation moved to M1-19c**, because it needs the chain mail of the kit.
   [built in M1-19c: `RunStart.Preview`]
8. **The plan calls**, in one line each below.
9. **The carries**, listed below: what M1-19b leaves to later steps.

Plan calls (one line each, numbered as in the plan, which has the detail):
1. `GameState.Create` checks that a classed unit is of level 1 to 3 (`ClassLevels.Built`).
2. Only a party unit may have a class. The check can be loosened without a save bump.
3. No load check that the class or stance ids name records. A save edited to name an unknown class loads, then throws on the
   first pool or training question.
4. `Classes.Of` takes the unit, not a state and an id.
5. Pool maximums and training are derived from the class; the granted abilities are stored on the unit at creation.
6. The main ability, trained save and HP tier stay copies on `UnitStats`, with no check that they agree with the class.
7. A training answer asks the test seam, then the class, then the default. Exotic families are untrained for every class.
8. The refusal of a fixture pool that repeats a content pool blames the fixture pool and names `classes/pools.json`.
9. A grants row may not repeat an ability of an earlier row (a new load refusal).
10. Creation refusals are `CreationProblem`s with their texts in code, not `CommandError`s or greyed reasons.
11. Creation has no refusal for a class or stance of a later wave, since M1 ships none (M2-04).
12. A legal array is any arrangement of the class's own suggested array.
13. An unknown class is an `ArgumentException` at creation, where the id is an argument, and an `InvalidOperationException`
    in `Classes.Of`, where it is state.
14. `Build` returns a hero at full HP, read from `HitPoints.Max` on a one-square throwaway state.
15. `HeroInputs` has no name, kit or level, and no canonical form until the replay header stores it (M1-27).
    [corrected in M1-19c: M1-27 gives the inputs their stored form, and M1-33 writes the replay header]
16. `Ladder` shows no numbers, and there is no preview type; the preview with numbers and the kit is M1-19c's.
    [built in M1-19c: `RunStart.Preview`]
17. `act.attack` with nothing in hand is refused `NoWeapon`, and `CheckUsable` alone does not show it. The hero attacks by
    the `unarmed` input. How the action bar shows this is M1-25's.
18. Rules 36 rests on the new reachable states and the rule of one bump a PR. No input that rules 35 accepted plays
    differently.
19. The speed 5 of the creation preview is M1-19c's; M1-19b pins the number on a created hero that wears the shipped chain
    mail. [built in M1-19c: `RunStart.Preview`]
20. `UnitClass`, `HeroInputs` and `LadderLine` hold arrays that `==` compares by reference, so tests compare saves or digests.
21. `HitPoints.RaiseLevel` gets no class bound here; nothing in `src` calls it (M1-21). [both since M1-21f]
22. Hide, Rally and the off-hand attack are pinned on a created hero only by their refusal. Their own steps' tests show them
    working.

FYIs for the owner (no answer needed):
- Saves and command logs from before this PR are refused (save 25).
- Every hero holds all 13 actions whatever its skills. Hiding useless ones is M1-25's.
- The stance is stored, saved and digested, and does nothing until M1-20.
- `CREDITS.md` names the Grapple and the universal actions beside the Shove.
- HP 21, Recovery 8 and ability difficulty 13 are pinned by tests on the built hero. Nothing shows them at creation until
  M1-19c. [built in M1-19c: `RunStart.Preview`]

The SRD check in short. Attack, Dash, Disengage and the off-hand attack match. Dodge, Drop prone and Grapple match but for
points 1 to 3 above and the contest already settled. Hide and Search are documented adaptations. Frighten and Rally are not
SRD actions. No shipped record changed. The full table is in
[Vanguard design 18.1](../superpowers/specs/2026-11-18-vanguard-class-design.md#181-srd-521-check-2026-12-24), and the record
is on [issue #22](https://github.com/LucasBBacon/DungeonTTRPG/issues/22#issuecomment-8019436535).

The 14 granted abilities, on a created hero with nothing in hand and a foe adjacent, as tests pin them
(`CreatedHeroTests.Every_granted_action_is_usable_or_greyed_by_name`, `Every_granted_action_out_of_combat`,
`A_bare_created_Vanguard_attacks_unarmed`). `CheckUsable` is the check without a target:

| Ability | `CheckUsable` in a fight | Used in a fight | Used out of combat |
|---|---|---|---|
| `act.attack` (default input) | `None` | `NoWeapon` | `NoWeapon` |
| `act.attack` (`unarmed` input) | `None` | rolls at +5 | not tested |
| `act.dash` | `None` | 6 movement granted | `NotInCombat` |
| `act.disengage` | `None` | its movement provokes nothing | `NotInCombat` |
| `act.dodge` | `None` | `cond.dodging` | `NotInCombat` |
| `act.drop_prone` | `None` | `cond.prone` on itself | `NotInCombat` |
| `act.frighten` | `None` | a contest for `cond.frightened` | starts the fight |
| `act.grapple` | `None` | a contest for `cond.grappled` | starts the fight |
| `act.hide` | `None` | `SeenByEnemy` | `NotInCombat` |
| `act.offhand` | `NoWeapon` | `NoWeapon` | `NoWeapon` |
| `act.rally` | `None` | `NothingToCure` | `NotInCombat` |
| `act.search` | `None` | resolves (nothing is hidden) | `NotInCombat` |
| `act.shove` | `None` | a contest; the foe moves 1 square | starts the fight |
| `act.shove_prone` | `None` | a contest for `cond.prone` | starts the fight |
| `react.opportunity` | `ReactionOnly` | `ReactionOnly`; fires when a foe leaves the hero's reach | `ReactionOnly` |

Behaviour changes:
- None in play.
- A unit with the Vanguard's class holds 1 `pool.second_wind`, 1 `pool.surge` and 2 `pool.techniques`, and its training is
  its class's. A classless unit is unchanged.
- New refusals: a unit's class whose ids are of a wrong form or whose stances are out of order or repeated, a class on an
  enemy, and a class outside levels 1 to 3 (`GameState.Create`, and so a load); an ability that two grants rows hold (content
  load).
- A fixture pool that repeats a content pool has a new refusal text.

Test numbers that moved:
- Renamed: `PersistenceTests.The_save_version_is_twenty_four` → `..._twenty_five`: 24 → 25.
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty_five` → `..._thirty_six`: 35 → 36.
- Renamed: `TrainingTests.Every_unit_is_trained_in_simple_and_martial_families` →
  `A_unit_without_a_class_is_trained_in_simple_and_martial_families`, and
  `ArmourTrainingTests.Every_unit_defaults_to_heavy_and_shields` → `A_unit_without_a_class_defaults_to_heavy_and_shields`.
- Replaced: `PoolRecordTests.A_fixture_pool_repeating_a_content_id_is_refused` by
  `A_fixture_pool_repeating_a_content_id_names_the_content_file`, and `CreditsTests.The_credits_name_the_Shove` by
  `The_credits_name_the_Shove_and_the_Grapple`.
- The end of a unit's saved JSON, now `"class"`, in five assertions of `ItemPersistenceTests`, `OffTurnOnHitStateTests` and
  `RoundMarkStateTests`.
- New files: `UnitClassStateTests` (19), `ClassesTests` (6), `ClassTrainingTests` (7), `HeroCreationTests` (25),
  `CreatedHeroTests` (37) and `HeroReplayTests` (3), with the helper `ClassFixtures`.

Versions and evidence:
- Rules version 36, save version 25, `GenVersion` 1. No generated file moved.
- Core.Tests 8,681 → 8,786 (by task: 8,682, 8,702, 8,712, 8,719, 8,742, 8,782, 8,786, 8,786); Analyzers.Tests 308.

Carries: each is also in its step in [m1-vertical-slice.md](m1-vertical-slice.md) or [m2-full-run.md](m2-full-run.md)
("M1-19b"), but for the last:
- To M1-19c: the kit records and their checks; a run start that builds the hero, issues the kit and gives the supply; the
  starting coin; `CanWear` and full HP asserted at issue; the creation preview, with speed 5 and AC 18 and 16.
  [built in M1-19c]
- To M1-20: Bar the Way reads the learned stances [built in M1-20c]; the first abilities that spend a class pool. A Vanguard has one Onslaught
  for a whole M1 run, because its pool refills only at a camp. [the records exist since M1-20a-1; a hero holds Patch Up
  and Onslaught since M1-20b]
- To M1-21: an event that grants abilities in mid-run; the talent and subclass picks on `UnitClass`, with a save bump [the
  picks: built in M1-21b]; the class bound of `HitPoints.RaiseLevel` [this and the event: built in M1-21f].
- To M1-22: monster training, which ends the classless default for monsters; the `nonMinion` filter on `react.opportunity`;
  the grapple and Escape numbers.
- To M1-25: the demo's created hero; the action bar for the 14 abilities [16 since M1-20b; 18 grants since M1-20d, of
  which Hew and Press are no buttons; 19 since M1-20e, Empower no button either], with `unarmed`; the "ask me" panel for
  the opportunity attack; the names "Drop prone" and "Shove prone".
- To M1-27: `HeroInputs` in the replay header [M1-19c: M1-27 gives the forms, M1-33 writes the header]. Until then a command log alone cannot rebuild a created hero, which is true of
  every unit today.
- To M1-37: the creation screen, its strings for the skills and the complexity word, the note on Lore, and the hero's name.
- To M2-02: the SRD check of Help. To M2-04: items and effects in `Pools.Max`; class and stance waves, with Shieldwall. To
  M2-09: rearranging the array, which creation already accepts, with its warnings. To M2-20: the camp re-pick of a stance.
- To the first step that lets a unit move by its own movement off its turn (no step is named, so it is recorded here only):
  clear the Disengaged bit at the turn's end, or decide otherwise.

Deferred, no step named:
- Nothing checks that the main ability, trained save and HP tier copied onto a unit agree with its class record (plan call 6).
- The Disengaged bit lasts to the unit's next turn start, not to its turn's end (the last carry above).

Deferred minors of the task reviews, by task. None changes what ships:
- Task 1: the check of the `CREDITS.md` closing clause is no longer tied to the end of the list (`CreditsTests`).
- Task 2: no test pins the refusal texts of a null class id and a null stance.
- Task 2: the six save-format rows of `UnitClassStateTests` check only the exception type.
- Task 3: `ClassesTests.Of_finds_the_units_class_record` asserts `NotNull` after `Same`.
- Task 3: the throw of `CheckSpend` for an unknown class is checked by type only.
- Task 3: `Classes.PoolMax` has no null check of its pool.
- Task 4: the doc of `UnitArmourTraining` leaves out the classless case.
- Task 4: `Training.IsTrained` asks for the class before it looks at the family.
- Task 4: the weapon half of the test that the seams outrank the class runs in one direction only.
- Task 4: its verification set was not repeated whole after a last comment rewrap; the later tasks' full runs cover it.
- Task 5: the number of `SkillRepeated` problems for a skill picked three times is not pinned.
- Task 5: an undefined skill picked twice is also reported as repeated.
- Task 5: `HeroCreation.Build` looks the class up twice.
- Task 5: `HeroCreation.Scores` depends on the order and size of the `Ability` enum.
- Task 6: `CreatedHeroTests` and `HeroReplayTests` write the map, the foe and the seed twice.
- Task 6: the in-fight theory pins only the first `ConditionApplied`.
- Task 6: the out-of-combat theory does not assert that a refusal has no events.
- Task 6: the contest rows depend on seed 7, and the test does not say so.
- Task 7: the ladder's creation row is pinned only for a class with one stance.
- Task 7: the recommended option is always the first one in the ladder tests.
- Task 7: "in level order" in `HeroCreation.Ladder` rests on the loader, and no comment there says so.
- Task 7: one filter in the ladder string test does not depend on its element.
- Task 7: the summary of `HeroCreationTests` does not name the ladder.
- Task 8: "Told to the owner" lists the plan calls and the carries as points 8 and 9, beyond the plan's seven points (T8-M2,
  kept as written).

Final review (2026-12-24): four areas (state/save/replay, rules against the specs, creation and grants, docs), no Critical
or Important finding; five Minors (SSR-1, RULES-1, DOC-1 to DOC-3) and the Task 8 review's T8-I1 and T8-M1, M3, M4, M5 fixed
in the fix wave.

M1-19 Done-when check:
- No box is ticked by M1-19b. Boxes 1 and 4 were ticked by M1-19a.
- Boxes 2 and 3 (the V21 kit checks; the starting coin) are M1-19c's. [Ticked by M1-19c.]
- Next step after merge: M1-19c (the kit and run start). [Built; M1-19 is complete, and the next step is M1-20.]

### M1-19c notes for owners

M1-19c ([plan](../superpowers/plans/2026-12-24-m1-19c-kit-and-run-start.md), [PR #141](https://github.com/LucasBBacon/DungeonTTRPG/pull/141)). It is the last of
three PRs for M1-19.

**What was built.** The Vanguard's starting kit is a content record (`content/classes/kits.json`), and ten static checks guard
it. `Kits.Issue` gives the kit to a created hero as a fixed list of events. `RunStart.Begin` starts a run: it creates the
hero, issues the kit with 15 coin, and gives 2 supply. `RunStart.Preview` lists what that run holds, for the creation screen.
**Nothing changes on screen: a run start creates the hero and gives the kit, 15 coin and 2 supply since M1-19c; only tests
call it until the demo (M1-25) and generation (M1-27).** One rules bump (36 → 37), no save bump (25). M1-19's Done-when
boxes 2 and 3 are ticked, and M1-19 is complete.

**Told to the owner, decided by the lead under the standing delegation (2026-12-24).** The points below, the plan calls and
the carries are all the lead's decisions. The owner has not ruled on any of them, and each can still be changed.
1. **The "mundane" check covers the kit's weapons, shield and armour** (V21 (a) `KitMundane`). The two Healing Potions are of
   rarity common, and the healing check covers them.
2. **Done-when box 2 is ticked with some clauses carried to later steps.** It rests on ten static checks, one load refusal
   with a test (the empty pack) and one test row (`V21.KitIssueStable`). Carried by name: the companion halves of (b) and (c)
   to M2-21, the on-hit half of `KitVerbPerSet` to M1-21, its focus and `fallbackOnly` parts to M2-09, each with a Done-when
   box in that step. Basis: owner ruling 3 of 2026-12-03 (a rule is a refusal, a check or a named deferral), and the way box 1
   was ticked.
3. **Nothing changes on screen.** The Godot demo keeps its classless hero until M1-25, and issue #22 closes on tests.
4. **A hero arranged with Strength 0 or -1 still gets the whole kit.** It starts Strained, at speed 3, with its AC unchanged,
   because a creation warning never blocks (starting kits 4.6). M1's creation screen (M1-37) is to offer only the suggested
   array, so a player will not be able to make one.
5. **The opening events are not in the command log, and the hero inputs are stored nowhere durable yet.** A replay rebuilds
   the start with `RunStart.Begin`. M1-27 gives the inputs their stored form, and M1-33 writes the replay header.
6. **Rules version 37 changes no existing outcome**, and the save version stays 25.
7. **Which numbers the M1 creation card shows is a question for M1-37.** The spec's default is the run-1 strip of starting
   kits 4.6: silhouette, role word, AC and the hand-off line, with the rest on inspect.

FYIs for the owner (no answer needed):
- Saves and command logs from rules 36 still load. The save version did not move, a command log holds no rules version,
  and a save's rules version is checked for form only until the replay rule of M1-27 [M1-33: the replay header is that
  step's]. They play the same, because no command's outcome changed.
- A class with no kit loads. Only a run start refuses it, by name.
- The kit leaves one of the two belt slots free, as designed.

What `RunStart.Preview` holds for the default Vanguard:

| Part | Content |
|---|---|
| Set A, in hand | warhammer and shield; AC 18 |
| Set B | greataxe; AC 16 |
| Armour | chain mail |
| Belt | one stack of 2 Healing Potions |
| Coin and supply | 15 and 2 |
| Numbers | HP 21, Recovery 8, ability difficulty 13, speed 5 with either set |

The preview does not hold the rest: the started hero's second belt slot and pack are empty, it has no trinket, and it attacks
at +5 with either weapon (`RunStartTests.The_started_Vanguard_matches_VG_5_5_at_level_1`).

The nine opening events, in order: `ItemCreated` for the warhammer, the shield, the greataxe, the chain mail and each of the
two potions; `ItemMerged`, which joins the second potion to the first; `CoinChanged` (15, from the kit); `SupplyChanged` (2,
from the start). Every piece has origin `{kit, 0}` and has been held. Which clause of V21 is held where is in the
[V21 table](#v21-a-to-e-on-the-m1-data).

Plan calls (one line each, numbered as in the plan, which has the detail):
1. `KitPackEmpty` is a load refusal, not a check: a kit record has no `pack` key, so no kit that loads could fail one.
2. `KitMundane` asks only for the rarity. The loader refuses a mundane item with a base, a property or a signature.
3. `KitMundane` covers weapons, shield and armour (point 1 above).
4. A shield's bash is neither a damage type nor a verb of the kit.
5. A set of a focus alone reports no verb until M2-09. M1 ships no such kit.
6. `RulesContext.FindKitOf` is the lookup. A class with no kit loads, and `KitRecordTests.Every_built_class_has_one_kit`
   pins the repository.
7. A kit needs one belt slot more than its stacks when one holds two doses or more: each later dose is created in a free slot
   and merged from there.
8. `Kits.Issue` refuses on any problem at the class's suggested array, not only an illegal set or untrained armour or shield.
   One list serves the checks and the issue, and such a kit is a content defect that V21 reports too. Strain at a hero's own
   array never blocks.
9. `KitAcFloor` skips its two AC questions when the kit is illegal, untrained or Strained at the suggested array. It always
   checks the number itself.
10. A kit's AC is the better of its two sets.
11. The arrangements checked are the 360 distinct ones of the class's array (`HeroCreation.Arrangements`).
12. Rules 37 came with the first task that could produce a new state (Task 2).
13. `Kits.Problems` and `RunStart.Begin` use unit id 1, so a training seam of a test for unit 1 applies to them.
14. The full-HP assertion in `RunStart.Begin` has no failing test: no M1 item moves maximum HP.
15. `ClassFixtures.Created` stays the hero without a kit; the one with it is `ClassFixtures.Started`.
16. The preview has no attack, damage, verb or warning. Creation warnings are M2-09's.
17. The checks share no cache. All ten take about 12 ms warm. A whole validation run went from 36-38 ms to 52-56 ms warm, and
    from 128 ms to about 210 ms as the first run of a process.
18. The V21 rows have no `deps`, as every row has none today.
19. A kit's `classId` says whose kit it is and is no class requirement, so `ClassGatedContent` does not read `kits.json`.
20. Three `KitIssueStable` tests (equal inputs, save and load, reloaded content) are guards: only state outside the inputs
    could fail them, and this PR adds none.

Rulings made while building:
- The plan named `items/armour_verbs.json` as a file the rules are built from. The file is `items/averbs.json`, and
  `RulesContext.ContentFiles` names it through `ArmourVerbsKind.File`.
- The plan says that command logs from rules 36 are refused. The code does not refuse them (the first FYI).

Behaviour changes:
- None in play.
- New refusals at load: a kit record with a broken reference or an impossible value (`content/README.md` lists them), and a
  `heroKitPotions` that is missing, below 1 or above `stackMax.potion`.
- A consumable without a `kind` on a kit's belt is refused at `classes/kits.json`, `$.kits[i].belt[j].item`. The final review
  found that it made the load throw an `ArgumentException` with no file or field, because the kits resolve before the items
  (KIT-1; `KitRecordTests.A_belt_consumable_without_a_kind_is_refused_at_the_belt`).
- New build failures: a kit that loads and breaks a V21 clause.

Test numbers that moved:
- Renamed: `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty_six` → `..._thirty_seven`: 36 → 37.
- `ItemContentTests`: its two `consumables` rows are rewritten for `heroKitPotions`, and three are added.
- `FamilyRecordTests.Load` leaves the kits file out, because its edits remove items that the kit names.
- `CreatedHeroTests` and `HeroReplayTests` share `ClassFixtures.Field` and `FieldSeed`.
- New in `ArchitectureTests`: three tests (the files the rules are built from, no check calls `Kits.Issue`, only `Kits` names
  the kit channel and coin).
- New files: `KitRecordTests` (44), `KitProblemTests` (21), `KitIssueTests` (16), `V21CheckTests` (39), `RunStartTests` (14),
  `KitIssueStableTests` (9) and `CreationPreviewTests` (5), with the helper `KitFixtures`.

Versions and evidence:
- Rules version 37, save version 25, `GenVersion` 1. `ContentHashes.g.cs` moved in Tasks 1, 3 and 5; `StreamHandles.g.cs` and
  the name list did not. `checks.json` has 60 rows.
- Core.Tests 8,786 → 8,940 (by task: 8,833, 8,871, 8,911, 8,925, 8,934, 8,939, 8,939; final review fixes: 8,940);
  Analyzers.Tests 308.
- Mutation checks: every change that the plan expects a test to catch failed the tests it names. Removing the full-HP
  assertion fails none (plan call 14). Three counts of the last runs differ from the plan's: another seed 4 (plan 2), set B
  before set A 14 (plan 10; made where `Problems` also reads the order), and problems asked at the hero's own array 4 (plan
  6). The rest are in the task reports; those of the early tasks were taken before all the tests existed.

What the whole of M1-19 built of its Implements list, and what is left:

| Id | Built | Left for a later step |
|---|---|---|
| CL 7.3 | the subclass's place, level 3 only, in the ladder (M1-19a) | the subclass record: M1-21a (built), held by a unit since M1-21b; its choice: M1-21f (built); two more: M2-04 |
| CL 7.4 | the ladder's levels 1 to 3 as records and preview (M1-19a, M1-19b); level 1's full kit (M1-19c) | the level-ups: M1-21f (built); levels 4 to 10: M2-04 |
| CL 12.1 | the class record (M1-19a), read by units (M1-19b) | `subject` and `trigger` on the rest: M1-20a-1 (built); talent and subclass records: M1-21a (built); the class fields refused today: M2-04 |
| CL 12.2 | the class checks (M1-19a) | the linked abilities and the lines, `UnlinkedClassGrant` (M1-20a-2, built); `ClassGatedContent` grows with each requirement field: M1-22, M1-30, M1-31, M1-33 and the M2 steps that the M1-19a notes list |
| VG 5.5 | the level-1 row, on a started hero (M1-19c) | levels 2 and 3: M1-21f (built); above: M2-04 |
| VG 7.1 | the chassis and training (M1-19a, M1-19b) | |
| VG 7.10 | the starting kit: gear, 2 potions, 15 coin, both sets with an on-hit verb (M1-19c) | Practised Hand, which reads those verbs: M1-21e (built) |
| VG 7.14 | the inputs, their refusals and the ladder preview (M1-19b) | the screen: M1-37 |
| VG 9.1 | option records with ranks, stance records, `turnAllowance` as a pool kind (M1-19a) | the records of the option abilities and Empower lines: M1-20a-1 (built), in play: Press and Hew since M1-20d, the lines since M1-20e; the first `turnAllowance` records: M1-21a (built); `rankSchedule`, Arts, window fills and verb borrowing (VG-19): M2-04 |
| VG 13.1 | the records (M1-19a), `stanceIds` on the unit (M1-19b) | rank texts, `hewUseCap`, the Empower lines and `conditions.equiv.json`: M1-20a-1 (built); the talent and subclass records and `sharesToppleCount` on Topple: M1-21a (built); the picks: M1-21b (built); no `perTargetRoundCount` record (M1-21a); `rankSchedule`: M2-04; the camp re-pick: M2-20 |
| SK 4.1 | the hero's kit, its issue and creation order (M1-19c) | companion kits: M2-21; variants: M3-03 |
| SK 4.2 | the budget: 2 potions, 15 coin, no trinket, empty pack, one free belt slot; supply from the run (M1-19c) | a recruit's: M2-21 |
| SK 5.1 | the Vanguard's row (M1-19c) | the other classes: M2-09 |
| SK 10 | the M1 row but for V21 (f) and the gear strip (M1-19c) | V21 (f): M1-33; the gear strip: M1-37 |
| SK-1 | exactly 15 coin from the kit (M1-19c) | its ledger line: M1-33 |
| SK-3 | the issue row for a hero (M1-19c) | hire: M2-21; Old Friend: M3-03 |
| SK-10 | V21 (a) to (e) registered, but for the named deferrals of the [V21 table](#v21-a-to-e-on-the-m1-data) (M1-19c) | (b) recruit and (c) companion: M2-21; (d) on-hit: M1-21a (built); (d) focus and `fallbackOnly`: M2-09; (f): M1-33; (g) to (j): M2-09; (k), (l): M3-03 |
| VG-10, VG-11 | the `turnAllowance` pool kind; `rankCategory` and the option checks (M1-19a) | `perTargetRoundCount` as a record: not built, the counts stay engine state (M1-21a); the rank validators and `rankSchedule`: M2-04 |

Carries: each is also in its step in [m1-vertical-slice.md](m1-vertical-slice.md), [m2-full-run.md](m2-full-run.md),
[m3-between-runs.md](m3-between-runs.md) or [m4-breadth.md](m4-breadth.md) ("M1-19c"):
- To M1-21: the on-hit half of `KitVerbPerSet`, with a Done-when box (built in M1-21a); the level 2 and 3 rows of Vanguard design 5.5 [built in M1-21f].
- To M1-22: the lowest legal party AC (`Kits.LowestLegalPartyAc`, 11) becomes data.
- To M1-25: the demo starts through `RunStart.Begin`, and decides whether to show the opening events.
- To M1-27: the pipeline calls `RunStart.Begin` before floor 1 is generated; the stored forms of `HeroInputs`.
- To M1-33: the replay header with the hero inputs, and the kit in `GenInputs`; the kit coin on its own ledger line, with the
  edit of the test that names who may write it; V21 (f).
- To M1-37: the gear strip from `RunStart.Preview`, its strings, and the question of point 7.
- To M1-END: how its line "V21 (a)–(f)" is read.
- To M2-09: one kit per creation pick; `fallbackOnly` and the focus verb, with a Done-when box; `lootLanes` and the display
  fields; the creation warnings; a dep on `V7.NameRegistry` with V21 (g); the belt rule, if a kit has two belt items.
- To M2-21: companion kits, `recruitKitPotions`, the companion halves of V21 (b) and (c), with a Done-when box, and the issue
  on hire.
- To M3-03: kit variants, so a class may have more than one kit; V21 (k) and (l). To M3-04: a kit piece that an heirloom
  leaves unissued. To M4-02: `chassisOnly`.

Deferred, no step named:
- The full-HP assertion at a run start has no fixture that fails it (plan call 14). The first item that moves maximum HP
  makes one possible.
- The deferred minors of M1-19a and M1-19b stay as their notes list them, but for the two that Task 4 closed: the scene
  written twice, and the silent dependence on seed 7.

Deferred minors of the task reviews, by task. None changes what ships:
- Task 1: the belt refusal says that a merge slot is counted even when no stack needs one (T1-M1).
- Task 1: the belt rule is stricter than the fold requires (T1-M2; carried to M2-09).
- Task 1: the refusal text of `heroKitPotions` formats its numbers by the current culture, and no test pins it (T1-M3).
- Task 1: `KitFixtures` has three unused usings (T1-M4; its `Rules` helper, unused in Task 1, is used since Task 2).
- Task 2: the doc of `Kits.ArmourClasses` leaves out what the fold throws for a kit that cannot be placed (T2-M1).
- Task 2: the stand-in hero is built twice in `Kits.Problems` and once per `ArmourClasses` call (T2-M2).
- Task 2: the no-verb loop takes the set order from the enum, not from `SetsOf` (T2-M3).
- Task 2: the armour piece carries a main hand as a filler value (T2-M4).
- Task 2: a refusal text reads "1 physical damage types" (T2-M5).
- Tasks 2, 4 and 6: the first failing run was a compile failure of the whole test project (T2-M6, T4-M4, T6-M6).
- Task 3: a throw that cannot be reached prints the kit's id, not the class's (T3-M1).
- Task 3: nothing pins that a check owns every kind of kit problem (T3-M2).
- Task 3: `No_static_check_calls_Kits_Issue` scans single lines of text (T3-M3).
- Task 3: the skip in `KitAcFloor` reads the numeric order of an enum (T3-M4).
- Task 3: six checks each build the rules and ask for the problems (T3-M5).
- Task 3: the checks and the README table were added in one step, so the table test was not seen failing alone (T3-M6).
- Task 4: the class comment of `RunStartTests` describes only the scenes of `ClassFixtures.Started` (T4-M1).
- Task 4: the full-HP refusal and its text have no test (T4-M2; the first item above).
- Task 4: nothing at the call says why the excess of `Supply.Gain` can be ignored: the loader keeps `supplyStart` within
  `supplyCap` (T4-M3).
- Task 4: one supply test writes the kit's event count as a number (T4-M5).
- Task 5: one blindness test varies the seed, the map and the square together (T5-M1).
- Task 5: one replay assertion finds the potion stack by its place in the list (T5-M2).
- Task 5: three guard tests have no mutation that fails them through the kit (T5-M3; plan call 20).
- Task 5: the content-reload test starts the expected run twice (T5-M4).
- Task 5: why the set-order mutation fails 14 tests and not the plan's 10 was not investigated (T5-M5).
- Task 5: the script's assertions depend on the rolls of seed 2 (T5-M6).
- Task 6: nothing in `RunStart.Preview` says that its set order rests on set A being in hand at the start (T6-M1).
- Task 6: the probe that swaps sets and reads the AC exists in `Kits` and in `RunStart` (T6-M2).
- Task 6: the every-arrangement test compares numbers, not items (T6-M3).
- Task 6: no comment says why a Strained preview has ability difficulty 9 (T6-M4).
- Task 6: the doc of `RunStart.Preview` names refusals that it cannot reach (T6-M5).

Final review: four areas over the whole branch found no Critical and no Important finding. One code finding was fixed in
59ac29b with a test that failed first: a consumable with no kind on a kit's belt made the content load throw
`ArgumentException`, and is now refused at `$.kits[i].belt[j].item` (`KitRecordTests`, 44 cases; Core.Tests 8,940). The docs
findings were fixed in the same commit: Done-when boxes for the carried V21 clauses in M2-09 and M2-21, the training-offer
carry named as M2-04, and the replay header placed in M1-33. A probe of 2,247 odd kits made no kit check throw. The scoped
re-review found every fix correct and nothing new.

M1-19 Done-when check (the whole step):
- Box 1 was ticked by M1-19a: `ClassCheckTests` and `ClassNameTests`.
- Box 2 is ticked: the ten checks (`V21CheckTests`), the empty pack
  (`KitIssueTests.The_kit_leaves_the_pack_empty_and_one_belt_slot_free`), and `V21.KitIssueStable` (`KitIssueStableTests`,
  `RunStartTests.The_events_alone_rebuild_the_started_state`), with the clauses of point 2 carried by name.
- Box 3 is ticked: `KitIssueTests.Kit_issue_emits_CoinChanged_15_from_kit` and
  `RunStartTests.A_run_starts_with_the_kit_then_the_supply`.
- Box 4 was ticked by M1-19a: its [plan](../superpowers/plans/2026-12-24-m1-19a-class-records.md) and
  [issue #22](https://github.com/LucasBBacon/DungeonTTRPG/issues/22#issuecomment-8015827268).
- Issue #22 can close once this PR is merged and CI is green on `main`. Next step after merge: M1-20.

### M1-20a-1 notes for owners

M1-20a-1 ([plan](../superpowers/plans/2026-12-24-m1-20a-1-the-records.md)). PR: [#142](https://github.com/LucasBBacon/DungeonTTRPG/pull/142). It is the first of
seven PRs for M1-20.

**What was built.** The records of the Vanguard's level-1 kit and their loaders: the abilities Patch Up, Press, Hew and
Empower, the link from a feature or an option to its ability, whom each acts on and when, the nine Empower lines, the flags
of Momentum and Bar the Way, the condition equivalence table, the player-facing texts, and three figures for the checks to
come. **Nothing changes on screen or in play: the records load since M1-20a-1, and no unit holds them until M1-20b, 20d
and 20e.** [Patch Up and Onslaught are held since M1-20b, Press and Hew since M1-20d, Empower since M1-20e.] Rules stay
37 and save stays 25. No Done-when box is ticked.

**Told to the owner, decided by the lead under the standing delegation (2026-12-24).** The points below, the plan calls and
the carries are all the lead's decisions. The owner has not ruled on any of them, and each can still be changed.
1. **M1-20 is split into seven PRs.** Each ability is given to the hero only in the PR that makes it work.
2. **The 17 player-facing texts are first drafts** of the design's wording: four features, three Techniques, the stance and
   nine Empower lines. The PR lists them in full. Six are pinned word for word by `ClassTuningTests.The_texts_say_the_rule`;
   a rewording edits that test. Two were reworded after the final review to open with their limit: Patch Up, "Once per
   rest, as a bonus action, regain HP equal to your Recovery.", and Onslaught, "Once per camp, on your turn, take one more
   action this turn."
3. **Empower has nine lines,** one for each M1 weapon verb but Aim and Graze, as Vanguard 6.6 says. Eight work in M1
   (since M1-20e). Parry's is a record only until M2-04, because the design leaves it pending a ruling (VG-18).
4. **Bar the Way's text speaks only of an opportunity attack,** the one trigger that exists in M1. It says that movement
   gained after the stop still counts, as D-18 ruled.
5. **A state such as Momentum is declared as a flag,** and four Empower lines have one too.
6. **Three figures are written as data for the checks:** 40% of pushes collide, attacks hit 65% and crit 5% of the time. They
   are the design's illustrative numbers, and nothing in play reads them.
7. **The rate at which pushes meet a hazard waits for M2-13,** the first step with such hazards.
8. **The cost "on an event" moves to M2-04** (VG-7), with a Done-when box there, because no M1 feature uses it.
9. **`CREDITS.md` names Patch Up (Second Wind) and Onslaught (Action Surge),** Onslaught one PR before its record.
10. **The equivalence table has a row for each of M1's 11 condition records,** not for all 32 of the catalogue as Vanguard
    9.2 says. Each later condition record brings its row, and the loader refuses it without one. Until then a flag is
    checked against those 11 only. Three conditions of M1 are defined in code and have no record: Steeled, Unyielding and
    composure (`cond.steeled`, `cond.unyielding`, `cond.composed`). They are outside the table, and the loader neither asks
    for their rows nor accepts one. M1-20a-2 decides whether `FlagNotCondition` covers them, or says why not.
    [M1-20a-2: it covers them]
11. **Each feature, Technique and stance now says whom it acts on** (itself, the hit target, the mover, or "per line" for
    Empower) **and when** (bonus action, on a hit, on your turn, on a keyed hit, when a Technique is paid). The design gives
    these as prose (Vanguard 7.13); the closed lists are the lead's.
12. **`techniquePush` is defined as a mark on Press's push.** The design names it and does not define it.
13. **The two rank validators** (`RankAddsNoDice`, `RankKeepsBounds`) **move from M1-20 to M2-04,** with a Done-when box
    there, because M1 has no rank II.

FYIs for the owner (no answer needed):
- Saves and command logs still load and play the same. The content hashes moved, as with any content edit.
- M1-19a and M1-19c raised the rules version for content that changed no outcome. This PR does not: a version follows a
  reachable outcome. A unit built by hand that holds Patch Up or Press plays differently than before; no created unit can
  hold either.

Plan calls (the plan gives the reasons):
1. The rules version does not rise.
2. Onslaught's record is M1-20b's; its feature has the trigger `ownTurn` and no ability yet. [built in M1-20b: the
   feature links `ability.vanguard.onslaught`]
3. A granted class ability must be linked, at its link's level. The converse comes with the last grant (built in M1-20e,
   as the check `content.CL122.UngrantedClassLink`).
4. An ability's level is derived from its link, not stored.
5. The heal's permille is on the ability record, 1 to 1000; the 500 for other classes is the check's.
6. `techniquePush` marks a push that is not verb-sourced, on an `onHit` ability. Its first reader is M1-20d (built).
7. `weapon` is a mark on a damage part, not a new damage type, and an unresolved one is never rolled.
8. Damage on an `onHit` ability loads now. A gear property may not grant a charge that has any until M1-20d (built: it may).
9. A held Press would push today, so nobody holding it is its only guard. Since the final review a test states what it does
   (`ClassLinkTests.A_held_Press_pushes_already_without_its_size_limit`). [Gone in M1-20d: Press is granted and has its
   size limit, `PressTests`.]
10. `onEvent:<id>` moves from M1-20 to M2-04.
11. `subject` is one list of four tokens; the type `FeatureSubject` is now `EffectSubject`.
12. `trigger` is one closed list and agrees with the linked ability's cost.
13. The loader does not hold a feature's subject against its ability's target; the check reports it.
14. `hewUseCap` is required exactly when a class has an option that adds dice.
15. Effect kinds are one vocabulary in three lists; a condition's kind loads in a class record only beside a flag.
16. Grappled's kind is `movement.speedZero`, Bar the Way's `movement.remainingZero`.
17. A condition record without a row in the equivalence table is refused. The three conditions defined in code are outside it
    (point 10 above).
18. Nine Empower records, of which eight act in M1.
19. The lines of Lunge, Nick, Parry and Pry have a flag.
20. A line's effect kind says what it does.
21. A line has no field for dice or flat damage. Since the final review it may not name `damage.extraDice` either.
22. The tuning lists the design's levels 1, 4, 5 and 10; the check runs at those that are built.
23. `contactRate` is left out until M2-13.
24. The texts are required by the loader.
25. `CREDITS.md` names Onslaught one PR early.
26. An Empower line has no `subject` or `trigger` of its own until M2-04.
27. Two details of the plan's critique were declined.

Rulings made while building:
- Where the plan and the code differ in the name of a file or member, the code wins and the difference is reported. One
  case: the constant `AbilitiesFile` is in `ClassJson`, not in `ClassesKind`.
- `content.CL122.ForbiddenClassGrant` does not read `classes/empower.json`, so a forbidden effect kind on an Empower line
  loads and nothing reports it. No shipped line has one. The check reads the lines from M1-20a-2.
  [built in M1-20a-2]
- The plan left two points open, and the implementer chose the strict reading (Task 3). A linked ability whose cost has no
  trigger (`action`, `reaction`, `attack`, `move`, `free`) is refused with any trigger. With two options that name
  `damage.extraDice`, `hewUseCap` is held to each option's pool.
- Final review, DOC-3: the texts of Patch Up and Onslaught open with their limit, as the texts of other limited uses do. A
  player would otherwise read Onslaught as usable every turn. The text of Techniques stays: it names what it spends, and
  the pool's size changes by level.
- Final review, A1: the loader does not refuse a class grant whose ability does not act yet, because that guard would be
  deleted two PRs later. Tests pin what is not granted, and M1-20b and M1-20d each carry the rule that a grant lands
  only with its behaviour. [M1-20b kept it: both grants land in its Task 4] [M1-20d kept it: Hew acts from its Task 1
  and Press from its Task 2, and both are granted in its Task 3] A grant out of order is caught by those tests and by
  review, not by the loader.

Behaviour changes:
- None in play.
- New refusals at load (`content/README.md` lists them): a bad `heal`, `weapon` type or `techniquePush`; a property's
  grant of a charge with damage, or of an ability with a `heal` block; a bad or missing `ability`, `subject`, `trigger`,
  `hewUseCap` or `flag`; a class ability granted without its link; a missing text; a condition record without its
  equivalence row; a bad Empower line, one that names `damage.extraDice` included, or class tuning.

Test numbers that moved:
- `OnHitRecordTests` (damage on an `onHit` ability loads), `AbilityRecordTests` (`onEvent` names M2-04), `PoolRecordTests`
  (the renamed guard), `KitRecordTests` (the kind before the kits), `MoveFramePersistenceTests`, `HeroCreationTests`, and the
  three fixtures that add a condition.
- New files: `TechniqueFieldTests`, `ClassLinkTests`, `ClassFlagTests`, `EmpowerLineTests`, `ClassTuningTests`.

Versions and evidence: rules 37, save 25, `GenVersion` 1; `ContentHashes.g.cs` moved in Tasks 1 to 6; the name list did not
(2,897 entries, 344 retired). The final review's fixes moved the display hash again (it begins `4afe60d4`) and neither of the
other two. Core.Tests 8,940 → 9,111 (by task: 8,960, 8,986, 9,012, 9,036, 9,064, 9,087, 9,087; the final review's fixes:
9,111); Analyzers.Tests 308.

Implements, so far:

| Id | Built in M1-20a-1 | Left |
|---|---|---|
| VG 6.4 | `hewUseCap` (rule 7) and the tuning (rule 8) | `HewCeiling`, `TechniquePickerSize`: M1-20a-2 (built); the rules in play: M1-20d and 20e (built), but for rule 7, whose cap nothing in play reads: M2-04; the rank validators: M2-04 |
| VG 6.5 | the three option abilities and their texts | Press, Hew: M1-20d (built); Empower: M1-20e (built) |
| VG 6.6 | the nine M1 line records | eight in play: M1-20e (built); Parry's: M2-04 (VG-18); rank II: M2-04 |
| VG 6.7 | Momentum's flag and text | in play: M1-20f (built) |
| VG 7.2 | Patch Up's record and text; the `heal` block is self-only | in play: M1-20b (built); heals of an ally: M2-05 to M2-08 |
| VG 7.3 | Onslaught's trigger and text | its record and play: M1-20b (built) |
| VG 7.4, CL-6 | Bar the Way's subject, trigger, flag and text | in play: M1-20c (built) |
| VG 9.2 | the flag block and `conditions.equiv.json` | `FlagNotCondition`: M1-20a-2 (built) |
| VG 11, 12.1 | the M1 records but Onslaught's | the engine parts: M1-20b, 20c, 20d, 20e and 20f (built); the lockout rows (box 5): M1-20c (built), Drive Through's row: M1-21d (built), the M2 rows: M2-04 |
| VG-7 | | the cost `onEvent`: M2-04 |

Carries, each also in its step:
- To M1-20a-2 (built): the checks. `ForbiddenClassGrant` also reads the Empower lines, where a forbidden effect kind loads
  unreported today, and so does `verb.empower`, a line that names Empower itself.
- To M1-20a-2 (built), from the final review:
  - whether `FlagNotCondition` covers the three conditions defined in code (point 10 above), or why not;
  - `HewCeiling` fails when `classes/tuning.json` is absent, and no check over the Empower lines passes because
    `classes/empower.json` is: the content loads without either file, and the loader does not say so;
  - a check that every granted ability that is not a universal action is linked. The loader asks for the link of an
    `onHit` ability and of an id that starts `ability.`; any other id is taken for a universal action, and nothing lists
    those;
  - a check that a `techniquePush` belongs to a Technique (with M1-20d, below).
- To M1-20a-2 (built), one deferred item: tests for the few loader behaviours that Tasks 5 and 6 probed by hand and that still have
  none (the list is in the step).
- To M1-20b (built): Onslaught's record; the heal acts. To M1-20c (built): Bar the Way acts. To M1-20d (built): Press and Hew
  act, and Press's push reads `techniquePush`. To M1-20e (built): eight lines act. To M1-20f (built): Momentum acts.
- To M1-20b (built) and M1-20d (built): an ability joins `grants` only in the commit that makes it act. Granted early, Patch
  Up is paid and heals nothing, and an `onHit` ability with damage beside an effect is paid and its damage dropped; the
  loader accepts both.
- To M1-20d (built; the check came in M1-20a-2): nothing ties `techniquePush` to a Technique. A gear charge may carry
  it, and a weapon property may grant `ability.vanguard.press`. M1-20a-2 adds the check or M1-20d the guard, before a
  rule reads the mark. [M1-20a-2 added the check]
- To M1-20e (built): weapon properties that already give what their verb's Empower line gives (Heavy Push, Paired Throw,
  Long Skewer, Wide Cleave, and Lunge Guard once it is on items). Vanguard 6.5 says Empower is "greyed when no line
  fires"; the M1-20e plan decides whether such an overlap counts. [It does not count as firing: M1-20e call 3]
- To M1-21: Drive Through and Pivot read `techniquePush`. [Pivot: built in M1-21c; Drive Through: built in M1-21d]
- To M2-02 and every step that adds a condition record: its row in the equivalence table. A condition defined in code has none.
- To M2-04: `onEvent:<id>`; the rank validators; Parry's line and the VG-18 ruling; `subject` and `trigger` on the lines.
- To M2-13: `contactRate` and the contact term of `HewCeiling`.

Deferred, no step named: the task-review minors below that name no step (T1-M1 to T1-M3, T2-M2, T2-M3, T3-M1 to T3-M4,
T4-M2 to T4-M5, T5-M1 to T5-M3, T6-M3), and one note of the re-review: "Once per rest" and "Once per camp" in the two
texts are exact while levels 1 to 3 are all that is built; the step that builds level 5 rewords them [M2-04; M1-20b
wrote it there].

Deferred minors of the task reviews, by task. None changes what ships:
- Task 1: the summary of `AbilityRules` still says that an `onHit` ability "has effects"; none is required (T1-M1).
- Task 1: a weapon-typed damage part built in code may also carry a type, `Untyped` or a trap (T1-M2).
- Task 1: a near miss such as `"weapons"` gets a refusal text that cannot name `weapon` (T1-M3).
- Task 1: `WeaponAttack` builds forced parts without `techniquePush`; M1-20d checks that a rebuilt part keeps the mark
  (T1-M4; carried to M1-20d, built: `PressTests.A_part_that_is_cut_keeps_its_mark`).
- Task 2: a summary in `ClassChecks.cs` said that M1-20 ships the ability record (T2-M1; fixed in Task 7).
- Task 2: `ClassLinks.Of` does not guard its precondition, that the options are records with a rank (T2-M2).
- Task 2: a refusal text quotes "no pool" as if it were an id (T2-M3).
- Task 3: the refusal of an ability whose cost has no trigger is untested, and its text misleads (T3-M1).
- Task 3: `hewUseCap` with two options that add dice is neither tested nor stated in the summary (T3-M2).
- Task 3: the refusal text for a feature's trigger calls `keyedHit` an ability's cost, which it is not (T3-M3).
- Task 3: a `hewUseCap` below the pool loads and nothing reports it (T3-M4).
- Task 4: the refusal of a condition's kind points an option rank to a `flag` block, which an option cannot have (T4-M2).
- Task 4: `ClassEffectKinds.IsKnown` is false for a condition's kind, although the vocabulary holds it (T4-M3).
- Task 4: the canonical-bytes test does not try a stance without a flag (T4-M4).
- Task 4: `ConditionFixtures.EquivalenceRows` needs fixture ids that sort after `cond.surprised`, and does not say so
  (T4-M5).
- Task 5: `EmpowerLine.IdOf` does not guard its precondition, an id that starts with `verb.` (T5-M1).
- Task 5: the loader does not require a line for each M1 verb; a test holds that for the repository (T5-M2).
- Task 5: `minClassLevel` has no upper bound, for options and for lines (T5-M3).
- Task 5: a forbidden effect kind on an Empower line loads unreported (T5-M5; carried to M1-20a-2, built).
- Task 6: three texts repeat figures that live in the records: 1d4, 1 square, up to 2 (T6-M2; carried to M1-20d, built,
  and 20e, built).
- Task 6: the Momentum text says "On your turn" and "on your own turn" for one notion (T6-M3).
- Task 6: the Bar the Way text does not tell granted movement from a raised speed (T6-M4; carried to M1-20c, built).
- Task 6: the summary of `ClassTuningKind` says that the limit divides by the hit rate; the check carried to M1-20a-2
  divides nothing (T6-M5; carried to M1-20a-2, built).

Final review: four areas over the whole branch (the ability records and the link; the class records and the new loaders;
the tests; the docs and texts). It confirmed that nothing reachable in play changed, so rules stays 37. No Critical
finding. One Important finding, in the docs: the notes said the equivalence table covers every M1 condition, while the
three conditions defined in code have no row. One fix commit answered it and the smaller findings: two new load refusals
(`damage.extraDice` on an Empower line; a gear grant whose ability heals), 24 more tests (Core.Tests 9,111), the two
reworded texts, and the carries above. A scoped re-review of that commit found every finding answered and nothing new in
the code; its one wording point (the Vanguard 6.5 citation in the M1-20e carry) is fixed.

Refs #23. The issue stays open until M1-20f. Next step after merge: M1-20a-2 (the checks).

### M1-20a-2 notes for owners

M1-20a-2 ([plan](../superpowers/plans/2026-12-24-m1-20a-2-the-checks.md)). PR: [#143](https://github.com/LucasBBacon/DungeonTTRPG/pull/143). It is the second
of seven PRs for M1-20.

**What was built.** The design rules of the Vanguard's level-1 kit are now checked on every test run and in CI
(`RepositoryContentTests`): six new checks and five extended ones. **Nothing changes on screen or in play.** Every check
passes on the shipped content; none found a fault in it. Rules stay 37 and save stays 25. Done-when boxes 1 and 2 of
M1-20 are ticked. Of box 3, `FlagNotCondition` passes; the Momentum clauses are M1-20f's (built).

| New check | Fails when |
|---|---|
| `content.ABL145.ClassAtWills` | a class has fewer than 2 at-will abilities at level 1, or none that deals damage; one that spends a pool is no at-will |
| `content.CL122.UnlinkedClassGrant` | a class grants an ability that is no universal action and that none of its features or options links at that level |
| `content.VG132.HewCeiling` | another option, a feature, a stance or an Empower line adds more damage to a hit than Hew does on average, or more than that to one unit; or it reaches several units, or names dice or a push that no record measures; or Hew does more than its dice; or a class has Hew and there is no tuning, or adds dice and has no Hew; since M1-21a also a talent or a subclass's feature or option that the ladder offers, and a pull that no record measures |
| `content.VG132.TechniquePickerSize` | a unit can know more than 6 options of one pool |
| `content.VG132.FlagNotCondition` | a state flag does what a condition does |
| `content.VG33.TechniquePush` | a push marked as a Technique's belongs to no class option, or an item grants it |

Extended: `content.DH21.MissingRestDefensiveTool` (the amount healed: all of Recovery for Patch Up, half for any other
class's tool; arrives at level 1; a pool that is never empty), `content.ABL145.ClassPools` (a pool that nothing spends or
that is empty, and an ability that costs more than its pool holds), `content.ABL145.AreaCapByLevel` (a class ability at the
level it arrives), `content.CL122.ForbiddenClassGrant` (the Empower lines) and `content.CL122.ClassGatedContent` (the
abilities and the lines).

**Told to the owner, decided by the lead under the owner's standing delegation (2026-12-24).** The points below, the plan
calls and the carries are all the lead's decisions. The owner has not ruled on any of them, and each can still be changed.
1. **Hew's limit is checked at levels 1 to 3,** the ones that exist, not at the design's 1, 4, 5 and 10. Press passes it:
   1.6 a use and 2 to one unit, against Hew's 2.7. M2-04 checks the rest.
2. **Press would fail if more than 67.3% of pushes collided.** The figure in the data is 40%, the design's illustrative
   number. The simulator's report of the real rate is carried to M2-24.
3. **A flag may not copy Steeled, Unyielding or composure either.** The design asks for every condition of the catalogue; the
   check covers the 14 that M1 has, and each later one joins with its step.
4. **"A unit has two at-wills" is checked for classes only.** M1-22 decides it for monsters; the Kennel Whelp has one.
5. **The other way to be a rest tool,** a defensive effect instead of a heal, still waits for the first class that needs it.
6. **The Technique picker is counted per pool,** over every option a class can ever have. That is stricter than the design's
   reachable sets once options exclude each other (M2-04). The subclass is read since M1-21a; talents are not, since none
   can add an option before M2-04.
7. **Full Recovery from a rest tool is Patch Up's alone,** by its feature's id. A second class that should have it needs a new
   decision.

FYIs for the owner (no answer needed):
- Saves and command logs still load and play the same. The content hash moved, because the list of checks is content.

Plan calls (the plan gives the reasons):
1. The rules version does not rise.
2. `HewCeiling` runs over the built levels; the tuning's list must name one of them.
3. It divides nothing: equal damage passes.
4. It measures options, features with their own ability, stances and lines. What it cannot measure fails: an area, several
   targets, a dice or push label with nothing behind it. Not read: what a condition deals later, the weapon's own damage in a
   linked weapon attack, a gear charge.
5. A push or a pull that is not verb-sourced collides, whatever its record's labels say.
6. Both units of a collision count as hostile.
7. A class without Hew has no ceiling, and fails if one of its options adds dice.
8. `TechniquePickerSize` counts per pool; exclusions come with M2-04.
9. `FlagNotCondition` covers the three conditions defined in code, with rows in code and five new kinds.
10. The table covers M1's conditions, 11 rows and 3 in code, not the catalogue's 32.
11. `FlagNotCondition` reads kinds; the loader holds the other criteria. An undeclared state is not seen.
12. An absent file fails each check that needs it, where a record needs the file, not the load.
13. Patch Up is known by its feature id.
14. The approved defensive list is not built.
15. The at-will rule is for classes.
16. A pool is spent by a feature, not by an ability.
17. A class ability's area is capped at the level it arrives.
18. The universal actions are a closed list in code.
19. Who owns `techniquePush` is guarded here, not in M1-20d; that a Technique's push has it is not. [Guarded since
    M1-20d]
20. A line may not name `verb.empower`.
21. The names of three checks and of two prefixes are the lead's.
22. The loader tests that M1-20a-1 deferred are here.

Rulings made while building, by the lead under the owner's standing delegation:
1. The overflow of `AreaCapByLevel` is older than this PR and is fixed here, since "a check never throws" is this PR's rule.
2. An ability that costs more than its pool ever holds fails. The rule is `ClassPools`', for every linked ability of a pool's
   features and options, and not the rest tool's alone.
3. `HewCeiling` fails what it cannot measure: several targets, and Hew with an area or a collision. The weapon's own damage in
   a linked `weaponAttack` is a stated limit, carried to M2-04. The Empower lines are read when Hew names `verb.empower` too.
4. Hew is known by what names it in the records, not by list order, and every other option that adds dice is a measured use.
   Only its id, `option.vanguard.hew`, names it: `hewUseCap` does not say which option it caps.
5. An at-will that spends a pool does not count. This is a condition of the check, not a refusal at load.
6. A stance, a feature or an option that names added dice or a push with nothing measurable fails, but for Hew's dice and a
   push that a verb makes.

One part of a ruling was not built, because the rules say otherwise: two pushes of one ability were to count as two
collisions. All forced movement of one hit is one move and collides once (CO 10.1; W 7.2 rule 4), and `ForcedMovement` does
so, so they count as one (`VanguardCheckTests.Two_pushes_of_one_use_are_one_collision`).

Two facts of the build:
- A `control.*` kind in a feature, a stance or an Empower line now loads beside a `flag` block, and
  `content.VG132.FlagNotCondition` then fails it. Before, the loader refused it as unknown. No shipped content uses one.
- Composure is narrower than its row in code, `control.turnPartImmune`, says in one line: after a condition that takes part
  of the turn ends, the next one does not land, but on a party unit without Unyielding only the next hostile one is
  stopped. The comment on `ConditionEquivalence.Core` says so. A flag with that kind fails either way.

Closed by the fix wave after the final review:
- `content.ABL145.AreaCapByLevel` no longer throws on an area too large to count in an `int`; it fails it. Play still counts
  areas as before (`AbilityChecksTests.An_area_of_any_size_fails_and_does_not_throw`).
- `HewCeiling` knows Hew by its id, not by its place in the list, so a larger dice option listed first is measured
  (`VanguardCheckTests.Another_option_that_adds_dice_is_no_ceiling`; VG-F1). A class that adds dice without Hew fails.
- `HewCeiling` fails an ability that names more than one target, and Hew itself with an area, several targets or a collision
  (`An_option_that_reaches_several_units_fails`, `Hew_itself_adds_its_dice_to_one_unit_and_no_more`; T4-I1).
- `HewCeiling` fails an option, a feature or a stance that names `damage.extraDice` or `forcedMovement.push` with nothing to
  measure (`A_kind_with_no_number_behind_it_fails`; VG-F2).
- `content.ABL145.ClassPools` fails a linked ability that costs more than its pool holds, the rest tool's included
  (`ClassCheckTests.A_linked_ability_costs_at_most_what_its_pool_holds`; T2-M5, CC-2).
- `content.ABL145.ClassAtWills` does not count an at-will that spends a pool
  (`An_at_will_that_spends_a_pool_does_not_count`; CC-1).
- A feature or a stance that names `verb.empower` needs the Empower lines, and has them measured, as an option does
  (`A_feature_or_a_stance_that_applies_a_line_needs_one`; T3-M1).
- Tests now hold what was untested: a line's second rank and a line with two faults (T3-M2, T3-M3, T6-M2), the order of
  `UniversalActions` (T3-M6), the lines when Hew names `verb.empower` (T4-M2), one picker failure a pool (T5-M1), a stance
  without a flag (T6-M1), the table's row before a row in code (T6-M8), the first marked part (T7-M4), an empty list of
  lines (T8-M4), and the final review's TESTS-1 to TESTS-3.
- Wording: T4-M3, T6-M5, T6-M7, T7-M2, T7-M7, T8-M1, T8-M2, T8-M3, T8-M5 and DOC-1 to DOC-3.

Still open, each with its carry or its reason:
- What a condition deals later, and the weapon's own damage in a linked `weaponAttack`, are not measured: M2-04.
- A Technique's push without the `techniquePush` mark passes: M1-20d decided: it fails.
- A table row of a condition record may name a `control.*` kind (T6-M6). That is meant: VG 9.2 asks one row of each catalogued
  condition, and a later one may do what Steeled does
  (`VanguardCheckTests.A_row_of_the_table_may_name_a_control_kind_and_is_named_first`).

Behaviour changes:
- None in play, and no new refusal at load. A test run fails where a check above says so.
- The loader accepts five more effect kinds: `control.hardDowngrade`, `control.hardImmune`, `control.lockoutImmune`,
  `control.turnPartImmune` and `control.turnPartLimit`. In a class record they load only beside a flag, where
  `FlagNotCondition` then fails them.

Test numbers that moved:
- `AbilityChecksTests` (the files that `AreaCapByLevel` reads), `ClassCheckTests` (the rest tool's texts and keys),
  `ClassFlagTests.The_table_and_the_rows_in_code_use_every_condition_kind` (renamed; it counts the rows in code).
- New file: `VanguardCheckTests`.

Versions and evidence: rules 37, save 25, `GenVersion` 1; the manifest hash moved with each new row of `checks.json`, and
neither of the other two did; the name list did not move (2,897 entries, 344 retired). Core.Tests 9,111 → 9,296 (by task:
9,131, 9,141, 9,157, 9,193, 9,201, 9,218, 9,228, 9,228; the fix wave: 9,296). Of these, `VanguardCheckTests` has 107,
`ClassCheckTests` 101 and `AbilityChecksTests` 38. The fix wave moved no hash. Analyzers.Tests 308.

Implements, so far:

| Id | Built in M1-20a-2 | Left |
|---|---|---|
| VG 6.4 rule 8, 13.2 | `HewCeiling`, `TechniquePickerSize` | the other levels, the die step, `offerExcludes`, an area or several targets, a weapon attack's own damage, what a condition deals later, the rank validators and `CampOptionBound`: M2-04; the talent and subclass records and `TurnAllowanceNoDamage`: M1-21a (built); the contact term: M2-13 |
| VG 9.2 | `FlagNotCondition`, for M1's conditions | a row with each later condition: M2-02 on |
| VG 3.3 D1 | the mark's owner is checked | its readers: M1-20d (built), M1-21 (built) |
| DH 21.2 | `MissingRestDefensiveTool`, whole but for the approved list | `restDefensiveKinds`: M2-06 |
| CL 12.2 | the linked abilities and the Empower lines; every grant is linked | the later requirement fields, in their steps |
| AB 14.5 | the class's at-wills, pools and area levels | the monsters': M1-22 |

Carries, each also in its step:
- To M1-20b (built): both grants need their link at level 1; `ClassPools` needs no edit; eighteen tests that repeat the
  grants row, Onslaught's feature or an ability's index are edited (the step lists them). [the step's list went when
  M1-20b was built: the test classes are in the M1-20b notes, "Test numbers that moved", and the eighteen names in the
  step's text at commit b85038c]
- To M1-20d (built): an ability with `techniquePush` is an option record's and no item grants it, so its reader needs no
  guard against a gear charge; but a Technique's push that lacks the mark is not reported, and that step reads the mark;
  `HewCeiling` does not read a gear charge's damage [not built: carried on to M2-03, with a box]; eleven tests are
  edited (the step lists them) [the step's list went when M1-20d was built: M1-20d's plan, Task 3].
- To M1-20e (built; no M1 line enables one): a line that enables a collision is measured.
- To M1-21 (built in M1-21a): the talent and subclass records that `HewCeiling` must then read, the subclass records that
  `TechniquePickerSize` must (a talent can add no option before M2-04, which then reads them), and `TurnAllowanceNoDamage`,
  with a Done-when box.
- To M1-22: the at-will rule and the area levels for monsters, with a Done-when box; every `act.` record
  must be in `UniversalActions`, so a monster's own ability takes another prefix.
- To M2-02 and every step that adds a condition: its row, in the table or in code.
- To M2-04: `HewCeiling` by level, over an area or several targets, with the weapon's own damage in a linked `weaponAttack`
  (T4-M3) and with what a condition deals later (DOC-1), neither of which it measures; `TechniquePickerSize` over the sets
  that exclusions allow.
- To M2-24: the simulator's report of the observed collision rate.

Deferred, no step named: the task-review minors below that name no step, and five notes of the re-review of the fix
commit. None changes what ships:
- No fixture has two features that apply the Empower lines at different levels, so "the lower level wins" is unpinned.
- No fixture gives Hew a second rank that names `collision.enable` or `forcedMovement.push`, so "every rank of Hew is
  read" is unpinned.
- A class that lists no `option.vanguard.hew` and names no `damage.extraDice` has no ceiling: dice dealt without that
  label are not seen (the step that adds a second class with its own damage option takes this).
- An over-costly ability that two classes link is reported once for each class, with the same text.
- Two forbidden kinds in one list of a line are unpinned (the check reads on after the first).

Deferred minors of the task reviews, by task. None changes what ships:
- Task 1: `The_lowest_level_of_two_classes_counts` asserts only the number of failures (T1-M1).
- Task 1: `A_class_without_grants_fails_both_halves` asserts only that there are two failures (T1-M2).
- Task 1: the area test names an ability by its index in the file (T1-M3).
- Task 1: two features at the same lowest level that spend one pool are untested (T1-M4).
- Task 1: the area failure's text writes its numbers in the current culture (T1-M5).
- Task 2: `Another_class_may_not_link_Patch_Up_itself` asserts only the file and the field (T2-M1).
- Task 2: fixtures name abilities by their index in the file (T2-M2).
- Task 2: the test helper lets every check's fixture edit `strings/en.json` undeclared (T2-M3).
- Task 2: no test has a rest tool that breaks several rules at once (T2-M4).
- Task 3: `ClassGatedContent` would gate a universal action's id if a feature linked one (T3-M4).
- Task 3: the `UnlinkedClassGrant` fixtures bypass the guard on undeclared files (T3-M5).
- Task 3: an option's ability granted at the option's later level is untested through that check (T3-M7).
- Task 4: some `HewCeiling` tests assert only the number of failures (T4-M4).
- Task 4: a Hew with negative damage fails every use, and an option that two classes share is reported twice (T4-M5).
- Task 4: the lines are read from the feature's level even if only a later rank names `verb.empower` (T4-M6).
- Task 5: the failing rows assert neither the check's id nor the closing spec section (T5-M2).
- Task 5: `Distinct` cannot matter on content that loads (T5-M3).
- Task 5: the known options are counted twice for each feature (T5-M5).
- Task 6: `A_condition_that_does_what_a_flag_does_fails` asserts only the file and the field (T6-M3).
- Task 6: no failing row asserts the closing spec section or the check's id (T6-M4).
- Task 7: `TechniquePush` counts an option record that no feature lists (T7-M1).
- Task 7: it counts an option of any pool, not of `pool.techniques` alone (T7-M3).
- Task 7: the fixtures name an ability and a property by their index in the file (T7-M5).
- Task 7: the failing rows assert neither the check's id nor the closing spec section (T7-M6).

Final review: four areas over the whole branch (the class checks; the Vanguard checks; the tests; the docs and carries).
No Critical finding. One Important finding: `HewCeiling` took the first option that names `damage.extraDice` as the
ceiling, so a larger dice option listed before Hew would have set its own limit and passed. One fix commit answered it
and the smaller findings and the items the lead had already ruled into the fix wave: Hew is known by its id; a use that
reaches several units, Hew with an area or a collision, and a record that names dice or a push with nothing to measure
all fail; the area check no longer overflows; a cost must fit its pool, for every class pool; an at-will that spends a
pool is not counted; 68 more tests (Core.Tests 9,296). A scoped re-review of that commit in three parts found every
finding answered, judged the fixer's two departures from the lead's rulings right by the specs (one collision a hit;
Hew by id), and raised five small notes, listed under "Deferred, no step named"; two wording points are fixed.

Refs #23. The issue stays open until M1-20f. Next step after merge: M1-20b (Patch Up and Onslaught).

### M1-20b notes for owners

M1-20b ([plan](../superpowers/plans/2026-12-24-m1-20b-patch-up-and-onslaught.md)). PR: [#144](https://github.com/LucasBBacon/DungeonTTRPG/pull/144). It is the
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
   [M1-21b: with that talent it may, if it would end a condition or stand the hero]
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
  Exploit) meet a second action in play for the first time. They were built and tested for it in M1-16b, the off-hand attack
  and Nick in M1-16c-2. A crossbow shoots again in Onslaught's action; no M1 hero can be refused a shot for loading.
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

Rulings made while building, decided by the lead under the owner's standing delegation:
- The heal source stays the general `HealSource.Ability` (point 8 above), though earlier carries asked for a member of
  Patch Up's own.
- An `onslaught` record whose cost is not `none` does not load (taken from the plan critique).
- Two gaps the final review found are carried to M2-04 as content checks instead of being closed here, since no shipped
  record meets them: a heal with no pool and no cost, and the effect kind `action.extra` with no tie to the hook.
- The issue's Done-when box is ticked when the pull request opens with its evidence, as the saved step workflow says.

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

Mutation checks: the code was broken on purpose, one change at a time, to see that a test notices. Every named test failed as
the plan says. Where the counts differ from the plan, or a case stayed unproven:
- `FullHealth` put before every other reason fails 4 tests, not 3 (3 when it is put after `NotYourTurn`).
- The Medicine bonus counted fails 11 tests in the ability's heal alone, and 17 where the potion shares it; the plan said 16.
- "A rest refills camp pools" fails 10, as planned, when every refill does it, and from 1 to 11 in other readings of the
  same words. The named test fails in all of them.
- Two cases failed under no mutation of the tasks, and each fails under one of the final review's fix wave.
  `ExtraActionsBudgetTests.A_save_missing_extraActions_is_a_format_error` fails when the load names the missing field
  wrongly; its first half is held twice (`JsonRequired` and the load's own check), so no single change fails that half.
  `VanguardKitTests.Onslaught_and_Patch_Up_share_a_turn`, Onslaught first, fails when the camp flag bars every pool.
- Every test the fix wave added failed under a change made for it.

Versions and evidence: rules 38, save 26, `GenVersion` 1; the manifest hash moved with `abilities.json` and `classes.json`,
and neither of the other two did; the name list did not move (2,897 entries, 344 retired). Core.Tests 9,296 → 9,378 (by task: 9,306,
9,330, 9,351, 9,353, 9,362, 9,362; the final review's fixes: 9,378); Analyzers.Tests 308.

Implements, so far:

| Id | Built in M1-20b | Left |
|---|---|---|
| VG 7.2 | Patch Up in play | its pool of 2: M2-04; Grim Resolve: M1-21b (built); Stubborn Breath: M2-04 |
| VG 7.3 | Onslaught in play: the base option | its pool of 2, the Arts and `CampOptionBound`: M2-04; the refill: M2-20 |
| AB 6.4 | an extra action is a camp spend by its record | scroll reads and wand charges: M2-03 (with a box); a camp spend as an opener: M2-03, M2-04 |
| DH 12.1 | an ability's `heal`, for its user | heals of an ally: M2-05 to M2-08 |
| VG 11 | Patch Up 1, Onslaught 1 | Bar the Way: M1-20c (built); Press, Hew: M1-20d (built); Empower: M1-20e (built); Momentum: M1-20f (built) |

Carries, each also in its step:
- To M1-20c (built): a Dash from Onslaught after a Bar the Way stop counts.
- To M1-20d (built) and M1-20e (built): the tests that pin what is granted (the step lists them) [the step's list went
  when M1-20d was built: M1-20d's plan, Task 3].
- To M1-21: Grim Resolve and the refusal at full HP. [built in M1-21b]
- To M1-25: the two buttons and where each reason comes from, the heal line, the Dazed warning, and a public query for the
  action pip.
- To M2-03: scrolls and wands join the camp spend rule, with a Done-when box.
- To M2-04: the pools of 2, with the two texts reworded; an Art is not the `onslaught` hook; the opener's camp spend;
  `timescale:surge` stays excluded. From the final review, with a Done-when box: a check that an ability that heals is paid
  from a pool or an item, and one that ties the effect kind `action.extra` to the `onslaught` hook.
- To M2-20: a camp gives back Onslaught, with a Done-when box.

Deferred, no step named: the minors listed below as still open, and one note of the re-review of the fix commit (a
one-line test summary in `HeroCreationTests` is a few columns over the usual width). None changes what ships.

Deferred minors of the task reviews, by task. None changes what ships.
The final review's fix wave closed most of them. It added tests and corrected documents and comments; no behaviour, version
or content hash moved.

Fixed:
- Task 1: the overlong doc lines of `GameState.CheckOpenerCharge` (T1-M1) and `Turns.MarkOpener` (T1-M2).
- Task 1: `A_save_missing_extraActions_is_a_format_error` has a mutation that fails it, above; the test did not change (T1-M3).
- Task 2: an overlong comment line of `OnslaughtHookTests` (T2-M3).
- Task 3: `CampSpendUsed` comes before `FullHealth`: `PatchUpTests.CampSpendUsed_comes_before_FullHealth`, with a fixture
  heal on a camp pool (T3-M2).
- Task 3: two overlong lines, in `Resolution.cs` and `PropertyDefinition.cs` (T3-M3).
- Task 4: the summary of `HeroCreationTests.A_created_Vanguard_holds_exactly_its_class_grants` names the two new abilities
  (T4-M1), and an overlong summary line of `ClassLinkTests` is wrapped (T4-M2).
- Task 4: the row of Onslaught in `CreatedHeroTests.Every_granted_action_is_usable_or_greyed_by_name` checks the extra action
  (T4-M3).
- Task 5: the Onslaught-first case of `VanguardKitTests.Onslaught_and_Patch_Up_share_a_turn` has a mutation that fails it,
  above; the test did not change (T5-M1).
- Task 5: the seed search of the opener's pin stops at a limit and fails with a message (T5-M2), and so does the one in
  `OnslaughtHookTests`.
- Task 5: `VanguardKitTests.The_kit_replays_from_its_log` checks that the turn after Onslaught has one action (T5-M3).
- Task 5: an overlong comment line of `VanguardKitTests` (T5-M4).
- Final review: an item's Onslaught is a camp spend (`VanguardKitTests.A_gear_granted_onslaught_is_a_camp_spend`); Stand,
  Escape and Retrieve take the second action (`OnslaughtHookTests.Stand_Escape_and_Retrieve_take_the_second_action`); a denied
  action is named before the pool's reasons (`OnslaughtHookTests.A_denied_action_is_named_before_the_pools_reasons`); the
  loader's rules for Onslaught's cost and pool have rows for more wrong values.

Open, carried to M2-04:
- An ability that heals and is paid by nothing loads and heals without limit; only a class's rest tool is checked for a
  pool. No shipped record is one; `PatchUpTests.An_unpaid_heal_loads_and_heals_without_limit` pins it.
- Nothing ties the effect kind `action.extra` to the `onslaught` hook.

Open, with no step:
- Task 2: `OnslaughtHookTests.The_hook_loads_from_JSON` proves only that the hook's name parses (T2-M1).
- Task 2: the loader leaves the kind, the pool count, the damage and the effects of an `onslaught` record open (T2-M2). The
  final review tried such records: they do only what their author wrote.
- Task 3: the heal is paid once for each target, always to the user. That is right only while the loader asks a `heal` for a
  self target and no `resolve`, and only a comment says so (T3-M1).
- Task 3: of the events after the heal, the preview keeps only the ends of cured conditions; another event added there later
  would be dropped unseen (T3-M4).
- Task 4: in `ClassCheckTests` and `VanguardCheckTests`, `Ungranted` is also given to theory rows that do not need it (T4-M4).
- Task 5: the test of Done-when box 4 meets Onslaught with one kind of other camp spend, a bonus action for the user; a camp
  spend that costs the action meets it only as an opener (T5-M5).

Final review: four code areas over the whole branch (Onslaught and the extra action; the heal; state, versions and
content; the tests) and two document areas (truth of each statement against the code; the carries). No Critical and no
Important finding. The code review also answered what the task reviews had left open: a gear-granted Onslaught is still
a camp spend in both orders; a random run of 8,141 commands with a save and load before each never gave a third action
and never lost or doubled the extra one; hostile `onslaught` records that load do only what they say. One fix commit
answered the small findings: 16 more test cases (Core.Tests 9,378), among them the gear-granted Onslaught in box 4's
evidence and the three other readers of the action count; the document corrections (Loading's refusal stays
fixture-only in M1); the two carries to M2-04. No behaviour, version or content hash moved. A scoped re-review in two
parts found every finding answered and raised the one note above.

Refs #23. The issue stays open until M1-20f. Next step after merge: M1-20c (Bar the Way).

### M1-20c notes for owners

M1-20c ([plan](../superpowers/plans/2026-12-25-m1-20c-bar-the-way.md)).
PR: [#145](https://github.com/LucasBBacon/DungeonTTRPG/pull/145). It is the fourth of
seven PRs for M1-20.

**What was built.** Bar the Way acts. When a Vanguard's opportunity attack hits a foe that is leaving its zone, the foe does
not take the step and has no movement left this turn. It keeps its action and its bonus action. Movement it is granted
afterwards counts, as by a Dash; a speed that rises afterwards gives nothing back. A miss does not stop it. **Nothing
changes on screen:** the demo has no foe and no class until M1-25. Rules version 39, save version 27: older saves and
command logs are refused. Done-when boxes 5 and 6 of M1-20 are ticked, box 5
with limits (below).

**Told to the owner, decided by the lead under the standing delegation.** The points below, the plan calls and the carries
are all the lead's decisions. The owner has not ruled on any of them, and each can still be changed.
1. **Only a hit stops.** A greatsword's Graze hurts on a miss and does not stop. The second target of a Cleave is not
   stopped.
2. **The step that was stopped costs nothing,** and the other units it would have provoked keep their reactions. After a
   Dash the foe may try again, and a second Vanguard may stop it again.
3. **A stop also ends what is left of a Lunging grant** taken before it. Free steps stay: Kiter's Step, and Driving's step
   after a push. In M1 only foes are stopped, and no foe has these before M1-22, so none of it is seen in play yet.
4. **Disengage still prevents the attack, and so the stop.** Taken after a stop it gives no movement.
5. **The stance's text is new:** "When your opportunity attack hits, the target stops: it loses the movement it had left this
   turn. Movement granted after that, as by a Dash, still counts; a raised speed gives none back."
6. **With the starting kit the stopped foe does not stay next to the Vanguard.** The kit's first set is warhammer and shield,
   and the warhammer's Push fires on the opportunity attack too. So a hit that stops the foe also shoves it one square, as a
   rule out of the zone, and it is stopped there (`BarTheWayTests.A_mover_the_attack_pushes_is_stopped_where_it_lands`). It
   keeps its action there: a foe that fights at reach 1 must Dash to come back, a ranged one can shoot. A push that is
   blocked, or a set without Push (the greataxe), leaves the foe where it was.
7. **A stop forgives movement already overspent.** If a unit's speed drops below what it has walked, a later Dash first pays
   that debt; after a stop it does not, so the stopped unit can have more movement than one that was not stopped. No M1 play
   reaches it: M1 stops only foes, and lowers a foe's speed only to 0. Decided by the lead under the owner's standing
   delegation: left as the spec's formula (VG 7.4), carried to M2-04, and pinned by
   `StoppedMovementTests.A_debt_held_at_the_stop_is_forgiven_until_M2_04_rules_on_it`. Cost if wrong: one line in the stop's
   baseline or in `Turns.MovementLeft`, the pin, and a rules version.

FYIs for the owner (no answer needed):
- No foe knows of the stop until the enemy AI (M1-23) prices it. No foe plays before that step.
- **What the tick of box 5 does not cover.** The lockout test covers the 32 mixes of M1's conditions with which its foe comes
  to a stop, and all 2,048 mixes that may land on it afterwards. The acts it compares are eight that are no weapon
  attack (standing up also in the first part): the test's foe holds no weapon and cannot attack, so that a stopped foe
  keeps its weapon attack is M1-22's to test. Of the design's table, row 1 is built for a foe that leaves the zone; that
  a Receive hit or a slip past stops, and that Retort Strike never does, waits for M2-04. Drive Through's row waits for
  M1-21, which builds that talent [built in M1-21d]. The rows that need Square Up, the Redoubt, Topple II, Teetering, Earthshaker, Domino,
  Stance Drill, Spurred or a slip past wait for M2-04. Each has a box there.

Plan calls (the plan gives the reasons):
1. `leaveZone` only.
2. Rules 39 and save 27.
3. Three budget fields: the marker, and the granted and used movement at the stop.
4. What a load refuses: baselines out of range or without the marker, a stop outside combat or in an opener's charge.
   More used than granted since the stop loads, and reads as no movement left. A save edited by hand to say that a unit was
   stopped costs that unit movement, but for the corner of point 7: with more used at the stop than its speed and grants, a
   later Dash gives it more than the same counts would without the marker.
5. The stop is written inside the opportunity attack, from its first attack roll. A mover that the attack pushes, as the
   kit's warhammer does, is stopped where it lands, as a rule outside the zone (point 6).
6. A new event, `MovementStopped`.
7. One query, `Threat.WouldStop`, for the engine and later the AI.
8. Free steps are not movement, so a stopped unit still takes them.
9. A Lunging grant taken before the stop ends.
10. The text is reworded; only the display hash moves.
11. The lockout test checks the invariant itself, and the rows that M1 can make today.
12. The client gets no case for the new event before M1-25.

| Id | Built in M1-20c | Left |
|---|---|---|
| VG 7.4, CL-6 | the stop on `leaveZone` | `setHit`, `slipPast`: M2-04; `nonMinion`: M1-22; the marks on screen: M1-25 |
| VG 12.1 | the invariant over the M1 conditions; the rows M1 can make today, row 1 for `leaveZone` | Drive Through's row: M1-21d (built); the rest of row 1 and the other rows: M2-04 |
| VG-16 | the query that names the stop | its price: M1-23 |
| RR 6.3 (M1-20), CL 14 | the speed-raise test; the lockout test for the M1 rows | Challenged, Spurred, slip past: M2-04 |

Carries, each also in its step: M1-20e (Prone by Empower on Topple; built); M1-21 (Drive Through's row, with a box; built);
M1-22 (`nonMinion` holds for the stop; Driving, Kiter's Step and Lunging on a stopped foe, with a box; its weapon attack
in the lockout test, with a box); M1-23 (the price, a push out of the zone included, the reroute and the party
suggestion, with a box); M1-25 (the marks, where a pushed foe is shown, the event's case, a public query, with a box);
M1-38 (the two rates, with a box); M2-04 (the other two triggers, the first foe with the stance, the rest of VG 12.1,
with a box; the debt held at a stop, with a box).

Test numbers that moved: Core.Tests 9,378 to 9,457; Analyzers.Tests 308, unchanged. Renamed:
`CreatedHeroTests.A_hero_with_and_without_its_stance_plays_the_same` (now `…_until_its_opportunity_attack_hits`), and the
two version tests, `PersistenceTests.The_save_version_is_twenty_seven` and
`RunConfigTests.Gen_version_is_one_and_rules_version_is_thirty_nine`.

Deferred minors of the task reviews, by task. None changes what ships. The final review's fix commit answered three more (the
comment on the lockout test's acts, its ally-push test, and the Kiter's Step carry).
- Task 1: the refusal of a stop in an opener's charge is tested through `MarkOpener`, not through a load; a stop outside
  combat with baselines only has no test of its own; two lines of about 150 characters in `GameState.cs`; the first run of
  the new tests failed to compile, and did not fail one by one.
- Task 2: `TurnBudget`'s summary gives only the formula of a unit that is not stopped, in a line of about 150 characters; in
  `Turns.MovementLeft` the widening to `long` comes after the subtraction.
- Task 3: no test fails when the check of who rolled and at whom is dropped from the reading of the first attack roll (today
  the first roll is always the reactor's on the mover); the Parry test does not assert the miss itself; the guard for a mover
  killed by the attack has no mutation of its own (the final review's random run reached it 375 times without a stop); long
  comment lines in `Resolution.cs`; `BarTheWayTests.cs` is about 560 lines.
- Task 4: the pins for Kiter's Step and Driving's step have no mutation behind them; the pin for a grant taken after the stop
  does not assert that the stop is left as it is; `Lunging.Stop` with no grant, and outside combat, has no test of its own;
  one line of about 150 characters in `Events.cs`.
- Task 5: the old wording of the stance's text stays in the merged M1-20a-1 plan, as history.
- Task 6: bare tuples in `Prone_and_stopped_it_can_stand`; no mutation fails the Stand assertion of the 2,048-set test alone;
  the tests are of built behaviour, so mutations are the only proof that they can fail.
- Task 7: short lines left in two paragraphs of these notes; the CL 14 as-built sentence can be read two ways.

Final review: four code areas over the whole branch (the stop in play; saved state; movement after the stop; the tests and
the boxes' evidence) and two docs areas (truth against the code; carries). No Critical finding. One Important finding, in the
docs, found by both docs areas: these notes did not say that the starting kit's warhammer pushes the stopped foe out of the
zone (now point 6, and in the M1-21, M1-23 and M1-25 carries). The code areas found no way for a stopped unit to walk on: a
random run of 50,000 fights with about 60,000 stops, checked against a second count of the movement left, and about 205,000
states saved and loaded again with the same digest. Their minors: the debt forgiven at a stop (point 7; reported by three
areas), the lockout test's list of acts, and its ally-push test, which did not leave the zone and so could not fail. One fix
commit answered all of them without changing behaviour: one new test, two tests corrected, comments and documents. A scoped
re-review found every finding answered and nothing new. One carry was added by the lead after it: M2-02 has a box of its own
for the debt ruling, since Chilled is that step's.

Refs #23. The issue stays open until M1-20f. Next step after merge: M1-20d (Press and Hew).

### M1-20d notes for owners

M1-20d ([plan](../superpowers/plans/2026-12-25-m1-20d-press-and-hew.md)). PR: [#146](https://github.com/LucasBBacon/DungeonTTRPG/pull/146). It is the fifth
of seven PRs for M1-20.

**What was built.** The Vanguard holds Hew and Press. When its attack hits on its own turn in a fight, it is asked
whether to spend one of its two Techniques: Hew deals 1d4 more damage of the weapon's type, Press pushes the target 1
square. The two come back with a short rest. Off its turn, on an opportunity attack or a Receive, it follows a standing
policy, and that policy has a new choice, `ifKills`. **The policy is `never` by default.** Only the command
`SetOnHitPolicyCommand` changes it, and no screen sends that command before M1-25, so a new Vanguard spends no Technique
off its turn. What points 3 and 4 and the notes below say of `always` and `ifKills` holds once the policy is set.
**Nothing changes on screen:** the demo has no class until M1-25. Rules version 40; the save version stays 27, so saves
made since M1-20c still load [since M1-20e they do not: save version 28 refuses them]. No Done-when box is ticked.

**Told to the owner, decided by the lead under the standing delegation.** The points below, the plan calls and the
carries are the lead's decisions, and each can still be changed. Three rest on owner rulings, and there the lead decided
only what those left open. One charge a hit is M1-16b's owner answer 7, which was provisional and to be reread here; the
lead's reread kept it. It is still the owner's answer, and stays the owner's to change.
Paid before the roll is M1-16e's promoted call Q5, which is binding; "never refunded" is the lead's. That `ifKills` asks
whether the charge's own damage "could" make the kill is M1-16e's owner answer 21; how that is measured is the lead's.
The owner has not ruled on the rest.
1. **One charge a hit, of any kind.** A weapon's own charge (Thunderous, say) and a Technique never join the same hit.
2. **The price is paid before the damage is rolled.** If the hit would have killed anyway, the Technique is gone.
3. **A Cleave's second hit asks again, on the hero's own turn.** Two hits in one attack may take both Techniques. A
   Cleave that follows an opportunity attack pays nothing on its second hit, even under `always`. The weapons spec would
   let the policy apply there; M1-23 takes that up.
4. **`ifKills` means "could kill", not "will kill".** It spends a Technique when the hit alone might leave the foe
   standing and the hit with Hew might not. So it can spend one and not kill. It never spends on Press, even where the
   push would collide and kill, nor on a hit that is sure to kill by itself.
5. **Press has the normal size limit:** nothing more than one size larger than the hero. It collides: a foe pushed into
   a wall or another unit takes 2, and so does the unit it hits. On a foe too large, or one immune to the damage, the
   charge is not offered, so no Technique is spent on a foe it cannot touch.
6. **With the starting kit, Press adds to the warhammer's own push:** 2 squares, and that push then collides, which the
   weapon's push alone does not (`PressTests.Press_joins_the_weapons_push_and_lets_it_collide`).
7. **A hero in an older save does not gain the two.** Its abilities are saved with it. A command log made under rules 39
   still loads, since a log carries the save version only. It then plays differently, or stops at the first hit that now
   asks. Comparing rules versions is M1-33's: its replay header carries `rulesVersion`, and a box there refuses a
   mismatch. [Since M1-20e save version 28 refuses both, the older save and the older command log.]

FYIs for the owner (no answer needed):
- Hew and Press are asked one after the other. One panel for both is M1-25's. [Since M1-20e Empower is asked about before
  them, where its line would act.]
- The attack preview shows the attack with every charge declined.
- Foes pay no charges before the enemy AI (M1-23).
- Off its turn, under `always`, a hero takes Hew and never Press while Hew can be paid and the foe is not immune.
  Choosing between them comes with `ask` (M1-25). [Since M1-20e it takes Empower before Hew where Empower's line would act:
  M1-20e call 13.]

Plan calls (the plan gives the reasons):
1. Hew's damage is one more part of the same hit, of the weapon's type.
2. A charge of damage alone is void only against full immunity.
3. The size limit is read off the Technique's mark. A gear charge's push without the mark (Thunderous, Keep Back) has no
   limit. The weapon's own Push verb has the same limit as Press.
4. An `onHit` Technique's push without the mark fails a check.
5. Both are granted in one commit, after both act.
6. One charge a hit, gear or Technique (M1-16b owner answer 7, kept).
7. Paid before the roll (M1-16e Q5, binding), never refunded.
8. `always` takes Hew before Press. [Since M1-20e Empower before both, where its line would act: M1-20e call 13.]
9. `ifKills` compares the least and the most the hit can deal with the foe's HP.
10. `ifKills` never takes a charge that deals nothing.
11. The policy is its own enum; `ask` stays M1-25's.
12. A Cleave's hit has its own step 7, on the own turn, for abilities the hero holds; off-turn it pays nothing (M1-23).
13. No new saved field.
14. What an attack's own record adds to a Cleave: M1-22.
15. The preview shows no charge.
16. The texts keep their figures, and a test ties them to the records.

| Id | Built in M1-20d | Left |
|---|---|---|
| VG 6.4 | rules 1, 2 and 4; rule 5's `never`, `ifKills`, `always`; the 3-square sum with Press | rule 3 (free effects): M1-20f (built: the cash-in), M1-21e (built); `ask`: M1-25; rule 5 on a Cleave's hit off-turn: M1-23; rule 7: no rule in play reads `hewUseCap`; it holds while the cap equals the pool (T3-M4 of M1-20a-1), and its reader comes with Fresh Reserves, M2-04, with a box |
| VG 6.5 | Press, Hew at rank I | Empower: M1-20e (built); rank II: M2-04 |
| VG 3.3 D1 | the mark's first reader, and the converse check | Pivot: M1-21c (built); Drive Through: M1-21d (built) |
| W 7.5 | step 7 and step 8 of a charge; step 7 of a Cleave | the record's own parts on a Cleave: M1-22 |

Carries, each also in its step: M1-20e, built (the tests its grant edits, `ChargeVoid`, the figure in Push's text);
M1-20f, built (Momentum is set before the Cleave); M1-21 (Practised Hand takes the hit's one place, with a box; built); M1-22 (the
record's parts on a Cleave, with a box); M1-23 (foes' `ifKills`, the scorer's answer at a Cleave's hit, the policy on a
Cleave's hit off-turn, a Cleave that asks twice, with two boxes); M1-25 (what the question shows, the policy screen, the
"will spend" line, with a box); M2-03 (a ceiling for a gear charge's damage, with a box); M2-04 (what the mark check
leaves open; the reader of `hewUseCap`, VG 6.4 rule 7, with a box). From the final review: M1-30 and M1-35 (Press is
paid for a push that stops short at once, with a box in M1-30); the Later entry
[Bolstered](m4-breadth.md#bolstered-temporary-hp-dh-14) (`ifKills` must count temporary HP, with a box); M2-23 (an
edited save at a Cleave's question).

Test numbers that moved: Core.Tests 9,457 to 9,562 (9,546 before the final review's fixes); Analyzers.Tests 308,
unchanged. Renamed or replaced:
`ClassLinkTests.A_held_Hew_or_Empower_does_nothing_yet` (now `A_held_Empower_does_nothing_yet`),
`A_held_Press_pushes_already_without_its_size_limit` (gone; `PressTests`),
`A_started_Vanguard_cannot_use_a_Technique_yet` (now `A_started_Vanguard_cannot_use_a_Technique_by_a_command`);
`ClassRecordTests.The_Vanguard_grants_its_two_abilities_every_universal_action_and_the_opportunity_attack` (now
`The_Vanguard_grants_its_four_abilities_every_universal_action_and_the_opportunity_attack`: 16 to 18);
`PropertyRecordTests.A_granted_charge_with_damage_parts_is_refused` (now
`A_granted_charge_may_deal_damage_and_nothing_else`); `CleaveTests.A_Cleave_hit_offers_no_step_7` (now
`A_Cleave_hit_offers_its_own_step_7`); `WeaponFrameTests.A_secondary_on_an_on_hit_frame_is_refused` (now
`A_secondary_on_an_on_hit_frame_must_be_in_the_state`); `OffTurnOnHitStateTests.A_foe_with_always_is_an_invalid_state`
(now `A_foe_with_a_policy_other_than_never_is_an_invalid_state`); and the version test,
`RunConfigTests.Gen_version_is_one_and_rules_version_is_forty`.

Deferred minors, known before the build. The first and the third name no step, on purpose.
- `ifKills` reads bounds, not odds, and on a target weak to the damage some totals between the bounds never occur. It
  may, in rare cases, pay for a charge that no roll makes matter.
- A load does not check that a Cleave's question follows a Cleave: it holds no rules. The answer does, by the turn's
  `verb.cleave` key. A save edited after a real Cleave can still name another foe in reach, or other Exploit dice, as it
  could at a Cleave's reaction question. The final review tried such saves. One whose second target was changed to
  another foe in reach moves the Cleave's hit to that foe. One whose Technique pool was emptied throws when the charge
  is taken; one whose Cleave mark is gone, or whose second target is out of reach, throws at either answer, where a load
  does not refuse the file. No honest play reaches any of them. Carried to M2-23, which decides, without a box.
- No created hero cleaves with Exploit in M1, so that the first hit's Exploit closes after the Cleave's answer is tested
  on a party unit with a monster's profile (`CleaveTests.A_Cleaves_step_7_keeps_the_primarys_Exploit`).
- The mark check does not hold that a feature lists the option, nor that the option spends `pool.techniques` (from
  M1-20a-2): M2-04.

Deferred minors of the task reviews, by task. None changes what ships. All eight task reviews passed without a blocking
finding. The final review's fix commit answered five of these with tests (`ifKills` on a Receive; the random fights
reaching `ifKills` payments; and three pins on a Cleave's question), and the docs ones.
- Task 1: immunity is tested at the question, not on the off-turn path; the loader test does not assert that
  `prop.keep_back` still names its charge; one fully qualified name in `WeaponAttack.cs`.
- Task 2: the push guard looks the units up twice; no test puts a charge of damage and push on a too-large target; the
  off-turn path is tested with a Medium leaver only; one doc line of about 160 characters.
- Task 3: the summary of the created Vanguard's grants test is stale; `Two_Techniques_last_two_hits` makes one hit; one
  doc line of about 133 characters.
- Task 4: `Damage.Bounds` returns (0, 0) for an empty part list without checking the unit, though its comment says it
  refuses an unknown one; that refusal is tested for a typed part only; the crit dice count is written twice in the
  test file.
- Task 5: the row of a target immune to slashing never reaches `CouldKill`; `CouldKill` reads the HP and the hit's own
  bounds again for every candidate; the summary of `OffTurnCharge` is hard to read; no test has `ifKills` take a charge
  that a weapon grants; two long lines in `TechniqueKit.cs`.
- Task 6: no Cleave test takes a charge with a save, or a damage charge on a resisting second target; a doc line of
  about 220 characters; a nested call inside a conditional; `Resolution.cs` is now about 2,500 lines. The plan's
  mutation row "an answered Cleave does not raise its `VerbFired`" fails 8 tests as worded and 11 with the change in
  `CleaveClosed` that the prototype made.
- Task 7: four unused `using` lines; a broken script in the replay test reports badly; its helper lets any move or
  ability use be refused; the preview test's loop over parts has no guard of its own, and four of its five rows have
  no mutation behind them.
- Task 8: two edited lines are wider than their neighbours.
- One Core.Tests run of the plan's prototype aborted with the .NET runtime error 0x80131506 and then passed five times;
  the Windows event log shows the same fault on 24 December, before this step's base. It did not come back in any
  later run of this step (more than thirty whole runs). The cause is unknown.

Final review: six areas, each with a verifier for anything above Minor. Four on the code (charge damage and Press;
the bounds and `ifKills`; the Cleave's question; the tests) found no Critical and no Important finding. Their random
runs: 14,000 fights that paid about 11,000 Hews and 4,500 Presses, with the pool always between 0 and 2, never two
charges on one hit and no Press on a target too large; `ifKills` against an oracle on 10,640 reaction hits with no
mismatch; 12,448 orders of answers at a Cleave's questions, each saved and loaded at every question with the same
result. Two on the documents found one Important finding (the Hew cap of VG 6.4 rule 7 was deferred to M2-04 in a table
only: M2-04 now has the carry and a box) and ten minors. One fix commit answered all of it without changing behaviour:
its only change under `src/` is a comment. It added 16 test cases, each shown to fail under the mutation that had
survived, and three new carries: Press paid when its push stops short at once (M1-30, with a box; no M1 square does
this yet), `ifKills` not knowing temporary HP (the Later entry "Bolstered", with a box), and the edited saves above
(M2-23). A scoped re-review of that commit found every finding answered and two wording minors, fixed here.

Refs #23. The issue stays open until M1-20f. Next step after merge: M1-20e (Empower).

### M1-20e notes for owners

M1-20e ([plan](../superpowers/plans/2026-12-25-m1-20e-empower.md)). PR:
[#147](https://github.com/LucasBBacon/DungeonTTRPG/pull/147). It is the sixth of seven PRs for M1-20.

**What was built.** The Vanguard holds its third Technique, Empower. Its text in the game: "The weapon's verb gains its
Empower line on this hit." When a weapon hit could do more by its verb, the hero is asked whether to pay one Technique for
it. Eight lines act:

| Verb | What Empower adds |
|---|---|
| Push (and the shield bash) | the push is 2 squares |
| Topple | the target's save against Prone has disadvantage |
| Cleave | the second attack may go to a foe next to the hero, not only next to the first target |
| Skewer | the line passes over one ally, who takes nothing |
| Receive | the foe that entered is pushed 1 square back out |
| Pry | the hero's other attacks on that foe this turn ignore its shield too |
| Lunge | that foe makes no opportunity attack against the hero this turn |
| Nick | the thrown off-hand attack has no disadvantage beside a foe |

**Nothing changes on screen:** the demo has no class until M1-25. Rules version 41, save version 28: **older saves and
command logs are refused.** No Done-when box is ticked; the composite-lockout box gains a row.

**Told to the owner, decided by the lead under the standing delegation.** The points below, the plan calls and the carries
are the lead's decisions, and each can still be changed. Three rest on older rulings, and there the lead decided only what
those left open: Parry's line waits for the VG-18 ruling, as the design says; one charge a hit, paid before the roll, is
M1-16b's owner answer 7 and M1-16e's promoted call Q5; and that `ifKills` never pays for Empower follows from M1-16e's owner
answer 21, since Empower deals no damage. The owner has not ruled on the rest.
1. **Empower is asked about only when it would change the hit.** A weapon that already gives what the line gives (Heavy
   Push, Wide Cleave, Long Skewer, Paired Throw) is not asked about, nor is a push that would end on the same square. So on
   Push, Topple, Cleave, Skewer and Receive a hero never pays for nothing it could have foreseen. The three lines that last
   for the turn are offered more freely, on purpose (call 12), since the turn may still change: Pry's with no attack left on
   that foe, Lunge's to a hero that stands outside the foe's zone or can no longer move, Nick's with no foe that will stand
   beside the thrower. M1-22 and M1-25 look at them again. A foe that dies to the hit itself still costs the Technique.
2. **With the starting kit:** the warhammer pushes 2 squares, and so does the shield bash; the greataxe's Cleave reaches a
   foe next to the hero when none stands next to the first target.
3. **"Push up to 2 (chosen)" pushes 2, and the Cleave line picks its own target.** The player chooses once the question has
   a screen (M1-25, with a box).
4. **On a Pry weapon (the flail) Empower is greyed in play for now.** It asks for a foe with a shield, or one whose neighbour
   would Interpose, and the game has neither before the monsters (M1-22, with a box).
5. **Off its turn, a hero on `always` takes Empower before Hew and Press** when a line would act; on `ifKills`, never. A
   weapon's own charge (Keep Back) goes before all three, and is then the hit's one charge.
6. **Pry, Lunge and Nick last for the hero's own turn,** so an opener or a reaction is not asked about them.
7. **An attack that has Pry only from Empower judges each foe for itself.** On a spear's line the second foe keeps its
   shield unless the hero pried that foe too. The weapons design says that an attack's Pry goes on to the second foe; its
   7.6 now records the exception.
8. **A hero in an older save cannot be loaded at all this time,** because each unit has a new field. Nothing is migrated
   before M2-23.

FYIs for the owner (no answer needed):
- A weapon's own charge (Thunderous), Empower, Hew and Press are asked about one after the other, in this order; the first
  one taken ends the hit's questions. One panel is M1-25's. [Since M1-21c a Press taken by a hero with Pivot asks once more,
  how it moves the target.]
- The attack preview still shows the attack with every charge declined. It does show what a mark changed: a pried foe's AC,
  a Nick throw's normal roll. The preview of a foe's opportunity attack is refused while the Lunge line holds that foe back.
- A linked class ability that no row grants now fails the build (`content.CL122.UngrantedClassLink`). The roadmap said the
  loader would refuse it; it is a check only, where the forward rule is also the loader's, because a missing grant harms no
  game. An ability that arrives above the last built class level (3) is not asked for, since the loader takes no grant there.

The plan was critiqued before the build (wf_dfdb9b85-eef): 56 findings, none blocking; 50 folded, 6 no change, none refused.
The prototype changed with it.

Plan calls (the plan gives the reasons):
1. Eight lines act; Parry's waits for VG-18 (M2-04).
2. What Empower is comes from the content, by `verb.empower`.
3. A line the weapon already gives does not count as firing.
4. Judged at step 7; a target that falls leaves the price paid.
5. One charge a hit: Empower and Press never join.
6. Push: the larger of the line's and the item's squares, never the sum.
7. The figure is on the record, `pushSquares`.
8. Topple: one source of disadvantage; Sure-Footed cancels it; Unbowed is no bar.
9. Cleave: the first target's ring, then the wielder's.
10. Skewer: the larger allowance, never the sum.
11. Receive: verb-sourced, no size limit, no `VerbFired`.
12. Pry, Lunge and Nick are marks for the wielder's own turn; Pry by the mark is read for each unit.
13. `always` takes Empower before Hew and Press, after a weapon's own charge; `ifKills` never.
14. `EmpowerApplied` reports a line that acted; no rule reads it.
15. An attack that has Pry by the mark raises its own verb's event alone.
16. The converse of the link rule is a check, for links that arrive at a built level.
17. Rules 41 with the grant.
18. Older files are refused; no migration.
19. The preview shows no charge, and reads the marks; a marked attack's shows Pry's line.

| Id | Built in M1-20e | Left |
|---|---|---|
| VG 6.5 | Empower at rank I | rank II: M2-04 |
| VG 6.6 | eight M1 lines | Parry's: M2-04 (VG-18); the choices: M1-25; free lines: M1-20f (built), M1-21e (built); rank II: M2-04 |
| VG 6.4 | rules 1, 2, 5 and 6 with Empower | `ask`: M1-25 |
| VG 12.1 | the Topple row's M1 part, with Prone by Empower on Topple | Topple II's push: M2-04; the other rows stay where M1-20c put them |
| VG 13.1 | `empowerMarks`: Pry, Lunge, Nick | Hook II, Puncture, Parry: M2-04 |
| CL 12.2 | every linked ability of a built level is granted | |

M1-13a's carry (Techniques as sources of the condition records): no rank I Technique applies a condition itself; Empower on
Topple makes the verb's Prone likelier and is what M1 has of it (`EmpowerToppleTests`). The object form's first Technique is
M2-04's, and M1-20f writes that carry. [Written into M2-04 by M1-20f, with a box.]

Carries, each also in its step: M1-20f, built (where Momentum is set, a free Empower, `payable`); M1-21 (Practised Hand's free
line [built in M1-21e], Drive Through on Empower's pushes [built in M1-21d]); M1-22 (a foe with a shield part in play and in a save, with a box); M1-24 (marks
during a boss action); M1-25 (what the question shows, the two choices, how freely the Nick and Lunge lines are offered, the
one panel, the marks on screen, with two boxes); M2-03 (Lunge Guard beside the Lunge line; tests of two guards); M2-04 (rank
II, the M2 verbs' lines, the marks that outlast a turn, with two boxes; tests of two guards); M2-21 (the test of one guard);
M2-23 (marks and frames written into a save by hand).

Test numbers that moved: Core.Tests 9,562 to 9,677 after Task 9; 9,690 after the final review's fixes. Analyzers.Tests 308,
unchanged. Renamed or replaced:
`ClassLinkTests.A_held_Empower_does_nothing_yet` (gone; `EmpowerPushTests`),
`ClassLinkTests.The_class_grants_the_linked_abilities_that_act` (now `The_class_grants_every_linked_ability`);
`ClassRecordTests.The_Vanguard_grants_its_four_abilities_every_universal_action_and_the_opportunity_attack` (now
`The_Vanguard_grants_its_five_abilities_every_universal_action_and_the_opportunity_attack`: 18 to 19);
`TechniqueChoiceTests.Always_takes_Hew_before_Press` (now
`An_opportunity_attack_takes_the_first_charge_its_policy_allows`); and the version test,
`RunConfigTests.Gen_version_is_one_and_rules_version_is_forty_one`.

Deferred minors, known before the build. The first two name no step, on purpose.
- The Cleave and Skewer lines judge the second target at step 7 with the first still standing. Should the first fall, the
  second may be another unit than the one foreseen, or there may be none; the Technique is then spent, as the preview's own
  forecast would be wrong.
- `EmpowerRules.On` runs twice for a taken charge, at the offer and at the landing. It is pure, so both give one answer.
- No M1 save holds a foe's shield, so that one Pry fight is replayed without save cuts (M1-22); the fight in which Pry denies
  an Interpose has them.
- Five guards have no test that fails without them, because M1's content cannot meet them. Each is owed a test by the step
  that first can, and the step says so:
  - `EmpowerRules.Applied`, the run has ended: a run ends only by the hero's death, and nothing in M1 harms the hero inside
    its own hit. Owed by M2-03, whose Reprisal harms an attacker for its hit.
  - `EmpowerRules.Applied`, the user is gone: the same, for a user whose death does not end the run; in M1 only the hero holds
    Empower. Owed by M2-21 (companions).
  - `EmpowerRules.SavesWorse`, a charge that has a save of its own (a `resolve` block) and so holds the target's one save slot
    for the hit (W 7.2), which leaves Topple none: Empower's record has no `resolve`. Owed by M2-04.
  - `EmpowerRules.NickThrowGains`, an off-hand Nick weapon that cannot be thrown: M1's one Nick weapon, the dagger, can be.
    Owed by M2-03, with the first such weapon.
  - `GameState.MarkEmpower`, a mark that is already held is not written twice: the line is not offered while its mark is
    live. Owed by M2-04, with the first mark that outlasts a turn.

Deferred minors of the task reviews, by task. None changes what ships:
- Task 1: three rows of the refused-marks theory expect a substring that other refusals also contain; while the turn is
  vacated a mark of the current turn loads on any unit, where the comment says the last holder (M2-23);
  `CheckEmpowerMarks` tests for a fight inside its unit loop.
- Task 2: `EmpowerLine.RankAt` repeats `OptionDefinition.RankAt`; `forcedMovement.push` is written as a literal a third
  time.
- Task 3: `PrepareSave` and `RollModeOf` take their two flags in opposite orders; `SavesWorse` reads through a double
  negative; the fallback arm of the composite-lockout test has no comment.
- Task 4: the Cleave arm of `WeaponAttack.SecondOf` asks whether the plan is Empowered and the Skewer arm asks the
  line's verb, and only the Cleave arm reads the target and the ability; the judgement from a pushed first target is
  tested for Cleave alone, since no shipped attack record has a push of its own.
- Task 5: the new early return in `StepTenOf` comes before the test that the unit exists.
- Task 6: the insertion loop of `GameState.MarkEmpower` is hard to read (its order is now pinned by a test);
  `NickThrowGains` copies the state before its cheap tests; `MarkEmpower` documents that its unit holds the turn and
  does not assert it.
- Task 9: five of the fuzz's tallies are summed over all scenes, and `spared` counts Cleave and Receive scenes only; the
  Nick preview scene relies on seed 1 hitting; `Play` drops a refused command without a word; the tallies were not
  compared with the prototype's.
- All tasks: several tests hold many scenes in one fact, so a first failure hides the later ones. The texts are the
  plan's.
- From the re-review: two summary lines of `TechniqueChoiceTests` are over 120 characters, and
  `A_weapon_with_a_line_that_acts_is_asked_about_Empower_first` keeps "first" in its name, true of the warhammer it
  uses; the plan's own copies of the notes and of the `Versions.cs` sentence were not all brought up to the merged text,
  and the plan stays as written.

Final review: four code areas over the whole branch (the step-7 lines; the marks and the state; content, loading, the
grant and the versions; the tests, with new mutations) and two document areas (the carries and the roadmap; the notes,
the specs and the content README). No Critical finding. One Important finding, a missing test: nothing pinned the order
of the marks when a new mark sorts before one already held, which play reaches (the second foe marked first, or two mark
weapons in one turn) and which a later slip would turn into a save that does not load. One fix wave, two commits, closed
it and these gaps:
- the preview of an opportunity attack now refuses for a mover that holds the Lunge mark on the holder, as the walk does
  (`AbilityUse.PreviewReaction`; call 19 said the preview reads the marks, and this reader had been missed);
- `content.CL122.UngrantedClassLink` asks no grant of a link above the built levels, which no grants row could give;
- tests for the order of marks, a two-rank line, a weapon that pushes farther than the line, the event before a Skewer's
  second unit, Lunge, Topple and Receive over a fallen target, the Nick mark and a plain off-hand throw, the fuzz's
  bound of 2 squares, a marked attack that is seen to be pried, the off-turn refusals, and a weapon's own charge before
  Empower (13 new cases, 9,690);
- the sentence of rules 41 and every document that said Empower is asked first: a weapon's own charge comes before it,
  and it before Hew and Press;
- the documents: the Nick and Lunge offers that may be paid for nothing have their line in M1-25, the overtaken M1-20d
  lines are bracketed, the guards that no test catches are five and each names the step that owes its test (M2-03,
  M2-04, M2-21), and W 7.2 rule 5 has its note.

Both behaviour changes are decided by the lead under the owner's standing delegation; neither changes the outcome of a
game, so rules stay 41. A scoped re-review of the two commits (code and tests; documents) found every finding answered,
no assertion weakened, and 16 mutations of its own all caught; its four wording minors are in the list above or were
left to the plan as history. Three runs of Core.Tests in its clone showed no flaky test and no runtime abort.

Refs #23. The issue stays open until M1-20f. Next step after merge: M1-20f (Momentum and the close).

### M1-20f notes for owners

M1-20f ([plan](../superpowers/plans/2026-12-26-m1-20f-momentum.md)). PR:
[#148](https://github.com/LucasBBacon/DungeonTTRPG/pull/148). It is the last of seven PRs for M1-20.

**What was built.** Momentum, the Vanguard's one combo. Its text in the game: "On your turn, when you pay a Technique for
Press or Empower, your next hit on that target on your own turn, before the end of your next turn, may take Press or Empower
free." The free take is one more answer to the question that a hit already asks. Momentum ends when it is used, when the
hero's next turn ends, when its target falls, when the hero is incapacitated, or with the fight.

**Nothing changes on screen:** the demo has no class until M1-25. Rules version 42, save version 29: **older saves and
command logs are refused.** Done-when box 3 of M1-20 is ticked, and with it every box of the step.

**Told to the owner, decided by the lead under the standing delegation.** The points below, the plan calls and the carries
are the lead's decisions, and each can still be changed. Three rest on older rulings, and there the lead decided only what those
left open: one charge a hit is M1-16b's owner answer 7; that a charge is paid before the roll is M1-16e's promoted call Q5,
which is binding, while "never given back" is the lead's (M1-20d call 7); and the off-turn policy `ifKills` stays as
M1-16e's owner answer 21 has it. The owner has not ruled on the rest.
1. **The free take is asked about with the paid one,** and also when the hero has no Technique left. Taken, it is the hit's
   one charge: no Hew joins it.
2. **It is offered only where the paid take would do something.** With the longsword, whose Parry line waits for VG-18, only
   Press is ever free.
3. **A target that falls to the paid hit gives no Momentum.** One that the hero held against another foe stays.
   (Read to the letter, the design would end that one too: a new Momentum replaces the old, and then its target is gone.)
4. **Momentum is used when the free take is chosen, before the damage roll.** A target that then falls gives nothing back.
5. **Paying for the opening strike of a fight gives Momentum to the end of the hero's second turn,** since that strike is
   part of the first.
6. **A Cleave's hit counts like any other.** If the hero pays on both hits, the Momentum is against the second foe.
7. **Momentum against an ally is possible,** because the attack action may strike an ally. It is also the only Momentum that a
   won fight finds still held. A fight won on the hero's own turn ends that turn first, so a Momentum with one turn end left
   is reported as expired, not as ended by the fight.
8. **A hit off the hero's turn neither gives nor uses it.** The standing policy pays Techniques as before and never takes one
   free. On any unit's turn, its target's death or the hero's incapacitation still ends it.

FYIs for the owner (no answer needed):
- The client's decision panel would call the paid and the free take both "Take". The demo cannot reach the question; M1-25
  has a box for it.
- No foe on floor 1 can incapacitate the hero, so that end of Momentum is tested on floor 3.
- The attack preview still shows the attack with every charge declined; Momentum changes nothing in it.

The plan was critiqued before the build (wf_ca27a7bd-815): 28 findings, none blocking; 26 folded, 2 no change, none refused.
The prototype changed with it.

Plan calls (the plan gives the reasons):
1. The expiry is a count of the holder's own turn ends left.
2. An opener's strike is part of the round-1 turn.
3. What Momentum is about, and who has it, comes from the content.
4. A target that falls gives none; an older one stays
   (`MomentumSetTests.A_target_that_falls_gives_none_and_leaves_what_was_held`; on a Cleave's hit,
   `MomentumSetTests.A_Cleaves_paid_hit_that_kills_gives_none_and_leaves_what_was_held`).
5. The cash-in is a third option of the same question, and the hit's one charge.
6. Momentum is used at the take; nothing is given back.
7. A new Momentum replaces the old one with one event.
8. A Cleave's hit sets it and cashes it in; a Skewer's second unit, a collision and a miss do neither.
9. A hit off the hero's turn neither sets nor spends it; its target's death or the hero's incapacitation still ends it then.
10. An ally may be its target.
11. The preview does not change.
12. The client does not change.
13. Three events, which no rule reads.
14. A load refuses what the state alone can show to be wrong.
15. Rules 42 with the first Momentum that play sets; save 29 with the field; no migration.
16. What ends a Momentum is built before what sets it, so no commit lets a game reach a state its own save refuses.

| Id | Built in M1-20f | Left |
|---|---|---|
| VG 6.7 | every clause that M1 has content for | a Practised Hand Empower: M1-21e (built); Downed: M2-02; Ram, the signature option, Puncture, Sure Form, Retort Strike: M2-04; a target that flees: M2-10; the scorer's term: M1-23; the glint and the badge: M1-25 |
| VG 6.4 | rule 3, for the cash-in | Practised Hand: M1-21e (built); the other free effects and the Square Up II pairing: M2-04 |
| VG 6.6 | `payable` is read | the first line that is not payable: M2-04 |
| VG 13.1 | `momentum` | |
| VG-23 | a collision is not a hit | |

What the whole of M1-20 built of its Implements list, and what is left:

| Id | Built | Left for a later step |
|---|---|---|
| VG 6.4 | rules 1 to 6 for the level-1 options; `hewUseCap` and the tuning; `HewCeiling`, `TechniquePickerSize` | `ask`: M1-25; the policy on a Cleave's hit off-turn: M1-23; Practised Hand: M1-21e (built); the reader of `hewUseCap`, the rank validators, the other free effects, the Square Up II pairing: M2-04 |
| VG 6.5 | Press, Hew and Empower at rank I | rank II, Ram and the other options: M2-04 |
| VG 6.6 | the nine M1 lines, eight of them in play | Parry's: M2-04 (VG-18); the player's choices: M1-25; rank II and the M2 verbs: M2-04 |
| VG 6.7 | Momentum | as in the table above |
| VG 7.2 | Patch Up | Grim Resolve: M1-21b (built); the pool of 2, Stubborn Breath: M2-04 |
| VG 7.3 | Onslaught | the pool of 2, the Arts, `CampOptionBound`: M2-04; the refill: M2-20 |
| VG 7.4, CL-6 | Bar the Way on an opportunity attack | its price for the AI (VG-16): M1-23; its marker on screen: M1-25; its rates: M1-38; `nonMinion`: M1-22; `setHit` and `slipPast`: M2-04 |
| VG 9.2 | the flag block, the equivalence table, `FlagNotCondition` | a row for each new condition: M2-02 and later |
| VG 11 | the level-1 rules and records | levels 2 and 3: M1-21 (built); the scorer: M1-23; the glints: M1-25; the reports: M1-38 |
| VG 12.1 | the rows that M1's level-1 records can make | Drive Through's: M1-21d (built); the M2 rows: M2-04 |
| VG-2, VG-6 | one free effect a hit; Momentum in M1; Hew at 1d4 | the Square Up II pairing: M2-04 |
| VG-7 | | the cost `onEvent`: M2-04 |
| VG-16 | `Threat.WouldStop`, which the scorer will read | the price itself: M1-23, with a box |
| VG-23 | a collision is not a hit | |

Carries, each also in its step: M1-21 (Practised Hand beside a cash-in, with a box; built); M1-23 (the Momentum term, with a box);
M1-25 (the label of a free take, the glint and the badge, the three events, with a box); M1-38 (cash-ins in the signature
share, the share cashed in, with a box); M2-02 (Downed, with a box); M2-04 (the M2 clauses of Momentum, with a box; from
M1-13a, a Technique that applies a condition itself, with a box); M2-10 (a foe that flees, with a box); M2-21 (a companion
has none, with a box); M2-23 (a Momentum written into a save by hand).

Test numbers that moved: Core.Tests 9,690 to 9,780 after Task 7; 9,787 after the final review's fixes. Analyzers.Tests 308,
unchanged. The seven new cases: `MomentumSetTests.A_Cleaves_paid_hit_that_kills_gives_none_and_leaves_what_was_held`;
`MomentumEndTests.It_expires_before_the_turn_end_step`, `.A_stunned_holder_loses_it_after_the_conditions_it_sheds` (two) and
`.The_fights_end_ends_every_holders`; `AskMeTests.A_reaction_question_with_a_free_take_is_refused` (two). Renamed:
`PersistenceTests.The_save_version_is_twenty_eight` (now `The_save_version_is_twenty_nine`) and
`RunConfigTests.Gen_version_is_one_and_rules_version_is_forty_one` (now `..._forty_two`). One existing test failed for a
reason of play and was changed: `EmpowerReplayTests.No_order_of_answers_breaks_the_rules_of_a_line` counts a free take as the
hit's charge. Its `Play` answers by place, so with an empty pool its take is the free one; its two replay tests still pass, and
`A_fight_with_a_line_replays_and_survives_a_save_at_every_command` now also cuts a save at a free take, with the Lunge and
Nick lines. `TechniqueKit.Landed` looks the paid take up, so it never takes free. `OnHitFrameTests`' row "three options" is
now refused for another reason (no Momentum on the unit hit), and three rows join it. The tests of five classes that pin the
last keys of a saved unit gain `momentum` (`EmpowerMarkStateTests`, `ItemPersistenceTests`, `OffTurnOnHitStateTests`,
`RoundMarkStateTests`, `UnitClassStateTests`).

Deferred minors, known before the build. They name no step, on purpose.
- `MomentumRules.Frees` runs at the offer and again at the answer. It is pure, so both agree; the second is for a file
  written by hand.
- `RulesContext.HasFeatureKind` walks a class's features at each weapon hit. A class has a handful.

Deferred minors of the task reviews, by task. None changes what ships:
- Task 1: no test pins the faction condition of `CheckMomentum`, which the class check already covers; a holder outside
  the turn order may hold 1 turn end, and a target need only be in the state, not in the fight (M2-23).
- Task 2: the fight's end builds its `MomentumEnded` itself, not through `MomentumRules.Ended`; `OwnerIncapacitated` is
  raised only by an application that newly incapacitates, the one way M1 has (M2-02); `With` finds the unit by comparing
  whole records.
- Task 3: the summary of `MomentumGained` describes the first hit only; `_momentumOptions` sits under the comment of
  `_empowers`; `Set` does not refuse the holder as its own target, which no play reaches and a load refuses; `Set` reads
  which ability the charge is, not what paid for it (M1-21e, with Practised Hand). [It reads both since M1-21e.]
- Task 4: the load check writes the free option as the literal 2; the `free` flag is threaded beside `charge` [gone since M1-21e: `ChargePayer`]; `CashIn`
  trusts its caller to have asked `Frees`.
- Task 5: a dead `else` arm and a foe's hit points repeated as a literal in `MomentumClauseTests`; its seed search fails
  late and without a reason.
- Task 6: the fuzz's bounds depend on the seeded sequence and fail late; `MomentumReplayTests` reaches into other test
  classes.
- Task 7: two uneven wraps in the roadmap files; the note on which `EmpowerReplayTests` fights take free rests on a probe
  that no test pins.
- Throughout: some lines of comment are longer than their neighbours.

Final review: three code areas at the last commit that changes the rules (the life of a Momentum; the free take; the
state, the saves and the versions), one area for the tests of the whole branch with 26 mutations of its own, and two
document areas (the carries and the close of M1-20; the notes and the specs). No Critical finding, and no finding in the
code. Two Important findings, neither a defect in what ships:
- a missing test: call 4 was pinned on the first hit only, so a Cleave's paid hit that kills could have given and lost a
  Momentum, and dropped the one held, with every test passing;
- a sentence of these notes that gave "never given back" to M1-16e's promoted call Q5, where only "paid before the roll"
  is; the rest is the lead's (M1-20d call 7).

One fix wave, two commits, closed both and these gaps, with no change to the rules:
- tests for a Cleave's paid hit that kills, the three orders of events (the count before the turn-end step, the Momentum
  before a Skewer's second unit, the shed conditions before `MomentumEnded`), two refused loads (2 turn ends on the unit
  of a vacated slot; a reaction question with a free take), a second holder at the fight's end, a stunned holder with 1
  turn end left, and a stricter fuzz and preview test (7 new cases, 9,787);
- the documents: the sentence on another unit's turn is exact, the table of the whole of M1-20 has `nonMinion`,
  `CampOptionBound` and the Square Up II pairing, and M2-04's box names a reaction attack on the hero's own turn.

A scoped re-review of the two commits (tests and comments; documents) found every finding answered, no assertion
weakened, the one hunk under `src/` a comment, and 19 mutations of its own caught but one. Four runs of Core.Tests in
its clone showed no flaky test and no runtime abort. Its minors are deferred:
- one mutation fails no test: a Momentum given by a paid first hit and undone when the Cleave asks, while one was
  already held. Play cannot reach it with a pool of 2; `MomentumCashInTests.A_Cleave_that_hits_the_target_may_cash_in`
  builds the state and asserts only the options (M2-04, with the first larger pool);
- the comments of `CombatEnd.EndIfWon` do not name the count at the turn end, which the fight's end shares;
- box 3's limits and the VG 6.7 row name Retort Strike but not a reaction attack on the hero's own turn, which M2-04's
  box carries;
- one uneven wrap in the M1-20f bullet, and two places where the plan's copies differ from the documents (history).

One test run during the build failed 12 cases of `DisengageTests` once, in a scratch clone where a generator rewrote
`content/` while the tests read it. The tests review traced it to that and to nothing in this PR; it did not recur.

The Done-when boxes of M1-20, all ticked: 1 and 2 by M1-20a-2, 3 by M1-20a-2 (`FlagNotCondition`) and this PR (the clauses), 4
by M1-20b, 5 and 6 by M1-20c. Issue #23 can close once this PR is merged and CI is green on `main`. Next step after merge:
M1-21 (experience and levels 2 and 3).

### M1-21a notes for owners

M1-21a ([plan](../superpowers/plans/2026-12-29-m1-21a-the-records.md)). PR: [#149](https://github.com/LucasBBacon/DungeonTTRPG/pull/149). It is the first of six
PRs for M1-21.

**What was built.** The Vanguard's three level-2 talents (Drive Through, Grim Resolve, Pivot) and its level-3 subclass, the
Weaponmaster with Practised Hand, are content records, with their texts in the game's words and the checks that hold them to
the design. **Nothing changes on screen or in play:** no hero can reach level 2 before M1-21f, and no rule acts a talent
before M1-21b. Rules stay 42 and save stays 29, so saves and command logs still load [since M1-21b they do not: save version 30
refuses them]. Done-when boxes 4, 6 and 7 of M1-21 are ticked.

The texts, for a read by the owner:

| Pick | Text |
|---|---|
| Drive Through | "Once per round, when Press or Empower pushes a target you hit, you may also Shove it if your Shove can reach it. If the Shove succeeds, the push goes 1 square farther or, on your own turn, the target falls Prone instead." [longer since M1-21f: "Choose before the Shove's roll"] |
| Grim Resolve | "Patch Up also ends one of Dazed, Frightened or Bleeding on you, and you stand up from Prone at no movement cost." |
| Pivot | "On your own turn, Press may instead pull the target, or shift it 1 square around you. Your weapon then does not also push it." |
| Practised Hand | "Once per round, when you hit with a verb that has an Empower line, you may apply that line as that hit's one option, without spending a Technique." [longer since M1-21f: what it does on a Receive and on an opportunity attack] |

**Told to the owner, decided by the lead under the owner's standing delegation.** The points below, the plan calls and the
carries are the lead's decisions. The owner has not ruled on them, and each can still be changed.
1. **M1-21 is six PRs:** the records (this one), Grim Resolve, Pivot, Drive Through, Practised Hand, and experience with the
   level-ups. The picks can be made in play only with the last.
2. **There is no record of a count per target and round,** which the design lists beside the turn allowances. The two counts
   that exist stay part of the engine, since nothing would read a record of one. What the design needs from it is built:
   Topple's record says that it shares the count, and the engine reads that.
3. **A subclass may add no button at all.** The design forbids one "where a trigger would do", which a check cannot judge.
4. **A kit needs an on-hit verb in each set as soon as its class offers a pick that uses one,** since the kit is given before
   the pick is made. The Vanguard's kit passes: Push on the warhammer, Cleave on the greataxe.
5. **Drive Through and Pivot pass Hew's limit as Press does:** 1.6 a use and 2 to one unit, against 2.7. Like Press, they
   would fail if more than 67.3% of pushes collided (the figure in the data is 40%). What falling Prone is worth is not
   counted (M2-04).
6. **The texts of Pivot and Drive Through say more than the design.** Pivot works on the hero's own turn only, because a
   reaction cannot ask a question before M1-25. A pull or a shift by Pivot also declines the weapon's own Push; without that,
   Pivot would do nothing with the starting warhammer. Drive Through needs a target that the Shove can reach, 1 square away.
   The rules come in M1-21c (Pivot, built) and M1-21d (Drive Through, built).

The three new checks:

| New check | Fails when |
|---|---|
| `content.CL122.SubclassCopiesBaseLean` | a subclass brings a mechanic id that a class offering it has at level 1 |
| `content.CL122.SubclassAddsPool` | a subclass's feature spends a named pool that a class offering it lacks; or links an ability; or, as an option or as an own-turn use that links no ability, is used as nothing of the class that spends the same pool is |
| `content.VG132.TurnAllowanceNoDamage` | a feature of a class or a subclass, or a talent, spends a turn allowance and names a damage kind, or its linked ability has damage parts |

Extended: `content.CL122.ForbiddenClassGrant` and `content.CL122.ClassGatedContent` (the talents and the subclasses),
`content.CL10.ClassNames` (their names), `content.VG132.HewCeiling` (both, and pulls), `content.VG132.TechniquePickerSize`
and `content.VG132.FlagNotCondition` (the subclasses' features), and `V21.KitVerbPerSet` (an on-hit verb in each set).

**The SRD check** that classes concepts 14 asks for was made on 2026-12-29 against the text copy of the SRD 5.2.1 PDF, before
any of these records was committed. The four mechanics, their nearest SRD entries and the pages are in Vanguard design 18.1.
None of the four is an SRD feature, and none of their names, nor Weaponmaster, occurs in the SRD. What they build on (the
Shove, Patch Up, the weapon masteries) is in `CREDITS.md` already, which does not change.

Plan calls (the plan gives the reasons):
1. The versions do not rise.
2. A talent and a subclass name no class: a class's ladder offers them.
3. A talent has the trigger of the feature or option it modifies.
4. What a talent modifies or ends must exist; the class that offers it need not have it.
5. A talent's pool is a turn allowance, and a class does not list the allowances of its picks.
6. The order of `ends` is the order in which they are tried.
7. `sharesToppleCount` is on `verb.topple`; a talent refuses it until Drive Through reads it. [It does since M1-21d.]
8. There is no `perTargetRoundCount` record.
9. A subclass's features are read by the class's own reader, with four differences. A subclass grants no ability yet: the
   checks on what a class links do not see a subclass's options (M2-04, with a box).
10. `level1MechanicIds` is required and snake_case; `shieldwall` waits for its stance.
11. `SubclassAddsPool` fails any linked ability, and an option used as nothing of the class that spends the pool is; since the
    fix wave also an own-turn use that links no ability, by the same rule (ruling 5 below).
12. `TurnAllowanceNoDamage` has an empty allow-list, and fails a kind that starts `damage.` or ends `.damage`.
13. The condition budget is asked of `ends`, in `ForbiddenClassGrant`.
14. `HewCeiling` measures each pick alone, and a pull collides as a push does.
15. A pick counts for the kit's on-hit verb once the class offers it.
16. `ClassNames` reads every class kind that names its records.
17. The rank validators, `CampOptionBound`, checks that each allowance is spent and that a free pick spends one, and a check of
    the menus' size are not built, and no field ships without a reader.
18. The SRD check is recorded in Vanguard design 18.1; nothing new to credit.
19. The texts of Pivot and Drive Through state three limits that the design does not (point 6 above).

Rulings made while building (each in the plan's ledger), decided by the lead under the owner's standing delegation:
1. The limits below, which the task reviews found and no M1 record reaches, are carried to M2-04 and M2-06 and not fixed
   here; `content/README.md` names the talents and the subclass's features among what applies an Empower line. Cost if wrong:
   four sentences.
2. The text of `NoOnHitVerb` carries no spec section, though the plan asks one of every failure text: the other texts of
   `Kits.Problems` beside it (`NoVerb`, `OneDamageType`) carry none. Cost if wrong: one string and three expected texts.
3. The fix wave takes the minors of the final review too, since M2-04 is the next author of these files. Cost if wrong: a
   longer diff.
4. `condition.end` is refused on every record but a talent, the only one with `ends`. The task commits let it load
   elsewhere, where nothing could say which condition ends. Cost if wrong: M2 lifts one refusal.
5. A subclass's feature that spends a pool on the hero's own turn and links no ability is held to the rule of an option in
   `SubclassAddsPool`. A turn allowance is such a pool too. Cost if wrong: M2-04 lifts it with its reason.
6. Practised Hand's text says that the free line is that hit's one option (VG 8.1, 6.4 rule 3), so that no player expects a
   paid Press on the same hit. Cost if wrong: one string.
7. An empty `ends` on a talent without `condition.end` still counts as none, and a test now pins it. Cost if wrong: one
   refusal.

Limits of the checks and of the loader that no M1 record reaches:
- `TurnAllowanceNoDamage` does not see the damage of a linked weapon attack (M2-04).
- `HewCeiling` may report twice an option that a class and its subclass both list (M2-04).
- `sharesToppleCount` on a verb other than Topple loads and does nothing (M2-04).
- `SubclassAddsPool` does not see an own-turn feature with no pool and no ability (M2-04).
- In a class without Hew, `HewCeiling` does not read the picks for `damage.extraDice` (M2-06).

Behaviour changes: none in play. New refusals at load: a ladder option that is no record; a class without
`level1MechanicIds`; a verb with `sharesToppleCount` and no `conditionsUsed`; `condition.end` on any record but a
talent; what `content/README.md` lists for the two new files.

Test numbers that moved: Core.Tests 9,787 → 9,971 (by task: 9,824, 9,852, 9,855, 9,885, 9,918, 9,928, 9,928; the fix
wave: 9,971); Analyzers.Tests 308, unchanged. The fixture kit of the second class has a handaxe and a dagger in set B,
where it had two daggers. Two tests of `KitProblemTests` and one of `V21CheckTests` use a greatclub for a flail, since a
flail's verb is not on a hit.
New files: `TalentRecordTests`, `SubclassRecordTests`, `PickCheckTests`. The name list did not move (2,897 entries, 344
retired).

| Id | Built in M1-21a | Left |
|---|---|---|
| VG 7.6 | the three level-2 records and their texts | the effects: M1-21b (Grim Resolve, built), M1-21c (Pivot, built), M1-21d (Drive Through, built); the menus of level 7 and 10, Low Cut: M2-04 |
| VG 7.9 | two turn allowances; `TurnAllowanceNoDamage` | their use: M1-21d (Drive Through, built), M1-21e (Practised Hand, built); the other allowances and the allow-list: M2-04 |
| VG 8.1, CL 7.3 | the Weaponmaster's record with Practised Hand | the effect: M1-21e (built); verb borrow: M2-04 |
| VG 6.4 rule 6 | `sharesToppleCount` on Topple | on Drive Through: M1-21d (built); the other sources: M2-04 |
| VG 13.1, 13.2 | the records above; `HewCeiling` over the talents and the subclass features, `TechniquePickerSize` and `FlagNotCondition` over the subclass features | the rank validators, `CampOptionBound` and the remaining fields: M2-04 |
| CL 7.3, 12.2 | `SubclassCopiesBaseLean`, `SubclassAddsPool`; `ForbiddenClassGrant` and `ClassGatedContent` over the picks | `LeanSpread`: waits for the `leans` field (M2-04) |
| SK 9.2 (d) | the on-hit half of `KitVerbPerSet` | the focus verb and `fallbackOnly`: M2-09 |

Carries, each also in its step: M1-21b to M1-21f (in M1-21); M1-22 (a monster's own Prone and Topple's count); M1-37
(the cards' texts); M1-25 (Pivot on a reaction attack); M2-04 (the buttons and the allowance damage that the checks then
allow, a pick measured with its option, a subclass's abilities, a talent that adds an option and the first four limits
above, each named in a box; `LeanSpread` and the refused fields, in the step's text alone); M2-06 (`level1MechanicIds`
of the Shade, the Opening terms, the last limit).

Deferred minors of the task reviews, by task. None changes what ships, and those without a step in brackets name none:
- Tasks 1 and 2: none.
- Task 3: `sharesToppleCount` on a verb other than Topple (M2-04, above).
- Task 4: a weapon attack that an allowance's feature links (M2-04, above).
- Task 5: an option reported twice (M2-04, above); the picks of a class without Hew (M2-06, above).
- Tasks 6 and 7: none.

Final review: four areas. Loaders, checks and tests found nothing blocking and nine minors; the tests area, with 50
mutations of its own, left 38 that no test caught, none reachable by M1 content or a player. The documents area upheld one
wrong sentence (that the picker check reads talents) and four minors. One fix wave closed them all, with 43 new test cases,
one new load refusal, a wider `SubclassAddsPool` and one changed text; the scoped re-review found every fix right and two
points of wording, corrected after it.

Next step after merge: M1-21b (the picks and Grim Resolve).

### M1-21b notes for owners

M1-21b ([plan](../superpowers/plans/2026-12-30-m1-21b-grim-resolve.md)). PR: [#150](https://github.com/LucasBBacon/DungeonTTRPG/pull/150). It is the second of six
PRs for M1-21.

**What was built.** A hero carries its talents and its subclass, the engine reads what they give, and the first talent acts:
with Grim Resolve, Patch Up also ends one of Dazed, Frightened or Bleeding on the hero and stands it up from Prone at no
movement cost. **Nothing changes in play yet:** no hero reaches level 2 before M1-21f, so only tests hold a pick. Rules 43,
save 30: older saves and command logs no longer load. No Done-when box of M1-21 is ticked.

**Told to the owner, decided by the lead under the owner's standing delegation.** The points below and the plan calls are the
lead's decisions. The owner has not ruled on them, and each can still be changed.
1. **At full HP, Patch Up is still refused unless Grim Resolve would do something.** Then it costs its use and bonus action as
   always and, in a fight, heals nothing.
2. **The player may choose the condition.** If they do not, it is the first still held of Dazed, Frightened, Bleeding. The
   button for the choice comes with the combat screen (M1-25).
3. **The heal comes first, and a heal of at least 1 HP ends Bleeding by itself.** So a hurt hero who is Bleeding and
   Frightened loses both. One who names Bleeding, which the heal then ends, gets no second condition ended.
4. **The hero stands even while Grappled, and stays Grappled.** Normally a Grappled hero must spend its action to stand; Grim
   Resolve's stand is free of that too. The design says only "at no movement cost", so this is the lead's reading, and the
   owner can change it. Nobody gets a reaction for it.
5. **A Dazed hero can use it only before its action,** since Dazed allows the action or the bonus action. Once it has ended
   Dazed, the action is free again. A Stunned hero cannot use it.

Plan calls, in short (the plan numbers them differently and gives the reasons):
1. Save 30 with the picks; rules 43 with Grim Resolve, though no new run reaches it before M1-21f.
2. A load refuses a talent at level 1 and a subclass below level 3; it does not ask for a pick that is missing.
3. Whether the class offers a pick needs the rules: `Classes.Picks` throws at the first question about it.
4. The talent is found by the feature it modifies and that feature's ability, never by its id.
5. A talent that ends or stands and modifies no heal loads and does nothing.
6. The free stand has no check of its own, and at speed 0 costs no action either (point 4 above).
7. A `Cure` that cannot be honoured is `InvalidOption`, after the button's own reasons, with nothing spent.
8. Out of combat the preview is before the tick's own damage, as a potion's is.
9. Out of combat, a condition that the tick's turn-start step ends refuses a use that names it, and an unnamed use at full HP
   that had only that to end, though the preview says yes. No M1 record reaches either.
10. The preview's `Cures` stays what the heal ends; `Ends` and `Stands` are the talent's.

Behaviour changes: none for a hero without picks. `MomentumReplayTests` and `PatchUpTests` keep every expected value.

Test numbers that moved: Core.Tests 9,971 → 10,055 (by task: 9,986, 10,003, 10,031, 10,048, 10,054, 10,054; the fix wave: 10,055);
Analyzers.Tests 308, unchanged. New files: `ClassPickTests`, `GrimResolveTests`, `GrimResolveReplayTests`. The name list did not move (2,897
entries, 344 retired).

| Id | Built in M1-21b | Left |
|---|---|---|
| VG 7.6 | Grim Resolve | Pivot: M1-21c (built); Drive Through: M1-21d (built); Grim Resolve II: M2-04 |
| VG 7.9 | a turn allowance is held through its pick | its use: M1-21d (Drive Through, built), M1-21e (Practised Hand, built) |
| VG 13.1, CL 7.3, 7.4 | the picks in the state, the save and the digest | the choice of them: M1-21f (built) |

Carries, each also in its step: M1-21c to M1-21f (in M1-21); M1-23 (the suggestion's price); M1-25 (the choice of the
condition); M2-02 (Downed); M2-04 (a talent of another shape, two talents on one heal, the refused name); M2-06 (Clear
Head); M2-23 (a save with a pick the class does not offer).

Final review: three areas (the picks, Grim Resolve in play, the documents), nothing blocking and five minors. With the minors of
the task reviews they were closed in one fix wave: comments, two test names, a seeded test that now also compares what a hero
still holds out of combat, one new case, and document lines. A second review of that wave found one more wrong citation, now
corrected.

Next step after merge: M1-21c (the second question of a hit, and Pivot).

### M1-21c notes for owners

M1-21c ([plan](../superpowers/plans/2026-12-30-m1-21c-pivot.md)). PR: [#151](https://github.com/LucasBBacon/DungeonTTRPG/pull/151). It is the third of six PRs for M1-21.

**What was built.** The talent Pivot. When a hero with it hits on its own turn and takes Press, the game asks how the target
moves: push it, pull it, or shift it 1 square around the hero to a square the player picks. It works on a Cleave's hit too.
**Nothing changes in play yet:** no hero reaches level 2 before M1-21f, so only tests hold the talent, and a hero without it
plays as before. Rules 44, save 31: older saves and command logs no longer load. No Done-when box of M1-21 is ticked.

**Told to the owner, decided by the lead under the owner's standing delegation.** The points below and the plan calls are the
lead's decisions. The owner has not ruled on them, and each can still be changed.
1. **Press is paid first, and the question comes after.** There is no way back from it: the least it does is the push. It
   comes before the damage, so a hit that then kills has moved nobody, as with Press today.
2. **A pull or a shift takes the weapon's own push off the hit.** With the starting warhammer the push goes 2 squares and the
   shift 1.
3. **Only moves that do something are listed.** A target next to the hero cannot be pulled; one 2 squares away cannot be
   shifted. A pull that another unit blocks is listed, since it deals the collision's 2 damage to both. If only the push is
   left, the hit asks nothing and pushes. The push is always listed, also where it would move nobody: from M1-30, a target
   that a push would stop at once before a trap can still be pulled or shifted.
4. **Press for Momentum asks too,** and gives no new Momentum, as before.
5. **On another unit's turn Press always pushes.** A reaction cannot ask before M1-25. The strike that opens a fight, before
   round 1, counts as the hero's own turn, so it asks.

Plan calls, in short (the plan gives the reasons):
1. The question is a decision of its own kind, `OnHitTalent`, on the frame of the hit, which names the charge taken and what
   paid for it. The answer pays nothing.
2. Save 31 with the frame's two fields; rules 44 with Pivot, though no new run reaches it before M1-21f.
3. The talent is found by the option it modifies and that option's ability, and its record says which moves it offers.
4. Option 0 pushes, 1 pulls, and 2 to 9 shift to the 8 squares around the hero, row by row.
5. The chosen move replaces the part marked `techniquePush` and keeps the mark, so Press's size limit holds.
6. The offer is planned with the weapon's push already left out.
7. The answer works out the options again, and throws if the saved question lists others.
8. The preview is unchanged: it shows an attack with every charge declined.

Behaviour changes: none for a hero without Pivot. Every older test keeps its expected values, but for the two new fields in a
saved frame, the two version pins, and Pivot's row in `GrimResolveReplayTests`, which says that no other pick acts.

Test numbers that moved: Core.Tests 10,055 → 10,160 (by task: 10,081, 10,085, 10,149, 10,158, 10,158; the fix wave: 10,160); Analyzers.Tests 308,
unchanged. New files: `OnHitTalentFrameTests`, `PivotTests`, `PivotCleaveTests`, `PivotReplayTests`, `PivotKit`. The content did
not change, so the content hashes and the name list did not move.

| Id | Built in M1-21c | Left |
|---|---|---|
| VG 7.6 | Pivot on Press, rank I | a shift of 2 from rank II, and Pivot on Ram: M2-04; Drive Through: M1-21d (built) |
| VG 3.3 D1 | a second reader of `techniquePush` | Drive Through: M1-21d (built) |
| W 7.6 (W-8) | the player's choice of a shift's end | Hook's shift: M2-03 |

Carries, each also in its step: M1-21d and M1-21e (in M1-21); M1-23 (the suggestion's price of each move); M1-25 (the question
on screen, and Pivot off turn); M1-30 (a push that stops short, with Pivot); M1-35 (what the listed squares
tell of a Hidden unit); M1-38 (the bot's answer); M2-03 (Hook's shift);
M2-04 (the ranks, Ram, two talents on one push); M2-23 (a saved question that the hit does not have).

Final review: three areas (the rules in play, the state and the saves, the documents), nothing blocking and three minors: one
comment and two older sentences in the documents. One reviewer played 40,000 random attacks with all 27 weapons against a
separate calculation of the options and their ends, and found no difference; another saved and loaded at 2,555 questions.
They were closed in one fix wave and one documents commit, with all but three minors of the task reviews. Of those, a taken
charge that only a weapon grants is carried to M1-21d. Two stay, since nothing in play reaches them: the stop of a shift whose
chosen square is refused may name another square's obstacle, and `TechniqueMove` accepts a shift without an end. A second
review of the fixes confirmed them.

Next step after merge: M1-21d (Drive Through).

### M1-21d notes for owners

M1-21d ([plan](../superpowers/plans/2026-12-31-m1-21d-drive-through.md)). PR: [#152](https://github.com/LucasBBacon/DungeonTTRPG/pull/152). It is the fourth of six PRs for M1-21.

**What was built.** The talent Drive Through. Once per round, when a hero with it hits on its own turn and pushes the target
with Press, or with Empower on a weapon with Push, the game asks whether the hit also Shoves it: no, for Prone, or for one
square more. The Shove comes after the damage and before the push. On another unit's turn the hit Shoves for the square by
itself, and nobody falls. **Nothing changes in play yet:** no hero reaches level 2 before M1-21f, so only tests hold the
talent, and a hero without it plays as before. Done-when box 8 of M1-21 is ticked (Drive Through's Prone with Bar the Way).

Rules 45; the save format stays at 31, so a save or a command log made under rules 44 still loads [since
M1-21e they do not: save version 32 refuses both]. A save goes on under the
new rules. A log plays the same unless its hero holds Drive Through, which no run's hero does before M1-21f; for such a hero
it plays differently, or stops at the first hit that now asks. Comparing rules versions is M1-33's.

**Told to the owner, decided by the lead under the owner's standing delegation.** The points below and the plan calls are the
lead's decisions. The owner has not ruled on them, and each can still be changed.
1. **The player chooses what the Shove is for before it is rolled,** as with the two Shoves everybody has. The design says "on
   a success, choose". A question after the roll would stop each such hit a third time.
2. **The question comes after Press or Empower is paid for and before the damage,** as Pivot's does. If the damage then drops
   the target, there is no Shove and the once-a-round use is kept; the Technique is spent. A Shove that is lost uses it up.
3. **Only Shoves that can do something are listed.** Prone is left out on a target that is Prone already, that cannot fall, or
   whose one Topple of the round is spent, and on a hit that is about to Topple it, as a mace's does. The square is left out
   where it would change neither how far the target goes nor whether it collides. If neither is left, the hit asks nothing.
4. **The target must be next to the hero,** within the Shove's reach. A pike that hits from 2 squares away pushes without it.
   So Empower on Receive never opens it, though the design counts its push: a Receive always hits at 2 squares or more.
5. **With the starting warhammer the most is 3 squares:** Press 1, the Shove 1, the weapon 1; or Empower 2 and the Shove 1. The
   Shove's square also lets an Empowered push collide, which alone it does not. A weapon with Heavy Push goes 3 already the
   first time in a round that a weapon's push moves that target, so it is then offered Prone alone.
6. **The strike that opens a fight counts as the hero's own turn,** so it may knock its target Prone before round 1. The use is
   then gone for round 1 as well.
7. **Off turn the Shove is automatic** where the policy pays for Press, or for Empower on Push, and the square would do
   something. By default it pays for neither. With Bar the Way the foe is stopped where the longer push leaves it.

Plan calls, in short (the plan gives the reasons):
1. The question is Pivot's decision, `OnHitTalent`, with options 0 none, 1 Prone and 2 one square more; the save keeps its shape.
2. The allowance is spent when the Shove is made, not when it is chosen, and `TurnAllowanceSpent` tells it.
3. Topple's count is spent by a Shove for Prone that is won; one that is lost leaves it.
4. Armour that stops one Prone (Unbowed) does not hide the option: it spends its charge.
5. Low Stance hides the square, since no Shove pushes its wearer.
6. The extra square stands before every part of a verb, so the cut to 3 takes the weapon's push first.
7. The talent is found by the kind `shove.free`. A record with it needs a turn allowance, and only such a record may have
   `sharesToppleCount`.
8. If a hero ever had Pivot and Drive Through on one push, Pivot would ask and Drive Through not (M2-04).
9. The preview is unchanged: it shows an attack with every charge declined.

Behaviour changes: none for a hero without Drive Through. Every older test keeps its expected values, but for the version pin,
Drive Through's row in `GrimResolveReplayTests` (no other pick acts), its row in `PivotTests` (no other talent asks) and the
row in `TalentRecordTests` that refused `sharesToppleCount` on it, which now refuses it on Grim Resolve.

Test numbers that moved: Core.Tests 10,160 → 10,246 (by task: 10,162, 10,166, 10,168, 10,226, 10,236, 10,246, 10,246);
Analyzers.Tests 308, unchanged. New files: `AllowanceTests`, `DriveKit`, `DriveThroughTests`, `DriveThroughCleaveTests`,
`DriveThroughOffTurnTests`, `DriveThroughReplayTests`. The content manifest hash moved with the talent's `sharesToppleCount`;
the other two hashes and the name list did not.

| Id | Built in M1-21d | Left |
|---|---|---|
| VG 7.6 | Drive Through on Press and on Empower's Push line | on Ram: M2-04 |
| VG 7.9 | the first turn allowance that is spent | Practised Hand's: M1-21e (built); the others: M2-04 |
| VG 6.4 rule 6 | `sharesToppleCount` on Drive Through; its part of the 3-square sum | the other sources and parts: M2-04 |
| VG 12.1 | the row "Drive Through Prone + Bar the Way" | the M2 rows: M2-04 |

Carries, each also in its step: M1-21e (`Allowances.Spend`; a free Empower may be asked about too); M1-21f (the card's
text); M1-22 (which monsters can fall); M1-23 (the suggestion's price of each Shove); M1-25 (the question on screen, and a
choice off turn); M1-30 (a push that stops short); M1-35 (what the options tell of a Hidden unit); M1-38 (the bot's answer);
M2-04 (Ram, a longer Shove, two talents on one push, the other readers of the count); M2-23 (a saved question that the hit
does not have).

Final review: three areas (the rules in play, the state and the saves, the documents), nothing blocking and seven minors: three
comments and four places in the documents. One reviewer compared 34,110 random hits (the hero's own, a Cleave's and those of
reactions) with a separate calculation, and played 6,000 whole fights; no rule was broken. 2,500 fights each without the
talent, with Pivot and with Grim Resolve ended as they did before this step. Another saved and loaded every state of a fuzz
(foes without armour), with 673 answered questions, and each went on the same. The minors, and those of the task reviews, were closed in one fix wave
and in the lead's documents commits. The wave also added what no test held: that the Shove's d20 moves the combat stream on.
A second review confirmed the fixes and corrected one sentence of point 5.

Next step after merge: M1-21e (Practised Hand).

### M1-21e notes for owners

M1-21e ([plan](../superpowers/plans/2026-12-31-m1-21e-practised-hand.md)). PR: [#153](https://github.com/LucasBBacon/DungeonTTRPG/pull/153). It is the fifth of six PRs for M1-21.

**What was built.** Practised Hand, the Weaponmaster's feature. Once per round, a hit with a verb that has an Empower line may
take that line without a Technique. On the hero's own turn it is one more answer to the question a hit asks already: no, pay,
take it for Momentum, take it with Practised Hand. On another unit's turn a Receive's hit takes it by itself. **Nothing changes
in play yet:** no hero reaches level 3 before M1-21f, so only tests hold the feature, and a hero without it plays as before.
Done-when boxes 9 and 10 of M1-21 are ticked (the hit's one place; no Momentum, and only the one taken is spent).

Rules 46, save version 32: **older saves and command logs are refused.** A saved question may now list an answer that an older
build does not know, and a saved hit may name a payer that it does not know.

**Told to the owner, decided by the lead under the owner's standing delegation.** The points below and the plan calls are the
lead's decisions. The owner has not ruled on them, and each can still be changed.
1. **The player says which one pays.** Where a hit could take Empower with a Technique, with Momentum or with Practised Hand,
   each is an answer of its own, and only the one taken is spent. With no Technique left the hit still asks.
2. **It is offered only where the line does something,** as a paid Empower is: not for Push where the weapon's own push is all
   the target can move, for example. Declining keeps it for the next hit of the round.
3. **It is used up when it is taken.** If the damage then drops the target, it is gone for the round, as a Technique would be.
4. **On a Receive's hit it is automatic, whatever the policy for Techniques says,** also under "never", and not on a minion. It
   goes before a Technique and before a weapon's own charge, so under "always" the first such hit of a round spends neither; only
   under "only if it kills", when Hew or another charge could make the kill, does that go first.
5. **On an opportunity attack it is never used,** with any weapon. The design names Push, which would undo Bar the Way's stop; the
   other lines follow the same default. So a greataxe's free Cleave line, which the design does not rule out there, is not used
   either.
6. **The strike that opens a fight may take it,** and it is then gone for round 1 as well.
7. **With Drive Through at level 3** one hit may use both: the free Empower on Push, then the Shove. Each has its own use a round.
   The Shove's square may then make the push collide, which the free Empower alone never does.
8. **A Cleave's hit is a hit of its own.** It has no verb, so Practised Hand is never offered there. When the first hit took
   Practised Hand, the Cleave's hit may still pay for Press or Hew, or cash in a Momentum. Box 9 is ticked on that reading:
   nothing joins Practised Hand on the same hit.

Plan calls, in short (the plan gives the reasons):
1. The payer of a charge, `ChargePayer` (Paid, Momentum, PractisedHand), goes through the landing in place of a flag `free`.
2. The question's options are 0 decline, 1 pay, 2 Momentum and 3 Practised Hand, ascending; an answer gives the place in the list.
3. The two policies of VG 7.12 are in code; M1-25 gives them to the player.
4. The feature is found by the kind `cost.free.empower`, and what it spends is the pool that its record names.
5. A load asks that the user of a question with option 3 has a class. The answer throws if the feature is not held, its use is
   spent, or it does not pay for the charge; whether the line would act is not asked again. At a talent's question after it, only
   that the charge is an Empower is checked; that Practised Hand paid is trusted (M2-23).
6. `Queries.PractisedHandReady` says that the feature is held and its use is left, not that a hit could use it.
7. The preview is unchanged: it shows an attack with every charge declined.
8. No Godot file changed: `DecisionPanel` shows option 3 as "Take" until M1-25.

Behaviour changes: none for a hero without the feature. Every older test keeps its expected values, but for the two version pins,
the row with the subclass in `GrimResolveReplayTests`, and the refused lists of options in `OnHitFrameTests`.

Test numbers that moved: Core.Tests 10,246 → 10,338 (by task: 10,247, 10,259, 10,310, 10,332, 10,337, 10,337; the reviews' fixes:
10,338); Analyzers.Tests 308, unchanged. New files: `HandKit`, `PractisedHandTests`, `PractisedHandCleaveTests`,
`PractisedHandOffTurnTests`, `PractisedHandReplayTests`. No content hash moved, and the name list did not.

| Id | Built in M1-21e | Left |
|---|---|---|
| VG 8.1, CL 8.3 | Practised Hand on the lines of M1 | the glint: M1-25; Borrowed Form, Sure Form, Arsenal: M2-04 |
| VG 6.4 rule 3 | one free effect a hit, of two | the other free effects: M2-04 |
| VG 6.7 | it gives no Momentum and leaves one in place | the scorer's term: M1-23 |
| VG 7.9 | the second turn allowance that is spent | the others: M2-04 |
| VG 7.12 | its two defaults | the player's change of them: M1-25 |

Carries, each also in its step: M1-21f (the card; a hero of level 3 in play); M1-23 (the suggestion's value of option 3 and of a
Momentum beside it); M1-25 (the answer's label, the glint, the two policies); M1-38 (the bot's answer, the signature share);
M2-04 (what else spends or names it, and attacks that an effect grants); M2-23 (a saved question that the hit does not have).

Final review: three reviewers (the rules in play, the state and the saves, the documents) found nothing blocking and seven
minors. One played a level-3 Weaponmaster with all 27 weapons, alone, with Drive Through and with Pivot: every charge was paid by
exactly one of Technique, Momentum and Practised Hand, and none of about 28,500 hits of opportunity attacks took it. 4,320 fights
of heroes without the feature ended as they did before this step. Another saved and loaded every state of 6,000 fights, and each
went on the same. The minors, and those of the task reviews, are closed in one fix wave and the lead's documents commit; the
card's text is left to M1-21f. A second review confirmed the fixes.

**One test failed once, and its cause is not known.** While the plan was prototyped, one of the 10,302 tests then written failed
in one full run, and its name was not kept. It has not come back, 25 later runs with the names kept included. Full runs of this
step keep the names since.

Next step after merge: M1-21f (experience and the level-ups).

### M1-21f notes for owners

M1-21f ([plan](../superpowers/plans/2027-01-01-m1-21f-levels.md)). PR: [#154](https://github.com/LucasBBacon/DungeonTTRPG/pull/154). It is the last of six PRs for M1-21, and closes it.

**What was built.** A foe may be worth experience. Its share is held when it dies and paid once: when the fight ends, or out
of combat as soon as no question waits, 50% to 150% of it by the hero's level against the level its room expects. At 270 and
540 experience a hero with a class is asked for its next level's pick, a talent at level 2 and the subclass at level 3, one
question for each level. The level, its 10 HP and the pick come with the answer. The Forecourt Top-up, which brings a hero
to 540 before the boss, is built as a rule.

**What a player sees: nothing yet.** No foe in the content or the demo is worth experience, the demo's hero has no class and the
demo has no foe. M1-22 brings the foes' costs, M1-31 gives the placed foes their shares, M1-35 calls the Top-up, and M1-25 and
M1-37 show it all. Until then the level-ups run in tests, on shipped content. The two card texts below are new.

Done-when boxes 1, 2, 3 and 5 of M1-21 are ticked, 3 and 5 in part: no command sets the Top-up's flag and no map has a Forecourt,
so the live order and the flag's replay are a new box of M1-35. All boxes of M1-21 are now ticked.

Rules 47, save version 33: **older saves and command logs are refused.** A state now holds the experience, the shares not yet
paid, the Top-up's flag and a question about a level.

**Told to the owner, decided by the lead under the owner's standing delegation.** The points below and the plan calls are the
lead's decisions. The owner has not ruled on them, and each can still be changed.
1. **The level-up comes right after the fight has ended,** not inside its end, and the loot summary will come after it. Nothing
   else can be done before the answer, a save and a load apart.
2. **A level comes with its choice.** Until the answer the hero has the HP and the numbers of the level before.
3. **One level counts for a whole fight's experience,** the one the hero has when it is paid, also where the first share would
   have raised it.
4. **A hero that dies with the last foe is paid nothing.**
5. **A short rest stops if a level-up comes up in it,** with no supply spent. No content that ships today can kill a foe in a
   rest; traps (M1-30) and a walking patrol (M1-35) may change that.
6. **The subclass card has one option** in M1 and is asked about all the same.
7. **The level's HP ends Bleeding,** as a heal does, and is not shown as a heal. Spent uses stay spent.
8. **Experience past level 3 is kept** and gives nothing in M1. What a run saved in M1 gets from it in a build with more levels
   is M2-04's to settle.
9. **Two card texts are longer.** Drive Through's says that the player chooses before the Shove's roll. Practised Hand's says
   that a Receive's hit applies the line by itself, and that an opportunity attack cannot use it.

Plan calls, in short (the plan gives the reasons):
1. A share is `Unit.Share`: a nominal value of 0 to 200 and the expected level in tenths, 10 to 120, on a foe alone.
2. A dead foe's share goes to `GameState.Banked` with no event; `ExperienceGained` lists each share as it is paid.
3. A hero without a class is paid and never asked; a state without a hero empties its bank.
4. Only the settle loop out of combat asks about a level.
5. A load refuses a question that is not owed and a level that is owed and not asked about. It does not know the class, so the
   answer checks the number of options. It accepts a hero whose level is above its experience, as tests build them.
6. `HitPoints.RaiseLevel` refuses a unit with a class above level 3.
7. `LevelUps.Card` reads each option from the real answer; the overflow past 540 is shown only after a Top-up.
8. No Godot file changed. `DecisionPanel` shows "Option n" for a level-up, and its labels for the questions of a hit wait for
   M1-25, as no screen can reach either before.

Behaviour changes: none for a fight whose foes have no share. Every older test keeps its expected values, but for the version pins
and the pins of a state's and a unit's last save key.

Test numbers that moved: Core.Tests 10,338 → 10,497 (by task: 10,378, 10,406, 10,429, 10,443, 10,446, 10,481, 10,488, 10,492, 10,492, 10,492;
the reviews' fixes: 10,497);
Analyzers.Tests 308, unchanged. New files: `ExperienceKit`, `ExperienceRulesTests`, `ExperienceStateTests`, `ExperiencePayTests`,
`ForecourtTopUpTests`, `LevelUpDecisionTests`, `LevelUpStateTests`, `LevelUpCardTests`, `LevelUpReplayTests`. The display hash
moved with the two texts; the other two and the name list did not.

| Id | Built in M1-21f | Left |
|---|---|---|
| ENM 16 | the split, the scaling, one payment, levels 2 and 3 | the shares of placed foes and the floor check: M1-31; fleeing, yielding and a cow: M2-10; a Void fall: M2-13; a trimmed floor's values: M2-19; a fight the party leaves: M2-25; levels 4 to 10: M2-04 |
| RS 9.4 | the Top-up, its flag, its place at a fight's end | the trigger, the arena lock, the live order: M1-35; the line: M1-37 |
| AB 6.9, 10.3 | the questions, level by level; the card's numbers | the screen: M1-37; the camp catch-up: M2-20; companions: M2-21; offers: M2-04 |
| CL 7.3, 7.4 | the picks of levels 2 and 3 | levels 4 to 10: M2-04 |
| VG 5.5 | rows 2 and 3 on the real path | rows 4 to 10: M2-04 |
| DH 7.3, 7.4 | the HP of a level, its cure, no heal told of | a Downed unit: M2-02; the `levelUpHp` report column: M1-38 |

What the whole of M1-21 built of its Implements list, and what is left. The boxes: 4, 6 and 7 in M1-21a, 8 in M1-21d, 9 and 10
in M1-21e, 1, 2, 3 and 5 in M1-21f.

| Id | Built | Left for a later step |
|---|---|---|
| ENM 16 | the experience rules, as in the table above | as in the table above; the loot summary's line: M1-33 or M1-37, with a box |
| VG 7.6 | Grim Resolve (M1-21b), Pivot (M1-21c), Drive Through (M1-21d), and their choice at level 2 (M1-21f) | the menus of levels 7 and 10, rank II, Low Cut, Pivot and Drive Through on Ram: M2-04 |
| VG 8.1, CL 7.3 | the Weaponmaster with Practised Hand (M1-21a, M1-21e), and its choice at level 3 (M1-21f) | the glint and the two policies as a setting: M1-25; Borrowed Form, Sure Form, Arsenal, `LeanSpread`: M2-04 |
| CL 7.4 | the talent and the subclass of the ladder | ability rises, offers and later levels: M2-04 |
| AB 6.2 | a level-up refills nothing (`LevelUpDecisionTests.The_hp_rises_by_the_rise_and_nothing_is_refilled`) | |
| AB 6.9, 10.1 | the level-ups as questions, one for each level, out of combat | the screen: M1-37; the camp catch-up: M2-20; companions: M2-21; offers: M2-04 |
| RS 9.4 | the Top-up rule | the trigger, the arena lock, the live order: M1-35, with a box; the line on screen: M1-37 |

Carries, each also in its step: M1-22 (the costs behind a share); M1-23 (a loop that wins a fight may meet a level-up);
M1-25 (the events, a plain card, the client's rules, the text of Practised Hand once its policies can change); M1-31 (the
shares, with a box); M1-33 (the experience line, the summary after the cards; the box stands in M1-37); M1-35 (the
Forecourt, with a box); M1-37 (the cards, the Top-up's line); M1-38 (the bot's answer, the Top-up's rate, the `levelUpHp`
column); M1-39 (the answers in the replays); M2-02 (Downed, with a box); M2-04 (levels past 3); M2-10 (a foe that flees,
yields or is cowed, with a box); M2-13 (a Void fall); M2-19 (the values of a trimmed floor); M2-20 (the camp catch-up);
M2-21 (companions); M2-25 (a fight the party leaves).

Final review: four reviewers (the rules in play, the state and the saves, the documents, the close of M1-21) found nothing
blocking and seven minors. One played 4,000 random runs without a share on the code before and after this step: every event,
every random draw and every number was the same. It then checked 2,000 runs with shares against its own sum: 7,734 dead foes, 633
Top-ups and 1,465 levels, without a difference. Another saved and loaded the game after each of 22,679 commands, and it went on
the same. No play reaches the Top-up at a fight's end yet, so only tests hold its place there. The minors, and those of the task
reviews, are closed in one fix wave and the lead's documents commit.

Next step after merge: M1-22 (monsters and the Kennel roster).

### M1-22a notes for owners

M1-22a ([plan](../superpowers/plans/2027-01-01-m1-22a-monster-records.md)). PR: [#156](https://github.com/LucasBBacon/DungeonTTRPG/pull/156). It is the first of six PRs for M1-22.

**What was built.** The four monsters of the Kennel Wood (the Kennel Mastiff, the Huntsman, the Poacher and the Whelp) are content
records, with their five attacks, their names and the table that their numbers come from. The rules can say what each is at every
level it may have, and what it costs of a room's budget. **Nothing changes on screen or in play:** no foe is made from a record
before M1-22d, and none is placed on a floor before M1-31. No box of M1-22 is ticked.

Rules 48, save version 33. Rules 48 marks that the rules load more content. **Saves and command logs of rules 47 still load,** since
only the save version is compared and it did not move; nothing in them changed.

| Monster | Level | HP | One hit | Guile |
|---|---|---|---|---|
| Kennel Mastiff | 0, **1**, 2 | 10, 14, 17 | claw: d4+2, d4+3, d6+3, and Bleeding 1 | 10 |
| Huntsman | **1**, 2 | 12, 15 | maul: d4+2, d6+2 | 12 |
| Poacher | 0, 1, **2** | 6, 8, 11 | sling or knife: d4+1, d4+2, d4+3 | 13 |
| Whelp | 0, **1**, 2 | 1 | bite: d4 | 10 |

The bold level is the one the record is written for. Bleeding 1 is 1 damage at the start of each of the target's turns, for 3 turns.

**Told to the owner, decided by the lead under the owner's standing delegation.** The points below, the plan calls and the
carries are the lead's decisions. The owner has not ruled on them, and each can still be changed.
1. **The lair costs 13 points where its room is level 1,** not 14 to 16: a level 0 Mastiff and two Whelps. The open decisions record
   left this pick to the owner at M1-22 (section 7 item 5). Nothing dearer is legal there, and the lair gives the same 140
   experience. The other ways are to loosen the 60% guard, or to use only the floor order whose lair is at room level 2. M1-31's box
   says it now.
2. **A line agreed on 2026-12-09 is changed: a monster's die follows its level.** Enemies design 7.3 said that the die stays when a
   monster's level is shifted. With its own d4 a level 2 Mastiff would deal 5.5 a hit, under the allowed floor of 5.61; with that
   level's d6 it deals 6.5. To keep the old line, the Mastiff would stop at level 1, and the lair at room level 2 would cost 13
   points too.
3. **The claw's Bleeding is 1 a turn.** At 2, the lair at room level 1 would take a level 1 hero of 18 HP and AC 11 from full to
   0 HP in the first round in 0.535% of fights, over the limit of 0.5% (the lead's figure; M1-22b builds the check).
4. **M1-22 is six PRs:** the records (this one), the guards, the kit checks, the hounds in play, the armed foes in play, and the foe
   that Bar the Way stops. The [split record](../superpowers/specs/2027-01-01-m1-22-split-design.md) gives each line of the step
   its PR or its later step.
5. **Cooldowns, and with them the Mastiff's Charge, move to M1-23.** No monster of M1-22 has a limited ability. The Mastiff is plainer
   until then.
6. **The Poacher's Flushing Shot moves to M2-10,** where the enemies design puts it.
7. **A brute's main ability is Constitution.** So the Mastiff's attack bonus is 1 lower than the Huntsman's.
8. **The Poacher's knife rolls Strength,** which is 0, so it is weak in melee.
9. **Three attack names are new:** Hunting Maul, Hunting Sling and Hunting Knife. Bite and Claw were on the name list.
10. **A shifted monster's flat damage follows the table's damage per hit.** Enemies design 7.3 did not say which column. The flat of
    the column's example would put the level 0 Mastiff at 3.5 a hit, under its floor of 3.57.
11. **Values that no design fixes are the lead's:** the trained saves (Will for the Huntsman, Reflex for the others), the skills, the
    Whelp's small size and its natural armour of -1, the Poacher written at level 2 with Wisdom second, and the Huntsman's Dexterity
    as its secondary ability. Armour design 12.3 has that slot as `other`; the AC is the same 16.
12. **Most Poachers will look "weaker than usual".** The record is written at level 2, and the only Poacher that M1 places is level 0,
    so it shows that tint from M1-25, as the patrol's Mastiff does. Written at level 1 it would lose its level 2.
13. **The Mastiff is over the power ceiling of enemies design 6.5** once its Bleeding is counted: 1333 at level 0 and 1256 at level 1,
    against 1200. M1-22b gives it one named exception.

Plan calls, in short (the plan gives the reasons):
1. The code is in `src/Core/Monsters`, namespace `Dungeon.Core.MonsterModel`.
2. The tuning holds only what this PR reads. M1-22b adds the AC, attack and difficulty columns, the bands, the role shapes, the
   guards and the reference hero; M1-22c what its checks read.
3. A minion's guile and its third of the cost are rules in code.
4. `Monsters.At` takes the rules, since a die needs the weapon and the weapon tuning.
5. A field of a later step is refused with that step's name; `uses`, `cooldown` and `readyAt` are an ability's fields, and unknown here.
6. A record does not list what every monster may do (Dash, Disengage, Dodge, Search, the opportunity attack).
7. A natural attack declares the ability it rolls, as a weapon's does.
8. Issue gear has no properties.
9. The loader checks that each level of the shift can exist. Whether its numbers are in their bands is M1-22b's.
10. Speed, size, skills, armour, behaviour, morale, themes and family are on the records before something reads them (M1-22b to
    M1-22d, M1-23, M1-31, M2-10), since they are fields of the enemies design's record (ENM 5.1, M1) and the loader checks them.
    Their values are the designs' where one gives a value (ENM 17.1, RS 8.4, AR 12.3, open decisions ruling 3), else the lead's
    (point 11 above).
11. Themes and families are closed lists until M2-11.
12. The fixture attack `natural.bite` of the tests is now `natural.test_bite`, since the content has that id.
13. The loaders bound HP, flat damage and the tuning's numbers far above the design's, so that no record can overflow a shift.
14. The loader takes a speed of 3 to 8. The speed 0 that ENM 5.1 allows an `immobile` monster is left to M2-10, with the traits: no M1
    record needs it.

Behaviour changes: none in play. New refusals at load: what `content/README.md` lists for the two new files, and
`content.CL122.ClassGatedContent` fails a monster that has an ability of a class. The fix wave after the final review added one, a
two-handed spare weapon beside an off-hand item, and bounds a natural attack's reach by the `reachMax` that `items/weapons.json`
holds. `Monsters.At` and `MonsterCost.Of` also refuse, by name, a record, a level or a tuning that no loader has checked.

Test numbers that moved: Core.Tests 10,502 → 10,801 (by task: 10,540, 10,556, 10,611, 10,673, 10,703, 10,742, 10,758, 10,760, 10,760,
10,800 after the fix wave, and 10,801 after its re-review);
Analyzers.Tests 308, unchanged. New files: `MonsterTuningTests`, `MonsterAbilityTests`, `MonsterRecordTests`,
`MonsterReferenceTests`, `MonsterShiftTests`, `MonsterCostTests`. All three content hashes moved; the generation version stays 1,
as nothing is generated from the records yet. The name list has 2,900 entries (2,897 before), 344 retired.

| Id | Built in M1-22a | Left |
|---|---|---|
| ENM 5 | the record; abilities, HP, guile, die and flat damage at each level | the bands, the spread and the save lever: M1-22b; the derived numbers on a unit: M1-22d |
| ENM 6.4, 6.5 | | the guards, power (6.5 in part: conditions are priced in M1-23): M1-22b |
| ENM 7.1 | minion and standard: HP, die, guile, cost | the kit caps: M1-22c; the shared slot: M1-22d; boss: M1-24; elite: M2-10 |
| ENM 7.3 | the shift and its tint's two texts | the AC check: M1-22c; the tint on screen: M1-25 |
| ENM 9 | at-wills and a reaction | the caps: M1-22c; cooldowns: M1-23 |
| ENM 10.1 | the cost of a unit | the budget and the fill: M1-31 |
| ENM 15 | the loadout of an armed monster | its use: M1-22e; a carried notable: M1-33; `improvised`: with Disarmed (Later) |
| ENM 17.1, RS 8.4 | the four records | Charge: M1-23; Flushing Shot: M2-10 |
| AR 12 | natural armour, the Dexterity slot and the loadouts of AR 12.3 as data (the Huntsman's slot is `secondary`, not `other`) | the AC in play: M1-22d; its envelope: M1-22c |

Carries, each also in its step: M1-22b to M1-22f (in M1-22 and the split record: the spread check to M1-22b, the loaded `reachMax` for a natural reach in play to M1-22d, and that no
naming check reads an ability's name to M1-22c, which decides or leaves it to M1-25); M1-23 (cooldowns, `limited` with the ability that
a shift of -2 drops, `bonus`, Charge with a box, the readers of `behaviour`); M1-24 (the boss rank, behaviour and morale,
`signature`, a boss's guile, HP and cost, the claw's Bleeding); M1-27 (the theme's id); M1-31 (the frozen cost; the 13-point lair, in
its box; the readers of `themes` and `family`; **the generation hash, which does not cover the items, the weapon tuning and the
abilities that a monster's dice and effects come from**); M1-33 (`notableSlot`, `loadout.carried`); M2-10 (the other roles,
behaviours and `steady`, elites, traits, senses, the speed 0 of an immobile monster, the shield bash, the reader of `morale`, the
Houndmaster's knife, Flushing Shot with a box); M2-11 (theme records); M2-17 (`allowedAwareness`); Later, with Disarmed (`improvised`) and the rust rule
(`armour.metal`).

Final review: four reviewers (the loaders, the numbers, the content and its tests, the documents) found nothing blocking in the
code and one wrong sentence in these notes, which said that saves of rules 47 are refused; they load, and the sentence is
corrected. Their probes with hand-made records found every refusal but two in place (a two-handed spare beside a shield, and a
reach above a lowered `reachMax`), and each recomputed number equal to the tests'. With the minors of the eight task reviews,
one fix wave closed the rest: those two are refused now, `Monsters.At` and `MonsterCost.Of` refuse by name what no loader has
checked, and 40 tests pin edges that a changed line could have passed. Left as they are, by the lead's ruling: the order in
which a repeated attack is refused, null read in two ways in one record, and the field name `Ability` on an attack's numbers. A
second review confirmed the fixes; its small points (one more test, some wording, line breaks) are closed too.

Next step after merge: M1-22b (the guards).

### AR 17.1 on the M1 data

M1-17a lead's call 18 applies M1-13a plan call 14 (owner ruling 3 of 2026-12-03) to the armour design, as M1-16a plan
call 6 did for the weapons: every AR 17.1 rule is a load refusal, a static check that passes on `content/`, or a named
deferral. Each `content.AR171.*` check is in `StaticChecks.All` and has a row in `content/registry/checks.json`; its
failing fixture still loads, so the check is what catches it. `AR171CheckTests` parses this table.

| # | AR 17.1 rule | Kind | Where |
|---|---|---|---|
| 1 | An armour family has other than one verb, or two armour families share a verb outside `sharedVerbAllowlist` | check + refusal | `content.AR171.OneVerb`: an armour family without `verb`, or a later armour family (file order) sharing an earlier one's verb unless the two family ids, in either order, and the verb are an entry of `sharedVerbAllowlist` in `items/armour.json` (only chain shirt and chain mail for Ringed; a stale family id fails the pair); the item half (`armour.verb` equals the family's, when the family has one) is a load refusal in `ItemsKind.Resolve`; unarmoured and natural armour are not records |
| 2 | A verb uses a condition from a later wave than its own | check | `content.AR171.VerbWave`: an armour verb of wave ≤ `Waves.Build` naming a condition neither in `conditions/conditions.json` nor among the core definitions |
| 3 | A record writes an armour value, Dexterity cap, threshold, stealth, speed or Stiff | refusal | the strict family, item, averb and tuning DTOs carry no armour value, Dexterity cap, threshold, stealth, speed or Stiff key; each is derived from `items/armour.json` (AR 16.1) |
| 4 | An issue loadout's formula AC leaves its role band, a type lacks its spread slot, or its derived speed leaves 3–8 | deferral | M1-22 (issue loadouts, type spread slots); the AC formula is built (M1-17b); Weighty and Strained speed are built (M1-17c) |
| 5 | A type's armour verb and properties meet its role's "Party's answer" tags through `negates[]` | deferral | M1-22 (role answer tags); `negates[]` loads on averbs since M1-17a and on properties since M1-17d-1 |
| 6 | A carried armour or shield notable sits on a carrier of another category or kind, moves its AC, or breaks the enemies 9.1 caps | deferral | M1-22 (carriers) |
| 7 | A Reliquary Shield has a mundane, vendor or kit channel, rolls focus tables, or lacks a tradition or bash | deferral | M2 (Reliquary; `shield.kind` refuses `reliquary`) |
| 8 | A minion's armour verb is not inert | deferral | M1-22 (the check); the runtime minion switch-off is built (M1-17c, `Armour.VerbStatus`) |
| 9 | A monster-type Pitted source is on floor 1, not visible, or rusts non-metal armour | deferral | Later (Pitted) |
| 10 | Armour or shields are not bulky, a property gives always-on AC, or a trinket or piece property declares an AC effect kind | refusal + deferral | bulky: `ItemRules` rule 3; always-on AC: no record kind has an AC key (the strict `PropertyDto`, pinned by `PropertyRecordTests.A_numeric_bonus_key_is_refused`, and the family, item and averb DTOs, pinned by `AR171CheckTests.Rule_10_no_armour_record_can_write_AC`), and `chargedAc` is legal only on a `shieldMinor` record, and Raise's +2 is the budget's `Raised` bit read in `Armour.PartsOf` (M1-17f-1); trinket and piece AC kinds: M2 |
| 11 | One table, one property: a property id in two tables, or two gear records declaring the same effect kinds and trigger | check + refusal | `content.AR171.OneTable`: a later always-on property with the same non-empty effect kinds, the same signature verb or none, the same `typeChange` or `resist` payload, and an intersecting eligible item category (AR 5.5) as an earlier one; the id-in-two-tables half is a refusal by construction (one `table` per record, unique ids; a repeated `prop.*` id is refused, `ContentLoaderTests.A_property_id_given_twice_is_refused`) |
| 12 | An `averb.*` has no validation price | check | `content.AR171.VerbPrice`: an armour verb with no `validation.verbDefencePermille` key in `items/armour.json` (the loader refuses a price naming no armour verb) |
| 13 | A `prop.*` or `averb.*` display name matches a condition, affix, awareness state, behaviour profile, universal action, verb or property | check + deferral | `content.AR171.VerbName`: an armour verb's name equal, ignoring case, to a condition's, a universal action's, a weapon verb's or a property's; `content.AR171.PropName`: a property's name equal, ignoring case, to a condition's, a universal action's, a weapon verb's, an armour verb's or an earlier property's (it reads every `prop.*` record; the armour and shield ones joined in M1-17d-1); affixes M1-22; behaviour profiles M1-23; awareness states M1-35 |
| 14 | A property or signature binds no declared hook, or has no outcome-change test; a simulator trigger rate of zero | refusal + deferral | a build-wave averb or gear property without a known hook is refused (`ArmourVerbHooks`, `PropertyHooks`); weapon-table properties bind by id or descriptor and give no hook; each record's outcome-change test in the PR that makes it live (M1-17d-1, M1-17d-2, M1-17f-1 (Raise, Shadowed, Sure-Footed, Low Stance), M1-17f-2 (Supple, Ghost Step, Forewarned, Hailguard), M1-17g-1 (Ringed, Double Ring, Unbowed), M1-17g-2 (Adamant; complete); the live map in [m1-vertical-slice.md](m1-vertical-slice.md#m1-17-armour-ac-and-shields)); the simulator trigger rate M1-38 |
| 15 | The AC envelope fails at any level, or a 6.4 guard fails at the lowest legal party AC | deferral | M1-22 (the envelope and the 6.4 guards need the enemies attack table and monster rows; `acEnvelope` arrives then); the class ceilings are data since M1-19a (`armourTrainingCeiling`, `shieldTraining`) |
| 16 | An armour training offer exceeds the class ceiling, or a shield training offer reaches a class that never trains shields | deferral | M1-19a built the class-data half: `armourTrainingCeiling` and `shieldTraining` in `classes/classes.json`, and the load rule that a class never starts above them (`ClassRecordTests.The_training_refusals_name_their_rule`); the training offer kinds and the check M2-04 |
| 17 | Piece rules: location verb, `wornOn`, three families per location, nothing above Uncommon | deferral | M2 (pieces) |
| 18 | A record flagged `srd` lacks `srdSource`, or an adapted record lacks `adapted` | check + refusal | `content.W211.SrdSource` (srd needs `srdSource`, adapted needs srd, on every family, on every property record and, since M1-18a, on every item record) and `content.AR171.SrdAdapted`, against the AR 15.1 lists `AR171Checks.SrdArmourFamilies` (leather, hide, chain shirt, chain mail, shield) and `AR171Checks.AdaptedArmourFamilies` (the four armours), and the AR 15 lists `AR171Checks.SrdProperties` and `AR171Checks.AdaptedProperties` (Fitted, Adamant); averbs take no `srd`, `srdSource` or `adapted` keys (every armour verb is original, AR 15) |
| 19 | An issued monster loadout is Strained at any legal level shift | deferral | M1-22 |

Rule 11 is built in M1-17d-1 (`content.AR171.OneTable`); rule 14's property half is owned by the live PRs (M1-17d-1, M1-17d-2, M1-17f-1, M1-17f-2, M1-17g-1, M1-17g-2), complete in M1-17g-2, so Done-when box 2 is ticked.

### AR 17.2 on the M1 data

M1-17g-2 lead's call 15 maps every AR 17.2 row clause by clause, once (box 1 of M1-17 points here): each clause is a built test, a built test plus a named deferral, or a named M2 or Later deferral. `AR172TableTests` parses this table, resolves every named test and checks the row names against AR 17.2.

| # | AR 17.2 row | Clause | Kind | Where |
|---|---|---|---|---|
| 1.1 | AC query | every category at every band | test | `ArmourQueryTests.Every_category_at_every_band`, `MonsterArmourTests.Natural_armour_follows_the_medium_band` |
| 1.2 | AC query | negative Dexterity in medium and heavy | test | `ArmourQueryTests.The_Dexterity_modes`, `ArmourQueryTests.The_cap_reads_folded_Dexterity` |
| 1.3 | AC query | shield in active versus spare set | test | `ArmourQueryTests.The_shield_counts_in_the_active_set_only`, `ArmourQueryTests.The_set_swap_moves_the_shield_part_both_ways`, `RaiseTests.A_set_swap_drops_the_Raise_bonus` |
| 1.4 | AC query | Raise with and without Pry | test | `RaiseTests.Raise_adds_2_in_the_shield_part`, `RaiseTests.Pry_ignores_Raise`, `SkewerTests.SecondAc_gives_a_raised_second_unit_its_Raise` |
| 1.5 | AC query | Fortified in the expression, applying against Pry | deferral | Later (Fortified is wave Later, conditions design CO:2805) |
| 1.6 | AC query | Plated's `traits` term, never pitted or pierced | test + deferral | `ArmourQueryTests.A_trait_kind_armourClass_add_stacks` (a fixture trait); Plated M2; pitting Later and piercing M2 |
| 1.7 | AC query | the buckler-off flag | deferral | M2 (the buckler) |
| 1.8 | AC query | visible AC against rolled AC | test | `PryTests.Armour_AC_drops_the_shield_part_only_with_Pry`, `PryTests.A_flail_meets_visible_AC_minus_the_shield_part`, `PryLineTests.The_line_shows_the_visible_AC`, `RaiseTests.The_preview_reads_the_raised_AC` |
| 2.1 | Buckler grip | all three clauses | deferral | M2 (the buckler) |
| 3.1 | Piercing | all clauses | deferral | M2 (AR 9.1, with riders); the Pitted clauses Later (AR 9.4) |
| 4.1 | Reaction AC rule | `always`, `ifItChangesOutcome`, `never` | test | `InterposeTests.Every_Interpose_policy_fires_as_it_says`, `ReactionTests.Always_fires_and_spends_the_reaction`, `ReactionTests.Never_does_not_fire`, `ReactionTests.IfItChangesOutcome_fires_only_when_a_hit_becomes_a_miss` |
| 4.2 | Reaction AC rule | `whilePoolAtLeastHalf` | test | `ReactionTests.WhilePoolAtLeastHalf_uses_ceil_half`, `ReactionTests.WhilePoolAtLeastHalf_needs_a_pool` |
| 4.3 | Reaction AC rule | "ask me" | test | `ParryTests.An_ask_me_parry_suspends_and_both_answers_finish`, `InterposeTests.A_party_allys_ask_me_Interpose_is_decided_as_ifItChangesOutcome` |
| 4.4 | Reaction AC rule | Pry against Interpose not offered | test | `InterposeTests.Pry_skips_Interpose`, `ReactionReplayTests.A_declined_Parry_on_a_Pry_strike_skips_Interpose` |
| 4.5 | Reaction AC rule | Pry Deep against Parry | deferral | M2 (Pry Deep) |
| 4.6 | Reaction AC rule | no reaction left | test | `InterposeTests.Interpose_is_skipped_when`, `ReactionTests.An_illegal_reaction_is_skipped_and_not_spent` |
| 4.7 | Reaction AC rule | untaken reactions not spent, and unit order | test | `InterposeTests.The_lower_id_Interposer_fires`, `InterposeTests.Tier_1_closes_the_window_before_Interpose` |
| 4.8 | Reaction AC rule | within step 3 the target's own charges before allies' | deferral | M2 (no ally charge in M1) |
| 4.9 | Reaction AC rule | the preview and the resolve agree | test + deferral | `WeaponPreviewTests.Preview_equals_resolution`, `InterposePreviewTests` (targets with no ability ward); the ward fold M2-05 |
| 4.10 | Reaction AC rule | tier order (an M1 extra) | test | `ReactionTests.A_pool_free_ward_fires_before_a_pool_paid_ward_that_sorts_first` |
| 4.11 | Reaction AC rule | any reaction AC bonus denies Floorer (answer 36, an M1 extra) | test | `FloorerTests.An_Interpose_turned_near_miss_does_not_floor`, `FloorerTests.A_ward_that_turns_a_hit_into_a_near_miss_does_not_floor` |
| 5.1 | Roll-mode cap | each priority tier against the others | test + deferral | `RollModeCapTests.An_OA_on_a_pending_Tumbler_wearer_is_attributed_to_Supple`, `HailguardTests.Forewarned_outranks_Hailguard`, `HailguardTests.Ghost_Step_outranks_Hailguard_on_a_Receive`; the once-per-round tier (Weave) M2 |
| 5.2 | Roll-mode cap | slot-order ties | deferral | M2 (trinkets) |
| 5.3 | Roll-mode cap | suppressed effects not spent | test + deferral | `HailguardTests.A_cancelling_Normal_keeps_the_charge`, `HailguardTests.The_charged_exclusion_keeps_Hailguards_charge`, `ArmourPropertyInertTests.Hailguard_gives_a_ranged_shot_disadvantage`; Weave and Overlap M2 |
| 5.4 | Roll-mode cap | Overlap only on net advantage | deferral | M2 |
| 5.5 | Roll-mode cap | the charged exclusion | test + deferral | `RollModeCapTests.The_charged_exclusion_suppresses_gear`, `RollModeCapTests.Pry_lets_Supple_apply_under_Raise`; Fortified's term Later |
| 5.6 | Roll-mode cap | no reaction AC bonus after gear disadvantage | test | `WindowSkipTests`, `WeaponPreviewTests.Opportunity_preview_equals_resolution`, `WeaponPreviewTests.Receive_preview_equals_resolution` |
| 5.7 | Roll-mode cap | Hailguard fixed at step 2 | test | `ArmourPropertyInertTests.Hailguard_gives_a_ranged_shot_disadvantage` |
| 6.1 | Crit cap | Fortified first and free | deferral | Later (Fortified, CO:2805) |
| 6.2 | Crit cap | Proof before Adamant | test + deferral | `CritCapTests.Adamant_is_the_only_crit_downgrade_source_in_M1` (the order has one member); Proof and Twice-Proof M2 |
| 6.3 | Crit cap | no Adamant charge spent at the cap | test + deferral | `CritCapTests.Crit_downgrade_uses_never_exceed_the_cap` (unreachable on M1 data); the counter M2 (owner answer OQ4 (a)) |
| 6.4 | Crit cap | the third gear downgrade refused | test + deferral | `CritCapTests.Crit_downgrade_uses_never_exceed_the_cap`; the counter M2 (owner answer OQ4 (a)) |
| 6.5 | Crit cap | a downgraded natural 20 still hits, with no rider or doubling | test + deferral | `AdamantTests.A_guarded_natural_20_hits_with_normal_dice_and_spends_a_charge`, `AdamantTests.Plain_hide_doubles_the_same_natural_20`; the rider half M2 (no crit rider exists) |
| 6.6 | Crit cap | crit preview parity (an M1 extra) | test | `WeaponPreviewTests.The_Adamant_band_rows_have_their_lines`, `WeaponPreviewTests.Cleave_preview_folds_a_guarded_second`, `AdamantTests.The_preview_folds_Adamant_and_shows_its_spend_chance` |
| 7.1 | Gear prevention | after a failed save | test | `UnbowedTests.A_failed_Topple_save_spends_Unbowed`, `RingedTests.A_passed_save_leaves_Ringed_unspent` (its failed-save control) |
| 7.2 | Gear prevention | before the ward | test | `RingedTests.The_gear_step_runs_between_the_contest_and_the_ward` |
| 7.3 | Gear prevention | no use spent on a successful save | test | `UnbowedTests.A_passed_Topple_save_keeps_Unbowed`, `RingedTests.A_passed_save_leaves_Ringed_unspent` |
| 7.4 | Gear prevention | no ward spent | deferral | M2 (no ward) |
| 7.5 | Gear prevention | on an automatic landing (an M1 extra) | test | `ArmourVerbTests.Ringed_stops_the_first_Bleeding_each_fight` |
| 7.6 | Gear prevention | the step-7 re-check (an M1 extra) | test | `RingedTests.A_transform_into_Bleeding_is_stopped_at_the_recheck` |
| 8.1 | Requirements | Strained derivation | test | `ArmourStrainTests.Only_the_worn_armour_and_the_active_shield_strain`, `ArmourStrainTests.Strained_reads_Strength_excluding_conditions` |
| 8.2 | Requirements | one-penalty rule | test | `ArmourCostsTests.Speed_takes_the_strained_penalty_iff_IsStrained` |
| 8.3 | Requirements | `CanWear` priority | test + deferral | `ArmourTrainingTests.CanWear_refuses_untrained_armour_and_shields`; `LocationOccupied` M2 |
| 8.4 | Requirements | Strained as a warning | test | `ArmourStrainTests.StrengthWarning_is_a_warning_and_CanWear_is_unchanged` |
| 8.5 | Requirements | reaction cap suppression by slot order | deferral | M2 (no reaction-granting gear) |
| 9.1 | Location rule | all clauses | deferral | M2 (worn pieces) |
| 10.1 | Replay determinism | armour verbs | test | `ReactionReplayTests.An_OA_with_a_Wicket_Shield_bash_replays_identically`, `ReactionReplayTests.A_declined_Parry_then_Interpose_replays_identically`, `ReactionReplayTests.A_Forewarned_strike_replays_identically`, `ReactionReplayTests.An_Unbowed_Topple_replays_identically`, `ReactionReplayTests.A_Ringed_stop_replays_across_two_fights`, `ReactionReplayTests.An_Adamant_crit_replays_identically` |
| 10.2 | Replay determinism | piercing | deferral | M2 |

### V21 (a) to (e) on the M1 data

SK 9.2's M1 clauses, read by the same rule (owner ruling 3 of 2026-12-03): each is a load refusal, a static check that passes
on `content/`, or a named deferral. Each `V21.*` check is in `StaticChecks.All` and has a row in
`content/registry/checks.json`; its failing fixture still loads. Clause (f) is M1-33's, and (g) to (m) are later waves'.
`V21CheckTests` parses this table.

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
| (d) `KitVerbPerSet`, on-hit | on-hit where a class feature reads it | check | `V21.KitVerbPerSet`: where the class, or a talent or subclass its ladder offers, names `cost.free.empower`, each set has a weapon verb that works in its hand, acts on a hit and has a payable Empower line |
| (d) `KitVerbPerSet`, focus and `fallbackOnly` | a focus's verb counts; a `fallbackOnly` set is exempt | deferral | M2-09 (the kits that have them); the `fallbackOnly` key is refused at load |
| (d) `KitHasFallbackDamage` | a fallback damage type | check | `V21.KitHasFallbackDamage`: a weapon deals one of the class's `fallbackDamageTypes` |
| (e) `KitAcFloor`, the number | `acFloor` ≥ 11 | check + refusal | `V21.KitAcFloor`: present and at least 11 (`Kits.LowestLegalPartyAc`); below 1 is a load refusal |
| (e) `KitAcFloor`, suggested | the suggested array reaches it | check | `V21.KitAcFloor`: the better set's AC |
| (e) `KitAcFloor`, arrangements | sustained AC ≥ 11 over every legal arrangement | check | `V21.KitAcFloor`: the better set's AC in each distinct arrangement of the spread (360) |

## All steps in order

**M0 Skeleton** (complete): M0-01, M0-END.

**M1 Vertical slice**

| Phase | Steps |
|---|---|
| A Foundations | [M1-01](m1-vertical-slice.md#m1-01-project-layout-and-build-guards) Project layout and build guards · [M1-02](m1-vertical-slice.md#m1-02-key-algebra) Key algebra · [M1-03](m1-vertical-slice.md#m1-03-canonical-writer-and-digests) Canonical writer · [M1-04](m1-vertical-slice.md#m1-04-content-pipeline-and-validator-framework) Content pipeline and validators · [M1-05](m1-vertical-slice.md#m1-05-stream-registry-and-draw-ledger) Stream registry · [M1-06](m1-vertical-slice.md#m1-06-reproducibility-key-and-run-configuration) Reproducibility key |
| B Rules core | [M1-07](m1-vertical-slice.md#m1-07-effects-system) Effects system · [M1-08](m1-vertical-slice.md#m1-08-stats-and-contests) Stats and contests · [M1-09](m1-vertical-slice.md#m1-09-damage-and-hp) Damage and HP · [M1-10](m1-vertical-slice.md#m1-10-turns-combat-lifecycle-and-death) Turns, combat lifecycle, death · [M1-11](m1-vertical-slice.md#m1-11-abilities-reactions-and-areas) Abilities, reactions, areas · [M1-12](m1-vertical-slice.md#m1-12-conditions-core) Conditions core · [M1-13](m1-vertical-slice.md#m1-13-m1-conditions-and-forced-movement) M1 conditions, forced movement · [M1-14](m1-vertical-slice.md#m1-14-universal-and-skill-actions) Universal and skill actions |
| C Equipment | [M1-15](m1-vertical-slice.md#m1-15-items-and-inventory) Items and inventory · [M1-16](m1-vertical-slice.md#m1-16-weapons-and-attacks) Weapons · [M1-16e](m1-vertical-slice.md#m1-16e-weapon-property-engine) Weapon property engine · [M1-17](m1-vertical-slice.md#m1-17-armour-ac-and-shields) Armour and shields · [M1-18](m1-vertical-slice.md#m1-18-healing-rests-and-supply) Healing, rests, supply |
| D Vanguard | [M1-19](m1-vertical-slice.md#m1-19-class-records-and-hero-creation) Class records, creation · [M1-20](m1-vertical-slice.md#m1-20-vanguard-level-1-kit) Vanguard level 1 · [M1-21](m1-vertical-slice.md#m1-21-experience-and-levels-23) Experience, levels 2–3 |
| E Enemies | [M1-22](m1-vertical-slice.md#m1-22-monsters-and-the-kennel-roster) Kennel roster · [M1-23](m1-vertical-slice.md#m1-23-enemy-ai) Enemy AI · [M1-24](m1-vertical-slice.md#m1-24-old-ragged) Old Ragged · [M1-25](m1-vertical-slice.md#m1-25-playable-combat-in-godot) Playable combat in Godot |
| F Generation | [M1-26](m1-vertical-slice.md#m1-26-den-arena-template) Den arena template · [M1-27](m1-vertical-slice.md#m1-27-generation-pipeline-and-route-stub) Pipeline and route stub · [M1-28](m1-vertical-slice.md#m1-28-floor-layout) Floor layout · [M1-29](m1-vertical-slice.md#m1-29-arena-stamp) Arena stamp · [M1-30](m1-vertical-slice.md#m1-30-terrain-traps-and-locks) Terrain, traps, locks · [M1-31](m1-vertical-slice.md#m1-31-encounter-placement) Encounter placement · [M1-32](m1-vertical-slice.md#m1-32-curiosity-stub) Curiosity stub · [M1-33](m1-vertical-slice.md#m1-33-floor-1-loot-and-floor-commit) Loot and floor commit |
| G Exploration | [M1-34](m1-vertical-slice.md#m1-34-sight-and-party-knowledge) Sight and knowledge · [M1-35](m1-vertical-slice.md#m1-35-awareness-noticing-and-the-explorecombat-loop) Awareness and the explore–combat loop |
| H Full slice | [M1-36](m1-vertical-slice.md#m1-36-floor-rendering) Floor rendering · [M1-37](m1-vertical-slice.md#m1-37-interface-flows-and-accessibility) Interface and flows |
| I Proof | [M1-38](m1-vertical-slice.md#m1-38-simulator-skeleton) Simulator skeleton · [M1-39](m1-vertical-slice.md#m1-39-golden-seeds-and-release-set) Goldens and release set · [M1-40](m1-vertical-slice.md#m1-40-ci-tiers) CI tiers · [M1-END](m1-vertical-slice.md#m1-end-sign-off-and-playtest) Sign-off and playtest |

**M2 Full run:** M2-01 Riders and layers · M2-02 M2 conditions, Downed ·
M2-03 Items, second wave · M2-04 Offers, levels 4–10 · M2-05 Shared
spellbook · M2-06 Shade · M2-07 Arcanist · M2-08 Herald · M2-09 Starting
kits · M2-10 Enemy roster and AI · M2-11 Themes, grammars, rosters ·
M2-12 Layout, terrain, Portals · M2-13 Condition terrain and hazards ·
M2-14 Traps and locks · M2-15 Curiosities · M2-16 Bosses and arenas ·
M2-17 Encounter placement · M2-18 Loot · M2-19 Five-floor run · M2-20
Camp and simple hub · M2-21 Companions · M2-22 Exploration · M2-23
Saves, profile, run codes · M2-24 Simulator and CI · M2-25 Party flee · M2-G1 Planning
gate · M2-G2 Cap decision · M2-G3 Floor-1 balance freeze · M2-G4 Full
balance pass · M2-END. See [m2-full-run.md](m2-full-run.md).

**M3 Between runs:** M3-01 Unlocks and grants · M3-02 Difficulty and
Peril · M3-03 Boons and kit variants · M3-04 Heirlooms · M3-05 Charms ·
M3-06 Class unlocks · M3-07 In-run additions · M3-08 Menu-room hub ·
M3-END. See [m3-between-runs.md](m3-between-runs.md).

**M4 Breadth:** M4-01 Species · M4-02 Multiclassing · M4-03 Curses and
Maladies · M4-04 Content breadth · M4-END. See
[m4-breadth.md](m4-breadth.md).

**Next step to start:** M1-22b, the guards of [monsters and the Kennel roster](m1-vertical-slice.md#m1-22-monsters-and-the-kennel-roster), once M1-22a is merged.
