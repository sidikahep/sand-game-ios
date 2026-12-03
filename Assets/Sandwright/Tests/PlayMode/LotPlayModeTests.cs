using System.Collections;
using NUnit.Framework;
using Sandwright.Sim;
using Sandwright.View;
using UnityEngine;
using UnityEngine.TestTools;

namespace Sandwright.Tests
{
    public sealed class LotPlayModeTests
    {
        [Test]
        public void JournalPanelStaysInsideNotch()
        {
            const float width = 2532f;
            const float height = 1170f;
            ScreenRect panel = HudLayout.JournalPanel(width, height, 80f, 36f, 72f, 28f);
            Assert.GreaterOrEqual(panel.X, 80f);
            Assert.LessOrEqual(panel.Right, width - 72f + 0.1f);
            Assert.GreaterOrEqual(panel.Y, 36f);
            Assert.LessOrEqual(panel.Top, height - 28f + 0.1f);
        }

        [UnityTest]
        public IEnumerator HudMatchesBagAfterDig()
        {
            var go = new GameObject("Lot");
            var lot = go.AddComponent<LotComposer>();
            yield return null;
            lot.DebugDig(0.35f);
            yield return null;
            StringAssert.Contains(lot.Session.BagReadout, lot.BagReadout);
            Assert.AreEqual(lot.Session.MoneyReadout, lot.MoneyReadout);
            Object.Destroy(go);
        }
    }
}
