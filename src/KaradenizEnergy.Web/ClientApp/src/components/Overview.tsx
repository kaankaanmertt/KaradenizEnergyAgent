import { Activity, AlertTriangle, Gauge, ShieldCheck, Zap } from 'lucide-react'
import { confidenceLabel, fmt, hm, signed } from '../api'
import type { Dashboard, PlantHour, ReviewCandidate } from '../types'
import { HourDetail, HourlyChart } from './HourlyChart'

function Ring({ pct, size = 96 }: { pct: number; size?: number }) {
  const r = size / 2 - 8, c = 2 * Math.PI * r, p = Math.max(0, Math.min(pct, 100))
  return (
    <svg className="ring" width={size} height={size} viewBox={`0 0 ${size} ${size}`} aria-hidden>
      <defs>
        <linearGradient id="ringG" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0%" stopColor="var(--high)" /><stop offset="100%" stopColor="var(--plan)" />
        </linearGradient>
      </defs>
      <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke="var(--surface-3)" strokeWidth={9} />
      <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke="url(#ringG)" strokeWidth={9} strokeLinecap="round"
        strokeDasharray={`${(c * p) / 100} ${c}`} transform={`rotate(-90 ${size / 2} ${size / 2})`} />
      <text x="50%" y="50%" dy="0.35em" textAnchor="middle" fill="var(--text)" fontSize="19" fontWeight="800">%{fmt(p, 1)}</text>
    </svg>
  )
}

export function Kpis({ d }: { d: Dashboard }) {
  const t = d.total
  const pct = t.energyMwh != null && t.planMwh ? (t.energyMwh / t.planMwh) * 100 : 0
  const devPct = t.deviationMwh != null && t.planMwh ? (t.deviationMwh / t.planMwh) * 100 : null
  const realStops = d.stoppages.filter(s => s.kind !== 'DataGapNotStop')
  const unplanned = realStops.filter(s => s.kind === 'UnplannedStop').length
  const gaps = d.stoppages.filter(s => s.kind === 'DataGapNotStop').length
  const high = d.plantHours.filter(p => p.confidence === 'High').length
  const trustPct = d.plantHours.length ? (high / d.plantHours.length) * 100 : 0
  const critical = d.issues.filter(i => i.severity === 'Critical').length

  return (
    <section className="kpis" aria-label="Gün durumu">
      <article className="card kpi hero">
        <Ring pct={pct} />
        <span className="label"><Zap size={15} /> Net üretim / plan</span>
        <span className="value">{fmt(t.energyMwh, 1)}<small>MWh</small></span>
        <span className="foot">Plan {fmt(t.planMwh, 1)} MWh · güven <span className={`chip conf-${t.confidence}`}>{confidenceLabel[t.confidence]}</span></span>
        <i className="glow" style={{ background: 'var(--high)' }} />
      </article>
      <article className={`card kpi ${(t.deviationMwh ?? 0) < 0 ? 'tone-bad' : 'tone-ok'}`}>
        <span className="label"><Activity size={15} /> Plan sapması</span>
        <span className="value">{signed(t.deviationMwh)}<small>MWh</small></span>
        <span className="foot">{signed(devPct == null ? null : Math.round(devPct * 10) / 10)} % · {t.hoursIncluded}/{t.hoursExpected} saat kapandı</span>
        <i className="glow" style={{ background: 'var(--bad)' }} />
      </article>
      <article className={`card kpi ${unplanned ? 'tone-bad' : 'tone-ok'}`}>
        <span className="label"><Gauge size={15} /> Duruşlar</span>
        <span className="value">{unplanned}<small>plansız</small></span>
        <span className="foot">{realStops.length - unplanned} planlı · {gaps} veri kesintisi (duruş değil)</span>
      </article>
      <article className={`card kpi ${trustPct >= 90 ? 'tone-ok' : 'tone-warn'}`}>
        <span className="label"><ShieldCheck size={15} /> Yüksek güvenli tesis-saat</span>
        <span className="value">%{fmt(trustPct, 0)}</span>
        <span className="foot"><AlertTriangle size={12} style={{ verticalAlign: '-1px' }} /> {critical} kritik veri sorunu</span>
      </article>
    </section>
  )
}

export function FleetChartCard({ d, hour, setHour }: { d: Dashboard; hour: string | null; setHour: (h: string | null) => void }) {
  const sel = d.fleetHours.find(h => h.hour === hour) ?? null
  return (
    <section className="card">
      <div className="card-head">
        <h2>Saatlik net üretim ve plan</h2>
        <p>Bir saate tıklayın: tesis ve kaynak dökümü açılır.</p>
      </div>
      <HourlyChart hours={d.fleetHours} plantHours={d.plantHours} selected={hour} onSelect={setHour} />
      {sel && <HourDetail hour={sel} plantHours={d.plantHours} />}
    </section>
  )
}

export function PriorityCard({ reviews, onOpen }: { reviews: ReviewCandidate[]; onOpen: (plant: string) => void }) {
  return (
    <section className="card">
      <div className="card-head"><h2>Nereye bakmalı</h2><p>Deterministik öncelik puanı</p></div>
      <ol className="prio">
        {reviews.slice(0, 6).map(r => (
          <li key={r.plant} onClick={() => onOpen(r.plant)} tabIndex={0} onKeyDown={e => { if (e.key === 'Enter') onOpen(r.plant) }}>
            <span className={`rank p-${r.priority}`}>{r.priority}</span>
            <span className="t">{r.plant} <span className="faint" style={{ fontWeight: 600 }}>· {r.category}</span></span>
            <span className="score">{fmt(r.score, 0)}</span>
            <span className="s">{(r.measured[0] ?? r.unknowns[0] ?? '').slice(0, 120)}{(r.measured[0] ?? r.unknowns[0] ?? '').length > 120 ? '…' : ''}</span>
          </li>
        ))}
      </ol>
    </section>
  )
}

function Sparkline({ hours }: { hours: PlantHour[] }) {
  const W = 220, H = 44, pad = 4
  const vals = hours.flatMap(h => [h.valueMw ?? 0, h.targetMw ?? 0])
  const max = Math.max(...vals, 1), min = Math.min(...vals, 0)
  const x = (i: number) => pad + (i / Math.max(hours.length - 1, 1)) * (W - 2 * pad)
  const y = (v: number) => H - pad - ((v - min) / (max - min || 1)) * (H - 2 * pad)
  const line = (sel: (h: PlantHour) => number | null) =>
    hours.map((h, i) => `${i === 0 ? 'M' : 'L'}${x(i)},${y(sel(h) ?? 0)}`).join(' ')
  const color = (hours.some(h => (h.deviationMw ?? 0) < -0.6) ? 'var(--bad)' : 'var(--high)')
  return (
    <svg className="spark" viewBox={`0 0 ${W} ${H}`} preserveAspectRatio="none" aria-hidden>
      <path className="t" d={line(h => h.targetMw)} />
      <path className="v" d={line(h => h.valueMw)} stroke={color} />
    </svg>
  )
}

export function PlantGrid({ d, onPick }: { d: Dashboard; onPick: (plant: string) => void }) {
  return (
    <section className="plants" aria-label="Tesisler">
      {d.plantTotals.map(p => {
        const hours = d.plantHours.filter(h => h.plant === p.scope)
        const stop = d.stoppages.find(s => s.plant === p.scope && s.kind !== 'DataGapNotStop')
        const gap = d.stoppages.find(s => s.plant === p.scope && s.kind === 'DataGapNotStop')
        const crit = d.issues.filter(i => i.plant === p.scope && i.severity === 'Critical')
        const review = d.reviews.find(r => r.plant === p.scope)
        const contradicted = d.events.some(e => e.plant === p.scope && (e.verdict === 'Contradicted' || e.verdict === 'UntrustedInstruction'))
        return (
          <button key={p.scope} className="card plant" onClick={() => onPick(p.scope)}>
            <div className="plant-head">
              <b>{p.scope}</b>
              <span className={`chip conf-${p.confidence}`}>{confidenceLabel[p.confidence]}</span>
            </div>
            <div className="big">{fmt(p.energyMwh, 1)}<small>MWh</small></div>
            <div className="meta">
              <span>Plan {fmt(p.planMwh, 0)}</span>
              <span className={(p.deviationMwh ?? 0) < 0 ? 'neg' : 'pos'}><b>{signed(p.deviationMwh)}</b></span>
            </div>
            <Sparkline hours={hours} />
            <div className="tags">
              {review && <span className={`tag ${review.priority === 'P1' ? 'bad' : review.priority === 'P2' ? 'warn' : ''}`}>{review.priority}</span>}
              {stop && <span className="tag plan">{stop.kind === 'PlannedStop' ? 'Planlı duruş' : 'Plansız duruş'} {hm(stop.from)}</span>}
              {gap && <span className="tag warn">Veri kesintisi {hm(gap.from)}</span>}
              {crit.length > 0 && <span className="tag bad">{crit.length} kritik</span>}
              {contradicted && <span className="tag bad">Olay çelişiyor</span>}
              {!review && !stop && !gap && crit.length === 0 && <span className="tag ok">Sorun yok</span>}
            </div>
          </button>
        )
      })}
    </section>
  )
}
