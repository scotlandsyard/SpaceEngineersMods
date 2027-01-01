# Economy Mod: testing

## Test plan
| ID | What is checked | How | Covers |
|---|---|---|---|
| T1 | Loads with no mod errors; `EconomyMod.ini` written with defaults; `/econ status` replies | Manual, SP | F1, §4 |
| T2 | Hand-placed acquisition posts on an NPC-owned tagged block; finishing pays; it comes back after its cooldown | Manual, SP | F2, F3 |
| T3 | Hand-placed hauling between two same-owner blocks 2 km or more apart | Manual, SP | F3 |
| T4 | Editing an untaken section replaces it; deleting the section takes it down | Manual, SP | F3 |
| T5 | Random contracts up to MaxPerBlock; untaken ones rotate (small RotateHours) | Manual, SP | F4 |
| T6 | SimpleStore funding: NPC owner topped up; after an abandon the refund is reused (minted doesn't double) | Manual, SP | F5, R1 |
| T7 | OwnerBudget: an unfunded owner gets no contract and one log warning | Manual, SP | F5 |
| T8 | Store cap: a store selling the item lowers random and hand-placed pay (log line) | Manual, SP | F6, R3 |
| T9 | Save and reload: records kept; a contract accepted before the save still counts as finished | Manual, SP | §7.3, R1 |
| T10 | Job Board export: preview, write, `/jobs load` accepts it, refusal on foreign text, `force` with backup | Manual, SP with Judge's Job Board | F7 |
| T11 | Questline: start, next step within seconds, failed step reposted, Done and cooldown, reset | Manual, SP | F8 |
| T12 | Non-admins refused; replies reach a remote player | Manual, dedicated server + second client | §6, §8 |
| T13 | Server cost: `/econ status` last-check ms with many blocks and stores | Manual, SP then dedicated server | §8 |
| T14 | Form: an AI chat answer built from the form's prompt imports, and the mod accepts the output | Manual, browser + SP | F9 |

**Automated:** an in-game test harness (kept outside this repo) runs T1–T11 and T13 in single player, playing the player's part (accept, deliver, abandon) through the game's contract system. It skips the contract block's own range and access checks and the terminal screens; those stay for the hand test. The `Source/` build (`dotnet build -c Release`, 0 warnings) only checks that the scripts compile; it can't check the ModAPI whitelist or game behaviour. The form's script is syntax-checked with `node --check`.

**Environments:** single player (offline world, economy off) first; then our own dedicated server with a second client. Never on a community server before its admins approve.

## Manual checklist, round 1 (single player)
**Setup**
- [ ] Stage the mod (`Stage-Mod.ps1`). New offline world, Creative is fine, Economy **off**, local mod "EconomyMod" added (plus Judge's Job Board and Simple Store Block for T8 and T10 if wanted).
- [ ] A station grid owned by an NPC faction (admin menu, change owner). If that's awkward, set `PlayerOwnedBlocks=true` and use your own blocks, with credits of your own.

**T1 Load**
- [ ] No "mod errors" notice; the log has `[EconomyMod]` lines including "Wrote default EconomyMod.ini".
- [ ] `EconomyMod.ini` exists in the world's Storage folder; `/econ status` replies.

**T2 Hand-placed acquisition**
- [ ] Contract block A named `Station Contracts [Contracts]`, Custom Data:
  ```ini
  [Contract: Test plates]
  Needs=Component/SteelPlate 50
  Pays=20000
  CooldownHours=0.05
  ```
- [ ] `/econ refresh`: the contract shows in A's Contracts tab.
- [ ] Accept, deliver 50 steel plates, finish: you get 20,000.
- [ ] About 3 minutes later (`/econ refresh`) it's back.

**T3 Hand-placed hauling**
- [ ] Block B, same owner, 2 km or more away, named `Outpost Contracts [Contracts]`. On A add:
  ```ini
  [Contract: Mail]
  Type=Hauling
  To=Outpost Contracts [Contracts]
  Pays=30000
  ```
- [ ] `/econ refresh`, take it, fly the package to B, finish.

**T4 Edit and delete**
- [ ] Change Pays of an untaken contract, `/econ refresh`: replaced with the new pay.
- [ ] Delete the section, `/econ refresh`: its untaken contract is gone.

**T5 Random**
- [ ] `/econ refresh`: up to 3 random contracts per tagged block (hauling only if B is 2–60 km away).
- [ ] `[Random] RotateHours=0.02`, `/econ reload`, wait 2 minutes, `/econ refresh`: untaken random ones replaced.

**T6 SimpleStore funding**
- [ ] `/econ status` "credits created" goes up when contracts are posted on NPC blocks.
- [ ] Take a contract, abandon it, `/econ refresh`: a new one is posted and "credits created" doesn't go up by its full reward again.

**T7 OwnerBudget**
- [ ] `[Funding] Mode=OwnerBudget`, `/econ clear`, `/econ reload`, `/econ refresh`: an unfunded NPC owner gets no new contracts and one log warning.

**T8 Store cap**
- [ ] A store block offering steel plates at 100 each.
- [ ] Hand-placed `Needs=Component/SteelPlate 50` with `Pays=999999`: log "Pays lowered to 3,750", and the contract pays 3,750 (75% of 50 × 100).
- [ ] Random steel plate contracts never pay more than 75 per plate.

**T9 Save and reload**
- [ ] With an accepted contract open: save, exit, load.
- [ ] `/econ status` shows the same open contracts; finish the accepted one; "finished" goes up.

**T10 Judge's Job Board export**
- [ ] A Job Board with empty Custom Data; standing next to it, `/econ jobboard`: preview.
- [ ] `/econ jobboard write`: Custom Data filled; `/jobs load` accepts it; jobs show.
- [ ] A board with your own text: `write` is refused; `write force` writes and leaves a `JobBoardBackup_...` file in Storage.

**T11 Questline**
- [ ] Open `Tools/questline-builder.html`, load the example, set the hauling step's To (and any At) to A and B's names, copy the text into A's Custom Data.
- [ ] `/econ refresh`: chat shows the intro and "step 1 of 3"; the contract is on A.
- [ ] Finish step 1: within a few seconds chat announces step 2 and it's posted.
- [ ] Abandon step 2, `/econ refresh`: step 2 posted again.
- [ ] Finish all: Done message; `/econ quests` shows the cooldown.
- [ ] `/econ quest reset <name>`: starts again at the next refresh.

**T13** Note the "last check … ms" in `/econ status`. **T14** Build a prompt in the form, paste an AI chat's answer back in, import, and check the mod accepts the output.

**Send back:** the `[EconomyMod]` log lines and the boxes that failed, with what was seen.

## Round 2 (dedicated server)
T12 and T13, plus a repeat of T2, T6, T9 and T11 with a second client connected.

## Not covered
- By hand: the terminal screens (Contracts tab, accept and finish buttons), hand-in range, a real player's inventory and conveyor timing, the form (T14).
- Dedicated server and remote client (T12, round 2).
- Nexus multi-sector behaviour (needs a Nexus test cluster).
- Cost on a large community-server world (T13 gives a first number only).

## Results
| Date | Version / commit | Environment | Result | Notes |
|---|---|---|---|---|
| 2027-01-01 | b0df93e (tests bfe1e8f) | Automated, SP, Creative, economy off, with Judge's Job Board | 17/17 pass | T1–T11, T13, T7b (NPC owner without a bank account), T9 across a real save and reload, T10 with the real `/jobs load`. Measured: a check with 40 contract blocks and 5 stores took 1.4 ms, then 0.2 ms |
| 2027-01-01 | b0df93e | Automated | 16/17 | T10: test expected Claims=1, which the export leaves out as Judge's default (test fixed) |
| 2027-01-01 | 066549f | Automated | 9/17 | Found: no prices with the economy off (no random contracts or jobs), unknown items taken as other items; test rig needed cargo next to contract blocks. All fixed in b0df93e |
| – | 5aea8d6 | – | Not run | Round 1 checklist ready 2026-12-30 |
