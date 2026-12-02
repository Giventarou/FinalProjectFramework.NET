using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyFinanceWeb.Controllers
{
    public class LogController : Controller
    {
        public IActionResult Index(DateTime? filterDate, string? filterAction)
        {
            var logs = new List<TransactionLogItemViewModel>
            {
                new() { Id = 1, ChangedAt = DateTime.Now.AddHours(-1), Action = "Tambah", OldValue = "-", NewValue = "Pengeluaran | Makanan | Dompet Harian | Rp 25.000" },
                new() { Id = 2, ChangedAt = DateTime.Now.AddDays(-1), Action = "Ubah", OldValue = "Pemasukan | Uang Saku | SeaBank | Rp 450.000", NewValue = "Pemasukan | Uang Saku | SeaBank | Rp 500.000" },
                new() { Id = 3, ChangedAt = DateTime.Now.AddDays(-2), Action = "Hapus", OldValue = "Pengeluaran | Transportasi | Dompet Harian | Rp 15.000", NewValue = "-" }
            };

            if (filterDate.HasValue)
                logs = logs.Where(x => x.ChangedAt.Date == filterDate.Value.Date).ToList();
            if (!string.IsNullOrEmpty(filterAction))
                logs = logs.Where(x => x.Action == filterAction).ToList();

            return View(new LogPageViewModel { FilterDate = filterDate, FilterAction = filterAction, Logs = logs });
        }
    }
}