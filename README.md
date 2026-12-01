# ClaimCRAFTs

**ClaimCRAFTs v0.4.0** is a free, open-source Windows companion for tracking active public and passive crafting projects in **BitCraft Online** claims. Search for a claim, watch its crafting activity, and see who is crafting, all from a compact desktop overlay.

ClaimCRAFTs is an independent community project. It is not affiliated with or endorsed by the developers of BitCraft Online.

## What's new in v0.4.0

- **Passives Overview:** A separate companion window monitors passive crafts, grouped by station and character. See Ready, Processing and Queued counts, completion labels, and live countdowns.
- **Docked or independent windows:** Magnetically dock the Passives window to any side of the main window, or move the two windows independently. Window size, placement and docking state persist across sessions.
- **Rearrangeable passive layout:** Drag whole station sections and individual character cards. Other boxes smoothly make room, with independent character order inside each station. Use the curved-arrow button in the Passives title bar to reset the default layout.
- **Character and membership filters:** Click membership badges, search and select characters, mark frequently used characters as favorites, and optionally synchronize membership filters across both windows.
- **Favorite claims:** Save claims to a favorites list for quick switching.
- **Responsive layout:** Compact, resizable cards and pinned summaries stay legible during rapid window resizing. The two windows share claim data and live updates, and cached passive content stays visible when reopened.

## Screenshots

| Main crafting overview | Settings |
|:---:|:---:|
| <a href="screenshots/overview.webp"><img src="screenshots/overview.webp" alt="ClaimCRAFTs v0.4.0 main window showing public crafts for Burnout Bay" width="340"></a> | <a href="screenshots/settings.webp"><img src="screenshots/settings.webp" alt="ClaimCRAFTs v0.4.0 settings panel showing appearance controls" width="340"></a> |

### Passives Overview

<a href="screenshots/passives.webp"><img src="screenshots/passives.webp" alt="ClaimCRAFTs v0.4.0 Passives Overview with station categories, player cards, completion status and filters" width="1100"></a>


## Features

- **Any claim:** Search for BitCraft claims by name and remember your selection locally.
- **Live crafting:** Direct connection to ResuBaka's public REST API and MessagePack WebSocket, without your own server or API key.
- **Live switch:** Pause/resume automatic updates; manual refresh works even when Live is off.
- **Craft overview:** Public, active, non-passive, unfinished projects grouped by profession and skill, with progress and quantities.
- **Fixed craft summary:** Active public craft totals and membership counters stay visible while scrolling through the profession and skill lists.
- **Collapsible categories:** Click any profession or skill heading to collapse or expand its craft list. The display state stays unchanged during live updates and refreshes, without pausing tracking.
- **Clean product labels:** Displays craft output names without leftover standalone `Output` suffixes.
- **Special stations:** Scrapper's Workbench appears under Professions; Rough, Sturdy and Exquisite Wells appear individually under Skills.
- **Membership indicators:** Green for members with storage permission (or the claim owner), orange for members without storage permission, and red for non-members.
- **Adjustable overlay:** Dark, resizable window with always-on-top, opacity and text shade controls, including custom dark-themed sliders. Preferences are stored locally.
- **Window placement memory:** Restores the previous window size and position on startup, including safeguards for minimized windows and disconnected monitors.
- **Efficient updates:** Applies progress updates without reloading everything, batches notifications, and limits REST refreshes to at least five seconds apart.

## Download and run

**ClaimCRAFTs v0.4.0 is now available!** Download `ClaimCRAFTs-v0.4.0-win-x64.zip` from the [Releases page](https://github.com/bris701/ClaimCRAFTs/releases/latest). Extract the ZIP archive and run `ClaimCRAFTs.exe`. No separate .NET installation is required. Existing settings and saved claim selections are preserved.

The Windows build is **self-contained**: it includes the .NET runtime and does not require installing .NET separately just to run it. Windows may display an unfamiliar-publisher warning for unsigned community applications; you can instead build the program yourself using the source instructions below.

### File integrity verification

The [v0.4.0 release](https://github.com/bris701/ClaimCRAFTs/releases/tag/v0.4.0) includes a `SHA256SUMS.txt` file with the SHA-256 checksums of both the release ZIP and the `ClaimCRAFTs.exe` inside it.

To verify the downloaded executable, extract the ZIP, open PowerShell in that folder, and run:

```powershell
Get-FileHash .\ClaimCRAFTs.exe -Algorithm SHA256
```

Compare the hash against the `ClaimCRAFTs.exe` line in `SHA256SUMS.txt`. A matching hash confirms the downloaded file matches the release reference, but does not guarantee the software is malware-free.

### VirusTotal scan

The official **v0.4.0** Windows executable has a public [VirusTotal scan report](https://www.virustotal.com/gui/file/d31e3b5e8d2f23c264e41a880ded1c3f1259916e4f5278df17e1e160c5a3edf7?nocache=1). The report's SHA-256 matches the executable hash published with this release.

VirusTotal aggregates results from multiple security vendors. Results can change after reanalysis, and no antivirus scan can guarantee that software is completely safe.

Previous stable release: [v0.3.4](https://github.com/bris701/ClaimCRAFTs/releases/tag/v0.3.4).

## Build from source (Windows)

You can build ClaimCRAFTs yourself, even if you've never used Git.

### Requirements

- Windows 10/11, 64-bit
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (**SDK**, not just Runtime)
- Internet connection to restore the NuGet package and to use the app

### Option A: Download source without Git

1. Open this repository's main page and click **Code** → **Download ZIP**.
2. Extract the ZIP to a normal folder, such as `Documents\ClaimCRAFTs`.
3. Open that folder (the folder containing `build.ps1`).
4. Open PowerShell in that folder. On Windows 11, right-click empty space and select **Open in Terminal** (then choose PowerShell if needed).
5. Run:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
   ```

6. After a successful build, open `publish\win-x64\ClaimCRAFTs.exe`.

### Option B: Clone using Git

If you have [Git](https://git-scm.com/) installed, you can use:

```powershell
git clone https://github.com/bris701/ClaimCRAFTs.git
cd ClaimCRAFTs
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The build script publishes a **self-contained, single-file Windows x64 executable**. It uses the .NET 10 SDK, and NuGet restores the `MessagePack` 3.1.12 dependency automatically. You do not need Visual Studio to build it. To run the app from source while developing, use `run.ps1` instead.

> **Note:** ClaimCRAFTs has been tested on Windows with both small and high-volume claims, including many passive jobs and characters. GitHub Actions also builds and runs automated data/settings checks on Windows.

## Using ClaimCRAFTs

1. Use the claim selector at the top of the main window to search for and choose a claim.
2. Monitor active public crafts in the main window. Select **Passives** to open or hide the companion passive overview.
3. In Passives, drag the dotted handles to rearrange stations or character cards, or use the curved-arrow icon to reset their layout.
4. Use the membership badges and **Characters** dropdowns to filter jobs. The padlock next to **Sync windows** controls whether membership filters are linked.
5. Use the **Live** switch to enable or pause automatic updates, and the circular refresh icon for a manual refresh. Adjust appearance in Settings.

The main overview shows public, active, non-passive, unfinished crafts. The separate Passives Overview displays passive jobs and their status. The badge colors indicate claim membership and storage privileges. Appearance settings are saved automatically.

## Data source and thanks

**A BIG THANK YOU to ResuBaka** for providing API support and valuable feedback during development!

- **BitCraft Hub:** https://craft.resubaka.dev
- **BitCraft Hub source code:** https://github.com/ResuBaka/bitcraft-hub

ClaimCRAFTs talks directly to `https://craft-api.resubaka.dev` and the public MessagePack WebSocket at `wss://craft-api.resubaka.dev/websocket?encoding=MessagePack`. Internet access is required, and live data depends on this community-operated service being available.

## Privacy

ClaimCRAFTs has no user accounts, advertising, or application telemetry. It does not send data to a ClaimCRAFTs-operated server. Requests for claim and crafting data go directly to ResuBaka's service. Locally saved preferences are stored in `%APPDATA%\ClaimCRAFTs\settings.json`; no API keys are embedded or required. If startup fails, a diagnostic log can be saved at `%LOCALAPPDATA%\ClaimCRAFTs\crash.log` and is not uploaded automatically.

## Troubleshooting

- **Build says `dotnet` was not found:** Install the .NET 10 **SDK**, then reopen PowerShell.
- **The executable won't launch:** Look for `%LOCALAPPDATA%\ClaimCRAFTs\crash.log` and check the newest error.
- **No crafting data:** Check your internet connection, try manual refresh, and verify that the selected claim has active public crafts.

For a bug report, include the app version, the steps that reproduce the problem, and the error text (after removing any personal information).

## License

Copyright (C) 2026 **bris701**. ClaimCRAFTs is licensed under the **GNU General Public License, version 3 only** (`GPL-3.0-only`). See [LICENSE](LICENSE) for the full terms.

Third-party libraries retain their respective licenses. In particular, [MessagePack for C#](https://github.com/MessagePack-CSharp/MessagePack-CSharp) is used under the MIT License.
