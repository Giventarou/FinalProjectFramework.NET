using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;

namespace DailyFinanceWeb.Controllers
{
    public class DashboardController : Controller
    {
        public IActionResult Index()
        {
            var vm = new DashboardViewModel
            {
                TotalBalance = 2885000,
                MonthlyIncome = 3500000,
                MonthlyExpense = 1215000,
                TotalSavings = 1500000,
                ChartLabels = new List<string> { "Jul", "Agu", "Sep", "Okt", "Nov", "Des" },
                ChartIncomeData = new List<decimal> { 2500000, 2800000, 3000000, 2700000, 3200000, 3500000 },
                ChartExpenseData = new List<decimal> { 1800000, 1950000, 2100000, 1600000, 1750000, 1215000 },
                RecentTransactions = new List<TransactionItemViewModel>
                {
                    new() { TransactionDate = DateTime.Today, Type = "Pengeluaran", WalletName = "Dompet Harian", CategoryName = "Makanan", Amount = 25000, Description = "Makan siang" },
                    new() { TransactionDate = DateTime.Today.AddDays(-1), Type = "Pemasukan", WalletName = "SeaBank", CategoryName = "Uang Saku", Amount = 500000, Description = "Kiriman bulanan" }
                }
            };
            return View(vm);
        }
    }
}