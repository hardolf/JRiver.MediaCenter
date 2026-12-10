// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using MediaCenter.McWs;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.SharedComponents
{

    /// <summary>
    /// Unit tests that keep the MCWS interfaces in step with the internal static <c>McRestService</c>.
    /// </summary>
    /// <remarks>
    /// <para>These tests are hermetic: reflection only, no network, no MediaCenter.</para>
    /// <para>Each interface is a promise about what its calls can do to MediaCenter: <see cref="IMcReadService"/>
    /// changes nothing, which MCReporting relies on; <see cref="IMcControlService"/> only controls playback;
    /// <see cref="IMcWriteService"/> changes persisted data. The contents of all three are pinned, so a new
    /// MCWS command must be placed in an interface deliberately.</para>
    /// </remarks>
    [TestClass]
    public class McRestServiceClientTests
    {

        private static readonly Type[] _interfaces = { typeof(IMcReadService), typeof(IMcControlService), typeof(IMcWriteService) };

        // McRestService is internal, so it is reached by name; there is no InternalsVisibleTo.
        private static readonly Type _mcRestServiceType = typeof(McRestServiceClient).Assembly.GetType("MediaCenter.McWs.McRestService", true);


        private static void AssertMethodNames(Type interfaceType, IEnumerable<string> expected)
        {
            var actual = interfaceType.GetMethods()
                .Select(m => m.Name)
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToList();
            var sortedExpected = expected
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToList();

            CollectionAssert.AreEqual(sortedExpected, actual,
                $"{interfaceType.Name} changed. Place a method by what it can do to MediaCenter, and update this list deliberately.");
        }


        private static string Signature(MethodInfo method)
        {
            var parameters = string.Join(",", method.GetParameters().Select(p => p.ParameterType.FullName));

            return $"{method.ReturnType.FullName} {method.Name}({parameters})";
        }


        [TestMethod]
        public void IMcRestService_CoversEveryPublicAsyncMethodOfMcRestService()
        {
            var serviceMethods = _mcRestServiceType
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => typeof(Task).IsAssignableFrom(m.ReturnType))
                .Select(Signature)
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToList();
            var interfaceMethods = _interfaces
                .SelectMany(t => t.GetMethods())
                .Select(Signature)
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToList();

            CollectionAssert.AreEqual(serviceMethods, interfaceMethods,
                "Every public async method of McRestService must be in exactly one of IMcReadService, IMcControlService and IMcWriteService, with the same signature.");
        }


        [TestMethod]
        public void IMcReadService_ContainsOnlyTheKnownReadOnlyMethods()
        {
            AssertMethodNames(typeof(IMcReadService), new[]
            {
                "GetAliveAsync", "GetAuthenticationAsync", "GetImageAsync", "GetInfoAsync", "GetLibraryFieldsAsync", "GetPlaylistFieldsAsync",
                "GetPlaylistFilesAsync", "GetPlayListsAsync", "GetPlayListsForItemAsync", "GetPlayNowListAsync", "InfoAsync",
                "SearchFieldsAsync",
            });
        }


        [TestMethod]
        public void IMcControlService_ContainsOnlyTheKnownPlaybackMethods()
        {
            AssertMethodNames(typeof(IMcControlService), new[]
            {
                "PlayByIndexAsync", "PlayByKeyAsync", "PlayPauseAsync", "PlayPlaylistAsync", "PlayStopAsync", "PositionAsync",
            });
        }


        [TestMethod]
        public void IMcWriteService_ContainsOnlyTheKnownWriteMethods()
        {
            AssertMethodNames(typeof(IMcWriteService), new[] { "SetInfoAsync" });
        }


        [TestMethod]
        public void McRestService_IsNotPublic()
        {
            Assert.IsFalse(_mcRestServiceType.IsPublic,
                "McRestService must stay internal, so callers reach MediaCenter only through the interfaces of McRestServiceClient.");
        }


        [TestMethod]
        public void McRestServiceClient_ImplementsAllThreeInterfaces()
        {
            IMcRestService client = new McRestServiceClient();

            foreach (var interfaceType in _interfaces)
                Assert.IsInstanceOfType(client, interfaceType);
        }

    }

}
