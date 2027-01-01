# Economy Mod (working name)

A server-side Space Engineers workshop mod that puts contracts on **hand-placed contract blocks**, even when the world's economy (`EnableEconomy`) is off. Each server picks what it wants in one settings file: no contracts, contracts written by admins, random ones made by the mod, or both. Hand-placed stores are left alone.

**Status: in development, not tested in game yet.**

## What it does

- **Hand-placed contracts:** an admin writes contracts in a contract block's Custom Data. The mod posts them on that block and posts each one again after its cooldown.
- **Random contracts:** the mod posts acquisition contracts (bring items to the block) and hauling contracts (carry a package to another of the same owner's contract blocks). Rewards come from item prices and distance.
- **Which blocks:** contract blocks whose name contains `[Contracts]` (you can change the tag), or every contract block owned by factions you list. Blocks owned by NPCs are used by default. Blocks owned by players are only used if the settings allow it, because then the player's own money pays the rewards.
- **Clean-up:** a random contract nobody takes is replaced after a few hours. Removing a `[Contract: ]` section takes its untaken contract down. Contracts a player has accepted always run to the end.

## Settings

The mod writes `EconomyMod.ini` to the world's `Storage` folder on first load. Edit it, then type `/econ reload` as an admin. Every setting is explained in the file. The main ones:

| Section | Key | Default | What it does |
|---|---|---|---|
| Contracts | Mode | Both | Off, HandPlaced, Random or Both |
| Contracts | Tag | [Contracts] | Contract blocks with this in their name get mod contracts |
| Contracts | FactionTags | (empty) | Also every contract block owned by these factions |
| Contracts | RefreshMinutes | 10 | How often the mod checks and posts |
| Random | MaxPerBlock | 3 | Random contracts open at once on one block |
| Random | MinReward / MaxReward | 20,000 / 300,000 | Reward range for random contracts |
| Funding | Mode | SimpleStore | See below |
| Prices | Type/Name=credits | game prices | Item prices used for rewards and Job Board exports |
| Prices | StoreCapPercent | 75 | Never pay more per item than this percent of the cheapest store selling it |
| JobBoard | Jobs, Show, MinPays, MaxPays... | 12, 4, 50,000, 500,000 | What `/econ jobboard` writes |

### Funding

The game takes a contract's reward from the block owner when the contract is posted. It refunds the owner if the contract fails or is taken down, and pays the player when they finish.

- **SimpleStore (default):** this works like the Simple Store mod's NPC stores. Before posting on an NPC-owned block, the mod gives the owner the reward, reusing earlier refunds first. Money is only added to the server when a player finishes a contract.
- **OwnerBudget:** the reward comes from the owner's real balance, and the mod never adds money. Keep NPC owners funded yourself.

The mod never adds money to blocks owned by players.

## Hand-placed contracts

Put sections like these in a tagged contract block's Custom Data. The format follows Judge's Job Board, so admins who use both see the same layout. Lines starting with `;` are notes.

```ini
; Bring items to this block
[Contract: Station upkeep]
Type=Acquisition
Needs=Component/SteelPlate 500
Pays=250000
CooldownHours=12

; Carry a package to another contract block with the same owner
[Contract: Mail run]
Type=Hauling
To=Outpost Contracts [Contracts]
Pays=60000
Minutes=90
Deposit=5000
```

| Key | Default | Meaning |
|---|---|---|
| Type | Acquisition | Acquisition or Hauling |
| Needs | | Acquisition: one item and amount, `Type/Name amount` |
| To | | Hauling: the name of the destination contract block (same owner, same server) |
| Pays | | Reward in credits |
| Deposit | 0 | Paid by the player on accept, given back when they finish |
| Minutes | 120 | Time limit once accepted (0 = none) |
| Reputation | 1 | Reputation with the owner's faction |
| CooldownHours | 12 | Wait after the contract ends before it is posted again |

Acquisition contracts need a cargo container connected to the contract block by conveyor, with room for the items: the game puts handed-in items there, and players can't hand in without one. The server log says so once if a block has none.

## Questlines (server-wide)

A questline is a chain of contracts written in a tagged contract block's Custom Data. One step is open at a time. When anyone finishes it, the next step goes up a few seconds later and is announced in chat. A failed or abandoned step is posted again. After the last step, the `Done` message is shown and the questline waits for its cooldown, then starts again (unless `Repeat=false`).

```ini
[Questline: Andros relief]
Intro=A solar storm knocked out Andros station.
Done=Andros is back online. Thank you, spacers.
CooldownHours=48
Repeat=true

[Step: Andros relief 1]
Type=Acquisition
Needs=Component/PowerCell 50
Pays=100000
Text=Bring power cells to keep the medbay running.

[Step: Andros relief 2]
Type=Hauling
At=Andros Contracts [Contracts]
To=Outpost Contracts [Contracts]
Pays=150000
Text=Carry the spare parts to the outpost.
```

Steps take the same keys as `[Contract: ...]`, plus `At` (the contract block to post the step on, by name; default is the block holding the questline) and `Text` (announced in chat). Questlines are part of `HandPlaced` mode. `/econ quests` lists them and `/econ quest reset <name>` starts one over.

The questline builder form, [Tools/questline-builder.html](Tools/questline-builder.html), writes and checks questlines. Open it in a browser, fill it in or paste text written by an AI chat from its built-in prompt, and copy the result into the block's Custom Data.

Planned: per-player questlines from the same text, where each player runs their own copy.

## Prices

One price table covers everything the mod pays. The base price for an item is its `[Prices]` entry, or the game's own minimal price if it has none (worked out from the item's blueprint, the way the game does, so it also works with the economy off). A reward per item is always capped at `StoreCapPercent` (75%) of the cheapest store on the server selling that item, including stores run by Simple Store and the game's NPC stations. So buying items at a store and handing them in always loses money. Hand-placed and questline acquisition contracts are lowered to the same cap too (`CapHandPlacedPays=true`, the default), and the server log says when.

## Judge's Job Board export

If the server also runs Judge's Job Board, an admin can fill a board with generated delivery jobs priced from the same table. Judge's mod is not needed for anything else.

1. Stand within 15 m of a Job Board block and type `/econ jobboard`. It says what it would write.
2. Type `/econ jobboard write`. The jobs go into the board's Custom Data in Judge's own format, keeping its Title and GPS lines.
3. Type Judge's `/jobs load` as usual.

The mod only writes to an empty board or one it wrote before (its first line starts with `; Generated by Economy Mod`). To replace someone else's text, use `/econ jobboard write force`; the old text is saved to the world's Storage folder first. Settings are in `[JobBoard]`.

## Admin commands

`/econ status`, `/econ reload`, `/econ refresh` (check now), `/econ clear` (take down all untaken mod contracts), `/econ jobboard [write [force]]`, `/econ quests`, `/econ quest reset <name>`.

## Server impact

- The server does all the work; players' game clients only pass `/econ` commands on.
- Contract blocks register themselves when they load, so the mod never searches the world.
- Every `RefreshMinutes`, the mod reads each tagged block's Custom Data and posts at most `MaxNewPerRefresh` contracts. `/econ status` shows how long the last check took.
- Contracts are saved by the game itself. The mod's own records are a small text file in the world's Storage folder (`EconomyModState.txt`).
- On a Nexus cluster, balances are shared but contracts stay on the sector where they were posted. Hauling contracts only link blocks on the same server.

## Works alongside

- **Judge's Job Board:** separate blocks, so the two don't touch each other, plus the optional export above. This mod avoids its message channels and chat commands.
- **Simple Store Block / Simple Store Lite:** stores are not touched.

## Credits

- Hand-placed contract format and the 75% pay rule: modelled on Judge's Job Board.
- Funding model: modelled on how the Simple Store Block mod funds NPC stores.

No code from either mod is used.

## Licence

GPL-3.0, like the rest of this repository.
