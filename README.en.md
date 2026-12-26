# Foldy

<img src="assets/icons/png/foldy-64.png" width="64" align="right" alt="Foldy icon" />

> **Thank you.**
> Open source and the help of many people brought me this far. With that gratitude, I'm giving Foldy as a small gift. Anyone can use it, free and easy.
>
> — CHA SEONG HYUN

[한국어](README.md) · **English**

[![CI](https://github.com/chadolkr/Foldy/actions/workflows/ci.yml/badge.svg)](https://github.com/chadolkr/Foldy/actions/workflows/ci.yml) [![CodeQL](https://github.com/chadolkr/Foldy/actions/workflows/codeql.yml/badge.svg)](https://github.com/chadolkr/Foldy/actions/workflows/codeql.yml) [![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/chadolkr/Foldy/badge)](https://scorecard.dev/viewer/?uri=github.com/chadolkr/Foldy)

### Foldy is a multi-purpose file manager that finds files fast

- **Every drive, ready on its own**: your PC, work and network drives, USB sticks, memory cards and Google Drive.
- **Nothing to set up**: install it and you're done.
- **No sudden load on your PC**: when other programs are busy, Foldy steps aside.

**[⬇ Download the latest version (MSI)](https://github.com/chadolkr/Foldy/releases/latest)** · [Microsoft Store](https://apps.microsoft.com/detail/XP8M2DSPH17Z14) · Windows 10/11 x64 · Free and open source (GPL-3.0) · [Website](https://chadolkr.github.io/Foldy/en/) · [User guide](assets/help/index.en.md)

🌐 Also in [Español](https://chadolkr.github.io/Foldy/es/), [日本語](https://chadolkr.github.io/Foldy/ja/), [简体中文](https://chadolkr.github.io/Foldy/zh-cn/)

![Foldy: folder analysis on the left, Git view on the right](docs/images/hero.png)

*(Real Foldy screens taken with fake sample folders. This one shows the Korean UI; the [user guide](assets/help/index.en.md) has screenshots in each language.)*

## Most-used features

In order of how often people use them. Open **Show details** only for what interests you.

### 1. Find anything · Ctrl+Space

Press Ctrl+Space in any program and type part of a name. **0.003 s** across 2.17 million files. Apps, Windows settings and quick math work in the same box.

<details>
<summary>Show details</summary>

- **Enter** opens, **Ctrl+Enter** opens the containing folder; a single click shows the containing folder, a double click opens.
- Find Windows settings in plain words such as "wifi", "printer" or "device manager".
- Math and units: `200*15%`, `5 km to mi`, `100F`. Enter copies the answer.
- Works even when Foldy is closed: a tiny helper (about 1 MB) waits for that one key.
- Results are grouped by kind and keep coming as you scroll.

[More in the guide](assets/help/index.en.md#find-anything)
</details>

### 2. Copy and move · two panes

Drag from the left pane to the right, or press **Ctrl+Shift+F5** (copy) / **F6** (move). Two kids play basketball while the fast parallel copy runs.

<details>
<summary>Show details</summary>

- Free space is checked first. If it won't fit, the copy doesn't start and Foldy points you to Free up space.
- Name conflicts are asked about all at once. Overwritten originals can be restored for 7 days.
- Copies are verified by size and time; a move deletes the source only after verification.
- Long jobs can continue in the background with [Close and continue]; you're told when done.

[More in the guide](assets/help/index.en.md#copy-and-move)
</details>

### 3. Look without opening · F3

Photos, documents, code and PDFs right on top of the list.

<details>
<summary>Show details</summary>

- Photos, the first frame of videos, PDF, Office documents, highlighted code and Markdown.
- DRM-protected or password-protected documents show a friendly note instead of an error.
- Cloud-only files are downloaded only when you click.

[More in the guide](assets/help/index.en.md#look-without-opening)
</details>

### 4. Free up space · folder analysis

See what takes up space as big boxes, and pick only what is safe to delete.

<details>
<summary>Show details</summary>

- Only things that can be rebuilt (temporary files, build output, `node_modules`, …). System folders are never touched.
- Everything goes to the Recycle Bin, so it can be restored.
- See how full the Recycle Bin is and empty it right there.

[More in the guide](assets/help/index.en.md#free-up-space)
</details>

### 5. Tidy Desktop and Downloads

Choose *where* and *how*. Foldy shows the result first and moves files only when you press. One undo puts it all back.

<details>
<summary>Show details</summary>

- The desktop goes into a "Desktop archive" folder by type.
- In Downloads it finds installers you already installed, duplicates and archives you already extracted.
- Gigabytes of logs are zipped by month.
- Nothing is deleted. For duplicates you choose which one stays.
- Big folders are read only once, and you can resume later.

[More in the guide](assets/help/index.en.md#tidy-the-desktop-and-downloads)
</details>

### 6. Folders from a template · Ctrl+Shift+T

Preview and create folder structures such as PARA, Johnny.Decimal, household papers, project phases (PMBOK, IT development, construction design), government work files (Korea) and YouTube videos.

<details>
<summary>Show details</summary>

- Each folder says what belongs in it.
- 19 well-known methods and standards, plus layouts suggested by Foldy for government work files (Korea) and YouTube videos.
- The government layout keeps one folder per duty, split by year, so handing over means passing on one folder. It's based on folder tips published by Korea's Ministry of Personnel Management.
- The YouTube layout keeps everything for a video, from plan to upload, in one `Date_Topic_Title` folder, and folder tidying never moves your footage.
- You can also tidy an existing folder into a template.

[More in the guide](assets/help/index.en.md#make-folders-from-a-template)
</details>

### 7. More

<details>
<summary>Undo mistakes · notes and locks · compare folders</summary>

- **Recycle Bin and previous versions**: Delete goes to the Recycle Bin; overwritten files can be restored for 7 days.
- **Locked notes, locked files and vaults**: AES-256 with a password; even file names are hidden.
- **Folder descriptions**: press **Describe** next to the folder location and answer just what it is, how far along it is and when it is due. **Add more** has boxes for your kind of work (office, design, public service, consulting and more). Status, due date and tags show in the folder list; see them all together or copy them as a table for Excel.
- **Compress**: Foldy asks about a password, splitting and where to save, one at a time. It measures the best number of parallel tasks for your PC once, now or later as you choose, then uses it.
- **Extract**: opens zip, 7z, rar, alz, egg and tar archives, including password-protected and split ones, without overwriting anything.
- **Compare and sync two folders**: see only what differs between the panes, then sync.
- **Who is using this file?**: when a copy or delete fails, Foldy names the program holding it.

</details>

<details>
<summary>Connect to AI (optional)</summary>

Connect Claude, Codex, Gemini, Cursor, VS Code or Antigravity with one button. Your AI can find files and check folder sizes through Foldy. It is **read-only**, sees only what your account can see, and is off by default. Everything else in Foldy works without AI and without the internet.

</details>

<details>
<summary>Work drives and slow drives</summary>

- Foldy measures each folder it opens and notices slow drives by itself: the list comes first, heavy work waits.
- On slow work drives it measures how many folders to read at once and picks the fastest.
- After quitting or updating, it continues where it left off.
- External disks are told apart by their serial number, so another disk under the same letter never gets mixed up.

</details>

<details>
<summary>Developer features · Git, SFTP, terminal</summary>

- **Git**: branch and changes appear when you enter a project; commit, pull and push with buttons, plus diff, history and blame.
- **SFTP**: open a server as a tab and drag files in and out.
- **Terminal**: open one right in the current folder.

</details>

## Languages

Korean, English, Spanish, Japanese and Simplified Chinese. Foldy follows your Windows display language (English otherwise); change it in Settings → Appearance → Language. The user guide (F1) comes in all five.

## Install

Download `Foldy-<version>-x64.msi` from the [latest release](https://github.com/chadolkr/Foldy/releases/latest) and double-click it. Updates are automatic. [Microsoft Store (Foldy Desktop)](https://apps.microsoft.com/detail/XP8M2DSPH17Z14) installs the same signed MSI.

> **The only official sources are https://github.com/chadolkr/Foldy and https://chadolkr.github.io/Foldy/, plus [Foldy Desktop on Microsoft Store](https://apps.microsoft.com/detail/XP8M2DSPH17Z14).** [SECURITY.md](SECURITY.md) explains how to verify a download (SHA-256, build provenance) and lists every network connection Foldy makes.

<details>
<summary>Show details</summary>

- **All users (default)**: adds a background service (FoldyIndexer) for instant search, removed on uninstall. Results only show your own folders and shared folders.
- **Just for me**: no administrator rights needed; every drive is still searchable without the service.
- The installers are code-signed (publisher CHA SEONG HYUN). The certificate is new, so if SmartScreen says "Windows protected your PC", check the publisher and click **More info → Run anyway**.
- Updates install only after the signature and hash check out, and wait for running copies to finish.
- Offline PCs: carry the MSI over on a USB stick.

</details>

## Learn more

- 📖 [User guide](assets/help/index.en.md) — also with **F1** in the app
- 🛠️ [Technical notes](docs/TECHNICAL.en.md) — architecture and the hidden tricks behind fast search (MFT and change journal, gentle gathering on slow drives, copy engine)
- 🔒 [Security](SECURITY.md) · [Privacy](PRIVACY.md) — nothing leaves your PC except update checks and bug reports you choose to send
- 🎨 [Design principles](docs/DESIGN-PRINCIPLES.md) · 📝 [Changelog](CHANGELOG.md)
- Build from source: .NET 10 SDK, Rust stable (MSVC), then `./build.ps1`

## Why open source?

> Open source is how I got this far. Foldy is my small way of saying thank you. I hope everyone, without discrimination, finds happiness.
>
> — CHA SEONG HYUN

That is why Foldy is released under GPL-3.0. If something bugs you or you have an idea, use **Make this for me** in the app (no sign-up), email [foldyfilemanager@gmail.com](mailto:foldyfilemanager@gmail.com), [open an issue](https://github.com/chadolkr/Foldy/issues) or send a pull request.

## License

[GPL-3.0-or-later](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · Developer CHA SEONG HYUN
