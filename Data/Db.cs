using MySqlConnector;

namespace DailyFinanceWeb.Data
{
    // Satu-satunya tempat yang tahu cara konek ke database.
    // Controller tinggal minta Db lewat constructor, lalu panggil GetConnection().
    public class Db
    {
        private readonly string _connectionString;

        public Db(IConfiguration config)
        {
            _connectionString = config.GetConnectionString("Default")
                ?? throw new InvalidOperationException(
                    "Connection string 'Default' tidak ditemukan di appsettings.json.");
        }

        public MySqlConnection GetConnection()
        {
            return new MySqlConnection(_connectionString);
        }
    }
}