# EndlessSave

Replicates White Knuckle's Campaign **Save & Continue** functionality for all **Endless** modes.

## Features
- Enables Campaign's **Biological Backup (Floppy Disk)** save app on Endless terminals: format floppy disks for extra lives, **revive at your latest disk save on death**, migrate/recycle disk saves, and use **Unsafe Exit** from the Pause Menu.
- Automatically marks Endless Break Rooms / Safe Areas as **Zone Secured**, enabling the native Pause Menu **Save & Quit** button (or set `RequireDiskToSecureZone = true` to match Campaign strictly and require a disk save first).
- Adds native **Continue** and **New Run** buttons to Endless mode screens when a saved session exists.
- Fixes Endless procedural world reconstruction on reload and death-revive so multi-region loops and random rooms load cleanly.
- Preserves inventory, perks, buffs, roaches, score, travel distance, time, seed, and Mass speed/height.
- Always disables Steam leaderboard submission on Endless runs that used saving or disk revives to protect official leaderboards.
