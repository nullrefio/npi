import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { resolveTheme, THEME_KEY } from '../lib/theme'
import { ThemeToggle } from './ThemeToggle'

describe('resolveTheme', () => {
  it('prefers the stored choice, then the system setting, and defaults to light', () => {
    expect(resolveTheme('light', true)).toBe('light')
    expect(resolveTheme('dark', false)).toBe('dark')
    expect(resolveTheme(null, true)).toBe('dark')
    expect(resolveTheme(null, false)).toBe('light')
    expect(resolveTheme('garbage', false)).toBe('light')
  })
})

describe('ThemeToggle', () => {
  it('starts from the theme already on the page and flips it', async () => {
    document.documentElement.setAttribute('data-theme', 'light')
    render(<ThemeToggle />)
    const button = screen.getByRole('button', { name: 'Dark mode' })
    expect(button).toHaveAttribute('aria-pressed', 'false')

    await userEvent.click(button)

    expect(button).toHaveAttribute('aria-pressed', 'true')
    expect(document.documentElement).toHaveAttribute('data-theme', 'dark')
    expect(window.localStorage.getItem(THEME_KEY)).toBe('dark')

    await userEvent.click(button)

    expect(document.documentElement).toHaveAttribute('data-theme', 'light')
    expect(window.localStorage.getItem(THEME_KEY)).toBe('light')
  })

  it('still works when storage is blocked', async () => {
    document.documentElement.setAttribute('data-theme', 'dark')
    const blocked = () => {
      throw new Error('blocked')
    }
    window.localStorage.setItem = blocked
    render(<ThemeToggle />)
    await userEvent.click(screen.getByRole('button', { name: 'Dark mode' }))
    expect(document.documentElement).toHaveAttribute('data-theme', 'light')
  })
})
