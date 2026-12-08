using System.Collections.Generic;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Snapshots;

namespace MachineGridPlanner.Core.Bags
{
    // What an Alt+click on an item should do to the Bag, decided apart from doing it
    public static class BagToggleRule
    {
        public enum Decision { Add, Remove, Reject }

        public static (Decision Decision, BagRejectReason Reason) Decide(ItemSnapshot item, ICollection<long> uidsInBag, ModuleDecoder decoder)
        {
            if (!decoder.IsModule(item)) return (Decision.Reject, BagRejectReason.NotAModule);
            if (!item.UniqueId.HasValue) return (Decision.Reject, BagRejectReason.NoUniqueId);
            return uidsInBag.Contains(item.UniqueId.Value) ? (Decision.Remove, BagRejectReason.None) : (Decision.Add, BagRejectReason.None);
        }
    }
}
