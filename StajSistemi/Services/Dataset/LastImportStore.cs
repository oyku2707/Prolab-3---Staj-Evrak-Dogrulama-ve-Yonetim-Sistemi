using StajSistemi.DTOs;

namespace StajSistemi.Services.Dataset
{
    // Son veri seti yüklemesinin özeti. Singleton olarak kayıtlanır ve bellekte tutulur
    // (uygulama yeniden başlayınca sıfırlanır, bu görev için tabloya gerek yok).
    public class LastImportInfo
    {
        public string FileName { get; init; } = "";
        public DateTime AtUtc { get; init; }
        public int Added { get; init; }
        public int Updated { get; init; }
        public List<RejectedRow> Rejected { get; init; } = new();
        public string? Error { get; init; }
    }

    public class LastImportStore
    {
        private readonly object _lock = new();
        private LastImportInfo? _last;

        public void Save(string fileName, DatasetImportResult result)
        {
            var info = new LastImportInfo
            {
                FileName = fileName,
                AtUtc = DateTime.UtcNow,
                Added = result.Added,
                Updated = result.Updated,
                Rejected = result.Rejected.ToList(),
                Error = result.Error
            };

            lock (_lock) { _last = info; }
        }

        public LastImportInfo? Get()
        {
            lock (_lock) { return _last; }
        }
    }
}
