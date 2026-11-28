using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using Stp.Core.Storage;
using Stp.Core.Summary;
using Stp.Infrastructure.Storage;

namespace Stp.Infrastructure.Excel;

/// <summary>
/// Công cụ bổ sung danh mục giấy tờ vào phần ngoặc cuối cột trích yếu.
/// Đọc workbook bằng ClosedXML nhưng khi xuất chỉ sửa XML của đúng ô cần đổi,
/// giữ nguyên mọi sheet, công thức, định dạng, macro và phần mở rộng khác.
/// </summary>
public sealed class SummaryToolService : ISummaryToolService
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);
    private const string MarkerFileName = "summary-session.json";
    private const string ActiveSessionMarker = "active-summary-session.json";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };
    private const int MaxPreviewRows = 500;
    private const int MinArchiveYear = 1900;
    private const int MaxArchiveYear = 2100;

    private static readonly Regex SummaryYearRegex = new(
        @"\bnam\s+(\d{4})\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SummarySheetNumberRegex = new(
        @"t[ou]\s*so[:\s]*(\d{1,4})\s*[-–—]\s*(\d{1,4})",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly string[] DefaultCatalog =
    {
        "phiếu đề xuất",
        "giấy biên nhận",
        "đơn xin đăng ký kết hôn",
        "đơn xin đăng ký kết hôn với người nước ngoài",
        "đơn xin thôi quốc tịch",
        "bản khai lý lịch",
        "đơn xin xác nhận độc thân",
        "đơn xin chứng nhận độc thân",
        "giấy chứng nhận đăng ký nhân khẩu",
        "CMND",
        "bộ công hàm",
        "chứng chỉ chuyên khoa",
        "sơ yếu lí lịch",
        "giấy khai sinh",
        "giấy chứng nhận khai sinh",
        "khai sinh",
        "đơn xin xác nhận đính hôn",
        "hộ chiếu",
        "Quyết định công nhận thuận tình ly hôn",
        "Đơn xin xác nhận tình trạng hôn nhân",
        "giấy chứng nhận không có trở ngại trong việc kết hôn",
        "phiếu khám sức khỏe",
        "giấy chứng nhận sức khỏe",
        "thị thực",
        "phiếu nhập xuất cảnh",
        "phiếu xuất nhập cảnh",
        "giấy xác nhận độc thân",
        "giấy báo tử",
        "hộ khẩu",
        "sổ hộ khẩu",
        "tờ khai đăng ký kết hôn",
        "giấy khai đăng ký kết hôn",
        "đơn xin xác nhận độc thân và hôn nhân thực tế",
        "tờ trình",
        "chứng nhận đăng ký khai sinh",
        "đơn xin xác nhận thường trú",
        "bản tuyên thệ",
        "biên lai thu phí và lệ phí",
        "giấy cam kết",
        "giấy xác nhận",
        "giấy thông hành",
        "đơn xin thay đổi cải chính hộ tịch",
        "tờ khai danh dự về khai sinh",
        "chứng nhận hộ tịch",
        "tờ khai tình trạng gia đình",
        "tờ khai sanh danh dự",
        "chứng nhận kết hôn",
        "chứng nhận kết hôn có yếu tố nước ngoài",
        "chứng nhận kết hôn trong nước",
        "bản sao chứng nhận kết hôn",
        "giấy kết hôn",
        "đơn xin xác nhận cư trú",
        "đơn xin xác nhận tạm trú",
        "đơn xin xác nhận kết hôn",
        "đơn xin xác nhận ly hôn",
        "đơn xin xác nhận thu nhập",
        "giấy xác nhận cư trú",
        "giấy xác nhận tạm trú",
        "giấy xác nhận tình trạng hôn nhân",
        "giấy xác nhận kết hôn",
        "giấy xác nhận ly hôn",
        "giấy xác nhận hộ tịch",
        "giấy xác nhận thu nhập",
        "giấy xác nhận tạm vắng",
        "trích lục kết hôn",
        "giấy phép kết hôn",
        "chứng chỉ nhập tịch",
        "Sổ mua hàng gia đình",
        "tờ khai tuyên thệ",
        "tờ ly hôn",
        "bản tự tường trình",
        "tờ báo cáo hôn thú",
        "lời khai về tình trạng hôn nhân",
        "giấy chứng nhận kết hôn",
        "giấy chứng nhận đăng ký kết hôn",
        "chứng nhận độc thân",
        "giấy xác nhận tình trạng hôn nhân",
        "giấy xác nhận cư trú",
        "đơn xin cấp giấy chứng nhận kết hôn",
        "đơn xin trích lục kết hôn",
        "đơn xin ghi chú kết hôn",
        "đơn xin cấp giấy kết hôn",
        "bản sao giấy chứng nhận kết hôn",
        "bản sao giấy khai sinh",
        "bản sao chứng minh nhân dân",
        "quyết định cho phép đăng ký kết hôn",
        "quyết định",
        "biên bản",
        "biên bản họp",
        "biên bản giao nhận",
        "biên lai thu lệ phí",
        "tờ khai đề nghị",
        "phiếu hẹn",
        "giấy hẹn",
        "phiếu hoàn trả",
        "thông báo",
        "bản sao hộ khẩu",
        "sổ hộ khẩu gia đình",
        "tờ khai bổ sung",
        "lý lịch tư pháp",
        "lý lịch công tác",
        "giấy chứng nhận tạm trú",
        "ảnh 4x6",
        "ghi chú",
        "trích lục ghi chú kết hôn",

        // ==== Bổ sung 10/11/2026: phủ đầy đủ các họ tiền tố (yêu cầu người dùng:
        // giấy, cam kết, xác nhận, chứng nhận, chứng minh... đủ kiểu) ====

        // Họ "cam kết" — trước đây lọt hoàn toàn, gồm loại thật "cam kết hôn nhân thực tế".
        "cam kết",
        "cam kết hôn nhân thực tế",
        "cam kết tình trạng hôn nhân",
        "cam kết cư trú",
        "bản cam kết",

        // Họ "chứng minh" / giấy tờ tùy thân.
        "chứng minh nhân dân",
        "căn cước công dân",
        "CCCD",
        "giấy tờ tùy thân",

        // Họ "đơn" — biến thể thật trong kho (đơn xin cấp giấy chứng nhận độc thân ×6).
        "đơn xin cấp giấy chứng nhận độc thân",
        "đơn khai sinh",
        "đơn khai tử",
        "đơn kết hôn",

        // Họ "giấy" — biến thể hộ tịch còn thiếu.
        "giấy chứng nhận không có trú ngụ trong việc kết hôn",
        "giấy lưu trú",
        "giấy chuyển hộ",
        "giấy nuôi con nuôi",
        "giấy chứng nhận nuôi con nuôi",

        // Họ "quyết định" / "trích lục" — nuôi con nuôi, khai sinh/khai tử.
        "quyết định nuôi con nuôi",
        "quyết định cho phép nuôi con nuôi",
        "trích lục hộ tịch",
        "trích lục khai sinh",
        "trích lục khai tử",

        // Họ "chứng nhận" / "bản" / quốc tịch (bổ sung sâu hơn).
        "chứng nhận cư trú",
        "chứng nhận tạm trú",
        "chứng nhận thành hôn",
        "giấy chứng nhận độc thân",
        "bản tường trình",
        "tờ khai danh dạ khai sinh",
        "xác nhận quốc tịch",
        "giấy xác nhận quốc tịch",

        // ==== Bổ sung cho nghiệp vụ Thay đổi, Cải chính hộ tịch ====
        "đơn xin điều chỉnh",
        "đơn xin điều chỉnh hộ tịch",
        "đơn xin điều chỉnh hộ khẩu",
        "đơn xin thay đổi họ tên",
        "đơn xin cải chính",
        "đơn xin cải chính hộ tịch",
        "nhân khẩu đăng ký thường trú",
        "học bạ",
        "bằng tốt nghiệp",
        "văn bằng chứng chỉ",
        "phiếu xác minh hộ khẩu",
        "giấy cam đoan",
        "bản tự khai",
        "lý lịch đảng viên",
        "lý lịch cán bộ",
        "sổ lao động",
        "bản sao khai sinh",

        // ==== Bổ sung cho nghiệp vụ Quốc tịch (Thôi quốc tịch & Nhập quốc tịch Việt Nam) ====
        "đơn xin thôi quốc tịch",
        "bản khai lý lịch",
        "CMND",
        "passport",
        "phiếu lý lịch tư pháp",
        "đơn xin xác nhận",
        "thông báo",
        "giấy khai sinh",
        "đơn xin xác nhận thường trú",
        "giấy ủy quyền",
        "đơn ưng thuận cho con thôi quốc tịch",
        "công văn",
        "đơn xin thôi quốc tịch Việt Nam",
        "Đơn xin nhập quốc tịch Việt Nam",
        "chứng nhận đồng ý thôi quốc tịch",
        "giấy xác nhận không nợ thuế",
        "giấy bảo lãnh nhập quốc tịch nước ngoài",
        "giấy xác nhận được nhập quốc tịch nước ngoài",
        "bản sao hộ chiếu",
        "Visa",
        "thẻ tạm trú",
        "biên lai thu tiền, thuế, phí, lệ phí",
        "sổ thụ lý hồ sơ các việc về quốc tịch",
        "xác nhận công tác",
        "giấy tiếp nhận hồ sơ",
        "danh mục hồ sơ xin nhập quốc tịch Việt Nam",
        "đơn xin xác nhận tạm trú",
        "phiếu khai báo tạm trú",
        "phiếu khám sức khỏe tâm thần",
        "chứng nhận ly hôn",
        "đơn tường trình"
    };

    private static readonly string[] DocumentKeywords =
    {
        "giay", "don", "phieu", "chung", "khai", "ho khau", "cmnd", "cong ham",
        "thi thuc", "ho chieu", "so yeu", "trich luc", "quyet dinh", "bien nhan",
        "xac nhan", "chuyen khoa", "kham suc khoe", "dang ky", "ban sao", "bien ban",
        "bien lai", "thong bao", "hoan tra", "ly lich", "tuong trinh", "dieu chinh",
        "cai chinh", "hoc ba", "bang tot nghiep", "nhan khau", "cam doan", "tu khai",
        "thoi quoc tich", "quoc tich", "no thue", "visa", "tam tru"
    };

    private readonly IFileStorage _storage;
    private readonly ILogger<SummaryToolService> _logger;
    private readonly ISummaryPrintService? _printService;
    private readonly ConcurrentDictionary<Guid, SummaryWorkbook> _sessions = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<int, SummaryChange>> _sessionEdits = new();
    private readonly object _activeSessionLock = new();
    private SummaryActiveSessionInfo? _activeSession;
    private readonly ICatalogDictionary? _catalogDictionary;

    public SummaryToolService(IFileStorage storage, ILogger<SummaryToolService> logger)
        : this(storage, logger, null)
    {
    }

    public SummaryToolService(
        IFileStorage storage,
        ILogger<SummaryToolService> logger,
        ISummaryPrintService? printService,
        ICatalogDictionary? catalogDictionary = null)
    {
        _storage = storage;
        _logger = logger;
        _printService = printService;
        _catalogDictionary = catalogDictionary;
    }

    public async Task<SummaryWorkbook> CreateSessionAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var sessionId = Guid.NewGuid();
        var stored = await _storage
            .SaveUploadAsync(content, fileName, sessionId, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            var session = Parse(sessionId, stored.FullPath, stored.FileName, stored.SizeBytes);
            _sessions[sessionId] = session;

            var directory = _storage.GetJobUploadDirectory(sessionId);
            Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(
                    Path.Combine(directory, MarkerFileName),
                    "{\"createdAt\":\"" + session.CreatedAt.ToString("O", CultureInfo.InvariantCulture) + "\"}",
                    cancellationToken)
                .ConfigureAwait(false);

            CleanupExpired();
            return session;
        }
        catch (Exception ex) when (ex is not InvalidDataException and not OperationCanceledException)
        {
            _storage.DeleteDirectory(_storage.GetJobUploadDirectory(sessionId));

            if (ex is IOException or UnauthorizedAccessException)
            {
                throw;
            }

            throw new InvalidDataException(
                "Không đọc được workbook. File có thể bị hỏng hoặc không đúng định dạng Excel.",
                ex);
        }
        catch
        {
            _storage.DeleteDirectory(_storage.GetJobUploadDirectory(sessionId));
            throw;
        }
    }

    /// <summary>
    /// Tạo mới workbook Mục lục văn bản Thôi quốc tịch Việt Nam (chuẩn form STP: MỤC LỤC VĂN BẢN,
    /// Hồ sơ số, 7 cột chuẩn) với N dòng được gen tự động theo cấu hình hoặc danh sách họ tên.
    /// </summary>
    public async Task<SummaryWorkbook> CreateRenunciationSessionAsync(
        SummaryGenerateRenunciationOptions options,
        CancellationToken cancellationToken = default)
    {
        var rowCount = Math.Clamp(options.RowCount, 1, 500);
        var year = options.Year ?? DateTime.Now.Year;
        var dossierNumber = string.IsNullOrWhiteSpace(options.DossierNumber) ? "01" : options.DossierNumber.Trim();
        var prefix = string.IsNullOrWhiteSpace(options.Prefix) ? "Về việc cho thôi quốc tịch của" : options.Prefix.Trim();
        var defaultHonorific = string.IsNullOrWhiteSpace(options.Honorific) ? "ông (bà)" : options.Honorific.Trim();
        var author = string.IsNullOrWhiteSpace(options.Author) ? "Sở Tư pháp" : options.Author.Trim();
        var defaultDate = string.IsNullOrWhiteSpace(options.DefaultDate)
            ? (options.IncludeSampleData ? $"15/06/{year}" : string.Empty)
            : options.DefaultDate.Trim();

        var sampleNames = new[]
        {
            ("ông", "NGUYỄN VĂN MINH"),
            ("bà", "TRẦN THỊ LAN ANH"),
            ("ông", "LÊ HOÀNG NAM"),
            ("bà", "PHẠM THỊ HƯƠNG"),
            ("ông", "HOÀNG QUỐC BẢO"),
            ("bà", "VŨ NGỌC MAI"),
            ("ông", "ĐẶNG MINH TUẤN"),
            ("bà", "BÙI THỊ THANH HÀ"),
            ("ông", "NGÔ ĐỨC THẮNG"),
            ("bà", "CHƯƠNG NHỤC CHÁNH")
        };

        var seedNames = (options.SeedNames ?? Array.Empty<string>())
            .Select(n => n.Trim())
            .Where(n => n.Length > 0)
            .ToList();

        var targetCount = seedNames.Count > 0 ? Math.Max(rowCount, seedNames.Count) : rowCount;
        var defaultItems = (options.DefaultItems ?? Array.Empty<string>())
            .Select(i => i.Trim())
            .Where(i => i.Length > 0)
            .ToList();

        if (options.IncludeSampleData && defaultItems.Count == 0)
        {
            defaultItems = new List<string>
            {
                "đơn xin thôi quốc tịch",
                "bản khai lý lịch",
                "CMND",
                "passport",
                "phiếu lý lịch tư pháp",
                "đơn xin xác nhận",
                "thông báo",
                "giấy khai sinh",
                "đơn xin xác nhận thường trú",
                "giấy ủy quyền"
            };
        }

        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("Sheet1");

        ws.Cell("B2").Value = "MỤC LỤC VĂN BẢN";
        ws.Cell("B2").Style.Font.Bold = true;
        ws.Cell("B2").Style.Font.FontSize = 14;

        ws.Cell("B3").Value = $"Hồ sơ số: {dossierNumber}";
        ws.Cell("B3").Style.Font.Bold = true;

        var headers = new[]
        {
            "Số TT",
            "Số, ký hiệu văn bản",
            "Ngày, tháng, văn bản",
            "Tên loại và trích yếu nội dung văn bản",
            "Tác giả văn bản",
            "Tờ số",
            "Ghi chú"
        };

        for (var c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(4, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F3F4F6");
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }

        var itemsSuffix = defaultItems.Count > 0
            ? $" (kèm theo {string.Join(", ", defaultItems)})"
            : string.Empty;

        for (var i = 0; i < targetCount; i++)
        {
            var rowIdx = 5 + i;
            var stt = (i + 1).ToString("D2", CultureInfo.InvariantCulture);

            string honorific = defaultHonorific;
            string personName = string.Empty;

            if (i < seedNames.Count)
            {
                (honorific, personName) = ParseHonorificAndName(seedNames[i], defaultHonorific);
            }
            else if (options.IncludeSampleData)
            {
                var sample = sampleNames[i % sampleNames.Length];
                honorific = sample.Item1;
                personName = sample.Item2;
            }

            var summary = string.IsNullOrWhiteSpace(personName)
                ? $"{prefix} {honorific} {itemsSuffix}".Trim()
                : $"{prefix} {honorific} {personName}{itemsSuffix}";

            ws.Cell(rowIdx, 1).Value = stt;
            ws.Cell(rowIdx, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            if (options.IncludeSampleData)
            {
                ws.Cell(rowIdx, 2).Value = $"{100 + i + 1}/QĐ-CTN";
            }

            if (!string.IsNullOrWhiteSpace(defaultDate))
            {
                ws.Cell(rowIdx, 3).Value = defaultDate;
            }

            ws.Cell(rowIdx, 4).Value = summary;
            ws.Cell(rowIdx, 4).Style.Alignment.WrapText = true;
            ws.Cell(rowIdx, 5).Value = author;

            if (options.IncludeSampleData)
            {
                var startPage = (i * 12) + 1;
                var endPage = startPage + 11;
                ws.Cell(rowIdx, 6).Value = $"{startPage:D2}-{endPage:D2}";
            }

            for (var c = 1; c <= 7; c++)
            {
                ws.Cell(rowIdx, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                ws.Cell(rowIdx, c).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            }
        }

        ws.Column(1).Width = 9;
        ws.Column(2).Width = 20;
        ws.Column(3).Width = 18;
        ws.Column(4).Width = 65;
        ws.Column(5).Width = 24;
        ws.Column(6).Width = 12;
        ws.Column(7).Width = 16;

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        ms.Position = 0;

        var fileName = $"Thoi_quoc_tich_HS{dossierNumber}_{year}.xlsx";
        return await CreateSessionAsync(ms, fileName, cancellationToken).ConfigureAwait(false);
    }

    private static (string Honorific, string Name) ParseHonorificAndName(string rawLine, string defaultHonorific)
    {
        var trimmed = Regex.Replace(rawLine.Trim(), @"\s+", " ");
        var lower = NormalizeKey(trimmed);

        string honorific = defaultHonorific;
        string namePart = trimmed;

        if (lower.StartsWith("ong (ba) ", StringComparison.Ordinal))
        {
            honorific = "ông (bà)";
            namePart = trimmed[9..].Trim();
        }
        else if (lower.StartsWith("ong/ba ", StringComparison.Ordinal))
        {
            honorific = "ông (bà)";
            namePart = trimmed[7..].Trim();
        }
        else if (lower.StartsWith("ong ", StringComparison.Ordinal))
        {
            honorific = "ông";
            namePart = trimmed[4..].Trim();
        }
        else if (lower.StartsWith("ba ", StringComparison.Ordinal))
        {
            honorific = "bà";
            namePart = trimmed[3..].Trim();
        }
        else if (lower.Contains(" thi ", StringComparison.Ordinal) || lower.StartsWith("thi ", StringComparison.Ordinal))
        {
            honorific = "bà";
        }

        return (honorific, namePart.ToUpper(CultureInfo.GetCultureInfo("vi-VN")));
    }

    public SummaryWorkbook? GetSession(Guid sessionId)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            return session;
        }

        return TryRestore(sessionId);
    }

    public IReadOnlyList<SummarySessionInfo> ListSessions()
    {
        _sessions.Values.ToList();

        var uploadsRoot = Path.Combine(_storage.RootPath, "uploads");
        if (!Directory.Exists(uploadsRoot))
        {
            return Array.Empty<SummarySessionInfo>();
        }

        var result = new List<SummarySessionInfo>();

        foreach (var directory in Directory.EnumerateDirectories(uploadsRoot))
        {
            if (!Guid.TryParse(Path.GetFileName(directory), out var sessionId))
            {
                continue;
            }

            var session = GetSession(sessionId);
            if (session is not null)
            {
                result.Add(new SummarySessionInfo(
                    session.SessionId,
                    session.FileName,
                    session.FileSizeBytes,
                    session.CreatedAt,
                    session.Rows.Count));
            }
        }

        return result
            .OrderByDescending(item => item.CreatedAt)
            .Take(20)
            .ToList();
    }

    /// <summary>
    /// Khôi phục phiên từ file upload đã lưu trên đĩa (sống sót F5/mất kết nối/restart API).
    /// </summary>
    private SummaryWorkbook? TryRestore(Guid sessionId)
    {
        try
        {
            var directory = _storage.GetJobUploadDirectory(sessionId);
            var markerPath = Path.Combine(directory, MarkerFileName);
            if (!File.Exists(markerPath))
            {
                return null;
            }

            // Chỉ dọn phiên quá hạn như cũ; phiên còn hạn thì đọc lại từ file.
            var marker = File.ReadAllText(markerPath);
            var createdAt = DateTimeOffset.UtcNow;
            var match = Regex.Match(marker, "\"createdAt\"\\s*:\\s*\"([^\"]+)\"");
            if (match.Success && DateTimeOffset.TryParse(
                    match.Groups[1].Value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var parsed))
            {
                createdAt = parsed;
            }

            var activePath = Path.Combine(_storage.RootPath, ActiveSessionMarker);
            var isPinnedActive = false;
            if (File.Exists(activePath))
            {
                try
                {
                    var activeJson = File.ReadAllText(activePath);
                    isPinnedActive = activeJson.Contains(sessionId.ToString(), StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                    // bỏ qua lỗi đọc marker kiểm tra ghim
                }
            }

            if (!isPinnedActive && createdAt < DateTimeOffset.UtcNow - SessionLifetime)
            {
                // Quá hạn và không phải phiên ghim: xoá cả thư mục và bỏ qua.
                _storage.DeleteDirectory(directory);
                return null;
            }

            var filePath = Directory.EnumerateFiles(directory)
                .FirstOrDefault(path =>
                    path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".xltx", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".xltm", StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return null;
            }

            var fileInfo = new FileInfo(filePath);
            var session = Parse(sessionId, filePath, fileInfo.Name, fileInfo.Length);
            _sessions[sessionId] = session;

            var edits = _sessionEdits.GetOrAdd(sessionId, _ => new ConcurrentDictionary<int, SummaryChange>());
            TryLoadEdits(sessionId, edits);

            return session;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không khôi phục được phiên trích yếu {SessionId}", sessionId);
            return null;
        }
    }

    public SummaryPage GetRows(
        Guid sessionId,
        SummaryScope scope,
        int page,
        int pageSize)
    {
        var session = RequireSession(sessionId);
        var filtered = FilterRows(session.Rows, scope);
        var total = filtered.Count;
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var items = filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new SummaryPage(items, total, page, pageSize);
    }

    public IReadOnlyList<SummaryPreviewRow> Preview(
        Guid sessionId,
        IReadOnlyList<SummaryChange> changes,
        IReadOnlyList<int>? onlyRowNumbers = null)
    {
        var session = RequireSession(sessionId);
        var byRow = session.Rows.ToDictionary(row => row.RowNumber);
        var result = new List<SummaryPreviewRow>();

        var changeMap = changes
            .Where(change => byRow.ContainsKey(change.RowNumber))
            .GroupBy(change => change.RowNumber)
            .ToDictionary(group => group.Key, group => group.Last());

        var allowed = onlyRowNumbers is null || onlyRowNumbers.Count == 0
            ? null
            : onlyRowNumbers.ToHashSet();

        // Xuất toàn bộ luôn chuẩn hoá mọi dòng đăng ký kết hôn, trừ khi người dùng
        // chỉ định "chỉ xử lý dòng đã chọn" thì chỉ quét các dòng đó.
        foreach (var row in session.Rows)
        {
            if (allowed is not null && !allowed.Contains(row.RowNumber))
            {
                continue;
            }

            changeMap.TryGetValue(row.RowNumber, out var change);
            var plan = CreatePlan(row, change, session.Catalog);
            if (plan.SummaryChanged || plan.SheetNumberChanged || plan.DocumentNumberChanged || plan.NumberLabelChanged || plan.DocumentDateChanged)
            {
                result.Add(ToPreview(plan));
                if (result.Count >= MaxPreviewRows)
                {
                    break;
                }
            }
        }

        return result;
    }

    public SummaryFilteredPreview PreviewFiltered(
        Guid sessionId,
        IReadOnlyList<SummaryChange> changes,
        SummaryScope scope)
    {
        var session = RequireSession(sessionId);
        var scopedRows = FilterRows(session.Rows, scope);
        var allowed = scopedRows.Select(row => row.RowNumber).ToHashSet();
        var byRow = session.Rows.ToDictionary(row => row.RowNumber);

        var validChanges = changes.Where(change => byRow.ContainsKey(change.RowNumber)).ToList();
        var changeMap = validChanges
            .GroupBy(change => change.RowNumber)
            .ToDictionary(group => group.Key, group => group.Last());
        var result = new List<SummaryPreviewRow>();
        var ignored = validChanges.Count(change => !allowed.Contains(change.RowNumber));
        var changedRows = 0;
        var normalizedRows = 0;

        foreach (var row in scopedRows)
        {
            changeMap.TryGetValue(row.RowNumber, out var change);
            var plan = CreatePlan(row, change, session.Catalog);

            if (plan.SummaryChanged || plan.SheetNumberChanged || plan.DocumentNumberChanged || plan.NumberLabelChanged || plan.DocumentDateChanged)
            {
                changedRows++;
                if (plan.Normalized)
                {
                    normalizedRows++;
                }

                if (result.Count < MaxPreviewRows)
                {
                    result.Add(ToPreview(plan));
                }
            }
        }

        return new SummaryFilteredPreview(
            scopedRows.Count,
            changedRows,
            ignored,
            result,
            normalizedRows,
            changedRows > result.Count);
    }

    public async Task<SummaryExportResult> ExportAsync(
        Guid sessionId,
        IReadOnlyList<SummaryChange> changes,
        CancellationToken cancellationToken = default,
        string? outputFileName = null,
        IReadOnlyList<int>? onlyRowNumbers = null)
    {
        var session = RequireSession(sessionId);
        var byRow = session.Rows.ToDictionary(row => row.RowNumber);

        var changeMap = changes
            .Where(change => byRow.ContainsKey(change.RowNumber))
            .GroupBy(change => change.RowNumber)
            .ToDictionary(group => group.Key, group => group.Last());
        var allowed = onlyRowNumbers is null || onlyRowNumbers.Count == 0
            ? null
            : onlyRowNumbers.ToHashSet();

        // Xuất toàn bộ: chuẩn hoá mọi dòng đăng ký kết hôn thuộc workbook,
        // trừ khi người dùng chọn "chỉ dòng đã chọn" thì chỉ quét các dòng đó.
        var build = BuildSheetPatches(session, session.Rows, changeMap, allowed);
        var changedRows = build.ChangedRows;
        var normalizedRows = build.NormalizedRows;

        if (build.PatchesBySheet.Count == 0)
        {
            throw new InvalidOperationException(
                "Nội dung đã chọn trùng với trích yếu hiện có, không cần xuất file.");
        }

        var outputDirectory = _storage.GetJobOutputDirectory(sessionId);
        Directory.CreateDirectory(outputDirectory);

        var extension = Path.GetExtension(session.FileName);
        var defaultName = Path.GetFileNameWithoutExtension(session.FileName) + "_trichyeu" + extension;
        var outputName = SanitizeOutputFileName(outputFileName, defaultName, extension);
        var outputPath = _storage.GetUniquePath(outputDirectory, outputName);

        try
        {
            SummaryXlsxPatcher.Apply(
                session.FilePath,
                outputPath,
                build.PatchesBySheet
                    .Select(item => new SummarySheetPatches(item.Key, item.Value))
                    .ToList());

            var content = await File
                .ReadAllBytesAsync(outputPath, cancellationToken)
                .ConfigureAwait(false);

            _logger.LogInformation(
                "Xuất trích yếu {FileName}: {Rows} dòng sửa, {Normalized} dòng chuẩn hoá, {Bytes} byte.",
                session.FileName,
                changedRows.Count,
                normalizedRows,
                content.Length);

            return new SummaryExportResult(
                content,
                Path.GetFileName(outputPath),
                ContentTypeFor(extension),
                changedRows.Count,
                normalizedRows);
        }
        finally
        {
            TryDelete(outputPath);
        }
    }

    public async Task<SummaryFilteredExportResult> ExportFilteredAsync(
        Guid sessionId,
        IReadOnlyList<SummaryChange> changes,
        SummaryScope scope,
        CancellationToken cancellationToken = default,
        string? outputFileName = null)
    {
        var session = RequireSession(sessionId);
        var scopedRows = FilterRows(session.Rows, scope);
        if (scopedRows.Count == 0)
        {
            throw new InvalidOperationException(
                "Phạm vi xuất không có hồ sơ nào. Hãy nới điều kiện lọc trước khi xuất.");
        }

        var allowed = scopedRows.Select(row => row.RowNumber).ToHashSet();
        var byRow = session.Rows.ToDictionary(row => row.RowNumber);

        var validChanges = changes.Where(change => byRow.ContainsKey(change.RowNumber)).ToList();
        var changeMap = validChanges
            .GroupBy(change => change.RowNumber)
            .ToDictionary(group => group.Key, group => group.Last());
        var ignored = validChanges.Count(change => !allowed.Contains(change.RowNumber));

        var build = BuildSheetPatches(session, scopedRows, changeMap, null);
        var changedRows = build.ChangedRows;
        var normalizedRows = build.NormalizedRows;

        var outputDirectory = _storage.GetJobOutputDirectory(sessionId);
        Directory.CreateDirectory(outputDirectory);

        var extension = Path.GetExtension(session.FileName);
        var defaultFilteredName = Path.GetFileNameWithoutExtension(session.FileName)
            + "_loc"
            + ScopeSuffix(scope)
            + extension;
        var outputName = SanitizeOutputFileName(outputFileName, defaultFilteredName, extension);
        var outputPath = _storage.GetUniquePath(outputDirectory, outputName);

        try
        {
            SummaryXlsxPatcher.ApplyFiltered(
                session.FilePath,
                outputPath,
                BuildFilteredSheets(session, build.PatchesBySheet, scopedRows));

            var content = await File
                .ReadAllBytesAsync(outputPath, cancellationToken)
                .ConfigureAwait(false);

            _logger.LogInformation(
                "Xuất bản lọc {FileName}: {Rows} hồ sơ, {Count} dòng sửa, {Normalized} dòng chuẩn hoá, {Ignored} thay đổi ngoài phạm vi, {Bytes} byte.",
                session.FileName,
                scopedRows.Count,
                changedRows.Count,
                normalizedRows,
                ignored,
                content.Length);

            return new SummaryFilteredExportResult(
                content,
                Path.GetFileName(outputPath),
                ContentTypeFor(extension),
                changedRows.Count,
                scopedRows.Count,
                ignored,
                normalizedRows);
        }
        finally
        {
            TryDelete(outputPath);
        }
    }

    /// <summary>
    /// Dựng các ô cần ghi theo sheet nguồn: RowNumber của patch là SỐ DÒNG
    /// EXCEL THẬT trong sheet đó (<see cref="SummaryRow.SourceRowNumber"/>),
    /// chữ ký cột lấy theo nhận diện của từng sheet (các sheet năm có thể lệch
    /// cột so với file nhập). Phiên một sheet thì SourceRowNumber == RowNumber
    /// và cột trùng giá trị cũ nên hành vi không đổi.
    /// </summary>
    private static SummarySheetPatchBuild BuildSheetPatches(
        SummaryWorkbook session,
        IEnumerable<SummaryRow> rows,
        IReadOnlyDictionary<int, SummaryChange> changeMap,
        ISet<int>? allowedRowNumbers)
    {
        var patchesBySheet = new Dictionary<string, List<SummaryCellPatch>>(StringComparer.Ordinal);
        var changedRows = new HashSet<int>();
        var normalizedRows = 0;
        var columnsBySheet = new Dictionary<string, SummarySheetInfo>(StringComparer.Ordinal);

        SummarySheetInfo ColumnsFor(string sheetName)
        {
            if (!columnsBySheet.TryGetValue(sheetName, out var info))
            {
                info = SheetInfoFor(session, sheetName);
                columnsBySheet[sheetName] = info;
            }

            return info;
        }

        void AddPatch(string sheetName, int sourceRowNumber, string column, string text)
        {
            if (!patchesBySheet.TryGetValue(sheetName, out var list))
            {
                list = new List<SummaryCellPatch>();
                patchesBySheet[sheetName] = list;
            }

            list.Add(new SummaryCellPatch(sourceRowNumber, column, text));
        }

        foreach (var row in rows)
        {
            if (allowedRowNumbers is not null && !allowedRowNumbers.Contains(row.RowNumber))
            {
                continue;
            }

            changeMap.TryGetValue(row.RowNumber, out var change);
            var plan = CreatePlan(row, change, session.Catalog);
            var columns = ColumnsFor(row.SheetName);

            if (plan.SummaryChanged)
            {
                AddPatch(row.SheetName, row.SourceRowNumber, columns.SummaryColumn, plan.Summary);
                changedRows.Add(row.RowNumber);
            }

            if (plan.SheetNumberChanged)
            {
                AddPatch(
                    row.SheetName,
                    row.SourceRowNumber,
                    columns.SheetNumberColumn,
                    plan.SheetNumber ?? string.Empty);
                changedRows.Add(row.RowNumber);
            }

            if (plan.DocumentNumberChanged)
            {
                AddPatch(
                    row.SheetName,
                    row.SourceRowNumber,
                    columns.DocumentNumberColumn,
                    plan.DocumentNumber ?? string.Empty);
                changedRows.Add(row.RowNumber);
            }

            if (plan.NumberLabelChanged)
            {
                AddPatch(
                    row.SheetName,
                    row.SourceRowNumber,
                    columns.NumberColumn,
                    plan.NumberLabel ?? string.Empty);
                changedRows.Add(row.RowNumber);
            }

            if (plan.DocumentDateChanged)
            {
                AddPatch(
                    row.SheetName,
                    row.SourceRowNumber,
                    columns.DateColumn,
                    plan.DocumentDate ?? string.Empty);
                changedRows.Add(row.RowNumber);
            }

            if (plan.Normalized)
            {
                normalizedRows++;
            }
        }

        return new SummarySheetPatchBuild(patchesBySheet, changedRows, normalizedRows);
    }

    /// <summary>Danh sách sheet cần lọc cho bản xuất lọc: mỗi sheet giữ dòng tiêu đề + dòng được phép của nó.</summary>
    private static List<SummaryFilteredSheet> BuildFilteredSheets(
        SummaryWorkbook session,
        Dictionary<string, List<SummaryCellPatch>> patchesBySheet,
        IReadOnlyList<SummaryRow> scopedRows)
    {
        var allowedBySheet = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
        foreach (var row in scopedRows)
        {
            if (!allowedBySheet.TryGetValue(row.SheetName, out var rows))
            {
                rows = new HashSet<int>();
                allowedBySheet[row.SheetName] = rows;
            }

            rows.Add(row.SourceRowNumber);
        }

        return allowedBySheet
            .Select(item => new SummaryFilteredSheet(
                item.Key,
                SheetInfoFor(session, item.Key).HeaderRow,
                item.Value,
                patchesBySheet.TryGetValue(item.Key, out var patches)
                    ? patches
                    : Array.Empty<SummaryCellPatch>()))
            .ToList();
    }

    /// <summary>Meta cột của một sheet; không tìm thấy thì dùng meta cấp workbook (phòng hờ).</summary>
    private static SummarySheetInfo SheetInfoFor(SummaryWorkbook session, string sheetName)
    {
        var sheet = session.Sheets.FirstOrDefault(item =>
            string.Equals(item.Name, sheetName, StringComparison.Ordinal));
        if (sheet is not null)
        {
            return sheet;
        }

        return new SummarySheetInfo(
            sheetName,
            null,
            0,
            session.HeaderRow,
            session.SummaryColumn,
            session.SummaryHeader,
            session.SheetNumberColumn,
            session.SheetNumberHeader,
            session.DocumentNumberColumn,
            session.NumberColumn,
            session.DateColumn);
    }

    private sealed record SummarySheetPatchBuild(
        Dictionary<string, List<SummaryCellPatch>> PatchesBySheet,
        HashSet<int> ChangedRows,
        int NormalizedRows);

    public SummaryPrintPreview PreviewPrint(
        Guid sessionId,
        IReadOnlyList<SummaryChange> changes,
        IReadOnlyList<int>? years = null)
    {
        var session = RequireSession(sessionId);
        var built = BuildPrintRows(session, changes, years);

        return new SummaryPrintPreview(
            built.Statuses,
            built.Rows.Count,
            built.Statuses.Any(status => status.HasIssues));
    }

    public async Task<SummaryPrintExportResult> ExportPrintAsync(
        Guid sessionId,
        IReadOnlyList<SummaryChange> changes,
        SummaryPrintOptions options,
        CancellationToken cancellationToken = default)
    {
        if (_printService is null)
        {
            throw new InvalidOperationException(
                "Chức năng xuất bản in chưa được cấu hình trên máy chủ.");
        }

        var session = RequireSession(sessionId);
        var built = BuildPrintRows(session, changes, options.Years);

        if (built.Rows.Count == 0)
        {
            throw new InvalidOperationException(
                "Không có hồ sơ nào trong các năm đã chọn để xuất bản in.");
        }

        if (!options.AllowIncomplete && built.Statuses.Any(status => status.HasIssues))
        {
            throw new InvalidOperationException(BuildPrintIncompleteMessage(built.Statuses));
        }

        var baseName = Path.GetFileNameWithoutExtension(session.FileName) + "_ban_in";
        var request = new SummaryPrintBuildRequest(
            built.Rows,
            built.Statuses.Select(status => status.Year).ToList(),
            options.Mode,
            baseName);

        var result = await _printService
            .BuildAsync(request, cancellationToken)
            .ConfigureAwait(false);

        var warnings = result.Warnings.ToList();
        if (options.AllowIncomplete)
        {
            var issues = built.Statuses.Where(status => status.HasIssues).ToList();
            if (issues.Count > 0)
            {
                warnings.Add(BuildPrintIncompleteMessage(issues));
            }
        }

        var extension = Path.GetExtension(result.FileName);
        var outputName = SanitizeOutputFileName(options.OutputFileName, result.FileName, extension);

        _logger.LogInformation(
            "Xuất bản in {FileName}: {Years} năm, {Rows} hồ sơ, {Changed} dòng sửa, {Normalized} dòng chuẩn hoá, {Bytes} byte.",
            outputName,
            result.Years.Count,
            result.RowCount,
            built.ChangedRows,
            built.NormalizedRows,
            result.Content.Length);

        return new SummaryPrintExportResult(
            result.Content,
            outputName,
            result.ContentType,
            result.RowCount,
            built.ChangedRows,
            built.NormalizedRows,
            result.Years,
            warnings);
    }

    public bool DeleteSession(Guid sessionId)
    {
        _sessionEdits.TryRemove(sessionId, out _);
        lock (_activeSessionLock)
        {
            if (_activeSession?.SessionId == sessionId)
            {
                _activeSession = null;
            }
        }

        if (!_sessions.TryRemove(sessionId, out _))
        {
            return false;
        }

        _storage.DeleteDirectory(_storage.GetJobUploadDirectory(sessionId));
        return true;
    }

    public SummaryActiveSessionInfo? GetActiveSession()
    {
        lock (_activeSessionLock)
        {
            if (_activeSession is not null)
            {
                var current = GetSession(_activeSession.SessionId);
                if (current is not null)
                {
                    return _activeSession;
                }
            }

            // Thử khôi phục từ tệp persistent trên đĩa (sống qua các lần restart service)
            var activePath = Path.Combine(_storage.RootPath, ActiveSessionMarker);
            if (File.Exists(activePath))
            {
                try
                {
                    var json = File.ReadAllText(activePath);
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("sessionId", out var idProp)
                        && Guid.TryParse(idProp.GetString(), out var restoredId))
                    {
                        var session = GetSession(restoredId);
                        if (session is not null)
                        {
                            var fileName = root.TryGetProperty("fileName", out var fn) ? fn.GetString() ?? session.FileName : session.FileName;
                            var uploadedBy = root.TryGetProperty("uploadedBy", out var ub) ? ub.GetString() ?? "Quản trị" : "Quản trị";
                            var uploadedAt = root.TryGetProperty("uploadedAt", out var ua) && DateTimeOffset.TryParse(ua.GetString(), out var dt) ? dt : session.CreatedAt;

                            _activeSession = new SummaryActiveSessionInfo(
                                session.SessionId,
                                fileName,
                                uploadedBy,
                                uploadedAt,
                                session.Rows.Count);

                            return _activeSession;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Không thể đọc marker phiên active từ {Path}", activePath);
                }
            }

            _activeSession = null;
            return null;
        }
    }

    public void SetActiveSession(Guid sessionId, string uploadedBy)
    {
        var session = GetSession(sessionId);
        if (session is null)
        {
            throw new KeyNotFoundException($"Không tìm thấy phiên {sessionId}");
        }

        lock (_activeSessionLock)
        {
            _activeSession = new SummaryActiveSessionInfo(
                session.SessionId,
                session.FileName,
                string.IsNullOrWhiteSpace(uploadedBy) ? "Quản trị" : uploadedBy.Trim(),
                DateTimeOffset.UtcNow,
                session.Rows.Count);

            try
            {
                Directory.CreateDirectory(_storage.RootPath);
                var activePath = Path.Combine(_storage.RootPath, ActiveSessionMarker);
                var json = JsonSerializer.Serialize(new
                {
                    sessionId = _activeSession.SessionId,
                    fileName = _activeSession.FileName,
                    uploadedBy = _activeSession.UploadedBy,
                    uploadedAt = _activeSession.UploadedAt,
                    rowCount = _activeSession.RowCount
                }, JsonOptions);
                File.WriteAllText(activePath, json);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi ghi marker phiên active xuống đĩa");
            }
        }
    }

    public void ClearActiveSession()
    {
        lock (_activeSessionLock)
        {
            _activeSession = null;
            try
            {
                var activePath = Path.Combine(_storage.RootPath, ActiveSessionMarker);
                if (File.Exists(activePath))
                {
                    File.Delete(activePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi xoá marker phiên active trên đĩa");
            }
        }
    }

    private void PersistEdits(Guid sessionId, ConcurrentDictionary<int, SummaryChange> edits)
    {
        try
        {
            var dir = _storage.GetJobUploadDirectory(sessionId);
            Directory.CreateDirectory(dir);
            var editsPath = Path.Combine(dir, "edits.json");
            var json = JsonSerializer.Serialize(edits.Values, JsonOptions);
            File.WriteAllText(editsPath, json);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Lỗi lưu edits.json cho phiên {SessionId}", sessionId);
        }
    }

    private void TryLoadEdits(Guid sessionId, ConcurrentDictionary<int, SummaryChange> edits)
    {
        try
        {
            var dir = _storage.GetJobUploadDirectory(sessionId);
            var editsPath = Path.Combine(dir, "edits.json");
            if (!File.Exists(editsPath)) return;

            var json = File.ReadAllText(editsPath);
            var list = JsonSerializer.Deserialize<List<SummaryChange>>(json, JsonOptions);
            if (list != null)
            {
                foreach (var c in list)
                {
                    edits[c.RowNumber] = c;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Lỗi đọc edits.json cho phiên {SessionId}", sessionId);
        }
    }

    public IReadOnlyDictionary<int, SummaryChange> GetSessionEdits(Guid sessionId)
    {
        var edits = _sessionEdits.GetOrAdd(sessionId, id =>
        {
            var dict = new ConcurrentDictionary<int, SummaryChange>();
            TryLoadEdits(id, dict);
            return dict;
        });

        return edits;
    }

    public void RecordEdit(Guid sessionId, SummaryChange change)
    {
        var edits = _sessionEdits.GetOrAdd(sessionId, id =>
        {
            var dict = new ConcurrentDictionary<int, SummaryChange>();
            TryLoadEdits(id, dict);
            return dict;
        });
        edits[change.RowNumber] = change;
        PersistEdits(sessionId, edits);
    }

    public void RecordBulkEdits(Guid sessionId, IReadOnlyList<SummaryChange> changes)
    {
        var edits = _sessionEdits.GetOrAdd(sessionId, id =>
        {
            var dict = new ConcurrentDictionary<int, SummaryChange>();
            TryLoadEdits(id, dict);
            return dict;
        });
        foreach (var change in changes)
        {
            edits[change.RowNumber] = change;
        }
        PersistEdits(sessionId, edits);
    }

    /// <summary>
    /// Đọc workbook thành phiên trích yếu. Luật chọn sheet của nhà STP (11/11/2026):
    /// dữ liệu 1990–1995 nằm ở sheet "file nhập"; từ 1996 trở đi lấy sheet mang
    /// tên năm (vd "1996", "1997", "1995ok" là năm 1995) — KHÔNG lấy "file nhập"
    /// cho các năm đã có sheet năm riêng. Workbook không có sheet nào mang tên
    /// năm thì giữ nguyên hành vi cũ: đọc một sheet duy nhất.
    /// </summary>
    private SummaryWorkbook Parse(
        Guid sessionId,
        string filePath,
        string fileName,
        long fileSizeBytes)
    {
        FileStorage.SanitizeExcelPackage(filePath);
        using var workbook = new XLWorkbook(filePath);

        var yearSheets = workbook.Worksheets
            .Select(sheet => (Sheet: sheet, Year: TryReadSheetYear(sheet)))
            .Where(item => item.Year.HasValue && !IsMacroPrintSheet(item.Sheet))
            .Select(item => (item.Sheet, Year: item.Year!.Value))
            .ToList();

        if (yearSheets.Count == 0)
        {
            return ParseSingleSheet(sessionId, filePath, fileName, fileSizeBytes, workbook);
        }

        var inputSheet = workbook.Worksheets.FirstOrDefault(sheet =>
            NormalizeKey(sheet.Name) is "file nhap")
            ?? workbook.Worksheets.FirstOrDefault(sheet =>
                string.Equals(sheet.Name, "ML", StringComparison.OrdinalIgnoreCase));

        return ParseMultiSheet(
            sessionId,
            filePath,
            fileName,
            fileSizeBytes,
            workbook,
            inputSheet,
            yearSheets);
    }

    /// <summary>Hành vi cũ: workbook chỉ có một sheet dữ liệu (hoặc không có sheet năm).</summary>
    private SummaryWorkbook ParseSingleSheet(
        Guid sessionId,
        string filePath,
        string fileName,
        long fileSizeBytes,
        XLWorkbook workbook)
    {
        var (sheet, headerRow, summaryColumn, summaryHeader) = FindSummarySheet(workbook);

        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? headerRow;
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? summaryColumn;
        var summaryColumnLetter = sheet.Column(summaryColumn).ColumnLetter();

        var numberColumn = DetectNumberColumn(sheet, headerRow, lastRow);
        var (documentNumberColumn, hasDedicatedDocNumHeader) = DetectDocumentNumberColumn(sheet, headerRow, lastColumn);
        var dateColumn = DetectDateColumn(sheet, headerRow, lastColumn, summaryColumn);
        var sheetNumberColumn = DetectSheetNumberColumn(
            sheet,
            headerRow,
            lastRow,
            lastColumn,
            summaryColumn,
            dateColumn);
        var documentCodeColumn = DetectDocumentCodeColumn(
            sheet,
            headerRow,
            lastColumn,
            summaryColumn,
            dateColumn,
            sheetNumberColumn);
        var sheetNumberHeader = sheet.Cell(headerRow, sheetNumberColumn).GetString().Trim();
        var headerCatalog = ExtractHeaderCatalog(sheet, headerRow, summaryColumn, lastColumn);
        var initialDocumentNumber = ExtractLeadingDossierNumber(sheet, headerRow);
        var rawRows = ReadRawRows(
            sheet,
            headerRow,
            lastRow,
            summaryColumn,
            numberColumn,
            documentNumberColumn,
            hasDedicatedDocNumHeader,
            sheetNumberColumn,
            dateColumn,
            documentCodeColumn,
            initialDocumentNumber);

        var observed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in rawRows)
        {
            var group = SplitTrailingGroup(raw.Text);
            if (group is null)
            {
                continue;
            }

            var candidateItems = SplitItems(group.Value.Inside);
            if (!LooksLikeDocumentList(candidateItems, headerCatalog))
            {
                continue;
            }

            foreach (var item in candidateItems)
            {
                observed[item] = observed.GetValueOrDefault(item) + 1;
            }
        }

        var dictionaryEntries = _catalogDictionary?.GetActive() ?? Array.Empty<CatalogEntry>();
        var catalog = MergeCatalog(headerCatalog, observed, DefaultCatalog, dictionaryEntries);
        var catalogMeta = BuildCatalogMeta(catalog, observed, dictionaryEntries);
        var rows = rawRows
            .Select(raw => CreateSummaryRow(
                sheet.Name,
                raw.RowNumber,
                raw.RowNumber,
                raw.Year,
                raw,
                catalog))
            .ToList();

        _logger.LogInformation(
            "Đọc trích yếu {FileName}: sheet {Sheet}, {Rows} hồ sơ, {Catalog} loại giấy tờ.",
            fileName,
            sheet.Name,
            rows.Count,
            catalog.Count);

        return new SummaryWorkbook
        {
            SessionId = sessionId,
            FilePath = filePath,
            FileName = fileName,
            FileSizeBytes = fileSizeBytes,
            SheetName = sheet.Name,
            HeaderRow = headerRow,
            SummaryColumn = summaryColumnLetter,
            SummaryHeader = summaryHeader,
            SheetNumberColumn = sheet.Column(sheetNumberColumn).ColumnLetter(),
            SheetNumberHeader = sheetNumberHeader,
            DocumentNumberColumn = sheet.Column(documentNumberColumn).ColumnLetter(),
            NumberColumn = sheet.Column(numberColumn).ColumnLetter(),
            DateColumn = sheet.Column(dateColumn).ColumnLetter(),
            Catalog = catalog,
            CatalogMeta = catalogMeta,
            Sheets = new[]
            {
                new SummarySheetInfo(
                    sheet.Name,
                    null,
                    rows.Count,
                    headerRow,
                    summaryColumnLetter,
                    summaryHeader,
                    sheet.Column(sheetNumberColumn).ColumnLetter(),
                    sheetNumberHeader,
                    sheet.Column(documentNumberColumn).ColumnLetter(),
                    sheet.Column(numberColumn).ColumnLetter(),
                    sheet.Column(dateColumn).ColumnLetter())
            },
            Rows = rows,
            Years = rows
                .Where(row => row.Year.HasValue)
                .GroupBy(row => row.Year!.Value)
                .Select(group => new SummaryYearCount(group.Key, group.Count()))
                .OrderBy(item => item.Year)
                .ToList(),
            Types = rows
                .Where(row => !string.IsNullOrWhiteSpace(row.Type))
                .GroupBy(row => row.Type!, StringComparer.CurrentCultureIgnoreCase)
                .Select(group => new SummaryTypeCount(group.Key, group.Count()))
                .OrderByDescending(item => item.Count)
                .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            ExistingListCount = rows.Count(row => row.HasDocumentList),
            BrokenSummaryCount = rows.Count(row => row.IsBrokenSummary),
            FormulaSummaryCount = rows.Count(row => row.HasFormula),
            MissingSheetNumberCount = rows.Count(row => string.IsNullOrWhiteSpace(row.SheetNumber)),
            MissingDocumentNumberCount = rows.Count(row => string.IsNullOrWhiteSpace(row.DocumentNumber)),
            MissingNumberCount = rows.Count(row => string.IsNullOrWhiteSpace(row.NumberLabel)),
            NormalizableCount = rows.Count(row => row.NeedsNormalization)
        };
    }

    /// <summary>
    /// Workbook có sheet mang tên năm: ghép nhiều sheet thành một phiên.
    /// Thứ tự: các dòng giữ lại của "file nhập" trước, rồi từng sheet năm theo
    /// năm tăng dần. Sheet năm ép mọi dòng của nó về đúng năm của sheet; file
    /// nhập chỉ giữ dòng không có năm hoặc năm CHƯA được sheet năm nào phủ
    /// (1997 rác bị loại khi có sheet "1997"; 1990–1994 giữ nguyên; 1995 bị
    /// "1995ok" phủ thì loại). Sheet năm trống không phủ năm gì.
    /// </summary>
    private SummaryWorkbook ParseMultiSheet(
        Guid sessionId,
        string filePath,
        string fileName,
        long fileSizeBytes,
        XLWorkbook workbook,
        IXLWorksheet? inputSheet,
        List<(IXLWorksheet Sheet, int Year)> yearSheets)
    {
        var inputRead = inputSheet is null ? null : ReadSummarySheet(inputSheet, null);
        var yearReads = yearSheets
            .Select(item => (Read: ReadSummarySheet(item.Sheet, item.Year), item.Year))
            // Sheet tên năm chỉ được phủ năm của nó khi sheet có ÍT NHẤT MỘT dòng
            // trích yếu không rỗng (sheet "1991" rác chỉ có vài ô rải rác không
            // phải dữ liệu → không được xoá dòng 1991 của file nhập).
            .Where(item => item.Read.RawRows.Any(row => row.Text.Length > 0))
            .OrderBy(item => item.Year)
            .ToList();

        if (yearReads.Count == 0)
        {
            // Không sheet năm nào có dòng dữ liệu (sheet tên năm rác): rơi về
            // hành vi một sheet cũ, giữ nguyên cách đánh số dòng như trước.
            return ParseSingleSheet(sessionId, filePath, fileName, fileSizeBytes, workbook);
        }

        var coveredYears = yearReads.Select(item => item.Year).ToHashSet();
        var keptInputRows = inputRead is null
            ? new List<RawRow>()
            : inputRead.RawRows
                .Where(row => !row.Year.HasValue || !coveredYears.Contains(row.Year.Value))
                .ToList();

        var ordered = new List<(SheetRead Sheet, IReadOnlyList<RawRow> Rows)>();
        if (inputRead is not null && keptInputRows.Count > 0)
        {
            ordered.Add((inputRead, keptInputRows));
        }

        foreach (var item in yearReads)
        {
            ordered.Add((item.Read, item.Read.RawRows));
        }

        if (ordered.Count == 0)
        {
            // Không đọc được dòng dữ liệu nào từ mọi sheet — rơi về hành vi cũ
            // để báo lỗi workbook như trước thay vì trả phiên rỗng.
            return ParseSingleSheet(sessionId, filePath, fileName, fileSizeBytes, workbook);
        }

        var headerCatalog = new List<string>();
        var observed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (sheetRead, sheetRows) in ordered)
        {
            headerCatalog.AddRange(sheetRead.HeaderCatalog);

            foreach (var raw in sheetRows)
            {
                var group = SplitTrailingGroup(raw.Text);
                if (group is null)
                {
                    continue;
                }

                var candidateItems = SplitItems(group.Value.Inside);
                if (!LooksLikeDocumentList(candidateItems, headerCatalog))
                {
                    continue;
                }

                foreach (var item in candidateItems)
                {
                    observed[item] = observed.GetValueOrDefault(item) + 1;
                }
            }
        }

        var dictionaryEntries = _catalogDictionary?.GetActive() ?? Array.Empty<CatalogEntry>();
        var catalog = MergeCatalog(headerCatalog, observed, DefaultCatalog, dictionaryEntries);
        var catalogMeta = BuildCatalogMeta(catalog, observed, dictionaryEntries);

        var rows = new List<SummaryRow>();
        var sheets = new List<SummarySheetInfo>();
        var rowNumber = 0;
        foreach (var (sheetRead, sheetRows) in ordered)
        {
            sheets.Add(new SummarySheetInfo(
                sheetRead.Name,
                sheetRead.Year,
                sheetRows.Count,
                sheetRead.HeaderRow,
                sheetRead.SummaryColumn,
                sheetRead.SummaryHeader,
                sheetRead.SheetNumberColumn,
                sheetRead.SheetNumberHeader,
                sheetRead.DocumentNumberColumn,
                sheetRead.NumberColumn,
                sheetRead.DateColumn));

            foreach (var raw in sheetRows)
            {
                rowNumber++;
                rows.Add(CreateSummaryRow(
                    sheetRead.Name,
                    rowNumber,
                    raw.RowNumber,
                    sheetRead.Year ?? raw.Year,
                    raw,
                    catalog));
            }
        }

        var primary = ordered[0].Sheet;
        _logger.LogInformation(
            "Đọc trích yếu {FileName}: {SheetCount} sheet ({SheetNames}), {Rows} hồ sơ, {Catalog} loại giấy tờ.",
            fileName,
            sheets.Count,
            string.Join(", ", sheets.Select(item => item.Name)),
            rows.Count,
            catalog.Count);

        return new SummaryWorkbook
        {
            SessionId = sessionId,
            FilePath = filePath,
            FileName = fileName,
            FileSizeBytes = fileSizeBytes,
            SheetName = primary.Name,
            HeaderRow = primary.HeaderRow,
            SummaryColumn = primary.SummaryColumn,
            SummaryHeader = primary.SummaryHeader,
            SheetNumberColumn = primary.SheetNumberColumn,
            SheetNumberHeader = primary.SheetNumberHeader,
            DocumentNumberColumn = primary.DocumentNumberColumn,
            NumberColumn = primary.NumberColumn,
            DateColumn = primary.DateColumn,
            Catalog = catalog,
            CatalogMeta = catalogMeta,
            Sheets = sheets,
            Rows = rows,
            Years = rows
                .Where(row => row.Year.HasValue)
                .GroupBy(row => row.Year!.Value)
                .Select(group => new SummaryYearCount(group.Key, group.Count()))
                .OrderBy(item => item.Year)
                .ToList(),
            Types = rows
                .Where(row => !string.IsNullOrWhiteSpace(row.Type))
                .GroupBy(row => row.Type!, StringComparer.CurrentCultureIgnoreCase)
                .Select(group => new SummaryTypeCount(group.Key, group.Count()))
                .OrderByDescending(item => item.Count)
                .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            ExistingListCount = rows.Count(row => row.HasDocumentList),
            BrokenSummaryCount = rows.Count(row => row.IsBrokenSummary),
            FormulaSummaryCount = rows.Count(row => row.HasFormula),
            MissingSheetNumberCount = rows.Count(row => string.IsNullOrWhiteSpace(row.SheetNumber)),
            MissingDocumentNumberCount = rows.Count(row => string.IsNullOrWhiteSpace(row.DocumentNumber)),
            MissingNumberCount = rows.Count(row => string.IsNullOrWhiteSpace(row.NumberLabel)),
            NormalizableCount = rows.Count(row => row.NeedsNormalization)
        };
    }

    /// <summary>Dữ liệu một sheet đã đọc xong (cột nhận diện theo từng sheet riêng).</summary>
    private sealed record SheetRead(
        string Name,
        int? Year,
        int HeaderRow,
        string SummaryColumn,
        string? SummaryHeader,
        string SheetNumberColumn,
        string? SheetNumberHeader,
        string DocumentNumberColumn,
        string NumberColumn,
        string DateColumn,
        List<string> HeaderCatalog,
        List<RawRow> RawRows);

    private static SheetRead ReadSummarySheet(IXLWorksheet sheet, int? year)
    {
        var (headerRow, summaryColumn, summaryHeader) = ResolveSheetHeader(sheet);

        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? headerRow;
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? summaryColumn;

        var numberColumn = DetectNumberColumn(sheet, headerRow, lastRow);
        var (documentNumberColumn, hasDedicatedDocNumHeader) = DetectDocumentNumberColumn(sheet, headerRow, lastColumn);
        var dateColumn = DetectDateColumn(sheet, headerRow, lastColumn, summaryColumn);
        var sheetNumberColumn = DetectSheetNumberColumn(
            sheet,
            headerRow,
            lastRow,
            lastColumn,
            summaryColumn,
            dateColumn);
        var documentCodeColumn = DetectDocumentCodeColumn(
            sheet,
            headerRow,
            lastColumn,
            summaryColumn,
            dateColumn,
            sheetNumberColumn);
        var sheetNumberHeader = sheet.Cell(headerRow, sheetNumberColumn).GetString().Trim();

        if (year.HasValue)
        {
            // Quy ước cột CỐ ĐỊNH của sheet năm (phòng STP 11/11/2026 — tiêu đề
            // cột trong bảng bị sai nên KHÔNG được tin): B=hồ sơ số, D=trích
            // yếu, E=thời gian tài liệu, F=ghi chú (bỏ), G=số tờ. Cột A và C
            // của sheet năm là dữ liệu phụ, không dùng.
            numberColumn = 2;
            documentNumberColumn = 2;
            hasDedicatedDocNumHeader = true;
            dateColumn = 5;
            sheetNumberColumn = 7;
            documentCodeColumn = 0;
            summaryColumn = 4;
            sheetNumberHeader = sheet.Cell(headerRow, sheetNumberColumn).GetString().Trim();
        }

        var headerCatalog = ExtractHeaderCatalog(sheet, headerRow, summaryColumn, lastColumn);
        var initialDocumentNumber = ExtractLeadingDossierNumber(sheet, headerRow);
        var rawRows = ReadRawRows(
            sheet,
            headerRow,
            lastRow,
            summaryColumn,
            numberColumn,
            documentNumberColumn,
            hasDedicatedDocNumHeader,
            sheetNumberColumn,
            dateColumn,
            documentCodeColumn,
            initialDocumentNumber);

        return new SheetRead(
            sheet.Name,
            year,
            headerRow,
            sheet.Column(summaryColumn).ColumnLetter(),
            summaryHeader,
            sheet.Column(sheetNumberColumn).ColumnLetter(),
            sheetNumberHeader,
            sheet.Column(documentNumberColumn).ColumnLetter(),
            sheet.Column(numberColumn).ColumnLetter(),
            sheet.Column(dateColumn).ColumnLetter(),
            headerCatalog,
            rawRows);
    }

    private static (int HeaderRow, int SummaryColumn, string? Header) ResolveSheetHeader(
        IXLWorksheet sheet)
    {
        var found = FindSummaryHeader(sheet);
        if (found is not null)
        {
            return (found.Value.Row, found.Value.Column, found.Value.Header);
        }

        return (1, 4, sheet.Cell(1, 4).GetString());
    }

    /// <summary>
    /// Tên sheet bắt đầu bằng năm 4 chữ số (vd "1997", "1995ok") → năm dữ liệu
    /// của sheet; null nếu không phải sheet năm.
    /// </summary>
    private static int? TryReadSheetYear(IXLWorksheet sheet)
    {
        var match = Regex.Match(
            sheet.Name.Trim(),
            @"^(19\d{2}|20\d{2})",
            RegexOptions.CultureInvariant);
        if (!match.Success || !int.TryParse(match.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var year))
        {
            return null;
        }

        return year is >= MinArchiveYear and <= MaxArchiveYear ? year : null;
    }

    /// <summary>Sheet in hàng loạt do macro sinh ra (ô K1 chứa dấu hiệu nhận dạng).</summary>
    private static bool IsMacroPrintSheet(IXLWorksheet sheet) =>
        string.Equals(
            sheet.Cell("K1").GetString().Trim(),
            "BANG_IN_HANG_LOAT",
            StringComparison.Ordinal);

    private static SummaryRow CreateSummaryRow(
        string sheetName,
        int rowNumber,
        int sourceRowNumber,
        int? year,
        RawRow raw,
        IReadOnlyList<string> catalog)
    {
        var (baseSummary, items, hasDocumentList, hasKemTheo) = ParseSummary(raw.Text, catalog);
        var isBroken = LooksLikeBrokenSummary(raw.Text);
        var needsNormalization = MarriageSummaryNormalizer.NeedsNormalization(raw.Text);
        var normalizedSummary = needsNormalization
            ? MarriageSummaryNormalizer.NormalizeIfNeeded(raw.Text)
            : raw.Text;
        var normalizedBaseSummary = needsNormalization
            ? NormalizeBaseSummary(normalizedSummary, hasDocumentList)
            : baseSummary;

        return new SummaryRow
        {
            RowNumber = rowNumber,
            SheetName = sheetName,
            SourceRowNumber = sourceRowNumber,
            Year = year,
            Number = ParseNumberLabel(raw.NumberLabel),
            NumberLabel = raw.NumberLabel,
            DocumentNumber = raw.DocumentNumber,
            SheetNumber = raw.SheetNumber,
            DocumentDate = raw.DocumentDate,
            DocumentCode = raw.DocumentCode,
            OriginalSummary = raw.Text,
            BaseSummary = baseSummary,
            Items = items,
            HasDocumentList = hasDocumentList,
            HasKemTheo = hasKemTheo,
            HasFormula = raw.HasFormula,
            IsBrokenSummary = isBroken,
            NeedsNormalization = needsNormalization,
            NormalizedSummary = normalizedSummary,
            NormalizedBaseSummary = normalizedBaseSummary,
            Group = raw.Group,
            Type = !string.IsNullOrWhiteSpace(raw.Type)
                ? raw.Type
                : MarriageSummaryNormalizer.IsMarriageRegistration(raw.Text)
                    ? "Đăng ký kết hôn"
                    : IsNationalityRenunciation(raw.Text)
                        ? "Thôi quốc tịch Việt Nam"
                        : IsNationalityAcquisition(raw.Text)
                            ? "Nhập quốc tịch Việt Nam"
                            : IsCivilStatusCorrection(raw.Text)
                                ? "Cải chính hộ tịch"
                                : null
        };
    }

    public static bool IsNationalityRenunciation(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var norm = NormalizeKey(text);
        return norm.Contains("thoi quoc tich", StringComparison.Ordinal);
    }

    public static bool IsNationalityAcquisition(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var norm = NormalizeKey(text);
        return norm.Contains("nhap quoc tich", StringComparison.Ordinal);
    }

    /// <summary>
    /// Nhận diện hồ sơ thay đổi, cải chính hộ tịch qua trích yếu nội dung văn bản.
    /// </summary>
    public static bool IsCivilStatusCorrection(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var norm = NormalizeKey(text);
        var hasCorrectionAction = norm.Contains("thay doi") || norm.Contains("dieu chinh") || norm.Contains("cai chinh");
        return hasCorrectionAction;
    }

    /// <summary>
    /// Trích xuất số hồ sơ ở dòng đầu file/tiêu đề phân đoạn (ví dụ: "Hồ sơ số: 1321").
    /// </summary>
    private static string? ExtractLeadingDossierNumber(IXLWorksheet sheet, int headerRow)
    {
        var scanRowLimit = Math.Max(1, headerRow);
        var scanColLimit = Math.Min(10, sheet.LastColumnUsed()?.ColumnNumber() ?? 10);
        for (var r = 1; r <= scanRowLimit; r++)
        {
            for (var c = 1; c <= scanColLimit; c++)
            {
                var text = sheet.Cell(r, c).GetString();
                if (string.IsNullOrWhiteSpace(text)) continue;
                var match = Regex.Match(text, @"(?:hồ\s*sơ\s*số|hồ\s*sơ|hs)\s*[:\s-]*\s*([0-9a-zA-Z_\.\-\/]+)", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    return match.Groups[1].Value.Trim();
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Chọn sheet dữ liệu để bổ sung trích yếu. Quy tắc của người dùng: chỉ lấy
    /// sheet "file nhập" (không lấy "file dán" hay sheet in theo năm). Nếu file
    /// không có sheet "file nhập" thì ưu tiên "ML", sau đó lấy sheet đầu tiên
    /// theo thứ tự trong workbook có tiêu đề "Trích yếu nội dung".
    /// </summary>
    private static (IXLWorksheet Sheet, int HeaderRow, int SummaryColumn, string? Header) FindSummarySheet(
        XLWorkbook workbook)
    {
        var sheets = workbook.Worksheets.ToList();
        var preferred = sheets.FirstOrDefault(sheet =>
            NormalizeKey(sheet.Name) is "file nhap")
            ?? sheets.FirstOrDefault(sheet =>
                string.Equals(sheet.Name, "ML", StringComparison.OrdinalIgnoreCase));

        var candidates = preferred is null
            ? sheets
            : new[] { preferred }.Concat(sheets.Where(sheet => !ReferenceEquals(sheet, preferred)));

        foreach (var sheet in candidates)
        {
            if (IsYearPrintSheet(sheet))
            {
                continue;
            }

            var header = FindSummaryHeader(sheet);
            if (header is not null)
            {
                return (sheet, header.Value.Row, header.Value.Column, header.Value.Header);
            }
        }

        if (preferred is not null)
        {
            return (preferred, 1, 4, preferred.Cell(1, 4).GetString());
        }

        throw new InvalidDataException(
            "Không tìm thấy sheet ML hoặc cột có tiêu đề 'Trích yếu nội dung' trong workbook.");
    }

    private static (int Row, int Column, string Header)? FindSummaryHeader(IXLWorksheet sheet)
    {
        var lastRow = Math.Min(sheet.LastRowUsed()?.RowNumber() ?? 0, 20);
        var lastColumn = Math.Min(sheet.LastColumnUsed()?.ColumnNumber() ?? 0, 80);

        for (var row = 1; row <= lastRow; row++)
        {
            for (var column = 1; column <= lastColumn; column++)
            {
                var text = sheet.Cell(row, column).GetString();
                if (IsSummaryHeader(text))
                {
                    return (row, column, text.Trim());
                }
            }
        }

        return null;
    }

    /// <summary>Sheet in năm do macro sinh ra hoặc sheet chỉ có tên năm.</summary>
    private static bool IsYearPrintSheet(IXLWorksheet sheet)
    {
        if (Regex.IsMatch(sheet.Name.Trim(), @"^\d{4}\s*$", RegexOptions.CultureInvariant))
        {
            return true;
        }

        return string.Equals(
            sheet.Cell("K1").GetString().Trim(),
            "BANG_IN_HANG_LOAT",
            StringComparison.Ordinal);
    }

    private static int DetectNumberColumn(IXLWorksheet sheet, int headerRow, int lastRow)
    {
        // 1. Ưu tiên kiểm tra tiêu đề các cột 1, 2, 3 tại dòng header
        var lastCol = Math.Min(3, sheet.LastColumnUsed()?.ColumnNumber() ?? 3);
        for (var col = 1; col <= lastCol; col++)
        {
            var header = NormalizeKey(sheet.Cell(headerRow, col).GetString());
            if (header is "so tt" or "stt" or "tt" or "so thu tu")
            {
                return col;
            }
        }

        // 2. Nếu không có tiêu đề rõ ràng, đếm số lượng ô có dữ liệu dạng số
        var aCount = 0;
        var bCount = 0;
        var cCount = 0;
        var sampleEnd = Math.Min(lastRow, 400);

        for (var row = headerRow + 1; row <= sampleEnd; row++)
        {
            if (LooksLikeRowNumber(sheet.Cell(row, 1).GetString())) aCount++;
            if (LooksLikeRowNumber(sheet.Cell(row, 2).GetString())) bCount++;
            if (LooksLikeRowNumber(sheet.Cell(row, 3).GetString())) cCount++;
        }

        if (aCount > 0 && aCount >= bCount && aCount >= cCount)
        {
            return 1;
        }

        return bCount >= cCount ? 2 : 3;
    }

    private static bool LooksLikeRowNumber(string text)
    {
        var trimmed = text.Trim();
        return int.TryParse(trimmed, out _) || Regex.IsMatch(trimmed, @"^\d+[a-zA-Z]?$");
    }

    private static (int Column, bool HasDedicatedHeader) DetectDocumentNumberColumn(
        IXLWorksheet sheet,
        int headerRow,
        int lastColumn)
    {
        for (var column = 1; column <= lastColumn; column++)
        {
            var header = NormalizeKey(sheet.Cell(headerRow, column).GetString());
            if (header.Contains("ho so so", StringComparison.Ordinal)
                || header.Contains("so ho so", StringComparison.Ordinal))
            {
                return (column, true);
            }
        }

        return (Math.Min(3, Math.Max(1, lastColumn)), false);
    }

    /// <summary>
    /// Nhận diện cột "số tờ" bằng dữ liệu thực tế (khoảng trang dạng 01-20),
    /// không chỉ dựa vào tiêu đề vì nhiều file đặt tiêu đề lệch cột.
    /// </summary>
    private static int DetectSheetNumberColumn(
        IXLWorksheet sheet,
        int headerRow,
        int lastRow,
        int lastColumn,
        int summaryColumn,
        int dateColumn)
    {
        // Cột ngày chứa khoảng ngày dạng "06/01/1990-22/01/1990" và cột trích
        // yếu chứa "(Tờ số 01 - 20)" — cả hai đều giống khoảng trang nhưng không
        // phải số tờ, nên không được xét khi tìm cột số tờ (thường là G).
        var (bestColumn, _, _) = FindPageRangeColumn(
            sheet,
            headerRow,
            Math.Min(lastRow, headerRow + 600),
            lastColumn,
            summaryColumn,
            dateColumn);

        if (bestColumn > 0)
        {
            return bestColumn;
        }

        return lastColumn >= 7 ? 7 : Math.Max(1, lastColumn);
    }

    /// <summary>
    /// Tìm cột có nhiều giá trị giống khoảng trang (01-20) nhất.
    /// Các cột bị loại (cột trích yếu, cột ngày) luôn bị bỏ qua.
    /// </summary>
    private static (int Column, int RangeCount, int TextCount) FindPageRangeColumn(
        IXLWorksheet sheet,
        int headerRow,
        int sampleEnd,
        int lastColumn,
        params int[] excludedColumns)
    {
        var bestColumn = 0;
        var bestScore = int.MinValue;
        var bestRangeCount = 0;
        var bestTextCount = 0;

        for (var column = 1; column <= lastColumn; column++)
        {
            if (excludedColumns.Contains(column))
            {
                continue;
            }

            var rangeCount = 0;
            var textCount = 0;

            for (var row = headerRow + 1; row <= sampleEnd; row++)
            {
                var value = sheet.Cell(row, column).GetString().Trim();
                if (value.Length == 0)
                {
                    continue;
                }

                if (Regex.IsMatch(value, @"\d\s*[-–—]\s*\d", RegexOptions.CultureInvariant))
                {
                    rangeCount++;
                }
                else if (value.Any(char.IsLetter) || value.Contains('/'))
                {
                    textCount++;
                }
            }

            var header = NormalizeKey(sheet.Cell(headerRow, column).GetString());
            var headerScore = header.Contains("so to", StringComparison.Ordinal)
                              || header.Contains("so trang", StringComparison.Ordinal)
                ? 1
                : 0;

            // Cột số tờ phải có khoảng trang thật trong dữ liệu. Tiêu đề
            // "Số tờ" dễ gây nhầm (ở file DK cột F mang ký hiệu QĐ), nên
            // không chấp nhận cột chỉ dựa vào tiêu đề.
            if (rangeCount == 0)
            {
                continue;
            }

            var score = (rangeCount * 10) + (headerScore * 5) - (textCount * 3);
            if (score > bestScore)
            {
                bestScore = score;
                bestColumn = column;
                bestRangeCount = rangeCount;
                bestTextCount = textCount;
            }
        }

        return (bestColumn, bestRangeCount, bestTextCount);
    }

    /// <summary>
    /// Nhận diện cột ngày văn bản. Ưu tiên tiêu đề "thời gian tài liệu"/"ngày";
    /// nếu không có thì lấy cột ngay sau cột trích yếu (thường là E).
    /// </summary>
    private static int DetectDateColumn(
        IXLWorksheet sheet,
        int headerRow,
        int lastColumn,
        int summaryColumn)
    {
        for (var column = 1; column <= lastColumn; column++)
        {
            if (column == summaryColumn)
            {
                continue;
            }

            var header = NormalizeKey(sheet.Cell(headerRow, column).GetString());
            var headerClean = Regex.Replace(header, @"[^\w\s]", " ");
            headerClean = Regex.Replace(headerClean, @"\s+", " ").Trim();

            if (headerClean.Contains("thoi gian tai lieu", StringComparison.Ordinal)
                || headerClean.Contains("ngay thang", StringComparison.Ordinal)
                || headerClean.Contains("ngay van ban", StringComparison.Ordinal)
                || headerClean.Contains("ngay ban hanh", StringComparison.Ordinal)
                || headerClean.Contains("thoi gian", StringComparison.Ordinal)
                || headerClean == "ngay"
                || (headerClean.Contains("ngay") && (headerClean.Contains("thang") || headerClean.Contains("van ban"))))
            {
                return column;
            }
        }

        return summaryColumn + 1 <= lastColumn ? summaryColumn + 1 : summaryColumn;
    }

    /// <summary>
    /// Nhận diện cột số ký hiệu văn bản. Ưu tiên tiêu đề "số ký hiệu"; nếu không có
    /// thì lấy cột ngay sau cột ngày (thường là F), trừ khi đó là cột số tờ.
    /// </summary>
    private static int DetectDocumentCodeColumn(
        IXLWorksheet sheet,
        int headerRow,
        int lastColumn,
        int summaryColumn,
        int dateColumn,
        int sheetNumberColumn)
    {
        for (var column = 1; column <= lastColumn; column++)
        {
            if (column == summaryColumn || column == dateColumn || column == sheetNumberColumn)
            {
                continue;
            }

            var header = NormalizeKey(sheet.Cell(headerRow, column).GetString());
            if (header.Contains("so ky hieu", StringComparison.Ordinal)
                || header.Contains("ky hieu van ban", StringComparison.Ordinal))
            {
                return column;
            }
        }

        var fallback = dateColumn + 1;
        return fallback <= lastColumn && fallback != sheetNumberColumn && fallback != summaryColumn
            ? fallback
            : 0;
    }

    private static List<string> ExtractHeaderCatalog(
        IXLWorksheet sheet,
        int headerRow,
        int summaryColumn,
        int lastColumn)
    {
        var best = new List<string>();
        var bestScore = -1;
        var lastRow = Math.Min(sheet.LastRowUsed()?.RowNumber() ?? headerRow, headerRow + 6);

        for (var row = headerRow; row <= lastRow; row++)
        {
            var values = new List<string>();
            var keywordHits = 0;
            for (var column = summaryColumn + 1; column <= lastColumn; column++)
            {
                var cell = sheet.Cell(row, column);
                if (cell.IsEmpty() || cell.HasFormula)
                {
                    continue;
                }

                var text = cell.GetString().Trim();
                if (!LooksLikeCatalogValue(text))
                {
                    continue;
                }

                values.Add(text);
                if (ContainsDocumentKeyword(NormalizeKey(text)))
                {
                    keywordHits++;
                }
            }

            // Ưu tiên hàng có nhiều từ khoá giấy tờ thật (bỏ hàng dữ liệu toàn TRUE/FALSE).
            var score = keywordHits * 100 + values.Count;
            if (keywordHits > 0 && score > bestScore)
            {
                bestScore = score;
                best = values;
            }
        }

        return best;
    }

    private static bool LooksLikeCatalogValue(string text)
    {
        if (text.Length is < 2 or > 180)
        {
            return false;
        }

        if (text.StartsWith('=') || text.StartsWith('*') || text.StartsWith('#'))
        {
            return false;
        }

        // Không phải tên giấy tờ: giá trị boolean/thùng, ngày tháng, số, quyết định.
        if (text.Equals("TRUE", StringComparison.OrdinalIgnoreCase)
            || text.Equals("FALSE", StringComparison.OrdinalIgnoreCase)
            || text.Equals("0", StringComparison.Ordinal)
            || text.Equals("1", StringComparison.Ordinal))
        {
            return false;
        }

        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            || DateTime.TryParse(text, CultureInfo.GetCultureInfo("vi-VN"), DateTimeStyles.None, out _))
        {
            return false;
        }

        if (Regex.IsMatch(text, @"^\d+([./-]\d+)*$", RegexOptions.CultureInvariant))
        {
            return false;
        }

        if (Regex.IsMatch(text, @"Q[DĐ]\b", RegexOptions.IgnoreCase)
            || text.Contains("/UBT", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (Regex.IsMatch(text, @"^NĂM\s+\d{4}", RegexOptions.IgnoreCase)
            || Regex.IsMatch(text, @"^[IVXLC]+\.\s")
            || text.Contains("Trích yếu", StringComparison.CurrentCultureIgnoreCase)
            || text.Contains("Chọn", StringComparison.CurrentCultureIgnoreCase)
            || text.Contains("STT", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Đọc ô số tờ. Ở sheet "file nhập", cột ghi chú (G) chứa giá trị mà
    /// Excel/WPS đã tự tính thành ngày từ "01-24" thành 01/01/2024
    /// (serial 45292). Hiển thị lại dạng "MM-yy" ("01-24") thay vì số serial
    /// để người dùng đọc được số tờ.
    /// </summary>
    private static string ReadSheetNumber(IXLCell cell)
    {
        if (cell.DataType == XLDataType.DateTime)
        {
            return cell.GetDateTime().ToString("MM-yy", CultureInfo.InvariantCulture);
        }

        if (cell.DataType == XLDataType.Number)
        {
            var serial = cell.GetDouble();
            // Serial của ngày 01/01 các năm 19xx/20xx (ví dụ 45292 = 2024).
            if (serial is >= 10000 and <= 50000)
            {
                return DateTime.FromOADate(serial).ToString("MM-yy", CultureInfo.InvariantCulture);
            }
        }

        return cell.GetString().Trim();
    }

    private static List<RawRow> ReadRawRows(
        IXLWorksheet sheet,
        int headerRow,
        int lastRow,
        int summaryColumn,
        int numberColumn,
        int documentNumberColumn,
        bool hasDedicatedDocNumHeader,
        int sheetNumberColumn,
        int dateColumn,
        int documentCodeColumn,
        string? initialDocumentNumber = null)
    {
        var rows = new List<RawRow>();
        string? currentGroup = null;
        string? currentType = null;
        int? currentYear = null;
        string? currentDocumentNumber = initialDocumentNumber;

        for (var rowNumber = headerRow + 1; rowNumber <= lastRow; rowNumber++)
        {
            // Quét kiểm tra xem dòng có phải là dòng phân đoạn hồ sơ mới hoặc tiêu đề mục lục
            var maxCol = Math.Min(12, sheet.LastColumnUsed()?.ColumnNumber() ?? 12);
            for (var col = 1; col <= maxCol; col++)
            {
                var cellVal = sheet.Cell(rowNumber, col).GetString().Trim();
                if (cellVal.Length > 0)
                {
                    var hsMatch = Regex.Match(cellVal, @"hồ\s*sơ\s*số[:\s]+([0-9a-zA-Z_\.\-\/]+)", RegexOptions.IgnoreCase);
                    if (hsMatch.Success)
                    {
                        currentDocumentNumber = hsMatch.Groups[1].Value.Trim();
                    }
                }
            }

            var cell1 = NormalizeKey(sheet.Cell(rowNumber, 1).GetString());
            var cell2 = NormalizeKey(sheet.Cell(rowNumber, 2).GetString());
            var summaryCell = sheet.Cell(rowNumber, summaryColumn);
            var text = summaryCell.GetString().Trim();
            var normSummary = NormalizeKey(text);

            if (cell1.Contains("muc luc van ban") || cell2.Contains("muc luc van ban")
                || cell1.Contains("ho so so") || cell2.Contains("ho so so")
                || normSummary.Contains("muc luc van ban"))
            {
                // Dòng tiêu đề mục lục hoặc dòng phân tách hồ sơ
                continue;
            }

            var numberLabel = sheet.Cell(rowNumber, numberColumn).GetString().Trim();
            var documentNumber = hasDedicatedDocNumHeader
                ? sheet.Cell(rowNumber, documentNumberColumn).GetString().Trim()
                : (currentDocumentNumber ?? string.Empty);

            var sheetNumber = ReadSheetNumber(sheet.Cell(rowNumber, sheetNumberColumn));
            var documentDate = ReadDateText(sheet.Cell(rowNumber, dateColumn));
            var documentCode = documentCodeColumn > 0
                ? sheet.Cell(rowNumber, documentCodeColumn).GetString().Trim()
                : string.Empty;
            var hasFormula = summaryCell.HasFormula;

            if (hasFormula && text.Length == 0)
            {
                text = "=" + summaryCell.FormulaA1;
            }

            // Bỏ qua dòng lặp lại tiêu đề cột (vd: "Số TT", "Tên loại và trích yếu")
            if (LooksLikeColumnHeader(text) || LooksLikeColumnHeader(numberLabel))
            {
                continue;
            }

            if (numberLabel.Length == 0)
            {
                if (text.Length == 0)
                {
                    // Dòng chỉ còn dữ liệu ở cột hồ sơ số/số tờ vẫn được giữ
                    // để người dùng bổ sung trích yếu hoặc số còn thiếu.
                    if (documentNumber.Length == 0 && sheetNumber.Length == 0)
                    {
                        continue;
                    }
                }
                else
                {
                    var markerYear = TryReadYearMarker(text);
                    if (markerYear.HasValue)
                    {
                        currentYear = markerYear;
                        continue;
                    }

                    if (Regex.IsMatch(text, @"^[IVXLC]+\.\s"))
                    {
                        currentGroup = text;
                        continue;
                    }

                    if (text.StartsWith('*'))
                    {
                        currentType = text.TrimStart('*', ' ').Trim();
                        continue;
                    }

                    if (LooksLikeColumnHeader(text))
                    {
                        continue;
                    }
                }
            }

            var summaryYear = TryReadSummaryYear(text);
            var dateYear = ReadYear(sheet.Cell(rowNumber, dateColumn));
            if (!dateYear.HasValue && summaryYear.HasValue)
            {
                documentDate = RepairDateYear(documentDate, summaryYear);
            }

            if (sheetNumber.Length == 0)
            {
                var summaryRange = TryExtractSheetNumberFromSummary(text);
                if (summaryRange.Length > 0)
                {
                    sheetNumber = summaryRange;
                }
            }

            var year = dateYear ?? summaryYear ?? currentYear;
            if (year.HasValue)
            {
                currentYear = year;
            }

            rows.Add(new RawRow(
                rowNumber,
                year,
                numberLabel,
                documentNumber,
                sheetNumber,
                documentDate,
                documentCode,
                text,
                hasFormula,
                currentGroup,
                currentType));
        }

        return rows;
    }

    private static bool LooksLikeColumnHeader(string text)
    {
        var key = NormalizeKey(text);
        return key is "hop so"
            or "ho so so"
            or "so ho so"
            or "trich yeu noi dung"
            or "thoi gian tai lieu"
            or "so to"
            or "so trang"
            or "ghi chu"
            or "so ky hieu"
            or "stt"
            or "so tt"
            or "tac gia van ban"
            or "ngay thang van ban"
            || key.Contains("trich yeu noi dung")
            || key.Contains("ten loai va trich yeu")
            || key.Contains("muc luc van ban");
    }

    /// <summary>
    /// Đọc ngày văn bản từ ô Excel và chuẩn hoá về dd/MM/yyyy khi nhận diện được.
    /// Giữ nguyên chuỗi gốc nếu không phải ngày để người dùng còn thấy dữ liệu lạ.
    /// </summary>
    private static string ReadDateText(IXLCell cell)
    {
        if (cell.IsEmpty())
        {
            return string.Empty;
        }

        try
        {
            if (cell.DataType == XLDataType.DateTime)
            {
                return cell.GetDateTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }

            if (cell.DataType == XLDataType.Number)
            {
                var serial = cell.GetDouble();
                if (serial is > 1 and < 2_958_466
                    && (LooksLikeDateNumber(serial) || LooksLikeDateFormat(cell.Style.DateFormat.Format)))
                {
                    return DateTime.FromOADate(serial)
                        .ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                }
            }

            var text = cell.GetString().Trim();
            if (text.Length == 0)
            {
                return string.Empty;
            }

            if (DateTime.TryParse(
                    text,
                    CultureInfo.GetCultureInfo("vi-VN"),
                    DateTimeStyles.None,
                    out var viDate))
            {
                return viDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }

            if (DateTime.TryParse(
                    text,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var invariantDate))
            {
                return invariantDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }

            return text;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool LooksLikeDateNumber(double serial) => serial is > 20_000 and < 80_000;

    private static bool LooksLikeDateFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return false;
        }

        var cleaned = Regex.Replace(format, @"""[^""]*""|\[[^\]]*\]", string.Empty);
        return cleaned.IndexOfAny(new[] { 'd', 'm', 'y', 'D', 'M', 'Y' }) >= 0;
    }

    private static int? ReadYear(IXLCell cell)
    {
        if (cell.IsEmpty())
        {
            return null;
        }

        if (cell.DataType == XLDataType.DateTime)
        {
            return IsPlausibleArchiveYear(cell.GetDateTime().Year)
                ? cell.GetDateTime().Year
                : null;
        }

        if (cell.DataType == XLDataType.Number)
        {
            var serial = cell.GetDouble();
            if (serial is > 1 and < 2_958_466)
            {
                var year = DateTime.FromOADate(serial).Year;
                return IsPlausibleArchiveYear(year) ? year : null;
            }
        }

        var text = cell.GetString().Trim();
        if (text.Length >= 4
            && int.TryParse(text.AsSpan(0, 4), out var leadingYear)
            && IsPlausibleArchiveYear(leadingYear))
        {
            return leadingYear;
        }

        if (DateTime.TryParse(
                text,
                CultureInfo.GetCultureInfo("vi-VN"),
                DateTimeStyles.None,
                out var date))
        {
            return IsPlausibleArchiveYear(date.Year) ? date.Year : null;
        }

        return null;
    }

    private static bool IsPlausibleArchiveYear(int year) =>
        year is >= MinArchiveYear and <= MaxArchiveYear;

    /// <summary>
    /// Đọc năm từ trích yếu dạng "Năm 2001". Dùng để sửa các dòng bị gõ sai năm
    /// trong cột ngày (ví dụ 05/02/2201 nhưng trích yếu ghi Năm 2001).
    /// </summary>
    private static int? TryReadSummaryYear(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var key = NormalizeKey(text);
        var match = SummaryYearRegex.Match(key);
        if (match.Success
            && int.TryParse(match.Groups[1].Value, out var year)
            && IsPlausibleArchiveYear(year))
        {
            return year;
        }

        return null;
    }

    /// <summary>Đọc năm từ dòng tiêu đề nhóm "NĂM 1990".</summary>
    private static int? TryReadYearMarker(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var match = Regex.Match(
            NormalizeKey(text),
            @"^nam\s+(\d{4})\b",
            RegexOptions.CultureInvariant);
        if (match.Success
            && int.TryParse(match.Groups[1].Value, out var year)
            && IsPlausibleArchiveYear(year))
        {
            return year;
        }

        return null;
    }

    /// <summary>
    /// Sửa phần năm bị gõ thiếu/thừa trong chuỗi ngày (05/02/2201, 26/09/202,
    /// 12/05/014) bằng năm lấy từ trích yếu cùng dòng. Chỉ thay khi năm hiện tại
    /// không hợp lệ và năm thay thế hợp lệ, giữ nguyên ngày/tháng.
    /// </summary>
    private static string RepairDateYear(string dateText, int? summaryYear)
    {
        if (string.IsNullOrWhiteSpace(dateText) || summaryYear is null)
        {
            return dateText;
        }

        var match = Regex.Match(
            dateText.Trim(),
            @"^(?<d>\d{1,2})/(?<m>\d{1,2})/(?<y>\d{1,4})$",
            RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            return dateText;
        }

        if (!int.TryParse(match.Groups["y"].Value, out var year)
            || IsPlausibleArchiveYear(year))
        {
            return dateText;
        }

        var repaired = $"{match.Groups["d"].Value}/{match.Groups["m"].Value}/{summaryYear.Value}";
        if (!DateTime.TryParseExact(
                repaired,
                "dd/MM/yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _))
        {
            return dateText;
        }

        return repaired;
    }

    /// <summary>
    /// Trích khoảng trang từ trích yếu "(Tờ số 01 - 20)" cho các hồ sơ tổng hợp
    /// không có cột số tờ riêng.
    /// </summary>
    private static string TryExtractSheetNumberFromSummary(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var match = SummarySheetNumberRegex.Match(NormalizeKey(text));
        if (!match.Success)
        {
            return string.Empty;
        }

        return $"{match.Groups[1].Value}-{match.Groups[2].Value}";
    }

    /// <summary>
    /// Hồ sơ tổng hợp dạng "HS 36" không có số ký hiệu văn bản riêng, nên không
    /// tính là thiếu số ký hiệu khi kiểm tra mức sẵn sàng in.
    /// </summary>
    private static bool IsAggregateDocumentNumber(string? documentNumber)
    {
        if (string.IsNullOrWhiteSpace(documentNumber))
        {
            return false;
        }

        return Regex.IsMatch(
            documentNumber.Trim(),
            @"^HS\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static List<string> MergeCatalog(
        IReadOnlyList<string> headerCatalog,
        IReadOnlyDictionary<string, int> observed,
        IReadOnlyList<string> defaults,
        IReadOnlyList<CatalogEntry>? dictionaryEntries = null)
    {
        // Chọn dạng hiển thị có dấu cho mỗi khoá không dấu. Nhờ vậy tiêu đề cột
        // kiểu "phieu de xuat" vẫn hiện đúng "phiếu đề xuất" trong danh mục.
        var canonical = new Dictionary<string, string>(StringComparer.Ordinal);

        void Consider(string value)
        {
            var trimmed = Regex.Replace(value.Trim(), @"\s+", " ");
            var key = NormalizeKey(trimmed);
            if (key.Length == 0)
            {
                return;
            }

            if (!canonical.TryGetValue(key, out var existing))
            {
                canonical[key] = trimmed;
                return;
            }

            if (HasDiacritics(trimmed) && !HasDiacritics(existing))
            {
                canonical[key] = trimmed;
            }
        }

        foreach (var item in headerCatalog)
        {
            Consider(item);
        }

        foreach (var item in observed.Keys)
        {
            Consider(item);
        }

        foreach (var item in defaults)
        {
            Consider(item);
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(string value)
        {
            var key = NormalizeKey(value);
            if (key.Length == 0 || !seen.Add(key))
            {
                return;
            }

            result.Add(canonical.TryGetValue(key, out var display) ? display : value.Trim());
        }

        foreach (var item in headerCatalog)
        {
            // Tiêu đề in sẵn trong sheet — luôn giữ, không tính vào mức 200.
            Add(item);
        }

        // Mục người dùng tự lưu (database) — chỉ đứng sau tiêu đề sheet,
        // sắp theo tần suất "hay gặp nhất" rồi thời gian gần dùng.
        if (dictionaryEntries is { Count: > 0 })
        {
            foreach (var entry in dictionaryEntries
                         .OrderByDescending(entry => entry.UsageCount)
                         .ThenByDescending(entry => entry.LastUsedAt))
            {
                Consider(entry.DisplayName);
                Add(entry.DisplayName);
            }
        }

        foreach (var item in observed
                     .OrderByDescending(pair => pair.Value)
                     .ThenBy(pair => pair.Key, StringComparer.CurrentCultureIgnoreCase))
        {
            Consider(item.Key);
            Add(item.Key);
        }

        foreach (var item in defaults)
        {
            Consider(item);
            Add(item);
        }

        // Mức 200 trước đây cắt cả mục người dùng; giờ chỉ trần tổng để hiển thị
        // hợp lý — header + mục user không bao giờ bị văng khỏi danh mục.
        if (result.Count > 400)
        {
            result.RemoveRange(400, result.Count - 400);
        }

        return result;
    }

    /// <summary>
    /// Dựng meta tần suất + nguồn cho từng mục của danh mục phiên hiện tại —
    /// dùng cho badge "×N" và nhóm "Đã lưu của người dùng" trong UI.
    /// </summary>
    private static List<SummaryCatalogMeta> BuildCatalogMeta(
        IReadOnlyList<string> catalog,
        IReadOnlyDictionary<string, int> observed,
        IReadOnlyList<CatalogEntry>? dictionaryEntries)
    {
        var meta = new List<SummaryCatalogMeta>(catalog.Count);
        var byKey = new Dictionary<string, CatalogEntry>(StringComparer.Ordinal);
        if (dictionaryEntries is { Count: > 0 })
        {
            foreach (var entry in dictionaryEntries)
            {
                byKey[entry.NormalizedKey] = entry;
            }
        }

        foreach (var item in catalog)
        {
            var key = NormalizeKey(item);
            var usage = 0;
            foreach (var raw in observed)
            {
                if (string.Equals(NormalizeKey(raw.Key), key, StringComparison.Ordinal))
                {
                    usage = Math.Max(usage, raw.Value);
                }
            }

            var source = usage > 0 ? "file" : "default";

            if (byKey.TryGetValue(key, out var entry))
            {
                // Usage thực từ data học được → đồng tài sản; номинал file nhỏ hơn thì
                // lấy giá trị lớn hơn để badge phản ánh tần suất tổng.
                usage = Math.Max(usage, entry.UsageCount);
                source = entry.Source == CatalogEntrySource.User ? "user" : "learned";
            }

            meta.Add(new SummaryCatalogMeta(item, usage, source));
        }

        return meta;
    }

    private static bool HasDiacritics(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        foreach (var character in decomposed)
        {
            if (character is 'đ' or 'Đ'
                || CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                return true;
            }
        }

        return false;
    }

    private static (string Base, List<string> Items, bool HasList, bool HasKemTheo) ParseSummary(
        string text,
        IReadOnlyList<string> catalog)
    {
        var trimmed = text.TrimEnd();
        var group = SplitTrailingGroup(trimmed);
        if (group is null)
        {
            return (trimmed, new List<string>(), false, false);
        }

        var hasKemTheo = StartsWithKemTheo(group.Value.Inside);
        var items = SplitItems(group.Value.Inside);
        if (!LooksLikeDocumentList(items, catalog))
        {
            return (trimmed, new List<string>(), false, false);
        }

        return (trimmed[..group.Value.OpenIndex].TrimEnd(), items, true, hasKemTheo);
    }

    /// <summary>
    /// Bỏ danh mục giấy tờ ở cuối câu đã chuẩn hoá để lấy phần tiền tố. Cách này
    /// giữ đúng các trường hợp câu gốc kết thúc bằng "của" ngay trước danh mục.
    /// </summary>
    private static string NormalizeBaseSummary(string normalizedSummary, bool hasDocumentList)
    {
        if (!hasDocumentList)
        {
            return normalizedSummary;
        }

        var trimmed = normalizedSummary.TrimEnd();
        var group = SplitTrailingGroup(trimmed);
        return group is null
            ? normalizedSummary
            : trimmed[..group.Value.OpenIndex].TrimEnd();
    }

    private static (int OpenIndex, string Inside)? SplitTrailingGroup(string text)
    {
        if (!text.EndsWith(')'))
        {
            return null;
        }

        var depth = 0;
        var openIndex = -1;

        for (var index = text.Length - 1; index >= 0; index--)
        {
            if (text[index] == ')')
            {
                depth++;
            }
            else if (text[index] == '(')
            {
                depth--;
                if (depth == 0)
                {
                    openIndex = index;
                    break;
                }
            }
        }

        if (openIndex < 0)
        {
            return null;
        }

        var inside = text[(openIndex + 1)..^1];
        if (inside.Contains('(') || inside.Contains(')'))
        {
            return null;
        }

        return (openIndex, inside);
    }

    private static bool StartsWithKemTheo(string inside) =>
        Regex.IsMatch(inside, @"^\s*kèm\s+theo(?:\s*[:\-])?(?:\s+|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string StripKemTheoPrefix(string text)
    {
        var collapsed = Regex.Replace(text.Trim(), @"\s+", " ");
        return Regex.Replace(
            collapsed,
            @"^(?:kèm\s+theo(?:\s*[:\-])?(?:\s+|$))+",
            string.Empty,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Trim();
    }

    private static List<string> SplitItems(string inside) =>
        StripKemTheoPrefix(inside)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(StripKemTheoPrefix)
            .Where(item => item.Length > 0)
            .ToList();

    private static bool LooksLikeDocumentList(
        IReadOnlyList<string> items,
        IReadOnlyList<string> catalog)
    {
        if (items.Count == 0)
        {
            return false;
        }

        var keys = items.Select(NormalizeKey).ToHashSet(StringComparer.Ordinal);
        if (catalog.Any(item => keys.Contains(NormalizeKey(item))))
        {
            return true;
        }

        if (items.Any(ContainsDocumentKeyword))
        {
            return true;
        }

        return items.Count >= 2 && items.All(item => !LooksLikeProperName(item));
    }

    private static bool ContainsDocumentKeyword(string item)
    {
        var key = NormalizeKey(item);
        return DocumentKeywords.Any(keyword => key.Contains(keyword, StringComparison.Ordinal));
    }

    private static bool LooksLikeProperName(string item)
    {
        var words = item.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return false;
        }

        return words.All(word => char.IsUpper(word[0]));
    }

    private static bool IsSummaryHeader(string text) =>
        NormalizeKey(text).Contains("trich yeu", StringComparison.Ordinal);

    private static bool LooksLikeBrokenSummary(string text) =>
        text.Contains("#REF!", StringComparison.OrdinalIgnoreCase)
        || text.StartsWith("=\"", StringComparison.Ordinal);

    private static string NormalizeKey(string value) => CatalogKey.Normalize(value);

    private static string BuildSummary(
        SummaryRow row,
        IReadOnlyList<string> requestedItems,
        IReadOnlyList<string> catalog)
    {
        var items = NormalizeItems(requestedItems, catalog);

        if (items.Count == 0)
        {
            return row.HasDocumentList ? row.BaseSummary : row.OriginalSummary;
        }

        var baseText = row.BaseSummary.TrimEnd();
        var list = string.Join(", ", items);
        var useKemTheo = row.HasKemTheo
            || IsNationalityRenunciation(baseText)
            || IsNationalityRenunciation(row.OriginalSummary);
        var parenContent = useKemTheo ? $"kèm theo {list}" : list;

        if (baseText.Length == 0)
        {
            return "(" + parenContent + ")";
        }

        // Giữ đúng kiểu nối của dòng gốc: có dòng đặt " (" và có dòng đặt "(".
        var separator = " ";
        if (row.HasDocumentList)
        {
            var original = row.OriginalSummary.TrimEnd();
            var openIndex = original.LastIndexOf('(');
            if (openIndex > 0 && !char.IsWhiteSpace(original[openIndex - 1]))
            {
                separator = string.Empty;
            }
        }

        return baseText + separator + "(" + parenContent + ")";
    }

    private static PrintRowsResult BuildPrintRows(
        SummaryWorkbook session,
        IReadOnlyList<SummaryChange> changes,
        IReadOnlyList<int>? years)
    {
        var byRow = session.Rows.ToDictionary(row => row.RowNumber);

        var changeMap = changes
            .Where(change => byRow.ContainsKey(change.RowNumber))
            .GroupBy(change => change.RowNumber)
            .ToDictionary(group => group.Key, group => group.Last());
        var yearFilter = years is { Count: > 0 } ? years.ToHashSet() : null;

        var rows = new List<SummaryPrintRow>();
        var changedRows = new HashSet<int>();
        var normalizedRows = 0;

        foreach (var row in session.Rows)
        {
            if (!row.Year.HasValue)
            {
                continue;
            }

            if (yearFilter is not null && !yearFilter.Contains(row.Year.Value))
            {
                continue;
            }

            changeMap.TryGetValue(row.RowNumber, out var change);
            var plan = CreatePlan(row, change, session.Catalog);

            if (plan.SummaryChanged
                || plan.SheetNumberChanged
                || plan.DocumentNumberChanged
                || plan.NumberLabelChanged
                || plan.DocumentDateChanged)
            {
                changedRows.Add(row.RowNumber);
            }

            if (plan.Normalized)
            {
                normalizedRows++;
            }

            rows.Add(new SummaryPrintRow(
                row.Year.Value,
                plan.NumberLabel ?? string.Empty,
                plan.DocumentNumber ?? string.Empty,
                plan.Summary,
                plan.DocumentDate ?? row.DocumentDate,
                row.DocumentCode,
                SanitizeSheetNumberForPrint(plan.SheetNumber),
                string.Empty,
                row.OriginalSummary,
                IsAggregateDocumentNumber(plan.DocumentNumber)));
        }

        var statuses = rows
            .GroupBy(row => row.Year)
            .OrderBy(group => group.Key)
            .Select(group =>
            {
                var total = group.Count();
                var missingNumber = group.Count(row => string.IsNullOrWhiteSpace(row.NumberLabel));
                var missingDocumentCode = group.Count(row =>
                    !row.IsAggregate && string.IsNullOrWhiteSpace(row.DocumentCode));
                var missingDate = group.Count(row => string.IsNullOrWhiteSpace(row.Date));
                var missingSheetNumber = group.Count(row => string.IsNullOrWhiteSpace(row.SheetNumber));
                var missingSummary = group.Count(row => string.IsNullOrWhiteSpace(row.Summary));
                var ready = group.Count(row =>
                    !string.IsNullOrWhiteSpace(row.NumberLabel)
                    && (row.IsAggregate || !string.IsNullOrWhiteSpace(row.DocumentCode))
                    && !string.IsNullOrWhiteSpace(row.Date)
                    && !string.IsNullOrWhiteSpace(row.SheetNumber)
                    && !string.IsNullOrWhiteSpace(row.Summary));

                return new SummaryPrintYearStatus(
                    group.Key,
                    total,
                    ready,
                    missingNumber,
                    missingDocumentCode,
                    missingDate,
                    missingSheetNumber,
                    missingSummary);
            })
            .ToList();

        return new PrintRowsResult(rows, statuses, changedRows.Count, normalizedRows);
    }

    private static string BuildPrintIncompleteMessage(
        IReadOnlyList<SummaryPrintYearStatus> statuses)
    {
        var details = statuses
            .Where(status => status.HasIssues)
            .Select(status =>
            {
                var parts = new List<string>();
                if (status.MissingNumber > 0)
                {
                    parts.Add($"{status.MissingNumber} thiếu số hồ sơ");
                }

                if (status.MissingDocumentCode > 0)
                {
                    parts.Add($"{status.MissingDocumentCode} thiếu số ký hiệu");
                }

                if (status.MissingDate > 0)
                {
                    parts.Add($"{status.MissingDate} thiếu ngày");
                }

                if (status.MissingSheetNumber > 0)
                {
                    parts.Add($"{status.MissingSheetNumber} thiếu số tờ");
                }

                if (status.MissingSummary > 0)
                {
                    parts.Add($"{status.MissingSummary} thiếu trích yếu");
                }

                return $"năm {status.Year}: {string.Join(", ", parts)}";
            })
            .ToList();

        return "Chưa đủ dữ liệu để in: "
            + string.Join("; ", details)
            + ". Hãy bổ sung hoặc chọn “Vẫn xuất dù còn thiếu”.";
    }

    /// <summary>
    /// Chỉ giữ giá trị giống khoảng trang thật (1-2000). Các serial Excel như
    /// 43831 hoặc số năm như 2201 bị loại để không in sai vào cột "Tờ số".
    /// </summary>
    private static string SanitizeSheetNumberForPrint(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var text = Regex.Replace(value.Trim(), @"\s*[-–—]\s*", "-");
        var range = Regex.Match(text, @"^(\d{1,4})-(\d{1,4})$");
        if (range.Success
            && IsPlausiblePageRange(range.Groups[1].Value, range.Groups[2].Value))
        {
            return text;
        }

        if (Regex.IsMatch(text, @"^\d{1,4}$")
            && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page)
            && page is >= 1 and <= 2000)
        {
            return text;
        }

        var embedded = Regex.Match(text, @"(\d{1,4})\s*-\s*(\d{1,4})");
        if (embedded.Success
            && IsPlausiblePageRange(embedded.Groups[1].Value, embedded.Groups[2].Value))
        {
            return $"{embedded.Groups[1].Value}-{embedded.Groups[2].Value}";
        }

        return string.Empty;
    }

    private static bool IsPlausiblePageRange(string fromText, string toText)
    {
        return int.TryParse(fromText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var from)
            && int.TryParse(toText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var to)
            && from is >= 1 and <= 2000
            && to is >= 1 and <= 2000
            && to >= from;
    }

    private static SummaryPlan CreatePlan(
        SummaryRow row,
        SummaryChange? change,
        IReadOnlyList<string> catalog)
    {
        string summary;
        if (change?.SummaryText is not null)
        {
            summary = Regex.Replace(
                change.SummaryText.Trim(),
                @"\(\s*(?:kèm\s+theo(?:\s*[:\-])?(?:\s+|$)){2,}",
                "(kèm theo ",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        else if (change is not null
                 && change.Items.Count == 0
                 && (change.SheetNumber is not null || change.DocumentNumber is not null || change.NumberLabel is not null || change.DocumentDate is not null))
        {
            // Chỉ cập nhật số tờ / ngày tháng: giữ nguyên trích yếu, tránh vô tình xoá danh mục giấy tờ.
            summary = row.OriginalSummary;
        }
        else if (change is not null)
        {
            summary = BuildSummary(row, change.Items, catalog);
        }
        else
        {
            summary = row.OriginalSummary;
        }

        var normalized = MarriageSummaryNormalizer.NeedsNormalization(summary);
        summary = MarriageSummaryNormalizer.NormalizeIfNeeded(summary);
        var summaryChanged = !string.Equals(
            summary,
            row.OriginalSummary,
            StringComparison.Ordinal);

        var sheetNumber = row.SheetNumber;
        var sheetNumberChanged = false;
        if (change?.SheetNumber is not null)
        {
            sheetNumber = change.SheetNumber.Trim();
            sheetNumberChanged = !string.Equals(
                sheetNumber,
                row.SheetNumber,
                StringComparison.Ordinal);
        }

        var documentNumber = row.DocumentNumber;
        var documentNumberChanged = false;
        if (change?.DocumentNumber is not null)
        {
            documentNumber = change.DocumentNumber.Trim();
            documentNumberChanged = !string.Equals(
                documentNumber,
                row.DocumentNumber,
                StringComparison.Ordinal);
        }

        var numberLabel = row.NumberLabel;
        var numberLabelChanged = false;
        if (change?.NumberLabel is not null)
        {
            numberLabel = change.NumberLabel.Trim();
            numberLabelChanged = !string.Equals(
                numberLabel,
                row.NumberLabel,
                StringComparison.Ordinal);
        }

        var documentDate = row.DocumentDate;
        var documentDateChanged = false;
        if (change?.DocumentDate is not null)
        {
            documentDate = change.DocumentDate.Trim();
            documentDateChanged = !string.Equals(
                documentDate,
                row.DocumentDate,
                StringComparison.Ordinal);
        }

        return new SummaryPlan(
            row,
            summary,
            sheetNumber,
            summaryChanged,
            sheetNumberChanged,
            normalized && summaryChanged,
            documentNumber,
            documentNumberChanged,
            numberLabel,
            numberLabelChanged,
            documentDate,
            documentDateChanged);
    }

    private static SummaryPreviewRow ToPreview(SummaryPlan plan) =>
        new(
            plan.Row.RowNumber,
            plan.Summary,
            plan.SummaryChanged || plan.SheetNumberChanged || plan.DocumentNumberChanged || plan.NumberLabelChanged || plan.DocumentDateChanged,
            plan.Row.OriginalSummary,
            plan.SheetNumber,
            plan.Row.SheetNumber,
            plan.SummaryChanged,
            plan.SheetNumberChanged,
            plan.DocumentNumber,
            plan.Row.DocumentNumber,
            plan.DocumentNumberChanged,
            plan.NumberLabel,
            plan.Row.NumberLabel,
            plan.NumberLabelChanged,
            plan.Row.SheetName,
            plan.Row.SourceRowNumber,
            plan.DocumentDate,
            plan.Row.DocumentDate,
            plan.DocumentDateChanged);

    private static List<string> NormalizeItems(
        IReadOnlyList<string> requestedItems,
        IReadOnlyList<string> catalog)
    {
        var catalogOrder = new Dictionary<string, int>(StringComparer.Ordinal);
        var catalogDisplay = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < catalog.Count; index++)
        {
            var key = NormalizeKey(catalog[index]);
            catalogOrder.TryAdd(key, index);
            catalogDisplay.TryAdd(key, catalog[index]);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var unique = new List<(string Value, int Index, int Order)>();

        foreach (var requested in requestedItems)
        {
            var value = StripKemTheoPrefix(requested);
            if (value.Length == 0)
            {
                continue;
            }

            var key = NormalizeKey(value);
            if (key.Length == 0 || !seen.Add(key))
            {
                continue;
            }

            var display = catalogDisplay.TryGetValue(key, out var canonical) ? canonical : value;
            unique.Add((display, unique.Count, catalogOrder.GetValueOrDefault(key, int.MaxValue)));
        }

        return unique
            .OrderBy(item => item.Order)
            .ThenBy(item => item.Index)
            .Select(item => item.Value)
            .ToList();
    }

    private static List<SummaryRow> FilterRows(
        IReadOnlyList<SummaryRow> rows,
        SummaryScope scope)
    {
        IEnumerable<SummaryRow> query = rows;

        if (scope.Year.HasValue)
        {
            query = query.Where(row => row.Year == scope.Year.Value);
        }

        if (scope.YearFrom.HasValue)
        {
            query = query.Where(row => row.Year.HasValue && row.Year.Value >= scope.YearFrom.Value);
        }

        if (scope.YearTo.HasValue)
        {
            query = query.Where(row => row.Year.HasValue && row.Year.Value <= scope.YearTo.Value);
        }


        if (scope.OnlyMissingSheetNumber)
        {
            query = query.Where(row => string.IsNullOrWhiteSpace(row.SheetNumber));
        }

        if (scope.OnlyMissingDocumentNumber)
        {
            query = query.Where(row => string.IsNullOrWhiteSpace(row.DocumentNumber));
        }

        if (scope.OnlyMissingNumber)
        {
            query = query.Where(row => string.IsNullOrWhiteSpace(row.NumberLabel));
        }

        if (scope.OnlyNeedsNormalization)
        {
            query = query.Where(row => row.NeedsNormalization);
        }

        if (!string.IsNullOrWhiteSpace(scope.Type))
        {
            query = query.Where(row =>
                string.Equals(row.Type, scope.Type.Trim(), StringComparison.CurrentCultureIgnoreCase));
        }

        if (scope.OnlyExisting)
        {
            query = query.Where(row => row.HasDocumentList);
        }

        if (!string.IsNullOrWhiteSpace(scope.Search))
        {
            var term = scope.Search.Trim();
            query = query.Where(row =>
                row.NumberLabel.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || row.DocumentNumber.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || row.SheetNumber.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || row.OriginalSummary.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || row.NormalizedSummary.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || row.Items.Any(item =>
                    item.Contains(term, StringComparison.CurrentCultureIgnoreCase))
                || (row.Type?.Contains(term, StringComparison.CurrentCultureIgnoreCase) ?? false)
                || (row.Group?.Contains(term, StringComparison.CurrentCultureIgnoreCase) ?? false));
        }

        switch (scope.NumberMode)
        {
            case SummaryNumberMode.Range:
                if (scope.NumberFrom.HasValue || scope.NumberTo.HasValue)
                {
                    var list = query.ToList();
                    var preferSeq = ShouldPreferSequentialNumber(list);
                    query = SliceByNumberRangeTopToBottom(list, scope.NumberFrom, scope.NumberTo, preferSeq);
                }

                break;

            case SummaryNumberMode.Single:
                if (scope.Number.HasValue)
                {
                    var list = query.ToList();
                    var preferSeq = ShouldPreferSequentialNumber(list);
                    query = list.Where(row =>
                        MatchesNumberRange(row, scope.Number, scope.Number, preferSeq));
                }

                break;
        }

        var result = query.ToList();
        if (scope.SortByNumber)
        {
            var preferSeqSort = ShouldPreferSequentialNumber(result);
            result = scope.MissingSheetNumberFirst
                ? result
                    .OrderBy(row => string.IsNullOrWhiteSpace(row.SheetNumber) ? 0 : 1)
                    .ThenBy(row => (preferSeqSort
                        ? row.Number ?? ParseNumberLabel(row.NumberLabel)
                        : ParseNumberLabel(row.DocumentNumber) ?? row.Number) ?? int.MaxValue)
                    .ThenBy(row => row.RowNumber)
                    .ToList()
                : result
                    .OrderBy(row => (preferSeqSort
                        ? row.Number ?? ParseNumberLabel(row.NumberLabel)
                        : ParseNumberLabel(row.DocumentNumber) ?? row.Number) ?? int.MaxValue)
                    .ThenBy(row => row.RowNumber)
                    .ToList();
        }
        else if (scope.MissingSheetNumberFirst)
        {
            result = result
                .OrderBy(row => string.IsNullOrWhiteSpace(row.SheetNumber) ? 0 : 1)
                .ThenBy(row => row.RowNumber)
                .ToList();
        }

        return result;
    }

    /// <summary>
    /// Mục lục văn bản (vd Thôi quốc tịch / Cải chính) thường ghi chung một "Hồ sơ số: 01" ở mọi dòng
    /// trong khi cột Số TT tăng dần 01..99. Khi mọi dòng dùng chung một DocumentNumber thì lọc theo Số TT.
    /// </summary>
    private static bool ShouldPreferSequentialNumber(IReadOnlyList<SummaryRow> list)
    {
        if (list.Count <= 1) return false;
        var distinctDocNums = list
            .Select(r => ParseNumberLabel(r.DocumentNumber))
            .Where(n => n.HasValue)
            .Select(n => n!.Value)
            .Distinct()
            .Take(2)
            .Count();
        if (distinctDocNums > 1) return false;

        var distinctSeqNums = list
            .Select(r => r.Number ?? ParseNumberLabel(r.NumberLabel))
            .Where(n => n.HasValue)
            .Select(n => n!.Value)
            .Distinct()
            .Take(2)
            .Count();
        return distinctSeqNums > 1;
    }

    private static int? GetRowRecordNumber(SummaryRow row, bool preferSequential = false)
    {
        return preferSequential
            ? row.Number ?? ParseNumberLabel(row.NumberLabel) ?? ParseNumberLabel(row.DocumentNumber)
            : ParseNumberLabel(row.DocumentNumber) ?? ParseNumberLabel(row.NumberLabel) ?? row.Number;
    }

    private static bool MatchesRowNumber(SummaryRow row, int target, bool preferSequential = false)
    {
        return GetRowRecordNumber(row, preferSequential) == target;
    }

    private static List<SummaryRow> SliceByNumberRangeTopToBottom(
        List<SummaryRow> list,
        int? fromNum,
        int? toNum,
        bool preferSequential = false)
    {
        if (list.Count == 0) return list;
        if (!fromNum.HasValue && !toNum.HasValue) return list;

        int startIndex = 0;
        if (fromNum.HasValue)
        {
            int idx = list.FindIndex(r => MatchesRowNumber(r, fromNum.Value, preferSequential));
            if (idx >= 0)
            {
                startIndex = idx;
            }
            else
            {
                int fallbackIdx = list.FindIndex(r =>
                {
                    var n = GetRowRecordNumber(r, preferSequential);
                    return n.HasValue && n.Value >= fromNum.Value;
                });
                startIndex = fallbackIdx >= 0 ? fallbackIdx : 0;
            }
        }

        int endIndex = list.Count - 1;
        if (toNum.HasValue)
        {
            int foundIdx = -1;
            for (int i = startIndex; i < list.Count; i++)
            {
                if (MatchesRowNumber(list[i], toNum.Value, preferSequential))
                {
                    foundIdx = i;
                    break;
                }
            }

            if (foundIdx >= 0)
            {
                endIndex = foundIdx;
            }
            else
            {
                int anyIdx = list.FindIndex(r => MatchesRowNumber(r, toNum.Value, preferSequential));
                if (anyIdx >= startIndex)
                {
                    endIndex = anyIdx;
                }
                else
                {
                    for (int i = startIndex; i < list.Count; i++)
                    {
                        var n = GetRowRecordNumber(list[i], preferSequential);
                        if (n.HasValue && n.Value >= toNum.Value)
                        {
                            endIndex = i;
                            break;
                        }
                    }
                }
            }
        }

        if (startIndex <= endIndex)
        {
            return list.GetRange(startIndex, endIndex - startIndex + 1);
        }

        return new List<SummaryRow>();
    }

    private static int? ParseNumberLabel(string label)
    {
        var match = Regex.Match(label, @"^\s*(\d{1,9})", RegexOptions.CultureInvariant);
        return match.Success
            && int.TryParse(
                match.Groups[1].Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var number)
            ? number
            : null;
    }

    /// <summary>
    /// Khớp khoảng số hồ sơ với phần đầu dạng số của cột "Hồ sơ số" (thường là C)
    /// hoặc cột số thứ tự (thường là B). Nhờ vậy người dùng nhập số nhìn thấy
    /// trong Excel ở cột Hồ sơ số vẫn lọc được, kể cả khi cột B là số thứ tự khác.
    /// </summary>
    private static bool MatchesNumberRange(SummaryRow row, int? from, int? to, bool preferSequential = false)
    {
        if (preferSequential)
        {
            return IsInNumberRange(row.Number ?? ParseNumberLabel(row.NumberLabel), from, to);
        }

        return IsInNumberRange(ParseNumberLabel(row.DocumentNumber), from, to)
               || IsInNumberRange(row.Number, from, to);
    }

    private static bool IsInNumberRange(int? value, int? from, int? to)
    {
        if (!value.HasValue)
        {
            return false;
        }

        if (from.HasValue && value.Value < from.Value)
        {
            return false;
        }

        if (to.HasValue && value.Value > to.Value)
        {
            return false;
        }

        return true;
    }

    private static string ScopeSuffix(SummaryScope scope)
    {
        var parts = new List<string>();

        if (scope.Year.HasValue)
        {
            parts.Add(scope.Year.Value.ToString(CultureInfo.InvariantCulture));
        }

        switch (scope.NumberMode)
        {
            case SummaryNumberMode.Range:
                if (scope.NumberFrom.HasValue && scope.NumberTo.HasValue)
                {
                    parts.Add(
                        scope.NumberFrom.Value.ToString(CultureInfo.InvariantCulture)
                        + "-"
                        + scope.NumberTo.Value.ToString(CultureInfo.InvariantCulture));
                }
                else if (scope.NumberFrom.HasValue)
                {
                    parts.Add("tu" + scope.NumberFrom.Value.ToString(CultureInfo.InvariantCulture));
                }
                else if (scope.NumberTo.HasValue)
                {
                    parts.Add("den" + scope.NumberTo.Value.ToString(CultureInfo.InvariantCulture));
                }

                break;

            case SummaryNumberMode.Single:
                if (scope.Number.HasValue)
                {
                    parts.Add("so" + scope.Number.Value.ToString(CultureInfo.InvariantCulture));
                }

                break;
        }

        return parts.Count == 0 ? string.Empty : "_" + string.Join("_", parts);
    }

    private SummaryWorkbook RequireSession(Guid sessionId) =>
        _sessions.TryGetValue(sessionId, out var session)
            ? session
            : throw new KeyNotFoundException(
                "Phiên làm việc không tồn tại hoặc đã hết hạn. Hãy tải lại workbook.");

    private void CleanupExpired()
    {
        var cutoff = DateTimeOffset.UtcNow - SessionLifetime;

        foreach (var pair in _sessions)
        {
            if (pair.Value.CreatedAt < cutoff)
            {
                DeleteSession(pair.Key);
            }
        }

        var uploads = Path.Combine(_storage.RootPath, "uploads");
        if (!Directory.Exists(uploads))
        {
            return;
        }

        foreach (var directory in Directory.EnumerateDirectories(uploads))
        {
            var marker = Path.Combine(directory, MarkerFileName);
            if (!File.Exists(marker))
            {
                continue;
            }

            try
            {
                if (File.GetLastWriteTimeUtc(marker) < cutoff.UtcDateTime)
                {
                    _storage.DeleteDirectory(directory);
                }
            }
            catch (IOException)
            {
                // Thư mục đang được dùng; lần dọn sau sẽ xử lý.
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Không chặn kết quả nếu file tạm chưa xoá được.
        }
    }

    private static string ContentTypeFor(string extension) =>
        extension.ToLowerInvariant() switch
        {
            ".xlsm" => "application/vnd.ms-excel.sheet.macroEnabled.12",
            ".xltx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.template",
            ".xltm" => "application/vnd.ms-excel.template.macroEnabled.12",
            _ => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
        };

    private sealed record RawRow(
        int RowNumber,
        int? Year,
        string NumberLabel,
        string DocumentNumber,
        string SheetNumber,
        string DocumentDate,
        string DocumentCode,
        string Text,
        bool HasFormula,
        string? Group,
        string? Type);

    public IReadOnlyList<SummaryYearReport> GetReport(Guid sessionId)
    {
        var session = RequireSession(sessionId);
        return session.Rows
            .Where(row => row.Year.HasValue)
            .GroupBy(row => row.Year!.Value)
            .OrderBy(group => group.Key)
            .Select(group => new SummaryYearReport(
                group.Key,
                group.Count(),
                group.Count(row => string.IsNullOrWhiteSpace(row.SheetNumber)),
                group.Count(row => string.IsNullOrWhiteSpace(row.DocumentNumber)),
                group.Count(row => string.IsNullOrWhiteSpace(row.NumberLabel)),
                group.Count(row => row.NeedsNormalization)))
            .ToList();
    }

    /// <summary>Chuẩn hoá tên file xuất do người dùng đặt: bỏ đường dẫn, giữ đuôi gốc, bỏ ký tự nguy hiểm.</summary>
    private static string SanitizeOutputFileName(string? requested, string fallback, string extension)
    {
        if (string.IsNullOrWhiteSpace(requested))
        {
            return fallback;
        }

        var name = Path.GetFileName(requested.Trim());
        name = Regex.Replace(name, @"[\\/:*?""<>|]", "_").Trim();
        if (name.Length == 0)
        {
            return fallback;
        }

        // Giữ đuôi gốc nếu người dùng quên nhập hoặc nhập đuôi khác.
        var ext = Path.GetExtension(name);
        if (string.IsNullOrWhiteSpace(ext) || !ext.Equals(extension, StringComparison.OrdinalIgnoreCase))
        {
            name = Path.GetFileNameWithoutExtension(name) + extension;
        }

        if (name.Length > 120)
        {
            name = name[..(120 - extension.Length)] + extension;
        }

        return name.Length == 0 ? fallback : name;
    }

    private sealed record PrintRowsResult(
        List<SummaryPrintRow> Rows,
        IReadOnlyList<SummaryPrintYearStatus> Statuses,
        int ChangedRows,
        int NormalizedRows);

    private sealed record SummaryPlan(
        SummaryRow Row,
        string Summary,
        string? SheetNumber,
        bool SummaryChanged,
        bool SheetNumberChanged,
        bool Normalized,
        string? DocumentNumber = null,
        bool DocumentNumberChanged = false,
        string? NumberLabel = null,
        bool NumberLabelChanged = false,
        string? DocumentDate = null,
        bool DocumentDateChanged = false);
}
