import { useEffect, useState } from 'react'
import { Moon, Sun } from 'lucide-react'
import {
  applyTheme,
  getInitialTheme,
  THEME_CHANGE_EVENT,
  THEME_STORAGE_KEY,
} from '../utils/theme'

function ThemeToggleButton({ compact = false }) {
  const [theme, setTheme] = useState(getInitialTheme)

  useEffect(() => {
    function handleSync(event) {
      const next = event?.detail?.theme || getInitialTheme()
      setTheme(next)
    }
    function handleStorage(event) {
      if (event.key === THEME_STORAGE_KEY || event.key === null) {
        setTheme(getInitialTheme())
      }
    }
    window.addEventListener(THEME_CHANGE_EVENT, handleSync)
    window.addEventListener('storage', handleStorage)
    return () => {
      window.removeEventListener(THEME_CHANGE_EVENT, handleSync)
      window.removeEventListener('storage', handleStorage)
    }
  }, [])

  const isDark = theme === 'dark'

  function handleToggle() {
    const next = applyTheme(isDark ? 'light' : 'dark')
    setTheme(next)
  }

  return (
    <button
      aria-label={isDark ? 'Chuyển sang giao diện sáng' : 'Chuyển sang giao diện tối'}
      aria-pressed={isDark}
      className={`theme-toggle-btn ${compact ? 'is-compact' : 'header-action'}`}
      onClick={handleToggle}
      title={isDark ? 'Giao diện sáng' : 'Giao diện tối'}
      type="button"
    >
      {isDark ? <Sun size={compact ? 17 : 19} /> : <Moon size={compact ? 17 : 19} />}
      <span className={compact ? 'theme-toggle-text' : 'action-label'}>
        {isDark ? 'Sáng' : 'Tối'}
      </span>
    </button>
  )
}

export default ThemeToggleButton
