# OneDrive Folder Restore

[![CI](https://github.com/OWNER/onedrive-folder-restore/actions/workflows/ci.yml/badge.svg)](https://github.com/OWNER/onedrive-folder-restore/actions/workflows/ci.yml)

**English** · [Tiếng Việt](#tiếng-việt)

A small portable Windows tool that **copies** your Desktop, Documents and Pictures out of OneDrive and back onto the PC. Windows' "Back up folders" feature (Known Folder Move) can move these folders into OneDrive. If you turn it off, the files are often left behind inside OneDrive, and some of them exist only in the cloud. This tool brings them back safely.

It **never deletes, moves or overwrites** anything, and it **never changes OneDrive or Windows settings**.

## Download and run

1. Download `OneDriveFolderRestore-<version>-win-x64.zip` from [Releases](../../releases). If there is no release yet, take the CI artifact or build it yourself (see below).
2. Unzip it anywhere. Nothing needs installing, not even .NET.
3. Run `OneDriveFolderRestore.exe` (window) or `ofr.exe` (command line).

The exe is not code-signed, so Windows SmartScreen may warn about it. Click **More info → Run anyway**, or check the SHA-256 shown next to the release first.

### Window

1. **Scan (read-only)** finds the folders that are inside OneDrive and shows file counts, sizes, cloud-only files and name clashes. It reads only metadata.
2. **Preview (dry run)** lists every file and what will happen to it. Nothing is written.
3. **Copy** asks for confirmation (No is the default). It then copies with verification and writes a log.

Use **Choose folders manually…** to copy any folder pair, for example an old `OneDrive\Documents` to `D:\Documents`.

### Command line

```
ofr scan                       read-only report
ofr plan --list                dry run, lists every file
ofr copy                       copy (asks y/N first)
ofr copy --source "C:\Users\me\OneDrive\Documents" --dest "D:\Documents"
```

| Option | Meaning |
|---|---|
| `--folder desktop,documents,pictures` | limit to some folders (also `music`, `videos`) |
| `--conflict keep-both` (default) / `skip` | what to do when the PC already has a different file with the same name |
| `--download-cloud-files` | download cloud-only files first (off by default) |
| `--yes` | do not ask for confirmation |
| `--lang vi` / `en` | language (default: Windows display language) |

Exit codes: `0` ok · `1` some files failed · `2` wrong usage · `3` blocked (not enough space, unsupported folder) · `4` user answered No.

## Safety guarantees

These are enforced in code and covered by tests:

| Guarantee | How |
|---|---|
| Never overwrites | New files are created with `CreateNew` and moved into place with `overwrite: false`. The file-system interface used by the copier has no overwrite or general delete method. |
| Never deletes your files | The only delete call removes the tool's own `*.ofr-partial` temporary file, and it refuses any other path. |
| Verified copies | SHA-256 is computed while reading, the written file is read back and hashed again, and the source must not have changed during the copy. Any mismatch leaves the destination untouched. |
| Same-name files | **Keep both** (default): the OneDrive copy is saved as `name (OneDrive).ext`, then `(OneDrive 2)`… **Skip**: only the PC's file is kept. If the content is identical, nothing is copied. Running the tool again does not create duplicates. |
| Cloud-only files | Detected from the file attributes without opening them, so scanning never triggers a download. They are skipped unless you tick **Download cloud-only files first**. Then they are downloaded with the Windows Cloud Files API (`CfHydratePlaceholder`), checked again, and only copied once the content is really local. |
| Log | Every run writes a JSON Lines log under `%LOCALAPPDATA%\OneDriveFolderRestore\logs\`: one line per file with outcome, paths, size and both SHA-256 values. |
| Read-only towards OneDrive/Windows | Registry and known-folder paths are only read. OneDrive is never stopped, paused, unlinked or reconfigured. |
| Work/school and managed PCs | Work or school OneDrive accounts, and folders under admin policies such as `KFMSilentOptIn` or `KFMBlockOptOut`, are detected and reported as **not supported**. The tool does not touch them. |
| Free space | The copy is blocked if any target drive would have less than 512 MB left. Downloads count on both the OneDrive drive and the destination drive. |

Also skipped: `desktop.ini`, `thumbs.db` and Office lock files `~$*`. Directory junctions and directory symlinks inside the OneDrive folder are never followed. A symbolic link to a *file* is read through, so its target's content is copied as a normal file.

## What the tool does *not* do (yet)

* It does not turn off "Back up folders" or move the Windows Desktop/Documents location back. Do that in OneDrive → Settings → Sync and backup → Manage back up. The tool reminds you when a folder is still redirected. Changing known-folder paths is deliberately out of scope for this first version.
* It does not delete the copies left in OneDrive. After checking the result you can decide that yourself.
* It does not support work/school (Microsoft 365 business) accounts or policy-managed PCs.
* Only Windows 10/11 x64.

## Tests

`dotnet test` runs 105 tests:

* **Unit tests** use an in-memory file system and fake OneDrive configuration. They cover discovery (personal, business, policies, leftovers), planning (conflicts, free space, cloud-only), and the copier: hash mismatch, source changed mid-copy, race on the destination name, download failure, cancellation and re-runs. CLI and translation tests are included too.
* **Integration tests on the real file system** (NTFS temp folders) cover Vietnamese file names, paths over 260 characters, timestamps and read-only attributes, junctions not followed, the log format, and refusal to overwrite or delete.
* **Cloud-files integration tests** register a real Windows sync root in a temp folder with a minimal Cloud Files API provider. They create genuine cloud-only placeholders, then check that scanning does not download them, that the tool downloads (hydrates) them on request, and that the copy is byte-identical. This runs without any Microsoft account.

### Not tested automatically: needs a real OneDrive account

No test signs in to OneDrive. Before trusting the tool with important data on a real account, check by hand:

1. Personal account with Desktop/Documents backup **on**: `ofr scan` shows the folders as "redirected", and preview and copy work.
2. Backup **turned off** with files left in OneDrive: the folders show as "left in OneDrive".
3. Files that are "online-only" in Explorer: shown as cloud-only and skipped by default. With the download option they are downloaded and copied.
4. OneDrive paused or not running: downloads fail cleanly and are reported in the log.
5. A work/school account: reported as not supported, nothing copied.
6. A non-English Windows where the folder in OneDrive has a localised name (for example `Tài liệu`). Automatic detection uses the English names; use **Choose folders manually** if it is not found.

## Build from source

Requires the .NET 10 SDK on Windows.

```
dotnet test
pwsh build/publish.ps1 -Version 0.1.0     # -> artifacts/OneDriveFolderRestore-0.1.0-win-x64.zip
```

Layout: `src/OneDriveFolderRestore.Core` (all logic) · `src/OneDriveFolderRestore.App` (WinForms) · `src/OneDriveFolderRestore.Cli` (`ofr`) · `tests/`.

License: [MIT](LICENSE). Security reports: [SECURITY.md](SECURITY.md). Not affiliated with Microsoft. "OneDrive" is a trademark of Microsoft and is used only to say what the tool works with.

---

## Tiếng Việt

Công cụ nhỏ, chạy ngay không cần cài, để **copy** Desktop, Documents, Pictures đang nằm trong OneDrive về lại máy. Tính năng "Sao lưu thư mục" của Windows (Known Folder Move) thường chuyển các thư mục này vào OneDrive. Khi tắt tính năng đó, file hay bị bỏ lại trong OneDrive, có file chỉ còn trên mây. Công cụ này đưa chúng về an toàn.

Công cụ **không bao giờ xoá, di chuyển hay ghi đè** file nào, và **không đổi cài đặt OneDrive hay Windows**.

### Tải và chạy

1. Tải `OneDriveFolderRestore-<phiên bản>-win-x64.zip` ở mục [Releases](../../releases).
2. Giải nén ra đâu cũng được. Không cần cài gì, kể cả .NET.
3. Mở `OneDriveFolderRestore.exe` (cửa sổ) hoặc `ofr.exe` (dòng lệnh).

File chưa ký số nên SmartScreen có thể cảnh báo. Bấm **Thông tin thêm → Vẫn chạy**, hoặc kiểm tra mã SHA-256 trước.

### Cách dùng (cửa sổ)

1. **Quét (chỉ đọc)**: tìm thư mục nằm trong OneDrive, đếm file, dung lượng, file chỉ trên mây và file trùng tên. Chỉ đọc thông tin, không mở nội dung.
2. **Xem trước (chạy thử)**: liệt kê từng file sẽ được xử lý ra sao. Không ghi gì.
3. **Copy**: hỏi xác nhận (mặc định là Không), rồi copy có kiểm tra và ghi nhật ký.

**Chọn thư mục thủ công…** dùng khi muốn copy một cặp thư mục bất kỳ.

### Cam kết an toàn

* **Không ghi đè**: file mới luôn được tạo mới. Nếu tên đã có, công cụ không ghi lên.
* **Không xoá**: chỉ xoá file tạm `*.ofr-partial` do chính nó tạo ra.
* **Kiểm tra SHA-256**: băm khi đọc, đọc lại file đã ghi để băm lần nữa, và kiểm tra file gốc không đổi giữa chừng.
* **Trùng tên**: chọn **Giữ cả hai** (mặc định, bản OneDrive lưu thành `tên (OneDrive).đuôi`) hoặc **Bỏ qua**. Nội dung giống hệt thì không copy. Chạy lại nhiều lần cũng không sinh file thừa.
* **File chỉ có trên mây**: nhận ra qua thuộc tính, quét không làm tải file. Mặc định bỏ qua. Bật **Tải các file chỉ có trên mây về trước** thì công cụ tải qua Cloud Files API của Windows, kiểm tra lại rồi mới copy.
* **Nhật ký**: `%LOCALAPPDATA%\OneDriveFolderRestore\logs\`, mỗi file một dòng JSON kèm hai mã SHA-256.
* **Chỉ đọc** Registry và đường dẫn thư mục. Không tắt, tạm dừng hay cấu hình lại OneDrive.
* **Tài khoản công ty/trường học** hoặc máy có chính sách quản trị: báo "không hỗ trợ" và không đụng tới.
* **Thiếu chỗ trống**: chặn copy nếu ổ đích còn dưới 512 MB sau khi copy.

### Chưa làm trong bản này

* Không tự tắt "Sao lưu thư mục" hay trả vị trí Desktop/Documents về máy. Việc này làm trong OneDrive → Cài đặt → Đồng bộ và sao lưu → Quản lý sao lưu.
* Không xoá bản còn lại trong OneDrive.
* Không hỗ trợ tài khoản công ty/trường học.
* Tự nhận thư mục theo tên tiếng Anh (`Desktop`, `Documents`, `Pictures`). Nếu thư mục trong OneDrive có tên tiếng Việt, dùng **Chọn thư mục thủ công**.

Kiểm thử tự động không đăng nhập tài khoản OneDrive nào. Các bước cần tự kiểm tra trên tài khoản thật nằm ở mục *Not tested automatically* phía trên.
