# Link16RAG

A REST RAG server on .NET 9 / ASP.NET Core.

**This repository contains no Link 16 standard documentation.** Answers are grounded
solely in whatever authorised document fragments you place in `docs/` yourself.

No MCP server is included. If you want one, build it separately and have it call this
REST API's `/query`, `/ingest` and `/documents`.

## Layout

```text
Link16RAG.sln
src/
  Link16Rag.Core/     # document loading, chunking, embedding, SQLite search, RAG service
  Link16Rag.Api/      # ASP.NET Core REST API
tests/
  Link16Rag.Core.Tests/
docs/                 # put authorised documents here
data/                 # SQLite index lives here
```

## Quick start

```powershell
dotnet restore
dotnet build
dotnet test
.\run-api.ps1
```

From CMD:

```cmd
run-api.cmd
```

Default URL is `http://127.0.0.1:8000`. To use another port:

```powershell
.\run-api.ps1 -Port 8010
```

## Usage

Put documents in `docs/`, then index them:

```powershell
Invoke-RestMethod -Method Post http://127.0.0.1:8000/ingest `
  -ContentType "application/json" `
  -Body '{"reset":true}'
```

Query:

```powershell
Invoke-RestMethod -Method Post http://127.0.0.1:8000/query `
  -ContentType "application/json" `
  -Body '{"question":"What is the core procedure described here?","top_k":5}'
```

## API

| Endpoint | Purpose |
|---|---|
| `GET /health` | Server status, chunk count, document count |
| `POST /ingest` | Index documents from `docs/` or a given path |
| `POST /query` | Retrieve, produce an extractive answer, return sources |
| `GET /documents` | List indexed documents |

Request and response JSON use `snake_case`.

## Configuration

Defaults live in `src/Link16Rag.Api/appsettings.json`:

```json
{
  "Rag": {
    "DocsDir": "docs",
    "DataDir": "data",
    "DbPath": "data/rag.sqlite3",
    "ChunkSize": 1200,
    "ChunkOverlap": 180,
    "TopK": 5,
    "EmbeddingDim": 384,
    "EmbeddingProvider": "local_hash"
  }
}
```

Standard ASP.NET Core environment variables (`Rag__DocsDir`, `Rag__DbPath`, …) work.
For compatibility with the earlier Python implementation, `RAG_DOCS_DIR`, `RAG_DATA_DIR`,
`RAG_DB_PATH`, `RAG_CHUNK_SIZE`, `RAG_CHUNK_OVERLAP`, `RAG_TOP_K`, `RAG_EMBEDDING_DIM`
and `RAG_EMBEDDING_PROVIDER` are also honoured.

## Supported file types

`.txt`, `.md`, `.csv`, `.json`, `.html`, `.htm`, `.pdf`, `.docx`

---

# Adapting this once you have the documents

Today this behaves as a **generic document RAG**. Once you obtain the Link 16 material,
inspect its physical form and logical structure first, then implement only the parts you
actually need — in the order below.

## 1. Assess the documents before ingesting

| Question | How to decide | Where it lands |
|---|---|---|
| Is text extractable? | If you can select and copy characters in the PDF it is a text PDF; otherwise it is scanned | `DocumentLoader` |
| What is the structure? | Chapter/section/clause numbering, table numbers, page numbers, appendices | `DocumentLoader`, `DocumentChunker` |
| What is the natural retrieval unit? | Clause, table, or message / J-series definition | `DocumentChunker` |
| What must a citation show? | Filename alone, or page / section / table number too | `LoadedDocument.Metadata`, `Chunk.Metadata` |
| How much material? | Tens of MB, or hundreds of MB and thousands of chunks | `SqliteVectorStore` |
| How are answers produced? | Return retrieved evidence only, or generate prose with a local / external LLM | `RagService` |

## 2. Make `DocumentLoader` read the source properly

File: `src/Link16Rag.Core/Documents/DocumentLoader.cs` — turns *document file* into
*text + metadata*.

Currently:

- PDF: page text joined with `[page n]` markers
- DOCX: paragraph text flattened to plain text
- HTML / JSON / TXT / MD / CSV: normalised to plain text

Likely additions once you see the documents:

- Add OCR if the PDFs are scanned.
- If tables carry meaning, preserve row/column structure instead of flattening them into
  prose.
- If clause numbers matter, carry `section`, `paragraph`, `page`, `table_id` through as
  metadata.
- If there are appendices, glossaries or message-definition tables, tag them so they are
  distinguishable from body text.

The target metadata shape looks like this. These are **not** values to hardcode — they
are values to extract while reading the document:

```csharp
["source"] = path,
["filename"] = Path.GetFileName(path),
["extension"] = extension,
["page"] = "12",
["section"] = "3.4.2",
["table"] = "Table 5-1"
```

Good metadata is what lets `/query` show *which page and clause of which document* an
answer came from.

Do **not** write the document's contents into the code:

```csharp
metadata["section"] = "3.4";
metadata["section_title"] = "Network Participation Groups";
metadata["page"] = "18";
```

Implement the rule that recognises structure instead:

```csharp
metadata["section"] = detectedSectionNumber;
metadata["section_title"] = detectedSectionTitle;
metadata["page"] = detectedPageNumber;
```

That is, when the PDF parser reports the current page, store it in `page`; when a line
matches a heading pattern such as `3.4 Network Participation Groups`, extract
`section = 3.4` and `section_title = Network Participation Groups`.

## 3. Align `DocumentChunker` with the document's structure

File: `src/Link16Rag.Core/Documents/DocumentChunker.cs` — turns *long text* into
*retrievable chunks*.

Currently: paragraph chunking on blank lines, cut to `ChunkSize` with `ChunkOverlap`.

Likely additions:

- Prefer clause-level chunks where clause numbering is unambiguous.
- Keep a table as a single chunk when tables are what people query.
- If message definitions are the point, keep the message name, number and field
  descriptions inside one chunk.
- Split over-long clauses again along sub-items, tables or paragraphs.

A good chunk:

- contains, on its own, the evidence needed to answer one question
- does not blend unrelated topics
- retains its source metadata
- reads with enough context to be interpretable in isolation

For a document shaped like this:

```text
3.4 Network Participation Groups
3.4.1 ...
Table 3-2 ...
```

carry metadata along these lines — again, detected rather than hardcoded:

```csharp
["section"] = "3.4",
["section_title"] = "Network Participation Groups",
["page"] = "18"
```

The rule itself is roughly:

```csharp
var sectionMatch = SectionHeadingPattern.Match(line);
if (sectionMatch.Success)
{
    currentSection = sectionMatch.Groups["number"].Value;
    currentSectionTitle = sectionMatch.Groups["title"].Value;
}

metadata["section"] = currentSection;
metadata["section_title"] = currentSectionTitle;
metadata["page"] = currentPage.ToString();
```

Start with a simple regex and grow the ruleset as the real heading, table and appendix
patterns reveal themselves.

## 4. Decide the answering strategy in `RagService`

File: `src/Link16Rag.Core/Services/RagService.cs`

The current implementation is extractive — it surfaces retrieved evidence rather than
generating an answer:

```text
question -> embedding -> vector search -> top chunks -> simple answer string
```

Depending on how this is used:

- Pure retrieval service → keep it as is.
- An MCP server or AI agent composes the answer → just improve `sources` quality.
- Prose answers generated here → replace `BuildExtractiveAnswer` with an LLM call.

Recommended order: get `/query`'s `sources` accurate first, then let an MCP server or a
separate agent compose the final answer from them. **If the document release policy is
not settled, do not add external LLM calls.**

## 5. Replace `SqliteVectorStore` when the corpus grows

File: `src/Link16Rag.Core/Storage/SqliteVectorStore.cs`

It stores embeddings as JSON in SQLite and computes cosine similarity by scanning every
chunk at query time.

Fine for prototypes, small corpora, and up to a few thousand chunks. Consider replacing
it when search gets slow, chunk counts climb, several users query concurrently, or you
need filtered search, hybrid search or reranking. Candidates: Qdrant, FAISS, Chroma,
PostgreSQL + pgvector.

Keep the `IVectorStore` interface and `RagService` barely changes.

## 6. Verifying your changes

```powershell
dotnet test
.\run-api.ps1
```

Index, list, query:

```powershell
Invoke-RestMethod -Method Post http://127.0.0.1:8000/ingest `
  -ContentType "application/json" -Body '{"reset":true}'

Invoke-RestMethod http://127.0.0.1:8000/documents

Invoke-RestMethod -Method Post http://127.0.0.1:8000/query `
  -ContentType "application/json" `
  -Body '{"question":"the question you want to check","top_k":5}'
```

Check that:

- `sources[].text` genuinely relates to the question
- `sources[].metadata` carries enough — filename, page, section, table number
- asking the same question several ways surfaces comparable evidence
- evidence is not broken apart by chunks that are too wide or too short

## TODO(Link16 docs)

Once you have the source material, revisit these against its real structure:

- `DocumentLoader` — OCR for scanned PDFs; preserve table, figure, caption, clause and
  page-range metadata
- `DocumentChunker` — chunk by Link 16 clause, table and message instead of generic
  paragraphs
- `SqliteVectorStore` — move to Qdrant / FAISS / Chroma / pgvector as the corpus grows
- `RagService` — attach a policy-permitted local or external LLM for generative answers
- Security and operations — authentication, audit logging, document release policy,
  access separation

The same `TODO(Link16 docs)` markers are left in the code at each of these points.

## Security note

Military communications standards may be classified, distribution-restricted or subject
to export control. Only place documents in `docs/` that you are authorised to hold and
permitted to process in that environment. The default embedding is a local hash embedder
and calls no external API.
