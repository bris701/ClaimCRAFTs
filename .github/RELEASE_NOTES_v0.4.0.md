# ClaimCRAFTs v0.4.0 - Passives Overview

ClaimCRAFTs v0.4.0 brings passive crafting monitoring to the Windows companion for BitCraft Online. This is a major feature update from v0.3.4.

### New: Passives Overview
- A dedicated companion window lists passive jobs, grouped by station and character.
- See Ready, Processing and Queued totals; completed results and processing countdowns update in place.
- Matching crafts are grouped without losing recipe or status distinctions.
- The companion uses the main window's selected claim and live data, without requiring a second login or server.

### Window management and layout
- Magnetically dock the Passives window to any side of the main window. Detached windows move independently.
- Window positions, dimensions and docking state persist between sessions.
- Drag and reorder station groups and player cards. Surrounding boxes move aside smoothly, and character order is saved independently for each station.
- Use the curved-arrow icon in the Passives window title bar to reset the default layout.
- Responsive layout preserves drag handles, countdowns and status labels during fast resizing.

### Filtering and favorite claims
- Searchable character selection with independent star favorites and an automatic Show All fallback.
- Clickable Members, No-Perms and Visitors filters in both windows.
- Optional synchronized membership filters controlled by the Sync windows padlock.
- Favorite claims can be saved and selected quickly from the main window.

### Interface and performance
- Shared live refresh infrastructure and efficient in-place updates.
- Passive data remains visible when the companion is hidden and reopened.
- A polished dark theme with compact controls, active Passives toggle and improved status colors.
- Improved handling of claims with many characters and crafting jobs.

### Download and installation
Download **ClaimCRAFTs-v0.4.0-win-x64.zip** from the Assets section, extract it, and run **ClaimCRAFTs.exe**.

- Windows 10/11, x64.
- Self-contained application; no separate .NET runtime installation required.
- Existing saved claim selections and preferences from earlier ClaimCRAFTs releases are retained.
- Internet access is required for public BitCraft crafting data.

### File integrity
The Assets section includes **SHA256SUMS.txt** with the SHA-256 values for the ZIP and its ClaimCRAFTs.exe file.

To verify the executable, open PowerShell in the extracted ZIP folder and run: Get-FileHash .\ClaimCRAFTs.exe -Algorithm SHA256

Compare with the executable's hash in SHA256SUMS.txt.

### Credits
Thanks to ResuBaka for the BitCraft Hub API and ongoing community infrastructure.

ClaimCRAFTs is independent community software, not affiliated with or endorsed by BitCraft Online's developers. The source is available under GPLv3.
