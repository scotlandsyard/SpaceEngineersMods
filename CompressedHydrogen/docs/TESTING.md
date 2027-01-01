# Compressed Hydrogen: testing

## Test plan
| ID | What is checked | How | Covers |
|---|---|---|---|
| T1 | Clean load, no script or definition errors | Automated (Proving Ground) | all |
| T2 | First load writes `CompressedHydrogen.xml` with the defaults | Automated | F7 |
| T3 | Definitions after load match the file | Automated | F7 |
| T4 | Changed values apply after reload; descriptions show them; AdditivePerHP 0 removes the extra gas | Automated | F7 |
| T5 | Out-of-range value clamped and logged | Automated | F7 |
| T6 | Broken XML: defaults used, logged, file unchanged | Automated | F7 |
| T7 | New compressor LCD runs `CH_CompressorStatus` | Automated | F9 |
| T8 | Valve takes no gas in; max output = ValveMaxLitersPerSecond | Automated | F4 |
| T9 | No hydrogen tanks: "No hydrogen", no output | Automated | F1 |
| T10 | No extra-gas tank: "No Oxygen" / "No Caisirium", no output | Automated | F1 |
| T11 | Steady production: +5,000 L HP, -5,000 L hydrogen, -500 L oxygen / -100 L Caisirium, -100 kg ice over 10 s | Automated | F1, F2 |
| T12 | Not enough power: no production, "No power" | Automated | F1 |
| T13 | Stockpile tank is not drawn from | Automated | F6 |
| T14 | Thruster runs from HP tank + valve with no normal hydrogen tank | Automated | F4 |
| T15 | Valve off: thruster gets nothing | Automated | F4 |
| T16 | Valve fill = HP reserve, steady while thrusting | Automated | F5 |
| T17 | O2/H2 generator doesn't fill the valve | Automated | F4 |
| T18 | Full HP tank explodes bigger than a vanilla small tank | Automated | F3 |
| T19 | Charging stays exact under on/off demand (regression for D-6) | Automated | F2 |
| T20 | Terminal pad: "Press K" hint and F open the control panel | Manual | F10 |
| T21 | Fill levels and settings correct on a multiplayer client | Manual, dedicated server + second player | F7, §3 |
| T22 | Models, SIC marks, icons, console screen look right in game | Manual | F11 |

**Automated:** the Proving Ground test runner (separate tool, run by its own session) loads pristine copies of a TDU and a Vanilla Survival test world, stages the mod with `Stage-Mod.ps1`, and runs the tests above. Extra suites cover clamping (12 tests) and a broken settings file (11 tests). It can't cover multiplayer or the terminal pad.

**Manual in-game checks:**
1. Stage a version, restart the game fully, create an empty Survival world with the local mod (plus TDU Server Mod Pack v2 for TDU).
2. Build the compressor with hydrogen and extra-gas tanks, ice and enough power; connect a small grid with an HP tank and valve by connector.
3. Watch the status LCD go to "Compressing" and the HP tank fill.
4. Aim at the console pad: note whether the "Press K" hint shows and what F does.
5. Fly the small grid on the valve; check the hydrogen gauge.

**Environments:** offline single player on Windows (tested). Dedicated server and multiplayer client: not tested.

## Not covered
- Multiplayer / dedicated server fill levels and settings sync (needs a server and a second player).
- Terminal pad (hand test pending).
- Linux / Proton clients.

## Results
| Date | Version / commit | Environment | Result | Notes |
|---|---|---|---|---|
| 2026-12-26 | 29869d9 (released models) | Proving Ground, SP, pristine TDU and Vanilla worlds | 18/18 each | A first run in played-in saves had 1 failure per version from the saves, not the mod |
| 2026-12-26 | SIC logo build | In game, SP (user) | Pass after full restart | The placed compressor showed the marks only after a full game restart (stale model cache) |
| 2026-11-17 | a26dd4f | Proving Ground after the Warfare 3 update (build 1211017) | 18/18 each; clamp 12/12; broken 11/11 | No mod warnings |
| 2026-11-15 | a26dd4f | Proving Ground run 3 | 41/41 per version | Power fix confirmed: 0 L on too little power, steady output with enough |
| 2026-11-15 | 4644f32 | Proving Ground run 2 | Fail | Power check blocked all production (D-7) |
| 2026-11-15 | f8a155a | Proving Ground run 1 | All pass except power | Charging fix confirmed; weak-grid burst production found |
| 2026-11-11 | prototype | In game, SP (original author) | Pass | Basic loop, valve, gauge, explosion, custom models |
