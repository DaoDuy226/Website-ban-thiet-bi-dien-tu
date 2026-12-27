export const THEME_STORAGE_KEY = 'mach_theme'
export const THEME_CHANGE_EVENT = 'mach:theme-changed'

export function getInitialTheme() {
  try {
    const saved = localStorage.getItem(THEME_STORAGE_KEY)
    if (saved === 'dark' || saved === 'light') return saved
  } catch {
    // Bỏ qua nếu trình duyệt chặn localStorage
  }
  if (typeof window !== 'undefined' && window.matchMedia?.('(prefers-color-scheme: dark)').matches) {
    return 'dark'
  }
  return 'light'
}

export function applyTheme(theme) {
  const normalized = theme === 'dark' ? 'dark' : 'light'
  if (typeof document !== 'undefined') {
    document.documentElement.dataset.theme = normalized
    document.documentElement.setAttribute('data-bs-theme', normalized)
  }
  try {
    localStorage.setItem(THEME_STORAGE_KEY, normalized)
  } catch {
    // Bỏ qua nếu trình duyệt chặn localStorage
  }
  if (typeof window !== 'undefined') {
    window.dispatchEvent(new CustomEvent(THEME_CHANGE_EVENT, { detail: { theme: normalized } }))
  }
  return normalized
}

export function initTheme() {
  const theme = getInitialTheme()
  if (typeof document !== 'undefined') {
    document.documentElement.dataset.theme = theme
    document.documentElement.setAttribute('data-bs-theme', theme)
  }
  return theme
}
