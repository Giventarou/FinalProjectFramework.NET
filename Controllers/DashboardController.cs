using DailyFinanceWeb.Data;
using DailyFinanceWeb.Helpers;
using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace DailyFinanceWeb.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private static readonly string[] MonthNames =
        {
            "Jan", "Feb", "Mar", "Apr", "Mei", "Jun",
            "Jul", "Agu", "Sep", "Okt", "Nov", "Des"
        };

        private readonly Db _db;

        public DashboardController(Db db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            if (User.IsInRole("Admin"))
                return RedirectToAction("Index", "Settings");

            var vm = new DashboardViewModel();
            int userId = User.GetUserId();

            DateTime today = DateTime.Today;
            DateTime monthStart = new DateTime(today.Year, today.Month, 1);
            DateTime nextMonth = monthStart.AddMonths(1);
            DateTime chartStart = monthStart.AddMonths(-5); // 6 bulan terakhir, termasuk bulan ini

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Total saldo = jumlah saldo awal semua dompet + (pemasukan - pengeluaran)
                decimal initial;
                await using (var cmd = new MySqlCommand(
                    "SELECT COALESCE(SUM(initial_balance), 0) FROM wallets WHERE user_id = @uid", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    initial = Convert.ToDecimal(await cmd.ExecuteScalarAsync());
                }

                decimal net;
                await using (var cmd = new MySqlCommand(
                    "SELECT COALESCE(SUM(CASE " +
                    "  WHEN type = 'Pemasukan' THEN amount " +
                    "  WHEN type = 'Pengeluaran' THEN -amount END), 0) " +
                    "FROM transactions WHERE user_id = @uid", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    net = Convert.ToDecimal(await cmd.ExecuteScalarAsync());
                }

                vm.TotalBalance = initial + net;

                // Pemasukan dan pengeluaran bulan ini
                await using (var cmd = new MySqlCommand(
                    "SELECT " +
                    "  COALESCE(SUM(CASE WHEN type = 'Pemasukan' THEN amount END), 0) AS income, " +
                    "  COALESCE(SUM(CASE WHEN type = 'Pengeluaran' THEN amount END), 0) AS expense " +
                    "FROM transactions " +
                    "WHERE user_id = @uid AND trx_date >= @from AND trx_date < @to", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@from", monthStart);
                    cmd.Parameters.AddWithValue("@to", nextMonth);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        vm.MonthlyIncome = Convert.ToDecimal(reader["income"]);
                        vm.MonthlyExpense = Convert.ToDecimal(reader["expense"]);
                    }
                }

                // Total tabungan terkumpul = jumlah semua setoran tabungan
                await using (var cmd = new MySqlCommand(
                    "SELECT COALESCE(SUM(t.amount), 0) " +
                    "FROM savings_deposits d " +
                    "JOIN transactions t ON t.id = d.transaction_id " +
                    "WHERE d.user_id = @uid", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    vm.TotalSavings = Convert.ToDecimal(await cmd.ExecuteScalarAsync());
                }

                // Data grafik: pemasukan dan pengeluaran per bulan (6 bulan terakhir)
                var income = new Dictionary<string, decimal>();
                var expense = new Dictionary<string, decimal>();

                await using (var cmd = new MySqlCommand(
                    "SELECT YEAR(trx_date) AS y, MONTH(trx_date) AS m, type, SUM(amount) AS total " +
                    "FROM transactions " +
                    "WHERE user_id = @uid AND trx_date >= @from AND trx_date < @to " +
                    "GROUP BY YEAR(trx_date), MONTH(trx_date), type", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@from", chartStart);
                    cmd.Parameters.AddWithValue("@to", nextMonth);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        string key = $"{Convert.ToInt32(reader["y"])}-{Convert.ToInt32(reader["m"])}";
                        decimal total = Convert.ToDecimal(reader["total"]);

                        if (reader["type"].ToString() == "Pemasukan") income[key] = total;
                        else expense[key] = total;
                    }
                }

                for (int i = 0; i < 6; i++)
                {
                    DateTime month = chartStart.AddMonths(i);
                    string key = $"{month.Year}-{month.Month}";

                    vm.ChartLabels.Add(MonthNames[month.Month - 1]);
                    vm.ChartIncomeData.Add(income.TryGetValue(key, out decimal inc) ? inc : 0);
                    vm.ChartExpenseData.Add(expense.TryGetValue(key, out decimal exp) ? exp : 0);
                }

                // 5 transaksi terakhir
                await using (var cmd = new MySqlCommand(
                    "SELECT t.id, t.trx_date, t.type, w.name AS wallet_name, " +
                    "       c.name AS category_name, t.amount, t.note " +
                    "FROM transactions t " +
                    "JOIN wallets w ON w.id = t.wallet_id " +
                    "JOIN categories c ON c.id = t.category_id " +
                    "WHERE t.user_id = @uid " +
                    "ORDER BY t.trx_date DESC, t.id DESC " +
                    "LIMIT 5", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        vm.RecentTransactions.Add(new TransactionItemViewModel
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
                TempData["Error"] = "Gagal memuat dashboard: " + ex.Message;
            }

            return View(vm);
        }
    }
}