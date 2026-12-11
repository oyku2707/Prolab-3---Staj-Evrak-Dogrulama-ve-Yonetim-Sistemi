using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using StajSistemi.Data;
using StajSistemi.Services;
using StajSistemi.Services.Dataset;
using StajSistemi.Domain.Interfaces;
using StajSistemi.Validation.Rules;
using StajSistemi.Services.Extractors;
using StajSistemi.Services.Ocr;
using StajSistemi.Services.Documents;
using StajSistemi.Services.Holidays;
using StajSistemi.Services.GoogleForms;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddScoped<IPasswordHasher, BcryptPasswordHasher>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<TokenRevocationService>();
builder.Services.AddScoped<IDatasetReader, CsvDatasetReader>();
builder.Services.AddScoped<DatasetImportService>();
builder.Services.AddSingleton<LastImportStore>();
builder.Services.AddScoped<IHolidayProvider, HolidayProvider>();
builder.Services.AddScoped<IInternshipDayCalculator, InternshipDayCalculator>();
builder.Services.AddScoped<HolidayImportService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(4);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.HttpOnly = true;
        options.Events.OnValidatePrincipal = CookieSessionValidator.ValidateAsync;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
    });
builder.Services.AddAuthorization();

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString));

});
// Doğrulama kuralları
builder.Services.AddScoped<IValidationRule, TcKimlikRule>();
builder.Services.AddScoped<IValidationRule, PhoneRule>();
builder.Services.AddScoped<IValidationRule, EmailRule>();
builder.Services.AddScoped<IValidationRule, EngineerCountRule>();
builder.Services.AddScoped<IValidationRule, FormVsDocumentRule>();
builder.Services.AddScoped<IValidationRule, ProfileMatchRule>();
builder.Services.AddScoped<IValidationRule, AcademicYearRule>();
builder.Services.AddScoped<IValidationRule, SubmissionDateRule>();
builder.Services.AddScoped<IValidationRule, AddressRule>();
builder.Services.AddScoped<IValidationRule, ApprovalSectionRule>();
builder.Services.AddScoped<IValidationRule, InternshipDaysRule>();
builder.Services.AddScoped<IDocumentFieldExtractor, DocFieldExtractor>();
builder.Services.AddScoped<IDocumentFieldExtractor, DocxFieldExtractor>();
// OCR: Google Vision, sonuçları diske saklayan CachingOcrClient ile sarılı (Uploads/ocr-cache; Uploads zaten git'te yok sayılıyor).
builder.Services.AddSingleton<GoogleVisionOcrClient>();
builder.Services.AddSingleton<IOcrClient>(sp => new CachingOcrClient(
    sp.GetRequiredService<GoogleVisionOcrClient>(),
    Path.Combine(builder.Environment.ContentRootPath, "Uploads", "ocr-cache"),
    sp.GetRequiredService<ILogger<CachingOcrClient>>()));
builder.Services.AddScoped<IDocumentFieldExtractor, ImageFieldExtractor>();
builder.Services.AddScoped<IDocumentFieldExtractor, PdfFieldExtractor>();
builder.Services.AddScoped<IValidationService, ValidationService>();


builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, ClaimsCurrentUserService>();
builder.Services.AddScoped<IDocumentStatusService, DocumentStatusService>();
builder.Services.AddScoped<IFileStorage, FileStorage>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddScoped<IAdminDocumentService, AdminDocumentService>();
builder.Services.AddScoped<IEk17Service, Ek17Service>();
builder.Services.AddHttpClient();
builder.Services.AddScoped<IGoogleFormSubmitter, GoogleFormSubmitter>();
builder.Services.AddScoped<IGoogleFormService, GoogleFormService>();
var app = builder.Build();

await DbSeeder.SeedAdminAsync(app.Services);
await DbSeeder.SeedHolidaysAsync(app.Services);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    context.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
    context.Response.Headers["Pragma"] = "no-cache";
    await next();
});

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();