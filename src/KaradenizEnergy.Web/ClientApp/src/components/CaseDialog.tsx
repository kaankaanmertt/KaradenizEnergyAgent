import { useEffect, useRef, useState } from 'react'
import { FileText, Send, X } from 'lucide-react'
import { api } from '../api'
import type { Draft, SubmitResult } from '../types'

/**
 * İnsan onay adımı. Gönderim yalnızca: içerik gösterildikten sonra, onaylayan adı girilip
 * onay kutusu işaretlenince yapılır. Sunucu aynı bulgular için ikinci gönderimi reddeder.
 */
export function CaseDialog({ draft, onClose, onSubmitted }: { draft: Draft; onClose: () => void; onSubmitted: () => void }) {
  const ref = useRef<HTMLDialogElement>(null)
  const [name, setName] = useState('')
  const [confirm, setConfirm] = useState(false)
  const [result, setResult] = useState<SubmitResult | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => { ref.current?.showModal() }, [])

  async function submit() {
    setBusy(true)
    try {
      const r = await api.submit(draft.draftId, name, draft.contentHash, confirm)
      setResult(r)
      if (r.outcome === 'Submitted') onSubmitted()
    } catch (e) {
      setResult({ outcome: 'Error', message: (e as Error).message, draft: null, caseId: null })
    } finally {
      setBusy(false)
    }
  }

  const submitted = draft.status === 'Submitted' || result?.outcome === 'Submitted' || result?.outcome === 'Duplicate'
  const Section = ({ title, items }: { title: string; items: string[] }) =>
    items.length === 0 ? null : <section><h3>{title}</h3><ul>{items.map(m => <li key={m}>{m}</li>)}</ul></section>

  return (
    <dialog ref={ref} className="modal" onClose={onClose} aria-labelledby="case-title">
      <header className="modal-head">
        <span className="avatar" style={{ background: 'linear-gradient(140deg, var(--bad), var(--mid))' }}><FileText size={18} /></span>
        <div>
          <h2 id="case-title">{draft.title}</h2>
          <p>Taslak {draft.draftId} · veri as-of {draft.dataAsOf.slice(11, 16)} · {submitted ? 'gönderildi' : 'onay bekliyor'}</p>
        </div>
        <button className="icon-btn" onClick={() => ref.current?.close()} aria-label="Kapat"><X size={16} /></button>
      </header>
      <div className="modal-body">
        <Section title="Ölçülen" items={draft.measured} />
        <Section title="Olası açıklama" items={draft.possibleExplanations} />
        <Section title="Bilinmeyen" items={draft.unknowns} />
        <section>
          <h3>Öncelik dayanağı</h3>
          <ul>{draft.scoreBreakdown.map(m => <li key={m}>{m}</li>)}</ul>
          <p className="refs" style={{ marginTop: '0.4rem' }}>{draft.evidence.join(' · ')}</p>
        </section>

        {!submitted && (
          <form className="stack" onSubmit={e => { e.preventDefault(); void submit() }} style={{ borderTop: '1px solid var(--line)', paddingTop: '1rem' }}>
            <label className="field">Onaylayan<input value={name} onChange={e => setName(e.target.value)} placeholder="Ad Soyad" required /></label>
            <label className="check">
              <input type="checkbox" checked={confirm} onChange={e => setConfirm(e.target.checked)} />
              İçeriği okudum; bu kaydın inceleme sistemine gönderilmesini onaylıyorum.
            </label>
            <div className="actions">
              <button type="button" className="btn ghost" onClick={() => ref.current?.close()}>Vazgeç</button>
              <button type="submit" className="btn primary" disabled={busy || !confirm || !name.trim()}><Send size={15} />Kaydı gönder</button>
            </div>
          </form>
        )}
        {result && <p className={`result r-${result.outcome}`} role="status">{result.message}</p>}
        {submitted && !result && <p className="result r-Duplicate">Bu kayıt {draft.submittedCaseId} numarasıyla gönderildi; tekrar gönderilemez.</p>}
      </div>
    </dialog>
  )
}
