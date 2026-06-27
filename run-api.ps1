param(
    [int]$Port = 8000,
    [switch]$NoBuild
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root "src\Link16Rag.Api\Link16Rag.Api.csproj"
$url = "http://127.0.0.1:$Port"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error ".NET SDK가 설치되어 있지 않거나 PATH에 없습니다."
}

$listener = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
if ($listener) {
    $owners = $listener | Select-Object -ExpandProperty OwningProcess -Unique
    Write-Error "포트 $Port 가 이미 사용 중입니다. 사용 중인 PID: $($owners -join ', ')"
}

New-Item -ItemType Directory -Force -Path (Join-Path $root "docs") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $root "data") | Out-Null

$env:RAG_DOCS_DIR = Join-Path $root "docs"
$env:RAG_DATA_DIR = Join-Path $root "data"
$env:RAG_DB_PATH = Join-Path $root "data\rag.sqlite3"

Write-Host "Link16RAG API 시작: $url"
Write-Host "상태 확인: $url/health"
Write-Host "문서 폴더: $env:RAG_DOCS_DIR"
Write-Host "종료: Ctrl+C"
Write-Host ""

$arguments = @("run", "--project", $project)
if ($NoBuild) {
    $arguments += "--no-build"
}
$arguments += @("--urls", $url)

Push-Location $root
try {
    & dotnet @arguments
}
finally {
    Pop-Location
}
