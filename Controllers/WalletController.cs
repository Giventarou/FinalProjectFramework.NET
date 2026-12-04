using DailyFinanceWeb.Data;
using DailyFinanceWeb.Helpers;
using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace DailyFinanceWeb.Controllers
{
    [Authorize]
    public class WalletController : Controller
    {
        private static readonly string[] AllowedTypes = { "Cash", "Bank", "E-Wallet" };

        private readonly Db _db;

        public WalletController(Db db)
        {
            _db = db;
        }

        // ---------- Halaman daftar dompet ----------

        public async Task<IActionResult> Index()
        {
            var vm = new WalletPageViewModel
            {
                Wallets = await LoadWallets()
            };
            return View(vm);
        }

        // ---------- Simpan (Id = 0 berarti tambah baru, Id > 0 berarti ubah) ----------

        [HttpPost]
        public async Task<IActionResult> Save(WalletPageViewModel model)
        {
            if (!AllowedTypes.Contains(model.Type))
                ModelState.AddModelError(nameof(model.Type), "Tipe dompet tidak valid.");

            if (!ModelState.IsValid)
            {
                model.Wallets = await LoadWallets();
                return View("Index", model);
            }

            int userId = User.GetUserId();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                if (model.Id == 0)
                {
                    await using var cmd = new MySqlCommand(
                        "INSERT INTO wallets (user_id, name, type, initial_balance) " +
                        "VALUES (@uid, @name, @type, @balance)", conn);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("@type", model.Type);
                    cmd.Parameters.AddWithValue("@balance", model.InitialBalance);
                    await cmd.ExecuteNonQueryAsync();

                    TempData["Success"] = $"Dompet '{model.Name.Trim()}' berhasil ditambahkan.";
                }
                else
                {
                    await using var cmd = new MySqlCommand(
                        "UPDATE wallets SET name = @name, type = @type, initial_balance = @balance " +
                        "WHERE id = @id AND user_id = @uid", conn);
                    cmd.Parameters.AddWithValue("@name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("@type", model.Type);
                    cmd.Parameters.AddWithValue("@balance", model.InitialBalance);
                    cmd.Parameters.AddWithValue("@id", model.Id);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    await cmd.ExecuteNonQueryAsync();

                    TempData["Success"] = $"Dompet '{model.Name.Trim()}' berhasil diubah.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menyimpan dompet: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Hapus ----------

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                await using var cmd = new MySqlCommand(
                    "DELETE FROM wallets WHERE id = @id AND user_id = @uid", conn);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.Parameters.AddWithValue("@uid", User.GetUserId());
                await cmd.ExecuteNonQueryAsync();

                TempData["Success"] = "Dompet berhasil dihapus.";
            }
            catch (MySqlException ex) when (ex.Number == 1451)
            {
                // 1451 = dompet masih dipakai oleh transaksi
                TempData["Error"] = "Dompet ini masih dipakai transaksi, jadi tidak bisa dihapus.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menghapus dompet: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Ambil data ----------

        // Saldo saat ini = saldo awal + pemasukan - pengeluaran di dompet itu
        private async Task<List<WalletItemViewModel>> LoadWallets()
        {
            var list = new List<WalletItemViewModel>();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                const string sql =
                    "SELECT w.id, w.name, w.type, w.initial_balance, " +
                    "  w.initial_balance + COALESCE(SUM(CASE " +
                    "    WHEN t.type = 'Pemasukan' THEN t.amount " +
                    "    WHEN t.type = 'Pengeluaran' THEN -t.amount " +
                    "  END), 0) AS current_balance " +
                    "FROM wallets w " +
                    "LEFT JOIN transactions t ON t.wallet_id = w.id " +
                    "WHERE w.user_id = @uid " +
                    "GROUP BY w.id, w.name, w.type, w.initial_balance " +
                    "ORDER BY w.name";

                await using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@uid", User.GetUserId());

                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    list.Add(new WalletItemViewModel
                    {
                        Id = Convert.ToInt32(reader["id"]),
                        Name = reader["name"].ToString() ?? "",
                        Type = reader["type"].ToString() ?? "Cash",
                        InitialBalance = Convert.ToDecimal(reader["initial_balance"]),
                        CurrentBalance = Convert.ToDecimal(reader["current_balance"])
                    });
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal memuat dompet: " + ex.Message;
            }

            return list;
        }
    }
}