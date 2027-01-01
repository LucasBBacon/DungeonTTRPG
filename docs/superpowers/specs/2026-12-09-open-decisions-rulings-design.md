# Open Decisions Rulings: Design (M1-16a owner question (g); roadmap decisions D-04, D-05, D-06, D-07, D-10, D-11, D-13 and new D-29)

Date: 2026-12-09
Status: Approved, 2026-12-09. The client chose every option below and approved the record on 2026-12-09.
Parents: the open decisions table of the roadmap index
(`docs/roadmap/README.md` lines 146-184), the M1-15b notes for owners
(lines 655-815), the M1-16a notes for owners (lines 816-950),
`docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md`, the
[open questions rulings record](2026-12-09-open-questions-rulings-design.md)
of the same day, and the approved designs they cite. Abbreviations as in
the roadmap index (section "Reading design references"); R10 is the
[M1-10 rulings record](2026-11-27-m1-10-rulings-design.md); CC is
`docs/superpowers/reviews/2026-11-23-cross-document-comparison.md`; the
OQ record is the open questions rulings record above.

Marker used in owning designs: **(agreed 2026-12-09, open decisions ruling n)**, where n is the ruling's number below.

How the rulings were made: for each question the lead wrote a decision
brief against the designs and the code on main, with options and one
recommendation. A critic checked each brief, and a cross-check read all
the briefs together. The cross-check found conflicts between the briefs
and raised one new decision, level shift (D-29). Its corrections are
applied here and override the briefs. The client chose option A, the
lead's recommendation, for every question on 2026-12-09, with the
changes the cross-check asked for. Details the client's answers leave
open are marked **(lead's call)** and listed in 8; they were not put to
the client separately.

This record completes item 11 of the OQ record (M1-16a owner question
(g)), which was left open there. It does not re-rule owner question (h):
that is OQ record ruling 7, already applied on this branch.

Numbering: rulings 1 to 9 follow the order the questions were asked.
Sections 2 to 5 are left out on purpose, so that the change rows (6),
Told plainly (7) and Lead calls (8) have the same numbers as in the
earlier rulings records.

Where to look: the line numbers here are those of the live branch (main
at `b266a6e` plus commit `bc99f40`, which recorded and applied the OQ
record), checked on 2026-12-09. The briefs cite main at `b266a6e`, so
their line numbers differ in the roadmap, MAIN, CO, ENM, ITEMS, AR, CN
and W.

---

## 0. Summary

| # | Question (source) | Ruling | Built by |
|---|---|---|---|
| 1 | Where a mid-fight pickup goes (M1-16a (g); ITEMS 7.1 against AB 7.2, ENM 15.8) | Only a weapon goes to an empty spare set; M1-15b ruling 4 stands; the stale AB, ENM, W and I-8 wording is corrected | Text only; the pickup preview in M1-25 (OD-8) and the shield-training check in M1-17 (OD-9) |
| 2 | D-29 (new): may an M1 monster play at a level other than its native one? | Yes: level shift (ENM 7.3) comes into M1, with its tint and arrow cue; the AC band check applies | M1-22 (rule), M1-25 (cue) |
| 3 | D-04: which creature is the M1 minion; one attack or two? | The Kennel Whelp (hound family, swarmer, `natural.bite` d4, AC 13, native level 1, shift −1 to +1); one attack in M1, Help in M2 | M1-22 |
| 4 | D-05: where the boss arena is stamped | GS4, before terrain. The arena is not a fight-room slot; squares outside the Guise are void or wall; the M1 Den has a fixed Mirror | M1-27, M1-29, M1-30 |
| 5 | D-06: floor-1 traps, locks and keys | No trap placed; one plain locked pen gate on optional content (Force; the third try opens); no keys; the pen box is unlocked; Keybearers to M2 | M1-30, M1-31, M1-33 |
| 6 | D-10: owner deliverables before the M1 goldens | Closed now with generous reserves; owners have until M1-30 (HZ, TL) and M1-33 (LP), and silence counts as refusal; `hzTagMax` = `maxFightSlots` + 1 (the +1 is padding) | M1-30, M1-33, M1-39 |
| 7 | D-07: the M1 patrol and plain start shapes | One shifted level 0 Mastiff Picket in Patrol File; the first fight Posted; start shape = formation; the lair a Dormant Pack on its Crescent in a Dormant pose | M1-31, M1-35, M1-36 |
| 8 | D-13: `lineRoll` source names and the boss-channel slot | Five inert `lineRoll` rows in M1-33; the full source list written down; the boss channel draw-free, with no label and no row; the bossCard entry reading left to the IR owner | M1-33 |
| 9 | D-11: which Afterimage states are "basic" in M1 | Three looks (Fresh, Persisting, Short); Core derives all four states from raw facts; Old drawn as Persisting, age in hover | M1-34, M1-35, M1-36 |

---

## 1. Rulings

### 1.1 Ruling 1: only a weapon goes to the spare set on pickup

The client's ruling: "Owner question (g), settled 2026-12-09: ITEMS 7.1
stands. A mid-fight pickup goes to the belt if it is beltable (topping
up stacks first). A weapon goes to the main hand of an empty spare set,
and wielding it is the bonus-action set swap. Anything else, including a
shield, focus or armour, or a weapon when the spare set is not empty, is
claimed: it is resolved at the summary, or goes to the flee pile once
flee is built (M2-25; D-25 ruled no flee in M1). Pickup never
exchanges. Retrieve (an action) and Hand over (M2) may place any
set-legal item, a shield included, in an empty spare set. This
difference is deliberate: a free pickup only gives an emergency weapon.
AB 7.2, ENM 15.8, the I-8 change row and the W summary row are corrected
to say 'a weapon to an empty spare set'. M2 review: whether shields,
foci and the staff (category Focus) may go to an empty spare set,
decided together with Hand over, the Arcanist and Herald kits, and the
training gate on swaps."

A claimed item is held by the unit but unusable until the fight ends
(ITEMS 7.1).

Reasons:
- (a) The weapons-only reading is ITEMS's own. ITEMS 7.1's pickup row
  (ITEMS line 500) has restricted it to a weapon since the first draft
  (git `d7a5cef`). The loose wording sat in the same document's I-8 row
  (line 2507) and was copied into AB 7.2 (AB line 496) and ENM 15.8
  (ENM lines 2993-2994). It was never a separate decision by those
  owners.
- (b) Other ITEMS and W text backs it: the end-of-fight Take puts gear
  "else the spare set (weapons)" (ITEMS line 680); W keeps weapon
  Strength soft so that "emergency pickups" work (W lines 1149-1159);
  AR says the emergency-pickup case does not apply to armour (AR line
  187).
- (c) The code already does this (`CombatItems.cs` lines 276 and 282),
  pinned by `PickUpTests.A_shield_is_claimed_even_with_an_empty_spare_set`
  (`PickUpTests.cs` line 288) and `Armour_and_a_focus_are_claimed`
  (line 300). No code, version or golden changes.
- (d) D-25 is resolved (OQ record ruling 13): M1 ships no flee, so in
  M1 a claimed item always resolves at the summary. ITEMS 7.1 already
  carries the flee clause as M2-25 work.

The pickup button shows where each pickup goes (OD-8), so a claimed item
does not feel like a bug. Source: README lines 670-673, 934-935; ITEMS
lines 500-503, 519-525.

### 1.2 Ruling 2: level shift comes into M1 (D-29)

The client's ruling: "D-29 resolved 2026-12-09. Level shift (ENM 7.3)
moves from M2 to M1. It is deterministic and has no draws. Its tint and
arrow cue ship in M1, and the AC band check applies."

Reasons:
- (a) Without a shift, each monster record plays at exactly one level (ENM 5.1 line 218:
  "M1 (shift M2)"; ENM 7.3 line 723: "M2"; AR lines 1068-1070: "M1 has
  no level shift"). The approved floor-1 lair example already needs a
  shift: "the same minion type shifted to level 1" (ENM line 1023).
- (b) The patrol needs a level 0 Mastiff (it costs 7 of the patrol's 8
  budget points), and the lair a level 1 or 2 Mastiff. A level 0 Mastiff
  lair at room level 1 reaches at most 13, below the lair's minimum fill
  of 14 of its 16 budget points (ENM line 159). So the
  patrol and the lair cannot both be Mastiffs on any seed without a
  shift.
- (c) The shift is a fixed transform: proficiency, abilities, HP and
  flat damage follow the new row, and the die is unchanged (ENM lines
  725-728). [Changed by M1-22a, 2027-01-01, by the lead under the owner's
  standing delegation: the die follows the new row too, ENM 7.3.] A shift whose AC leaves the band is illegal (ENM lines
  729-730), so a Huntsman can never drop below level 1 (AR line 1076).
- (d) The player sees the wordless tint and arrow, "weaker than usual"
  or "stronger than usual" (ENM line 735). No draws, stream counts or
  goldens move.

D-29 is a new row of the open decisions table: the cross-check raised it
because both D-04 and D-07 depended on it. It was asked second, and
rulings 3 and 7 rest on it. M1-22 now depends on D-29 and D-07. Source:
ENM 5.1, 7.3, 10.2; AR 12.3.

### 1.3 Ruling 3: the M1 minion is the Kennel Whelp (D-04)

The client's ruling: "D-04 resolved 2026-12-09. The M1 minion is the
Kennel Whelp, `monster.whelp`:
- swarmer role, rank Minion (it is never authored at any other rank),
  unarmed, no gear slots, drops nothing;
- themes [Kennel], family `hound` (the Mastiff's family);
- one at-will in M1: `natural.bite`, the plain bite (piercing, reach 1,
  Strength-rolled), no verb and no condition;
- the natural template rolls its row's die as issue gear would, stepped
  down for minions, so it rolls d4 with flat 0;
- `nativeLevel` 1 with a legal shift of −1 to +1 (ruling 2), so it is
  legal at L0-2; its die stays d4 under the shift;
- ENM 7.1's 'two at-wills' is a cap; Help is added in M2 with Helped;
- HP 1 under the ENM 7.1 rank rules;
- natural armour giving AC 13 at L0-2, matching the AR 12.3 swarmer AC;
- morale `skittish` (data only in M1), Mob profile.
It is the minion ENM 21 calls 'the minion template', and it sits outside
the 3-type count."

D-04's second question, one attack or two: one attack in M1. The Swarmer row's "a second attack or Help" (ENM
line 3171) is read as a cap. Help is in M2 with Helped (README line 383;
m1-vertical-slice.md lines 494-496), so M1 adds no placeholder attack
that M2 would have to remove.

Reasons:
- (a) The Kennel already has a minion: "Whelp | swarmer | skittish |
  bite (piercing) + Help" (RS line 1949), a final name, and the lair K2
  is "M1 with the ENM 21 minion template, M2 with Whelps" (EP line
  2374). The Pack is one family (RS lines 1965-1966; EP line 493), so a
  hound-family minion keeps the lair legal as written.
- (b) A swarmer does not count against "≤ 2 brutes" or "≤ 1 soldier per
  encounter" (EP line 2093), which a brute- or soldier-based minion
  would risk.
- (c) A plain bite has no verb, so the level 0 waiver passes it as
  built (`MonsterWeapons.cs` line 125). It drops nothing, so the floor
  loot budget is untouched. Old Ragged needs a bite anyway.
- (d) "The M1 art and kit carry into M2" (RS line 3132): the Whelp art
  is reused, not thrown away.

D-04 alone owns the new `family` field of ENM 5.1 (OD-17); ruling 7 only
cites it. Owner question (h), the level 0 waiver over the whole weapon,
is OQ record ruling 7 and is not re-ruled here; the Whelp does not need
it. The Dormant pose is ruled under D-07 (ruling 7), not here. Source:
README line 158; ENM 7.1 (line 649), 17.1 (line 3171), 21 (lines
3906-3907, 3962); W 17.10 (lines 1705-1717); AR 12.3 (line 1080).

### 1.4 Ruling 4: the arena is stamped at GS4 (D-05)

The client's ruling: "D-05 / SV-9 confirmed (client, 2026-12-09). The
arena stamp (BR 4.1.3 steps 1-3) is stage GS4: draw-free, after GS3
EventDraw and before GS5 terrain. The arena node's terrain slot (GS5)
and hazard slot (GS6, M2) are spent as R-SEED-3 dummies. The Guise is
the arena interior's only source. The arena node is not a fight-room
slot: it is excluded from the ROOM 6.2.5 reservation pool and is not
counted in `maxFightSlots`. Squares of the `arenaCell` outside the Guise
footprint are void or wall, take no generated terrain, hazard or trap,
and are written by the stamp (**lead's call**). For M1 the Den
Rendition's Mirror is fixed (non-null), so the M1 stamp reads no
stream. Draw counts are unchanged. The choice is locked by the M1-39
goldens, and any later change needs a `genVersion` bump (SV DS6)."

Terms: R-SEED-3 dummies are draws spent and discarded so that later
draws do not shift; the Guise is the boss room's authored layout; the
Mirror is the Den layout's mirror setting, fixed in M1 rather than drawn.

Reasons:
- (a) Every design point favours one source for the boss room. A Guise
  is "a complete authored interior" (BR line 390), and "Generated arena
  fill is rejected" (BR line 393). No design argues for the late
  position.
- (b) Several texts already assume GS4 without a condition: SV lines
  525, 550, 551; BR line 663; m1-vertical-slice.md lines 1358-1359 (the
  Phase F note); and M1-29 (line 1448) is built before M1-30 (line
  1462).
- (c) Draw counts are the same either way (`streams.json` line 369; SV
  lines 672 and 2011). What changes is which stage's digest holds the arena and
  what V9 sees. Nothing is built yet, so it costs only text.
- (d) The arenaCell is "sized to contain" the Guise, not equal to it (FL
  line 916). Ruling who owns the margin squares closes a silence that
  existed under both options.

This ruling fixes what `maxFightSlots` counts, which ruling 6 relies on.
Source: README line 159; BR 4.1.3 (lines 395-402); ROOM 6.2.5 (lines
1089-1121); SV 4.4 (lines 649-650, 672), 14.2 (line 2011); CC-68 (CC
lines 271-273).

### 1.5 Ruling 5: no traps, one plain locked gate, no keys in M1 (D-06)

The client's ruling: "D-06 resolved 2026-12-09. M1 places no trap on
floor 1. TL 12's optional M1 traps (the tin-can lesson trap and the Wire
Loop record) move to M2-14 with the floor-1 package. Known traps are
pathing hazards from M2 (CO 11.3 and TL 14 stand). The only M1 part of
TL-19 is that pushes and drags stop before F1 trigger squares, built and
tested on fixture trap records. M1 ships the TrapRecord skeleton (DH-32
trap ids and `detectionAtFire`), the `traps` and `trapsResolve` passes
with fixed draws (ruling 6, D-10 item (4)) and zero placed traps, and
the guard check that no M1 F1 trap record applies a condition. M1 ships
exactly one Plain Locked Portal, the Kennel pen gate: a Door with the
padlock decal, F1 Middling 12, Force 14, retryable, and the third try
opens. It sits only on optional content, off the Forecourt and the arena
path. The pen box is an unlocked Plain container in M1; padlocked
containers are M2. M1 ships no key and no Keyed lock. Key pickup stays
refused (`InvalidTarget`) until M2-14. EP's Keybearer candidate
guarantee applies only to Keyed locks, so it is M2, and Keybearers move
to M2. Pick and Take time are fixture-tested only, since the solo
Vanguard cannot use them. No damaging trap, so D-22 and D-23 do not
touch M1. TL 6.20's 'one or two traps and locks' on floor 1 is M2."

Reasons:
- (a) TL makes both M1 traps optional (TL line 3335), and every way to
  spring a known trap is M2 (TL line 3336; R10 lines 635-643). A trap
  shipped in M1 would have no way to fire: "If nothing springs it, its
  noise lesson never plays".
- (b) The Wire Loop's only effect is Grappled, and M1 forbids any trap
  condition, so in M1 it would do nothing. That cuts against "Tells
  never lie; no decoys" (TL line 811).
- (c) Locked Portals are M1 in FL (lines 2074, 2569). The Vanguard can
  only Force (TL line 487: F1 Middling 12, force = DC + 2), which keeps
  the "loud lock" beat with no new art or verbs.
- (d) A locked pen box could not count toward DH-32's "at least 2
  containers openable with no check" (DH line 2584), so the pen padlock
  is the gate, not the box.

Removing M1-31's "Keybearer candidate guarantee" bullet (line 1520)
follows from this ruling. The fixed trap draw counts come from ruling 6,
item (4), not from SV 14.2's cap fallback: TL has declared no padded
maxima to fall back on (SV line 1998; TL lines 2247-2276). Source:
README line 160; TL 6.22, 7.3 (lines 2544-2545), 12 (lines 3335-3336),
KK25 (line 3985); EP lines 1969-1972, 3087.

### 1.6 Ruling 6: D-10 is closed now, with generous reserves

The client's ruling: "D-10 is closed as follows.
(1) Closed as already applied: IR filter-first (IR lines 272, 1319); the
DH reshuffle, logged here as absorbed before any golden existed (DH
lines 353-354, 2425); SV-5 (SV line 2007); SV-8 (RS lines 689-711).
(2) Phial: `loot/run` stays a 3-draw vector registered in wave M1. It is
not drawn in M1, because the phial is not in M1 (CN lines 1254-1256).
CN may confirm or refuse; under either answer no M1 output moves. LE's
M1 assertion '`loot/run` always 3 draws' is read in M1 as 'registered as
a vector of length 3'. When a floor range is empty, there is no phial.
(3) `hzTagMax` = `maxFightSlots` + 1, reserved as dummies from M1. The
+1 is plain padding; it is not the arena, which is not a fight-room slot
(ruling 4). The ROOM and FL owners first give `maxFightSlots` a value,
by the start of M1-30; if they are silent, the lead sets it (**lead's
call**; 8 item 4).
(4) TL: `traps` and `trapsResolve` get fixed-per-data formulas. Each
socket has a fixed draw block covering every draw kind TL 6.22 lists
(TL lines 2249-2276), the M2 and M3 kinds included as dummies or as
their own keyed sub-blocks. The formulas do not depend on ruling 5.
The lead writes them (**lead's call**). `trapsResolve`'s count is fixed
now and validated end to end after M1-31.
(5) LP: the V15 M1 rows are the V15g and V15s rows (LP lines 1320-1351)
filtered by LP's M1 staging row (LP line 1416). The HE/Due binding proof
is an assert at severity `defect` with the soak at 0 (SV line 2003).
(6) HZ, TL and LP have until the start of M1-30 (HZ and TL) and the
start of M1-33 (LP) to supply their own versions. Silence by that date
counts as a refusal under SV 14.2, and the generous reserve stands. Any
later change needs a `genVersion` bump and a rebaseline.
(7) The other SV 4.5 locks (the ambush cap, floorCap, maxSlots, EP K =
4, maxSockets 16, maxSocketsPerRank 12; SV line 696) get the same
treatment: each gets a named owner and a date before M1-39, and
silence by that date leaves the value as the designs now state it
(**lead's call**)."

Reasons:
- (a) Five of D-10's eight items (the four closed in part (1) and the
  phial in part (2)) are already settled or have no effect in M1 (IR line 1319; DH lines 353-354; SV line 2007; `KeyedSort.cs`;
  CN lines 1254-1256).
- (b) Each D-10 fallback in SV 14.2 (lines 1998, 1999, 2002, 2003,
  2019) is triggered by an owner refusing, not by silence. Treating silence as refusal is a process
  change, so it needed the client.
- (c) The cost of generous reserves is a few dozen dummy draws per
  floor. Minimal M1 counts would break every shared F1 seed at M2 and
  defeat SV-3's purpose (HZ lines 2720-2725).
- (d) Clock and Void tags together can reach about 90% of fight rooms
  (HZ 6.2.3, illustrative), so only an `hzTagMax` of at least
  `maxFightSlots` is safe.
- (e) The TL rows are a hard block in code: all four are `owed:TL`
  (`streams.json` lines 387, 405, 529, 547), and closing a stage on an
  owed row throws.

Source: README line 164; SV 4.5 (line 696), 14.2 (lines 1997-2019).

### 1.7 Ruling 7: the M1 patrol and plain start shapes (D-07)

The client's ruling: "D-07 resolved 2026-12-09 (client, option A for
the lair look).
(1) Level shift is ruling 2 (D-29).
(2) The M1 floor-1 patrol is a Picket of one standard at −1 (cost 7 of
8): the Kennel Mastiff, shifted to level 0, chosen in a fixed order
with no draw. In Patrol File it walks the Circuit through Q room 3 and
takes Picket Line on contact. This replaces the F1 Scavengers line (EP
6.9, CL-10) for M1 only. Scavengers returns in M2 with its types.
(3) The first fight host is Posted (Picket Line, or Door Line where
legal). Busy does not exist in M1, and the Busy share is 0.
(4) In M1, every Posted or Dormant group's start shape is its battle
formation (`startShapeId` = `formationId`). The F1 lair is a Dormant
Pack on its Crescent squares, shown in a Dormant pose. The Dormant pose
art is brought forward from M2 for the Mastiff and the Whelp only. In
M1 the terminal Dormant fallback reads 'the theme's cheapest legal
Pack, Dormant, on its Crescent'.
(5) Noticing follows ENM 12.1-12.2 as written. Start positions change
no noticing value.
(6) Not in force in M1, because they depend on M2 content: the
`StealthOpenable` floor, Busy caps and activity-kind assertions. In
V12's '≥ 3 (template, formation, activity) triples', the activity counts
as Posted. The Kennel then has 4 triples: Picket/Picket Line,
Picket/Door Line, Pack/Crescent, Line and Bow/Door Line.
(7) Step 10b keeps its one draw per slot as a dummy in M1, so draw
counts do not change.
(8) On floor 1, the Picket exemption in ENM 10.4 covers 'no template
twice in a row' as well as 'at most 2 per floor'. The Gb guard post may
therefore be a second Posted Picket.
(9) The Whelp is hound family and a swarmer (ruling 3), so the lair is
a legal one-family Pack, keeps ≤ 2 brutes, and the first fight keeps
≤ 1 soldier."

Terms: a Picket is a small guard group; Patrol File is its walking
order; the Circuit is the patrol's loop of rooms, and "Q room 3" is
main-path Q room 3. Posted means standing guard, Dormant asleep, Busy
at a task.

Reasons:
- (a) The solo table already answers the patrol: the 7-8 cell is "1
  standard at −1 (7), Picket Line (Patrol File as the start shape when
  patrolling)" (EP line 996). A Pack needs at least 9.
- (b) Only the Mastiff fits. The patrol is priced at room 3, room level
  1, so a standard at −1 is level 0. The Huntsman is legal only at L1-4
  (AR line 1076), and a lone Poacher breaks floor 1's "ranged ≤ ½".
- (c) "A Posted group's start shape is its battle formation" (EP lines
  1380-1381), so the first fight needs no new rule. Busy needs
  activities, which are M2 (EP line 3088).
- (d) Every Dormant start shape (the Heap, the gorged Revel) is M2 (EP
  lines 1409-1411), so M1 had no way to lay out a sleeping group. The
  Crescent with a pose keeps the sleeping-lair lesson with no new solver.

The patrol's makeup cannot change experience or the door level: a patrol
is paid per band, and the Forecourt Top-up guarantees level 3 (README
D-03; m1-vertical-slice.md lines 1531-1534). The D-07 brief's finding 9
is dropped: owner question (h) covers only minions, and the level 0
patrol Mastiff is a Standard. Source: README line 161; EP 6.1, 6.5,
6.6.6, 6.9, 6.17, 7.3, 12; ENM 10.2, 10.4.

### 1.8 Ruling 8: the `lineRoll` sources and the boss channel (D-13)

The client's ruling: "D-13 resolved 2026-12-09. `lineRoll` sources are
one registered label per identity-bearing source, never built from data
at run time. The sources are:
- lootPlan kinds: `dreamsDue`, `armsFloor`, `fitPremium`,
  `waxKeyIdentity`, `bossCard`, `viaticum`, `wager`, `twinCoffer`;
- parent identities: `parent.container`, `parent.carried`, `parent.camp`.
Fallback kinds and the hero-guarantee redraw have no source of their
own; they use their kind's source.
The row shape is `loot/lootPlan/{N}/lineRoll:<source>/{slot}`, with slot
= entry × 16 + option (unsigned), class per-entry, exactly 4 draws per
identity (line, alternate line, element, wand charges). Stage: GS10 for
lootPlan sources, GS11 for `parent.*` sources. Wave: the later of M2 and
the source kind's own wave, so every row is inert in M1. Caps: `dreamsDue`
1; `parent.*` the owning block's entry count, `owed:LE`; the `bossCard`
row's cap follows the IR owner's entry reading.
What 'entry' and 'option' mean for offer kinds (`bossCard` first) is
left to the IR owner before M2.
M1-33 registers five inert rows: `lineRoll:dreamsDue`,
`lineRoll:bossCard`, `lineRoll:parent.container`,
`lineRoll:parent.carried` and `lineRoll:parent.camp`. Every other
source's row is registered in the step that registers its kind.
The `loot/floor` boss channel is draw-free in every wave: the signature
is chosen draw-free, the offers are drawn on lootPlan, and the phial is
a ghost. It keeps its place in the GS11 evaluation order and has no
label and no registry row. A future boss-channel draw gets a new key
under DS6. The `wandCharges` row is untouched."

Reasons:
- (a) Most names already exist. IR 4.17 sets the key (IR line 567) and
  names the sources as "the consumer kind (dreamsDue, bossCard, …) or
  parent.container, parent.carried, parent.camp". LE's kind table fills
  the "…" (LE lines 1763-1773).
- (b) Registering now or later moves no draw. A key depends only on its
  parent, label and indices (SV line 680), and the rows are inert
  (`Wave.cs`, `Waves.IsInert`). The register and the roadmap disagreed
  (M1-05 plan line 46 against m1-vertical-slice.md line 157); this
  settles it.
- (c) The boss channel draws nothing: the signature form is chosen
  draw-free and the dummy draw is retired (IR 4.13; CC-111). The old
  wording "draws only the signature" (LE lines 1808-1811; ENM lines
  1207-1211) is fixed, and SV line 570, which lists the boss channel
  among the drawing blocks, is corrected.
- (d) `parent.*` identities are drawn in GS11 (IR line 570), and the
  engine refuses a row from another stage, so SV's GS10 for them is a
  text fix, not a reading.
- (e) Wand charges do not clash: "Parent wand charges keep their step-3
  slot; d3 serves lootPlan wands only" (IR line 568), so the
  `loot/floor/{N}/wandCharges/{entry}` row (`streams.json` lines
  687-704) and the 4th `lineRoll` draw do not overlap.

The bossCard reading is not ruled. The brief proposed "entry 0, option
0-8, cap 9", but the registry keys `bossCard` on `entryIndex` with cap 4
(`streams.json` lines 576-592), and IR's `bossCardFallback` uses entries
0-3 plus entry 4 for the redraw (IR line 565). Three owner items stay
open for M2 or Later: the stepped identity's source; `lineRoll:trader`
against `lineRoll:parent.trader`; and the bossCard entry reading.
Source: README line 167; IR 4.17 (lines 563-570); SV 4.3 (lines 565,
570); LE 6.10.

### 1.9 Ruling 9: three Afterimage looks in M1 (D-11)

The client's ruling: "D-11 resolved 2026-12-09. In M1, Afterimages are
drawn in three looks: Fresh, Persisting and Short (half-height). Core
derives all four XI 4.2 states (Fresh, Persisting, Old, Short) from
stored raw facts and never stores the state itself. Old is drawn with
the Persisting look in M1, and its age is always shown in hover; the
hollow Old look and the stacked group cut-outs are M2 art only. In
combat, only Short Afterimages are drawn on the board (XI line 987
governs; XI line 487 is reworded to match). Afterimages of groups
outside the fight room are reachable by hover and Inspect only, until
the M2 full map. Keying is on the last-seen activity, never the live
one:
- Watchful counts as Stationary.
- Engaged takes Short for `combatKeepRounds`, then the Pursuing rule.
- Patrolling takes the Searching rule (Fresh, removed at 5 ticks) until
  XI-6 routes in M2. This is live in M1, because ruling 7 ships a
  patrol. The Keybearer pip clause (XI line 489) is M2: M1 has no keys
  (ruling 5).
Each pack member shows its own cut-out, with no numerals. The age clock
counts ticks out of combat and rounds in combat (`roundAsTicks` 1). All
`afterimage` tunables ship as one content record with every key.
Short's fight-room membership and 'left sight' come from what the party
knew at the last sighting, never from where the unit is now. The rules
version, the save version and the state digest bump at build."

Terms: Afterimages are the marks the map keeps where the party last saw
an enemy; XI-6 routes are patrol routes drawn on the map (M2).

Reasons:
- (a) The approved budget is "Afterimage cut-outs × 2 states (Fresh,
  Persisting)" in M1 (XI line 1026). But combat draws only Short (XI
  lines 759, 987). Without Short, a foe who steps behind a Tall piece
  leaves nothing on screen, which XI rejected as XP2 (XI line 1610).
- (b) From M1-30, Tall and Low pieces block sight, and a solo hero is
  the party's only eyes, so this case is common in M1.
- (c) Storing raw facts and deriving the state means M2's Old look and
  stacks are an art change only, with no re-recorded goldens.
- (d) The toy measured Stationary and Dormant memory as about 97%
  accurate after 20 ticks (XI line 1124), so Persisting is worth
  keeping.

Art: 24 cut-outs (16 + 8 Short) instead of 16. XI's 16 does not say it
is per body, and the Whelp is a new body (ruling 3), so the figures are
checked with the art owner. M1-36's greyscale gate gains the pairs
"Afterimage vs unit" (half-height included) and "Short vs Fresh", at 4
rotations. Version numbers are not fixed here: M1-22, M1-30 and M1-34
each take the next number when built. Source: README line 165; XI 4.2
(lines 453-497), 1026-1027, 1164, 1234-1235.

---

## 6. Change rows

Rows OD-1 to OD-79 (OD = open decisions ruling change row) list every
edit. Each design edit carries the marker. A row marked **(lead's
call)** puts into the documents a call listed in 8. The owner applies
the code and test rows in the step named; the document rows can be
applied on one follow-up branch. No version number is fixed by any row:
"bump at build" means the building step takes the next number.

| Row | Target | Change | Ruling |
|---|---|---|---|
| OD-1 | ITEMS 7.1, pickup row (line 500); ITEMS notes for other owners (lines 519-525) | After "(M1-15b, owner 2026-12-05, ruling 4)" add the marker. As-built clause: "(`InvalidTarget`; M1-30 and D-06)" → "(`InvalidTarget`; M2-14, D-06)". Notes: "ENM:2991" → "ENM:2993-2994". Notes: the "Contradiction, AB 7.2 ... and enemies 15.8" bullet gains "**Resolved 2026-12-09 (open decisions ruling 1):** AB 7.2, ENM 15.8, I-8 and the W 3.1 row now say a weapon to an empty spare set" | 1 |
| OD-2 | ITEMS 7.1, Hand over row (line 501) and Retrieve row (line 503) | Retrieve: add "Retrieve and Hand over may place any set-legal item, a shield included, in an empty spare set; a free pickup places only a weapon. The difference is deliberate: a free pickup gives only an emergency weapon. M2 reviews shields, foci and the staff on pickup (M2-03)" with the marker | 1 |
| OD-3 | ITEMS 23, row I-8 (line 2507) | "mid-fight pickups go only to a free belt slot, an empty spare set or `claimed`" → "... a free belt slot, a weapon to an empty spare set (its main hand), or `claimed`". Append "**Corrected 2026-12-09 (open decisions ruling 1); AB 7.2 and ENM 15.8 carry the same correction**" (**lead's call**: the correction is written into I-8, not a new row) | 1 |
| OD-4 | AB 7.2, pickup row (line 496) | "an empty spare set" → "a weapon to an empty spare set (its main hand)"; after "(change I-5, items design 7.1" add "; corrected by I-8, open decisions ruling 1" | 1 |
| OD-5 | ENM 15.8, "Actions" bullet (lines 2993-2994) | "an empty spare set" → "a weapon to an empty spare set (its main hand)", with the marker | 1 |
| OD-6 | W 3.1, the "Items design 5.2, 7.1" row (line 162) | "pickup to an empty spare set" → "a weapon picked up goes to an empty spare set" | 1 |
| OD-7 | README M1-15b ruling 4 (lines 670-673); M1-16a owner question (g) (lines 934-935) | Ruling 4: "ENM:2991" → "ENM:2993-2994"; add "**Confirmed 2026-12-09 (open decisions ruling 1):** AB 7.2, ENM 15.8, I-8 and W 3.1 corrected". (g): "Still open: under research 2026-12-09." → "**Ruled 2026-12-09 (open decisions ruling 1; [record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.1):** only a weapon goes to the spare set; M1-15b ruling 4 stands" | 1 |
| OD-8 | `m1-vertical-slice.md`, M1-25 "Carried from M1-15b" (lines 1339-1341) | Add: "the pickup button previews where the item goes: 'to belt', 'to spare set (swap: bonus action)' or 'claimed: unusable this fight' (open decisions ruling 1)" | 1 |
| OD-9 | `m1-vertical-slice.md`, M1-17 Delivers (after line 1026) | Add: "whether `CanWear` (shield training) gates moving a shield into a weapon set by Retrieve, the party view or a swap; `PartyView.CheckSets` and `CheckSet` (`src/Core/Items/PartyView.cs` lines 167-199) check no training today (open decisions ruling 1, told plainly). The Vanguard is trained, so M1 play is unaffected" (**lead's call** on the step) | 1 |
| OD-10 | `m2-full-run.md`, M2-03 Preconditions (lines 72-74) | Add: "the M2 review of open decisions ruling 1: whether shields, foci and the staff (category Focus in code, `src/Core/Items/ItemDefinition.cs` line 13) may go to an empty spare set on pickup, decided with Hand over, the Arcanist and Herald kits and the training gate on swaps" (**lead's call** on the step) | 1 |
| OD-11 | README open decisions table, after the D-28 row (line 182) | New row: "\| ~~D-29~~ \| ~~M1-22, M1-31~~ \| **Resolved 2026-12-09 (client): level shift (ENM 7.3) comes into M1**, with its tint and arrow cue; the AC band check applies. Was: one record has one level in M1, so the patrol and the lair cannot both be Mastiffs (raised by the open decisions cross-check). See the [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.2. \| ENM 5.1, 7.3; AR 12.3 \|" | 2 |
| OD-12 | ENM 5.1, `nativeLevel` row (line 218) | "M1 (shift M2)" → "M1 (shift M1, open decisions ruling 2)" | 2 |
| OD-13 | ENM 7.3 (line 723) | "M2. A deterministic transform" → "M1 **(agreed 2026-12-09, open decisions ruling 2)**. A deterministic transform"; the tint and arrow (line 735) ship in M1 | 2 |
| OD-14 | ENM 21 staging, M1 "Budget" bullet (lines 3915-3916); M2 "Types and ranks" bullet (line 3931) | M1 Budget: add "level shifts and tints (open decisions ruling 2)". M2: drop "level shifts and tints;" | 2 |
| OD-15 | AR 12.3 (lines 1068-1070) | "M1 has no level shift (enemies 5.1), so the legal levels below are the levels a type may be authored at; from M2 they are its native level plus `levelShift`." → "The legal levels below are a type's native level plus `levelShift` (from M1, open decisions ruling 2); a shift whose AC leaves the band is illegal (enemies 7.3)." | 2 |
| OD-16 | `m1-vertical-slice.md`, M1-22 Depends on (lines 1197-1198) and Delivers (after line 1203) | Depends on: "decision D-04 (minion base type)" → "decisions D-04 (minion), D-29 (level shift) and D-07 (patrol and lair)". Delivers: add "level shift (ENM 7.3; D-29): the derivation, the AC recheck, every guard run at each shifted level, `earliestRoomLevel` per level, and the tint data" | 2, 7 |
| OD-17 | ENM 5.1, authored fields (lines 212-222) | Add a row: "\| `family` \| The monster family a Pack's members share (EP 6.1, 'Pack one family'); the Kennel Mastiff and the Whelp are `hound` \| M1 \|", with the marker. D-04 alone owns this edit | 3 |
| OD-18 | ENM 7.1, Minion rank row (line 649); ENM 17.1, Swarmer row (line 3171) | 7.1: "Two at-wills" → "At most two at-wills (the M1 Whelp has one)". 17.1: "Attack + a second attack or Help" → "An attack, + a second attack or Help (M2; open decisions ruling 3)" | 3 |
| OD-19 | ENM 21 staging, M1 Types (lines 3906-3907); content volume (line 3962) | "the minion template" → "the minion (the Kennel Whelp, open decisions ruling 3)". "M1 = 3 types and 1 boss" → "M1 = 3 types, the Whelp (the minion) and 1 boss" | 3 |
| OD-20 | RS 8.4, Kennel M1 subset (lines 2013-2017); RS 12 M1 row (line 3132) | Add "the Whelp (the minion; swarmer, `natural.bite`; Help from M2; open decisions ruling 3)" to both | 3 |
| OD-21 | EP 7.3, Kennel roster (lines 2353-2355), K1 (lines 2357-2373; the clause at line 2369), K2 (lines 2374-2379) | M1 list: add Whelp. K1: "(the ENM 21 minion template in M1; a Whelp from M2)" → "(a Whelp)". K2: "M1 with the ENM 21 minion template, M2 with Whelps" → "with Whelps"; "T3 Demoralises the Whelps; `PackMoraleEarly` must hold" marked M2 (morale is data only in M1). K2's start shape is OD-62 | 3 |
| OD-22 | W 15.3, Swarmer row (line 1435); W 17.10, after the table (lines 1716-1717) | Swarmer: add "or, unarmed, `natural.bite`". 17.10: add "A natural template rolls its row's die as issue gear would, stepped down for minions; the Whelp's plain bite rolls d4 with flat 0 at L0-2 (open decisions ruling 3)" | 3 |
| OD-23 | AR 12.3, M1 band table (after the Swarmers row, line 1080) | Add "\| Whelp (swarmer, unarmed) \| Natural \| — \| 13 at L0-2: in band \| — \|" with the marker | 3 |
| OD-24 | README D-04 row (line 158) | Strike through; "**Resolved 2026-12-09 (client): the Kennel Whelp** (hound family, swarmer, `natural.bite` d4, AC 13, native level 1, shift −1 to +1); one attack in M1, Help in M2." Link 1.3 | 3 |
| OD-25 | `m1-vertical-slice.md`, Scope (line 8); M1-22 Goal (line 1192) and Delivers (line 1203) | "plus the generic minion" → "plus the minion (the Kennel Whelp)". "Poacher and the minion template as content" → "Poacher and the Kennel Whelp (minion, `natural.bite`, one attack; Help in M2) as content" | 3 |
| OD-26 | Code (M1-22): a new monster content kind (`ReadByGeneration` true, so `genContentHash` moves; `src/Core/Content/ContentKind.cs` lines 25-26); `natural.bite` in `content/abilities`; a natural-attack path into `MonsterWeapons.Die` and `InBand` (today `Die` takes a `WeaponDefinition`, `MonsterWeapons.cs` line 37; `InBand`, line 123, takes die sides and flat) | Add the `family` and `levelShift` fields, HP 1 and any-damage-kills, no damage on a miss or Graze, and the shared initiative slot. The `InBand` change is the OQ record's row OQ-18 (its ruling 7), not new. Rules version bump at build. Tests: the Whelp bite in band at L0, L1, L2; the minion-cap build failures; no damage to a minion on a miss or Graze; the shared slot (W 21.2 test 31); a Pack one-family content test; a Huntsman shifted below level 1 is rejected | 2, 3 |
| OD-27 | `m1-vertical-slice.md`, M1-25 Delivers (lines 1314-1344) | Add: "the Whelp body; the level-shift tint and arrow on units (ENM 7.3; D-29)" (**lead's call** on the step). Done-when: add "[ ] The Whelp passes a minimum-zoom silhouette check against the Mastiff (RS lines 1299, 1310)" | 2, 3 |
| OD-28 | BR 4.1.3, header (line 395), step 2 (line 397), pipeline position (lines 401-402) | Header: "M2" → "M1 for the Den, M2 for the rest". Step 2: add "The M1 Den Rendition's `Mirror` is fixed, so the M1 stamp reads no stream." Line 401: drop "if the BR and ROOM owners confirm SV-9 (pending, below); until then the stamp runs after GS6 and overwrites". Line 402: "Pending request" → "**Confirmed 2026-12-09 (D-05; open decisions ruling 4)**"; add "The arena node is not a fight-room slot. `arenaCell` squares outside the Guise are void or wall, written by the stamp, and take no generated terrain, hazard or trap" (**lead's call** on void or wall) | 4 |
| OD-29 | BR segment rows (line 804, line 1305, line 1631); refusal row (line 1569) | Drop the pending wording. Line 804: "is **pending** SV-9 confirmation by the BR and ROOM owners" → "is confirmed (D-05, 2026-12-09)". Line 1569: "Not triggered: confirmed (D-05, 2026-12-09)" | 4 |
| OD-30 | ROOM 6.2.5 (lines 1089-1092, 1094-1102, 1112-1121); ROOM 6.11 (lines 2013-2016); line 2796; lines 2985-2986 | Drop each conditional or pending stamp reading. Reservation (after "A slot takes at most one tag", line 1102): add "The arena node is not a fight-room slot: it takes no reservation tag and is not counted in `maxFightSlots` (open decisions ruling 4)" | 4 |
| OD-31 | SV 4.4, GS4 and GS5 rows (lines 649-650), line 672; SV 4.5 locks (line 696); SV 14.2 row (line 2011); requests (lines 1842, 2142, 2150) | Make GS4 unconditional; line 649: in M1 the Den's Mirror is fixed, so the M1 stamp reads no stream (`boss9` from M2). Locks: add "the arena stamp at GS4 (D-05)". Line 2011: "Not triggered: confirmed (D-05, 2026-12-09)". Close the three requests | 4 |
| OD-32 | FL, arena socket row (line 916) | Add "Stamped at GS4 (D-05); squares outside the Guise footprint are void or wall, written by the stamp, with no generated terrain, hazard or trap (open decisions ruling 4)" | 4 |
| OD-33 | CC-68 (CC lines 271-273) | Mark "Resolved 2026-12-09 (D-05): GS4 confirmed" | 4 |
| OD-34 | README D-05 row (line 159) | Strike through; "**Resolved 2026-12-09 (client): GS4**, draw-free, before terrain; the arena is not a fight-room slot; the M1 Den has a fixed Mirror." "Changes floor-1 terrain draws" → "changes stage placement and digests; draw counts are fixed". Link 1.4 | 4 |
| OD-35 | `m1-vertical-slice.md`, M1-27 Depends on (line 1384); M1-29 Implements, Delivers, Done-when (lines 1452-1460) | M1-27: "decision D-05 (arena stamp position)" → "decision D-05 (ruled 2026-12-09: GS4)". M1-29 Implements: add BR 4.1.3. Delivers: "the stamp at stage GS4, draw-free, with the Den's Mirror fixed (D-05)". Done-when: add "[ ] No generated terrain, hazard or trap lands in the `arenaCell` (test)" | 4 |
| OD-36 | `m1-vertical-slice.md`, M1-30 Delivers (lines 1477-1478) and Done-when (lines 1493-1496) | Delivers: "the arena node's terrain slot spent as dummies; no reservation tag on the arena". Done-when: add "[ ] No reservation tag lands on the arena, and the GS5 draw count matches the `TerrainDrawCount` row (ROOM line 2690) (test)" | 4 |
| OD-37 | TL 12, M1 row (line 3335) and M2 row (line 3336) | M1: drop "optionally ... lesson trap" and "optionally ... Wire Loop"; state "no trap placed on floor 1; one Plain Locked Portal, the Kennel pen gate (F1 Middling 12, Force 14, retryable, the third try opens), on optional content, off the Forecourt and the arena path; no key" with the marker. M2: add the tin-can lesson trap and the Wire Loop | 5 |
| OD-38 | TL 7.3, Kennel "Locks" (lines 2544-2545); TL KK25 (line 3985); TL 6.20 | Locks: "pen padlock (Plain, M1)" → "the pen gate's padlock (a Plain Locked Portal, M1); the pen box is an unlocked Plain container in M1"; the lodge chest is Keyed, M2. KK25: "M2, with the floor-1 package (D-06)". 6.20: its floor-1 counts are M2 | 5 |
| OD-39 | R10 7 item 3 (lines 635-643); R10 3.1 Wire Loop clause (lines 264-266) | Item 3: "Closed by D-06 (open decisions ruling 5): no trap ships in M1". 3.1: "Lapses for M1: D-06 places no trap" | 5 |
| OD-40 | EP 6.13 Keybearer guarantee (lines 1969-1972); EP 12 M1 row (line 3087) | "for each lock" → "for each Keyed lock"; stage the guarantee M2 | 5 |
| OD-41 | FL LG14 (line 745); FL 12 M1 row (line 2569) | M1 row: add LG14's lock clause (Locked Portals only on optional content; the return-Portal principle) and "the M1 pen gate is off the Forecourt and the arena path (open decisions ruling 5)" | 5 |
| OD-42 | LP Kennel row (line 967); LP 10 M1 row (line 1416); IR (line 679) | "Pen box (M1)" and "the pen padlock (Plain, M1)" → "the pen box, an unlocked Plain container in M1; the padlock is on the pen gate". Padlocked containers are M2 | 5 |
| OD-43 | README D-06 row (line 160); README M1-15b notes (line 727, lines 806-808); `m1-vertical-slice.md`, M1-15b carries (lines 667-668) | Strike through; "**Resolved 2026-12-09 (client):** no trap placed on floor 1; one plain locked pen gate (Force; the third try opens) on optional content; no key; the pen box unlocked; Keybearers to M2. TL 6.20 is M2." Link 1.5. Line 727: "keys are M1-30's and D-06's" → "keys are M2-14's (D-06)". Lines 806-808: "M1-30 and D-06 (key pickup and drop, and hazards in `Drops.Square`)" → "M2-14 (key pickup and drop, and hazards in `Drops.Square`; D-06)". The same change in `m1-vertical-slice.md`, the M1-15b carries (lines 667-668) | 5 |
| OD-44 | `m1-vertical-slice.md`, M1-30 Goal (lines 1464-1465), Implements (lines 1467-1470), Delivers (lines 1480-1490), Done-when (lines 1497-1502) | Goal: "locks and lesson traps" → "locks and trap records". Implements: drop TL 6.19 and TL-20. Delivers: "trap records with `detectionAtFire` on fixtures; `traps` and `trapsResolve` passes with fixed draws and no placed trap; one pen gate (Plain Locked Portal)"; move the "Carried from M1-15b (with D-06)" bullet to M2-14. Done-when: add "[ ] The pen gate is on optional content, off the Forecourt and the arena path (LG14)"; mark "Swapping party members gives the same check roll" and Pick and Take time as fixture tests | 5 |
| OD-45 | `m1-vertical-slice.md`, M1-31 Delivers (line 1520) | Drop "Keybearer candidate guarantee". Add "the `trapsResolve` TP10 check (a force point at path distance ≥ 7 from Dormant homes and Circuit rooms; FL lines 2096-2098), testable once encounters exist" | 5 |
| OD-46 | `m2-full-run.md`, M2-14 (lines 240-253) | Add a Delivers list: the tin-can lesson trap and the Wire Loop; keys, Keyed locks and key pickup; Keybearers and EP's guarantee; padlocked containers (the pen box); hazards in `Drops.Square` (open decisions ruling 5) | 5 |
| OD-47 | Code (M1-30): `src/Core/Combat/StopShort.cs` lines 29-44; generation state; `src/Core/Persistence/Snapshot.cs` line 82; `src/Core/State/StateDigest.cs` line 72; `src/Core/Items/CombatItems.cs` line 190 (comment); `src/Core/Items/Drops.cs` line 15 (comment) | Trigger squares from state into `Before`. New `TrapRecord` and `LockRecord` (opened, force attempts). Save version bump at build, and the digest covers the new fields. Key refusal (line 224) unchanged; its comment "M1-30's and D-06's" → "M2-14's". `Drops.cs`: "M1-30 adds hazards" → "M2-14 adds hazards". Tests: a push stops before a fixture trigger square; the guard check over empty F1 trap content plus a failing fixture; the solo Vanguard forces the pen gate (third try opens); the V11 skeleton passes; save round-trip | 5 |
| OD-48 | README D-10 row (line 164) | Strike through; "**Resolved 2026-12-09 (client):** closed now with generous reserves; owners have until the start of M1-30 (HZ, TL) and M1-33 (LP), and silence counts as a refusal; `hzTagMax` = `maxFightSlots` + 1 (the +1 is padding, not the arena)." Link 1.6 | 6 |
| OD-49 | SV 4.5 locks (line 696); golden preconditions (line 914); SV M1 checklist (lines 1487-1489) | Mark IR filter-first, the DH reshuffle, SV-5 and SV-8 closed (D-10, 2026-12-09). Name an owner and a date before M1-39 for the ambush cap, floorCap, maxSlots, EP K = 4, maxSockets 16 and maxSocketsPerRank 12 (**lead's call**). Checklist line 1488: the HE/Due binding proof stays listed, as a `defect` assert in M1 | 6 |
| OD-50 | SV 14.2 rows (lines 1997, 1998, 1999, 2002, 2019) | 1997: add "From 2026-12-09 (D-10), an owner's silence by its deadline counts as a refusal." 1998: "Adopted (D-10): the lead writes per-socket blocks" (**lead's call**). 1999: "Adopted (D-10): `hzTagMax` = `maxFightSlots` + 1 (the +1 is padding, not the arena)". 2002: "Adopted unless LP itemises by the start of M1-33". 2019: "No M1 effect (D-10)" | 6 |
| OD-51 | HZ pending request (lines 2720-2725); HZ 12 M1 row (line 2891); ROOM 6.2.5 (lines 1103-1108) | Record "`hzTagMax` = `maxFightSlots` + 1 (D-10, open decisions ruling 6; the +1 is padding, not the arena)"; the request is closed | 6 |
| OD-52 | TL 6.22 (lines 2249-2276); TL pending requests (lines 3204-3208, 3903-3906) | 6.22: a fixed draw block per socket for `traps` and `trapsResolve`, every listed draw kind included, M2 and M3 kinds as dummies or keyed sub-blocks, written by the lead before M1-30 (**lead's call**). Requests: closed by D-10 | 6 |
| OD-53 | LP 9.2 (line 1318); LP 10 M1 row (line 1416) | 9.2: "the V15 M1 rows are the V15g and V15s rows (lines 1320-1351) filtered by the M1 staging row; the HE/Due binding proof is a `defect` assert with the soak at 0 (D-10)" | 6 |
| OD-54 | CN (lines 1179-1186); LE (line 1744; lines 2755-2756) | CN: the pending phial request is closed with no M1 effect; "when the floor range is empty, there is no phial". LE: "`loot/run` always 3 draws" reads in M1 as "registered as a vector of length 3" | 6 |
| OD-55 | DH (line 354, line 2425) | "logged" → "logged in the open decisions rulings record (D-10, 2026-12-09)" | 6 |
| OD-56 | `m1-vertical-slice.md`, M1-05 Out of scope (lines 175-176); M1-30 Depends on (lines 1472-1474); M1-39 Depends on (lines 1858-1859) | M1-05: "owed by other owners" → "fixed by D-10 (open decisions ruling 6)". M1-30: "decisions D-06 (with D-22 and D-23 for any damaging F1 trap; …)" → "decisions D-06 (ruled 2026-12-09, open decisions ruling 5: no trap placed, so D-22 and D-23 do not touch M1)"; D-10 is ruled, and the trap formulas are D-10 item (4). M1-39: "every SV 4.5 lock applied or its fallback adopted (D-10, ruled 2026-12-09; the other locks by their dated owners)" | 6 |
| OD-57 | Code (M1-30): `content/registry/streams.json` lines 369, 387, 405, 529, 547; `tests/Core.Tests/CountFormulaTests.cs` line 28 | The stage supplies `maxFightSlots` and `hzTagMax`; the four `owed:TL` rows get the lead's formulas. Tests: the real values in `CountFormulaTests`; DrawLedger and stage-run tests for the TL rows, `retry1` included; V9 `TerrainDrawCount`. No `genVersion` bump (no goldens exist) | 6 |
| OD-58 | ENM 10.2, patrol row (line 1021) and elite-room row (line 1024); ENM 10.4 Variety (lines 1133-1135) | Patrol: "one level 0 soldier" → "one level 0 brute (the Kennel Mastiff shifted −1)". Elite room: mark M2. 10.4: "Picket is exempt on floor 1" covers "no template twice in a row" too | 7 |
| OD-59 | EP 6.1 step 10b (line 717); terminal fallback (lines 846-849) | 10b: "in M1 a dummy draw, 1 per slot". Fallback: M1 reads "the theme's cheapest legal Pack, Dormant, on its Crescent" | 7 |
| OD-60 | EP 6.5, F1 row (line 1123) and `StealthOpenable` (line 1142) | F1 Busy share: "0 in M1". `StealthOpenable`: "not in force in M1" | 7 |
| OD-61 | EP 6.6.6 (lines 1379-1381, 1404-1411); EP 6.9 F1 (lines 1847-1848) | 6.6.6: "In M1 every Posted or Dormant group's start shape is its battle formation (`startShapeId` = `formationId`)". 6.9: add "M1: one Kennel Mastiff at −1 (Picket, Patrol File, Picket Line on contact); Scavengers from M2" | 7 |
| OD-62 | EP 6.17 first fight (line 2098) and triples (line 2141); EP 7.3 K2 (lines 2374-2379) and K4 (lines 2385-2387) | 6.17: "Posted or Busy" → "Posted (Busy from M2)"; triples: in M1 the activity counts as Posted. K2: M1 starts Dormant on its Crescent in the Dormant pose; the Revel is M2. K4: M1 is a lone Mastiff Picket at −1 | 7 |
| OD-63 | EP art staging (lines 2720-2722, line 2740); EP 12 rows (lines 3087-3088) | The Dormant pose for the Mastiff and the Whelp moves to M1; M1 row adds the M1 start rule; M2 row keeps Revel, the Heap and activities | 7 |
| OD-64 | RS 8.2 (e) (lines 1772-1773) | "Scavengers fills at the floor-1 solo patrol budget" becomes an M2 content test | 7 |
| OD-65 | README D-07 row (line 161) | Strike through; "**Resolved 2026-12-09 (client):** a lone Mastiff Picket at −1 in Patrol File; the first fight Posted; start shape = formation; the lair a Dormant Pack on its Crescent in a Dormant pose." Link 1.7 | 7 |
| OD-66 | `m1-vertical-slice.md`, M1-31 Depends on (lines 1511-1512), Delivers (lines 1515-1521), Done-when (line 1524 on) | Depends on: D-04, D-07 and D-29 ruled. Delivers: add "composition with level shifts (D-29); the M1 start rule (`startShapeId` = `formationId`); step 10b as a dummy draw". Done-when: "ENM 10.2 worked examples" → "the ENM 10.2 M1 rows (patrol, guard post, lair)"; add tests: the patrol is one Mastiff at −1 in Patrol File; the first fight is a Posted Picket Line costing 11-12; the lair is a Dormant Pack filled 14-16 in both floor orders (the two legal floor-1 room orders, FL line 886); a Posted Picket at Gb is legal; the F1 patrol home room is at room level 1 over 1,000 seeds; `startShapeId` = `formationId` for every group not walking; the awareness mix and every F1 cap hold; step 10b spends 1 draw per slot; the patrol stays clear of rooms 0-2 for its opening window (EP lines 1847-1848); the 2.5% cumulative round-1 ceiling holds with a patrol that can join | 7 |
| OD-67 | `m1-vertical-slice.md`, M1-35 Delivers (lines 1691-1694) | One change for rulings 7 and 9: add "the patrol walks its loop (1 square per tick, 2-tick pauses; ENM line 1614); Afterimage keying on the last-seen activity (Watchful as Stationary; Engaged takes Short for `combatKeepRounds`, then Pursuing; Patrolling as Searching); the Short round stamp". Done-when: add "[ ] The patrol walks its loop at 1 square per tick with 2-tick pauses (test)" | 7, 9 |
| OD-68 | `m1-vertical-slice.md`, M1-36 Delivers (lines 1759-1760) and Done-when (lines 1765-1766) | Delivers: "Afterimage cut-outs" → "Afterimage cut-outs in three looks (Fresh, Persisting, Short half-height; D-11); the Dormant pose for the Mastiff and the Whelp (D-07)" (**lead's call** on the step for the pose). Done-when: add the greyscale pairs "Afterimage vs unit" (half-height included) and "Short vs Fresh" at 4 rotations | 7, 9 |
| OD-69 | README D-13 row (line 167); `docs/superpowers/plans/2026-11-28-m1-05-stream-registry.md` lines 46 and 62 | README: strike through; "**Resolved 2026-12-09 (client):** five inert `lineRoll` rows in M1-33, the full source list written down; the boss channel draw-free, with no label and no row; the bossCard entry reading goes to the IR owner before M2." Link 1.8. Plan: a note that D-13 supersedes lines 46 and 62 | 8 |
| OD-70 | IR 4.17, keying (line 567), frozen order (line 570); SV 4.3, `lineRoll` row (line 565) and `loot/floor` row (line 570); LE 6.10 item 2 (line 1794, lines 1808-1811); ENM 10.5 (lines 1207-1211) | IR: replace "…" with the closed source list; `parent.*` at GS11; the bossCard entry reading left to the IR owner. SV line 565: two stages (GS10 lootPlan sources, GS11 `parent.*`). LE, ENM: "the boss channel draws only the signature" → "the boss channel draws nothing: the signature is chosen draw-free, the offers are drawn on lootPlan, the phial is a ghost, and it has no key". SV line 570: mark the boss channel draw-free, with no key, in the block list | 8 |
| OD-71 | `m1-vertical-slice.md`, M1-05 (line 157); M1-33 Depends on (lines 1566-1568), Delivers (line 1572), Done-when (lines 1624-1625, line 1635) | M1-05: "`lineRoll` reserved and inert" → "`lineRoll` registered in M1-33 (D-13)". M1-33 Depends on: "decision D-10 (LP V15 rows, IR filter-first, DH reshuffle, phial draws)" → "decision D-10 (ruled 2026-12-09, open decisions ruling 6: LP V15 M1 rows by the start of M1-33, else the SV fallback; the other items closed), D-13 (`lineRoll` rows) and D-06 (the pen box)". Delivers: "Plain containers and the pen box" → "Plain containers and the pen box (unlocked, D-06)"; add "the five inert `lineRoll` rows (D-13)". Done-when: extend "No `loot/lootPlan/1/bossCard` key is drawn" to every `lineRoll:*` row; line 1635: "(or the D-10 fallback)" → "(or the D-10 fallback, adopted if LP is silent by the start of M1-33)" | 5, 6, 8 |
| OD-72 | Code (M1-33): `content/registry/streams.json` (after line 592); `StreamHandles.g.cs`; `ContentHashes.g.cs`; `tests/Core.Tests/StreamChecksTests.cs` lines 298-310; `tests/Core.Tests/DrawLedgerTests.cs` lines 22-44; `tests/Core.Tests/ContentHashTests.cs` line 99 (fails until the hashes are regenerated); `src/Sim/Tools/StreamHandlesWriter.cs` | Five rows, index `slot`, class per-entry, count 4, caps as in 1.8 (`dreamsDue` 1; `parent.*` the owning block's entry count, `owed:LE`; `bossCard` `owed:IR` until the IR owner rules the entry reading; inert rows never evaluate caps, `src/Core/Random/StageRun.cs` lines 117-123), wave M2, stage GS10 or GS11; regenerate handles and hashes; add the five ids to the pinned inert list; ledger cases for one `lineRoll` row; a duplicate-handle-name guard. `wandCharges` (lines 687-704) untouched. No `genVersion` bump | 8 |
| OD-73 | XI 4.2 (lines 453-497); XI 4.1.1 memory records (line 379); XI 9.1 (line 1164) | 4.2: add an M1 staging note (three looks; Old drawn as Persisting, age in hover); keying rows for Watchful and Engaged; Patrolling as Searching until XI-6; line 487 reworded so XI line 987 governs (only Short is drawn in combat; out-of-room Afterimages by hover and Inspect until the M2 full map); line 489's Keybearer pip is M2. Line 379: the Afterimage `state` is derived, never stored. 9.1: the `afterimage` record ships in M1 as one content record with every key (open decisions ruling 9) | 9 |
| OD-74 | XI art budget (lines 1026-1027); XI staging (lines 1234-1235); XI-5 (line 1345) and the segment table row 6 (line 152) | M1 row: "Afterimage cut-outs × 3 looks (Fresh, Persisting, Short) \| 24 (16 + 8 Short), checked with the art owner for the Whelp body". M2 row: "Old look; stacked group cut-outs \| 8 + 2". Staging and XI-5: state the M1/M2 split | 9 |
| OD-75 | README D-11 row (line 165) | Strike through; "**Resolved 2026-12-09 (client):** three looks in M1 (Fresh, Persisting, Short); Core derives all four states from raw facts; Old drawn as Persisting with age in hover. The patrol (D-07) is live; the Keybearer pip (D-06) is M2." Link 1.9 | 9 |
| OD-76 | `m1-vertical-slice.md`, M1-34 Depends on (line 1658) and Delivers (line 1665) | Depends on: add "D-06 (no Keybearer pip in M1) and D-07 (the patrol makes Patrolling Afterimages live)". Delivers: "the D-11 Afterimage states" → "the four Afterimage states derived from stored raw facts (D-11); the age clock (ticks out of combat, rounds in combat); the `afterimage` content record" | 9 |
| OD-77 | Code (M1-34): a party-knowledge record in game state; `StateDigest.cs` line 72; `Snapshot.cs` (a field near line 158; version at line 82); `src/Core/Run/Versions.cs` line 33; `IKnowledgeQuery.Afterimages()` (XI line 842); the `afterimage` content record (XI 9.1, line 1164) and its content kind | Per Afterimage store unit, group, square, last-seen activity and awareness, set tick, the combat round it left sight (or none) and fight-room membership as known at the last sighting. Digest, save version and rules version bump at build; `genVersion` unchanged (no draws). Age clock reads `CombatState.Round` in combat and `Tick` out of it. Tests: each transition (Old at 60); Short expiry at 2 rounds; keying on last-seen Engaged; membership from party knowledge; the clock across combat start and end; a Dormant unit moved by an unheard noise keeps its Afterimage; `AfterimageHonesty`, `ReplayView`, `SaveReloadKnowledge`, a `KnowledgeLeak` case; a missing `afterimage` key fails content validation | 9 |
| OD-78 | Code (M1-31, M1-35): `GroupPlacement.startShapeId` and `formationId` (EP lines 1380-1381); encounter step 10b; patrol movement on the Circuit | M1 writes the same id to both fields, so no new saved enum value; step 10b spends one dummy draw per slot; the patrol walks its loop. Tests as in OD-66 and OD-67. No version number fixed: bump at build if the patrol's position is saved | 7 |
| OD-79 | `m2-full-run.md`, M2-17 (lines 279-289) | Add Delivers: "Scavengers as the F1 patrol; Busy, Revel, the Heap and activities; `StealthOpenable` in force (open decisions ruling 7); a `genVersion` bump and the M1-39 goldens re-recorded" | 7 |

---

## 7. Told plainly

1. **Ruling 1 changes almost nothing you will see in M1.** The Vanguard
   starts with both weapon sets full (m1-vertical-slice.md lines
   1088-1089), M1 drops at most one enemy-carried gear item per run, and
   every drop is gathered at fight end. A picked-up weapon is nearly
   always claimed. The pickup preview (OD-8) is the real M1 fix.
2. **The pickup contradiction was loose wording, not a disagreement.**
   It sat in ITEMS's own I-8 row from the first draft and was copied
   into AB and ENM. The Retrieve and pickup difference had no stated
   reason; ruling 1 now gives one.
3. **A dropped staff is claimed under ruling 1.** The staff is category
   Focus in code (`ItemDefinition.cs` line 13), though W line 1682 calls
   it "weapon + focus". This becomes live in M2, so the M2-03 review
   (OD-10) is needed, not optional.
4. **An untrained unit can already put a shield in a weapon set** by
   Retrieve or the party view; no training check runs there. M1-17 must
   close it (OD-9). The Vanguard is trained, so M1 play is unaffected.
5. **Ruling 2 came from the cross-check, not from the roadmap.** Without
   a level shift the lair cannot be filled. One risk stays open until
   M1-22: a level 1 brute at room level 1 fails ENM's own example (ENM
   lines 579-582). If the Mastiff fails there, the lair in floor order 1
   (where it is room 4, at room level 1) cannot reach 14. The fallback is a 13-point lair on those seeds; experience
   is paid per band, so the hero's experience is unchanged. The owner
   picks at M1-22. [M1-22a, 2027-01-01: the lead took the 13-point lair
   under the owner's standing delegation; the owner has not ruled on it.]
6. **Ruling 3 moves a named M2 creature into M1** and changes approved
   staging text in ENM, RS, EP, W and AR. The M1 Whelp has no Help, and
   morale is data only in M1, so K2's "kill the Mastiff and the Whelps
   break" cannot happen. M1 onboarding must not promise it.
7. **No design gives a natural attack a die.** The Whelp's d4 rests on
   the call, put to the client in ruling 3, that natural attacks roll
   like issue gear. The same call sets the Mastiff's claw.
8. **D-05's roadmap row overstated the stakes.** The arena choice does
   not change draw counts or any other room. It changes digests and what
   the validators see. Confidence that M1 terrain values are identical
   either way is medium: it rests on no Den terrain layer being
   authored.
9. **Ruling 5 makes the slice teach no trap vocabulary.** The trap code
   is proven only on fixtures until M2. Forcing the gate makes noise 6, but the
   force point sits at path distance 7 or more from every sleeping
   group's home and every patrol room (FL lines 2096-2098), so in M1 the
   noise reaches no group. Pick, Take time
   and the party-swap roll are fixture-only code.
10. **Nothing in M1 placed locked doors correctly before ruling 5.** LG14
    was not in FL's M1 rule list (FL line 745 against line 2569); OD-41
    adds it. The force-distance check runs after encounters, so it can
    only be tested from M1-31.
11. **Ruling 6 changes the process.** Silence now counts as refusal for
    these owners. Nobody has yet given `maxFightSlots` a value, and
    nobody has written per-socket trap draw counts; the lead writes them,
    with medium confidence in the exact numbers.
12. **Two holds sit outside D-10.** Seven `owed:LE` loot caps and one
    `owed:IR` wand-charges count (`streams.json` lines 619-733) belong in
    the M1-33 plan. They do not move the goldens, but M1-33 will throw if
    they are forgotten. Separately, under D-10 item (5), the HE/Due
    binding proof ships in M1 as a `defect` assert, but M2 sign-off
    stays blocked until it exists (SV line 2003).
13. **Ruling 7 overrides a "settled" line for M1.** EP 6.9's Scavengers
    patrol (CL-10) and RS's Scavengers content test move to M2. The
    `StealthOpenable` floor is not on the waivable list (only its
    ceiling is; EP lines 840-842), so M1 rules it out of force; otherwise V12 would fail on every seed.
14. **Nothing in M1 owned patrol movement.** M1-35 now does (OD-67).
15. **Ruling 8 does not block any M1 draw.** Every row is inert. An
    accidental draw on an inert row fails late (`StageRun.Close`), so
    the M1-33 ledger test is the real guard. `parent.camp` sees 0 entries
    in a one-floor run.
16. **The name list is not truly closed.** The stepped identity's source,
    the trader's label and the bossCard entry reading are owner items.
    A different bossCard reading changes an inert row's shape before M2:
    a hash regeneration, not a draw change.
17. **Ruling 9 keeps a known risk.** Without the hollow Old look, the
    "no lying UI" promise rests on hover age alone, and Old is not inert
    in M1: a Dormant unit can stir on a noise the party never heard. No
    one has checked that a half-height cut-out passes the "Afterimage vs
    unit" greyscale pair. F1 onboarding promises Afterimages "on the map"
    (XI line 835), but out-of-room Afterimages in combat have only hover
    and Inspect in M1.
18. **Version numbers are not fixed here.** The briefs disagreed (two
    claimed the same rules version, one added a save field with no save
    bump). Each building step takes the next number.
19. **The LP deadline still needs LP's word.** Even with the deadline,
    the LP fallback expects LP to confirm on the SV checklist (SV line
    2002), and M1-33's old "phial draws" dependency was never real.
20. **In M1 the Due is the only identity-bearing lootPlan source.**
    fitPremium and the Wax-Key cache are M2 (LE lines 314-315), and the
    armsFloor wave is unconfirmed (LE line 1764).
21. **The combat clutter gate is no reason to drop Short.** Model R at
    8.9% against a 5% target is a pre-M2 sign-off check, not an M1 one
    (XI lines 1128, 1139).
22. **The "one family" argument is softer than it looks.** Only RS's
    Kennel law (RS lines 1965-1966) ties the minions to the brute's
    family; ENM and EP say only that the minions share a family.

---

## 8. Lead calls

These fill gaps the client's answers leave. They were not put to the
client separately; each is marked **(lead's call)** where it appears.

1. The correction of the pickup wording is written into the existing
   I-8 row, not a new ITEMS change row (OD-3).
2. M1-17 owns the shield training gate on moves into a set (OD-9), and
   the M2 pickup review is a precondition of M2-03 (OD-10).
3. `arenaCell` squares outside the Guise are void or wall (1.4; OD-28).
4. `maxFightSlots` is given a value by the ROOM and FL owners by the
   start of M1-30; if they are silent, the lead sets it to the largest
   fight-room count any F1 Blueprint allows (1.6).
5. The lead writes the TL per-socket draw blocks (1.6; OD-50, OD-52).
6. The other SV 4.5 locks get a named owner and a date before M1-39;
   silence leaves the value as now written (1.6; OD-49).
7. The level-shift tint and the Whelp body ship in M1-25 (OD-27); the
   Dormant pose ships in M1-36 (OD-68).
