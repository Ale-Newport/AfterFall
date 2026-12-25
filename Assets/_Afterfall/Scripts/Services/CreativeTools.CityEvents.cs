using Afterfall.Core;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Services
{
    // Making something happen in the city.
    public sealed partial class CreativeTools
    {
        /// <summary>Begins an event near the survivor now, whatever the rate and the hour.</summary>
        public OpResult MakeCityEvent(CityEventKind kind)
        {
            OpResult ready = CheckOutbreak(out _);
            return ready.Ok ? _session.CityEventSystem.Begin(kind, (int)(_session.Now * 10) % 1000000) : ready;
        }
    }
}
