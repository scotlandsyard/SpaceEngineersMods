# Upgradable Ship Tools: decisions

One short record per real decision. Newest at the bottom, and never delete one.

---

## D-1: New, longer blocks with a rear section for the ports
- **Date / by:** 2026-12-23, user
- **Status:** Accepted, refined by D-5
- **Context:** Vanilla ship tools have no upgrade ports, and modules need a face to mount on.
- **Options:** 1. ports on a vanilla-sized block; 2. a rear section added behind the vanilla tool.
- **Decision:** option 2. Drill 1x1x4, welder and grinder 1x1x3, large grid only. The name stays "Upgradable Ship Tools".
- **Why:** there's room for the modules, and vanilla modules are large-grid only.
- **Consequences:** new models are needed; no small-grid versions.

## D-2: Script workarounds for all three effects the game can't set per block
- **Date / by:** 2026-12-23, user ("all three in the first version")
- **Status:** Accepted
- **Context:** Decompiled code (1.211.019) showed that drill dig speed, welder/grinder speed and sensor reach have no per-block setting.
- **Decision:** server-side GameLogic does the extra drill cuts, the extra weld/grind, and the work in the extended reach.
- **Why:** the user wanted every "no" turned into a "yes".
- **Consequences:** server cost only while an upgraded tool is on (DESIGN §8). Fairness rules: no functional step, no projections, damage events, safe zones.

## D-3: Tests run through the orchestrator
- **Date / by:** 2026-12-24, user
- **Status:** Accepted
- **Decision:** the mod session writes the automated tests; the orchestrator session schedules and runs them and the dedicated-server checks.

## D-4: No server-side test switch; dedicated-server checks wait for real modules
- **Date / by:** 2026-12-26, user
- **Status:** Accepted
- **Context:** The `UST-Test:` Custom Data line is offline-only by design, so dedicated-server checks 3-8 couldn't use it.
- **Decision:** don't add a server switch; run those checks with real modules once the models are in.
- **Why:** a switch that sets bonuses on a server would be a cheat path.

## D-5: Scripted models, 8 ports on the back two spaces
- **Date / by:** 2026-12-26, user ("you can build the models by script"; "add one block size to the back of the vanilla tool and then have the ports on the back 2 block spaces")
- **Status:** Accepted
- **Options:** 1. hand-made models in Blender with SEUT; 2. scripted from the ModSDK vanilla FBX files.
- **Decision:** option 2. There are 2 ports on each of the 4 sides of the back two spaces, like the assembler (8 per tool).
- **Why:** the user isn't a modeller, and a script can be rebuilt by any session.
- **Consequences:** the ModelSource pipeline. It has to emulate MwmBuilder's placement quirk (DESIGN §10).

## D-6: Keep the per-module bonus; cap at four modules
- **Date / by:** 2026-12-26, user
- **Status:** Accepted
- **Context:** 8 ports fit four 2-port modules, twice the old cap of 2.
- **Decision:** the bonus per module is unchanged, and `MaxSteps` = 4, so four modules give double.

## D-7: One module is one step (divide by ports per module)
- **Date / by:** 2026-12-26, session, after an automated test
- **Status:** Accepted
- **Context:** One Speed module showed +50%, because the game applies a module's value once per connected port.
- **Decision:** divide the raw upgrade value by `PortsPerModule` = 2 (e4ebed3).
- **Consequences:** modded modules with a different port count count as their share.

## D-8: SIC branding and category
- **Date / by:** 2026-12-26, user (via the orchestrator, and directly for the placement)
- **Status:** Accepted
- **Decision:**
  - The round badge and the armored "SIC" wordmark, with material `UST_SIC` (ALPHA_MASKED, cyan glow).
  - Badge on the back face, lettering on the front band.
  - The blocks also go in the shared "SIC" G-menu category (Name `Section0_Position0_SIC`, same in every one of our mods).
