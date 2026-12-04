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
    [Authorize]
    public class SettingsController : Controller
    {
        private static readonly string[] AllowedRoles = { "User", "Admin" };

        // Tabel milik user yang dihapus saat akun dihapus, urutannya sengaja begini:
        // transaksi dulu, baru dompet dan kategori yang dipakainya.
        private static readonly string[] UserTables =
        {
            "transactions", "budgets", "savings_goals", "categories",
            "wallets", "transaction_logs", "activity_logs"
        };

        private readonly Db _db;

        public SettingsController(Db db)
        {
            _db = db;
        }

        // ---------- Halaman pengaturan ----------

        public async Task<IActionResult> Index()
        {
            int userId = User.GetUserId();
            bool isAdmin = User.IsInRole("Admin");

            var vm = new SettingsPageViewModel { IsAdmin = isAdmin };

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Profil
                await using (var cmd = new MySqlCommand(
                    "SELECT name, username FROM users WHERE id = @uid", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    if (await reader.ReadAsync())
                    {
                        vm.Name = reader["name"].ToString() ?? "";
                        vm.Username = reader["username"].ToString() ?? "";
                    }
                }

                // Aktivitas saya
                await using (var cmd = new MySqlCommand(
                    "SELECT logged_at, activity FROM activity_logs " +
                    "WHERE user_id = @uid ORDER BY logged_at DESC, id DESC LIMIT 100", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);

                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        vm.MyActivities.Add(new ActivityLogItemViewModel
                        {
                            LoggedAt = Convert.ToDateTime(reader["logged_at"]),
                            Username = vm.Username,
                            Activity = reader["activity"].ToString() ?? ""
                        });
                    }
                }

                if (isAdmin)
                {
                    // Daftar semua pengguna
                    await using (var cmd = new MySqlCommand(
                        "SELECT id, name, username, role, created_at FROM users ORDER BY role, name", conn))
                    {
                        await using var reader = await cmd.ExecuteReaderAsync();
                        while (await reader.ReadAsync())
                        {
                            vm.Users.Add(new UserItemViewModel
                            {
                                Id = Convert.ToInt32(reader["id"]),
                                Name = reader["name"].ToString() ?? "",
                                Username = reader["username"].ToString() ?? "",
                                Role = reader["role"].ToString() ?? "User",
                                CreatedAt = Convert.ToDateTime(reader["created_at"])
                            });
                        }
                    }

                    // Aktivitas semua pengguna
                    await using (var cmd = new MySqlCommand(
                        "SELECT a.logged_at, u.username, a.activity " +
                        "FROM activity_logs a JOIN users u ON u.id = a.user_id " +
                        "ORDER BY a.logged_at DESC, a.id DESC LIMIT 200", conn))
                    {
                        await using var reader = await cmd.ExecuteReaderAsync();
                        while (await reader.ReadAsync())
                        {
                            vm.AllActivities.Add(new ActivityLogItemViewModel
                            {
                                LoggedAt = Convert.ToDateTime(reader["logged_at"]),
                                Username = reader["username"].ToString() ?? "",
                                Activity = reader["activity"].ToString() ?? ""
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal memuat pengaturan: " + ex.Message;
            }

            return View(vm);
        }

        // ---------- Ubah profil ----------

        [HttpPost]
        public async Task<IActionResult> UpdateProfile(SettingsPageViewModel model)
        {
            string name = (model.Name ?? "").Trim();

            if (name.Length == 0 || name.Length > 100)
            {
                TempData["Error"] = "Nama lengkap wajib diisi (maksimal 100 karakter).";
                return RedirectToAction("Index");
            }

            int userId = User.GetUserId();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                await using (var cmd = new MySqlCommand(
                    "UPDATE users SET name = @name WHERE id = @uid", conn))
                {
                    cmd.Parameters.AddWithValue("@name", name);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                await ActivityLogger.LogAsync(conn, userId, "Ubah profil");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menyimpan profil: " + ex.Message;
                return RedirectToAction("Index");
            }

            // Nama di menu samping ikut berubah
            await RefreshSignIn(name, User.FindFirstValue("Username") ?? "");

            TempData["Success"] = "Profil berhasil diperbarui.";
            return RedirectToAction("Index");
        }

        // ---------- Ganti password ----------

        [HttpPost]
        public async Task<IActionResult> ChangePassword(SettingsPageViewModel model)
        {
            string oldPw = model.OldPassword ?? "";
            string newPw = model.NewPassword ?? "";
            string confirm = model.ConfirmPassword ?? "";

            if (oldPw.Length == 0 || newPw.Length == 0 || confirm.Length == 0)
            {
                TempData["Error"] = "Semua kolom password wajib diisi.";
                return RedirectToAction("Index");
            }

            if (newPw.Length < 6)
            {
                TempData["Error"] = "Password baru minimal 6 karakter.";
                return RedirectToAction("Index");
            }

            if (newPw != confirm)
            {
                TempData["Error"] = "Konfirmasi password baru tidak sama.";
                return RedirectToAction("Index");
            }

            int userId = User.GetUserId();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                string? hash;
                await using (var cmd = new MySqlCommand(
                    "SELECT password_hash FROM users WHERE id = @uid", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    hash = (await cmd.ExecuteScalarAsync())?.ToString();
                }

                if (hash == null || !PasswordHelper.Verify(oldPw, hash))
                {
                    TempData["Error"] = "Password lama salah.";
                    return RedirectToAction("Index");
                }

                await using (var cmd = new MySqlCommand(
                    "UPDATE users SET password_hash = @hash WHERE id = @uid", conn))
                {
                    cmd.Parameters.AddWithValue("@hash", PasswordHelper.Hash(newPw));
                    cmd.Parameters.AddWithValue("@uid", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                await ActivityLogger.LogAsync(conn, userId, "Ganti password");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal mengganti password: " + ex.Message;
                return RedirectToAction("Index");
            }

            TempData["Success"] = "Password berhasil diganti.";
            return RedirectToAction("Index");
        }

        // ---------- Tambah atau ubah pengguna (khusus Admin) ----------

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> SaveUser(SettingsPageViewModel model)
        {
            string name = (model.UserFullName ?? "").Trim();
            string username = (model.UserUsername ?? "").Trim();
            string password = model.UserPassword ?? "";
            string role = AllowedRoles.Contains(model.UserRole) ? model.UserRole : "User";
            int adminId = User.GetUserId();
            bool isNew = model.UserId == 0;

            string? error = null;
            if (name.Length == 0 || name.Length > 100)
                error = "Nama lengkap wajib diisi (maksimal 100 karakter).";
            else if (username.Length == 0 || username.Length > 50 || username.Any(char.IsWhiteSpace))
                error = "Username wajib diisi, maksimal 50 karakter, dan tidak boleh ada spasi.";
            else if (isNew && password.Length < 6)
                error = "Password pengguna baru minimal 6 karakter.";
            else if (!isNew && password.Length > 0 && password.Length < 6)
                error = "Password baru minimal 6 karakter.";
            else if (!isNew && model.UserId == adminId && role != "Admin")
                error = "Kamu tidak bisa mengubah role akunmu sendiri.";

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Index", "Settings", null, "tabUsers");
            }

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Username tidak boleh kembar
                await using (var cek = new MySqlCommand(
                    "SELECT COUNT(*) FROM users WHERE username = @username AND id <> @id", conn))
                {
                    cek.Parameters.AddWithValue("@username", username);
                    cek.Parameters.AddWithValue("@id", model.UserId);
                    if (Convert.ToInt32(await cek.ExecuteScalarAsync()) > 0)
                    {
                        TempData["Error"] = "Username sudah dipakai, pilih yang lain.";
                        return RedirectToAction("Index", "Settings", null, "tabUsers");
                    }
                }

                await using var tx = await conn.BeginTransactionAsync();

                if (isNew)
                {
                    int newId;
                    await using (var cmd = new MySqlCommand(
                        "INSERT INTO users (name, username, password_hash, role) " +
                        "VALUES (@name, @username, @hash, @role)", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@name", name);
                        cmd.Parameters.AddWithValue("@username", username);
                        cmd.Parameters.AddWithValue("@hash", PasswordHelper.Hash(password));
                        cmd.Parameters.AddWithValue("@role", role);
                        await cmd.ExecuteNonQueryAsync();
                        newId = (int)cmd.LastInsertedId;
                    }

                    // Pengguna User baru langsung dapat kategori dan dompet bawaan
                    if (role == "User")
                        await DefaultData.CreateForUserAsync(conn, tx, newId);

                    await ActivityLogger.LogAsync(conn, adminId, "Tambah pengguna: " + username, tx);
                    await tx.CommitAsync();

                    TempData["Success"] = $"Pengguna '{username}' berhasil ditambahkan.";
                }
                else
                {
                    string sql = password.Length > 0
                        ? "UPDATE users SET name = @name, username = @username, role = @role, " +
                          "password_hash = @hash WHERE id = @id"
                        : "UPDATE users SET name = @name, username = @username, role = @role WHERE id = @id";

                    int affected;
                    await using (var cmd = new MySqlCommand(sql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@name", name);
                        cmd.Parameters.AddWithValue("@username", username);
                        cmd.Parameters.AddWithValue("@role", role);
                        cmd.Parameters.AddWithValue("@id", model.UserId);
                        if (password.Length > 0)
                            cmd.Parameters.AddWithValue("@hash", PasswordHelper.Hash(password));
                        affected = await cmd.ExecuteNonQueryAsync();
                    }

                    if (affected == 0)
                    {
                        await tx.RollbackAsync();
                        TempData["Error"] = "Pengguna tidak ditemukan.";
                        return RedirectToAction("Index", "Settings", null, "tabUsers");
                    }

                    string activity = "Ubah pengguna: " + username +
                                      (password.Length > 0 ? " (reset password)" : "");
                    await ActivityLogger.LogAsync(conn, adminId, activity, tx);
                    await tx.CommitAsync();

                    // Kalau yang diubah akun Admin sendiri, nama di menu samping ikut berubah
                    if (model.UserId == adminId)
                        await RefreshSignIn(name, username);

                    TempData["Success"] = $"Data pengguna '{username}' berhasil disimpan.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menyimpan pengguna: " + ex.Message;
            }

            return RedirectToAction("Index", "Settings", null, "tabUsers");
        }

        // ---------- Hapus pengguna (khusus Admin) ----------

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            int adminId = User.GetUserId();

            if (id == adminId)
            {
                TempData["Error"] = "Kamu tidak bisa menghapus akunmu sendiri.";
                return RedirectToAction("Index", "Settings", null, "tabUsers");
            }

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await using var tx = await conn.BeginTransactionAsync();

                string? username;
                await using (var cmd = new MySqlCommand(
                    "SELECT username FROM users WHERE id = @id", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    username = (await cmd.ExecuteScalarAsync())?.ToString();
                }

                if (username == null)
                {
                    await tx.RollbackAsync();
                    TempData["Error"] = "Pengguna tidak ditemukan.";
                    return RedirectToAction("Index", "Settings", null, "tabUsers");
                }

                // Hapus seluruh data milik pengguna, lalu akunnya.
                // Nama tabel hanya dari daftar tetap di atas (bukan dari input pengguna).
                foreach (string table in UserTables)
                {
                    await using var cmd = new MySqlCommand(
                        $"DELETE FROM {table} WHERE user_id = @id", conn, tx);
                    cmd.Parameters.AddWithValue("@id", id);
                    await cmd.ExecuteNonQueryAsync();
                }

                await using (var cmd = new MySqlCommand("DELETE FROM users WHERE id = @id", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    await cmd.ExecuteNonQueryAsync();
                }

                await ActivityLogger.LogAsync(conn, adminId, "Hapus pengguna: " + username, tx);
                await tx.CommitAsync();

                TempData["Success"] = $"Pengguna '{username}' beserta seluruh datanya berhasil dihapus.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menghapus pengguna: " + ex.Message;
            }

            return RedirectToAction("Index", "Settings", null, "tabUsers");
        }

        // ---------- Perbarui cookie login ----------

        // Dipakai setelah nama berubah, supaya menu samping langsung menampilkan nama baru
        private async Task RefreshSignIn(string name, string username)
        {
            var claims = User.Claims
                .Where(c => c.Type != ClaimTypes.Name && c.Type != "Username")
                .ToList();
            claims.Add(new Claim(ClaimTypes.Name, name));
            claims.Add(new Claim("Username", username));

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));
        }
    }
}