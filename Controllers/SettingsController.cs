using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;

namespace DailyFinanceWeb.Controllers
{
    public class SettingsController : Controller
    {
        public IActionResult Index(bool demoAdmin = false)
        {
            if (demoAdmin)
            {
                ViewBag.DemoRole = "Admin";
                ViewBag.DemoUser = "Admin Sistem";
            }

            var vm = new SettingsPageViewModel
            {
                Name = demoAdmin ? "Admin Sistem" : "Jefri Simbolon",
                Username = demoAdmin ? "admin" : "jefrisimbolon",
                IsAdmin = demoAdmin,
                MyActivities = new List<ActivityLogItemViewModel>
                {
                    new() { LoggedAt = DateTime.Now.AddMinutes(-15), Activity = "Login ke sistem" },
                    new() { LoggedAt = DateTime.Now.AddDays(-1), Activity = "Ubah profil" }
                },
                Users = new List<UserItemViewModel>
                {
                    new() { Id = 1, Name = "Jefri Rialdi Simbolon", Username = "jefrisimbolon", Role = "User", CreatedAt = DateTime.Today.AddDays(-10) },
                    new() { Id = 2, Name = "Given Asser Sianturi", Username = "giventarou", Role = "User", CreatedAt = DateTime.Today.AddDays(-10) },
                    new() { Id = 3, Name = "Administrator", Username = "admin", Role = "Admin", CreatedAt = DateTime.Today.AddDays(-12) }
                },
                AllActivities = new List<ActivityLogItemViewModel>
                {
                    new() { LoggedAt = DateTime.Now.AddMinutes(-15), Username = "jefrisimbolon", Activity = "Login ke sistem" },
                    new() { LoggedAt = DateTime.Now.AddHours(-2), Username = "giventarou", Activity = "Logout dari sistem" }
                }
            };
            return View(vm);
        }

        [HttpPost]
        public IActionResult UpdateProfile(SettingsPageViewModel model)
        {
            TempData["Success"] = "Simulasi: Profil berhasil diperbarui.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult ChangePassword(SettingsPageViewModel model)
        {
            TempData["Success"] = "Simulasi: Password berhasil diganti.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult SaveUser(SettingsPageViewModel model)
        {
            TempData["Success"] = $"Simulasi: Data user '{model.UserUsername}' berhasil disimpan.";
            return RedirectToAction("Index", new { demoAdmin = true });
        }

        [HttpPost]
        public IActionResult DeleteUser(int id)
        {
            TempData["Success"] = "Simulasi: User berhasil dihapus.";
            return RedirectToAction("Index", new { demoAdmin = true });
        }
    }
}