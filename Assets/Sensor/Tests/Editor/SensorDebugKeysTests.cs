using NUnit.Framework;
using UnityEngine;

namespace SensorSystem.Tests
{
    public class SensorDebugKeysTests
    {
        [TestCase(KeyCode.F1, "F1")]
        [TestCase(KeyCode.A, "A")]
        [TestCase(KeyCode.Alpha3, "Digit3")]
        [TestCase(KeyCode.Keypad7, "Numpad7")]
        [TestCase(KeyCode.Return, "Enter")]
        [TestCase(KeyCode.BackQuote, "Backquote")]
        [TestCase(KeyCode.LeftControl, "LeftCtrl")]
        [TestCase(KeyCode.Tab, "Tab")]
        public void KeyNames_MapToTheInputSystem(KeyCode key, string expected)
        {
            Assert.AreEqual(expected, SensorDebugKeys.ToInputSystemKeyName(key));
        }

        [TestCase(KeyCode.F1)]
        [TestCase(KeyCode.Alpha1)]
        [TestCase(KeyCode.Keypad0)]
        [TestCase(KeyCode.Return)]
        [TestCase(KeyCode.BackQuote)]
        [TestCase(KeyCode.Space)]
        [TestCase(KeyCode.Escape)]
        [TestCase(KeyCode.LeftArrow)]
        public void CommonKeys_CanBeRead(KeyCode key)
        {
            Assert.IsTrue(SensorDebugKeys.CanRead(key));
        }

        [Test]
        public void NoKeyAndMouseButtons_CannotBeRead()
        {
            Assert.IsFalse(SensorDebugKeys.CanRead(KeyCode.None));
#if SENSOR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            Assert.IsFalse(SensorDebugKeys.CanRead(KeyCode.Mouse0), "A mouse button is not a keyboard key.");
#endif
        }
    }
}
