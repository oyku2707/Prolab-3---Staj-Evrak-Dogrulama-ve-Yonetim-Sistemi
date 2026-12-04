using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Services;

namespace StajSistemi.Controllers;

// Yüklenen belgeyi indirir. Dosyalar wwwroot dışında olduğu için doğrudan adresle erişilemez,
// bu denetleyici sahibi veya admin olup olmadığını kontrol ederek verir.
[Authorize(Roles = "ROLE_STUDENT,ROLE_ADMIN")]
public class FilesController : Controller
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IWebHostEnvironment _env;

    public FilesController(AppDbContext db, ICurrentUserService currentUser, IWebHostEnvironment env)
    {
        _db = db;
        _currentUser = currentUser;
        _env = env;
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id)
    {
        var document = await _db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
        if (document == null)
            return NotFound();

        // Öğrenci yalnızca kendi belgesini indirebilir, admin hepsini.
        if (!_currentUser.IsAdmin && document.StudentId != _currentUser.UserId)
            return NotFound();

        var path = Path.IsPathRooted(document.FilePath)
            ? document.FilePath
            : Path.Combine(_env.ContentRootPath, document.FilePath);

        if (!System.IO.File.Exists(path))
            return NotFound();

        var ext = Path.GetExtension(path).ToLowerInvariant();
        var contentType = ext switch
        {
            ".pdf" => "application/pdf",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".doc" => "application/msword",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => "application/octet-stream"
        };

        return PhysicalFile(path, contentType, $"Ek16_{document.Id}{ext}");
    }
}