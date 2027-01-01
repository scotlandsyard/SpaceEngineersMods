# Tiered Gas Bottles (O2 & H2): design

| | |
|---|---|
| Status | Released v1.0 on 2026-10-07, unlisted on the workshop ([3815194485](https://steamcommunity.com/sharedfiles/filedetails/?id=3815194485)). Icon update 2026-10-15. Local load test passed (scripts compile and pass the whitelist, settings file written, icons load). **Not confirmed in game:** assemblers, filling, suit refill, HUD counts, oxygen tiers, `Enabled=false`, edited values, multiplayer sync |
| Kind | Server/workshop mod for Space Engineers (definitions + mod scripts) |
| Code | github.com/scotlandsyard/SpaceEngineersMods, folder `TieredGasBottles`. GPL-3.0 |
| Owner | The orchestrator session; the user publishes on the workshop |
| Game version checked | Game code checked 2026-10-07 (exact build not recorded) |
| Doc version | 1.0 (2027-01-01): first version, written from the code, README, findings file and git history |
| Related | [README](../README.md) (players and admins), [ORIGINAL-MOD-FINDINGS.md](../ORIGINAL-MOD-FINDINGS.md) |

This is a small project, so decisions, tests and changes are sections at the end of this file rather than separate files.

## 1. Summary
Adds three bigger oxygen bottles and three bigger hydrogen bottles (Enhanced, Proficient, Elite), tiered like the vanilla hand tools. The vanilla bottles are unchanged. A server admin can turn each bottle on or off and change its capacity, mass, build time and recipe in a settings file, and joining clients get the server's values.

It was written for a server admin who wanted a working replacement for "Tiered Hydrogen Bottles - Like Vanilla Tools" ([workshop 3566839484](https://steamcommunity.com/sharedfiles/filedetails/?id=3566839484)). Only that mod's balance numbers were reused; the code, IDs and icons are our own.

## 2. Scope
- In: 6 bottle items, assembly and refill blueprints, assembler class entries, a per-world settings file, server-to-client settings sync, HUD bottle counts that include every tier.
- Out: changes to vanilla bottles, new blocks, input or toolbar handling, anything running every tick on the server.

## 3. Requirements
### Functional
| ID | Requirement | Status |
|---|---|---|
| F1 | Tier 2-4 oxygen (60/100/180 L) and hydrogen (600/1000/1800 L) bottles | Done, not tested in game |
| F2 | They work wherever vanilla bottles do: suit refill, H2/O2 generators, gas tanks (also modded tanks using the OxygenBottles/HydrogenBottles blueprint classes) | Done, not tested in game |
| F3 | Basic assembler builds tier 2; assembler builds tiers 2-4 | Done, not tested in game |
| F4 | Settings file per world: Enabled, capacity, mass, build time, recipe per bottle | Done; written on the local test load, edits not tested |
| F5 | Clients use the server's settings | Done, not tested in multiplayer |
| F6 | HUD bottle counts include every non-empty bottle of that gas, any tier | Done, not tested in game |
| F7 | Icons: vanilla bottle plus 1-3 chevrons bottom right, blue for O2, red for H2 | Done (2026-10-15) |

### Non-functional
- Server friendly: no per-tick work on the server (session component is `NoUpdate`).
- Update friendly: if the script breaks after a game update, the bottles still work with their default values, because they are plain definitions.
- Safe config: bad values fall back to defaults; a recipe is all-or-nothing, so a typo can't make a bottle free.

## 4. Constraints and environment
- Mod scripts run under the game's script whitelist. `Source\TieredGasBottles.csproj` only checks that they compile; only an in-game load proves they are allowed.
- Definitions can survive from an earlier world in the same game run, so every load first re-applies the defaults from code.

## 5. Architecture
### Components
| File / class | Job |
|---|---|
| `Data\PhysicalItems_TieredGasBottles.sbc` | The six items (`OxygenBottleTier2/3/4`, `HydrogenBottleTier2/3/4`) with default capacity and mass |
| `Data\Blueprints_TieredGasBottles.sbc` | Assembly blueprints and refill blueprints |
| `Data\BlueprintClasses_TieredGasBottles.sbc` | Entries in the vanilla assembler and refill classes |
| `Session.cs` (`TieredGasBottlesSession`) | Reads/writes the settings file, applies values to the definitions, answers client requests |
| `Config.cs` (`TierConfig`, `BottleConfig`, `ItemConfig`, `ConfigMessage`) | Settings model; `TierConfig.CreateDefault()` holds the defaults |
| `BottleHudStat.cs` | `IMyHudStat` replacements for the oxygen and hydrogen bottle counts |
| `Textures\GUI\Icons\TieredGasBottles\` | Chevron layers drawn over the vanilla bottle icon |

### Game hooks
- `MySessionComponentBase` with `MyUpdateOrder.NoUpdate`: `LoadData` (load settings, apply, register the message handler), `BeforeStart` (client asks the server for settings), `UnloadData`.
- Secure message handler, id 47213.
- HUD stats replace the vanilla `player_hydrogen_bottles` and `player_oxygen_bottles` stats by id.

### Data flow and timing
```mermaid
sequenceDiagram
  participant S as Server
  participant C as Client
  S->>S: LoadData: apply defaults, read/write TieredGasBottles.xml, apply valid values
  C->>S: BeforeStart: request settings (id 47213)
  S->>C: settings (at most once per 5 s per player)
  C->>C: apply the server's values
```
The HUD stats run on clients only, once a second, and read only that player's inventory.

## 6. User interface and commands
None beyond the items, icons and HUD counts. No chat commands.

## 7. Configuration and save formats
`<world folder>\Storage\3815194485.sbm_TieredGasBottles\TieredGasBottles.xml` (for a local, unpublished copy the folder is `TieredGasBottles_TieredGasBottles`). Format and rules are in the [README](../README.md#for-server-admins).
- Missing file: defaults are written.
- New settings in a later version are added to an existing file; the admin's values are kept.
- Capacity changes apply to existing bottles too, because the game stores a bottle's fill as a percentage. Recipe changes don't affect existing bottles.

## 8. Network, server and platform impact
- One small request per joining client, answered at most once every 5 seconds per sender.
- Nothing stored on grids, no Custom Data, no per-tick server work.

## 9. Key flows
- **Disable a bottle:** its blueprint is taken out of the assembler classes. A blueprint class has no Remove, so the class is cleared and rebuilt without it. Existing bottles keep working and can still be refilled.

## 10. Build, run, release
1. Check the scripts compile: `dotnet build -c Release` in `Source\`.
2. Stage: `powershell -ExecutionPolicy Bypass -File Stage-Mod.ps1` copies `Data`, `Textures` and `thumb.jpg` to `%AppData%\SpaceEngineers\Mods\TieredGasBottles`. Nothing else is published.
3. Test: load an offline world with the local mod; check the log for `[TieredGasBottles]` lines and no mod errors.
4. Publish updates in game from the local Mods folder. The game keeps the workshop id in `modinfo.sbmi` there. That file holds the publisher's Steam ID: it is never committed to this public repo (a private backup is kept). If it's missing, publishing creates a new workshop item; `Stage-Mod.ps1` warns about that.
5. Keep the `.sbc` values, `TierConfig.CreateDefault()` and the assembler classes in `BottleInfo` in step.

## 11. Known limits and risks
| Limit / risk | Effect | Mitigation or plan |
|---|---|---|
| Not tested in game beyond the load test | Features may not work as designed | Test list below |
| Disabling a bottle that's already queued in a saved world | Unknown | Test it |
| Chevron layer may overlap the vanilla art | Cosmetic | Moved to the bottom right on 2026-10-15 |

## 12. Open questions and roadmap
- Run the in-game tests below.
- The Steam description and any message already sent to the admin may still have the old GitHub links (the repo moved on 2026-10-13).

## Decisions
| Date | Decision | Why |
|---|---|---|
| 2026-10-07 | New IDs (`*BottleTier2-4`, own blueprint names) | Never clash with the original mod |
| 2026-10-07 | Refill blueprints result in gravel (`Ingot/Stone`), like vanilla | The original's stone-ore result overwrote the game's blueprint-by-result entry for stone ore |
| 2026-10-07 | Defaults both in the `.sbc` and in code, code applied first on every load | Definitions can survive from an earlier world in the same game run |
| 2026-10-07 | Masses 35/50/75 kg | Balance choice; the original Elite was 100 kg (reason not recorded) |
| 2026-10-07 | Oxygen tiers added, renamed from Hydrogen Bottle Tiers | Oxygen added alongside hydrogen (reason not recorded) |
| 2026-10-07 | Middle-mouse tool problem treated as another mod | Nothing in the original touches input or tools; details in ORIGINAL-MOD-FINDINGS.md |
| 2026-10-15 | Chevrons bottom right, coloured by gas | The top right shows the fill level, and the vanilla gas symbol must stay visible |

## Tests
- 2026-10-07, local load (offline): scripts compiled and passed the whitelist, session started, settings file written, chevron PNGs loaded, no errors. Five "Overriding non-primary blueprint" log lines from the refills are expected (vanilla refills share the gravel result).
- To do in game: build each tier in both assemblers; fill in generators and tanks; suit refill; HUD counts; oxygen tiers; `Enabled=false` (including a queued bottle in a saved world); edited and invalid values; a second client on a dedicated server sees the server's values.

## Changes
| Date | Commit | Change |
|---|---|---|
| 2026-10-07 | 5776509 | v1.0 published unlisted |
| 2026-10-15 | fed6003 | Icons: chevrons bottom right, coloured by gas |
