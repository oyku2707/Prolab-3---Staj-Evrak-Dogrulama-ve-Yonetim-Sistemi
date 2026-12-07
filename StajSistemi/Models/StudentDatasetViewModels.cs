using StajSistemi.Domain.Entities;
using StajSistemi.Domain.Enums;
using StajSistemi.Services.Dataset;

namespace StajSistemi.Models;

// Veri seti yönetimi listesi
public class StudentDatasetIndexViewModel
{
    public List<StudentProfile> Profiles { get; set; } = new();
    public string? Query { get; set; }
    public LastImportInfo? LastImport { get; set; }
}

// Tek öğrenci profili düzenleme formu (öğrenci numarası değiştirilemez)
public class StudentProfileEditViewModel
{
    public int Id { get; set; }
    public string StudentNo { get; set; } = "";
    public bool IsLinked { get; set; }

    public string? FullName { get; set; } = "";
    public string? TcNo { get; set; } = "";
    public Nationality Nationality { get; set; }
    public DateTime BirthDate { get; set; } = new DateTime(2000, 1, 1);
    public string? Address { get; set; } = "";
    public string? Department { get; set; } = "";
    public int PreviousInternshipDays { get; set; }
    public string? SubmissionYear { get; set; } = "";
    public string? Email { get; set; } = "";
    public string? Phone { get; set; } = "";
    public int HealthAidStatus { get; set; } = 1;
}

// Silme onay sayfası
public class StudentProfileDeleteViewModel
{
    public int Id { get; set; }
    public string StudentNo { get; set; } = "";
    public string? FullName { get; set; } = "";
    public string? LinkedUserName { get; set; } // null ise hesaba bağlı değil
}