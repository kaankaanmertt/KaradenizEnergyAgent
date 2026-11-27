import { useEffect, useRef, useState } from 'react'
import { Clock, Database, UploadCloud, X } from 'lucide-react'
import { api } from '../api'
import type { DataPackageInfo, ImportResult } from '../types'

interface Props {
  activeId: string
  /** Etkin paketin varsayılan as-of'u (ör. 2026-11-26T14:02:00+03:00); saat dilimi buradan alınır. */
  currentAsOf: string
  asOfOverride: string | null
  onClose: () => void
  onActivated: () => void
}

const sourceName: Record<string, string> = {
  Telemetry: 'Telemetri (A)', CentralReport: 'Merkezi rapor (B)', Reference: 'Tesis referansı (C)',
  Plan: 'Plan (C)', Events: 'Olay kayıtları (D)', Meter: 'Sayaç (E)',
}

/**
 * Veri paketi seçimi ve içe aktarma. Yüklenen dosyalar sunucuda şemaya göre doğrulanır ve ayrı bir
 * klasöre kopyalanır; mevcut paketler ve orijinal dosyalar değişmez.
 */
export function PackageDialog({ activeId, currentAsOf, asOfOverride, onClose, onActivated }: Props) {
  const ref = useRef<HTMLDialogElement>(null)
  const [packages, setPackages] = useState<DataPackageInfo[]>([])
  const [selected, setSelected] = useState(activeId)
  const [useDefaultAsOf, setUseDefaultAsOf] = useState(asOfOverride == null)
  const [asOf, setAsOf] = useState((asOfOverride ?? currentAsOf).slice(0, 16))
  const [files, setFiles] = useState<File[]>([])
  const [name, setName] = useState('')
  const [result, setResult] = useState<ImportResult | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [dragOver, setDragOver] = useState(false)

  const offset = currentAsOf.slice(-6) // "+03:00"

  const load = () => api.packages().then(p => setPackages(p.packages)).catch(e => setError(String(e)))
  useEffect(() => { ref.current?.showModal(); void load() }, [])

  function pick(list: FileList | null) {
    if (!list) return
    setFiles(Array.from(list).filter(f => /\.(csv|zip)$/i.test(f.name)))
    setResult(null)
  }

  async function doImport() {
    setBusy(true); setError(null)
    try {
      const r = await api.importPackage(files, name)
      setResult(r)
      if (r.ok && r.package) { await load(); setSelected(r.package.id); setFiles([]); setName('') }
    } catch (e) { setError((e as Error).message) } finally { setBusy(false) }
  }

  async function activate() {
    setBusy(true); setError(null)
    try {
      await api.activatePackage(selected, useDefaultAsOf ? null : `${asOf}:00${offset}`)
      onActivated()
      ref.current?.close()
    } catch (e) { setError((e as Error).message) } finally { setBusy(false) }
  }

  const changesPackage = selected !== activeId

  return (
    <dialog ref={ref} className="modal" onClose={onClose} aria-labelledby="pkg-title">
      <header className="modal-head">
        <span className="avatar" style={{ background: "linear-gradient(140deg, var(--high), var(--plan))" }}><Database size={18} /></span>
        <div>
          <h2 id="pkg-title">Veri paketi</h2>
          <p>Analiz seçilen paketteki altı kaynak dosyadan yapılır. Orijinal dosyalar hiçbir zaman değiştirilmez.</p>
        </div>
        <button className="icon-btn" onClick={() => ref.current?.close()} aria-label="Kapat"><X size={16} /></button>
      </header>
      <div className="modal-body">
        <section>
          <h3>Paketler</h3>
          <ul className="pkg-list" role="radiogroup" aria-label="Paket seçimi">
            {packages.map(p => (
              <li key={p.id}>
                <label className={`pkg-item${p.id === selected ? " is-selected" : ""}`}>
                  <input type="radio" name="pkg" aria-label={p.name} checked={p.id === selected} onChange={() => setSelected(p.id)} />
                  <span className="pkg-name">{p.name}</span>
                  {p.id === activeId ? <span className="tag ok">kullanımda</span> : <span />}
                  <span className="muted">{p.origin} · {p.files.length}/6 kaynak · {p.files.reduce((s, f) => s + f.rows, 0)} satır</span>
                  <span />
                  {p.files.length < 6 && (
                    <span className="pkg-missing">
                      Eksik: {Object.keys(sourceName).filter(s => !p.files.some(f => f.source === s)).map(s => sourceName[s]).join(", ")}
                    </span>
                  )}
                </label>
              </li>
            ))}
          </ul>
        </section>

        <section className="stack" style={{ gap: "0.6rem" }}>
          <h3 style={{ marginBottom: 0 }}><Clock size={15} style={{ verticalAlign: "-2px" }} /> Bilgi anı (as-of)</h3>
          <label className="check">
            <input type="checkbox" checked={useDefaultAsOf} onChange={e => setUseDefaultAsOf(e.target.checked)} />
            Paketin son verisi (telemetrinin merkeze en son ulaştığı an)
          </label>
          {!useDefaultAsOf && (
            <label className="field">
              Bu ana kadar ulaşmış veriyle analiz et ({offset})
              <input type="datetime-local" value={asOf} onChange={e => setAsOf(e.target.value)} style={{ maxWidth: "18rem" }} />
            </label>
          )}
        </section>

        <div className="actions">
          {changesPackage && <span className="faint" style={{ marginRight: "auto", alignSelf: "center" }}>Paket değişince sohbet ve taslaklar kapanır.</span>}
          <button type="button" className="btn ghost" onClick={() => ref.current?.close()}>Kapat</button>
          <button type="button" className="btn primary" onClick={activate} disabled={busy}>
            {changesPackage ? "Bu paketi kullan" : "As-of ayarını uygula"}
          </button>
        </div>

        <section className="stack" style={{ borderTop: "1px solid var(--line)", paddingTop: "1rem", gap: "0.7rem" }}>
          <h3 style={{ marginBottom: 0 }}>Yeni paket içe aktar</h3>
          <div
            className={`drop${dragOver ? " is-over" : ""}`}
            onDragOver={e => { e.preventDefault(); setDragOver(true) }}
            onDragLeave={() => setDragOver(false)}
            onDrop={e => { e.preventDefault(); setDragOver(false); pick(e.dataTransfer.files) }}
          >
            <UploadCloud size={30} />
            <p><b>CSV dosyalarını ya da tek bir .zip dosyasını buraya bırakın</b></p>
            <p className="muted">Dosya adı önemli değil; tür başlık satırından tanınır. Tesis referansı zorunlu.</p>
            <label className="btn file-btn">
              Dosya seç
              <input type="file" multiple accept=".csv,.zip" onChange={e => pick(e.target.files)} />
            </label>
          </div>
          {files.length > 0 && (
            <>
              <div className="tags">{files.map(f => <span key={f.name} className="tag">{f.name} · {Math.ceil(f.size / 1024)} KB</span>)}</div>
              <label className="field">
                Paket adı
                <input value={name} onChange={e => setName(e.target.value)} placeholder="ör. 27.11 sabah vardiyası" maxLength={80} />
              </label>
              <div className="actions">
                <button type="button" className="btn primary" onClick={doImport} disabled={busy}><UploadCloud size={15} />{busy ? "Doğrulanıyor" : "Doğrula ve içe aktar"}</button>
              </div>
            </>
          )}
          {result && (
            <div className={`import-result ${result.ok ? "ok" : "bad"}`} role="status">
              <p><b>{result.ok ? `İçe aktarıldı: ${result.package?.name}. Kullanmak için yukarıdan seçip "Bu paketi kullan"a basın.` : "İçe aktarılmadı. Aşağıdaki sorunları düzeltip tekrar deneyin."}</b></p>
              {result.errors.length > 0 && <ul>{result.errors.map(e => <li key={e} className="err">{e}</li>)}</ul>}
              {result.warnings.length > 0 && <ul>{result.warnings.map(w => <li key={w}>{w}</li>)}</ul>}
              {result.ignored.length > 0 && <p className="muted">Yok sayılan dosyalar: {result.ignored.join(", ")}</p>}
            </div>
          )}
        </section>
        {error && <p className="result r-Error" role="alert">{error}</p>}
      </div>
    </dialog>
  )
}
