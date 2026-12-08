using System;
using System.Linq;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Tests.Support;
using Newtonsoft.Json.Linq;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Shapes
{
    public class ModuleShapesTests
    {
        [Fact]
        public void OrientationsMatchGolden()
        {
            var shapes = (JArray)Golden.Load("orientations.json")["shapes"]!;
            Assert.Equal(Enum.GetValues(typeof(ModuleShape)).Length, shapes.Count);

            foreach (var entry in shapes)
            {
                var shape = (ModuleShape)Enum.Parse(typeof(ModuleShape), (string)entry["shape"]!);
                var expected = ((JArray)entry["orientations"]!)
                    .Select(o => o.Select(c => ((int)c[0]!, (int)c[1]!)).ToArray())
                    .ToArray();
                var actual = ModuleShapes.Orientations(shape).Select(o => o.Cells.ToArray()).ToArray();

                Assert.True(expected.Length == actual.Length, $"{shape}: {actual.Length} orientations, the website has {expected.Length}");
                for (var i = 0; i < expected.Length; i++)
                {
                    Assert.Equal(expected[i], actual[i]);
                }
            }
        }

        [Fact]
        public void EveryOrientationStartsAtItsAnchor()
        {
            foreach (ModuleShape shape in Enum.GetValues(typeof(ModuleShape)))
            {
                foreach (var orientation in ModuleShapes.Orientations(shape))
                {
                    Assert.Equal((0, 0), orientation.Cells[0]);
                }
            }
        }
    }
}
