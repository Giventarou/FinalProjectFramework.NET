using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;

namespace DailyFinanceWeb.Controllers
{
    public class SavingsController : Controller
    {
        public IActionResult Index()
        {
            var vm = new SavingsPageViewModel
            {
                Wallets = new List<WalletItemViewModel>
                {
                    new() { Id = 1, Name = "Dompet Harian", CurrentBalance = 350000 },
                    new() { Id = 2, Name = "SeaBank", CurrentBalance = 2450000 }
                },
                Goals = new List<SavingsGoalItemViewModel>
                {
                    new() { Id = 1, Name = "Laptop Baru", TargetAmount = 8000000, SavedAmount = 3200000, Deadline = DateTime.Today.AddMonths(4) },
                    new() { Id = 2, Name = "Dana Darurat", TargetAmount = 1500000, SavedAmount = 1500000, Deadline = DateTime.Today.AddMonths(1) }
                }
            };
            return View(vm);
        }

        [HttpPost]
        public IActionResult SaveGoal(SavingsPageViewModel model)
        {
            TempData["Success"] = $"Simulasi: Target '{model.Name}' berhasil disimpan.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult Deposit(SavingsPageViewModel model)
        {
            TempData["Success"] = $"Simulasi: Setoran Rp {model.DepositAmount:N0} berhasil.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult DeleteGoal(int id)
        {
            TempData["Success"] = "Simulasi: Target tabungan dihapus.";
            return RedirectToAction("Index");
        }
    }
}