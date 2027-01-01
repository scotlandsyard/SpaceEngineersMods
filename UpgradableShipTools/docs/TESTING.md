# Upgradable Ship Tools: testing

## Test plan
| ID | What is checked | How | Covers |
|---|---|---|---|
| T1 | Scripts load, no mod errors, info line `Upgrades (8 ports)` | Automated | F1, §4 |
| T2 | Power ratios with Power/Speed/Yield steps | Automated (offline test line) | F4 |
| T3 | Welder and grinder speed | Automated | F2 |
| T4 | Welder and grinder extended reach (1.2 x radius reached, vanilla doesn't) | Automated | F3 |
| T5 | Extended reach welds only up to just short of functional | Automated | F6 |
| T6 | Drill parked: speed gives nothing extra; yield x1.30 with 2 steps | Automated | F2, F3 |
| T7 | Drill pushed at 3 m/s: speed 2 gives about x1.39 | Automated | F2 |
| T8 | Sensor sits at the vanilla spot | Automated | §9 |
| T9 | Real Speed/Yield modules connect to the ports and show the bonus | Automated (RealModules) | F1, F5 |
| T10 | In-game look (list below) | Manual, single player | F1, F8, F9 |
| T11 | Dedicated server checks 1-8 | Manual, Torch test server with a client | §8 |

**Automated:** a private in-game test harness runs the suite in a survival test world with this mod as its only mod. The orchestrator session schedules and runs it (D-3). Cases T2-T8 use the offline `UST-Test:` line; T9 uses real modules. The harness can't judge looks, or anything multiplayer.

**Manual in-game checks (T10), single player.** Stage the mod and restart the game fully first.
1. All three tools are in the G menu under Tools and SIC. They build through three stages with nothing floating.
2. Modules attach on all four sides of the back two spaces, up to 4 per tool, and the terminal shows the bonuses.
3. The back conveyor port connects.
4. The SIC badge (back) and lettering (front band) look right.
5. Survival: the welder pulls missing parts over conveyors; the grinder's parts land in it; fully ground blocks disappear.
6. A safe zone with welding, grinding and drilling off stops all extra work.

**Dedicated server checks (T11)**
1. The mod loads and the scripts compile.
2. The blocks build and show the Upgrades line.
3. to 8. With real modules: each effect works for a connected client, drill cuts show for a second player, power is right, and there are no errors in the server log.

**Environments:** single player (offline), and our own Torch test server. Never on The Destiny Universe until its admins approve.

## Not covered
- The in-game look (T10), not done by the user yet.
- Dedicated server checks 3-8.
- Safe zones, survival conveyor pull, and a second player seeing drill cuts.
- Other ship-tool mods; Linux/Proton.

## Results
Newest first. Game 1.211.x.

| Date | Version / commit | Environment | Result | Notes / results file |
|---|---|---|---|---|
| 2026-12-26 | e4ebed3 | Automated, SP | 14/14 pass | Includes RealModules. `2026-12-26_232922` |
| 2026-12-26 | 5647c4c | Automated, SP | 13/14 | RealModules: one module gave +50% (applied per port). Fixed in e4ebed3. `2026-12-26_232447` |
| 2026-12-26 | placeholder-model build (exact commit unverified) | Torch dedicated server | Checks 1-2 pass; 3 blocked | Loads, no UST errors; only "Resource not found" for vanilla icons. Check 3 needed real modules (D-4) |
| 2026-12-24 | 73d5c60 | Automated, SP | 10/10 pass | Speed x1.38, reach 1.2 x radius, light welded to 30.0/30 not functional, drill parked x1.00/yield x1.30, pushed x1.39. `2026-12-24_090712` |
| 2026-12-24 | 9c74783 | Automated, SP | 7/10 | Normal-reach check used a turned grid's world AABB (fixed in 73d5c60); test layout fixes. `2026-12-24_085409` |
| 2026-12-24 | 17240c5 | Automated, SP | 5/10 | Drill extra cuts on the same frame as vanilla cuts, power setter squares its value, offline Custom Data event never fires (all fixed in 9c74783). `2026-12-24_084007` |
