# Changelog

All notable changes to the RETR0 Client patches. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.4.4] - 2026-12-04

### Fixed
- **RETR0 APK patcher.exe opened straight from the zip** (or copied on its own) could not find
  `retr0_patcher.py`, so it showed no feature options and could not build. The patch scripts are now built into
  the exe and unpacked to `%LOCALAPPDATA%\RETR0\apk_patcher\<version>\` when they are not next to it; scripts
  next to the exe are still used first. If Python is missing, the options area now says why it is empty.
  Default output is unchanged (byte-identical).

## [0.4.3] - 2026-12-04

### Added
- **RETR0 APK patcher.exe**, a Windows app for the APK patcher with the same options as the Python window. It is
  built from our own `patches/retr0_patcher/RETR0Patcher.cs` by `build_exe.cmd` with the C# compiler that ships
  with Windows (no other tools), and CI builds it on every push. It runs `retr0_patcher.py` (it looks for a
  Python 3.10 or newer, or uses `RETR0_PYTHON`), so the JDK and Android SDK/NDK are still needed. With the
  defaults its output is byte-identical to the command line's.
- CI refuses committed `.exe` and `.dll` files: the exe is a release download, not part of the source.

## [0.4.2] - 2026-12-04

### Added
- **APK patcher options** (window, server panel and command line): leave out any of the six features
  (`--without level4_fix,time_trials,multiplayer,race_teams,store_available,unlimited_drive`), keep one CPU's
  library (`--abi arm64|armv7`), build a fixed server address into the LAN client (`--server IPv4[:port]`; the
  device's `retr0_server.txt` still overrides it) and choose the signed copies (`--signed debug|none|own`, own
  keystore password from `RETR0_KS_PASS`). `retr0_patcher.py features` lists the features. Defaults are
  unchanged: the output is byte-identical to 0.4.1. `build_patch.py` records the features and CPUs used in
  `patch_data.json`.

### Fixed
- **Check tools** now checks every patch source file the build reads (not only the two build scripts), so a
  missing file is reported before a build starts instead of failing part-way through.

## [0.4.1] - 2026-12-04

### Added
- **APK patcher** (`patches/retr0_patcher/`): build the RETR0 client from your own RR3 14.0.1 APK in one step.
  `retr0_patcher.py check` finds the JDK, Android SDK, build-tools, platform, NDK, APKTool and debug keystore;
  `build` checks the APK's SHA-256, runs the store-grant patch and the RETR0 link build, and writes the client and
  LAN client (each with a debug-signed copy). Output is byte-identical to a hand build. `retr0_patcher_gui.py` is
  the same in a window. No APK is published; your APK is only read.
- `build_patch.py` also accepts the `base.apk` copied off a device (same app, different SHA-256).

### Fixed
- The 32-bit sources `store_grant_patch32.S` and `cave32.ld` were missing from the repository, so
  `build_patch.py` could not build the armeabi-v7a library. They are now included.
- `store_grant_patch32.S` now also builds with newer NDK clang (21, NDK 29), which rejected a label-difference
  immediate. The instruction keeps its 4-byte encoding, so the built APKs are unchanged.

## [0.4.0] - 2026-12-04

### Added
- **Weekly Time Trial** (run 46): the login checks in front of Time Trials are answered "logged in", the card stays
  on its event view, and Drive is always full so Time Trials can be raced any number of times.
- **Online Multiplayer** (runs 47–48): Race Now no longer asks for a social-network login, the "3G connection"
  block is lifted (the emulator only has emulated mobile data), and the multiplayer card shows the RETR0 rating
  instead of RATING PENDING.
- **Store** (runs 49–51): store grants ported to 32-bit devices (armeabi-v7a), the store is always reported
  available (nothing is ever sent to Google Play; every product is granted by the RETR0 code), and the RETR0 link's
  `Catalog.java` adds the currency packs to the store list.
- **Race Teams** (run 54): the 16 social-login checks in the Race Teams code are answered "logged in" on both
  arm64 and 32-bit, so teams can be created and joined against a RETR0 server.

### Fixed
- **Crash on reaching Player Level 4.** At level 4 Championships unlock, and the built-in "exclusive offer"
  (UpgradeDiscountPopupHandler, from the game's `data/upgrade_discount_popups.dat.nct`) looks up limited-time
  series 1751, which the game data does not contain. It then read through the null result (`0x1528ffc`) about 25 s
  after every start. One instruction now disables that offer: `0x1528f98` `tbz w20, #0, 0x15290e4` becomes
  `b 0x15290e4` (new `WORD_PATCHES` list in `build_patch.py`, checked against the original instruction like the
  hooks). Tested on the emulator: a level-4 save that crashed on every start runs, and Championships open.

## [0.3.0] - 2026-11-25

### Added
- **RETR0 link** ([docs/features/lan-link.md](docs/features/lan-link.md),
  [patches/retr0_link/](patches/retr0_link/)): a Java redirect plus a small in-app relay that finds a RETR0 server on
  the home network by UDP broadcast and connects the game to it over Wi-Fi. Works on any CPU type, including
  32-bit ARM. Needs RETR0 Server LAN mode. Tested on an NVIDIA SHIELD Tablet K1 (run 35).

## [0.2.0] - 2026-11-20

### Changed
- **The server redirect is now native**: a hook on the native wrapper of `HttpRequest.init` (`0x1ce350c`) rewrites
  CloudCell/CDN URLs to `http://127.0.0.1:8780/_retr0host/<host><path>` ([retr0_redirect.c](patches/store_grant_patch/retr0_redirect.c),
  linked into the code cave by [cave.ld](patches/store_grant_patch/cave.ld)). The client now changes only
  `libRealRacing3.so`; Java and APKTool are no longer needed to build it. Needs RETR0 Server 0.2.0 or later
  (`/_retr0host/` paths).
- `build_patch.py` compiles C as well as assembly, refuses any allocated section other than `.text`, and writes
  `patch_data.json` (built cave bytes and hook words).

### Added
- **Button text** ([patches/ui_text/retr0_gui_patch.py](patches/ui_text/retr0_gui_patch.py)): a game-data patch
  that renames Settings › ENTER RACING CODE to "Change Username (Restart Required)" and its prompt to "Enter your
  new username (restart required):", built from the player's own files (`client.ps1 ui-text` on the server).
- Docs: the emulator-reboot caveat for in-place installs.

### Deprecated
- The Java redirect (`patches/local_server_redirect/`) is kept for reference only.

## [0.1.0] - 2026-11-20

First public release. Targets Real Racing 3 **14.0.1**, `arm64-v8a`.

### Added
- **Built-in server redirect** (`Redirect.smali`): CloudCell and asset-CDN requests go to `http://127.0.0.1:8780`
  with `X-RETR0-Host`; no Frida needed.
- **Store preservation grants**: hooks on `NimbleMTX::PurchaseStoreProduct` (`0xb8d6e4`) and `PackManager`'s pack
  purchase (`0x13ef7e8`) award allow-listed currency packages and packs through the game's non-purchase path.
- **Player name**: hooks on the player-name function (`0x135e944`) and the racing-code submit (`0x1516b1c`); the name
  lives in `files/doc/retr0_username.txt`.
- **Build scripts** with `--apk`, `--out`, `--ndk-bin`, `--build-tools`, `--keystore`, `--apktool`; reproducible,
  byte-identical builds; zip-aligned and debug-signed outputs.
- Documentation: how the client is patched, building, installing, one page per feature.

[Unreleased]: https://github.com/Tankonline/RETR0-Client/compare/v0.4.4...HEAD
[0.4.4]: https://github.com/Tankonline/RETR0-Client/releases/tag/v0.4.4
[0.4.3]: https://github.com/Tankonline/RETR0-Client/releases/tag/v0.4.3
[0.4.2]: https://github.com/Tankonline/RETR0-Client/releases/tag/v0.4.2
[0.4.1]: https://github.com/Tankonline/RETR0-Client/releases/tag/v0.4.1
[0.4.0]: https://github.com/Tankonline/RETR0-Client/releases/tag/v0.4.0
[0.3.0]: https://github.com/Tankonline/RETR0-Client/releases/tag/v0.3.0
[0.2.0]: https://github.com/Tankonline/RETR0-Client/releases/tag/v0.2.0
[0.1.0]: https://github.com/Tankonline/RETR0-Client/releases/tag/v0.1.0
