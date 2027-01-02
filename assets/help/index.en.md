# Foldy User Guide

> **Thank you.**
> I got this far thanks to open source and to many people who helped me along the way. With that gratitude, I'm giving Foldy as a small gift. It's free for everyone, so please enjoy it.
>
> — CHA SEONG HYUN

**Foldy is a multi-purpose file manager that finds files fast.** It gets every drive ready by itself — work drives, USB sticks, memory cards, even Google Drive — and finds things as you type. There's nothing to set up, and it never suddenly slows your PC down.

Open this guide any time with **F1** or the **?** button at the bottom of the left menu. The most-used features come first. Click **▸ Show details** only where you want to know more.

| | |
| --- | --- |
| Version | {{version}} |
| Made by | CHA SEONG HYUN |
| Repository | https://github.com/chadolkr/Foldy |
| License | GPL-3.0-or-later (free for everyone) |

**Contents**

1. [Many tools in one Foldy](#many-tools-in-one-foldy)
2. [Find anything](#find-anything) · Ctrl+Space
3. [Copy and move](#copy-and-move) · two panes, Ctrl+Shift+F5·F6
4. [Look without opening](#look-without-opening) · F3
5. [Free up space](#free-up-space) · folder analysis
6. [Tidy the Desktop and Downloads](#tidy-the-desktop-and-downloads)
7. [Make folders from a template](#make-folders-from-a-template) · Ctrl+Shift+T
8. [Describe your folders](#describe-your-folders) · boxes for your work, due dates, tags
9. [Compress and extract](#compress-and-extract) · password, split, extract, email
10. [Undo mistakes](#undo-mistakes) · Recycle Bin, previous versions
11. [Notes and locks](#notes-and-locks) · locked notes, vault
12. [Compare and sync two folders](#compare-and-sync-two-folders)
13. [Connect to AI](#connect-to-ai)
14. [Work drives and slow drives](#work-drives-and-slow-drives)
15. [Developer features](#developer-features) · Git, SFTP, terminal
16. [First run](#first-run)
17. [A tour of the screen](#a-tour-of-the-screen)
18. [Text size and settings](#text-size-and-settings)
19. [Keyboard shortcuts](#keyboard-shortcuts)
20. [Updates](#updates)
21. [Sending an idea](#sending-an-idea)
22. [Reporting problems](#reporting-problems)
23. [Choosing free software safely](#choosing-free-software-safely)
24. [FAQ](#faq)
25. [Learn more](#learn-more)

## Many tools in one Foldy

Finding files, checking disk space, comparing folders, connecting to servers: doing each one usually means installing and learning a separate program. Foldy brings together the **everyday basics** of what these specialist tools do well. Install one app and use it all in the same window.

![What ten specialist tools do, with the everyday basics of each available in Foldy](images/en/one-app.png)

<details>
<summary>Show details</summary>

| What you want to do | A tool that does it well | In Foldy |
| --- | --- | --- |
| Find files by name | Everything | [Find anything](#find-anything) |
| Launch apps, do math | Flow Launcher | [Find anything](#find-anything) |
| See what takes up space | WinDirStat | [Free up space](#free-up-space) |
| Find identical files | dupeGuru | [Tidy Downloads and folders](#tidy-the-desktop-and-downloads) |
| Copy and move with two panes | Double Commander | [Copy and move](#copy-and-move) |
| Look without opening | QuickLook | [Preview (F3)](#look-without-opening) |
| Compare two folders | WinMerge | [Compare and sync two folders](#compare-and-sync-two-folders) |
| Keep files behind a password | VeraCrypt | [Vault](#notes-and-locks) |
| Exchange files with a server (SFTP) | WinSCP | [SFTP tab](#developer-features) |
| See changed files, commit | Git | [Git view](#developer-features) (needs Git for Windows) |

- Each of these is an excellent specialist tool, and Foldy doesn't replace everything they do. When you need the deeper features, use them alongside Foldy.
- Foldy isn't affiliated with the makers of these tools and doesn't include their programs. Names and logos belong to their owners. Where it isn't clear that a logo may be used, we show a picture we drew ourselves.
- Logos: Git (Jason Long, CC BY 3.0) · WinDirStat (WinDirStat Team, CC BY 3.0) · Double Commander (Andryei Gudyak, GPL) · QuickLook (QL-Win, GPL) · dupeGuru (Jérôme Cantin, GPL) · WinMerge (GPL) · Flow Launcher (MIT)

</details>

## Find anything

Whatever program you're in, press **Ctrl+Space** and a big search box appears in the middle of the screen. Type part of a name and results show up right away. **Enter** opens, **Ctrl+Enter** opens the folder it's in, **Esc** closes.

Besides files, the same box finds apps, Windows settings ("Wi-Fi", "printer") and does math (`12*3+4`, `5 km to mi`). It works even when Foldy is closed.

![Find anything](images/en/quicksearch.png)

<details>
<summary>Show details</summary>

**What you can find**

- **Files and folders** on every drive. A preview (picture, first lines, size, date) appears on the right.
- **Apps** from the Start menu, launched by name.
- **Windows settings and Control Panel**: "display", "text size", "Device Manager", "environment variables", "add or remove programs". Plain words such as "driver" or "not responding" work too.
- **Foldy features** by name: "settings", "folder analysis".
- **Say it like you would to a person**: "tidy my downloads", "write a note", "empty the recycle bin", "make text bigger".
- **Math and units**: `200*15%`, `100F`, `2 GB MB`. Enter copies the answer.

**How to read the results**

- The best match is shown big at the top, then apps, settings, folders and files in groups.
- Use the buttons under the box (All · Apps · Settings · Folders · Files · Foldy features) or **Tab** to see more of one group. Each group shows how many it found.
- Files keep coming as you scroll down.
- With the mouse, **one click** opens the folder the file is in, **double-click** opens the file.
- Drag the short bar above the box to move the window. It opens there next time.
- A bloodhound sniffs out your files. Turn off "Show motion effects" in Settings to see text only.

**Getting ready in advance**

To find things fast, Foldy keeps a list of files for each drive. Under each drive in the left menu you'll see "Ready to find" or "Making the file list · 12,345 files".

- Only the first time takes a little while, and you can already find what's been gathered so far.
- After that, only changed folders are read again.
- Work drives, USB sticks, Google Drive and NAVER WORKS Drive are gathered gently in the background. Foldy rests more when a drive slows down and pauses while copying.
- Choose how often to refresh in Settings → General → Quick search (every hour, every 6 hours, once a day, or only when I ask).
- To rebuild now, right-click a drive → **Rebuild the list now**.

**If the shortcut clashes**

If another program or a Chinese/Japanese input method uses Ctrl+Space, Foldy tells you on first run and lets you pick another key. Change it any time in Settings → Shortcuts.

**Search only this folder**: type a name in the search box above the file list (**Ctrl+F**) and press Enter. Results open in a new tab.

Foldy never searches the internet. What you type never leaves your PC.

</details>

## Copy and move

Two panes sit side by side. **Drag** from left to right or press **Ctrl+Shift+F5** to copy, **F6** to move. **F5** refreshes, like File Explorer. **Delete** sends to the Recycle Bin.

Right-click menus, drag and drop, and Ctrl+C·V work just like Windows File Explorer.

![The Foldy screen](images/en/main.png)

<details>
<summary>Show details</summary>

| To do this | Key |
| --- | --- |
| Rename | **F2** (or click twice slowly) |
| Copy / Move | **Ctrl+Shift+F5** / **F6** (to the folder in the other pane. Nothing is sent to a hidden pane when only one pane is shown) |
| New folder | **F7** or **Ctrl+Shift+N** |
| Recycle Bin / Delete for good | **Delete** (or **Ctrl+D**) / **Shift+Delete** |
| Copy · Cut · Paste | **Ctrl+C / X / V** (works with File Explorer) |

- **Drag and drop**: on the same drive it moves, to another drive it copies. Hold **Shift** to move, **Ctrl** to copy. Drop on a folder to put things inside it. You can also drop on a folder in the folder list on the left, a folder name in the location bar, or a tab. Pause over a closed folder or another tab to open it.
- **Ctrl+drag into the same folder, or Ctrl+C then Ctrl+V,** to make a copy, just like File Explorer: `Report - Copy.docx`, then `Report - Copy (2).docx`. Works for folders and several items too. A plain drop does nothing.
- If a file with the same name exists, Foldy asks "Keep both / Replace / Skip" and can do the same for the rest.
- If there isn't enough free space, Foldy tells you before it starts.
- When copying takes more than 1.5 seconds, two kids play basketball in the jobs pane. Done? Three-pointer! You can turn this off in Settings.

  ![Kids playing basketball while copying](images/en/jobs-mascot.png)

- If a file can't be copied because another program is using it, Foldy names that program (for example "Microsoft Excel is using it").
- Type letters to jump to a file that starts with them.
- Tabs: **Ctrl+T** new tab, **Ctrl+W** close, drag a tab to reorder or move it to the other pane. Open tabs come back next time. Click a folder with the middle mouse button, or right-click → **Open in new tab**, to open it in a new tab. Right-click a tab for **Duplicate tab** and **Close other tabs**.

</details>

## Look without opening

Select a file and press **F3** to open a preview above the list. See photos, PDFs, Office documents, text and code without opening them.

`.md` notes are shown nicely inside Foldy, and **Ctrl+Shift+I** shows only the pictures, big.

<details>
<summary>Show details</summary>

- Drag the preview edge to change its height. It closes by itself when you go to another folder.
- Cloud-only files, network or slow drives and SFTP files are read only when you click **[Preview]**, so no download starts by surprise.
- Password-protected Office files and DRM files show a short note instead of an error.
- **Markdown (.md)**: tables, checkboxes, code, pictures and an outline. **Ctrl+F** finds inside the document. The pencil button (**Write**) lets you edit. Pictures from the internet load only when you click [Load images].
- **Images only** (Ctrl+Shift+I): other files are only hidden, never moved. **Space** to view big (← → next, wheel zoom, R rotate), **Ctrl+wheel** for thumbnail size. Click [Show all files] above the list to turn it off.

</details>

## Free up space

When your disk is full, click **Free up space** in the left menu. Pick where to look, and Foldy shows what takes up space as big boxes. The bigger the folder, the bigger the box.

It suggests only what is safe to delete (temporary files, caches, folders that can be rebuilt), and deleting always goes to the Recycle Bin.

![Folder analysis](images/en/analysis.png)

<details>
<summary>Show details</summary>

**How to use it**

- Click a box to go inside. Right-click, Backspace or the mouse back button goes up one level.
- Lists too: biggest folders, biggest files, folders with many files, by type, old files, folders that grew since last time.
- Right-click a drive in the left menu → Analyze to start right away. **F5** analyzes again, **Esc** stops.
- Drives that are ready to find finish in seconds because Foldy doesn't read the disk again.

**Only safe suggestions**

Temp folders, browser caches, old installers, unfinished downloads, crash dumps, package caches (npm, NuGet, pip…) and build output in developer projects (node_modules, bin·obj, target…). Each is suggested only when it hasn't been used for a while and is big enough.

- System folders such as Windows and Program Files are never suggested.
- Windows Update files and old Windows installs are safer to remove with Windows, so Foldy offers [Open Windows cleanup recommendations].
- Antivirus quarantine files are left out on purpose. Clean those inside the antivirus program.

**Find folders you can delete**

![Find folders you can delete](images/en/rebuildable.png)

Finds rebuildable folders that pile up in developer projects (node_modules, bin·obj, target, __pycache__, .venv, dist·build, Unity Library…). Tidy menu → **Find folders you can delete**.

- Only inside the folder you're looking at, biggest first. You see how many folders were checked, and [Stop] stops.
- Picked only when the matching project file is next to it (node_modules next to package.json). A photo folder that happens to be called "build" is left alone.
- Anything used in the last 30 days and `.git` are not picked.

**Clean developer caches**: empties npm, NuGet, pip, Yarn, Docker build caches and more, using only each tool's official command. This can't be undone, so Foldy shows the size and asks once.

**Deleting folders with lots of files**

![Deleting many files](images/en/bigdelete.png)

Deleting a folder with more than 5,000 files asks first. The default is the Recycle Bin. **[Fast delete]** skips the Recycle Bin and is much faster, but can't be undone. The default button in that confirmation is [Cancel]. Links (junctions) are removed as links only; the folder they point to is not touched.

</details>

## Tidy the Desktop and Downloads

**To tidy the folder you're viewing**, press **[Tidy folder]** in the row of buttons above the file list, or right-click a folder and choose **Tidy this folder…**. Pick a way, such as by type or by date, and you see the result first.

Click **Tidy Desktop, Downloads, folders** in the left menu and Foldy asks one step at a time, like tidying a room. It first shows what it found and what will happen, then you choose **[Tidy as shown] [Show details] [Later]**.

Nothing is thrown away by itself. Foldy tells you where things went, and **[Undo]** puts everything back.

![Tidying by conversation](images/en/guide.png)

<details>
<summary>Show details</summary>

**Desktop tidy**: files not used for 7 days move to the "Desktop archive\year-month\type" folder on your Desktop. Shortcuts, files used in the last 7 days and folders stay.

**Downloads tidy**: shows files worth tidying, in groups.

| What it finds | Rule |
| --- | --- |
| Installers for programs already installed | Only when the name clearly matches an installed program |
| Duplicate files | Same size and content. The shortest name is kept |
| Archives already extracted | A .zip with a folder of the same name next to it |
| Old files | Not used for 90 days (you pick these yourself) |

Send what you picked **[To Recycle Bin]** or **[Archive]** (Downloads\Archive\year-month).

**Log cleanup**: old `.log` files that pile up to gigabytes are packed into monthly zips in the same folder (usually 85% smaller). Originals go to the Recycle Bin only after the zip is checked to match. **Logs used by a database (such as Oracle) and files that aren't text are never compressed, moved or deleted, even if they are named `.log`.**

**Tidy a folder your way**

![Folder tidy window](images/en/organize.png)

Move a messy folder by type, by date or into a method like PARA. You see the result first and can untick anything you don't want moved. Identical files are grouped so you can pick which to keep. For big folders, [Close and keep going] works in the background and tells you when it's done.

- Git repositories and developer project folders are never tidied, because builds could break.
- Folders holding video or design editing files (Premiere, DaVinci Resolve, VEGAS, CapCut, Photoshop and so on) are kept together too, because moving originals could make clips or images go missing in your editor.
- Files in use, programs and shortcuts are not moved.

**Set a method per folder**: right-click a folder → **Choose how to manage this folder…** (PARA, Johnny.Decimal, numbers and dates, by date). Foldy checks now and then and tells you in one line when something needs tidying. The choice is kept in a hidden `.foldy.md` in that folder, so it follows the folder.

**Work tags**: select files and press **Ctrl+Shift+D** to mark them "Done". Handy when you go through many files one by one. [Next file] at the top jumps to the next one not done yet.

**A gentle nudge**: when lots of files pile up on the Desktop or in Downloads, Foldy asks in one line when it starts. At most once a week. Turn it off in Settings → General → Tidy reminders.

</details>

## Make folders from a template

Ever tried a method like PARA and got stuck making the folders? Click **[Template]** next to **New folder** above the file list (**Ctrl+Shift+T**, also in the left menu), pick one, and the folders appear at once, each with a note on what goes inside.

![Picking a template](images/en/para-template.png)

<details>
<summary>Show details</summary>

**Built-in templates (well-known methods and standards, plus Korean government and YouTube layouts suggested by Foldy)**

- **Personal and work**: PARA, Johnny.Decimal, numbers and dates, GTD, client and project work, document stages, research and study, household papers, government work files (Korea)
- **Projects (international standard stages)**: project management (PMBOK), IT system development documents (ISO/IEC/IEEE 12207), construction and design information (ISO 19650), business records (ISO 15489)
- **Research and data**: Cookiecutter Data Science, BIDS (brain imaging), TIER reproducible research
- **Photos, creative work, archives**: photo and video archive, design and creative assets, YouTube video making, archive by date

**PARA** sorts by "when does it end?" into four places.

| Folder | What goes in |
| --- | --- |
| 1_Projects | Things you're doing now (with an end date) |
| 2_Areas | Things you keep looking after (health, money, home) |
| 3_Resources | Reference material for some day |
| 4_Archives | Finished things (move here instead of deleting) |

- You see the result first. Untick folders you don't need.
- Existing folders are left as they are; only missing ones are made.
- Save your own structure as "My template" and use it again.
- Not sure which fits? The **folder wizard** asks a few questions and recommends one.

💡 Whatever method you use, keep one `00_Inbox` at the top. Put new files there first and sort them once a week, and nothing piles up.

**Government work files (Korea)** creates one folder per duty, split by year inside. When someone takes over, you hand on just one folder. It follows Korean public offices, so in other countries check your office's own rules first.

- Each duty folder has `00_Handover` for procedures and handover notes, plus a folder per year with 01_Plan, 02_Progress and 03_Results. Files submitted for parliament, audits and information requests go in `98_Data requests`, forms and guidelines in `99_Common`.
- For your next duty, use the template inside the Work files folder with a new number. In a new year, the same number and duty name adds only the new year, and your files stay as they are.
- End file names with V1 while drafting, F1 when revised after sending for approval, and FF once approved.
- Don't put classified or restricted documents here. Register official records in your office's records system.
- Sorting by duty and period and the file names are based on folder tips published by Korea's Ministry of Personnel Management. The plan, progress and results folders are Foldy's suggestion, not a government standard.

**YouTube video making** creates one folder per video, split into 01_Plan, 02_Footage, 03_Sound, 04_Graphics, 05_Edit and 06_Upload.

- Names follow `Date_Topic_Title`, such as `2026-12-24_Book_Book title` or `2026-12-24_Product_Cordless vacuum`, so the name alone tells you what kind of video it is. If you cover just one topic, leave it empty.
- Use the same template for your next video. Made inside the YouTube folder, it's added there, and `_Shared` (logo, music) stays as it is.
- Once you start editing, don't move the originals, or clips go missing in your editor. Foldy's folder tidying leaves these folders alone too.
- This isn't an official standard. It's a layout Foldy suggests, based on methods several YouTubers have shared.

</details>

## Describe your folders

A folder name rarely tells you how far the work got or who was in charge. Open the folder and press **Describe** next to its location. The full folder location, such as `C:\app`, shows large at the top, and Foldy asks just three things: what it is, how far along it is, and when it is due. Filling in one is enough. What you write shows up right in the folder list and at the top of the folder.

![The small window that opens when you press Describe](images/en/folder-note-new.png)

![Descriptions in the list and at the top of a folder](images/en/folder-note-list.png)

<details>
<summary>Show details</summary>

**When you want to write more**

In the same window, press **Add more** and pick your kind of work to get the boxes that fit it.

![Pick your work and describe the folder](images/en/folder-note-edit.png)

| Work | Boxes shown first | How it helps |
| --- | --- | --- |
| Office work | Status, person in charge, due date, keep until | Note who owns a report or contract and when it's due |
| Design, photo, video | Client, status, due date, final file, font and photo rights | Know which file is final and how long you may use a photo |
| Public service | Number, person in charge, status, keep until, who may see it | Copy the folder list as a table when you hand over |
| Consulting | Client, status, person in charge, due date, who may see it | Tag finished work "reusable" and find it for the next proposal |
| Legal and tax | Client, number, status, due date, keep until | Find folders by case number or date |
| Research | Number, person in charge, status, who may see it, keep until | Note when and how the data was collected |

- You can also see how to use it under **New**, at the top of the left menu.
- In a narrow window only the pencil shows, or the button moves to the row below. You can also right-click a folder → **Edit folder description…**.
- When you open a folder with several files named "final" or "v2", Foldy asks once whether to note which one is really final.
- You don't have to fill in everything. Picking just a status is enough to show it in the list. Foldy remembers your kind of work for the next folder.
- Write the due date the way you like, such as `2026-12-31`. Within 7 days, or once it's late, a red mark appears next to the folder name. Set the status to "Done" and it goes away.
- Click a suggested tag to add it, or type your own, separated by commas.

**See them all together**: left menu **Find** → **Folders with descriptions…**. The nearest due dates come first.

![All folders with descriptions](images/en/folder-notes.png)

- Type a name, client or person, or a tag such as `#delivered`. The buttons above show only "Due within 7 days" or one status.
- **Copy as a table for Excel**, then paste: you have a handover or progress list.
- In **Ctrl+Space**, typing a client or tag finds the folder too.

**Make a folder index for handover**

Open the folder to hand over, then choose **Find** on the left → **Make a folder index…**. The folders inside are numbered 1, 1.1 and so on, with their description, person, status, due date and keep-until beside them.

- Choose how many levels to include, from 1 to 3. Folders without a description show "(no description)".
- **Copy for a document**, then press Ctrl+V in your handover notes: it appears as a table.
- **Save as a file…** and choose Word (DOCX), Excel (XLSX), text (TXT), Markdown (MD) or Hangul (HWPX). You don't need an office suite.
- Only folder names and descriptions are included, not file names or contents. Hidden folders are left out, and only the first 1,000 folders are listed.

**Good to know**

- The description is kept in a hidden file, `.folder_description.md`, inside the folder. Copy or move the folder and it goes along. Delete that file and the description is gone.
- In a shared folder, anyone who can open the folder can read the description. Don't write passwords there.
- If a folder can't be written to, its description is saved on this PC only.
- On slow and network drives, descriptions aren't shown in the list, only at the top once you open the folder. Server (SFTP) folders can't have one.
- "Keep until" and "Who may see it" are notes for people. Foldy doesn't delete or block anything because of them.

</details>

## Compress and extract

Select files or folders, right-click and choose **Compress…**. It's also under **Tidy** in the left menu, or type "zip" in Ctrl+Space. Foldy asks one thing at a time.

First, Foldy lists the files and folders where you are. What you selected is already ticked, and it works with nothing selected too. Tick the box to the left of anything else you want and press **Next**. Your ticks stay when you **Open** a folder or go to another one.

![Choosing files and folders to compress with tick boxes](images/en/compress-pick.png)

1. **Add a password?** With one, even the names of the files inside are hidden.
2. **Split into several files?** Pick the email size (18 MB each) or choose your own.
3. **Where should I save it?** The same folder, the desktop, or anywhere you like.

The originals stay as they are. The first time, Foldy asks whether to **tune for your computer** now. It measures once how many files to compress together for the best speed and remembers the result. It usually takes about 10 seconds, or a few minutes on a slow computer. If you're busy, choose **Do it later**. You can compress right away, and choose **Tune for my computer** after any archive is done.

**Emailing programs (.exe and so on)**: add a password. Without one, services like Gmail block the archive. Even with a password it may be blocked. If so, upload it to Google Drive or another cloud and send the link. Don't put the password in the same email; tell the person by phone or text.

![The Compress window asking about a password](images/en/compress-steps.png)

### Extract an archive

Right-click an archive → **Extract…** and choose where to put it. If it has a password, Foldy asks for that first. It's also under **Tidy up** in the left menu, or type "extract" in Ctrl+Space.

The archive stays as it is, and nothing is overwritten. If a name is already taken, (2) is added. If there are files that can run programs inside, Foldy tells you first.

![The Extract window asking where to extract](images/en/extract-steps.png)

<details>
<summary>Show details</summary>

![Measuring the best number of parallel tasks](images/en/compress-tune.png)

- **Without a password: `.zip`**. It opens right in Windows. Many files or one big file, the work is spread over several cores.
- **With a password: `.7z`**. It uses strong encryption (AES-256). To open it, people need Foldy or a program such as 7-Zip. If the password is forgotten, no one can open it, and Foldy doesn't save it.
- **Split files: `.001`, `.002`…**. Put them all in one folder and open the `.001` file with Foldy or a program such as 7-Zip.
- Links and online-only files are left out. If some files can't be read, Foldy tells you which.
- If you stop, the unfinished archive is removed. Items on different drives can't be compressed together.
- The number of parallel tasks is based on your logical cores and measured separately for many small files and for one big file. It's saved on this PC only.
- Archives with a password are made by [7-Zip](https://www.7-zip.org) (Igor Pavlov, GNU LGPL), which comes with Foldy.
- **What it can extract**: zip, 7z, tar, gz, bz2, xz, rar, alz and egg, including password-protected and split ones (`.001`, `.part1.rar` and so on). Keep all parts in one folder; you can pick any of them. When compressing, Foldy makes only zip and 7z.
- rar, alz and egg are opened by a small helper program built on open-source MIT-licensed code (rarchive, unalz, unegg). If an archive uses a rare method it can't read, Foldy tells you.
- **Where things go**: a single folder or file is placed as it is. Several items go into a new folder named after the archive. If you stop or something goes wrong, the files extracted so far are removed.
- **Safe extracting**: files that try to leave the folder you chose are blocked, and links aren't created. If the archive came from the internet, the extracted files keep that mark, so Windows checks them when you open them.
- File names in older zips are read using this PC's language.

</details>

## Undo mistakes

Press **Ctrl+Z** to undo what you just did in Foldy. A rename goes back to the old name, moved items go back to their folder, copies and new folders go to the Recycle Bin, and items sent to the Recycle Bin come back. Press it again to go further back (up to 30 steps; forgotten when Foldy closes). Anything changed in the meantime is left alone.

Files you delete in Foldy go to the **Recycle Bin**. Its size shows at the bottom of the left menu; click to open it.

If you **overwrite** a file with the same name while copying in Foldy, the original is kept for 7 days. Right-click the file → **Previous versions…** to bring it back.

<details>
<summary>Show details</summary>

- **Previous versions**: pick a time and click [Restore] (the current file is kept too, so you can switch back) or [Save next to it]. Versions are kept in a hidden folder on the same drive, so it's instant. After 7 days, or past 2 GB (or 5%) per drive, the oldest go first. Overwrites made outside Foldy aren't covered.
- **Emptying the Recycle Bin** can't be undone, so Foldy asks once more.
- **Delete for good** (Shift+Delete) and deleting on a server (SFTP) can't be undone either, so Foldy always asks.
- Foldy only asks when something can't be undone. Anything that can be undone just happens.

</details>

## Notes and locks

Jot things down in a **New note**. Put things you need to hide, like a Wi-Fi password, in a **Locked note**, and important files and folders in a **Vault** with a password. All of these are under **Protect** in the left menu.

![Locked note](images/en/memo.png)

**Back up to an external drive** (left menu, **Protect**): plug in an external drive or USB stick and press [Back up]. Only new or changed files from Desktop, Documents, Pictures and Videos are copied. Nothing is ever deleted from the backup, and when a file has changed, the earlier copy stays in the "Older versions" folder. Hidden files and online-only files are not included. To get a file back, copy it from the "Foldy backup" folder on the drive. When it's done, unplug the drive.

**Ransomware check** (left menu, **Protect**): finds shared folders that other PCs can open without a password. It only looks and changes nothing. If your files suddenly won't open, click [I think I've been hit] to see what to do, step by step. It doesn't block ransomware, so keep your antivirus on.

<details>
<summary>Show details</summary>

**New note**: a `New note.md` appears in the current folder and the note window opens. Write on the left and see the result on the right. Paste pictures with **Ctrl+V**, drag them in or click **[Screen capture]**. With pictures, the note is saved as one `.textpack` file. **Ctrl+S** saves, and closing saves too.

**Locked note**: creates `New note.memo.foldylock`. It asks for the password every time and locks itself after 5 minutes of no use. Unlocked text never stays on disk.

**Lock a file**: right-click a file → **Lock (password)…**. You get `contract.pdf.foldylock`; after checking it opens correctly, Foldy asks whether to send the original to the Recycle Bin.

**Vault**: right-click a folder → **Put in a vault…**. The folder becomes one `name.foldyvault` file. Open it to preview, take out or add files.

- **If you forget the password, even Foldy can't open it.** The password isn't stored anywhere.
- Strong encryption (AES-256), and file names are hidden too. 7-Zip and similar tools can't open it; use Foldy.
- New passwords need 8 characters or more. A sentence of a few words is best.
- On a work PC, check first that file encryption fits your security policy.

</details>

## Compare and sync two folders

Not sure whether the folder on your USB stick or the one on your PC is newer? Open both in the two panes and click **Find → Compare and sync both panes**. Foldy tells you something like "The right side is newer. 12 files were changed."

<details>
<summary>Show details</summary>

- Shows files only on one side and which side is newer (by size and modified time, within 2 seconds counts as the same).
- Choose [Left → Right], [Right → Left] or [Newest on both]. Foldy shows the list to copy first and syncs after you confirm.
- It never deletes files that are only on one side, and never overwrites a newer file with an older one. Overwritten files are kept, and [Undo] puts things back.
- Files changed on both sides are not picked automatically; Foldy asks one by one.
- If some files look like ransomware locked them (a bad program that locks files and asks for money), Foldy stops and asks before overwriting the good ones.
- Git repositories and developer project folders are skipped. Video and design work folders are compared.

</details>

## Connect to AI

One click on **[Connect to AI]** for an AI app like Claude, and when you ask "find last year's quote", Foldy finds it on your PC. It only reads; it never moves or deletes. Every Foldy feature works without AI too.

![AI connection](images/en/mcp.png)

<details>
<summary>Show details</summary>

**Connecting**: **⋯ (More) → Connect to AI…** at the bottom of the left menu, or "AI connection" in Ctrl+Space. Only AI apps installed on this PC are shown (Claude Desktop, Claude Code, Codex, Gemini CLI, Cursor, VS Code, Antigravity). Clicking adds Foldy to that app's settings (the original settings are backed up).

**After connecting** (shown per app on screen)

![After connecting](images/en/mcp-next.png)

1. **Quit the AI app completely and start it again.** Closing Claude Desktop's window with X doesn't quit it; use [Restart Claude] on the screen.
2. Open a **new chat**.
3. Check that **foldy** is on in the tools list, and click [Allow] if asked.

**Try asking**

- "Find last year's quote"
- "Which folders take up the most space on drive D?"
- "Summarize what's in my Downloads folder"
- "Which files in the reports folder are still under review?"

**Peace of mind**

- It can only find files, list folders, show folder sizes, folder notes, work tags and drive status. **Everything is read-only.**
- It sees only what your account can see, and nothing is opened to the internet.
- Off by default; turn it off any time on the same screen.
- For other AI apps, copy the settings from "Add manually" (`Foldy.exe --mcp`). ChatGPT can only connect over the internet, so it isn't supported for safety.

</details>

## Work drives and slow drives

Places where folders open slowly, like a secure work drive or a network drive, are detected **automatically**. Foldy shows the list first and puts heavy work off, so it never freezes. Nothing to set up.

<details>
<summary>Show details</summary>

- Foldy times every folder it opens. On a slow drive, a **Slow drive** label appears next to the location bar.
- On slow drives, thumbnails, per-file icons and Git checks are skipped, and previews open only when you click [Preview].
- When files are added from elsewhere, Foldy lightly checks only the folder's time every second and shows them right away (every 5 seconds if the drive is slow).
- A drive that doesn't answer never holds up other tabs and panes. Press **Esc** in that tab to stop.
- Top folders marked "system" or "hidden" are shown just like File Explorer does.
- These drives get ready to find in the background too. Even if you close Foldy's window, it keeps gathering until done, then quits by itself.
- Curious how it's done? See the [technical notes](https://github.com/chadolkr/Foldy/blob/main/docs/TECHNICAL.en.md).

</details>

## Developer features

Step into a Git repository and you see the branch and how many files changed. Open SFTP servers as tabs and upload or download by dragging. Open a terminal right in the current folder.

![Git view](images/en/git-changes.png)

<details>
<summary>Show details</summary>

**Git** (needs Git for Windows)

- The **Git bar** above the file list: branch, commits to push and pull (↑↓), number of changes, [Pull] [Push] [Commit…] [Open Git view].
- Next to file names: **Modified**, **Added**, **New file**, **Conflict**, in plain words.
- **Git view**: changes (tick to commit, unified or side-by-side diff), history (branch graph), Blame (who changed each line and when), stash, switch branches.
- Force push uses only `--force-with-lease`, after a warning.

**SFTP and SSH**

- Connect with the **SFTP** button at the right of the tab bar or **Ctrl+Shift+O**. Passwords, key files and `~/.ssh/config` are supported.
- A new server shows its fingerprint and asks first. Saved passwords are encrypted by Windows.
- Overwrites are written to a temporary file first and swapped in, so the original survives a failure.
- In an SFTP tab the terminal button becomes **SSH** and opens on the same server and folder.

**Terminal**: the toolbar button or **Ctrl+`** opens Command Prompt or PowerShell in the current folder. **Ctrl+Shift+`** opens it as administrator (always asks Windows). Windows Terminal is used when installed.

</details>

## First run

On first run Foldy sets things up so they're easy to see: **text size** (choose while seeing the real look), **brightness** (light, dark, follow Windows) and the **search shortcut**. Then a 30-second **short intro** plays.

![Short intro](images/en/tour.png)

<details>
<summary>Show details</summary>

- The short intro plays like a vertical short video, showing the real Foldy screen one feature at a time. Click the right side for next, left for back, [Skip] any time.
- Scenes you've seen don't come back; after an update, only new features get a scene.
- Watch again: **?** at the bottom of the left menu → "Watch the short intro".
- After an update Foldy doesn't ask again; one line says "Updated".

</details>

## A tour of the screen

On the far left is the **left menu**, and next to it **two panes** side by side. The pane you're using has a colored line under its tabs. **Tab** moves to the other pane.

<details>
<summary>Show details</summary>

**Left menu** (top to bottom)

- **New**: shows how to use what's new and what it is good for, and lets you try it right away. It goes away once you open it; to see it again, press **?** below → **New: how to use what's new**. New also marks the place where the feature really is, until you use it once. Both go away after two weeks.
- **The four buttons below it**: Find anything, Free up space, Tidy Desktop·Downloads·folders, Make folders from a template.
- **Favorites**: the pin button next to the title pins the current folder.
- **Recent folders**: Desktop, Downloads, Documents, Pictures and Videos are always at the top, then the 5 folders you opened last. Folders moved to OneDrive open at their real place. If you use OneDrive, its folder appears here too, with a cloud. Online-only files have a small cloud on their icon and are downloaded only when you open them.
- **Drives**: name, usage bar (red above 90%), free space, and whether it's ready to find.
- **Tools** in four groups: Find · Tidy · Protect · Connect.
- **Recycle Bin**, and at the very bottom Settings (**Ctrl+,**), Help (**F1**) and More (⋯).
- The top button (**Ctrl+Shift+B**) folds the menu down to icons.

![The window that opens from New at the top of the left menu](images/en/new.png)

**One pane** (top to bottom)

1. **Tab bar**: each folder tab has its own color. Drive buttons and the SFTP button on the right.
2. **Location bar**: click a part to go there; click empty space or press **Ctrl+L** to type. Even when the window is narrow, the blank spot at the right end shows the full location, and the copy button next to it copies the current folder's path.
3. **Toolbar**: show or hide the folder list (**Ctrl+B**), back·forward·up, search box, refresh, terminal.
4. **Button row**: New folder, Template, Tidy folder, Copy, Move, Rename, Delete, Preview. Each pane has its own, and a button always acts on the pane it belongs to. The arrow on Copy and Move points to the other pane. In a narrow pane some buttons show only an icon; point at one to see its name.
5. **Folder list | File list**: the folder list follows the folder you're in. When you delete or create a folder, it updates right away. It always starts at the left edge; to see the end of a long name, move the scroll bar at the bottom. Drag the edge to change its width.
6. Below the two panes: the **jobs pane** (copy progress) and the **status bar**.

To make one pane big, use the single-pane button in the toolbar. Only one Foldy runs at a time; starting it again brings the open window to the front.

</details>

## Text size and settings

If the text is small, press **Ctrl+=** to make it bigger and **Ctrl+-** to make it smaller. **Ctrl+0** follows Windows text size again. Open Settings with **Ctrl+,**.

<details>
<summary>Show details</summary>

- By default Foldy follows Windows Settings → Accessibility → **Text size**. Text and buttons grow together, and dialogs and note windows open at the same size.
- Settings pages: General, Appearance, List, Terminal, Copy, Updates, Shortcuts.
- **Brightness**: follow Windows · light · dark · retro. **Accent color**: Foldy orange or the Windows accent color.
- **List spacing** (compact · normal · roomy) and **Show hidden files** (**Ctrl+H**) are also under More (⋯).
- **Language** follows Windows (한국어, English, Español, 日本語, 简体中文; English otherwise). You can change it in Settings.
- Motion effects (basketball, bloodhound): Settings → General → "Show motion effects".
- Settings live in `%LOCALAPPDATA%\Foldy`.

</details>

## Keyboard shortcuts

Every command can be found by name with **Ctrl+Shift+P**. Change keys in Settings → Shortcuts.

<details>
<summary>Show details</summary>

| Key | Action |
| --- | --- |
| **Ctrl+Space** | Find anything (from any program) |
| **F1** | This guide |
| **F2** / **Ctrl+Shift+F5** / **F6** / **F7** | Rename / Copy / Move / New folder |
| **F3** | Preview |
| **Delete** / **Ctrl+D** / **Shift+Delete** | Recycle Bin / Recycle Bin / Delete for good |
| **Tab** | Other pane |
| **Ctrl+T** / **Ctrl+W** | New tab / Close tab |
| **Ctrl+Tab** / **Ctrl+Shift+Tab** | Next / Previous tab |
| **Alt+←** / **Alt+→** / **Alt+↑** | Back / Forward / Up |
| **Ctrl+L** | Type a location |
| **Ctrl+Z** | Undo what you just did |
| **Ctrl+Shift+C** | Copy path (selected files and folders, or the current folder if nothing is selected) |
| **Ctrl+F** | Search this folder |
| **F5** / **Ctrl+R** | Refresh |
| **Ctrl+H** | Show hidden files |
| **Ctrl+B** | Show the folder list |
| **Ctrl+Shift+B** | Fold the left menu |
| **Ctrl+Shift+I** | Images only |
| **Ctrl+Shift+N** | New folder |
| **Ctrl+Shift+T** | Make folders from a template |
| **Ctrl+Shift+O** | Connect to an SFTP server |
| **Ctrl+Shift+D** | Mark as done |
| **Ctrl+`** / **Ctrl+Shift+`** | Terminal / Administrator terminal |
| **Ctrl+=** / **Ctrl+-** / **Ctrl+0** | Bigger / Smaller / Follow Windows |
| **Ctrl+Shift+P** | All commands |
| **Ctrl+,** | Settings |

</details>

## Updates

Foldy gets new versions by itself. When one is ready, a "New version available" window appears; click **[Update now]** and you're done. If a copy is running, it installs after the copy finishes.

![Update progress](images/update-progress.png)

<details>
<summary>Show details</summary>

- Checks 5 seconds after starting and every 6 hours. Installs only after checking that Foldy really made it (digital signature).
- While installing, two kids play basketball in a small window, which closes when the new Foldy opens.
- If you open Foldy while it is updating, it says "Foldy is updating" and closes by itself. Just open it again in a moment.
- Works behind company proxies by using the Windows settings as they are.
- To check now: More (⋯) → **Check for updates…**. If it fails, you see why.
- Settings and the find-ready file lists stay as they are after an update.

</details>

## Sending an idea

Is something inconvenient, or is a feature missing? Click **Make this for me** at the bottom of the left menu, write it down and press **Send**. No sign-up and no email address needed.

![The Make this for me button at the bottom of the left menu](images/en/ideas-button.png)

The developer reads every idea and decides. Not everything can be added, but you can see what happened to yours under **Your ideas** in the same window.

![The idea box, with the status of three sent ideas below it](images/en/ideas.png)

<details>
<summary>Show details</summary>

- **Status**: Under review → Planned → Added. If it can't be done, it says "Not this time". If the developer left a reply, you see it too.
- **Foldy tells you when it's added.** Once you're using the version that has your idea, one line at the top of the window lets you know, once.
- **No connection?** The window shows an email address instead. You can still write and press **Send**: the idea is kept on this PC and sent by itself when you're connected.
- **PC that is never online?** Write your idea and press **Send from phone**. Point your phone's camera at the QR code and an email opens with the address ([foldyfilemanager@gmail.com](mailto:foldyfilemanager@gmail.com)) and your text filled in. If the text is long, only the address is filled in. The status of emailed ideas isn't shown in the app.

  ![The QR code that opens an email on your phone](images/en/ideas-phone.png)

- **What is sent**: your text, the type of idea, the Foldy version and the display language. Your name and files are not sent. Ideas aren't published, but please don't write anything secret.
- **You can see the status only on the PC you sent it from.**
- If something is broken or shows an error, use [Reporting problems](#reporting-problems) instead. It includes logs that help find the cause.

</details>

## Reporting problems

If something looks wrong, click **Report a problem** at the bottom of the left menu. A GitHub page opens with the app and Windows versions and recent logs filled in.

<details>
<summary>Show details</summary>

- Foldy notes problems when they happen and asks the first time whether to send them (always / just this once / don't send). Change this any time in Settings → General.
- Reports contain only the app and Windows versions, the error and recent logs. **File locations and user names are removed.**
- **Problem recording**: for problems that only happen sometimes, click More (⋯) → **Start problem recording**, do the thing again, then stop recording and Foldy asks whether to send it. It turns itself off after 24 hours.
- Log files: More (⋯) → **Open log folder**.

</details>

## Choosing free software safely

There is a lot of excellent free software. But some people hide harmful programs in **fake installers** that pretend to be well-known apps, so don't install files from just anywhere. Before you install any program (Foldy included), check these things.

1. **Download from the official site.** Fake sites can show up in ads or at the top of search results, so check the address letter by letter. Avoid files from blogs or messengers.
2. **Check who made it.** Right-click the installer → **Properties** → **Digital Signatures** to see who signed it. If that tab is missing, the file is not signed.
3. **Read the setup screens.** Clear the check boxes for any other programs it offers to install.
4. **Keep your antivirus and updates on.** Don't install a file that tells you to turn off your antivirus. Also skip files that promise paid programs for free.

<details>
<summary>Show details</summary>

**How you can check Foldy.** All of its source code is public, so anyone can look at what it does. Being public doesn't by itself guarantee that there are no problems, so we also publish evidence you can check yourself.

- **Official addresses**: https://github.com/chadolkr/Foldy, https://chadolkr.github.io/Foldy/, and "Foldy Desktop" in the Microsoft Store. A Foldy from anywhere else may be fake.
- **Signer**: the installer's digital signature shows "Open Source Developer SEONG HYUN CHA".
- **Build record**: installers are built from the public source on GitHub's servers, and GitHub keeps a [proof of origin](https://github.com/chadolkr/Foldy/attestations).
- **Automatic security checks**: GitHub's security scan (CodeQL) looks for weak spots whenever the code changes and every week.
- **It never asks for money**: if it wants payment, an account or a license key, it is a fake Foldy.
- The [security page](https://github.com/chadolkr/Foldy/blob/main/SECURITY.md) shows how to check that your file is genuine, easiest way first.

</details>

## FAQ

<details>
<summary>Search only finds files in the current folder.</summary>

Getting ready to find isn't finished yet, or it's turned off. Look at the status under the drive in the left menu. The first time takes from tens of seconds to a few minutes depending on the drive, and you can already find what's been gathered. Also check Settings → General → Quick search.

</details>

<details>
<summary>Is it really free? Does it work without internet?</summary>

Yes. No ads, no paid features. Everything works offline. The internet is used only for update checks, problem reports you agreed to, ideas you send, and SFTP·Git connections you make yourself.

</details>

<details>
<summary>Do I have to stop using File Explorer?</summary>

You can use both. Right-click menus, drag and drop and shortcuts are the same as File Explorer, so there's little to learn.

</details>

<details>
<summary>My secure work drive shows an empty screen.</summary>

Click More (⋯) → **Start problem recording**, open that drive again, then stop recording and send it.

</details>

<details>
<summary>Updates don't work on the company network.</summary>

Click More (⋯) → **Check for updates**. If it still fails, paste the reason shown into [Reporting problems](#reporting-problems). For a PC with no internet, copy the installer (MSI) from another PC on a USB stick.

</details>

<details>
<summary>I don't have administrator rights.</summary>

Download the "Just for me" installer. It installs for this user only, without an administrator prompt, and updates itself. Making the file list takes a bit longer the first time.

</details>

<details>
<summary>I want to turn off the moving pictures (basketball).</summary>

Turn off Settings → General → "Show motion effects".

</details>

## Learn more

- **Technical notes**: how Foldy is built (architecture diagram) and the hidden tricks that make it fast and never freeze → [docs/TECHNICAL.en.md](https://github.com/chadolkr/Foldy/blob/main/docs/TECHNICAL.en.md)
- **Website**: https://chadolkr.github.io/Foldy/en/
- **Source code and issues**: https://github.com/chadolkr/Foldy
- **Contact**: [foldyfilemanager@gmail.com](mailto:foldyfilemanager@gmail.com)
- **Privacy**: no ads, no analytics, no tracking. Your files stay on your PC.
- **License**: GPL-3.0-or-later. Anyone can use, change and share it for free.
