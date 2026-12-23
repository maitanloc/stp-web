# Đối chiếu ban đầu của Smart Entry

Bảng dưới lưu kết quả khảo sát trước khi có JSON. Nguồn chính hiện tại là [catalog riêng 1986–2025](../smart-entry/catalog.md). Không tự dùng mẫu cơ sở thay cho năm thiếu.

Đọc ngày 23/12/2026, chỉ đọc. Không lưu ID file năm, tên thật, bản chụp ô hay thông tin tài khoản. Nguồn chính là bảng tổng hợp do chủ dự án cung cấp.

- LINK TỔNG HỢP A1:E6 và MỞ BIÊN MỤC THEO NĂM A1:F7 là mục lục. CẤU HÌNH NHẬP LIỆU A2:C38 có 37 file từ nhóm 1986–1989 đến 2025. E2:AD12 là bảng độc lập. Đọc tên loại, tiền tố, năm vị trí G–K, câu L và gợi ý M–AD. Không tự chọn giấy tờ.
- NHẬP LIỆU TỔNG HỢP A21:J29 có tiêu đề A24:G24. Đọc D25 ở cả FORMULA, FORMATTED_VALUE và CellData C25:E25 đều không có nội dung. F25 xử lý số tờ, C22 ghép giấy tờ. Không suy ra công thức D25 từ hai ô này. Quy ước dấu của mẫu cơ sở do người dùng cung cấp.
- NHẬP NHANH HÀNG LOẠT A1:V7 có ký hiệu, ngày, tác giả, danh sách và mục cải chính chung. MẪU IN HỒ SƠ A1:G8 xác nhận thứ tự STT, số ký hiệu, ngày, trích yếu, tác giả, tờ số, ghi chú.
- Mẫu cơ sở là lựa chọn dự phòng, không xác nhận cho mọi năm. Mỗi biến thể chỉ hiện trong phạm vi riêng. Bảng dưới dùng tên biến nội bộ, số trong ngoặc là vị trí trên cấu hình hoặc trường cục bộ của biến thể. Dấu chấm cuối câu chỉ thêm khi nằm trong mẫu. Bản quyết định ly hôn 2002 là đề xuất theo yêu cầu, cần đối chiếu trước khi sử dụng.
- Tên giữ nguyên chữ hoa, dấu và tên nước ngoài trong ngoặc. Không suy đoán giới tính, cha mẹ hoặc thứ tự người khi thiếu dữ liệu. CC dùng dấu chấm phẩy giữa tên con, tự thêm “ cho con ” khi có tên. Nội dung khác bắt buộc nếu chọn khác. CN cơ sở không tự thêm cha mẹ.

| Loại / mẫu | Năm | Câu | Bắt buộc | Tùy chọn | Trong ngoặc | Nguồn |
|---|---|---|---|---|---|---|
| ĐKKH · Cơ sở | Cơ sở | Về việc đăng ký kết hôn của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E2:AD2 |
| GCKH · Cơ sở | Cơ sở | V/v đăng ký ghi chú kết hôn có thẩm quyền nước ngoài của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E3:AD3 |
| GCLH · Cơ sở | Cơ sở | V/v đăng ký ghi chú ly hôn có thẩm quyền nước ngoài của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E4:AD4 |
| KS · Cơ sở | Cơ sở | Về việc đăng ký khai sinh của ông/bà {{fullName}}, sinh ngày {{birthDate}} | Họ và tên (1), Ngày sinh (4) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E5:AD5 |
| KT · Cơ sở | Cơ sở | Về việc đăng ký khai tử của {{fullName}} | Họ và tên (1) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E6:AD6 |
| QT · Cơ sở | Cơ sở | Về việc {{form}} quốc tịch Việt Nam của ông/bà {{fullName}} | Họ và tên (1), Hình thức (3) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E7:AD7 |
| CN · Cơ sở | Cơ sở | Quyết định về việc cho nhận con nuôi của {{fullName}} | Họ tên con nuôi (1) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E8:AD8 |
| CNGT · Cơ sở | Cơ sở | Quyết định công nhận việc {{applicantName}} là {{relation}} của {{childName}} | Người nhận con (1), Họ tên con (2), Cha hay mẹ (3) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E9:AD9 |
| CC · Cơ sở | Cơ sở | Quyết định về việc chấp thuận cho công dân {{applicantName}} được {{correctionType}}{{childNames}} | Họ tên công dân (1), Nội dung cải chính (3) | Họ tên con, Nội dung khác | Kèm theo · phẩy | Cấu hình E10:AD10 |
| TLHT · Cơ sở | Cơ sở | Về việc xin trích lục {{extract}} của ông/bà {{fullName}} | Họ và tên (1), Loại trích lục (3) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E11:AD11 |
| XNTTHN · Cơ sở | Cơ sở | Về việc cấp Giấy xác nhận tình trạng hôn nhân của {{title}} {{fullName}} | Họ và tên (1), Ông/bà (3) | — | Hồ sơ kèm theo · chấm phẩy | Cấu hình E12:AD12 |
| ĐKKH · Công thức hộp 88 | 1990 | Về việc đăng ký kết hôn của Bà {{wifeName}} và Ông {{husbandName}}. | Họ tên bà (1), Họ tên ông (2) | — | Không tiền tố · phẩy | D4 |
| ĐKKH · Công thức hộp 739 | 2002 | Về việc đăng ký kết hôn của Bà {{wifeName}} và Ông {{husbandName}}. | Họ tên bà (1), Họ tên ông (2) | — | Không tiền tố · phẩy | D4 |
| GCKH · Xác nhận | 2010 | Về việc đăng ký ghi chú kết hôn của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Hồ sơ kèm theo · chấm phẩy | GCKH 17384 |
| GCKH · Có giấy tờ (dấu phẩy) | 2012 | V/v đăng ký ghi chú kết hôn có thẩm quyền nước ngoài của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Kèm theo · phẩy | Hộp 1901 |
| GCKH · Có giấy tờ (dấu phẩy) | 2013 | V/v đăng ký ghi chú kết hôn có thẩm quyền nước ngoài của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Kèm theo · phẩy | Hộp 1958 |
| GCKH · Có giấy tờ (dấu phẩy) | 2014 | V/v đăng ký ghi chú kết hôn có thẩm quyền nước ngoài của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Kèm theo · phẩy | Hộp 2013 |
| GCKH · Có giấy tờ (dấu phẩy) | 2015 | V/v đăng ký ghi chú kết hôn có thẩm quyền nước ngoài của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Kèm theo · phẩy | Hộp 2076 |
| GCKH · Có giấy tờ (dấu phẩy) | 2016 | V/v đăng ký ghi chú kết hôn có thẩm quyền nước ngoài của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Kèm theo · phẩy | Hộp 2088 |
| GCLH · Ghi chú | 2002 | V/v đăng ký ghi chú ly hôn có thẩm quyền nước ngoài của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | kèm theo · phẩy | 860B / 8923 |
| GCLH · Thông báo | 2002 | Công văn thông báo kết quả giải quyết yêu cầu ghi chú ly hôn của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Hồ sơ kèm theo · phẩy | 860B / 8924–8925 |
| GCLH · Chuyển Bộ Tư pháp | 2002 | Công văn chuyển Bộ Tư pháp hồ sơ xin ghi chú ly hôn của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Hồ sơ kèm theo · phẩy | 860B / 8924–8925 |
| GCLH · Bản án | 2002 | Công văn chuyển Bộ Tư pháp hồ sơ xin ghi chú bản án ly hôn của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Hồ sơ kèm theo · phẩy | 860B / 8923 |
| GCLH · Quyết định | 2002 | Công văn chuyển Bộ Tư pháp hồ sơ xin ghi chú quyết định ly hôn của bà {{wifeName}} và ông {{husbandName}} | Họ tên bà (1), Họ tên ông (2) | — | Hồ sơ kèm theo · phẩy | Đề xuất, cần kiểm tra |
| CC · Điều chỉnh từ … thành … | 2002 | Quyết định về việc chấp thuận cho công dân {{applicantName}} được điều chỉnh {{subject}} từ {{before}} thành {{after}} | Họ tên công dân (1), Mục cải chính (2), Thông tin cũ (3), Thông tin mới (4) | — | Kèm theo · phẩy | CC 8406 / D6 |
| CN · Quyết định UBND | 2025 | Quyết định về việc cho nhận con nuôi của {{fullName}} | Họ tên con nuôi (1) | — | kèm theo · phẩy | CN 23380 |
| QT · Trở lại | 2024 | Về việc xin trở lại quốc tịch Việt Nam của {{title}} {{fullName}} | Họ và tên (1), Ông/bà (3) | — | hồ sơ kèm theo · phẩy | QT 23378 |
| QT · Quyết định cho thôi | 2024 | Quyết định cho thôi quốc tịch Việt Nam của {{title}} {{fullName}} | Họ và tên (1), Ông/bà (3) | — | hồ sơ kèm theo · phẩy | Thôi QT 20634 |

## Phạm vi đối chiếu

Lấy mẫu A4:M22 trên một tab mỗi file, đọc thêm theo tình huống. Số dưới đây đếm ô D bắt đầu bằng Về việc, V/v, Công văn hoặc Quyết định sau khi loại dấu giữ chỗ [ và {{. Không coi số đếm là số hồ sơ đã nghiệm thu. Không suy rộng một hộp cho cả năm.

| File | Tab lấy mẫu đầu | Số câu ứng viên |
|---|---|---:|
| 1986-1989 | CC 01 (226) | 14 |
| 1990 | Hộp 88 · Đăng ký kết hôn | 4 |
| 1991 | Hộp 96 · Đăng ký kết hôn | 4 |
| 1992 | Hộp 109 · Đăng ký kết hôn | 4 |
| 1993 | Hộp 123 · Đăng ký kết hôn | 4 |
| 1994 | Hộp 142 · Đăng ký kết hôn | 4 |
| 1995 | ĐKKH · Hộp 181 | 4 |
| 1996 | Hộp 217 · Đăng ký kết hôn | 4 |
| 1997 | Hộp 267 · Đăng ký kết hôn | 3 |
| 1998 | Hộp 340 · Đăng ký kết hôn | 3 |
| 1999 | Hộp 418 · Đăng ký kết hôn | 4 |
| 2000 | ĐKKH · Hộp 520 | 4 |
| 2001 | Hộp 626 · Đăng ký kết hôn | 4 |
| 2002 | Hộp 739 · Đăng ký kết hôn | 4 |
| 2003 | Hộp 978A · Ghi chú ly hôn 01–28 | 18 |
| 2004 | ĐKKH · Hộp 1005 | 4 |
| 2005 | Hộp 1246 · Ghi chú kết hôn | 0 |
| 2006 | Hộp 1333–1348 · Ghi chú kết hôn | 3 |
| 2007 | Hộp 1437 · Ghi chú kết hôn | 1 |
| 2008 | GCKH 15742 (16310) | 1 |
| 2009 | GCKH 16500…16565 (17071…17136) · Trích lục | 3 |
| 2010 | GCKH 17384–17393 (17979…17988) | 3 |
| 2011 | Hộp 1800 · Ghi chú kết hôn | 1 |
| 2012 | Hộp 1901 · Ghi chú kết hôn | 9 |
| 2013 | Hộp 1958 · Ghi chú kết hôn 01–08 | 6 |
| 2014 | Hộp 2013 · Ghi chú kết hôn | 10 |
| 2015 | Hộp 2076 · Ghi chú kết hôn 01–14 | 14 |
| 2016 | Hộp 2088 · Ghi chú kết hôn 01–02 | 4 |
| 2017 | Hộp 2089 · Xác nhận quốc tịch 1767–2448 | 7 |
| 2018 | Hộp 2089 · Xác nhận quốc tịch 351–3377 | 13 |
| 2019 | Hộp 2090 · Xác nhận quốc tịch 3318 | 7 |
| 2020 | Hộp 2090 · Xác nhận quốc tịch 273–1987 | 8 |
| 2021 | CN 23351 (20617) | 1 |
| 2022 | Hộp 2092 · Xác nhận quốc tịch 283–3702 | 14 |
| 2023 | CN 23365 (20625) | 3 |
| 2024 | CN 23374 (20630) | 0 |
| 2025 | CN 23380 (20636) | 1 |

## Khác biệt cần lưu ý

- ĐKKH 1990 hộp 88 và 2002 hộp 739 có công thức D4 viết Bà trước Ông, kết thúc bằng dấu chấm rồi ngoặc. H–O là hai tên, ký hiệu, ngày, tờ, giấy tờ, tác giả, ghi chú. Các tệp cũ có thể trống cột B. Trong A1:O30 của hộp ĐKKH đầu ở 2007, 2008, 2011–2014 có dạng số/UBT. 2015 và 2016 có số dạng 01:01/năm, một số ô công thức trả về số serial ở chế độ đọc thô. Chỉ gợi ý các năm này. Không tự đổi B từ ngày, không thêm hậu tố cho năm khác.
- GCKH 2005 hộp 1246 lấy thêm các HS tiếp theo nhưng chưa đủ câu hoàn chỉnh. Các mẫu 2006–2009 và 2011 có dạng V/v, năm 2010 có cả Về việc, ký hiệu STP-XN, tác giả UBND Tỉnh Đồng Nai. Mẫu năm 2011 có tác giả Sở Tư pháp tỉnh Đồng Nai. Không đồng nhất toàn bộ nhóm trước 2012.
- Hộp 860B năm 2002 đọc A4:M22 trên cả ba tab. HS 8923 có V/v và công văn chuyển hồ sơ bản án, có ngoặc “kèm theo” chữ thường. HS 8924–8925 có thông báo kết quả và chuyển Bộ Tư pháp, danh sách “Hồ sơ kèm theo” dùng dấu phẩy. Thấy ký hiệu HT.STP, tên bà trước ông, tác giả Sở Tư pháp tỉnh Đồng Nai. Có giấy ủy quyền, giấy chứng nhận kết hôn và bản án. Không đưa số bản án cá nhân vào gợi ý.
- CC 2002 tab CC 8406 có các cột H–Q và D6 dùng từ … thành …. KS 2014 có cả cột kết quả từ H nên **không dán H mặc định vào file này**. H của ứng dụng chỉ xuất trường theo thứ tự form rồi số, ngày, tờ, giấy tờ, tác giả, ghi chú. Luôn kiểm tra tiêu đề đích.
- 2024 đọc thêm A1:G22 các tab QT 23377, 23377/1, QT 23378, Thôi QT 20634. Có Xác nhận có, xin trở lại và quyết định cho thôi, phân biệt ông/bà viết nguyên và danh xưng riêng. 2025 CN 23380 có QĐ-UBND và ngoặc chữ thường.
- Chưa kiểm chứng đủ mọi năm cho KS, KT, CNGT, TLHT, XNTTHN, mẫu có cha mẹ, trích lục, thông báo hoặc giấy chứng nhận độc lập. Không có phép so sánh tự động với toàn bộ bảng thật.
