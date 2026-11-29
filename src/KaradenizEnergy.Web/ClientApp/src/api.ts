import type { AgentAnswer, Dashboard, DataPackageInfo, Draft, ImportResult, Insights, Meta, SubmitResult, TraceEvent } from './types'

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
  insights: () => fetch('/api/insights').then(r => json<Insights>(r)),
  packages: () =>
    fetch('/api/packages').then(r => json<{ active: string; asOfOverride: string | null; packages: DataPackageInfo[] }>(r)),
  importPackage: async (files: File[], name: string): Promise<ImportResult> => {
    const form = new FormData()
    files.forEach(f => form.append('files', f, f.name))
    form.append('name', name)
    const r = await fetch('/api/packages/import', { method: 'POST', body: form })
    if (r.status === 422 || r.ok) return r.json() as Promise<ImportResult>
    const body = await r.json().catch(() => ({ error: r.statusText }))
    return { ok: false, package: null, errors: [body.error ?? `${r.status}`], warnings: [], ignored: [] }
  },
  activatePackage: async (packageId: string, asOf: string | null) => {
    const r = await fetch('/api/packages/activate', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ packageId, asOf }),
    })
    if (!r.ok) throw new Error((await r.json().catch(() => ({}))).error ?? r.statusText)
    return r.json() as Promise<{ active: string; asOf: string; plants: number; issues: number }>
  },
}

const tr = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 2 })
export const fmt = (v: number | null | undefined, digits = 2) =>
  v == null ? '—' : new Intl.NumberFormat('tr-TR', { maximumFractionDigits: digits }).format(v)
export const signed = (v: number | null | undefined) => (v == null ? '—' : (v > 0 ? '+' : '') + tr.format(v))
export const hm = (iso: string) => iso.slice(11, 16)
export const confidenceLabel: Record<string, string> = { High: 'Yüksek', Medium: 'Orta', Low: 'Düşük', None: 'Değer yok' }
export const priorityLabel: Record<string, string> = { P1: 'Acil', P2: 'Önemli', P3: 'Düşük' }
export const sourceName: Record<string, string> = { A: 'Telemetri', B: 'Merkezi rapor', E: 'Sayaç' }
export const nextHour = (iso: string) => `${String((Number(hm(iso).slice(0, 2)) + 1) % 24).padStart(2, '0')}:00`
