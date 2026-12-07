using StajSistemi.Data;
using StajSistemi.Domain.Entities;
using StajSistemi.Domain.Enums;

namespace StajSistemi.Services.GoogleForms;

public interface IGoogleFormService
{
    // Belge Tamamlandı, adres kayıtlı ve daha önce gönderilmemişse bilgileri forma gönderir.
    // Hata fırlatmaz: sonuç belgeye (GoogleFormSubmittedAt veya GoogleFormError) yazılır.
    Task TrySubmitAsync(Document document);
}

public class GoogleFormService : IGoogleFormService
{
    private readonly AppDbContext _db;
    private readonly IGoogleFormSubmitter _submitter;

    public GoogleFormService(AppDbContext db, IGoogleFormSubmitter submitter)
    {
        _db = db;
        _submitter = submitter;
    }

    public async Task TrySubmitAsync(Document document)
    {
        if (document.Status != DocumentStatus.Tamamlandi) return;
        if (string.IsNullOrWhiteSpace(document.GoogleFormUrl)) return;
        if (document.GoogleFormSubmittedAt != null) return; // aynı belge iki kez gönderilmez

        var data = document.EnteredData ?? document.ExtractedData;
        if (data == null)
        {
            document.GoogleFormError = "Gönderilecek belge bilgisi yok.";
            await _db.SaveChangesAsync();
            return;
        }

        GoogleFormSubmitResult result;
        try
        {
            result = await _submitter.SubmitAsync(document.GoogleFormUrl!, data);
        }
        catch (Exception ex)
        {
            result = new GoogleFormSubmitResult { Success = false, Error = "Form gönderilemedi: " + ex.Message };
        }

        if (result.Success)
        {
            document.GoogleFormSubmittedAt = DateTime.Now;
            document.GoogleFormError = null;
        }
        else
        {
            var error = result.Error ?? "Bilinmeyen hata.";
            document.GoogleFormError = error.Length > 500 ? error[..500] : error;
        }

        await _db.SaveChangesAsync();
    }
}