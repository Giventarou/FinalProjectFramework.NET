using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;

namespace DailyFinanceWeb.Controllers
{
    public class ReportController : Controller
    {
        public IActionResult Index(DateTime? startDate, DateTime? endDate)
        {
            var vm = new ReportPageViewModel
            {
                StartDate = startDate ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1),
                EndDate = endDate ?? DateTime.Today,
                TotalIncome = 3500000,
                TotalExpense = 1215000,
                ExpenseByCategory = new List<CategorySummaryItem>
                {
                    new() { CategoryName = "Makanan", TotalAmount = 680000 },
                    new() { CategoryName = "Transportasi", TotalAmount = 335000 },
                    new() { CategoryName = "Pendidikan", TotalAmount = 200000 }
                },
                Transactions = new List<TransactionItemViewModel>
                {
                    new() { TransactionDate = DateTime.Today, Type = "Pengeluaran", CategoryName = "Makanan", WalletName = "Dompet Harian", Amount = 25000 },
                    new() { TransactionDate = DateTime.Today.AddDays(-1), Type = "Pemasukan", CategoryName = "Uang Saku", WalletName = "SeaBank", Amount = 500000 }
                }
            };
            return View(vm);
        }
    }
}