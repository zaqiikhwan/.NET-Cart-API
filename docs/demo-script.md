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

Kalau skill tidak terpasang: pakai `docs/grill-me-fallback.md`.

## 2. Constitution, specify, plan (±5 menit)

```
/speckit-constitution   <tempel isi docs/constitution-input.md>
/speckit-specify        <tempel ringkasan keputusan dari grill-me>
/speckit-plan           .NET 10 minimal API, in-memory repository, xUnit, TimeProvider untuk waktu
```

Tunjukkan file yang dihasilkan di folder `specs/` dan bahas plan-nya sebentar
(ini langkah review manusia).

## 3. Tasks dan implement (±5 menit)

```
/speckit-tasks
/speckit-implement      kerjakan task pertama saja
```

Lalu jalankan:

```
dotnet test CartDemo.slnx
```

Tunjukkan bahwa test `CancelCheckout_currently_deletes_the_cart` berubah sesuai
spec baru.

## Kalau ada masalah

- Agent lambat atau internet putus → putar rekaman latihan.
- Perintah `/speckit-*` tidak muncul → restart agent di folder repo ini.
