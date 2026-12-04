export interface ApiInfo {
  provider: string
  chatModel: string
  embeddingModel: string
  embeddingModelId: string
}

export interface DocumentSummary {
  id: string
  fileName: string
  pageCount: number
  chunkCount: number
  embeddingModel: string
  uploadedAt: string
}

export interface SourceReference {
  number: number
  documentId: string
  fileName: string
  pageNumber: number
  excerpt: string
  score: number
}

export interface ChatAnswer {
  answer: string
  sources: SourceReference[]
}

interface ProblemDetails {
  title?: string
  detail?: string
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api${path}`, init)

  if (!response.ok) {
    const problem = (await response.json().catch(() => ({}))) as ProblemDetails
    throw new Error(problem.detail ?? problem.title ?? `Erro ${response.status} ao chamar a API.`)
  }

  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

export const api = {
  info: () => request<ApiInfo>('/info'),

  listDocuments: () => request<DocumentSummary[]>('/documents'),

  uploadDocument: (file: File) => {
    const form = new FormData()
    form.append('file', file)
    return request<DocumentSummary>('/documents', { method: 'POST', body: form })
  },

  deleteDocument: (id: string) => request<void>(`/documents/${id}`, { method: 'DELETE' }),

  ask: (question: string) =>
    request<ChatAnswer>('/chat', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ question }),
    }),
}
