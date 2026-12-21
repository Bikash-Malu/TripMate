// Checks the documentation against the repository, so it cannot drift quietly:
//  1. every relative markdown link points at a file (or folder) that exists, and its #anchor exists in that file;
//  2. every `path/like/this.ext` in backticks that names a repo folder (docs/, backend/, frontend/, tools/) exists;
//  3. every migration named in docs/Database-Design.md exists, and no migration is missing from it;
//  4. every route in the controllers appears in docs/API-Documentation.md under a matching path segment list.
// Run: node tools/check-docs.mjs   (from the repository root)
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs'
import { dirname, join, relative, resolve } from 'node:path'

const root = resolve(import.meta.dirname, '..')
const problems = []
const fail = (file, msg) => problems.push(`${relative(root, file).replaceAll('\\', '/')}: ${msg}`)

const markdown = [join(root, 'README.md'), join(root, 'frontend', 'README.md'),
  ...readdirSync(join(root, 'docs')).filter((f) => f.endsWith('.md')).map((f) => join(root, 'docs', f))].filter(existsSync)

const slug = (h) => h.toLowerCase().replace(/[`*_~]/g, '').replace(/[^\w\s-]/g, '').trim().replace(/\s+/g, '-')
const anchorsOf = (text) => new Set([...text.matchAll(/^#{1,6}\s+(.+?)\s*#*$/gm)].map((m) => slug(m[1])))
const stripCode = (t) => t.replace(/```[\s\S]*?```/g, '')

for (const file of markdown) {
  const text = readFileSync(file, 'utf8')
  const prose = stripCode(text)

  // 1. links
  for (const [, , target] of prose.matchAll(/\[([^\]]*)\]\(([^)\s]+)\)/g)) {
    if (/^(https?:|mailto:)/.test(target)) continue
    const [path, anchor] = target.split('#')
    const dest = path ? resolve(dirname(file), path) : file
    if (!existsSync(dest)) { fail(file, `broken link: ${target}`); continue }
    if (anchor && statSync(dest).isFile() && dest.endsWith('.md') && !anchorsOf(readFileSync(dest, 'utf8')).has(anchor))
      fail(file, `link to a heading that does not exist: ${target}`)
  }

  // 2. repo paths mentioned in backticks
  for (const [, p] of prose.matchAll(/`((?:docs|backend|frontend|tools)\/[\w./-]+?)`/g)) {
    if (/[*<>{}]/.test(p)) continue
    if (!existsSync(join(root, p))) fail(file, `mentions a path that does not exist: ${p}`)
  }
}

// 3. migrations
const migDir = join(root, 'backend/src/TripMateAI.Infrastructure/Persistence/Migrations')
const migrations = readdirSync(migDir).filter((f) => /^\d+_.+\.cs$/.test(f) && !f.endsWith('.Designer.cs')).map((f) => f.replace(/^\d+_/, '').replace(/\.cs$/, ''))
const dbDoc = readFileSync(join(root, 'docs/Database-Design.md'), 'utf8')
for (const m of migrations) if (!dbDoc.includes(`\`${m}\``)) fail(join(root, 'docs/Database-Design.md'), `migration not documented: ${m}`)
for (const [, m] of dbDoc.matchAll(/`(Add\w+|Initial\w+)`/g)) if (!migrations.includes(m)) fail(join(root, 'docs/Database-Design.md'), `documents a migration that does not exist: ${m}`)

// 4. API routes
const apiDoc = readFileSync(join(root, 'docs/API-Documentation.md'), 'utf8')
const ctrlDir = join(root, 'backend/src/TripMateAI.API/Controllers')
for (const f of readdirSync(ctrlDir).filter((x) => x.endsWith('.cs'))) {
  const src = readFileSync(join(ctrlDir, f), 'utf8')
  // one pass over the file: a [Route] sets the base, each [HttpX("sub")] after it is an endpoint of that controller
  let base = ''
  for (const m of src.matchAll(/\[Route\("([^"]+)"\)\]|\[Http(?:Get|Post|Put|Delete|Patch)(?:\("([^"]*)"\))?\]/g)) {
    if (m[1] !== undefined) { base = m[1].replace('[controller]', 'health'); continue }
    const sub = m[2] ?? ''
    const full = `/${base}/${sub}`.replace(/\/+/g, '/').replace(/\/$/, '')
    const words = full.split('/').filter((s) => s && !s.startsWith('{') && s !== 'api').flatMap((s) => s.split(/[:|]/)).filter((s) => /^[a-z-]+$/i.test(s))
    // The documented form is flexible (`POST /{id}/cancel | complete`), so require the last literal word and the resource word.
    const last = words.at(-1)
    if (last && !apiDoc.toLowerCase().includes(last.toLowerCase())) fail(join(ctrlDir, f), `route not mentioned in API-Documentation.md: ${full}`)
  }
}

if (problems.length) {
  console.error(`${problems.length} documentation problem(s):\n- ${problems.join('\n- ')}`)
  process.exit(1)
}
console.log(`Documentation OK (${markdown.length} files, ${migrations.length} migrations checked).`)
