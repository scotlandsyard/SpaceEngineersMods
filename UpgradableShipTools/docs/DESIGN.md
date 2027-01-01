# Upgradable Ship Tools: design

| | |
|---|---|
| Status | In development, not on the Workshop (2027-01-01). Automated tests pass 14/14 on e4ebed3 (2026-12-26). The dedicated server loads the mod and builds the blocks (checks 1-2). **Not tested in game by a player yet:** the real models, module attachment by hand, and dedicated-server checks 3-8 are all still open |
| Kind | Space Engineers workshop mod (server and client; scripts run on the server) |
| Code | github.com/scotlandsyard/SpaceEngineersMods, folder `UpgradableShipTools`. GPL-3.0 |
| Owner | The Upgradable Ship Tools session. The user signs off on the Workshop upload; tests are scheduled through the orchestrator session |
| Game version checked | 1.211.019 (game code decompiled 2026-12-23) |
| Doc version | 1.0 (2027-01-01): first version, written from the code, block definitions, model pipeline, notes and git history |
| Related | [DECISIONS.md](DECISIONS.md), [TESTING.md](TESTING.md), [CHANGELOG.md](CHANGELOG.md), [README](../README.md) |

---

## 1. Summary
Vanilla ship drills, welders and grinders can't take upgrade modules. This mod adds three large-grid tools that can, with the game's own Speed (Productivity), Yield (Effectiveness) and Power (PowerEfficiency) modules, like refineries and assemblers. Each block is one block longer than the vanilla tool. The back two block spaces carry 8 upgrade ports, like an assembler, so up to four modules fit. Where the game has no per-block setting (drill dig speed, welder/grinder speed and reach), a cheap server-side script does the extra work.

## 2. Scope
**Does**
- Three large-grid blocks: `UST_LargeDrill` (1x1x4), `UST_LargeWelder` (1x1x3), `UST_LargeGrinder` (1x1x3).
- Speed, Yield and Power effects per tool (§9), capped at four modules per type.
- Terminal info line showing the current bonuses.

**Doesn't (non-goals)**
- Small grid: vanilla upgrade modules are large-grid only.
- New components, new modules or new upgrade names. Modded modules that use the vanilla upgrade names count as their share of a vanilla module.
- Particles or sound for the extra reach.
- A faction reputation hit for grinding in the extra reach (vanilla applies one in normal reach).

## 3. Requirements
### Functional
| ID | Requirement | Status |
|---|---|---|
| F1 | Three tool blocks with 8 `detector_upgrade` ports on the back two spaces | Done, automated test passes; not checked by hand |
| F2 | Speed: +25% work speed per module (drill cutting, weld, grind) | Done, automated tests pass |
| F3 | Yield: drill +15% ore per module; welder/grinder +25% reach per module | Done, automated tests pass |
| F4 | Power: x0.8 power per module; Speed +50% and Yield +30% power per module | Done, automated tests pass |
| F5 | At most 4 steps per type | Done |
| F6 | Extra welding never turns a block functional (block/PCU limit check stays vanilla) | Done, automated test passes |
| F7 | Safe zones are respected over the full upgraded reach | Done, not tested |
| F8 | Blocks in the vanilla Tools category and the shared "SIC" G-menu category | Done, not checked by hand |
| F9 | SIC badge (back face) and lettering (front band) on the models | Done, not seen in game |

### Non-functional
- **Performance:** no per-frame scans. The script reacts to `OnUpgradeValuesChanged`. A tool with no Speed or Yield module runs no update after load. An upgraded tool runs every 10 frames, and only while it is on (§5).
- **Multiplayer:** all extra work runs on the server (`Session.IsServer`). Clients get the results through normal game sync (voxel cuts, block integrity, inventory). There are no network messages of its own.
- **Fairness:** balance is like vanilla upgrades on production blocks. 4 modules give double speed, and every upgrade costs power.
- **Compatibility:** mods that use the same upgrade names work. Not checked with other ship-tool mods.
- **Safety of player data:** no saved data of its own. It doesn't change Custom Data; it only reads the offline test line.

## 4. Constraints and environment
- Mod scripts must pass the ModAPI whitelist. The csproj only checks that the scripts compile (C# 6). The whitelist check happens on world load (in the game log).
- Drill dig speed is hardcoded (one cut per 90 frames). Welder/grinder speed comes from world settings, and the sensor radius is a private field from the definition. So these effects need script workarounds (§9).
- Models come from Keen's ModSDK vanilla FBX files (non-Reskin only, because Reskin content is DLC).
- Server use: the admins add the mod to a world. It is not to be used on The Destiny Universe until its admins approve it.

## 5. Architecture
```mermaid
flowchart LR
  Modules[Upgrade modules] -->|UpgradeValues| Tool[Tool block]
  Tool -->|OnUpgradeValuesChanged| Logic[ToolLogic]
  Logic -->|power, drill yield| Game[Vanilla block settings]
  Logic -->|every 10 frames, server, tool on| Extra[Extra cuts / weld / grind]
  Extra -->|sync like vanilla| Clients
```

### Components
| File / class | Job |
|---|---|
| `Data/Scripts/UpgradableShipTools/Rules.cs` | Numbers and step maths. Converts upgrade values into steps (divides by `PortsPerModule` = 2, clamps to `MaxSteps` = 4) |
| `ToolLogic.cs` | Base GameLogic: registers the upgrade names, recomputes on change, sets power, writes the info line, reads the offline `UST-Test:` line, and turns the 10-frame update on or off |
| `DrillLogic.cs` | Drill yield (`DrillHarvestMultiplier`), and extra cuts for Speed |
| `ShipToolLogic.cs` | Shared welder/grinder sphere search, normal vs upgraded reach, and the safe-zone check |
| `WelderGrinderLogic.cs` | `WelderLogic` (`IncreaseMountLevel`, pulls parts from the welder inventory) and `GrinderLogic` (`DecreaseMountLevel`, pushes parts to the inventory, raises damage events) |
| `Data/CubeBlocks_UpgradableShipTools.sbc` | Block definitions |
| `Data/BlockCategories_UpgradableShipTools.sbc` | Tools category entries and the shared SIC category |
| `ModelSource/` | Model build pipeline (§10) |
| `Stage-Mod.ps1` | Copies Data, Models, Textures (and thumb.jpg) to the game's local Mods folder |

### Game hooks
- `Block.OnUpgradeValuesChanged` and `Block.AppendingCustomInfo`: subscribed in `UpdateOnceBeforeFrame` and unsubscribed in `Close`.
- Upgrade names are registered with `AddUpgradeValue` in init, so vanilla modules attach as compatible.
- No Harmony, no reflection in the mod scripts, no messages to other mods.

### Data flow and timing
- On an upgrade change: recompute the steps, then power (`ResourceSink` max input; the drill's `PowerConsumptionMultiplier` setter squares its value, so the script passes the square root) and drill yield.
- Every 10 frames (server only, only while on and with Speed or Yield steps):
  - Drill: collects pending extra cuts and fires them halfway between vanilla cuts.
  - Welder/grinder: one sphere query. Extra work inside normal reach, full work between normal and upgraded reach.
- Every 100 frames, offline worlds only: polls the Custom Data test line. Offline, `CustomDataChanged` never fires, so it has to poll.

## 6. User interface and commands
- No windows or chat commands. The terminal info shows `Upgrades (8 ports)` and the current bonuses (e.g. `Speed: +25%`).
- Offline test line in Custom Data: `UST-Test: speed=2 yield=2 power=2`. It acts as if that many modules were attached (clamped to 4) and only works in offline worlds.

## 7. Configuration and save formats
- No config files and no saved data. The modules' own upgrade values live in the save, as vanilla.
- `UST-Test:` line (above): ignored online. Bad values are read as 0.

## 8. Network, server and platform impact
- No network messages of its own. Voxel cuts, block integrity and inventory changes sync as vanilla.
- Server cost:
  - Drill with Speed: one small voxel read plus one cut every few seconds, while it is on and touching rock.
  - Welder/grinder with Speed or Yield: one sphere query every 10 frames while on, about what the vanilla tool already does.
  - Idle Torch test server with the mod: about 16% of one core and 680 MB (2026-12-26, whole server, not the mod alone).
- Admins see normal block activity. Grinding raises the damage system's Before/After events, so protection mods still see it.
- No outside network use, and no files written.

## 9. Key flows
### Drill speed
With Speed steps, `pending += 0.25 x steps` each vanilla cycle. When it reaches 1, the script makes an extra cut of the same sphere (voxel read, `CutOutShape`), adds the matching ore (vanilla ratio, world harvest setting, our Yield), and phases the cut between vanilla cuts. Only rock that's still there is removed, so a parked drill gets nothing extra. A full inventory skips the cut.

### Welder/grinder speed and reach
- Base sensor radius: welder 2.5 m (vanilla 2.26), grinder 1.6 m (vanilla 1.4).
- Yield makes the reach x(1 + 0.25 x steps).
- Inside normal reach: extra weld or grind by the Speed share.
- Between normal and upgraded reach: full work.
- Welding stops just short of functional. Projections are not started, and no more parts are pulled than are missing.
- The normal-reach check uses the block's own box, not a turned grid's world AABB (fixed in 73d5c60).

### Load and unload
Init registers the upgrade names; the first update subscribes to events and recomputes. `Close` unsubscribes. Offline, the test line is read at load and then every 100 frames.

## 10. Build, run, release
**Prerequisites**
- Space Engineers (Steam); the scripts reference its `Bin64`. Set the `Bin64` MSBuild property if the game isn't at the default Steam path.
- .NET SDK (for the compile check and MwmWrap).
- Space Engineers ModSDK (Steam tool).
- Blender 5.3. Portable is fine; pass `-Blender <path to blender.exe>` if it's not at the script's default.

**Compile check**
`dotnet build -c Release` in `Source/`. Expect 0 warnings, 0 errors. This is not the whitelist check; that's the game log on world load.

**Models** (only when the model source changes; the built models are committed)
- Run `powershell -ExecutionPolicy Bypass -File ModelSource/Build-Models.ps1`.
  - Options: `-Tools welder,grinder,drill`, `-Renders`, `-OutDir <folder>`, `-Blender <exe>`, `-Sdk <ModSDK folder>`.
- What it does:
  1. Sets up MwmBuilder from the ModSDK and builds `MwmWrap`. It initialises the VRage platform before calling MwmBuilder; the idea came from this repo's Compressed Hydrogen model pipeline.
  2. Writes the `UST_SIC` material.
  3. Runs `build_ust.py` in headless Blender for each tool.
  4. Copies the drill head and grinder disk subparts unchanged.
  5. Runs MwmBuilder into `Models/UST/`.
- Non-fatal MwmBuilder messages it ignores: "does not exist", "degenerated triangle", "has no diffuse texture", "already defined in the processor".
- MwmBuilder placement quirk: the root mesh keeps its geometric offset but not its node translation, and children lose the root's geometric offset. `build_ust.py` emulates this, so always check bounding boxes after changing it.
- The SIC textures in `Textures/Models/UST/` were made with Compressed Hydrogen's `Build-Logo.ps1 -OutDir`. They're committed; rerun that only to change the logo.
- Restart the game fully after new models, because it caches models.

**Local test**
Run `Stage-Mod.ps1`, then load a world with the mod from the local Mods list. Automated tests and dedicated-server checks go through the orchestrator session (TESTING.md).

**Release** (only after the user has seen it work in game and says so)
1. `Stage-Mod.ps1`.
2. In game: Mods, publish from the local copy. The game writes `modinfo.sbmi` (it holds the publisher's Steam ID). **Never commit it.** Keep a private copy so later updates go to the same item.
3. Add thumb.jpg first (not made yet).
4. Update CHANGELOG.md and the repo's mod table (through the orchestrator).

## 11. Known limits and risks
| Limit / risk | Effect | Mitigation or plan |
|---|---|---|
| No collision model | The block collides as a box | Add an hkt collision later |
| No terminal (F) dummy | F-to-open may not work on the block | Add a terminal dummy later |
| Vanilla icons | G-menu looks like vanilla tools; "Resource not found" on servers without Textures | Custom icons later |
| No thumb.jpg | Workshop item has no picture | Make one before upload |
| Drill extra cuts edit voxels | More voxel sync traffic while drilling with Speed | Same size as vanilla cuts, at most +100% |
| Extra reach has no effects | Work happens silently past the vanilla reach | Parked |
| Untested by a player | Models, ports and branding may look or fit wrong | In-game look next |

## 12. Open questions and roadmap
- Next: the user's in-game look, then dedicated-server checks 3-8 with real modules, then Workshop upload on the user's OK.
- Later: collision, terminal dummy, icons, thumb.jpg, the repo README table row.
- TDU only after its admins approve.

## Appendices
### Game code findings (1.211.019, 2026-12-23)
- Any block with `detector_upgrade` dummies gets ports (`MyUpgradableBlockComponent`). Modules attach if the block registered the upgrade name.
- The game applies a module's upgrade value once per connected port. A large module has 2 ports, so the raw value is divided by 2 (found by an automated test on 2026-12-26).
- Drill: `DrillHarvestMultiplier` and `PowerConsumptionMultiplier` are settable per block (the latter's setter squares the value). Cuts are every 90 frames, hardcoded.
- Welder/grinder: no per-block speed or radius setting.
- Vanilla sizes: large drill 1x1x3, welder/grinder 1x1x2. A large upgrade module is 1x1x2 with 2 ports. The assembler has 8 port dummies, scale 0.536.

### Prior art
- Tiered Ship Tools (workshop 776706275): upgrade chips for welders and grinders, about 10 years old. It gave the idea; no code or assets from it are used.
- Adjustable Drills (3857962593): drill yield slider, no modules.
- Upgrade-module mods 471051380, 772348679, 2783850623 target production blocks, thrusters and gyros only.

### Original request
The user's idea (2026-12-23): ship drills, welders and grinders that take the game's own upgrade modules, with bigger blocks so the modules fit.
