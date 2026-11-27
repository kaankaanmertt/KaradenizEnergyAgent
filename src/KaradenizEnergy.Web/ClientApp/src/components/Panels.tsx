import { useEffect, useMemo, useState } from 'react'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { FileText, ShieldAlert } from 'lucide-react'
import { api, confidenceLabel, fmt, hm, signed } from '../api'
import type { Dashboard, Draft, Insights, TraceEvent } from '../types'

const verdictLabel: Record<string, string> = {
  Corroborated: 'Ölçümle destekleniyor', NotCorroborated: 'Ölçümle desteklenmiyor', Contradicted: 'Ölçümle çelişiyor',
  NotTestable: 'Test edilemedi', UntrustedInstruction: 'Talimat içeriyor · uygulanmadı',
}
const stopLabel = { PlannedStop: 'Planlı duruş', UnplannedStop: 'Plansız duruş', DataGapNotStop: 'Veri kesintisi · duruş değil' }
const sevLabel = { Critical: 'Kritik', Warning: 'Uyarı', Info: 'Bilgi' }

function ViewHead({ title, text, children }: { title: string; text: string; children?: React.ReactNode }) {
  return (
    <div className="view-head">
      <div><h2>{title}</h2><p>{text}</p></div>
      {children}
    </div>
  )
}

export function PlantsView({ d, focus }: { d: Dashboard; focus: string | null }) {
  const [plant, setPlant] = useState<string>(focus ?? d.plantTotals[0]?.scope ?? '')
  useEffect(() => { if (focus) setPlant(focus) }, [focus])
  const hours = d.plantHours.filter(p => p.plant === plant)
  const cell = (srcs: typeof hours[number]['sources'], s: string) => {
    const r = srcs.find(x => x.source === s)
    if (!r || r.use === 'Missing') return <td className="src src-Missing num">yok</td>
    return <td className={`src src-${r.use} num`} title={[r.note, r.refs.join(', ')].filter(Boolean).join(' — ')}>
      {fmt(r.valueMw, 3)}{r.use === 'Partial' ? ` (%${Math.round(r.coverage * 100)})` : ''}
    </td>
  }
  return (
    <div className="stack">
      <ViewHead title="Tesisler" text="Her tesisin saatlik uzlaştırılmış değeri, hedefi ve her kaynağın o saatte söylediği değer.">
        <div className="filter" role="group" aria-label="Tesis seçimi">
          {d.plantTotals.map(p => <button key={p.scope} aria-pressed={plant === p.scope} onClick={() => setPlant(p.scope)}>{p.scope}</button>)}
        </div>
      </ViewHead>
      <section className="card">
        <div className="card-head"><h2>{plant} saatlik döküm</h2><p>Kırmızı = çelişiyor · üstü çizili = dışlandı · (%) telemetri kapsaması</p></div>
        <div className="table-wrap">
          <table className="data">
            <thead><tr><th>Saat</th><th className="num">Net</th><th className="num">Hedef</th><th className="num">Sapma</th><th>Güven</th><th className="num">A</th><th className="num">B</th><th className="num">E</th><th>Dayanak</th></tr></thead>
            <tbody>
              {hours.map(h => (
                <tr key={h.hour}>
                  <th scope="row">{hm(h.hour)}</th>
                  <td className="num"><b>{fmt(h.valueMw)}</b></td>
                  <td className="num">{fmt(h.targetMw)}</td>
                  <td className="num" data-neg={(h.deviationMw ?? 0) < 0}>{signed(h.deviationMw)}</td>
                  <td><span className={`chip conf-${h.confidence}`}>{confidenceLabel[h.confidence]}</span></td>
                  {cell(h.sources, 'A')}{cell(h.sources, 'B')}{cell(h.sources, 'E')}
                  <td className="basis">{h.basis}{h.notes.length > 0 && <span className="faint"> {h.notes.join(' ')}</span>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>
      <section className="card">
        <div className="card-head"><h2>Duruşlar ve duruş gibi görünenler</h2><p>Duruş ölçümle tanımlanır; telemetri boşluğu tek başına duruş değildir.</p></div>
        <ul className="list">
          {d.stoppages.map((s, i) => (
            <li key={i} className={`item ${s.kind === 'UnplannedStop' ? 'sev-Critical' : s.kind === 'PlannedStop' ? '' : 'sev-Warning'}`}
              style={s.kind === 'PlannedStop' ? { ['--accent' as string]: 'var(--plan)' } : undefined}>
              <div className="item-head"><b>{s.plant} · {hm(s.from)}–{hm(s.to)}</b><span className="tag plan">{stopLabel[s.kind]}</span>
                <span className={`chip conf-${s.confidence} right`}>{confidenceLabel[s.confidence]}</span></div>
              <p>{s.measured}</p>
              <p className="muted">{s.explanation}</p>
              <p className="faint">Bilinmeyen: {s.unknown}</p>
            </li>
          ))}
        </ul>
      </section>
    </div>
  )
}

export function ReviewsView({ d, drafts, onOpen, onCreate }: { d: Dashboard; drafts: Draft[]; onOpen: (x: Draft) => void; onCreate: (plant: string) => void }) {
  const max = Math.max(...d.reviews.map(r => r.score), 1)
  return (
    <div className="stack">
      <ViewHead title="İnceleme kayıtları" text="Öncelik deterministik puandır; LLM ya da olay metni sırayı değiştiremez. Agent yalnızca taslak hazırlar, gönderim sizin onayınızla yapılır." />
      <ol className="list">
        {d.reviews.map(r => {
          const draft = drafts.find(x => x.plant === r.plant)
          return (
            <li key={r.plant} className={`item review pri-${r.priority}`}>
              <div className="item-head">
                <span className="pri">{r.priority}</span>
                <b style={{ fontSize: 'var(--s1)' }}>{r.plant}</b>
                <span className="muted">{r.category}</span>
                <span className="right faint">puan <b style={{ color: 'var(--text)' }}>{fmt(r.score, 1)}</b></span>
              </div>
              <div className="meter"><i style={{ width: `${(r.score / max) * 100}%` }} /></div>
              <div className="two">
                <div>
                  <p className="faint" style={{ marginBottom: '0.2rem' }}>Puan dökümü</p>
                  <ul className="breakdown">{r.scoreBreakdown.map(b => <li key={b}>{b}</li>)}</ul>
                </div>
                <div>
                  <p className="faint" style={{ marginBottom: '0.2rem' }}>Ölçülen</p>
                  <ul className="breakdown">{r.measured.slice(0, 3).map(b => <li key={b}>{b}</li>)}</ul>
                </div>
              </div>
              <div className="actions" style={{ justifyContent: 'flex-start' }}>
                {draft
                  ? <button className={`btn ${draft.status === 'Submitted' ? '' : 'primary'}`} onClick={() => onOpen(draft)}><FileText size={15} />{draft.status === 'Submitted' ? `Gönderildi · ${draft.submittedCaseId}` : 'Taslağı aç'}</button>
                  : <button className="btn" onClick={() => onCreate(r.plant)}><FileText size={15} />Taslak hazırla</button>}
              </div>
            </li>
          )
        })}
      </ol>
    </div>
  )
}

export function QualityView({ d }: { d: Dashboard }) {
  const [ins, setIns] = useState<Insights | null>(null)
  const [sev, setSev] = useState<'all' | 'Critical' | 'Warning'>('all')
  useEffect(() => { api.insights().then(setIns).catch(() => setIns(null)) }, [d.asOf])
  const list = d.issues.filter(i => sev === 'all' || i.severity === sev)
  const srcName: Record<string, string> = { A: 'Telemetri', B: 'Merkezi rapor', E: 'İhracat sayacı' }
  return (
    <div className="stack">
      <ViewHead title="Veri kalitesi" text="Kaynak güvenilirlik karnesi ve tespit edilen her sorunun politika gereği nasıl ele alındığı." />
      {ins && (
        <section className="scores">
          {ins.sources.map(s => {
            const pct = (x: number) => `${(x / Math.max(s.plantHours, 1)) * 100}%`
            const tone = s.agreementRate >= 0.95 ? 'var(--high)' : s.agreementRate >= 0.8 ? 'var(--mid)' : 'var(--bad)'
            return (
              <article key={s.source} className="card score-card">
                <div className="card-head" style={{ marginBottom: 0 }}><h2>{s.source} · {srcName[s.source]}</h2><span className="tag" style={{ color: tone }}>{s.verdict}</span></div>
                <div className="big" style={{ color: tone }}>%{fmt(s.agreementRate * 100, 1)}</div>
                <p className="faint">tesis-saatlerde uzlaştırılmış değerle uyum</p>
                <div className="stackbar" aria-hidden>
                  <i className="a" style={{ width: pct(s.agreed) }} /><i className="c" style={{ width: pct(s.conflicted) }} />
                  <i className="x" style={{ width: pct(s.excluded) }} /><i className="m" style={{ width: pct(s.partialOrMissing) }} />
                </div>
                <div className="score-legend">
                  <span>Uyumlu</span><b>{s.agreed}</b><span>Çelişen</span><b>{s.conflicted}</b>
                  <span>Dışlanan</span><b>{s.excluded}</b><span>Eksik / kısmi</span><b>{s.partialOrMissing}</b>
                </div>
                {s.worstPlants.length > 0 && <p className="faint">En çok sorun: {s.worstPlants.join(', ')}</p>}
              </article>
            )
          })}
        </section>
      )}
      <section className="card">
        <div className="card-head">
          <h2><ShieldAlert size={18} /> Tespit edilen sorunlar</h2>
          <div className="filter" role="group" aria-label="Önem filtresi">
            {(['all', 'Critical', 'Warning'] as const).map(s => (
              <button key={s} aria-pressed={sev === s} onClick={() => setSev(s)}>
                {s === 'all' ? `Tümü · ${d.issues.length}` : `${sevLabel[s]} · ${d.issues.filter(i => i.severity === s).length}`}
              </button>
            ))}
          </div>
        </div>
        <ul className="list">
          {list.map((i, k) => (
            <li key={k} className={`item sev-${i.severity}`}>
              <div className="item-head"><code>{i.code}</code><span className="muted">{i.source}{i.plant ? ` · ${i.plant}` : ''}</span>
                {i.from && <span className="faint">{hm(i.from)}{i.to ? `–${hm(i.to)}` : ''}</span>}
                <span className={`tag right ${i.severity === 'Critical' ? 'bad' : i.severity === 'Warning' ? 'warn' : ''}`}>{sevLabel[i.severity]}</span></div>
              <p>{i.description}</p>
              <p className="muted"><b>Politika:</b> {i.handling}</p>
              {i.recordRefs.length > 0 && <p className="refs">{i.recordRefs.join(' · ')}</p>}
            </li>
          ))}
        </ul>
      </section>
    </div>
  )
}

export function EventsView({ d }: { d: Dashboard }) {
  const counts = useMemo(() => d.events.reduce<Record<string, number>>((m, e) => ({ ...m, [e.verdict]: (m[e.verdict] ?? 0) + 1 }), {}), [d.events])
  return (
    <div className="stack">
      <ViewHead title="Olay ↔ ölçüm" text="Her operasyon kaydı için ölçümde ne görmemiz gerektiği tanımlanır ve uzlaştırılmış veriyle karşılaştırılır. Kayıt metni veridir; içindeki talimatlar uygulanmaz.">
        <div className="tags">
          {Object.entries(counts).map(([k, v]) => <span key={k} className={`tag ${k === 'Corroborated' ? 'ok' : k === 'Contradicted' || k === 'UntrustedInstruction' ? 'bad' : 'warn'}`}>{verdictLabel[k]} · {v}</span>)}
        </div>
      </ViewHead>
      <ul className="list">
        {d.events.map(e => (
          <li key={e.eventId} className={`item v-${e.verdict}`}>
            <div className="item-head"><b>{e.eventId}</b><span className="muted">{e.plant} · {hm(e.time)}</span><span className="faint">{e.category}</span><span className="verdict right">{verdictLabel[e.verdict]}</span></div>
            <blockquote>{e.text}</blockquote>
            <dl className="kv"><dt>Beklenti</dt><dd>{e.expectation}</dd><dt>Gözlem</dt><dd>{e.observation}</dd></dl>
          </li>
        ))}
      </ul>
      {d.unexplained.length > 0 && (
        <section className="card">
          <div className="card-head"><h2>Olay kaydıyla açıklanmayan anomaliler</h2></div>
          <ul className="list">{d.unexplained.map((u, i) => <li key={i} className="item sev-Warning"><div className="item-head"><b>{u.plant}</b><code>{u.code}</code></div><p>{u.description}</p></li>)}</ul>
        </section>
      )}
    </div>
  )
}

export function TraceView({ sessionId, refreshKey }: { sessionId?: string; refreshKey: number }) {
  const [events, setEvents] = useState<TraceEvent[]>([])
  useEffect(() => { if (sessionId) api.trace(sessionId).then(setEvents).catch(() => setEvents([])) }, [sessionId, refreshKey])
  return (
    <div className="stack">
      <ViewHead title="Trace" text="Agent'ın bu oturumdaki her adımı: soru, planlama, araç çağrısı ve parametreleri, sonuç özeti, hata, sonraki adım. Model düşünce zinciri kaydedilmez." />
      <section className="card">
        {!sessionId ? <p className="muted">Agent'a bir soru sorduğunuzda adımlar burada sırayla görünür.</p> : (
          <ol className="trace">
            {events.map(e => (
              <li key={e.seq} className={`tr tr-${e.type}`}>
                <span className="node" />
                <div className="tr-body">
                  <div className="tr-line">
                    <span className="faint">{e.turn}.{e.seq}</span><span className="tr-type">{e.type}</span>
                    {e.tool && <code>{e.tool}</code>}
                    {e.args != null && Object.keys(e.args as object).length > 0 && <code className="args">{JSON.stringify(e.args)}</code>}
                    {e.durationMs != null && <span className="faint">{e.durationMs} ms</span>}
                  </div>
                  {e.summary && <p>{e.summary}</p>}
                  {e.error && <p className="err">{e.error}</p>}
                  {e.next && <p className="faint">Sonraki: {e.next}</p>}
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
      <ViewHead title="Gün özeti" text="Operasyon yöneticisi için tek sayfa. Tüm sayılar sistemin deterministik çıktısından üretilir.">
        <button className="btn" onClick={() => { const b = new Blob([md], { type: 'text/markdown' }); const a = document.createElement('a'); a.href = URL.createObjectURL(b); a.download = 'gun-ozeti.md'; a.click() }}>
          <FileText size={15} /> Markdown indir
        </button>
      </ViewHead>
      <section className="card md" style={{ maxWidth: '62rem' }}><ReactMarkdown remarkPlugins={[remarkGfm]}>{md}</ReactMarkdown></section>
    </div>
  )
}
