using System;

namespace MachineGridPlanner.Core.Bags
{
    public enum BagActionKind { Added, Removed, Rejected }

    public enum BagRejectReason
    {
        None,
        // Not a module the optimizer places (a machine, a chem module, any other item)
        NotAModule,
        // The item has no uid: the Bag could not find it again or tell two copies apart
        NoUniqueId,
    }

    // What a wheel click did, for the toast: "Added to Bag #n", "Removed from Bag #n", or why nothing happened
    public sealed class BagAction : IEquatable<BagAction>
    {
        private BagAction(BagActionKind kind, int number, BagRejectReason reason)
        {
            Kind = kind;
            Number = number;
            Reason = reason;
        }

        public BagActionKind Kind { get; }
        // The entry's #number (0 when rejected)
        public int Number { get; }
        public BagRejectReason Reason { get; }

        public static BagAction Added(int number) => new BagAction(BagActionKind.Added, number, BagRejectReason.None);
        public static BagAction Removed(int number) => new BagAction(BagActionKind.Removed, number, BagRejectReason.None);
        public static BagAction Rejected(BagRejectReason reason) => new BagAction(BagActionKind.Rejected, 0, reason);

        public bool Equals(BagAction? other) => other != null && other.Kind == Kind && other.Number == Number && other.Reason == Reason;
        public override bool Equals(object? obj) => Equals(obj as BagAction);
        public override int GetHashCode() => ((int)Kind * 397 ^ Number) * 397 ^ (int)Reason;
        public override string ToString() => Kind == BagActionKind.Rejected ? $"Rejected({Reason})" : $"{Kind}(#{Number})";
    }
}
