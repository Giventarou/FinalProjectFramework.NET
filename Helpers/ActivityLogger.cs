using DailyFinanceWeb.Data;
using MySqlConnector;

namespace DailyFinanceWeb.Helpers
{
    // Mencatat aktivitas user (login, logout, ubah profil, dan lain-lain)
    // ke tabel activity_logs. Kalau pencatatan gagal, aplikasi tetap jalan.
    public static class ActivityLogger
    {
        // Dipakai di luar transaksi database: membuka koneksinya sendiri
        public static async Task LogAsync(Db db, int userId, string activity)
        {
            try
            {
                await using var conn = db.GetConnection();
                await conn.OpenAsync();
                await LogAsync(conn, userId, activity);
            }
            catch
            {
                // Pencatatan aktivitas tidak boleh menggagalkan proses utama
            }
        }

        // Dipakai kalau koneksi (dan mungkin transaksi) sudah terbuka
        public static async Task LogAsync(
            MySqlConnection conn, int userId, string activity, MySqlTransaction? tx = null)
        {
            try
            {
                await using var cmd = new MySqlCommand(
                    "INSERT INTO activity_logs (user_id, activity) VALUES (@uid, @activity)",
                    conn, tx);
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@activity", activity);
                await cmd.ExecuteNonQueryAsync();
            }
            catch
            {
                // Pencatatan aktivitas tidak boleh menggagalkan proses utama
            }
        }
    }
}