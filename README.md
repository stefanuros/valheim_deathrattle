# For Whom the Bell Tolls

A standalone BepInEx mod for Valheim that announces player deaths:

1. Plays an embedded death bell when a player dies.
2. Shows a cause-of-death message in the center of the dying player's screen.
3. Adds the death message to the chat window.
4. Shows other players' deaths in the top-left notification area.
5. Generates messages for creatures, bosses, other players, falls, drowning, burning, and the rest of Valheim's death types.
6. Supports per-creature messages through an optional `creature_messages.txt` file.
7. Adds a **Death Bell** volume slider to **Settings → Audio**.

Valheim's built-in "YOU DIED!" center message is suppressed while the mod shows its own, so the two no longer overlap.

## Compatibility

**For Whom the Bell Tolls is a standalone replacement, not a companion patch.** It is not compatible with:

- [Deathrattle](https://thunderstore.io/c/valheim/p/Onslaught/Deathrattle/) (`com.server.deathrattle`)
- The old Deathrattle SFX Fix (`com.stefanuros.deathrattle.sfxfix`)

Running it alongside either one produces duplicate bells and death messages. Remove Deathrattle and delete the old `BepInEx/plugins/DeathrattleSfxFix/` folder before installing this mod.

## Files

```text
valheim_deathrattle/
├── .gitignore
├── README.md
├── ForWhomTheBellTolls/            # Copy this folder into BepInEx/plugins/
│   └── ForWhomTheBellTolls.dll
└── src/                            # Source & build files
    ├── ForWhomTheBellTolls.cs
    ├── ForWhomTheBellTolls.csproj
    ├── build.ps1
    └── death_bell.wav
```

- `ForWhomTheBellTolls/ForWhomTheBellTolls.dll` — compiled plugin (`com.stefanuros.forwhomthebelltolls`) with `death_bell.wav` embedded.
- `src/ForWhomTheBellTolls.cs` — BepInEx plugin. It patches:
  - `Game.Start` to register the death notification RPC.
  - `Player.OnDeath` to build the death cause, play the bell, show the local message, and broadcast the cause.
  - `Character.RPC_Damage` to remember the last hit taken by the local player, as a fallback when `m_lastHit` is unavailable.
  - `MessageHud.ShowMessage` to drop Valheim's built-in `$msg_youdied` center message while the mod's own message is shown.
  - `Valheim.SettingsGui.AudioSettings.Initialize` to clone the Effects slider row and add a **Death Bell** slider.
  - `Valheim.SettingsGui.AudioSettings.OnBack` so pressing Back reverts the Death Bell slider like the game's other audio sliders.
- `src/ForWhomTheBellTolls.csproj` — optional `netstandard2.1` project file for building with the .NET SDK on Windows or Linux.
- `src/build.ps1` — PowerShell build script using Windows' built-in `csc.exe` (no .NET SDK required) to compile `ForWhomTheBellTolls/ForWhomTheBellTolls.dll`.
- `src/death_bell.wav` — 16-bit PCM WAV embedded into the DLL.

## How death messages are chosen

The dying player's client sends the death cause (hit type, attacker prefab, attacker name, and flags) to every connected client. Each client then formats the message using **its own** `Messages` config, so the same death can look different to different players if their configs differ.

The format is chosen in this order:

1. `Messages.ShowCauseOfDeath = false`, or the cause could not be determined → `Messages.UnknownCause`.
2. The attacker is another player → `Messages.KilledByPlayer`.
3. The attacker is a creature or boss:
   - a matching entry in `creature_messages.txt` → that entry;
   - otherwise a boss → `Messages.KilledByBoss`;
   - otherwise → `Messages.KilledByCreature`.
4. The hit type is one of Valheim's environmental death types (Fall, Drowning, Burning, and so on) → the matching `Messages.<HitType>` entry.
5. No match → `Messages.UnknownCause`.

Only "direct" hits (enemy hit, player hit, or undefined) use the attacker. A fall with a nearby creature is still reported as a fall.

### Creature-specific messages

The built-in creature messages live in the DLL. To override them, place a `creature_messages.txt` file **next to the DLL**:

```text
<profile>/BepInEx/plugins/ForWhomTheBellTolls/creature_messages.txt
```

Format:

```text
# Lines starting with # are comments.
# PrefabName = message
# {0} = dead player's name, {1} = creature's in-game name

Boar = {0} was gored by a Boar
GoblinKing = {0} was obliterated by Yagluth
```

- Prefab names are matched case-insensitively.
- If an exact prefab name is missing, trailing `_` segments are removed one at a time. For example, `Fenring_Cultist_Hildir` tries `Fenring_Cultist` before `Fenring`.
- Creature entries take precedence over the generic `KilledByBoss` and `KilledByCreature` templates.
- If no file is present, the embedded defaults are used.

The game log prints `Killed by creature prefab '...' (...)` whenever a creature kills a player. Use that line to find the prefab name for a missing entry.

## Rebuilding

Without the .NET SDK (Windows built-in compiler):

```powershell
.\src\build.ps1
```

Or with the .NET SDK:

```powershell
dotnet build src\ForWhomTheBellTolls.csproj -c Release
```

On Linux with the .NET SDK installed, run:

```bash
dotnet build src/ForWhomTheBellTolls.csproj -c Release
```

The project auto-detects the Steam Valheim install and r2modman profile paths on both platforms. Override them if your paths differ:

```bash
dotnet build src/ForWhomTheBellTolls.csproj -c Release \
  -p:ValheimManagedDir="$HOME/.local/share/Steam/steamapps/common/Valheim/valheim_Data/Managed" \
  -p:BepInExCoreDir="$HOME/.var/app/io.github.ebkr.r2modman/config/r2modmanPlus-local/Valheim/profiles/Default/BepInEx/core"
```

## Installing

Copy the `ForWhomTheBellTolls/` folder (which contains only `ForWhomTheBellTolls.dll`) directly into `BepInEx/plugins/`.

### Prerequisites

- `BepInExPack_Valheim` installed.
- No other death-announcement mod installed (see [Compatibility](#compatibility)).

### Option 1: Thunderstore Mod Manager / r2modman (Recommended)

Mod managers load plugins from your **profile folder**, not from the Steam Valheim install folder.

1. Open **Settings → Locations → Browse profile folder**:
   - **Thunderstore Mod Manager (Windows):** `%APPDATA%\Thunderstore Mod Manager\DataFolder\Valheim\profiles\<Profile>\`
   - **r2modman (Windows):** `%APPDATA%\r2modmanPlus-local\Valheim\profiles\<Profile>\`
   - **r2modman (Linux):** `~/.config/r2modmanPlus-local/Valheim/profiles/<Profile>/`
   - **r2modman (Linux, Flatpak):** `~/.var/app/io.github.ebkr.r2modman/config/r2modmanPlus-local/Valheim/profiles/<Profile>/`
2. Copy the entire `ForWhomTheBellTolls/` folder from this repository into `BepInEx\plugins\` inside that profile folder (resulting in `BepInEx\plugins\ForWhomTheBellTolls\ForWhomTheBellTolls.dll`).
3. Launch Valheim using **Start modded** in the mod manager.

### Option 2: Manual BepInEx Install (No Mod Manager)

Copy the entire `ForWhomTheBellTolls/` folder into `<Valheim directory>/BepInEx/plugins/`, resulting in:

```text
<Valheim directory>/BepInEx/plugins/ForWhomTheBellTolls/ForWhomTheBellTolls.dll
```

## Configuration

The plugin writes `BepInEx/config/com.stefanuros.forwhomthebelltolls.cfg` on first launch.

### Audio

- `Audio.Volume` (default `1`, range `0`–`1`) — volume of the death bell. The same value can be changed with the **Death Bell** slider in **Settings → Audio**.

The bell is routed through Valheim's GUI/SFX mixer, so it is also affected by the game's **Effects** slider. The total bell volume is therefore `Effects × Death Bell`.

### Notifications

- `Notifications.Chat` (default `true`) — show death messages in the chat window.
- `Notifications.GameNotification` (default `true`) — show other players' death messages in the top-left notification area.

`Notifications.Chat` and `Notifications.GameNotification` apply to the client displaying the message.

### Messages

- `Messages.ShowMessage` (default `true`) — show a message in the center of the screen when **you** die.
- `Messages.ShowCauseOfDeath` (default `true`) — use cause-of-death messages. If `false`, always uses `UnknownCause`.
- `Messages.UnknownCause` (default `{0} had fallen`) — used when the cause can't be determined.
- `Messages.KilledByCreature` (default `{0} was slain by a {1}`) — generic creature message.
- `Messages.KilledByBoss` (default `{0} was slain by {1}`) — generic boss message.
- `Messages.KilledByPlayer` (default `{0} was slain by {1}`) — killed by another player.
- `Messages.Fall`, `Messages.Drowning`, `Messages.Burning`, `Messages.Freezing`, `Messages.Poisoned`, `Messages.Water`, `Messages.Smoke`, `Messages.EdgeOfWorld`, `Messages.Impact`, `Messages.Cart`, `Messages.Tree`, `Messages.Self`, `Messages.Structural`, `Messages.Turret`, `Messages.Boat`, `Messages.Stalagtite`, `Messages.Catapult`, `Messages.CinderFire`, `Messages.AshlandsOcean`, `Messages.AshlandsLava`, `Messages.Incinerator`, `Messages.DrawBridge` — one entry per Valheim death type.

`{0}` is always the dead player's name. `{1}` is the creature, boss, or killer's name where applicable.

`Messages.ShowCauseOfDeath`, the message templates, and `creature_messages.txt` are applied by the client doing the formatting. The center message is only shown to the dying player; chat and top-left notifications use each receiving player's own config.

## Multiplayer

- Every player who wants to see death announcements must install the mod. Clients without it silently ignore the notification RPC.
- The dying player's client detects the death and broadcasts it. The server does **not** need the mod installed.
- Only deaths of players who have the mod installed are announced.
- The bell plays on each modded client that receives the notice.

## Verifying It Works

1. After launching modded Valheim, check `BepInEx/LogOutput.log` (in your profile folder or Valheim folder) for:
   - `Patched 6 game hook(s).`
   - `Loaded 58 creature-specific death messages.` (the exact count depends on your `creature_messages.txt`)
   - `Added the Death Bell volume slider to Valheim's Audio settings.`
   - `Routed the death bell to mixer group '...'` (once the bell first plays)
   - `Suppressed Valheim's built-in death message while showing the mod's own.` (once you die)
2. Open **Settings → Audio** and adjust the **Death Bell** slider to verify the bell's volume changes independently of **Effects**. Pressing **Back** should restore the previous value.
3. Have another player die while you are connected: the death message should appear in your chat window and in the top-left notification area, but not in the center of your screen.
4. When you die, the message should appear in the center of your screen and in your chat window.

If a death shows `UnknownCause`, check the log for `No message for hit type '...'` and add the missing `Messages.<HitType>` entry, or check whether the creature needs a `creature_messages.txt` entry.

## Uninstalling

Delete the `BepInEx/plugins/ForWhomTheBellTolls/` folder and, if you like, `BepInEx/config/com.stefanuros.forwhomthebelltolls.cfg`.

Deleting the mod also restores Valheim's built-in "YOU DIED!" center message.
