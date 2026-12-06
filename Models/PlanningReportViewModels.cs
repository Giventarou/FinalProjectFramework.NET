using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace DailyFinanceWeb.Models
{
    // --- ANGGARAN (BUDGET) ---
    public class BudgetItemViewModel
    {
        public int Id { get; set; }
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public string MonthYear { get; set; } = string.Empty; // Format: YYYY-MM
        public decimal LimitAmount { get; set; }
        public decimal SpentAmount { get; set; }
        public decimal Percentage => LimitAmount > 0 ? Math.Round(SpentAmount / LimitAmount * 100, 1) : 0;

        public string FormattedPeriod =>
            DateTime.TryParseExact(MonthYear, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt)
                ? dt.ToString("MMMM yyyy", new CultureInfo("id-ID"))
                : MonthYear;
    }

    public class BudgetPageViewModel
    {
        public int Id { get; set; }
        public int CategoryId { get; set; }
        public string MonthYear { get; set; } = DateTime.Today.ToString("yyyy-MM");

        [Range(1, double.MaxValue, ErrorMessage = "Batas anggaran harus lebih dari 0.")]
        public decimal? LimitAmount { get; set; }

        public List<CategoryItemViewModel> ExpenseCategories { get; set; } = new();
        public List<BudgetItemViewModel> Budgets { get; set; } = new();
    }

    // --- TABUNGAN (SAVINGS) ---
    public class SavingsGoalItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal TargetAmount { get; set; }
        public decimal SavedAmount { get; set; }
        public DateTime? Deadline { get; set; }
        public decimal Percentage => TargetAmount > 0 ? Math.Min(100, Math.Round(SavedAmount / TargetAmount * 100, 0)) : 0;
        public string Status
        {
            get
            {
                if (SavedAmount >= TargetAmount) return "Tercapai";
                if (Deadline.HasValue && Deadline.Value.Date < DateTime.Today) return "Lewat tenggat";
                return "Berjalan";
            }
        }
    }

    public class SavingsDepositItemViewModel
    {
        public int Id { get; set; }
        public DateTime DepositDate { get; set; }
        public string GoalName { get; set; } = string.Empty;
        public string WalletName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    public class SavingsPageViewModel
    {
        // Form Target Tabungan
        public int Id { get; set; }
        [Required(ErrorMessage = "Nama target wajib diisi.")]
        public string Name { get; set; } = string.Empty;
        [Range(1, double.MaxValue, ErrorMessage = "Nominal target harus lebih dari 0.")]
        public decimal? TargetAmount { get; set; }
        public DateTime? Deadline { get; set; } = DateTime.Today.AddMonths(3);

        // Form Setor Tabungan
        public int DepositGoalId { get; set; }
        public int DepositWalletId { get; set; }
        public decimal? DepositAmount { get; set; }

        public List<WalletItemViewModel> Wallets { get; set; } = new();
        public List<SavingsGoalItemViewModel> Goals { get; set; } = new();
        public List<SavingsDepositItemViewModel> Deposits { get; set; } = new();
    }

    // --- LAPORAN (REPORT) ---
    public class CategorySummaryItem
    {
        public string CategoryName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
    }

    public class ReportPageViewModel
    {
        public string PeriodType { get; set; } = "Bulanan"; // Harian, Bulanan, Tahunan
        public DateTime StartDate { get; set; } = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        public DateTime EndDate { get; set; } = DateTime.Today;
        public decimal TotalIncome { get; set; }
        public decimal TotalExpense { get; set; }
        public decimal NetCashflow => TotalIncome - TotalExpense;

        public List<CategorySummaryItem> ExpenseByCategory { get; set; } = new();
        public List<TransactionItemViewModel> Transactions { get; set; } = new();
    }
}