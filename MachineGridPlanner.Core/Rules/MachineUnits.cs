using System;
using System.Collections.Generic;
using MachineGridPlanner.Core.Modules;

namespace MachineGridPlanner.Core.Rules
{
    /* What a machine's stat totals mean in the game's own units, computed the way the game does. The game sums modules into whole
     * percents, so every total is truncated first. Base energy is each machine's MachineryHelper.InitMachinery value; the ratios are its
     * MACHINE_*_RATIO_INT tags
     *   energy a day     ModuleHelper.ApplyBasicModuleEffect: base - base x E / 100, or with an efficiency ratio r (int)(base - (base x E / r) / 100);
     *                    the AgeWell also loses (int)((base x P / r) / 100) (MACHINE_PERFORMANCE_REDUCES_POWER_TAG); at least 1.
     *                    The Deal Maker adds E and P before the cut (MachineDealMaker.UpdatePowerUse)
     *   work a day       the same: base + base x P / 100, or (int)(base + (base x P / r) / 100) with a performance ratio r (progress machines:
     *                    MachineProgressHelper.InitProgressTypeMachine; a Hydroponic System grows its seed with it)
     *   Moisture Farm    850 ml x (100 + P) / 100 a night, for one farm (MachineMoistureFarm.GetOutputVolume; farms running together share the air)
     *   Water Purifier   (25 ml + 0.3% of the water) x 1.25 x (1 + P / 100) a night for a full 6 L jug of near-clean water (MachinePurifier;
     *                    dirty water goes up to 20 times faster)
     *   Mirage           attractiveness 100 + Q / 2 + P / 4 percent, at least 0 (MachineProjector.GetAttractivenessBoost)
     *   Evaporator       300 ml x (1 + P / 100) a day; Quality percent of it goes to the distillate, 0-100 (MachineEvaporator)
     *   Alarm            stops a theft at (50 + P, at least 0) + 1 percent, at most 100: the game rolls 0-99 against its shown chance + 1
     *   Quality          divided by the machine's quality ratio (ModuleHelper.GetAjustedQuality): Hydroponic harvest x (1 + Q/2 %),
     *                    DNA success chance + Q/2 points, 3D Printer print quality + Q/4, Deal Maker bargain chance 10 + Q/10 %, at least 0
     */
    public static class MachineUnits
    {
        // Keys of the readings, in the order a machine lists them
        public const string Work = "work", Growth = "growth", Water = "water", Purify = "purify", Evaporate = "evaporate", Theft = "theft",
            Harvest = "harvest", Success = "success", Print = "print", Bargain = "bargain", Distill = "distill", Appeal = "appeal",
            Energy = "energy";

        private const double PurifierJugMl = 53.75;

        // The stats a reading is worked out from, as UnitReading's bit mask: bit 0 Performance, 1 Quality, 2 Efficiency
        public const int P = 1, Q = 2, E = 4;

        // The machine's readings for these totals; none for a machine it does not know
        public static IReadOnlyList<UnitReading> Read(string? machineType, Stats totals)
        {
            int p = Whole(totals.Performance), q = Whole(totals.Quality), e = Whole(totals.Efficiency);
            switch (machineType)
            {
                case "Water Purifier":
                    return new[] { new UnitReading(Purify, Math.Floor(PurifierJugMl * 10 * Math.Max(0, 1 + p / 100.0)) / 10, P, decimals: 1), EnergyOf(4, e) };
                case "Furnace":
                    return new[] { EnergyOf(8, e) };
                case "Moisture Farm":
                    return new[] { new UnitReading(Water, Math.Max(0, 850 * (100 + p) / 100), P), EnergyOf(6, e) };
                case "AgeWell":
                    return new[] { new UnitReading(Energy, AgeWellEnergy(p, e), P | E) };
                case "Mirage Projector":
                    return new[] { new UnitReading(Appeal, Math.Max(0, 100 + q / 2 + p / 4), P | Q), EnergyOf(16, e) };
                case "Cryptographic Desequencer":
                    return new[] { new UnitReading(Work, WorkPerDay(33, null, p), P), EnergyOf(10, e) };
                case HydroponicUnits.MachineType:
                    return new[] { new UnitReading(Growth, HydroponicUnits.GrowthPerDay(p), P), new UnitReading(Harvest, HydroponicUnits.HarvestPercent(q), Q), EnergyOf(8, e) };
                case "DNA Manipulator":
                    return new[] { new UnitReading(Work, WorkPerDay(10, 2, p), P), new UnitReading(Success, q / 2, Q, signed: true), EnergyOf(12, e) };
                case "3D Printer":
                    return new[] { new UnitReading(Work, WorkPerDay(24, null, p), P), new UnitReading(Print, q / 4, Q, signed: true), EnergyOf(8, e) };
                case "Deal Maker":
                    return new[] { new UnitReading(Bargain, Math.Max(0, 10 + q / 10), Q), EnergyOf(25, e + p, P | E) };
                case "Evaporator":
                    return new[] { new UnitReading(Evaporate, Math.Max(0, 3 * (100 + p)), P), new UnitReading(Distill, Math.Clamp(q, 0, 100), Q), EnergyOf(6, e) };
                case "Alarm System":
                    return new[] { new UnitReading(Theft, Math.Min(100, Math.Max(0, 50 + p) + 1), P), EnergyOf(4, e) };
                default:
                    return Array.Empty<UnitReading>();
            }
        }

        // Progress a day, never below 0
        public static int WorkPerDay(int baseWork, int? performanceRatio, int performance) => Math.Max(0, performanceRatio.HasValue
            ? (int)(baseWork + (float)(baseWork * performance / performanceRatio.Value) / 100f)
            : baseWork + baseWork * performance / 100);

        private static UnitReading EnergyOf(int baseEnergy, int efficiency, int uses = E) =>
            new UnitReading(Energy, Math.Max(1, baseEnergy - baseEnergy * efficiency / 100), uses);

        // Base 24, efficiency and performance ratios 2, and Performance lowers energy too
        private static int AgeWellEnergy(int performance, int efficiency)
        {
            const int Base = 24, Ratio = 2;
            var energy = (int)(Base - (float)(Base * efficiency / Ratio) / 100f);
            energy -= (int)((float)(Base * performance / Ratio) / 100f);
            return Math.Max(1, energy);
        }

        private static int Whole(double percent) => (int)Math.Truncate(percent);
    }

    /* One value in a machine's own units. Signed values are bonuses ("+3"); Decimals is how many places the value is shown with.
     * `stats` is the MachineUnits.P / Q / E mask of the stats it is worked out from
     */
    public sealed class UnitReading
    {
        private readonly int stats;

        public UnitReading(string key, double value, int stats, int decimals = 0, bool signed = false)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            if (stats <= 0 || stats > (MachineUnits.P | MachineUnits.Q | MachineUnits.E))
                throw new ArgumentOutOfRangeException(nameof(stats), stats, "A reading comes from some of the three stats");
            this.stats = stats;
            Value = value;
            Decimals = decimals;
            Signed = signed;
        }

        public string Key { get; }
        public double Value { get; }
        public int Decimals { get; }
        public bool Signed { get; }

        // Whether stat s (0 Performance, 1 Quality, 2 Efficiency) goes into this reading
        public bool Uses(int s) => (stats & (1 << s)) != 0;
    }
}
