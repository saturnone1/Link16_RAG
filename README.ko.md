# Link16RAG

**한국어** · [English](README.md)

> .NET 9 REST RAG 서비스: 문서 수집, SQLite 기반 검색, 출처 기반(추출형) 답변을 제공합니다.

![.NET](https://img.shields.io/badge/.NET-9-512BD4)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-REST%20API-5C2D91)
![SQLite](https://img.shields.io/badge/store-SQLite-003B57)
![Tests](https://img.shields.io/badge/tests-xUnit-green)

**이 저장소에는 Link 16 표준 문서가 포함되어 있지 않습니다.** 답변은 사용자가 `docs/`에 직접 넣은 적법한 문서 조각에만 근거합니다. MCP 서버는 포함하지 않으며, 필요하면 `/query`, `/ingest`, `/documents`를 호출하는 서버를 별도로 만드십시오.

## 주요 기능

- `.txt`, `.md`, `.csv`, `.json`, `.html`, `.htm`, `.pdf`, `.docx` 로드.
- 크기·겹침을 설정할 수 있는 문단 단위 청킹.
- 기본은 로컬 해시 임베더이며 외부 API를 호출하지 않습니다.
- SQLite 벡터 저장소와 코사인 검색, 답변마다 근거 출처 반환.
- 상태·수집·질의·문서 목록 엔드포인트를 갖춘 snake_case JSON REST API.

## 구조

```mermaid
flowchart LR
  docs[docs/ 파일] --> loader[DocumentLoader] --> chunker[DocumentChunker] --> embed[LocalHashEmbedder]
  embed --> store[(SqliteVectorStore<br/>data/rag.sqlite3)]
  q[POST /query] --> rag[RagService] --> store
  rag --> ans[추출형 답변 + 출처]
  api[Link16Rag.Api<br/>ASP.NET Core] --- rag
```

```text
src/Link16Rag.Core/   로딩, 청킹, 임베딩, SQLite 검색, RAG 서비스
src/Link16Rag.Api/    ASP.NET Core REST API
tests/                청커·임베더·저장소·RAG 서비스 xUnit 테스트
docs/  data/          사용자 문서 / SQLite 인덱스
```

## 빠른 시작

```powershell
dotnet restore
dotnet build
dotnet test
.\run-api.ps1            # http://127.0.0.1:8000  (포트 변경: -Port 8010, CMD는 run-api.cmd)
```

```powershell
# docs/ 색인 후 질의
Invoke-RestMethod -Method Post http://127.0.0.1:8000/ingest -ContentType "application/json" -Body '{"reset":true}'
Invoke-RestMethod -Method Post http://127.0.0.1:8000/query  -ContentType "application/json" -Body '{"question":"What is the core procedure described here?","top_k":5}'
```

| 엔드포인트 | 용도 |
|---|---|
| `GET /health` | 서버 상태, 청크·문서 수 |
| `POST /ingest` | `docs/` 또는 지정 경로의 문서 색인 |
| `POST /query` | 검색 후 추출형 답변과 출처 반환 |
| `GET /documents` | 색인된 문서 목록 |

## 설정

기본값은 `src/Link16Rag.Api/appsettings.json`의 `Rag` 섹션(`DocsDir`, `DataDir`, `DbPath`, `ChunkSize` 1200, `ChunkOverlap` 180, `TopK` 5, `EmbeddingDim` 384, `EmbeddingProvider` `local_hash`)에 있습니다. `Rag__*` 환경 변수로 덮어쓸 수 있고 기존 `RAG_*` 변수도 지원합니다.

## 요구 환경

- .NET 9 SDK
- 실행 스크립트용 Windows PowerShell 또는 CMD(API 자체는 일반 ASP.NET Core)

## 다음 단계

실제 원문에 맞춰 로더·청커·답변 전략·벡터 저장소를 조정하는 방법은 [ADAPTING.md](ADAPTING.md)(영문)를 참고하십시오.

## 보안 참고

군 통신 표준은 기밀·배포 제한·수출 통제 대상일 수 있습니다. 해당 환경에서 보유·처리할 권한이 있는 문서만 `docs/`에 넣으십시오.

## 라이선스

저장소에 라이선스 파일이 없어 기본적으로 모든 권리가 소유자에게 있습니다. 의존성(DocumentFormat.OpenXml, Microsoft.Data.Sqlite, PdfPig)은 각자의 라이선스를 따릅니다.
