namespace Afterfall.Presentation
{
    /// <summary>
    /// What the ear wants to know of a vehicle at work. Whoever moves the vehicle answers; <see cref="VehicleView.Heard"/>
    /// takes the answer, and works it out from the speed as long as nobody gives one.
    /// </summary>
    public interface IVehicleSound
    {
        /// <summary>Turns of the engine a minute, and what they are at idle and at the red line.</summary>
        float Rpm { get; }

        float IdleRpm { get; }
        float RedlineRpm { get; }

        /// <summary>How hard the engine works: 0 pushed along by the car .. 1 the foot down. 0 while it changes gear.</summary>
        float Load { get; }

        /// <summary>How far the tyres slide: 0 rolling .. 1 a full skid.</summary>
        float Slip { get; }
    }
}
