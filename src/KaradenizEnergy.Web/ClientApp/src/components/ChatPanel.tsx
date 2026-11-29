import { useEffect, useRef, useState } from 'react'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { ArrowUp, Bot, ChevronDown, FileText, Maximize2, Minimize2, Sparkles, X } from 'lucide-react'
import { api, confidenceLabel, fmt } from '../api'
import type { AgentAnswer, Draft } from '../types'

interface Turn { question: string; answer?: AgentAnswer; error?: string }

const caseQuestions = [
  '06:00–14:00 arasında saat bazında filo net üretimi ve hedef sapması nedir? Hangi saatler için güvenilir değer verilemez?',
  'Bugün 06:00–14:00 arasında toplam kaç MWh net enerji ürettik? Plana göre durum nedir?',
  '09:00–11:00 arasında net üretim neden düştü? Tesis bazında değerlendir ve kaynakları karşılaştır.',
  'Bugün duran tesis oldu mu?',
  'Hangi tesisler için inceleme kaydı açılmalı? Önceliklendir ve taslak hazırla.',
]
const moreQuestions = ['En çok sapan tesis hangisi?', 'Hangi kaynağa güvenebiliriz?', "09:10'da ne biliyorduk, ne değişti?", "P02 ile P05'i karşılaştır"]

interface Props {
  sessionId: string | undefined
  modeLabel: string
  onSession: (id: string) => void
  onDraft: (d: Draft) => void
  onClose: () => void
  pending: string | null
  onPendingConsumed: () => void
}

export function ChatPanel({ sessionId, modeLabel, onSession, onDraft, onClose, pending, onPendingConsumed }: Props) {
  const [turns, setTurns] = useState<Turn[]>([])
  const [input, setInput] = useState('')
  const [busy, setBusy] = useState(false)
  const [wide, setWide] = useState(false)
  const endRef = useRef<HTMLDivElement>(null)

  useEffect(() => { endRef.current?.scrollIntoView({ behavior: 'smooth', block: 'end' }) }, [turns])
  useEffect(() => { if (pending && !busy) { void ask(pending); onPendingConsumed() } }, [pending]) // eslint-disable-line react-hooks/exhaustive-deps

  async function ask(question: string) {
    const q = question.trim()
    if (!q || busy) return
    setInput('')
    setBusy(true)
    setTurns(t => [...t, { question: q }])
    try {
      const a = await api.chat(q, sessionId)
      onSession(a.sessionId)
      setTurns(t => t.map((x, i) => (i === t.length - 1 ? { ...x, answer: a } : x)))
    } catch (e) {
      setTurns(t => t.map((x, i) => (i === t.length - 1 ? { ...x, error: (e as Error).message } : x)))
    } finally {
      setBusy(false)
    }
  }

  return (
    <aside className={`agent${wide ? ' wide' : ''}`} aria-label="Agent">
      <header className="agent-head">
        <span className="avatar"><Bot size={20} /></span>
        <div>
          <h2>Filo agent'ı</h2>
          <p>{modeLabel} · kayıt gönderemez, taslak hazırlar</p>
        </div>
        <button className="icon-btn" onClick={() => setWide(w => !w)} aria-label={wide ? 'Paneli daralt' : 'Paneli genişlet'} title={wide ? 'Daralt' : 'Genişlet'}>{wide ? <Minimize2 size={15} /> : <Maximize2 size={15} />}</button>
        <button className="icon-btn" onClick={onClose} aria-label="Agent panelini kapat"><X size={16} /></button>
      </header>

      <div className="chat-log" aria-live="polite">
        {turns.length === 0 && (
          <div className="welcome">
            <h3>Ne öğrenmek istersiniz?</h3>
            <p>Bir tesis, saat aralığı ya da filonun tamamı hakkında sorun. Her sayının hangi kaynaktan geldiğini ve ne kadar güvenilir olduğunu gösteririm; emin değilsem söylerim.</p>
            <div className="suggest">
              {caseQuestions.map(s => <button key={s} onClick={() => ask(s)}><Sparkles size={15} />{s}</button>)}
            </div>
            <p className="faint">Diğer örnekler:</p>
            <div className="options">{moreQuestions.map(s => <button key={s} onClick={() => ask(s)}>{s}</button>)}</div>
          </div>
        )}
        {turns.map((t, i) => (
          <article key={i} className="turn">
            <p className="q">{t.question}</p>
            {!t.answer && !t.error && <p className="thinking"><i /><i /><i /> Araçlar sorgulanıyor</p>}
            {t.error && <p className="alert-warn">İstek başarısız: {t.error}. Sunucunun çalıştığını kontrol edip tekrar deneyin.</p>}
            {t.answer && <AnswerView a={t.answer} onPick={ask} onDraft={onDraft} />}
          </article>
        ))}
        <div ref={endRef} />
      </div>

      <div className="composer">
        <form onSubmit={e => { e.preventDefault(); void ask(input) }}>
          <label htmlFor="q" className="sr-only">Soru</label>
          <textarea id="q" rows={1} value={input} placeholder="Bir soru yazın… (ör. peki P02?)"
            onChange={e => setInput(e.target.value)}
            onKeyDown={e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); void ask(input) } }} />
          <button type="submit" className="send" disabled={busy || !input.trim()} aria-label="Gönder"><ArrowUp size={18} /></button>
        </form>
        <p className="hint">Enter: gönder · Shift+Enter: yeni satır · takip soruları önceki soruyu hatırlar</p>
      </div>
    </aside>
  )
}

function AnswerView({ a, onPick, onDraft }: { a: AgentAnswer; onPick: (q: string) => void; onDraft: (d: Draft) => void }) {
  return (
    <div className="a">
      <p className="trail">
        <span className="mode">{a.mode === 'offline' ? 'deterministik' : a.mode}</span>
        {a.toolCalls.length === 0 ? <span>araç çağrısı yok</span> : a.toolCalls.map((c, i) => (
          <span key={i} className={`tool${c.isError ? ' tool-err' : ''}`} title={`${JSON.stringify(c.args)}\n${c.summary}`}>{c.tool}</span>
        ))}
      </p>
      {a.warnings.map((w, i) => <p key={i} className="alert-warn" role="alert">{w}</p>)}
      <div className="md"><ReactMarkdown remarkPlugins={[remarkGfm]}>{a.text}</ReactMarkdown></div>
      {a.clarification && a.clarification.options.length > 0 && (
        <div className="options">{a.clarification.options.map(o => <button key={o} onClick={() => onPick(o)}>{o}</button>)}</div>
      )}
      {a.drafts.length > 0 && (
        <div className="drafts">
          {a.drafts.map(d => <button key={d.draftId} className="draft-pill" onClick={() => onDraft(d)}><FileText size={14} />{d.priority} · {d.plant} taslağını aç</button>)}
        </div>
      )}
      {a.facts.length > 0 && (
        <details className="facts">
          <summary><ChevronDown size={14} />Sayıların kaynağı ve güveni ({a.facts.length})</summary>
          <div className="table-wrap">
            <table className="data">
              <thead><tr><th>Sayı</th><th className="num">Değer</th><th>Kaynak</th><th>Kapsama</th><th>Güven</th></tr></thead>
              <tbody>
                {a.facts.map(f => (
                  <tr key={f.label} title={[f.note, f.refs.join(', ')].filter(Boolean).join(' — ')}>
                    <td>{f.label}</td>
                    <td className="num"><b>{f.value == null ? 'verilemez' : `${fmt(f.value)} ${f.unit}`}</b></td>
                    <td className="muted">{f.sources}</td>
                    <td className="muted">{f.coverage}</td>
                    <td><span className={`chip conf-${f.confidence}`}>{confidenceLabel[f.confidence]}</span></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </details>
      )}
    </div>
  )
}
