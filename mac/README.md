# Dropwave for macOS · preview

This build shares the five Blender skins with the Windows app. The controls, display, timestamps and skin selector run in a sandboxed Electron renderer. The main process handles preferences, Finder, folder selection, downloads and conversion. Source links are passed to yt-dlp as arguments. The app never loads the source site in the renderer.

The default skin is Gundam. Use ⌘K to change skins, ⌘B to select a colour, ⌘L for the media link, ⌘Y for history and ⌘N for a new download. The preferences, optional history and verified tool cache live in the app's user data directory under ~/Library/Application Support/. Dragging the app to the Trash leaves user data and downloaded media in place.

## Supported builds

The [Electron 45.8.1](https://github.com/electron/electron/releases/tag/v45.8.1) runtime targets macOS 13 and newer. Separate disk images are built for arm64 and x64. The initial preview was built on Windows. The UI was exercised with Electron on Windows and the engine was tested against a local synthetic clip with Windows tools. The Mac binaries and images were statically checked. Launching the app, installing the tools and downloading media on an actual Mac remain unverified.

The app downloads [yt-dlp](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.12.12), [Deno](https://github.com/denoland/deno/releases/tag/v2.9.8) and [FFmpeg and FFprobe](https://github.com/eugeneware/ffmpeg-static/releases/tag/b6.1.1) from their release pages on first use. Downloads are pinned by CPU and SHA-256 in tools.cjs. Budget 115–132 MB of network traffic after installing the app. The Windows in-app updater is unavailable in the Mac preview.

## Build

Use Python 3.10+ and Go 1.24+ from the repository root. The packaging script verifies Electron before assembling the app. The ZIP preserves Unix permissions and framework links. The DMG writer uses [leaanthony/dmg](https://github.com/leaanthony/dmg) to include an Applications shortcut for drag installation. Choose x64 in place of arm64 for Intel and change the output name accordingly.

~~~sh
python3 mac/package.py arm64
(cd mac/dmg && go run . ../../build/Dropwave-arm64.zip ../../build/Dropwave-Apple-Silicon.dmg)
~~~

On macOS, the script uses the local codesign tool. Cross-builds use [rcodesign 0.29.0](https://github.com/indygreg/apple-platform-rs/releases/tag/apple-codesign/0.29.0) on PATH or via the --signer option. To verify the cross-built ZIP, run the following command.

~~~sh
python3 mac/check-bundle.py build/Dropwave-arm64.zip arm64
~~~

Both build paths use ad hoc signing. Neither provides Apple Developer ID signing or notarisation. Do not represent these builds as notarised. Keep the preview label until each architecture passes native testing.

## Mac checks

On a Mac with Node 22+ and the matching Electron version installed, run the following from the repository root. The first command downloads the pinned Mac tools. The remaining tests use local synthetic media. The UI test creates an isolated temporary profile.

~~~sh
export DROPWAVE_TEST_TOOLS="$(mktemp -d)"
node mac/tools.cjs "$DROPWAVE_TEST_TOOLS"
node mac/test-media.cjs "$DROPWAVE_TEST_TOOLS"
electron mac --smoke-test
~~~

Also mount the release DMG, drag the app into Applications, verify with codesign --verify --deep --strict and test a first launch, folder permissions, cancellation, all formats and a restart. The test harness is excluded from the distributed app.

WebGL renders the five players using Blender meshes and baked textures in `assets/SoftClub` (Gundam) and `assets/Series` (Pixie, Vortex, Tidal and Plum). Moving the pointer outside the window gently turns the player towards it. Moving back inside centres the controls. The app uses a static front view when Reduce Motion is on or WebGL is unavailable. The artwork is included so Mac builds need no Windows toolchain.
