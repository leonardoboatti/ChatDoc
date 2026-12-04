import { useEffect, useRef, useState } from 'react'
import type { FormEvent, KeyboardEvent } from 'react'
import { api } from '../api'
import type { SourceReference } from '../api'

interface Message {
  role: 'user' | 'assistant' | 'error'
  text: string
  sources?: SourceReference[]
}

export function ChatPanel({ hasDocuments }: { hasDocuments: boolean }) {
  const [messages, setMessages] = useState<Message[]>([])
  const [question, setQuestion] = useState('')
  const [loading, setLoading] = useState(false)
  const end = useRef<HTMLDivElement>(null)

  useEffect(() => end.current?.scrollIntoView({ behavior: 'smooth' }), [messages, loading])

  async function send(e?: FormEvent) {
    e?.preventDefault()
    const text = question.trim()
    if (!text || loading) return

    setQuestion('')
    setMessages((m) => [...m, { role: 'user', text }])
    setLoading(true)

    try {
      const answer = await api.ask(text)
      setMessages((m) => [...m, { role: 'assistant', text: answer.answer, sources: answer.sources }])
    } catch (err) {
      setMessages((m) => [...m, { role: 'error', text: (err as Error).message }])
    } finally {
      setLoading(false)
    }
  }

  function onKeyDown(e: KeyboardEvent<HTMLTextAreaElement>) {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault()
      void send()
    }
  }

  return (
    <section className="chat">
      <div className="messages">
        {messages.length === 0 && (
          <div className="empty">
            <h2>Pergunte aos seus documentos</h2>
            <p className="muted">
              {hasDocuments
                ? 'Faça uma pergunta. A resposta cita os trechos dos PDFs usados.'
                : 'Envie um PDF ao lado para começar.'}
            </p>
          </div>
        )}

        {messages.map((m, i) => (
          <div key={i} className={`message ${m.role}`}>
            <p>{m.text}</p>
            {m.sources && m.sources.length > 0 && (
              <details>
                <summary>Fontes ({m.sources.length})</summary>
                <ol>
                  {m.sources.map((s) => (
                    <li key={s.number} value={s.number}>
                      <strong>
                        {s.fileName}, página {s.pageNumber}
                      </strong>
                      <span className="muted"> · similaridade {s.score.toFixed(2)}</span>
                      <blockquote>{s.excerpt}</blockquote>
                    </li>
                  ))}
                </ol>
              </details>
            )}
          </div>
        ))}

        {loading && <div className="message assistant loading">Pensando...</div>}
        <div ref={end} />
      </div>

      <form className="composer" onSubmit={send}>
        <textarea
          value={question}
          onChange={(e) => setQuestion(e.target.value)}
          onKeyDown={onKeyDown}
          placeholder="Ex.: Quantos dias por semana posso trabalhar de casa?"
          maxLength={2000}
          rows={2}
        />
        <button type="submit" disabled={loading || !question.trim()}>
          Enviar
        </button>
      </form>
    </section>
  )
}
