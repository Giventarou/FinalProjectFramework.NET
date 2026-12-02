using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace DailyFinanceWeb.Models
{
    public class TransactionLogItemViewModel
    {
        public int Id { get; set; }
        public DateTime ChangedAt { get; set; }
        public string Action { get; set; } = string.Empty;
        public string OldValue { get; set; } = "-";
        public string NewValue { get; set; } = "-";
    }

    public class LogPageViewModel
    {
        public DateTime? FilterDate { get; set; }
        public string? FilterAction { get; set; }
        public List<TransactionLogItemViewModel> Logs { get; set; } = new();
    }

    public class ActivityLogItemViewModel
    {
        public DateTime LoggedAt { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Activity { get; set; } = string.Empty;
    }

    public class UserItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = "User";
        public DateTime CreatedAt { get; set; }
    }

    public class SettingsPageViewModel
    {
        [Required(ErrorMessage = "Nama lengkap wajib diisi.")]
        public string Name { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;

        public string? OldPassword { get; set; }
        public string? NewPassword { get; set; }
        public string? ConfirmPassword { get; set; }

        public int UserId { get; set; }
        public string? UserFullName { get; set; }
        public string? UserUsername { get; set; }
        public string? UserPassword { get; set; }
        public string UserRole { get; set; } = "User";

        public bool IsAdmin { get; set; }
        public List<ActivityLogItemViewModel> MyActivities { get; set; } = new();
        public List<UserItemViewModel> Users { get; set; } = new();
        public List<ActivityLogItemViewModel> AllActivities { get; set; } = new();
    }
}