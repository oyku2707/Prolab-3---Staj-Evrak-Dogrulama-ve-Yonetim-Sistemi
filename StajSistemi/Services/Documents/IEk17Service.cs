namespace StajSistemi.Services.Documents;

public class Ek17Result
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public byte[]? Content { get; init; }
    public string FileName { get; init; } = "";
}

public interface IEk17Service
{
    // Seçilen Tamamlandı belgelerden Ek-17 staj başvuru listesini (.xlsx) üretir.
    Task<Ek17Result> GenerateAsync(IReadOnlyCollection<int> documentIds, string preparedBy);
}