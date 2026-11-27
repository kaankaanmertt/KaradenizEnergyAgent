import { useEffect, useRef, useState } from 'react'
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

  return (
    <dialog ref={ref} className="case" onClose={onClose} aria-labelledby="case-title">
      <h2 id="case-title">{draft.title}</h2>
      <p className="muted">Taslak {draft.draftId} · veri as-of {draft.dataAsOf.slice(11, 16)} · durum {submitted ? 'gönderildi' : 'taslak'}</p>

      <section>
        <h3>Ölçülen</h3>
        <ul>{draft.measured.map(m => <li key={m}>{m}</li>)}</ul>
      </section>
      {draft.possibleExplanations.length > 0 && (
        <section>
          <h3>Olası açıklama</h3>
          <ul>{draft.possibleExplanations.map(m => <li key={m}>{m}</li>)}</ul>
        </section>
      )}
      <section>
        <h3>Bilinmeyen</h3>
        <ul>{draft.unknowns.map(m => <li key={m}>{m}</li>)}</ul>
      </section>
      <section>
        <h3>Öncelik dayanağı</h3>
        <ul>{draft.scoreBreakdown.map(m => <li key={m}>{m}</li>)}</ul>
        <p className="refs">{draft.evidence.join(' ')}</p>
      </section>

      {!submitted && (
        <form method="dialog" className="approve" onSubmit={e => { e.preventDefault(); void submit() }}>
          <label>
            Onaylayan
            <input value={name} onChange={e => setName(e.target.value)} placeholder="Ad Soyad" required />
          </label>
          <label className="check">
            <input type="checkbox" checked={confirm} onChange={e => setConfirm(e.target.checked)} />
            İçeriği okudum; bu kaydın inceleme sistemine gönderilmesini onaylıyorum.
          </label>
          <div className="actions">
            <button type="button" className="ghost" onClick={() => ref.current?.close()}>Vazgeç</button>
            <button type="submit" disabled={busy || !confirm || !name.trim()}>Kaydı gönder</button>
          </div>
        </form>
      )}

      {result && <p className={`result r-${result.outcome}`} role="status">{result.message}</p>}
      {submitted && !result && <p className="result r-Duplicate">Bu kayıt {draft.submittedCaseId} numarasıyla gönderildi; tekrar gönderilemez.</p>}
      {submitted && (
        <div className="actions"><button type="button" onClick={() => ref.current?.close()}>Kapat</button></div>
      )}
    </dialog>
  )
}
