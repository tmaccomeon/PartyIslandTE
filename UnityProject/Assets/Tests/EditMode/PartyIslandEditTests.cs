using System;
using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Tests;
using NUnit.Framework;

namespace LobbySync.DemoEditTests
{
    /// <summary>把派对小岛的玩法规则测试接入 Unity 的 Test Runner（EditMode）。</summary>
    public class PartyIslandEditTests
    {
        static IEnumerable<TestCaseData> Cases()
        {
            foreach (KeyValuePair<string, Action> test in PartyTestCases.All())
                yield return new TestCaseData(test.Value).SetName(test.Key);
        }

        [TestCaseSource(nameof(Cases))]
        public void Run(Action test) => test();

        /// <summary>确定性回放的编辑器入口：6000 帧固定输入，每 100 帧一个状态指纹，写到 docs/evidence/determinism/。</summary>
        [Test]
        public void 确定性回放指纹_编辑器入口()
        {
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(
                UnityEngine.Application.dataPath, "../../docs/evidence/determinism/replay_editmode.txt"));
            LobbySync.Demo.PartyIsland.PartyReplay.WriteFingerprints(path);
            Assert.IsTrue(System.IO.File.Exists(path), "指纹文件应该写出来");
            string[] lines = System.IO.File.ReadAllLines(path);
            Assert.Greater(lines.Length, 10, "应该有几十行指纹，实际 " + lines.Length);
        }
    }
}
