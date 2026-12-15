# Setup for the Suit Connect demo (Windows PowerShell).
# Needs: .NET 10 SDK, git, uv (for Spec Kit), Node.js (for grill-me).
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

function Need($cmd, $url) {
    if (-not (Get-Command $cmd -ErrorAction SilentlyContinue)) {
        Write-Host "Missing: $cmd ($url)"
        exit 1
    }
}

Need dotnet "https://dotnet.microsoft.com/download"
Need git    "https://git-scm.com"
Need uvx    "https://docs.astral.sh/uv/getting-started/installation/"
Need npx    "https://nodejs.org"

Write-Host "== 1/4 Build and test the Cart API =="
dotnet test CartDemo.slnx
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== 2/4 Git repository =="
if (-not (Test-Path .git)) {
    git init -q
    git add .
    git commit -qm "Initial Cart API demo"
}

Write-Host "== 3/4 Spec Kit (choose your AI agent when asked) =="
uvx --from git+https://github.com/github/spec-kit.git specify init --here

Write-Host "== 4/4 grill-me skill =="
npx skills@latest add mattpocock/skills --skill=grill-me --skill=grilling

Write-Host ""
Write-Host "Done. Open your AI agent in this folder and follow docs/demo-script.md"
