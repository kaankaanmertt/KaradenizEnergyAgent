import type { AgentAnswer, Dashboard, Draft, Meta, SubmitResult, TraceEvent } from './types'

async function json<T>(res: Response): Promise<T> {
  if (!res.ok && res.status !== 409 && res.status !== 400) {
    const body = await res.text()
    throw new Error(`${res.status} ${res.statusText}: ${body.slice(0, 200)}`)
  }
  return res.json() as Promise<T>
}

export const api = {
  meta: () => fetch('/api/meta').then(r => json<Meta>(r)),
  dashboard: () => fetch('/api/dashboard').then(r => json<Dashboard>(r)),
  chat: (message: string, sessionId?: string) =>
    fetch('/api/chat', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ message, sessionId }),
    }).then(r => json<AgentAnswer>(r)),
  trace: (sessionId: string) => fetch(`/api/sessions/${sessionId}/trace`).then(r => json<TraceEvent[]>(r)),
  cases: () => fetch('/api/cases').then(r => json<{ drafts: Draft[]; outbox: Draft[] }>(r)),
  submit: (draftId: string, approvedBy: string, contentHash: string, confirm: boolean) =>
    fetch(`/api/cases/${draftId}/submit`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ confirm, approvedBy, contentHash }),
    }).then(r => json<SubmitResult>(r)),
  daySummary: () => fetch('/api/report/day-summary').then(r => r.text()),
}

const tr = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 2 })
export const fmt = (v: number | null | undefined, digits = 2) =>
  v == null ? '—' : new Intl.NumberFormat('tr-TR', { maximumFractionDigits: digits }).format(v)
export const signed = (v: number | null | undefined) => (v == null ? '—' : (v > 0 ? '+' : '') + tr.format(v))
export const hm = (iso: string) => iso.slice(11, 16)
export const confidenceLabel: Record<string, string> = { High: 'Yüksek', Medium: 'Orta', Low: 'Düşük', None: 'Değer yok' }
