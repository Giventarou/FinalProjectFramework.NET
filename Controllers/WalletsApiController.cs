using DailyFinanceWeb.Data;
using DailyFinanceWeb.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace DailyFinanceWeb.Controllers
{
    // REST API untuk dompet. Hanya bisa diakses setelah login,
    // dan hanya menyentuh dompet milik akun yang sedang login.
    [ApiController]
    [Route("api/wallets")]
    [Authorize]
    public class WalletsApiController : ControllerBase
    {
        private static readonly string[] AllowedTypes = { "Cash", "Bank", "E-Wallet" };

        private readonly Db _db;

        public WalletsApiController(Db db)
        {
            _db = db;
        }

        // Data yang dikirim klien untuk POST dan PUT
        public class WalletDto
        {
            public string Name { get; set; } = string.Empty;
            public string Type { get; set; } = "Cash";
            public decimal InitialBalance { get; set; }
        }

        // Saldo saat ini = saldo awal + pemasukan - pengeluaran
        private const string SelectSql =
            "SELECT w.id, w.name, w.type, w.initial_balance, " +
            "  w.initial_balance + COALESCE(SUM(CASE " +
            "    WHEN t.type = 'Pemasukan' THEN t.amount " +
            "    WHEN t.type = 'Pengeluaran' THEN -t.amount " +
            "  END), 0) AS current_balance " +
            "FROM wallets w " +
            "LEFT JOIN transactions t ON t.wallet_id = w.id " +
            "WHERE w.user_id = @uid {FILTER} " +
            "GROUP BY w.id, w.name, w.type, w.initial_balance " +
            "ORDER BY w.id DESC";

        private static object ToJson(MySqlDataReader r) => new
        {
            id = Convert.ToInt32(r["id"]),
            name = r["name"].ToString(),
            type = r["type"].ToString(),
            initialBalance = Convert.ToDecimal(r["initial_balance"]),
            currentBalance = Convert.ToDecimal(r["current_balance"])
        };

        private static string? Validate(WalletDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return "Name wajib diisi.";
            if (dto.Name.Trim().Length > 100) return "Name maksimal 100 karakter.";
            if (!AllowedTypes.Contains(dto.Type)) return "Type harus Cash, Bank, atau E-Wallet.";
            if (dto.InitialBalance < 0) return "InitialBalance tidak boleh negatif.";
            return null;
        }

        // 1. GET api/wallets  ->  semua dompet milik akun yang login
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var list = new List<object>();

            await using var conn = _db.GetConnection();
            await conn.OpenAsync();

            await using var cmd = new MySqlCommand(SelectSql.Replace("{FILTER}", ""), conn);
            cmd.Parameters.AddWithValue("@uid", User.GetUserId());

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(ToJson(reader));

            return Ok(list);
        }

        // 2. GET api/wallets/5  ->  satu dompet
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            await using var conn = _db.GetConnection();
            await conn.OpenAsync();

            await using var cmd = new MySqlCommand(
                SelectSql.Replace("{FILTER}", "AND w.id = @id"), conn);
            cmd.Parameters.AddWithValue("@uid", User.GetUserId());
            cmd.Parameters.AddWithValue("@id", id);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                return NotFound(new { message = "Dompet tidak ditemukan." });

            return Ok(ToJson(reader));
        }

        // 3. POST api/wallets  ->  tambah dompet baru
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] WalletDto dto)
        {
            string? error = Validate(dto);
            if (error != null) return BadRequest(new { message = error });

            await using var conn = _db.GetConnection();
            await conn.OpenAsync();

            await using var cmd = new MySqlCommand(
                "INSERT INTO wallets (user_id, name, type, initial_balance) " +
                "VALUES (@uid, @name, @type, @bal)", conn);
            cmd.Parameters.AddWithValue("@uid", User.GetUserId());
            cmd.Parameters.AddWithValue("@name", dto.Name.Trim());
            cmd.Parameters.AddWithValue("@type", dto.Type);
            cmd.Parameters.AddWithValue("@bal", dto.InitialBalance);
            await cmd.ExecuteNonQueryAsync();

            int newId = (int)cmd.LastInsertedId;

            return CreatedAtAction(nameof(GetById), new { id = newId }, new
            {
                id = newId,
                name = dto.Name.Trim(),
                type = dto.Type,
                initialBalance = dto.InitialBalance,
                currentBalance = dto.InitialBalance
            });
        }

        // 4. PUT api/wallets/5  ->  ubah dompet
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] WalletDto dto)
        {
            string? error = Validate(dto);
            if (error != null) return BadRequest(new { message = error });

            await using var conn = _db.GetConnection();
            await conn.OpenAsync();

            await using var cmd = new MySqlCommand(
                "UPDATE wallets SET name = @name, type = @type, initial_balance = @bal " +
                "WHERE id = @id AND user_id = @uid", conn);
            cmd.Parameters.AddWithValue("@name", dto.Name.Trim());
            cmd.Parameters.AddWithValue("@type", dto.Type);
            cmd.Parameters.AddWithValue("@bal", dto.InitialBalance);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@uid", User.GetUserId());

            int affected = await cmd.ExecuteNonQueryAsync();

            // MySQL menghitung "affected" hanya kalau isinya berubah, jadi cek keberadaannya dulu
            if (affected == 0 && !await Exists(conn, id))
                return NotFound(new { message = "Dompet tidak ditemukan." });

            return Ok(new { message = "Dompet berhasil diperbarui.", id });
        }

        // 5. DELETE api/wallets/5  ->  hapus dompet
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                await using var conn = _db.GetConnection();
                await conn.OpenAsync();

                await using var cmd = new MySqlCommand(
                    "DELETE FROM wallets WHERE id = @id AND user_id = @uid", conn);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.Parameters.AddWithValue("@uid", User.GetUserId());

                if (await cmd.ExecuteNonQueryAsync() == 0)
                    return NotFound(new { message = "Dompet tidak ditemukan." });

                return Ok(new { message = "Dompet berhasil dihapus.", id });
            }
            catch (MySqlException ex) when (ex.Number == 1451)
            {
                // 1451 = dompet masih dipakai oleh transaksi
                return Conflict(new { message = "Dompet masih dipakai transaksi, jadi tidak bisa dihapus." });
            }
        }

        private async Task<bool> Exists(MySqlConnection conn, int id)
        {
            await using var cmd = new MySqlCommand(
                "SELECT COUNT(*) FROM wallets WHERE id = @id AND user_id = @uid", conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@uid", User.GetUserId());
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }
    }
}