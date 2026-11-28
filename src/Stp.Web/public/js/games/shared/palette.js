// Bảng màu 40 màu chuẩn phong cách Stardew Valley cho Game "Phòng Hồ Sơ"
// Định nghĩa 1 lần duy nhất, mọi renderer và sprite chỉ dùng màu trong bảng này.

export const PALETTE = {
  // Giấy kem văn thư (3 tông)
  PAPER_LIGHT: '#fff8e7',
  PAPER_BASE: '#f2e4c4',
  PAPER_MID: '#e3cf9f',
  PAPER_DARK: '#c9b27c',
  PAPER_LINE: '#a3c2c2', // Nét kẻ caro xanh nhạt
  PAPER_SHADOW: '#a89363',

  // Gỗ bàn làm việc & nẹp hồ sơ (3 tông)
  WOOD_HIGHLIGHT: '#c68c53',
  WOOD_BASE: '#a8703f',
  WOOD_MID: '#8a5a34',
  WOOD_DARK: '#5e3b22',
  WOOD_DEEP: '#3d2514',

  // Mực đỏ son - Quân X (3 tông)
  RED_LIGHT: '#e74c3c',
  RED_BASE: '#c0392b',
  RED_DARK: '#8e2a20',
  RED_DEEP: '#5c1710',

  // Mực xanh hồ sơ - Quân O (3 tông)
  BLUE_LIGHT: '#4a90e2',
  BLUE_BASE: '#2f5d8a',
  BLUE_DARK: '#1f3b5c',
  BLUE_DEEP: '#122338',

  // Vàng đồng kim loại (ghim kẹp, đèn bàn) (3 tông)
  BRONZE_LIGHT: '#f5d76e',
  BRONZE_BASE: '#e0b040',
  BRONZE_DARK: '#a8801f',
  BRONZE_DEEP: '#6e5312',

  // Xanh cây cảnh văn phòng (3 tông)
  PLANT_LIGHT: '#8cd462',
  PLANT_BASE: '#6aa84f',
  PLANT_DARK: '#3f7a34',
  PLANT_DEEP: '#274e13',

  // Tường & phông nền văn phòng ấm
  WALL_BASE: '#eddcc2',
  WALL_DARK: '#d6c09f',
  FLOOR_DARK: '#2d1f18',

  // Nền tối & bóng (Navy)
  NAVY_LIGHT: '#253557',
  NAVY_BASE: '#14213d',
  NAVY_DARK: '#0c1424',

  // Viền tối (Selective outline) & Đen
  OUTLINE: '#2b1d14',
  WHITE: '#ffffff',
  BLACK: '#000000',

  // Chi tiết đặc biệt
  COFFEE_STAIN: '#b59368', // Vết ố cà phê dither
  STAMP_INK_RED: '#b52b27',
  STAMP_INK_BLUE: '#23507a',
  CRT_SCREEN_BG: '#12251a',
  CRT_SCREEN_GLOW: '#33cc66',
  GOLDEN_AMBER: '#ffb347',
  NIGHT_SKY: '#090d1f',
  DAY_SKY: '#87ceeb',
  SUNSET_SKY: '#e67e22'
};

// Helper chuyển hex sang RGB để vẽ dither / alpha
export function hexToRgb(hex) {
  const clean = hex.replace('#', '');
  const bigint = parseInt(clean, 16);
  return {
    r: (bigint >> 16) & 255,
    g: (bigint >> 8) & 255,
    b: (bigint >> 0) & 255
  };
}
