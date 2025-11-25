using HardwareStore.VoiceAI.Services.StoreHoursServices;

namespace HardwareStore.VoiceAI.Services.Interfaces
{
    public interface IHolidayService
    {
        Task<Holiday?> GetHolidayAsync(DateTime date);
        bool IsHoliday(DateTime date);
    }
}
