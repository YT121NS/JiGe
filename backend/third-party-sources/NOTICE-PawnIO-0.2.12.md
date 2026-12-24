# PawnIO.Modules 0.2.12 — corresponding source and distribution notice

Source: https://github.com/namazso/PawnIO.Modules/releases/tag/0.2.12
The upstream release page records a signed tag and verified commit 40a95f0c812b09f78e05b2d5aa4614cbcef67b0a.
Pinned official source archive: https://codeload.github.com/namazso/PawnIO.Modules/zip/40a95f0c812b09f78e05b2d5aa4614cbcef67b0a
SHA256 2AB927E3B99291A31BD10705C003B45D27683749A5F843E0F400E01DD581E442.
Official signed modules archive: https://github.com/namazso/PawnIO.Modules/releases/download/0.2.12/release_0_2_12.zip
SHA256 09698897CE19B92F1043A2E322CFCF0B1FE823E0B576971B178A65244FB0AF9D.

Copyright (C) namazso and contributors; original source headers retained. LGPL-2.1-or-later. See original COPYING in PawnIO.Modules-0.2.12 and the source modules' SPDX headers. JiGe has not modified these module binaries or source files.

Two module binaries located under batteryhub/source/Wireless-Device-Battery-Monitor-2.9/assets/pawnio are byte-for-byte equal to original upstream members:
- AMDFamily17.bin, 10652 bytes, SHA256 DAE74615761B78BDF064DFB3E136252DDCC6FC727D88F14738D0E5800D427A91. Editable source AMDFamily17.p.
- IntelMSR.bin, 5452 bytes, SHA256 30A5A302283DE1E080DFEE99E686ECA91D7E53E911095CB91A320FB961F1CE12. Editable source IntelMSR.p.

Complete module sources, headers/includes, original COPYing, build workflow and Pawn compiler source RPM are provided in PawnIO.Modules-0.2.12. The official source archive also includes a precompiled compiler RPM, not redistributed in this clean source folder; obtain it from the pinned official archive or build it from the provided source RPM. Upstream build workflow uses the compiler and include files to compile each .p into an AMX module; the signed distributed .bin files originate from the official release above, not from any local compilation or signing. No upstream executable, module, compiler or driver was executed during this review.

The JiGe reader is a distinct console battery reader. Static byte examination of all shipped EXE/DLL/PYD files found neither complete module nor any of five distinct 64-byte signatures from each module, including jige-json.exe. The two modules are present as files in the BatteryHub corresponding source tree; preserve them and this notice/source together on redistribution. This static test does not claim equivalence for unknown transformed or compressed representations.

For rebuild of JiGe's BatteryHub source, keep the two validated assets where the existing source expects them. Build only the JiGe CLI via batteryhub-build.ps1 under the project's documented Rust toolchain; the separate BatteryHub upstream taskbar CPU modules are not the JiGe battery-reader functionality. The PawnIO official source provided here is not a JiGe hardware command or a driver installation step.
