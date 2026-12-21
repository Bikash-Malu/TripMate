import { Bar, BarChart, CartesianGrid, Cell, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'

export interface BarDatum {
  label: string
  value: number
  /** Optional per-bar color (used for status charts); defaults to the series color. */
  color?: string
}

interface Props {
  title: string
  description?: string
  data: BarDatum[]
  /** 'column' = vertical bars over a category axis; 'row' = horizontal bars with labels on the left. */
  orientation?: 'column' | 'row'
  formatValue?: (v: number) => string
  emptyMessage: string
}

const AXIS = { fill: 'var(--color-muted-foreground)', fontSize: 12 }

/**
 * Single-series bar chart with recessive grid, 4px rounded data ends, a hover tooltip and a screen-reader
 * table so the numbers never depend on seeing the chart.
 */
export function BarChartCard({ title, description, data, orientation = 'column', formatValue = String, emptyMessage }: Props) {
  const hasData = data.some((d) => d.value > 0)
  const row = orientation === 'row'

  return (
    <Card>
      <CardHeader>
        <CardTitle>{title}</CardTitle>
        {description && <p className="text-sm text-muted-foreground">{description}</p>}
      </CardHeader>
      <CardContent>
        {!hasData ? (
          <p className="grid h-56 place-items-center text-center text-sm text-muted-foreground">{emptyMessage}</p>
        ) : (
          <>
            <div role="img" aria-label={`${title}: ${data.map((d) => `${d.label} ${formatValue(d.value)}`).join(', ')}`} className="h-56">
              <ResponsiveContainer width="100%" height="100%" minWidth={0}>
                <BarChart data={data} layout={row ? 'vertical' : 'horizontal'} margin={{ top: 8, right: 16, bottom: 0, left: row ? 8 : -16 }}>
                  <CartesianGrid stroke="var(--color-border)" strokeDasharray="3 3" vertical={row} horizontal={!row} />
                  {row ? (
                    <>
                      <XAxis type="number" tick={AXIS} axisLine={false} tickLine={false} tickFormatter={formatValue} />
                      <YAxis type="category" dataKey="label" tick={AXIS} axisLine={false} tickLine={false} width={96} />
                    </>
                  ) : (
                    <>
                      <XAxis dataKey="label" tick={AXIS} axisLine={false} tickLine={false} />
                      <YAxis tick={AXIS} axisLine={false} tickLine={false} allowDecimals={false} tickFormatter={formatValue} />
                    </>
                  )}
                  <Tooltip
                    cursor={{ fill: 'var(--color-muted)' }}
                    formatter={(v) => formatValue(Number(v))}
                    contentStyle={{ background: 'var(--color-card)', border: '1px solid var(--color-border)', borderRadius: 8, fontSize: 12 }}
                    labelStyle={{ color: 'var(--color-foreground)' }}
                    itemStyle={{ color: 'var(--color-foreground)' }}
                  />
                  <Bar dataKey="value" name={title} fill="var(--series-1)" radius={row ? [0, 4, 4, 0] : [4, 4, 0, 0]} maxBarSize={32} isAnimationActive={false}>
                    {data.map((d) => <Cell key={d.label} fill={d.color ?? 'var(--series-1)'} />)}
                  </Bar>
                </BarChart>
              </ResponsiveContainer>
            </div>
            <table className="sr-only">
              <caption>{title}</caption>
              <thead><tr><th>Category</th><th>Value</th></tr></thead>
              <tbody>{data.map((d) => <tr key={d.label}><td>{d.label}</td><td>{formatValue(d.value)}</td></tr>)}</tbody>
            </table>
          </>
        )}
      </CardContent>
    </Card>
  )
}
