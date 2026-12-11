using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.Environment;
using OneDriveFolderRestore.Core.Execution;
using OneDriveFolderRestore.Core.Planning;

namespace OneDriveFolderRestore.Core.Text;

/// <summary>All user-facing text in English and Vietnamese. Shared by the CLI and the desktop app.</summary>
public sealed class Strings(Language language)
{
    private static readonly Dictionary<string, (string En, string Vi)> Table = new()
    {
        ["AppTitle"] = ("OneDrive Folder Restore", "OneDrive Folder Restore – Đưa thư mục về máy"),
        ["Tagline"] = (
            "Safely copies your Desktop, Documents and Pictures out of OneDrive back to this PC. Nothing is deleted or overwritten.",
            "Copy an toàn Desktop, Documents, Pictures từ OneDrive về lại máy. Không xoá, không ghi đè file nào."),
        ["Scan"] = ("1. Scan (read-only)", "1. Quét (chỉ đọc)"),
        ["ChooseManual"] = ("Choose folders manually…", "Chọn thư mục thủ công…"),
        ["Preview"] = ("2. Preview (dry run)", "2. Xem trước (chạy thử)"),
        ["Copy"] = ("3. Copy", "3. Copy"),
        ["Cancel"] = ("Cancel", "Huỷ"),
        ["OpenLog"] = ("Open log", "Mở nhật ký"),
        ["Language"] = ("Tiếng Việt", "English"),
        ["Folder"] = ("Folder", "Thư mục"),
        ["From"] = ("From (OneDrive)", "Từ (OneDrive)"),
        ["To"] = ("To (this PC)", "Về (máy này)"),
        ["Files"] = ("Files", "Số file"),
        ["Size"] = ("Size", "Dung lượng"),
        ["CloudOnly"] = ("Cloud-only", "Chỉ trên mây"),
        ["Conflicts"] = ("Same name", "Trùng tên"),
        ["Status"] = ("Status", "Trạng thái"),
        ["Supported"] = ("Ready", "Sẵn sàng"),
        ["NotSupported"] = ("Not supported", "Không hỗ trợ"),
        ["ConflictPolicy"] = ("When a file with the same name already exists on the PC:", "Khi trên máy đã có file trùng tên:"),
        ["KeepBoth"] = ("Keep both – save the OneDrive copy as \"name (OneDrive).ext\" (recommended)", "Giữ cả hai – lưu bản OneDrive thành \"tên (OneDrive).đuôi\" (khuyên dùng)"),
        ["SkipConflicts"] = ("Skip – keep only the file already on the PC", "Bỏ qua – chỉ giữ file đang có trên máy"),
        ["DownloadCloud"] = ("Download cloud-only files first (uses internet and disk space)", "Tải các file chỉ có trên mây về trước (tốn mạng và dung lượng)"),
        ["NoFolders"] = ("No folders found inside OneDrive. Nothing to do.", "Không thấy thư mục nào nằm trong OneDrive. Không cần làm gì."),
        ["ScanFirst"] = ("Scan first.", "Hãy quét trước."),
        ["PlanSummary"] = (
            "{0} file(s) to copy ({1}), {2} to download first ({3}), {4} already identical or skipped.",
            "{0} file sẽ copy ({1}), {2} file cần tải về trước ({3}), {4} file giống hệt hoặc bỏ qua."),
        ["CompareFirstTag"] = ("unless identical", "trừ khi giống hệt"),
        ["PlanCompareNote"] = (
            "{0} of these already exist on this PC with the same size: they are compared by SHA-256 first and not copied again if identical.",
            "Trong đó {0} file đã có trên máy với cùng kích thước: sẽ so SHA-256 trước, giống hệt thì không copy lại."),
        ["ConfirmCopy"] = (
            "Copy {0} file(s) ({1}) to this PC?\n\nNothing in OneDrive will be deleted or changed, and no existing file will be overwritten.",
            "Copy {0} file ({1}) về máy?\n\nKhông xoá hay sửa gì trong OneDrive, không ghi đè file nào đang có."),
        ["Done"] = ("Finished.", "Hoàn tất."),
        ["Cancelled"] = ("Cancelled by user.", "Đã huỷ theo yêu cầu."),
        ["HasFailures"] = ("Some files could not be copied. See the list and the log.", "Một số file không copy được. Xem danh sách và nhật ký."),
        ["Blocked"] = ("Cannot copy:", "Không thể copy:"),
        ["NotEnoughSpace"] = ("Not enough free space on {0}: needs {1}, free {2}.", "Không đủ dung lượng trống trên {0}: cần {1}, còn {2}."),
        ["UnsupportedFolder"] = ("Folder \"{0}\" is not supported (see status).", "Thư mục \"{0}\" không được hỗ trợ (xem trạng thái)."),
        ["Log"] = ("Log: {0}", "Nhật ký: {0}"),
        ["NextStepRedirected"] = (
            "Next step (manual): open OneDrive > Settings > Sync and backup > Manage backup and stop backing up the folders, choosing to keep files on this PC. This tool does not change OneDrive settings.",
            "Bước tiếp theo (bạn tự làm): mở OneDrive > Cài đặt > Đồng bộ và sao lưu > Quản lý sao lưu, tắt sao lưu các thư mục và chọn giữ file trên máy. Công cụ này không thay đổi cài đặt OneDrive."),
        ["Working"] = ("Working… {0}/{1}  {2}", "Đang xử lý… {0}/{1}  {2}"),
    };

    private static readonly Dictionary<Enum, (string En, string Vi)> EnumTable = new()
    {
        [FindingCode.BusinessAccountNotSupported] = ("Work or school OneDrive account: not supported, nothing will be done", "Tài khoản OneDrive công ty/trường học: không hỗ trợ, sẽ không làm gì"),
        [FindingCode.ManagedByPolicyNotSupported] = ("Folder backup is managed by an administrator policy: not supported", "Sao lưu thư mục do quản trị viên quản lý bằng chính sách: không hỗ trợ"),
        [FindingCode.SourceAndDestinationOverlap] = ("Source and destination overlap", "Thư mục nguồn và đích lồng nhau"),
        [FindingCode.SourceMissing] = ("Source folder does not exist", "Thư mục nguồn không tồn tại"),
        [FindingCode.StillRedirectedToOneDrive] = ("Windows still uses the OneDrive folder", "Windows vẫn đang dùng thư mục trong OneDrive"),
        [FindingCode.LeftoverAfterBackupTurnedOff] = ("Backup is off but files were left in OneDrive", "Đã tắt sao lưu nhưng file vẫn nằm trong OneDrive"),
        [FindingCode.OneDriveNotRunning] = ("OneDrive is not running: cloud-only files cannot be downloaded", "OneDrive không chạy: không tải được file chỉ có trên mây"),
        [FindingCode.OtherOneDrivePolicyPresent] = ("OneDrive policy found (informational)", "Có chính sách OneDrive (chỉ để biết)"),
        [FindingCode.DestinationWillBeCreated] = ("Destination folder will be created", "Thư mục đích sẽ được tạo mới"),

        [OutcomeKind.Copied] = ("Copied", "Đã copy"),
        [OutcomeKind.CopiedRenamed] = ("Copied with new name (kept both)", "Đã copy với tên mới (giữ cả hai)"),
        [OutcomeKind.AlreadyPresentIdentical] = ("Already on PC (identical)", "Đã có trên máy (giống hệt)"),
        [OutcomeKind.SkippedConflict] = ("Skipped (same name exists)", "Bỏ qua (đã có file trùng tên)"),
        [OutcomeKind.SkippedCloudOnly] = ("Skipped (cloud-only)", "Bỏ qua (chỉ có trên mây)"),
        [OutcomeKind.SkippedIgnored] = ("Ignored (system file)", "Bỏ qua (file hệ thống)"),
        [OutcomeKind.Failed] = ("FAILED", "LỖI"),

        [PlannedAction.Copy] = ("Will copy", "Sẽ copy"),
        [PlannedAction.CopyRenamed] = ("Will copy with new name", "Sẽ copy với tên mới"),
        [PlannedAction.SkipConflict] = ("Will skip (same name)", "Sẽ bỏ qua (trùng tên)"),
        [PlannedAction.SkipCloudOnly] = ("Will skip (cloud-only)", "Sẽ bỏ qua (chỉ có trên mây)"),
        [PlannedAction.SkipIgnored] = ("Ignored (system file)", "Bỏ qua (file hệ thống)"),

        [FailureReason.SourceMissing] = ("source file no longer exists", "file nguồn không còn"),
        [FailureReason.DownloadFailed] = ("download from OneDrive failed", "tải từ OneDrive thất bại"),
        [FailureReason.StillCloudOnlyAfterDownload] = ("file still not on this PC after download", "sau khi tải file vẫn chưa có trên máy"),
        [FailureReason.HashMismatch] = ("copy did not match the original (SHA-256)", "bản copy không khớp bản gốc (SHA-256)"),
        [FailureReason.SourceChangedDuringCopy] = ("file changed while being copied", "file bị thay đổi trong lúc copy"),
        [FailureReason.IoError] = ("disk or file error", "lỗi ổ đĩa hoặc file"),
        [FailureReason.AccessDenied] = ("access denied", "không có quyền truy cập"),

        [KnownFolderKind.Desktop] = ("Desktop", "Desktop (Màn hình)"),
        [KnownFolderKind.Documents] = ("Documents", "Documents (Tài liệu)"),
        [KnownFolderKind.Pictures] = ("Pictures", "Pictures (Ảnh)"),
        [KnownFolderKind.Music] = ("Music", "Music (Nhạc)"),
        [KnownFolderKind.Videos] = ("Videos", "Videos (Video)"),
    };

    public Language Language { get; } = language;

    public string this[string key] => Pick(Table[key]);

    public string Format(string key, params object[] args) =>
        string.Format(System.Globalization.CultureInfo.CurrentCulture, this[key], args);

    public string Of(Enum value) => EnumTable.TryGetValue(value, out var pair) ? Pick(pair) : value.ToString();

    public string FolderLabel(FolderPair folder) => folder.Kind is { } kind ? Of(kind) : folder.Label;

    /// <summary>Label of a planned item; same-size files on the PC are compared first and may be skipped.</summary>
    public string Describe(PlanItem item) =>
        item.CompareBeforeCopy && item.WillCopy ? $"{Of(item.Action)} ({this["CompareFirstTag"]})" : Of(item.Action);

    public static string Bytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0 ? $"{bytes} B" : $"{value:0.#} {units[unit]}";
    }

    /// <summary>Every key and enum value, for the test that checks nothing is missing a translation.</summary>
    internal static IEnumerable<string> AllKeys => Table.Keys;

    internal static bool HasText(Enum value) => EnumTable.ContainsKey(value);

    private string Pick((string En, string Vi) pair) => Language == Language.Vietnamese ? pair.Vi : pair.En;
}
