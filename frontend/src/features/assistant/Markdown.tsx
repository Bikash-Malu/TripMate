import { Fragment, type ReactNode } from 'react'

/** **bold** and `code` inside a line. Anything else is shown as typed; nothing is ever treated as HTML. */
function inline(text: string): ReactNode[] {
  return text.split(/(\*\*[^*]+\*\*|`[^`]+`)/g).filter(Boolean).map((part, i) => {
    if (part.startsWith('**') && part.endsWith('**') && part.length > 4) return <strong key={i} className="font-semibold">{part.slice(2, -2)}</strong>
    if (part.startsWith('`') && part.endsWith('`') && part.length > 2) return <code key={i} className="rounded bg-foreground/10 px-1 py-0.5 text-[0.85em]">{part.slice(1, -1)}</code>
    return <Fragment key={i}>{part}</Fragment>
  })
}

type Block =
  | { kind: 'p'; text: string }
  | { kind: 'h'; text: string }
  | { kind: 'ul' | 'ol'; items: string[] }

function parse(source: string): Block[] {
  const blocks: Block[] = []
  for (const line of source.replace(/\r\n/g, '\n').split('\n')) {
    const text = line.trim()
    if (!text) { blocks.push({ kind: 'p', text: '' }); continue } // a blank line ends the current paragraph or list
    const heading = /^#{1,4}\s+(.*)$/.exec(text)
    const bullet = /^[-*•]\s+(.*)$/.exec(text)
    const numbered = /^\d+[.)]\s+(.*)$/.exec(text)
    const last = blocks[blocks.length - 1]
    if (heading) blocks.push({ kind: 'h', text: heading[1]! })
    else if (bullet) {
      if (last?.kind === 'ul') last.items.push(bullet[1]!)
      else blocks.push({ kind: 'ul', items: [bullet[1]!] })
    } else if (numbered) {
      if (last?.kind === 'ol') last.items.push(numbered[1]!)
      else blocks.push({ kind: 'ol', items: [numbered[1]!] })
    }
    else if (last?.kind === 'p' && last.text) last.text += ` ${text}`
    else blocks.push({ kind: 'p', text })
  }
  return blocks.filter((b) => b.kind !== 'p' || b.text)
}

/** A small, safe renderer for the AI's answers: headings, bullet and numbered lists, bold and code. */
export function Markdown({ text }: { text: string }) {
  return (
    <div className="grid gap-2.5 text-[0.95rem] leading-relaxed">
      {parse(text).map((b, i) => {
        if (b.kind === 'h') return <p key={i} className="pt-1 font-semibold">{inline(b.text)}</p>
        if (b.kind === 'p') return <p key={i}>{inline(b.text)}</p>
        const List = b.kind === 'ul' ? 'ul' : 'ol'
        return (
          <List key={i} className={`grid gap-1 pl-5 ${b.kind === 'ul' ? 'list-disc' : 'list-decimal'}`}>
            {b.items.map((item, j) => <li key={j}>{inline(item)}</li>)}
          </List>
        )
      })}
    </div>
  )
}
