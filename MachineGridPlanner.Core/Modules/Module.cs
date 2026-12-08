using System;
using System.Collections.Generic;
using MachineGridPlanner.Core.Shapes;

namespace MachineGridPlanner.Core.Modules
{
    // Named as the website names them (types.ts ModuleColor)
    public enum ModuleColor { Red, Yellow, Green, Purple, DarkRed, Grey, White }

    public enum ItemEffect
    {
        None, Premium, Inferior, Overcharged, Degrading, NegativeFeedback, Receiver, SideMount, TopMount, LearningAlgorithm,
    }

    public static class ItemEffects
    {
        private static readonly Dictionary<ItemEffect, string> Names = new Dictionary<ItemEffect, string>
        {
            [ItemEffect.None] = "None",
            [ItemEffect.Premium] = "Premium",
            [ItemEffect.Inferior] = "Inferior",
            [ItemEffect.Overcharged] = "Overcharged",
            [ItemEffect.Degrading] = "Degrading",
            [ItemEffect.NegativeFeedback] = "Negative Feedback",
            [ItemEffect.Receiver] = "Receiver",
            [ItemEffect.SideMount] = "Side Mount",
            [ItemEffect.TopMount] = "Top Mount",
            [ItemEffect.LearningAlgorithm] = "Learning Algorithm",
        };

        // The effect's name as the game and the website show it
        public static string Name(ItemEffect effect) => Names[effect];
    }

    // A module's Performance, Quality and Efficiency, in percent
    public readonly struct Stats
    {
        public Stats(double performance, double quality, double efficiency)
        {
            Performance = performance;
            Quality = quality;
            Efficiency = efficiency;
        }

        public double Performance { get; }
        public double Quality { get; }
        public double Efficiency { get; }
    }

    // A module the optimizer can place: what the decoder made of an item (the website's InventoryItem)
    public sealed class Module
    {
        public Module(long? uid, ModuleShape shape, ModuleColor color, string displayName, IReadOnlyList<ItemEffect> effects,
            IReadOnlyList<int> effectValues, bool isLocked, bool isStuck, Stats baseStats)
        {
            if (effects.Count != 2 || effectValues.Count != 2) throw new ArgumentException("A module has exactly two effect slots");
            Uid = uid;
            Shape = shape;
            Color = color;
            DisplayName = displayName;
            Effects = effects;
            EffectValues = effectValues;
            IsLocked = isLocked;
            IsStuck = isStuck;
            BaseStats = baseStats;
        }

        public long? Uid { get; }
        public ModuleShape Shape { get; }
        public ModuleColor Color { get; }
        public string DisplayName { get; }
        public IReadOnlyList<ItemEffect> Effects { get; }
        // Each effect's strength: a Learning Algorithm's or Degrading's current value, otherwise twice the largest positive base stat
        public IReadOnlyList<int> EffectValues { get; }
        // Kept where it is: stuck, or a module only its own machine takes (Alarm Transmitter, Blast, Junk Processing, machine modules)
        public bool IsLocked { get; }
        // MODULE_STUCK_TAG in a machine: it holds its cells, and its stats are the ones the game saved on it
        public bool IsStuck { get; }
        public Stats BaseStats { get; }

        // The same module kept in its machine (the player locked it there)
        public Module Locked() => new Module(Uid, Shape, Color, DisplayName, Effects, EffectValues, isLocked: true, IsStuck, BaseStats);

        // The same module free to be placed (a shortlisted special module coming into a machine that takes it)
        public Module Unlocked() => new Module(Uid, Shape, Color, DisplayName, Effects, EffectValues, isLocked: false, IsStuck, BaseStats);

        // For logs and test messages
        public override string ToString() =>
            $"{DisplayName} ({Shape}, {Color}; {string.Join(", ", System.Linq.Enumerable.Select(Effects, (e, i) => $"{ItemEffects.Name(e)} {EffectValues[i]}"))}; " +
            $"P {BaseStats.Performance} Q {BaseStats.Quality} E {BaseStats.Efficiency}{(IsLocked ? "; locked" : "")}{(IsStuck ? "; stuck" : "")})";
    }
}
