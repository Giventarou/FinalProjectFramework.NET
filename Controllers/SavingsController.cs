using DailyFinanceWeb.Data;
using DailyFinanceWeb.Helpers;
using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using System.Globalization;

namespace DailyFinanceWeb.Controllers
{
    [Authorize]
    public class SavingsController : Controller
    {
        private const string SavingsCategoryName = "Tabungan";
        private static readonly CultureInfo IdCulture = new("id-ID");

        private readonly Db _db;

        public SavingsController(Db db)
        {
            _db = db;
        }

        // ---------- Halaman target tabungan ----------

        public async Task<IActionResult> Index()
        {
            var vm = new SavingsPageViewModel();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                vm.Wallets = await LoadWallets(conn);
                vm.Goals = await LoadGoals(conn);
                vm.Deposits = await LoadDeposits(conn);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal memuat tabungan: " + ex.Message;
            }

            return View(vm);
        }

        // ---------- Simpan target (Id = 0 berarti tambah baru, Id > 0 berarti ubah) ----------

        [HttpPost]
        public async Task<IActionResult> SaveGoal(SavingsPageViewModel model)
        {
            if (string.IsNullOrWhiteSpace(model.Name) || (model.TargetAmount ?? 0) <= 0)
            {
                TempData["Error"] = "Nama target wajib diisi dan nominal target harus lebih dari 0.";
                return RedirectToAction("Index");
            }

            int userId = User.GetUserId();
            decimal targetAmount = model.TargetAmount!.Value;

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                if (model.Id == 0)
                {
                    await using var cmd = new MySqlCommand(
                        "INSERT INTO savings_goals (user_id, name, target_amount, deadline) " +
                        "VALUES (@uid, @name, @target, @deadline)", conn);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("@target", targetAmount);
                    cmd.Parameters.AddWithValue("@deadline",
                        model.Deadline.HasValue ? model.Deadline.Value.Date : DBNull.Value);
                    await cmd.ExecuteNonQueryAsync();

                    TempData["Success"] = $"Target '{model.Name.Trim()}' berhasil ditambahkan.";
                }
                else
                {
                    await using var cmd = new MySqlCommand(
                        "UPDATE savings_goals SET name = @name, target_amount = @target, deadline = @deadline " +
                        "WHERE id = @id AND user_id = @uid", conn);
                    cmd.Parameters.AddWithValue("@name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("@target", targetAmount);
                    cmd.Parameters.AddWithValue("@deadline",
                        model.Deadline.HasValue ? model.Deadline.Value.Date : DBNull.Value);
                    cmd.Parameters.AddWithValue("@id", model.Id);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    await cmd.ExecuteNonQueryAsync();

                    TempData["Success"] = $"Target '{model.Name.Trim()}' berhasil diubah.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menyimpan target: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Setor tabungan ----------

        [HttpPost]
        public async Task<IActionResult> Deposit(SavingsPageViewModel model)
        {
            if (model.DepositGoalId <= 0)
            {
                TempData["Error"] = "Pilih target tabungan terlebih dahulu.";
                return RedirectToAction("Index");
            }

            if (model.DepositWalletId <= 0)
            {
                TempData["Error"] = "Pilih sumber dompet terlebih dahulu.";
                return RedirectToAction("Index");
            }

            if ((model.DepositAmount ?? 0) <= 0)
            {
                TempData["Error"] = "Nominal setoran harus lebih dari 0.";
                return RedirectToAction("Index");
            }

            int userId = User.GetUserId();
            decimal depositAmount = model.DepositAmount!.Value;

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                string? goalName = await GetName(conn, "savings_goals", model.DepositGoalId, userId);
                string? walletName = await GetName(conn, "wallets", model.DepositWalletId, userId);

                if (goalName == null || walletName == null)
                {
                    TempData["Error"] = "Target atau dompet tidak valid.";
                    return RedirectToAction("Index");
                }

                await using var tx = await conn.BeginTransactionAsync();

                int categoryId = await GetOrCreateSavingsCategory(conn, tx, userId);
                string note = "Setoran tabungan: " + goalName;
                DateTime today = DateTime.Today;

                int trxId;
                await using (var cmd = new MySqlCommand(
                    "INSERT INTO transactions (user_id, wallet_id, category_id, type, amount, note, trx_date) " +
                    "VALUES (@uid, @wid, @cid, 'Pengeluaran', @amount, @note, @date)", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@wid", model.DepositWalletId);
                    cmd.Parameters.AddWithValue("@cid", categoryId);
                    cmd.Parameters.AddWithValue("@amount", depositAmount);
                    cmd.Parameters.AddWithValue("@note", note);
                    cmd.Parameters.AddWithValue("@date", today);
                    await cmd.ExecuteNonQueryAsync();
                    trxId = (int)cmd.LastInsertedId;
                }

                await using (var cmd = new MySqlCommand(
                    "INSERT INTO savings_deposits (user_id, goal_id, transaction_id) " +
                    "VALUES (@uid, @gid, @trx)", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@gid", model.DepositGoalId);
                    cmd.Parameters.AddWithValue("@trx", trxId);
                    await cmd.ExecuteNonQueryAsync();
                }

                if (await GetBalance(conn, tx, model.DepositWalletId, userId) < 0)
                {
                    await tx.RollbackAsync();
                    TempData["Error"] = "Saldo dompet tidak cukup untuk setoran ini.";
                    return RedirectToAction("Index");
                }

                string text = "Pengeluaran | " + walletName + " | " + SavingsCategoryName + " | " +
                              today.ToString("yyyy-MM-dd") + " | Rp " +
                              depositAmount.ToString("N0", IdCulture) + " | " + note;

                await SaveLog(conn, tx, userId, "Tambah", trxId, null, text);
                await tx.CommitAsync();

                TempData["Success"] =
                    $"Setoran Rp {depositAmount.ToString("N0", IdCulture)} ke '{goalName}' berhasil.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menyetor tabungan: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Hapus target (setorannya ikut terhapus, uang kembali ke dompet) ----------

        [HttpPost]
        public async Task<IActionResult> DeleteGoal(int id)
        {
            int userId = User.GetUserId();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await using var tx = await conn.BeginTransactionAsync();

                var trxIds = new List<int>();
                await using (var cmd = new MySqlCommand(
                    "SELECT transaction_id FROM savings_deposits WHERE goal_id = @gid AND user_id = @uid",
                    conn, tx))
                {
                    cmd.Parameters.AddWithValue("@gid", id);
                    cmd.Parameters.AddWithValue("@uid", userId);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                        trxIds.Add(Convert.ToInt32(reader["transaction_id"]));
                }

                foreach (int trxId in trxIds)
                {
                    string? text = await ReadTransactionText(conn, tx, trxId, userId);

                    await using (var cmd = new MySqlCommand(
                        "DELETE FROM transactions WHERE id = @id AND user_id = @uid", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", trxId);
                        cmd.Parameters.AddWithValue("@uid", userId);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    await SaveLog(conn, tx, userId, "Hapus", trxId, text, null);
                }

                await using (var cmd = new MySqlCommand(
                    "DELETE FROM savings_goals WHERE id = @id AND user_id = @uid", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                TempData["Success"] = "Target tabungan dihapus. Setorannya sudah dikembalikan ke dompet.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menghapus target: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Ambil data untuk halaman ----------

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

        private async Task<List<SavingsGoalItemViewModel>> LoadGoals(MySqlConnection conn)
        {
            var list = new List<SavingsGoalItemViewModel>();

            const string sql =
                "SELECT g.id, g.name, g.target_amount, g.deadline, " +
                "       COALESCE(SUM(t.amount), 0) AS saved " +
                "FROM savings_goals g " +
                "LEFT JOIN savings_deposits d ON d.goal_id = g.id " +
                "LEFT JOIN transactions t ON t.id = d.transaction_id " +
                "WHERE g.user_id = @uid " +
                "GROUP BY g.id, g.name, g.target_amount, g.deadline " +
                "ORDER BY g.name";

            await using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@uid", User.GetUserId());

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new SavingsGoalItemViewModel
                {
                    Id = Convert.ToInt32(reader["id"]),
                    Name = reader["name"].ToString() ?? "",
                    TargetAmount = Convert.ToDecimal(reader["target_amount"]),
                    SavedAmount = Convert.ToDecimal(reader["saved"]),
                    Deadline = reader["deadline"] == DBNull.Value
                        ? null
                        : Convert.ToDateTime(reader["deadline"])
                });
            }

            return list;
        }

        private async Task<List<SavingsDepositItemViewModel>> LoadDeposits(MySqlConnection conn)
        {
            var list = new List<SavingsDepositItemViewModel>();

            const string sql =
                "SELECT d.id, t.trx_date, g.name AS goal_name, w.name AS wallet_name, t.amount " +
                "FROM savings_deposits d " +
                "JOIN savings_goals g ON g.id = d.goal_id " +
                "JOIN transactions t ON t.id = d.transaction_id " +
                "JOIN wallets w ON w.id = t.wallet_id " +
                "WHERE d.user_id = @uid " +
                "ORDER BY t.trx_date DESC, d.id DESC";

            await using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@uid", User.GetUserId());

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new SavingsDepositItemViewModel
                {
                    Id = Convert.ToInt32(reader["id"]),
                    DepositDate = Convert.ToDateTime(reader["trx_date"]),
                    GoalName = reader["goal_name"].ToString() ?? "",
                    WalletName = reader["wallet_name"].ToString() ?? "",
                    Amount = Convert.ToDecimal(reader["amount"])
                });
            }

            return list;
        }

        // ---------- Fungsi bantu database ----------

        private static async Task<string?> GetName(MySqlConnection conn, string table, int id, int userId)
        {
            await using var cmd = new MySqlCommand(
                $"SELECT name FROM {table} WHERE id = @id AND user_id = @uid", conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@uid", userId);
            object? result = await cmd.ExecuteScalarAsync();
            return result?.ToString();
        }

        private static async Task<int> GetOrCreateSavingsCategory(
            MySqlConnection conn, MySqlTransaction tx, int userId)
        {
            await using (var cmd = new MySqlCommand(
                "INSERT IGNORE INTO categories (user_id, name, type) " +
                "VALUES (@uid, @name, 'Pengeluaran')", conn, tx))
            {
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@name", SavingsCategoryName);
                await cmd.ExecuteNonQueryAsync();
            }

            await using var sel = new MySqlCommand(
                "SELECT id FROM categories " +
                "WHERE user_id = @uid AND name = @name AND type = 'Pengeluaran'", conn, tx);
            sel.Parameters.AddWithValue("@uid", userId);
            sel.Parameters.AddWithValue("@name", SavingsCategoryName);
            return Convert.ToInt32(await sel.ExecuteScalarAsync());
        }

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

        private static async Task<string?> ReadTransactionText(
            MySqlConnection conn, MySqlTransaction tx, int id, int userId)
        {
            await using var cmd = new MySqlCommand(
                "SELECT t.type, w.name AS wallet_name, c.name AS category_name, " +
                "       t.trx_date, t.amount, t.note " +
                "FROM transactions t " +
                "JOIN wallets w ON w.id = t.wallet_id " +
                "JOIN categories c ON c.id = t.category_id " +
                "WHERE t.id = @id AND t.user_id = @uid", conn, tx);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@uid", userId);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;

            return reader["type"] + " | " + reader["wallet_name"] + " | " + reader["category_name"] + " | " +
                   Convert.ToDateTime(reader["trx_date"]).ToString("yyyy-MM-dd") + " | Rp " +
                   Convert.ToDecimal(reader["amount"]).ToString("N0", IdCulture) + " | " + reader["note"];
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