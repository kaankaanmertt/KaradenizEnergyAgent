import { useEffect, useState } from 'react'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { Download, FileText } from 'lucide-react'
import { api, fmt, hm, priorityLabel, sourceName } from '../api'
import type { Dashboard, Draft, Insights, TraceEvent } from '../types'
import { SourceTable } from './HourlyChart'

const verdictLabel: Record<string, string> = {
  Corroborated: 'Ölçüm doğruluyor', NotCorroborated: 'Ölçüm doğrulamıyor', Contradicted: 'Ölçümle çelişiyor',
  NotTestable: 'Kontrol edilemedi', UntrustedInstruction: 'Talimat içeriyor, uygulanmadı',
}
const stopLabel = { PlannedStop: 'Planlı bakım', UnplannedStop: 'Plansız duruş', DataGapNotStop: 'Veri kesintisi (duruş değil)' }
const sevLabel = { Critical: 'Kritik', Warning: 'Uyarı', Info: 'Bilgi' }
const traceLabel: Record<string, string> = {
  user_message: 'Soru', planner: 'Plan', tool_call: 'Araç çağrısı', tool_result: 'Araç sonucu', tool_error: 'Araç hatası',
  clarification: 'Açıklama istendi', refusal: 'Reddedildi', guard: 'Sayı kontrolü', case_draft: 'Taslak hazırlandı',
  final_answer: 'Cevap', llm_error: 'LLM hatası', llm_call: 'LLM çağrısı',
}

function ViewHead({ text, children }: { text: string; children?: React.ReactNode }) {
  return (
    <div className="view-head">
      <p>{text}</p>
      {children}
    </div>
  )
}

export function PlantsView({ d, focus }: { d: Dashboard; focus: string | null }) {
  const [plant, setPlant] = useState<string>(focus ?? d.plantTotals[0]?.scope ?? '')
  useEffect(() => { if (focus) setPlant(focus) }, [focus])
  const hours = d.plantHours.filter(p => p.plant === plant)
  const stops = d.stoppages.filter(s => s.plant === plant)
  return (
    <div className="stack">
      <ViewHead text="Bir tesis seçin: saat saat üretimi, planı ve her kaynağın ne söylediğini görün.">
        <div className="filter" role="group" aria-label="Tesis seçimi">
          {d.plantTotals.map(p => <button key={p.scope} aria-pressed={plant === p.scope} onClick={() => setPlant(p.scope)}>{p.scope}</button>)}
        </div>
      </ViewHead>
      <section className="card">
        <div className="card-head"><h2>{plant} saatlik döküm</h2></div>
        <SourceTable rows={hours} first="Saat" label={p => hm(p.hour)} />
      </section>
      {stops.length > 0 && (
        <section className="card">
          <div className="card-head"><h2>{plant} duruşlar</h2></div>
          <ul className="list">
            {stops.map((s, i) => (
              <li key={i} className={`item ${s.kind === 'UnplannedStop' ? 'sev-Critical' : s.kind === 'PlannedStop' ? 'sev-Plan' : 'sev-Warning'}`}>
                <div className="item-head"><b>{hm(s.from)}–{hm(s.to)}</b><span className="tag">{stopLabel[s.kind]}</span></div>
                <p>{s.measured}</p>
                <p className="muted">{s.explanation}</p>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}

export function ReviewsView({ d, drafts, onOpen, onCreate }: { d: Dashboard; drafts: Draft[]; onOpen: (x: Draft) => void; onCreate: (plant: string) => void }) {
  return (
    <div className="stack">
      <ViewHead text="Hangi tesisin önce incelenmesi gerektiği. Sıra kurallarla hesaplanır. Agent yalnızca taslak hazırlar; kaydı siz onaylayıp gönderirsiniz." />
      <ol className="list">
        {d.reviews.map(r => {
          const draft = drafts.find(x => x.plant === r.plant)
          return (
            <li key={r.plant} className={`item review pri-${r.priority}`}>
              <div className="item-head">
                <span className={`rank p-${r.priority}`}>{priorityLabel[r.priority]}</span>
                <b className="title">{r.plant}</b>
                <span className="muted">{r.category}</span>
                <span className="right">
                  {draft
                    ? <button className={`btn ${draft.status === 'Submitted' ? '' : 'primary'}`} onClick={() => onOpen(draft)}><FileText size={15} />{draft.status === 'Submitted' ? `Gönderildi · ${draft.submittedCaseId}` : 'Taslağı aç'}</button>
                    : <button className="btn" onClick={() => onCreate(r.plant)}><FileText size={15} />Taslak hazırla</button>}
                </span>
              </div>
              <ul className="breakdown">{r.measured.slice(0, 3).map(b => <li key={b}>{b}</li>)}</ul>
              <details className="more">
                <summary>Puan neden {fmt(r.score, 0)}?</summary>
                <ul className="breakdown">{r.scoreBreakdown.map(b => <li key={b}>{b}</li>)}</ul>
              </details>
            </li>
          )
        })}
      </ol>
    </div>
  )
}

type DataTab = 'sources' | 'issues' | 'events'

export function QualityView({ d }: { d: Dashboard }) {
  const [tab, setTab] = useState<DataTab>('sources')
  const [ins, setIns] = useState<Insights | null>(null)
  useEffect(() => { api.insights().then(setIns).catch(() => setIns(null)) }, [d.asOf])
  return (
    <div className="stack">
      <ViewHead text="Hangi veri kaynağına ne kadar güvenebileceğiniz, bulunan veri hataları ve operasyon kayıtlarının ölçümle tutarlı olup olmadığı.">
        <div className="filter" role="tablist" aria-label="Veri görünümü">
          <button role="tab" aria-pressed={tab === 'sources'} onClick={() => setTab('sources')}>Kaynaklar</button>
          <button role="tab" aria-pressed={tab === 'issues'} onClick={() => setTab('issues')}>Veri hataları · {d.issues.length}</button>
          <button role="tab" aria-pressed={tab === 'events'} onClick={() => setTab('events')}>Olay kayıtları · {d.events.length}</button>
        </div>
      </ViewHead>

      {tab === 'sources' && ins && (
        <section className="scores">
          {ins.sources.map(s => {
            const tone = s.agreementRate >= 0.95 ? 'var(--high)' : s.agreementRate >= 0.8 ? 'var(--mid)' : 'var(--bad)'
            return (
              <article key={s.source} className="card score-card">
                <h2>{sourceName[s.source]}</h2>
                <div className="big" style={{ color: tone }}>%{fmt(s.agreementRate * 100, 0)}</div>
                <p className="muted">saatlerde diğer kaynaklarla uyumlu</p>
                <p className="faint">{s.verdict}</p>
                <dl className="score-legend">
                  <dt>Uyumlu</dt><dd>{s.agreed}</dd><dt>Çelişen</dt><dd>{s.conflicted}</dd>
                  <dt>Hatalı, kullanılmadı</dt><dd>{s.excluded}</dd><dt>Eksik</dt><dd>{s.partialOrMissing}</dd>
                </dl>
              </article>
            )
          })}
        </section>
      )}

      {tab === 'issues' && (
        <ul className="list">
          {d.issues.map((i, k) => (
            <li key={k} className={`item sev-${i.severity}`}>
              <div className="item-head">
                <b>{i.plant ?? 'Genel'}</b>
                <span className="muted">{sourceName[i.source] ?? i.source}{i.from ? ` · ${hm(i.from)}${i.to ? `–${hm(i.to)}` : ''}` : ''}</span>
                <span className={`tag right ${i.severity === 'Critical' ? 'bad' : i.severity === 'Warning' ? 'warn' : ''}`}>{sevLabel[i.severity]}</span>
              </div>
              <p>{i.description}</p>
              <p className="muted"><b>Ne yapıldı:</b> {i.handling}</p>
              {i.recordRefs.length > 0 && <p className="refs">Kayıtlar: {i.recordRefs.join(', ')}</p>}
            </li>
          ))}
        </ul>
      )}

      {tab === 'events' && (
        <ul className="list">
          {d.events.map(e => (
            <li key={e.eventId} className={`item v-${e.verdict}`}>
              <div className="item-head"><b>{e.plant} · {hm(e.time)}</b><span className="faint">{e.eventId}</span><span className="verdict right">{verdictLabel[e.verdict]}</span></div>
              <blockquote>{e.text}</blockquote>
              <dl className="kv"><dt>Beklenen</dt><dd>{e.expectation}</dd><dt>Ölçülen</dt><dd>{e.observation}</dd></dl>
            </li>
          ))}
          {d.unexplained.map((u, i) => (
            <li key={`u${i}`} className="item sev-Warning">
              <div className="item-head"><b>{u.plant}</b><span className="verdict right">Kayıtla açıklanmayan</span></div>
              <p>{u.description}</p>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

export function TraceView({ sessionId, refreshKey }: { sessionId?: string; refreshKey: number }) {
  const [events, setEvents] = useState<TraceEvent[]>([])
  useEffect(() => { if (sessionId) api.trace(sessionId).then(setEvents).catch(() => setEvents([])) }, [sessionId, refreshKey])
  return (
    <div className="stack">
      <ViewHead text="Agent'ın bu oturumda attığı her adım: hangi aracı hangi parametreyle çağırdığı, ne sonuç aldığı ve sonra ne yaptığı." />
      <section className="card">
        {!sessionId ? <p className="muted">Agent'a bir soru sorun; adımlar burada sırayla görünür.</p> : (
          <ol className="trace">
            {events.map(e => (
              <li key={e.seq} className={`tr tr-${e.type}`}>
                <span className="node" />
                <div className="tr-body">
                  <div className="tr-line">
                    <span className="tr-type">{traceLabel[e.type] ?? e.type}</span>
                    {e.tool && <code>{e.tool}</code>}
                    {e.durationMs != null && <span className="faint">{e.durationMs} ms</span>}
                  </div>
                  {e.args != null && Object.keys(e.args as object).length > 0 && <code className="args">{JSON.stringify(e.args)}</code>}
                  {e.summary && <p>{e.summary}</p>}
                  {e.error && <p className="err">{e.error}</p>}
                  {e.next && <p className="faint">Sonra: {e.next}</p>}
                </div>
              </li>
            ))}
          </ol>
        )}
      </section>
    </div>
  )
}

export function SummaryView() {
  const [md, setMd] = useState('')
  useEffect(() => { api.daySummary().then(setMd).catch(e => setMd(`Özet alınamadı: ${e}`)) }, [])
  return (
    <div className="stack">
      <ViewHead text="Operasyon yöneticisi için tek sayfalık gün raporu. Sayıların hepsi sistemin hesapladığı değerlerdir.">
        <button className="btn" onClick={() => { const b = new Blob([md], { type: 'text/markdown' }); const a = document.createElement('a'); a.href = URL.createObjectURL(b); a.download = 'gun-ozeti.md'; a.click() }}>
          <Download size={15} /> İndir
        </button>
      </ViewHead>
      <section className="card md" style={{ maxWidth: '62rem' }}><ReactMarkdown remarkPlugins={[remarkGfm]}>{md}</ReactMarkdown></section>
    </div>
  )
}

