// Fiscal smoothing policy. This pure helper owns the approved alpha=1/7
// arithmetic; persistence and sampling cadence remain behavior concerns.
namespace ModifiedArmy.PartyManagement.Finance.Models
{
    internal static class FiscalSmoothingModel
    {
        internal static float Next(float previous, float sample) =>
            (6f * previous + sample) / 7f;
    }
}
