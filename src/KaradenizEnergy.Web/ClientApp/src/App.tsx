import { useCallback, useEffect, useState } from 'react'
import { api, confidenceLabel, fmt, hm, signed } from './api'
import type { Dashboard, Draft, Meta } from './types'
import { FleetRibbon, HourDetail } from './components/FleetRibbon'
import { ChatPanel } from './components/ChatPanel'
import { EventsPanel, IssuesPanel, PlantsPanel, ReviewsPanel, SummaryPanel, TracePanel } from './components/Panels'
import { CaseDialog } from './components/CaseDialog'

const tabs = [
  { id: 'plants', label: 'Tesisler' },
  { id: 'reviews', label: 'İnceleme kayıtları' },
  { id: 'issues', label: 'Veri sorunları' },
  { id: 'events', label: 'Olay ↔ ölçüm' },
  { id: 'trace', label: 'Trace' },
  { id: 'summary', label: 'Gün özeti' },
] as const
type TabId = (typeof tabs)[number]['id']

export default function App() {
  const [meta, setMeta] = useState<Meta | null>(null)
  const [dash, setDash] = useState<Dashboard | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [hour, setHour] = useState<string | null>(null)
  const [tab, setTab] = useState<TabId>('plants')
  const [sessionId, setSessionId] = useState<string>()
  const [traceKey, setTraceKey] = useState(0)
  const [drafts, setDrafts] = useState<Draft[]>([])
  const [openDraft, setOpenDraft] = useState<Draft | null>(null)

  const refreshCases = useCallback(() => api.cases().then(c => setDrafts(c.drafts)), [])

  useEffect(() => {
    Promise.all([api.meta(), api.dashboard()])
      .then(([m, d]) => { setMeta(m); setDash(d) })
      .catch(e => setError((e as Error).message))
    void refreshCases()
  }, [refreshCases])

  if (error) return <main className="fatal"><h1>Veri yüklenemedi</h1><p>{error}</p><p>Sunucuyu <code>--data</code> ile geçerli bir veri klasörüyle başlatın.</p></main>
  if (!dash || !meta) return <main className="loading">Veri paketi analiz ediliyor…</main>

  const t = dash.total
  const pct = t.deviationMwh != null && t.planMwh ? (t.deviationMwh / t.planMwh) * 100 : null
  const selected = dash.fleetHours.find(h => h.hour === hour) ?? null
  const unplanned = dash.stoppages.filter(s => s.kind === 'UnplannedStop').length
  const critical = dash.issues.filter(i => i.severity === 'Critical').length
  const top = dash.reviews[0]

  async function createDraft(plant: string) {
    const r = await fetch('/api/cases/draft', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ plant }) })
    if (r.ok) { const d = (await r.json()) as Draft; await refreshCases(); setOpenDraft(d) }
  }

  return (
    <div className="app">
      <header className="top">
        <div className="brand">
          <h1>Filo Üretim Masası</h1>
          <p>{new Date(dash.window.from).toLocaleDateString('tr-TR')} · {hm(dash.window.from)}–{hm(dash.window.to)} (UTC+{meta.reportingOffset}) · veri as-of {hm(dash.asOf)}</p>
        </div>
        <dl className="status">
          <div><dt>Agent</dt><dd>{meta.llmMode}</dd></div>
          <div><dt>Kaynak dosya</dt><dd>{meta.files.filter(f => f.present).length}/{meta.files.length}</dd></div>
        </dl>
      </header>

      <main className="layout">
        <div className="board">
          <section className="verdict" aria-label="Gün durumu">
            <p className="headline">
              Filo planın <strong>{fmt(Math.abs(t.deviationMwh ?? 0), 1)} MWh</strong> {(t.deviationMwh ?? 0) < 0 ? 'altında' : 'üstünde'}
              <span className="headline-sub"> {fmt(t.energyMwh, 1)} / {fmt(t.planMwh, 1)} MWh · {signed(pct == null ? null : Math.round(pct * 10) / 10)} % · güven {confidenceLabel[t.confidence]}</span>
            </p>
            <ul className="signals">
              <li data-tone={unplanned ? 'bad' : 'ok'}>{unplanned ? `${unplanned} plansız duruş` : 'Plansız duruş yok'}</li>
              <li data-tone={critical ? 'warn' : 'ok'}>{critical} kritik veri sorunu</li>
              {top && <li data-tone="bad">Önce bakılacak: {top.plant} ({top.priority})</li>}
            </ul>
          </section>

          <section className="panel" aria-labelledby="ribbon-h">
            <div className="panel-head">
              <h2 id="ribbon-h">Saatlik net üretim ve plan</h2>
              <p className="muted">Bir saate tıklayın: tesis ve kaynak dökümü açılır.</p>
            </div>
            <FleetRibbon hours={dash.fleetHours} plantHours={dash.plantHours} selected={hour} onSelect={setHour} />
            {selected && <HourDetail hour={selected} plantHours={dash.plantHours} />}
          </section>

          <section className="panel">
            <nav className="tabs" role="tablist">
              {tabs.map(x => (
                <button key={x.id} role="tab" aria-selected={tab === x.id} onClick={() => { setTab(x.id); if (x.id === 'trace') setTraceKey(k => k + 1) }}>
                  {x.label}
                  {x.id === 'reviews' && <span className="count">{dash.reviews.length}</span>}
                  {x.id === 'issues' && <span className="count">{dash.issues.length}</span>}
                </button>
              ))}
            </nav>
            <div role="tabpanel" className="tabpanel">
              {tab === 'plants' && <PlantsPanel d={dash} />}
              {tab === 'reviews' && <ReviewsPanel d={dash} drafts={drafts} onOpen={setOpenDraft} onCreate={createDraft} />}
              {tab === 'issues' && <IssuesPanel d={dash} />}
              {tab === 'events' && <EventsPanel d={dash} />}
              {tab === 'trace' && <TracePanel sessionId={sessionId} refreshKey={traceKey} />}
              {tab === 'summary' && <SummaryPanel />}
            </div>
          </section>
        </div>

        <ChatPanel
          sessionId={sessionId}
          onSession={id => { setSessionId(id); setTraceKey(k => k + 1); void refreshCases() }}
          onDraft={d => setOpenDraft(d)}
        />
      </main>

      {openDraft && (
        <CaseDialog
          draft={drafts.find(d => d.draftId === openDraft.draftId) ?? openDraft}
          onClose={() => setOpenDraft(null)}
          onSubmitted={() => void refreshCases()}
        />
      )}
    </div>
  )
}
