using NUnit.Framework;

namespace SensorSystem.Tests
{
    public class SensorQAOverlayEditorTests
    {
        [TestCase(SensorQAOverlay.OpenMode.ButtonAndKey, true)]
        [TestCase(SensorQAOverlay.OpenMode.KeyOnly, true)]
        [TestCase(SensorQAOverlay.OpenMode.ButtonOnly, false)]
        public void TheKeyField_ShowsOnlyWhenAKeyIsUsed(SensorQAOverlay.OpenMode mode, bool shown)
        {
            Assert.AreEqual(shown, SensorQAOverlayEditor.ShowsKeyField(mode));
        }
    }
}
