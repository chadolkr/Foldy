# Foldy Technical Notes

[한국어](TECHNICAL.md) · **English**

How Foldy is built, and the hidden tricks behind "find files on every drive, with no setup and no load on your PC". For how to use Foldy, see the [user guide](../assets/help/index.en.md).

- [Architecture](#architecture)
- [Components](#components)
- [Finding: a different method per drive](#finding-a-different-method-per-drive)
  - [NTFS drives: the MFT and the change journal](#ntfs-drives-the-mft-and-the-change-journal)
  - [Without administrator rights](#without-administrator-rights)
  - [Non-NTFS drives: gentle gathering](#non-ntfs-drives-gentle-gathering)
  - [Telling disks apart by serial number](#telling-disks-apart-by-serial-number)
- [Never freezing the screen](#never-freezing-the-screen)
- [Copy engine](#copy-engine)
- [Folder analysis](#folder-analysis)
- [Ctrl+Space even when Foldy is closed](#ctrlspace-even-when-foldy-is-closed)
- [Safety](#safety)
- [Measured numbers](#measured-numbers)
- [Further reading](#further-reading)

## Architecture

```mermaid
flowchart LR
    subgraph User["User account"]
        App["Foldy.exe<br/>C# .NET 10 · WPF<br/>UI · tidy · preview · Git · SFTP"]
        Hotkey["foldy-hotkey.exe<br/>Rust · ~1 MB<br/>Ctrl+Space · scheduled gathering"]
        Crawler["SlowCrawler<br/>gathers non-NTFS drives<br/>(inside Foldy)"]
        CopyEng["foldy-copy<br/>Rust parallel copy engine<br/>(DLL)"]
        AI["AI apps<br/>Claude · Codex · Gemini…"]
    end
    subgraph System["SYSTEM service (all-users install)"]
        Index["foldy-index.exe<br/>Rust · FoldyIndexer<br/>MFT index · USN · analysis · updates"]
    end
    Disk[("NTFS drives<br/>$MFT · USN journal")]
    Other[("Work · network · cloud<br/>USB · SD (exFAT etc.)")]
    Store[("%ProgramData%\Foldy\Index<br/>*.idx snapshots")]
    List[("%LOCALAPPDATA%\Foldy\crawl<br/>drive#serial lists")]
    SQL[("SQLite<br/>analysis · tidy plans")]

    App <-- "Named pipe" --> Index
    Hotkey -- "pipe / launch" --> App
    AI -- "MCP (stdio, read-only)<br/>Foldy.exe --mcp" --> App
    App --> CopyEng
    App --> Crawler
    Index --> Disk
    Index --> Store
    Index --> SQL
    Crawler --> Other
    Crawler --> List
```

- The program that draws the screen (Foldy.exe) is separate from the one that reads whole disks (foldy-index.exe). If one stalls or crashes, the other keeps running.
- Only the work that needs administrator rights (reading the MFT) runs in the service; the UI always runs as a normal user, so no UAC prompt appears.
- A SYSTEM service can't see a signed-in user's network or cloud drives, so Foldy gathers those itself, under the user's account.

## Components

| Part | Language | What it does |
| --- | --- | --- |
| `src/Foldy.App` | C# WPF | The executable: windows, guided tidying, updates, single instance |
| `src/Foldy.UI` | C# WPF | Themes, the custom-drawn file list (FastFileList), treemap, Markdown viewer |
| `src/Foldy.Presentation` | C# | View state, slow-drive detection, folder time polling |
| `src/Foldy.Core` | C# | Models, per-drive work queues, gathering (SlowCrawler · CrawlPace), tidy rules, Find anything |
| `src/Foldy.Analysis` | C# | Analysis DB, treemap layout, direct scanning |
| `src/Foldy.Git`, `Foldy.Providers.Sftp` | C# | git.exe integration, SSH.NET |
| `engine/foldy-ntfs` | Rust | $MFT parsing, index snapshot format |
| `engine/foldy-index` | Rust | Index service, USN tracking, analysis snapshots, update installer |
| `engine/foldy-copy` | Rust | Parallel copy engine (C ABI, csbindgen) |
| `engine/foldy-hotkey` | Rust | Hotkey helper (Win32 only, no window) |

## Finding: a different method per drive

Foldy's biggest strength is that **every kind of drive gets ready to search without the user choosing anything**. For each kind of drive it picks the fastest method that puts the least load on the system.

| Drive | Method | When checking again |
| --- | --- | --- |
| Local NTFS (with service) | Service reads the whole $MFT | USN journal, live |
| Local NTFS (no service: "Just for me" or Store) | Read folder lists in parallel | Unprivileged USN records, changed folders only |
| USB · SD (exFAT · FAT) | One at a time, yielding to Windows | Only folders whose time changed |
| Work and network drives | Measure the best parallel width | Only folders whose time changed (self-tested) |
| Cloud drives such as Google Drive and NAVER WORKS Drive | Read in parallel | Everything each time (folder times don't change) |

### NTFS drives: the MFT and the change journal

- **Read the whole $MFT.** Instead of opening folders one by one, Foldy reads NTFS's file table ($MFT) sequentially in 4–16 MB chunks to get names, parents, sizes and times at once. About 12 seconds for 1.8 million files.
- **Changes come from the USN journal.** Creates, deletes, renames and size changes are applied as they happen.
- **0.1 seconds after a restart.** The index is saved to `%ProgramData%\Foldy\Index\<volume GUID>.idx` (right after a full build, every 10 minutes when changed, and on service stop). On start it's loaded and only later changes are replayed. It is used only if the trailing 64-bit hash, the volume serial, the journal ID and the saved position within the journal's range all match; anything doubtful means a full rebuild.
- **Crash-safe saving.** It writes `.idx.tmp`, syncs it to disk, then renames it into place. A crash leaves the old file intact.
- **About 40 bytes per node.** Parent, name offset, size, time and subtree size in arrays: about 40 MB per million entries. The same index powers the folder size column, analysis and log search without reading the disk again.
- **Only what you may see.** The service indexes the whole PC, but results include only the searching user's folders and public folders.

### Without administrator rights

The "Just for me" install and the Store edition do the same job without the service. It is one program; with no service, it switches to this method by itself.

- **A change journal normal users can read.** A normal user can't read the $MFT, but can call `FSCTL_READ_UNPRIVILEGED_USN_JOURNAL` on a `C:\` directory handle. Only folders whose contents changed since the last full gather are read again; the rest reuse the previous list. Rechecking C: went from 23 s to 9 s (7 of 250,000 folders re-read).
- **When in doubt, just gather.** If the journal was recreated, more than 20,000 folders changed, or the volume uses 128-bit file IDs (ReFS), it reads everything as usual.
- **In-memory name search (NameIndex).** Only the names from the finished list are kept in memory as one uppercase UTF-8 block, taking search from 0.94 s to 2–11 ms. C: uses 69 MB and builds in about 0.5 s.
- **Parallel only the first time.** The first build reads up to 8 folders at once on disks (up to the CPU count) and 4 on USB or SD (C: 35.6 s → 21.9 s).
- **Ready 3 minutes after sign-in.** When Foldy is closed, the hotkey helper launches `Foldy.exe --gather` (no window) to catch up on changes made while it was off.

### Non-NTFS drives: gentle gathering

Secure work drives, NAS, USB sticks, memory cards and Google Drive are gathered by `SlowCrawler`. The goal is **fast, but never a sudden load on the PC or the server**.

**Read less**

- A folder's modified time changes only when an item directly inside it changes. So for **leaf folders** (no subfolders) Foldy **asks only for the time** and reuses the previous list when it matches. That's far lighter than listing.
- The folder's own time comes from the `.` entry in its listing, so it isn't asked separately (identical to a separate query on all 11,681 folders tested).
- Subfolder times written in the parent's listing are not used: NTFS updates them lazily and changes would be missed (confirmed by CI tests).
- **It tests whether times can be trusted.** If 3 or more re-read folders, over 10%, have the same time but a different list of names, that drive is read in full every time. The tally halves every 2,000 checks so a changed drive can earn trust again.
- **"Nothing changed" signal.** If free space and the top folder's time match the last run, the scheduled gather is skipped. Renames alone don't show up there, so it gathers anyway after 6 hours.
- Recently changed folders and the paths to favorite and recent folders (PreferFirst) are read first.

**No load**

- **Near drives** (directly attached USB and SD) are read one folder at a time on a thread in Windows background mode (`THREAD_MODE_BACKGROUND_BEGIN`, last in the disk queue), so it steps aside whenever another program uses the disk. Measured: the other program's read latency stayed at 3.8 ms. CPU priority is restored (with CPU priority at the bottom too, it nearly stopped on a busy PC).
- **Far drives** (network or cloud, or folders that usually take 20 ms or more to answer) **try 4, 8 and 16 parallel reads in turn** and pick **the smallest width** within 125% of the fastest time per folder. They measure again every 300 decisions.
- Speed is judged over 48 folders or one second's worth (so a few huge folders don't sway it). A slowdown is believed only twice in a row, and then the width is halved.
- Rest starts at 20% of read time and grows only when answers are more than 3× slower than usual (up to 3×). Rests shorter than 15 ms are pooled and taken at once (the Windows timer ticks every ~16 ms).
- A free slot reads the next folder right away, so one slow folder doesn't leave the other slots idle.
- Up to 3 drives at once, one gatherer per drive. During jobs such as copying it pauses and says "I'll continue when the job is done".

**Resume after interruption**

- While gathering, `.marks` (time and list position per folder, append-only) and `.resume` (folders left, counts) are saved next to `.part` (the list) every 10 seconds. After quitting, an update or a disconnected drive, it continues where it left off. After 7 days it starts over.
- If drives the service doesn't handle are still being gathered when you close Foldy's window, only the window hides; Foldy quits by itself when done (immediately on Windows shutdown or sign-out).
- **Progress**: with a previous complete count it uses that; the first time, for local drives, gathered file size ÷ used space gives "about 40%". For network and cloud drives used space can belong to another disk, so the first run shows only counts and speed.

**Reading folder lists**

- `FindFirstFileExW` (`FindExInfoBasic`, `FIND_FIRST_EX_LARGE_FETCH`, `\\?\` long paths) fetches big batches. The reparse tag in each entry is used to skip only junctions and symbolic links, so cloud drives—where every folder is a reparse point—don't need a separate open per folder.
- Hidden folders and cloud file folders are included. Only Windows folders such as the Recycle Bin and System Volume Information, hidden+system files and links are skipped.

### Telling disks apart by serial number

Unplug one external drive and plug in another, and both can be E:. So lists are named **`drive letter#volume serial number`** (set when formatting and written on the disk itself, so it's the same on any PC).

- Every 5 seconds (once for network drives) the serial is checked again; if it changed, that letter's state and change notifications are dropped and a new list is used.
- If the same disk shows up under another letter, the letters in its list are rewritten and the list is reused.
- The service also compares the serial on USN read errors; for a different disk it saves the previous index, clears it and retries every 30 seconds.
- Volume GUIDs differ per PC even for the same disk, and volume labels are often empty or duplicated, so neither is used.

## Never freezing the screen

- **The UI thread never reads the disk.** Each drive has its own work queue, so one unresponsive network drive can't hold other tabs.
- **Slow drives are detected automatically** (`DriveSpeedTracker`). The time until a folder's first batch arrives is tracked as an exponential moving average; above 250 ms, or any single wait over 2 s, makes it a slow drive. Nothing is stored and there's nothing to set.
- On slow drives, thumbnails, per-file icons and Git checks are skipped, and instead of change watching Foldy **asks only the visible folder's time every second** (`FolderTimePoller`; every 5 s if a query takes over 300 ms; never overlapping). Size-only changes are caught by a full refresh every 45 s.
- **The list is custom-drawn** (`FastFileList`). A folder with 100,000 items opens in 0.03 s, and batches are appended while keeping the scroll position.
- Cloud-only files are never read (reading would start a download). Previews load only on click.
- Recycling and deleting run in a separate helper process (`Foldy.exe --file-op`), so a crashing shell extension from another program can't take Foldy down.

## Copy engine

Parallel copying like `robocopy /MT`, written in Rust (`engine/foldy-copy`).

```
scanner ─▶ planner ─▶ space check ─▶ large-file lane (≥256 MB, 1–2 workers, unbuffered)
                                    small-file lane (the rest, N workers)   ─▶ verify ─▶ finish
```

- **Before writing a single byte**, it checks free space on the target and FAT32's 4 GB file limit. If it doesn't fit, it doesn't start.
- Each target folder is listed once to find every name conflict up front.
- Files are copied with `CopyFile2`; pause and cancel happen inside the progress callback.
- Thread count tunes itself: SSD → SSD starts at 4 up to 16, 1–2 when an HDD is involved, network 8 up to 32. The best value is remembered.
- Verification compares size and modified time (optionally CRC32 content). Moves on the same volume are renames; across volumes it's copy → verify → delete source.
- Overwritten originals are kept for 7 days in a hidden folder on the same drive (previous versions).

## Folder analysis

- The service walks its in-memory index to build a per-volume SQLite snapshot without reading the disk again, so it takes seconds. The app opens it read-only.
- Drives without the service use the gathered list; if there's no list or it looks wrong (file sizes add up to less than a quarter of used space), it scans directly at low priority.
- The treemap uses a squarified layout, drawn directly.
- Cleanup suggestions come from one rules file (`assets/cleanup-rules.json`) shared by Rust and C#: only when the matching project file is next to it, only when unused for a while and big enough, and system folders are always excluded.

## Ctrl+Space even when Foldy is closed

- At sign-in a tiny `foldy-hotkey.exe` (Rust, a single Win32 `RegisterHotKey`, about 1 MB of memory) waits for one key. No keyboard hook, so it never sees other keystrokes.
- On press it notifies a running Foldy through a pipe, or starts a Foldy that shows only the search window. After the search window has been closed for 10 minutes, that Foldy exits and gives the memory back.
- The same helper checks `gather-every.txt` every minute and starts scheduled gathering (`--gather`) only while Foldy is closed. No Task Scheduler entries to register or clean up.

## Safety

- **Updates**: `update.json` is signed with Ed25519, and installers are installed only after their hash checks out. Installers are built only by GitHub Actions from public code, with attestations, an SBOM and SHA-256 sums ([SECURITY.md](../SECURITY.md)).
- **Vaults and locked notes**: AES-256 encrypted zip, password stretched with PBKDF2-SHA256 600,000 times. File names are hidden too, and decrypted content stays in memory.
- **AI connection (MCP)**: talks only over standard input/output (never opened to the network), and every tool is read-only.
- **Tidying**: deleting goes only to the Recycle Bin, size and modified time are rechecked right before moving, and Git or developer project folders are never touched. Tidy plans are saved to SQLite (changed rows only) so you can resume.

## Measured numbers

| What | Number | Conditions |
| --- | --- | --- |
| Name search | 0.003 s | Laptop, 2.17 million files, service |
| First NTFS index | ~12 s | 1.8 million files, service |
| Index restore after restart | ~0.1 s | Snapshot |
| C: first gather without service | 21.9 s | 2 million files, parallel |
| C: recheck without service | 9 s | Unprivileged USN |
| In-memory name search | 2–11 ms | C: 69 MB |
| Memory card (exFAT) first gather | 353 s → 4.5 s | Yielding instead of sleeping |
| Google Drive first gather | 61 s → 7.5 s | |
| Secure work drive | 2,000 → 7,600–12,800 files per minute | Measured parallel width |
| Opening a big folder | 0.03 s | 100,000 items |

## Further reading

The documents below are in Korean.

- [DESIGN.md](DESIGN.md): the original design
- [index-persistence.md](index-persistence.md): index snapshots
- [copy-engine.md](copy-engine.md): copy engine
- [disk-analysis.md](disk-analysis.md): folder analysis and cleanup rules
- [auto-update.md](auto-update.md), [release-signing.md](release-signing.md): updates and signing
- [mcp.md](mcp.md): AI connection
- [DECISIONS.md](DECISIONS.md): decisions and why (with every measurement)
- [DESIGN-PRINCIPLES.md](DESIGN-PRINCIPLES.md): design principles
