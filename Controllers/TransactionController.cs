using DailyFinanceWeb.Data;
using DailyFinanceWeb.Helpers;
using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using System.Globalization;
using System.Text;

namespace DailyFinanceWeb.Controllers
{
    [Authorize]
    public class TransactionController : Controller
    {
        private static readonly string[] AllowedTypes = { "Pemasukan", "Pengeluaran" };
        private static readonly CultureInfo IdCulture = new("id-ID");

        private const string SaldoKurang =
            "Saldo dompet tidak cukup. Perubahan ini akan membuat saldo dompet menjadi minus.";

        // Data satu transaksi (sebelum atau sesudah diubah), dipakai untuk catatan riwayat
        private record TxSnapshot(int WalletId, string Text);

        private readonly Db _db;

        public TransactionController(Db db)
        {
            _db = db;
        }

        // ---------- Halaman daftar transaksi (dengan pencarian dan filter) ----------

        public async Task<IActionResult> Index(
            string? keyword, DateTime? startDate, DateTime? endDate,
            string? filterType, int? filterWalletId, int? filterCategoryId)
        {
            var vm = new TransactionPageViewModel
            {
                Keyword = keyword,
                StartDate = startDate,
                EndDate = endDate,
                FilterType = filterType,
                FilterWalletId = filterWalletId,
                FilterCategoryId = filterCategoryId
            };

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                vm.Wallets = await LoadWallets(conn);
                vm.Categories = await LoadCategories(conn);
                vm.Transactions = await LoadTransactions(conn, vm);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal memuat transaksi: " + ex.Message;
            }

            return View(vm);
        }

        // ---------- Simpan (Id = 0 berarti tambah baru, Id > 0 berarti ubah) ----------

        [HttpPost]
        public async Task<IActionResult> Save(TransactionPageViewModel model)
        {
            string? error = ValidateInput(model);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Index");
            }

            int userId = User.GetUserId();
            string note = model.Description?.Trim() ?? "";

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Dompet dan kategori harus milik user ini, dan tipe kategori harus cocok
                if (!await WalletBelongsToUser(conn, model.WalletId, userId))
                {
                    TempData["Error"] = "Dompet tidak valid.";
                    return RedirectToAction("Index");
                }

                string? categoryType = await GetCategoryType(conn, model.CategoryId, userId);
                if (categoryType == null || categoryType != model.Type)
                {
                    TempData["Error"] = "Kategori tidak cocok dengan jenis transaksi.";
                    return RedirectToAction("Index");
                }

                // Simpan transaksi dan catatan riwayatnya sekaligus.
                // Kalau salah satu gagal, semuanya dibatalkan.
                await using var tx = await conn.BeginTransactionAsync();

                if (model.Id == 0)
                {
                    int newId;
                    await using (var cmd = new MySqlCommand(
                        "INSERT INTO transactions (user_id, wallet_id, category_id, type, amount, note, trx_date) " +
                        "VALUES (@uid, @wid, @cid, @type, @amount, @note, @date)", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@uid", userId);
                        cmd.Parameters.AddWithValue("@wid", model.WalletId);
                        cmd.Parameters.AddWithValue("@cid", model.CategoryId);
                        cmd.Parameters.AddWithValue("@type", model.Type);
                        cmd.Parameters.AddWithValue("@amount", model.Amount);
                        cmd.Parameters.AddWithValue("@note", note);
                        cmd.Parameters.AddWithValue("@date", model.TransactionDate.Date);
                        await cmd.ExecuteNonQueryAsync();
                        newId = (int)cmd.LastInsertedId;
                    }

                    // Setelah dicatat, saldo dompet tidak boleh minus
                    if (await GetBalance(conn, tx, model.WalletId, userId) < 0)
                    {
                        await tx.RollbackAsync();
                        TempData["Error"] = SaldoKurang;
                        return RedirectToAction("Index");
                    }

                    var baru = await ReadSnapshot(conn, tx, newId, userId);
                    await SaveLog(conn, tx, userId, "Tambah", newId, null, baru?.Text);
                    await tx.CommitAsync();

                    TempData["Success"] = $"Transaksi Rp {model.Amount.ToString("N0", IdCulture)} berhasil disimpan.";
                }
                else
                {
                    var lama = await ReadSnapshot(conn, tx, model.Id, userId);
                    if (lama == null)
                    {
                        await tx.RollbackAsync();
                        TempData["Error"] = "Transaksi tidak ditemukan.";
                        return RedirectToAction("Index");
                    }

                    await using (var cmd = new MySqlCommand(
                        "UPDATE transactions SET wallet_id = @wid, category_id = @cid, type = @type, " +
                        "amount = @amount, note = @note, trx_date = @date " +
                        "WHERE id = @id AND user_id = @uid", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@wid", model.WalletId);
                        cmd.Parameters.AddWithValue("@cid", model.CategoryId);
                        cmd.Parameters.AddWithValue("@type", model.Type);
                        cmd.Parameters.AddWithValue("@amount", model.Amount);
                        cmd.Parameters.AddWithValue("@note", note);
                        cmd.Parameters.AddWithValue("@date", model.TransactionDate.Date);
                        cmd.Parameters.AddWithValue("@id", model.Id);
                        cmd.Parameters.AddWithValue("@uid", userId);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    // Cek saldo dompet yang baru, dan dompet yang lama kalau transaksinya dipindah
                    bool minus = await GetBalance(conn, tx, model.WalletId, userId) < 0;
                    if (!minus && lama.WalletId != model.WalletId)
                        minus = await GetBalance(conn, tx, lama.WalletId, userId) < 0;

                    if (minus)
                    {
                        await tx.RollbackAsync();
                        TempData["Error"] = SaldoKurang;
                        return RedirectToAction("Index");
                    }

                    var baru = await ReadSnapshot(conn, tx, model.Id, userId);
                    await SaveLog(conn, tx, userId, "Ubah", model.Id, lama.Text, baru?.Text);
                    await tx.CommitAsync();

                    TempData["Success"] = "Transaksi berhasil diubah.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menyimpan transaksi: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Hapus ----------

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            int userId = User.GetUserId();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await using var tx = await conn.BeginTransactionAsync();

                var lama = await ReadSnapshot(conn, tx, id, userId);
                if (lama == null)
                {
                    await tx.RollbackAsync();
                    TempData["Error"] = "Transaksi tidak ditemukan.";
                    return RedirectToAction("Index");
                }

                await using (var cmd = new MySqlCommand(
                    "DELETE FROM transactions WHERE id = @id AND user_id = @uid", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // Menghapus pemasukan bisa membuat saldo minus, jadi dicek dulu
                if (await GetBalance(conn, tx, lama.WalletId, userId) < 0)
                {
                    await tx.RollbackAsync();
                    TempData["Error"] = "Transaksi ini tidak bisa dihapus karena saldo dompet akan menjadi minus.";
                    return RedirectToAction("Index");
                }

                await SaveLog(conn, tx, userId, "Hapus", id, lama.Text, null);
                await tx.CommitAsync();

                TempData["Success"] = "Transaksi berhasil dihapus.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menghapus transaksi: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Validasi ----------

        private static string? ValidateInput(TransactionPageViewModel model)
        {
            if (!AllowedTypes.Contains(model.Type)) return "Jenis transaksi tidak valid.";
            if (model.Amount <= 0) return "Nominal harus lebih dari 0.";
            if (model.WalletId <= 0) return "Pilih dompet terlebih dahulu.";
            if (model.CategoryId <= 0) return "Pilih kategori terlebih dahulu.";
            return null;
        }

        // ---------- Ambil data untuk halaman ----------

        // Dompet beserta saldo saat ini (saldo awal + pemasukan - pengeluaran)
        private async Task<List<WalletItemViewModel>> LoadWallets(MySqlConnection conn)
        {
            var list = new List<WalletItemViewModel>();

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

            return list;
        }

        private async Task<List<CategoryItemViewModel>> LoadCategories(MySqlConnection conn)
        {
            var list = new List<CategoryItemViewModel>();

            await using var cmd = new MySqlCommand(
                "SELECT id, name, type FROM categories WHERE user_id = @uid ORDER BY type, name", conn);
            cmd.Parameters.AddWithValue("@uid", User.GetUserId());

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new CategoryItemViewModel
                {
                    Id = Convert.ToInt32(reader["id"]),
                    Name = reader["name"].ToString() ?? "",
                    Type = reader["type"].ToString() ?? "Pengeluaran"
                });
            }

            return list;
        }

        // Daftar transaksi, disaring langsung oleh database sesuai filter yang diisi
        private async Task<List<TransactionItemViewModel>> LoadTransactions(
            MySqlConnection conn, TransactionPageViewModel f)
        {
            var list = new List<TransactionItemViewModel>();

            var sql = new StringBuilder(
                "SELECT t.id, t.trx_date, t.type, t.wallet_id, w.name AS wallet_name, " +
                "       t.category_id, c.name AS category_name, t.amount, t.note " +
                "FROM transactions t " +
                "JOIN wallets w ON w.id = t.wallet_id " +
                "JOIN categories c ON c.id = t.category_id " +
                "WHERE t.user_id = @uid");

            await using var cmd = new MySqlCommand { Connection = conn };
            cmd.Parameters.AddWithValue("@uid", User.GetUserId());

            if (!string.IsNullOrWhiteSpace(f.Keyword))
            {
                sql.Append(" AND (t.note LIKE @like OR c.name LIKE @like OR w.name LIKE @like)");
                cmd.Parameters.AddWithValue("@like", "%" + f.Keyword.Trim() + "%");
            }

            if (f.StartDate.HasValue)
            {
                sql.Append(" AND t.trx_date >= @start");
                cmd.Parameters.AddWithValue("@start", f.StartDate.Value.Date);
            }

            if (f.EndDate.HasValue)
            {
                sql.Append(" AND t.trx_date <= @end");
                cmd.Parameters.AddWithValue("@end", f.EndDate.Value.Date);
            }

            if (!string.IsNullOrEmpty(f.FilterType))
            {
                sql.Append(" AND t.type = @type");
                cmd.Parameters.AddWithValue("@type", f.FilterType);
            }

            if (f.FilterWalletId.HasValue)
            {
                sql.Append(" AND t.wallet_id = @wal");
                cmd.Parameters.AddWithValue("@wal", f.FilterWalletId.Value);
            }

            if (f.FilterCategoryId.HasValue)
            {
                sql.Append(" AND t.category_id = @cat");
                cmd.Parameters.AddWithValue("@cat", f.FilterCategoryId.Value);
            }

            sql.Append(" ORDER BY t.trx_date DESC, t.id DESC");
            cmd.CommandText = sql.ToString();

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new TransactionItemViewModel
                {
                    Id = Convert.ToInt32(reader["id"]),
                    TransactionDate = Convert.ToDateTime(reader["trx_date"]),
                    Type = reader["type"].ToString() ?? "Pengeluaran",
                    WalletId = Convert.ToInt32(reader["wallet_id"]),
                    WalletName = reader["wallet_name"].ToString() ?? "",
                    CategoryId = Convert.ToInt32(reader["category_id"]),
                    CategoryName = reader["category_name"].ToString() ?? "",
                    Amount = Convert.ToDecimal(reader["amount"]),
                    Description = reader["note"].ToString() ?? ""
                });
            }

            return list;
        }

        // ---------- Fungsi bantu database ----------

        private static async Task<bool> WalletBelongsToUser(MySqlConnection conn, int walletId, int userId)
        {
            await using var cmd = new MySqlCommand(
                "SELECT COUNT(*) FROM wallets WHERE id = @id AND user_id = @uid", conn);
            cmd.Parameters.AddWithValue("@id", walletId);
            cmd.Parameters.AddWithValue("@uid", userId);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        private static async Task<string?> GetCategoryType(MySqlConnection conn, int categoryId, int userId)
        {
            await using var cmd = new MySqlCommand(
                "SELECT type FROM categories WHERE id = @id AND user_id = @uid", conn);
            cmd.Parameters.AddWithValue("@id", categoryId);
            cmd.Parameters.AddWithValue("@uid", userId);
            object? result = await cmd.ExecuteScalarAsync();
            return result?.ToString();
        }

        // Saldo dompet saat ini = saldo awal + pemasukan - pengeluaran
        private static async Task<decimal> GetBalance(
            MySqlConnection conn, MySqlTransaction tx, int walletId, int userId)
        {
            const string sql =
                "SELECT w.initial_balance + COALESCE(SUM(CASE " +
                "  WHEN t.type = 'Pemasukan' THEN t.amount " +
                "  WHEN t.type = 'Pengeluaran' THEN -t.amount END), 0) " +
                "FROM wallets w " +
                "LEFT JOIN transactions t ON t.wallet_id = w.id " +
                "WHERE w.id = @wid AND w.user_id = @uid " +
                "GROUP BY w.id, w.initial_balance";

            await using var cmd = new MySqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@wid", walletId);
            cmd.Parameters.AddWithValue("@uid", userId);
            object? result = await cmd.ExecuteScalarAsync();
            return result == null ? 0 : Convert.ToDecimal(result);
        }

        // Baca satu transaksi sebagai teks ringkas, untuk disimpan di riwayat
        private static async Task<TxSnapshot?> ReadSnapshot(
            MySqlConnection conn, MySqlTransaction tx, int id, int userId)
        {
            await using var cmd = new MySqlCommand(
                "SELECT t.wallet_id, t.type, w.name AS wallet_name, c.name AS category_name, " +
                "       t.trx_date, t.amount, t.note " +
                "FROM transactions t " +
                "JOIN wallets w ON w.id = t.wallet_id " +
                "JOIN categories c ON c.id = t.category_id " +
                "WHERE t.id = @id AND t.user_id = @uid", conn, tx);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@uid", userId);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;

            string text =
                reader["type"] + " | " + reader["wallet_name"] + " | " + reader["category_name"] + " | " +
                Convert.ToDateTime(reader["trx_date"]).ToString("yyyy-MM-dd") + " | Rp " +
                Convert.ToDecimal(reader["amount"]).ToString("N0", IdCulture) + " | " + reader["note"];

            return new TxSnapshot(Convert.ToInt32(reader["wallet_id"]), text);
        }

        private static async Task SaveLog(
            MySqlConnection conn, MySqlTransaction tx, int userId,
            string action, int transactionId, string? oldValue, string? newValue)
        {
            await using var cmd = new MySqlCommand(
                "INSERT INTO transaction_logs (user_id, transaction_id, action, old_value, new_value) " +
                "VALUES (@uid, @trx, @action, @old, @new)", conn, tx);
            cmd.Parameters.AddWithValue("@uid", userId);
            cmd.Parameters.AddWithValue("@trx", transactionId);
            cmd.Parameters.AddWithValue("@action", action);
            cmd.Parameters.AddWithValue("@old", (object?)oldValue ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@new", (object?)newValue ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }
    }
}