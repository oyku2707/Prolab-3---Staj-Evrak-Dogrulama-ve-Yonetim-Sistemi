using StajSistemi.Domain.Entities;
using StajSistemi.DTOs;

namespace StajSistemi.Models;

public class HolidaysViewModel
{
    public List<Holiday> Holidays { get; set; } = new();

    // Son CSV yüklemesinin özeti (yükleme yapılmadıysa null)
    public DatasetImportResult? Result { get; set; }
}