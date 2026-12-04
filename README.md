# Machine Chip

A mod for **Probably Stolen**. Put a chip in a machine and it gets its own small screen on your HUD, showing the output and a status light. Click the screen to open the machine.

## Chips

| Chip | Works on |
|---|---|
| Farm Machine Module | Hydroponic systems (module bay), and animal cages / fish tanks (put it in the output of their auto butcher; dropping it on the cage or tank sends it there) |
| General Machine Module | Every other machine: evaporator, water purifier, furnace, chem machines, printers and so on (module bay) |

## Status lights

- Green, flashing: output is ready (evaporator: water evaporated; purifier: high quality water, shows liters)
- Yellow: working, or ready to run when you sleep
- Red: empty, not enough power, or missing a container / materials

## Controls

- Double-click a chip: settings (yellow light on/off, red light on/off, hide screen when no light is on, move the HUD, direction of the next screens, apply to this chip or all chips)
- Right-click a chip, Toggle: turn that chip on or off
- Click a screen: open the machine

## How to get the chips

Dr. Jackson drops by once, after day 12 or when you have 1000 credit (he must already be introduced). He gives you one of each module and two decryption chips.
A decryption chip goes in a cryptographic desequencer's chip slot. Feed the desequencer a corrupted or ruined module and it rebuilds it into a new Machine Module (about 1.5 days).

## Install

1. Unzip so the folder `MachineChip` ends up in the game's `Mods` folder: `<game folder>\Mods\MachineChip\`
2. Start the game, open Mods on the title screen, activate **Machine Chip**, restart the game.

## Notes

- The mod needs no special permissions (empty capability list).
- HUD position and direction are saved in the game's player preferences, not in the save file.
- Item art and the screen sprite are original pixel art made for this mod.

## Build from source

`dotnet build -c Release` with the game installed. Set `GameDir` in `MachineChip.csproj` to your game folder. The build copies the mod into `Mods\MachineChip`.
