# White Knuckle — Endless Save (BepInEx Mod)

A **BepInEx 5 + HarmonyX** mod for **White Knuckle** that replicates Campaign's **Save & Continue** and **Biological Backup (Floppy Disk)** saving system across all **Endless** modes.

---

## Features

1. **Zone Secured in Endless Break Rooms:** Entering an Endless Break Room / Safe Area marks the room as **Zone Secured**, enabling the native Pause Menu **Save & Quit** button.
2. **Biological Backup (Floppy Disk) Saves & Death Revives:** Injects Campaign's **Biological Backup** app onto Endless Upgrade Consoles, enables floppy disk saves, automatic revive at your latest disk save on death, save migration/recycling, **Unsafe Exit**, and swaps the "no-save" red-X console visual to the Campaign console visual.
3. **Native Main Menu UI:** Ensures **Continue: `<Area> (<m>)`** and **New Run** buttons (with overwrite confirmation) appear on Endless mode screens whenever a saved session exists.
4. **Endless World Reconstruction:** Fixes vanilla session saving/loading for Endless loops and multi-region queues so rooms, regions, subregions, seed, climb distance, ascent, score, inventory, perks, buffs, roaches, and Mass state restore reliably.
5. **Leaderboard Integrity (Always Enforced):** Steam leaderboard submissions are unconditionally disabled on any Endless run that used saving or disk revives.

---

## Configuration (`BepInEx/config/EndlessSave.cfg`)

| Option | Default | Description |
| :--- | :---: | :--- |
| `EnableDiskSavesInEndless` | `true` | Enables Floppy Disk saves (*Biological Backup*), death revives, migration/recycling, and *Unsafe Exit* on Endless Upgrade Consoles. |
| `AutoSecureBreakRooms` | `true` | Automatically marks Endless Break Rooms / Safe Areas as *Zone Secured* for *Save & Quit* without requiring a save disk. |
| `RequireDiskToSecureZone` | `false` | Matches Campaign strictly: Break Rooms only become *Zone Secured* after formatting or migrating a save disk at that terminal. |
| `AllowSaveAnywhere` | `false` | Allows *Save & Quit* from the pause menu in any Endless room. |
| `AutoSaveOnEnterBreakRoom` | `false` | Automatically writes a `.session` file on entering an Endless Break Room. |
| `AllowInIronKnuckle` | `false` | Allows saving Endless runs with the Iron Knuckle modifier enabled. |
| `DeleteSessionOnLoad` | `false` | Deletes the `.session` file immediately upon loading (strict anti-save-scum) instead of on permadeath/restart/new run. |

---

## Building

Requirements:
- [.NET SDK](https://dotnet.microsoft.com/) (targeting `netstandard2.1`)
- A local **White Knuckle** installation (defaults to `D:\SteamLibrary\steamapps\common\White Knuckle`)

Build & package for r2modman / Thunderstore:
```powershell
.\package.ps1
```

To override the game directory on another machine, create a `LocalPaths.props` file (git-ignored):
```xml
<Project>
  <PropertyGroup>
    <GameDir>C:\Program Files (x86)\Steam\steamapps\common\White Knuckle</GameDir>
  </PropertyGroup>
</Project>
```

---

## Installing via r2modman / Gale

1. Select **White Knuckle** and install **`BepInExPack`**.
2. Go to **Settings → Profile → Import local mod**.
3. Select the generated package in `dist/EndlessSave-<version>.zip`.
4. Launch with **Start modded**.

---

## Project Structure

- `src/Plugin.cs` — BepInEx entry point and Harmony patch registration.
- `src/EndlessSaveConfig.cs` — Configuration entries (`EndlessSave.cfg`).
- `src/EndlessHelpers.cs` — Endless mode, Break Room, terminal, and save-name helpers.
- `src/Patches/SafeZonePatches.cs` — Safe zone state management, Pause Menu toggle, and optional auto-save.
- `src/Patches/SessionSaveLoadPatches.cs` — Session capture/load fixes (`SaveState.Save`, `SaveSessionToFile`, `LoadSession`, distance/ascent restoration, Mass state).
- `src/Patches/WorldLoaderPatches.cs` — Endless level queue reconstruction on save reload and disk revive.
- `src/Patches/GamemodeMenuPatches.cs` — Native Continue / New Run UI injection on Endless mode panels.
- `src/Patches/DiskBackupPatches.cs` — Biological Backup app injection, floppy reader unlock, Iron Knuckle override, and disk revive hooks.
- `src/Patches/AssetLookupHelper.cs` — Cached game asset database and template lookups (Biological Backup, floppy reader, Campaign console, fallback facility).
- `src/Patches/ConsoleVisualsHelper.cs` — Campaign console mesh/material/sprite visual swapping on Endless Upgrade Consoles.
- `src/Patches/LeaderboardPatches.cs` — Unconditional leaderboard submission block for saved/revived Endless runs.
