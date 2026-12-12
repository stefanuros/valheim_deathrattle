# Valheim Deathrattle Patch

A companion BepInEx Harmony patch for the Valheim mod [Deathrattle](https://thunderstore.io/c/valheim/p/Onslaught/Deathrattle/) (`com.server.deathrattle`) that:
1. Routes Deathrattle's audio output through Valheim's Effects mixer group so its volume is controlled by the in-game **Effects** volume slider.
2. Disables Deathrattle's 3D death visuals (lightning bolt, ground arcs, point light, scorch/crack decals, and particles).
3. Replaces Deathrattle's center-screen death message for other players' deaths with a chat line and a top-left in-game notification. The dying player also gets the chat line, while keeping their center-screen message. Valheim's own "YOU DIED!" center message is suppressed so it no longer overlaps Deathrattle's message.
4. Replaces Deathrattle's built-in sounds (the Wilhelm scream and `teleport.wav` layer) with `src/death_bell.wav` (embedded directly inside the DLL) so only the death bell plays.
5. Adds a dedicated **Death Bell** volume slider to Valheim's **Settings → Audio** tab, so the bell can be adjusted independently of the Effects slider.

## Files

```text
valheim_deathrattle/
├── .gitignore
├── README.md
├── DeathrattleSfxFix/          # Copy this folder into BepInEx/plugins/
│   └── DeathrattleSfxFix.dll
└── src/                        # Source & build files
    ├── DeathrattleSfxFix.cs
    ├── DeathrattleSfxFix.csproj
    ├── build.ps1
    └── death_bell.wav
```

- `DeathrattleSfxFix/DeathrattleSfxFix.dll` — Compiled companion plugin DLL (`com.stefanuros.deathrattle.sfxfix`), with `death_bell.wav` embedded.
- `src/DeathrattleSfxFix.cs` — BepInEx plugin that patches:
  - `Deathrattle.DeathrattlePlugin.Source` and `Play` to assign `AudioMan.instance.m_guiMixer` (falling back to `SFX` on `m_masterMixer`), both of which track Valheim's Effects slider.
  - `Deathrattle.DeathrattlePlugin.BeamRoutine` to skip spawning all 3D death visuals.
  - `Deathrattle.Game_Start_Patch.RPC_PlayerDied`, `Deathrattle.DeathrattlePlugin.ShowMessage`, and `Deathrattle.DeathrattlePlugin.OnPlayerDied` to skip the center-screen death message for other players' deaths (preserving it for the local dying player), add the message to chat for everyone, and add the top-left notification for other players' deaths.
  - `Player.Message` to drop Valheim's built-in `$msg_youdied` center message ("YOU DIED!") when Deathrattle's own death message is enabled, so the two no longer overlap.
  - `Deathrattle.DeathrattlePlugin._clip` and `_layerClip` to play only the embedded `death_bell.wav` (replacing the Wilhelm scream and disabling `teleport.wav`).
  - `Valheim.SettingsGui.AudioSettings.Initialize` to clone the Effects slider row and add a **Death Bell** slider to the Audio tab. The slider writes to the `Audio.Volume` config entry and applies its value to the bell's AudioSource.
- `src/DeathrattleSfxFix.csproj` — Optional `netstandard2.1` project file for building with the .NET SDK on Windows or Linux.
- `src/build.ps1` — PowerShell build script using Windows' built-in `csc.exe` (no .NET SDK required) to compile `DeathrattleSfxFix/DeathrattleSfxFix.dll`.
- `src/death_bell.wav` — 16-bit PCM WAV embedded into the DLL to replace Deathrattle's built-in audio.

## Rebuilding

Without the .NET SDK (Windows built-in compiler):

```powershell
.\src\build.ps1
```

Or with the .NET SDK:

```powershell
dotnet build src\DeathrattleSfxFix.csproj -c Release
```

On Linux with the .NET SDK installed, run:

```bash
dotnet build src/DeathrattleSfxFix.csproj -c Release
```

The project auto-detects the Steam Valheim install and r2modman profile paths on both platforms. Override them if your paths differ:

```bash
dotnet build src/DeathrattleSfxFix.csproj -c Release \
  -p:ValheimManagedDir="$HOME/.local/share/Steam/steamapps/common/Valheim/valheim_Data/Managed" \
  -p:BepInExCoreDir="$HOME/.var/app/io.github.ebkr.r2modman/config/r2modmanPlus-local/Valheim/profiles/Default/BepInEx/core"
```

## Installing

Copy the `DeathrattleSfxFix/` folder (which contains only `DeathrattleSfxFix.dll`) directly into `BepInEx/plugins/`.

### Prerequisites
- `BepInExPack_Valheim` installed
- `Onslaught-Deathrattle` installed and enabled

### Option 1: Thunderstore Mod Manager / r2modman (Recommended)

Mod managers load plugins from your **profile folder**, not from the Steam Valheim install folder.

1. Make sure **Deathrattle** is enabled in your mod manager profile.
2. Open **Settings → Locations → Browse profile folder**:
   - **Thunderstore Mod Manager (Windows):** `%APPDATA%\Thunderstore Mod Manager\DataFolder\Valheim\profiles\<Profile>\`
   - **r2modman (Windows):** `%APPDATA%\r2modmanPlus-local\Valheim\profiles\<Profile>\`
   - **r2modman (Linux):** `~/.config/r2modmanPlus-local/Valheim/profiles/<Profile>/`
   - **r2modman (Linux, Flatpak):** `~/.var/app/io.github.ebkr.r2modman/config/r2modmanPlus-local/Valheim/profiles/<Profile>/`
3. Copy the entire `DeathrattleSfxFix/` folder from this repository into `BepInEx\plugins\` inside that profile folder (resulting in `BepInEx\plugins\DeathrattleSfxFix\DeathrattleSfxFix.dll`).
4. Launch Valheim using **Start modded** in the mod manager.

> Placing `DeathrattleSfxFix.dll` in its own `DeathrattleSfxFix\` subfolder instead of `Onslaught-Deathrattle\` prevents mod updates or toggling Deathrattle from overwriting or deleting the patch.

### Option 2: Manual BepInEx Install (No Mod Manager)

Copy the entire `DeathrattleSfxFix/` folder into `<Valheim directory>/BepInEx/plugins/`, resulting in:

```text
<Valheim directory>/BepInEx/plugins/DeathrattleSfxFix/DeathrattleSfxFix.dll
```

## Configuration

The plugin writes `BepInEx/config/com.stefanuros.deathrattle.sfxfix.cfg` on first launch:

- `Audio.Volume` (default `1`, range `0`–`1`) — volume of the death bell. The same value can be changed with the **Death Bell** slider in **Settings → Audio**.
- `Notifications.Chat` (default `true`) — show death messages, including your own, in the chat window.
- `Notifications.GameNotification` (default `true`) — show other players' death messages in the top-left in-game notification area.

Set either notification option to `false` to turn that delivery method off. The dying player still sees the normal center-screen message from Deathrattle (and the chat line, unless `Notifications.Chat` is off).

## Verifying It Works

1. After launching modded Valheim, check `BepInEx/LogOutput.log` (in your profile folder or Valheim folder) for:
   - `Replaced Deathrattle sounds with embedded death_bell.wav (disabled Wilhelm scream and teleport layer).`
   - `Patched Deathrattle (9 hook(s) installed).`
   - `Added the Death Bell volume slider to Valheim's Audio settings.`
   - Once a death sound triggers: `Routed Deathrattle AudioSource to mixer group '...'`
   - Once you die: `Suppressed Valheim's built-in 'YOU DIED!' center message while Deathrattle shows its own.`
2. Open **Settings → Audio** and adjust the **Death Bell** slider to verify the bell's volume changes independently of **Effects**.
3. Have another player die while you are connected: the death message should appear in your chat window and in the top-left notification area, but not in the center of your screen.
4. When you die, the message should also appear in your own chat window in addition to Deathrattle's center-screen message.

## Uninstalling

Delete the `BepInEx/plugins/DeathrattleSfxFix/` folder.
