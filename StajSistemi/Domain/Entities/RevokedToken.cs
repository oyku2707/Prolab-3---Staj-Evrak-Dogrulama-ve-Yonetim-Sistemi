namespace StajSistemi.Domain.Entities;

// Çıkış yapılan oturumların JWT kimlikleri (jti). Bu listedeki jti ile gelen çerez geçersiz sayılır.
public class RevokedToken
{
    public int Id { get; set; }
    public string Jti { get; set; } = "";
    public DateTime RevokedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; } // bu zamandan sonra kayıt temizlenir
}