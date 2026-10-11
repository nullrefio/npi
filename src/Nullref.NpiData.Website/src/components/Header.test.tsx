import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { Header } from './Header'

function setup() {
  render(
    <MemoryRouter>
      <Header />
    </MemoryRouter>,
  )
}

describe('Header', () => {
  it('has the four nav links and a menu button that is closed at first', () => {
    setup()
    const nav = screen.getByRole('navigation', { name: 'Main' })
    for (const name of ['Provider search', 'Shortage map', 'API docs', 'About the data'])
      expect(nav).toContainElement(screen.getByRole('link', { name }))
    const button = screen.getByRole('button', { name: 'Open menu' })
    expect(button).toHaveAttribute('aria-expanded', 'false')
    expect(button).toHaveAttribute('aria-controls', 'main-nav')
  })

  it('opens and closes the menu with the button and with Escape', async () => {
    setup()
    await userEvent.click(screen.getByRole('button', { name: 'Open menu' }))
    const close = screen.getByRole('button', { name: 'Close menu' })
    expect(close).toHaveAttribute('aria-expanded', 'true')
    expect(document.querySelector('.site-header')).toHaveClass('menu-open')
    await userEvent.keyboard('{Escape}')
    expect(screen.getByRole('button', { name: 'Open menu' })).toHaveAttribute('aria-expanded', 'false')
    expect(document.querySelector('.site-header')).not.toHaveClass('menu-open')
  })

  it('closes the menu after following a link', async () => {
    setup()
    await userEvent.click(screen.getByRole('button', { name: 'Open menu' }))
    await userEvent.click(screen.getByRole('link', { name: 'About the data' }))
    expect(screen.getByRole('button', { name: 'Open menu' })).toBeInTheDocument()
  })
})
