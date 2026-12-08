namespace MachineGridPlanner.Core.Shapes
{
    // The module shapes, named as the website names them (types.ts ModuleShape) so the golden fixtures parse straight into them.
    // _Base and _High share a geometry but not their stats
    public enum ModuleShape
    {
        Node1x2,
        L3,
        L4_Base,
        T4_Base,
        Square4_Base,
        L4_High,
        T4_High,
        Square4_High,
        P5,
        C5,
        Line4,
        Line2,
    }
}
