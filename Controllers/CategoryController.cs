using DailyFinanceWeb.Data;
using DailyFinanceWeb.Helpers;
using DailyFinanceWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace DailyFinanceWeb.Controllers
{
    [Authorize]
    public class CategoryController : Controller
    {
        private static readonly string[] AllowedTypes = { "Pemasukan", "Pengeluaran" };

        private readonly Db _db;

        public CategoryController(Db db)
        {
            _db = db;
        }

        // ---------- Halaman daftar kategori ----------

        public async Task<IActionResult> Index()
        {
            var vm = new CategoryPageViewModel
            {
                Categories = await LoadCategories()
            };
            return View(vm);
        }

        // ---------- Simpan (Id = 0 berarti tambah baru, Id > 0 berarti ubah) ----------

        [HttpPost]
        public async Task<IActionResult> Save(CategoryPageViewModel model)
        {
            if (!AllowedTypes.Contains(model.Type))
                ModelState.AddModelError(nameof(model.Type), "Tipe kategori tidak valid.");

            if (!ModelState.IsValid)
            {
                model.Categories = await LoadCategories();
                return View("Index", model);
            }

            int userId = User.GetUserId();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                if (model.Id == 0)
                {
                    await using var cmd = new MySqlCommand(
                        "INSERT INTO categories (user_id, name, type) " +
                        "VALUES (@uid, @name, @type)", conn);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("@type", model.Type);
                    await cmd.ExecuteNonQueryAsync();

                    TempData["Success"] = $"Kategori '{model.Name.Trim()}' berhasil ditambahkan.";
                }
                else
                {
                    await using var cmd = new MySqlCommand(
                        "UPDATE categories SET name = @name, type = @type " +
                        "WHERE id = @id AND user_id = @uid", conn);
                    cmd.Parameters.AddWithValue("@name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("@type", model.Type);
                    cmd.Parameters.AddWithValue("@id", model.Id);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    await cmd.ExecuteNonQueryAsync();

                    TempData["Success"] = $"Kategori '{model.Name.Trim()}' berhasil diubah.";
                }
            }
            catch (MySqlException ex) when (ex.Number == 1062)
            {
                // 1062 = data kembar (nama dan tipe yang sama sudah ada)
                TempData["Error"] = "Kategori dengan nama dan tipe yang sama sudah ada.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menyimpan kategori: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Hapus ----------

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                await using var cmd = new MySqlCommand(
                    "DELETE FROM categories WHERE id = @id AND user_id = @uid", conn);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.Parameters.AddWithValue("@uid", User.GetUserId());
                await cmd.ExecuteNonQueryAsync();

                TempData["Success"] = "Kategori berhasil dihapus.";
            }
            catch (MySqlException ex) when (ex.Number == 1451)
            {
                // 1451 = kategori masih dipakai oleh transaksi
                TempData["Error"] = "Kategori ini masih dipakai transaksi, jadi tidak bisa dihapus.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal menghapus kategori: " + ex.Message;
            }

            return RedirectToAction("Index");
        }

        // ---------- Ambil data ----------

        private async Task<List<CategoryItemViewModel>> LoadCategories()
        {
            var list = new List<CategoryItemViewModel>();

            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                await using var cmd = new MySqlCommand(
                    "SELECT id, name, type FROM categories " +
                    "WHERE user_id = @uid ORDER BY type, name", conn);
                cmd.Parameters.AddWithValue("@uid", User.GetUserId());

                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    list.Add(new CategoryItemViewModel
                    {
                        Id = Convert.ToInt32(reader["id"]),
                        Name = reader["name"].ToString() ?? "",
                        Type = reader["type"].ToString() ?? "Pengeluaran"
                    });
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Gagal memuat kategori: " + ex.Message;
            }

            return list;
        }
    }
}