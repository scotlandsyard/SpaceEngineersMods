# Economy Mod: decisions

One short record per real decision. Newest at the bottom; never delete one. A reversed decision gets a new record, and the old one is marked "Superseded by D-n".

---

## D-1: A server-side workshop mod with per-world config switches
- **Date / by:** 2026-12-26, project owner
- **Status:** Accepted
- **Context:** servers with the economy off and hand-placed stores get no contracts at all.
- **Options:** 1. per-block toggles; 2. one config file per world (Off / HandPlaced / Random / Both).
- **Decision:** 2.
- **Why:** one place for the admin to set it; the server stays the authority.
- **Consequences:** every feature gets an `EconomyMod.ini` switch.

## D-2: Work next to Judge's Job Board, with an optional export, no dependency
- **Date / by:** 2026-12-27, project owner
- **Status:** Accepted
- **Context:** Judge's Job Board is already used on servers this mod targets.
- **Options:** 1. run side by side; 2. export jobs in its Custom Data format; 3. ask its author for a mod-message API; 4. one shared price table.
- **Decision:** 1 and 2 now, 4 planned (D-3), 3 later.
- **Why:** useful at once without depending on another mod or its author.
- **Consequences:** own channel and command names; export only writes empty or own boards.

## D-3: One shared price table for all payouts
- **Date / by:** 2026-12-27, project owner
- **Status:** Accepted
- **Context:** contracts and Job Board exports need consistent pays.
- **Decision:** `[Prices]` overrides, otherwise the game's minimal price; every pay is derived from it.
- **Consequences:** later dynamic pricing (M8) feeds the same table.

## D-4: Keep formats close to Judge's Job Board and Simple Store
- **Date / by:** 2026-12-27, project owner ("keep formatting about the same")
- **Status:** Accepted
- **Decision:** INI with `;` notes, the same key names where they overlap (Needs, Pays, CooldownHours, Claims).
- **Why:** admins already know those formats.

## D-5: Funding default SimpleStore, option OwnerBudget
- **Date / by:** 2026-12-27, project owner, after the session read how Simple Store handles money
- **Status:** Accepted
- **Context:** player-made contracts take the reward from the block owner; NPC owners usually have no money.
- **Options:** 1. like Simple Store: top up NPC owners so only finished contracts create money; 2. the owner's real balance; 3. always create new money.
- **Decision:** 1 by default, 2 as an option.
- **Why:** works on any server out of the box; admins who run a funded NPC economy can switch.
- **Consequences:** a refund-credit ledger so abandoned contracts don't create money twice; player owners are never topped up.

## D-6: A grid editor for admins and faction leaders, terminal panel first
- **Date / by:** 2026-12-27, project owner
- **Status:** Accepted (planned, M6)
- **Decision:** one editor for all stores and contracts on a grid; admins any grid, faction leaders their own faction's grids; v1 in the terminal panel, `MyModScreen` windows later.
- **Consequences:** every edit validated on the server, previewed, logged and undoable.

## D-7: The separate store reader and editor project stays shelved, may be folded in
- **Date / by:** 2026-12-27, project owner
- **Status:** Accepted

## D-8: Cap all acquisition pays at 75% of the cheapest store offer
- **Date / by:** 2026-12-30, session; hand-placed cap added after the owner was told all pays were capped
- **Status:** Accepted
- **Context:** a pay above what a store charges lets players buy items and hand them straight in for profit. Pays written by hand or by an AI chat can be anything.
- **Decision:** per-item cap `StoreCapPercent` (75, following Judge's Job Board's own guidance) on random, Job Board and (switchable with `CapHandPlacedPays`) hand-placed and questline acquisitions.
- **Consequences:** items no store sells have no cap beyond the multiplier (risk R6).

## D-9: Questlines server-wide first, per-player later, then the form
- **Date / by:** 2026-12-30, project owner
- **Status:** Accepted
- **Decision:** server-wide questlines now; per-player ones planned (M7) with shared text, not unique per player.

## D-10: The questline form is a standalone web page; AI chats are used outside the game
- **Date / by:** 2026-12-30, session
- **Status:** Accepted
- **Context:** the owner asked for AI-written questlines without an API.
- **Why:** mods can't call web APIs; a page that builds the prompt and checks the answer keeps the mod simple.
- **Consequences:** the form can't know server prices; the mod's cap (D-8) protects against high pays.

## D-11: Proper design documentation for this project
- **Date / by:** 2026-12-30, project owner; split into `docs/` 2027-01-01
- **Status:** Accepted
- **Decision:** DESIGN, DECISIONS, TESTING and CHANGELOG in `docs/`, updated in the same commit as the code.

## D-12: Branding for any future models
- **Date / by:** 2026-12-26, project owner (for all their mods)
- **Status:** Accepted
- **Decision:** any blocks or models this mod adds carry the "SIC" faction branding; placement proposed first.
- **Consequences:** none yet: the mod has no models.
