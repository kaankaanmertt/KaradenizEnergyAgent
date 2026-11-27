import { confidenceLabel, fmt, hm, signed } from '../api'
import type { FleetHour, PlantHour, SourceUse } from '../types'

interface Props {
  hours: FleetHour[]
  plantHours: PlantHour[]
  selected: string | null
  onSelect: (hour: string | null) => void
}

type DotState = 'agree' | 'conflict' | 'excluded' | 'partial' | 'missing'

const dotTitle: Record<DotState, string> = {
  agree: 'tüm tesislerde uyumlu',
  conflict: 'en az bir tesiste çelişiyor',
  excluded: 'en az bir tesiste politika gereği dışlandı',
  partial: 'en az bir tesiste eksik/kısmi',
  missing: 'kayıt yok',
}

/** Filo düzeyinde bir kaynağın o saatteki en kötü durumu. */
function sourceState(plants: PlantHour[], source: string): DotState {
  const uses: SourceUse[] = plants.map(p => p.sources.find(s => s.source === source)?.use ?? 'Missing')
  if (uses.includes('Conflicts')) return 'conflict'
  if (uses.includes('Excluded')) return 'excluded'
  if (uses.includes('Partial') || uses.includes('Missing')) return uses.every(u => u === 'Missing') ? 'missing' : 'partial'
  return 'agree'
}

/**
 * Saatlik güven şeridi: çubuk = uzlaştırılmış filo net MW, çizgi = plan hedefi,
 * çubuğun rengi = güven, altındaki üç nokta = A/B/E kaynaklarının o saatteki durumu.
 */
export function FleetRibbon({ hours, plantHours, selected, onSelect }: Props) {
  const max = Math.max(...hours.map(h => Math.max(h.valueMw ?? h.rangeMax ?? 0, h.targetMw ?? 0))) * 1.08 || 1

  return (
    <figure className="ribbon" aria-label="Saatlik filo net üretimi ve plan hedefi">
      <div className="ribbon-grid">
        {hours.map(h => {
          const key = h.hour
          const plants = plantHours.filter(p => p.hour === h.hour)
          const valueH = ((h.valueMw ?? h.rangeMax ?? 0) / max) * 100
          const targetH = ((h.targetMw ?? 0) / max) * 100
          const isSel = selected === key
          return (
            <button
              key={key}
              className={`ribbon-col conf-${h.confidence}${isSel ? ' is-selected' : ''}`}
              onClick={() => onSelect(isSel ? null : key)}
              aria-pressed={isSel}
              aria-label={`${hm(h.hour)} saati: ${fmt(h.valueMw)} MW, hedef ${fmt(h.targetMw)} MW, güven ${confidenceLabel[h.confidence]}`}
            >
              <span className="ribbon-dev" data-neg={(h.deviationMw ?? 0) < 0}>{signed(h.deviationMw)}</span>
              <span className="ribbon-plot">
                <span className="ribbon-bar" style={{ height: `${valueH}%` }}>
                  <span className="ribbon-val">{h.valueMw == null ? 'yok' : fmt(h.valueMw, 1)}</span>
                </span>
                <span className="ribbon-target" style={{ bottom: `${targetH}%` }} title={`Hedef ${fmt(h.targetMw)} MW`} />
              </span>
              <span className="ribbon-hour">{hm(h.hour)}</span>
              <span className="ribbon-dots">
                {['A', 'B', 'E'].map(src => {
                  const st = sourceState(plants, src)
                  return (
                    <span key={src} className={`dot dot-${st}`} title={`${src}: ${dotTitle[st]}`}>
                      {src}
                    </span>
                  )
                })}
              </span>
            </button>
          )
        })}
      </div>
      <figcaption className="ribbon-legend">
        <span><i className="sw conf-High" /> Yüksek güven</span>
        <span><i className="sw conf-Medium" /> Orta</span>
        <span><i className="sw conf-None" /> Değer verilemez</span>
        <span><i className="sw-line" /> Plan hedefi</span>
        <span className="legend-dots">
          Kaynak: <i className="dot dot-agree">A</i> uyumlu <i className="dot dot-conflict">B</i> çelişki
          <i className="dot dot-excluded">B</i> dışlandı <i className="dot dot-partial">A</i> eksik
        </span>
      </figcaption>
    </figure>
  )
}

export function HourDetail({ hour, plantHours }: { hour: FleetHour; plantHours: PlantHour[] }) {
  const plants = plantHours.filter(p => p.hour === hour.hour)
  const cell = (p: PlantHour, src: string) => {
    const s = p.sources.find(x => x.source === src)
    if (!s || s.use === 'Missing') return <td className="src src-Missing">yok</td>
    const mark = s.use === 'Partial' ? ` (%${Math.round(s.coverage * 100)})` : ''
    return (
      <td className={`src src-${s.use}`} title={[s.note, s.refs.join(', ')].filter(Boolean).join(' — ')}>
        {fmt(s.valueMw, 3)}{mark}
      </td>
    )
  }
  return (
    <div className="hour-detail">
      <h3>{hm(hour.hour)}–{String(Number(hm(hour.hour).slice(0, 2)) + 1).padStart(2, '0')}:00 tesis dökümü</h3>
      <table className="data">
        <thead>
          <tr><th>Tesis</th><th>Uzlaştırılmış</th><th>Hedef</th><th>Sapma</th><th>Güven</th><th>A</th><th>B</th><th>E</th><th>Dayanak</th></tr>
        </thead>
        <tbody>
          {plants.map(p => (
            <tr key={p.plant}>
              <th scope="row">{p.plant}</th>
              <td className="num">{fmt(p.valueMw)}</td>
              <td className="num">{fmt(p.targetMw)}</td>
              <td className="num">{signed(p.deviationMw)}</td>
              <td><span className={`chip conf-${p.confidence}`}>{confidenceLabel[p.confidence]}</span></td>
              {cell(p, 'A')}{cell(p, 'B')}{cell(p, 'E')}
              <td className="basis">{p.basis}{p.notes.length > 0 && <span className="muted"> {p.notes.join(' ')}</span>}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
