import { useEffect, useState } from 'react'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { api, confidenceLabel, fmt, hm, signed } from '../api'
import type { Dashboard, Draft, TraceEvent } from '../types'

const verdictLabel: Record<string, string> = {
  Corroborated: 'Ölçümle destekleniyor',
  NotCorroborated: 'Ölçümle desteklenmiyor',
  Contradicted: 'Ölçümle çelişiyor',
  NotTestable: 'Test edilemedi',
  UntrustedInstruction: 'Talimat içeriyor, uygulanmadı',
}

const stopLabel = { PlannedStop: 'Planlı duruş', UnplannedStop: 'Plansız duruş', DataGapNotStop: 'Veri kesintisi, duruş değil' }

export function PlantsPanel({ d }: { d: Dashboard }) {
  return (
    <>
      <table className="data">
        <thead><tr><th>Tesis</th><th>Net enerji (MWh)</th><th>Plan (MWh)</th><th>Sapma (MWh)</th><th>Güven</th></tr></thead>
        <tbody>
          {d.plantTotals.map(p => (
            <tr key={p.scope}>
              <th scope="row">{p.scope}</th>
              <td className="num">{fmt(p.energyMwh, 1)}</td>
              <td className="num">{fmt(p.planMwh, 1)}</td>
              <td className="num" data-neg={(p.deviationMwh ?? 0) < 0}>{signed(p.deviationMwh)}</td>
              <td><span className={`chip conf-${p.confidence}`}>{confidenceLabel[p.confidence]}</span></td>
            </tr>
          ))}
        </tbody>
      </table>
      <h3 className="sub">Duruşlar ve duruş gibi görünenler</h3>
      <ul className="plain">
        {d.stoppages.map((s, i) => (
          <li key={i} className={`stop stop-${s.kind}`}>
            <b>{s.plant} {hm(s.from)}–{hm(s.to)}</b> · {stopLabel[s.kind]}
            <span className="muted"> {s.measured} {s.explanation}</span>
          </li>
        ))}
      </ul>
    </>
  )
}

export function IssuesPanel({ d }: { d: Dashboard }) {
  const [sev, setSev] = useState<'all' | 'Critical' | 'Warning'>('all')
  const list = d.issues.filter(i => sev === 'all' || i.severity === sev)
  return (
    <>
      <div className="filter" role="group" aria-label="Önem filtresi">
        {(['all', 'Critical', 'Warning'] as const).map(s => (
          <button key={s} aria-pressed={sev === s} onClick={() => setSev(s)}>
            {s === 'all' ? `Tümü (${d.issues.length})` : s === 'Critical' ? 'Kritik' : 'Uyarı'}
          </button>
        ))}
      </div>
      <ul className="issues">
        {list.map((i, k) => (
          <li key={k} className={`issue sev-${i.severity}`}>
            <p className="issue-head"><code>{i.code}</code> <span>{i.source}{i.plant ? ` · ${i.plant}` : ''}</span></p>
            <p>{i.description}</p>
            <p className="muted">Politika: {i.handling}</p>
            {i.recordRefs.length > 0 && <p className="refs">{i.recordRefs.join(' ')}</p>}
          </li>
        ))}
      </ul>
    </>
  )
}

export function EventsPanel({ d }: { d: Dashboard }) {
  return (
    <>
      <p className="lead">
        Her operasyon kaydı için ölçümde ne görmemiz gerektiği tanımlanır ve uzlaştırılmış veriyle karşılaştırılır.
        Kayıt metni veri olarak okunur; içindeki talimatlar uygulanmaz.
      </p>
      <ul className="events">
        {d.events.map(e => (
          <li key={e.eventId} className={`event v-${e.verdict}`}>
            <p className="event-head">
              <b>{e.eventId}</b> {e.plant} {hm(e.time)} <span className="verdict">{verdictLabel[e.verdict]}</span>
            </p>
            <blockquote>{e.text}</blockquote>
            <p><span className="muted">Beklenti:</span> {e.expectation}</p>
            <p><span className="muted">Gözlem:</span> {e.observation}</p>
          </li>
        ))}
      </ul>
      {d.unexplained.length > 0 && (
        <>
          <h3 className="sub">Olay kaydıyla açıklanmayan anomaliler</h3>
          <ul className="plain">
            {d.unexplained.map((u, i) => <li key={i}><b>{u.plant}</b> <code>{u.code}</code> {u.description}</li>)}
          </ul>
        </>
      )}
    </>
  )
}

export function ReviewsPanel({ d, drafts, onOpen, onCreate }: {
  d: Dashboard; drafts: Draft[]; onOpen: (x: Draft) => void; onCreate: (plant: string) => void
}) {
  return (
    <ol className="reviews">
      {d.reviews.map(r => {
        const draft = drafts.find(x => x.plant === r.plant)
        return (
          <li key={r.plant} className={`review pri-${r.priority}`}>
            <div className="review-head">
              <span className="pri">{r.priority}</span>
              <b>{r.plant}</b>
              <span>{r.category}</span>
              <span className="score">puan {fmt(r.score, 1)}</span>
            </div>
            <ul className="breakdown">{r.scoreBreakdown.map(b => <li key={b}>{b}</li>)}</ul>
            {draft
              ? <button onClick={() => onOpen(draft)}>{draft.status === 'Submitted' ? `Gönderildi: ${draft.submittedCaseId}` : 'Taslağı aç'}</button>
              : <button onClick={() => onCreate(r.plant)}>Taslak hazırla</button>}
          </li>
        )
      })}
    </ol>
  )
}

export function TracePanel({ sessionId, refreshKey }: { sessionId?: string; refreshKey: number }) {
  const [events, setEvents] = useState<TraceEvent[]>([])
  useEffect(() => {
    if (sessionId) api.trace(sessionId).then(setEvents).catch(() => setEvents([]))
  }, [sessionId, refreshKey])
  if (!sessionId) return <p className="lead">Agent'a bir soru sorduğunuzda araç çağrıları, parametreleri, sonuç özetleri ve hatalar burada sırayla görünür.</p>
  return (
    <ol className="trace">
      {events.map(e => (
        <li key={e.seq} className={`tr tr-${e.type}`}>
          <span className="tr-seq">{e.turn}.{e.seq}</span>
          <span className="tr-type">{e.type}</span>
          {e.tool && <code>{e.tool}</code>}
          {e.args != null && Object.keys(e.args as object).length > 0 && <code className="args">{JSON.stringify(e.args)}</code>}
          {e.durationMs != null && <span className="muted">{e.durationMs} ms</span>}
          {e.summary && <p>{e.summary}</p>}
          {e.error && <p className="err">{e.error}</p>}
          {e.next && <p className="muted">Sonraki: {e.next}</p>}
        </li>
      ))}
    </ol>
  )
}

export function SummaryPanel() {
  const [md, setMd] = useState('')
  useEffect(() => { api.daySummary().then(setMd).catch(e => setMd(`Özet alınamadı: ${e}`)) }, [])
  return <div className="md summary"><ReactMarkdown remarkPlugins={[remarkGfm]}>{md}</ReactMarkdown></div>
}
