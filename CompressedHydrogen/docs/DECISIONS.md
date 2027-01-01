# Compressed Hydrogen: decisions

One short record per real decision. Newest at the bottom, and never delete one. When a decision is reversed, add a new record and mark the old one "Superseded by D-n".

---

## D-1: Take over the prototype and keep it private until the author agrees to a licence
- **Date / by:** 2026-11-14, user
- **Status:** Superseded by D-10 (licence), D-11 (public repo)
- **Context:** a player on TDU started the mod and asked for it to be finished.
- **Options:** 1. help the author only; 2. take it over (maintain and publish).
- **Decision:** take it over; work in a private repo; don't name the author.
- **Why:** someone else's code, no licence yet.
- **Consequences:** no public release until D-10.

## D-2: Rebuild the models on Windows with a PowerShell port of the Linux build
- **Date / by:** 2026-11-15, user asked for Blender; session built the pipeline
- **Status:** Accepted
- **Context:** the author's model build (`build_models.sh`) needed Linux, Blender and Wine.
- **Options:** 1. keep the shipped .mwm files and never change models; 2. port the build.
- **Decision:** port it (`Build-Models.ps1`, native MwmBuilder through `MwmWrap`); keep the Linux script.
- **Why:** branding and fixes need model changes. A trial build gave all 22 models with the same sizes as shipped.
- **Consequences:** Blender 5.3 portable and the ModSDK are build prerequisites.

## D-3: One code base, two versions (TDU and Vanilla), oxygen as the Vanilla extra gas
- **Date / by:** 2026-11-15, user ("Let's go with the oxygen as the replacement")
- **Status:** Accepted
- **Context:** the prototype depended on TDU Server Mod Pack v2 (Caisirium gas, ResistCell and EchoFragments).
- **Options:** 1. TDU only; 2. a separate fork; 3. one code base with a variant file and staging swaps.
- **Decision:** 3. `Variants/<name>/.../CH_Variant.cs` plus exact-match swaps in `Stage-Mod.ps1`, which fails if a swap stops matching or a TDU name is left. Vanilla: oxygen 0.1 L per L HP; tank +2 Metal Grid +1 Superconductor.
- **Why:** one set of fixes for both; the same subtypes keep blueprints working in both.
- **Consequences:** never load both versions in one world.

## D-4: Per-world admin settings file, synced through a world variable
- **Date / by:** 2026-11-15, user asked for a real admin config; session chose the mechanism
- **Status:** Accepted
- **Context:** the prototype's "config" was a code file admins couldn't change without copying the mod.
- **Options:** 1. keep code constants; 2. a settings file read on the server and synced to clients.
- **Decision:** 2. `CompressedHydrogen.xml` in world storage, clamped, shared as world variable `CompressedHydrogen.Settings`, applied to definitions in `LoadData`. Pattern from workshop mod 2422592854.
- **Why:** world variables reach clients before definitions load (checked in the game code).
- **Consequences:** every Nexus sector needs the same file. Multiplayer sync not tested yet.

## D-5: Block descriptions follow the settings
- **Date / by:** 2026-11-15, user
- **Status:** Accepted
- **Decision:** the G-menu and block-info descriptions of all three blocks are rewritten from the values in use.
- **Why:** players see the server's real numbers.

## D-6: Charge gas from per-frame output
- **Date / by:** 2026-11-15, session after review and a Proving Ground test
- **Status:** Accepted
- **Context:** charging from a reading every 10th frame could undercharge when demand switched on and off.
- **Decision:** add up the output every frame on the server and charge that each step.
- **Why:** the test showed the gap on the old code and full charging on the fix.

## D-7: No output unless the grid can supply the compressor's full power
- **Date / by:** 2026-11-15, session after a Proving Ground finding
- **Status:** Accepted
- **Context:** on a weak grid the compressor still produced in bursts, because the gas generator only asks for standby power while idle.
- **Options:** 1. `IsPowerAvailable` on the sink (tried in 4644f32: always 0 for electricity); 2. grid distributor totals.
- **Decision:** 2 (a26dd4f): `MaxAvailable - TotalRequired + own input >= CompressorPowerMW`.
- **Why:** option 1 blocked all production; option 2 passed 41/41 per version.

## D-8: SIC branding and G-menu layout
- **Date / by:** 2026-12-26, user (placements picked from rendered options)
- **Status:** Accepted
- **Decision:** SIC badge (0.72 m) on the compressor's front receiver, a small armored "SIC" wordmark (0.30 x 0.155 m) under the console's vent grid, 0.14 m badges on the HP tank. One custom material `CH_SIC` (alpha-masked). Blocks also in the shared "SIC" category (same Name in every SIC mod so the game merges them). The compressor leaves the variant group; tank and valve keep a group named "High Pressure Tank and Valve". Extra-size blocks were proposed and declined.
- **Why:** faction branding on every SIC mod; a toolbar slot should hold one grid size.
- **Consequences:** first custom texture (~2.5 MB). The decal technique was changed to alpha-masked so the placed compressor shows the marks.

## D-9: Don't save gas owed across a reload
- **Date / by:** 2026-12-28, user ("I did not see an issue with the gas on world reload")
- **Status:** Accepted
- **Context:** gas produced but not yet charged is held in memory and lost on reload or grind.
- **Decision:** leave it.
- **Why:** small amounts (up to ~167 L per valve, ~83 L HP per compressor) and no issue seen in play.

## D-10: Release under MIT
- **Date / by:** 2026-12-28, user, with the original author's agreement
- **Status:** Accepted
- **Decision:** MIT, copyright "Scotlandsyard and contributors"; the original author stays unnamed. Publish the Vanilla version regardless; TDU admins decide for their server.

## D-11: Public repo as the only home
- **Date / by:** 2026-12-29, user
- **Status:** Accepted
- **Decision:** the mod lives in the public SpaceEngineersMods repo (folder MIT, repo GPL-3.0). The private copy was removed; private notes stay private. The README credits "a player on TDU" for starting it.

## D-12: Workshop thumbnail
- **Date / by:** 2026-12-28, user (option B of three)
- **Status:** Accepted
- **Decision:** one thumbnail with all three blocks, shared by both versions.
