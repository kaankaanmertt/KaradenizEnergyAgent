import { ChevronRight } from 'lucide-react'
import { confidenceLabel, fmt, hm, nextHour, priorityLabel, signed } from '../api'
import type { Dashboard, ReviewCandidate } from '../types'
import { HourDetail, HourlyChart } from './HourlyChart'

/** Günün durumunu düz cümlelerle anlatır; cümlelerin hepsi panodaki deterministik verilerden üretilir. */
export function DaySummary({ d }: { d: Dashboard }) {
  const t = d.total
  const pct = t.energyMwh != null && t.planMwh ? (t.energyMwh / t.planMwh) * 100 : null
  const worst = [...d.plantTotals].filter(p => (p.deviationMwh ?? 0) < 0).sort((a, b) => (a.deviationMwh ?? 0) - (b.deviationMwh ?? 0))[0]
  const unplanned = d.stoppages.filter(s => s.kind === 'UnplannedStop')
  const planned = d.stoppages.filter(s => s.kind === 'PlannedStop')
  const urgent = d.reviews.filter(r => r.priority === 'P1').map(r => r.plant)
  const unsure = d.fleetHours.filter(h => h.confidence !== 'High')

  const lines: string[] = []
  if (pct != null) lines.push(`Planın %${fmt(pct, 1)}'i üretildi: ${fmt(t.energyMwh, 1)} MWh (plan ${fmt(t.planMwh, 1)} MWh, fark ${signed(t.deviationMwh)} MWh).`)
  else lines.push('Kaynaklar bazı saatlerde uyuşmadığı için günün toplamı kesin olarak hesaplanamıyor.')
  if (worst) lines.push(`En büyük açık ${worst.scope} tesisinde: ${signed(worst.deviationMwh)} MWh.`)
  lines.push(unplanned.length === 0
    ? `Plansız duruş yok.${planned.length ? ` ${planned.map(s => `${s.plant} ${hm(s.from)}–${hm(s.to)}`).join(', ')} arası planlı bakımda.` : ''}`
    : `Plansız duruş: ${unplanned.map(s => `${s.plant} ${hm(s.from)}–${hm(s.to)}`).join(', ')}.`)
  if (unsure.length) lines.push(`${unsure.map(h => `${hm(h.hour)}–${nextHour(h.hour)}`).join(', ')} saatinde kaynaklar tam uyuşmuyor; bu saatin değeri daha az güvenilir.`)
  if (urgent.length) lines.push(`Acil incelenmesi gereken: ${urgent.join(', ')}.`)

  return (
    <section className="card summary" aria-label="Bugünün özeti">
      <h2>Bugünün özeti</h2>
      <ul>{lines.map(l => <li key={l}>{l}</li>)}</ul>
    </section>
  )
}

export function Kpis({ d }: { d: Dashboard }) {
  const t = d.total
  const pct = t.energyMwh != null && t.planMwh ? (t.energyMwh / t.planMwh) * 100 : null
  const unplanned = d.stoppages.filter(s => s.kind === 'UnplannedStop').length
  const planned = d.stoppages.filter(s => s.kind === 'PlannedStop').length
  const high = d.plantHours.filter(p => p.confidence === 'High').length
  const trustPct = d.plantHours.length ? (high / d.plantHours.length) * 100 : 0

  return (
    <section className="kpis" aria-label="Gün durumu">
      <article className="card kpi">
        <span className="label">Üretilen enerji</span>
        <span className="value">{fmt(t.energyMwh, 1)}<small>MWh</small></span>
        <span className="foot">Planın %{fmt(pct, 1)}'i · plan {fmt(t.planMwh, 0)} MWh</span>
      </article>
      <article className={`card kpi ${(t.deviationMwh ?? 0) < 0 ? 'tone-bad' : 'tone-ok'}`}>
        <span className="label">Plana göre fark</span>
        <span className="value">{signed(t.deviationMwh)}<small>MWh</small></span>
        <span className="foot">{t.hoursIncluded}/{t.hoursExpected} saat hesaba katıldı</span>
      </article>
      <article className={`card kpi ${unplanned ? 'tone-bad' : 'tone-ok'}`}>
        <span className="label">Plansız duruş</span>
        <span className="value">{unplanned}</span>
        <span className="foot">{planned} planlı bakım</span>
      </article>
      <article className={`card kpi ${trustPct >= 90 ? 'tone-ok' : 'tone-warn'}`}>
        <span className="label">Güvenilir veri</span>
        <span className="value">%{fmt(trustPct, 0)}</span>
        <span className="foot">Kaynakların uyuştuğu tesis-saat oranı</span>
      </article>
    </section>
  )
}

export function FleetChartCard({ d, hour, setHour }: { d: Dashboard; hour: string | null; setHour: (h: string | null) => void }) {
  const sel = d.fleetHours.find(h => h.hour === hour) ?? null
  return (
    <section className="card">
      <div className="card-head">
        <h2>Saatlik üretim ve plan</h2>
        <p>Ayrıntı için bir saate tıklayın</p>
      </div>
      <HourlyChart hours={d.fleetHours} selected={hour} onSelect={setHour} />
      {sel && <HourDetail hour={sel} plantHours={d.plantHours} />}
    </section>
  )
}

export function PriorityCard({ reviews, onOpen }: { reviews: ReviewCandidate[]; onOpen: (plant: string) => void }) {
  return (
    <section className="card">
      <div className="card-head"><h2>Önce nereye bakmalı?</h2></div>
      <ol className="prio">
        {reviews.slice(0, 6).map(r => (
          <li key={r.plant}>
            <button onClick={() => onOpen(r.plant)} title="Agent'a sor">
              <span className={`rank p-${r.priority}`}>{priorityLabel[r.priority] ?? r.priority}</span>
              <span className="t">{r.plant}<span className="faint"> · {r.category}</span></span>
              <ChevronRight size={16} className="faint" />
            </button>
          </li>
        ))}
      </ol>
    </section>
  )
}

export function PlantGrid({ d, onPick }: { d: Dashboard; onPick: (plant: string) => void }) {
  return (
    <section className="plants" aria-label="Tesisler">
      {d.plantTotals.map(p => {
        const stop = d.stoppages.find(s => s.plant === p.scope && s.kind !== 'DataGapNotStop')
        const review = d.reviews.find(r => r.plant === p.scope)
        const status = stop
          ? `${stop.kind === 'PlannedStop' ? 'Planlı bakım' : 'Plansız duruş'} ${hm(stop.from)}–${hm(stop.to)}`
          : review ? review.category : 'Sorun yok'
        return (
          <button key={p.scope} className="card plant" onClick={() => onPick(p.scope)}>
            <div className="plant-head">
              <b>{p.scope}</b>
              {review && <span className={`rank p-${review.priority}`}>{priorityLabel[review.priority]}</span>}
            </div>
            <div className="big">{fmt(p.energyMwh, 1)}<small>MWh</small></div>
            <div className="meta">
              <span>Plan {fmt(p.planMwh, 0)}</span>
              <b className={(p.deviationMwh ?? 0) < 0 ? 'neg' : 'pos'}>{signed(p.deviationMwh)}</b>
            </div>
            <div className="status faint">{status} · güven {confidenceLabel[p.confidence].toLowerCase()}</div>
          </button>
        )
      })}
    </section>
  )
}
