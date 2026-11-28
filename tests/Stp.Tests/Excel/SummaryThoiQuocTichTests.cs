using ClosedXML.Excel;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Stp.Core.Storage;
using Stp.Core.Summary;
using Stp.Infrastructure.Excel;
using Stp.Infrastructure.Storage;

namespace Stp.Tests.Excel;

public sealed class SummaryThoiQuocTichTests
{
    [Fact]
    public async Task CreateRenunciationSession_GeneratesExactMucLucForm_WithSampleData()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "stp-thoi-qt-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var service = CreateService(tempDir);
            var session = await service.CreateRenunciationSessionAsync(new SummaryGenerateRenunciationOptions(
                RowCount: 15,
                Year: 2026,
                DefaultDate: "27/11/2026",
                DossierNumber: "05",
                IncludeSampleData: true));

            Assert.Equal(15, session.Rows.Count);
            Assert.All(session.Rows, r =>
            {
                Assert.Equal("05", r.DocumentNumber);
                Assert.Equal("Thôi quốc tịch Việt Nam", r.Type);
                Assert.Equal("27/11/2026", r.DocumentDate);
                Assert.True(r.HasDocumentList);
                Assert.Contains("Về việc cho thôi quốc tịch của", r.OriginalSummary);
            });

            Assert.Equal("01", session.Rows[0].NumberLabel);
            Assert.Equal("15", session.Rows[14].NumberLabel);

            using var wb = new XLWorkbook(session.FilePath);
            var ws = wb.Worksheet("Sheet1");
            Assert.Equal("MỤC LỤC VĂN BẢN", ws.Cell("B2").GetString().Trim());
            Assert.Equal("Hồ sơ số: 05", ws.Cell("B3").GetString().Trim());
            Assert.Equal("Số TT", ws.Cell("A4").GetString().Trim());
            Assert.Equal("Tên loại và trích yếu nội dung văn bản", ws.Cell("D4").GetString().Trim());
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
    public async Task CreateRenunciationSession_WithSeedNamesAndDatePatch_ExportsCorrectly()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "stp-thoi-qt-seed-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var service = CreateService(tempDir);
            var session = await service.CreateRenunciationSessionAsync(new SummaryGenerateRenunciationOptions(
                RowCount: 3,
                Year: 2026,
                DossierNumber: "12",
                DefaultItems: new[] { "đơn xin thôi quốc tịch", "hộ chiếu", "CMND" },
                SeedNames: new[]
                {
                    "Chương Nhục Chánh",
                    "Ông Nguyễn Văn Minh",
                    "Trần Thị Lan Anh"
                }));

            Assert.Equal(3, session.Rows.Count);
            Assert.Contains("ông (bà) CHƯƠNG NHỤC CHÁNH (kèm theo đơn xin thôi quốc tịch, hộ chiếu, CMND)", session.Rows[0].OriginalSummary);
            Assert.Contains("ông NGUYỄN VĂN MINH", session.Rows[1].OriginalSummary);
            Assert.Contains("bà TRẦN THỊ LAN ANH", session.Rows[2].OriginalSummary);

            // Patch both summary text and DocumentDate on row 1
            var changes = new List<SummaryChange>
            {
                new(
                    session.Rows[0].RowNumber,
                    new[] { "đơn xin thôi quốc tịch", "hộ chiếu", "CMND", "phiếu đề xuất" },
                    SummaryText: "Về việc cho thôi quốc tịch của bà CHƯƠNG NHỤC CHÁNH (kèm theo đơn xin thôi quốc tịch, hộ chiếu, CMND, phiếu đề xuất)",
                    DocumentDate: "27/11/2026")
            };

            var export = await service.ExportAsync(session.SessionId, changes);
            var exportPath = Path.Combine(tempDir, "exported_thoi_qt.xlsx");
            await File.WriteAllBytesAsync(exportPath, export.Content);

            using var exportedWb = new XLWorkbook(exportPath);
            var ws = exportedWb.Worksheet("Sheet1");
            Assert.Equal("27/11/2026", ws.Cell("C5").GetString().Trim());
            Assert.Contains("bà CHƯƠNG NHỤC CHÁNH", ws.Cell("D5").GetString().Trim());
            Assert.Contains("phiếu đề xuất", ws.Cell("D5").GetString().Trim());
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
    public async Task ParseAndBuildSummary_StripsDoubleKemTheo_AndPreservesSingleKemTheo()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "stp-thoi-qt-kemtheo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var service = CreateService(tempDir);
            var session = await service.CreateRenunciationSessionAsync(new SummaryGenerateRenunciationOptions(
                RowCount: 3,
                Year: 2026,
                DossierNumber: "01",
                DefaultItems: new[] { "đơn xin thôi quốc tịch", "CMND", "passport" },
                SeedNames: new[] { "SÚ SI MÚI", "CHÍ DẦN ỐN", "CỦ SAU LÀN" }));

            Assert.All(session.Rows, row =>
            {
                Assert.True(row.HasKemTheo);
                Assert.DoesNotContain(row.Items, i => i.StartsWith("kèm theo", StringComparison.OrdinalIgnoreCase));
            });

            var export = await service.ExportAsync(session.SessionId, new[]
            {
                new SummaryChange(
                    session.Rows[0].RowNumber,
                    new[] { "kèm theo đơn xin thôi quốc tịch", "CMND", "passport", "phiếu lý lịch tư pháp" }),
                new SummaryChange(
                    session.Rows[1].RowNumber,
                    new[] { "đơn xin thôi quốc tịch", "CMND" },
                    SummaryText: "Về việc cho thôi quốc tịch của ông (bà) CHÍ DẦN ỐN (kèm theo kèm theo đơn xin thôi quốc tịch, CMND)",
                    DocumentDate: "28/11/2026"),
            });

            var exportPath = Path.Combine(tempDir, "exported_kemtheo.xlsx");
            await File.WriteAllBytesAsync(exportPath, export.Content);

            using var exportedWb = new XLWorkbook(exportPath);
            var ws = exportedWb.Worksheet("Sheet1");
            var d5 = ws.Cell("D5").GetString().Trim();
            Assert.Contains("(kèm theo ", d5);
            Assert.Contains("đơn xin thôi quốc tịch", d5);
            Assert.Contains("phiếu lý lịch tư pháp", d5);
            Assert.DoesNotContain("kèm theo kèm theo", d5, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Về việc cho thôi quốc tịch của ông (bà) CHÍ DẦN ỐN (kèm theo đơn xin thôi quốc tịch, CMND)", ws.Cell("D6").GetString().Trim());
            Assert.Equal("28/11/2026", ws.Cell("C6").GetString().Trim());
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
    public async Task FilterRowsByNumberRange_OnMucLucWithSharedDocumentNumber_FiltersBySequentialNumberAndExportsEdits()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "stp-thoi-qt-range-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var service = CreateService(tempDir);
            var session = await service.CreateRenunciationSessionAsync(new SummaryGenerateRenunciationOptions(
                RowCount: 30,
                Year: 2026,
                DossierNumber: "01",
                DefaultItems: new[] { "đơn xin thôi quốc tịch", "bản khai lý lịch", "CMND" }));

            var scope = new SummaryScope(
                NumberMode: SummaryNumberMode.Range,
                NumberFrom: 1,
                NumberTo: 22);

            var filteredPage = service.GetRows(session.SessionId, scope, page: 1, pageSize: 50);
            Assert.Equal(22, filteredPage.Total);
            Assert.Equal("01", filteredPage.Items[0].NumberLabel);
            Assert.Equal("22", filteredPage.Items[21].NumberLabel);

            var row1 = session.Rows[0];
            var row22 = session.Rows[21];
            var filteredExport = await service.ExportFilteredAsync(
                session.SessionId,
                new[]
                {
                    new SummaryChange(
                        row1.RowNumber,
                        new[] { "đơn xin thôi quốc tịch", "CMND", "passport" },
                        SummaryText: "Về việc cho thôi quốc tịch của ông (bà) SÚ SI MÚI (kèm theo đơn xin thôi quốc tịch, CMND, passport)",
                        DocumentDate: "15/06/2026"),
                    new SummaryChange(
                        row22.RowNumber,
                        new[] { "đơn xin thôi quốc tịch", "giấy ủy quyền" },
                        SummaryText: "Về việc cho thôi quốc tịch của bà CỦ SAU LÀN (kèm theo đơn xin thôi quốc tịch, giấy ủy quyền)"),
                },
                scope);

            var filteredPath = Path.Combine(tempDir, "filtered_22.xlsx");
            await File.WriteAllBytesAsync(filteredPath, filteredExport.Content);

            var reimported = await service.CreateSessionAsync(
                new MemoryStream(filteredExport.Content),
                filteredExport.FileName);
            Assert.Equal(22, reimported.Rows.Count);
            Assert.Contains("SÚ SI MÚI", reimported.Rows[0].OriginalSummary);
            Assert.Contains("CỦ SAU LÀN", reimported.Rows[21].OriginalSummary);
            Assert.Equal("15/06/2026", reimported.Rows[0].DocumentDate);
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
