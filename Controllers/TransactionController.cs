using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;

namespace DailyFinanceWeb.Controllers
{
    public class TransactionController : Controller
    {
        public IActionResult Index()
        {
            var vm = new TransactionPageViewModel
            {
                Wallets = new List<WalletItemViewModel>
                {
                    new() { Id = 1, Name = "Dompet Harian", CurrentBalance = 350000 },
                    new() { Id = 2, Name = "SeaBank", CurrentBalance = 2450000 }
                },
                Categories = new List<CategoryItemViewModel>
                {
                    new() { Id = 1, Name = "Makanan", Type = "Pengeluaran" },
                    new() { Id = 2, Name = "Transportasi", Type = "Pengeluaran" },
                    new() { Id = 3, Name = "Uang Saku", Type = "Pemasukan" },
                    new() { Id = 4, Name = "Gaji", Type = "Pemasukan" }
                },
                Transactions = new List<TransactionItemViewModel>
                {
                    new() { Id = 1, TransactionDate = DateTime.Today, Type = "Pengeluaran", WalletId = 1, WalletName = "Dompet Harian", CategoryId = 1, CategoryName = "Makanan", Amount = 25000, Description = "Makan siang di kantin" },
                    new() { Id = 2, TransactionDate = DateTime.Today.AddDays(-1), Type = "Pemasukan", WalletId = 2, WalletName = "SeaBank", CategoryId = 3, CategoryName = "Uang Saku", Amount = 500000, Description = "Kiriman bulanan" }
                }
            };
            return View(vm);
        }

        [HttpPost]
        public IActionResult Save(TransactionPageViewModel model)
        {
            TempData["Success"] = $"Simulasi: Transaksi Rp {model.Amount:N0} berhasil disimpan.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult Delete(int id)
        {
            TempData["Success"] = "Simulasi: Transaksi berhasil dihapus.";
            return RedirectToAction("Index");
        }
    }
}