using ClosedXML.Excel;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Stp.Core.Storage;
using Stp.Core.Summary;
using Stp.Infrastructure.Excel;
using Stp.Infrastructure.Persistence;
using Stp.Infrastructure.Storage;

namespace Stp.Tests.Excel;

public sealed class SummaryCaiChinhTests
{
    private const string SampleUploadedFilePath = @"C:\Users\maita\.gemini\antigravity\brain\2acc6d25-c47c-405a-93fc-f01403b78045\.user_uploaded\media_1795654562918_e0dbfebf.xlsx";

    [Fact]
    public async Task ParseCaiChinh_FromSynthesizedMultiDossierWorkbook_SucceedsAndPreservesLayout()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "stp-cai-chinh-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var filePath = Path.Combine(tempDir, "Cai_chinh_test.xlsx");
            using (var wb = new XLWorkbook())
            {
                var ws = wb.AddWorksheet("Sheet1");
                // Block 1
                ws.Cell("B2").Value = "MỤC LỤC VĂN BẢN";
                ws.Cell("B3").Value = "Hồ sơ số: 1321";
                ws.Cell("A4").Value = "Số TT";
                ws.Cell("B4").Value = "Số, ký hiệu văn bản";
                ws.Cell("C4").Value = "Ngày, tháng, văn bản";
                ws.Cell("D4").Value = "Tên loại và trích yếu nội dung văn bản";
                ws.Cell("E4").Value = "Tác giả văn bản";
                ws.Cell("F4").Value = "Tờ số";
                ws.Cell("G4").Value = "Ghi chú";

                ws.Cell("A5").Value = "01";
                ws.Cell("B5").Value = "62/QĐ.STP";
                ws.Cell("C5").Value = "04/04/1995";
                ws.Cell("D5").Value = "Quyết định về việc cho phép công dân Phún Chắn Sau thay đổi năm sinh của mình từ ngày 17/01/1978 thành năm 1975";
                ws.Cell("E5").Value = "Sở Tư pháp tỉnh Đồng Nai";
                ws.Cell("F5").Value = "01-10";

                ws.Cell("A6").Value = "02";
                ws.Cell("B6").Value = "63/QĐ.STP";
                ws.Cell("C6").Value = "04/04/1995";
                ws.Cell("D6").Value = "Quyết định về việc cho công dân Lương Văn Hà điều chỉnh hộ tịch của mình và của vợ";
                ws.Cell("E6").Value = "Sở Tư pháp tỉnh Đồng Nai";
                ws.Cell("F6").Value = "11-35";

                // Block 2: Dossier 1322
                ws.Cell("B7").Value = "MỤC LỤC VĂN BẢN";
                ws.Cell("B8").Value = "Hồ sơ số: 1322";
                ws.Cell("A9").Value = "Số TT";
                ws.Cell("B9").Value = "Số, ký hiệu văn bản";
                ws.Cell("C9").Value = "Ngày, tháng, văn bản";
                ws.Cell("D9").Value = "Tên loại và trích yếu nội dung văn bản";
                ws.Cell("E9").Value = "Tác giả văn bản";
                ws.Cell("F9").Value = "Tờ số";

                ws.Cell("A10").Value = "01";
                ws.Cell("B10").Value = "64/QĐ.STP";
                ws.Cell("C10").Value = "04/04/1995";
                ws.Cell("D10").Value = "Quyết định về việc cho công dân Phạm Sĩ Tỷ điều chỉnh tên của mình";
                ws.Cell("E10").Value = "Sở Tư pháp tỉnh Đồng Nai";
                ws.Cell("F10").Value = "36-53";

                wb.SaveAs(filePath);
            }

            var service = CreateService(tempDir);
            await using var stream = File.OpenRead(filePath);
            var session = await service.CreateSessionAsync(stream, Path.GetFileName(filePath));

            // Verify row count (excluding headers/block titles)
            Assert.Equal(3, session.Rows.Count);

            // Row 1 (Source Row 5)
            var r1 = session.Rows[0];
            Assert.Equal("01", r1.NumberLabel);
            Assert.Equal("1321", r1.DocumentNumber);
            Assert.Equal("62/QĐ.STP", r1.DocumentCode);
            Assert.Equal("01-10", r1.SheetNumber);
            Assert.Equal(5, r1.SourceRowNumber);
            Assert.Equal("Cải chính hộ tịch", r1.Type);

            // Row 2 (Source Row 6)
            var r2 = session.Rows[1];
            Assert.Equal("02", r2.NumberLabel);
            Assert.Equal("1321", r2.DocumentNumber);
            Assert.Equal("63/QĐ.STP", r2.DocumentCode);
            Assert.Equal("11-35", r2.SheetNumber);
            Assert.Equal(6, r2.SourceRowNumber);
            Assert.Equal("Cải chính hộ tịch", r2.Type);

            // Row 3 (Source Row 10 - Block 2)
            var r3 = session.Rows[2];
            Assert.Equal("01", r3.NumberLabel);
            Assert.Equal("1322", r3.DocumentNumber);
            Assert.Equal("64/QĐ.STP", r3.DocumentCode);
            Assert.Equal("36-53", r3.SheetNumber);
            Assert.Equal(10, r3.SourceRowNumber);
            Assert.Equal("Cải chính hộ tịch", r3.Type);

            // Export and verify original file layout preservation
            var changes = new List<SummaryChange>
            {
                new(session.Rows[0].RowNumber, new[] { "đơn xin điều chỉnh", "phiếu đề xuất", "CMND", "trích lục khai sinh" })
            };

            var export = await service.ExportAsync(session.SessionId, changes);
            Assert.NotNull(export.Content);
            Assert.True(export.Content.Length > 0);

            var exportPath = Path.Combine(tempDir, "exported.xlsx");
            await File.WriteAllBytesAsync(exportPath, export.Content);

            using (var exportedWb = new XLWorkbook(exportPath))
            {
                var exportedWs = exportedWb.Worksheet("Sheet1");
                // Titles and dossier numbers are 100% preserved
                Assert.Equal("MỤC LỤC VĂN BẢN", exportedWs.Cell("B2").GetString().Trim());
                Assert.Equal("Hồ sơ số: 1321", exportedWs.Cell("B3").GetString().Trim());
                Assert.Equal("MỤC LỤC VĂN BẢN", exportedWs.Cell("B7").GetString().Trim());
                Assert.Equal("Hồ sơ số: 1322", exportedWs.Cell("B8").GetString().Trim());

                // Row 5 has the appended documents
                var d5 = exportedWs.Cell("D5").GetString().Trim();
                Assert.Contains("đơn xin điều chỉnh", d5);
                Assert.Contains("phiếu đề xuất", d5);
                Assert.Contains("CMND", d5);
                Assert.Contains("trích lục khai sinh", d5);

                // Row 6 remains unchanged
                Assert.Equal("Quyết định về việc cho công dân Lương Văn Hà điều chỉnh hộ tịch của mình và của vợ", exportedWs.Cell("D6").GetString().Trim());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }

    [Fact]
    public async Task ParseCaiChinh_RealUserUploadedFile_InspectsSuccessfully()
    {
        if (!File.Exists(SampleUploadedFilePath))
        {
            return; // Skip if file is not on current machine
        }

        var tempDir = Path.Combine(Path.GetTempPath(), "stp-cai-chinh-real-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var service = CreateService(tempDir);
            await using var stream = File.OpenRead(SampleUploadedFilePath);
            var session = await service.CreateSessionAsync(stream, Path.GetFileName(SampleUploadedFilePath));

            Assert.Equal(31, session.Rows.Count);
            Assert.All(session.Rows, r =>
            {
                Assert.Equal("1321", r.DocumentNumber);
                Assert.Equal("Cải chính hộ tịch", r.Type);
                Assert.False(string.IsNullOrWhiteSpace(r.NumberLabel));
                Assert.False(string.IsNullOrWhiteSpace(r.DocumentCode));
                Assert.False(string.IsNullOrWhiteSpace(r.SheetNumber));
            });

            // Verify specific first and last row
            var first = session.Rows[0];
            Assert.Equal("01", first.NumberLabel);
            Assert.Equal("62/QĐ.STP", first.DocumentCode);
            Assert.Equal("01-10", first.SheetNumber);
            Assert.Equal("04/04/1995", first.DocumentDate);

            var last = session.Rows[30];
            Assert.Equal("31", last.NumberLabel);
            Assert.Equal("92/QĐ.STP", last.DocumentCode);
            Assert.Equal("383-395", last.SheetNumber);

            // Export test with Cải chính core documents
            var changes = new List<SummaryChange>
            {
                new(session.Rows[0].RowNumber, new[] { "đơn xin điều chỉnh", "phiếu đề xuất", "CMND" })
            };

            var export = await service.ExportAsync(session.SessionId, changes);
            Assert.NotNull(export.Content);
            Assert.True(export.Content.Length > 0);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }

    private static SummaryToolService CreateService(string rootPath)
    {
        var storage = new FileStorage(Options.Create(new StorageOptions
        {
            RootPath = Path.Combine(rootPath, "data")
        }));
        return new SummaryToolService(storage, NullLogger<SummaryToolService>.Instance);
    }
}
