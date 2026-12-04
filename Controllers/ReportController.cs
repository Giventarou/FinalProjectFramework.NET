using DailyFinanceWeb.Data;
using DailyFinanceWeb.Helpers;
using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace DailyFinanceWeb.Controllers
{
    [Authorize]
    public class ReportController : Controller
    {
        private static readonly string[] PeriodTypes = { "Harian", "Bulanan", "Tahunan" };

        private readonly Db _db;

        public ReportController(Db db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index(string? periodType, DateTime? startDate, DateTime? endDate)
        {
            DateTime today = DateTime.Today;

            var vm = new ReportPageViewModel
            {
                PeriodType = periodType != null && PeriodTypes.Contains(periodType) ? periodType : "Bulanan",
                StartDate = (startDate ?? new DateTime(today.Year, today.Month, 1)).Date,
                EndDate = (endDate ?? today).Date
            };

            // Kalau tanggal awal lebih besar dari tanggal akhir, ditukar
            if (vm.StartDate > vm.EndDate)
            {
                TempData["Error"] = "Tanggal awal tidak boleh setelah tanggal akhir. Tanggalnya sudah ditukar.";
                (vm.StartDate, vm.EndDate) = (vm.EndDate, vm.StartDate);
            }

            int userId = User.GetUserId();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Total pemasukan dan pengeluaran di periode ini
                await using (var cmd = new MySqlCommand(
                    "SELECT " +
                    "  COALESCE(SUM(CASE WHEN type = 'Pemasukan' THEN amount END), 0) AS income, " +
                    "  COALESCE(SUM(CASE WHEN type = 'Pengeluaran' THEN amount END), 0) AS expense " +
                    "FROM transactions " +
                    "WHERE user_id = @uid AND trx_date BETWEEN @start AND @end", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@start", vm.StartDate);
                    cmd.Parameters.AddWithValue("@end", vm.EndDate);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        vm.TotalIncome = Convert.ToDecimal(reader["income"]);
                        vm.TotalExpense = Convert.ToDecimal(reader["expense"]);
                    }
                }

                // Pengeluaran per kategori (untuk grafik)
                await using (var cmd = new MySqlCommand(
                    "SELECT c.name, SUM(t.amount) AS total " +
                    "FROM transactions t " +
                    "JOIN categories c ON c.id = t.category_id " +
                    "WHERE t.user_id = @uid AND t.type = 'Pengeluaran' " +
                    "  AND t.trx_date BETWEEN @start AND @end " +
                    "GROUP BY c.id, c.name " +
                    "ORDER BY total DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@start", vm.StartDate);
                    cmd.Parameters.AddWithValue("@end", vm.EndDate);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        vm.ExpenseByCategory.Add(new CategorySummaryItem
                        {
                            CategoryName = reader["name"].ToString() ?? "",
                            TotalAmount = Convert.ToDecimal(reader["total"])
                        });
                    }
                }

                // Rincian transaksi di periode ini
                await using (var cmd = new MySqlCommand(
                    "SELECT t.id, t.trx_date, t.type, w.name AS wallet_name, " +
                    "       c.name AS category_name, t.amount, t.note " +
                    "FROM transactions t " +
                    "JOIN wallets w ON w.id = t.wallet_id " +
                    "JOIN categories c ON c.id = t.category_id " +
                    "WHERE t.user_id = @uid AND t.trx_date BETWEEN @start AND @end " +
                    "ORDER BY t.trx_date DESC, t.id DESC " +
                    "LIMIT 1000", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@start", vm.StartDate);
                    cmd.Parameters.AddWithValue("@end", vm.EndDate);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        vm.Transactions.Add(new TransactionItemViewModel
                        {
                            Id = Convert.ToInt32(reader["id"]),
                            TransactionDate = Convert.ToDateTime(reader["trx_date"]),
                            Type = reader["type"].ToString() ?? "Pengeluaran",
                            WalletName = reader["wallet_name"].ToString() ?? "",
                            CategoryName = reader["category_name"].ToString() ?? "",
                            Amount = Convert.ToDecimal(reader["amount"]),
                            Description = reader["note"].ToString() ?? ""
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal memuat laporan: " + ex.Message;
            }

            return View(vm);
        }
    }
}