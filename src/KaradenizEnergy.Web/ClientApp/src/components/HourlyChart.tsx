import { useState } from 'react'
import { confidenceLabel, fmt, hm, nextHour, signed, sourceName } from '../api'
import type { FleetHour, PlantHour } from '../types'

const confColor: Record<string, string> = { High: 'var(--high)', Medium: 'var(--mid)', Low: 'var(--bad)', None: 'var(--bad)' }

interface Props { hours: FleetHour[]; selected: string | null; onSelect: (h: string | null) => void }

/**
 * Saatlik filo grafiği: çubuk = uzlaştırılmış net MW (renk = güven), basamak çizgisi = plan.
 * Kaynak bazında değerler ipucunda ve saat ayrıntısında görünür.
 */
export function HourlyChart({ hours, selected, onSelect }: Props) {
  const [hover, setHover] = useState<number | null>(null)
  const W = 900, H = 280, top = 16, bottom = 34, left = 44, right = 12
  const plotH = H - top - bottom
  const n = Math.max(hours.length, 1)
  const slot = (W - left - right) / n
  const barW = Math.min(64, slot * 0.58)
  const maxV = Math.max(...hours.map(h => Math.max(h.valueMw ?? h.rangeMax ?? 0, h.targetMw ?? 0)), 1)
  const niceMax = Math.ceil((maxV * 1.12) / 50) * 50
  const y = (v: number) => top + plotH - (Math.max(v, 0) / niceMax) * plotH
  const ticks = [0, 0.5, 1].map(f => Math.round(niceMax * f))

  // Basamaklı plan çizgisi (saat başına bir seviye).
  const planPath = hours.map((h, i) => {
    const x0 = left + i * slot + 4, x1 = left + (i + 1) * slot - 4, yy = y(h.targetMw ?? 0)
    return `${i === 0 ? 'M' : 'L'}${x0},${yy} L${x1},${yy}`
  }).join(' ')

  const hv = hover != null ? hours[hover] : null

  return (
    <div className="chart" onMouseLeave={() => setHover(null)}>
      <svg viewBox={`0 0 ${W} ${H}`} role="img" aria-label="Saatlik filo net üretimi ve plan hedefi">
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
          return (
            <g key={h.hour}>
              {(isSel || hover === i) && (
                <rect x={left + i * slot + 2} y={top - 6} width={slot - 4} height={plotH + 12} rx={10}
                  fill="var(--plan-bg)" opacity={isSel ? 1 : 0.6} />
              )}
              <rect className="bar" x={cx - barW / 2} y={by} width={barW} height={Math.max(top + plotH - by, 2)} rx={6}
                fill={confColor[h.confidence]} opacity={h.valueMw == null ? 0.35 : 0.9} />
              <text className="val-label" x={cx} y={Math.min(by + 20, top + plotH - 6)} textAnchor="middle">{h.valueMw == null ? '?' : fmt(h.valueMw, 1)}</text>
              <text className="hour-label" x={cx} y={top + plotH + 22} textAnchor="middle">{hm(h.hour)}</text>
              <rect
                className="bar-hit" x={left + i * slot} y={top - 10} width={slot} height={plotH + 40} fill="transparent"
                tabIndex={0} role="button" aria-pressed={isSel}
                aria-label={`${hm(h.hour)}: ${fmt(h.valueMw)} MW, plan ${fmt(h.targetMw)} MW, güven ${confidenceLabel[h.confidence]}`}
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
        <div className="chart-tip" style={{ left: `${Math.min(((left + hover * slot + slot) / W) * 100, 72)}%`, top: '8%' }}>
          <b>{hm(hv.hour)}–{nextHour(hv.hour)}</b>
          <div className="row"><span className="muted">Üretim</span><b>{fmt(hv.valueMw)} MW</b></div>
          <div className="row"><span className="muted">Plan</span><span>{fmt(hv.targetMw)} MW</span></div>
          <div className="row"><span className="muted">Fark</span><span className={(hv.deviationMw ?? 0) < 0 ? 'neg' : 'pos'}>{signed(hv.deviationMw)} MW</span></div>
          <div className="row"><span className="muted">Güven</span><span className={`chip conf-${hv.confidence}`}>{confidenceLabel[hv.confidence]}</span></div>
          {hv.bySource.map(s => (
            <div key={s.source} className="row faint"><span>{sourceName[s.source] ?? s.source} tek başına</span><span>{fmt(s.valueMw)} MW</span></div>
          ))}
        </div>
      )}

      <div className="legend">
        <span><i className="sw conf-High" /> Güvenilir</span>
        <span><i className="sw conf-Medium" /> Kaynaklar tam uyuşmuyor</span>
        <span><i className="sw conf-None" /> Değer verilemez</span>
        <span><i className="sw-line" /> Plan</span>
      </div>
    </div>
  )
}

export function HourDetail({ hour, plantHours }: { hour: FleetHour; plantHours: PlantHour[] }) {
  const plants = plantHours.filter(p => p.hour === hour.hour)
  return (
    <div className="hour-detail">
      <h3>{hm(hour.hour)}–{nextHour(hour.hour)} tesis dökümü</h3>
      <SourceTable rows={plants} first="Tesis" label={p => p.plant} />
    </div>
  )
}

/** Tesis-saat tablosu: üretim, plan, fark, güven ve her kaynağın söylediği değer. */
export function SourceTable({ rows, first, label }: { rows: PlantHour[]; first: string; label: (p: PlantHour) => string }) {
  const cell = (p: PlantHour, src: string) => {
    const s = p.sources.find(x => x.source === src)
    if (!s || s.use === 'Missing') return <td className="src src-Missing num">yok</td>
    const mark = s.use === 'Partial' ? ` (%${Math.round(s.coverage * 100)})` : ''
    return <td className={`src src-${s.use} num`} title={[s.note, s.refs.join(', ')].filter(Boolean).join(' — ')}>{fmt(s.valueMw, 3)}{mark}</td>
  }
  return (
    <>
      <div className="table-wrap">
        <table className="data">
          <thead><tr><th>{first}</th><th className="num">Üretim</th><th className="num">Plan</th><th className="num">Fark</th><th>Güven</th>
            <th className="num">Telemetri</th><th className="num">Merkezi rapor</th><th className="num">Sayaç</th><th>Açıklama</th></tr></thead>
          <tbody>
            {rows.map(p => (
              <tr key={p.plant + p.hour}>
                <th scope="row">{label(p)}</th>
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
      <p className="faint table-note">Kırmızı: diğer kaynaklarla çelişiyor · üstü çizili: hatalı olduğu için kullanılmadı · (%): o saatteki veri doluluğu</p>
    </>
  )
}
