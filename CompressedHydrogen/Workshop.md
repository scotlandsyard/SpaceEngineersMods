# Workshop text (paste-ready, Steam BBCode)

Thumbnail: `thumb.jpg` in this folder, shared by both variants (option B, all three blocks; Stage-Mod copies it into the staged mod).
Licence: MIT, "Scotlandsyard and contributors".

---

## Vanilla

**Title:** `Compressed Hydrogen (SIC)`

**Dependencies:** none

**Description:**

```
[h1]Compressed Hydrogen[/h1]
Store three times the hydrogen in the same space. Compress it at home, carry it as High Pressure gas, and feed your thrusters through a valve.

[b]No other mods needed.[/b] Works in Survival; in Creative tanks fill for free, so there is nothing to compress.

[h2]Blocks[/h2]
[list]
[*][b]Hydrogen Compressor[/b] (large grid, 2x2x3): turns hydrogen into High Pressure Hydrogen at 500 L/s. Uses ice and 1 GW of power while running, and draws hydrogen and a little oxygen from connected tanks. Has a status screen.
[*][b]High Pressure Hydrogen Tank[/b] (small grid, 2x2x1): holds 45,000 L, three times a vanilla small hydrogen tank. Explodes harder when full.
[*][b]High Pressure Valve[/b] (small grid, 1x1x2): releases up to 1,000 L/s of hydrogen from the HP tanks to your thrusters and engines. Shows the HP reserve on the hydrogen gauge.
[/list]

[h2]How to use it[/h2]
[list]
[*]Build the compressor on a station with hydrogen and oxygen tanks, ice and plenty of power.
[*]Put HP tanks and a valve on your ship, connected by conveyor. The compressor fills the HP tanks through connectors.
[*]Thrusters draw from the valve like a normal hydrogen tank.
[/list]
Thrusters cannot burn High Pressure gas directly; it always goes through a valve.

[h2]For server admins[/h2]
On first start the mod writes [b]CompressedHydrogen.xml[/b] into the world's mod storage. It sets compressor speed, ice and power use, gas costs, valve throughput, tank size and explosions, with an explanation for each value. Players get the server's values when they join, and the block descriptions show them. With Nexus, give every sector the same file.

[h2]Source and licence[/h2]
MIT licence. Made by Scotland Industrial Corporation (SIC).
```

---

## TDU

**Title:** `Compressed Hydrogen (SIC) - TDU`

**Dependencies:** TDU Server Mod Pack v2 (Workshop 3730259538). Add it as a required item on the Workshop page.

**Description:**

```
[h1]Compressed Hydrogen - TDU[/h1]
Store three times the hydrogen in the same space. Compress it at home, carry it as High Pressure gas, and feed your thrusters through a valve.

[b]Requires TDU Server Mod Pack v2.[/b] It provides the Caisirium gas and the ResistCell and EchoFragments components. For a version without dependencies, use Compressed Hydrogen (SIC).

Works in Survival; in Creative tanks fill for free, so there is nothing to compress.

[h2]Blocks[/h2]
[list]
[*][b]Hydrogen Compressor[/b] (large grid, 2x2x3): turns hydrogen into High Pressure Hydrogen at 500 L/s. Uses ice and 1 GW of power while running, and draws hydrogen and a little Caisirium from connected tanks. Has a status screen.
[*][b]High Pressure Hydrogen Tank[/b] (small grid, 2x2x1): holds 45,000 L, three times a vanilla small hydrogen tank. Needs ResistCell and EchoFragments. Explodes harder when full.
[*][b]High Pressure Valve[/b] (small grid, 1x1x2): releases up to 1,000 L/s of hydrogen from the HP tanks to your thrusters and engines. Shows the HP reserve on the hydrogen gauge.
[/list]

[h2]How to use it[/h2]
[list]
[*]Build the compressor on a station with hydrogen and Caisirium tanks, ice and plenty of power.
[*]Put HP tanks and a valve on your ship, connected by conveyor. The compressor fills the HP tanks through connectors.
[*]Thrusters draw from the valve like a normal hydrogen tank.
[/list]
Thrusters cannot burn High Pressure gas directly; it always goes through a valve.

[h2]For server admins[/h2]
On first start the mod writes [b]CompressedHydrogen.xml[/b] into the world's mod storage. It sets compressor speed, ice and power use, gas costs, valve throughput, tank size and explosions, with an explanation for each value. Players get the server's values when they join, and the block descriptions show them. With Nexus, give every sector the same file.

[h2]Source and licence[/h2]
MIT licence. Made by Scotland Industrial Corporation (SIC).
```
