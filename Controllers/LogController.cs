using DailyFinanceWeb.Data;
using DailyFinanceWeb.Helpers;
using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace DailyFinanceWeb.Controllers
{
    [Authorize]
    public class LogController : Controller
    {
        private static readonly string[] AllowedActions = { "Tambah", "Ubah", "Hapus" };

        private readonly Db _db;

        public LogController(Db db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index(DateTime? filterDate, string? filterAction)
        {
            var logs = new List<TransactionLogItemViewModel>();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                string sql =
                    "SELECT id, logged_at, action, old_value, new_value " +
                    "FROM transaction_logs " +
                    "WHERE user_id = @uid";

                await using var cmd = new MySqlCommand { Connection = conn };
                cmd.Parameters.AddWithValue("@uid", User.GetUserId());

                if (filterDate.HasValue)
                {
                    sql += " AND DATE(logged_at) = @date";
                    cmd.Parameters.AddWithValue("@date", filterDate.Value.Date);
                }

                if (!string.IsNullOrEmpty(filterAction) && AllowedActions.Contains(filterAction))
                {
                    sql += " AND action = @action";
                    cmd.Parameters.AddWithValue("@action", filterAction);
                }

                sql += " ORDER BY logged_at DESC, id DESC LIMIT 500";
                cmd.CommandText = sql;

                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    string oldValue = reader["old_value"]?.ToString() ?? "";
                    string newValue = reader["new_value"]?.ToString() ?? "";

                    logs.Add(new TransactionLogItemViewModel
                    {
                        Id = Convert.ToInt32(reader["id"]),
                        ChangedAt = Convert.ToDateTime(reader["logged_at"]),
                        Action = reader["action"].ToString() ?? "",
                        OldValue = string.IsNullOrEmpty(oldValue) ? "-" : oldValue,
                        NewValue = string.IsNullOrEmpty(newValue) ? "-" : newValue
                    });
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal memuat riwayat transaksi: " + ex.Message;
            }

            return View(new LogPageViewModel
            {
                FilterDate = filterDate,
                FilterAction = filterAction,
                Logs = logs
            });
        }
    }
}