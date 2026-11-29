import { useCallback, useEffect, useRef, useState } from 'react'
import {
  Bot, ClipboardList, Database, Factory, FileText, LayoutDashboard, ListTree, Moon, ShieldCheck, Sun, Zap,
} from 'lucide-react'
import { api, hm } from './api'
import type { Dashboard, Draft, Meta } from './types'
import { DaySummary, FleetChartCard, Kpis, PlantGrid, PriorityCard } from './components/Overview'
import { ChatPanel } from './components/ChatPanel'
import { PlantsView, QualityView, ReviewsView, SummaryView, TraceView } from './components/Panels'
import { CaseDialog } from './components/CaseDialog'
import { PackageDialog } from './components/PackageDialog'

const views = [
  { id: 'overview', label: 'Özet', title: 'Filo bugün nasıl?', icon: LayoutDashboard },
  { id: 'plants', label: 'Tesisler', title: 'Tesisler', icon: Factory },
  { id: 'reviews', label: 'İncelemeler', title: 'İnceleme kayıtları', icon: ClipboardList },
  { id: 'quality', label: 'Veri ve olaylar', title: 'Veri ve olaylar', icon: ShieldCheck },
  { id: 'trace', label: 'Agent adımları', title: 'Agent adımları', icon: ListTree },
  { id: 'summary', label: 'Gün raporu', title: 'Gün raporu', icon: FileText },
] as const
type ViewId = (typeof views)[number]['id']

export default function App() {
  const [meta, setMeta] = useState<Meta | null>(null)
  const [dash, setDash] = useState<Dashboard | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [view, setView] = useState<ViewId>('overview')
  const [hour, setHour] = useState<string | null>(null)
  const [focusPlant, setFocusPlant] = useState<string | null>(null)
  const [sessionId, setSessionId] = useState<string>()
  const [traceKey, setTraceKey] = useState(0)
  const [drafts, setDrafts] = useState<Draft[]>([])
  const [openDraft, setOpenDraft] = useState<Draft | null>(null)
  const [pkgOpen, setPkgOpen] = useState(false)
  const [chatKey, setChatKey] = useState(0)
  const [agentOpen, setAgentOpen] = useState(false)
  const [modeOpen, setModeOpen] = useState(false)
  const [pending, setPending] = useState<string | null>(null)
  const [theme, setTheme] = useState<'dark' | 'light'>(() => (localStorage.getItem('theme') as 'dark' | 'light') ?? 'dark')
  const modeRef = useRef<HTMLDivElement>(null)

  useEffect(() => { document.documentElement.dataset.theme = theme; localStorage.setItem('theme', theme) }, [theme])

  const refreshCases = useCallback(() => api.cases().then(c => setDrafts(c.drafts)), [])
  const loadAll = useCallback(() => {
    Promise.all([api.meta(), api.dashboard()])
      .then(([m, d]) => { setMeta(m); setDash(d); setError(null) })
      .catch(e => setError((e as Error).message))
    void refreshCases()
  }, [refreshCases])
  useEffect(() => { loadAll() }, [loadAll])

  useEffect(() => {
    const close = (e: Event) => {
      if (!modeRef.current) return
      if (e instanceof KeyboardEvent ? e.key === 'Escape' : !modeRef.current.contains(e.target as Node)) setModeOpen(false)
    }
    document.addEventListener('mousedown', close)
    document.addEventListener('keydown', close)
    return () => { document.removeEventListener('mousedown', close); document.removeEventListener('keydown', close) }
  }, [])

  function onPackageActivated() {
    setSessionId(undefined); setChatKey(k => k + 1); setHour(null); setOpenDraft(null); setTraceKey(k => k + 1)
    loadAll()
  }

  async function createDraft(plant: string) {
    const r = await fetch('/api/cases/draft', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ plant }) })
    if (r.ok) { const d = (await r.json()) as Draft; await refreshCases(); setOpenDraft(d) }
  }

  function askAgent(q: string) { setAgentOpen(true); setPending(q) }

  if (error) return <main className="fatal"><h1>Veri yüklenemedi</h1><p className="muted">{error}</p><p>Sunucuyu <code>--data</code> ile geçerli bir veri klasörüyle başlatın.</p></main>
  if (!dash || !meta) return <main className="loading"><div><div className="spin" />Veriler hesaplanıyor…</div></main>

  const urgent = dash.reviews.filter(r => r.priority === 'P1').length
  const modeLabel = meta.agentMode.mode === 'claude' ? meta.agentMode.label : 'Deterministik agent'
  const current = views.find(v => v.id === view)!

  return (
    <div className="shell">
      <nav className="side" aria-label="Ana gezinme">
        <div className="logo">
          <span className="logo-mark"><Zap size={18} /></span>
          <div><b>Filo Masası</b><span>Enerji üretim takibi</span></div>
        </div>
        <div className="nav">
          {views.map(v => (
            <button key={v.id} aria-current={view === v.id ? 'page' : undefined} onClick={() => setView(v.id)} title={v.label}>
              <v.icon size={18} /><span className="label">{v.label}</span>
              {v.id === 'reviews' && urgent > 0 && <span className="badge hot" title={`${urgent} acil`}>{urgent}</span>}
            </button>
          ))}
        </div>
        <div className="side-foot">
          <button className="side-card" onClick={() => setPkgOpen(true)} title={meta.dataPath}>
            <span className="k"><Database size={13} /><span>Veri paketi</span></span>
            <span className="v"><span className="txt">{meta.package.name} · {meta.files.filter(f => f.present).length}/{meta.files.length} dosya</span></span>
          </button>
          <div className={`rel mode-${meta.agentMode.mode}`} ref={modeRef}>
            <button className="side-card" onClick={() => setModeOpen(o => !o)} aria-expanded={modeOpen}>
              <span className="k"><Bot size={13} /><span>Agent</span></span>
              <span className="v"><i className="dot-live" /><span className="txt">{modeLabel}</span></span>
            </button>
            {modeOpen && (
              <div className="popover" role="dialog" aria-label="Agent modu">
                <b>{modeLabel}</b>
                <p className="muted">{meta.agentMode.reason}</p>
                {meta.agentMode.lastLlmError && <p className="err">Son LLM hatası: {meta.agentMode.lastLlmError}</p>}
                <p className="faint">Her iki modda da sayılar aynı, testli hesaplardan gelir.</p>
              </div>
            )}
          </div>
        </div>
      </nav>

      <main className="main">
        <header className="topbar">
          <div>
            <h1>{current.title}</h1>
            <p className="sub">
              {new Date(dash.window.from).toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' })}
              {' · '}{hm(dash.window.from)}–{hm(dash.window.to)} arası · veriler {hm(dash.asOf)} itibarıyla
              {meta.package.asOfOverride && ' (geçmiş görünüm)'}
            </p>
          </div>
          <span className="spacer" />
          <button className="icon-btn" onClick={() => setTheme(t => (t === 'dark' ? 'light' : 'dark'))} aria-label="Temayı değiştir" title="Temayı değiştir">
            {theme === 'dark' ? <Sun size={16} /> : <Moon size={16} />}
          </button>
          {!agentOpen && <button className="btn primary" onClick={() => setAgentOpen(true)}><Bot size={16} />Agent'a sor</button>}
        </header>

        {view === 'overview' && (
          <>
            <DaySummary d={dash} />
            <Kpis d={dash} />
            <div className="overview">
              <FleetChartCard d={dash} hour={hour} setHour={setHour} />
              <PriorityCard reviews={dash.reviews} onOpen={p => { const r = dash.reviews.find(x => x.plant === p); askAgent(r?.category.startsWith('Veri') || r?.category.startsWith('Referans') ? `${p} veri sorunları neler?` : `${p} neden hedefin altında?`) }} />
            </div>
            <PlantGrid d={dash} onPick={p => { setFocusPlant(p); setView('plants') }} />
          </>
        )}
        {view === 'plants' && <PlantsView d={dash} focus={focusPlant} />}
        {view === 'reviews' && <ReviewsView d={dash} drafts={drafts} onOpen={setOpenDraft} onCreate={createDraft} />}
        {view === 'quality' && <QualityView d={dash} />}
        {view === 'trace' && <TraceView sessionId={sessionId} refreshKey={traceKey} />}
        {view === 'summary' && <SummaryView />}
      </main>

      {agentOpen && (
        <ChatPanel
          key={chatKey}
          sessionId={sessionId}
          modeLabel={modeLabel}
          onSession={id => { setSessionId(id); setTraceKey(k => k + 1); void refreshCases() }}
          onDraft={d => setOpenDraft(d)}
          onClose={() => setAgentOpen(false)}
          pending={pending}
          onPendingConsumed={() => setPending(null)}
        />
      )}

      {pkgOpen && (
        <PackageDialog activeId={meta.package.id} currentAsOf={dash.asOf} asOfOverride={meta.package.asOfOverride}
          onClose={() => setPkgOpen(false)} onActivated={onPackageActivated} />
      )}
      {openDraft && (
        <CaseDialog draft={drafts.find(d => d.draftId === openDraft.draftId) ?? openDraft}
          onClose={() => setOpenDraft(null)} onSubmitted={() => void refreshCases()} />
      )}
    </div>
  )
}
