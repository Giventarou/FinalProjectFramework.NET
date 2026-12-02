using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;

namespace DailyFinanceWeb.Controllers
{
    public class CategoryController : Controller
    {
        public IActionResult Index()
        {
            var vm = new CategoryPageViewModel
            {
                Categories = new List<CategoryItemViewModel>
                {
                    new() { Id = 1, Name = "Makanan", Type = "Pengeluaran" },
                    new() { Id = 2, Name = "Transportasi", Type = "Pengeluaran" },
                    new() { Id = 3, Name = "Uang Saku", Type = "Pemasukan" },
                    new() { Id = 4, Name = "Gaji", Type = "Pemasukan" }
                }
            };
            return View(vm);
        }

        [HttpPost]
        public IActionResult Save(CategoryPageViewModel model)
        {
            TempData["Success"] = $"Simulasi: Kategori '{model.Name}' berhasil disimpan.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult Delete(int id)
        {
            TempData["Success"] = "Simulasi: Kategori berhasil dihapus.";
            return RedirectToAction("Index");
        }
    }
}