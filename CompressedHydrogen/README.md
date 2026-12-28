# Compressed Hydrogen

A Space Engineers workshop mod: compress hydrogen into High Pressure gas, store three times as much in the same space, and feed your thrusters through a valve. Started by a player on The Destiny Universe (TDU) server and finished by Scotland Industrial Corporation (SIC).

It comes in two versions, built from the same files:

| Version | Workshop | Needs | Extra gas the compressor uses | HP tank's extra components |
|---|---|---|---|---|
| Vanilla | [3865140288](https://steamcommunity.com/sharedfiles/filedetails/?id=3865140288) | nothing | oxygen | Metal Grid, Superconductor |
| TDU | [3865141636](https://steamcommunity.com/sharedfiles/filedetails/?id=3865141636) | [TDU Server Mod Pack v2](https://steamcommunity.com/sharedfiles/filedetails/?id=3730259538) | Caisirium | ResistCell, EchoFragments |

## Gameplay loop

```
H2 tanks ─────────┐
O2 or Caisirium ──┼─► Hydrogen Compressor (LG) ──► High Pressure Tank (SG) ──► High Pressure Valve (SG) ──► Thrusters/Engines
Ice + 1 GW ───────┘     500 L/s HP gas              45,000 L HP gas              max. 1,000 L/s H2
```

- **High Pressure Hydrogen** is a separate gas. Thrusters cannot use it directly; it always goes through a valve.
- 1 L of HP gas = 1 L of hydrogen. The HP tank holds 45,000 L, three times the vanilla small tank (15,000 L).
- Compression is lossless.
- Works in Survival. In Creative, generators use no ice and tanks fill without limits, so there is nothing to compress.

## Blocks

| Block | Type | Size | Values |
|---|---|---|---|
| Hydrogen Compressor | Gas generator | LG 2x2x3 | 500 L/s, 10 kg/s ice, 1 GW; 0.1 L oxygen (Vanilla) or 0.02 L Caisirium (TDU) per L |
| High Pressure Hydrogen Tank | Gas tank | SG 2x2x1 | 45,000 L, explosion radius 5 m (vanilla 3 m) |
| High Pressure Valve | Hydrogen tank acting as a "window" onto the HP tanks | SG 1x1x2 | fill level = HP reserve, max. 1,000 L/s, no input, no leaking, no explosion |

For comparison: a large SG hydrogen thruster uses about 386 L/s at full thrust, a small one about 80 L/s.

All three blocks are in the G menu under **Compressed Hydrogen** and **SIC**.

## How it works

- **Compressor:** the game consumes the ice and power (gas generator block type). `CH_Compressor.cs` caps the output via `SetMaxOutputByType` to what the connected hydrogen and additive-gas tanks can cover, then draws the matching amount from those tanks. It only runs with its full power available.
- **Valve:** technically a hydrogen tank. `CH_Valve.cs` keeps its fill level in sync with the connected HP tanks, so the HUD hydrogen gauge shows the HP reserve and does not fluctuate. Whatever the thrusters draw is measured and taken from the HP tanks. The script overrides two vanilla limits: tank output capped at 5 % of capacity per second (replaced by the valve throughput) and gas input from other sources (blocked).
- Only tanks that are conveyor-connected, working and not set to *Stockpile* are used. Valves never count as a hydrogen source for the compressor.
- **Compressor console:** an LCD and a terminal pad. The screen works like any LCD; its default content is the screen script **Compressor Status** (`CH_StatusScreen.cs`: status, output, HP reserve, hydrogen, additive gas, ice). An unused screen (content "None", no text) is switched back to it on load.
- Balance defaults live in `Data/Scripts/CompressedHydrogen/CH_Settings.cs` (and `Data/CH_CubeBlocks.sbc`, which must match).

## Server settings

On first start the server writes `CompressedHydrogen.xml` into the world's mod storage (a folder under `<World>\Storage\` named after the mod; search the world folder for the file name). It explains every value at the top. Edit it and restart the server; players get the server's values automatically when they join. With Nexus, every sector server needs the same file in its own world. A broken file is left alone and the defaults are used (see the server log).

| Setting | Default | What it does |
|---|---|---|
| HydrogenPerHP | 1.0 | L of hydrogen per L of High Pressure gas (and what the valve gives back) |
| AdditivePerHP | 0.1 (Vanilla, oxygen) / 0.02 (TDU, Caisirium) | L of extra gas per L of HP gas; 0 = not needed |
| ValveMaxLitersPerSecond | 1000 | most hydrogen one valve can release per second |
| CompressorIcePerSecond | 10 | kg of ice per second |
| CompressorIceToGasRatio | 50 | L of HP gas per kg of ice (output = ice/s x this) |
| CompressorPowerMW | 1000 | MW while compressing |
| TankCapacityLiters | 45000 | High Pressure Tank capacity (existing tanks keep their fill %) |
| TankExplosionMaxRadius | 5 | m, full tank |
| TankExplosionDamagePerLiter | 0.0003 | damage per L stored |
| TankLeakPercent | 0.025 | leak speed when damaged |

Block descriptions (G menu, block info) are rewritten from the settings in use, so they show the server's numbers.

## Folder layout

- `Data`, `Models`, `Textures`: shared by both versions.
- `Variants/<TDU|Vanilla>/Data`: copied over `Data` when staging.
- `Stage-Mod.ps1 [-Variant TDU|Vanilla]`: copies one version to `%AppData%\SpaceEngineers\Mods\CompressedHydrogen` (TDU) or `CompressedHydrogenVanilla`, swaps the TDU components and gas for vanilla ones in the Vanilla version, and fails if any TDU reference is left. Never touches `modinfo.sbmi`.
- `Workshop.md`: Workshop titles and descriptions. `thumb.jpg`: Workshop thumbnail.
- `Art`: the SIC badge and wordmarks.

## Testing

1. `Stage-Mod.ps1 -Variant Vanilla` (or `TDU`).
2. Create a new **Survival** world and enable the local mod (plus TDU Server Mod Pack v2 for the TDU version).
3. After loading, check `%AppData%\SpaceEngineers\SpaceEngineers_<date>.log` for script or definition errors.

Checked in game (TDU version) and by automated tests on both versions: loading, compressor status messages (no hydrogen, no additive gas, not enough power), HP tanks filling, thrusters running from a valve with no regular hydrogen tank, valve off, steady HUD gauge, O2/H2 generators not pumping into the valve, the bigger tank explosion, custom models and the SIC marks.

Not tested yet: multiplayer / dedicated server fill levels on clients.

## Models

Models are generated by Blender scripts and converted with Keen's MwmBuilder, all from the command line:

```
Source/Build-Models.ps1     # Windows: Blender -> FBX -> MwmBuilder -> Models/CH/*.mwm, previews in Source/.build/renders
Source/build_models.sh      # Linux: the same with MwmBuilder under Wine
Source/Build-Logo.ps1       # SIC badge + wordmark -> Textures/Models/CH/SIC_*.dds
```

- `Source/Blender/se_common.py`: shared helpers (FBX import/export, material cleanup, preview renders).
- `Source/Blender/se_shapes.py`: primitive shapes (tube, box, chamfered box, torus, sphere, pipe paths, prisms) with UVs. On export, vertices are welded, edges above 35 degrees stay hard, everything else is smooth, and sharp edges get a small chamfer with hardened/weighted normals. Surface detail comes from the vanilla decal sheets `Atlas3_*` and the trim sheet `Atlas4_*`, placed as quads just above the surface.
- `Source/Blender/build_hp_tank.py`: High Pressure Tank, built on the vanilla small hydrogen tank from the ModSDK (`OriginalContent`). Adds reinforcement bands, glowing strips (the fill-level materials `Emissive0..3`, lit one by one as the tank fills), an "EXPLOSIVE DANGER" sign and the SIC badge.
- `Source/Blender/build_valve_inline.py`: High Pressure Valve, 1x1x2. Octagonal housing with end collars and vanilla decals; four level rings; ports are the vanilla small conveyor's ports moved to the block ends. Also writes two build stage models.
- `Source/Blender/build_compressor.py`: Hydrogen Compressor (2x2x3) and its fan subpart. Large conveyor ports copied from the vanilla large Hydrogen Engine. The SIC badge is on the front receiver and the SIC wordmark on the console. The fan is spun by `CH_Compressor.cs` on clients while the compressor produces. Also writes three build stage models.
- `Source/Blender/render_icons.py`: block icons, rendered from the compiled models with real textures.
- `Source/Blender/mwm_import.py`, `preview_mwm.py`: read compiled .mwm files back into Blender and render them, for checks.
- `Source/Tools/MwmWrap`: small wrapper around MwmBuilder. Keen's console MwmBuilder never initializes the VRage platform and crashes with a NullReferenceException; the wrapper does that first.
- The only custom texture is the SIC badge and wordmark. All vanilla source parts (small hydrogen tank, small conveyor, large Hydrogen Engine ports) are base game content, not DLC.

Requirements: Blender, Space Engineers ModSDK (Steam tool), .NET SDK (and Wine on Linux). Generated files go to `Source/.build` (safe to delete).

## Licence

MIT (see [LICENSE](LICENSE)), with the original author's agreement. This folder is MIT; the rest of the repository is GPL-3.0.
