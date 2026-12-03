using System.Security.Claims;
using DailyFinanceWeb.Data;
using DailyFinanceWeb.Helpers;
using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace DailyFinanceWeb.Controllers
{
    [AllowAnonymous]
    public class AccountController : Controller
    {
        private const string AdminCode = "ADMIN2026";

        // Kategori bawaan untuk akun User baru: { nama, tipe }
        private static readonly string[,] DefaultCategories =
        {
            { "Makanan", "Pengeluaran" },
            { "Transportasi", "Pengeluaran" },
            { "Pendidikan", "Pengeluaran" },
            { "Lainnya", "Pengeluaran" },
            { "Gaji", "Pemasukan" },
            { "Uang Saku", "Pemasukan" },
            { "Lainnya", "Pemasukan" }
        };

        private readonly Db _db;

        public AccountController(Db db)
        {
            _db = db;
        }

        // ---------- Login ----------

        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                    return RedirectToAction("Index", "Settings");

                return RedirectToAction("Index", "Dashboard");
            }

            return View(new LoginViewModel());
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            int userId = 0;
            string name = "";
            string username = "";
            string role = "User";
            bool berhasil = false;

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                await using var cmd = new MySqlCommand(
                    "SELECT id, name, username, password_hash, role " +
                    "FROM users WHERE username = @username", conn);
                cmd.Parameters.AddWithValue("@username", model.Username.Trim());

                await using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    string hash = reader["password_hash"].ToString() ?? "";
                    if (PasswordHelper.Verify(model.Password, hash))
                    {
                        userId = Convert.ToInt32(reader["id"]);
                        name = reader["name"].ToString() ?? "";
                        username = reader["username"].ToString() ?? "";
                        role = reader["role"].ToString() ?? "User";
                        berhasil = true;
                    }
                }
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Tidak bisa terhubung ke database: " + ex.Message;
                return View(model);
            }

            if (!berhasil)
            {
                ViewBag.Error = "Username atau password salah.";
                return View(model);
            }

            // Data user disimpan di cookie login
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, name),
                new Claim("Username", username),
                new Claim(ClaimTypes.Role, role)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));

            if (role == "Admin")
                return RedirectToAction("Index", "Settings");

            return RedirectToAction("Index", "Dashboard");
        }

        // ---------- Registrasi ----------

        [HttpGet]
        public IActionResult Register() => View(new RegisterViewModel());

        [HttpPost]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            if (model.Role == "Admin" && model.AdminCode != AdminCode)
            {
                ViewBag.Error = "Kode Admin salah. Pendaftaran sebagai Admin ditolak.";
                return View(model);
            }

            string role = model.Role == "Admin" ? "Admin" : "User";

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Cek dulu apakah username sudah dipakai
                await using (var cek = new MySqlCommand(
                    "SELECT COUNT(*) FROM users WHERE username = @username", conn))
                {
                    cek.Parameters.AddWithValue("@username", model.Username.Trim());
                    if (Convert.ToInt32(await cek.ExecuteScalarAsync()) > 0)
                    {
                        ViewBag.Error = "Username sudah dipakai, pilih yang lain.";
                        return View(model);
                    }
                }

                // Akun, kategori bawaan, dan dompet bawaan disimpan sekaligus.
                // Kalau salah satu gagal, semuanya dibatalkan.
                await using var tx = await conn.BeginTransactionAsync();

                int userId;
                await using (var cmd = new MySqlCommand(
                    "INSERT INTO users (name, username, password_hash, role) " +
                    "VALUES (@name, @username, @hash, @role)", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("@username", model.Username.Trim());
                    cmd.Parameters.AddWithValue("@hash", PasswordHelper.Hash(model.Password));
                    cmd.Parameters.AddWithValue("@role", role);
                    await cmd.ExecuteNonQueryAsync();
                    userId = (int)cmd.LastInsertedId;
                }

                // Data bawaan hanya untuk akun User (Admin tidak mencatat keuangan)
                if (role == "User")
                {
                    for (int i = 0; i < DefaultCategories.GetLength(0); i++)
                    {
                        await using var cmd = new MySqlCommand(
                            "INSERT INTO categories (user_id, name, type) " +
                            "VALUES (@uid, @name, @type)", conn, tx);
                        cmd.Parameters.AddWithValue("@uid", userId);
                        cmd.Parameters.AddWithValue("@name", DefaultCategories[i, 0]);
                        cmd.Parameters.AddWithValue("@type", DefaultCategories[i, 1]);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    await using var wallet = new MySqlCommand(
                        "INSERT INTO wallets (user_id, name, type, initial_balance) " +
                        "VALUES (@uid, 'Dompet Harian', 'Cash', 0)", conn, tx);
                    wallet.Parameters.AddWithValue("@uid", userId);
                    await wallet.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Gagal mendaftar: " + ex.Message;
                return View(model);
            }

            TempData["Success"] = "Pendaftaran berhasil! Silakan login.";
            return RedirectToAction("Login");
        }

        // ---------- Logout ----------

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }
    }
}