// snake.renderer.js - HTML5 Canvas 2D Pixel-Perfect Renderer for "Đàn Gà Con"
// Follows strictly the Web Canvas 2D Pixel Art rendering specifications:
// - Two-step render: 480x360 virtual canvas -> integer scaled & centered on screen canvas
// - Anti-jitter: all draw coordinates Math.floor/Math.round, integer shake
// - Layers: Back > Buildings > Entities (Y-sorted) > Front > AlwaysFront (Ambient, HUD, Particles)
// - Fixed timestep accumulator with lerp interpolation
// - Tinting via multiply & destination-in, cached
// - Ambient lighting with destination-out carving
// - 40-color palette, 1px dark selective outlines, 3-tone shading, soft shadows

import { SnakeEngine, Direction, GameStatus } from './snake.engine.js';
import { PALETTE } from './shared/palette.js';
import { spriteAtlas } from './shared/spriteAtlas.js';
import { sfx } from './shared/sfx.js';
import { Tween } from './pixel-core.js';

// Color tinter with multiply & destination-in cache
class SpriteTinter {
  constructor() {
    this.cache = new Map();
  }

  tint(spriteCanvas, colorHex) {
    if (!spriteCanvas) return null;
    const key = `${spriteCanvas._id || spriteCanvas.width + 'x' + spriteCanvas.height}_${colorHex}`;
    if (this.cache.has(key)) return this.cache.get(key);

    const c = document.createElement('canvas');
    c.width = spriteCanvas.width;
    c.height = spriteCanvas.height;
    const ctx = c.getContext('2d');
    ctx.imageSmoothingEnabled = false;

    // 1. Draw base sprite
    ctx.drawImage(spriteCanvas, 0, 0);

    // 2. Multiply color
    ctx.globalCompositeOperation = 'multiply';
    ctx.fillStyle = colorHex;
    ctx.fillRect(0, 0, c.width, c.height);

    // 3. Mask with original alpha
    ctx.globalCompositeOperation = 'destination-in';
    ctx.drawImage(spriteCanvas, 0, 0);

    ctx.globalCompositeOperation = 'source-over';
    this.cache.set(key, c);
    return c;
  }
}

const tinter = new SpriteTinter();

export class SnakeRenderer {
  constructor(screenCanvas, options = {}) {
    this.screenCanvas = screenCanvas;
    this.screenCtx = screenCanvas.getContext('2d');
    this.options = options;

    // [1] VIRTUAL CANVAS (Resolution 480x360, tile 16x16)
    this.virt = document.createElement('canvas');
    this.virt.width = 480;
    this.virt.height = 360;
    this.vctx = this.virt.getContext('2d');
    this.vctx.imageSmoothingEnabled = false;

    // Dimensions
    this.VIRT_WIDTH = 480;
    this.VIRT_HEIGHT = 360;
    this.FIELD_X = 16;
    this.FIELD_Y = 32;
    this.FIELD_WIDTH = 320;  // 20 tiles * 16px
    this.FIELD_HEIGHT = 320; // 20 tiles * 16px
    this.GRID_SIZE = 20;
    this.TILE_SIZE = 16;

    // HUD position
    this.HUD_X = 352;
    this.HUD_Y = 32;
    this.HUD_WIDTH = 116;
    this.HUD_HEIGHT = 320;

    // [3] LAYER CACHES
    this.bgCacheCanvas = null;
    this.bgCacheValid = false;

    // Ambient Lighting Canvas for Carving
    this.ambientCanvas = document.createElement('canvas');
    this.ambientCanvas.width = 480;
    this.ambientCanvas.height = 360;
    this.ambientCtx = this.ambientCanvas.getContext('2d');
    this.ambientCtx.imageSmoothingEnabled = false;

    // Engine & Timestep
    this.engine = new SnakeEngine(
      this.GRID_SIZE,
      this.GRID_SIZE,
      options.wrap ?? false
    );

    // [2] INTERPOLATION STATE
    // Track previous and current positions of snake body for lerp
    this.prevBody = [];
    this.currBody = [];
    this.syncBodyPositions();

    // Loop & Accumulator
    this.lastTime = 0;
    this.accumulator = 0;
    this.animFrame = null;
    this.isTabVisible = true;
    this.reducedMotion = !!options.reducedMotion;

    // Screen Shake
    this.shakeFrames = 0;
    this.shakeMag = 0;
    this.shakeX = 0;
    this.shakeY = 0;

    // Particles (max 300)
    this.particles = [];
    this.floatingTexts = [];

    // Ambient fireflies (for night/sunset ambient carving)
    this.fireflies = [
      { x: 40, y: 80, vx: 0.2, vy: 0.1, pulse: 0 },
      { x: 280, y: 120, vx: -0.15, vy: 0.2, pulse: 1.5 },
      { x: 160, y: 260, vx: 0.18, vy: -0.12, pulse: 3.0 },
      { x: 80, y: 300, vx: -0.1, vy: -0.15, pulse: 4.5 }
    ];

    // High score & stats
    this.highScore = parseInt(localStorage.getItem('stp_snake_highscore') || '0', 10);
    this.cropsHarvested = { 0: 0, 1: 0, 2: 0, 3: 0 }; // Corn, Carrot, Strawberry, Pumpkin

    // Audio muted state
    this.isMuted = sfx.isMuted;

    // Event listeners
    this._onVisibilityChange = this.handleVisibilityChange.bind(this);
    this._onBlur = this.handleBlur.bind(this);
    this._onResize = this.setupScreenCanvas.bind(this);

    this.init();
  }

  async init() {
    await spriteAtlas.init();
    this.setupScreenCanvas();
    this.buildStaticBackground();
    this.bindEvents();
    this.startLoop();
    this.notifyState();
  }

  setupScreenCanvas() {
    this.screenCanvas.width = this.VIRT_WIDTH;
    this.screenCanvas.height = this.VIRT_HEIGHT;
    this.screenCtx.imageSmoothingEnabled = false;
  }

  bindEvents() {
    document.addEventListener('visibilitychange', this._onVisibilityChange);
    window.addEventListener('blur', this._onBlur);
    this.resizeObserver = new ResizeObserver(() => this.setupScreenCanvas());
    this.resizeObserver.observe(this.screenCanvas.parentElement || this.screenCanvas);

    // Canvas click to start/restart
    this.screenCanvas.addEventListener('click', (e) => {
      if (this.engine.status === GameStatus.Ready || this.engine.status === GameStatus.GameOver || this.engine.status === GameStatus.Won) {
        this.startGame();
      } else if (this.engine.status === GameStatus.Paused) {
        this.engine.resume();
        this.notifyState();
      }
    });

    // Mobile touch swipe
    let touchStartX = 0;
    let touchStartY = 0;
    this.screenCanvas.addEventListener('touchstart', (e) => {
      const touch = e.touches[0];
      if (touch) {
        touchStartX = touch.clientX;
        touchStartY = touch.clientY;
      }
    }, { passive: true });

    this.screenCanvas.addEventListener('touchend', (e) => {
      const touch = e.changedTouches[0];
      if (!touch) return;
      const dx = touch.clientX - touchStartX;
      const dy = touch.clientY - touchStartY;
      const absDx = Math.abs(dx);
      const absDy = Math.abs(dy);

      if (Math.max(absDx, absDy) > 20) {
        if (absDx > absDy) {
          this.engine.enqueue(dx > 0 ? Direction.Right : Direction.Left);
        } else {
          this.engine.enqueue(dy > 0 ? Direction.Down : Direction.Up);
        }
      } else {
        if (this.engine.status !== GameStatus.Running) {
          this.startGame();
        }
      }
    }, { passive: true });
  }

  handleVisibilityChange() {
    if (document.hidden) {
      this.isTabVisible = false;
      this.accumulator = 0;
      if (this.engine.status === GameStatus.Running) {
        this.engine.pause();
        this.notifyState();
      }
    } else {
      this.isTabVisible = true;
      this.accumulator = 0;
      this.lastTime = performance.now();
    }
  }

  handleBlur() {
    this.accumulator = 0;
  }

  startGame() {
    this.engine.start();
    this.accumulator = 0;
    this.lastTime = performance.now();
    this.syncBodyPositions();
    this.notifyState();
  }

  setWrap(enabled) {
    this.engine.wrap = !!enabled;
    this.buildStaticBackground(); // Re-render fence indicator if needed
    this.notifyState();
  }

  setReducedMotion(enabled) {
    this.reducedMotion = !!enabled;
  }

  syncBodyPositions() {
    this.prevBody = this.engine.body.map(pt => ({ x: pt.x, y: pt.y }));
    this.currBody = this.engine.body.map(pt => ({ x: pt.x, y: pt.y }));
  }

  triggerShake(intensity = 2, frames = 6) {
    if (this.reducedMotion) return;
    this.shakeMag = Math.max(this.shakeMag, intensity);
    this.shakeFrames = Math.max(this.shakeFrames, frames);
  }

  // [3] LAYER: BACK & BUILDINGS STATIC CACHE
  buildStaticBackground() {
    this.bgCacheCanvas = document.createElement('canvas');
    this.bgCacheCanvas.width = this.VIRT_WIDTH;
    this.bgCacheCanvas.height = this.VIRT_HEIGHT;
    const bCtx = this.bgCacheCanvas.getContext('2d');
    bCtx.imageSmoothingEnabled = false;

    // 1. Outside yard patio (warm wooden desk & stone garden floor)
    bCtx.fillStyle = PALETTE.WOOD_DEEP;
    bCtx.fillRect(0, 0, this.VIRT_WIDTH, this.VIRT_HEIGHT);

    // Decorative wood planks pattern
    bCtx.fillStyle = PALETTE.WOOD_DARK;
    for (let y = 0; y < this.VIRT_HEIGHT; y += 24) {
      bCtx.fillRect(0, y, this.VIRT_WIDTH, 1);
    }

    // 2. Playfield lawn (320x320 at 16, 32)
    const grassLight = spriteAtlas.get('tile_grass_1');
    const grassFlower = spriteAtlas.get('tile_grass_flower');

    for (let r = 0; r < this.GRID_SIZE; r++) {
      for (let c = 0; c < this.GRID_SIZE; c++) {
        const tx = this.FIELD_X + c * this.TILE_SIZE;
        const ty = this.FIELD_Y + r * this.TILE_SIZE;

        // Subtle checkered warm greens
        bCtx.fillStyle = (r + c) % 2 === 0 ? '#589131' : '#4f832c';
        bCtx.fillRect(tx, ty, this.TILE_SIZE, this.TILE_SIZE);

        // Occasional flower or tuft
        if ((r * 7 + c * 13) % 11 === 0 && grassFlower) {
          bCtx.drawImage(grassFlower, tx, ty);
        } else if ((r * 5 + c * 17) % 7 === 0 && grassLight) {
          bCtx.drawImage(grassLight, tx, ty);
        }
      }
    }

    // 3. Wooden Fence Border around playfield
    const fenceColor = PALETTE.WOOD_BASE;
    const fenceDark = PALETTE.WOOD_DEEP;
    const fenceLight = PALETTE.WOOD_HIGHLIGHT;

    // Top fence
    bCtx.fillStyle = fenceDark;
    bCtx.fillRect(this.FIELD_X - 2, this.FIELD_Y - 3, this.FIELD_WIDTH + 4, 4);
    bCtx.fillStyle = fenceColor;
    bCtx.fillRect(this.FIELD_X - 1, this.FIELD_Y - 2, this.FIELD_WIDTH + 2, 2);
    bCtx.fillStyle = fenceLight;
    bCtx.fillRect(this.FIELD_X, this.FIELD_Y - 2, this.FIELD_WIDTH, 1);

    // Bottom fence
    bCtx.fillStyle = fenceDark;
    bCtx.fillRect(this.FIELD_X - 2, this.FIELD_Y + this.FIELD_HEIGHT - 1, this.FIELD_WIDTH + 4, 4);
    bCtx.fillStyle = fenceColor;
    bCtx.fillRect(this.FIELD_X - 1, this.FIELD_Y + this.FIELD_HEIGHT, this.FIELD_WIDTH + 2, 2);

    // Left fence posts
    bCtx.fillStyle = fenceDark;
    bCtx.fillRect(this.FIELD_X - 3, this.FIELD_Y - 2, 4, this.FIELD_HEIGHT + 4);
    bCtx.fillStyle = fenceColor;
    bCtx.fillRect(this.FIELD_X - 2, this.FIELD_Y - 1, 2, this.FIELD_HEIGHT + 2);

    // Right fence posts
    bCtx.fillStyle = fenceDark;
    bCtx.fillRect(this.FIELD_X + this.FIELD_WIDTH - 1, this.FIELD_Y - 2, 4, this.FIELD_HEIGHT + 4);
    bCtx.fillStyle = fenceColor;
    bCtx.fillRect(this.FIELD_X + this.FIELD_WIDTH, this.FIELD_Y - 1, 2, this.FIELD_HEIGHT + 2);

    // 4. Buildings & Props:
    // Old archive filing cabinet in the corner (warm oak wood with brass handles)
    this.drawCabinet(bCtx, 2, 34);

    // Potted plant near bottom corner
    this.drawPottedPlant(bCtx, 2, 320);

    // Stacks of archives dossiers tied with twine
    this.drawDossierStack(bCtx, 2, 180);

    this.bgCacheValid = true;
  }

  drawCabinet(ctx, x, y) {
    // Cabinet body (12x24)
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.fillRect(x, y, 12, 24);
    ctx.fillStyle = PALETTE.WOOD_BASE;
    ctx.fillRect(x + 1, y + 1, 10, 22);

    // Drawers
    for (let d = 0; d < 3; d++) {
      const dy = y + 2 + d * 7;
      ctx.fillStyle = PALETTE.WOOD_MID;
      ctx.fillRect(x + 2, dy, 8, 6);
      ctx.fillStyle = PALETTE.BRONZE_BASE;
      ctx.fillRect(x + 5, dy + 2, 2, 1); // brass handle
    }
  }

  drawPottedPlant(ctx, x, y) {
    // Terracotta pot
    ctx.fillStyle = '#9b5028';
    ctx.fillRect(x + 2, y + 8, 8, 8);
    ctx.fillStyle = '#b97a48';
    ctx.fillRect(x + 1, y + 7, 10, 2);

    // Green leaves
    ctx.fillStyle = PALETTE.PLANT_DARK;
    ctx.fillRect(x + 3, y + 3, 6, 5);
    ctx.fillStyle = PALETTE.PLANT_BASE;
    ctx.fillRect(x + 4, y + 1, 4, 4);
    ctx.fillStyle = PALETTE.PLANT_LIGHT;
    ctx.fillRect(x + 5, y + 2, 2, 2);
  }

  drawDossierStack(ctx, x, y) {
    // Paper files tied with twine
    ctx.fillStyle = PALETTE.PAPER_BASE;
    ctx.fillRect(x + 1, y, 10, 12);
    ctx.fillStyle = PALETTE.RED_BASE;
    ctx.fillRect(x + 1, y + 2, 10, 1); // Red folder label
    ctx.fillStyle = PALETTE.PAPER_DARK;
    ctx.fillRect(x + 5, y, 2, 12);     // Twine cord
  }

  // [4] MAIN LOOP (Fixed Timestep Accumulator)
  startLoop() {
    this.lastTime = performance.now();

    const loop = (currentTime) => {
      const dt = Math.min(currentTime - this.lastTime, 100);
      this.lastTime = currentTime;

      // Fixed timestep updates
      if (this.isTabVisible && this.engine.status === GameStatus.Running) {
        this.accumulator += dt;

        let ticks = 0;
        while (this.accumulator >= this.engine.stepMs && ticks < 3) {
          // Store previous positions before tick
          this.prevBody = this.engine.body.map(pt => ({ x: pt.x, y: pt.y }));

          const res = this.engine.tick();
          this.currBody = this.engine.body.map(pt => ({ x: pt.x, y: pt.y }));

          this.accumulator -= this.engine.stepMs;
          ticks++;

          // Handle sound and particle effects on eat
          if (res.ate) {
            sfx.playEat();
            const cropType = this.engine.food.type;
            this.cropsHarvested[cropType] = (this.cropsHarvested[cropType] || 0) + 1;

            if (this.engine.score > this.highScore) {
              this.highScore = this.engine.score;
              localStorage.setItem('stp_snake_highscore', this.highScore.toString());
            }

            // Burst particles at head
            const hx = this.FIELD_X + this.engine.head.x * 16 + 8;
            const hy = this.FIELD_Y + this.engine.head.y * 16 + 8;
            this.emitCrumbs(hx, hy);
            this.emitFloatingText(hx, hy - 4, '+10');
          }

          if (res.gameOver) {
            sfx.playGameOver?.() || sfx.playTone?.(140, 'sawtooth', 0.25);
            this.triggerShake(3, 8);
            this.accumulator = 0;
            break;
          }

          if (this.engine.status === GameStatus.Won) {
            sfx.playWin?.();
            this.triggerShake(2, 6);
            this.accumulator = 0;
            break;
          }
        }

        if (this.accumulator >= this.engine.stepMs) {
          this.accumulator = 0;
        }

        if (ticks > 0) {
          this.notifyState();
        }
      }

      // Update screen shake
      if (this.shakeFrames > 0 && !this.reducedMotion) {
        this.shakeX = (Math.random() > 0.5 ? 1 : -1) * Math.floor(Math.random() * (this.shakeMag + 1));
        this.shakeY = (Math.random() > 0.5 ? 1 : -1) * Math.floor(Math.random() * (this.shakeMag + 1));
        this.shakeFrames--;
      } else {
        this.shakeX = 0;
        this.shakeY = 0;
        this.shakeMag = 0;
      }

      // Update particles
      this.updateParticles();

      // [9] FRAME PIPELINE
      const alpha = this.engine.status === GameStatus.Running 
        ? Math.min(1, Math.max(0, this.accumulator / this.engine.stepMs)) 
        : 1;

      this.vctx.clearRect(0, 0, this.VIRT_WIDTH, this.VIRT_HEIGHT);

      this.drawBack();
      this.drawBuildings();
      this.drawEntitiesYSorted(alpha, currentTime);
      this.drawFront();
      this.drawAmbientOverlay(currentTime);
      this.drawHud(currentTime);

      this.present(this.screenCanvas, this.screenCtx);

      this.animFrame = requestAnimationFrame(loop);
    };

    this.animFrame = requestAnimationFrame(loop);
  }

  // [9] PRESENT FUNCTION (PointClamp nearest-neighbor to screen canvas)
  present(screen, sctx) {
    if (screen.width !== this.VIRT_WIDTH || screen.height !== this.VIRT_HEIGHT) {
      screen.width = this.VIRT_WIDTH;
      screen.height = this.VIRT_HEIGHT;
    }

    sctx.imageSmoothingEnabled = false;
    const sx = Math.floor(this.shakeX);
    const sy = Math.floor(this.shakeY);
    if (sx !== 0 || sy !== 0) {
      sctx.fillStyle = '#1c2818';
      sctx.fillRect(0, 0, this.VIRT_WIDTH, this.VIRT_HEIGHT);
      sctx.drawImage(this.virt, sx, sy);
    } else {
      sctx.drawImage(this.virt, 0, 0);
    }
  }

  // LAYER 1: BACK
  drawBack() {
    if (!this.bgCacheValid || !this.bgCacheCanvas) {
      this.buildStaticBackground();
    }
    this.vctx.drawImage(this.bgCacheCanvas, 0, 0);
  }

  // LAYER 2: BUILDINGS
  drawBuildings() {
    // Buildings already baked into bgCacheCanvas for optimal 60fps
  }

  // LAYER 3: ENTITIES (Y-SORTED with lerp interpolation)
  drawEntitiesYSorted(alpha, timeMs) {
    const entities = [];

    // 1. Food Entity
    const food = this.engine.food;
    const foodX = this.FIELD_X + food.x * this.TILE_SIZE;
    const foodY = this.FIELD_Y + food.y * this.TILE_SIZE;
    entities.push({
      yFeet: foodY + 14,
      draw: () => this.drawFood(foodX, foodY, food.type, timeMs)
    });

    // 2. Snake Chicks Body
    const bodyLen = this.engine.body.length;
    for (let i = 1; i < bodyLen; i++) {
      const prev = this.prevBody[i] || this.engine.body[i];
      const curr = this.currBody[i] || this.engine.body[i];

      // Handle wrap jumping
      const px = Math.abs(curr.x - prev.x) > 1 ? curr.x : Tween.lerp(prev.x, curr.x, alpha);
      const py = Math.abs(curr.y - prev.y) > 1 ? curr.y : Tween.lerp(prev.y, curr.y, alpha);

      const drawX = Math.round(this.FIELD_X + px * this.TILE_SIZE);
      const drawY = Math.round(this.FIELD_Y + py * this.TILE_SIZE);

      entities.push({
        yFeet: drawY + 14,
        draw: () => this.drawChick(drawX, drawY, i, bodyLen, timeMs)
      });
    }

    // 3. Mother Hen Head
    if (bodyLen > 0) {
      const prevH = this.prevBody[0] || this.engine.body[0];
      const currH = this.currBody[0] || this.engine.body[0];

      const hx = Math.abs(currH.x - prevH.x) > 1 ? currH.x : Tween.lerp(prevH.x, currH.x, alpha);
      const hy = Math.abs(currH.y - prevH.y) > 1 ? currH.y : Tween.lerp(prevH.y, currH.y, alpha);

      const drawHX = Math.round(this.FIELD_X + hx * this.TILE_SIZE);
      const drawHY = Math.round(this.FIELD_Y + hy * this.TILE_SIZE);

      entities.push({
        yFeet: drawHY + 14,
        draw: () => this.drawMotherHen(drawHX, drawHY, this.engine.currentDirection, timeMs)
      });
    }

    // Sort ascending by feet Y
    entities.sort((a, b) => a.yFeet - b.yFeet);

    // Render sorted entities
    for (let i = 0; i < entities.length; i++) {
      entities[i].draw();
    }
  }

  // Draw Food item with bounce & sparkle
  drawFood(x, y, cropType, timeMs) {
    const ctx = this.vctx;
    const bounce = this.reducedMotion ? 0 : Math.round(Math.sin(timeMs * 0.008) * 1.5);

    // Soft drop shadow
    ctx.fillStyle = PALETTE.SHADOW_SOFT || 'rgba(28, 18, 12, 0.25)';
    ctx.beginPath();
    ctx.ellipse(x + 8, y + 14, 5, 2, 0, 0, Math.PI * 2);
    ctx.fill();

    const cropNames = ['crop_corn', 'crop_carrot', 'crop_strawberry', 'crop_pumpkin'];
    const cropSpr = spriteAtlas.get(cropNames[cropType % 4]) || spriteAtlas.get('crop_carrot');

    if (cropSpr) {
      ctx.drawImage(cropSpr, x, y + bounce);
    } else {
      // Fallback 16x16 crop block with highlights
      const colors = [PALETTE.BRONZE_BASE, PALETTE.RED_BASE, '#e73845', '#aa420c'];
      ctx.fillStyle = colors[cropType % 4];
      ctx.fillRect(x + 3, y + 3 + bounce, 10, 10);
      ctx.fillStyle = PALETTE.WHITE_IVORY;
      ctx.fillRect(x + 5, y + 5 + bounce, 2, 2);
    }
  }

  // Draw Body Chick (yellow fluffy chick with phase bobbing)
  drawChick(x, y, index, total, timeMs) {
    const ctx = this.vctx;
    const bob = this.reducedMotion ? 0 : Math.round(Math.sin(timeMs * 0.012 + index * 0.55) * 1.5);

    // Soft drop shadow
    ctx.fillStyle = 'rgba(28, 18, 12, 0.22)';
    ctx.beginPath();
    ctx.ellipse(x + 8, y + 14, 5, 2, 0, 0, Math.PI * 2);
    ctx.fill();

    const animFrame = Math.floor((timeMs * 0.006 + index) % 2);
    const chickSpr = spriteAtlas.get(`snake_chick_${animFrame}`) || spriteAtlas.get('snake_chick');

    if (chickSpr) {
      ctx.drawImage(chickSpr, x, y + bob);
    } else {
      // Procedural pixel chick
      ctx.fillStyle = '#fbc531';
      ctx.fillRect(x + 3, y + 4 + bob, 10, 8);
      ctx.fillStyle = '#fce588';
      ctx.fillRect(x + 4, y + 5 + bob, 4, 3);
      ctx.fillStyle = '#e1b12c';
      ctx.fillRect(x + 3, y + 11 + bob, 10, 2);
      // Eye & beak
      ctx.fillStyle = '#2f3640';
      ctx.fillRect(x + 8, y + 6 + bob, 1, 1);
      ctx.fillStyle = '#f59e0b';
      ctx.fillRect(x + 10, y + 7 + bob, 2, 2);
    }
  }

  // Draw Mother Hen (4 directions, comb, blinking eye)
  drawMotherHen(x, y, dir, timeMs) {
    const ctx = this.vctx;
    const bob = this.reducedMotion ? 0 : Math.round(Math.sin(timeMs * 0.012) * 1.5);

    // Soft drop shadow
    ctx.fillStyle = 'rgba(28, 18, 12, 0.28)';
    ctx.beginPath();
    ctx.ellipse(x + 8, y + 14, 6, 2.5, 0, 0, Math.PI * 2);
    ctx.fill();

    const dirKey = (dir || Direction.Right).toLowerCase();
    const animFrame = Math.floor((timeMs * 0.008) % 4);
    const henSpr = spriteAtlas.get(`snake_hen_${dirKey}_${animFrame}`) || spriteAtlas.get(`snake_hen_${dirKey}`);

    if (henSpr) {
      ctx.drawImage(henSpr, x, y + bob);
    } else {
      // Fallback ivory hen
      ctx.fillStyle = PALETTE.PAPER_LIGHT;
      ctx.fillRect(x + 2, y + 2 + bob, 12, 11);
      ctx.fillStyle = PALETTE.RED_BASE;
      ctx.fillRect(x + 5, y + bob, 6, 3); // Comb
      ctx.fillStyle = PALETTE.BRONZE_BASE;
      ctx.fillRect(x + 10, y + 6 + bob, 3, 3); // Beak
      ctx.fillStyle = '#2c1810';
      ctx.fillRect(x + 8, y + 4 + bob, 2, 2); // Eye
    }
  }

  // LAYER 4: FRONT
  drawFront() {
    // Front fence bottom rail slightly overlapping ground
    const ctx = this.vctx;
    ctx.fillStyle = PALETTE.WOOD_DEEP;
    ctx.fillRect(this.FIELD_X, this.FIELD_Y + this.FIELD_HEIGHT - 1, this.FIELD_WIDTH, 2);
  }

  // [6] LAYER: AMBIENT OVERLAY + CARVING (destination-out rings)
  drawAmbientOverlay(timeMs) {
    if (this.reducedMotion) return;

    const hours = new Date().getHours() + new Date().getMinutes() / 60;
    let timeOfDay = 'day';
    let baseColor = 'rgba(255, 240, 200, 0.03)';

    if (hours >= 16.5 && hours < 18.5) {
      timeOfDay = 'sunset';
      baseColor = 'rgba(215, 90, 25, 0.16)';
    } else if (hours >= 18.5 || hours < 6.0) {
      timeOfDay = 'night';
      baseColor = 'rgba(15, 22, 45, 0.28)';
    }

    const actx = this.ambientCtx;
    actx.clearRect(0, 0, this.VIRT_WIDTH, this.VIRT_HEIGHT);
    actx.fillStyle = baseColor;
    actx.fillRect(0, 0, this.VIRT_WIDTH, this.VIRT_HEIGHT);

    // Carve light in Sunset/Night mode
    if (timeOfDay !== 'day') {
      actx.globalCompositeOperation = 'destination-out';

      // 1. Light around Mother Hen head
      const hx = Math.round(this.FIELD_X + this.engine.head.x * 16 + 8);
      const hy = Math.round(this.FIELD_Y + this.engine.head.y * 16 + 8);
      this.carveLightRing(actx, hx, hy, 28);

      // 2. Light around fireflies
      for (const fly of this.fireflies) {
        fly.x += fly.vx;
        fly.y += fly.vy;
        if (fly.x < this.FIELD_X || fly.x > this.FIELD_X + this.FIELD_WIDTH) fly.vx *= -1;
        if (fly.y < this.FIELD_Y || fly.y > this.FIELD_Y + this.FIELD_HEIGHT) fly.vy *= -1;

        const pulse = Math.sin(timeMs * 0.005 + fly.pulse);
        if (pulse > 0.2) {
          this.carveLightRing(actx, Math.round(fly.x), Math.round(fly.y), 16);
        }
      }

      actx.globalCompositeOperation = 'source-over';
    }

    // Blend ambient overlay onto virtual canvas
    this.vctx.drawImage(this.ambientCanvas, 0, 0);

    // Draw firefly yellow dots at night
    if (timeOfDay !== 'day') {
      this.vctx.fillStyle = '#fffa65';
      for (const fly of this.fireflies) {
        const pulse = Math.sin(timeMs * 0.005 + fly.pulse);
        if (pulse > 0.3) {
          this.vctx.fillRect(Math.round(fly.x), Math.round(fly.y), 2, 2);
        }
      }
    }
  }

  carveLightRing(ctx, cx, cy, radius) {
    // 2-3 dithered rings without smooth gradient
    ctx.fillStyle = 'rgba(0, 0, 0, 0.85)';
    ctx.beginPath();
    ctx.arc(cx, cy, Math.floor(radius * 0.45), 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = 'rgba(0, 0, 0, 0.45)';
    ctx.beginPath();
    ctx.arc(cx, cy, Math.floor(radius * 0.8), 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = 'rgba(0, 0, 0, 0.20)';
    ctx.beginPath();
    ctx.arc(cx, cy, radius, 0, Math.PI * 2);
    ctx.fill();
  }

  // LAYER 5: HUD & ALWAYS FRONT
  drawHud(timeMs) {
    const ctx = this.vctx;

    // 1. Top Wooden Sign Board ("SÂN SAU HỒ SƠ - ĐÀN GÀ CON")
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.fillRect(16, 4, 448, 24);
    ctx.fillStyle = PALETTE.WOOD_BASE;
    ctx.fillRect(17, 5, 446, 22);
    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(18, 6, 444, 20);

    // Brass screw studs at corners
    ctx.fillStyle = PALETTE.BRONZE_LIGHT;
    ctx.fillRect(20, 8, 2, 2);
    ctx.fillRect(458, 8, 2, 2);
    ctx.fillRect(20, 22, 2, 2);
    ctx.fillRect(458, 22, 2, 2);

    // Title banner text
    ctx.fillStyle = PALETTE.PAPER_LIGHT;
    ctx.font = 'bold 12px monospace';
    ctx.textAlign = 'center';
    ctx.fillText('SÂN SAU HỒ SƠ - ĐÀN GÀ CON', 240, 20);

    // 2. Right Column Paper Voucher HUD (352, 32, 116, 320)
    this.drawPaperVoucher(ctx, this.HUD_X, this.HUD_Y, this.HUD_WIDTH, this.HUD_HEIGHT);

    // 3. Render Particles & Floating "+10" Texts
    this.renderParticles(ctx);

    // 4. Overlays: Ready, Paused, GameOver, Won
    this.drawStateOverlays(ctx);
  }

  drawPaperVoucher(ctx, x, y, w, h) {
    // Paper kem background with soft drop shadow
    ctx.fillStyle = 'rgba(28, 18, 12, 0.28)';
    ctx.fillRect(x + 2, y + 2, w, h);

    ctx.fillStyle = PALETTE.PAPER_BASE;
    ctx.fillRect(x, y, w, h);
    ctx.fillStyle = PALETTE.PAPER_LIGHT;
    ctx.fillRect(x + 2, y + 2, w - 4, h - 4);

    // Red dashed border (selective outline)
    ctx.fillStyle = PALETTE.RED_BASE;
    for (let bx = x + 3; bx < x + w - 3; bx += 6) {
      ctx.fillRect(bx, y + 3, 3, 1);
      ctx.fillRect(bx, y + h - 4, 3, 1);
    }
    for (let by = y + 3; by < y + h - 3; by += 6) {
      ctx.fillRect(x + 3, by, 1, 3);
      ctx.fillRect(x + w - 4, by, 1, 3);
    }

    // Brass butterfly clip at top center
    ctx.fillStyle = PALETTE.BRONZE_DARK;
    ctx.fillRect(x + Math.floor(w / 2) - 10, y - 2, 20, 8);
    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.fillRect(x + Math.floor(w / 2) - 8, y - 1, 16, 6);
    ctx.fillStyle = PALETTE.BRONZE_LIGHT;
    ctx.fillRect(x + Math.floor(w / 2) - 6, y, 12, 2);

    // Text Content
    ctx.textAlign = 'center';

    // Header
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.font = 'bold 10px monospace';
    ctx.fillText('PHIẾU THEO DÕI', x + Math.floor(w / 2), y + 22);

    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(x + 12, y + 26, w - 24, 1);

    // Đàn gà: [Length] con
    ctx.textAlign = 'left';
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.font = '9px monospace';
    ctx.fillText('Đàn gà con:', x + 8, y + 42);
    ctx.fillStyle = PALETTE.BRONZE_BASE;
    ctx.font = 'bold 11px monospace';
    ctx.fillText(`${this.engine.body.length} con`, x + 72, y + 42);

    // Điểm số (Big Red font)
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.font = '9px monospace';
    ctx.fillText('Điểm số:', x + 8, y + 62);
    ctx.fillStyle = PALETTE.RED_BASE;
    ctx.font = 'bold 16px monospace';
    ctx.fillText(`${this.engine.score}`, x + 8, y + 80);

    // Kỷ lục
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.font = '9px monospace';
    ctx.fillText('Kỷ lục cao:', x + 8, y + 98);
    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.font = 'bold 11px monospace';
    ctx.fillText(`${this.highScore}`, x + 8, y + 112);

    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(x + 8, y + 120, w - 16, 1);

    // Nông sản đã thu (Corn, Carrot, Strawberry, Pumpkin)
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.font = 'bold 9px monospace';
    ctx.fillText('Nông sản thu:', x + 8, y + 134);

    const cropLabels = ['Ngô:', 'Cà rốt:', 'Dâu:', 'Bí:'];
    const cropColors = [PALETTE.BRONZE_BASE, PALETTE.RED_BASE, '#e73845', '#aa420c'];
    for (let c = 0; c < 4; c++) {
      const cy = y + 150 + c * 16;
      ctx.fillStyle = cropColors[c];
      ctx.fillRect(x + 10, cy - 7, 6, 6);
      ctx.fillStyle = PALETTE.WOOD_DARK;
      ctx.font = '9px monospace';
      ctx.fillText(cropLabels[c], x + 20, cy - 1);
      ctx.fillText(`${this.cropsHarvested[c] || 0}`, x + 76, cy - 1);
    }

    ctx.fillStyle = PALETTE.WOOD_MID;
    ctx.fillRect(x + 8, y + 218, w - 16, 1);

    // Tốc độ
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.font = '9px monospace';
    ctx.fillText('Tốc độ nhịp:', x + 8, y + 234);
    const speedLabel = this.engine.stepMs <= 70 ? 'Tối đa' : this.engine.stepMs <= 110 ? 'Nhanh' : 'Bình thường';
    ctx.fillStyle = this.engine.stepMs <= 70 ? PALETTE.RED_BASE : PALETTE.WOOD_DARK;
    ctx.font = 'bold 9px monospace';
    ctx.fillText(`${this.engine.stepMs}ms (${speedLabel})`, x + 8, y + 248);

    // Chế độ rào
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.font = '9px monospace';
    ctx.fillText('Rào biên:', x + 8, y + 266);
    ctx.fillStyle = this.engine.wrap ? PALETTE.PLANT_BASE : PALETTE.RED_BASE;
    ctx.font = 'bold 9px monospace';
    ctx.fillText(this.engine.wrap ? 'Xuyên rào (BẬT)' : 'Có rào (TẮT)', x + 8, y + 280);

    // Trạng thái
    ctx.fillStyle = PALETTE.WOOD_DARK;
    ctx.font = '9px monospace';
    ctx.fillText('Trạng thái:', x + 8, y + 298);
    const statusText = 
      this.engine.status === GameStatus.Running ? 'Đang chạy' :
      this.engine.status === GameStatus.Paused ? 'Tạm dừng' :
      this.engine.status === GameStatus.GameOver ? 'Dừng việc' :
      this.engine.status === GameStatus.Won ? 'Hoàn thành' : 'Sẵn sàng';
    ctx.fillStyle = 
      this.engine.status === GameStatus.Running ? PALETTE.PLANT_BASE :
      this.engine.status === GameStatus.GameOver ? PALETTE.RED_BASE : PALETTE.WOOD_DARK;
    ctx.font = 'bold 10px monospace';
    ctx.fillText(statusText, x + 8, y + 312);
  }

  drawStateOverlays(ctx) {
    const fx = this.FIELD_X;
    const fy = this.FIELD_Y;
    const fw = this.FIELD_WIDTH;
    const fh = this.FIELD_HEIGHT;

    if (this.engine.status === GameStatus.Ready) {
      ctx.fillStyle = 'rgba(15, 22, 34, 0.72)';
      ctx.fillRect(fx, fy, fw, fh);

      ctx.fillStyle = PALETTE.BRONZE_BASE;
      ctx.font = 'bold 16px monospace';
      ctx.textAlign = 'center';
      ctx.fillText('SÂN SAU HỒ SƠ - ĐÀN GÀ CON', fx + fw / 2, fy + 120);

      ctx.fillStyle = PALETTE.PAPER_LIGHT;
      ctx.font = '11px monospace';
      ctx.fillText('Điều khiển: [Mũi tên] hoặc [WASD]', fx + fw / 2, fy + 155);
      ctx.fillText('Bấm [SPACE] hoặc Chạm màn hình để bắt đầu', fx + fw / 2, fy + 180);
      ctx.fillText('[P]: Tạm dừng | [Esc]: Bảo vệ văn phòng', fx + fw / 2, fy + 205);
    } else if (this.engine.status === GameStatus.Paused) {
      ctx.fillStyle = 'rgba(15, 22, 34, 0.65)';
      ctx.fillRect(fx, fy, fw, fh);

      ctx.fillStyle = PALETTE.BRONZE_BASE;
      ctx.font = 'bold 18px monospace';
      ctx.textAlign = 'center';
      ctx.fillText('TẠM DỪNG', fx + fw / 2, fy + 150);

      ctx.fillStyle = PALETTE.PAPER_LIGHT;
      ctx.font = '11px monospace';
      ctx.fillText('Bấm [P] hoặc [SPACE] để tiếp tục', fx + fw / 2, fy + 180);
    } else if (this.engine.status === GameStatus.GameOver) {
      ctx.fillStyle = 'rgba(15, 22, 34, 0.78)';
      ctx.fillRect(fx, fy, fw, fh);

      // Rubber stamp box ("LƯU HỒ SƠ - ĐÃ DỪNG")
      const stampW = 220;
      const stampH = 46;
      const sx = fx + Math.floor((fw - stampW) / 2);
      const sy = fy + 100;

      ctx.strokeStyle = PALETTE.RED_BASE;
      ctx.lineWidth = 3;
      ctx.strokeRect(sx, sy, stampW, stampH);

      ctx.fillStyle = PALETTE.RED_BASE;
      ctx.font = 'bold 16px monospace';
      ctx.textAlign = 'center';
      ctx.fillText('LƯU HỒ SƠ - ĐÃ DỪNG', fx + fw / 2, sy + 28);

      ctx.fillStyle = PALETTE.BRONZE_BASE;
      ctx.font = '12px monospace';
      ctx.fillText(`Lý do: Đâm ${this.engine.gameOverReason || 'vào vật cản'}!`, fx + fw / 2, fy + 175);

      ctx.fillStyle = PALETTE.PAPER_LIGHT;
      ctx.font = '12px monospace';
      ctx.fillText(`Điểm số: ${this.engine.score}  |  Kỷ lục: ${this.highScore}`, fx + fw / 2, fy + 200);

      ctx.fillStyle = PALETTE.PLANT_LIGHT;
      ctx.font = '11px monospace';
      ctx.fillText('Bấm [SPACE] hoặc Chạm vào đây để chơi lại', fx + fw / 2, fy + 230);
    } else if (this.engine.status === GameStatus.Won) {
      ctx.fillStyle = 'rgba(15, 22, 34, 0.78)';
      ctx.fillRect(fx, fy, fw, fh);

      // Rubber stamp box ("HOÀN THÀNH XUẤT SẮC")
      const stampW = 240;
      const stampH = 46;
      const sx = fx + Math.floor((fw - stampW) / 2);
      const sy = fy + 100;

      ctx.strokeStyle = PALETTE.PLANT_BASE;
      ctx.lineWidth = 3;
      ctx.strokeRect(sx, sy, stampW, stampH);

      ctx.fillStyle = PALETTE.PLANT_LIGHT;
      ctx.font = 'bold 15px monospace';
      ctx.textAlign = 'center';
      ctx.fillText('HOÀN THÀNH XUẤT SẮC NHIỆM VỤ', fx + fw / 2, sy + 28);

      ctx.fillStyle = PALETTE.PAPER_LIGHT;
      ctx.font = '12px monospace';
      ctx.fillText(`Đàn gà đã lớn kín toàn bộ sân: ${this.engine.score} điểm!`, fx + fw / 2, fy + 180);

      ctx.fillStyle = PALETTE.BRONZE_BASE;
      ctx.font = '11px monospace';
      ctx.fillText('Bấm [SPACE] để bắt đầu ván mới', fx + fw / 2, fy + 215);
    }
  }

  // PARTICLE SYSTEM (Crumbs, Ink, Floating Texts)
  emitCrumbs(x, y, count = 12) {
    if (this.reducedMotion) count = Math.min(count, 3);
    const colors = [PALETTE.BRONZE_BASE, PALETTE.BRONZE_LIGHT, '#fce588', PALETTE.PLANT_LIGHT];
    for (let i = 0; i < count; i++) {
      if (this.particles.length >= 300) break;
      const angle = Math.random() * Math.PI * 2;
      const speed = 0.5 + Math.random() * 1.8;
      this.particles.push({
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed,
        life: 14 + Math.floor(Math.random() * 10),
        maxLife: 24,
        color: colors[Math.floor(Math.random() * colors.length)],
        size: 2
      });
    }
  }

  emitFloatingText(x, y, text) {
    this.floatingTexts.push({
      x,
      y,
      text,
      life: 30,
      maxLife: 30
    });
  }

  updateParticles() {
    for (let i = this.particles.length - 1; i >= 0; i--) {
      const p = this.particles[i];
      p.life--;
      if (p.life <= 0) {
        this.particles.splice(i, 1);
        continue;
      }
      p.x += p.vx;
      p.y += p.vy;
      p.vy += 0.05; // soft gravity
    }

    for (let i = this.floatingTexts.length - 1; i >= 0; i--) {
      const ft = this.floatingTexts[i];
      ft.life--;
      if (ft.life <= 0) {
        this.floatingTexts.splice(i, 1);
        continue;
      }
      ft.y -= 0.6; // float up
    }
  }

  renderParticles(ctx) {
    // 1. Draw particles
    for (let i = 0; i < this.particles.length; i++) {
      const p = this.particles[i];
      ctx.fillStyle = p.color;
      ctx.fillRect(Math.round(p.x), Math.round(p.y), p.size, p.size);
    }

    // 2. Draw floating "+10" texts
    for (let i = 0; i < this.floatingTexts.length; i++) {
      const ft = this.floatingTexts[i];
      const alpha = ft.life / ft.maxLife;
      ctx.fillStyle = `rgba(245, 215, 110, ${alpha.toFixed(2)})`;
      ctx.font = 'bold 11px monospace';
      ctx.textAlign = 'center';
      ctx.fillText(ft.text, Math.round(ft.x), Math.round(ft.y));
    }
  }

  notifyState() {
    const state = this.engine.getState();
    state.highScore = this.highScore;
    state.isMuted = this.isMuted;
    state.cropsHarvested = { ...this.cropsHarvested };
    if (typeof this.options.onStateChange === 'function') {
      this.options.onStateChange(state);
    }
  }

  destroy() {
    if (this.animFrame) {
      cancelAnimationFrame(this.animFrame);
    }
    if (this.resizeObserver) {
      this.resizeObserver.disconnect();
    }
    document.removeEventListener('visibilitychange', this._onVisibilityChange);
    window.removeEventListener('blur', this._onBlur);
  }
}

export function initSnake(screenCanvas, options) {
  return new SnakeRenderer(screenCanvas, options);
}
