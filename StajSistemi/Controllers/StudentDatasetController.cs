using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Helpers;
using StajSistemi.Models;
using StajSistemi.Services.Dataset;

namespace StajSistemi.Controllers
{
    // Admin yüklenen öğrenci veri setini listeler, tek öğrenciyi günceller veya siler (görev 1.7)
    [Authorize(Roles = "ROLE_ADMIN")]
    public class StudentDatasetController : Controller
    {
        private readonly AppDbContext _context;
        private readonly LastImportStore _lastImport;

        public StudentDatasetController(AppDbContext context, LastImportStore lastImport)
        {
            _context = context;
            _lastImport = lastImport;
        }

        // GET: /StudentDataset?q=...
        [HttpGet]
        public async Task<IActionResult> Index(string? q)
        {
            var query = _context.StudentProfiles.AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
            {
                q = q.Trim();
                query = query.Where(p => p.FullName.Contains(q)
                                      || p.StudentNo.Contains(q)
                                      || p.Department.Contains(q));
            }

            var vm = new StudentDatasetIndexViewModel
            {
                Profiles = await query.OrderBy(p => p.StudentNo).ToListAsync(),
                Query = q,
                LastImport = _lastImport.Get()
            };

            return View(vm);
        }

        // GET: /StudentDataset/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var p = await _context.StudentProfiles.FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();

            return View(new StudentProfileEditViewModel
            {
                Id = p.Id,
                StudentNo = p.StudentNo,
                IsLinked = p.StudentId != null,
                FullName = p.FullName,
                TcNo = p.TcNo,
                Nationality = p.Nationality,
                BirthDate = p.BirthDate,
                Address = p.Address,
                Department = p.Department,
                PreviousInternshipDays = p.PreviousInternshipDays,
                SubmissionYear = p.SubmissionYear,
                Email = p.Email,
                Phone = p.Phone,
                HealthAidStatus = p.HealthAidStatus
            });
        }

        // POST: /StudentDataset/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, StudentProfileEditViewModel vm)
        {
            var p = await _context.StudentProfiles.FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();

            // Öğrenci numarası ve bağlılık durumu formdan değil kayıttan alınır
            vm.Id = p.Id;
            vm.StudentNo = p.StudentNo;
            vm.IsLinked = p.StudentId != null;
            ModelState.Remove(nameof(vm.StudentNo)); // formda yok, kayıttan alınıyor

            vm.FullName = (vm.FullName ?? "").Trim();
            vm.TcNo = (vm.TcNo ?? "").Trim();
            vm.Email = (vm.Email ?? "").Trim();

            // Veri setiyle aynı kurallar: yükleme ve düzenleme tutarlı olmalı
            if (vm.FullName.Length == 0)
                ModelState.AddModelError(nameof(vm.FullName), "Ad soyad boş olamaz.");

            var tcError = TcKimlikChecker.Validate(vm.TcNo!, vm.Nationality);
            if (tcError != null)
                ModelState.AddModelError(nameof(vm.TcNo), tcError);

            string normalizedPhone = "";
            if (!PhoneNormalizer.TryNormalize(vm.Phone, out normalizedPhone))
                ModelState.AddModelError(nameof(vm.Phone), "Telefon geçersiz (10 haneli numara bekleniyor).");

            if (vm.PreviousInternshipDays < 0)
                ModelState.AddModelError(nameof(vm.PreviousInternshipDays), "Önceki staj gün sayısı negatif olamaz.");

            if (vm.HealthAidStatus < 1 || vm.HealthAidStatus > 6)
                ModelState.AddModelError(nameof(vm.HealthAidStatus), "Sağlık yardımı statüsü 1-6 arasında olmalı.");

            // Başka bir profille çakışma: aynı TC veya aynı e-posta
            if (vm.TcNo.Length > 0 &&
                await _context.StudentProfiles.AnyAsync(x => x.Id != id && x.TcNo == vm.TcNo))
                ModelState.AddModelError(nameof(vm.TcNo), "Bu kimlik numarası başka bir öğrencide kayıtlı.");

            if (vm.Email.Length > 0 &&
                await _context.StudentProfiles.AnyAsync(x => x.Id != id && x.Email == vm.Email))
                ModelState.AddModelError(nameof(vm.Email), "Bu e-posta başka bir öğrencide kayıtlı.");

            if (!ModelState.IsValid)
                return View(vm);

            p.FullName = vm.FullName;
            p.TcNo = vm.TcNo;
            p.Nationality = vm.Nationality;
            p.BirthDate = vm.BirthDate;
            p.Address = vm.Address ?? "";
            p.Department = vm.Department ?? "";
            p.PreviousInternshipDays = vm.PreviousInternshipDays;
            p.SubmissionYear = vm.SubmissionYear ?? "";
            p.Email = vm.Email;
            p.Phone = normalizedPhone;
            p.HealthAidStatus = vm.HealthAidStatus;

            await _context.SaveChangesAsync();

            TempData["Success"] = $"{p.StudentNo} numaralı öğrencinin bilgileri güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /StudentDataset/Delete/5  (onay sayfası, hesaba bağlıysa uyarır)
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var p = await _context.StudentProfiles.FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();

            string? linkedUserName = null;
            if (p.StudentId != null)
            {
                linkedUserName = await _context.Users
                    .Where(u => u.Id == p.StudentId)
                    .Select(u => u.UserName)
                    .FirstOrDefaultAsync();
            }

            return View(new StudentProfileDeleteViewModel
            {
                Id = p.Id,
                StudentNo = p.StudentNo,
                FullName = p.FullName,
                LinkedUserName = linkedUserName
            });
        }

        // POST: /StudentDataset/DeleteConfirmed/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var p = await _context.StudentProfiles.FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();

            string label = $"{p.StudentNo} - {p.FullName}";

            // Sadece veri seti kaydı silinir; bağlı hesap (kullanıcı) silinmez, profili boşa düşer
            _context.StudentProfiles.Remove(p);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"{label} veri setinden silindi.";
            return RedirectToAction(nameof(Index));
        }
    }
}