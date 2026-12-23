# STP Smart Entry · bàn giao thử nghiệm 23/12/2026

**Đọc trước [Hướng dẫn nguồn JSON và ghi Google Sheets](catalog.md)**. API cần tệp cấu hình riêng ngoài Git.

Mở /bien-muc-nhanh từ thanh bên hoặc tìm Biên mục siêu tốc trong bảng lệnh. Chọn năm, loại và biến thể. Nhập bà Nguyễn Minh Anh 12052001 với Khai sinh năm 2002, chọn giấy tờ hoặc xác nhận không có, kiểm tra câu và bấm Ctrl+Enter. Đặt con trỏ ở cột D của bảng đích trước khi dán. Định dạng trước các cột số ký hiệu, tờ và chuỗi có số 0 đầu thành văn bản thuần để tránh bảng đích tự chuyển kiểu. Kiểm tra cột H đặc biệt cẩn thận.

[Quy tắc và phạm vi nguồn](../business-rules/document-templates.md) · [Danh sách tệp](files.txt)

## Kiến trúc và quyết định

- SummaryToolView.vue cũ vừa điều khiển phiên Excel, bộ lọc, sửa hàng, giọng nói, cộng tác, vừa điều phối xuất và đồng bộ. SummaryToolController phụ trách nhiều luồng, SummaryToolService chọn sheet theo năm và giữ thay đổi của phiên trong RAM. Các giả định cột của import kết hôn, SummaryDrafts theo phiên và bộ bảy giấy không phù hợp cho bản ghi mới độc lập. Không thay đổi những luồng này.
- Shell, router, registry, CommandPalette, client HTTP, giao diện sáng tối, useVoiceInput và CatalogItems được dùng lại. TeamHub/SignalR tiếp tục phục vụ chức năng cộng tác cũ. Không phát tên, nháp, thao tác gõ lên hub. Không thêm thư viện runtime. Bảng ảo chỉ dựng tối đa 18 hàng. Bộ lọc, kiểm tra trùng và preview toàn bảng vẫn có chi phí tuyến tính khi chỉnh.
- Workspace.vue điều phối một form. mini.ts chuyển cùng cây Vue qua Teleport, sao chép CSS và theo dõi theme, trả về khi pagehide. Papers, Toolbox, Batch, Builder tách riêng. engine.ts là bộ sinh câu duy nhất, chạy local, dùng thay thế biến và điều kiện trường đơn giản. JSON riêng được EntryCatalog đọc và lọc trên API sau đăng nhập. TemplateRules kiểm tra cấu trúc khi lưu. Không có bộ sinh C# thứ hai. Mẫu năm chỉ hoạt động khi đã tải nguồn JSON.
- GET/POST /api/entry/templates dùng StpTeamIdentity. GET trả phần thay đổi so với mẫu có sẵn, tối đa 100 phiên bản mỗi trang, lọc id và skip. POST cần admin còn hoạt động, khóa ghép mã mẫu và phiên bản ngăn ghi đè. Mỗi bản có GUID người sửa và thời gian, TeamAudit ghi mã và phiên bản. Tải lại khi gặp xung đột. Giao diện nhân bản cho phép đổi mã, thêm trường, chèn biến, đặt điều kiện có giá trị trường trước, năm, tác giả, danh sách gợi ý, xem trước và khôi phục thành bản mới. Nhập thủ công từng dòng E–AD, không đọc trực tiếp Drive.
- GET/PUT/DELETE /api/entry/account/{draft,preferences,history} lấy chủ sở hữu theo cookie, kiểm tra tab còn đúng phiên, chỉ trả 50 mục mỗi trang. Nháp và cấu hình máy chủ lưu thủ công theo tài khoản, bản lưu mới thay bản trước. Lịch sử server mặc định tắt. Nháp F5 tùy chọn dùng sessionStorage, tùy chọn và bộ giấy tờ dùng localStorage có khóa theo tài khoản. Phân vùng trình duyệt không phải cơ chế bảo mật trên máy dùng chung. Không lưu tên người vào bộ giấy tờ, đoạn mẫu hay danh mục dùng chung. Không có tác vụ tự dọn lịch sử máy chủ, cần quy định lưu giữ trước triển khai.
- Khi nhập tên giấy tờ mới qua Enter, POST /api/summary/catalog/items, dùng tên chuẩn trả về. Khi mạng lỗi giữ lựa chọn và báo chưa lưu. Không có hàng đợi gửi lại. Copy không gọi API Google.

## Sử dụng

- Alt+M mở/đóng Mini Mode trong Chrome desktop qua HTTPS hoặc localhost. Nếu thiếu [Document Picture-in-Picture](https://developer.chrome.com/docs/web-platform/document-picture-in-picture), thử popup và cuối cùng thu nhỏ trong tab. Popup có thể bị cửa sổ khác che. [Side Panel](https://developer.chrome.com/docs/extensions/reference/api/sidePanel) dành cho tiện ích trình duyệt, chưa đóng gói extension.
- Ghim ngày, tác giả hoặc trường muốn giữ. Bật tăng số trong cài đặt. Ctrl+K trong form mở công cụ, Alt+C chép D, Alt+R đảo giấy tờ, Alt+D lấy dòng trước, Alt+N tạo mới. Enter và Shift+Enter di chuyển, Ctrl+Z và Ctrl+Shift+Z hoàn tác và làm lại. Esc đóng bảng. Chỉnh tổ hợp trong cài đặt. Kiểm tra trước khi sử dụng phím trùng lệnh hệ điều hành.
- Dán danh sách nhiều dòng từ ô một dòng hoặc tab Hàng loạt, kiểm tra ánh xạ, bấm Tạo bảng. Có thể chọn, lọc, sửa trực tiếp, áp giá trị từ form hoặc điền xuống. Xem trước tối đa ba dòng trước xác nhận. Không chọn dòng thì chép các dòng trong bộ lọc. Chỉ form đơn lưu lịch sử. Bảng tạm không lưu sau tải lại. Cột F tính từ các tờ đầu tăng dần, dòng cuối để trống nếu chưa biết điểm kết thúc.
- Dán A–C trong cài đặt để có liên kết theo năm. Nếu chưa cấu hình, Sheets mở trang chủ. Người dùng tự kiểm tra mẫu năm. Chọn trích yếu sửa tay sẽ ngắt cập nhật tự động đến khi khôi phục mẫu.

## Chạy và cập nhật Windows Service

Dùng Node 24, .NET 10, PowerShell. Build tại thư mục gốc của nhánh riêng. Không dùng SQL production cho thử nghiệm. API tự chạy MigrateAsync khi khởi động, nên cấu hình chuỗi kết nối tới SQL Server thử nghiệm riêng trước khi chạy dịch vụ thử.

```powershell
Push-Location src/Stp.Web
npm.cmd ci
npm.cmd run build
node --test tests/*.test.mjs
npx.cmd playwright install chromium
node tests/entry.browser.mjs
$env:STP_PIP='1'
node tests/entry.browser.mjs
Pop-Location
dotnet build StpSuite.sln
dotnet vstest tests/Stp.Tests/bin/Debug/net10.0/Stp.Tests.dll '--TestCaseFilter:FullyQualifiedName!~DatabaseSeedRunner&FullyQualifiedName!~RealOneDriveLink&FullyQualifiedName!~AutoTickEndToEndTests&FullyQualifiedName!~Inspect_RealFile_D_STP'
```

Bài trình duyệt khởi động Vite preview 127.0.0.1 cổng 4179 và chặn API. Đặt STP_CHROME nếu dùng bản Chromium có sẵn. Khi chạy ứng dụng đầy đủ trong môi trường thử độc lập, dùng dotnet run --project src/Stp.Api với cấu hình thử và mở route trên cổng API. Tránh chạy song song trên máy đang phục vụ.

1. Duyệt PR, thử trên bản SQL riêng. Sao lưu SQL, thư mục triển khai và cấu hình WinSW. Kiểm tra đúng thư mục và cấu hình build mà StpApiService dùng. Không chép đè dữ liệu hoặc secrets bằng nội dung worktree.
2. Trong cửa sổ bảo trì, Stop-Service StpApiService. Áp dụng mã đã duyệt vào thư mục triển khai, chạy npm ci và npm run build trong src/Stp.Web rồi dotnet build src/Stp.Api từ gốc theo cấu hình service. Nếu WinSW trỏ vào bản publish, publish ra thư mục staging rồi thay binaries đã kiểm tra. Giữ cấu hình, key ring và dữ liệu cũ.
3. Start-Service StpApiService. Hai migration SmartEntryVersions và SmartEntryAccounts chỉ thêm EntryVersion, EntryData và index. Xem log, health, đăng nhập member/admin, bảng mẫu, copy, in và xuất Excel. Giữ StpNgrokService. Nếu có lỗi, dừng API và khôi phục binaries cũ. Không chạy Down tự động vì sẽ mất dữ liệu mới.

## Kết quả và giới hạn

- Build solution, vue-tsc và Vite thành công. 158 test .NET đạt trên DLL của worktree riêng. Không chạy DatabaseSeedRunner vì ghi vào SQL thật, RealOneDriveLink và AutoTickEndToEndTests phụ thuộc tài nguyên ngoài. Inspect_RealFile_D_STP từng lỗi DirectoryNotFoundException do thiếu thư mục tạm stp_onedrive, đã loại khỏi lần chạy cuối. Build báo NU1903 cho Microsoft.Bcl.Cryptography 10.0.2, cần rà soát trước triển khai. npm ci cũng báo cảnh báo phụ thuộc.
- 22 test Node đạt. Có câu kỳ vọng cho 11 loại và mẫu GCLH 2002. Với 10.000 lần render KS và 5 giấy tờ trên Node, p95 khoảng 0,28 ms ở một lần đo. Không bao gồm DOM.
- Chromium headless với API tài khoản, mạng nhóm và clipboard giả lập. Đã chạy cả Document PiP thật và popup ép bằng feature detection, Ctrl+Enter trong mini, đóng trả form, từ chối clipboard, IME giả lập, mất mạng sau tải, F5, CC nhiều con, tạo và chép 1.000 dòng. Bản cuối đo khoảng 61 ms từ nhấn tạo bảng tới requestAnimationFrame thứ hai. Không gồm thời gian paste, không đại diện mọi máy. Trạng thái mất kết nối máy chủ trên ảnh do chặn mạng nhóm.
- Chưa triển khai Windows Service, chưa chạy migration trên SQL, chưa kiểm thử end-to-end ghi/đọc qua cookie với SQL thật hoặc dán vào Google Sheets thật. Chưa có golden theo mọi năm, chưa đo độ trễ từng phím với Telex/VNI thật. Chưa có xuất Excel riêng từ bảng mới, kiểm tra đầy đủ dải tờ rời, OCR, side panel, ghi vào sheet công thức, thống kê nhóm hoặc quản trị vòng đời mẫu đầy đủ. Không tự gán loại hồ sơ từ số hộp.

[1920×1080](1920.png) · [1366×768](1366.png) · [1280×720](1280.png) · [380×550](380.png) · [320×550](320.png)
