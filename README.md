# ItzCyrus Macro

**Native Windows gaming utility — C# / WPF / .NET 10**

Developed by **ItzCyrus ♥**

## Project source
The complete WPF solution is in [`BLOODLINE_X/BLOODLINE_X.sln`](BLOODLINE_X/BLOODLINE_X.sln).

- Windows target: Windows 10 / Windows 11, x64
- Framework: .NET 10
- Publish profile: Release, self-contained, single-file
- Main modules: Macro Studio, Crosshair Studio, FPS Boost Center, Dashboard, Settings, About

## Build locally
Install the .NET 10 SDK on Windows, then run:

```powershell
dotnet publish .\BLOODLINE_X\BLOODLINE_X\BLOODLINE_X.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish
```

The generated executable is `publish/ItzCyrus%20Macro.exe`.

## Automated Windows build
GitHub Actions builds the x64 self-contained EXE and attaches it together with a clean source ZIP to each successful workflow run:

[Open ItzCyrus Macro Windows Release builds](https://github.com/LordPhantoms/Macro-Blood/actions/workflows/build-windows.yml)

## Macro behavior
The original macro logic was inspected and ported to Windows input APIs: right mouse release triggers Q → E → Q → = with a 30 ms key-down duration for each key; Delete toggles the macro. No game memory modification or anti-cheat bypass is included.

## Safety and scope
The FPS center reports system metrics and offers user-confirmed, reversible Windows options. It does not disable essential services or promise a specific FPS gain. The crosshair overlay is a standard transparent, click-through desktop window and may not appear over every exclusive-fullscreen application.

## Credits
- Original creators: AmirAlone and KasraKhaeN
- App branding: ItzCyrus

Made with ♥ by ItzCyrus
