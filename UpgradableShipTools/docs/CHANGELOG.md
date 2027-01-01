# Upgradable Ship Tools: changelog

Newest first. Not released yet. These are development milestones in the repo.

## Unreleased
**New**
- Real models (5647c4c, 2026-12-26):
  - 8 upgrade ports on the back two block spaces, so up to four modules fit;
  - the SIC badge and lettering;
  - build stages.
- The blocks are in the shared "SIC" G-menu category (c2613be, b34d914).
- Large-grid drill, welder and grinder that take Speed, Yield and Power modules (17240c5, 2026-12-23).

**Changed**
- The cap is four modules per type, with the same bonus per module (2b2ede5).

**Fixed**
- One module counted twice, because the game applies it once per port (e4ebed3).
- Grinder extended reach did nothing on turned grids (73d5c60).
- Drill extra cuts fired on the same frame as vanilla cuts; the drill power multiplier was squared (9c74783).

**Notes:** not tested in game by a player yet. Not on the Workshop.
