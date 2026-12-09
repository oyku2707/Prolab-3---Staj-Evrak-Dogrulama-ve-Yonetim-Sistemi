namespace StajSistemi.Models
{
    // Kilitli hesaplar tablosunda bir satır
    public class LockedAccountRow
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = "";
        public string Email { get; set; } = "";
        public int FailedLoginCount { get; set; }
        public DateTime? LastAttemptUtc { get; set; }
    }
}