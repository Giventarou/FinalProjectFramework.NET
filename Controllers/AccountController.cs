using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Mvc;

namespace DailyFinanceWeb.Controllers
{
    public class AccountController : Controller
    {
        [HttpGet]
        public IActionResult Login() => View(new LoginViewModel());

        [HttpPost]
        public IActionResult Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Register() => View(new RegisterViewModel());

        [HttpPost]
        public IActionResult Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);
            if (model.Role == "Admin" && model.AdminCode != "ADMIN2026")
            {
                ViewBag.Error = "Kode Admin salah. Pendaftaran sebagai Admin ditolak.";
                return View(model);
            }
            TempData["Success"] = "Simulasi pendaftaran berhasil! Silakan login.";
            return RedirectToAction("Login");
        }

        [HttpPost]
        public IActionResult Logout() => RedirectToAction("Login");
    }
}