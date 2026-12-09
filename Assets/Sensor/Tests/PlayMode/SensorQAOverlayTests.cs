using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace SensorSystem.Tests
{
    public class SensorQAOverlayTests
    {
        // Longer than the collection's 1s scan plus one 0.5s sensor refresh.
        private const float SettleSeconds = 1.8f;
        private static readonly Vector3 InFront = new Vector3(0f, 0f, 20f);

        private readonly List<Object> _created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            SensorQAOverlay.AvailabilityCheck = () => true;
        }

        [TearDown]
        public void TearDown()
        {
            SensorQAOverlay.AvailabilityCheck = () => Debug.isDebugBuild;
            SensorDebugKeys.WasPressedThisFrame = DefaultKeyCheck;
            SensorQAOverlay.GameVisualsAvailable = () => !Application.isEditor;

            foreach (Object created in _created)
            {
                if (created != null) Object.DestroyImmediate(created);
            }
            _created.Clear();

            GameObject eventSystem = GameObject.Find("EventSystem (sensor debug)");
            if (eventSystem != null) Object.DestroyImmediate(eventSystem);
            if (ObjectsProvider.Instance != null) Object.DestroyImmediate(ObjectsProvider.Instance.gameObject);
        }

        private static void SetField(object owner, string field, object value)
        {
            owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);
        }

        private Sensor CreateSensor(Condition root, Vector3 position = default)
        {
            var settings = ScriptableObject.CreateInstance<SensorSettings>();
            SetField(settings, "_refreshRate", SensorSettings.MinRefreshRate);
            settings.Root = root;
            _created.Add(settings);

            var owner = new GameObject("Test sensor");
            owner.SetActive(false);
            owner.transform.position = position;
            Sensor sensor = owner.AddComponent<Sensor>();
            SetField(sensor, "_settings", settings);
            _created.Add(owner);
            owner.SetActive(true);
            return sensor;
        }

        private GameObject CreateTarget(string name, Vector3 position)
        {
            GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.name = name;
            target.transform.position = position;
            target.AddComponent<DetectableEntity>();
            _created.Add(target);
            return target;
        }

        private SensorQAOverlay CreateOverlay(bool includeInReleaseBuilds = false)
        {
            var owner = new GameObject("Test overlay");
            owner.SetActive(false);
            SensorQAOverlay overlay = owner.AddComponent<SensorQAOverlay>();
            SetField(overlay, "_includeInReleaseBuilds", includeInReleaseBuilds);
            _created.Add(owner);
            owner.SetActive(true);
            return overlay;
        }

        private static IEnumerator WaitForUi(SensorQAOverlay overlay)
        {
            float giveUp = Time.time + 3f;
            while (overlay.Panel == null && Time.time < giveUp)
            {
                yield return null;
            }
            Assert.IsNotNull(overlay.Panel, "The overlay should have built its UI.");
        }

        private static void Click(Button button)
        {
            // Pressing a button needs pointer events, so run the handler the button holds.
            FieldInfo field = typeof(Clickable)
                .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .First(candidate => candidate.FieldType == typeof(Action) && candidate.GetValue(button.clickable) != null);
            ((Action)field.GetValue(button.clickable)).Invoke();
        }

        private static readonly Func<KeyCode, bool> DefaultKeyCheck = SensorDebugKeys.WasPressedThisFrame;

        // Pretends the key is pressed for exactly one frame.
        private static IEnumerator PressKey(KeyCode key)
        {
            KeyCode pressed = key;
            SensorDebugKeys.WasPressedThisFrame = candidate => candidate == pressed;
            yield return null;
            SensorDebugKeys.WasPressedThisFrame = _ => false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheKey_OpensAndClosesThePanel()
        {
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);
            Assert.AreEqual(SensorQAOverlay.OpenMode.ButtonAndKey, overlay.OpenWith);
            Assert.AreEqual(KeyCode.F1, overlay.ToggleKey);

            yield return PressKey(KeyCode.F1);
            Assert.IsTrue(overlay.IsOpen);

            yield return PressKey(KeyCode.F2);
            Assert.IsTrue(overlay.IsOpen, "Another key does nothing.");

            yield return PressKey(KeyCode.F1);
            Assert.IsFalse(overlay.IsOpen);
        }

        [UnityTest]
        public IEnumerator AKeyChangedAtRuntime_IsTheOneUsed()
        {
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            overlay.ToggleKey = KeyCode.Tab;
            yield return PressKey(KeyCode.F1);
            Assert.IsFalse(overlay.IsOpen);

            yield return PressKey(KeyCode.Tab);
            Assert.IsTrue(overlay.IsOpen);
        }

        [UnityTest]
        public IEnumerator ButtonOnly_IgnoresTheKey_AndShowsTheButton()
        {
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            overlay.OpenWith = SensorQAOverlay.OpenMode.ButtonOnly;
            yield return PressKey(KeyCode.F1);
            Assert.IsFalse(overlay.IsOpen);
            Assert.AreEqual(DisplayStyle.Flex, overlay.ToggleButton.style.display.value);

            Click(overlay.ToggleButton);
            Assert.IsTrue(overlay.IsOpen);
        }

        [UnityTest]
        public IEnumerator KeyOnly_HidesTheButton_AndTheKeyStillWorks()
        {
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            overlay.OpenWith = SensorQAOverlay.OpenMode.KeyOnly;
            Assert.AreEqual(DisplayStyle.None, overlay.ToggleButton.style.display.value);

            yield return PressKey(KeyCode.F1);
            Assert.IsTrue(overlay.IsOpen);
            Assert.AreEqual(DisplayStyle.None, overlay.ToggleButton.style.display.value, "Stays hidden while open.");

            overlay.OpenWith = SensorQAOverlay.OpenMode.ButtonAndKey;
            Assert.AreEqual(DisplayStyle.Flex, overlay.ToggleButton.style.display.value);
        }

        [UnityTest]
        public IEnumerator InAReleaseBuild_IncludeInReleaseBuilds_KeepsItRunning()
        {
            SensorQAOverlay.AvailabilityCheck = () => false;

            SensorQAOverlay overlay = CreateOverlay(includeInReleaseBuilds: true);
            yield return WaitForUi(overlay);

            Assert.IsTrue(overlay.IsRunning);
            Assert.IsTrue(SensorDebug.Dispatch(new ToggleOverlayCommand()));
            Assert.IsTrue(overlay.IsOpen);
        }

        [UnityTest]
        public IEnumerator InTheEditor_VisualsAreGizmosOnly_AndThePanelOffersNoSwitch()
        {
            // The default: the Editor, where gizmos show the visuals.
            CreateSensor(new InFrustum { ShowVisual = true });
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            Assert.AreEqual(DisplayStyle.None, overlay.Panel.ShowVisualsToggle.style.display.value);
            overlay.DrawVisualsInGame = true;
            yield return null;
            Assert.AreEqual(0, overlay.VisualLineCount, "Nothing is drawn in the game in the Editor, even when asked.");
        }

        [UnityTest]
        public IEnumerator InABuild_VisualsStartOff_AndThePanelSwitchTurnsThemOn()
        {
            SensorQAOverlay.GameVisualsAvailable = () => true;
            CreateSensor(new InFrustum { ShowVisual = true });
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);
            yield return null;

            Toggle toggle = overlay.Panel.ShowVisualsToggle;
            Assert.AreEqual(DisplayStyle.Flex, toggle.style.display.value, "The panel offers the switch in a build.");
            Assert.IsFalse(toggle.value);
            Assert.IsFalse(overlay.DrawVisualsInGame);
            Assert.AreEqual(0, overlay.VisualLineCount, "Off by default.");

            toggle.value = true;
            yield return null;
            Assert.IsTrue(overlay.DrawVisualsInGame);
            Assert.AreEqual(12, overlay.VisualLineCount, "The frustum's twelve edges.");

            toggle.value = false;
            yield return null;
            Assert.AreEqual(0, overlay.VisualLineCount);
        }

        [UnityTest]
        public IEnumerator Visuals_AreDrawnInTheGame_OnlyForRunningSensors_AndCanBeSwitchedOff()
        {
            SensorQAOverlay.GameVisualsAvailable = () => true;
            Sensor sensor = CreateSensor(new InFrustum { ShowVisual = true });
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);
            overlay.DrawVisualsInGame = true;
            yield return null;

            Assert.AreEqual(12, overlay.VisualLineCount, "The frustum's twelve edges.");
            Assert.IsTrue(overlay.Panel.ShowVisualsToggle.value, "The switch follows the setting.");

            sensor.enabled = false;
            yield return null;
            Assert.AreEqual(0, overlay.VisualLineCount, "A switched-off sensor shows nothing.");

            sensor.enabled = true;
            yield return null;
            Assert.AreEqual(12, overlay.VisualLineCount);

            overlay.DrawVisualsInGame = false;
            yield return null;
            Assert.AreEqual(0, overlay.VisualLineCount);
        }

        [UnityTest]
        public IEnumerator Visuals_FollowEachConditionsShowVisualSwitch()
        {
            SensorQAOverlay.GameVisualsAvailable = () => true;
            Sensor sensor = CreateSensor(new InFrustum { ShowVisual = false });
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);
            overlay.DrawVisualsInGame = true;
            yield return null;
            Assert.AreEqual(0, overlay.VisualLineCount);

            ((VisualCondition)sensor.RuntimeRoot).ShowVisual = true;
            yield return null;
            Assert.AreEqual(12, overlay.VisualLineCount);
        }

        [UnityTest]
        public IEnumerator InAReleaseBuild_TheOverlaySwitchesItselfOff()
        {
            SensorQAOverlay.AvailabilityCheck = () => false;

            SensorQAOverlay overlay = CreateOverlay();
            yield return null;
            yield return null;

            Assert.IsFalse(overlay.IsRunning);
            Assert.IsNull(overlay.Panel);
            Assert.IsFalse(SensorDebug.HasReceiver);
            Assert.IsFalse(SensorDebug.Dispatch(new ToggleOverlayCommand()), "Dispatching with no overlay is harmless.");
        }

        [UnityTest]
        public IEnumerator ToggleCommand_OpensAndClosesThePanel()
        {
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            Assert.IsTrue(overlay.IsRunning);
            Assert.IsFalse(overlay.IsOpen);
            Assert.AreEqual(DisplayStyle.None, overlay.Panel.resolvedStyle.display);

            Assert.IsTrue(SensorDebug.Dispatch(new ToggleOverlayCommand()));
            Assert.IsTrue(overlay.IsOpen);
            Assert.AreEqual(DisplayStyle.Flex, overlay.Panel.style.display.value);

            SensorDebug.Dispatch(new ToggleOverlayCommand());
            Assert.IsFalse(overlay.IsOpen);
            Assert.AreEqual(DisplayStyle.None, overlay.Panel.style.display.value);
        }

        [UnityTest]
        public IEnumerator TheOnScreenButton_DispatchesTheSameCommand()
        {
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            Click(overlay.ToggleButton);
            Assert.IsTrue(overlay.IsOpen);

            Click(overlay.ToggleButton);
            Assert.IsFalse(overlay.IsOpen);
        }

        [UnityTest]
        public IEnumerator Disabling_TheOverlay_StopsItListening()
        {
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);
            Assert.IsTrue(SensorDebug.HasReceiver);

            overlay.enabled = false;

            Assert.IsFalse(SensorDebug.HasReceiver);
            Assert.IsFalse(SensorDebug.Dispatch(new OpenOverlayCommand()));
        }

        [UnityTest]
        public IEnumerator FocusCommands_OpenThePanelOnThatSensorOrDetector()
        {
            Sensor first = CreateSensor(new InFrustum());
            Sensor second = CreateSensor(new IsMoving());
            var detectorOwner = new GameObject("Test detector");
            detectorOwner.SetActive(false);
            Detector detector = detectorOwner.AddComponent<Detector>();
            SetField(detector, "_detectorSettings", ScriptableObject.CreateInstance<DetectorSettings>());
            SetField(detector, "_sensors", new List<Sensor> { first, second });
            _created.Add(detectorOwner);
            detectorOwner.SetActive(true);

            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            SensorDebug.Dispatch(new FocusSensorCommand(second));
            Assert.IsTrue(overlay.IsOpen);
            Assert.AreSame(second, overlay.Panel.Selected);
            Assert.IsNotNull(overlay.Root.Q<RuntimeSensorView>(), "A sensor view should be showing.");

            SensorDebug.Dispatch(new FocusDetectorCommand(detector));
            Assert.AreSame(detector, overlay.Panel.Selected);
            Assert.IsNotNull(overlay.Root.Q<RuntimeDetectorView>(), "A detector view should be showing.");
        }

        [UnityTest]
        public IEnumerator OpeningTheOverlay_ShowsTheSensorRightAway_EvenAfterClosingAndReopening()
        {
            Sensor sensor = CreateSensor(new InFrustum());
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            SensorDebug.Dispatch(new OpenOverlayCommand());
            Assert.AreSame(sensor, overlay.Panel.Selected);
            Assert.IsNotNull(overlay.Root.Q<RuntimeSensorView>(), "The first open should show the sensor.");

            SensorDebug.Dispatch(new CloseOverlayCommand());
            Assert.IsNull(overlay.Root.Q<RuntimeSensorView>());

            SensorDebug.Dispatch(new OpenOverlayCommand());
            Assert.AreSame(sensor, overlay.Panel.Selected);
            Assert.IsNotNull(overlay.Root.Q<RuntimeSensorView>(), "Reopening should show the sensor again without switching to another one.");

            // and through the on-screen button, which is how QA does it
            Click(overlay.ToggleButton);
            Click(overlay.ToggleButton);
            Assert.IsNotNull(overlay.Root.Q<RuntimeSensorView>());
        }

        [UnityTest]
        public IEnumerator ClosingThePanel_StopsDebuggingTheSensor()
        {
            CreateTarget("Target", InFront);
            Sensor sensor = CreateSensor(new InFrustum());
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            SensorDebug.Dispatch(new FocusSensorCommand(sensor));
            yield return new WaitForSeconds(SettleSeconds);
            sensor.DebugTarget = sensor.LastCandidates.First();

            SensorDebug.Dispatch(new CloseOverlayCommand());
            yield return null;

            Assert.IsNull(sensor.DebugTarget, "A closed overlay must not leave debug tracking switched on.");
            Assert.AreEqual(0, overlay.Panel.ContentRoot.childCount);
        }

        [UnityTest]
        public IEnumerator EditingAValueInTheOverlay_ChangesWhatTheSensorDetects_AndResetRestoresIt()
        {
            CreateTarget("Target", InFront);
            Sensor sensor = CreateSensor(new InFrustum { MaxDistance = 100f });
            var events = new List<string>();
            sensor.OnNewDetectionEvent += _ => events.Add("new");
            sensor.OnLostDetectionEvent += _ => events.Add("lost");

            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);
            SensorDebug.Dispatch(new FocusSensorCommand(sensor));
            yield return new WaitForSeconds(SettleSeconds);
            CollectionAssert.AreEqual(new[] { "new" }, events);

            // Type a new range into the control, the way QA would.
            NodeCard card = overlay.Root.Query<NodeCard>().ToList().First(candidate => candidate.Parameters.Paths.Contains("MaxDistance"));
            card.SetExpanded(true);
            FloatField field = card.Query<FloatField>().ToList().First(candidate => candidate.label == "Max Distance");
            field.value = 5f;

            Assert.AreEqual(5f, ((InFrustum)sensor.RuntimeRoot).MaxDistance, "The control should write the sensor's own copy.");
            yield return new WaitForSeconds(SettleSeconds);
            CollectionAssert.AreEqual(new[] { "new", "lost" }, events);

            SensorDebug.Dispatch(new ResetSensorValuesCommand(sensor));
            Assert.AreEqual(100f, ((InFrustum)sensor.RuntimeRoot).MaxDistance);
            yield return new WaitForSeconds(SettleSeconds);
            CollectionAssert.AreEqual(new[] { "new", "lost", "new" }, events);

            NodeCard rebuilt = overlay.Root.Query<NodeCard>().ToList().First(candidate => candidate.Parameters.Paths.Contains("MaxDistance"));
            Assert.AreEqual(100f, rebuilt.Parameters.Get("MaxDistance"), "The overlay should show the reset value.");
        }

        [UnityTest]
        public IEnumerator AConditionCardShowsWhatHappenedToThePickedObject()
        {
            CreateTarget("Target", InFront);
            Sensor sensor = CreateSensor(new And { Children = new List<Condition> { new IsMoving { MinMovingVelocity = 1000f }, new InFrustum() } });
            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);
            SensorDebug.Dispatch(new FocusSensorCommand(sensor));
            yield return new WaitForSeconds(SettleSeconds);

            sensor.DebugTarget = sensor.LastCandidates.First();
            yield return new WaitForSeconds(SettleSeconds);

            List<string> statuses = overlay.Root.Query<Label>(className: "sensor-status").ToList().Select(label => label.text).ToList();
            Assert.That(statuses.Any(text => text.Contains("Failed")), "The failing IsMoving should say so.");
            Assert.That(statuses.Any(text => text.Contains("Not reached")), "InFrustum is skipped after the failure.");
        }

        [UnityTest]
        public IEnumerator TheOverlayCreatesAnEventSystemWhenTheSceneHasNone()
        {
            Assert.IsNull(GameObject.Find("EventSystem (sensor debug)"));

            SensorQAOverlay overlay = CreateOverlay();
            yield return WaitForUi(overlay);

            string second = SensorDebugEventSystem.EnsureExists();
            Assert.That(second == "present" || second == "unavailable", $"A second call should find it, but said: {second}");
        }
    }
}
