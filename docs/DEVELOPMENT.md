# Development

C# 5 and Windows Forms on .NET Framework 4, with no other dependencies. `build.ps1` compiles everything under `src`.

## Layout

- `src\Core`: archive format, script loading, settings, patch and restore.
- `src\Features`: one class per group of game changes, and the randomizers.
- `src\UI`: the Setup tab with all options, and one tab per group with the details.
- `src\AssemblyInfo.cs`: the version, shown in the window title and used for the name of the release file.

To add an option: put its choices in `Profile`, implement `IFeature`, list it in `Features.All`, and add a `TrainerTab` to
`MainForm.pages`.

## How it works

- Stats are text scripts inside the `dat\*\other.dat` archives.
- Changed scripts are appended to the archive and its index is pointed at them. `trainer_manifest.txt` in the game folder
  records the settings and how to undo them.
- Battles can need more files than the original (an extra monster, a second attack). The archive's list of files is then
  rewritten; the manifest keeps the original beginning of the archive.
- Stun and freeze length, weapon recharge and immunities are not in the scripts but in `gorky17.exe`, which is patched in place.
  The manifest keeps the original bytes. There are several builds, with the same code at other
  addresses. `ExeVersion` in `GameExe.cs` finds the places by their code; if one is missing or differs, nothing is applied.
- OpenGorky reads the same archives but not `gorky17.exe`, so `OpenGorky.exe` gets those changes too (`OpenGorky.cs`). The
  places are found by their contents, tables in any layout, and never by version. A part that cannot be found for certain is
  skipped and reported. What is longer than the original goes into a new section at the end of the file.
  Its path is kept in `trainer_opengorky.txt` in the game folder. An OpenGorky that was updated or replaced meanwhile is left alone.
- Every **Apply** starts from the original files, so settings never stack.
- Everything is prepared in memory before anything is written, so an unexpected script leaves the game untouched.
- Where an ally shares an enemy's definition (Lamare's stats, Medusa's attacks), the trainer pins the ally to the original
  values.

## Command line

Without a change option the window opens. Each run replaces the settings applied before. The exit code is 0, or 1 with a
message on the error output.

| Option | |
|---|---|
| `--game <folder>` | game folder, otherwise found automatically |
| `--opengorky <OpenGorky.exe>` | also change this OpenGorky from now on; `none` stops that |
| `--profile <file>` | apply a saved profile; put it first, later options adjust it |
| `--health <percent>`, `--damage <percent>` | change enemy health or damage |
| `--short-stun`, `--short-freeze` | enemies lose one turn, not two |
| `--stat <ally.hro> <stat> <value>` | an ally's statistic |
| `--item <ally.hro> <item.s> <quantity>` | an ally's starting item |
| `--new-run <seed>` | random monsters, loot, immunities and armor with default options |
| `--randomize <seed>` | random immunities and armor |
| `--randomize-loot <seed>` | random loot |
| `--boost-healing` | with random loot: more healing |
| `--scarce-ammo` | with random loot: less ammunition |
| `--randomize-monsters <seed>` | random monsters and reinforcements |
| `--monster-strength <0-100>`, `--reinforcements <0-100>`, `--boss-reinforcements` | with random monsters |
| `--restore` | put the original files back |

## Release

1. Set the version in `src\AssemblyInfo.cs`.
2. Run `build.ps1 -Zip`.
3. Tag the commit, for example `v1.0`, and attach the zip from `release\` to a GitHub release.

If a randomizer changed, old seeds give other runs. Mention that in the release notes. Saved profiles keep their run, as they
hold the results and not only the seed.
