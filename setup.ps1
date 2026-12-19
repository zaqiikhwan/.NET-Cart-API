# Setup for the Suit Connect demo (Windows PowerShell).
# Needs: .NET 10 SDK, git, uv (for Spec Kit), Node.js (for grill-me).
# Optional env vars to pin versions for reproducible demos:
#   $env:SPEC_KIT_REF   (e.g. "v0.1.0" or commit SHA; default: main)
#   $env:SKILLS_VERSION (e.g. "1.0.0"; default: latest)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

function Need($cmd, $url) {
    if (-not (Get-Command $cmd -ErrorAction SilentlyContinue)) {
        Write-Host "Missing: $cmd ($url)"
        exit 1
    }
}

function Assert-ExitCode($step) {
    if ($LASTEXITCODE -ne 0) {
        Write-Error "$step failed with exit code $LASTEXITCODE."
        exit $LASTEXITCODE
    }
}

Need dotnet "https://dotnet.microsoft.com/download"
Need git    "https://git-scm.com"
Need uvx    "https://docs.astral.sh/uv/getting-started/installation/"
Need npx    "https://nodejs.org"

$specKitSource = if ($env:SPEC_KIT_REF) {
    "git+https://github.com/github/spec-kit.git@$($env:SPEC_KIT_REF)"
} else {
    "git+https://github.com/github/spec-kit.git"
}
$skillsPkg = if ($env:SKILLS_VERSION) { "skills@$($env:SKILLS_VERSION)" } else { "skills@latest" }

Write-Host "== 1/4 Build and test the Cart API =="
dotnet test CartDemo.slnx
Assert-ExitCode "dotnet test"

Write-Host "== 2/4 Git repository =="
if (-not (Test-Path .git)) {
    git init -q
    Assert-ExitCode "git init"
    git add .
    Assert-ExitCode "git add"
    git commit -qm "Initial Cart API demo"
    Assert-ExitCode "git commit"
}

Write-Host "== 3/4 Spec Kit (choose your AI agent when asked) =="
uvx --from $specKitSource specify init --here
Assert-ExitCode "specify init"

Write-Host "== 4/4 grill-me skill =="
npx $skillsPkg add mattpocock/skills --skill=grill-me --skill=grilling
Assert-ExitCode "npx skills add"

Write-Host ""
Write-Host "Done. Open your AI agent in this folder and follow docs/demo-script.md"
