# Dropwave

Dropwave is a skinnable desktop app for saving individual videos, songs and clips with yt-dlp. Pick a format, adjust the timestamps if needed and save without using a terminal.

## Download for Mac · preview

**[Apple silicon (.dmg)](https://github.com/iassongm-cpu/Dropwave/releases/download/mac-v1.5.1-beta.1/Dropwave-Apple-Silicon.dmg)** · **[Intel (.dmg)](https://github.com/iassongm-cpu/Dropwave/releases/download/mac-v1.5.1-beta.1/Dropwave-Intel.dmg)** · [Checksums and test status](https://github.com/iassongm-cpu/Dropwave/releases/tag/mac-v1.5.1-beta.1)

Targets macOS 13 Ventura or later. Check **Apple menu → About This Mac**. Choose Apple silicon for an Apple M-series chip or Intel for an Intel processor. Open the disk image, drag **Dropwave** into **Applications**, eject the image and open the app from Applications. Stay online for the first launch while it downloads and verifies the media tools.

The Mac preview was cross-built on Windows and has not been launched on a Mac. It has an ad hoc signature and no Apple notarisation. macOS may block it. See [Apple’s app safety guidance](https://support.apple.com/en-us/102445). [Mac source and build notes](mac/README.md)

## [Download Dropwave for Windows (64-bit)](https://github.com/iassongm-cpu/Dropwave/releases/latest/download/Dropwave-Setup-x64.exe)

Run **Dropwave-Setup-x64.exe** and follow the prompts. Setup installs Dropwave for your Windows account, adds a Start menu shortcut and offers a desktop shortcut. It downloads and verifies the media tools during installation, so stay online. Allow about 1 GB of free disk space for setup.

Requires Windows 10 or 11 (x64) with .NET Framework 4.8. The installer is unsigned, so Windows may display an unknown publisher warning. A SHA-256 checksum is available on the [release page](https://github.com/iassongm-cpu/Dropwave/releases/latest).

![Dropwave on first launch with the Ronin V3 skin](docs/ronin.png)

## Build from source on Windows (optional)

1. Install the .NET Framework 4.8 runtime and a .NET SDK (5 or newer) on 64-bit Windows.
2. Create a **tools** directory in the project root. Download the Windows x64 binaries from [yt-dlp](https://github.com/yt-dlp/yt-dlp/releases), [FFmpeg builds](https://github.com/yt-dlp/FFmpeg-Builds/releases) and [Deno](https://github.com/denoland/deno/releases). Extract the archives and place **yt-dlp.exe**, **ffmpeg.exe**, **ffprobe.exe** and **deno.exe** directly inside **tools**. These binaries are distributed separately by their respective projects.
3. Run the following command in the project folder.

~~~powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\build.ps1
~~~

4. Double-click **Dropwave.exe**. Keep **tools** beside it. Internet access is required for media lookups, downloads and updater checks.

To rebuild the installer, compile **installer/Dropwave.iss** with Inno Setup 7 after building the app. The setup executable is written to **build/**.

## Download a file

1. Copy the link to a public video or song. Click **Paste** or press **Ctrl+V**.
2. Choose **Audio** or **Video**, then a format and quality.
3. Leave **Length** on **Full length** or select **Custom clip** for part of the song or video.
4. To save somewhere else, click **Change**. The default is your Windows Downloads folder.
5. Click **Download**. When it finishes, click **Open**, use the folder icon to locate the file, or click **New** for another link.

You can also drag a link into the box. If a file with the same title exists, Dropwave adds a number to the new filename. Cancelling removes the current download's temporary files.

## Saving a clip

Choose **Length → Custom clip** before or after pasting your link. The time fields appear on the display, or on the right panel in Ronin. Entering, replacing or clearing the link keeps your edits. Pasting a web link while either time field is selected sends it to the link box. Use **New** or **Ctrl+N** to clear everything and return to **Full length**.

Type four digits for minutes and seconds, or six to include hours. Dropwave adds the colons as you type. For a 45-second clip, type **0115** and **0200** to select **01:15 → 02:00**. For ten seconds, type **0010**. For an hour, two minutes and three seconds, type **010203**. You can also enter times with colons or fractional seconds such as **01:15.5**.

Empty fields show muted hints for the beginning and end of the source. Both include hours for videos lasting an hour or more. The end hint shows **--:--** until the duration is available. Leave either field empty to use that end of the source, or leave both empty to save the whole item. The selected duration appears beside **Length** when available.

When you paste a link, Dropwave checks it in the background. If it can’t find the media, read the message at the bottom and edit the link or use **Recheck**. When you click **Download**, Dropwave checks the time format and range, selects any field that needs correcting and explains what to change. The end must be later than the start and within the source.

Dropwave downloads the source to temporary storage, trims it on this PC and saves just the clip with the timestamps in its name. This can take time for long videos.

## Personalise the player

Click the round **layers** button at the top left or press **Ctrl+K**. New profiles start with **Ronin V3** and Seafoam eyes. Select **Ronin V2** for the glass visor, **Pixie** for a clickable pixel pet, or **Vortex** for a dark circular display. Choose **Original** for brushed silver, **Tidal** for translucent blue, **Plum** for purple resin or **Ronin** for a white mecha helmet. Ronin places the link and format controls on the left, the live display in the visor, and the length and download controls on the right. Changing skins preserves your link and clip times.

![Skin chooser](docs/skins.png)

The **coloured light** shows your current backlight. Click it or press **Ctrl+B** to pick a preset. For a custom colour, drag along the rainbow strip and choose a shade in the box above it, or enter a six-digit hex code such as **#37B89C**. Choose **Use colour** to apply it. **Back** discards an unconfirmed change. Each skin remembers its own colour. Dropwave opens with your last skin and colour.

Click the equalizer or either of Ronin’s eyes to switch between bars and a waveform. Ronin shows the format and status on its forehead. The eye displays animate while a download is active. The percentage and progress bar below the file settings show actual progress.

Drag the metal casing to move the window. The two round buttons at the top right minimise and close the app. The gear opens Settings, and History shows recently saved files. Click Back on the LCD to return.

## Choosing a format

| Format | What you get |
| --- | --- |
| MP3 | A widely supported audio file. Defaults to 320 kbps. |
| M4A | AAC audio for music players and phones. |
| WAV | Uncompressed 16-bit PCM audio for editing. |
| FLAC | Lossless compression of the decoded audio. |
| Opus | Efficient compressed audio. |
| MP4 | H.264 video with AAC audio when the source has sound. |
| MKV | Original streams when possible. |
| WebM | VP8, VP9 or AV1 video and Opus audio when the source has sound. |

A higher output bitrate or a lossless format cannot restore detail missing from the source. Video quality is an upper limit on the short side of the picture. Selecting 1080p for a 720p source leaves it at 720p. **Best available** can take longer if the video is large or needs conversion.

## Settings and history

The gear opens **Settings**. You can automatically show each saved file in Explorer or turn off recording new downloads. **History** keeps up to 30 file paths, sizes and times on this computer. **Clear history** removes those entries and leaves the media files in place. The app stores settings and history in %LOCALAPPDATA%\Dropwave\preferences.json. It does not save the pasted links in history.

On Windows, if a previously working site stops downloading, go to **Settings → Update yt-dlp**. The app checks the official GitHub stable release, verifies the downloaded executable against the published SHA-256 digest and replaces its own copy. The Mac preview uses pinned versions. Its **Check tools** button rechecks those downloads.

**Ctrl+L** selects the link. **Enter** starts a download from the link field. **Ctrl+N** starts a new entry. **Ctrl+H** opens history. **Ctrl+,** opens settings. **Esc** returns to the form.

## Limits

Dropwave handles one public video or song at a time. Use links to individual items, including videos you have permission to download. Playlists, active live streams, protected media and sign-in flows are outside this version. Site availability varies. The app uses the selected folder for temporary files, so allow space for the source and converted copy. Choose a shorter folder path if Windows rejects a long one.

## Implementation

The Windows version uses WPF on .NET Framework 4.8. The Mac preview uses Electron. Both call yt-dlp through its structured output and progress templates. FFprobe checks the streams and FFmpeg creates the chosen format. Deno supports YouTube extraction. The app uses no local web server during normal operation.

The source is in **src**. For development, use Windows PowerShell 5.1 in STA mode and a .NET SDK with Roslyn C# 9 or newer. Close Dropwave before rebuilding with **build.ps1**. The build generates the Windows icon from **src/Icon.xaml** and renders the silver casing from **art/Housing.cs**. Both are embedded in the program. Additional shells are drawn in WPF using SkinArt.cs, Plum.cs, Ronin.cs, VisorShell.cs and Wings.cs.

- **tests/RunTests.ps1** creates a short synthetic clip and serves it over loopback. Requires Python 3 via the Windows py launcher and FFmpeg and FFprobe on PATH. It checks all eight formats, resolution limits, naming collisions and cancellation.
- **tests/WindowTests.ps1** exercises the app's controls using an isolated profile under **build/ui**. Its optional **-YouTube** switch downloads a five-second public yt-dlp test fixture as MP3 and MP4. **-Update** runs the actual app-local updater. Test output is under **build**.
- The build requires the **tools** folder for the fully packaged app. The source and tests stay separate from downloaded media.

## Components

- [yt-dlp](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.12.12) for Windows, originally packaged at version 2026.12.12.
- [FFmpeg and FFprobe](https://github.com/GyanD/codexffmpeg/releases/tag/9.1) from the Windows essentials 9.1 build for the installer.
- [Deno](https://github.com/denoland/deno/releases/tag/v2.9.8) 2.9.8 for Windows.

Dropwave is an independent project. The external tools retain their respective licences.
