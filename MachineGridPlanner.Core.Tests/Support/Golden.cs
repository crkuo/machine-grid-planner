using System.IO;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Core.Tests.Support
{
    // The frozen fixtures in golden/ (copied next to the test assembly): what the website computed, which the port must match
    public static class Golden
    {
        public static JObject Load(string fileName)
        {
            var path = Path.Combine(System.AppContext.BaseDirectory, "golden", fileName);
            return JObject.Parse(File.ReadAllText(path));
        }
    }
}
