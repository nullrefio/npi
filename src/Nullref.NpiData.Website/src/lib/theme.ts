export type Theme = 'light' | 'dark'

export function currentTheme(): Theme {
  return typeof document !== 'undefined' && document.documentElement.dataset.theme === 'dark'
    ? 'dark'
    : 'light'
}

export function applyTheme(theme: Theme): void {
  document.documentElement.dataset.theme = theme
  try {
    localStorage.setItem('npi.theme', theme)
  } catch {
    // storage unavailable: the choice just lasts for this page
  }
}
