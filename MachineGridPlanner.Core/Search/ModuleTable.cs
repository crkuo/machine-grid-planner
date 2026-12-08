using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Shapes;

namespace MachineGridPlanner.Core.Search
{
    // What the search's inner loops ask about each module, worked out once (the website's typedCore.ts arrays)
    public sealed class ModuleTable
    {
        private static readonly ItemEffect[] PlacementDependent =
            { ItemEffect.SideMount, ItemEffect.TopMount, ItemEffect.Receiver, ItemEffect.NegativeFeedback };

        public ModuleTable(IReadOnlyList<Module> modules)
        {
            var n = modules.Count;
            Count = n;
            IP = new double[n]; IQ = new double[n]; IE = new double[n];
            White = new bool[n]; Side = new bool[n]; Top = new bool[n]; Receiver = new bool[n]; PureNegative = new bool[n];
            Overclock = new bool[n];
            NegativeFeedback = new int[n]; Size = new int[n]; ClassOf = new int[n];
            Shape = new ModuleShape[n];
            Orientations = new IReadOnlyList<Orientation>[n];
            Signature = new string[n];
            var classes = new Dictionary<string, int>();
            for (var i = 0; i < n; i++)
            {
                var m = modules[i];
                var own = ItemStats.Internal(m);
                IP[i] = own.Performance; IQ[i] = own.Quality; IE[i] = own.Efficiency;
                White[i] = m.Color == ModuleColor.White;
                Side[i] = m.Effects.Contains(ItemEffect.SideMount);
                Top[i] = m.Effects.Contains(ItemEffect.TopMount);
                Receiver[i] = m.Effects.Contains(ItemEffect.Receiver);
                NegativeFeedback[i] = m.Effects.Count(e => e == ItemEffect.NegativeFeedback);
                PureNegative[i] = IP[i] <= 0 && IQ[i] <= 0 && IE[i] <= 0 && (IP[i] < 0 || IQ[i] < 0 || IE[i] < 0);
                Overclock[i] = m.DisplayName.Contains("Overclock");
                Shape[i] = m.Shape;
                Orientations[i] = ModuleShapes.Orientations(m.Shape);
                Size[i] = Orientations[i][0].Count;
                Signature[i] = string.Join("+", PlacementDependent.Where(e => m.Effects.Contains(e)));
                // Interchangeable modules (same shape, color, name and effects) make the same boards
                var key = $"{m.Shape}|{m.Color}|{m.DisplayName}|{string.Join(",", m.Effects)}|{string.Join(",", m.EffectValues)}";
                if (!classes.TryGetValue(key, out var c)) classes[key] = c = classes.Count;
                ClassOf[i] = c;
            }
        }

        public int Count { get; }
        // Each module's own stats after its effects
        public double[] IP { get; }
        public double[] IQ { get; }
        public double[] IE { get; }
        public bool[] White { get; }
        public bool[] Side { get; }
        public bool[] Top { get; }
        public bool[] Receiver { get; }
        public int[] NegativeFeedback { get; }
        // Only takes stats away
        public bool[] PureNegative { get; }
        public bool[] Overclock { get; }
        public int[] Size { get; }
        public int[] ClassOf { get; }
        public ModuleShape[] Shape { get; }
        public IReadOnlyList<Orientation>[] Orientations { get; }
        // The effects whose worth depends on where the module sits, joined
        public string[] Signature { get; }

        public double Own(int module, int stat) => stat == 0 ? IP[module] : stat == 1 ? IQ[module] : IE[module];
    }
}
