# Danh Mục Tài Nguyên Đồ Họa & Giấy Phép Mini-game (ASSETS.md)
**Dự án**: STP Archive - Phân hệ Giải Trí Nội Bộ
**Phiên bản**: 1.0 (Pixel Art Cozy Stardew-inspired Edition)
**Ngày cập nhật**: 19/11/2026

---

## 1. Nguyên Tắc Bản Quyền & Giấy Phép
- **Tự vẽ & Thủ tục mã hóa (100% Procedural / Self-authored)**: Toàn bộ sprite và cảnh quan trong mini-game Caro "Phòng Hồ Sơ" được lập trình và sinh tự động bằng mã HTML5 Canvas 2D theo phong cách pixel art lấy cảm hứng từ Stardew Valley.
- **Không sao chép (Non-infringing)**: Không sử dụng bất kỳ tệp hình ảnh (.png), mô hình, tệp âm thanh (.wav/.mp3) hoặc mã nguồn gốc nào từ game Stardew Valley hay các cơ quan chính phủ.
- **Giấy phép áp dụng**: **CC0 1.0 Universal (Public Domain Dedication)** và mã nguồn mở nội bộ cho cơ quan tư pháp.

---

## 2. Bảng Danh Mục Sprites & Procedural Placeholders

| Tên Sprite / Cảnh quan | Kích thước Logic | Định dạng / Nguồn | Giấy phép | Mô tả chi tiết |
|:---|:---:|:---:|:---:|:---|
| `bg_office_desk` | 384x216 px | Procedural Canvas Cache | Tự tạo (CC0) | Mặt bàn gỗ sồi sẫm vân dither 3/4 top-down, phào gỗ chân tường. |
| `dossier_folder_open` | 208x192 px | Procedural Canvas Cache | Tự tạo (CC0) | Bìa hồ sơ lưu trữ mở, gáy xoắn ốc 3 lỗ bấm, kẹp bướm vàng đồng. |
| `paper_grid_15x15` | 180x180 px | Procedural Canvas Cache | Tự tạo (CC0) | Giấy kẻ ô vuông xanh nhạt 12x12 px (phóng to 16x16 px), 5 điểm thiên nguyên. |
| `stamp_mark_x` | 12x12 & 16x16 px | Procedural Canvas | Tự tạo (CC0) | Dấu mộc tròn mực đỏ son có dấu tích kiểm duyệt ở tâm. |
| `stamp_mark_o` | 12x12 & 16x16 px | Procedural Canvas | Tự tạo (CC0) | Dấu mộc vuông mực xanh dương có vòng tròn rỗng lưu trữ. |
| `stamp_handle_anim` | 16x20 px (5 frames) | Procedural Canvas Animation | Tự tạo (CC0) | Hoạt ảnh đóng mộc: nhấc -> hạ -> ép (squash 1px) -> nảy nhẹ -> nhấc. |
| `ink_splatter_particles` | 2x2 px dots | Particle Engine | Tự tạo (CC0) | Tia hạt mực 2x2 px bắn ra khi con dấu ép mạnh lên giấy. |
| `desk_lamp_bloom` | 84x84 px | Radial Gradient Additive | Tự tạo (CC0) | Vòng sáng ấm đèn bàn văn phòng nhấp nháy 0.08 alpha. |
| `office_window_sky` | 34x26 px | DayNight Procedural | Tự tạo (CC0) | Bầu trời theo giờ thực tế: ngày trời xanh mây trôi, hoàng hôn, đêm có sao nhấp nháy. |
| `pothos_plant_leaves` | 24x18 px | Sin-wave Procedural | Tự tạo (CC0) | Chậu cây trầu bà đất nung rủ lá đung đưa tự nhiên theo hàm sin. |
| `teacup_steam` | 14x14 px (4 frames) | Particle System | Tự tạo (CC0) | Tách trà sứ bốc hơi nước nhẹ nhàng mỗi 380ms. |
| `crt_monitor` | 38x34 px | Procedural Canvas | Tự tạo (CC0) | Máy tính CRT thập niên 90 hiển thị màn hình photpho xanh lá `>READY`. |
| `scales_of_justice` | 14x16 px | Procedural Canvas | Tự tạo (CC0) | Cân công lý bằng đồng mini để bàn, lắc nhẹ khi có người thắng cuộc. |
| `seal_approved_big` | 108x36 px | Procedural Canvas | Tự tạo (CC0) | Dấu mộc chữ nhật "ĐÃ DUYỆT" nghiêng 8 độ khi kết thúc ván thắng. |
| `seal_draw_big` | 108x36 px | Procedural Canvas | Tự tạo (CC0) | Dấu mộc chữ nhật "HÒA CỜ" xám xanh khi ván đấu hòa. |
| `confetti_paper` | 3x2 px ribbons | Particle System | Tự tạo (CC0) | Pháo giấy confetti nhiều màu rơi chúc mừng chiến thắng. |
| `desk_fan` | 16x16 px (4 frames) | Procedural Canvas | Tự tạo (CC0) | Quạt bàn quay cánh 4 frame tạo sức sống cho văn phòng. |
| `ludo_board_15x15` | 240x240 px | Procedural Canvas Cache | Tự tạo (CC0) | Bàn cờ luân chuyển hồ sơ 15x15 ô, 52 ô công văn, 4 khay chờ, 4 đường về nhà. |
| `dossier_piece_4colors` | 14x14 px | Procedural Canvas | Tự tạo (CC0) | 4 tập hồ sơ buộc ruy băng mang biểu tượng ●, ■, ★, ▲ cho 4 màu tư pháp. |
| `archive_cabinet_goal` | 48x48 px (3x3 ô) | Procedural Canvas | Tự tạo (CC0) | Tủ lưu trữ hồ sơ quốc gia 4 ngăn kéo gỗ có nhãn màu và khóa đồng thau. |
| `stamp_bo_sung` | 52x22 px | Procedural Canvas | Tự tạo (CC0) | Dấu mộc đỏ "BỔ SUNG" nghiêng -8 độ khi đá quân đối phương. |
| `stamp_da_duyet_goal` | 52x22 px | Procedural Canvas | Tự tạo (CC0) | Dấu mộc xanh "ĐÃ DUYỆT" kèm pháo giấy confetti khi hồ sơ về đích tủ lưu trữ. |
| `wooden_dice_tray` | 32x32 px | Procedural Canvas | Tự tạo (CC0) | Khay xúc xắc gỗ sồi với xúc xắc 20x20 lăn nảy theo hàm easeOutBounce. |
| `civil_servant_avatars` | 16x32 px | Procedural Canvas | Tự tạo (CC0) | 4 avatar cán bộ tư pháp (tiếp nhận, hộ tịch, lưu trữ, thẩm tra) đeo huy hiệu. |

---

## 3. Bảng Màu Chuẩn (40 Màu Tối Đa - `palette.js`)
- **Giấy da / Bìa hồ sơ**: `#f7eed7`, `#f2e4c4`, `#e3cf9f`, `#c9b27c`, `#b5a17a`
- **Gỗ nội thất**: `#a8703f`, `#8a5a34`, `#5e3b22`, `#4a2810`, `#2b1d14`
- **Mực đỏ son (X)**: `#c0392b`, `#8e2a20`, `#ff6b6b`, `#f07b76`
- **Mực xanh lưu trữ (O)**: `#2f5d8a`, `#1f3b5c`, `#5dade2`, `#3498db`
- **Đồng & Kẹp kim loại**: `#e0b040`, `#a8801f`, `#fed16b`, `#855b0a`
- **Cây cảnh & Xanh lá**: `#6aa84f`, `#3f7a34`, `#78c657`, `#5a9e32`
- **Tường & Navy đêm**: `#14213d`, `#0c1424`, `#2c1d11`, `#3a200f`
- **Trắng ngà & Viền**: `#fff8e7`, `#ffffff`, `#2b1d14`

---

## 4. Âm Thanh (WebAudio Synthesis)
- **Cộp dấu mộc**: Sóng tam giác tần số 140Hz -> 45Hz suy giảm trong 0.08s (tiếng gõ gỗ đầm chắc).
- **Chuông thắng**: Hợp âm arpeggio chiptune C-E-G (523Hz, 659Hz, 783Hz).
- **Mặc định**: Tắt âm thanh (`isMuted = true`), âm lượng thấp an toàn cho văn phòng.
