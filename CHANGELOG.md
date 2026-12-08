# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.2.4] - 2026-12-08

### Added

- A **System tray icon look** setting in **Settings → Window**. When the tray icon shows a usage percentage, it can draw it as a number (as before), a ring, a pie, or a battery. The ring, pie, and battery use the panel's green, yellow, orange, and red usage colors.
- Tray icon styles that combine the limits shown in the panel, like the header badge: lowest remaining, average, and the lowest and average for Claude or Codex alone. Averages use the **Badge average** setting. With **Gap from even pace**, the icon shows the signed gap (for example `-12`) in the pace colors.
- A **Codex weekly remaining** tray icon style, next to Codex 5-hour remaining, so the tray icon can show either Codex limit like it can for Claude.

### Changed

- The tray icon's number digits now use the usage color (green, yellow, orange, or red) instead of white. They stay white until usage is available.
- The **Codex session remaining** tray icon style is now named **Codex 5-hour remaining**. It still shows the weekly limit when the 5-hour limit is not available.

## [0.2.3] - 2026-11-27

### Added

- An update section in the tray menu. **Check for updates** checks immediately, even when automatic checks are off, and shows the result in a desktop notification. When this installation can install the update, the notification has an **Install now** button and nothing is downloaded until you select it; otherwise it shows the release page link. **Check for updates automatically** turns automatic checks on or off, the same as **Settings → Updates**.
- Update progress. **Settings → Updates** shows each step of an update with a progress bar: checking the signature, downloading (with megabytes and percentage), verifying the download, and installing. **Install now** in a notification keeps one notification up to date the same way and ends it with the result.
- A **Reinstall latest version** button in **Settings → Updates**. It checks for the latest release and installs it, also when it is the version already installed, so a damaged installation can be repaired.

### Changed

- The READMEs are shorter. Feature details moved to a user guide (`docs/USER-GUIDE.md`) and build, test, and release details to a development guide (`docs/DEVELOPMENT.md`), each in English, Traditional Chinese, and Simplified Chinese. The portable archive and the Codex plugin include the user guides.

### Fixed

- The desktop panel screenshots showed black behind the panel's rounded corners. They now have transparent corners.
- Installing a `.deb` update could fail with "apt-get exited with code 100" even though the package installed, leaving the old version running. This happened when the app had been started from a terminal that was later closed: apt-get inherited the closed terminal and could not write its output. The app now gives the installer its own input and output, so the update completes and the app restarts.

## [0.2.2] - 2026-11-27

### Added

- A **Rings** design for the desktop panel under **Settings → Appearance → Design**. Each provider shows a circular progress ring that fills with the remaining share; with both limits shown, the outer ring is the current or 5-hour limit and the inner, lighter ring is the weekly limit. Both percentages appear in the center, with each limit's name and reset countdown to the right. The even-pace pointer is a dot on the ring.
- More **Header badge** choices for the desktop panel: one provider's single limit (**Claude: current session**, **Claude: weekly**, **Codex: 5-hour**, **Codex: weekly**) or one provider's average (**Claude: average**, **Codex: average**). A single limit shows even when its row is hidden.
- Click the header badge on the panel to open a menu and switch what it shows. The choice is saved, as if made in Settings. Choosing **Hidden** there asks first, since a hidden badge can only be turned back on in **Settings → Appearance → Header badge**. Tick **Do not show again** to skip that question; **Reset to defaults** in Settings brings it back.
- A **Badge average** option under **Settings → Appearance** that sets how the badge's average choices take time into account: **Plain average** (default), **Weighted by time to reset**, **Weighted by window length**, or **Gap from even pace**. The gap shows signed points, such as **+23**, and is green at or above an even pace. Time-aware averages update every minute. The same choice is in a **Badge average** submenu of the badge's click menu. Each method has a short description under the Settings option and as a tooltip in the menu.

## [0.2.1] - 2026-11-27

### Added

- Automatic update installation. **Settings → Updates** has an **Install update** button and an **Automatically download and install updates** option, which is off by default. A portable install replaces its own file and restarts. A `.deb` install downloads in the background, then asks in a notification with **Install now**, and installs with `pkexec apt-get` after you enter your administrator password. Snap and Codex plugin installs still open the release page.
- Signed releases. The release workflow signs `SHA256SUMS` with an ECDSA P-256 key and publishes `SHA256SUMS.sig`. The app installs an update only when that signature matches its built-in public key and the package matches its signed checksum.

### Changed

- Refreshed the desktop panel and Settings screenshots in the English, Traditional Chinese, and Simplified Chinese READMEs. They show the panel in both the **Latest** and **Previous (v0.1.5)** designs, and the Settings window's new sidebar layout. `scripts/capture-screenshots.sh` captures both designs again; the Settings changes in v0.2.0 had broken it.

## [0.2.0] - 2026-11-27

### Added

- A **Design** option in the Plasma widget configuration. **Latest** (default) uses the redesigned widget. **Previous** restores the v0.1.5 look.
- A **Percentages** option in the widget configuration that shows each limit as **Remaining** (default) or **Used**. Colors always follow the remaining amount.
- **Tooltip** options in the widget configuration to show or hide the lowest remaining (or highest used) limit, reset times, and the last update time in the panel tooltip.
- Widget configuration options for what clicking the panel widget does (open the popup or the companion app), showing only the lowest remaining (or highest used) limit in the panel, hiding the panel meter labels, the warning and critical color thresholds, the reset time format (countdown, time, or both), the clock format (system, 12-hour, or 24-hour), and hiding the credits line in the popup.
- A badge in the widget popup header, with a tooltip that names what it shows. **Popup badge** in the widget configuration chooses the most-used limit (default; the lowest remaining or highest used), the average of the shown limits, Claude's or Codex's most-used limit, or **Hidden**.
- A **Design** option under **Settings → Appearance** for the desktop panel. **Latest** (default) uses the redesigned panel. **Previous** restores the v0.1.5 look.
- A **Limit rows** option under **Settings → Appearance** that shows each limit's name and reset time on one row in the latest panel design, which makes the panel shorter. It is off by default.
- A **Header badge** option under **Settings → Appearance** that chooses what the latest panel design's header badge shows: the lowest remaining limit (default), the average of the shown limits, the lowest remaining Claude or Codex limit, or nothing.

### Changed

- Redesigned the Settings window: a sidebar of pages (**Usage**, **Appearance**, **Window and startup**, **Notifications**, **Date and time**, **Logging**, **Updates**) replaces the expandable sections, and each page aligns its labels in one column. Settings reopens on the last page you viewed. **Expand all** and **Collapse all** are removed, **Window position** moved to **Window and startup**, and the version moved to **Updates**, with links to this project and the original project; the author line is removed.
- Redesigned the desktop panel to match the widget popup: a card per provider with a brand-colored edge, monospaced percentages as tall as each limit's name, reset time, and bar, a divider above the credits line, reset countdowns with local reset times, thin bars with an even-pace dot and a pace tooltip, and a header badge for the lowest remaining limit. The label and reset-time gap settings and the card resize handles apply only to the **Previous** design.
- Redesigned the Plasma widget: theme-aware radial meters or meter strips in the panel, a popup with a card per provider, reset countdowns with local reset times, and an even-pace dot with a pace tooltip.
- The widget's panel tooltip is a table of limits, percentages, and reset times, so long lines no longer wrap or push the last update time past Plasma's 8-line tooltip limit.
- The widget configuration page uses labelled option groups (**Tooltip**, **Limits**, **Popup**) aligned in one column.
- Updated the CI and release workflows to `actions/checkout@v7`, `actions/setup-dotnet@v6`, and `actions/upload-artifact@v7`, which run on Node.js 24 instead of the deprecated Node.js 20.

## [0.1.5] - 2026-11-23

### Added

- An even-pace pointer on each usage bar in the overlay and the expanded Plasma widget. It marks where the remaining-usage bar would end if usage were spread evenly across the reset window, so a bar that ends before it shows the limit is being used faster than an even pace. Its tooltip shows how much of the window has passed, and it moves every minute. It is on by default. **Show even-pace pointer on bars** in Settings and in the widget configuration turns it off.

### Fixed

- Release builds now attach the standalone `.plasmoid` widget package listed in `SHA256SUMS`. It was attached to v0.1.4 manually.

## [0.1.4] - 2026-11-23

### Added

- A classic-confinement `.snap` package (`snap/snapcraft.yaml`, `scripts/build-snap.sh`) that includes the self-contained app, an application menu entry, and the Plasma `.plasmoid` package. Release builds attach the amd64 snap and add it to `SHA256SUMS`.
- A snap badge and snap build instructions in the English, Traditional Chinese, and Simplified Chinese READMEs.

### Changed

- Restructured the README installation guide into one Install section with a package comparison table, separate Debian, snap, portable archive, Plasma widget, and Codex plugin instructions, and uninstall steps. Launch and Settings basics moved to a new Start the app section.
- Refreshed the overlay screenshots with sample data that shows Claude and Codex 5h and weekly usage, instead of an expired Claude session.

### Fixed

- `SHA256SUMS` now lists bare file names instead of absolute build paths, so `sha256sum --check --ignore-missing SHA256SUMS` works next to downloaded release files. The READMEs describe this check.
- `scripts/git-release.sh` verifies `SHA256SUMS` from inside `artifacts/`, and the Codex plugin manifest version now matches the app version.
- Automatic startup inside a snap now writes the stable `/snap/bin/claude-codex-usage-companion` launcher instead of a revision-specific path that breaks after snap updates.

## [0.1.3] - 2026-10-12

### Added

- Version checks against the latest stable GitHub release, with a localized Check for updates button, status message, and release-page link in Settings.
- A saved automatic update-check option, enabled by default, that checks at startup and every 24 hours while running and notifies when a newer version is available.
- A collapsible Updates settings section with a saved expansion state.
- A localized Reset to defaults button opens a Yes/No confirmation before restoring the settings form, including layout defaults; changes are saved only with OK/Apply.
- Window movement and resizing on Wayland desktops, per-card vertical resizing, and a font-size slider with preview.
- A `custom` window position that saves coordinates after dragging the app window and restores them at launch.
- Custom panel background colors with optional alpha transparency, live preview, validation, and a theme-color fallback.
- Configurable horizontal spacing between the 5h/Weekly labels and percentages (default 128 pixels), and between percentages and reset times (default 16 pixels).
- Collapsible settings sections ordered by common tasks: Usage, Appearance, Window and startup, Notifications, Date and time, Logging, and Updates.
- Expand all and Collapse all settings icons with localized tooltips and accessible labels. Each section’s state is saved on closing (including Cancel) and restored across app restarts without saving unapplied form edits.
- `scripts/rebuild-reinstall.sh` stops the current user’s companion, runs the Linux build for the host architecture, reinstalls the generated `.deb` using `sudo apt reinstall -f`, and launches the installed app. A failed stop, build, or installation prevents relaunching.

### Changed

- Reordered Settings to Usage, Appearance, Window and startup, Notifications, Date and time, Logging, and Updates.
- Refreshed settings screenshots and update-check instructions in the English, Traditional Chinese, and Simplified Chinese READMEs.
- Updated Avalonia dependencies to 12.1.3 and synchronized application, plugin, widget, and release artifact versions.
- Redesigned the overlay with QuotaGem-inspired provider headings and compact rounded progress bars containing the usage label, remaining percentage, reset icon, and local reset time.
- Aligned percentage and reset/status columns across providers. The panel fits its content and selected spacing; weekly credit and automatic reload details appear below the progress bars and remain available in tooltips.
- Updated dark and light colors and simplified the toolbar styling.
- The companion now writes to `~/.claude/.credentials.json` when it renews a token. The write is atomic, stays owner-readable only, preserves every field the app does not own, and takes the same lock file the Claude CLI uses so the two never rotate the refresh token at once. Tokens are still never logged.
- Percentage columns fit their text and configured spacing instead of using a fixed 50/100-pixel width. Changing a gap refits the panel in both directions; ordinary usage refreshes preserve manually resized windows.
- Default usage cards use 36-pixel bars with additional room for weekly credit details, scale with the font setting, and show resize marks only on hover or focus. Previous untouched 78/96-pixel defaults migrate to compact heights; custom resized layouts are preserved.
- Refreshed English, Traditional Chinese, and Simplified Chinese overlay, settings, and reset-confirmation screenshots and README instructions.

### Fixed

- Wait for the initial enabled-provider refresh (including errors) before displaying the overlay, so live-data column sizing is completed while hidden.
- Prepare theme templates, layout, card sizes, and placement before the overlay first appears, avoiding visible initialization changes.
- Refit the overlay after settings layout updates so enabling the Codex 5-hour limit keeps weekly credits and the status line visible without scrolling.
- Center Yes/No button labels horizontally and vertically in the Reset to defaults confirmation.
- Measure the header and scrolling content directly before the ScrollViewer template is ready, so the initial window fits all visible cards instead of opening at the minimum height. The first display includes every visible card and the status line, with only the normal bottom inset.
- Progress tracks and fills now resize with their cards for saved sizes, dragging, keyboard resizing, and font changes.
- Skip Avalonia XAML compilation for the C#-only UI, avoiding an intermittent build-time DLL lock.
- Restore reliable tray registration by waiting until Avalonia exports the StatusNotifierItem before installing the tooltip bridge.
- Apply the selected window position at startup and on settings changes through XWayland when available; use the primary monitor’s working area to avoid reserved desktop panels.
- Restore the last on-screen position after hiding the window to the tray.
- Restrict replacement Claude credentials files to owner access during token refresh.
- Panel positioning now follows its configured screen anchor after provider visibility and content-size changes, including delayed native resize events.
- Disabled providers stop polling and their pending results no longer display stale errors. Re-enabling a provider resumes refreshing without restarting the app.
- Provider errors are tracked independently: a successful Codex refresh no longer clears an active Claude error. Hiding Claude bars preserves its errors; disabling Claude usage clears them.
- Removed extra right-side spacing from the settings list.
- Claude usage no longer stalls at "Waiting for usage data" after a login autostart. The stored OAuth access token expires after a few hours and the Claude CLI renews it only while the CLI itself runs, so following a reboot the companion was reading an expired token and reporting "Claude session expired" until the user happened to open Claude Code. It now renews the token itself through the same OAuth refresh grant the CLI uses, and also retries once when the server rejects a token that has not reached its recorded expiry.
- Saved gap settings and placeholder text are applied before the first display. The panel refits when the first usage result replaces waiting text, so startup respects the 128/16-pixel defaults without reopening Settings; manually resized widths remain preserved.
- The reset-time column stays at the progress bar’s right edge with a ten-pixel inset when the window is widened, instead of leaving an unused tail.
- Preset overlay positions use the desktop working area so left-bottom and other anchors avoid reserved taskbars and panels.

## [0.1.2] - 2026-08-10

### Added

- A Plasma 6 widget with compact circle or bar views and an expanded popup showing reset times, credits, and provider-specific errors.
- Independent display toggles for Claude's current session and weekly limits and Codex's five-hour and weekly limits.
- A standalone `.plasmoid` release artifact and a source-checkout installation script for the Plasma widget.

### Changed

- The overlay now computes its height from the visible usage cards and remains anchored to the configured screen corner after resizing.
- Refreshed the README screenshots and removed the stale package-rename upgrade note.

### Migration

- Existing `showFiveHourLimit` settings migrate to `showCodexFiveHour`; the legacy key is removed the next time settings are saved.

## [0.1.1] - 2026-08-09

### Added

- Keyboard shortcuts list: a **?** button in the panel header and a **Keyboard shortcuts** item in the system-tray menu open a localized list of every shortcut, grouped by window. `F1` opens the same list, and `Esc`, `F1`, or **OK** closes it.
- A shutdown watchdog that exits the process if the shutdown sequence has not finished within 10 seconds, so a stalled step can no longer leave a resident process holding the single-instance lock.

### Changed

- Reordered the panel header controls to keyboard shortcuts, pin (always-on-top), settings, refresh, minimize, and close, with wider spacing separating the two window controls from the panel actions.
- Refreshed the README screenshots for all three languages.

### Fixed

- **Quit** (and closing the panel with the system tray disabled) hid the window but left the process running. Disposing the single-instance lease blocked the dispatcher thread waiting for its own accept loop, whose continuations were queued back to that same thread; the wedged dispatcher then prevented the shutdown sequence from ever calling `Shutdown()`. The accept loop now runs off the dispatcher and both disposal paths are bounded.

## [0.1.0] - 2026-08-01

### Added

- Initial Linux port of Claude Codex Usage Companion, based on [gkfriend/codex-usage-companion](https://github.com/gkfriend/codex-usage-companion) (originally Windows/WPF).
- Compact always-on-top desktop companion built with Avalonia.
- Scriptable CLI with one-shot, JSON, and live-watch output.
- Codex `SessionStart` and `Stop` hooks that start or refresh one resident GUI process.
- English, Traditional Chinese, and Simplified Chinese usage text.
- Settings window for language, theme, window position, usage alerts, reset notifications, usage logging, system tray, login autostart, and always-on-top behavior.
- `.deb` package with KDE/GNOME application-menu entry and icon.
- Claude Code usage support: an `enableClaudeUsage` setting (default on) adds a Claude section (current session and current week, all models) stacked below the existing Codex section in the overlay, tray tooltip, usage log, and CLI `status`/`watch` commands, with a colored dot marking each card's provider and a `Usage credits: used / limit` line for Claude's pay-as-you-go extra usage. Reads the OAuth access token Claude Code itself already maintains in `~/.claude/.credentials.json` (never written or refreshed by this app) and calls Anthropic's usage endpoint directly, polled no more often than every 180 seconds regardless of the configured refresh interval. `CLAUDE_CREDENTIALS_PATH` and `CLAUDE_CLI_PATH` environment variables mirror the existing `CODEX_CLI_PATH` override pattern.
- A matching `enableCodexUsage` setting (default on) independently shows or hides the Codex section, with a Settings checkbox alongside Claude's; the overlay height, CLI output, and usage log all adapt to whichever providers are enabled, including both being off.
- Main-window keyboard shortcuts: `S` opens Settings, `Ctrl+R` refreshes usage, and `Esc` closes the window.
- Settings keyboard shortcuts: `Ctrl+S` saves, while `Esc` closes the active settings or warning window.
- A localized confirmation warning when closing Settings with unsaved changes, with options to discard the changes or continue editing.
- Four configurable system-tray icon styles: the original icon, Claude current-session remaining, Claude weekly remaining, and Codex session remaining (with weekly fallback when the five-hour window is unavailable).
- Bold, anti-aliased seven-segment remaining-usage digits on a dark tray-icon background, without a percent sign.
- **Refresh usage** and **Start automatically when I sign in** actions in the system-tray context menu.
- A categorized Settings layout with separators and an **Apply** button that saves without closing the window.

### Changed

- Renamed the package, CLI commands, XDG paths, desktop entry, and autostart file from `codex-usage-companion` to `codex-claude-usage-companion`, and then again to `claude-codex-usage-companion`. Existing `settings.json` migrates automatically on first run from whichever older package's config is found; old `.deb`s should be removed manually (`sudo apt remove codex-usage-companion` and/or `sudo apt remove codex-claude-usage-companion`) since each rename used a different package name.
- **Breaking:** `status --json`/`watch --json` now nest results under `claude`/`codex` keys (in that order) instead of a flat object (each key is present only when its provider is enabled).
- **Breaking:** the usage-update log gains a `provider` column/field (`codex` or `claude`) in all three formats (txt/csv/jsonl).
- The Claude section (current session/week) now appears before the Codex section in the overlay, tray tooltip, and CLI output.
- Card titles show each provider's own icon (the official Claude mark and the OpenAI mark) instead of a `[Codex]`/`[Claude]` text prefix.
- Settings actions now appear in the standard **OK**, **Cancel**, **Apply** order and are localized in all supported languages.
- Updated the application, tests, CI, and release builds to .NET 10 and C# 14.

### Notes

- No telemetry. This app never stores or writes authentication tokens of its own; when Claude usage is enabled, it reads the OAuth access token Claude Code already stores locally and sends it only to Anthropic's official API over HTTPS.

[0.2.4]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.2.4
[0.2.3]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.2.3
[0.2.2]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.2.2
[0.2.1]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.2.1
[0.2.0]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.2.0
[0.1.5]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.1.5
[0.1.4]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.1.4
[0.1.3]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.1.3
[0.1.2]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.1.2
[0.1.1]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.1.1
[0.1.0]: https://github.com/ychsieh95/claude-codex-usage-companion/releases/tag/v0.1.0
