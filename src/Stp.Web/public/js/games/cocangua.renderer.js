// cocangua.renderer.js - Cờ Cá Ngựa "Luân Chuyển Hồ Sơ" HTML5 Canvas 2D Renderer (ES Module)
// Low-Level 2D Pixel Art Pipeline (MonoGame / Terraria / Stardew Valley Standard)
// Logic: 480x270 px (16:9), Tile 16x16 px, Two-Pass RenderTarget2D, PointClamp integer scaling,
// Black letterboxing, Anti-jitter integer rounding, 5-layer scene architecture,
// Ambient lighting with destination-out carving, bulletproof input mapping.

import { PALETTE } from './shared/palette.js';
import { RenderTarget2D, AmbientLighting, CameraShake, ParticleSystem, dayNight, Tween } from './pixel-core.js';

export const LUDO_COLORS = {
  0: { id: 0, name: 'Đỏ son', role: 'Tiếp nhận', hex: '#c0392b', dark: '#8e2a20', light: '#e74c3c', symbol: '●', shape: 'circle' },
  1: { id: 1, name: 'Xanh lam', role: 'Hộ tịch', hex: '#2980b9', dark: '#1f3b5c', light: '#5dade2', symbol: '■', shape: 'square' },
  2: { id: 2, name: 'Vàng kim', role: 'Lưu trữ', hex: '#d4a017', dark: '#9a7d0a', light: '#f4d03f', symbol: '★', shape: 'star' },
  3: { id: 3, name: 'Xanh lục', role: 'Thẩm tra', hex: '#27ae60', dark: '#1e8449', light: '#58d68d', symbol: '▲', shape: 'triangle' },
};

export class CoCaNguaRenderer {
  constructor(canvas, dotNetRef) {
    this.canvas = canvas;
    this.ctx = canvas.getContext('2d');
    this.dotNetRef = dotNetRef;

    // Logic resolution: 480x270 (16:9 Stardew-like)
    this.logicWidth = 480;
    this.logicHeight = 270;
    this.tileSize = 16;
    this.gridSize = 15; // 15x15 ô = 240x240 px

    // Thiết lập kích thước canvas thực tế ngay lập tức
    this.canvas.width = this.logicWidth;
    this.canvas.height = this.logicHeight;
    this.ctx.imageSmoothingEnabled = false;

    // Tọa độ đặt bàn cờ ở giữa logic canvas
    this.boardOriginX = 120; // 120 + 240 + 120 = 480
    this.boardOriginY = 15;  // 15 + 240 + 15 = 270

    // Two-Pass Pipeline RenderTarget & Lighting
    this.rt = new RenderTarget2D(this.logicWidth, this.logicHeight);
    this.lighting = new AmbientLighting(this.logicWidth, this.logicHeight);

    // Trạng thái từ Vue / C#
    this.state = null;
    this.previousState = null;
    this.legalMoves = [];
    this.selectedPieceId = null;
    this.animFrame = null;

    // FX & Helpers
    this.particles = new ParticleSystem(300);
    this.cameraShake = new CameraShake();
    this.dayNight = dayNight;

    // Tọa độ 52 ô track, 4 chuồng, 4 home track
    this.trackCoords = this.generateTrackCoords();
    this.barnCoords = this.generateBarnCoords();
    this.homeCoords = this.generateHomeCoords();

    // 8 ô an toàn có sao
    this.safeTileIndices = new Set([0, 8, 13, 21, 26, 34, 39, 47]);

    // Khay đổ xúc xắc 32x32 px ở tâm bàn cờ
    this.diceTray = { x: 224, y: 119, w: 32, h: 32 };
    this.diceAnim = {
      isRolling: false,
      startTime: 0,
      duration: 650,
      targetValue: 1,
      currentValue: 1,
      angle: 0
    };

    // Danh sách các animation đang hoạt động (nhảy quân, đóng dấu, bay văng)
    this.activeAnimations = [];

    // Offscreen cached background (vẽ 1 lần để đạt 60fps)
    this.bgCanvas = null;
    this.bgCtx = null;

    // Timers
    this.lastTime = performance.now();
    this.hoverCell = null;

    // Event handler references for cleanup
    this._onCanvasClick = (e) => this.handleClick(e);
    this._onCanvasMouseMove = (e) => this.handleMouseMove(e);
    this._onKeyDown = (e) => this.handleKeyDown(e);

    this.init();
  }

  async init() {
    this.createStaticBackground();
    this.bindEvents();
    this.startLoop();
  }

  generateTrackCoords() {
    const path = [
      [6,1], [6,2], [6,3], [6,4], [6,5],
      [5,6], [4,6], [3,6], [2,6], [1,6], [0,6],
      [0,7], [0,8],
      [1,8], [2,8], [3,8], [4,8], [5,8],
      [6,9], [6,10], [6,11], [6,12], [6,13], [6,14],
      [7,14], [8,14],
      [8,13], [8,12], [8,11], [8,10], [8,9],
      [9,8], [10,8], [11,8], [12,8], [13,8], [14,8],
      [14,7], [14,6],
      [13,6], [12,6], [11,6], [10,6], [9,6],
      [8,5], [8,4], [8,3], [8,2], [8,1], [8,0],
      [7,0], [6,0]
    ];
    return path.map(([r, c]) => ({ r, c }));
  }

  generateBarnCoords() {
    return {
      0: [{ r: 2, c: 2 }, { r: 2, c: 3 }, { r: 3, c: 2 }, { r: 3, c: 3 }],
      1: [{ r: 2, c: 11 }, { r: 2, c: 12 }, { r: 3, c: 11 }, { r: 3, c: 12 }],
      2: [{ r: 11, c: 11 }, { r: 11, c: 12 }, { r: 12, c: 11 }, { r: 12, c: 12 }],
      3: [{ r: 11, c: 2 }, { r: 11, c: 3 }, { r: 12, c: 2 }, { r: 12, c: 3 }]
    };
  }

  generateHomeCoords() {
    return {
      0: [1, 2, 3, 4, 5, 6].map(c => ({ r: 7, c })),
      1: [1, 2, 3, 4, 5, 6].map(r => ({ r, c: 7 })),
      2: [13, 12, 11, 10, 9, 8].map(c => ({ r: 7, c })),
      3: [13, 12, 11, 10, 9, 8].map(r => ({ r, c: 7 }))
    };
  }

  // ==========================================
  // [LAYER 1] CẢNH TĨNH VĂN PHÒNG HỒ SƠ (CACHE)
  // ==========================================
  createStaticBackground() {
    this.bgCanvas = document.createElement('canvas');
    this.bgCanvas.width = this.logicWidth;
    this.bgCanvas.height = this.logicHeight;
    this.bgCtx = this.bgCanvas.getContext('2d');
    this.bgCtx.imageSmoothingEnabled = false;

    const g = this.bgCtx;

    // 1. Nền tường văn phòng phía sau
    g.fillStyle = PALETTE.WALL_BASE;
    g.fillRect(0, 0, this.logicWidth, this.logicHeight);

    // Gờ chân tường gỗ cổ điển
    g.fillStyle = PALETTE.WOOD_DARK;
    g.fillRect(0, 12, this.logicWidth, 3);
    g.fillStyle = PALETTE.WOOD_MID;
    g.fillRect(0, 15, this.logicWidth, 1);

    // Cửa sổ văn phòng nhìn ra ngoài
    g.fillStyle = PALETTE.WOOD_DARK;
    g.fillRect(175, 1, 130, 12);
    g.fillStyle = PALETTE.DAY_SKY || '#87ceeb';
    g.fillRect(177, 3, 126, 8);
    g.fillStyle = PALETTE.WOOD_MID;
    g.fillRect(239, 3, 2, 8);
    g.fillRect(177, 6, 126, 1);

    // 2. Mặt bàn gỗ sồi làm việc lớn
    g.fillStyle = PALETTE.WOOD_BASE;
    g.fillRect(0, 15, this.logicWidth, this.logicHeight - 15);

    // Vân gỗ dither
    g.fillStyle = PALETTE.WOOD_MID;
    for (let y = 18; y < this.logicHeight; y += 12) {
      for (let x = 0; x < this.logicWidth; x += 4) {
        if ((x + y * 7) % 19 === 0) {
          g.fillRect(x, y, 3, 1);
        }
      }
    }

    // 3. Hai cột HUD bên trái và bên phải
    this.drawSideHudBackground(g, 0, 15, 120, 240, 0, 3);
    this.drawSideHudBackground(g, 360, 15, 120, 240, 1, 2);

    // 4. Bàn cờ trung tâm 15x15 ô
    this.drawLudoBoardBackground(g, this.boardOriginX, this.boardOriginY);

    // 5. Chi tiết trang trí bàn làm việc
    this.drawOfficeDecorations(g);
  }

  drawSideHudBackground(g, x, y, w, h, topColorId, botColorId) {
    g.fillStyle = PALETTE.WOOD_DARK;
    g.fillRect(x + 2, y + 2, w - 4, h - 4);
    g.fillStyle = PALETTE.WOOD_MID;
    g.fillRect(x + 3, y + 3, w - 6, h - 6);

    this.drawPlayerCardBack(g, x + 6, y + 6, w - 12, 110, topColorId);
    this.drawPlayerCardBack(g, x + 6, y + 124, w - 12, 110, botColorId);
  }

  drawPlayerCardBack(g, x, y, w, h, colorId) {
    const col = LUDO_COLORS[colorId];

    g.fillStyle = PALETTE.PAPER_BASE;
    g.fillRect(x, y, w, h);

    g.fillStyle = col.hex;
    g.fillRect(x, y, w, 4);

    g.fillStyle = PALETTE.PAPER_SHADOW;
    g.fillRect(x, y + h - 1, w, 1);
    g.fillRect(x + w - 1, y, 1, h);

    g.fillStyle = PALETTE.PAPER_MID;
    g.fillRect(x + 6, y + 10, 24, 38);
    g.strokeStyle = col.dark;
    g.strokeRect(x + 5.5, y + 9.5, 25, 39);

    this.drawCivilServantAvatar(g, x + 10, y + 13, colorId);

    g.fillStyle = col.hex;
    g.font = 'bold 9px monospace';
    g.fillText(`${col.symbol} ${col.name}`, x + 36, y + 20);

    g.fillStyle = PALETTE.NAVY_BASE;
    g.font = '8px monospace';
    g.fillText(`CB. ${col.role}`, x + 36, y + 32);

    g.fillStyle = PALETTE.PAPER_DARK;
    g.fillRect(x + 6, y + 52, w - 12, 1);

    g.fillStyle = PALETTE.PAPER_MID;
    g.fillRect(x + 6, y + 58, w - 12, 46);
    g.strokeStyle = col.dark;
    g.strokeRect(x + 5.5, y + 57.5, w - 11, 47);

    g.fillStyle = PALETTE.NAVY_LIGHT;
    g.font = '7px monospace';
    g.fillText('KHAY HỒ SƠ CHỜ:', x + 10, y + 68);
  }

  drawCivilServantAvatar(g, px, py, colorId) {
    const col = LUDO_COLORS[colorId];

    g.fillStyle = colorId % 2 === 0 ? '#3e2723' : '#4e342e';
    g.fillRect(px + 4, py, 8, 4);
    g.fillRect(px + 2, py + 2, 12, 4);

    g.fillStyle = '#ffdfba';
    g.fillRect(px + 3, py + 5, 10, 8);

    g.fillStyle = '#111';
    g.fillRect(px + 5, py + 8, 1, 2);
    g.fillRect(px + 9, py + 8, 1, 2);

    g.fillStyle = col.hex;
    g.fillRect(px + 7, py + 13, 2, 4);

    g.fillStyle = '#f8f9fa';
    g.fillRect(px + 5, py + 13, 6, 3);
    g.fillStyle = col.dark;
    g.fillRect(px + 2, py + 15, 12, 14);

    g.fillStyle = PALETTE.BRONZE_LIGHT;
    g.fillRect(px + 3, py + 18, 2, 2);
  }

  drawLudoBoardBackground(g, bx, by) {
    g.fillStyle = PALETTE.WOOD_DARK;
    g.fillRect(bx - 3, by - 3, 246, 246);
    g.fillStyle = PALETTE.WOOD_MID;
    g.fillRect(bx - 2, by - 2, 244, 244);
    g.fillStyle = PALETTE.OUTLINE;
    g.strokeRect(bx - 0.5, by - 0.5, 241, 241);

    g.fillStyle = PALETTE.PAPER_BASE;
    g.fillRect(bx, by, 240, 240);

    g.strokeStyle = PALETTE.PAPER_LINE;
    g.lineWidth = 1;
    for (let i = 0; i <= 15; i++) {
      const p = i * 16;
      g.beginPath();
      g.moveTo(bx + p, by);
      g.lineTo(bx + p, by + 240);
      g.stroke();

      g.beginPath();
      g.moveTo(bx, by + p);
      g.lineTo(bx + 240, by + p);
      g.stroke();
    }

    this.drawCornerBarn(g, bx, by, 0);
    this.drawCornerBarn(g, bx + 9 * 16, by, 1);
    this.drawCornerBarn(g, bx + 9 * 16, by + 9 * 16, 2);
    this.drawCornerBarn(g, bx, by + 9 * 16, 3);

    this.drawTrackCells(g, bx, by);
    this.drawHomeTracks(g, bx, by);
    this.drawCentralArchiveCabinet(g, bx + 6 * 16, by + 6 * 16);
  }

  drawCornerBarn(g, x, y, colorId) {
    const col = LUDO_COLORS[colorId];
    const size = 6 * 16;

    g.fillStyle = col.dark;
    g.fillRect(x + 2, y + 2, size - 4, size - 4);
    g.fillStyle = col.hex;
    g.fillRect(x + 4, y + 4, size - 8, size - 8);

    g.fillStyle = PALETTE.PAPER_BASE;
    g.fillRect(x + 10, y + 10, size - 20, size - 20);

    g.fillStyle = col.dark;
    g.font = 'bold 16px monospace';
    g.textAlign = 'center';
    g.textBaseline = 'middle';
    g.fillText(col.symbol, x + size / 2, y + size / 2 - 20);
    g.font = 'bold 9px monospace';
    g.fillText(`KHAY ${col.name.toUpperCase()}`, x + size / 2, y + size / 2 - 6);

    const miniSlots = [
      { rx: 32, ry: 32 }, { rx: 48, ry: 32 },
      { rx: 32, ry: 48 }, { rx: 48, ry: 48 }
    ];

    miniSlots.forEach(s => {
      g.fillStyle = PALETTE.PAPER_MID;
      g.fillRect(x + s.rx, y + s.ry, 16, 16);
      g.strokeStyle = col.dark;
      g.strokeRect(x + s.rx - 0.5, y + s.ry - 0.5, 17, 17);
    });

    g.textAlign = 'left';
    g.textBaseline = 'alphabetic';
  }

  drawTrackCells(g, bx, by) {
    this.trackCoords.forEach((coord, idx) => {
      const cx = bx + coord.c * 16;
      const cy = by + coord.r * 16;
      const isSafe = this.safeTileIndices.has(idx);

      g.fillStyle = isSafe ? PALETTE.BRONZE_LIGHT : PALETTE.PAPER_LIGHT;
      g.fillRect(cx + 1, cy + 1, 14, 14);

      g.strokeStyle = isSafe ? PALETTE.BRONZE_DARK : PALETTE.PAPER_DARK;
      g.strokeRect(cx + 0.5, cy + 0.5, 15, 15);

      if (idx === 0) {
        this.drawStartCell(g, cx, cy, LUDO_COLORS[0], '→');
      } else if (idx === 13) {
        this.drawStartCell(g, cx, cy, LUDO_COLORS[1], '↓');
      } else if (idx === 26) {
        this.drawStartCell(g, cx, cy, LUDO_COLORS[2], '←');
      } else if (idx === 39) {
        this.drawStartCell(g, cx, cy, LUDO_COLORS[3], '↑');
      } else if (isSafe) {
        g.fillStyle = PALETTE.BRONZE_DARK;
        g.font = 'bold 9px monospace';
        g.textAlign = 'center';
        g.textBaseline = 'middle';
        g.fillText('★', cx + 8, cy + 8);
      }
    });

    g.textAlign = 'left';
    g.textBaseline = 'alphabetic';
  }

  drawStartCell(g, cx, cy, col, arrow) {
    g.fillStyle = col.hex;
    g.fillRect(cx + 1, cy + 1, 14, 14);
    g.fillStyle = '#fff';
    g.font = 'bold 10px monospace';
    g.textAlign = 'center';
    g.textBaseline = 'middle';
    g.fillText(arrow, cx + 8, cy + 8);
  }

  drawHomeTracks(g, bx, by) {
    for (let colorId = 0; colorId < 4; colorId++) {
      const col = LUDO_COLORS[colorId];
      const steps = this.homeCoords[colorId];

      steps.forEach((coord, stepIdx) => {
        const cx = bx + coord.c * 16;
        const cy = by + coord.r * 16;

        g.fillStyle = col.light;
        g.fillRect(cx + 1, cy + 1, 14, 14);

        g.strokeStyle = col.dark;
        g.strokeRect(cx + 0.5, cy + 0.5, 15, 15);

        g.fillStyle = col.dark;
        g.font = 'bold 8px monospace';
        g.textAlign = 'center';
        g.textBaseline = 'middle';
        g.fillText(`${stepIdx + 1}`, cx + 8, cy + 8);
      });
    }

    g.textAlign = 'left';
    g.textBaseline = 'alphabetic';
  }

  drawCentralArchiveCabinet(g, cx, cy) {
    g.fillStyle = PALETTE.WOOD_DARK;
    g.fillRect(cx, cy, 48, 48);

    g.fillStyle = PALETTE.WOOD_BASE;
    g.fillRect(cx + 2, cy + 2, 44, 44);

    const drawers = [
      { x: cx + 4, y: cy + 4, w: 18, h: 18, col: LUDO_COLORS[0] },
      { x: cx + 26, y: cy + 4, w: 18, h: 18, col: LUDO_COLORS[1] },
      { x: cx + 26, y: cy + 26, w: 18, h: 18, col: LUDO_COLORS[2] },
      { x: cx + 4, y: cy + 26, w: 18, h: 18, col: LUDO_COLORS[3] }
    ];

    drawers.forEach(d => {
      g.fillStyle = PALETTE.WOOD_MID;
      g.fillRect(d.x, d.y, d.w, d.h);

      g.fillStyle = d.col.hex;
      g.fillRect(d.x + 2, d.y + 2, d.w - 4, 3);

      g.fillStyle = PALETTE.BRONZE_BASE;
      g.fillRect(d.x + 6, d.y + 9, 6, 3);
      g.fillStyle = PALETTE.BRONZE_LIGHT;
      g.fillRect(d.x + 7, d.y + 9, 4, 1);
    });

    g.fillStyle = PALETTE.BRONZE_DARK;
    g.fillRect(cx + 21, cy + 21, 6, 6);
    g.fillStyle = PALETTE.BRONZE_LIGHT;
    g.fillRect(cx + 23, cy + 23, 2, 2);
  }

  drawOfficeDecorations(g) {
    // Tách trà ấm bốc khói nhẹ
    g.fillStyle = PALETTE.PAPER_BASE;
    g.fillRect(8, 242, 10, 8);
    g.fillStyle = PALETTE.COFFEE_STAIN || '#b59368';
    g.fillRect(9, 244, 8, 5);
    g.fillStyle = PALETTE.WOOD_DARK;
    g.fillRect(6, 250, 14, 2);

    // Chậu cây kim tiền văn phòng
    g.fillStyle = PALETTE.BRONZE_DARK;
    g.fillRect(458, 26, 14, 10);
    g.fillStyle = PALETTE.PLANT_BASE;
    g.fillRect(460, 20, 10, 6);
    g.fillStyle = PALETTE.PLANT_LIGHT;
    g.fillRect(462, 18, 6, 4);

    // Đèn bàn đồng thau
    g.fillStyle = PALETTE.BRONZE_BASE;
    g.fillRect(6, 16, 14, 4);
    g.fillStyle = PALETTE.BRONZE_DARK;
    g.fillRect(11, 20, 4, 10);
    g.fillRect(8, 30, 10, 2);
  }

  // ==========================================
  // [MAIN LOOP & TWO-PASS RENDER PIPELINE]
  // ==========================================
  startLoop() {
    const loop = (timestamp) => {
      this.update(timestamp);
      this.render(timestamp);
      this.animFrame = requestAnimationFrame(loop);
    };
    this.animFrame = requestAnimationFrame(loop);
  }

  update(timestamp) {
    const dt = Math.min(32, timestamp - this.lastTime);
    this.lastTime = timestamp;

    this.particles.update(dt);

    // Dice rolling animation
    if (this.diceAnim.isRolling) {
      const elapsed = timestamp - this.diceAnim.startTime;
      if (elapsed < this.diceAnim.duration) {
        this.diceAnim.currentValue = Math.floor(Math.random() * 6) + 1;
        this.diceAnim.angle = (elapsed / 40) * Math.PI;
      } else {
        this.diceAnim.isRolling = false;
        this.diceAnim.currentValue = this.diceAnim.targetValue;
        this.diceAnim.angle = 0;
      }
    }

    // Active animations: hop, stamp, kickFly
    for (let i = this.activeAnimations.length - 1; i >= 0; i--) {
      const anim = this.activeAnimations[i];
      const elapsed = timestamp - anim.startTime;
      anim.progress = Math.min(1, Math.max(0, elapsed / anim.duration));

      if (anim.progress >= 1) {
        if (typeof anim.onComplete === 'function') {
          anim.onComplete();
        }
        this.activeAnimations.splice(i, 1);
      }
    }
  }

  render(timestamp) {
    if (!this.bgCanvas) return;

    const vctx = this.rt.ctx;

    // --- LAYER 0 & 1: Static Background & Cached Board ---
    vctx.drawImage(this.bgCanvas, 0, 0);

    // Window Sky dynamic view
    this.dayNight.renderWindowSky(vctx, 177, 3, 126, 8, timestamp);
    // Draw window cross bars over sky
    vctx.fillStyle = PALETTE.WOOD_MID;
    vctx.fillRect(239, 3, 2, 8);
    vctx.fillRect(177, 6, 126, 1);

    // --- LAYER 2: Dynamic Players & Entities (Y-sorted) ---
    this.renderDynamicPlayers(vctx);
    this.renderDynamicPieces(vctx, timestamp);

    // Dice Tray & 3D Dice Face
    this.renderDiceTray(vctx);

    // --- LAYER 3: Active Animations (Stamps & Kick Fly) ---
    this.renderActiveAnimations(vctx, timestamp);

    // --- LAYER 4: AlwaysFront ---
    // Legal Move Highlights (Pulsating glowing borders)
    this.renderLegalMoveHighlights(vctx);

    // Hover Cell indicator
    if (this.hoverCell) {
      vctx.fillStyle = 'rgba(255, 255, 255, 0.15)';
      vctx.fillRect(this.hoverCell.x - 2, this.hoverCell.y - 2, 20, 20);
    }

    // Particles (Feathers, Ink, Confetti, Dust)
    this.particles.render(vctx);

    // Ambient Lighting Overlay with destination-out carving
    this.renderAmbientLighting(vctx);

    // Victory Seal if Game Over
    if (this.state && (this.state.isGameOver || this.state.winner !== null)) {
      this.drawVictoryBanner(vctx);
    }

    // PRESENT TO SCREEN CANVAS (Two-Pass with integer scaling & black letterbox)
    const shake = this.cameraShake.update();
    this.rt.present(this.canvas, this.ctx, shake.ox, shake.oy);
  }

  renderAmbientLighting(vctx) {
    const timeOfDay = this.dayNight.getTimeOfDay();
    this.lighting.begin(timeOfDay);

    // Carve light around desk lamp
    this.lighting.carveLight(13, 25, 34, 1.0);

    // Carve light around dice tray in center
    this.lighting.carveLight(this.diceTray.x + 16, this.diceTray.y + 16, 26, 0.85);

    // Carve soft light around teacup
    this.lighting.carveLight(13, 246, 18, 0.5);

    this.lighting.apply(vctx);
  }

  renderDynamicPlayers(ctx) {
    if (!this.state || !this.state.players) return;

    const currentTurn = this.state.currentTurnColor ?? this.state.currentTurn ?? 0;
    const hudPositions = [
      { x: 6, y: 21 },
      { x: 366, y: 21 },
      { x: 366, y: 139 },
      { x: 6, y: 139 }
    ];

    this.state.players.forEach((p, idx) => {
      const pos = hudPositions[idx];
      if (!pos) return;

      const isCurrent = (p.color === currentTurn);
      if (isCurrent) {
        ctx.strokeStyle = PALETTE.BRONZE_LIGHT;
        ctx.lineWidth = 2;
        ctx.strokeRect(pos.x - 0.5, pos.y - 0.5, 109, 109);

        ctx.fillStyle = PALETTE.BRONZE_LIGHT;
        ctx.font = 'bold 8px monospace';
        ctx.fillText('▶ LƯỢT ĐI', pos.x + 36, pos.y + 44);
      }

      const finished = p.finishedCount ?? p.pieces?.filter(pc => pc.state === 3).length ?? 0;
      ctx.fillStyle = PALETTE.NAVY_BASE;
      ctx.font = '8px monospace';
      ctx.fillText(`Lưu trữ: ${finished}/4`, pos.x + 36, pos.y + 54);
    });
  }

  renderDynamicPieces(ctx, timestamp) {
    if (!this.state || !this.state.players) return;

    // Collect all renderable pieces and sort by Foot Y ascending (Y-sorting)
    const renderList = [];

    this.state.players.forEach(player => {
      const col = LUDO_COLORS[player.color];

      player.pieces?.forEach(piece => {
        const anim = this.activeAnimations.find(
          a => a.type === 'hop' && a.player === player.color && a.pieceId === piece.id
        );

        let px = 0;
        let py = 0;

        if (anim) {
          const t = anim.progress;
          const easeT = Tween.easeOutQuad(t);
          px = Tween.lerp(anim.startX, anim.targetX, easeT);
          const arc = Math.sin(Math.PI * t) * 14;
          py = Tween.lerp(anim.startY, anim.targetY, easeT) - arc;
        } else {
          if (piece.state === 0) {
            const barnCoord = this.barnCoords[player.color]?.[piece.id];
            if (!barnCoord) return;
            px = this.boardOriginX + barnCoord.c * 16;
            py = this.boardOriginY + barnCoord.r * 16;
          } else if (piece.state === 1 && piece.trackPos >= 0) {
            const trackCoord = this.trackCoords[piece.trackPos];
            if (!trackCoord) return;
            px = this.boardOriginX + trackCoord.c * 16;
            py = this.boardOriginY + trackCoord.r * 16;
          } else if (piece.state === 2 && (piece.homeStep >= 0 || piece.homeTrackStep >= 0)) {
            const step = piece.homeStep >= 0 ? piece.homeStep : piece.homeTrackStep;
            const homeCoord = this.homeCoords[player.color]?.[step];
            if (!homeCoord) return;
            px = this.boardOriginX + homeCoord.c * 16;
            py = this.boardOriginY + homeCoord.r * 16;
          } else if (piece.state === 3) {
            return; // In goal archive
          }
        }

        renderList.push({
          px: Math.floor(px),
          py: Math.floor(py),
          col,
          pieceId: piece.id,
          isSelected: this.selectedPieceId === piece.id,
          hasValidMove: this.legalMoves.some(m => m.pieceId === piece.id && (m.player === player.color || m.player === undefined))
        });
      });
    });

    // Y-sort pieces for proper Stardew Valley depth
    renderList.sort((a, b) => a.py - b.py);

    renderList.forEach(item => {
      this.drawDossierPiece(ctx, item.px, item.py, item.col, item.pieceId, item.isSelected, item.hasValidMove);
    });
  }

  drawDossierPiece(ctx, x, y, col, id, isSelected, hasValidMove) {
    // Soft shadow under piece
    ctx.fillStyle = 'rgba(0, 0, 0, 0.25)';
    ctx.beginPath();
    ctx.ellipse(x + 8, y + 14, 6, 2, 0, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = PALETTE.PAPER_DARK;
    ctx.fillRect(x + 2, y + 2, 12, 12);

    ctx.fillStyle = col.hex;
    ctx.fillRect(x + 1, y + 1, 12, 12);

    ctx.fillStyle = col.light;
    ctx.fillRect(x + 2, y + 2, 10, 10);

    ctx.fillStyle = '#ffffff';
    ctx.fillRect(x + 4, y + 4, 6, 6);

    ctx.fillStyle = col.dark;
    ctx.font = 'bold 7px monospace';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(col.symbol, x + 7, y + 7);

    ctx.fillStyle = col.dark;
    ctx.fillRect(x + 1, y + 6, 12, 1);

    // Pulsating halo if piece has a valid move available
    if (hasValidMove) {
      const pulse = 0.5 + Math.sin(performance.now() / 140) * 0.4;
      ctx.strokeStyle = `rgba(241, 196, 15, ${pulse.toFixed(2)})`;
      ctx.lineWidth = 1.5;
      ctx.strokeRect(x - 1.5, y - 1.5, 17, 17);
    }

    if (isSelected) {
      ctx.strokeStyle = PALETTE.BRONZE_LIGHT;
      ctx.lineWidth = 2;
      ctx.strokeRect(x - 2, y - 2, 18, 18);
    }

    ctx.textAlign = 'left';
    ctx.textBaseline = 'alphabetic';
  }

  renderLegalMoveHighlights(ctx) {
    if (!this.legalMoves || this.legalMoves.length === 0) return;

    const time = performance.now();
    const alpha = 0.5 + Math.sin(time / 150) * 0.35;

    this.legalMoves.forEach(move => {
      let tx = 0;
      let ty = 0;

      const playerColor = move.player ?? (this.state?.currentTurnColor ?? 0);
      const isDeploy = move.isDeploy ?? (move.type === 'Deploy');
      const isHomeTrack = move.isHomeTrack ?? (move.type === 'HomeTrack');
      const targetPos = move.targetPos ?? move.targetPosition ?? 0;

      if (isDeploy) {
        const startIdx = [0, 13, 26, 39][playerColor];
        const coord = this.trackCoords[startIdx];
        tx = this.boardOriginX + coord.c * 16;
        ty = this.boardOriginY + coord.r * 16;
      } else if (isHomeTrack) {
        const coord = this.homeCoords[playerColor]?.[targetPos];
        if (!coord) return;
        tx = this.boardOriginX + coord.c * 16;
        ty = this.boardOriginY + coord.r * 16;
      } else {
        const coord = this.trackCoords[targetPos];
        if (!coord) return;
        tx = this.boardOriginX + coord.c * 16;
        ty = this.boardOriginY + coord.r * 16;
      }

      ctx.save();
      ctx.fillStyle = `rgba(241, 196, 15, ${alpha.toFixed(2)})`;
      ctx.fillRect(tx + 2, ty + 2, 12, 12);
      ctx.strokeStyle = '#f39c12';
      ctx.lineWidth = 1.5;
      ctx.strokeRect(tx + 1, ty + 1, 14, 14);
      ctx.restore();
    });
  }

  renderDiceTray(ctx) {
    const dt = this.diceTray;

    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.fillRect(dt.x - 2, dt.y - 2, dt.w + 4, dt.h + 4);

    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(dt.x, dt.y, dt.w, dt.h);

    const diceVal = this.diceAnim.isRolling ? this.diceAnim.currentValue : (this.state?.lastDiceRoll || 1);
    const dx = dt.x + 6;
    const dy = dt.y + 6;

    ctx.save();
    if (this.diceAnim.isRolling && this.diceAnim.angle !== 0) {
      ctx.translate(dx + 10, dy + 10);
      ctx.rotate(this.diceAnim.angle);
      ctx.translate(-(dx + 10), -(dy + 10));
    }

    ctx.fillStyle = PALETTE.PAPER_LIGHT;
    ctx.fillRect(dx, dy, 20, 20);

    ctx.strokeStyle = PALETTE.WOOD_DARK;
    ctx.strokeRect(dx - 0.5, dy - 0.5, 21, 21);

    this.drawDicePips(ctx, dx, dy, 20, diceVal);
    ctx.restore();
  }

  drawDicePips(ctx, x, y, size, value) {
    ctx.fillStyle = value === 1 || value === 4 ? PALETTE.RED_BASE : PALETTE.NAVY_BASE;
    const r = 2;

    const positions = {
      1: [[10, 10]],
      2: [[6, 6], [14, 14]],
      3: [[6, 6], [10, 10], [14, 14]],
      4: [[6, 6], [14, 6], [6, 14], [14, 14]],
      5: [[6, 6], [14, 6], [10, 10], [6, 14], [14, 14]],
      6: [[6, 5], [14, 5], [6, 10], [14, 10], [6, 15], [14, 15]]
    };

    const dots = positions[value] || positions[1];
    dots.forEach(([px, py]) => {
      ctx.beginPath();
      ctx.arc(x + px, y + py, r, 0, Math.PI * 2);
      ctx.fill();
    });
  }

  renderActiveAnimations(ctx, timestamp) {
    this.activeAnimations.forEach(anim => {
      if (anim.type === 'stamp') {
        const t = anim.progress;
        const scale = Tween.easeOutBounce(Math.min(1, t * 1.5));
        const alpha = t > 0.8 ? (1 - t) / 0.2 : 1;

        ctx.save();
        ctx.translate(anim.x, anim.y);
        ctx.rotate(anim.angle || 0);
        ctx.scale(scale, scale);

        ctx.strokeStyle = anim.color;
        ctx.lineWidth = 2;
        ctx.globalAlpha = alpha;
        ctx.strokeRect(-26, -11, 52, 22);
        ctx.strokeRect(-24, -9, 48, 18);

        ctx.fillStyle = anim.color;
        ctx.font = 'bold 9px monospace';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(anim.text, 0, 0);

        ctx.restore();
      } else if (anim.type === 'kickFly') {
        const t = anim.progress;
        const easeT = Tween.easeOutQuad(t);
        const x = Math.floor(Tween.lerp(anim.startX, anim.endX, easeT));
        const arc = Math.sin(Math.PI * t) * 32;
        const y = Math.floor(Tween.lerp(anim.startY, anim.endY, easeT) - arc);

        ctx.save();
        ctx.translate(x + 8, y + 8);
        ctx.rotate(t * Math.PI * 4);
        ctx.translate(-(x + 8), -(y + 8));

        const col = LUDO_COLORS[anim.player];
        this.drawDossierPiece(ctx, x, y, col, anim.pieceId, false, false);
        ctx.restore();
      }
    });
  }

  drawVictoryBanner(ctx) {
    const winnerId = this.state?.winner ?? 0;
    const col = LUDO_COLORS[winnerId] || LUDO_COLORS[0];

    const cx = 240;
    const cy = 135;

    ctx.save();
    ctx.fillStyle = 'rgba(0, 0, 0, 0.45)';
    ctx.fillRect(120, cy - 25, 240, 50);

    ctx.fillStyle = PALETTE.PAPER_BASE;
    ctx.fillRect(124, cy - 21, 232, 42);

    ctx.strokeStyle = col.hex;
    ctx.lineWidth = 2;
    ctx.strokeRect(125, cy - 20, 230, 40);

    ctx.fillStyle = col.hex;
    ctx.font = 'bold 12px monospace';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(`🏆 ${col.name.toUpperCase()} CHIẾN THẮNG! 🏆`, cx, cy - 6);

    ctx.fillStyle = PALETTE.NAVY_BASE;
    ctx.font = '9px monospace';
    ctx.fillText('Đã hoàn tất lưu trữ 4/4 hồ sơ', cx, cy + 10);
    ctx.restore();
  }

  triggerMoveAnimation(move, fromPos, toPos) {
    const player = move.player;
    const pieceId = move.pieceId;

    const start = this.getCellPixelCoords(player, pieceId, fromPos);
    const target = this.getCellPixelCoords(player, pieceId, toPos);

    this.activeAnimations.push({
      type: 'hop',
      player,
      pieceId,
      startX: start.x,
      startY: start.y,
      targetX: target.x,
      targetY: target.y,
      startTime: performance.now(),
      duration: 380,
      onComplete: () => {
        this.particles.emitDustMote(target.x, target.y, 16, 16);

        if (move.isKick && move.kickedPlayer !== undefined && move.kickedPieceId !== undefined) {
          this.triggerKickAnimation(move.kickedPlayer, move.kickedPieceId, target.x + 8, target.y + 8);
        }

        if (move.isHomeTrack && move.targetPos === 5) {
          this.triggerGoalAnimation(target.x + 8, target.y + 8);
        }
      }
    });
  }

  triggerKickAnimation(kickedPlayer, kickedPieceId, hitX, hitY) {
    this.activeAnimations.push({
      type: 'stamp',
      text: 'BỔ SUNG',
      color: PALETTE.RED_BASE,
      x: hitX,
      y: hitY,
      angle: -0.14,
      startTime: performance.now(),
      duration: 850
    });

    this.particles.emitInkSplatter(hitX, hitY, PALETTE.RED_BASE, 16);
    this.particles.emitFeathers(hitX, hitY, PALETTE.RED_BASE, 12);
    this.cameraShake.trigger(5, 3);

    const barnCoord = this.barnCoords[kickedPlayer]?.[kickedPieceId];
    if (barnCoord) {
      const endX = this.boardOriginX + barnCoord.c * 16;
      const endY = this.boardOriginY + barnCoord.r * 16;

      this.activeAnimations.push({
        type: 'kickFly',
        player: kickedPlayer,
        pieceId: kickedPieceId,
        startX: hitX - 8,
        startY: hitY - 8,
        endX,
        endY,
        startTime: performance.now() + 100,
        duration: 520,
        onComplete: () => {
          this.particles.emitDustMote(endX, endY, 16, 16);
        }
      });
    }
  }

  triggerGoalAnimation(goalX, goalY) {
    this.activeAnimations.push({
      type: 'stamp',
      text: 'ĐÃ DUYỆT',
      color: PALETTE.PLANT_BASE,
      x: goalX,
      y: goalY,
      angle: 0.08,
      startTime: performance.now(),
      duration: 1000
    });

    this.particles.emitConfetti(goalX, goalY, 32);
    this.cameraShake.trigger(3, 2);
  }

  getCellPixelCoords(playerColor, pieceId, posData) {
    if (!posData || posData.state === 0) {
      const b = this.barnCoords[playerColor]?.[pieceId] || { r: 2, c: 2 };
      return { x: this.boardOriginX + b.c * 16, y: this.boardOriginY + b.r * 16 };
    } else if (posData.state === 1) {
      const t = this.trackCoords[posData.trackPos] || { r: 6, c: 1 };
      return { x: this.boardOriginX + t.c * 16, y: this.boardOriginY + t.r * 16 };
    } else if (posData.state === 2) {
      const h = this.homeCoords[playerColor]?.[posData.homeStep] || { r: 7, c: 1 };
      return { x: this.boardOriginX + h.c * 16, y: this.boardOriginY + h.r * 16 };
    }
    return { x: this.boardOriginX + 7 * 16, y: this.boardOriginY + 7 * 16 };
  }

  // ==========================================
  // BULLETPROOF INPUT & HIT-TESTING
  // ==========================================
  bindEvents() {
    this.canvas.addEventListener('click', this._onCanvasClick);
    this.canvas.addEventListener('mousemove', this._onCanvasMouseMove);
    window.addEventListener('keydown', this._onKeyDown);
  }

  handleClick(e) {
    const pt = this.rt.screenToVirtual(e.clientX, e.clientY, this.canvas);
    if (!pt) return;
    const lx = pt.x;
    const ly = pt.y;

    // 1. Click vào Dice Tray -> Tung xúc xắc
    const dt = this.diceTray;
    if (lx >= dt.x - 6 && lx <= dt.x + dt.w + 6 && ly >= dt.y - 6 && ly <= dt.y + dt.h + 6) {
      this.triggerDotNetRollDice();
      return;
    }

    if (!this.state || !this.state.players) return;
    const myTurn = this.state.currentTurnColor ?? this.state.currentTurn ?? 0;
    const player = this.state.players.find(p => p.color === myTurn);
    if (!player) return;

    // 2. Click vào ô ĐÍCH ĐẾN được gợi ý trong legalMoves
    if (this.legalMoves && this.legalMoves.length > 0) {
      for (const move of this.legalMoves) {
        let tx = 0, ty = 0;
        const playerColor = move.player ?? myTurn;
        if (move.type === 'Deploy' || move.isDeploy) {
          const startIdx = [0, 13, 26, 39][playerColor];
          const coord = this.trackCoords[startIdx];
          tx = this.boardOriginX + coord.c * 16;
          ty = this.boardOriginY + coord.r * 16;
        } else if (move.type === 'HomeTrack' || move.isHomeTrack) {
          const coord = this.homeCoords[playerColor]?.[move.targetPos ?? 0];
          if (coord) {
            tx = this.boardOriginX + coord.c * 16;
            ty = this.boardOriginY + coord.r * 16;
          }
        } else {
          const coord = this.trackCoords[move.targetPos ?? 0];
          if (coord) {
            tx = this.boardOriginX + coord.c * 16;
            ty = this.boardOriginY + coord.r * 16;
          }
        }

        if (lx >= tx - 4 && lx <= tx + 20 && ly >= ty - 4 && ly <= ty + 20) {
          this.selectedPieceId = move.pieceId;
          this.triggerDotNetPieceSelected(move.pieceId);
          return;
        }
      }
    }

    // 3. Click vào QUÂN CỜ của người chơi
    if (player.pieces) {
      for (const piece of player.pieces) {
        let px = 0;
        let py = 0;

        if (piece.state === 0) {
          const coord = this.barnCoords[player.color]?.[piece.id];
          if (!coord) continue;
          px = this.boardOriginX + coord.c * 16;
          py = this.boardOriginY + coord.r * 16;
        } else if (piece.state === 1 && piece.trackPos >= 0) {
          const coord = this.trackCoords[piece.trackPos];
          if (!coord) continue;
          px = this.boardOriginX + coord.c * 16;
          py = this.boardOriginY + coord.r * 16;
        } else if (piece.state === 2 && (piece.homeStep >= 0 || piece.homeTrackStep >= 0)) {
          const step = piece.homeStep >= 0 ? piece.homeStep : piece.homeTrackStep;
          const coord = this.homeCoords[player.color]?.[step];
          if (!coord) continue;
          px = this.boardOriginX + coord.c * 16;
          py = this.boardOriginY + coord.r * 16;
        }

        // Hitbox rộng 24x24 px để click cực nhạy
        if (lx >= px - 4 && lx <= px + 20 && ly >= py - 4 && ly <= py + 20) {
          this.selectedPieceId = piece.id;
          this.triggerDotNetPieceSelected(piece.id);
          return;
        }
      }
    }

    // 4. Click vào KHAY CHUỒNG (Barn) của mình khi đổ 6 -> Tự động ra quân
    const barnArea = [
      { x: this.boardOriginX, y: this.boardOriginY, w: 96, h: 96 }, // Đỏ
      { x: this.boardOriginX + 144, y: this.boardOriginY, w: 96, h: 96 }, // Xanh lam
      { x: this.boardOriginX + 144, y: this.boardOriginY + 144, w: 96, h: 96 }, // Vàng
      { x: this.boardOriginX, y: this.boardOriginY + 144, w: 96, h: 96 }, // Xanh lục
    ][myTurn];

    if (barnArea && lx >= barnArea.x && lx <= barnArea.x + barnArea.w && ly >= barnArea.y && ly <= barnArea.y + barnArea.h) {
      const deployable = player.pieces?.find(p => p.state === 0);
      if (deployable) {
        this.selectedPieceId = deployable.id;
        this.triggerDotNetPieceSelected(deployable.id);
        return;
      }
    }
  }

  handleMouseMove(e) {
    const pt = this.rt.screenToVirtual(e.clientX, e.clientY, this.canvas);
    if (!pt) {
      this.hoverCell = null;
      return;
    }
    this.hoverCell = { x: pt.x, y: pt.y };
  }

  handleKeyDown(e) {
    if (e.code === 'Space') {
      e.preventDefault();
      this.triggerDotNetRollDice();
    } else if (['Digit1', 'Digit2', 'Digit3', 'Digit4'].includes(e.code)) {
      const idx = parseInt(e.code.replace('Digit', ''), 10) - 1;
      this.triggerDotNetPieceSelected(idx);
    }
  }

  triggerDotNetRollDice() {
    if (this.dotNetRef) {
      if (typeof this.dotNetRef.onRollDiceClicked === 'function') {
        this.dotNetRef.onRollDiceClicked();
      } else if (typeof this.dotNetRef.invokeMethodAsync === 'function') {
        this.dotNetRef.invokeMethodAsync('OnRollDice');
      }
    }
  }

  triggerDotNetPieceSelected(pieceId) {
    if (this.dotNetRef) {
      if (typeof this.dotNetRef.onSelectMove === 'function') {
        this.dotNetRef.onSelectMove(pieceId);
      } else if (typeof this.dotNetRef.invokeMethodAsync === 'function') {
        this.dotNetRef.invokeMethodAsync('OnPieceSelected', pieceId);
      }
    }
  }

  updateState(dto, legalMoves = []) {
    if (this.state && dto && dto.lastMove) {
      const lm = dto.lastMove;
      const prevPiece = this.getPieceFromState(this.state, lm.player, lm.pieceId);
      const curPiece = this.getPieceFromState(dto, lm.player, lm.pieceId);

      if (prevPiece && curPiece) {
        this.triggerMoveAnimation(lm, prevPiece, curPiece);
      }
    }

    this.previousState = this.state;
    this.state = dto;
    this.legalMoves = legalMoves || [];
  }

  setLegalMoves(legalMoves = []) {
    this.legalMoves = legalMoves || [];
  }

  triggerDiceRoll(roll) {
    this.diceAnim.isRolling = true;
    this.diceAnim.startTime = performance.now();
    this.diceAnim.targetValue = roll;
    this.cameraShake.trigger(2, 1);
  }

  triggerKickFeathers(trackPos) {
    if (trackPos >= 0 && trackPos < this.trackCoords.length) {
      const coord = this.trackCoords[trackPos];
      const cx = this.boardOriginX + coord.c * 16 + 8;
      const cy = this.boardOriginY + coord.r * 16 + 8;
      this.particles.emitInkSplatter(cx, cy, PALETTE.RED_BASE, 16);
      this.particles.emitFeathers(cx, cy, PALETTE.RED_BASE, 12);
      this.cameraShake.trigger(5, 3);
    }
  }

  getPieceFromState(state, playerColor, pieceId) {
    if (!state || !state.players) return null;
    const p = state.players.find(pl => pl.color === playerColor);
    return p?.pieces?.find(pc => pc.id === pieceId) || null;
  }

  destroy() {
    if (this.animFrame) {
      cancelAnimationFrame(this.animFrame);
      this.animFrame = null;
    }
    this.canvas.removeEventListener('click', this._onCanvasClick);
    this.canvas.removeEventListener('mousemove', this._onCanvasMouseMove);
    if (typeof window !== 'undefined') {
      window.removeEventListener('keydown', this._onKeyDown);
    }
    this.particles.clear();
  }
}

export function initLudo(canvas, options = {}) {
  const renderer = new CoCaNguaRenderer(canvas, options);
  return renderer;
}

export const LudoRenderer = CoCaNguaRenderer;
