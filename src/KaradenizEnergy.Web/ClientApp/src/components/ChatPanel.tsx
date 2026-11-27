import { useEffect, useRef, useState } from 'react'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { api, confidenceLabel, fmt } from '../api'
import type { AgentAnswer, Draft } from '../types'

interface Turn { question: string; answer?: AgentAnswer; error?: string }

const starters = [
  '06:00–14:00 arasında saat bazında filo net üretimi ve hedef sapması nedir? Hangi saatler için güvenilir değer verilemez?',
  'Bugün 06:00–14:00 arasında toplam kaç MWh net enerji ürettik? Plana göre durum nedir?',
  '09:00–11:00 arasında net üretim neden düştü? Tesis bazında değerlendir ve kaynakları karşılaştır.',
  'Bugün duran tesis oldu mu?',
  'Hangi tesisler için inceleme kaydı açılmalı? Önceliklendir ve taslak hazırla.',
]

interface Props {
  sessionId: string | undefined
  onSession: (id: string) => void
  onDraft: (d: Draft) => void
}

export function ChatPanel({ sessionId, onSession, onDraft }: Props) {
  const [turns, setTurns] = useState<Turn[]>([])
  const [input, setInput] = useState('')
  const [busy, setBusy] = useState(false)
  const endRef = useRef<HTMLDivElement>(null)

  useEffect(() => { endRef.current?.scrollIntoView({ behavior: 'smooth', block: 'end' }) }, [turns])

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
    <section className="chat" aria-label="Agent ile konuşma">
      <header className="chat-head">
        <h2>Agent'a sorun</h2>
        <p>Sayılar deterministik hesaptan gelir. Agent kayıt gönderemez, yalnızca taslak hazırlar.</p>
      </header>

      <div className="chat-log" aria-live="polite">
        {turns.length === 0 && (
          <div className="starters">
            <p>Case sorularıyla başlayabilirsiniz:</p>
            {starters.map(s => (
              <button key={s} className="starter" onClick={() => ask(s)}>{s}</button>
            ))}
          </div>
        )}
        {turns.map((t, i) => (
          <article key={i} className="turn">
            <p className="q">{t.question}</p>
            {!t.answer && !t.error && <p className="thinking">Araçlar sorgulanıyor…</p>}
            {t.error && <p className="err">İstek başarısız: {t.error}. Sunucunun çalıştığını kontrol edip tekrar deneyin.</p>}
            {t.answer && <AnswerView a={t.answer} onPick={ask} onDraft={onDraft} />}
          </article>
        ))}
        <div ref={endRef} />
      </div>

      <form className="chat-input" onSubmit={e => { e.preventDefault(); void ask(input) }}>
        <label htmlFor="q" className="sr-only">Soru</label>
        <textarea
          id="q"
          rows={2}
          value={input}
          placeholder="Örn. peki P02? · 12:00–13:00 kaynakları karşılaştır · veri sorunları neler?"
          onChange={e => setInput(e.target.value)}
          onKeyDown={e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); void ask(input) } }}
        />
        <button type="submit" disabled={busy || !input.trim()}>{busy ? 'Bekleyin' : 'Sor'}</button>
      </form>
    </section>
  )
}

function AnswerView({ a, onPick, onDraft }: { a: AgentAnswer; onPick: (q: string) => void; onDraft: (d: Draft) => void }) {
  return (
    <div className="answer">
      <p className="trail">
        <span className="mode">{a.mode}</span>
        {a.toolCalls.length === 0 ? 'araç çağrısı yok' : a.toolCalls.map((c, i) => (
          <span key={i} className={`tool${c.isError ? ' tool-err' : ''}`} title={`${JSON.stringify(c.args)}\n${c.summary}`}>{c.tool}</span>
        ))}
      </p>
      {a.warnings.map((w, i) => <p key={i} className="warn" role="alert">{w}</p>)}
      <div className="md"><ReactMarkdown remarkPlugins={[remarkGfm]}>{a.text}</ReactMarkdown></div>
      {a.clarification && a.clarification.options.length > 0 && (
        <div className="options">
          {a.clarification.options.map(o => <button key={o} onClick={() => onPick(o)}>{o}</button>)}
        </div>
      )}
      {a.drafts.length > 0 && (
        <div className="drafts">
          {a.drafts.map(d => (
            <button key={d.draftId} className="draft-pill" onClick={() => onDraft(d)}>
              <b>{d.priority}</b> {d.plant} taslağını aç
            </button>
          ))}
        </div>
      )}
      {a.facts.length > 0 && (
        <details className="facts">
          <summary>{a.facts.length} sayının kaynağı, kapsaması ve güveni</summary>
          <table className="data">
            <thead><tr><th>Sayı</th><th>Değer</th><th>Kaynak</th><th>Kapsama</th><th>Güven</th></tr></thead>
            <tbody>
              {a.facts.map(f => (
                <tr key={f.label} title={[f.note, f.refs.join(', ')].filter(Boolean).join(' — ')}>
                  <td>{f.label}</td>
                  <td className="num">{f.value == null ? 'verilemez' : `${fmt(f.value)} ${f.unit}`}</td>
                  <td>{f.sources}</td>
                  <td>{f.coverage}</td>
                  <td><span className={`chip conf-${f.confidence}`}>{confidenceLabel[f.confidence]}</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        </details>
      )}
    </div>
  )
}
