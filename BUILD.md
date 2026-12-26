# Build JiGe 1.0.3 (Windows x64)

The release's `JiGe-1.0.3-source.zip` contains the exact corresponding source plus the verified runtime and third-party source and license files required for the reviewed build. The Git repository excludes generated executable payloads and personal settings. Extract the release-source archive to a new development folder, not a live installation, and use Windows PowerShell 7 and the .NET Framework 4.x compiler.

```powershell
python MakeFeed.py --bundled
.\Build-M8.ps1 -Out .\build-output\payload
.\installer\Build-Setup.ps1 -Payload .\build-output\payload -Out .\build-output\setup -InnoCompiler 'path-to-signed-Inno-7.1.1-ISCC.exe'
```

`--bundled` creates the approved empty production download catalogue; the built-in Star theme remains in the application. Never pass `-Mock` for an official release. `-Portable` creates an isolated candidate and does not replace the installed program. Download the Inno Setup compiler through its official website, verify its signer, and use the output installer with its newly computed SHA256.txt. These commands do not install or publish the application. Do not overwrite the reviewed release with a separate locally built installer under the same tag.

GitHub release assets for 1.0.3 consist of the installer, `SHA256.txt`, `JiGe-1.0.3-source.zip`, and the UTF-8 version-bound `UpdateNotes.txt`. For later releases use `version=X.Y.Z` on the first line of UpdateNotes.txt followed by plain-text changes. Keep `SHA256.txt` as the exact single installer checksum line for backwards compatibility.

License: AGPL-3.0-only for JiGe-owned code; original third-party notices and corresponding source are preserved. See NOTICE.md and THIRD_PARTY_NOTICES.md.