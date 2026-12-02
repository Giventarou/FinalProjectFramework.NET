using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace DailyFinanceWeb.Models
{
    // --- TRANSAKSI (TRANSACTION) ---
    public class TransactionItemViewModel
    {
        public int Id { get; set; }
        public DateTime TransactionDate { get; set; }
        public string Type { get; set; } = "Pengeluaran"; // Pemasukan / Pengeluaran
        public int WalletId { get; set; }
        public string WalletName { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    public class TransactionPageViewModel
    {
        public int Id { get; set; } // 0 = Tambah, > 0 = Edit
        public DateTime TransactionDate { get; set; } = DateTime.Today;
        public string Type { get; set; } = "Pengeluaran";
        public int WalletId { get; set; }
        public int CategoryId { get; set; }

        [Range(1, double.MaxValue, ErrorMessage = "Nominal harus lebih dari 0.")]
        public decimal Amount { get; set; }

        public string? Description { get; set; }

        // Search & Filter daftar transaksi
        public string? Keyword { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? FilterType { get; set; }
        public int? FilterWalletId { get; set; }
        public int? FilterCategoryId { get; set; }

        // Dropdown & Daftar data
        public List<WalletItemViewModel> Wallets { get; set; } = new();
        public List<CategoryItemViewModel> Categories { get; set; } = new();
        public List<TransactionItemViewModel> Transactions { get; set; } = new();
    }

    // --- DASHBOARD ---
    public class DashboardViewModel
    {
        public decimal TotalBalance { get; set; }
        public decimal MonthlyIncome { get; set; }
        public decimal MonthlyExpense { get; set; }
        public decimal TotalSavings { get; set; }

        // Data Grafik Chart.js (6 bulan terakhir)
        public List<string> ChartLabels { get; set; } = new();
        public List<decimal> ChartIncomeData { get; set; } = new();
        public List<decimal> ChartExpenseData { get; set; } = new();

        // 5 Transaksi Terakhir
        public List<TransactionItemViewModel> RecentTransactions { get; set; } = new();
    }
}