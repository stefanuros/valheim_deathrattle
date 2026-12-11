# Valheim Deathrattle Volume Patch

A companion BepInEx Harmony patch for the Valheim mod [Deathrattle](https://thunderstore.io/c/valheim/p/Onslaught/Deathrattle/) (`com.server.deathrattle`) that routes Deathrattle's audio output through Valheim's Effects mixer group so its volume is controlled by the in-game **Effects** volume slider.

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
    └── build.ps1
```

- `DeathrattleSfxFix/DeathrattleSfxFix.dll` — Compiled companion plugin DLL (`com.stefanuros.deathrattle.sfxfix`).
- `src/DeathrattleSfxFix.cs` — BepInEx plugin that patches `Deathrattle.DeathrattlePlugin.Source` and `Play` to assign `AudioMan.instance.m_guiMixer` (falling back to `SFX` on `m_masterMixer`), both of which track Valheim's Effects slider.
- `src/DeathrattleSfxFix.csproj` — Optional `netstandard2.0` project file for building with the .NET SDK.
- `src/build.ps1` — PowerShell build script using Windows' built-in `csc.exe` (no .NET SDK required) to compile `DeathrattleSfxFix/DeathrattleSfxFix.dll`.

## Rebuilding

Without the .NET SDK (Windows built-in compiler):

```powershell
.\src\build.ps1
```

Or with the .NET SDK:

```powershell
dotnet build src\DeathrattleSfxFix.csproj -c Release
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
3. Copy the entire `DeathrattleSfxFix/` folder from this repository into `BepInEx\plugins\` inside that profile folder (resulting in `BepInEx\plugins\DeathrattleSfxFix\DeathrattleSfxFix.dll`).
4. Launch Valheim using **Start modded** in the mod manager.

> Placing `DeathrattleSfxFix.dll` in its own `DeathrattleSfxFix\` subfolder instead of `Onslaught-Deathrattle\` prevents mod updates or toggling Deathrattle from overwriting or deleting the patch.

### Option 2: Manual BepInEx Install (No Mod Manager)

Copy the entire `DeathrattleSfxFix/` folder into `<Valheim directory>/BepInEx/plugins/`, resulting in:

```text
<Valheim directory>/BepInEx/plugins/DeathrattleSfxFix/DeathrattleSfxFix.dll
```

## Verifying It Works

1. After launching modded Valheim, check `BepInEx/LogOutput.log` (in your profile folder or Valheim folder) for:
   - `Patched Deathrattle audio routing (2 hook(s) installed).`
   - Once a death sound triggers: `Routed Deathrattle AudioSource to mixer group '...'`
2. Adjust **Settings → Audio → Effects** in-game to verify Deathrattle's volume scales with the slider.

## Uninstalling

Delete the `BepInEx/plugins/DeathrattleSfxFix/` folder.
