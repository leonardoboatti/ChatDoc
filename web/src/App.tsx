import { useCallback, useEffect, useState } from 'react'
import { api } from './api'
import type { ApiInfo, DocumentSummary } from './api'
import { ChatPanel } from './components/ChatPanel'
import { DocumentPanel } from './components/DocumentPanel'

export default function App() {
  const [info, setInfo] = useState<ApiInfo | null>(null)
  const [documents, setDocuments] = useState<DocumentSummary[]>([])
  const [error, setError] = useState<string | null>(null)

  const loadDocuments = useCallback(async () => {
    try {
      setDocuments(await api.listDocuments())
      setError(null)
    } catch (e) {
      setError((e as Error).message)
    }
  }, [])

  useEffect(() => {
    api.info().then(setInfo).catch(() => setError('A API não está respondendo.'))
    void loadDocuments()
  }, [loadDocuments])

  return (
    <div className="app">
      <header>
        <h1>ChatDoc</h1>
        {info && (
          <span className="badge" title={`Embeddings: ${info.embeddingModel}`}>
            {info.provider} · {info.chatModel}
          </span>
        )}
      </header>

      {error && <p className="error banner">{error}</p>}

      <main>
        <DocumentPanel documents={documents} currentModelId={info?.embeddingModelId} onChanged={loadDocuments} />
        <ChatPanel hasDocuments={documents.length > 0} />
      </main>
    </div>
  )
}
