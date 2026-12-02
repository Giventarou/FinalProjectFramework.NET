using System.Security.Claims;

namespace DailyFinanceWeb.Helpers
{
    public static class ClaimsExtensions
    {
        // Ambil id user yang sedang login. Di Controller tinggal tulis User.GetUserId().
        // Ini pengganti Session.UserId di versi Windows Forms.
        public static int GetUserId(this ClaimsPrincipal user)
        {
            string? value = user.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(value, out int id) ? id : 0;
        }
    }
}