using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace LobbySync.Tests
{
    /// <summary>把框架自带的测试用例接入 Unity 的 Test Runner（Window > General > Test Runner > EditMode）。</summary>
    public class LobbySyncEditorTests
    {
        static IEnumerable<TestCaseData> Cases()
        {
            foreach (KeyValuePair<string, Action> test in LobbySyncTestSuite.All())
                yield return new TestCaseData(test.Value).SetName(test.Key);
        }

        [TestCaseSource(nameof(Cases))]
        public void Run(Action test) => test();
    }
}
