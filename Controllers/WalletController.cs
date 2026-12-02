using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;

namespace DailyFinanceWeb.Controllers
{
    public class WalletController : Controller
    {
        public IActionResult Index()
        {
            var vm = new WalletPageViewModel
            {
                Wallets = new List<WalletItemViewModel>
                {
                    new() { Id = 1, Name = "Dompet Harian", Type = "Cash", InitialBalance = 500000, CurrentBalance = 350000 },
                    new() { Id = 2, Name = "SeaBank", Type = "Bank", InitialBalance = 2000000, CurrentBalance = 2450000 },
                    new() { Id = 3, Name = "Dana", Type = "E-Wallet", InitialBalance = 150000, CurrentBalance = 85000 }
                }
            };
            return View(vm);
        }

        [HttpPost]
        public IActionResult Save(WalletPageViewModel model)
        {
            TempData["Success"] = $"Simulasi: Dompet '{model.Name}' berhasil disimpan.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult Delete(int id)
        {
            TempData["Success"] = "Simulasi: Dompet berhasil dihapus.";
            return RedirectToAction("Index");
        }
    }
}