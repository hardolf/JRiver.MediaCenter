// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Keeps <c>ExcelAddInInclude</c> in the add-in project in step with what the add-in actually loads.
    /// </summary>
    /// <remarks>
    /// Excel-DNA packs only the DLLs listed there into the <c>.xll</c>. A dependency missing from the list
    /// builds and passes every other test, and only fails in Excel with "Could not load file or assembly".
    /// </remarks>
    [TestClass]
    public class PackingTests
    {

        private static string ProjectFile([CallerFilePath] string thisFile = "")
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile), @"..\..\MCReporting\MCReporting.AddIn\MCReporting.AddIn.csproj"));


        [TestMethod]
        public void ExcelAddInInclude_ListsEveryNonFrameworkDependency()
        {
            var include = XDocument.Load(ProjectFile())
                .Descendants("ExcelAddInInclude")
                .SelectMany(e => e.Value.Split(';'))
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();
            var addIn = typeof(AddInFunctions).Assembly;
            var needed = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<Assembly>(new[] { addIn });

            while (queue.Count > 0)
            {
                foreach (var name in queue.Dequeue().GetReferencedAssemblies())
                {
                    if (!seen.Add(name.Name))
                        continue;

                    var assembly = Assembly.Load(name);

                    if (assembly.GlobalAssemblyCache || name.Name.StartsWith("ExcelDna.", StringComparison.OrdinalIgnoreCase))
                        continue; // Part of .NET Framework, or of the .xll itself

                    needed.Add(Path.GetFileName(assembly.Location));
                    queue.Enqueue(assembly);
                }
            }

            var missing = needed.Where(n => !include.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();

            Assert.AreEqual(0, missing.Count, "Add to ExcelAddInInclude in MCReporting.AddIn.csproj: " + string.Join(";", missing));
        }

    }

}
