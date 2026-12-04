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
    public class BudgetController : Controller
    {
        private readonly Db _db;

        public BudgetController(Db db)
        {
            _db = db;
        }

        // ---------- Halaman daftar anggaran ----------

        public async Task<IActionResult> Index()
        {
            var vm = new BudgetPageViewModel();
            await FillLists(vm);
            return View(vm);
        }

        // ---------- Simpan (Id = 0 berarti tambah baru, Id > 0 berarti ubah) ----------

        [HttpPost]
        public async Task<IActionResult> Save(BudgetPageViewModel model)
        {
            // MonthYear berbentuk "2026-12", dipecah jadi bulan dan tahun
            if (!DateTime.TryParseExact(model.MonthYear, "yyyy-MM",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime period))
            {
                ModelState.AddModelError(nameof(model.MonthYear), "Bulan dan tahun tidak valid.");
            }

            if (model.CategoryId <= 0)
                ModelState.AddModelError(nameof(model.CategoryId), "Pilih kategori terlebih dahulu.");

            if (!ModelState.IsValid)
            {
                await FillLists(model);
                return View("Index", model);
            }

            int userId = User.GetUserId();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Kategori harus milik user ini dan bertipe Pengeluaran
                await using (var cek = new MySqlCommand(
                    "SELECT COUNT(*) FROM categories " +
                    "WHERE id = @cid AND user_id = @uid AND type = 'Pengeluaran'", conn))
                {
                    cek.Parameters.AddWithValue("@cid", model.CategoryId);
                    cek.Parameters.AddWithValue("@uid", userId);
                    if (Convert.ToInt32(await cek.ExecuteScalarAsync()) == 0)
                    {
                        TempData["Error"] = "Kategori tidak valid. Anggaran hanya untuk kategori Pengeluaran.";
                        return RedirectToAction("Index");
                    }
                }

                if (model.Id == 0)
                {
                    await using var cmd = new MySqlCommand(
                        "INSERT INTO budgets (user_id, category_id, month, year, amount) " +
                        "VALUES (@uid, @cid, @m, @y, @amount)", conn);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@cid", model.CategoryId);
                    cmd.Parameters.AddWithValue("@m", period.Month);
                    cmd.Parameters.AddWithValue("@y", period.Year);
                    cmd.Parameters.AddWithValue("@amount", model.LimitAmount);
                    await cmd.ExecuteNonQueryAsync();

                    TempData["Success"] = "Anggaran berhasil ditambahkan.";
                }
                else
                {
                    await using var cmd = new MySqlCommand(
                        "UPDATE budgets SET category_id = @cid, month = @m, year = @y, amount = @amount " +
                        "WHERE id = @id AND user_id = @uid", conn);
                    cmd.Parameters.AddWithValue("@cid", model.CategoryId);
                    cmd.Parameters.AddWithValue("@m", period.Month);
                    cmd.Parameters.AddWithValue("@y", period.Year);
                    cmd.Parameters.AddWithValue("@amount", model.LimitAmount);
                    cmd.Parameters.AddWithValue("@id", model.Id);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    await cmd.ExecuteNonQueryAsync();

                    TempData["Success"] = "Anggaran berhasil diubah.";
                }
            }
            catch (MySqlException ex) when (ex.Number == 1062)
            {
                // 1062 = anggaran kategori ini di bulan itu sudah ada
                TempData["Error"] = "Anggaran untuk kategori ini di bulan tersebut sudah ada. " +
                                    "Klik tombol Ubah di barisnya untuk mengganti batasnya.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menyimpan anggaran: " + ex.Message;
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
                    "DELETE FROM budgets WHERE id = @id AND user_id = @uid", conn);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.Parameters.AddWithValue("@uid", User.GetUserId());
                await cmd.ExecuteNonQueryAsync();

                TempData["Success"] = "Anggaran berhasil dihapus.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menghapus anggaran: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Ambil data ----------

        // Mengisi dropdown kategori dan daftar anggaran
        private async Task FillLists(BudgetPageViewModel vm)
        {
            vm.ExpenseCategories = new List<CategoryItemViewModel>();
            vm.Budgets = new List<BudgetItemViewModel>();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();
                int userId = User.GetUserId();

                // Dropdown: hanya kategori Pengeluaran milik user
                await using (var cmd = new MySqlCommand(
                    "SELECT id, name, type FROM categories " +
                    "WHERE user_id = @uid AND type = 'Pengeluaran' ORDER BY name", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        vm.ExpenseCategories.Add(new CategoryItemViewModel
                        {
                            Id = Convert.ToInt32(reader["id"]),
                            Name = reader["name"].ToString() ?? "",
                            Type = reader["type"].ToString() ?? "Pengeluaran"
                        });
                    }
                }

                // Daftar anggaran. "Terpakai" dihitung dari transaksi Pengeluaran
                // di kategori dan bulan yang sama.
                const string sql =
                    "SELECT b.id, b.category_id, c.name, b.month, b.year, b.amount, " +
                    "  COALESCE((SELECT SUM(t.amount) FROM transactions t " +
                    "            WHERE t.user_id = b.user_id AND t.category_id = b.category_id " +
                    "              AND t.type = 'Pengeluaran' " +
                    "              AND MONTH(t.trx_date) = b.month AND YEAR(t.trx_date) = b.year), 0) AS spent " +
                    "FROM budgets b " +
                    "JOIN categories c ON c.id = b.category_id " +
                    "WHERE b.user_id = @uid " +
                    "ORDER BY b.year DESC, b.month DESC, c.name";

                await using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        int month = Convert.ToInt32(reader["month"]);
                        int year = Convert.ToInt32(reader["year"]);

                        vm.Budgets.Add(new BudgetItemViewModel
                        {
                            Id = Convert.ToInt32(reader["id"]),
                            CategoryId = Convert.ToInt32(reader["category_id"]),
                            CategoryName = reader["name"].ToString() ?? "",
                            MonthYear = $"{year:0000}-{month:00}",
                            LimitAmount = Convert.ToDecimal(reader["amount"]),
                            SpentAmount = Convert.ToDecimal(reader["spent"])
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal memuat anggaran: " + ex.Message;
            }
        }
    }
}