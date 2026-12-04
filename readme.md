# MoonBox

## Intro
A small app to integrate Sunshine/Moonlight setups into Launchbox. 

## Building

MoonBox is a LaunchBox plugin, so `MoonBox.WPF` builds as a class library (`MoonBox.WPF.dll`) and is only
meaningful inside LaunchBox. `MoonBox.Core` is a class library too — neither project is runnable on its own.

- **Startup project:** `MoonBox.WPF`, with the `Launchbox Debug` (or `Bigbox Debug`) launch profile, which
  starts `LaunchBox.exe` / `BigBox.exe` against the development LaunchBox install.
- **Debug build:** copies the output to the development plugin folder
  (`...\LaunchBoxTest1\Plugins\MoonBox`) via `build\scripts\moveDebugBuild.bat`.
- **Release build:** only produces `build\builds\Release`; it is not copied or packaged.
- **Close LaunchBox before building.** The plugin DLLs are loaded from the output/plugin folder and the
  compiler cannot overwrite a loaded assembly (MSB3027/MSB3021, "file is locked by").
