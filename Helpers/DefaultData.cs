using MySqlConnector;

namespace DailyFinanceWeb.Helpers
{
    // Data bawaan untuk akun User baru: kategori umum dan satu dompet.
    // Dipakai oleh halaman Daftar dan oleh Admin saat menambah pengguna.
    public static class DefaultData
    {
        private static readonly string[,] Categories =
        {
            { "Makanan", "Pengeluaran" },
            { "Transportasi", "Pengeluaran" },
            { "Pendidikan", "Pengeluaran" },
            { "Lainnya", "Pengeluaran" },
            { "Gaji", "Pemasukan" },
            { "Uang Saku", "Pemasukan" },
            { "Lainnya", "Pemasukan" }
        };

        public static async Task CreateForUserAsync(MySqlConnection conn, MySqlTransaction tx, int userId)
        {
            for (int i = 0; i < Categories.GetLength(0); i++)
            {
                await using var cmd = new MySqlCommand(
                    "INSERT INTO categories (user_id, name, type) VALUES (@uid, @name, @type)", conn, tx);
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@name", Categories[i, 0]);
                cmd.Parameters.AddWithValue("@type", Categories[i, 1]);
                await cmd.ExecuteNonQueryAsync();
            }

            await using var wallet = new MySqlCommand(
                "INSERT INTO wallets (user_id, name, type, initial_balance) " +
                "VALUES (@uid, 'Dompet Harian', 'Cash', 0)", conn, tx);
            wallet.Parameters.AddWithValue("@uid", userId);
            await wallet.ExecuteNonQueryAsync();
        }
    }
}