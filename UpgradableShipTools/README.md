# Upgradable Ship Tools

Large-grid ship drill, welder and grinder that take the game's own upgrade modules (Speed, Yield and Power), like refineries and assemblers do. Each block is one block longer than the vanilla tool; the back two block spaces carry 8 upgrade ports, two on each side, like an assembler, so four modules fit.

**Status: in development, not on the workshop yet.** The models are built from the vanilla ship tool models in Keen's Space Engineers ModSDK, with a new housing that carries the ports. Everything below is still untested in game with real modules.

## What the modules do

One vanilla module is one step; at most four steps per type (four modules, 2 ports each). Modded modules that use the same upgrade names count as their share of a vanilla module, capped the same way.

| Module | Drill | Welder | Grinder |
|---|---|---|---|
| Speed (Productivity) | +25% cutting speed | +25% weld speed | +25% grind speed |
| Yield (Effectiveness) | +15% ore | +25% reach | +25% reach |
| Power (PowerEfficiency) | x0.8 power | x0.8 power | x0.8 power |

Each Speed module adds 50% power use and each Yield module 30%, like vanilla upgrades cost power. The terminal shows the current bonuses.

The base blocks are like the vanilla ones, except that the welder (2.5 m) and grinder (1.6 m) reach a little further. They cost about 1.5 times the vanilla recipe.

## How it works

Most of this can't be set on a vanilla block, so the mod does part of the work itself, on the server only:

- **Drill yield and all power changes** use the game's own settings for the block. They change only when a module is added or removed.
- **Drill speed:** the vanilla drill cuts once every 1.5 seconds. With Speed modules the server makes extra cuts of the same sphere, with the same ore per rock as vanilla, including the world's harvest setting. An extra cut only removes rock that's still there, so it helps when you push forward and gives nothing extra when you sit still. If the drill's inventory is full, it doesn't make the cut.
- **Welder and grinder speed and reach:** while the tool is on, the server adds welding or grinding every 1/3 second, like vanilla: extra work on blocks inside the normal reach, and full work on blocks between the normal and the upgraded reach.
  - The extra welding never brings a block to working state. That step checks the owner's block and PCU limits, so it stays with the vanilla welder: blocks outside the normal reach are welded up to just short of working.
  - Reach doesn't start blocks from a projection.
  - Grinding raises the same damage events as vanilla grinding, so protection mods still work.
  - Safe zones are checked against the full upgraded reach.

## Server impact

- Without Speed or Yield modules a tool runs no mod code after it's placed.
- Drill with Speed modules: one small rock read plus one cut every few seconds while it's on and touching rock. Cuts reach players like normal drill cuts.
- Welder/grinder with Speed or Yield modules: one area search every 1/3 second while the tool is on, about what the vanilla tool already does.
- No network messages of its own, no saved data, no chat commands.

## Testing before the models are in (single player only)

Put `UST-Test: speed=2 yield=2 power=2` in a tool's Custom Data to act as if modules were attached. This only works in an offline world.

## Building and staging

`Source\UpgradableShipTools.csproj` only checks that the scripts compile (C# 6, against the game's Bin64). It doesn't check the mod script whitelist; the game log on world load does. `Stage-Mod.ps1` copies the mod to `%AppData%\SpaceEngineers\Mods\UpgradableShipTools` for testing and publishing.

## Credits

The idea of upgradeable ship tools was explored before by Tiered Ship Tools (workshop 776706275), which used upgrade chips. Nothing from it is used here.

## Models

`ModelSource\Build-Models.ps1` builds every model from the vanilla large drill, welder and grinder in Keen's ModSDK (Blender, headless, then Keen's MwmBuilder): the vanilla tool moves one block forward, a housing with the 8 ports fills the back two block spaces, and the vanilla back end with its conveyor port moves to the housing's back. The drill head and grinder disks are the vanilla ones, rebuilt unchanged. The game's own models stay Keen's; the build scripts are GPL-3.0.

## Licence

GPL-3.0, like the rest of this repository.
