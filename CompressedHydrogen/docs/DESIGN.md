# Compressed Hydrogen: design

| | |
|---|---|
| Status | Released 1.0 (2026-12-29) on the Steam Workshop. Automated tests pass on both versions (18/18, 2026-12-26). Not tested: multiplayer / dedicated server, the console terminal pad (F key) |
| Kind | Server/world mod (workshop mod, ModAPI scripts + definitions + custom models). Space Engineers |
| Code | SpaceEngineersMods repo, folder `CompressedHydrogen/`. MIT ("Scotlandsyard and contributors"); the rest of the repo is GPL-3.0 |
| Owner | The Compressed Hydrogen session; the user signs off on and publishes every release from their own Steam account |
| Game version checked | build 1211017 (Warfare 3 update), game code checked 2026-11-17; last test run 2026-12-26 |
| Doc version | 1.0 (2027-01-01): first version, written from the code, notes, test results and git history |
| Related | Workshop: Vanilla [3865140288](https://steamcommunity.com/sharedfiles/filedetails/?id=3865140288), TDU [3865141636](https://steamcommunity.com/sharedfiles/filedetails/?id=3865141636). Dependency of the TDU version: [TDU Server Mod Pack v2](https://steamcommunity.com/sharedfiles/filedetails/?id=3730259538). Mod README: [../README.md](../README.md) |

---

## 1. Summary
Compressed Hydrogen adds a way to store three times as much hydrogen in the same space. A large-grid **Hydrogen Compressor** turns hydrogen (plus a little extra gas, ice and 1 GW of power) into a new gas, High Pressure Hydrogen. Small-grid **High Pressure Tanks** hold 45,000 L of it, and a **High Pressure Valve** turns it back into normal hydrogen for thrusters and engines, 1 L for 1 L. It is for Survival players who want long-range small ships, and for server admins who want to tune that trade-off per world.

A player on The Destiny Universe (TDU) server started the mod as a prototype (build b5eb90c, 2026-11-12) and handed it over on 2026-11-14. It was finished, branded SIC (Scotland Industrial Corporation) and released with the original author's agreement under MIT.

## 2. Scope
**Does**
- Three blocks: compressor (LG 2x2x3), HP tank (SG 2x2x1), valve (SG 1x1x2).
- One new gas, `GasProperties/HighPressureHydrogen`.
- Two versions from one code base: Vanilla (no other mods, oxygen as the extra gas) and TDU (needs TDU Server Mod Pack v2, Caisirium as the extra gas).
- A per-world settings file for admins; block descriptions follow it.
- A "Compressor Status" LCD script on the compressor's console.

**Doesn't (non-goals)**
- Thrusters never burn HP gas directly; it always goes through a valve (keeps vanilla thrusters untouched).
- No large-grid HP tank or valve, no small-grid compressor (proposed 2026-12-26 and declined by the user).
- No saving of gas "owed" across a world reload (dropped 2026-12-28, see DECISIONS D-9).

## 3. Requirements
### Functional
| ID | Requirement | Status |
|---|---|---|
| F1 | Compressor produces HP gas only while hydrogen, the extra gas, ice and its full power are available | Done |
| F2 | Compressor draws hydrogen and extra gas in proportion to the HP gas it actually produced | Done |
| F3 | HP tank stores 45,000 L (3x the vanilla small hydrogen tank) and explodes harder when full | Done |
| F4 | Valve supplies up to 1,000 L/s of hydrogen from conveyor-connected HP tanks; takes no gas in, doesn't leak or explode | Done |
| F5 | HUD hydrogen gauge shows the HP reserve through the valve and doesn't fluctuate | Done |
| F6 | Only working, conveyor-connected, non-Stockpile tanks are used; valves never count as a hydrogen source | Done |
| F7 | Admin settings file per world, synced to clients, applied to the block definitions; block descriptions show the values in use | Done (multiplayer sync not tested) |
| F8 | Vanilla and TDU versions with the same block subtypes, so blueprints carry over | Done |
| F9 | Status LCD script and terminal info with a status line | Done |
| F10 | Console terminal pad opens the control panel with F | Open: hand test pending |
| F11 | SIC badge and wordmark on the models; blocks in the shared "SIC" G-menu category | Done |

### Non-functional
- **Performance:** game logic runs every 10th frame (compressor output is added up every frame on the server, see §5). Tank lists are rebuilt every 10 Update10 steps (~1.7 s). Players' PCs also run the tank search, only to show terminal/LCD text (known limit, §11).
- **Multiplayer:** gas moves on the server only (`ChangeFilledRatio(x, true)`, the same path vanilla tanks use), and clients receive the fill levels. Settings reach clients through a world variable. Reviewed against the game code, not tested on a server.
- **Fairness:** no information or ability beyond vanilla; a balance change (bigger tanks, new fuel path), which is why TDU use needs the admins' OK.
- **Compatibility:** Windows client and dedicated server. Never load both versions in one world (same subtypes). The TDU version needs TDU Server Mod Pack v2.
- **Safety of player data:** writes only its own settings file in the world's mod storage.

## 4. Constraints and environment
- ModAPI script whitelist, C# 6. `Source/CompressedHydrogen.csproj` is a compile check only; it does not check the whitelist.
- Vanilla gas tanks cap output at 5 % of capacity per second and take gas from any source; the valve script replaces both.
- The gas generator block type asks only for standby power while idle, so the script must check full power itself (§9.1).
- Model changes need a full game restart to show on placed blocks; a world reload keeps the old model in memory.
- TDU only runs admin-approved content. The TDU version waits for that approval.

## 5. Architecture
```mermaid
flowchart LR
  H2[Hydrogen tanks] --> C
  X[Oxygen or Caisirium tanks] --> C
  Ice[Ice + 1 GW] --> C[Hydrogen Compressor<br/>CH_Compressor]
  C -->|HP gas| T[High Pressure Tanks]
  T --> V[High Pressure Valve<br/>CH_Valve]
  V -->|hydrogen| Th[Thrusters / engines]
  S[CH_Session<br/>CompressedHydrogen.xml] -.settings.-> C
  S -.settings.-> T
  S -.settings.-> V
```

### Components
| File / class | Job |
|---|---|
| `Data/CH_CubeBlocks.sbc` | Block definitions (compressor = `OxygenGenerator`, tank and valve = `OxygenTank`) |
| `Data/CH_GasProperties.sbc` | The `HighPressureHydrogen` gas |
| `Data/CH_Categories.sbc` | G-menu categories "Compressed Hydrogen" and "SIC"; block variant group "High Pressure Tank and Valve" |
| `CH_Compressor.cs` | Compressor game logic: output cap, charging, power check, status, fan spin |
| `CH_Valve.cs` | Valve game logic: mirrors the HP fill level, measures what thrusters draw, takes it from the HP tanks |
| `CH_Tanks.cs` | Finds conveyor-connected usable tanks of a gas; sums, capacity, draws (server only) |
| `CH_Settings.cs` | Admin values, defaults, clamping, help text |
| `CH_Session.cs` | Loads/writes the settings file, shares it via a world variable, applies it to definitions and descriptions |
| `CH_StatusScreen.cs` | LCD script `CH_CompressorStatus` |
| `CH_Config.cs` | Subtype names and fixed values |
| `Variants/<TDU\|Vanilla>/.../CH_Variant.cs` | Extra gas name, id and default ratio per version |
| `Stage-Mod.ps1` | Builds one version into the game's local Mods folder |

### Game hooks
- `MyGameLogicComponent` on the compressor (`MyObjectBuilder_OxygenGenerator`, `CH_HydrogenCompressor`) and valve (`MyObjectBuilder_OxygenTank`, `CH_HighPressureValveInline`).
- `MySessionComponentBase` `CH_Session` (no updates; work in `LoadData`).
- LCD script via `MyTSSCommon`.
- No Harmony, no reflection, no messages to other mods.

### Data flow and timing
- **Every frame (server):** the compressor adds up `CurrentOutputByType(HighPressureHydrogen)`.
- **Every 10th frame:** compressor caps output (`SetMaxOutputByType`) to what the tanks and power allow, charges hydrogen and extra gas for the output since the last step; valve syncs its fill ratio and takes what was drawn from the HP tanks.
- **Every ~1.7 s:** tank lists are rebuilt.
- **World load:** settings are read and applied before any block is created.

## 6. User interface and commands
- G menu: blocks under "Compressed Hydrogen" and "SIC". The tank and valve share one toolbar variant group; the compressor has its own slot.
- Compressor terminal info: a "-- Compressed Hydrogen --" block with `Status:` (Starting, Damaged, Off, No hydrogen, No Oxygen / No Caisirium, No power / no ice, Compressing, Ready, Waiting).
- Compressor console LCD: default content "Compressor Status" (status, output, HP reserve, hydrogen, extra gas, ice). An unused screen is switched back to it on load.
- No chat commands or hotkeys. Player-facing text: the Workshop description ([../Workshop.md](../Workshop.md)) and the README.

## 7. Configuration and save formats
**`CompressedHydrogen.xml`**, in the world's mod storage (`<World>\Storage\<mod folder>\`). Written with defaults and a help comment on first load. Read on every server/offline load, clamped (each change logged as `CompressedHydrogen: ...`), then stored in the world variable `CompressedHydrogen.Settings` for clients. A broken file is left unchanged and the defaults are used.

| Setting | Default | Meaning |
|---|---|---|
| HydrogenPerHP | 1.0 | L of hydrogen per L of HP gas (and what the valve gives back) |
| AdditivePerHP | 0.1 Vanilla / 0.02 TDU | L of extra gas per L of HP gas; 0 = not needed |
| ValveMaxLitersPerSecond | 1000 | max hydrogen per valve per second |
| CompressorIcePerSecond | 10 | kg ice/s |
| CompressorIceToGasRatio | 50 | L HP gas per kg ice (output = 500 L/s) |
| CompressorPowerMW | 1000 | MW while compressing |
| TankCapacityLiters | 45000 | HP tank capacity (tanks keep their fill %) |
| TankExplosionMaxRadius | 5 | m, full tank |
| TankExplosionDamagePerLiter | 0.0003 | damage per L stored |
| TankLeakPercent | 0.025 | leak speed when damaged |

Applied to definitions: compressor `IceConsumptionPerSecond`, `OperationalPowerConsumption`, `IceToGasRatio`; tank `Capacity`, `GasExplosionNeededVolumeToReachMaxRadius` (= capacity), `GasExplosionMaxRadius`, `GasExplosionDamageMultiplier`, `LeakPercent`; descriptions of all three blocks. With Nexus every sector needs the same file.

No other saved data: gas "owed" between steps lives in memory only.

## 8. Network, server and platform impact
- No custom network messages. Gas changes go through the game's own tank sync; settings go through a world variable that clients get with the world.
- Server stores only the settings file and normal block state.
- For admins: a balance mod; adds 3 blocks (PCU 200 compressor, 25 tank, 25 valve). Needs the server owner's OK where content is approved (TDU).
- No outside network use; no files written outside the world's storage.

## 9. Key flows
### 9.1 Compressing
1. Each step the compressor finds usable hydrogen and extra-gas tanks and computes how much HP gas they can pay for.
2. It checks full power: grid `MaxAvailable - TotalRequired + own current input >= CompressorPowerMW`. If short, output is capped to 0, status "No power".
3. Output is capped with `SetMaxOutputByType`; the game makes the gas from ice.
4. The output added up since the last step is charged from the tanks. If a tank ran dry mid-step, the rest is kept as owed and charged next step (lost on reload or grind).

### 9.2 Valve
1. The valve's fill ratio is set to HP stored / HP capacity of the connected HP tanks.
2. What thrusters drew from it since the last step is taken from the HP tanks (x HydrogenPerHP).
3. Input is blocked, output is `ValveMaxLitersPerSecond`. Off = nothing.

### 9.3 World load
`CH_Session.LoadData` reads or writes the settings (server/offline) or reads the world variable (client), then changes the definitions before blocks are created.

## 10. Build, run, release
- **Prerequisites:** Space Engineers, .NET SDK (compile check), PowerShell 5.1. For models: Blender 5.3 portable, Space Engineers ModSDK (Steam tool), texconv from the ModSDK.
- **Compile check:** `dotnet build -c Release -p:Variant=TDU` and `-p:Variant=Vanilla` in `Source/`. Expected: 0 errors, 0 warnings.
- **Models:** `Source/Build-Models.ps1` (Blender -> FBX -> MwmBuilder via `Source/Tools/MwmWrap` -> `Models/CH`). About 6,800 "degenerated triangle" messages are normal. `Source/Build-Logo.ps1` rebuilds `Textures/Models/CH/SIC_*.dds`. Linux: `Source/build_models.sh` (Wine).
- **Install locally:** `Stage-Mod.ps1 -Variant Vanilla` (to `%AppData%\SpaceEngineers\Mods\CompressedHydrogenVanilla`) or `-Variant TDU` (to `...\CompressedHydrogen`). It fails if a vanilla swap stops matching or a TDU name is left in the Vanilla copy. Restart the game fully after a model change.
- **Tests:** see [TESTING.md](TESTING.md).
- **Release:**
  1. Compile check, automated tests on both versions.
  2. Make sure each staged folder still has its `modinfo.sbmi` (kept outside the repo; without it the game publishes a new item instead of updating).
  3. Stage both versions; the user publishes each from the game's mod list.
  4. Workshop text and thumbnail: `Workshop.md`, `thumb.jpg`. The TDU item lists TDU Server Mod Pack v2 as required.
  5. Add a CHANGELOG entry.

## 11. Known limits and risks
| Limit / risk | Effect | Mitigation or plan |
|---|---|---|
| Multiplayer not tested | Fill levels or settings could differ on clients | Reviewed against game code; test on a server |
| Terminal pad | F may not open the control panel; pad may look wrong | Hand test decides detection vs. UV fix; K terminal works |
| Owed gas not saved | Up to ~167 L per valve, ~83 L HP per compressor lost or left uncharged per reload | Accepted (D-9) |
| Valve rounding | Up to 0.5 L drift per step | Negligible |
| Stale tank lists | Up to ~1.7 s of reach after grids separate | Accepted |
| Clients scan tanks | Extra client CPU with many tanks and valves | Planned: scan only while terminal/LCD is open |
| Both versions in one world | Duplicate subtypes | Documented; never load both |

## 12. Open questions and roadmap
- TDU admins decide whether the TDU version runs on the server.
- Next: terminal pad check and fix, multiplayer test, lighter client scans.
- Optional: new-style block icons.

## Appendices
### Game code findings (build 1211017 or earlier, checked 2026-11-15 to 2026-11-17)
- `MyGasTank` simulates gas on the server only; clients get fill levels through `ChangeFilledRatio` broadcasts.
- `MyGasGenerator` never resets `MaxOutput` for gases other than oxygen, so the script's cap holds.
- `MyGasGenerator` removes ice in batches every 100 frames, so short measurements of ice use are noisy.
- For electricity, the distributor's per-sink availability check only searches conveyor groups and returns 0, so `IsPowerAvailable` can't be used for the power check; the grid distributor totals are used instead.
- `MySession.GetCheckpoint` includes script world variables in client checkpoints, and they are set before definitions load.

### Prior art and credits
- Original prototype: a player on The Destiny Universe server (unnamed), build b5eb90c, including the model scripts.
- Settings-file pattern: workshop mod [2422592854](https://steamcommunity.com/sharedfiles/filedetails/?id=2422592854) (ConfigurableParameters).
- Model parts reuse Keen's base-game content from the ModSDK (small hydrogen tank, small conveyor ports, large Hydrogen Engine ports); no DLC.
