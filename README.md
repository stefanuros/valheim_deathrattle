# Valheim Deathrattle Volume Patch

A companion BepInEx Harmony patch for the Valheim mod [Deathrattle](https://thunderstore.io/c/valheim/p/Onslaught/Deathrattle/) (`com.server.deathrattle`) that routes Deathrattle's audio output through Valheim's Effects mixer group so its volume is controlled by the in-game **Effects** volume slider.

## Files

- `DeathrattleSfxFix.cs` — BepInEx plugin (`com.stefanuros.deathrattle.sfxfix`) that patches `Deathrattle.DeathrattlePlugin.Source` and `Play` to assign `AudioMan.instance.m_guiMixer` (falling back to `SFX` on `m_masterMixer`), both of which track Valheim's Effects slider.
- `DeathrattleSfxFix.csproj` — Optional `netstandard2.0` project file for building with the .NET SDK (`dotnet build -c Release`).
- `build.ps1` — PowerShell build script using Windows' built-in `csc.exe` (no .NET SDK required) to compile `dist/DeathrattleSfxFix.dll`.
- `dist/DeathrattleSfxFix.dll` — Compiled companion plugin DLL.

## Rebuilding

Without the .NET SDK (Windows built-in compiler):

```powershell
.\build.ps1
```

Or with the .NET SDK:

```powershell
dotnet build -c Release
```

## Installing

Copy `dist/DeathrattleSfxFix.dll` into your BepInEx plugins folder (e.g. `BepInEx/plugins/DeathrattleSfxFix/DeathrattleSfxFix.dll` inside your Valheim or Thunderstore Mod Manager profile folder).
