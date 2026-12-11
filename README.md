# OneDrive Folder Restore — Bring Your Files Back Safely

[![CI](https://github.com/Gynzrt/onedrive-folder-restore/actions/workflows/ci.yml/badge.svg)](https://github.com/Gynzrt/onedrive-folder-restore/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/Gynzrt/onedrive-folder-restore)](https://github.com/Gynzrt/onedrive-folder-restore/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![Windows 10/11 x64](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D4)

A free, portable Windows tool that **copies** your Desktop, Documents and Pictures out of OneDrive and back onto your PC. You see a preview of every file first. Each copy is checked with SHA-256, and no existing file is ever overwritten.

**English** · [Tiếng Việt](#tiếng-việt)

![OneDrive Folder Restore after a copy: 10 files copied, 1 kept under a new name, 1 already identical (demo data)](docs/images/main-window.png)

## The problem

Windows can put your Desktop, Documents and Pictures folders *inside* OneDrive. This is OneDrive's **folder backup**, also called Known Folder Move. It is often switched on during Windows setup. Later, people want their files back on the PC for one of several reasons:

* they are running out of OneDrive storage;
* they are moving to another backup;
* they are leaving OneDrive;
* they simply want local folders again.

How the files come back depends on how backup was stopped. Some files may already be on the PC, some only in OneDrive, and some only in the cloud. Copying them by hand in Explorer is a gamble:

* names clash with files that are already on the PC;
* "online-only" files are not really there;
* nothing tells you whether every file arrived intact.

**OneDrive Folder Restore** does this one job carefully and shows you exactly what it will do before it does it.

### Try Microsoft's built-in option first

If folder backup is **still on**, open OneDrive → Settings → **Sync and backup → Manage back up**, and turn the folder off. Current OneDrive versions then ask whether to keep the files *only on my PC* or *only in OneDrive* ([Microsoft's instructions](https://support.microsoft.com/en-us/office/back-up-your-documents-pictures-and-desktop-folders-with-onedrive-d61a7930-a6fb-4b95-b28a-6552e77c3057)). If that does what you need, you don't need this tool.

This tool is for the other cases:

* the files ended up **only in OneDrive**;
* backup was stopped by unlinking or reinstalling OneDrive;
* the PC already has files with the same names;
* you want a **preview and a verified copy** before you touch anything.

## Features

* **Read-only scan.** Finds Desktop, Documents, Pictures, Music and Videos folders that are inside, or left behind in, your personal OneDrive. It counts files, sizes, cloud-only files and name clashes without opening any file.
* **Dry-run preview.** Lists every file and what will happen to it. Nothing is written.
* **Verified copy.**
  * A SHA-256 hash is computed while reading, and the written file is read back and hashed again.
  * The source must not change during the copy.
  * Timestamps and the read-only, hidden and archive attributes are kept.
* **No overwrites, no deletes.** If a different file with the same name exists, you choose between:
  * **Keep both** (default): the OneDrive copy is saved as `name (OneDrive).ext`;
  * **Skip**: only the file already on the PC is kept.

  Identical files are recognised and not copied again, so running the tool twice is harmless.
* **Cloud-only files** ("online-only" in Explorer) are detected and skipped by default. If you allow it, they are downloaded through the Windows Cloud Files API, checked again, and copied only once the content is really on disk.
* **A log of every run.** One JSON line per file, with the outcome, both paths and both SHA-256 values.
* **Window app and command line**, in **English and Vietnamese**.
* **Portable.** Unzip and run. No installer, no .NET install, no administrator rights.

## How it works

**Scan → Preview → Copy → Verify**

1. **Scan** reads folder locations from Windows and OneDrive settings (read-only) and lists the files inside.
2. **Preview** decides, for every file, whether to copy it, copy it under a new name, skip it, or check it against an existing copy.
3. **Copy** runs after you confirm. The answer **No** is the default.

   ![Confirmation dialog: Copy 12 file(s) (13.7 MB) to this PC? Nothing in OneDrive will be deleted or changed, and no existing file will be overwritten.](docs/images/confirm-dialog.png)
4. **Verify** happens for every file: write to a temporary file, compare SHA-256, then move it into place without overwriting. Any mismatch leaves the destination untouched and is reported.

## What it will never do

| | |
|---|---|
| Overwrite a file | New files are created with `CreateNew` and moved with `overwrite: false`. The file-system layer used by the copier has no overwrite method. |
| Delete your files | The only delete call removes the tool's own `*.ofr-partial` temporary file, and only one created by the same run. |
| Change OneDrive | It never stops, pauses, unlinks or reconfigures OneDrive. |
| Change Windows | It never edits the registry. It never moves the Desktop/Documents/Pictures location back; that is a separate step you do yourself (see [After copying](#after-copying)). |
| Touch work or school accounts | Microsoft 365 business accounts and admin-managed folders (policies such as `KFMSilentOptIn` or `KFMBlockOptOut`) are detected and reported as **not supported**. |
| Phone home | It has no network code, no telemetry and no auto-update. The only download is the cloud-file download, done by Windows' own OneDrive, and only when you tick that option. |
| Run out your disk | The copy is blocked if any target drive would have less than 512 MB left. |

## Download and run

1. Download **`OneDriveFolderRestore-<version>-win-x64.zip`** from the [latest release](https://github.com/Gynzrt/onedrive-folder-restore/releases/latest).
2. Optional: verify the download. The release lists the SHA-256 value; compare it with:

   ```powershell
   Get-FileHash .\OneDriveFolderRestore-0.1.0-win-x64.zip -Algorithm SHA256
   ```

   Release files are built by GitHub Actions from the tagged source and carry a [build provenance attestation](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations). With the GitHub CLI you can check that the file was built by this repository:

   ```powershell
   gh attestation verify .\OneDriveFolderRestore-0.1.0-win-x64.zip --repo Gynzrt/onedrive-folder-restore
   ```
3. Unzip anywhere and run **`OneDriveFolderRestore.exe`** (window) or **`ofr.exe`** (command line).

The program is not code-signed yet, so Windows SmartScreen may show "Windows protected your PC". Click **More info → Run anyway** only if the SHA-256 matches.

### Using the window

1. Click **1. Scan (read-only)**. Folders inside OneDrive appear with file counts and sizes. Unsupported folders are greyed out and can't be selected.
2. Choose what to do with name clashes, and whether cloud-only files may be downloaded.
3. Click **2. Preview (dry run)** and check the list.
4. Click **3. Copy**, confirm, and wait for the result. **Open log** shows the log file.

Use **Choose folders manually…** for any other source and destination, for example an old `OneDrive\Documents` to `D:\Documents`.

### Using the command line

```text
ofr scan                       read-only report
ofr plan --list                dry run: list what would happen to every file
ofr copy                       copy (asks y/N first)
ofr copy --source "C:\Users\me\OneDrive\Documents" --dest "D:\Documents"
```

Example dry run on demo data:

```text
> ofr plan --source "S:\Users\Alex\OneDrive\Desktop" --dest "S:\Users\Alex\Desktop" --list

== Desktop: Ready
   From (OneDrive): S:\Users\Alex\OneDrive\Desktop
   To (this PC): S:\Users\Alex\Desktop
   Files: 12  Size: 13.7 MB  Cloud-only: 0 (0 B)  Same name: 2

  [Will copy with new name] ...\OneDrive\Desktop\Budget 2026.xlsx -> ...\Desktop\Budget 2026 (OneDrive).xlsx
  [Ignored (system file)] ...\OneDrive\Desktop\desktop.ini
  [Will copy] ...\OneDrive\Desktop\Invoices\invoice-0141.pdf -> ...\Desktop\Invoices\invoice-0141.pdf
  ...
  [Will copy with new name (unless identical)] ...\OneDrive\Desktop\Project notes.docx -> ...\Desktop\Project notes (OneDrive).docx

12 file(s) to copy (13.7 MB), 0 to download first (0 B), 1 already identical or skipped.
1 of these already exist on this PC with the same size: they are compared by SHA-256 first and not copied again if identical.
```

| Option | Meaning |
|---|---|
| `--folder desktop,documents,pictures` | limit to some folders (also `music`, `videos`) |
| `--conflict keep-both` (default) / `skip` | what to do when the PC already has a different file with the same name |
| `--download-cloud-files` | download cloud-only files first (off by default) |
| `--list` | with `plan`: list every file |
| `--yes` | do not ask for confirmation |
| `--lang en` / `vi` | language (default: the Windows display language) |

Exit codes:

| Code | Meaning |
|---|---|
| `0` | OK |
| `1` | some files failed |
| `2` | wrong usage |
| `3` | blocked (not enough space, or an unsupported folder) |
| `4` | you answered No |

Logs are saved in `%LOCALAPPDATA%\OneDriveFolderRestore\logs\`.

## After copying

The tool copies files. It does **not** switch OneDrive folder backup off and does **not** change where Windows' Desktop, Documents or Pictures point. If a folder is still redirected into OneDrive, the tool tells you, and you finish in OneDrive → Settings → Sync and backup → Manage back up.

Check the copied files before you delete anything from OneDrive. The tool never deletes them for you.

## Limitations

* **Personal OneDrive accounts only.** Work and school accounts and policy-managed PCs are reported and left alone.
* **English folder names.** Folders inside OneDrive are recognised by their English names (`Desktop`, `Documents`, `Pictures`, …). For localised names, use **Choose folders manually**.
* **Links.** Directory junctions and symlinks inside the OneDrive folder are not followed. A symbolic link to a *file* is read through.
* **Windows 10/11 x64 only.**
* **Not code-signed**, so SmartScreen warns on first run.
* **Size.** The download is large (about 78 MB zipped) because it bundles the .NET runtime so that nothing needs installing.

## Tests

`dotnet test` runs more than 100 tests. They run on every push in [GitHub Actions](https://github.com/Gynzrt/onedrive-folder-restore/actions/workflows/ci.yml).

* **Unit tests** run against an in-memory file system. They cover:
  * discovery (personal and business accounts, policies, leftover folders);
  * planning (name clashes, free space, cloud-only files);
  * the copier: hash mismatch, source changed mid-copy, a race on the destination name, download failure, cancellation and re-runs.
* **Integration tests** run on real NTFS folders. They cover Vietnamese file names, paths over 260 characters, timestamps and attributes, junctions, the log format, and refusal to overwrite or delete.
* **Cloud Files tests** register a real Windows sync root in a temporary folder and create genuine cloud-only placeholders. They check that scanning never downloads, that downloading on request works, and that the copy is byte-identical. No Microsoft account is involved.

### Not covered by automated tests

No test signs in to OneDrive. If you try the tool on a real account, the most useful reports cover:

1. backup **on**;
2. backup turned **off** with files left in OneDrive;
3. online-only files, with and without the download option;
4. OneDrive paused or not running;
5. a work or school account;
6. a non-English Windows.

Please report results in an issue.

## Build from source

You need the .NET 10 SDK on Windows.

```powershell
dotnet test
pwsh build/publish.ps1 -Version 0.1.0     # -> artifacts/OneDriveFolderRestore-0.1.0-win-x64.zip
```

The code is laid out as follows:

| Path | Contents |
|---|---|
| `src/OneDriveFolderRestore.Core` | all logic |
| `src/OneDriveFolderRestore.App` | WinForms window |
| `src/OneDriveFolderRestore.Cli` | `ofr` command line |
| `tests/` | unit, integration and Cloud Files tests |

## Contributing, bugs and security

* Bugs and questions: [open an issue](https://github.com/Gynzrt/onedrive-folder-restore/issues/new/choose). Please remove personal file names and paths from logs before you post them.
* Code: see [CONTRIBUTING.md](CONTRIBUTING.md).
* Security problems: report them privately, as described in [SECURITY.md](SECURITY.md).

License: [MIT](LICENSE). This project is not affiliated with or endorsed by Microsoft. "OneDrive" and "Windows" are trademarks of Microsoft and are used here only to say what the tool works with.

---

## Tiếng Việt

**OneDrive Folder Restore** là công cụ miễn phí, chạy ngay không cần cài. Nó **copy** Desktop, Documents, Pictures đang nằm trong OneDrive về lại máy:

* xem trước từng file trước khi làm;
* kiểm tra mỗi bản copy bằng SHA-256;
* **không xoá, không ghi đè** file nào;
* **không đổi cài đặt** OneDrive hay Windows.

**Nên thử cách của Microsoft trước:** nếu tính năng "Sao lưu thư mục" vẫn đang bật, vào OneDrive → Cài đặt → Đồng bộ và sao lưu → Quản lý sao lưu, rồi tắt thư mục. OneDrive sẽ hỏi bạn muốn giữ file *chỉ trên máy* hay *chỉ trong OneDrive*. Công cụ này dành cho các trường hợp sau:

* file đã nằm lại trong OneDrive;
* máy đã có file trùng tên;
* bạn muốn xem trước và có bản copy được kiểm tra trước khi động vào bất cứ thứ gì.

**Cách dùng:**

1. Tải `OneDriveFolderRestore-<phiên bản>-win-x64.zip` ở mục [Releases](https://github.com/Gynzrt/onedrive-folder-restore/releases/latest), giải nén, rồi mở `OneDriveFolderRestore.exe`. Bấm nút **Tiếng Việt** để đổi ngôn ngữ.
2. **1. Quét (chỉ đọc)**: xem thư mục nào nằm trong OneDrive, có bao nhiêu file, bao nhiêu file chỉ có trên mây, bao nhiêu file trùng tên.
3. Chọn cách xử lý file trùng tên:
   * **Giữ cả hai** (khuyên dùng): bản từ OneDrive được lưu thành `tên (OneDrive).đuôi`;
   * **Bỏ qua**: chỉ giữ file đang có trên máy.
4. **2. Xem trước (chạy thử)**: xem danh sách từng file, không ghi gì.
5. **3. Copy**: xác nhận rồi chờ kết quả. Nhật ký nằm ở `%LOCALAPPDATA%\OneDriveFolderRestore\logs\`.

**Lưu ý:**

* Công cụ **không** tự tắt sao lưu thư mục của OneDrive và **không** đổi vị trí Desktop/Documents/Pictures của Windows. Việc đó bạn tự làm trong cài đặt OneDrive.
* Chỉ hỗ trợ tài khoản OneDrive cá nhân.
* Thư mục có tên tiếng Việt trong OneDrive thì dùng **Chọn thư mục thủ công**.
* File chưa ký số nên SmartScreen có thể cảnh báo. Hãy so mã SHA-256 trên trang Release trước khi bấm **Vẫn chạy**.
