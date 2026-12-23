# Nhập theo nguồn JSON 1986–2025

## Cài dữ liệu

Trên máy phát triển, tệp nguồn riêng nằm ở `.private/entry.json` trong thư mục gốc worktree. Khi triển khai, đặt biến môi trường `SmartEntry__CatalogPath` của tiến trình API trỏ tới đường dẫn tuyệt đối bên ngoài wwwroot. Chỉ cho phép tài khoản dịch vụ và quản trị đọc. Không đưa JSON, bảng ánh xạ đích hay khóa vào Git. Dùng schema 1.0.0. Thay file nguyên khối, cập nhật thời gian sửa, tải lại ứng dụng. Không cần migration bổ sung cho catalog.

GET /api/entry/catalog cần cookie nhóm. Server giữ bản đọc theo thời gian sửa, bỏ source, review, sources và reviewPapers. Người đã đăng nhập nhận dữ liệu quy tắc và gid để tra cứu ở trình duyệt. Lỗi tải sẽ không tự lấy mẫu của năm khác. Các định nghĩa cũ trong tests/legacy-templates.json chỉ phục vụ hồi quy.

## Cách nhập

1. Chọn đúng năm và thể loại. Nhập gid hoặc dán URL chứa gid vào ô sheet và bấm Tab. Gid chỉ có nghĩa trong đúng file năm. Phần mềm lấy gid từ URL, người nhập cần kiểm tra năm. Bộ lọc loại văn bản dựa trên cụm đầu câu, bộ lọc nghiệp vụ dựa trên action. Chọn biến thể theo câu và định dạng. Số đếm là dòng quan sát, không phải số hồ sơ đã được kiểm chứng.
2. Mặc định chỉ tra byYear và các cặp templateId|formatId trong byTab khi có gid. Không tìm thấy dữ liệu thì kiểm tra lại lựa chọn. Khung chưa biên, cấu hình chung và mẫu do quản trị tạo phải được chủ động chọn. Không dùng review để sinh mẫu. Đổi năm trả về nguồn theo năm.
3. Ô nhập nhận Tab, dấu | hoặc tên kèm ngày. Ví dụ với KS năm 2002 nhập “bà Nguyễn Minh Anh 12052001”. Khi câu yêu cầu danh xưng, cần chọn hoặc nhập rõ. Ngày sinh không lấy từ năm hồ sơ. Năm của câu tự lấy từ bộ lọc.
4. Chọn từng giấy tờ hoặc xem một bộ thường gặp, nhập số và ngày riêng khi được hỏi. Xác nhận không có nếu thực sự không kèm giấy. Nút Đảo chỉ hoán vị các nhãn đã chọn, giữ số lượng kể cả nhãn lặp. Các mẫu có cờ hoặc nội dung sửa tay cần xác minh. Định dạng dự kiến hoặc không có tiền tố không xuất được giấy tờ, cần chuyển sang biến thể có định dạng đã kiểm chứng.
5. Dán nhiều dòng từ Excel vào ô đầu tiên để mở bảng. Kiểm tra ánh xạ và chọn Tạo bảng. Áp bộ giấy tờ từ form nếu thích hợp. Xác nhận dữ liệu sau khi đối chiếu từng dòng. Khi lọc, thao tác chỉ tác động dòng hiển thị thuộc vùng chọn. Ctrl+Enter trong form chép và chuyển tiếp. Ghi Sheets là hành động riêng, không tự động khi gõ, xem trước hay sao chép.

## Cấu hình ghi trực tiếp

Tính năng này mặc định không có đích. Không có thông tin triển khai nào trong JSON được dùng làm quyền ghi. Thử trước trên bản sao được phép, chỉ bật cho vùng người quản trị đã kiểm tra. Bản sao cần ánh xạ lại gid trong bộ cấu hình thử nếu khác gid gốc.

1. Dùng [Apps Script Web App](https://developers.google.com/apps-script/guides/web) riêng với [Code.gs](../../integrations/sheets/Code.gs). Kiểm tra quyền truy cập và phạm vi tài khoản chạy script. API gửi POST máy chủ đến máy chủ và không mang cookie đăng nhập Google của trình duyệt. Chỉ triển khai khi chính sách của đơn vị cho phép mô hình này.
2. Trong Script Properties đặt STP_SECRET là khóa ngẫu nhiên riêng tối thiểu 32 ký tự. STP_TARGETS là JSON ánh xạ năm/gid sang đúng file, tên tab, mã loại và khoảng dòng cho phép. Ví dụ giả dưới đây chỉ mô tả cấu trúc.

```json
{"2002/123":{"fileId":"FILE_THU","name":"Tab thử","codes":["KS"],"headerRow":4,"header":"Tên loại và trích yếu nội dung văn bản","first":5,"last":15}}
```

3. Đặt `SmartEntry__WebApp` là URL /exec của triển khai và `SmartEntry__Secret` là cùng khóa trong cấu hình riêng của dịch vụ API. Không gửi khóa cho giao diện. Khởi động lại trong cửa sổ bảo trì. Không ghi log thân yêu cầu.
4. Chọn gid hợp lệ, mở Ghi trích yếu vào Sheets, nhập số dòng đầu và duyệt vùng D. Các dòng đã chọn sẽ được ghi liên tiếp, tối đa 1.000 dòng, ngay cả khi bảng nhập đang lọc. Chỉ ghi chuỗi D đã hiển thị. API kiểm tra tài khoản, cặp mẫu theo tab, trạng thái định dạng và kết quả đọc lại. Không tự ghép thêm giấy tờ.
5. Script giữ khóa giữa các lần ghi qua cùng ứng dụng, kiểm tra tiêu đề D, phạm vi, quyền sửa, ô gộp, công thức, xác thực dữ liệu và nội dung. Bất kỳ ô không an toàn nào sẽ chặn cả vùng. Không tạo dòng, không sửa layout, không ghi các cột hỗ trợ, không ghi đè ô trích yếu có công thức hoặc tab dùng cột E. Chỉ dùng sao chép cho các bố cục này. Khóa không ngăn chỉnh sửa trực tiếp từ người khác. Nếu mất phản hồi hoặc đối chiếu sai sau ghi, kiểm tra lại đích trước khi thử tiếp. Không tự hoàn tác hay tự gửi lại.

## Kiểm thử

Chạy `node --test tests/*.test.mjs` trong src/Stp.Web với Node 24. Đặt STP_CATALOG đến đường dẫn riêng nếu không dùng vị trí mặc định. Hai ca kiểm tra cần bản riêng sẽ bị bỏ qua nếu thiếu tệp. Browser test cần file riêng, dùng Chromium với API, clipboard và xác nhận ghi giả lập. Chạy bài trình duyệt như README, có thể chỉ định STP_CHROME.

Đã chạy trên tệp đính kèm với đủ 40 năm, 21 mã loại khai báo, 12 mã có dữ liệu quan sát, 676 mẫu quan sát và 21 khung, 35 định dạng, 486 nhãn. Duyệt 4.668 liên kết sheet và mẫu/định dạng không có cặp bị bỏ sót. Tổng 38.791 dòng khớp chỉ số nguồn. Đây là kiểm tra cấu trúc và sinh câu với dữ liệu giả. Chưa nghiệm thu từng câu với hồ sơ giấy. 158 test .NET có lọc đạt, 22 test Node đạt. Lần đo Chromium gần nhất dựng 1.000 dòng trong 60,7 ms tới khung hình thứ hai, xác nhận và chép trong 185 ms gồm thao tác Playwright, không tính thời gian dán. Apps Script được chạy trong môi trường mô phỏng Range. Chưa có endpoint và cấu hình đích để kiểm thử Google thật.
