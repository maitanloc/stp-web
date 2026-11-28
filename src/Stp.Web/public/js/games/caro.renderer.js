// Caro "Phòng Hồ Sơ" HTML5 Canvas 2D Renderer (ES Module)
// Bối cảnh: Phòng lưu trữ hồ sơ tư pháp phong cách Stardew Valley ấm áp, chi tiết dày
// Kích thước logic: 384x216 px (16:9), tile 12x12 px (toàn cảnh 180x180) / phóng to 16x16 px có pan
// Đồ họa pixel chuẩn: ctx.imageSmoothingEnabled = false, integer scaling, offscreen canvas cache, particles, day-night

import { PALETTE } from './shared/palette.js';
import { RenderTarget2D, AmbientLighting, CameraShake, ParticleSystem, dayNight, Tween } from './pixel-core.js';

export class CaroRenderer {
  constructor(canvas, dotNetRef) {
    this.canvas = canvas;
    this.ctx = canvas.getContext('2d');
    this.dotNetRef = dotNetRef;

    // Logic resolution: 384x216 (chuẩn 16:9 Stardew-like)
    this.logicWidth = 384;
    this.logicHeight = 216;

    // Thiết lập kích thước canvas thực tế chuẩn pixel
    this.canvas.width = this.logicWidth;
    this.canvas.height = this.logicHeight;
    this.ctx.imageSmoothingEnabled = false;

    // Two-Pass Pipeline RenderTarget & Ambient Lighting
    this.rt = new RenderTarget2D(this.logicWidth, this.logicHeight);
    this.lighting = new AmbientLighting(this.logicWidth, this.logicHeight);

    // Board configuration
    this.boardSize = 15;
    this.isZoomed = false; // false = 12x12 px/ô (overview), true = 16x16 px/ô (zoomed)
    this.cellSize = 12;    // Current cell size in logic pixels
    this.boardOriginX = 102; // Overview X position
    this.boardOriginY = 24;  // Overview Y position

    // Pan offsets for zoom mode
    this.panX = 0;
    this.panY = 0;
    this.isPanning = false;
    this.panStartX = 0;
    this.panStartY = 0;

    // Game state passed from Blazor / Vue
    this.state = null;
    this.animFrame = null;
    this.lastProcessedMove = null;

    // Hover state
    this.hoverTile = null;

    // Offscreen cached background (vẽ 1 lần duy nhất để đạt 60fps)
    this.bgCanvas = null;
    this.bgCtx = null;

    // Core FX
    this.particles = new ParticleSystem(300);
    this.cameraShake = new CameraShake();
    this.dayNight = dayNight;

    // 5-frame stamping animation
    this.stampingAnim = null; // { r, c, player, frame, totalFrames: 5, startMs }

    // Steaming tea & living office timers
    this.lastSteamTime = 0;
    this.fanFrame = 0;
    this.lastFanTick = 0;

    // Seeded random for deterministic coffee stain & wood grain
    this.randomSeed = 1994;

    this.lastTime = performance.now();

    // Event references for clean teardown
    this._onMouseMove = (e) => this.onMouseMove(e);
    this._onMouseLeave = () => { this.hoverTile = null; };
    this._onClick = (e) => this.onClick(e);
    this._onMouseDown = (e) => this.onMouseDown(e);
    this._onMouseUp = () => { this.isPanning = false; };

    this.init();
  }

  pseudoRandom() {
    this.randomSeed = (this.randomSeed * 9301 + 49297) % 233280;
    return this.randomSeed / 233280;
  }

  async init() {
    this.createStaticBackground();
    this.bindEvents();
    this.startLoop();
  }

  setupCanvas() {
    this.ctx.imageSmoothingEnabled = false;
    this.updateScale();

    this.resizeObserver = new ResizeObserver(() => {
      this.updateScale();
    });
    this.resizeObserver.observe(this.canvas.parentElement || document.body);
  }

  updateScale() {
    this.canvas.width = this.logicWidth;
    this.canvas.height = this.logicHeight;
    this.ctx.imageSmoothingEnabled = false;
  }

  // ==========================================
  // [B2] CẢNH TĨNH VĂN PHÒNG HỒ SƠ (OFFSCREEN CACHE)
  // ==========================================
  createStaticBackground() {
    this.bgCanvas = document.createElement('canvas');
    this.bgCanvas.width = this.logicWidth;
    this.bgCanvas.height = this.logicHeight;
    this.bgCtx = this.bgCanvas.getContext('2d');
    this.bgCtx.imageSmoothingEnabled = false;

    const ctx = this.bgCtx;

    // 1. Phông nền tường văn phòng (y: 0..40)
    ctx.fillStyle = PALETTE.WALL_BASE;
    ctx.fillRect(0, 0, this.logicWidth, 40);

    // Phào chỉ gỗ chân tường (y: 36..40)
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.fillRect(0, 36, this.logicWidth, 4);
    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(0, 37, this.logicWidth, 2);

    // 2. Kệ sách & Tủ hồ sơ phía sau
    this.drawFilingCabinet(ctx, 4, 4, 40, 32);
    this.drawBookshelf(ctx, 332, 6, 48, 28);

    // Khung cửa sổ tĩnh (trời bên trong sẽ được vẽ động mỗi frame)
    this.drawOfficeWindowFrame(ctx, 270, 4, 34, 26);

    // 3. Mặt bàn gỗ lớn sồi sẫm màu (Góc nhìn 3/4 top-down, y: 40..216)
    this.drawWoodenDeskSurface(ctx, 0, 40, this.logicWidth, 176);

    // 4. Góc làm việc bên trái - Bàn Người chơi A (x: 4..74, y: 46..210)
    this.drawPlayerDeskA(ctx, 4, 46, 70, 164);

    // 5. Góc làm việc bên phải - Bàn Người chơi B / Bot CRT (x: 310..380, y: 46..210)
    this.drawPlayerDeskB(ctx, 310, 46, 70, 164);

    // 6. Tập hồ sơ lưu trữ mở ở giữa (Bàn cờ Caro) (x: 88..298, y: 18..210)
    this.drawDossierFolder(ctx, 88, 18, 208, 192);

    // 7. Thanh Header gỗ nẹp giấy trên cùng (y: 0..16)
    this.drawTopHeaderBar(ctx, 0, 0, this.logicWidth, 16);
  }

  drawTopHeaderBar(ctx, x, y, w, h) {
    ctx.fillStyle = PALETTE.WOOD_DEEP;
    ctx.fillRect(x, y, w, h);
    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(x, y + 1, w, h - 2);

    const tagW = 160;
    const tagX = Math.round((w - tagW) / 2);
    ctx.fillStyle = PALETTE.PAPER_DARK;
    ctx.fillRect(tagX - 1, y + 2, tagW + 2, 12);
    ctx.fillStyle = PALETTE.PAPER_BASE;
    ctx.fillRect(tagX, y + 3, tagW, 10);

    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.fillRect(tagX + 3, y + 6, 3, 3);
    ctx.fillRect(tagX + tagW - 6, y + 6, 3, 3);

    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.font = '8px monospace';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText('⚖ PHÒNG HỒ SƠ - GIẢI LAO ⚖', w / 2, y + 8);
  }

  drawWoodenDeskSurface(ctx, x, y, w, h) {
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.fillRect(x, y, w, h);

    ctx.fillStyle = PALETTE.WOOD_BASE;
    ctx.fillRect(x, y + 2, w, h - 4);

    ctx.fillStyle = PALETTE.WOOD_MID;
    for (let row = y + 4; row < y + h - 4; row += 10) {
      ctx.fillRect(x, row, w, 1);
      for (let vx = x + 15; vx < x + w; vx += 55) {
        ctx.fillRect(vx, row + 1, 6, 1);
        ctx.fillRect(vx + 2, row + 2, 4, 1);
      }
    }
  }

  drawFilingCabinet(ctx, x, y, w, h) {
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x, y, w, h);
    ctx.fillStyle = PALETTE.NAVY_LIGHT;
    ctx.fillRect(x + 1, y + 1, w - 2, h - 2);

    // Ngăn kéo 1
    ctx.fillStyle = PALETTE.NAVY_BASE;
    ctx.fillRect(x + 2, y + 3, w - 4, 8);
    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.fillRect(x + w / 2 - 3, y + 6, 6, 2);

    // Ngăn kéo 2 (hé mở 2px, thấy giấy bên trong)
    ctx.fillStyle = PALETTE.PAPER_BASE;
    ctx.fillRect(x + 3, y + 13, w - 6, 2);
    ctx.fillStyle = PALETTE.NAVY_BASE;
    ctx.fillRect(x + 1, y + 14, w - 2, 8);
    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.fillRect(x + w / 2 - 3, y + 17, 6, 2);

    // Ngăn kéo 3
    ctx.fillStyle = PALETTE.NAVY_BASE;
    ctx.fillRect(x + 2, y + 24, w - 4, 7);
    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.fillRect(x + w / 2 - 3, y + 26, 6, 2);
  }

  drawBookshelf(ctx, x, y, w, h) {
    ctx.fillStyle = PALETTE.WOOD_DEEP;
    ctx.fillRect(x, y, w, h);
    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(x + 2, y + 2, w - 4, h - 4);

    const bookColors = [PALETTE.RED_BASE, PALETTE.BLUE_BASE, PALETTE.PAPER_DARK, PALETTE.BRONZE_DARK];
    let bx = x + 4;
    for (let i = 0; i < 4; i++) {
      ctx.fillStyle = bookColors[i % bookColors.length];
      ctx.fillRect(bx, y + 6, 4, 18);
      ctx.fillStyle = PALETTE.PAPER_LIGHT;
      ctx.fillRect(bx + 1, y + 8, 2, 3);
      bx += 5;
    }

    // Chậu cây trầu bà đất nung
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.fillRect(x + 26, y + 12, 10, 10);
    ctx.fillStyle = PALETTE.PLANT_BASE;
    ctx.fillRect(x + 24, y + 8, 14, 6);
  }

  drawOfficeWindowFrame(ctx, x, y, w, h) {
    ctx.fillStyle = PALETTE.WOOD_DEEP;
    ctx.fillRect(x, y, w, h);

    // Rèm cửa caro nhỏ 2 bên
    ctx.fillStyle = PALETTE.RED_LIGHT;
    ctx.fillRect(x + 2, y + 2, 4, h - 4);
    ctx.fillRect(x + w - 6, y + 2, 4, h - 4);
  }

  drawPlayerDeskA(ctx, x, y, w, h) {
    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(x, y, w, h);
    ctx.fillStyle = PALETTE.WOOD_BASE;
    ctx.fillRect(x + 2, y + 2, w - 4, h - 4);

    // 1. Ghế xoay đệm da nâu
    ctx.fillStyle = PALETTE.WOOD_DEEP;
    ctx.fillRect(x + 8, y + 14, 32, 40);
    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(x + 10, y + 16, 28, 36);

    // 2. Avatar Pixel 16x32 (Công chức tư pháp nam/nữ)
    this.drawAvatarPlaceholder(ctx, x + 16, y + 20, 'A');

    // 3. Bảng tên gỗ pixel "NGƯỜI CHƠI (X)"
    ctx.fillStyle = PALETTE.WOOD_DEEP;
    ctx.fillRect(x + 6, y + 70, 58, 14);
    ctx.fillStyle = PALETTE.BRONZE_LIGHT;
    ctx.fillRect(x + 8, y + 72, 54, 10);
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.font = '6px monospace';
    ctx.textAlign = 'center';
    ctx.fillText('NV HỒ SƠ [X]', x + 35, y + 80);

    // 4. Đồng hồ cơ để bàn
    this.drawDeskClock(ctx, x + 8, y + 92);

    // 5. Khay mộc đóng dấu đỏ son
    this.drawStampPad(ctx, x + 38, y + 94, 'red');

    // 6. Cân công lý pixel nhỏ trên bàn
    this.drawScalesOfJustice(ctx, x + 20, y + 128, 0);

    // 7. Chồng hồ sơ tài liệu lưu trữ
    this.drawDocumentStack(ctx, x + 12, y + 148, 4);
  }

  drawPlayerDeskB(ctx, x, y, w, h) {
    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(x, y, w, h);
    ctx.fillStyle = PALETTE.WOOD_BASE;
    ctx.fillRect(x + 2, y + 2, w - 4, h - 4);

    // 1. Máy tính CRT thập niên 90
    this.drawCrtComputer(ctx, x + 10, y + 14);

    // 2. Bảng tên pixel "ĐỐI THỦ (O)"
    ctx.fillStyle = PALETTE.WOOD_DEEP;
    ctx.fillRect(x + 6, y + 70, 58, 14);
    ctx.fillStyle = PALETTE.PAPER_DARK;
    ctx.fillRect(x + 8, y + 72, 54, 10);
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.font = '6px monospace';
    ctx.textAlign = 'center';
    ctx.fillText('ĐỐI THỦ [O]', x + 35, y + 80);

    // 3. Tách trà ấm bốc khói
    this.drawTeaCup(ctx, x + 12, y + 94);

    // 4. Khay mộc đóng dấu xanh hồ sơ
    this.drawStampPad(ctx, x + 40, y + 94, 'blue');

    // 5. Chồng hồ sơ cao hơn bên đối thủ
    this.drawDocumentStack(ctx, x + 14, y + 130, 6);
  }

  drawAvatarPlaceholder(ctx, x, y, type) {
    ctx.fillStyle = PALETTE.PAPER_LIGHT;
    ctx.fillRect(x + 2, y + 2, 12, 10);

    ctx.fillStyle = type === 'A' ? PALETTE.WOOD_DARK : PALETTE.NAVY_BASE;
    ctx.fillRect(x + 1, y, 14, 4);
    ctx.fillRect(x, y + 2, 3, 6);

    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x + 4, y + 5, 2, 2);
    ctx.fillRect(x + 10, y + 5, 2, 2);

    ctx.fillStyle = PALETTE.BRONZE_DARK;
    ctx.strokeRect(x + 3, y + 4, 4, 4);
    ctx.strokeRect(x + 9, y + 4, 4, 4);
    ctx.fillRect(x + 7, y + 5, 2, 1);

    ctx.fillStyle = type === 'A' ? PALETTE.BLUE_BASE : PALETTE.RED_BASE;
    ctx.fillRect(x, y + 12, 16, 14);
    ctx.fillStyle = PALETTE.WHITE_IVORY;
    ctx.fillRect(x + 6, y + 12, 4, 6);
    ctx.fillStyle = PALETTE.RED_DARK;
    ctx.fillRect(x + 7, y + 14, 2, 5);

    ctx.fillStyle = PALETTE.NAVY_DEEP;
    ctx.fillRect(x + 2, y + 26, 12, 6);
  }

  drawCrtComputer(ctx, x, y) {
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x, y, 38, 30);
    ctx.fillStyle = PALETTE.PAPER_DARK;
    ctx.fillRect(x + 1, y + 1, 36, 28);

    ctx.fillStyle = PALETTE.NAVY_DEEP;
    ctx.fillRect(x + 4, y + 4, 30, 20);

    // Chữ xanh lá photpho máy tính ">READY"
    ctx.fillStyle = PALETTE.PLANT_LIGHT;
    ctx.font = '5px monospace';
    ctx.textAlign = 'left';
    ctx.fillText('>READY', x + 6, y + 12);
    ctx.fillRect(x + 6, y + 15, 4, 1);

    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x + 12, y + 30, 14, 4);
    ctx.fillRect(x + 8, y + 34, 22, 2);
  }

  drawDeskClock(ctx, x, y) {
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.beginPath();
    ctx.arc(x + 11, y + 11, 11, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.beginPath();
    ctx.arc(x + 11, y + 11, 10, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = PALETTE.WHITE_IVORY;
    ctx.beginPath();
    ctx.arc(x + 11, y + 11, 8, 0, Math.PI * 2);
    ctx.fill();

    ctx.strokeStyle = PALETTE.OUTLINE;
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.moveTo(x + 11, y + 11);
    ctx.lineTo(x + 11, y + 6);
    ctx.moveTo(x + 11, y + 11);
    ctx.lineTo(x + 15, y + 11);
    ctx.stroke();

    ctx.fillStyle = PALETTE.RED_BASE;
    ctx.fillRect(x + 10, y + 10, 2, 2);
  }

  drawStampPad(ctx, x, y, color) {
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x, y, 18, 14);
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.fillRect(x + 1, y + 1, 16, 12);

    ctx.fillStyle = color === 'red' ? PALETTE.RED_BASE : PALETTE.BLUE_BASE;
    ctx.fillRect(x + 3, y + 3, 12, 8);
    ctx.fillStyle = color === 'red' ? PALETTE.RED_LIGHT : PALETTE.BLUE_LIGHT;
    ctx.fillRect(x + 4, y + 4, 4, 3);
  }

  drawTeaCup(ctx, x, y) {
    ctx.fillStyle = PALETTE.PAPER_DARK;
    ctx.fillRect(x - 2, y + 10, 16, 2);

    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x, y + 2, 12, 9);
    ctx.fillStyle = PALETTE.WHITE_IVORY;
    ctx.fillRect(x + 1, y + 3, 10, 7);

    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(x + 2, y + 3, 8, 2);

    ctx.fillStyle = PALETTE.WHITE_IVORY;
    ctx.fillRect(x + 12, y + 4, 3, 5);
    ctx.fillStyle = PALETTE.WOOD_BASE;
    ctx.fillRect(x + 13, y + 5, 1, 3);
  }

  drawScalesOfJustice(ctx, x, y, tilt = 0) {
    ctx.fillStyle = PALETTE.BRONZE_DARK;
    ctx.fillRect(x + 6, y, 2, 14);
    ctx.fillRect(x + 2, y + 14, 10, 2);

    // Cần cân nghiêng
    const ty = Math.round(tilt);
    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.fillRect(x, y + 2 - ty, 14, 2);

    // 2 đĩa cân
    ctx.fillStyle = PALETTE.BRONZE_LIGHT;
    ctx.fillRect(x - 1, y + 6 - ty, 4, 2);
    ctx.fillRect(x + 11, y + 6 + ty, 4, 2);
  }

  drawDocumentStack(ctx, x, y, sheets = 4) {
    for (let i = 0; i < sheets; i++) {
      const sy = y - i * 3;
      const ox = (i % 2 === 0) ? 0 : 1;
      ctx.fillStyle = PALETTE.OUTLINE;
      ctx.fillRect(x + ox, sy, 34, 4);
      ctx.fillStyle = (i % 2 === 0) ? PALETTE.PAPER_BASE : PALETTE.PAPER_LIGHT;
      ctx.fillRect(x + ox + 1, sy + 1, 32, 2);
    }
  }

  drawDossierFolder(ctx, x, y, w, h) {
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x, y, w, h);

    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.fillRect(x + 1, y + 1, 12, h - 2);

    const holeYs = [y + 30, y + Math.round(h / 2), y + h - 30];
    for (const hy of holeYs) {
      ctx.fillStyle = PALETTE.OUTLINE;
      ctx.beginPath();
      ctx.arc(x + 8, hy, 4, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = PALETTE.PAPER_DARK;
      ctx.beginPath();
      ctx.arc(x + 8, hy, 2.5, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.fillStyle = PALETTE.BRONZE_LIGHT;
    for (let sy = y + 10; sy < y + h - 10; sy += 12) {
      ctx.fillRect(x + 4, sy, 8, 2);
      ctx.fillStyle = PALETTE.BRONZE_DARK;
      ctx.fillRect(x + 5, sy + 1, 6, 1);
      ctx.fillStyle = PALETTE.BRONZE_LIGHT;
    }

    const paperX = x + 13;
    const paperY = y + 3;
    const paperW = w - 16;
    const paperH = h - 6;

    ctx.fillStyle = PALETTE.PAPER_DARK;
    ctx.fillRect(paperX, paperY, paperW, paperH);
    ctx.fillStyle = PALETTE.PAPER_BASE;
    ctx.fillRect(paperX + 1, paperY + 1, paperW - 2, paperH - 2);

    this.drawCoffeeStain(ctx, paperX + paperW - 36, paperY + paperH - 36, 28);
    this.drawButterflyClip(ctx, x + Math.round(w / 2) - 8, y - 2);
    this.drawCaroGrid(ctx, this.boardOriginX, this.boardOriginY, 15, 12);
  }

  drawCoffeeStain(ctx, cx, cy, radius) {
    ctx.fillStyle = PALETTE.COFFEE_STAIN;
    for (let dy = -radius; dy <= radius; dy += 2) {
      for (let dx = -radius; dx <= radius; dx += 2) {
        const dist = Math.sqrt(dx * dx + dy * dy);
        if (dist >= radius - 5 && dist <= radius) {
          if ((dx + dy) % 4 === 0) {
            ctx.fillRect(cx + dy, cy + dy, 1, 1);
          }
        } else if (dist < radius - 5 && dist > radius - 12) {
          if ((dx * 3 + dy * 7) % 8 === 0) {
            ctx.fillRect(cx + dx, cy + dy, 1, 1);
          }
        }
      }
    }
  }

  drawButterflyClip(ctx, x, y) {
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x - 1, y, 18, 9);
    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.fillRect(x, y + 1, 16, 7);
    ctx.fillStyle = PALETTE.BRONZE_LIGHT;
    ctx.fillRect(x + 2, y + 2, 12, 2);

    ctx.fillStyle = PALETTE.BRONZE_DARK;
    ctx.fillRect(x + 4, y - 4, 2, 5);
    ctx.fillRect(x + 10, y - 4, 2, 5);
    ctx.fillRect(x + 4, y - 4, 8, 2);
  }

  drawCaroGrid(ctx, ox, oy, size, cellSize) {
    ctx.strokeStyle = PALETTE.PAPER_LINE;
    ctx.lineWidth = 1;

    for (let i = 0; i < size; i++) {
      const y = Math.round(oy + i * cellSize + cellSize / 2) + 0.5;
      ctx.beginPath();
      ctx.moveTo(ox + cellSize / 2, y);
      ctx.lineTo(ox + (size - 1) * cellSize + cellSize / 2, y);
      ctx.stroke();

      const x = Math.round(ox + i * cellSize + cellSize / 2) + 0.5;
      ctx.beginPath();
      ctx.moveTo(x, oy + cellSize / 2);
      ctx.lineTo(x, oy + (size - 1) * cellSize + cellSize / 2);
      ctx.stroke();
    }

    const starPoints = [
      [7, 7],
      [3, 3],
      [3, 11],
      [11, 3],
      [11, 11]
    ];
    ctx.fillStyle = PALETTE.BLUE_DARK;
    for (const [sr, sc] of starPoints) {
      const sx = ox + sc * cellSize + cellSize / 2;
      const sy = oy + sr * cellSize + cellSize / 2;
      ctx.fillRect(sx - 1, sy - 1, 3, 3);
    }
  }

  // ==========================================
  // [B3] RENDER ĐỘNG, ANIMATION, PARTICLES, NGÀY ĐÊM (TWO-PASS PIPELINE)
  // ==========================================
  render() {
    if (!this.bgCanvas) return;

    const now = performance.now();
    const ctx = this.rt.ctx;
    this.rt.clear();

    // 1. Vẽ cảnh tĩnh từ cache
    ctx.drawImage(this.bgCanvas, 0, 0);

    // 2. [Living Office] Trời qua cửa sổ theo giờ thực
    this.dayNight.renderWindowSky(ctx, 272, 6, 30, 22, now);
    // Song cửa sổ
    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(272 + 14, 6, 2, 22);
    ctx.fillRect(272, 6 + 10, 30, 2);

    // 3. [Living Office] Cây cảnh trầu bà đung đưa lá (theo sin)
    const plantSway = Math.round(Math.sin(now * 0.002) * 1.5);
    ctx.fillStyle = PALETTE.PLANT_LIGHT;
    ctx.fillRect(358 + plantSway, 14, 5, 4);
    ctx.fillStyle = PALETTE.PLANT_DARK;
    ctx.fillRect(356 + plantSway, 20, 3, 5);
    ctx.fillRect(369 + plantSway, 20, 3, 7);

    // 4. [Living Office] Hơi trà bốc từ tách trà bên bàn B
    if (now - this.lastSteamTime > 380) {
      this.lastSteamTime = now;
      this.particles.emitSteam(328, 92);
    }

    // 5. [Living Office] Bụi lơ lửng trong nắng
    this.particles.emitDustMote(265, 30, 45, 60);

    // 6. [Living Office] Quạt bàn quay 4 frame
    if (now - this.lastFanTick > 75) {
      this.lastFanTick = now;
      this.fanFrame = (this.fanFrame + 1) % 4;
    }
    this.drawDeskFan(ctx, 52, 54, this.fanFrame);

    // 7. Cân công lý lắc nhẹ khi kết thúc ván
    if (this.state?.hasWon) {
      const tilt = Math.sin(now * 0.008) * 3;
      this.drawScalesOfJustice(ctx, 24, 174, tilt);
    }

    // 8. Tọa độ lưới cờ
    const cellSize = this.isZoomed ? 16 : 12;
    const originX = this.isZoomed ? (this.boardOriginX + this.panX) : this.boardOriginX;
    const originY = this.isZoomed ? (this.boardOriginY + this.panY) : this.boardOriginY;

    if (this.isZoomed) {
      ctx.save();
      ctx.beginPath();
      ctx.rect(101, 21, 192, 186);
      ctx.clip();

      ctx.fillStyle = PALETTE.PAPER_BASE;
      ctx.fillRect(101, 21, 192, 186);
      this.drawCaroGrid(ctx, originX, originY, 15, cellSize);
      this.drawPieces(ctx, originX, originY, cellSize, now);

      if (this.hoverTile && this.isTileEmpty(this.hoverTile.r, this.hoverTile.c)) {
        this.drawHoverGhost(ctx, originX, originY, cellSize, this.hoverTile.r, this.hoverTile.c);
      }
      ctx.restore();
    } else {
      this.drawPieces(ctx, originX, originY, cellSize, now);

      if (this.hoverTile && this.isTileEmpty(this.hoverTile.r, this.hoverTile.c)) {
        this.drawHoverGhost(ctx, originX, originY, cellSize, this.hoverTile.r, this.hoverTile.c);
      }
    }

    // 9. Animation đóng dấu mộc 5-frame
    this.drawStampingAnimation(ctx, originX, originY, cellSize, now);

    // 10. Update & Render Particles (Ink splatters, Confetti, Steam, Dust)
    this.particles.update();
    this.particles.render(ctx);

    // 11. [Living Office] Đèn bàn tỏa ánh sáng ấm (additive bloom)
    this.drawDeskLampBloom(ctx, 60, 50, now);

    // 12. Dấu "ĐÃ DUYỆT" hoặc "HÒA" khi trận đấu kết thúc
    if (this.state?.hasWon || this.state?.winner) {
      this.drawVictorySeal(ctx, 192, 114, this.state.winner, now);
    }

    // 13. Nút chuyển đổi Zoom
    this.drawZoomToggleButton(ctx, 274, 194);

    // 14. Phủ sắc thái môi trường Ngày / Hoàng hôn / Đêm (Light Carving)
    this.lighting.begin(this.dayNight.getTimeOfDay());
    this.lighting.carveLight(60, 50, 32, 1.0); // Đèn bàn
    this.lighting.carveLight(328, 92, 18, 0.6); // Tách trà
    this.lighting.apply(ctx);

    // 15. Presentation Pass (PointClamp / Integer scaling + Letterboxing)
    const shake = this.cameraShake.update();
    this.rt.present(this.canvas, this.ctx, shake.ox, shake.oy);
  }

  drawDeskFan(ctx, x, y, frame) {
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x + 4, y + 10, 8, 2);
    ctx.fillRect(x + 7, y + 6, 2, 4);

    // Lồng quạt
    ctx.strokeStyle = PALETTE.NAVY_LIGHT;
    ctx.strokeRect(x + 2, y, 12, 10);

    // Cánh quạt 4 góc đổi theo frame
    ctx.fillStyle = PALETTE.WHITE_IVORY;
    if (frame === 0) {
      ctx.fillRect(x + 4, y + 4, 8, 2);
    } else if (frame === 1) {
      ctx.fillRect(x + 5, y + 2, 6, 6);
    } else if (frame === 2) {
      ctx.fillRect(x + 7, y + 1, 2, 8);
    } else {
      ctx.fillRect(x + 3, y + 3, 10, 4);
    }
  }

  drawDeskLampBloom(ctx, x, y, now) {
    const pulse = Math.sin(now * 0.003) * 0.02 + 0.09;
    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    const gradient = ctx.createRadialGradient(x, y, 4, x, y, 42);
    gradient.addColorStop(0, `rgba(255, 230, 150, ${pulse.toFixed(2)})`);
    gradient.addColorStop(0.5, `rgba(240, 190, 80, ${(pulse * 0.4).toFixed(2)})`);
    gradient.addColorStop(1, 'rgba(240, 190, 80, 0)');
    ctx.fillStyle = gradient;
    ctx.beginPath();
    ctx.arc(x, y, 42, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  drawPieces(ctx, ox, oy, cellSize, now) {
    if (!this.state || !this.state.board) return;

    const board = this.state.board;
    const winningLine = this.state.winningLine || [];
    const isWinCell = (r, c) => winningLine.some(p => p.r === r && p.c === c);

    for (let r = 0; r < 15; r++) {
      for (let c = 0; c < 15; c++) {
        const piece = board[r]?.[c] || ' ';
        if (piece === ' ') continue;

        // Nếu quân này đang trong animation đóng dấu thì vẽ riêng
        if (this.stampingAnim && this.stampingAnim.r === r && this.stampingAnim.c === c && this.stampingAnim.frame < 3) {
          continue;
        }

        // Nếu nằm trong 5 ô thắng: nhấp nhô lệch pha
        let yOffset = 0;
        if (isWinCell(r, c)) {
          const index = winningLine.findIndex(p => p.r === r && p.c === c);
          yOffset = Math.round(Math.sin(now * 0.008 + index * 0.8) * 2);
        }

        const px = ox + c * cellSize;
        const py = oy + r * cellSize + yOffset;

        if (piece === 'X') {
          this.drawStampX(ctx, px, py, cellSize);
        } else if (piece === 'O') {
          this.drawStampO(ctx, px, py, cellSize);
        }
      }
    }

    // Viền sáng nhấp nháy 2 pixel ở nước đi gần nhất
    if (this.state.lastMove && this.state.lastMove.r >= 0) {
      const lr = this.state.lastMove.r;
      const lc = this.state.lastMove.c;
      const blink = Math.sin(now * 0.006) > 0;
      if (blink) {
        const lx = ox + lc * cellSize;
        const ly = oy + lr * cellSize;
        ctx.strokeStyle = PALETTE.BRONZE_BASE;
        ctx.lineWidth = 2;
        ctx.strokeRect(lx + 1, ly + 1, cellSize - 2, cellSize - 2);
      }
    }
  }

  // Animation đóng dấu 5-frame: Nhấc lên -> Hạ xuống -> Ép 1px (squash) -> Nhấc nhẹ -> Để lại vết mực
  drawStampingAnimation(ctx, ox, oy, cellSize, now) {
    if (!this.stampingAnim) return;

    const anim = this.stampingAnim;
    const elapsed = now - anim.startMs;
    const frameDuration = 45; // 45ms per frame
    anim.frame = Math.floor(elapsed / frameDuration);

    if (anim.frame >= anim.totalFrames) {
      this.stampingAnim = null;
      return;
    }

    const cx = ox + anim.c * cellSize + cellSize / 2;
    const cy = oy + anim.r * cellSize + cellSize / 2;

    let stampOffsetY = 0;
    let squashY = 0;

    if (anim.frame === 0) {
      // Frame 0: Nhấc lên (-4px)
      stampOffsetY = -4;
    } else if (anim.frame === 1) {
      // Frame 1: Hạ xuống nhanh
      stampOffsetY = -1;
    } else if (anim.frame === 2) {
      // Frame 2: Ép mạnh xuống mặt giấy (squash 1px) & rung giấy
      stampOffsetY = 0;
      squashY = 1;
    } else if (anim.frame === 3) {
      // Frame 3: Nhấc nảy nhẹ (+1px bounce)
      stampOffsetY = -2;
    } else {
      // Frame 4: Nhấc khỏi mặt giấy hoàn toàn
      stampOffsetY = -6;
    }

    // Vẽ cán gỗ con dấu đang đóng
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.fillRect(cx - 3, cy + stampOffsetY - 12, 6, 8); // Cán cầm tròn
    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.fillRect(cx - 5, cy + stampOffsetY - 4, 10, 3);  // Nẹp đồng
    ctx.fillStyle = anim.player === 'X' ? PALETTE.RED_BASE : PALETTE.BLUE_BASE;
    ctx.fillRect(cx - 4, cy + stampOffsetY - 1, 8, 2 + squashY); // Mặt cao su mực
  }

  drawVictorySeal(ctx, cx, cy, winner, now) {
    ctx.save();
    ctx.translate(cx, cy);
    ctx.rotate(-8 * Math.PI / 180); // Chéo 8 độ theo yêu cầu

    const isDraw = winner === 'Draw';
    const borderColor = isDraw ? PALETTE.NAVY_LIGHT : (winner === 'X' ? PALETTE.RED_BASE : PALETTE.BLUE_BASE);
    const bgColor = isDraw ? 'rgba(47, 93, 138, 0.12)' : 'rgba(192, 57, 43, 0.14)';
    const text = isDraw ? 'HÒA CỜ' : (winner === 'X' ? 'ĐÃ DUYỆT' : 'LƯU TRỮ');

    // Khung đôi dấu mộc hành chính
    ctx.fillStyle = bgColor;
    ctx.fillRect(-54, -18, 108, 36);

    ctx.strokeStyle = borderColor;
    ctx.lineWidth = 2;
    ctx.strokeRect(-52, -16, 104, 32);
    ctx.lineWidth = 1;
    ctx.strokeRect(-49, -13, 98, 26);

    ctx.fillStyle = borderColor;
    ctx.font = 'bold 12px monospace';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(`★ ${text} ★`, 0, 0);

    ctx.restore();
  }

  drawStampX(ctx, x, y, size) {
    const cx = x + size / 2;
    const cy = y + size / 2;
    const r = Math.round(size / 2) - 1;

    ctx.strokeStyle = PALETTE.RED_BASE;
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.arc(cx, cy, r, 0, Math.PI * 2);
    ctx.stroke();

    ctx.fillStyle = PALETTE.RED_BASE;
    ctx.fillRect(cx - 3, cy - 3, 2, 2);
    ctx.fillRect(cx + 1, cy - 3, 2, 2);
    ctx.fillRect(cx - 1, cy - 1, 2, 2);
    ctx.fillRect(cx - 3, cy + 1, 2, 2);
    ctx.fillRect(cx + 1, cy + 1, 2, 2);
  }

  drawStampO(ctx, x, y, size) {
    const cx = x + size / 2;
    const cy = y + size / 2;
    const half = Math.round(size / 2) - 1;

    ctx.strokeStyle = PALETTE.BLUE_BASE;
    ctx.lineWidth = 1;
    ctx.strokeRect(cx - half, cy - half, half * 2, half * 2);

    ctx.beginPath();
    ctx.arc(cx, cy, half - 2, 0, Math.PI * 2);
    ctx.stroke();
  }

  drawHoverGhost(ctx, ox, oy, cellSize, r, c) {
    const x = ox + c * cellSize;
    const y = oy + r * cellSize;
    const turn = this.state?.currentTurn || 'X';

    ctx.save();
    ctx.globalAlpha = 0.4;
    if (turn === 'X') {
      this.drawStampX(ctx, x, y, cellSize);
    } else {
      this.drawStampO(ctx, x, y, cellSize);
    }
    ctx.restore();
  }

  drawZoomToggleButton(ctx, x, y) {
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.fillRect(x, y, 20, 12);
    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.fillRect(x + 1, y + 1, 18, 10);
    ctx.fillStyle = PALETTE.OUTLINE;
    ctx.font = '6px monospace';
    ctx.textAlign = 'center';
    ctx.fillText(this.isZoomed ? '1x' : '1.5x', x + 10, y + 8);
  }

  isTileEmpty(r, c) {
    if (!this.state || !this.state.board) return true;
    return (this.state.board[r]?.[c] || ' ') === ' ';
  }

  // ==========================================
  // XỬ LÝ SỰ KIỆN CHUỘT / CẢM ỨNG (BULLETPROOF COORDS VIA RENDERTARGET)
  // ==========================================
  bindEvents() {
    this.canvas.addEventListener('mousemove', this._onMouseMove);
    this.canvas.addEventListener('mouseleave', this._onMouseLeave);
    this.canvas.addEventListener('click', this._onClick);
    this.canvas.addEventListener('mousedown', this._onMouseDown);
    window.addEventListener('mouseup', this._onMouseUp);
  }

  getLogicCoordinates(e) {
    const pt = this.rt.screenToVirtual(e.clientX, e.clientY, this.canvas);
    if (!pt) return null;
    return { lx: pt.x, ly: pt.y, x: pt.x, y: pt.y };
  }

  onMouseMove(e) {
    const coords = this.getLogicCoordinates(e);
    if (!coords) {
      this.hoverTile = null;
      return;
    }
    const { lx, ly } = coords;

    if (this.isPanning && this.isZoomed) {
      this.panX += lx - this.panStartX;
      this.panY += ly - this.panStartY;
      this.panStartX = lx;
      this.panStartY = ly;

      this.panX = Math.max(-60, Math.min(60, this.panX));
      this.panY = Math.max(-60, Math.min(60, this.panY));
      return;
    }

    const cellSize = this.isZoomed ? 16 : 12;
    const ox = this.isZoomed ? (this.boardOriginX + this.panX) : this.boardOriginX;
    const oy = this.isZoomed ? (this.boardOriginY + this.panY) : this.boardOriginY;

    if (lx >= ox && lx < ox + 15 * cellSize && ly >= oy && ly < oy + 15 * cellSize) {
      const c = Math.floor((lx - ox) / cellSize);
      const r = Math.floor((ly - oy) / cellSize);
      if (r >= 0 && r < 15 && c >= 0 && c < 15) {
        this.hoverTile = { r, c };
        return;
      }
    }
    this.hoverTile = null;
  }

  onMouseDown(e) {
    const coords = this.getLogicCoordinates(e);
    if (!coords) return;
    const { lx, ly } = coords;
    if (this.isZoomed && lx >= 101 && lx < 293 && ly >= 21 && ly < 207) {
      this.isPanning = true;
      this.panStartX = lx;
      this.panStartY = ly;
    }
  }

  onClick(e) {
    const coords = this.getLogicCoordinates(e);
    if (!coords) return;
    const { lx, ly } = coords;

    // Click nút Zoom/Overview
    if (lx >= 274 && lx <= 294 && ly >= 194 && ly <= 206) {
      this.isZoomed = !this.isZoomed;
      if (!this.isZoomed) {
        this.panX = 0;
        this.panY = 0;
      }
      return;
    }

    // Click đặt quân trên bàn cờ
    const cellSize = this.isZoomed ? 16 : 12;
    const ox = this.isZoomed ? (this.boardOriginX + this.panX) : this.boardOriginX;
    const oy = this.isZoomed ? (this.boardOriginY + this.panY) : this.boardOriginY;

    if (lx >= ox && lx < ox + 15 * cellSize && ly >= oy && ly < oy + 15 * cellSize) {
      const c = Math.floor((lx - ox) / cellSize);
      const r = Math.floor((ly - oy) / cellSize);
      if (r >= 0 && r < 15 && c >= 0 && c < 15) {
        if (this.isTileEmpty(r, c) && this.dotNetRef) {
          this.dotNetRef.invokeMethodAsync('OnPlayerMove', r, c);
        }
      }
    }
  }

  updateState(dto) {
    const prevMove = this.lastProcessedMove;
    this.state = dto;

    // Kích hoạt animation khi có nước đi mới
    if (dto.lastMove && (!prevMove || prevMove.r !== dto.lastMove.r || prevMove.c !== dto.lastMove.c)) {
      this.lastProcessedMove = { ...dto.lastMove };
      this.stampingAnim = {
        r: dto.lastMove.r,
        c: dto.lastMove.c,
        player: dto.lastMove.player,
        frame: 0,
        totalFrames: 5,
        startMs: performance.now(),
      };

      // Rung màn hình 4 frame
      this.cameraShake.trigger(4, 2);

      // Bắn tia hạt mực 2x2
      const cellSize = this.isZoomed ? 16 : 12;
      const ox = this.isZoomed ? (this.boardOriginX + this.panX) : this.boardOriginX;
      const oy = this.isZoomed ? (this.boardOriginY + this.panY) : this.boardOriginY;
      const sx = ox + dto.lastMove.c * cellSize + cellSize / 2;
      const sy = oy + dto.lastMove.r * cellSize + cellSize / 2;
      const inkColor = dto.lastMove.player === 'X' ? PALETTE.RED_BASE : PALETTE.BLUE_BASE;
      this.particles.emitInkSplatter(sx, sy, inkColor, 10);
    }

    // Khi có người chiến thắng -> Kích hoạt pháo giấy confetti
    if (dto.hasWon && !this.victoryCelebrated) {
      this.victoryCelebrated = true;
      this.particles.emitConfetti(192, 80, 40);
      this.cameraShake.trigger(6, 3);
    } else if (!dto.hasWon) {
      this.victoryCelebrated = false;
    }
  }

  startLoop() {
    const loop = () => {
      this.render();
      this.animFrame = requestAnimationFrame(loop);
    };
    this.animFrame = requestAnimationFrame(loop);
  }

  destroy() {
    if (this.animFrame) {
      cancelAnimationFrame(this.animFrame);
      this.animFrame = null;
    }
    if (this.resizeObserver) {
      this.resizeObserver.disconnect();
    }
    this.canvas.removeEventListener('mousemove', this._onMouseMove);
    this.canvas.removeEventListener('mouseleave', this._onMouseLeave);
    this.canvas.removeEventListener('click', this._onClick);
    this.canvas.removeEventListener('mousedown', this._onMouseDown);
    if (typeof window !== 'undefined') {
      window.removeEventListener('mouseup', this._onMouseUp);
    }
    this.particles.clear();
  }
}

export function initCaro(canvas, callbacks) {
  const dotNetRef = {
    invokeMethodAsync: (method, r, c) => {
      if (method === 'OnPlayerMove' && callbacks?.onCellClicked) {
        callbacks.onCellClicked(r, c);
      }
    }
  };
  return new CaroRenderer(canvas, dotNetRef);
}
