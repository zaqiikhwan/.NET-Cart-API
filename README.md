# Suit Connect demo — Grill-me + Spec Kit

Repo demo untuk presentasi "Stop re-doing work" di Suit Connect, 15 Desember 2026.
Isinya Cart API kecil berbasis .NET 10 dan satu tiket yang sengaja dibuat tidak
jelas (CART-142), untuk dibawa melewati alur grill-me → Spec Kit → implement.

## Kebutuhan

- .NET 10 SDK
- git
- [uv](https://docs.astral.sh/uv/) untuk menjalankan Spec Kit (`uvx`)
- Node.js untuk memasang skill grill-me (`npx`)
- AI coding agent apa pun yang didukung Spec Kit

## Mulai

```bash
./setup.sh          # macOS / Linux / Git Bash
```

```powershell
./setup.ps1         # Windows PowerShell
```

Skrip ini akan menjalankan test, membuat commit awal, menjalankan
`specify init --here` (pilih agent kamu saat ditanya), lalu memasang grill-me.

Cek manual:

```bash
dotnet test CartDemo.slnx                 # 46 test harus lulus (8 test di tag demo-start)
dotnet run --project src/CartApi          # http://localhost:5080 (docs: /docs, health: /health)
docker compose up --build                 # alternatif via Docker
```

## Isi repo

| Path | Isi |
| --- | --- |
| `src/CartApi` | Minimal API keranjang belanja (add, remove, checkout, cancel) |
| `tests/CartApi.Tests` | Test xUnit untuk perilaku saat ini |
| `docs/tickets/CART-142-…` | Tiket demo yang sengaja tidak jelas |
| `docs/demo-script.md` | Langkah demo live, lengkap dengan perintahnya |
| `docs/constitution-input.md` | Teks untuk `/speckit-constitution` |
| `docs/grill-me-fallback.md` | Prompt cadangan kalau skill grill-me gagal dipasang |
| `AGENTS.md` / `CLAUDE.md` | Aturan bahasa: sesi grill-me dalam Bahasa Indonesia, artefak Spec Kit dan kode dalam bahasa Inggris |
| `.claude/skills/humanizer-id` | Skill supaya teks Bahasa Indonesia terdengar natural, bukan seperti tulisan AI |

Belum pakai .NET 10? Ganti `net10.0` di kedua file `.csproj` dengan versi SDK
yang kamu punya. `CartDemo.slnx` butuh SDK yang mendukung format `.slnx`
(SDK 9.0.200 ke atas). Kalau SDK-mu lebih lama, jalankan
`dotnet test tests/CartApi.Tests`.
