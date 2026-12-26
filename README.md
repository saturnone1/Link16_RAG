# Link16RAG

[한국어](README.ko.md) · **English**

> A .NET 9 REST RAG service: document ingestion, SQLite-backed retrieval and source-grounded (extractive) answers.

![.NET](https://img.shields.io/badge/.NET-9-512BD4)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-REST%20API-5C2D91)
![SQLite](https://img.shields.io/badge/store-SQLite-003B57)
![Tests](https://img.shields.io/badge/tests-xUnit-green)

**This repository contains no Link 16 standard documentation.** Answers are grounded solely in whatever authorised document fragments you place in `docs/` yourself. No MCP server is included; build one separately that calls `/query`, `/ingest` and `/documents`.

## Features

- Loads `.txt`, `.md`, `.csv`, `.json`, `.html`, `.htm`, `.pdf` and `.docx`.
- Paragraph chunking with configurable size and overlap.
- Local hash embedder by default — no external API is called.
- SQLite vector store with cosine search; returns the matching sources with each answer.
- Snake-case JSON REST API with health, ingest, query and document-list endpoints.

## Architecture

```mermaid
flowchart LR
  docs[docs/ files] --> loader[DocumentLoader] --> chunker[DocumentChunker] --> embed[LocalHashEmbedder]
  embed --> store[(SqliteVectorStore<br/>data/rag.sqlite3)]
  q[POST /query] --> rag[RagService] --> store
  rag --> ans[Extractive answer + sources]
  api[Link16Rag.Api<br/>ASP.NET Core] --- rag
```

```text
src/Link16Rag.Core/   loading, chunking, embedding, SQLite search, RAG service
src/Link16Rag.Api/    ASP.NET Core REST API
tests/                xUnit tests for chunker, embedder, store and RAG service
docs/  data/          your documents / the SQLite index
```

## Quick start

```powershell
dotnet restore
dotnet build
dotnet test
.\run-api.ps1            # http://127.0.0.1:8000  (-Port 8010 to change; run-api.cmd for CMD)
```

```powershell
# index docs/ then ask a question
Invoke-RestMethod -Method Post http://127.0.0.1:8000/ingest -ContentType "application/json" -Body '{"reset":true}'
Invoke-RestMethod -Method Post http://127.0.0.1:8000/query  -ContentType "application/json" -Body '{"question":"What is the core procedure described here?","top_k":5}'
```

| Endpoint | Purpose |
|---|---|
| `GET /health` | Server status, chunk and document counts |
| `POST /ingest` | Index documents from `docs/` or a given path |
| `POST /query` | Retrieve, build an extractive answer, return sources |
| `GET /documents` | List indexed documents |

## Configuration

Defaults are in `src/Link16Rag.Api/appsettings.json` (`Rag` section: `DocsDir`, `DataDir`, `DbPath`, `ChunkSize` 1200, `ChunkOverlap` 180, `TopK` 5, `EmbeddingDim` 384, `EmbeddingProvider` `local_hash`). Override with `Rag__*` environment variables; the legacy `RAG_*` variables are also honoured.

## Requirements

- .NET 9 SDK
- Windows PowerShell or CMD for the run scripts (the API itself is plain ASP.NET Core)

## Next steps

How to adapt loader, chunker, answer strategy and vector store to real source documents: [ADAPTING.md](ADAPTING.md).

## Security note

Military communications standards may be classified, distribution-restricted or export-controlled. Only place documents in `docs/` that you are authorised to hold and process in that environment.

## License

No license file is present in this repository, so all rights are reserved by the owner by default. Dependencies (DocumentFormat.OpenXml, Microsoft.Data.Sqlite, PdfPig) keep their own licenses.
