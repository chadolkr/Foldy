# -*- coding: utf-8 -*-
"""템플릿 사용법 (assets/templates/<id>.guide.md) 영어판. python build/i18n/guides.py 로 <id>.guide.en.md 를 만든다."""

LANG = 'en'

G = {
'para': r'''# How to use PARA

> Everything goes into one of four boxes, based on "when does it end?". With only four boxes, you spend little time deciding where things go.

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **1_Projects** | Work with a deadline or end point. E.g. moving house, the Q3 report, renewing a passport | Work that never ends (that's Areas) |
| **2_Areas** | Ongoing responsibilities that never end. E.g. health, finances, car, running a team | One-off tasks |
| **3_Resources** | Reference material by topic. E.g. recipes, design references, manuals | Documents for things you're responsible for |
| **4_Archives** | Things that are finished or no longer used. Folders moved from the other three | Material you use now |

Not sure where something goes? Ask in this order:

1. **When does it end?** If it has a date → 1_Projects
2. **Do I keep looking after it?** If it needs managing forever → 2_Areas
3. **Is it just for reference?** → 3_Resources
4. None of these and no longer used → 4_Archives

## Example tree

```
Documents/
├─ 1_Projects/
│  ├─ 2026-11_Moving/
│  └─ 2026-12_Year-end tax/
├─ 2_Areas/
│  ├─ Health/
│  └─ Finances/
├─ 3_Resources/
│  └─ Cooking/
└─ 4_Archives/
   └─ 2026-03_Passport renewal/
```

## Naming rules

- Pattern: `Date_Topic_Content[_vVersion].ext`
- E.g. `2026-11-18_Moving_QuoteComparison_v02.xlsx`, `2026-03-02_Checkup_Results.pdf`
- Name project folders `StartYearMonth_Name` (2026-11_Moving) so they sort by start date.
- Use two-digit versions like `_v01`, `_v02`. Avoid "final" and "really final".

## Keeping it tidy

- When a project ends, move its folder **as a whole** to 4_Archives. Don't delete it.
- Once a month, skim 1_Projects and move finished work to the archive.
- 2_Areas rarely changes. If you have more than 10 areas, check whether you've split them too finely.
- Stopping subfolders at 2–3 levels makes things easier to find.

## When another style fits better

- Lots of material that you want to reach directly by number → **Johnny.Decimal**
- Freelance or sales work split by client → **Client project work**
- Mostly photos and videos → **Photo & video archive**
''',
'johnny-decimal': r'''# How to use Johnny.Decimal

> Every place gets a number. Say "22.04" and its location is settled. Great when you have lots of material and often look up the same things again.

## Three levels

| Level | Looks like | Meaning | Limit |
|---|---|---|---|
| **Area** | `10-19`, `20-29` | A big topic. One range of ten is one area | up to 10 |
| **Category** | `11`, `12`, `21` | A box inside an area, numbered within the area's range | up to 10 per area |
| **ID** | `11.01`, `22.04` | The actual place where material goes | 01–99 per category |

## What goes in / what doesn't

- **Area folders** contain only category folders. Don't put files there directly.
- **Category folders** contain ID folders (`11.01 Name`) or files with an ID number.
- **00-09 System** holds only the number list (the index document) and notes about the system itself.
- **Never go deeper than three levels.** If you want to split further, take a new ID number.

## Keeping the number list

The number list (`00.00 Number list.md`) is the heart of this method. Write one line every time you create a new number, and you'll know what's where without opening folders, and you'll never use the same number twice.

## Example tree

```
00-09 System/
└─ 00 Index/
   └─ 00.00 Number list.md
10-19 Life/
├─ 11 Home/
│  └─ 11.01 Lease agreement/
└─ 12 Car/
20-29 Money/
├─ 22 Taxes/
│  └─ 22.04 2026 Year-end tax/
└─ 23 Insurance/
```

## Naming rules

- Pattern: `Number Content.ext` — the number is the location.
- E.g. `11.01 Car insurance policy.pdf`, `22.04 2026 Year-end tax.xlsx`
- One space between number and name. Numbers always have two digits (`11.01`, `11.10`).

## Keeping it tidy

- Don't fill every box at the start; begin with 3–5 areas and a few categories.
- If a category looks like it'll exceed 10, it's a sign to split the area.
- Never reuse numbers. Move unused IDs to an archive category (e.g. `39 Archive`).

## When another style fits better

- Managing numbers feels like a chore and you just want to split by "is it finished?" → **PARA**
- Photos and videos where date order matters → **Photo & video archive**
''',
'number-prefix': r'''# How to use Numbers and dates

> The easiest way to organize. Numbers in front of folders keep their order fixed, and file names that start with the date make name order the same as date order.

| Folder | What goes in |
|---|---|
| **00_Inbox** | Put things here first: received files, things you haven't decided where to put (it's at the top, so you always see it) |
| **01_In progress** | What you're working on now |
| **02_Materials** | Reference material you look at often |
| **03_Done** | Finished but looked at now and then |
| **99_Archive** | Old and rarely looked at (99, so always at the bottom) |

## Using the inbox

1. Put new files in **00_Inbox** without thinking about it.
2. Once a week, empty 00_Inbox by sorting it into 01–03.
3. Once it's empty, you're done! The key is not letting it pile up.

## File names

Name files **Date_Content**, like `2026-11-19_Report.docx`, and they line up in date order just by sorting by name.

## When another style fits better

- You want to separate ongoing work from ongoing responsibilities → **PARA**
- So many folders that you want to jump straight to them by number → **Johnny.Decimal**
- Material where the date is everything, like photos and scans → **Archive by date**
''',
'date-archive': r'''# How to use Archive by date

> No deciding where things go. Just drop each file into the year-month folder of the date it came into being.

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **Year (2026)** | That year's year-month folders | No files directly |
| **Year-month (2026-11)** | Files created or received that month | Working files you keep editing for a long time |

It suits records you rarely look at again once they've passed (receipts, bills, screenshots, received files) better than material you look up by topic.

## Example tree

```
Archive/
└─ 2026/
   ├─ 2026-10/
   └─ 2026-11/
      ├─ 2026-11-03_Meeting_notes.md
      └─ 2026-11-18_Electricity_bill.pdf
```

## Naming rules

Name things Date_Content. Sorting by name then sorts by time.

| What | Rule | Example |
|---|---|---|
| File | YYYY-MM-DD_Content | `2026-11-18_Electricity_bill.pdf` |
| Folder | YYYY-MM | `2026-11` |

## Keeping it tidy

- When the month changes, create a new year-month folder. Using this template again on the same archive creates only the missing folders.
- Always use the date the thing "came into being". Mixing received dates and written dates gets confusing.
- You can also move files that have already piled up into this structure with the "By date" style of folder tidying.

## When another style fits better

- You need to find things by project or topic → **PARA** or **Johnny.Decimal**
- Photos and videos → **Photo & video archive** (Date_Event plus a separate RAW folder)
''',
'client-project': r'''# How to use Client project work

> Projects sit under each client folder in start-date order, and inside them, numbered folders follow the order of the work (contract → materials → work → deliverables).

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **Client name/** | That client's project folders | Material that mixes several clients |
| **Date_Project/** | Everything for one project. The date is the start date | — |
| **01_Contract** | Contracts, quotes, purchase orders, NDAs, invoices | Drafts in progress |
| **02_Materials** | Original material from the client (never edited) | Files you've edited |
| **03_Work** | Drafts, working files, meeting notes | Final versions you sent |
| **04_Deliverables** | Only the final versions sent to the client | Drafts and interim versions |
| **99_Archive** | What to keep after the end, things no longer used | — |

## Example tree

```
ACME/
└─ 2026-11-18_Website redesign/
   ├─ 01_Contract/
   │  └─ 2026-11-18_ACME_Contract_Signed.pdf
   ├─ 02_Materials/
   ├─ 03_Work/
   ├─ 04_Deliverables/
   │  └─ 2026-12-20_ACME_DesignDraft_v03.pdf
   └─ 99_Archive/
```

## Naming rules

- Pattern: `Date_Client_DocType_vVersion.ext`
- E.g. `2026-11-18_ACME_Proposal_v03.pptx`, `2026-12-01_ACME_Contract_Signed.pdf`
- Instead of adding `_final` to names, use the **date**. The most recent date is the latest version.
- Versions start at `_v01`, with two digits.

## Keeping it tidy

- Keep final versions **only in 04_Deliverables**. Don't keep copies of the same file elsewhere.
- Don't edit originals in 02_Materials; copy them to 03_Work and edit there.
- When a project ends, leave it in the client folder, or move just what needs tidying to 99_Archive.
- Spell each client name one way only (don't mix "ACME" and "Acme Inc.").

## When another style fits better

- Personal and work matters mixed, with no client split → **PARA**
- A project that builds software → **IT system development documents**
''',
'document-workflow': r'''# How to use Document stages

> Folders follow the stages a single document goes through. You can tell "how far along is it?" just by looking at the folders.

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **01_Draft** | The file you're writing and its versions | Files to send to others |
| **02_Review** | Files under review, feedback you received | Drafts still being written |
| **03_Final** | One confirmed final version | Several versions |
| **04_Distributed** | Files you actually sent (PDF etc.) and the date sent | Files to edit |

## Example tree

```
Business plan/
├─ 01_Draft/
│  ├─ BusinessPlan_v0.1_Draft.docx
│  └─ BusinessPlan_v0.2_Draft.docx
├─ 02_Review/
├─ 03_Final/
│  └─ BusinessPlan_v1.0_Final_2026-11-18.docx
├─ 04_Distributed/
│  └─ 2026-11-18_BusinessPlan_Investor.pdf
└─ README.md
```

## Naming rules

| What | Rule | Example |
|---|---|---|
| Working file | DocName_vVersion_Status | `BusinessPlan_v0.2_Draft.docx` |
| Final version | DocName_vVersion_Final_Date | `BusinessPlan_v1.0_Final_2026-11-18.docx` |
| Distributed copy | Date_DocName_Recipient | `2026-11-18_BusinessPlan_Investor.pdf` |

## Keeping it tidy

- **Copy** files when moving to the next stage. If you delete the earlier stage, you can't go back.
- Raise the version number instead of writing "final_really_final".
- Keep exactly one file in 03_Final.

## When another style fits better

- Many projects split by client → **Client project work**
- Writing papers or reports along with material and data → **Research & study project**
''',
'household-life': r'''# How to use Household papers

> Papers you look for a few times a year, split into six boxes. The goal is to find anything within three clicks when you're in a hurry.

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **Finances** | Tax returns, bank and card statements, year-end tax | Every everyday receipt |
| **Health** | Visit and prescription records, checkup results | — |
| **Home** | Contracts and property records, utilities and fees, appliance manuals | — |
| **Vehicle** | Registration, maintenance records, proof of insurance | — |
| **Passport & ID** | Copies of passports, ID cards and certificates | The physical originals |
| **Insurance** | Policies, terms, claim records | — |

## Example tree

```
Household papers/
├─ Finances/
│  ├─ Taxes/
│  └─ Bank & cards/
├─ Health/
│  ├─ Visits & prescriptions/
│  └─ Checkups/
├─ Home/
│  ├─ Contracts & deeds/
│  ├─ Utilities & fees/
│  └─ Repairs & manuals/
├─ Vehicle/
├─ Passport & ID/
└─ Insurance/
```

## Naming rules

Date_Organization_Content. Use the date written on the document.

| What | Rule | Example |
|---|---|---|
| Document | Date_Organization_Content | `2026-05-31_TaxOffice_IncomeTaxReturn.pdf` |

## Keeping it tidy

- Keep sensitive papers such as Passport & ID and Insurance in an encrypted folder or a password-protected backup. Take extra care when uploading to the cloud.
- For papers with an expiry date (passport, insurance), write the expiry date in the file name or your calendar.
- Tidy away papers you no longer need after five years only after checking them yourself. Foldy never deletes anything.

## When another style fits better

- More work or study material than papers → **PARA**
- You just want to pile things up by date → **Archive by date**
''',
'photo-archive': r'''# How to use Photo & video archive

> With year → Date_Event, sorting by name is sorting by time. Originals live in one place only and are never edited.

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **Year/** | That year's event folders | Photos from mixed years |
| **Date_Event/** | One event. The date is the first day | — |
| **RAW** | Originals exactly as they came from the camera or phone | Retouched files |
| **Edited** | Retouched, cropped or composited files | Originals |
| **Exports** | Files resized or converted for sharing or printing | Files in progress |

## Example tree

```
Photos/
└─ 2026/
   ├─ 2026-08-02_Summer holiday/
   └─ 2026-11-18_JejuTrip/
      ├─ RAW/
      │  └─ 2026-11-18_143205_JejuTrip_001.jpg
      ├─ Edited/
      │  └─ 2026-11-18_JejuTrip_Edited_001.jpg
      └─ Exports/
```

## Naming rules

- Pattern: `Date_Time_Event_Number.ext` (by shooting time)
- E.g. `2026-11-18_143205_JejuTrip_001.jpg`, `2026-11-18_JejuTrip_Edited_001.jpg`
- Names given by the camera (IMG_1234) can be changed all at once with "Name by shooting time" in Foldy's batch rename.

## Keeping it tidy

- **Never edit RAW.** Always retouch a copy, in Edited.
- With just RAW backed up you can recreate everything else, so back up RAW first.
- Keep event names short. Long full paths cause problems when moving to other devices.
- On the day you import, pick out blurry or duplicate shots right away to save effort later (delete only after checking yourself).

## When another style fits better

- Photos are part of documents (site photos, evidence) → 02_Materials in **Client project work**
- More documents than photos → **PARA**
''',
'design-assets': r'''# How to use Design & creative assets

> Four boxes that keep apart what mustn't be touched (originals), what you're making (work), the results (exports) and inspiration (reference).

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **Originals** | Received images, photos, assets, fonts | Edited files |
| **Work** | Working files (psd, ai, fig, project files) and their versions | Finished results |
| **Exports** | Results exported for delivery or publishing (png, jpg, pdf, mp4) | Files in progress |
| **Reference** | References, mood boards, guidelines | Your own results |

## Example tree

```
Brand logo/
├─ Originals/
├─ Work/
│  ├─ Logo_Main_v2.ai
│  └─ Logo_Main_v3.ai
├─ Exports/
│  ├─ Logo_Web_512.png
│  └─ Logo_Print.pdf
└─ Reference/
```

## Naming rules

| What | Rule | Example |
|---|---|---|
| Working file | Job_Content_vVersion | `Logo_Main_v3.ai` |
| Exported file | Job_Use_Size | `Logo_Web_512.png` |

## Keeping it tidy

- Never edit originals. If you need to change one, copy it to Work and edit there.
- Don't overwrite working files; save with a higher v number so it's easy to go back.
- For large jobs, back up Originals and Work first.

## When another style fits better

- You just pile up photos and videos by date → **Photo & video archive**
- Work you deliver to clients → **Client project work**
''',
'research-project': r'''# How to use Research & study project

> Boxes follow the flow of reading (literature) → collecting (data) → analyzing → writing (manuscript) → presenting. Good for papers, graduation projects and study notes.

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **Literature** | Paper PDFs, reference lists (.bib), reading notes | Your own manuscript |
| **Data/Originals** | Data exactly as received or collected | Modified data |
| **Data/Cleaned** | Cleaned and processed data | Originals |
| **Analysis** | Analysis code and notebooks, result tables and figures | Original data |
| **Manuscript** | Paper and report manuscripts and their versions | Presentation slides |
| **Presentations** | Slides, posters | Manuscripts |

## Example tree

```
Sensor research/
├─ Literature/
├─ Data/
│  ├─ Originals/
│  └─ Cleaned/
├─ Analysis/
├─ Manuscript/
├─ Presentations/
└─ README.md
```

## Naming rules

| What | Rule | Example |
|---|---|---|
| Paper | Author_Year_Title | `Lee_2023_Sensor_Fusion.pdf` |
| Data | Content_Date | `Survey_2026-11-18.csv` |
| Manuscript, analysis | Name_vVersion | `Manuscript_v0.3.docx` |

## Keeping it tidy

- Never modify original data. Process it in the Cleaned folder, and keep how you processed it as code in Analysis.
- Write a one-line summary of each paper you read in README or your reading notes; it makes citing easier later.

## When another style fits better

- You only manage the draft, review and final of one document → **Document stages**
- The focus is building a system rather than research → **IT system development documents**
''',
'pm-project': r'''# How to use Project management (PMBOK 5 phases)

> A way to organize project documents in any industry. Folders follow the five process groups of the PMBOK Guide from the Project Management Institute (PMI): initiating, planning, executing, monitoring and controlling, and closing.

## What goes in each folder

| Folder | What goes in |
|---|---|
| **01_Initiating** | Project charter, stakeholder register, approval to start |
| **02_Planning** | Scope, schedule (WBS), budget, quality, risk and communication plans |
| **03_Executing** | Deliverables, meeting notes, working material |
| **04_Monitoring and controlling** | Weekly and monthly progress reports, change requests, issue and risk logs |
| **05_Closing** | Final report, acceptance sign-off, lessons learned (retrospective), contract closure |
| **99_Archive** | Old versions, things no longer used |

## Keeping it tidy

- Monitoring and controlling runs alongside executing. Put reports and change requests in 04 as they come.
- Leaving lessons learned in 05_Closing at the end makes the next project easier.

## When another style fits better

- A project that builds software → **IT system development documents**
- Construction and design, where several teams exchange drawings and models → **Construction & design information**
- Splitting just contracts and deliverables by client is enough → **Client project work**
''',
'it-project': r'''# How to use IT system development documents (ISO/IEC/IEEE 12207)

> **Documents** are split in the order of the technical processes of ISO/IEC/IEEE 12207, the international standard for the software life cycle (requirements → analysis → design → implementation → testing → transition → operation and maintenance). Source code stays in a Git repository; this folder only notes where the repository is.

## What goes in each folder

| Folder | What goes in | Process in the standard |
|---|---|---|
| **01_Requirements** | Incoming requests, stakeholder requirements, requirements specification | Stakeholder requirements, system/software requirements definition |
| **02_Analysis** | Current state and business analysis, system analysis, feasibility study | Business or mission analysis, system analysis |
| **03_Design** | Architecture, detailed design, screen and data design | Architecture definition, design definition |
| **04_Implementation** | Implementation notes, build and deployment setup, repository location | Implementation, integration |
| **05_Testing** | Test plans, scenarios and results, defect list | Verification, validation |
| **06_Transition** | Cutover and deployment plans, data migration, user training | Transition |
| **07_Operation and maintenance** | Operations manual, incident log, change and improvement requests | Operation, maintenance |
| **99_Archive** | Old versions, things no longer used | — |

## Keeping it tidy

- When requirements change, put the new version in 01 (date and v number) and move the old one to 99_Archive.
- Noting which requirements each test result checks makes tracing easy.

## When another style fits better

- Schedule and reporting focused, for any industry → **Project management (PMBOK 5 phases)**
- Outsourced work per client company → **Client project work**
''',
'cde-project': r'''# How to use Construction & design information (ISO 19650 CDE)

> Drawings, models and documents are split by the four states of the Common Data Environment (CDE) in ISO 19650, the international standard for construction information management (work in progress → shared → published → archived). The folder tells you at a glance what state a file is in.

## What goes in each folder

| Folder | What goes in |
|---|---|
| **01_Work in progress** (WIP) | What your team is still editing. Not seen outside the team |
| **02_Shared** (Shared) | What's been released to other disciplines and teams for coordination and review |
| **03_Published** (Published) | Approved final versions the site or client may use |
| **04_Archived** (Archived) | Superseded by a new revision or finished. Kept as a record |

## Naming rules

- Pattern: `Project_Discipline_DocType_Number_Revision.ext` (e.g. `NewServiceCenter_Arch_FloorPlan_A101_P02.pdf`)
- Follow your company's or client's revision codes (e.g. P01 for review, C01 for construction).

## Keeping it tidy

- Moving between states goes through the agreed review and approval. Nothing jumps from 01 straight to 03.
- Never edit published versions. To change something, make a new revision in 01_Work in progress.

## When another style fits better

- An ordinary work project without drawings → **Project management (PMBOK 5 phases)**
''',
'ace': r'''# How to use ACE

> A three-box system by Nick Milo (Linking Your Thinking). You split things by what you want to do with them: understand them (Atlas), follow them by date (Calendar) or act on them (Efforts).

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **Atlas** | What you've learned and collected | Records where the date matters |
| **Atlas/Cards** | Notes that sum up ideas and concepts in your own words | Other people's original text |
| **Atlas/Sources** | Books, articles, videos and your summaries of them | Your to-dos |
| **Calendar** | Dated records: meeting notes, journals, notes from the day | Knowledge that doesn't depend on a date |
| **Efforts** | What you're working on, one folder per effort | Things you're done with and won't look at again |

## Example tree

```
Atlas/
├─ Cards/
│  └─ Building good habits.md
└─ Sources/
   └─ Atomic Habits summary.md
Calendar/
└─ 2026-11-24_Weekly meeting.md
Efforts/
└─ Start a blog/
```

## Naming rules

| What | Rule | Example |
|---|---|---|
| Calendar records | date_content | `2026-11-24_Weekly meeting.md` |
| Effort folders | Name of the work | `Start a blog` |

## Keeping it tidy

- Keep the box names in English. They match other people's explanations and examples, so they're easy to follow.
- Start with just Cards and Sources inside Atlas, and add boxes only when you need them.
- When an effort is finished, move its whole folder to Atlas or to an archive folder.

## When another style fits better

- You have more work documents than notes → **PARA**
- You want to manage the flow of to-dos → **GTD (Getting Things Done)**

Source: Nick Milo, "The ACE Folder Framework", https://blog.linkingyourthinking.com/notes/ace-folder-framework
''',
'bids': r'''# How to use BIDS

> BIDS (Brain Imaging Data Structure) is the international standard for organizing brain imaging research data. Folders go participant → session → data type, and file names follow set rules. Laid out this way, analysis tools such as fMRIPrep and public repositories (OpenNeuro) can read the data right away.

## What goes in each folder

| Folder or file | What goes in |
|---|---|
| **dataset_description.json** | Dataset name and BIDS version (required) |
| **participants.tsv** | List of participants (one participant_id per line) |
| **README.md** | Description of the dataset |
| **sub-01** | One participant. Each participant gets a sub-<label> folder |
| **sub-01/ses-01** | One recording session. Can be left out if there's only one |
| **anat, func …** | Data type. Only the set names: anat (anatomical MRI), func (functional MRI), dwi (diffusion), fmap (field maps), eeg, meg, pet and so on |
| **sourcedata** | Originals before conversion (DICOM etc.) |
| **derivatives** | Processing and analysis results |
| **code** | Conversion and analysis scripts |

## Example tree

```
MyStudy/
├─ dataset_description.json
├─ participants.tsv
├─ README.md
├─ sub-01/
│  └─ ses-01/
│     ├─ anat/
│     │  └─ sub-01_ses-01_T1w.nii.gz
│     └─ func/
│        └─ sub-01_ses-01_task-rest_bold.nii.gz
├─ sourcedata/
├─ derivatives/
└─ code/
```

## Naming rules

| What | Rule | Example |
|---|---|---|
| Data files | sub-<participant>_ses-<session>_<type> | `sub-01_ses-01_T1w.nii.gz` |
| Files with a task | sub-<participant>_ses-<session>_task-<task>_<type> | `sub-01_ses-01_task-rest_bold.nii.gz` |

Folder and file names stay in English exactly as in the standard. Tools can't read other names.

## Keeping it tidy

- For each new participant, copy the sub-01 folder, rename it sub-02 and add a line to participants.tsv.
- A converter such as dcm2bids or HeuDiConv makes fewer mistakes than renaming by hand.
- When you're done, check everything with the BIDS Validator (https://bids-standard.github.io/bids-validator/).

## When another style fits better

- Statistical data rather than brain imaging → **TIER Protocol 4.0 (reproducible research)**
- Research based on literature and manuscripts → **Research & study project**

Source: BIDS Specification, https://bids-specification.readthedocs.io/ , https://bids.neuroimaging.io/
''',
'cookiecutter-data-science': r'''# How to use Cookiecutter Data Science

> The data science project layout put together by DrivenData. Data goes in stages (raw → interim → processed), and notebooks, models and reports each get their own box. It is the most widely used layout in data science.

## What goes in each folder

| Folder | What goes in |
|---|---|
| **data/raw** | The original data you received. Don't edit it |
| **data/interim** | Data transformed partway |
| **data/processed** | Final data sets for modeling |
| **data/external** | Data from third-party sources |
| **docs** | Project documentation |
| **models** | Trained models and predictions |
| **notebooks** | Jupyter notebooks |
| **references** | Reference material such as data dictionaries and manuals |
| **reports** | Analysis reports (HTML, PDF) |
| **reports/figures** | Figures used in the reports |

Foldy creates only the folders above and a README.md. To also create the code folder and configuration files (pyproject.toml and so on), use the official `ccds` tool. Code is managed with Git.

## Example tree

```
churn-model/
├─ README.md
├─ data/
│  ├─ raw/
│  ├─ interim/
│  ├─ processed/
│  └─ external/
├─ models/
├─ notebooks/
│  └─ 1.0-jqp-initial-data-exploration.ipynb
├─ references/
└─ reports/
   └─ figures/
```

## Naming rules

| What | Rule | Example |
|---|---|---|
| Notebooks | number-initials-description | `1.0-jqp-initial-data-exploration.ipynb` |

Folder names stay in English exactly as in the layout, because code uses these paths directly.

## Keeping it tidy

- Don't edit data/raw. Do every transformation in code so it can be rebuilt.
- data and models are large, so keep them out of Git.
- Notebooks are for exploring. Move code you use often out of notebooks into the code folder.

## When another style fits better

- A replication package for a statistics paper → **TIER Protocol 4.0 (reproducible research)**
- Brain imaging data → **BIDS (brain imaging data standard)**

Source: DrivenData, "Cookiecutter Data Science", https://cookiecutter-data-science.drivendata.org/
''',
'gtd': r'''# How to use GTD

> The method from David Allen's book *Getting Things Done* (2001, revised 2015). Don't keep things in your head: collect everything in one place first, then sort each item by asking "is there something to do?"

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **0_In** | New files, downloads, scanned paper. Everything lands here first | Things to keep for long (empty it often) |
| **1_Next Actions** | Material for things you can do right away. E.g. a form to fill in | Work that needs several steps |
| **2_Projects** | Anything that takes more than one step, one folder each. E.g. Finish the move | Finished work (delete it or move it to reference) |
| **3_Waiting For** | Material for things you handed off or are waiting to hear back on. E.g. a quote request you sent | Things you have to do yourself |
| **4_Someday-Maybe** | Not now, but maybe later. E.g. things to learn, trip ideas | Things for this week |
| **5_Reference** | No action needed, but worth keeping. One folder per topic, in alphabetical order | Material with actions left |

Things with a fixed date go on your calendar app, not in a folder.

## Example tree

```
0_In/
1_Next Actions/
2_Projects/
├─ Renew passport/
└─ Finish the move/
3_Waiting For/
4_Someday-Maybe/
5_Reference/
├─ Car/
└─ Insurance/
```

## Naming rules

| What | Rule | Example |
|---|---|---|
| Project folders | The outcome you want | `Renew passport` |
| Files | date_content | `2026-11-24_Insurance renewal notice.pdf` |

## Keeping it tidy

- Empty 0_In often. Open items one by one: if it takes under two minutes, do it now; otherwise move it to the right folder or delete it.
- Once a week, do a "weekly review" of every folder. Clean up finished projects and pull out anything from 4_Someday-Maybe you want to start.
- Topic folders in 5_Reference are easiest to find in alphabetical order.

## When another style fits better

- Keeping material matters more than tracking actions → **PARA**
- You'd rather give everything a fixed number → **Johnny.Decimal**

Source: David Allen, *Getting Things Done* (Penguin, 2015), https://gettingthingsdone.com/
''',
'records-classification': r'''# How to use Business classification (ISO 15489)

> The "business classification scheme" recommended by ISO 15489, the international standard for records management. You split by **what the organization does**, not by people or departments: big job (function) → the work inside it (activity) → one single case (transaction). Folders stay the same when departments change, so it suits company or agency shared drives.

## What goes in each folder

| Level | Meaning | Example |
|---|---|---|
| **Function** (folders 01–09) | A big responsibility of the organization | 02_Financial management, 03_Personnel |
| **Activity** (folders inside a function) | The work that makes up that function | 02_Financial management/Budget and closing |
| **Transaction** (folders inside an activity) | One single piece of work, the smallest unit | 02_Financial management/Budget and closing/2026_Annual budget |

| Function folder | What goes in |
|---|---|
| **01_Strategic management** | Business plans, goals, board and committee meetings |
| **02_Financial management** | Budget, accounting, tax, audit |
| **03_Personnel** | Recruitment, attendance, payroll, training |
| **04_Procurement** | Quotes, contracts, orders, suppliers |
| **05_Property and equipment** | Offices, equipment, vehicles, supplies |
| **06_Information and IT** | Systems, accounts, security, records management |
| **07_Legal** | Legal review, lawsuits, regulations, permits |
| **08_External relations** | Publicity, customers, press, events |
| **09_Core business** | What your organization is actually for (sales, production, research …) |

01–08 exist in almost every organization (a simplified version of the National Archives of Australia's list of common functions). Delete the ones your organization doesn't do.

## Example tree

```
Our company/
├─ 02_Financial management/
│  ├─ Budget and closing/
│  │  └─ 2026_Annual budget/
│  └─ Tax/
├─ 04_Procurement/
│  └─ 2026_Office move/
└─ 09_Core business/
   └─ Sales/
```

## Naming rules

| What | Rule | Example |
|---|---|---|
| Transaction folders | year_name | `2026_Office move` |
| Files | date_content | `2026-11-24_Lease agreement.pdf` |

## Keeping it tidy

- Don't use people's or departments' names in folder names. Use "04_Procurement", not "Kim's folder".
- Don't go deeper than function → activity → transaction. If you want more detail, write a more specific name.
- Records you must keep for a long time (contracts, accounts) get a retention period; clear them out once it has passed.

## When another style fits better

- Documents only you use → **PARA**
- Work split by project → **Project management (PMBOK 5 phases)**

Source: ISO 15489-1:2016 (Records management); National Archives of Australia, "Classifying information", https://www.naa.gov.au/information-management/describe-information/classifying-information
''',
'tier-protocol': r'''# How to use TIER Protocol 4.0

> The research folder specification from Project TIER (Teaching Integrity in Empirical Research). The original data stays untouched and every change is made by scripts, so **anyone who runs the scripts gets the same results**. It suits statistical and empirical research and replication packages for journals.

## What goes in each folder

| Folder | What goes in |
|---|---|
| **Data/InputData** | The original data you received. Never edit it |
| **Data/InputData/Metadata** | Data sources guide (where and when you got it) and codebooks |
| **Data/IntermediateData** | Data made partway through processing |
| **Data/AnalysisData** | Final analysis data and the data appendix |
| **Scripts/ProcessingScripts** | Scripts that turn the originals into analysis data |
| **Scripts/DataAppendixScripts** | Scripts that build the data appendix (variable summaries) |
| **Scripts/AnalysisScripts** | Scripts that make the tables, figures and results |
| **Output/DataAppendixOutput** | Data appendix output |
| **Output/Results** | Study results such as tables and figures |

At the top go the **Readme** (how to read and run everything) and the **report** (your paper). The **master script** that runs every script in order goes in Scripts.

## Example tree

```
WageStudy/
├─ Readme.txt
├─ Report.pdf
├─ Data/
│  ├─ InputData/
│  │  ├─ survey2025.csv
│  │  └─ Metadata/
│  ├─ IntermediateData/
│  └─ AnalysisData/
├─ Scripts/
│  ├─ MasterScript.R
│  ├─ ProcessingScripts/
│  ├─ DataAppendixScripts/
│  └─ AnalysisScripts/
└─ Output/
   ├─ DataAppendixOutput/
   └─ Results/
```

## Naming rules

| What | Rule | Example |
|---|---|---|
| Folders and files | No spaces; capitalize each word | `ProcessingSurveyData.R` |

Folder names stay in English exactly as the specification has them, so reviewers and co-authors recognize them at once.

## Keeping it tidy

- Never open and edit the files in InputData. Any change is made by a script.
- You should be able to delete Output at any time and rebuild it with the master script.
- When you publish, zip the whole folder as your replication package.

## When another style fits better

- Research based on reading and writing manuscripts → **Research & study project**
- You build machine learning models → **Cookiecutter Data Science**

Source: Project TIER, "TIER Protocol 4.0", https://www.projecttier.org/tier-protocol/protocol-4-0/root/
''',
'youtube-video': r'''# How to use YouTube video making

> One folder per video, split into six boxes in the order you work. This is not an official standard. It's a layout Foldy suggests, based on methods several YouTubers have shared and on guidance from editing software makers.

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **_Shared** | Logo, intro and outro, music and fonts used in many videos | Things used in just one video |
| **01_Plan** | Script, shot list, research and sources, sponsorship terms | Footage |
| **02_Footage** | Originals from the camera, phone or screen recorder | Edited and exported videos |
| **03_Sound** | Separately recorded voice, music, sound effects, music licenses | — |
| **04_Graphics** | Photos, caption bars, thumbnail working files | The final thumbnail |
| **05_Edit** | Project files from Premiere, DaVinci and other editors | Original footage |
| **06_Upload** | Finished video, Shorts, final thumbnail, caption files | Files in progress |

## Example tree

```
YouTube/
├─ _Shared/
└─ 2026/
   ├─ 2026-12-20_Product_Cordless vacuum/
   └─ 2026-12-24_Book_Book title/
      ├─ 01_Plan/
      ├─ 02_Footage/
      ├─ 03_Sound/
      ├─ 04_Graphics/
      ├─ 05_Edit/
      └─ 06_Upload/
```

## Naming rules

- Pattern: `Date_Topic_Title`. Folders line up by date, and the name alone tells you what kind of video it is.
- If your channel covers just one topic, leave the topic empty and you get `Date_Title`.
- Always use the same word for a topic. If you mix "Book" and "Books", your searches split in two. Search for `_Book_` to see only your book videos.

## What to keep for each topic

| Topic | 01_Plan | Other boxes |
|---|---|---|
| Product | Product details, sponsorship terms | Your own product shots in 02_Footage |
| Movie | Viewing notes, permission for clips and posters | Poster in 04_Graphics |
| Book | Quotes and page numbers | Cover photo in 04_Graphics |
| News | Article links, date checked, sources for figures | Charts in 04_Graphics |

## Keeping it tidy

- **Once you start editing, don't move or rename the originals.** The editing file remembers where they were, so if they move, clips go missing in your editor.
- Foldy's folder tidying doesn't move files inside a video folder, because each one holds a hidden mark file (`.foldy-project`).
- Pick the same template for your next video. Made inside the YouTube folder, it's added there and `_Shared` stays as it is.
- After uploading, copy the whole video folder to an external drive. Don't delete the originals until you've checked the copy.
- Short on space? Look at unused originals in 02_Footage first. Keep 05_Edit and 06_Upload.

## When another style fits better

- You just collect photos and videos without editing → **Photo & video archive**
- Your work is mostly logos or posters, not video → **Design & creative assets**
''',

'public-service': r'''# How to use Government work files (Korea)

> One folder per duty, split by year inside. When someone takes over, you hand on just one folder. Sorting by duty and period, the numbers and the file names are based on folder tips published in 2022 by Korea's Ministry of Personnel Management. The plan, progress and results folders and folders 98 and 99 are Foldy's suggestion, not a government standard. This layout follows Korean public offices. In other countries, check your office's own rules first.

## What goes in each folder

| Folder | What goes in | What doesn't |
|---|---|---|
| **01_Duty name** | Everything for one duty. Use your office's official task name | Files for other duties |
| **00_Handover** | History and status, procedures, list of kept records, reference material | Things used for one year only |
| **Year/01_Plan** | Plans, policies, budget | Reports on finished work |
| **Year/02_Progress** | Meetings, contracts, attachments to official letters, interim reports | — |
| **Year/03_Results** | Final reports, settlement, statistics | Drafts |
| **98_Data requests** | Files submitted for parliament, audits and information requests | The duty's originals |
| **99_Common** | Forms, guidelines, rules you look up often | Things used for one duty only |

## Example tree

```
Work files/
├─ 01_Youth support/
│  ├─ 00_Handover/
│  ├─ 2026/
│  │  ├─ 01_Plan/
│  │  ├─ 02_Progress/
│  │  └─ 03_Results/
│  └─ 2027/
├─ 02_Service improvement/
├─ 98_Data requests/
│  └─ 2026/
└─ 99_Common/
```

## Naming

Name files `Date_Duty_Title_Stage`. The ending tells you the stage, so you don't need "final" and "really final".

| Stage | Ending | Example |
|---|---|---|
| Drafting | V1, V2 | `2026-03-02_Youth support_Action plan_V1.docx` |
| Revised after sending for approval | F1, F2 | `2026-03-05_Youth support_Action plan_F1.docx` |
| Approved | FF | `2026-03-06_Youth support_Action plan_FF.docx` |

## Keeping it up

- **Next duty**: pick the same template inside the Work files folder and change the number to 02, 03 and so on.
- **New year**: create it again with the same number and duty name, and only the new year is added. Your files stay as they are.
- **Handing over**: fill in 00_Handover first, then pass on the whole duty folder.
- **End of the year**: leave the finished year as it is, and move only the documents you are still writing to the new year.
- **Duty names**: avoid "general", "misc" and people's names. The name should still make sense after someone else takes over.
- **Depth**: if you add folders under planning, progress or results, stop at one or two levels.

## Always remember

- Don't put classified or restricted documents here. Handle them only the way your office requires.
- This is a place for working files. Register official records in your office's records system.
- Check your office's security rules before moving files to another drive or an external disk.

## When another style fits better

- A folder shared by a whole department or office → **Business classification (ISO 15489)**
- Completely different duties every year → **Archive by date**

Source: Ministry of Personnel Management (Korea), folder organizing tips (2022-10-06, in Korean), https://www.korea.kr/news/policyNewsView.do?newsId=148906484 · End of the year and depth: Cabinet Office (Japan), shared folder manual (2025-02-14, in Japanese), https://www8.cao.go.jp/chosei/koubun/hourei/tsuchi2-3.pdf · Duty names: Greater London Authority, records management guidance, https://www.london.gov.uk/media/99168/download
''',
}
