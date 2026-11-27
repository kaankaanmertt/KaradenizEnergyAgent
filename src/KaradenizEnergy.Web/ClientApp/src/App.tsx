import { useCallback, useEffect, useRef, useState } from 'react'
import { api, confidenceLabel, fmt, hm, signed } from './api'
import type { Dashboard, Draft, Meta } from './types'
import { FleetRibbon, HourDetail } from './components/FleetRibbon'
import { ChatPanel } from './components/ChatPanel'
import { EventsPanel, IssuesPanel, PlantsPanel, ReviewsPanel, SummaryPanel, TracePanel } from './components/Panels'
import { CaseDialog } from './components/CaseDialog'
import { PackageDialog } from './components/PackageDialog'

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
  const [pkgOpen, setPkgOpen] = useState(false)
  const [chatKey, setChatKey] = useState(0)

  const refreshCases = useCallback(() => api.cases().then(c => setDrafts(c.drafts)), [])

  const loadAll = useCallback(() => {
    Promise.all([api.meta(), api.dashboard()])
      .then(([m, d]) => { setMeta(m); setDash(d); setError(null) })
      .catch(e => setError((e as Error).message))
    void refreshCases()
  }, [refreshCases])

  useEffect(() => { loadAll() }, [loadAll])

  // Agent modu açıklaması: dışarı tıklayınca ya da Escape ile kapanır.
  const modeRef = useRef<HTMLDetailsElement>(null)
  useEffect(() => {
    const close = (e: Event) => {
      const d = modeRef.current
      if (!d?.open) return
      if (e instanceof KeyboardEvent ? e.key === 'Escape' : !d.contains(e.target as Node)) d.open = false
    }
    document.addEventListener('mousedown', close)
    document.addEventListener('keydown', close)
    return () => { document.removeEventListener('mousedown', close); document.removeEventListener('keydown', close) }
  }, [])

  // Paket ya da as-of değişince: veriyi yeniden yükle, sohbeti ve seçimleri sıfırla (eski cevaplar eski veriye aitti).
  function onPackageActivated() {
    setSessionId(undefined)
    setChatKey(k => k + 1)
    setHour(null)
    setOpenDraft(null)
    setTraceKey(k => k + 1)
    loadAll()
  }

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
        <div className="status">
          <button type="button" className="pkg-btn" onClick={() => setPkgOpen(true)} title={meta.dataPath}>
            <span className="muted">Veri paketi</span>
            <span className="pkg-cur">
              {meta.package.name} · {meta.files.filter(f => f.present).length}/{meta.files.length} kaynak
              {meta.package.asOfOverride ? ` · as-of ${hm(meta.package.asOfOverride)}` : ''}
            </span>
          </button>
          <details ref={modeRef} className={`mode mode-${meta.agentMode.mode}`}>
            <summary>
              <span className="muted">Agent</span>
              <span className="mode-chip">{meta.agentMode.mode === 'claude' ? meta.agentMode.label : 'Offline planlayıcı'}</span>
            </summary>
            <div className="mode-pop">
              <p>{meta.agentMode.reason}</p>
              {meta.agentMode.lastLlmError && <p className="err">Son LLM hatası: {meta.agentMode.lastLlmError}</p>}
              <p className="muted">İki modda da sayılar aynı deterministik araçlardan gelir.</p>
            </div>
          </details>
        </div>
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
          key={chatKey}
          sessionId={sessionId}
          onSession={id => { setSessionId(id); setTraceKey(k => k + 1); void refreshCases() }}
          onDraft={d => setOpenDraft(d)}
        />
      </main>

      {pkgOpen && (
        <PackageDialog
          activeId={meta.package.id}
          currentAsOf={dash.asOf}
          asOfOverride={meta.package.asOfOverride}
          onClose={() => setPkgOpen(false)}
          onActivated={onPackageActivated}
        />
      )}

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
