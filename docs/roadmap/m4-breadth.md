# M4 Breadth

**Question it answers:** Is every run different? (MAIN 9)

**Scope:** species; multiclassing (only once single-class paths are fun,
MAIN 4.5); item curses and Maladies; the Inverted Cathedral and the
Waking City; larger theme pools; third kit variants; charm breadth;
balance passes with the simulator.

**Sign-off checklist:** SV 7 "M4 and Later".

M4 is the thinnest milestone in the designs. These steps are placeholders
in build order and will be rewritten after M3-END.

---

### M4-01 Species

**Goal:** Heroes choose a species, carried in `GenInputs`.

**Implements:** CL-11; SV 7 M4 (species in `GenInputs`).

**Depends on:** M3-END.

**Done when:** [ ] the CL-11 copy-registry checks pass for every
species trait; species is part of the floor generation identity
(`GenInputs` digest changes with species, test).

### M4-02 Multiclassing

**Goal:** A hero can multiclass within the dip guards.

**Implements:** CL 7.7, CL-8; AB 6.5; SM 5.5; HR-34.

**Depends on:** M4-01; decision D-40 (model (a) or (b), CL 7.7).

Carried from M1-19c: `chassisOnly` on the kit record (SK 9.1), refused at
load until then.

**Done when:** [ ] dip guards 1–8 hold; `HealUpcastByClassSlots`
passes; the multiclass precision report is produced.

### M4-03 Curses and Maladies

**Goal:** Cursed items, Clinging and Maladies ship.

**Implements:** LE 8.5; HL 4.2, 4.3; HL-15 to HL-20, HL-29; EV-43.

**Depends on:** M4-02; the conditions owner's budget reading (else
Later).

**Done when:** [ ] V14 (m), V22 (d), (g), (k), (m) pass;
`CursedTakeRate` 20–60%; `MaladyDeathShare` ≤ +2 pp.

### M4-04 Content breadth

**Goal:** Theme pools of 3–4 per tier, the Cathedral and the Waking
City, third kit variants and the M4 charm families.

**Implements:** RS (M4 rows); BR (Waking City); EP (Cathedral roster);
CMP 12; SK (third variant); CA (M4 families); LP-34.

**Depends on:** M4-03.

**Done when:** [ ] Cathedral validators and rows pass; every new record
passes its content suite.

### M4-END Sign-off and playtest

**Done when:**
- [ ] SV 7 "M4" rows ticked (Cathedral rows; tuning-only rows; species
  in `GenInputs`; V5 prefix policy).
- [ ] The M4 playtest answers "is every run different?", recorded in
  `docs/`.

---

## Later (not scheduled)

Recorded so nobody builds them early: daily seeds; the trader; `pledge`;
leaderboards; Oaths; share codes with heirlooms; multi-square bosses;
the Rival Party; Peril 4–5; the Clear Key; units blocking sight; the 69
Later conditions; multi-grabs (a holder with more than one grapple) and
with them a holder's multi-grapple drag (M1-14a owner ruling 5: one
grapple per holder until then); the tower shield and its Interpose,
which reads `IsStrainedBy` (AR 10.2 and 7.1; M1-17c lead's call 21) and
on a soldier is the role's Interpose (AR 10.3; carried from M1-17e);
Disarmed, and with it a monster's `improvised` attack at −30% (ENM 15.5;
W 13, 16); the rust rule (AR 9.4), which reads `metal` on a monster's
natural armour. `MonstersKind` refuses both fields by name until then
(carried from M1-22a).
Sources: SV 7 "Later" and each design's staging table.

A Later item that owns a test or an open decision gets an entry below,
so the obligation has an owner when the item is scheduled. Each entry
gives its name, what it owns, and its Done-when.

### Bolstered (temporary HP; DH 14)

**Owns:** [D-17](README.md#open-decisions) (see the
[M1-10 rulings record](../superpowers/specs/2026-11-27-m1-10-rulings-design.md) 1).

**Precondition:** the DH owner has ruled on the three D-17 questions:
(a) whether the mixed-event check should be independent of part order,
where temporary HP absorbs the parts after any halving by a save (D-22,
[M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1.6);
(b) whether it counts temporary HP; (c) what the combat log shows for an
absorbed and clamped hit.

Carried from M1-20d (final review, BK-1): the off-turn policy `ifKills`
compares the hit's damage with the target's HP alone
(`Resolution.CouldKill`). A target with temporary HP would make it spend
a Technique on a kill that cannot happen, and no test would fail. A step
that adds another layer of HP before this entry is scheduled takes this
line with it.

**Done when:**
- [ ] HP 5, temporary HP 3, an undetected trap deals 10: temporary HP
  absorbs 3, so the total after absorption is 7; the floor clamps it to
  temporary HP 0 and HP 1; `DamageClamped{undetectedTrap}` is emitted;
  the save chain is not reached; the combat log reads as the DH owner
  ruled under (c).
- [ ] The danger band counts temporary HP: death chance and Deadly are
  judged against current HP + temporary HP (DH 17.3).
- [ ] `ifKills` counts temporary HP: a hit that cannot kill through it
  pays for no charge (test; carried from M1-20d).
