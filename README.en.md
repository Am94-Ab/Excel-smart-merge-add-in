# Smart Merge for Excel

An Excel add-in for Windows. It joins two tables, or finds duplicates in one, even when names are written differently. It was built for Arabic names first, and the interface is in Arabic and English.

**[Download the installer](https://github.com/Am94-Ab/Excel-smart-merge-add-in/raw/main/download/SmartMerge-Setup.zip)** · **[العربية](README.md)**

![The Smart Merge window in Excel on Windows](docs/images/main-window.png)

**Contents:** [The idea](#the-idea) · [Install](#install) · [Quick start](#quick-start) · [How to use it](#how-to-use-it) · [Find duplicates](#find-duplicates) · [Settings](#settings) · [Troubleshooting](#troubleshooting) · [Accuracy and limits](#accuracy-and-limits) · [For developers](#for-developers)

## The idea

You have a grade sheet and a student register, and the name is the only link between them. One says «فاطمه» and the other «فاطمة», so `VLOOKUP` and a normal Power Query merge both miss it. This add-in knows the two are the same name, and shows you the doubtful cases before it merges them.

| First table | Second table | What the add-in does |
|---|---|---|
| فاطمه جاسم خليل العبيدي | فاطمة جاسم خليل العبيدي | Merges them: same name |
| عبدالله حسن محمود الطائي | عبد الله حسن محمود الطائي | Merges them: same name |
| علي خظير عباس الدليمي | علي خضير عباس الدليمي | Merges them (99%, spelling) |
| محمد علي حسن السعدي | Mohammed Ali Hassan Al-Saadi | Merges them (95%, same name in the other script) |
| احمد محمد علي | أحمد محمد علي الجبوري | Merges them after you have seen them (88%, family name missing) |
| **حسين** كاظم جواد الربيعي | **حسن** كاظم جواد الربيعي | Asks you first (76%, Hussein is not Hassan) |
| محمد علي حسن | محمد حسن علي | Leaves them apart: the order differs |

### Features
- **Arabic names:** hamza, ta marbuta, compound names, «بن», titles, diacritics, and Arabic against English spelling.
- **Several fields:** up to five, all together or any one of them.
- **Six ways to compare:** name, text, code, phone, date and amount.
- **Any source:** open workbooks, Excel and CSV files, a selected range, or a pasted table.
- **Clear review:** every suggestion shows a score, a reason and alternatives. None is dropped without asking you.
- **Duplicate finder** for a single table.
- **One-click refresh** when the data changes. Your decisions are remembered.

### Compared with Power Query Merge

| | Power Query | Smart Merge |
|---|---|---|
| Choosing tables | Queries you set up first | Any table, sheet or file directly |
| Arabic letter variants | No option to unify them | Unified automatically |
| Approximate matching | Text only | Text and names, plus a tolerance for dates and amounts |
| Reviewing matches | No accept or reject | Accept, reject, alternatives, search |
| Before you run it | Shows how many rows match | Shows the size of the result and warns about repeated keys |

Sources and limits of this comparison are in the [research notes](docs/research.md) (Arabic).

The Merge window in Power Query. Its lists are empty because it cannot see sheet tables until they become queries:

<img src="docs/images/power-query-merge.png" width="440" alt="The Power Query Merge window with no queries">

## Requirements
- Windows 10 or 11.
- Desktop Excel 2010 or later, 32-bit or 64-bit.
- .NET Framework 4.5 or later, which Windows 10 and 11 already include.

It does not run in Excel for the web, on phones, or on Mac.

## Install

1. Download [`SmartMerge-Setup.zip`](https://github.com/Am94-Ab/Excel-smart-merge-add-in/raw/main/download/SmartMerge-Setup.zip) and extract it.
2. Save your work and close Excel.
3. Run `SmartMerge-Setup.exe` and follow the steps. No administrator rights are needed.
4. If SmartScreen shows a warning, choose **More info**, then **Run anyway**. It appears because the file is not digitally signed.
5. Open Excel → **Data** tab → end of the ribbon. You will find two buttons: **Smart Merge** and **Refresh result**.

**Update:** run the new installer over the old one. Your decisions and dictionary stay.

**Uninstall:** Windows Settings → Apps → **Smart Merge** → Uninstall.

<details>
<summary><b>Install from source, without the installer</b></summary>

1. Download the project (**Code** → **Download ZIP**) and extract it.
2. Run `build.cmd`. It uses the C# compiler that ships with Windows, so there is nothing to install.
3. Close Excel and run `install.cmd`. To remove it, run `uninstall.cmd`.

</details>

## Quick start

Try it on made-up names first: Start menu → Smart Merge → the demo file, or [`demo.xlsx`](demo.xlsx).

1. Open the file and press **Data → Smart Merge**.
2. Choose **الدرجات** (grades) as the first table and **سجل الطلبة** (student register) as the second. The add-in suggests the columns to compare: «الاسم» and «اسم الطالب».
3. Press **Next: match**. You will see 15 names that are the same, 5 close ones that will merge, and 1 that needs your decision (Hussein / Hassan).
4. Press **Next: result**. It asks about the undecided name. Choose to leave it, because these are two different people.
5. Choose the columns, then press **Merge**. A new sheet appears with 23 rows, and your original data stays as it was.

The result has 23 rows instead of 22 because one name repeats in the register. The add-in warns you about that before it runs.

## How to use it

### 1. Choose the two tables

The **first table** is the one you want to complete. The **second** is the one you take data from.

| Control | What it does |
|---|---|
| The list | Any table or sheet in the open workbooks |
| **From file…** | Excel (xlsx, xlsm, xlsb, xls), CSV or TXT, one file or several. You can also drop a file on the card |
| **From sheet** | Select a range with the mouse |
| **Paste** | A table copied from Excel, Word or a web page |
| **Header row** | Change it if the headers are not in the suggested row |

An imported file is read from a temporary copy with macros disabled, and is never changed. Open a password-protected file in Excel first, then pick it from the list.

### 2. Set the fields to compare

The add-in suggests the two columns from the similarity of their values. Change them if needed, and press **Add field** to use more than one (up to 5).

- **All fields together:** all of them must agree. You can mark a field "Very important" or "Minor".
- **Any one field is enough:** match by phone, for example, and by name when the phone is missing. If one field agrees and another conflicts, the row goes to review.
- **Combine columns…** (end of the column list): treats first name, father's name and family name as one field, to match a "Full name" column.

| Type | How it compares |
|---|---|
| Person name | Understands «عبد الله/عبدالله», «بن» and titles, and matches محمد with Mohammed |
| General text | Companies and addresses |
| Number or code | Exact match; the number 45 equals the text "0045" |
| Phone | +964 770… equals 0770… |
| Date | "5/3/2001" (day first) equals "March 5, 2001" and the Arabic month names, with an optional tolerance in days |
| Amount | "$1,250" equals 1250, with an optional tolerance |

### 3. Review the matches

The strip at the top lists what the add-in found in your data: repeated keys, rows with no key, extra spaces. Below it are four tabs:

| Tab | What it holds |
|---|---|
| **Your decision** | Two different names (Hassan/Hussein), several candidates, or a weak similarity |
| **Close, will merge** | Ticked for you, weakest first. Untick what you do not want |
| **No match** | Nothing was found. You can search for it yourself |
| **Same** | Needs no review |

Select a row to see its alternatives in the side panel, or search the second table and press **Use selected**.

If you press Next while suggestions are still undecided, the add-in asks whether to merge them all, leave them, or go back to the review.

### 4. Choose the shape of the result

| Choice | Rows in the result |
|---|---|
| **All of the first table** | Every first-table row, plus second-table data where matched |
| **Matched only** | Rows found in both tables |
| **Everything** | All rows of both tables |
| **Missing from second** | First-table rows with no match |
| **Missing from first** | Second-table rows with no match |
| **All of the second table** | Every second-table row, plus first-table data where matched |

- **Columns:** tick what you want from the second table.
- **Repeated key:** bring all the repeated rows, or take the first row only.
- **Destination:** a new sheet, a new workbook, or columns next to your first table if that space is empty.
- **Report sheet** (optional): every candidate with its score and reason.

Two columns are added to the result: **Match status** (Exact, No match, Second table only…) and **Match score**.

![The result sheet in Excel](docs/images/result-sheet.png)

This picture shows "Everything" in version 2.0, on made-up names. That version left three-part names (88%) unmerged. Since 2.1 they are merged after your review.

### 5. Refresh the result later

When the data changes, open the result sheet and press **Refresh result**. The same steps run again with your decisions. Note that manual edits inside the result table are lost on refresh.

## Find duplicates

Choose **Find duplicates in one table** at the top of the window, then the table and the column to compare. After the review, choose the result:

- **All rows:** with a group number on each duplicate.
- **Duplicates only:** each group together for checking.
- **Without duplicates:** the fullest row of each group, with its empty cells filled from the others.

The automatic acceptance score is higher here (90%), because a three-part name can link two different people. Try it on the «متبرعون» (donors) sheet in the demo file.

### Match Arabic names with English ones

Import [`demo-import.csv`](demo-import.csv) as the second table against «الدرجات». Well-known names are accepted automatically. Ambiguous ones, such as Hamid (حامد or حميد), go to review.

## Settings

| Setting | Default | When to change it |
|---|---|---|
| **Also match similar spellings** | On | Turn it off for exact matches only |
| The list next to it | Balanced | "Strict" for fewer suggestions, "Loose" for more |
| **Lowest score shown for review** | 72% | Lower it if names you know are there do not appear |
| **Accept automatically from score** | 80% | Raise it to 90 for large or sensitive lists |
| **Alternatives per value** | 6 | Raise it for very common names |
| **Accept the family name first or last** | Off | Turn it on if names are written family name first |

**Dictionary:** synonyms (UoM → جامعة الموصل) and words to ignore (شركة, Ltd). You can paste two columns from Excel at once.

**Language:** the button at the top of the window switches between Arabic and English, and your choice is saved.

## Troubleshooting

| Problem | Fix |
|---|---|
| The Smart Merge button is missing | File → Options → Add-ins → Manage: **COM Add-ins** → Go → tick **Smart Merge** |
| The button disappears after every start | Same list → Manage: **Disabled Items** → enable **Smart Merge** |
| The installer says Excel is open | Close every Excel window and check Task Manager |
| The result has more rows than the first table | A key repeats in the second table. Choose "Take the first row only", or add a second field |
| Names show up under "No match" | Check the field type, then lower "Lowest score shown for review" |
| It cannot write next to the table | The space is not empty, the table is filtered, or the result repeats rows. Choose a new sheet |
| "Refresh result" does nothing useful | Open a sheet that the add-in created first |

## Accuracy and limits

⚠️ No tool can tell apart two people who share the same full name from the name alone. Add a second field, such as a phone number or date of birth.

- In 3 trials on 3,000 generated Iraqi names, 0 to 1 names were merged wrongly, and about 99% of the right ones were found.
- With 50,000 rows, 150 of 40,658 merges were wrong, in about 10 seconds.
- The data was generated, and real names are harder. Check the results the first time you use it. Details are in the [research notes](docs/research.md) (Arabic).
- **Status of version 2.1:** merging into a new sheet has been used in Excel. The other features (import, refresh, writing next to the table) passed automated tests against a simulated Excel, so try them on the demo file first.

**Privacy:** everything runs on your computer and nothing is sent to the internet. Decisions and the dictionary are kept in `%LOCALAPPDATA%\SmartMerge`.

## For developers

Written in C# (a COM add-in with a WinForms interface) and compatible with C# 5, so it builds on any Windows without extra tools.

| Path | Contents |
|---|---|
| `src/Core` | The matching engine, with no dependency on Excel |
| `src/UI` | The interface |
| `src/Excel` | The link to Excel, reading and writing |
| `tests` | Tests and benchmarks |
| `installer` | Source of the installer (NSIS) |
| `download` | The ready installer |
| `docs` | [Design](docs/design.md) and [research](docs/research.md) notes (Arabic) |

| Task | Command |
|---|---|
| Build on Windows | `build.cmd` |
| Run the tests on Linux (Mono) | `tests/run.sh` |
| Measure accuracy | `tests/run.sh bench 3000` |
| Build the installer, after `SmartMerge.dll` | `installer/build.sh` (needs `nsis` and `python3-markdown`) |

- Known names are in `src/Core/ArabicNames.cs`, and their English forms in `src/Core/LatinNames.cs`.
- Every visible string is written in both languages where it is used: `Lang.T("عربي", "English")`.

## Versions
- **2.1:** suggestions without a conflict merge from 80%, an explicit question about every undecided suggestion, and an installer.
- **2.0:** import from files, several fields, duplicate finder, English names, dictionary, and refresh.
- **1.0:** joining two tables on Arabic names with a review screen, in two languages.

Found a bug or have an idea? Open an [issue](https://github.com/Am94-Ab/Excel-smart-merge-add-in/issues).
