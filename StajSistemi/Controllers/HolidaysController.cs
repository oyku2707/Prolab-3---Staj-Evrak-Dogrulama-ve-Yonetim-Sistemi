using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.DTOs;
using StajSistemi.Models;
using StajSistemi.Services.Holidays;

namespace StajSistemi.Controllers;

[Authorize(Roles = "ROLE_ADMIN")]
public class HolidaysController : Controller
{
    private readonly AppDbContext _db;
    private readonly HolidayImportService _importService;

    public HolidaysController(AppDbContext db, HolidayImportService importService)
    {
        _db = db;
        _importService = importService;
    }

    // GET: /Holidays
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await BuildModelAsync(null));
    }

    // POST: /Holidays/Upload
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            ModelState.AddModelError(string.Empty, "Lütfen bir dosya seçiniz.");
            return View("Index", await BuildModelAsync(null));
        }

        using var stream = file.OpenReadStream();
        var result = await _importService.ImportAsync(stream, Path.GetExtension(file.FileName));

        return View("Index", await BuildModelAsync(result));
    }

    // POST: /Holidays/Delete/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var holiday = await _db.Holidays.FindAsync(id);
        if (holiday != null)
        {
            _db.Holidays.Remove(holiday);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"{holiday.Date:dd.MM.yyyy} tarihli tatil silindi.";
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task<HolidaysViewModel> BuildModelAsync(DatasetImportResult? result)
    {
        return new HolidaysViewModel
        {
            Holidays = await _db.Holidays.OrderBy(h => h.Date).ToListAsync(),
            Result = result
        };
    }
}