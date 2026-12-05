# ClaimCRAFTs v0.4.1 - Audio Notifications

This release builds on v0.4.0 with a complete passive-craft audio notification system and a series of improvements to the crafting interface.

### Audio notifications
- Receive alerts for newly confirmed passive craft completions in the currently selected claim.
- Global character search, persistent character selections and favorites, and independent passive station selection.
- Eight built-in notification sounds, custom WAV import and removal, and a sound preview button.
- Adjustable volume (0–100%), repetitions (1–10), and repeat delay (0–5,000 ms).
- Closely timed completions are grouped using 1% of the recipe duration, bounded to 10–60 seconds. Fixed deadlines and serialized playback prevent indefinite grouping and overlapping sounds.
- Optional notifications while Passives is hidden. Live OFF suspends automatic notifications.

### Interface and window management
- New application icon and improved Windows taskbar icon handling.
- Independent Quick-Search fields for public and passive crafts.
- Sync membership filters using the circular arrows in the main title bar.
- Public Crafts header with membership counters and exact station name tooltips.
- Lock the Passives window to the main window or use the one-click Fill Workspace action.
- Compact player cards with five visible lines by default, internal scrolling and independent whole-line resizing. Saved heights are restored on restart and reset by Reset Layout.
- Compact audio settings, information button for credits and data source, and consistent click-to-toggle dropdowns.

### Fixes and performance
- Stable passive card widths during completion updates.
- Incremental player roster updates and reduced unnecessary layout rebuilding.
- Improved dropdown and information panel behavior, including multi-monitor placement.
- Existing claim preferences, window placement, filters and saved layouts remain compatible.

### Download and installation
Download **ClaimCRAFTs-v0.4.1-win-x64.zip**, extract it, and run **ClaimCRAFTs.exe**.

Windows 10/11, x64. Self-contained executable; no separate .NET runtime installation required. Internet access is required for public crafting data.

### File integrity
The Assets section includes **SHA256SUMS.txt** for both the release ZIP and executable. After extraction, use PowerShell:

```powershell
Get-FileHash .\ClaimCRAFTs.exe -Algorithm SHA256
```

Compare the result with the executable's published checksum.

### Credits
A big thank you to ResuBaka for the BitCraft Hub API and ongoing community infrastructure. ClaimCRAFTs is independent community software and is available under GPLv3.
