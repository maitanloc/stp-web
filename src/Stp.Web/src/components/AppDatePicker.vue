<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { Calendar, ChevronLeft, ChevronRight, ChevronsLeft, ChevronsRight, X } from '@lucide/vue'

const props = withDefaults(
  defineProps<{
    modelValue: string
    placeholder?: string
    disabled?: boolean
    compact?: boolean
    ariaLabel?: string
  }>(),
  {
    placeholder: 'dd/MM/yyyy',
    disabled: false,
    compact: false,
    ariaLabel: 'Chọn ngày',
  },
)

const emit = defineEmits<{
  (event: 'update:modelValue', value: string): void
  (event: 'change', value: string): void
}>()

type PickerMode = 'day' | 'month' | 'year'

const open = ref(false)
const mode = ref<PickerMode>('day')
const dropUp = ref(false)
const fieldRef = ref<HTMLDivElement | null>(null)
const inputRef = ref<HTMLInputElement | null>(null)
const popoverRef = ref<HTMLDivElement | null>(null)
const position = ref({ top: 0, left: 0, width: 272 })

const today = new Date()
const viewYear = ref(today.getFullYear())
const viewMonth = ref(today.getMonth()) // 0..11

const WEEKDAYS = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN']
const MONTHS = [
  'Tháng 1', 'Tháng 2', 'Tháng 3', 'Tháng 4',
  'Tháng 5', 'Tháng 6', 'Tháng 7', 'Tháng 8',
  'Tháng 9', 'Tháng 10', 'Tháng 11', 'Tháng 12',
]

function parseVnDate(raw: string): { day: number; month: number; year: number } | null {
  const s = raw.trim()
  if (!s) return null

  const dmy = s.match(/^(\d{1,2})[\/.\-](\d{1,2})[\/.\-](\d{4})$/)
  if (dmy) {
    const day = Number(dmy[1])
    const month = Number(dmy[2])
    const year = Number(dmy[3])
    if (isValidDate(day, month, year)) return { day, month, year }
  }

  const iso = s.match(/^(\d{4})-(\d{1,2})-(\d{1,2})$/)
  if (iso) {
    const year = Number(iso[1])
    const month = Number(iso[2])
    const day = Number(iso[3])
    if (isValidDate(day, month, year)) return { day, month, year }
  }

  const digits = s.match(/^(\d{2})(\d{2})(\d{4})$/)
  if (digits) {
    const day = Number(digits[1])
    const month = Number(digits[2])
    const year = Number(digits[3])
    if (isValidDate(day, month, year)) return { day, month, year }
  }

  return null
}

function isValidDate(day: number, month: number, year: number): boolean {
  if (year < 1900 || year > 2100 || month < 1 || month > 12 || day < 1 || day > 31) return false
  const d = new Date(year, month - 1, day)
  return d.getFullYear() === year && d.getMonth() === month - 1 && d.getDate() === day
}

function formatVnDate(day: number, month: number, year: number): string {
  return `${String(day).padStart(2, '0')}/${String(month).padStart(2, '0')}/${year}`
}

const parsedSelected = computed(() => parseVnDate(props.modelValue))

const yearBlockStart = computed(() => Math.floor(viewYear.value / 12) * 12)
const yearGrid = computed(() => Array.from({ length: 12 }, (_, i) => yearBlockStart.value + i))

interface DayCell {
  key: string
  day: number
  month: number
  year: number
  outside: boolean
  isToday: boolean
  isSelected: boolean
}

const dayCells = computed<DayCell[]>(() => {
  const y = viewYear.value
  const m = viewMonth.value
  const firstDay = new Date(y, m, 1)
  // Thứ 2 = 0 .. Chủ nhật = 6
  const startOffset = (firstDay.getDay() + 6) % 7
  const daysInMonth = new Date(y, m + 1, 0).getDate()
  const prevMonthDays = new Date(y, m, 0).getDate()
  const sel = parsedSelected.value
  const cells: DayCell[] = []

  for (let i = startOffset - 1; i >= 0; i--) {
    const d = prevMonthDays - i
    const pm = m === 0 ? 11 : m - 1
    const py = m === 0 ? y - 1 : y
    cells.push({
      key: `p-${py}-${pm}-${d}`,
      day: d,
      month: pm + 1,
      year: py,
      outside: true,
      isToday: false,
      isSelected: false,
    })
  }

  for (let d = 1; d <= daysInMonth; d++) {
    const isToday =
      y === today.getFullYear() && m === today.getMonth() && d === today.getDate()
    const isSelected =
      !!sel && sel.year === y && sel.month === m + 1 && sel.day === d
    cells.push({
      key: `c-${y}-${m}-${d}`,
      day: d,
      month: m + 1,
      year: y,
      outside: false,
      isToday,
      isSelected,
    })
  }

  const remaining = 42 - cells.length
  for (let d = 1; d <= remaining; d++) {
    const nm = m === 11 ? 0 : m + 1
    const ny = m === 11 ? y + 1 : y
    cells.push({
      key: `n-${ny}-${nm}-${d}`,
      day: d,
      month: nm + 1,
      year: ny,
      outside: true,
      isToday: false,
      isSelected: false,
    })
  }

  return cells
})

watch(
  () => props.modelValue,
  (val) => {
    const parsed = parseVnDate(val)
    if (parsed) {
      viewYear.value = parsed.year
      viewMonth.value = parsed.month - 1
    }
  },
  { immediate: true },
)

function placePopover(): void {
  const field = fieldRef.value
  const panel = popoverRef.value
  if (!field) return

  const rect = field.getBoundingClientRect()
  const width = 276
  const left = Math.min(Math.max(12, rect.left), Math.max(12, window.innerWidth - width - 12))
  const naturalH = panel?.offsetHeight ?? 316
  const gap = 6
  const spaceBelow = window.innerHeight - 12 - (rect.bottom + gap)
  const spaceAbove = rect.top - gap - 12

  dropUp.value = spaceBelow < naturalH && spaceAbove > spaceBelow
  position.value = {
    top: dropUp.value ? rect.top - gap : rect.bottom + gap,
    left,
    width,
  }
}

function toggleCalendar(): void {
  if (props.disabled) return
  if (open.value) {
    close()
    return
  }

  const parsed = parseVnDate(props.modelValue)
  if (parsed) {
    viewYear.value = parsed.year
    viewMonth.value = parsed.month - 1
  } else {
    viewYear.value = today.getFullYear()
    viewMonth.value = today.getMonth()
  }

  mode.value = 'day'
  open.value = true
  nextTick(() => placePopover())
}

function close(): void {
  open.value = false
  mode.value = 'day'
}

function selectDay(cell: DayCell): void {
  const formatted = formatVnDate(cell.day, cell.month, cell.year)
  emit('update:modelValue', formatted)
  emit('change', formatted)
  close()
  nextTick(() => inputRef.value?.focus({ preventScroll: true }))
}

function pickToday(): void {
  const formatted = formatVnDate(today.getDate(), today.getMonth() + 1, today.getFullYear())
  emit('update:modelValue', formatted)
  emit('change', formatted)
  close()
}

function clearDate(): void {
  emit('update:modelValue', '')
  emit('change', '')
  close()
}

function stepPrev(): void {
  if (mode.value === 'year') {
    viewYear.value -= 12
    return
  }
  if (mode.value === 'month') {
    viewYear.value -= 1
    return
  }
  if (viewMonth.value === 0) {
    viewMonth.value = 11
    viewYear.value -= 1
  } else {
    viewMonth.value -= 1
  }
}

function stepNext(): void {
  if (mode.value === 'year') {
    viewYear.value += 12
    return
  }
  if (mode.value === 'month') {
    viewYear.value += 1
    return
  }
  if (viewMonth.value === 11) {
    viewMonth.value = 0
    viewYear.value += 1
  } else {
    viewMonth.value += 1
  }
}

function selectMonth(monthIndex: number): void {
  viewMonth.value = monthIndex
  mode.value = 'day'
}

function selectYear(yr: number): void {
  viewYear.value = yr
  mode.value = 'month'
}

function onTextInput(event: Event): void {
  const raw = (event.target as HTMLInputElement).value
  emit('update:modelValue', raw)
}

function onTextCommit(event: Event): void {
  const raw = (event.target as HTMLInputElement).value.trim()
  const parsed = parseVnDate(raw)
  const finalVal = parsed ? formatVnDate(parsed.day, parsed.month, parsed.year) : raw
  emit('update:modelValue', finalVal)
  emit('change', finalVal)
}

function onPointerDown(event: PointerEvent): void {
  if (!open.value) return
  const target = event.target as Node
  if (fieldRef.value?.contains(target) || popoverRef.value?.contains(target)) return
  close()
}

function onScroll(event: Event): void {
  if (!open.value) return
  const target = event.target as Node | null
  if (target && (popoverRef.value?.contains(target) || fieldRef.value?.contains(target))) return
  close()
}

function onKeydown(event: KeyboardEvent): void {
  if (event.key === 'Escape' && open.value) close()
}

onMounted(() => {
  document.addEventListener('pointerdown', onPointerDown)
  window.addEventListener('keydown', onKeydown)
  window.addEventListener('resize', close)
  document.addEventListener('scroll', onScroll, true)
})

onBeforeUnmount(() => {
  document.removeEventListener('pointerdown', onPointerDown)
  window.removeEventListener('keydown', onKeydown)
  window.removeEventListener('resize', close)
  document.removeEventListener('scroll', onScroll, true)
})
</script>

<template>
  <div
    ref="fieldRef"
    class="dp-field"
    :class="{ 'is-compact': compact, 'is-open': open, 'is-disabled': disabled }"
  >
    <input
      ref="inputRef"
      type="text"
      class="dp-input"
      :value="modelValue"
      :placeholder="placeholder"
      :disabled="disabled"
      :aria-label="ariaLabel"
      autocomplete="off"
      @input="onTextInput"
      @change="onTextCommit"
      @keydown.enter.prevent="onTextCommit"
    />
    <button
      type="button"
      class="dp-icon-btn"
      :disabled="disabled"
      title="Mở lịch chọn ngày"
      aria-label="Mở lịch chọn ngày"
      @click="toggleCalendar"
    >
      <Calendar :size="compact ? 13 : 15" />
    </button>

    <Teleport to="body">
      <div
        v-if="open"
        ref="popoverRef"
        class="cs-popover dp-popover"
        :class="{ up: dropUp }"
        :style="{
          top: `${position.top}px`,
          left: `${position.left}px`,
          width: `${position.width}px`,
        }"
        role="dialog"
        aria-label="Chọn ngày"
      >
        <div class="dp-head">
          <div class="dp-nav">
            <button
              v-if="mode === 'day'"
              type="button"
              class="dp-nav-btn"
              title="Năm trước"
              @click="viewYear -= 1"
            >
              <ChevronsLeft :size="14" />
            </button>
            <button type="button" class="dp-nav-btn" title="Trước" @click="stepPrev">
              <ChevronLeft :size="14" />
            </button>
          </div>

          <div class="dp-title-group">
            <button
              v-if="mode === 'day'"
              type="button"
              class="dp-title-btn"
              @click="mode = 'month'"
            >
              {{ MONTHS[viewMonth] }}
            </button>
            <button
              type="button"
              class="dp-title-btn"
              @click="mode = mode === 'year' ? 'day' : 'year'"
            >
              {{ mode === 'year' ? `${yearBlockStart}–${yearBlockStart + 11}` : viewYear }}
            </button>
          </div>

          <div class="dp-nav">
            <button type="button" class="dp-nav-btn" title="Sau" @click="stepNext">
              <ChevronRight :size="14" />
            </button>
            <button
              v-if="mode === 'day'"
              type="button"
              class="dp-nav-btn"
              title="Năm sau"
              @click="viewYear += 1"
            >
              <ChevronsRight :size="14" />
            </button>
          </div>
        </div>

        <div v-if="mode === 'day'" class="dp-body">
          <div class="dp-weekdays">
            <span v-for="w in WEEKDAYS" :key="w" class="dp-weekday">{{ w }}</span>
          </div>
          <div class="dp-days">
            <button
              v-for="cell in dayCells"
              :key="cell.key"
              type="button"
              class="dp-day"
              :class="{
                'is-outside': cell.outside,
                'is-today': cell.isToday,
                'is-selected': cell.isSelected,
              }"
              @click="selectDay(cell)"
            >
              {{ cell.day }}
            </button>
          </div>
        </div>

        <div v-else-if="mode === 'month'" class="dp-body dp-grid-3">
          <button
            v-for="(mName, idx) in MONTHS"
            :key="mName"
            type="button"
            class="dp-cell-btn"
            :class="{ 'is-selected': idx === viewMonth }"
            @click="selectMonth(idx)"
          >
            {{ mName }}
          </button>
        </div>

        <div v-else class="dp-body dp-grid-3">
          <button
            v-for="yr in yearGrid"
            :key="yr"
            type="button"
            class="dp-cell-btn"
            :class="{ 'is-selected': yr === viewYear }"
            @click="selectYear(yr)"
          >
            {{ yr }}
          </button>
        </div>

        <div class="dp-foot">
          <button type="button" class="dp-foot-btn is-brand" @click="pickToday">Hôm nay</button>
          <button v-if="modelValue.trim()" type="button" class="dp-foot-btn" @click="clearDate">
            <X :size="12" />
            Xoá ngày
          </button>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<style scoped>
.dp-field {
  display: inline-flex;
  align-items: center;
  width: 100%;
  border: 1px solid var(--border-strong);
  border-radius: 10px;
  background: var(--surface);
  transition: border-color 0.16s ease, box-shadow 0.16s ease;
}

.dp-field:focus-within,
.dp-field.is-open {
  border-color: var(--brand);
  box-shadow: 0 0 0 3px var(--brand-soft);
}

.dp-field.is-compact {
  border-radius: 7px;
  height: 28px;
}

.dp-field.is-disabled {
  opacity: 0.6;
  pointer-events: none;
}

.dp-input {
  flex: 1 1 auto;
  min-width: 0;
  border: 0;
  background: transparent;
  color: var(--text);
  outline: none;
  padding: 7px 6px 7px 10px;
  font-size: 13px;
  font-variant-numeric: tabular-nums;
}

.dp-field.is-compact .dp-input {
  padding: 2px 4px 2px 8px;
  font-size: 12px;
}

.dp-input::placeholder {
  color: var(--muted-2);
}

.dp-icon-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex: none;
  border: 0;
  background: transparent;
  color: var(--muted);
  cursor: pointer;
  padding: 6px 9px 6px 4px;
  border-radius: 0 9px 9px 0;
  transition: color 0.14s ease, background 0.14s ease;
}

.dp-field.is-compact .dp-icon-btn {
  padding: 4px 7px 4px 4px;
  border-radius: 0 6px 6px 0;
}

.dp-icon-btn:hover {
  color: var(--brand);
  background: var(--surface-2);
}

.dp-popover {
  padding: 10px;
  gap: 8px;
  user-select: none;
}

.dp-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 4px;
}

.dp-nav {
  display: inline-flex;
  align-items: center;
  gap: 2px;
}

.dp-nav-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 26px;
  height: 26px;
  border: 1px solid transparent;
  border-radius: 7px;
  background: transparent;
  color: var(--muted);
  cursor: pointer;
  transition: background 0.14s ease, color 0.14s ease;
}

.dp-nav-btn:hover {
  background: var(--surface-2);
  color: var(--text);
}

.dp-title-group {
  display: inline-flex;
  align-items: center;
  gap: 2px;
}

.dp-title-btn {
  border: 0;
  background: transparent;
  color: var(--text);
  font-size: 12.5px;
  font-weight: 700;
  padding: 4px 6px;
  border-radius: 7px;
  cursor: pointer;
  transition: background 0.14s ease, color 0.14s ease;
}

.dp-title-btn:hover {
  background: var(--brand-soft);
  color: var(--brand-text);
}

.dp-body {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.dp-weekdays,
.dp-days {
  display: grid;
  grid-template-columns: repeat(7, 1fr);
  gap: 2px;
}

.dp-weekday {
  text-align: center;
  font-size: 11px;
  font-weight: 600;
  color: var(--muted);
  padding: 2px 0;
}

.dp-day {
  height: 30px;
  border: 1px solid transparent;
  border-radius: 7px;
  background: transparent;
  color: var(--text);
  font-size: 12px;
  font-variant-numeric: tabular-nums;
  cursor: pointer;
  transition: background 0.12s ease, color 0.12s ease, border-color 0.12s ease;
}

.dp-day:hover {
  background: var(--surface-3);
}

.dp-day.is-outside {
  color: var(--muted-2);
  opacity: 0.55;
}

.dp-day.is-today {
  border-color: var(--brand);
  color: var(--brand-text);
  font-weight: 700;
}

.dp-day.is-selected {
  background: var(--brand);
  border-color: var(--brand);
  color: #ffffff;
  font-weight: 700;
}

.dp-grid-3 {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 6px;
  padding: 4px 0;
}

.dp-cell-btn {
  padding: 7px 4px;
  border: 1px solid var(--border);
  border-radius: 8px;
  background: var(--surface-2);
  color: var(--text);
  font-size: 12px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.12s ease;
}

.dp-cell-btn:hover {
  border-color: var(--brand);
  background: var(--brand-soft);
  color: var(--brand-text);
}

.dp-cell-btn.is-selected {
  border-color: var(--brand);
  background: var(--brand);
  color: #ffffff;
  font-weight: 700;
}

.dp-foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding-top: 6px;
  border-top: 1px solid var(--border);
}

.dp-foot-btn {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  border: 0;
  background: transparent;
  color: var(--muted);
  font-size: 11.5px;
  font-weight: 600;
  padding: 4px 8px;
  border-radius: 6px;
  cursor: pointer;
}

.dp-foot-btn:hover {
  background: var(--surface-2);
  color: var(--text);
}

.dp-foot-btn.is-brand {
  color: var(--brand-text);
}

.dp-foot-btn.is-brand:hover {
  background: var(--brand-soft);
}
</style>
