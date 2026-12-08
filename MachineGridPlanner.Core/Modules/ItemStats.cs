using System;

namespace MachineGridPlanner.Core.Modules
{
    // A module's own stats after its effects, before anything around it counts (utils.ts computeItemStats, the `internal` part)
    public static class ItemStats
    {
        // The game rounds stats toward zero; the small epsilon keeps 0.2 * 35 = 6.999... at 7 (utils.ts roundStat)
        private const double StatEpsilon = 1e-9;

        public static double RoundStat(double value) =>
            value < 0 ? Math.Ceiling(value - StatEpsilon) : Math.Floor(value + StatEpsilon);

        /* Effects apply in slot order, since one can change what the next treats as its base. Degrading and Learning Algorithm set a
         * positive stat to the module's saved value and claim it, so the percentage effects after them leave it alone
         */
        public static Stats Internal(Module module)
        {
            var p = module.BaseStats.Performance;
            var q = module.BaseStats.Quality;
            var e = module.BaseStats.Efficiency;
            bool claimedP = false, claimedQ = false, claimedE = false;

            for (var slot = 0; slot < 2; slot++)
            {
                var value = module.EffectValues[slot];
                switch (module.Effects[slot])
                {
                    case ItemEffect.Degrading:
                        Degrade(ref p, ref claimedP, value);
                        Degrade(ref q, ref claimedQ, value);
                        Degrade(ref e, ref claimedE, value);
                        break;
                    case ItemEffect.LearningAlgorithm:
                        Learn(ref p, ref claimedP, value);
                        Learn(ref q, ref claimedQ, value);
                        Learn(ref e, ref claimedE, value);
                        break;
                    case ItemEffect.Premium:
                        Scale(ref p, ref q, ref e, claimedP, claimedQ, claimedE, 1.2);
                        break;
                    case ItemEffect.Inferior:
                        Scale(ref p, ref q, ref e, claimedP, claimedQ, claimedE, 0.8);
                        break;
                    case ItemEffect.Overcharged:
                        Scale(ref p, ref q, ref e, claimedP, claimedQ, claimedE, 2.0);
                        break;
                    case ItemEffect.NegativeFeedback:
                        Scale(ref p, ref q, ref e, claimedP, claimedQ, claimedE, 1.25);
                        break;
                }
            }
            return new Stats(p, q, e);
        }

        // A positive stat becomes the saved value; a negative one doubles
        private static void Degrade(ref double stat, ref bool claimed, int value)
        {
            if (stat > 0) { stat = value; claimed = true; }
            else if (stat < 0) stat = RoundStat(stat * 2);
        }

        // A positive stat becomes the saved value; a negative one shrinks toward zero by it
        private static void Learn(ref double stat, ref bool claimed, int value)
        {
            if (stat > 0) { stat = value; claimed = true; }
            else if (stat < 0) { stat = Math.Min(0, stat + value); claimed = true; }
        }

        private static void Scale(ref double p, ref double q, ref double e, bool claimedP, bool claimedQ, bool claimedE, double factor)
        {
            if (!claimedP) p = RoundStat(p * factor);
            if (!claimedQ) q = RoundStat(q * factor);
            if (!claimedE) e = RoundStat(e * factor);
        }
    }
}
