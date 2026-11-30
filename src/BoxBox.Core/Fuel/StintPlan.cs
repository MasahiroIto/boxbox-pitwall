using System;

namespace BoxBox.Core.Fuel
{
    /// <summary>
    /// Fuel plan to the finish that respects the tank size, so it works for endurance races
    /// as well as sprints. Every stop is assumed to fill the tank, except that the last one
    /// adds only what is still needed.
    /// </summary>
    public sealed class StintPlan
    {
        /// <summary>Litres needed from now to the flag.</summary>
        public double FuelToFinish { get; private set; }

        /// <summary>Litres to add over all remaining stops together.</summary>
        public double TotalToAdd { get; private set; }

        /// <summary>Pit stops still needed for fuel. 0 when the tank already reaches the flag.</summary>
        public int Stops { get; private set; }

        /// <summary>
        /// Litres to add if the car pitted now: the rest of the race, but never more than fits in the tank.
        /// Null when the tank size is unknown.
        /// </summary>
        public double? AddNow { get; private set; }

        /// <summary>Laps a full tank lasts. Null when the tank size is unknown.</summary>
        public double? FullTankLaps { get; private set; }

        /// <summary>
        /// Laps from now until stopping still gets the car to the flag with <see cref="Stops"/> stops.
        /// 0 means the window is open. Null when no stop is needed or the tank size is unknown.
        /// </summary>
        public double? WindowOpensInLaps { get; private set; }

        /// <summary>Laps from now until the tank runs dry: the last moment to stop.</summary>
        public double? WindowClosesInLaps { get; private set; }

        /// <param name="fuel">Litres in the tank now.</param>
        /// <param name="perLap">Average litres per lap.</param>
        /// <param name="lapsToGo">Laps still to run, including the rest of the current lap.</param>
        /// <param name="tankCapacity">Tank size in litres, or null when unknown.</param>
        public static StintPlan? Build(double fuel, double? perLap, double? lapsToGo, double? tankCapacity)
        {
            if (perLap == null || perLap <= 0 || lapsToGo == null) return null;

            var need = Math.Max(0, lapsToGo.Value) * perLap.Value;
            var short_ = Math.Max(0, need - fuel);
            var plan = new StintPlan
            {
                FuelToFinish = need,
                TotalToAdd = short_,
                WindowClosesInLaps = Math.Max(0, fuel / perLap.Value),
            };

            var capacity = tankCapacity is double c && c > 0 ? c : (double?)null;
            if (capacity == null)
            {
                // Without the tank size the best we can do is the sprint answer.
                plan.Stops = short_ > 0 ? 1 : 0;
                return plan;
            }

            plan.FullTankLaps = capacity.Value / perLap.Value;
            plan.AddNow = Math.Min(Math.Max(0, capacity.Value - fuel), short_);

            if (short_ <= 0)
            {
                plan.Stops = 0;
                return plan;
            }

            // Each stop can add at most one tank, so this is the minimum number of stops.
            plan.Stops = (int)Math.Ceiling(short_ / capacity.Value - 1e-9);

            // Stopping now and filling up gives Stops full tanks from here on.
            // The window opens once the fuel still needed fits in those tanks.
            var excess = need - plan.Stops * capacity.Value;
            plan.WindowOpensInLaps = Math.Max(0, excess / perLap.Value);
            return plan;
        }
    }
}
