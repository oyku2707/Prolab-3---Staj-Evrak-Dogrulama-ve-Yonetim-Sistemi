using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace StajSistemi.Services;

// Her istekte çerez doğrulanırken çalışır: çerezdeki jti iptal listesindeyse oturumu reddeder (görev 1.1)
public static class CookieSessionValidator
{
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        if (string.IsNullOrEmpty(jti))
            return;

        var revocation = context.HttpContext.RequestServices.GetRequiredService<TokenRevocationService>();

        if (await revocation.IsRevokedAsync(jti))
        {
            context.RejectPrincipal(); // kullanıcı artık giriş yapmamış sayılır
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}