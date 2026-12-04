import { useRef, useState } from 'react'
import { api } from '../api'
import type { DocumentSummary } from '../api'

interface Props {
  documents: DocumentSummary[]
  currentModelId: string | undefined
  onChanged: () => Promise<void>
}

export function DocumentPanel({ documents, currentModelId, onChanged }: Props) {
  const input = useRef<HTMLInputElement>(null)
  const [uploading, setUploading] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function upload(files: FileList | null) {
    if (!files?.length) return
    setError(null)

    for (const file of Array.from(files)) {
      setUploading(file.name)
      try {
        await api.uploadDocument(file)
      } catch (e) {
        setError(`${file.name}: ${(e as Error).message}`)
      }
    }

    setUploading(null)
    if (input.current) input.current.value = ''
    await onChanged()
  }

  async function remove(document: DocumentSummary) {
    if (!confirm(`Remover "${document.fileName}"?`)) return
    setError(null)
    try {
      await api.deleteDocument(document.id)
      await onChanged()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  return (
    <aside className="documents">
      <h2>Documentos</h2>

      <label className={`upload ${uploading ? 'disabled' : ''}`}>
        <input
          ref={input}
          type="file"
          accept="application/pdf,.pdf"
          multiple
          disabled={uploading !== null}
          onChange={(e) => upload(e.target.files)}
        />
        {uploading ? `Indexando ${uploading}...` : '+ Enviar PDF'}
      </label>

      {error && <p className="error">{error}</p>}

      {documents.length === 0 ? (
        <p className="muted">Nenhum documento enviado ainda.</p>
      ) : (
        <ul>
          {documents.map((d) => (
            <li key={d.id}>
              <div>
                <strong title={d.fileName}>{d.fileName}</strong>
                <span className="muted">
                  {d.pageCount} pág. · {d.chunkCount} trechos
                </span>
                {currentModelId && d.embeddingModel !== currentModelId && (
                  <span className="warning" title={`Indexado com ${d.embeddingModel}`}>
                    Indexado com outro modelo. Envie de novo para usar nas respostas.
                  </span>
                )}
              </div>
              <button className="icon" title="Remover" onClick={() => remove(d)}>
                ×
              </button>
            </li>
          ))}
        </ul>
      )}
    </aside>
  )
}
