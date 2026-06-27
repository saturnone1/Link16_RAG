# Link16RAG

.NET 9 ASP.NET Core 기반 REST RAG 서버입니다. 현재 저장소에는 Link 16 표준 문서 내용이 포함되어 있지 않으며, 답변은 사용자가 `docs/`에 넣은 권한 있는 문서 조각만 근거로 반환합니다.

MCP 서버는 이 프로젝트에 포함하지 않습니다. 나중에 별도 MCP 서버를 만들고 이 REST API의 `/query`, `/ingest`, `/documents`를 호출하는 구조로 연결하면 됩니다.

## 구조

```text
Link16RAG.sln
src/
  Link16Rag.Core/     # 문서 로딩, 청킹, 임베딩, SQLite 검색, RAG 서비스
  Link16Rag.Api/      # ASP.NET Core REST API
tests/
  Link16Rag.Core.Tests/
docs/                 # 권한 있는 문서 입력 위치
data/                 # SQLite index 저장 위치
```

## 빠른 시작

```powershell
dotnet restore
dotnet build
dotnet test
.\run-api.ps1
```

CMD에서 실행하려면:

```cmd
run-api.cmd
```

기본 URL은 `http://127.0.0.1:8000`입니다. 다른 포트를 쓰려면:

```powershell
.\run-api.ps1 -Port 8010
```

## 사용법

문서를 `docs/`에 넣은 뒤 색인합니다.

```powershell
Invoke-RestMethod -Method Post http://127.0.0.1:8000/ingest `
  -ContentType "application/json" `
  -Body '{"reset":true}'
```

질의합니다.

```powershell
Invoke-RestMethod -Method Post http://127.0.0.1:8000/query `
  -ContentType "application/json" `
  -Body '{"question":"이 문서에서 설명하는 핵심 절차는?","top_k":5}'
```

## API

- `GET /health`: 서버 상태, chunk 수, document 수 반환
- `POST /ingest`: `docs/` 또는 지정 경로의 문서 색인
- `POST /query`: 질문 기반 검색, 추출형 답변, sources 반환
- `GET /documents`: 색인된 문서 목록 반환

요청/응답 JSON은 `snake_case`를 사용합니다.

## 설정

기본 설정은 `src/Link16Rag.Api/appsettings.json`에 있습니다.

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

ASP.NET Core 환경변수 형식인 `Rag__DocsDir`, `Rag__DbPath` 등을 사용할 수 있습니다. 기존 Python 설정과 호환되도록 `RAG_DOCS_DIR`, `RAG_DATA_DIR`, `RAG_DB_PATH`, `RAG_CHUNK_SIZE`, `RAG_CHUNK_OVERLAP`, `RAG_TOP_K`, `RAG_EMBEDDING_DIM`, `RAG_EMBEDDING_PROVIDER`도 지원합니다.

## 지원 파일

기본 지원 형식은 `.txt`, `.md`, `.csv`, `.json`, `.html`, `.htm`, `.pdf`, `.docx`입니다.

## 문서를 확보한 뒤 구현하는 방법

이 서버는 현재 "일반 문서 RAG"로 동작합니다. Link 16 문서를 확보하면 먼저 문서의 물리적 형태와 논리 구조를 확인하고, 아래 순서대로 필요한 부분만 구현하면 됩니다.

### 1. 문서 상태를 먼저 확인

문서를 `docs/`에 넣기 전에 아래를 확인하세요.

| 확인할 것 | 판단 기준 | 구현 위치 |
| --- | --- | --- |
| 텍스트 추출 가능 여부 | PDF에서 글자를 드래그/복사할 수 있으면 텍스트 PDF, 안 되면 스캔 PDF | `DocumentLoader` |
| 문서 구조 | 장/절/항 번호, 표 번호, 페이지 번호, 부록 구조가 있는지 | `DocumentLoader`, `DocumentChunker` |
| 핵심 검색 단위 | 절 단위로 찾아야 하는지, 표 단위인지, 메시지/J-series 단위인지 | `DocumentChunker` |
| 답변 근거 형태 | 파일명만 충분한지, 페이지/절/표 번호까지 필요한지 | `LoadedDocument.Metadata`, `Chunk.Metadata` |
| 문서량 | 수십 MB 이하인지, 수백 MB/수천 chunk 이상인지 | `SqliteVectorStore` |
| 답변 생성 정책 | 검색 결과만 줄지, 로컬 LLM/외부 LLM으로 자연어 답변을 만들지 | `RagService` |

### 2. `DocumentLoader`에서 원문을 제대로 읽게 만들기

파일: `src/Link16Rag.Core/Documents/DocumentLoader.cs`

여기는 "문서 파일 -> 텍스트 + metadata"로 바꾸는 곳입니다.

현재 구현:

- PDF: 페이지 텍스트를 `[page n]` 형식으로 붙임
- DOCX: 문단 텍스트를 평문으로 펼침
- HTML/JSON/TXT/MD/CSV: 단순 텍스트로 정규화

문서를 보고 추가 구현할 것:

- 스캔 PDF라면 OCR을 추가합니다.
- 표가 중요한 문서라면 표를 일반 문장으로 뭉개지 말고 행/열 구조를 보존합니다.
- 절 번호가 중요하면 `section`, `paragraph`, `page`, `table_id` 같은 metadata를 보존합니다.
- 부록/용어집/메시지 정의 표가 있다면 일반 본문과 구분할 metadata를 추가합니다.

아래는 목표 metadata 모양의 예시입니다. 이 값을 코드에 직접 하드코딩하라는 뜻이 아니라, 문서를 읽으면서 자동으로 추출한 값을 chunk metadata에 넣으라는 뜻입니다.

```csharp
["source"] = path,
["filename"] = Path.GetFileName(path),
["extension"] = extension,
["page"] = "12",
["section"] = "3.4.2",
["table"] = "Table 5-1"
```

metadata를 잘 넣어야 나중에 `/query` 응답의 `sources`에서 "어느 문서의 어느 페이지/절에서 찾았는지"를 정확히 보여줄 수 있습니다.

하드코딩하면 안 되는 예:

```csharp
metadata["section"] = "3.4";
metadata["section_title"] = "Network Participation Groups";
metadata["page"] = "18";
```

구현해야 하는 방향:

```csharp
metadata["section"] = detectedSectionNumber;
metadata["section_title"] = detectedSectionTitle;
metadata["page"] = detectedPageNumber;
```

즉, 문서 내용 자체를 코드에 넣는 것이 아니라 "문서 구조를 읽는 규칙"을 구현합니다. 예를 들어 PDF parser가 현재 페이지를 알려주면 그 값을 `page`에 넣고, 본문 줄이 `3.4 Network Participation Groups` 같은 제목 패턴과 일치하면 `section = 3.4`, `section_title = Network Participation Groups`를 추출합니다.

### 3. `DocumentChunker`에서 검색 단위를 문서 구조에 맞추기

파일: `src/Link16Rag.Core/Documents/DocumentChunker.cs`

여기는 "긴 텍스트 -> 검색 가능한 chunk 여러 개"로 나누는 곳입니다.

현재 구현:

- 빈 줄 기준 문단 청킹
- `ChunkSize`, `ChunkOverlap` 기준으로 일반 텍스트를 자름

문서를 보고 추가 구현할 것:

- 절 번호가 명확하면 절 단위 chunk를 우선 사용합니다.
- 표가 질의 대상이면 표 하나를 하나의 chunk로 유지합니다.
- 메시지 정의가 핵심이면 메시지 이름/번호/필드 설명이 같은 chunk 안에 들어가게 만듭니다.
- 너무 긴 절은 하위 항목이나 표/문단 단위로 다시 나눕니다.

좋은 chunk의 기준:

- 질문 하나에 답할 근거가 chunk 안에 함께 들어있음
- 서로 다른 주제가 한 chunk에 과하게 섞이지 않음
- 출처 metadata가 유지됨
- chunk text만 봐도 문맥을 어느 정도 알 수 있음

예를 들어 문서가 이런 구조라면:

```text
3.4 Network Participation Groups
3.4.1 ...
Table 3-2 ...
```

chunk metadata는 이런 식으로 유지하는 게 좋습니다. 아래 값도 예시이며, 실제로는 문서에서 감지한 값을 넣어야 합니다.

```csharp
["section"] = "3.4",
["section_title"] = "Network Participation Groups",
["page"] = "18"
```

규칙 구현의 형태는 대략 다음과 같습니다.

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

처음에는 단순한 정규식으로 시작하고, 실제 문서에서 제목/표/부록 패턴이 다양하면 규칙을 점진적으로 늘리면 됩니다.

### 4. `RagService`에서 답변 방식을 정하기

파일: `src/Link16Rag.Core/Services/RagService.cs`

현재 구현은 LLM 답변 생성이 아니라 검색된 근거를 추출형으로 보여줍니다.

현재 흐름:

```text
질문 -> 임베딩 -> 벡터 검색 -> 상위 chunk 반환 -> 간단한 answer 문자열 생성
```

문서를 보고 추가 구현할 것:

- 검색 서버로만 쓸 거면 현재 방식 유지
- MCP 서버/AI 에이전트가 답변을 만들 거면 `sources` 품질만 높이면 됨
- 이 서버 안에서 자연어 답변까지 만들려면 `BuildExtractiveAnswer`를 LLM 호출 방식으로 교체

권장 방향:

- 먼저 `/query`의 `sources`가 정확해지게 만듭니다.
- 그 다음 MCP 서버나 별도 AI 에이전트가 `sources`를 보고 최종 답변을 만들게 합니다.
- 문서 반출 정책이 명확하지 않으면 외부 LLM 호출은 넣지 않습니다.

### 5. `SqliteVectorStore`는 문서량이 커질 때 교체

파일: `src/Link16Rag.Core/Storage/SqliteVectorStore.cs`

현재 구현은 SQLite에 embedding을 JSON으로 저장하고, 질의 때 모든 chunk를 훑어서 cosine similarity를 계산합니다.

이 방식이 괜찮은 경우:

- 테스트/프로토타입
- 문서 수가 적음
- chunk 수가 수천 개 이하

교체를 검토할 경우:

- 검색이 느림
- chunk 수가 많음
- 여러 사용자가 동시에 질의함
- 필터 검색, hybrid search, reranking이 필요함

교체 후보:

- Qdrant
- FAISS
- Chroma
- PostgreSQL + pgvector

교체하더라도 `IVectorStore` 인터페이스를 유지하면 `RagService`는 크게 바꾸지 않아도 됩니다.

### 6. 구현 후 확인 순서

문서 구조에 맞춰 구현한 뒤 아래 순서로 확인하세요.

```powershell
dotnet test
.\run-api.ps1
```

색인:

```powershell
Invoke-RestMethod -Method Post http://127.0.0.1:8000/ingest `
  -ContentType "application/json" `
  -Body '{"reset":true}'
```

문서 목록 확인:

```powershell
Invoke-RestMethod http://127.0.0.1:8000/documents
```

질의 확인:

```powershell
Invoke-RestMethod -Method Post http://127.0.0.1:8000/query `
  -ContentType "application/json" `
  -Body '{"question":"문서에서 확인하고 싶은 질문","top_k":5}'
```

확인해야 할 것:

- `sources[].text`에 질문과 관련 있는 내용이 실제로 들어오는지
- `sources[].metadata`에 파일명, 페이지, 절, 표 번호가 충분히 들어오는지
- 같은 질문을 여러 방식으로 물어도 비슷한 근거가 나오는지
- 너무 넓거나 너무 짧은 chunk 때문에 근거가 깨지지 않는지

## TODO(Link16 docs)

문서 원문을 확보한 뒤 아래 부분을 실제 문서 구조에 맞춰 개선하세요.

- `DocumentLoader`: 스캔 PDF OCR, 표/그림/캡션/절 번호/페이지 범위 metadata 보존
- `DocumentChunker`: 일반 문단 청킹 대신 Link 16 절, 표, 메시지 단위 청킹
- `SqliteVectorStore`: 문서량이 커지면 Qdrant, FAISS, Chroma, pgvector 같은 벡터 인덱스로 전환
- `RagService`: 정책상 허용되는 로컬 LLM 또는 외부 LLM을 붙여 생성형 답변으로 확장
- 보안/운영: 인증, 감사 로그, 문서 반출 정책, 접근 권한 분리

코드에도 같은 지점에 `TODO(Link16 docs)` 주석을 남겨두었습니다.

## 보안 메모

군사 통신 표준 문서는 기밀, 배포 제한, 수출통제 대상일 수 있습니다. 본인이 사용할 권한이 있고 해당 환경에서 처리 가능한 문서만 `docs/`에 넣으세요. 기본 임베딩은 외부 API를 호출하지 않는 로컬 해시 임베딩입니다.
