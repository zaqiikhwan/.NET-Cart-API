# Langkah demo live (±15 menit)

Jalankan `setup.sh` / `setup.ps1` **sebelum** presentasi. Rekam satu kali
latihan sebagai cadangan.

## 0. Tunjukkan kondisi awal (1 menit)

1. Buka `docs/tickets/CART-142-keep-cart-after-cancel.md`. Bacakan: tiketnya pendek dan tidak jelas.
2. Buka `CartService.CancelCheckout`: sekarang keranjang langsung dihapus.
3. Opsional: jalankan `dotnet run --project src/CartApi` lalu kirim request di `CartApi.http`.

## 1. Grill (±5 menit)

Di AI agent:

```
/grill-me @docs/tickets/CART-142-keep-cart-after-cancel.md
```

Bacakan pertanyaan agent dengan suara keras dan ajak audiens menjawab.
Pertanyaan yang biasanya muncul: berapa lama keranjang disimpan, user tamu atau
login, consent untuk reminder, harga dan stok berubah, siapa yang mengirim
reminder. Di akhir, minta agent menulis ringkasan keputusannya.

Pertanyaan dan ringkasannya otomatis dalam Bahasa Indonesia (aturan di
`AGENTS.md`, dirapikan dengan skill `humanizer-id`). Spec yang dibuat setelahnya
tetap dalam bahasa Inggris.

Kalau skill tidak terpasang: pakai `docs/grill-me-fallback.md`.

## 2. Constitution, specify, plan (±5 menit)

```
/speckit-constitution   <tempel isi docs/constitution-input.md>
/speckit-specify        <tempel ringkasan keputusan dari grill-me>
/speckit-plan           .NET 10 minimal API, in-memory repository, xUnit, TimeProvider untuk waktu
```

Tunjukkan file yang dihasilkan di folder `specs/` dan bahas plan-nya sebentar
(ini langkah review manusia).

Opsional, kalau waktu cukup: jalankan `/speckit-clarify` **setelah specify dan
sebelum plan**. Agent akan bertanya soal bagian spec yang masih belum jelas.

## 3. Tasks dan implement (±5 menit)

```
/speckit-tasks
```

Buka `tasks.md` sebentar dan pastikan User Story 1 adalah soal cancel checkout
yang tidak menghapus keranjang.

Opsional: jalankan `/speckit-analyze` **setelah tasks dan sebelum implement**
untuk mengecek spec, plan, dan tasks sudah konsisten. Perintah ini hanya membaca
dan melaporkan, tidak mengubah file.

Lalu batasi implementasi ke MVP saja (jangan
pakai nomor task, karena nomornya bisa bergeser setiap kali generate):

```
/speckit-implement Kerjakan hanya MVP: Setup, Foundational, dan User Story 1 saja. Berhenti setelah User Story 1 selesai, jangan lanjut ke User Story 2 dan seterusnya. Jalankan dotnet test di akhir.
```

Kalau agent tetap lanjut melewati User Story 1, tekan Esc. Hasil yang sudah
jadi tetap ada.

Lalu jalankan:

```
dotnet test CartDemo.slnx
```

Tunjukkan bahwa test `CancelCheckout_currently_deletes_the_cart` berubah sesuai
spec baru.

## Kalau ada masalah

- Agent lambat atau internet putus → putar rekaman latihan.
- Implementasi macet → `git stash -u` lalu `git checkout backup/cart-142`
  untuk menunjukkan hasil lengkap dari gladi (29 task, 46 test).
- Perintah `/speckit-*` tidak muncul → restart agent di folder repo ini.
