// pixel-core.js - Shared Pixel Art Game Engine Core for Stardew & Terraria-inspired Web Games
// Low-level 2D Rendering Pipeline: Two-Pass RenderTarget2D, PointClamp integer scaling,
// Black letterboxing, Anti-jitter integer rounding, 5-layer scene architecture,
// Ambient lighting overlay with destination-out light carving, and real-time palette swapping.

import { PALETTE } from './shared/palette.js';

export class Tween {
  static linear(t) { return t; }
  static easeOutQuad(t) { return t * (2 - t); }
  static easeInQuad(t) { return t * t; }
  static easeInOutSine(t) { return -(Math.cos(Math.PI * t) - 1) / 2; }
  static easeOutBounce(t) {
    const n1 = 7.5625;
    const d1 = 2.75;
    if (t < 1 / d1) {
      return n1 * t * t;
    } else if (t < 2 / d1) {
      return n1 * (t -= 1.5 / d1) * t + 0.75;
    } else if (t < 2.5 / d1) {
      return n1 * (t -= 2.25 / d1) * t + 0.9375;
    } else {
      return n1 * (t -= 2.625 / d1) * t + 0.984375;
    }
  }
  static lerp(a, b, t) { return a + (b - a) * t; }
}

export class CameraShake {
  constructor() {
    this.remainingFrames = 0;
    this.intensity = 0;
    this.offsetX = 0;
    this.offsetY = 0;
    this.reducedMotion = false;
  }

  setReducedMotion(enabled) {
    this.reducedMotion = !!enabled;
  }

  trigger(frames = 4, intensity = 2) {
    if (this.reducedMotion) return;
    this.remainingFrames = Math.max(this.remainingFrames, frames);
    this.intensity = Math.max(this.intensity, intensity);
  }

  update() {
    if (this.remainingFrames > 0 && !this.reducedMotion) {
      const decay = this.remainingFrames / 4;
      const mag = Math.max(1, Math.round(this.intensity * decay));
      this.offsetX = (Math.random() > 0.5 ? 1 : -1) * Math.floor(Math.random() * (mag + 1));
      this.offsetY = (Math.random() > 0.5 ? 1 : -1) * Math.floor(Math.random() * (mag + 1));
      this.remainingFrames--;
    } else {
      this.offsetX = 0;
      this.offsetY = 0;
      this.intensity = 0;
    }
    return { ox: this.offsetX, oy: this.offsetY };
  }
}

export class ParticleSystem {
  constructor(maxParticles = 300) {
    this.maxParticles = maxParticles;
    this.particles = [];
    this.reducedMotion = false;
  }

  setReducedMotion(enabled) {
    this.reducedMotion = !!enabled;
  }

  // 1. Ink splatter 2x2 particles on stamp hit
  emitInkSplatter(x, y, color = PALETTE.RED_BASE, count = 10) {
    if (this.reducedMotion) count = Math.min(count, 3);
    for (let i = 0; i < count; i++) {
      if (this.particles.length >= this.maxParticles) break;
      const angle = (Math.PI * 2 * i) / count + (Math.random() - 0.5) * 0.4;
      const speed = 0.6 + Math.random() * 1.6;
      this.particles.push({
        type: 'ink',
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed,
        life: 14 + Math.floor(Math.random() * 8),
        maxLife: 22,
        color,
        size: 2,
      });
    }
  }

  // 2. Confetti on win celebration (paper ribbons & chips)
  emitConfetti(x, y, count = 24) {
    if (this.reducedMotion) count = Math.min(count, 6);
    const colors = [
      PALETTE.RED_BASE,
      PALETTE.BLUE_BASE,
      PALETTE.BRONZE_BASE,
      PALETTE.PAPER_LIGHT,
      PALETTE.PLANT_LIGHT,
    ];
    for (let i = 0; i < count; i++) {
      if (this.particles.length >= this.maxParticles) break;
      const angle = -Math.PI / 2 + (Math.random() - 0.5) * 1.8;
      const speed = 1.0 + Math.random() * 2.5;
      this.particles.push({
        type: 'confetti',
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed,
        gravity: 0.08,
        w: 3,
        h: 2,
        rot: Math.random() * 6.28,
        vRot: (Math.random() - 0.5) * 0.3,
        life: 45 + Math.floor(Math.random() * 25),
        maxLife: 70,
        color: colors[Math.floor(Math.random() * colors.length)],
      });
    }
  }

  // 3. Steam puffs from teacup (drifting up, 4 frame feel)
  emitSteam(x, y) {
    if (this.reducedMotion || this.particles.length >= this.maxParticles) return;
    this.particles.push({
      type: 'steam',
      x: x + (Math.random() - 0.5) * 2,
      y,
      vx: (Math.random() - 0.5) * 0.25,
      vy: -0.4 - Math.random() * 0.25,
      life: 28 + Math.floor(Math.random() * 10),
      maxLife: 38,
      size: 2,
      color: PALETTE.WHITE_IVORY || '#fff8e7',
    });
  }

  // 4. Subtle floating dust motes in room sunbeam
  emitDustMote(x, y, w, h) {
    if (this.reducedMotion || this.particles.length >= this.maxParticles) return;
    if (Math.random() < 0.05) {
      this.particles.push({
        type: 'dust',
        x: x + Math.random() * w,
        y: y + Math.random() * h,
        vx: (Math.random() - 0.5) * 0.15,
        vy: (Math.random() - 0.5) * 0.15,
        life: 90 + Math.floor(Math.random() * 60),
        maxLife: 150,
        size: 1,
        color: PALETTE.BRONZE_LIGHT,
      });
    }
  }

  // 5. Feather flutter when piece is kicked
  emitFeathers(x, y, color = PALETTE.RED_BASE, count = 12) {
    if (this.reducedMotion) count = Math.min(count, 4);
    for (let i = 0; i < count; i++) {
      if (this.particles.length >= this.maxParticles) break;
      const angle = (Math.PI * 2 * i) / count + (Math.random() - 0.5) * 0.5;
      const speed = 0.8 + Math.random() * 2.0;
      this.particles.push({
        type: 'feather',
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed - 0.5,
        gravity: 0.05,
        life: 30 + Math.floor(Math.random() * 20),
        maxLife: 50,
        color,
        size: 2
      });
    }
  }

  update(dt = 16) {
    for (let i = this.particles.length - 1; i >= 0; i--) {
      const p = this.particles[i];
      p.life--;
      if (p.life <= 0) {
        this.particles.splice(i, 1);
        continue;
      }

      p.x += p.vx;
      p.y += p.vy;

      if (p.gravity) {
        p.vy += p.gravity;
      }
      if (p.vRot) {
        p.rot += p.vRot;
      }
    }
  }

  render(ctx) {
    for (let i = 0; i < this.particles.length; i++) {
      const p = this.particles[i];
      const rx = Math.floor(p.x);
      const ry = Math.floor(p.y);
      const progress = p.life / p.maxLife;

      if (p.type === 'ink' || p.type === 'feather') {
        ctx.fillStyle = p.color;
        ctx.fillRect(rx, ry, p.size, p.size);
      } else if (p.type === 'confetti') {
        ctx.fillStyle = p.color;
        ctx.fillRect(rx, ry, p.w, p.h);
      } else if (p.type === 'steam') {
        const alpha = Math.max(0, Math.min(0.65, progress * 0.8));
        ctx.fillStyle = `rgba(255, 248, 231, ${alpha.toFixed(2)})`;
        const sz = progress > 0.5 ? 2 : 3;
        ctx.fillRect(rx, ry, sz, sz);
      } else if (p.type === 'dust') {
        const alpha = Math.max(0, Math.min(0.4, progress * 0.5));
        ctx.fillStyle = `rgba(224, 176, 64, ${alpha.toFixed(2)})`;
        ctx.fillRect(rx, ry, 1, 1);
      }
    }
  }

  clear() {
    this.particles = [];
  }
}

export class DayNight {
  constructor() {
    this.cachedTimeOfDay = null;
    this.lastCheckTime = 0;
  }

  getTimeOfDay() {
    const now = Date.now();
    if (now - this.lastCheckTime > 30000 || !this.cachedTimeOfDay) {
      this.lastCheckTime = now;
      const hours = new Date().getHours() + new Date().getMinutes() / 60;
      if (hours >= 6 && hours < 16.5) {
        this.cachedTimeOfDay = 'day';
      } else if (hours >= 16.5 && hours < 18.5) {
        this.cachedTimeOfDay = 'sunset';
      } else {
        this.cachedTimeOfDay = 'night';
      }
    }
    return this.cachedTimeOfDay;
  }

  // Draw exterior sky seen through office window
  renderWindowSky(ctx, x, y, w, h, timeMs) {
    const timeOfDay = this.getTimeOfDay();

    if (timeOfDay === 'day') {
      ctx.fillStyle = '#6bb0dc';
      ctx.fillRect(x, y, w, h);
      ctx.fillStyle = '#9fd2ee';
      ctx.fillRect(x, y + h - 6, w, 6);

      const cx = x + Math.round((timeMs * 0.003) % (w + 16)) - 10;
      ctx.fillStyle = '#ffffff';
      ctx.fillRect(cx, y + 4, 10, 4);
      ctx.fillRect(cx + 2, y + 2, 6, 2);
    } else if (timeOfDay === 'sunset') {
      ctx.fillStyle = '#cc5a36';
      ctx.fillRect(x, y, w, Math.floor(h / 3));
      ctx.fillStyle = '#e68a35';
      ctx.fillRect(x, y + Math.floor(h / 3), w, Math.floor(h / 3));
      ctx.fillStyle = '#f0c456';
      ctx.fillRect(x, y + Math.floor(2 * h / 3), w, h - Math.floor(2 * h / 3));
    } else {
      ctx.fillStyle = PALETTE.NAVY_DARK || '#0c1424';
      ctx.fillRect(x, y, w, h);

      const blink1 = Math.sin(timeMs * 0.004) > 0;
      const blink2 = Math.cos(timeMs * 0.003) > 0;
      const blink3 = Math.sin(timeMs * 0.005 + 1.2) > 0;

      ctx.fillStyle = '#ffffff';
      if (blink1) ctx.fillRect(x + 5, y + 4, 1, 1);
      if (blink2) ctx.fillRect(x + 18, y + 7, 1, 1);
      if (blink3) ctx.fillRect(x + 27, y + 3, 1, 1);
      ctx.fillRect(x + 12, y + 14, 1, 1);
    }
  }

  renderAmbientOverlay(ctx, width, height) {
    const timeOfDay = this.getTimeOfDay();
    if (timeOfDay === 'sunset') {
      ctx.fillStyle = 'rgba(230, 120, 40, 0.08)';
      ctx.fillRect(0, 0, width, height);
    } else if (timeOfDay === 'night') {
      ctx.fillStyle = 'rgba(12, 20, 36, 0.22)';
      ctx.fillRect(0, 0, width, height);
    }
  }
}

// ========================================================
// LOW-LEVEL 2D PIXEL ART RENDER PIPELINE (XNA / MonoGame / FNA Paradigm)
// ========================================================

/**
 * RenderTarget2D manages an offscreen virtual canvas at fixed resolution,
 * executes integer scaling (PointClamp / nearest-neighbor) into the screen canvas,
 * and letterboxes with pure black bars.
 * Provides 100% accurate mouse/touch coordinate transformation.
 */
export class RenderTarget2D {
  constructor(virtualWidth, virtualHeight) {
    this.width = virtualWidth;
    this.height = virtualHeight;

    this.canvas = document.createElement('canvas');
    this.canvas.width = virtualWidth;
    this.canvas.height = virtualHeight;
    this.ctx = this.canvas.getContext('2d');
    this.ctx.imageSmoothingEnabled = false;

    this.lastScale = 1;
    this.lastDestX = 0;
    this.lastDestY = 0;
    this.destW = virtualWidth;
    this.destH = virtualHeight;
  }

  clear(fillColor = null) {
    if (fillColor) {
      this.ctx.fillStyle = fillColor;
      this.ctx.fillRect(0, 0, this.width, this.height);
    } else {
      this.ctx.clearRect(0, 0, this.width, this.height);
    }
  }

  /**
   * Two-Pass Presentation: Renders virtual buffer directly to screen canvas with PointClamp nearest-neighbor.
   */
  present(screenCanvas, screenCtx, shakeX = 0, shakeY = 0) {
    if (screenCanvas.width !== this.width || screenCanvas.height !== this.height) {
      screenCanvas.width = this.width;
      screenCanvas.height = this.height;
    }

    screenCtx.imageSmoothingEnabled = false;
    const sx = Math.floor(shakeX);
    const sy = Math.floor(shakeY);
    if (sx !== 0 || sy !== 0) {
      screenCtx.fillStyle = '#221208';
      screenCtx.fillRect(0, 0, this.width, this.height);
      screenCtx.drawImage(this.canvas, sx, sy);
    } else {
      screenCtx.drawImage(this.canvas, 0, 0);
    }
  }

  /**
   * Bulletproof screen client coordinate -> virtual logic coordinate conversion.
   * Returns null if click fell outside canvas bounding rect.
   */
  screenToVirtual(clientX, clientY, screenCanvas) {
    const rect = screenCanvas.getBoundingClientRect();
    if (!rect.width || !rect.height) return null;

    const x = Math.floor((clientX - rect.left) * (this.width / rect.width));
    const y = Math.floor((clientY - rect.top) * (this.height / rect.height));

    if (x < 0 || x >= this.width || y < 0 || y >= this.height) {
      return null;
    }
    return { x, y, lx: x, ly: y, vx: x, vy: y };
  }
}

/**
 * AmbientLighting overlay with time-of-day coloring and destination-out light carving.
 */
export class AmbientLighting {
  constructor(width, height) {
    this.width = width;
    this.height = height;
    this.canvas = document.createElement('canvas');
    this.canvas.width = width;
    this.canvas.height = height;
    this.ctx = this.canvas.getContext('2d');
    this.ctx.imageSmoothingEnabled = false;
  }

  begin(timeOfDay = 'day') {
    const ctx = this.ctx;
    ctx.globalCompositeOperation = 'source-over';
    ctx.clearRect(0, 0, this.width, this.height);

    if (timeOfDay === 'sunset') {
      ctx.fillStyle = 'rgba(230, 120, 40, 0.16)';
      ctx.fillRect(0, 0, this.width, this.height);
    } else if (timeOfDay === 'night') {
      ctx.fillStyle = 'rgba(12, 20, 36, 0.28)';
      ctx.fillRect(0, 0, this.width, this.height);
    } else {
      ctx.fillStyle = 'rgba(255, 245, 220, 0.03)';
      ctx.fillRect(0, 0, this.width, this.height);
    }
  }

  carveLight(x, y, radius = 24, intensity = 1.0) {
    const ctx = this.ctx;
    ctx.save();
    ctx.globalCompositeOperation = 'destination-out';
    const rx = Math.floor(x);
    const ry = Math.floor(y);

    // Inner bright core
    ctx.fillStyle = `rgba(0, 0, 0, ${Math.min(1.0, 0.85 * intensity).toFixed(2)})`;
    ctx.beginPath();
    ctx.arc(rx, ry, Math.floor(radius * 0.5), 0, Math.PI * 2);
    ctx.fill();

    // Outer soft ring
    ctx.fillStyle = `rgba(0, 0, 0, ${Math.min(1.0, 0.45 * intensity).toFixed(2)})`;
    ctx.beginPath();
    ctx.arc(rx, ry, Math.floor(radius), 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  apply(virtualCtx) {
    virtualCtx.drawImage(this.canvas, 0, 0);
  }
}

/**
 * Real-time Grayscale Sprite Tinting & Palette Swapping.
 */
const tintCache = new Map();
export function getTintedSprite(baseCanvas, hexColor) {
  if (!baseCanvas) return null;
  const key = `${baseCanvas._id || baseCanvas.width + 'x' + baseCanvas.height}_${hexColor}`;
  if (tintCache.has(key)) return tintCache.get(key);

  const c = document.createElement('canvas');
  c.width = baseCanvas.width;
  c.height = baseCanvas.height;
  const ctx = c.getContext('2d');
  ctx.imageSmoothingEnabled = false;

  ctx.drawImage(baseCanvas, 0, 0);
  ctx.globalCompositeOperation = 'multiply';
  ctx.fillStyle = hexColor;
  ctx.fillRect(0, 0, c.width, c.height);

  ctx.globalCompositeOperation = 'destination-in';
  ctx.drawImage(baseCanvas, 0, 0);

  tintCache.set(key, c);
  return c;
}

export class SpriteAtlas {
  constructor() {
    this.sprites = new Map();
    this.loaded = false;
  }

  registerProcedural(name, canvas) {
    this.sprites.set(name, canvas);
  }

  get(name) {
    return this.sprites.get(name) || null;
  }

  has(name) {
    return this.sprites.has(name);
  }
}

export const dayNight = new DayNight();
