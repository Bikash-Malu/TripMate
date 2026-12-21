import { render, screen } from '@testing-library/react'
import { Markdown } from './Markdown'

describe('assistant answer formatting', () => {
  it('renders headings, lists and bold text', () => {
    render(<Markdown text={'Intro with **bold** text\n\n## Pack\n- Hat\n- Shoes\n\n1. First\n2. Second'} />)
    expect(screen.getByText('bold').tagName).toBe('STRONG')
    expect(screen.getByText('Pack')).toBeInTheDocument()
    expect(screen.getAllByRole('list')).toHaveLength(2)
    expect(screen.getAllByRole('listitem').map((li) => li.textContent)).toEqual(['Hat', 'Shoes', 'First', 'Second'])
  })

  it('never treats the answer as HTML', () => {
    const { container } = render(<Markdown text={'<img src=x onerror=alert(1)> and <b>tags</b>'} />)
    expect(container.querySelector('img')).toBeNull()
    expect(container.querySelector('b')).toBeNull()
    expect(container).toHaveTextContent('<img src=x onerror=alert(1)> and <b>tags</b>')
  })
})
