using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;

namespace DailyFinanceWeb.Controllers
{
    public class BudgetController : Controller
    {
        public IActionResult Index()
        {
            var vm = new BudgetPageViewModel
            {
                ExpenseCategories = new List<CategoryItemViewModel>
                {
                    new() { Id = 1, Name = "Makanan", Type = "Pengeluaran" },
                    new() { Id = 2, Name = "Transportasi", Type = "Pengeluaran" },
                    new() { Id = 5, Name = "Pendidikan", Type = "Pengeluaran" }
                },
                Budgets = new List<BudgetItemViewModel>
                {
                    new() { Id = 1, CategoryId = 1, CategoryName = "Makanan", MonthYear = DateTime.Today.ToString("yyyy-MM"), LimitAmount = 800000, SpentAmount = 680000 },
                    new() { Id = 2, CategoryId = 2, CategoryName = "Transportasi", MonthYear = DateTime.Today.ToString("yyyy-MM"), LimitAmount = 300000, SpentAmount = 335000 },
                    new() { Id = 3, CategoryId = 5, CategoryName = "Pendidikan", MonthYear = DateTime.Today.ToString("yyyy-MM"), LimitAmount = 500000, SpentAmount = 200000 }
                }
            };
            return View(vm);
        }

        [HttpPost]
        public IActionResult Save(BudgetPageViewModel model)
        {
            TempData["Success"] = "Simulasi: Anggaran berhasil disimpan.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult Delete(int id)
        {
            TempData["Success"] = "Simulasi: Anggaran berhasil dihapus.";
            return RedirectToAction("Index");
        }
    }
}