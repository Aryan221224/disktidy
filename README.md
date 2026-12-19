# DiskTidy

A tiny (about 55 KB) Windows disk cleaner. It scans a drive in seconds, sorts everything into plain groups, and deletes only what you tick.

## Groups
- **Safe to clean** (green): caches, logs, temp files, Recycle Bin
- **Needs a look** (orange): app data, developer files, big leftovers
- **Your files** (red): documents, downloads, videos
- **Installed apps** (purple): uninstall through Windows Settings
- **Locked** (grey): Windows, page file, sign-in keys, anything in `protect.txt`

## Use
1. Run `DiskTidy.exe`, press **Scan drive**.
2. Tick items, press **Clean**. Double-click a folder to look inside.
3. Optional: **Run as administrator** for Program Files items, **Finish locked files at restart**, untick **Ask before cleaning** to delete without a prompt.

Command line, no window: `DiskTidy.exe --clean C:\` removes all safe items and writes `clean_log.txt`.

Add path fragments (one per line) to `protect.txt` to lock them.

## Build
Needs only Windows (uses the built-in .NET Framework compiler). Run `build.bat`.

Deletion is permanent unless you tick the Recycle Bin option. Review the list before cleaning.
