#!/usr/bin/env bash
# Setup for the Suit Connect demo (macOS / Linux / Git Bash).
# Needs: .NET 10 SDK, git, uv (for Spec Kit), Node.js (for grill-me).
# Optional env vars to pin versions for reproducible demos:
#   SPEC_KIT_REF   (e.g. "v0.1.0" or commit SHA; default: main)
#   SKILLS_VERSION (e.g. "1.0.0"; default: latest)
set -euo pipefail
cd "$(dirname "$0")"

need() {
  if ! command -v "$1" >/dev/null 2>&1; then
    echo "Missing: $1 ($2)"; exit 1
  fi
}

need dotnet "https://dotnet.microsoft.com/download"
need git    "https://git-scm.com"
need uvx    "https://docs.astral.sh/uv/getting-started/installation/"
need npx    "https://nodejs.org"

SPEC_KIT_SOURCE="git+https://github.com/github/spec-kit.git${SPEC_KIT_REF:+@${SPEC_KIT_REF}}"
SKILLS_PKG="skills@${SKILLS_VERSION:-latest}"

echo "== 1/4 Build and test the Cart API =="
dotnet test CartDemo.slnx

echo "== 2/4 Git repository =="
if [ ! -d .git ]; then
  git init -q
  git add .
  git commit -qm "Initial Cart API demo"
fi

echo "== 3/4 Spec Kit (choose your AI agent when asked) =="
uvx --from "$SPEC_KIT_SOURCE" specify init --here

echo "== 4/4 grill-me skill =="
npx "$SKILLS_PKG" add mattpocock/skills --skill=grill-me --skill=grilling

echo
echo "Done. Open your AI agent in this folder and follow docs/demo-script.md"
