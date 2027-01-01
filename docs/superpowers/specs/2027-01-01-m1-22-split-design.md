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
- **22b, the spread.** The loader asks only that `main` and `secondary`
  are two abilities, since they name the two that follow the spread. That
  they stand near it, as ENM 5.3's table gives for the level (Intelligence
  and Wisdom are authored, ENM 5.1), is a check of 22b, beside the save
  lever.
- **22b, zero margins.** The level 2 Mastiff's critical hit takes exactly
  60.0%, and the AC envelope at levels 1 and 2 is met exactly at 35% and
  15% (22c). The test names say so.
- **22c, `ThemeSix`.** ENM 9.2 counts the riders of a theme's damage
  types. They are M2, so the check's text says that they join in M2-01.
- **22c, the names of abilities.** No naming check reads them: the
  monsters' names reach V7 and V24, but `abilities/abilities.json` is no
  source of names, so Hunting Maul, Hunting Sling, Hunting Knife, Bite and
  Claw are held to the name list by `MonsterAbilityTests` alone. 22c
  decides whether the checks read them, or leaves it to M1-25, whose plate
  prints them.
- **22d, the shared minion slot.** The slot is sorted as one entry and
  then expanded in unit order. The slot whose turn id is live is saved
  (save 34), so a death inside it starts no new turn id.
- **22d, the lookups.** Attacks, AC, strain, pools and the preview move
  from the test seams to the records together.
  `MonsterAttackProfile` bounds a natural reach by the compiled default
  of `reachMax`, while the loader (22a) uses the loaded one: when 22d
  replaces the seam, it reads the loaded tuning too.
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
