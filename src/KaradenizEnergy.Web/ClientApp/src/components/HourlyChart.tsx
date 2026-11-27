import { useState } from 'react'
import { confidenceLabel, fmt, hm, signed } from '../api'
import type { FleetHour, PlantHour, SourceUse } from '../types'

type DotState = 'agree' | 'conflict' | 'excluded' | 'partial' | 'missing'
const dotText: Record<DotState, string> = {
  agree: 'tüm tesislerde uyumlu', conflict: 'en az bir tesiste çelişiyor',
  excluded: 'en az bir tesiste politika gereği dışlandı', partial: 'en az bir tesiste eksik/kısmi', missing: 'kayıt yok',
}

export function sourceState(plants: PlantHour[], source: string): DotState {
  const uses: SourceUse[] = plants.map(p => p.sources.find(s => s.source === source)?.use ?? 'Missing')
  if (uses.includes('Conflicts')) return 'conflict'
  if (uses.includes('Excluded')) return 'excluded'
  if (uses.includes('Partial') || uses.includes('Missing')) return uses.every(u => u === 'Missing') ? 'missing' : 'partial'
  return 'agree'
}

const confColor: Record<string, [string, string]> = {
  High: ['var(--high)', 'var(--high-2)'], Medium: ['var(--mid)', 'var(--mid-2)'],
  Low: ['var(--bad)', 'var(--bad-2)'], None: ['var(--bad)', 'var(--bad-2)'],
}

interface Props { hours: FleetHour[]; plantHours: PlantHour[]; selected: string | null; onSelect: (h: string | null) => void }

/**
 * Saatlik filo grafiği: çubuk = uzlaştırılmış net MW (renk = güven), parlayan basamak çizgisi = plan,
 * üstte sapma rozetleri, altta A/B/E kaynak durum noktaları. Üzerine gelince kaynak bazında değerler.
 */
export function HourlyChart({ hours, plantHours, selected, onSelect }: Props) {
  const [hover, setHover] = useState<number | null>(null)
  const W = 900, H = 330, top = 40, bottom = 70, left = 44, right = 12
  const plotH = H - top - bottom
  const n = Math.max(hours.length, 1)
  const slot = (W - left - right) / n
  const barW = Math.min(64, slot * 0.58)
  const maxV = Math.max(...hours.map(h => Math.max(h.valueMw ?? h.rangeMax ?? 0, h.targetMw ?? 0)), 1)
  const niceMax = Math.ceil((maxV * 1.12) / 50) * 50
  const y = (v: number) => top + plotH - (Math.max(v, 0) / niceMax) * plotH
  const ticks = [0, 0.25, 0.5, 0.75, 1].map(f => Math.round(niceMax * f))

  // Basamaklı plan çizgisi (hedef saat içinde değişebilir; saat başına bir seviye).
  const planPath = hours.map((h, i) => {
    const x0 = left + i * slot + 4, x1 = left + (i + 1) * slot - 4, yy = y(h.targetMw ?? 0)
    return `${i === 0 ? 'M' : 'L'}${x0},${yy} L${x1},${yy}`
  }).join(' ')

  const hv = hover != null ? hours[hover] : null

  return (
    <div className="chart" onMouseLeave={() => setHover(null)}>
      <svg viewBox={`0 0 ${W} ${H}`} role="img" aria-label="Saatlik filo net üretimi ve plan hedefi">
        <defs>
          {Object.entries(confColor).map(([k, [c1, c2]]) => (
            <linearGradient key={k} id={`g-${k}`} x1="0" y1="0" x2="0" y2="1">
              <stop offset="0%" stopColor={c1} stopOpacity="0.95" />
              <stop offset="100%" stopColor={c2} stopOpacity="0.35" />
            </linearGradient>
          ))}
        </defs>

        {ticks.map(t => (
          <g key={t}>
            <line className="gridline" x1={left} x2={W - right} y1={y(t)} y2={y(t)} />
            <text className="axis-label" x={left - 8} y={y(t) + 4} textAnchor="end">{t}</text>
          </g>
        ))}

        {hours.map((h, i) => {
          const cx = left + i * slot + slot / 2
          const v = h.valueMw ?? h.rangeMax ?? 0
          const by = y(v)
          const isSel = selected === h.hour
          const dev = h.deviationMw
          const plants = plantHours.filter(p => p.hour === h.hour)
          return (
            <g key={h.hour}>
              {(isSel || hover === i) && (
                <rect x={left + i * slot + 2} y={top - 6} width={slot - 4} height={plotH + 12} rx={12}
                  fill="var(--plan-bg)" opacity={isSel ? 1 : 0.6} />
              )}
              <rect
                className={`bar${isSel ? ' is-sel' : ''}`}
                x={cx - barW / 2} y={by} width={barW} height={Math.max(top + plotH - by, 2)} rx={8}
                fill={`url(#g-${h.confidence})`}
                style={{ animationDelay: `${i * 40}ms` }}
              />
              <text className="val-label" x={cx} y={Math.min(by + 20, top + plotH - 6)} textAnchor="middle">{h.valueMw == null ? 'yok' : fmt(h.valueMw, 1)}</text>
              {dev != null && Math.abs(dev) >= 0.05 && (
                <g className="dev-chip" transform={`translate(${cx}, ${14})`}>
                  <rect x={-24} y={-11} width={48} height={20} rx={10} style={dev > 0 ? { fill: 'var(--high-bg)' } : undefined} />
                  <text textAnchor="middle" y={4} style={dev > 0 ? { fill: 'var(--high)' } : undefined}>{signed(Math.round(dev * 10) / 10)}</text>
                </g>
              )}
              <text className="hour-label" x={cx} y={top + plotH + 22} textAnchor="middle">{hm(h.hour)}</text>
              {(['A', 'B', 'E'] as const).map((src, k) => {
                const st = sourceState(plants, src)
                const dx = cx + (k - 1) * 22
                const fill = st === 'agree' ? 'var(--high)' : st === 'conflict' ? 'var(--bad)' : 'transparent'
                const stroke = st === 'agree' ? 'var(--high)' : st === 'conflict' || st === 'excluded' ? 'var(--bad)' : st === 'partial' ? 'var(--mid)' : 'var(--line-2)'
                const tc = st === 'agree' ? '#062019' : st === 'conflict' ? '#2a0707' : stroke
                return (
                  <g key={src} className="src-dot">
                    <title>{`${src}: ${dotText[st]}`}</title>
                    <circle cx={dx} cy={top + plotH + 44} r={9} fill={fill} stroke={stroke} strokeDasharray={st === 'partial' ? '3 2' : undefined} />
                    <text x={dx} y={top + plotH + 47.5} textAnchor="middle" fill={tc} textDecoration={st === 'excluded' ? 'line-through' : undefined}>{src}</text>
                  </g>
                )
              })}
              <rect
                className="bar-hit" x={left + i * slot} y={top - 10} width={slot} height={plotH + 70} fill="transparent"
                tabIndex={0} role="button" aria-pressed={isSel}
                aria-label={`${hm(h.hour)}: ${fmt(h.valueMw)} MW, hedef ${fmt(h.targetMw)} MW, güven ${confidenceLabel[h.confidence]}`}
                onMouseEnter={() => setHover(i)} onFocus={() => setHover(i)} onBlur={() => setHover(null)}
                onClick={() => onSelect(isSel ? null : h.hour)}
                onKeyDown={e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); onSelect(isSel ? null : h.hour) } }}
                style={{ cursor: 'pointer' }}
              />
            </g>
          )
        })}

        <path className="plan-line" d={planPath} />
      </svg>

      {hv && hover != null && (
        <div className="chart-tip" style={{ left: `${Math.min(((left + hover * slot + slot) / W) * 100, 72)}%`, top: '12%' }}>
          <b>{hm(hv.hour)}–{String(Number(hm(hv.hour).slice(0, 2)) + 1).padStart(2, '0')}:00</b>
          <div className="row"><span className="muted">Uzlaştırılmış</span><b>{fmt(hv.valueMw)} MW</b></div>
          <div className="row"><span className="muted">Plan</span><span>{fmt(hv.targetMw)} MW</span></div>
          <div className="row"><span className="muted">Sapma</span><span className={(hv.deviationMw ?? 0) < 0 ? 'neg' : 'pos'}>{signed(hv.deviationMw)} MW</span></div>
          <div className="row"><span className="muted">Güven</span><span className={`chip conf-${hv.confidence}`}>{confidenceLabel[hv.confidence]}</span></div>
          {hv.bySource.map(s => (
            <div key={s.source} className="row faint"><span>Yalnızca {s.source}</span><span>{fmt(s.valueMw)} MW</span></div>
          ))}
        </div>
      )}

      <div className="legend">
        <span><i className="sw conf-High" /> Yüksek güven</span>
        <span><i className="sw conf-Medium" /> Orta</span>
        <span><i className="sw conf-None" /> Değer verilemez</span>
        <span><i className="sw-line" /> Plan</span>
        <span className="faint">Kaynak:</span>
        <span><i className="srcdot agree">A</i> uyumlu</span>
        <span><i className="srcdot conflict">B</i> çelişki</span>
        <span><i className="srcdot excluded">B</i> dışlandı</span>
        <span><i className="srcdot partial">A</i> eksik</span>
      </div>
    </div>
  )
}

export function HourDetail({ hour, plantHours }: { hour: FleetHour; plantHours: PlantHour[] }) {
  const plants = plantHours.filter(p => p.hour === hour.hour)
  const cell = (p: PlantHour, src: string) => {
    const s = p.sources.find(x => x.source === src)
    if (!s || s.use === 'Missing') return <td className="src src-Missing">yok</td>
    const mark = s.use === 'Partial' ? ` (%${Math.round(s.coverage * 100)})` : ''
    return <td className={`src src-${s.use} num`} title={[s.note, s.refs.join(', ')].filter(Boolean).join(' — ')}>{fmt(s.valueMw, 3)}{mark}</td>
  }
  return (
    <div className="table-wrap" style={{ marginTop: '1rem' }}>
      <table className="data">
        <thead><tr><th>Tesis</th><th className="num">Uzlaştırılmış</th><th className="num">Hedef</th><th className="num">Sapma</th><th>Güven</th><th className="num">A</th><th className="num">B</th><th className="num">E</th><th>Dayanak</th></tr></thead>
        <tbody>
          {plants.map(p => (
            <tr key={p.plant}>
              <th scope="row">{p.plant}</th>
              <td className="num"><b>{fmt(p.valueMw)}</b></td>
              <td className="num">{fmt(p.targetMw)}</td>
              <td className="num" data-neg={(p.deviationMw ?? 0) < 0}>{signed(p.deviationMw)}</td>
              <td><span className={`chip conf-${p.confidence}`}>{confidenceLabel[p.confidence]}</span></td>
              {cell(p, 'A')}{cell(p, 'B')}{cell(p, 'E')}
              <td className="basis">{p.basis}{p.notes.length > 0 && <span className="faint"> {p.notes.join(' ')}</span>}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
