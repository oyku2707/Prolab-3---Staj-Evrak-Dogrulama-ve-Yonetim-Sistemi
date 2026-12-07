namespace StajSistemi.Models;

public class GoogleFormViewModel
{
    public int DocumentId { get; set; }
    public string? Url { get; set; }
    public string? Error { get; set; }
    public bool Valid { get; set; }
    // Gönderim durumu
    public DateTime? SubmittedAt { get; set; }
    public string? SubmitError { get; set; }
    public bool IsCompleted { get; set; }
}