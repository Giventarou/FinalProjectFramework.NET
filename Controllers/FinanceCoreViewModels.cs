using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace DailyFinanceWeb.Models
{
    // --- DOMPET (WALLET) ---
    public class WalletItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = "Cash"; // Cash, Bank, E-Wallet
        public decimal InitialBalance { get; set; }
        public decimal CurrentBalance { get; set; }
    }

    public class WalletPageViewModel
    {
        public int Id { get; set; } // 0 = Tambah baru, > 0 = Edit
        [Required(ErrorMessage = "Nama dompet wajib diisi.")]
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = "Cash";
        [Range(0, double.MaxValue, ErrorMessage = "Saldo awal tidak boleh negatif.")]
        public decimal InitialBalance { get; set; }
        public List<WalletItemViewModel> Wallets { get; set; } = new();
    }

    // --- KATEGORI (CATEGORY) ---
    public class CategoryItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = "Pengeluaran"; // Pemasukan / Pengeluaran
    }

    public class CategoryPageViewModel
    {
        public int Id { get; set; }
        [Required(ErrorMessage = "Nama kategori wajib diisi.")]
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = "Pengeluaran";
        public List<CategoryItemViewModel> Categories { get; set; } = new();
    }
}