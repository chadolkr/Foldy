Fast file-name search on Windows needs a list (an index) built ahead of time. But each kind of drive allows different methods: NTFS on this PC, a PC without admin rights, USB sticks and memory cards, company and network drives, and cloud drives. Here is how to build that list on each of them quickly, without putting sudden load on the PC or the server.

## 0) First, the structure: split C# and Rust by role

The rule set in the original design was "a file explorer's bottleneck is I/O and drawing, not the language". So the languages were split by job, not by speed.

- **C# .NET 10 + WPF (the app)**: windows, cleanup, previews, and gathering non-NTFS drives. Runs only with normal user rights. Since drawing is the bottleneck, the file list is drawn by hand (FastFileList): a folder of 100,000 items opens in 0.03 s.
- **Rust (privileged and whole-disk work)**: the $MFT index service (SYSTEM, talks to the app over a named pipe), the parallel copy engine (a C ABI DLL via csbindgen), and the hotkey helper (Win32 only, about 1 MB of memory).
- **Why separate processes**: only the work that needs admin rights (reading $MFT) runs in the service, so the app never shows a UAC prompt. If one side hangs or crashes, the other stays up. The flip side: a SYSTEM service can't see the signed-in user's network or cloud drives, so the C# side gathers those itself.
- **Keep the boundary small**: work that ends up as the same Win32 call anyway (deleting folders is DeleteFileW) stayed in C# instead of moving to Rust. Every extra FFI boundary is more to test and more places to break.

## 1) NTFS: read $MFT instead of opening folders

NTFS keeps a table of every file ($MFT). Instead of opening each folder, read that table sequentially in 4–16 MB chunks and you get name, parent, size and timestamps in one pass: about 12 seconds for 1.8 million files. After that, follow the USN journal (the record of creates, deletes and renames).

- Store each node in about 40 bytes (parent id, name offset, size, time, subtree size) in flat arrays: about 40 MB per million entries.
- Save the list to a file and a restart restores it in about 0.1 seconds. It is only used when the trailing 64-bit hash, the volume serial, the journal ID, and the saved position (still inside the journal range) all match. If anything looks off, rebuild.
- Write to a `.tmp` file, sync it to disk, then rename. A power cut leaves the old file in place.

## 2) Without admin rights: read the USN journal as a normal user

Only administrators can read $MFT. But a normal user can call `FSCTL_READ_UNPRIVILEGED_USN_JOURNAL` on a handle to `C:\`. So re-read **only folders whose contents changed** since the last full pass and keep the previous list for the rest. A C: re-check went from 23 to 9 seconds (7 of 250,000 folders re-read).

- If the journal was recreated, more than 20,000 folders changed, or the volume is ReFS (128-bit file ids), don't trust it and read everything.
- For search, keep only the names in memory as one block of upper-case UTF-8: 0.94 s → 2–11 ms (69 MB for C:).

## 3) Read less using folder times, and test whether the times can be trusted

A folder's modified time changes only when something **directly inside** it changes. So for leaf folders (no subfolders), ask only for the time and reuse the previous list if it is unchanged.

- Don't use the subfolder times listed in the parent's directory listing. NTFS updates those late, so you miss changes (confirmed with a CI test).
- Whether folder times can be trusted differs per drive (on Google Drive the folder times did not change). If 3 or more folders, and more than 10%, have the same time but a different listing, read that drive fully every time. Halve that record every 2,000 checks so the drive gets another chance.

## 4) USB sticks and memory cards: step aside instead of sleeping

For directly attached drives, read one folder at a time on a thread in Windows background mode (`THREAD_MODE_BACKGROUND_BEGIN`). Its disk priority goes to the back of the queue, so it yields automatically when another program uses the disk.

- Measured: first pass on a memory card (exFAT) 353 s → 4.5 s, while another program's read latency stayed at 3.8 ms.
- Catch: this mode also lowers CPU priority, so the thread nearly stalls when the CPU is busy. Restore the CPU priority.

## 5) Network and company drives: measure how many to read at once

Remote drives answer slowly, so reading several folders in parallel is faster. How many depends on the server. So **try 4, 8 and 16 in turn** and pick **the smallest count** whose actual time per folder is within 125% of the best (re-measure every 300 decisions).

- Judge speed over 48 folders or one second of work, and halve only after two slowdowns in a row.
- Start with a pause of 20% of read time and increase it only when replies are more than 3× slower than usual. Batch pauses shorter than 15 ms into one (the Windows timer ticks in about 16 ms).
- Start the next folder as soon as a slot frees up, so one slow folder doesn't leave the other slots idle.
- Measured: a company security drive went from 2,000 to 7,600–12,800 entries per minute. Google Drive first pass 61 s → 7.5 s.

## 6) Resume after interruptions, and recognize a swapped disk

- While gathering, every 10 seconds save each folder's time and list position (append-only) and the folders still to read, so it resumes where it left off after closing, updating, or the drive dropping.
- Plug in a different external disk and it can get the same E:. So name each list `drive letter#volume serial`. The volume GUID was not used because it differs per PC even for the same disk.

## Bonus: tuning copy and move speed on its own

The same idea (measure, then choose) is used for copying. The parallel copy engine, like `robocopy /MT`, is written in Rust.

- **Start from the path, then measure.** SSD→SSD starts at 4 threads up to 16, 1–2 if an HDD is involved, network starts at 8 up to 32. SSD vs HDD is detected with `IncursSeekPenalty`, network with UNC paths or `DRIVE_REMOTE`.
- **Score every 2 seconds.** Score = bytes/s + files/s × 64 KB (so many small files count fairly). More than 5% better: add 2 threads; otherwise roll back and rest for 5 windows. Paused windows are ignored.
- **Remember what worked.** The best count is saved per drive pair (e.g. `ssd:C:\|hdd:D:\`) and the next copy starts there.
- **Large files get their own lane.** Files of 256 MB or more go through 1–2 unbuffered lanes (`COPY_FILE_NO_BUFFERING`), largest first.
- **Check before writing.** Free space and the FAT32 4 GB limit are checked before a single byte is written, and each target folder is listed once to find name clashes up front. A move on the same volume is a rename; across volumes it's copy → verify → delete the original.
- Measured (inside one NVMe SSD, Defender real-time scan on, median of 3, Foldy with size+time verification on): one 1 GB file 2.96 s (346 MB/s) vs `robocopy /MT:8` 4.97 s and 4.57 s under the same conditions. 10,000 × 4 KB files: 9.73 s, on par with robocopy (the ~2.5 ms per-file cost dominates, so it stops improving around 8 threads).

## Where I implemented this

These methods are in Foldy File Manager, an open-source Windows file manager I'm building (Rust: $MFT parsing and the index service; C#: gathering other drives). Code and more detail are in [the technical notes on GitHub](https://github.com/chadolkr/Foldy/blob/main/docs/TECHNICAL.en.md). If you know a better way or spot a mistake, please tell me.
