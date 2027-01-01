# Economy Mod: changelog

Newest first. Not released yet; every entry below is untested in game.

## Unreleased
**2027-01-01**
- Fixed: with the economy off, most items had no base price, so no random contracts or Job Board jobs were made. Prices now come from the item's blueprint when its definition has none, the way the game works them out.
- Fixed: an unknown item in `Needs` or `Items` was taken as some other item; it is now refused with a log line.
- New: a log line when an acquisition contract's block has no conveyor-connected cargo container, because players can't hand in there.
- Fixed: a finished hand-placed or random contract was counted as failed and its reward credited back to the owner, so the next contract could be posted without funding (found while writing the automated tests).

**2026-12-30, 5c96902 and 5aea8d6**
- New: questline builder form (`Tools/questline-builder.html`): write or import a questline, check it, build a prompt for an AI chat, copy the Custom Data text.
- New: hand-placed and questline acquisition pays are capped at the store cap too (`CapHandPlacedPays`, on by default), with a log line when a pay is lowered.

**2026-12-30, 6490ed2**
- New: server-wide questlines (`[Questline: name]` and `[Step: name N]`), with chat announcements, quick step advance, cooldown and repeat; `/econ quests`, `/econ quest reset`.

**2026-12-30, d766992**
- New: `/econ jobboard [write [force]]` exports jobs in Judge's Job Board format.
- New: one shared price table (`[Prices]`), with each item's pay capped at a percentage of the cheapest store offer (`StoreCapPercent`, 75).

**2026-12-27, a2b2bd6**
- New: first build. `EconomyMod.ini` per world; hand-placed and random acquisition and hauling contracts on tagged contract blocks with the economy off; SimpleStore or OwnerBudget funding; cleanup of stale contracts; `/econ status | reload | refresh | clear`.
