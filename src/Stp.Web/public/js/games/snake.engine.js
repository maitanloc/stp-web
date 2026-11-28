// snake.engine.js - Pure JavaScript Snake Engine matching SnakeEngine.cs 1:1
// Runs client-side for zero latency, 60fps interpolation support.

export const Direction = Object.freeze({
  Up: 'Up',
  Down: 'Down',
  Left: 'Left',
  Right: 'Right'
});

export const GameStatus = Object.freeze({
  Ready: 'Ready',
  Running: 'Running',
  Paused: 'Paused',
  GameOver: 'GameOver',
  Won: 'Won'
});

export class SnakeEngine {
  static DefaultWidth = 20;
  static DefaultHeight = 20;
  static InitialStepMs = 150;
  static MinStepMs = 70;
  static StepReductionMs = 10;
  static PointsPerFood = 10;

  constructor(width = SnakeEngine.DefaultWidth, height = SnakeEngine.DefaultHeight, wrap = false, rng = Math.random) {
    this.width = width > 3 ? width : SnakeEngine.DefaultWidth;
    this.height = height > 3 ? height : SnakeEngine.DefaultHeight;
    this.wrap = !!wrap;
    this.rng = typeof rng === 'function' ? rng : Math.random;

    this.body = [];
    this.inputQueue = [];
    this.currentDirection = Direction.Right;
    this.food = { x: 0, y: 0, type: 0 };
    this.score = 0;
    this.foodEaten = 0;
    this.stepMs = SnakeEngine.InitialStepMs;
    this.status = GameStatus.Ready;
    this.gameOverReason = null;

    this.reset();
  }

  reset() {
    this.body = [];
    this.inputQueue = [];

    const midX = Math.floor(this.width / 2);
    const midY = Math.floor(this.height / 2);

    // Initial length 3 horizontal facing Right: head, body, tail
    this.body.push({ x: midX, y: midY });
    this.body.push({ x: midX - 1, y: midY });
    this.body.push({ x: midX - 2, y: midY });

    this.currentDirection = Direction.Right;
    this.score = 0;
    this.foodEaten = 0;
    this.stepMs = SnakeEngine.InitialStepMs;
    this.status = GameStatus.Ready;
    this.gameOverReason = null;

    this.spawnFood();
  }

  start() {
    if (this.status === GameStatus.GameOver || this.status === GameStatus.Won) {
      this.reset();
    }
    this.status = GameStatus.Running;
  }

  pause() {
    if (this.status === GameStatus.Running) {
      this.status = GameStatus.Paused;
    }
  }

  resume() {
    if (this.status === GameStatus.Paused) {
      this.status = GameStatus.Running;
    }
  }

  togglePause() {
    if (this.status === GameStatus.Running) {
      this.pause();
    } else if (this.status === GameStatus.Paused) {
      this.resume();
    }
  }

  enqueue(dir) {
    if (this.status === GameStatus.GameOver || this.status === GameStatus.Won) {
      return false;
    }
    if (this.inputQueue.length >= 2) {
      return false;
    }

    const lastDirection = this.inputQueue.length > 0 
      ? this.inputQueue[this.inputQueue.length - 1] 
      : this.currentDirection;

    if (dir === lastDirection) {
      return false;
    }
    if (this._isOpposite(dir, lastDirection)) {
      return false;
    }

    this.inputQueue.push(dir);
    return true;
  }

  tick() {
    if (this.status !== GameStatus.Running) {
      return {
        ate: false,
        gameOver: this.status === GameStatus.GameOver,
        reason: this.gameOverReason,
        score: this.score
      };
    }

    if (this.inputQueue.length > 0) {
      this.currentDirection = this.inputQueue.shift();
    }

    const head = this.body[0];
    let nextX = head.x;
    let nextY = head.y;

    switch (this.currentDirection) {
      case Direction.Up: nextY--; break;
      case Direction.Down: nextY++; break;
      case Direction.Left: nextX--; break;
      case Direction.Right: nextX++; break;
    }

    // 1. Boundary / Wall check
    if (nextX < 0 || nextX >= this.width || nextY < 0 || nextY >= this.height) {
      if (this.wrap) {
        nextX = ((nextX % this.width) + this.width) % this.width;
        nextY = ((nextY % this.height) + this.height) % this.height;
      } else {
        this.status = GameStatus.GameOver;
        this.gameOverReason = 'Tường';
        return { ate: false, gameOver: true, reason: 'Tường', score: this.score };
      }
    }

    const nextPoint = { x: nextX, y: nextY };
    const ate = (nextPoint.x === this.food.x && nextPoint.y === this.food.y);

    // 2. Self-collision check:
    // Tail is treated as EMPTY during this step UNLESS eating food
    const collisionLimit = ate ? this.body.length : this.body.length - 1;
    for (let i = 0; i < collisionLimit; i++) {
      if (this.body[i].x === nextPoint.x && this.body[i].y === nextPoint.y) {
        this.status = GameStatus.GameOver;
        this.gameOverReason = 'Thân';
        return { ate: false, gameOver: true, reason: 'Thân', score: this.score };
      }
    }

    // 3. Move snake
    this.body.unshift(nextPoint);

    if (ate) {
      this.score += SnakeEngine.PointsPerFood;
      this.foodEaten++;
      this.stepMs = Math.max(SnakeEngine.MinStepMs, SnakeEngine.InitialStepMs - 10 * Math.floor(this.foodEaten / 5));

      const spawned = this.spawnFood();
      if (!spawned) {
        this.status = GameStatus.Won;
        this.gameOverReason = 'Đầy sân';
        return { ate: true, gameOver: false, reason: 'Đầy sân', score: this.score };
      }

      return { ate: true, gameOver: false, reason: null, score: this.score };
    } else {
      this.body.pop();
      return { ate: false, gameOver: false, reason: null, score: this.score };
    }
  }

  spawnFood() {
    const occupied = new Set();
    for (let i = 0; i < this.body.length; i++) {
      occupied.add(`${this.body[i].x},${this.body[i].y}`);
    }

    const freeCells = [];
    for (let x = 0; x < this.width; x++) {
      for (let y = 0; y < this.height; y++) {
        const key = `${x},${y}`;
        if (!occupied.has(key)) {
          freeCells.push({ x, y });
        }
      }
    }

    if (freeCells.length === 0) {
      return false;
    }

    const idx = Math.floor(this.rng() * freeCells.length);
    const chosen = freeCells[idx];
    const cropType = Math.floor(this.rng() * 4);
    this.food = { x: chosen.x, y: chosen.y, type: cropType };
    return true;
  }

  getState() {
    return {
      width: this.width,
      height: this.height,
      head: this.body[0] ? { ...this.body[0] } : { x: 0, y: 0 },
      body: this.body.map(p => ({ ...p })),
      food: { ...this.food },
      score: this.score,
      foodEaten: this.foodEaten,
      stepMs: this.stepMs,
      status: this.status,
      direction: this.currentDirection,
      wrap: this.wrap,
      reason: this.gameOverReason,
      isRunning: this.status === GameStatus.Running,
      isPaused: this.status === GameStatus.Paused,
      isGameOver: this.status === GameStatus.GameOver,
      isWon: this.status === GameStatus.Won
    };
  }

  _isOpposite(a, b) {
    return (
      (a === Direction.Up && b === Direction.Down) ||
      (a === Direction.Down && b === Direction.Up) ||
      (a === Direction.Left && b === Direction.Right) ||
      (a === Direction.Right && b === Direction.Left)
    );
  }
}
