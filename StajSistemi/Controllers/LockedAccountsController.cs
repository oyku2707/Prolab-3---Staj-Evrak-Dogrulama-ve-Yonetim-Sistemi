using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Domain.Entities;
using StajSistemi.Models;

namespace StajSistemi.Controllers
{
    // 5 hatalı girişle kilitlenen hesapları admin buradan görür ve kilidi açar (görev 1.2)
    [Authorize(Roles = "ROLE_ADMIN")]
    public class LockedAccountsController : Controller
    {
        private readonly AppDbContext _context;

        public LockedAccountsController(AppDbContext context)
        {
            _context = context;
        }

        // GET: /LockedAccounts
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var lockedUsers = await _context.Users
                .Where(u => u.IsLocked)
                .OrderBy(u => u.UserName)
                .ToListAsync();

            var rows = new List<LockedAccountRow>();
            foreach (var u in lockedUsers)
            {
                // Hesabın son giriş denemesinin zamanı (kilitlenme anına yakın)
                var lastAttempt = await _context.LoginAttempts
                    .Where(a => a.UserNameOrEmail == u.UserName)
                    .OrderByDescending(a => a.AttemptedAt)
                    .Select(a => (DateTime?)a.AttemptedAt)
                    .FirstOrDefaultAsync();

                rows.Add(new LockedAccountRow
                {
                    UserId = u.Id,
                    UserName = u.UserName,
                    Email = u.Email,
                    FailedLoginCount = u.FailedLoginCount,
                    LastAttemptUtc = lastAttempt
                });
            }

            return View(rows);
        }

        // POST: /LockedAccounts/Unlock
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unlock(int id)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id);
            if (user == null)
            {
                TempData["Error"] = "Kullanıcı bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            if (!user.IsLocked)
            {
                TempData["Error"] = $"{user.UserName} zaten kilitli değil.";
                return RedirectToAction(nameof(Index));
            }

            user.Unlock(); // IsLocked = false, sayaç sıfırlanır

            // İşlemi LoginAttempts tablosuna iz olarak yaz (kim kimin kilidini açtı)
            _context.LoginAttempts.Add(new LoginAttempt
            {
                UserNameOrEmail = $"{user.UserName} (kilidi {User.Identity?.Name} açtı)",
                AttemptedAt = DateTime.UtcNow,
                Success = true,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            });

            await _context.SaveChangesAsync();

            TempData["Success"] = $"{user.UserName} hesabının kilidi açıldı.";
            return RedirectToAction(nameof(Index));
        }
    }
}
