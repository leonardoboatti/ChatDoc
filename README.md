# ChatDoc

[![CI](https://github.com/leonardoboatti/ChatDoc/actions/workflows/ci.yml/badge.svg)](https://github.com/leonardoboatti/ChatDoc/actions/workflows/ci.yml)

Chat com documentos PDF usando **RAG** (Retrieval-Augmented Generation). Você envia PDFs, faz perguntas em linguagem natural e recebe respostas baseadas só no conteúdo dos documentos, com a **citação do arquivo e da página** de onde cada informação saiu.

O provedor de IA é escolhido por configuração: **Ollama** (modelos locais, grátis) ou **OpenAI**, sem mudar código.

<!-- Adicione aqui um print da tela: ![ChatDoc](docs/chatdoc.png) -->

## Funcionalidades

- Upload de vários PDFs, com extração de texto por página.
- Respostas com fontes numeradas `[1]`, `[2]`, mostrando arquivo, página, trecho usado e similaridade.
- Troca entre Ollama e OpenAI por configuração.
- O modelo é instruído a dizer quando a resposta não está nos documentos, em vez de inventar.
- Proteção básica contra *prompt injection*: o conteúdo dos documentos é tratado como dado, não como instrução.
- Tudo sobe com um comando via Docker Compose.

## Arquitetura

```mermaid
flowchart LR
    U[Usuário] --> W[React + TypeScript<br/>Vite / nginx]
    W -->|/api| A[ASP.NET Core<br/>.NET 10]
    A -->|texto e vetores| P[(PostgreSQL<br/>+ pgvector)]
    A -->|chat e embeddings| L{{Microsoft.Extensions.AI}}
    L --> O[Ollama<br/>llama3.2 · nomic-embed-text]
    L --> X[OpenAI<br/>gpt-4.1-mini · text-embedding-3-small]
```

### Como o RAG funciona aqui

**Indexação** (ao enviar um PDF):

1. O texto de cada página é extraído com o PdfPig.
2. O texto é dividido em trechos de até 1.000 caracteres, com 200 de sobreposição. O corte é feito de preferência no fim de um parágrafo ou de uma frase.
3. Cada trecho vira um vetor de 768 dimensões (embedding).
4. Trechos e vetores são gravados no PostgreSQL. O pgvector indexa os vetores com HNSW.

**Pergunta:**

1. A pergunta vira um vetor com o mesmo modelo.
2. O banco devolve os 5 trechos mais parecidos (distância de cosseno).
3. O modelo de chat recebe as instruções, os trechos numerados e a pergunta, e responde citando os números dos trechos.

Vetores de modelos diferentes não são comparáveis. Por isso, cada documento guarda o modelo que gerou os seus vetores, e a busca considera só os documentos do modelo em uso. A tela avisa quando um documento precisa ser reenviado.

## Stack

| Camada | Tecnologias |
|---|---|
| Frontend | React 19, TypeScript, Vite |
| Backend | ASP.NET Core Minimal APIs (.NET 10), Microsoft.Extensions.AI, OllamaSharp, PdfPig |
| Banco | PostgreSQL 17, pgvector, Npgsql |
| IA | Ollama (llama3.2:3b, nomic-embed-text) ou OpenAI |
| Infra | Docker Compose, nginx, GitHub Actions |
| Testes | xUnit, com modelo de IA falso e PostgreSQL real na CI |

## Como rodar

Pré-requisito: [Docker](https://www.docker.com/products/docker-desktop/).

### Com Ollama (local e grátis)

```bash
git clone https://github.com/leonardoboatti/ChatDoc.git
cd ChatDoc
docker compose --profile ollama up -d --build
```

Na primeira execução, os modelos são baixados (cerca de 2,3 GB). Acompanhe com `docker compose logs -f ollama-init`.

Abra **http://localhost:3000** e envie os PDFs da pasta [`exemplos/`](exemplos/). São políticas de uma empresa fictícia. Perguntas para testar:

- Quantos dias por semana posso trabalhar de casa?
- Qual é o limite de reembolso para hospedagem em capitais?
- Quanto tempo tenho para pedir o reembolso de uma despesa?
- Qual é a política de férias? *(não está nos documentos: o modelo deve dizer que não encontrou)*

> Sem GPU, o Ollama roda no processador e cada resposta pode levar de 10 a 60 segundos. Com GPU NVIDIA, descomente o trecho `deploy` do serviço `ollama` no `docker-compose.yml`.

### Com OpenAI

```bash
cp .env.example .env
# no .env: AI_PROVIDER=OpenAI, COMPOSE_PROFILES= (vazio) e OPENAI_API_KEY=sua-chave
docker compose up -d --build
```

A chave fica só no `.env`, que não vai para o Git.

### Desenvolvimento local (sem Docker para API e frontend)

```bash
docker compose --profile ollama up -d db ollama ollama-init   # banco e Ollama

cd src/ChatDoc.Api
dotnet run                                                     # API em http://localhost:5080

cd web
npm install
npm run dev                                                    # tela em http://localhost:5173
```

Para usar a OpenAI no desenvolvimento local, guarde a chave com *user secrets*:

```bash
cd src/ChatDoc.Api
dotnet user-secrets init
dotnet user-secrets set "Ai:OpenAI:ApiKey" "sua-chave"
dotnet run -- --Ai:Provider=OpenAI
```

## API

| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/info` | Provedor e modelos em uso |
| `GET` | `/api/documents` | Lista os documentos indexados |
| `POST` | `/api/documents` | Envia um PDF (`multipart/form-data`, campo `file`, até 20 MB) |
| `DELETE` | `/api/documents/{id}` | Remove o documento e os seus trechos |
| `POST` | `/api/chat` | `{ "question": "..." }` → `{ "answer": "...", "sources": [...] }` |

Exemplos prontos em [`src/ChatDoc.Api/ChatDoc.Api.http`](src/ChatDoc.Api/ChatDoc.Api.http).

## Configuração

As opções ficam em `src/ChatDoc.Api/appsettings.json` e podem ser trocadas por variável de ambiente (ex.: `Ai__Provider=OpenAI`).

| Chave | Padrão | Descrição |
|---|---|---|
| `Ai:Provider` | `Ollama` | `Ollama` ou `OpenAI` |
| `Ai:EmbeddingDimensions` | `768` | Tamanho dos vetores no banco |
| `Ai:Ollama:ChatModel` | `llama3.2:3b` | Modelo de chat do Ollama |
| `Ai:Ollama:EmbeddingModel` | `nomic-embed-text` | Modelo de embeddings do Ollama |
| `Ai:OpenAI:ApiKey` | — | Chave da OpenAI (use variável de ambiente ou user secrets) |
| `Ai:OpenAI:ChatModel` | `gpt-4.1-mini` | Modelo de chat da OpenAI |
| `Ai:OpenAI:EmbeddingModel` | `text-embedding-3-small` | Modelo de embeddings da OpenAI |
| `Rag:ChunkSize` | `1000` | Tamanho máximo do trecho, em caracteres |
| `Rag:ChunkOverlap` | `200` | Sobreposição entre trechos |
| `Rag:TopK` | `5` | Quantos trechos vão para o modelo |
| `Rag:Temperature` | `0.2` | Criatividade da resposta (mais baixo, mais fiel aos trechos) |

## Testes

```bash
dotnet test
```

Os testes usam um gerador de embeddings e um chat falsos, então rodam sem Ollama e sem OpenAI. Eles cobrem a divisão do texto, a leitura de PDF, o fluxo completo de indexar e perguntar e a montagem do prompt.

Os testes do PostgreSQL rodam quando a variável `CHATDOC_TEST_POSTGRES` existe. Atenção: esses testes apagam as tabelas do banco indicado, então use um banco só para testes:

```bash
docker compose up -d db
docker compose exec db psql -U chatdoc -d postgres -c "CREATE DATABASE chatdoc_test"
CHATDOC_TEST_POSTGRES="Host=localhost;Port=5432;Database=chatdoc_test;Username=chatdoc;Password=chatdoc" dotnet test
```

Na CI (GitHub Actions), todos os testes rodam com um PostgreSQL real.

## Decisões técnicas

- **Microsoft.Extensions.AI** em vez de chamar cada SDK direto: o código depende só de `IChatClient` e `IEmbeddingGenerator`, e o provedor é escolhido na inicialização.
- **pgvector** em vez de um banco vetorial separado: documentos, trechos e vetores ficam no mesmo banco, com transação e `ON DELETE CASCADE`.
- **768 dimensões nos dois provedores:** o `nomic-embed-text` gera 768, e a OpenAI aceita reduzir o `text-embedding-3-small` para 768. Assim o mesmo esquema de banco serve para os dois.
- **SQL com parâmetros** em todas as consultas, upload validado por extensão, tamanho e assinatura `%PDF-`, e container da API rodando sem root.

## Próximos passos

- Resposta em *streaming*, mostrando o texto enquanto é gerado.
- Histórico da conversa, para perguntas de continuação.
- OCR para PDFs digitalizados.
- Busca híbrida (palavras-chave + vetores) e *reranking*.
- Autenticação e documentos separados por usuário.
