# Build JiGe 1.0.0 — Windows

The source is the corresponding source for the JiGe 1.0.0 R5 application. The application source, UI textures and icon are included; third-party source, licenses, dependency download digests, and the installer definition are retained. Do **not** assume a rebuilt EXE is byte-for-byte reproducible (legacy C# compiler PE timestamps/assembly identifiers, Rust toolchain, and installer compression metadata can vary).

## UI-only build (no hardware, no installation)

Requirements: 64-bit Windows 10/11; Windows .NET Framework 4.x compiler at Microsoft.NET\Framework64\v4.0.30319\csc.exe. PowerShell with permission to write a new build folder.

```powershell
.\build.ps1 -Mode Ui -OutputDirectory .\build-output\ui
```

This produces both native Windows entry EXEs, using the included icon and exact ThemeOak/ThemeInk PNG resources. It does not start either program, install drivers, change any system settings, or require internet access. The UI-only folder is not a complete hardware-reading runtime.

## Complete app payload / installer

The released app contains a pinned, pre-prepared Python embeddable 3.14.8 runtime and hidapi 0.15.0 wheel. See [dependency lock](backend/engine/dependencies.lock.json), including official download URLs/SHA-256, and [runtime manifest](backend/engine/runtime/runtime-manifest.json) including the exact released file hashes and excluded modules. For an exact runtime reuse, extract the corresponding runtime folder from the official JiGe release to a separate directory (or copy from a previously verified complete release installation) and supply that directory via -RuntimeDirectory. The script verifies every described file's path, length and SHA-256; it will not accept a different runtime as the released runtime. The lock permits obtaining the upstream distributions directly; developers using the full pinned, unpruned runtime should treat that build as a distinct developer build and preserve the original PSF and BSD notices. Python and hidapi are not rebuilt or embedded from this repository's own source.

BatteryHub 2.9.0 CLI is built from the full corresponding Rust source under backend/batteryhub/source using the included batteryhub-build.ps1. Install Rust 1.99 or newer plus an appropriate Windows C++ build toolchain; dependencies are pinned in Cargo.lock. The build script runs locked Rust tests and builds only the jige-json command-line reader (JIGE_CLI_ONLY=1); no hardware test is performed. The two upstream signed PawnIO modules and matching editable source are preserved, and are not re-signed. To reuse the original reader binary from the corresponding release, pass -BatteryReader with the exact file; the included source/binary receipt is checked by batteryhub-build.ps1 before reuse. A source rebuild may have a different binary checksum.

```powershell
.\build.ps1 -Mode Payload -OutputDirectory .\build-output\payload -RuntimeDirectory 'path-to-verified-runtime-folder'
```

For the installer use Inno Setup 7.1.1 from the [official website](https://jrsoftware.org/isdl.php), and verify the compiler executable signature before running it. The exact installer source is [installer/JiGe-1.0.0.iss](installer/JiGe-1.0.0.iss); it uses the included assets and explicit payload folder.

```powershell
.\build.ps1 -Mode Installer -OutputDirectory .\build-output\installer -RuntimeDirectory 'path-to-verified-runtime-folder' -InnoCompiler 'path-to-ISCC.exe'
```

This builds a new candidate EXE and reports its SHA-256. No installation or actual update/publishing occurs. Build directories must be new or empty; never use a live installed application folder as build output.

## Corresponding source and test fixtures

- JiGe UI: src/; Windows entry points JiGe.Widget and JiGe.Program.
- MyFinder-derived Python readers: backend/engine/ with full copied/partial-source manifest and original notices.
- BatteryHub CLI and Rust dependencies: backend/batteryhub/source/ (GPL-3.0-or-later).
- PawnIO matching source and upstream module receipt: backend/third-party-sources/.
- Brand and procedural texture resources: assets/, including texture-generator.py.
- R5 tests: tests/TrayR5Regression.cs and tests/ControllerR5Proof.cs plus fixture/visual helpers. These are private-desktop/native WinForms fixture tests with simulated devices. They are not evidence of real controller protocol validation. Do not compile test harnesses into production EXEs.
- Use the official source and installation release together; never commit generated executables, runtime data or personal settings to Git.

## Verification and licensing

The published release's SHA256.txt records the exact released installer bytes; local rebuilds must use their own computed checksum. JiGe code is AGPL-3.0-only, with third-party licenses and attributions preserved. See NOTICE.md and backend/THIRD_PARTY_NOTICES.md.