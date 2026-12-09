using System;
using UnityEngine;
#if SENSOR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SensorSystem
{
    /// <summary>
    /// Reads a key for the QA overlay with whichever input the project uses. The key is set as a KeyCode, which works in
    /// the inspector either way; with the Input System it is mapped to the matching Key. Sensor.Runtime only uses the
    /// Input System when the package is installed (SENSOR_INPUT_SYSTEM is defined by the assembly definition).
    /// </summary>
    public static class SensorDebugKeys
    {
        /// <summary>True on the frame the key went down. Replace it to read keys another way, such as in tests.</summary>
        public static Func<KeyCode, bool> WasPressedThisFrame { get; set; } = DefaultWasPressed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            WasPressedThisFrame = DefaultWasPressed;
        }

        /// <summary>The Input System's name for this key, for the keys whose names differ between the two systems.</summary>
        public static string ToInputSystemKeyName(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return "Digit" + (key - KeyCode.Alpha0);
            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return "Numpad" + (key - KeyCode.Keypad0);

            switch (key)
            {
                case KeyCode.Return: return "Enter";
                case KeyCode.KeypadEnter: return "NumpadEnter";
                case KeyCode.KeypadPlus: return "NumpadPlus";
                case KeyCode.KeypadMinus: return "NumpadMinus";
                case KeyCode.KeypadMultiply: return "NumpadMultiply";
                case KeyCode.KeypadDivide: return "NumpadDivide";
                case KeyCode.KeypadPeriod: return "NumpadPeriod";
                case KeyCode.KeypadEquals: return "NumpadEquals";
                case KeyCode.LeftControl: return "LeftCtrl";
                case KeyCode.RightControl: return "RightCtrl";
                case KeyCode.LeftCommand: return "LeftMeta";
                case KeyCode.RightCommand: return "RightMeta";
                case KeyCode.LeftWindows: return "LeftMeta";
                case KeyCode.RightWindows: return "RightMeta";
                case KeyCode.Print: return "PrintScreen";
                case KeyCode.Numlock: return "NumLock";
                case KeyCode.BackQuote: return "Backquote";
                default: return key.ToString();
            }
        }

        private static bool DefaultWasPressed(KeyCode key)
        {
            if (key == KeyCode.None) return false;

#if SENSOR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return false;
            if (!Enum.TryParse(ToInputSystemKeyName(key), true, out Key mapped) || mapped == Key.None) return false;
            return keyboard[mapped].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(key);
#else
            return false;
#endif
        }

        /// <summary>True when the key can be read with the project's input setup. The inspector warns when it cannot.</summary>
        public static bool CanRead(KeyCode key)
        {
            if (key == KeyCode.None) return false;
#if SENSOR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            return Enum.TryParse(ToInputSystemKeyName(key), true, out Key mapped) && mapped != Key.None;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return true;
#else
            return false;
#endif
        }
    }
}
