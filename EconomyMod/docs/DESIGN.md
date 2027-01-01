# Economy Mod: design

| | |
|---|---|
| Status | In development. Milestones M1–M3 are built. Automated in-game tests passed 17/17 on 2027-01-01; **not yet tried by hand or on a dedicated server**. Target: publishable on the workshop around 2027-01-08 |
| Kind | Server-side workshop mod (scripts compiled by the game). Space Engineers, single player and dedicated servers (Torch and Nexus included) |
| Code | `SpaceEngineersMods/EconomyMod` in this repo. GPL-3.0 |
| Owner | The Economy Mod work session. The project owner signs off on every workshop upload after seeing it work |
| Game version checked | 1.211.019 (game code checked 2026-12-26) |
| Doc version | 1.0 (2027-01-01): first split of the design notes into DESIGN, DECISIONS, TESTING and CHANGELOG |
| Related | [README](../README.md) (player and admin guide), [DECISIONS](DECISIONS.md), [TESTING](TESTING.md), [CHANGELOG](CHANGELOG.md), questline form [`Tools/questline-builder.html`](../Tools/questline-builder.html) |

### Blocking the first workshop upload
| Item | State |
|---|---|
| Final mod name (folder, namespace and workshop title still use the working name) | Open: project owner to choose |
| Automated in-game tests T1–T11, T13 (single player) | Passed 17/17, 2027-01-01 (b0df93e) |
| Project owner's own single-player round (TESTING.md checklist: terminal screens, hand-in range, T14 form) | Not run |
| Test round 2 on our own dedicated server with a second client (T12, T13) | Not run |
| `OnContractSucceeded` fires for mod-made contracts, also after a reload (risk R1) | Verified by the automated T2, T3, T9 (also after a reload); still to see in the owner's round |
| Workshop thumbnail `thumb.jpg` (and "SIC" branding only if models are added: none yet) | Plain placeholder added 2027-01-01 (no name on it); the owner may replace it |
| Workshop description (from the README) | Not written |
| Project owner has seen it work and OKs the upload | Pending |

Use on a given community server also needs that server's admins to approve it; that doesn't block the upload itself.

---

## 1. Summary
A server-side workshop mod for servers where `EnableEconomy` is off and stores and contract blocks are placed by hand. It puts contracts on those hand-placed contract blocks: ones admins write in Custom Data, random ones it generates, and server-wide questlines (chains of contracts with chat announcements). One settings file per world controls everything. All payouts come from one price table that stays below store prices, so no buy-and-hand-in loop can make a profit. It works next to Judge's Job Board and Simple Store without needing either, and can export jobs in Judge's Job Board format.

## 2. Scope
**Does**
- Contracts on hand-placed contract blocks with the economy off: Off, HandPlaced, Random or Both, per world.
- Hand-placed acquisition and hauling contracts with cooldowns; random acquisition and hauling contracts.
- Server-wide questlines, written by hand or with the questline form (which can build a prompt for an AI chat).
- Funds NPC-owned blocks the way Simple Store does (default), or uses the owner's real balance.
- Caps acquisition pays against the cheapest store offer.
- Exports jobs to a Judge's Job Board on an admin's command.

**Doesn't (non-goals)**
- Replace the game's store or contract screens (a mod can't).
- Cross-sector markets or contracts on Nexus (would need a Torch plugin).
- Player-to-player trading.
- Touch hand-placed stores (only `Stores Mode=LeaveAlone` exists so far).
- Give any player an advantage over another.

## 3. Requirements
### Functional
| ID | Requirement | Status |
|---|---|---|
| F1 | Config `EconomyMod.ini` in world storage; defaults written on first load; `/econ reload` re-reads it | Built |
| F2 | Contract blocks qualify by name tag (default `[Contracts]`) or owner faction tag; NPC owners by default, player-owned only if `PlayerOwnedBlocks=true` | Built |
| F3 | Hand-placed contracts: `[Contract: name]` in Custom Data; acquisition and hauling; cooldown after an end; an edit replaces an untaken contract; deleting the section takes its contract down | Built |
| F4 | Random contracts: acquisition (item pool, reward range, volume cap) and hauling (same-owner tagged blocks, distance band); per-block limit; rotate after `RotateHours` | Built |
| F5 | Funding: `SimpleStore` (top up NPC owners, reuse refunds) or `OwnerBudget` (real balance); player owners are never topped up | Built |
| F6 | One price table (`[Prices]` or the game's price); per-item pay capped at `StoreCapPercent` of the cheapest store offer; also applied to hand-placed and questline acquisitions (`CapHandPlacedPays`) | Built |
| F7 | Judge's Job Board export: `/econ jobboard [write [force]]`, Judge's format, only to empty or own-marker boards, backup before `force` | Built |
| F8 | Server-wide questlines: `[Questline: name]` + `[Step: name N]`; one step open at a time; chat announcements; a failed step is posted again; Done, cooldown, Repeat; `/econ quests`, `/econ quest reset` | Built |
| F9 | Questline form: write or import, validate, AI-chat prompt, Custom Data output | Built (HTML page, not loaded by the game) |
| F10 | Per-player questlines: same text, each player runs their own copy | Planned (M7) |
| F11 | Grid editor: edit all stores and contracts on a grid from the terminal panel; admins and faction leaders (own faction's grids); preview, log, undo | Planned (M6) |
| F12 | Money-flow ledger: what the mod and the stores create and destroy | Planned (M5, needed before balancing) |
| F13 | Dynamic store pricing (supply and demand), opt-in | Planned (M8) |
| F14 | Money sinks: fees on player-store trades, upkeep | Idea |
| F15 | Server-side store reader and editor (a shelved separate project) folded in | Maybe |

### Non-functional
- **Performance:** no per-tick world scans. Blocks register through GameLogic when they load; work runs on a slow timer (default 10 min) or on demand; each check is timed and `/econ status` shows the ms (§8).
- **Multiplayer:** all logic runs on the server (or in single player). Clients only send `/econ` text and show replies. Every command is checked against the sender's admin level on the server.
- **Fairness:** everything it gives is a normal contract any player can take. Pays are capped below store prices.
- **Compatibility:** no hard dependencies. Works next to Judge's Job Board (own channel and command names) and Simple Store Block / Lite. Nexus: each sector runs on its own; balances are synced by Nexus, contracts stay on their sector.
- **Whitelist:** only ModAPI-whitelisted types; C# 6 (the game's script compiler).
- **Safety of player data:** never writes to a Job Board's Custom Data unless it is empty or was written by this mod, and backs it up before `force`. Player-owned blocks are off by default.
- **Persistence:** survives save and reload; its records are rebuilt from world storage and callbacks hooked again.

## 4. Constraints and environment
- Workshop mod: the game compiles `Data/Scripts/EconomyMod/*.cs` on load on the server and every client. No Harmony, no reflection, no own threads, file IO only in world or local storage.
- The `Source/EconomyMod.csproj` build checks compile errors only, not the whitelist. A world load is the final check (the log and the "mod errors" notice).
- Player-made contracts (the only kind a mod can add to a hand-placed block) need an end block with the same owner as the start block, and the owner must be able to pay the reward (§9, Appendix A).
- Other mods are reference only unless their licence allows reuse. Judge's Job Board and Simple Store have no licence in their files, so no code from them is used.

## 5. Architecture
```mermaid
flowchart LR
  subgraph Server["Server (or single player)"]
    S[EconomySession] --> C[Config: EconomyMod.ini]
    S --> St[State: EconomyModState.txt]
    S -->|every RefreshMinutes| R[Refresh: prices, reconcile, questlines, post]
    S -->|~2 s after a finished step| Q[QuestTick]
    S --> Cmd[Admin commands]
    CBL[ContractBlockLogic] -->|registers| S
    SBL[StoreBlockLogic] -->|registers| S
  end
  Client["Each client: /econ chat"] -->|channel 39174| Cmd
  Cmd -->|reply| Client
  R -->|AddContract / RemoveContract| CS[Game contract system]
  R -->|RequestChangeBalance| Bank[Bank balances]
```

### Components (`Data/Scripts/EconomyMod/`)
| File / class | Job |
|---|---|
| `Session.cs`: `EconomySession`, `ContractBlockLogic` | Lifecycle, timer, commands, networking, status; contract blocks register themselves (projections skipped) |
| `Config.cs`: `EconomyConfig` | Default file text, MyIni parsing, item parsing (`TryItem`) |
| `State.cs`: `Tracked`, `QuestState`, `EconomyState` | The mod's records and their text format |
| `Contracts.cs` | Refresh, Reconcile, Withdraw, qualifying blocks, hand-placed parsing, random generation, Post / Fund / Hook |
| `Prices.cs`: price table, `StoreBlockLogic` | Base prices, `UnitPay` with the store cap, store offer scan; store blocks register themselves |
| `JobBoardExport.cs` | `/econ jobboard` |
| `Quests.cs` | Questline parsing and running, QuestTick, list and reset |
| `Tools/questline-builder.html` | The questline form (a standalone page; not loaded by the game) |

### Game hooks
- `MySessionComponentBase` (AfterSimulation): `BeforeStart` registers the message handler and `MessageEnteredSender`; `UnloadData` unregisters both. `SaveData` writes the state file.
- GameLogic on `MyObjectBuilder_ContractBlock` and `MyObjectBuilder_StoreBlock`: register in `UpdateOnceBeforeFrame`, unregister on close. Registration checks `MyAPIGateway.Session.IsServer` directly, because GameLogic can run before the session's `BeforeStart`.
- `IMyContract.OnContractSucceeded` on each posted contract (hooked again on load for tracked contracts).
- No patches, no reflection. No messages to other mods (Judge's Job Board is written through its block's Custom Data only).

### Data flow and timing
| When | What | Why it's cheap |
|---|---|---|
| Every tick | A counter, and a flag check for QuestTick | Two integer checks |
| First check 60 s after load, then every `RefreshMinutes` (10) | Refresh (§9.1) | Only registered blocks; Custom Data parsed only if it contains `Contract:` or `Questline:`; at most `MaxNewPerRefresh` new contracts |
| ~120 ticks after a questline step finishes | Reconcile + Questlines, so the next step goes up within seconds | Runs once per finished step |
| On command | Status, reload, refresh, clear, quests, Job Board export (one 15 m sphere query) | Admin only |
| On save | Write `EconomyModState.txt` | One small text file |

## 6. User interface and commands
All commands need Admin or higher, checked on the server. Replies show in chat as "Economy". The README has the player-facing text.

| Command | Does |
|---|---|
| `/econ status` | Counts, minted credits, finished and failed, last check ms, warnings |
| `/econ reload` | Re-read `EconomyMod.ini` |
| `/econ refresh` | Run a check now |
| `/econ clear` | Take down all untaken mod contracts |
| `/econ jobboard` | Preview a Job Board export for the nearest Judge's Job Board within 15 m |
| `/econ jobboard write [force]` | Write it (`force` backs up and overwrites text the mod didn't write) |
| `/econ quests` | List questlines and their step |
| `/econ quest reset <name>` | Restart a questline |

Not used, to stay clear of Judge's Job Board: `/jobs /deliver /handin /courier /handhot /handlost`.

Questline form: a single HTML page (`Tools/questline-builder.html`, opened in a browser). It edits a questline and its steps, validates them (names, pay range within int, `Type/Name` items against the vanilla item list with a warning for others, hauling needs a different To block, negative numbers, long texts), builds a prompt for any AI chat (story, step count, pay range, block names, item list), imports INI text pasted from an AI chat or a block, and outputs Custom Data text with a Copy button. Its draft is kept in the browser's local storage. It doesn't know server prices; the mod caps acquisition pay itself.

## 7. Configuration and save formats

### 7.1 `EconomyMod.ini` (world `Storage` folder)
Written with defaults on first load. Lines starting with `;` are notes. A missing or bad value falls back to the default and is logged as `[EconomyMod] Config: ...`.

| Section | Key | Default | Meaning |
|---|---|---|---|
| Contracts | Mode | Both | Off / HandPlaced / Random / Both. Questlines are part of HandPlaced |
| | Tag | [Contracts] | Name text that makes a contract block qualify |
| | FactionTags | (empty) | Faction tags whose contract blocks all qualify |
| | PlayerOwnedBlocks | false | Allow player-owned blocks (their own money pays) |
| | CapHandPlacedPays | true | Cap hand-placed and questline acquisition pay at the store cap |
| | RefreshMinutes | 10 | Check interval (first check 60 s after load) |
| | MaxNewPerRefresh | 20 | New contracts per check, all blocks together |
| | DurationMinutes | 120 | Time limit after accepting (0 = none) |
| | CollateralPercent | 0 | Random contracts: deposit as % of reward |
| | Reputation | 1 | Reputation reward |
| Random | MaxPerBlock | 3 | |
| | RotateHours | 6 | Replace an untaken random contract (0 = never) |
| | Acquisition / Hauling | true / true | Which random types |
| | MinReward / MaxReward | 20000 / 300000 | |
| | AcquisitionMultiplier | 1.5 | × base price, then the store cap |
| | MaxVolumeLitres | 20000 | Per acquisition contract |
| | HaulingMinKm / HaulingMaxKm | 2 / 60 | |
| | HaulingBase / HaulingPerKm | 20000 / 2500 | Reward = base + per km × distance |
| | Items | 21 components + 9 ingots | `Type/Name` list |
| Funding | Mode | SimpleStore | SimpleStore / OwnerBudget (§9.2) |
| Prices | `Type/Name` | (none) | Base price override, e.g. `Component/SteelPlate=60`; otherwise the game's minimal price: the definition's, or worked out from the blueprint the way the game's economy does (which mods can't call, and which is empty with the economy off) |
| | StoreCapPercent | 75 | Cap per item vs the cheapest store offer (0 = off) |
| JobBoard | Jobs, Show, RotateHours, CooldownHours, Claims | 12, 4, 24, 12, 1 | Written into the board |
| | ItemsPerJob | 2 | Max different items per job (1–5) |
| | MinPays / MaxPays | 50000 / 500000 | |
| | PayMultiplier | 0.75 | × base price, then the store cap |
| | MaxVolumeLitres / Range | 30000 / 250 | |
| Stores | Mode | LeaveAlone | Only option so far |

Items are written `Type/Name` (e.g. `Component/SteelPlate`, `Ingot/Iron`); the mod adds `MyObjectBuilder_` and checks the item exists.

### 7.2 Custom Data on tagged contract blocks (MyIni)
`[Contract: name]`
| Key | Default | Notes |
|---|---|---|
| Type | Acquisition | Acquisition (alias Delivery) or Hauling |
| Needs | | Acquisition: exactly one `Type/Name amount` |
| To | | Hauling: destination block name (tagged, same owner, same sector) |
| Pays | | 1 … 2,147,483,647 (the game uses int) |
| Deposit | 0 | Collateral |
| Minutes | DurationMinutes | |
| Reputation | Reputation | |
| CooldownHours | 12 | After it ends, before it's posted again |

The signature (Type, Needs, To, Pays, Deposit, Minutes, Reputation) detects edits. Acquisition pay above the store cap is lowered and logged ("Pays lowered to …") while `CapHandPlacedPays` is on.

Questlines: `[Questline: name]` with Intro, Done, CooldownHours (24), Repeat (true); `[Step: name N]` with the keys above plus `At` (block to post on, default the questline's own block) and `Text` (chat). Steps run in N order; gaps are allowed. A questline's key is `homeBlockId|name`.

Example:
```ini
[Questline: Relief run]
Intro=The station needs help.
Done=The station is back on its feet.
CooldownHours=24

[Step: Relief run 1]
Type=Acquisition
Needs=Component/SteelPlate 200
Pays=30000
Text=Bring steel plates for the hull.

[Step: Relief run 2]
Type=Hauling
To=Depot [Contracts]
Pays=40000
Text=Carry the supplies to the depot.
```

### 7.3 State file `EconomyModState.txt` (world storage)
Tab-separated, one record per line, written on every game save. Lines it can't read are skipped; files from before questlines (no field 13) still load.

| Tag | Fields |
|---|---|
| M | minted, finished, failed |
| C | contractId, blockId, ownerId, R/H, createdUtcTicks, reward, funded, seenActive, finished, name, signature, cooldownHours, questKey (optional) |
| D | cooldownKey (`blockId|name`), untilUtcTicks |
| K | ownerId, credit |
| Q | questKey, step, cooldownUntilUtcTicks, completed |

Job Board backups: `JobBoardBackup_<entityId>_<UTC>.txt` in world storage.

### 7.4 Job Board export format
Judge's Job Board reads its own Custom Data. The export keeps the board's Title and GPS lines, writes `Range`, `Show` and `RotateHours`, then `[Job: <item> order]` sections with `Needs`, `Pays` (rounded to 100), `CooldownHours` and `Claims`. The first line is the marker `; Generated by Economy Mod`. An admin then loads it with Judge's own `/jobs load`.

## 8. Network, server and platform impact
- **Client to server:** only the raw `/econ ...` chat line, on channel 39174 (UTF-8 text). The server checks the sender's promote level (from the Steam ID the game supplies, which a client can't fake). In single player or on a host, commands are handled directly.
- **Server to client:** the reply text, to the sender only. Questline announcements go to all players through the game's chat.
- **What the server stores:** the two world-storage files above, the mod's contracts in the game's contract system, and balance changes on NPC identities (SimpleStore funding).
- **Per check cost:** per tracked contract two dictionary lookups; per qualifying block one Custom Data parse (only if it has our sections); per store `GetStoreItems`; per faction station its item list; at most `MaxNewPerRefresh` `AddContract` calls. `/econ status` shows the last check's ms. Not yet measured on a large world (T13).
- **How it looks to admins and anti-cheat:** an ordinary server-side mod posting player-made contracts and changing NPC balances through the ModAPI.
- **Outside network use:** none. **Files outside world storage:** none.

## 9. Key flows
### 9.1 Refresh (every RefreshMinutes; also `/econ refresh`)
1. `ReadStorePrices`: the cheapest offer per item over registered store blocks and NPC station items.
2. `Reconcile` each tracked contract:
   - **Ended** (gone from the contract system, or its finished flag set): a finish goes to the stats, and a questline step moves to the next step. Otherwise it failed, was abandoned or deleted: the game has refunded the owner, so the reward is credited back to that owner. A hand-placed contract then goes on cooldown.
   - **Taken:** marked as seen active.
   - **Stale** (untaken, and its block is gone, it's past RotateHours, or its mode was switched off): withdrawn.
3. `Questlines` (if HandPlaced or Both).
4. For each qualifying block: hand-placed sections, then random contracts up to MaxPerBlock, within the MaxNewPerRefresh budget. Questline contracts don't count toward the per-block numbers.

### 9.2 Post and fund
Acquisition contracts: the game moves handed-in items from the contract block into conveyor-connected inventories, so a block with no connected cargo container can't take hand-ins. The mod still posts the contract, but logs it once per block and contract.

In SimpleStore mode with an NPC owner, `Fund` runs first: it uses the owner's credit if that covers the reward, otherwise `RequestChangeBalance(owner, shortfall)` and counts that as minted. Then `AddContract`. If that fails after funding, it funds the full reward once more and retries; a second failure is credited, and one warning is logged. On success it stores a `Tracked` record and hooks `OnContractSucceeded`. In OwnerBudget mode the real balance pays; if it can't, no contract and one warning.

### 9.3 Questline
A step is posted with an announcement: "<name> (step i of n): <Text> Contract at <block> on <grid>, pays X". When a player finishes it, the hook sets a flag; about 2 s later QuestTick runs Reconcile and Questlines, so the next step goes up quickly. A failed step is posted again at the next check. An edited untaken step is replaced. After the last step: the Done message, the cooldown, then finished for good if Repeat is false. Deleting a questline takes its untaken step down and forgets its state.

### 9.4 Job Board export
On command only: one 15 m sphere query around the admin for a block with subtype `JudgeJobBoard`. Preview by default. `write` only proceeds if the board's Custom Data is empty or starts with the marker; `force` backs up the old text to world storage first.

### 9.5 Load and unload
On load (server): read config and state, hook `OnContractSucceeded` on tracked contracts that still exist. The first check runs 60 s later. On unload: handlers unregistered; state is written by the game's save, not on unload.

### Money model
- **Game rules for player-made contracts:** the reward is taken from the start block's owner when posted, refunded on fail, abandon or delete, and paid to the player on finish. Collateral is taken from the player on accept and returned on finish. Untaken contracts never expire by themselves, so the mod withdraws stale ones.
- **SimpleStore (default):** NPC owners get exactly the reward before posting, and refunds are reused as credit. Only finished contracts add money to the server, like Simple Store's NPC stores.
- **OwnerBudget:** the real balance pays; the mod adds nothing.
- **Caps:** per-item pay is at most `StoreCapPercent` (75%) of the cheapest store offer, for random contracts, Job Board exports, and (with `CapHandPlacedPays`) hand-placed and questline acquisitions. Hauling has no item to resell; it's bounded by its reward settings and distance.

## 10. Build, run, release
- **Prerequisites:** .NET SDK (any recent; the project targets .NET Framework 4.8.1, like the game), Space Engineers installed (the csproj references its `Bin64` DLLs), PowerShell.
- **Build (compile check only):** `dotnet build -c Release` in `Source/`. Expected: 0 warnings, 0 errors. The game compiles the `.cs` files itself; the build just catches errors early.
- **Install for testing:** `powershell -ExecutionPolicy Bypass -File Stage-Mod.ps1` copies `Data/` (and `Textures/`, `thumb.jpg` if present) to `%AppData%\SpaceEngineers\Mods\EconomyMod`. Add the local mod to a world and load it; check the game log for `[EconomyMod]` lines and the "mod errors" notice.
- **Tests:** TESTING.md.
- **Release:**
  1. Blocking items at the top of this file are done; the project owner has seen it work and OKs the upload.
  2. Update CHANGELOG.md and this file's Status.
  3. Stage, then publish from the game's Mods screen. The game writes `modinfo.sbmi` (holds the publisher's Steam ID) in the staged folder: it is never committed (`.gitignore`).
  4. Record the workshop id in the README and CHANGELOG.

## 11. Known limits and risks
| ID | Limit / risk | Effect | Mitigation or plan |
|---|---|---|---|
| R1 | `OnContractSucceeded` may not fire for player-made contracts, or may be lost before the load-time hook | Finishes counted as failures; questlines don't advance | T6 and T9 test it. Fallback: the static `MyVisualScriptLogicProvider.ContractFinished` (only for contracts with a definition id) or balance checks |
| R2 | NPC owner without a bank account | `RequestChangeBalance` does nothing; AddContract fails | Logged once per block; shows in status |
| R3 | `GetStoreItems` on Simple Store blocks may not return its live offers | Cap missing for those items | T8 |
| R4 | Questline announcements to all players | Noise on a busy server | Add a config switch if needed |
| R5 | Nexus: a player takes a contract and changes sector | Contract stays on its sector | Documented; keep durations short |
| R6 | Items no store sells | No cap beyond the multiplier | Set `[Prices]` for them |
| R7 | The credit ledger is the mod's own estimate | An admin changing an NPC balance makes it wrong | The retry path recovers; the M5 ledger will show it |
| R8 | `Minted` counts top-ups, not what players received | Status overstates new money | M5 ledger |

## 12. Open questions and roadmap
**Open**
- Final name (project owner, before the first upload).

**Roadmap**
1. **M4:** test rounds 1 and 2, then fixes; first workshop upload.
2. **M5:** money-flow ledger (F12): created and destroyed per source, `/econ money`.
3. **M6:** grid editor in the terminal panel (F11).
4. **M7:** per-player questlines (F10): `MyContractCustom` with `CustomCanActivateContract` (only the player on that step may accept), own delivery checks, per-player state, shared questline text.
5. **M8:** opt-in dynamic store pricing (F13).
6. **Later:** sinks and fees (F14); `MyModScreen` windows; store editor merge (F15); a mod-message API with Judge's Job Board (needs its author); random questlines from templates.

---

## Appendix A: game code findings (1.211.019, checked 2026-12-26)
- `MySessionComponentContractSystem` always loads. `MySessionComponentEconomy` also loads with the economy off (it checks EnableEconomy inside); its definition is used by the contract generator.
- Vanilla random contracts come only from `MySessionComponentEconomy` for NPC faction stations, and only with EnableEconomy on.
- `IMyContractSystem.AddContract(contract)` needs a contract block start. Creation goes through `MyContractGenerator.CreateCustom*Contract`, which needs the start and end blocks to have the same owner, needs an end block, checks the owner's balance, then takes the reward; the contract is player-made with no discard timer.
- `RemoveContract`: inactive → removed and refunded to the owner; active → failed. `GetContractById` covers active and inactive.
- Mod contract classes (`Sandbox.ModAPI.Contracts`): Acquisition, Hauling, Escort, Search, Repair, Bounty, PvEBounty, Salvage, GridHauling, Custom.
- `MyContract.Finish` pays, raises `OnContractSucceeded`, and calls `MyVisualScriptLogicProvider.ContractFinished` only if a definition id exists. Failing or abandoning refunds the reward and collateral as described in §9.
- `IMyPlayerCollection.RequestChangeBalance(identityId, amount)` changes the balance directly on the server and works for NPC identities. `TryGetSteamId(identityId) == 0` means an NPC.
- `MyContractBlock` doesn't check power or the economy setting to list contracts.
- Stores: `IMyStoreBlock.GetStoreItems`, `IMyStoreItem` (Item, Amount, PricePerUnit, StoreItemType, OnTransaction). NPC station items via `IMyFaction.Stations[].StoreItems` (price and amount settable, nothing can be added).
- `MyModScreen` is whitelisted (self-drawn mod screens).
- `MyVisualScriptLogicProvider.SendChatMessage(msg, author, playerId 0 = all, font)`.

## Appendix B: prior art surveyed (2026-12-26, from workshop descriptions)
Nothing found puts configurable or random contracts on hand-placed blocks with the economy off.
- **Contracts:** Economy Balance: Contracts (3843562509, needs the economy); GNU_Contracts (3847879933, own board and UI, the closest); ESAPI (3735217223, needs the economy); Disable Space Contracts (3722457790); TGE Factions and Contracts (3863259547, needs MES).
- **Stores:** NPC Shop Market (3683256071); Unlimited Store (3626472479); EconomyCore (3762227267, MIT).
- **Player trade:** Trade Box (3843523788), Grid Market (3831654265).

## Appendix C: Judge's Job Board (workshop 3852814173), what we learned
Reference only: no licence in its files, so none of its code is used. Credit to its author for the format the export follows.
- Its own block (`FunctionalBlock` / `JudgeJobBoard`), with jobs written in the block's Custom Data (job sections such as `[Job: name]`, board keys Title, Range, Show, RotateHours and a GPS line; job keys Needs, Pays, CooldownHours, Claims).
- An admin loads the text with `/jobs load` near the board. It keeps its own state, which other mods can't read, and has no API for other mods. It uses network channels 48213–48217.
- Its item list suggests paying about 75% of store value; this mod's default store cap (D-8) follows that rule.

## Appendix D: Simple Store (workshop 3243498681; Lite 3473874189), what we learned
Reference only: no licence in its files, so none of its code is used.
- The block uses vanilla player-store offers and orders. The owner works as a pass-through: sales to players are refunded to the owner, purchase income is removed except a small fee, and an NPC owner is given a very large balance. Net effect: what players earn is new money and what they spend is removed.
- Lite charges a small fee to the owner and pays orders from the owner's real balance.
- This mod's default funding (D-5) follows the same idea: top up NPC owners so only finished contracts create money.

## Appendix E: economy overhaul scope (2026-12-30)
- **A mod can:** contracts and questlines (done); pricing of player and Simple Store stores and NPC station prices and amounts; supply and demand; a money-flow ledger, sinks (`OnTransaction`), interest; admin and faction-leader editors and `MyModScreen` windows; `.sbc` changes.
- **A mod can't:** replace the vanilla store and contract screens, add NPC station items from a script, use Harmony, or run cross-sector markets (needs a Torch plugin).
- Estimate: 6–10 more work sessions plus testing. Balance is the hard part, so the ledger comes first.

## Appendix F: the original request (2026-12-26, summarised)
Switches in the mod's config file, per server. For example, a server with hand-placed stores and EnableEconomy off can still get contracts, hand-placed or dynamic random ones. Stores: leave hand-placed ones alone, or mod pricing. Server impact matters.
