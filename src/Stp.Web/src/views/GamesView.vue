<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted, watch, nextTick } from 'vue'
import { useRoute } from 'vue-router'
import {
  Volume2,
  VolumeX,
  EyeOff,
  ArrowLeft,
  RotateCcw,
  Sparkles,
  Users,
  Play,
  BookOpen,
  X,
} from '@lucide/vue'

const route = useRoute()

// Sound FX & Renderers
let sfxModule: any = null
let caroRenderer: any = null
let ludoRenderer: any = null
let snakeRenderer: any = null
let game2048Renderer: any = null

const isMuted = ref(true)
const isBossScreen = ref(false)
const isBookOpen = ref(false)
const activeGame = computed(() => (route.params.gameSlug as string) || '')

// Canvas element ref
const gameCanvas = ref<HTMLCanvasElement | null>(null)

// Game definitions
interface GameInfo {
  slug: string
  title: string
  subtitle: string
  icon: string
  tag: string
  color: string
  description: string
  players: string
}

const games: GameInfo[] = [
  {
    slug: 'caro',
    title: 'Caro Phòng Hồ Sơ',
    subtitle: 'Mộc Đỏ & Mộc Xanh',
    icon: '⚖️',
    tag: 'Online + Offline',
    color: '#c0392b',
    description: 'Đấu trí 15x15 trên bìa hồ sơ lưu trữ tư pháp. Đóng dấu mộc đỏ son và mộc xanh chuẩn phong cách văn phòng ấm áp, 60fps mượt mà!',
    players: '1 - 2 người',
  },
  {
    slug: 'co-ca-ngua',
    title: 'Cờ Cá Ngựa Tư Pháp',
    subtitle: 'Luân Chuyển Hồ Sơ 4 Màu',
    icon: '🎲',
    tag: '2 - 4 người / Bot AI',
    color: '#2980b9',
    description: 'Luân chuyển 4 tập hồ sơ tư pháp qua 52 ô công văn vào tủ lưu trữ quốc gia. Đá đối thủ về khay kèm mộc BỔ SUNG, 8 ô an toàn có sao!',
    players: '2 - 4 người',
  },
  {
    slug: 'dan-ga-con',
    title: 'Đàn Gà Con',
    subtitle: 'Rắn Săn Nông Sản',
    icon: '🐥',
    tag: 'Thư giãn nhanh',
    color: '#f39c12',
    description: 'Gà mẹ dẫn đầu đàn con nhấp nhô ăn 4 loại nông sản tươi ngon (ngô, cà rốt, củ cải, bí đỏ). Tùy chọn đi xuyên hàng rào!',
    players: 'Chơi đơn',
  },
  {
    slug: 'gop-nong-san',
    title: 'Gộp Nông Sản',
    subtitle: '2048 Mầm Cây Đất Cày',
    icon: '🌽',
    tag: 'Giải đố 4x4',
    color: '#8e44ad',
    description: 'Trượt ghép các hạt mầm nông nghiệp từ Cải con (4) lên đến Bí Ngô Vàng khổng lồ (2048). Có nút Hoàn tác (Undo) và Sách sưu tập!',
    players: 'Chơi đơn',
  },
]

// ==========================================
// 1. CARO STATE & LOGIC
// ==========================================
const caroMode = ref<'bot' | 'pvp'>('bot')
const caroBotDiff = ref<'easy' | 'medium' | 'hard'>('medium')
const caroTurn = ref<'X' | 'O'>('X')
const caroWinner = ref<string | null>(null)
const caroBoard = ref<Array<Array<{ symbol: 'X' | 'O' | null; turn: number }>>>(
  Array(15).fill(null).map(() => Array(15).fill(null).map(() => ({ symbol: null, turn: 0 })))
)
const caroWinLine = ref<Array<[number, number]>>([])
const caroMoveCount = ref(0)
const caroIsAiThinking = ref(false)
const caroLastMove = ref<{ r: number; c: number; player: string } | null>(null)
const caroMoveHistory = ref<Array<{ r: number; c: number; sym: 'X' | 'O' }>>([])

function initCaroGame() {
  caroBoard.value = Array(15).fill(null).map(() => Array(15).fill(null).map(() => ({ symbol: null, turn: 0 })))
  caroTurn.value = 'X'
  caroWinner.value = null
  caroWinLine.value = []
  caroMoveCount.value = 0
  caroIsAiThinking.value = false
  caroLastMove.value = null
  caroMoveHistory.value = []
  syncCaroRenderer()
}

function syncCaroRenderer() {
  if (!caroRenderer) return
  const boardDto = caroBoard.value.map(row =>
    row.map(cell => (cell.symbol ? cell.symbol : ' '))
  )
  caroRenderer.updateState({
    board: boardDto,
    currentTurn: caroTurn.value,
    winner: caroWinner.value,
    hasWon: caroWinner.value !== null,
    winningLine: caroWinLine.value.map(([r, c]) => ({ r, c })),
    lastMove: caroLastMove.value,
    isAiThinking: caroIsAiThinking.value,
    aiLevel: caroBotDiff.value,
  })
}

function undoCaroMove() {
  if (caroMoveHistory.value.length === 0 || caroWinner.value) return
  const movesToUndo = (caroMode.value === 'bot' && caroMoveHistory.value.length >= 2) ? 2 : 1
  for (let i = 0; i < movesToUndo; i++) {
    const last = caroMoveHistory.value.pop()
    if (last) {
      caroBoard.value[last.r][last.c] = { symbol: null, turn: 0 }
    }
  }
  caroMoveCount.value = Math.max(0, caroMoveCount.value - movesToUndo)
  const prevMove = caroMoveHistory.value[caroMoveHistory.value.length - 1]
  caroLastMove.value = prevMove ? { r: prevMove.r, c: prevMove.c, player: prevMove.sym } : null
  caroTurn.value = (caroMoveCount.value % 2 === 0) ? 'X' : 'O'
  caroWinner.value = null
  caroWinLine.value = []
  syncCaroRenderer()
}

function handleCaroCellClick(row: number, col: number) {
  if (caroWinner.value || caroIsAiThinking.value) return
  if (caroBoard.value[row][col].symbol) return

  makeCaroMove(row, col, caroTurn.value)

  if (!caroWinner.value && caroMode.value === 'bot' && caroTurn.value === 'O') {
    caroIsAiThinking.value = true
    syncCaroRenderer()
    setTimeout(() => {
      aiMakeCaroMove()
      caroIsAiThinking.value = false
      syncCaroRenderer()
    }, 400)
  }
}

function makeCaroMove(r: number, c: number, sym: 'X' | 'O') {
  caroMoveCount.value++
  caroBoard.value[r][c] = { symbol: sym, turn: caroMoveCount.value }
  caroLastMove.value = { r, c, player: sym }
  caroMoveHistory.value.push({ r, c, sym })

  // Check 5 in a row
  const win = checkCaroWin(r, c, sym)
  if (win) {
    caroWinner.value = sym
    caroWinLine.value = win
  } else if (caroMoveCount.value >= 15 * 15) {
    caroWinner.value = 'Draw'
  } else {
    caroTurn.value = caroTurn.value === 'X' ? 'O' : 'X'
  }
  syncCaroRenderer()
}

function checkCaroWin(r: number, c: number, sym: 'X' | 'O'): Array<[number, number]> | null {
  const dirs = [
    [0, 1],
    [1, 0],
    [1, 1],
    [1, -1],
  ]
  for (const [dr, dc] of dirs) {
    const line: Array<[number, number]> = [[r, c]]
    // forward
    let step = 1
    while (true) {
      const nr = r + dr * step
      const nc = c + dc * step
      if (nr < 0 || nr >= 15 || nc < 0 || nc >= 15) break
      if (caroBoard.value[nr][nc].symbol === sym) {
        line.push([nr, nc])
        step++
      } else break
    }
    // backward
    step = 1
    while (true) {
      const nr = r - dr * step
      const nc = c - dc * step
      if (nr < 0 || nr >= 15 || nc < 0 || nc >= 15) break
      if (caroBoard.value[nr][nc].symbol === sym) {
        line.push([nr, nc])
        step++
      } else break
    }
    if (line.length >= 5) return line
  }
  return null
}

function aiMakeCaroMove() {
  if (caroWinner.value) return
  const level = caroBotDiff.value

  const candidates: Array<[number, number]> = []
  for (let r = 0; r < 15; r++) {
    for (let c = 0; c < 15; c++) {
      if (!caroBoard.value[r][c].symbol) {
        let hasNeighbor = false
        for (let dr = -2; dr <= 2; dr++) {
          for (let dc = -2; dc <= 2; dc++) {
            const nr = r + dr
            const nc = c + dc
            if (nr >= 0 && nr < 15 && nc >= 0 && nc < 15 && caroBoard.value[nr][nc].symbol) {
              hasNeighbor = true
              break
            }
          }
          if (hasNeighbor) break
        }
        if (hasNeighbor) candidates.push([r, c])
      }
    }
  }

  if (candidates.length === 0) {
    candidates.push([7, 7])
  }

  // Chế độ DỄ: 50% chọn ngẫu nhiên ô lân cận
  if (level === 'easy' && Math.random() < 0.5) {
    const randomPick = candidates[Math.floor(Math.random() * candidates.length)]
    makeCaroMove(randomPick[0], randomPick[1], 'O')
    return
  }

  let bestScore = -999999
  let bestMove: [number, number] | null = null

  // Đảo ngẫu nhiên để không bị cứng nhắc
  candidates.sort(() => Math.random() - 0.5)

  for (const [r, c] of candidates) {
    const attack = evaluateCaroCell(r, c, 'O')
    const defense = evaluateCaroCell(r, c, 'X')
    let score = attack * 1.25 + defense

    if (level === 'hard') {
      if (attack >= 100000) score += 500000
      else if (defense >= 100000) score += 300000
    }

    if (score > bestScore) {
      bestScore = score
      bestMove = [r, c]
    }
  }

  if (bestMove) {
    makeCaroMove(bestMove[0], bestMove[1], 'O')
  }
}

function evaluateCaroCell(r: number, c: number, sym: 'X' | 'O'): number {
  let total = 0
  const dirs = [[0, 1], [1, 0], [1, 1], [1, -1]]
  for (const [dr, dc] of dirs) {
    let count = 0
    let openEnds = 0
    for (let s = 1; s <= 4; s++) {
      const nr = r + dr * s
      const nc = c + dc * s
      if (nr < 0 || nr >= 15 || nc < 0 || nc >= 15) break
      if (caroBoard.value[nr][nc].symbol === sym) count++
      else if (!caroBoard.value[nr][nc].symbol) { openEnds++; break }
      else break
    }
    for (let s = 1; s <= 4; s++) {
      const nr = r - dr * s
      const nc = c - dc * s
      if (nr < 0 || nr >= 15 || nc < 0 || nc >= 15) break
      if (caroBoard.value[nr][nc].symbol === sym) count++
      else if (!caroBoard.value[nr][nc].symbol) { openEnds++; break }
      else break
    }
    if (count >= 4) total += 100000
    else if (count === 3 && openEnds >= 2) total += 5000
    else if (count === 3) total += 1000
    else if (count === 2 && openEnds >= 2) total += 500
    else if (count === 1) total += 20
  }
  return total
}

// ==========================================
// 2. LUDO STATE & LOGIC
// ==========================================
const isLudoRulesOpen = ref(false)
const ludoMode = ref<'bots' | 'pass'>('bots') // 'bots' = 1 người đấu 3 bot; 'pass' = 4 người chung máy
const ludoBotDiff = ref<'easy' | 'normal'>('normal')
const LUDO_SAFE_CELLS = new Set([0, 8, 13, 21, 26, 34, 39, 47])

const ludoPlayers = ref<any[]>([
  { color: 0, isHuman: true, pieces: [{ id: 0, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 1, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 2, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 3, state: 0, step: -1, trackPos: -1, homeStep: -1 }] },
  { color: 1, isHuman: false, pieces: [{ id: 0, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 1, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 2, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 3, state: 0, step: -1, trackPos: -1, homeStep: -1 }] },
  { color: 2, isHuman: false, pieces: [{ id: 0, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 1, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 2, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 3, state: 0, step: -1, trackPos: -1, homeStep: -1 }] },
  { color: 3, isHuman: false, pieces: [{ id: 0, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 1, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 2, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 3, state: 0, step: -1, trackPos: -1, homeStep: -1 }] },
])
const ludoCurrentTurn = ref(0)
const ludoDiceRoll = ref(0)
const ludoCanRoll = ref(true)
const ludoWinner = ref<number | null>(null)
const ludoPlayerCount = ref(4)
const ludoValidMoves = ref<any[]>([])

function updateLudoPieceCoords() {
  ludoPlayers.value.forEach(player => {
    player.pieces.forEach((piece: any) => {
      if (piece.state === 0) {
        piece.trackPos = -1
        piece.trackPosition = -1
        piece.homeStep = -1
        piece.homeTrackStep = -1
      } else if (piece.state === 1) {
        const tp = (piece.step + player.color * 13) % 52
        piece.trackPos = tp
        piece.trackPosition = tp
        piece.homeStep = -1
        piece.homeTrackStep = -1
      } else if (piece.state === 2) {
        piece.trackPos = -1
        piece.trackPosition = -1
        const hs = Math.max(0, Math.min(5, piece.step - 50))
        piece.homeStep = hs
        piece.homeTrackStep = hs
      } else if (piece.state === 3) {
        piece.trackPos = -1
        piece.trackPosition = -1
        piece.homeStep = 5
        piece.homeTrackStep = 5
      }
    })
  })
}

function initLudoGame() {
  const isPass = ludoMode.value === 'pass'
  ludoPlayers.value = [
    { color: 0, isHuman: true, pieces: [{ id: 0, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 1, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 2, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 3, state: 0, step: -1, trackPos: -1, homeStep: -1 }] },
    { color: 1, isHuman: isPass, pieces: [{ id: 0, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 1, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 2, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 3, state: 0, step: -1, trackPos: -1, homeStep: -1 }] },
    { color: 2, isHuman: isPass, pieces: [{ id: 0, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 1, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 2, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 3, state: 0, step: -1, trackPos: -1, homeStep: -1 }] },
    { color: 3, isHuman: isPass, pieces: [{ id: 0, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 1, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 2, state: 0, step: -1, trackPos: -1, homeStep: -1 }, { id: 3, state: 0, step: -1, trackPos: -1, homeStep: -1 }] },
  ]
  ludoCurrentTurn.value = 0
  ludoDiceRoll.value = 0
  ludoCanRoll.value = true
  ludoWinner.value = null
  ludoValidMoves.value = []
  updateLudoPieceCoords()
  syncLudoRenderer()
}

function syncLudoRenderer(legalMoves: any[] = []) {
  if (!ludoRenderer) return
  updateLudoPieceCoords()
  ludoRenderer.updateState({
    players: ludoPlayers.value,
    currentTurnColor: ludoCurrentTurn.value,
    currentTurn: ludoCurrentTurn.value,
    canRoll: ludoCanRoll.value,
    lastDiceRoll: ludoDiceRoll.value,
    winner: ludoWinner.value,
    isGameOver: ludoWinner.value !== null,
  }, legalMoves)
  if (typeof ludoRenderer.setLegalMoves === 'function') {
    ludoRenderer.setLegalMoves(legalMoves)
  }
}

function handleLudoRollDice() {
  if (!ludoCanRoll.value || ludoWinner.value !== null) return
  ludoCanRoll.value = false

  const roll = Math.floor(Math.random() * 6) + 1
  ludoDiceRoll.value = roll

  if (ludoRenderer) {
    ludoRenderer.triggerDiceRoll(roll)
  }

  setTimeout(() => {
    evaluateLudoTurnMoves(roll)
  }, 650)
}

function evaluateLudoTurnMoves(roll: number) {
  const player = ludoPlayers.value[ludoCurrentTurn.value]
  const validMoves: any[] = []

  // Check pieces
  player.pieces.forEach((p: any) => {
    if (p.state === 0 && roll === 6) {
      validMoves.push({ player: player.color, pieceId: p.id, type: 'Deploy' })
    } else if (p.state === 1 || p.state === 2) {
      if (p.step + roll <= 56) {
        validMoves.push({ player: player.color, pieceId: p.id, type: 'Move', steps: roll })
      }
    }
  })

  if (validMoves.length === 0) {
    // No moves available -> next player (unless rolled 6)
    ludoValidMoves.value = []
    if (roll !== 6) {
      ludoCurrentTurn.value = (ludoCurrentTurn.value + 1) % ludoPlayerCount.value
    }
    ludoCanRoll.value = true
    syncLudoRenderer([])

    checkBotTurn()
  } else if (validMoves.length === 1 || validMoves.every((m: any) => m.type === 'Deploy')) {
    // Auto execute single move or if all available moves are Deploy (e.g. empty board roll 6)
    ludoValidMoves.value = []
    executeLudoMove(validMoves[0])
  } else if (!player.isHuman) {
    ludoValidMoves.value = []
    if (ludoBotDiff.value === 'normal') {
      // Ưu tiên 1: Đá quân đối thủ (không phải ô an toàn)
      const kickMove = validMoves.find(m => {
        if (m.type !== 'Move') return false
        const targetTp = (player.pieces[m.pieceId].step + roll + player.color * 13) % 52
        if (LUDO_SAFE_CELLS.has(targetTp)) return false
        return ludoPlayers.value.some(op => op.color !== player.color && op.pieces.some((pc: any) => pc.state === 1 && pc.trackPos === targetTp))
      })
      if (kickMove) {
        executeLudoMove(kickMove)
        return
      }
      // Ưu tiên 2: Vào tủ lưu trữ (về đích)
      const goalMove = validMoves.find(m => m.type === 'Move' && player.pieces[m.pieceId].step + roll === 56)
      if (goalMove) {
        executeLudoMove(goalMove)
        return
      }
      // Ưu tiên 3: Ra quân khi đổ 6
      const deployMove = validMoves.find(m => m.type === 'Deploy')
      if (deployMove) {
        executeLudoMove(deployMove)
        return
      }
      // Ưu tiên 4: Quân đi xa nhất
      const furthest = validMoves.slice().sort((a, b) => {
        const pa = player.pieces[a.pieceId].step
        const pb = player.pieces[b.pieceId].step
        return pb - pa
      })[0]
      executeLudoMove(furthest)
    } else {
      const chosen = validMoves[Math.floor(Math.random() * validMoves.length)]
      executeLudoMove(chosen)
    }
  } else {
    // Wait for human to click piece
    ludoValidMoves.value = validMoves
    syncLudoRenderer(validMoves)
  }
}

function handleLudoPieceSelected(pieceId: number) {
  const player = ludoPlayers.value[ludoCurrentTurn.value]
  if (!player) return

  // Ưu tiên tìm trong danh sách validMoves
  const move = ludoValidMoves.value.find(m => m.pieceId === pieceId)
  if (move) {
    executeLudoMove(move)
    return
  }

  // Fallback direct check
  const piece = player.pieces.find((p: any) => p.id === pieceId)
  if (!piece) return

  if (piece.state === 0 && ludoDiceRoll.value === 6) {
    executeLudoMove({ player: player.color, pieceId, type: 'Deploy' })
  } else if ((piece.state === 1 || piece.state === 2) && piece.step + ludoDiceRoll.value <= 56) {
    executeLudoMove({ player: player.color, pieceId, type: 'Move', steps: ludoDiceRoll.value })
  }
}

function executeLudoMove(move: any) {
  const player = ludoPlayers.value[move.player]
  const piece = player.pieces.find((p: any) => p.id === move.pieceId)
  if (!piece) return

  ludoValidMoves.value = []

  if (move.type === 'Deploy') {
    piece.state = 1
    piece.step = 0
  } else {
    piece.step += move.steps
    if (piece.step >= 56) {
      piece.state = 3 // Finished in center goal
    } else if (piece.step >= 50) {
      piece.state = 2 // Home track
    }
  }

  updateLudoPieceCoords()

  // Check kick opponent
  checkLudoKicks(player.color, piece)

  // Check winner
  if (player.pieces.every((p: any) => p.state === 3)) {
    ludoWinner.value = player.color
    ludoCanRoll.value = false
  } else {
    if (ludoDiceRoll.value !== 6) {
      ludoCurrentTurn.value = (ludoCurrentTurn.value + 1) % ludoPlayerCount.value
    }
    ludoCanRoll.value = true
  }

  syncLudoRenderer([])
  checkBotTurn()
}

function checkLudoKicks(myColor: number, myPiece: any) {
  if (myPiece.state !== 1) return
  const myTrackPos = myPiece.trackPos

  // Nếu đứng trên ô an toàn có dấu sao: KHÔNG BỊ ĐÁ!
  if (LUDO_SAFE_CELLS.has(myTrackPos)) return

  ludoPlayers.value.forEach((p) => {
    if (p.color === myColor) return
    p.pieces.forEach((other: any) => {
      if (other.state === 1 && other.trackPos === myTrackPos && other.step < 50) {
        // Kicked back to yard!
        other.state = 0
        other.step = -1
        other.trackPos = -1
        other.trackPosition = -1
        other.homeStep = -1
        other.homeTrackStep = -1
        if (ludoRenderer) {
          ludoRenderer.triggerKickFeathers(myTrackPos)
        }
      }
    })
  })
}

function checkBotTurn() {
  if (ludoWinner.value !== null) return
  const current = ludoPlayers.value[ludoCurrentTurn.value]
  if (!current.isHuman) {
    setTimeout(() => {
      handleLudoRollDice()
    }, 700)
  }
}

// ==========================================
// 3. SNAKE (ĐÀN GÀ CON) STATE & LOGIC
// ==========================================
const snakeScore = ref(0)
const snakeHighScore = ref(parseInt(localStorage.getItem('stp_snake_highscore') || '0', 10))
const snakeIsRunning = ref(false)
const snakeIsPaused = ref(false)
const snakeIsGameOver = ref(false)
const snakeGameOverReason = ref<string | null>(null)
const snakeWallWrap = ref(false) // Mặc định có tường
const snakeSpeed = ref(150)

function initSnakeGame() {
  if (snakeRenderer) {
    snakeRenderer.startGame()
  }
}

function toggleSnakePause() {
  if (snakeRenderer) {
    snakeRenderer.engine.togglePause()
    snakeRenderer.notifyState()
  }
}

function toggleSnakeWallWrap() {
  snakeWallWrap.value = !snakeWallWrap.value
  if (snakeRenderer) {
    snakeRenderer.setWrap(snakeWallWrap.value)
  }
}

function setSnakeDirection(dir: 'Up' | 'Down' | 'Left' | 'Right') {
  if (snakeRenderer) {
    snakeRenderer.engine.enqueue(dir)
  }
}

// ==========================================
// 4. GAME 2048 (GỘP NÔNG SẢN) STATE & LOGIC
// ==========================================
const g2048Grid = ref<number[][]>([
  [0, 0, 0, 0],
  [0, 0, 0, 0],
  [0, 0, 0, 0],
  [0, 0, 0, 0],
])
const g2048Score = ref(0)
const g2048HighScore = ref(parseInt(localStorage.getItem('stp_2048_highscore') || '0', 10))
const g2048IsGameOver = ref(false)
const g2048History = ref<Array<{ grid: number[][]; score: number }>>([])

const cropTiers = [
  { val: 2, name: 'Hạt mầm', icon: '🌱' },
  { val: 4, name: 'Cải mầm', icon: '🌿' },
  { val: 8, name: 'Lúa mì', icon: '🌾' },
  { val: 16, name: 'Cà rốt', icon: '🥕' },
  { val: 32, name: 'Cà chua', icon: '🍅' },
  { val: 64, name: 'Bắp ngô', icon: '🌽' },
  { val: 128, name: 'Cà tím', icon: '🍆' },
  { val: 256, name: 'Dưa hấu', icon: '🍉' },
  { val: 512, name: 'Dâu tây', icon: '🍓' },
  { val: 1024, name: 'Bí đỏ', icon: '🎃' },
  { val: 2048, name: 'Bí Ngô Vàng', icon: '✨' },
]

function init2048Game() {
  g2048Grid.value = [
    [0, 0, 0, 0],
    [0, 0, 0, 0],
    [0, 0, 0, 0],
    [0, 0, 0, 0],
  ]
  g2048Score.value = 0
  g2048IsGameOver.value = false
  g2048History.value = []
  spawn2048Tile()
  spawn2048Tile()
  sync2048Renderer()
}

function spawn2048Tile() {
  const empty: Array<[number, number]> = []
  for (let r = 0; r < 4; r++) {
    for (let c = 0; c < 4; c++) {
      if (g2048Grid.value[r][c] === 0) empty.push([r, c])
    }
  }
  if (empty.length === 0) return null
  const [r, c] = empty[Math.floor(Math.random() * empty.length)]
  g2048Grid.value[r][c] = Math.random() < 0.9 ? 2 : 4
  return { r, c, val: g2048Grid.value[r][c] }
}

function move2048(direction: 'up' | 'down' | 'left' | 'right') {
  if (g2048IsGameOver.value) return

  // Save state for undo
  const prevGrid = g2048Grid.value.map(row => [...row])
  const prevScore = g2048Score.value

  let rotated = g2048Grid.value.map(row => [...row])
  if (direction === 'up') rotated = rotateLeft(rotated)
  else if (direction === 'right') rotated = rotate180(rotated)
  else if (direction === 'down') rotated = rotateRight(rotated)

  const mergedTiles: Array<{ r: number; c: number }> = []
  let hasMoved = false

  for (let r = 0; r < 4; r++) {
    const row = rotated[r].filter(v => v !== 0)
    for (let c = 0; c < row.length - 1; c++) {
      if (row[c] === row[c + 1]) {
        row[c] *= 2
        g2048Score.value += row[c]
        row.splice(c + 1, 1)
        mergedTiles.push({ r, c })
      }
    }
    while (row.length < 4) row.push(0)
    for (let c = 0; c < 4; c++) {
      if (rotated[r][c] !== row[c]) hasMoved = true
      rotated[r][c] = row[c]
    }
  }

  // Rotate back
  if (direction === 'up') rotated = rotateRight(rotated)
  else if (direction === 'right') rotated = rotate180(rotated)
  else if (direction === 'down') rotated = rotateLeft(rotated)

  if (hasMoved) {
    g2048History.value.push({ grid: prevGrid, score: prevScore })
    if (g2048History.value.length > 5) g2048History.value.shift()

    g2048Grid.value = rotated
    const spawned = spawn2048Tile()

    if (g2048Score.value > g2048HighScore.value) {
      g2048HighScore.value = g2048Score.value
      localStorage.setItem('stp_2048_highscore', g2048Score.value.toString())
    }

    check2048GameOver()
    sync2048Renderer(mergedTiles, spawned)
  }
}

function rotateLeft(grid: number[][]): number[][] {
  const res = Array(4).fill(0).map(() => Array(4).fill(0))
  for (let r = 0; r < 4; r++) {
    for (let c = 0; c < 4; c++) {
      res[3 - c][r] = grid[r][c]
    }
  }
  return res
}

function rotateRight(grid: number[][]): number[][] {
  const res = Array(4).fill(0).map(() => Array(4).fill(0))
  for (let r = 0; r < 4; r++) {
    for (let c = 0; c < 4; c++) {
      res[c][3 - r] = grid[r][c]
    }
  }
  return res
}

function rotate180(grid: number[][]): number[][] {
  return rotateRight(rotateRight(grid))
}

function undo2048() {
  if (g2048History.value.length === 0) return
  const prev = g2048History.value.pop()!
  g2048Grid.value = prev.grid
  g2048Score.value = prev.score
  g2048IsGameOver.value = false
  sync2048Renderer()
}

function check2048GameOver() {
  for (let r = 0; r < 4; r++) {
    for (let c = 0; c < 4; c++) {
      if (g2048Grid.value[r][c] === 0) return
      if (c < 3 && g2048Grid.value[r][c] === g2048Grid.value[r][c + 1]) return
      if (r < 3 && g2048Grid.value[r][c] === g2048Grid.value[r + 1][c]) return
    }
  }
  g2048IsGameOver.value = true
}

function sync2048Renderer(merged: any[] = [], spawned: any = null) {
  if (!game2048Renderer) return
  const tierBoard = g2048Grid.value.map(row =>
    row.map(val => (val > 0 ? Math.min(11, Math.round(Math.log2(val))) : 0))
  )
  game2048Renderer.updateState({
    grid: g2048Grid.value,
    board: g2048Grid.value,
    tierBoard,
    score: g2048Score.value,
    highScore: g2048HighScore.value,
    isGameOver: g2048IsGameOver.value,
    lastMerged: merged,
    lastSpawned: spawned,
  })
}

// ==========================================
// RENDERER LIFECYCLE & ROUTING
// ==========================================
// RENDERER LIFECYCLE & CACHE-BUSTED MODULE LOADING
// ==========================================
const loadModule = (url: string): Promise<any> => {
  const sep = url.includes('?') ? '&' : '?'
  const cacheBusted = `${url}${sep}t=${Date.now()}`
  return (new Function('u', 'return import(u)'))(cacheBusted)
}

let isMounting = false

async function mountActiveRenderer() {
  if (isMounting) return
  isMounting = true

  try {
    destroyRenderers()

    // Chờ canvas xuất hiện trong DOM (tối đa 15 lần x 40ms)
    for (let i = 0; i < 15; i++) {
      await nextTick()
      if (gameCanvas.value) break
      await new Promise(r => setTimeout(r, 40))
    }

    if (!gameCanvas.value) {
      console.warn('Game canvas ref not found after retries!')
      return
    }

    // Nạp âm thanh SFX
    try {
      const sfxMod = await loadModule('/js/games/shared/sfx.js')
      sfxModule = sfxMod.SFX || sfxMod.sfx || sfxMod.default
      if (sfxModule && typeof sfxModule.setMuted === 'function') {
        sfxModule.setMuted(isMuted.value)
      }
    } catch (err) {
      console.warn('Load shared game sfx error:', err)
    }

    const slug = activeGame.value

    if (slug === 'caro') {
      const mod = await loadModule('/js/games/caro.renderer.js')
      caroRenderer = mod.initCaro(gameCanvas.value, {
        onCellClicked: (r: number, c: number) => handleCaroCellClick(r, c),
      })
      initCaroGame()
      syncCaroRenderer()
    } else if (slug === 'co-ca-ngua') {
      const mod = await loadModule('/js/games/cocangua.renderer.js')
      ludoRenderer = mod.initLudo(gameCanvas.value, {
        onRollDiceClicked: () => handleLudoRollDice(),
        onSelectMove: (p: number) => handleLudoPieceSelected(p),
      })
      initLudoGame()
      syncLudoRenderer()
    } else if (slug === 'dan-ga-con') {
      const mod = await loadModule('/js/games/snake.renderer.js')
      snakeRenderer = mod.initSnake(gameCanvas.value, {
        wrap: snakeWallWrap.value,
        onStateChange: (state: any) => {
          snakeScore.value = state.score
          snakeHighScore.value = state.highScore
          snakeIsRunning.value = state.isRunning
          snakeIsPaused.value = state.isPaused
          snakeIsGameOver.value = state.isGameOver
          snakeGameOverReason.value = state.reason
          snakeSpeed.value = state.stepMs
        }
      })
      initSnakeGame()
    } else if (slug === 'gop-nong-san') {
      const mod = await loadModule('/js/games/game2048.renderer.js')
      game2048Renderer = mod.initGame2048(gameCanvas.value, {
        onMove: (dir: 'up' | 'down' | 'left' | 'right') => move2048(dir),
      })
      init2048Game()
    }
  } catch (err) {
    console.error('Failed to initialize game renderer:', err)
  } finally {
    isMounting = false
  }
}

function destroyRenderers() {
  if (caroRenderer) {
    try { caroRenderer.destroy() } catch (e) { /* ignore */ }
    caroRenderer = null
  }
  if (ludoRenderer) {
    try { ludoRenderer.destroy() } catch (e) { /* ignore */ }
    ludoRenderer = null
  }
  if (snakeRenderer) {
    try { snakeRenderer.destroy() } catch (e) { /* ignore */ }
    snakeRenderer = null
  }
  if (game2048Renderer) {
    try { game2048Renderer.destroy() } catch (e) { /* ignore */ }
    game2048Renderer = null
  }
}

watch(activeGame, () => {
  if (activeGame.value) {
    mountActiveRenderer()
  } else {
    destroyRenderers()
  }
})

// ==========================================
// GLOBAL SHORTCUTS & OFFICE SAFETY (BOSS KEY)
// ==========================================
function toggleSound() {
  isMuted.value = !isMuted.value
  if (sfxModule) {
    sfxModule.setMuted(isMuted.value)
  }
}

function handleKeyDown(e: KeyboardEvent) {
  // Boss key: Esc
  if (e.key === 'Escape') {
    e.preventDefault()
    isBossScreen.value = !isBossScreen.value
    return
  }

  if (isBossScreen.value) return

  // Ludo controls
  if (activeGame.value === 'co-ca-ngua') {
    if (e.key === ' ' || e.key === 'Spacebar') {
      e.preventDefault()
      if (ludoCanRoll.value && ludoWinner.value === null) {
        handleLudoRollDice()
      }
    } else if (['1', '2', '3', '4'].includes(e.key)) {
      e.preventDefault()
      const pieceIdx = parseInt(e.key, 10) - 1
      handleLudoPieceSelected(pieceIdx)
    }
  }

  // Snake controls
  if (activeGame.value === 'dan-ga-con') {
    if (['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', ' ', 'Spacebar', 'w', 'W', 's', 'S', 'a', 'A', 'd', 'D', 'p', 'P'].includes(e.key)) {
      e.preventDefault()
      if (e.key === 'ArrowUp' || e.key === 'w' || e.key === 'W') {
        setSnakeDirection('Up')
      } else if (e.key === 'ArrowDown' || e.key === 's' || e.key === 'S') {
        setSnakeDirection('Down')
      } else if (e.key === 'ArrowLeft' || e.key === 'a' || e.key === 'A') {
        setSnakeDirection('Left')
      } else if (e.key === 'ArrowRight' || e.key === 'd' || e.key === 'D') {
        setSnakeDirection('Right')
      } else if (e.key === ' ' || e.key === 'Spacebar') {
        if (!snakeIsRunning.value || snakeIsGameOver.value) {
          initSnakeGame()
        } else {
          toggleSnakePause()
        }
      } else if (e.key === 'p' || e.key === 'P') {
        toggleSnakePause()
      }
    }
  }

  // 2048 controls
  if (activeGame.value === 'gop-nong-san') {
    if (e.key === 'ArrowUp' || e.key === 'w' || e.key === 'W') {
      e.preventDefault(); move2048('up')
    } else if (e.key === 'ArrowDown' || e.key === 's' || e.key === 'S') {
      e.preventDefault(); move2048('down')
    } else if (e.key === 'ArrowLeft' || e.key === 'a' || e.key === 'A') {
      e.preventDefault(); move2048('left')
    } else if (e.key === 'ArrowRight' || e.key === 'd' || e.key === 'D') {
      e.preventDefault(); move2048('right')
    } else if (e.key === 'z' && (e.ctrlKey || e.metaKey)) {
      e.preventDefault(); undo2048()
    }
  }
}

function handleWindowBlur() {
  // Auto pause active game when focus is lost
  if (activeGame.value === 'dan-ga-con' && snakeIsRunning.value) {
    if (snakeRenderer) {
      snakeRenderer.engine.pause()
      snakeRenderer.notifyState()
    }
  }
}

onMounted(() => {
  window.addEventListener('keydown', handleKeyDown)
  window.addEventListener('blur', handleWindowBlur)
  if (activeGame.value) {
    mountActiveRenderer()
  }
})

onUnmounted(() => {
  window.removeEventListener('keydown', handleKeyDown)
  window.removeEventListener('blur', handleWindowBlur)
  destroyRenderers()
})
</script>

<template>
  <div class="games-container min-h-[calc(100vh-80px)] p-4 md:p-6 bg-[#2c1d11] text-[#fff8eb] font-sans selection:bg-[#d3a364] selection:text-[#2c1d11]">
    <!-- Top Bar / Office Safety Tools -->
    <header class="flex flex-wrap items-center justify-between gap-3 pb-4 mb-6 border-b border-[#613b19]">
      <div class="flex items-center gap-3">
        <router-link
          v-if="activeGame"
          to="/giai-tri"
          class="pixel-btn pixel-btn-wood px-3 py-1.5 text-xs flex items-center gap-1.5 font-pixel"
        >
          <ArrowLeft class="w-4 h-4" /> Về Nông Trại
        </router-link>
        <div>
          <h1 class="font-pixel text-xl md:text-2xl font-bold text-[#fbc531] flex items-center gap-2">
            <span>🌾</span> Nông Trại Thư Giãn
            <span class="text-xs px-2 py-0.5 bg-[#4e2b14] border border-[#d3a364] text-[#78c850] rounded font-mono font-normal">
              Stardew Edition
            </span>
          </h1>
          <p class="text-xs text-[#ceb38b] hidden sm:block">
            Giải trí ấm áp giữa giờ làm việc · Đồ họa pixel ấm · Tiết kiệm tài nguyên
          </p>
        </div>
      </div>

      <div class="flex items-center gap-2 font-pixel">
        <!-- Sound Mute Toggle -->
        <button
          @click="toggleSound"
          class="pixel-btn pixel-btn-wood px-3 py-1.5 text-xs flex items-center gap-1.5"
          :title="isMuted ? 'Bật âm thanh chiptune' : 'Tắt âm thanh (Mute)'"
        >
          <component :is="isMuted ? VolumeX : Volume2" class="w-4 h-4 text-[#fbc531]" />
          <span>{{ isMuted ? 'Âm thanh: Tắt' : 'Âm thanh: Bật' }}</span>
        </button>

        <!-- Boss Key (Esc) -->
        <button
          @click="isBossScreen = true"
          class="pixel-btn pixel-btn-red px-3 py-1.5 text-xs flex items-center gap-1.5 font-bold"
          title="Bấm phím Esc bất cứ lúc nào để lập tức bật bảng dữ liệu công việc ngụy trang!"
        >
          <EyeOff class="w-4 h-4" />
          <span>Ẩn nhanh (Esc)</span>
        </button>
      </div>
    </header>

    <!-- ============================================== -->
    <!-- MAIN HUB: 4 GAME CARDS SELECTION               -->
    <!-- ============================================== -->
    <div v-if="!activeGame" class="max-w-5xl mx-auto space-y-6">
      <div class="pixel-box-wood p-5 rounded-lg">
        <div class="flex flex-wrap items-center justify-between gap-4">
          <div class="space-y-1">
            <h2 class="font-pixel text-lg font-bold text-[#ffeb99] flex items-center gap-2">
              <Sparkles class="w-5 h-5 text-[#fbc531]" /> Chào mừng bạn đến Góc Thư Giãn STP
            </h2>
            <p class="text-xs text-[#f5ecd5] max-w-2xl leading-relaxed">
              Chọn 1 trong 4 mini-game pixel art ấm áp phong cách nông trại để nạp lại năng lượng sau những giờ nhập liệu và đối soát căng thẳng.
            </p>
          </div>
          <div class="flex items-center gap-3 bg-[#3a200f] px-3.5 py-2 rounded border border-[#613b19] text-xs font-pixel">
            <div class="w-2.5 h-2.5 rounded-full bg-[#78c850] animate-pulse"></div>
            <span>Máy chủ trực tuyến</span>
            <span class="text-[#ceb38b]">· Phím tắt: [Esc] ngụy trang</span>
          </div>
        </div>
      </div>

      <!-- 4 Game Cards Grid -->
      <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
        <div
          v-for="game in games"
          :key="game.slug"
          class="pixel-box-parchment p-5 rounded flex flex-col justify-between hover:translate-y-[-2px] transition duration-150 group"
        >
          <div>
            <div class="flex items-start justify-between gap-3 mb-3">
              <div class="flex items-center gap-3">
                <span class="text-3xl p-2 bg-[#fdfaf2] rounded border-2 border-[#b38449] shadow-sm">
                  {{ game.icon }}
                </span>
                <div>
                  <h3 class="font-pixel text-lg font-bold text-[#2e170a] group-hover:text-[#ab7338] transition">
                    {{ game.title }}
                  </h3>
                  <p class="text-xs font-semibold text-[#8b5a2b]">{{ game.subtitle }}</p>
                </div>
              </div>
              <span class="font-pixel text-[11px] px-2 py-0.5 rounded bg-[#e8d5b5] text-[#4a2810] font-bold border border-[#b38449]">
                {{ game.tag }}
              </span>
            </div>

            <p class="text-xs text-[#4a2810] leading-relaxed mb-4">
              {{ game.description }}
            </p>
          </div>

          <div class="pt-3 border-t border-[#ceb38b] flex items-center justify-between">
            <span class="text-xs text-[#6e461f] font-pixel flex items-center gap-1.5">
              <Users class="w-3.5 h-3.5" /> {{ game.players }}
            </span>
            <router-link
              :to="`/giai-tri/${game.slug}`"
              class="pixel-btn pixel-btn-green px-4 py-2 text-xs font-pixel flex items-center gap-1.5"
            >
              <Play class="w-3.5 h-3.5" /> Chơi Ngay
            </router-link>
          </div>
        </div>
      </div>
    </div>

    <!-- ============================================== -->
    <!-- PLAY ARENA VIEW                                -->
    <!-- ============================================== -->
    <div v-else class="max-w-4xl mx-auto flex flex-col items-center">
      <!-- Game Sub-header & Quick Settings -->
      <div class="w-full mb-4 flex flex-wrap items-center justify-between gap-3 pixel-box-soil p-3 rounded">
        <div class="flex items-center gap-3">
          <span class="text-2xl">{{ games.find(g => g.slug === activeGame)?.icon }}</span>
          <div>
            <h2 class="font-pixel text-base font-bold text-[#ffeb99]">
              {{ games.find(g => g.slug === activeGame)?.title }}
            </h2>
            <p class="text-[11px] text-[#ceb38b]">
              {{ games.find(g => g.slug === activeGame)?.subtitle }}
            </p>
          </div>
        </div>

        <!-- Mode Specific Action Buttons -->
        <div class="flex items-center gap-2 font-pixel text-xs">
          <!-- Caro Controls -->
          <template v-if="activeGame === 'caro'">
            <div class="flex items-center gap-1 bg-[#3a200f] p-1 rounded border border-[#613b19]">
              <button
                @click="caroMode = 'bot'; initCaroGame()"
                :class="caroMode === 'bot' ? 'pixel-btn-amber text-black' : 'text-[#ceb38b]'"
                class="px-2 py-0.5 rounded font-pixel text-xs"
              >
                Đấu Máy
              </button>
              <button
                @click="caroMode = 'pvp'; initCaroGame()"
                :class="caroMode === 'pvp' ? 'pixel-btn-amber text-black' : 'text-[#ceb38b]'"
                class="px-2 py-0.5 rounded font-pixel text-xs"
              >
                2 Người
              </button>
            </div>

            <!-- AI Difficulty Level -->
            <div v-if="caroMode === 'bot'" class="flex items-center gap-1 bg-[#3a200f] p-1 rounded border border-[#613b19]">
              <button
                @click="caroBotDiff = 'easy'"
                :class="caroBotDiff === 'easy' ? 'pixel-btn-green' : 'text-[#ceb38b]'"
                class="px-1.5 py-0.5 rounded text-[11px] font-pixel"
              >
                Dễ
              </button>
              <button
                @click="caroBotDiff = 'medium'"
                :class="caroBotDiff === 'medium' ? 'pixel-btn-amber text-black' : 'text-[#ceb38b]'"
                class="px-1.5 py-0.5 rounded text-[11px] font-pixel"
              >
                Vừa
              </button>
              <button
                @click="caroBotDiff = 'hard'"
                :class="caroBotDiff === 'hard' ? 'pixel-btn-red' : 'text-[#ceb38b]'"
                class="px-1.5 py-0.5 rounded text-[11px] font-pixel"
              >
                Khó
              </button>
            </div>

            <button
              @click="undoCaroMove"
              :disabled="caroMoveHistory.length === 0 || caroWinner !== null"
              class="pixel-btn pixel-btn-wood px-2 py-1 text-xs disabled:opacity-50"
            >
              <RotateCcw class="w-3.5 h-3.5 mr-1 inline" /> Đi lại
            </button>
            <button @click="initCaroGame" class="pixel-btn pixel-btn-green px-2.5 py-1 text-xs">
              Ván mới
            </button>
          </template>

          <!-- Ludo Controls -->
          <template v-if="activeGame === 'co-ca-ngua'">
            <div class="flex items-center gap-1 bg-[#2e170a] px-2 py-0.5 rounded border border-[#613b19]">
              <span class="text-[11px] text-[#ceb38b] mr-1">Chế độ:</span>
              <button
                @click="ludoMode = 'bots'; initLudoGame()"
                :class="ludoMode === 'bots' ? 'pixel-btn-amber text-black' : 'text-[#ceb38b]'"
                class="px-1.5 py-0.5 rounded text-[11px] font-pixel"
              >
                Đấu Bot
              </button>
              <button
                @click="ludoMode = 'pass'; initLudoGame()"
                :class="ludoMode === 'pass' ? 'pixel-btn-amber text-black' : 'text-[#ceb38b]'"
                class="px-1.5 py-0.5 rounded text-[11px] font-pixel"
              >
                Chung máy
              </button>
            </div>

            <div v-if="ludoMode === 'bots'" class="flex items-center gap-1 bg-[#2e170a] px-2 py-0.5 rounded border border-[#613b19]">
              <span class="text-[11px] text-[#ceb38b] mr-1">Bot AI:</span>
              <button
                @click="ludoBotDiff = 'easy'"
                :class="ludoBotDiff === 'easy' ? 'pixel-btn-amber text-black' : 'text-[#ceb38b]'"
                class="px-1.5 py-0.5 rounded text-[11px] font-pixel"
              >
                Dễ
              </button>
              <button
                @click="ludoBotDiff = 'normal'"
                :class="ludoBotDiff === 'normal' ? 'pixel-btn-amber text-black' : 'text-[#ceb38b]'"
                class="px-1.5 py-0.5 rounded text-[11px] font-pixel"
              >
                Thường
              </button>
            </div>

            <button
              @click="handleLudoRollDice"
              :disabled="!ludoCanRoll || ludoWinner !== null"
              class="pixel-btn pixel-btn-green px-3 py-1 font-bold text-xs"
            >
              🎲 Lắc Xúc Xắc (Space)
            </button>
            <button
              @click="isLudoRulesOpen = true"
              class="pixel-btn pixel-btn-wood px-2 py-1 text-xs"
            >
              📖 Luật chơi
            </button>
            <button @click="initLudoGame" class="pixel-btn pixel-btn-wood px-2 py-1 text-xs">
              <RotateCcw class="w-3.5 h-3.5 mr-1 inline" /> Ván mới
            </button>
          </template>

          <!-- Snake Controls -->
          <template v-if="activeGame === 'dan-ga-con'">
            <div class="flex items-center gap-2 mr-2">
              <span class="text-[#fbc531]">Điểm: {{ snakeScore }}</span>
              <span class="text-[#ceb38b]">| Kỷ lục: {{ snakeHighScore }}</span>
            </div>
            <button
              @click="toggleSnakeWallWrap"
              class="pixel-btn pixel-btn-wood px-2 py-1 text-[11px]"
            >
              {{ snakeWallWrap ? 'Xuyên rào: BẬT' : 'Xuyên rào: TẮT' }}
            </button>
            <button
              @click="toggleSnakePause"
              class="pixel-btn pixel-btn-amber px-2.5 py-1 text-[11px]"
            >
              {{ snakeIsPaused ? '▶ Tiếp tục (P)' : '⏸ Tạm dừng (P)' }}
            </button>
            <button @click="initSnakeGame" class="pixel-btn pixel-btn-green px-2.5 py-1">
              {{ snakeIsGameOver ? 'Chơi lại' : 'Ván mới' }}
            </button>
          </template>

          <!-- 2048 Controls -->
          <template v-if="activeGame === 'gop-nong-san'">
            <div class="flex items-center gap-2 mr-2">
              <span class="text-[#fbc531]">Điểm: {{ g2048Score }}</span>
              <span class="text-[#ceb38b]">| Kỷ lục: {{ g2048HighScore }}</span>
            </div>
            <button
              @click="undo2048"
              :disabled="g2048History.length === 0"
              class="pixel-btn pixel-btn-wood px-2.5 py-1 disabled:opacity-50"
            >
              <RotateCcw class="w-3.5 h-3.5 mr-1 inline" /> Đi lại (Z)
            </button>
            <button @click="isBookOpen = true" class="pixel-btn pixel-btn-amber px-2 py-1 text-[11px]">
              <BookOpen class="w-3.5 h-3.5 mr-1 inline" /> Sưu tập
            </button>
            <button @click="init2048Game" class="pixel-btn pixel-btn-green px-2.5 py-1">
              Ván mới
            </button>
          </template>
        </div>
      </div>

      <!-- Canvas Box Wrapper (Adaptive aspect-ratio & integer scaling) -->
      <div
        :class="activeGame === 'co-ca-ngua' ? 'ludo-box' : activeGame === 'caro' ? 'caro-box' : activeGame === 'dan-ga-con' ? 'snake-box' : 'g2048-box'"
        class="game-arena-box"
      >
        <canvas
          ref="gameCanvas"
          class="pixel-canvas"
          :style="{
            aspectRatio: activeGame === 'caro' || activeGame === 'co-ca-ngua' ? '16/9' : activeGame === 'dan-ga-con' ? '4/3' : '1/1'
          }"
        ></canvas>
      </div>

      <!-- ON-SCREEN CONTROLS & STATUS -->
      <!-- Caro Status & Interactive Info -->
      <div v-if="activeGame === 'caro'" class="mt-3 w-full max-w-[768px] bg-[#3a200f] p-2.5 rounded border border-[#613b19] flex items-center justify-between text-xs font-pixel">
        <div v-if="caroWinner" class="w-full text-center text-sm font-bold text-[#fbc531]">
          {{ caroWinner === 'Draw' ? '🤝 Kết quả: Hai bên hòa cờ!' : (caroWinner === 'X' ? '⚖️ BẠN (MỘC ĐỎ SON) CHIẾN THẮNG - ĐÃ DUYỆT!' : (caroMode === 'bot' ? '📋 MÁY (MỘC XANH) CHIẾN THẮNG!' : '📋 NGƯỜI CHƠI 2 (MỘC XANH) CHIẾN THẮNG!')) }}
        </div>
        <template v-else>
          <div class="flex items-center gap-2">
            <span class="text-[#ceb38b]">Lượt:</span>
            <span :class="caroTurn === 'X' ? 'text-[#ff6b6b] font-bold' : 'text-[#5dade2] font-bold'">
              {{ caroTurn === 'X' ? '🔴 Mộc Đỏ Son [X] (Bạn)' : (caroMode === 'bot' ? '🟦 Mộc Xanh [O] (Máy CRT)' : '🟦 Mộc Xanh [O] (Người 2)') }}
            </span>
          </div>
          <div v-if="caroIsAiThinking" class="text-[#fbc531] animate-pulse flex items-center gap-1.5">
            <span class="inline-block w-2 h-2 rounded-full bg-[#fbc531] animate-ping"></span>
            Máy tính CRT đang suy nghĩ...
          </div>
          <div v-else class="text-[11px] text-[#ceb38b]">
            Nước đi #{{ caroMoveCount }} · Chế độ: {{ caroMode === 'bot' ? `Đấu máy (${caroBotDiff === 'easy' ? 'Dễ' : caroBotDiff === 'medium' ? 'Vừa' : 'Khó'})` : '2 người chung máy' }}
          </div>
        </template>
      </div>

      <!-- Ludo Interactive Controls -->
      <div v-if="activeGame === 'co-ca-ngua'" class="mt-3 w-full max-w-[860px] bg-[#3a200f] p-3 rounded border border-[#613b19] flex flex-col items-center gap-2 text-xs font-pixel">
        <div v-if="ludoWinner !== null" class="text-sm font-bold text-[#fbc531]">
          🏆 Người chơi {{ ['Đỏ', 'Lam', 'Vàng', 'Lục'][ludoWinner] }} đã đưa toàn bộ 4 tập hồ sơ vào Tủ lưu trữ!
        </div>
        <div v-else class="flex flex-wrap items-center justify-between w-full gap-2">
          <div class="flex items-center gap-2">
            <span class="text-[#ceb38b]">Lượt của:</span>
            <span class="font-bold text-sm" :style="{ color: ['#e74c3c', '#3498db', '#f1c40f', '#2ecc71'][ludoCurrentTurn] }">
              {{ ['Cán bộ Đỏ (Bạn)', 'Cán bộ Lam (Bot)', 'Cán bộ Vàng (Bot)', 'Cán bộ Lục (Bot)'][ludoCurrentTurn] }}
            </span>
          </div>
          <div class="flex items-center gap-2">
            <span class="text-[#ceb38b]">Điểm xúc xắc:</span>
            <span class="px-2 py-0.5 bg-[#4e2b14] border border-[#d3a364] text-[#fbc531] font-bold text-sm rounded">
              {{ ludoDiceRoll > 0 ? ludoDiceRoll : '-' }}
            </span>
          </div>
        </div>

        <button
          v-if="ludoCanRoll && ludoWinner === null && ludoPlayers[ludoCurrentTurn]?.isHuman"
          @click="handleLudoRollDice"
          class="pixel-btn pixel-btn-green w-full py-2 text-sm font-bold shadow-lg animate-bounce mt-1"
        >
          🎲 BẤM ĐỂ LẮC XÚC XẮC NGAY (Space)
        </button>

        <!-- Nút chọn quân cờ trực quan khi đổ xúc xắc có nước đi -->
        <div
          v-if="!ludoCanRoll && ludoValidMoves.length > 0 && ludoPlayers[ludoCurrentTurn]?.isHuman && ludoWinner === null"
          class="w-full flex flex-col items-center gap-2 p-2.5 bg-[#2d180b] rounded border-2 border-[#fbc531] mt-2 shadow-lg animate-fade-in"
        >
          <div class="text-[#fbc531] font-bold text-xs flex items-center gap-1.5 animate-pulse">
            <span>👉</span> Chọn 1 tập hồ sơ để đi (Bấm nút bên dưới, bấm trực tiếp lên bàn cờ, hoặc bấm phím 1-4):
          </div>
          <div class="flex flex-wrap items-center justify-center gap-2">
            <button
              v-for="m in ludoValidMoves"
              :key="m.pieceId"
              @click="handleLudoPieceSelected(m.pieceId)"
              class="pixel-btn pixel-btn-amber px-3 py-1.5 text-xs font-bold shadow-md flex items-center gap-1.5 transform hover:scale-105 transition-transform"
            >
              <span>📂</span>
              <span>Hồ sơ #{{ m.pieceId + 1 }}</span>
              <span class="text-[10px] bg-[#4a2810] text-[#78c850] px-1.5 py-0.5 rounded font-mono font-bold">
                {{ m.type === 'Deploy' ? 'Xuất khay' : `Tiến ${m.steps} ô` }}
              </span>
            </button>
          </div>
        </div>
      </div>

      <!-- Snake Virtual D-Pad -->
      <div v-if="activeGame === 'dan-ga-con'" class="mt-3 flex flex-col items-center gap-1.5 font-pixel select-none">
        <button @click="setSnakeDirection('Up')" class="pixel-btn pixel-btn-wood w-14 h-10 flex items-center justify-center text-lg active:scale-95 shadow font-bold">▲</button>
        <div class="flex items-center gap-3">
          <button @click="setSnakeDirection('Left')" class="pixel-btn pixel-btn-wood w-14 h-10 flex items-center justify-center text-lg active:scale-95 shadow font-bold">◀</button>
          <button
            @click="toggleSnakePause"
            class="pixel-btn pixel-btn-amber px-3 py-1.5 text-xs font-bold"
          >
            {{ snakeIsPaused ? '▶ Tiếp tục' : '⏸ Tạm dừng' }}
          </button>
          <button @click="setSnakeDirection('Right')" class="pixel-btn pixel-btn-wood w-14 h-10 flex items-center justify-center text-lg active:scale-95 shadow font-bold">▶</button>
        </div>
        <button @click="setSnakeDirection('Down')" class="pixel-btn pixel-btn-wood w-14 h-10 flex items-center justify-center text-lg active:scale-95 shadow font-bold">▼</button>
      </div>

      <!-- 2048 Virtual D-Pad -->
      <div v-if="activeGame === 'gop-nong-san'" class="mt-3 flex flex-col items-center gap-1.5 font-pixel select-none">
        <button @click="move2048('up')" class="pixel-btn pixel-btn-wood w-14 h-10 flex items-center justify-center text-lg active:scale-95 shadow font-bold">▲</button>
        <div class="flex items-center gap-3">
          <button @click="move2048('left')" class="pixel-btn pixel-btn-wood w-14 h-10 flex items-center justify-center text-lg active:scale-95 shadow font-bold">◀</button>
          <button
            @click="undo2048"
            :disabled="g2048History.length === 0"
            class="pixel-btn pixel-btn-amber px-3 py-1.5 text-xs font-bold disabled:opacity-50"
          >
            ↩ Đi lại
          </button>
          <button @click="move2048('right')" class="pixel-btn pixel-btn-wood w-14 h-10 flex items-center justify-center text-lg active:scale-95 shadow font-bold">▶</button>
        </div>
        <button @click="move2048('down')" class="pixel-btn pixel-btn-wood w-14 h-10 flex items-center justify-center text-lg active:scale-95 shadow font-bold">▼</button>
      </div>

      <!-- Quick Guidance Footer -->
      <div class="mt-4 text-center text-xs text-[#ceb38b] font-pixel space-y-1">
        <p v-if="activeGame === 'caro'">
          ⚖️ Bạn dùng Mộc Đỏ Son (X) đi trước. Bấm vào ô trên bìa hồ sơ để đóng dấu. Tạo hàng 5 con dấu liên tiếp để nhận phê duyệt "ĐÃ DUYỆT"!
        </p>
        <p v-if="activeGame === 'co-ca-ngua'">
          🎲 Tung xúc xắc được 6 điểm để ra quân khỏi khay hoặc nhận thêm 1 lượt tung! Bấm vào tập hồ sơ hoặc ô sáng nhấp nháy để luân chuyển hồ sơ vào Tủ lưu trữ trung tâm. 8 ô có dấu sao là ô an toàn không thể bị đá!
        </p>
        <p v-if="activeGame === 'dan-ga-con'">
          🐥 Dùng phím [Mũi tên] hoặc [W A S D] để điều khiển mẹ gà. Bấm [Phím Cách] để bắt đầu/chơi lại, [P] tạm dừng.
        </p>
        <p v-if="activeGame === 'gop-nong-san'">
          🌽 Dùng các phím [Mũi tên] để dồn các nông sản giống nhau lại để nâng cấp lên bậc cao hơn!
        </p>
        <p class="text-[11px] text-[#8b5a2b]">
          Tip bảo vệ văn phòng: Nhấn phím <span class="text-[#fbc531] font-bold">[Esc]</span> hoặc nút Ẩn nhanh bất cứ lúc nào!
        </p>
      </div>
    </div>

    <!-- ============================================== -->
    <!-- COLLECTION BOOK MODAL (2048 CROP TIERS)        -->
    <!-- ============================================== -->
    <div
      v-if="isBookOpen"
      class="fixed inset-0 z-50 bg-black/70 flex items-center justify-center p-4 backdrop-blur-sm"
      @click.self="isBookOpen = false"
    >
      <div class="pixel-box-parchment max-w-lg w-full p-5 rounded-lg text-[#2e170a] font-pixel shadow-2xl relative">
        <button
          @click="isBookOpen = false"
          class="absolute top-3 right-3 text-[#613b19] hover:text-[#ab7338]"
        >
          <X class="w-5 h-5" />
        </button>

        <h3 class="text-base font-bold text-[#8b5a2b] flex items-center gap-2 mb-3">
          <BookOpen class="w-5 h-5 text-[#d3a364]" /> Sách Sưu Tập Nông Sản Nông Trại
        </h3>
        <p class="text-xs text-[#4a2810] mb-4">
          Ghép 2 loại nông sản cùng cấp để tiến hóa lên bậc nông sản cao hơn!
        </p>

        <div class="grid grid-cols-2 sm:grid-cols-3 gap-2.5 text-xs">
          <div
            v-for="tier in cropTiers"
            :key="tier.val"
            class="p-2.5 rounded bg-[#f5ecd5] border border-[#d3a364] flex items-center gap-2"
          >
            <span class="text-2xl">{{ tier.icon }}</span>
            <div>
              <div class="font-bold text-[#2e170a]">{{ tier.name }}</div>
              <div class="text-[11px] text-[#8b5a2b]">Giá trị: {{ tier.val }}</div>
            </div>
          </div>
        </div>

        <div class="mt-4 pt-3 border-t border-[#d3a364] text-center">
          <button @click="isBookOpen = false" class="pixel-btn pixel-btn-wood px-4 py-1.5 text-xs">
            Đóng Sách
          </button>
        </div>
      </div>
    </div>

    <!-- ============================================== -->
    <!-- LUDO RULES MODAL (HƯỚNG DẪN LUÂN CHUYỂN HỒ SƠ)  -->
    <!-- ============================================== -->
    <div
      v-if="isLudoRulesOpen"
      class="fixed inset-0 z-50 bg-black/70 flex items-center justify-center p-4 backdrop-blur-sm"
      @click.self="isLudoRulesOpen = false"
    >
      <div class="pixel-box-parchment max-w-lg w-full p-5 rounded-lg text-[#2e170a] font-pixel shadow-2xl relative max-h-[90vh] overflow-y-auto">
        <button
          @click="isLudoRulesOpen = false"
          class="absolute top-3 right-3 text-[#613b19] hover:text-[#ab7338]"
        >
          <X class="w-5 h-5" />
        </button>

        <h3 class="text-base font-bold text-[#8b5a2b] flex items-center gap-2 mb-2">
          🎲 Hướng Dẫn Luân Chuyển Hồ Sơ Tư Pháp
        </h3>
        <p class="text-xs text-[#5c3a21] mb-3">
          Mô phỏng quy trình tiếp nhận, thẩm tra và lưu trữ hồ sơ công dân vào Tủ Lưu Trữ Quốc Gia.
        </p>

        <div class="space-y-2 text-xs text-[#3a200f]">
          <div class="p-2.5 rounded bg-[#f5ecd5] border border-[#d3a364]">
            <div class="font-bold text-[#c0392b] flex items-center gap-1.5 mb-1">
              <span>🎲</span> 1. Ra Quân (Xuất Hồ Sơ Khỏi Khay)
            </div>
            <p>Tung được <strong>điểm 6</strong> để đưa 1 tập hồ sơ từ Khay chờ ra Ô xuất phát. Mỗi lần đổ 6 bạn được thưởng thêm 1 lượt tung xúc xắc!</p>
          </div>

          <div class="p-2.5 rounded bg-[#f5ecd5] border border-[#d3a364]">
            <div class="font-bold text-[#2980b9] flex items-center gap-1.5 mb-1">
              <span>🔄</span> 2. Luân Chuyển 52 Ô Công Văn
            </div>
            <p>Hồ sơ di chuyển theo chiều kim đồng hồ quanh 52 ô công văn. Nhấn <strong>phím Space</strong> để lắc xúc xắc, bấm trực tiếp vào quân hoặc nhấn <strong>phím 1, 2, 3, 4</strong> để đi quân.</p>
          </div>

          <div class="p-2.5 rounded bg-[#f5ecd5] border border-[#d3a364]">
            <div class="font-bold text-[#d4a017] flex items-center gap-1.5 mb-1">
              <span>★</span> 3. Tám Ô An Toàn (Có Ngôi Sao Vàng)
            </div>
            <p>Gồm 4 ô xuất phát và 4 ô sao giữa luồng (0, 8, 13, 21, 26, 34, 39, 47). Quân cờ đứng tại ô an toàn được bảo hộ, <strong>không thể bị đá</strong>!</p>
          </div>

          <div class="p-2.5 rounded bg-[#f5ecd5] border border-[#d3a364]">
            <div class="font-bold text-[#c0392b] flex items-center gap-1.5 mb-1">
              <span>⚡</span> 4. Đá Quân — Đóng Dấu "BỔ SUNG"
            </div>
            <p>Khi dừng lại đúng ô có quân đối thủ (trừ ô an toàn), quân đối phương bị đá văng về khay chờ và nhận mộc đỏ <strong>"BỔ SUNG"</strong>!</p>
          </div>

          <div class="p-2.5 rounded bg-[#f5ecd5] border border-[#d3a364]">
            <div class="font-bold text-[#27ae60] flex items-center gap-1.5 mb-1">
              <span>🏆</span> 5. Về Đích — Đóng Dấu "ĐÃ DUYỆT"
            </div>
            <p>Sau khi hoàn thành vòng 52 ô, tiến vào Đường về nhà 6 bậc. Đưa đủ 4 tập hồ sơ vào Tủ lưu trữ trung tâm để nhận mộc xanh <strong>"ĐÃ DUYỆT"</strong> và giành chiến thắng vinh quang!</p>
          </div>
        </div>

        <div class="mt-4 pt-3 border-t border-[#d3a364] flex justify-between items-center text-xs">
          <span class="text-[11px] text-[#8b5a2b]">Phím tắt: [Space] Lắc · [1-4] Chọn quân · [Esc] Boss Key</span>
          <button @click="isLudoRulesOpen = false" class="pixel-btn pixel-btn-wood px-4 py-1.5 text-xs">
            Đã Rõ
          </button>
        </div>
      </div>
    </div>

    <!-- ============================================== -->
    <!-- BOSS SCREEN (FAUX EXCEL SPREADSHEET)           -->
    <!-- ============================================== -->
    <div
      v-if="isBossScreen"
      class="fixed inset-0 z-[9999] bg-[#f0f4f9] text-[#1e293b] font-sans flex flex-col select-none"
      @click="isBossScreen = false"
    >
      <!-- Faux Excel Ribbon Bar -->
      <div class="bg-[#107c41] text-white px-3 py-1.5 flex items-center justify-between text-xs">
        <div class="flex items-center gap-4">
          <span class="font-bold flex items-center gap-1.5">
            📊 STP Archive - Báo cáo Tổng hợp Hồ sơ Tư pháp 2026.xlsx [Chỉ đọc]
          </span>
          <span class="hidden md:inline bg-[#0b5a2f] px-2 py-0.5 rounded text-[11px]">Đang đồng bộ</span>
        </div>
        <div class="text-[11px] text-[#d1e7dd] flex items-center gap-2">
          <span>Bấm bất kỳ đâu hoặc phím [Esc] để quay lại</span>
        </div>
      </div>

      <!-- Faux Formula Bar -->
      <div class="bg-white border-b border-[#cbd5e1] px-3 py-1 flex items-center gap-2 text-xs">
        <span class="font-mono text-gray-400 font-bold">D12</span>
        <span class="text-gray-300">|</span>
        <span class="font-mono text-[#0f172a]">=VLOOKUP(B12, 'Dữ liệu gốc'!$A$2:$G$1450, 4, FALSE)</span>
      </div>

      <!-- Faux Spreadsheet Grid -->
      <div class="flex-1 overflow-auto bg-white">
        <table class="w-full text-xs text-left border-collapse border border-[#cbd5e1]">
          <thead class="bg-[#f8fafc] text-gray-500 font-mono text-[11px] border-b border-[#cbd5e1]">
            <tr>
              <th class="w-10 px-2 py-1 text-center border-r border-[#cbd5e1] bg-[#e2e8f0]"></th>
              <th class="px-3 py-1 border-r border-[#cbd5e1]">A (Hộp số)</th>
              <th class="px-3 py-1 border-r border-[#cbd5e1]">B (Hồ sơ số)</th>
              <th class="px-3 py-1 border-r border-[#cbd5e1]">C (Năm)</th>
              <th class="px-3 py-1 border-r border-[#cbd5e1]">D (Trích yếu nội dung)</th>
              <th class="px-3 py-1 border-r border-[#cbd5e1]">E (Số tờ)</th>
              <th class="px-3 py-1">F (Ghi chú lưu trữ)</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-[#e2e8f0] font-mono text-xs">
            <tr v-for="i in 25" :key="i" :class="i === 12 ? 'bg-[#e0f2fe]' : 'hover:bg-gray-50'">
              <td class="px-2 py-1 text-center border-r border-[#cbd5e1] bg-[#f8fafc] text-gray-400 font-bold">
                {{ i }}
              </td>
              <td class="px-3 py-1 border-r border-[#cbd5e1]">HỘP-{{ 100 + i }}</td>
              <td class="px-3 py-1 border-r border-[#cbd5e1]">{{ 8200 + i }}</td>
              <td class="px-3 py-1 border-r border-[#cbd5e1]">1994</td>
              <td class="px-3 py-1 border-r border-[#cbd5e1] font-sans">
                Về việc đăng ký kết hôn của Bà NGUYỄN THỊ {{ String.fromCharCode(65 + (i % 20)) }} và Ông TRẦN VĂN {{ String.fromCharCode(70 + (i % 15)) }} (giấy khai sinh, CMND, hộ khẩu, tờ khai)
              </td>
              <td class="px-3 py-1 border-r border-[#cbd5e1] text-right">01-{{ 20 + (i % 15) }}</td>
              <td class="px-3 py-1 text-gray-500 font-sans">Đã đối soát hoàn tất</td>
            </tr>
          </tbody>
        </table>
      </div>

      <!-- Faux Status Bar -->
      <div class="bg-[#f1f5f9] border-t border-[#cbd5e1] px-3 py-1 flex items-center justify-between text-[11px] text-gray-500 font-mono">
        <div class="flex items-center gap-3">
          <span>Sheet: ML_TongHop</span>
          <span>Dòng: 25 / 1.450</span>
        </div>
        <div>
          <span>SUM: 205.410 | AVERAGE: 8.216</span>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
/* Scoped adjustments for smooth gameplay container */
.games-container {
  font-feature-settings: 'cv02', 'cv03', 'cv04', 'cv11';
}
</style>

