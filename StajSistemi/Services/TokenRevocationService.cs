using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Domain.Entities;

namespace StajSistemi.Services;

// Çıkışta jti'yi "iptal edilmiş" listesine yazar, çerez doğrulanırken bu listeye bakılır (görev 1.1)
public class TokenRevocationService
{
    // Çerez en fazla 4 saat kullanılmadan kalırsa kendiliğinden düşer (sliding expiration),
    // bu yüzden iptal kaydını biraz daha uzun (5 saat) tutmak yeterli; sonra silinir.
    private static readonly TimeSpan KeepFor = TimeSpan.FromHours(5);

    private readonly AppDbContext _context;

    public TokenRevocationService(AppDbContext context)
    {
        _context = context;
    }

    public async Task RevokeAsync(string jti)
    {
        var now = DateTime.UtcNow;

        // Süresi geçmiş eski kayıtları temizle (tablo şişmesin)
        var expired = await _context.RevokedTokens
            .Where(r => r.ExpiresAtUtc < now)
            .ToListAsync();
        if (expired.Count > 0)
            _context.RevokedTokens.RemoveRange(expired);

        if (!await _context.RevokedTokens.AnyAsync(r => r.Jti == jti))
        {
            _context.RevokedTokens.Add(new RevokedToken
            {
                Jti = jti,
                RevokedAtUtc = now,
                ExpiresAtUtc = now.Add(KeepFor)
            });
        }

        await _context.SaveChangesAsync();
    }

    public Task<bool> IsRevokedAsync(string jti)
    {
        return _context.RevokedTokens.AnyAsync(r => r.Jti == jti);
    }
}