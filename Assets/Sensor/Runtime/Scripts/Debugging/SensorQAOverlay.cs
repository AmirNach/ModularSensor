using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace SensorSystem
{
    /// <summary>
    /// The QA overlay, for testers in a build. Add one to a scene and it opens, with a button on screen and/or a key, a panel
    /// with every sensor and detector: their objects, their condition trees, and the values of each condition, which can be
    /// changed while the game runs. In the Editor the sensors' visuals are gizmos only. In a build, where gizmos do not exist,
    /// the panel has a "Show visuals in game" switch that draws them as lines in the game. It starts off, and only the panel can turn it on.
    /// It runs in the Editor and in development builds, and in release builds only when Include In Release Builds is on.
    /// Open and close it by dispatching commands, from any code.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Sensor/Sensor QA Overlay")]
    public class SensorQAOverlay : MonoBehaviour, ISensorDebugReceiver
    {
        /// <summary>How the panel is opened and closed.</summary>
        public enum OpenMode
        {
            [InspectorName("Button and key")] ButtonAndKey,
            [InspectorName("Button only")] ButtonOnly,
            [InspectorName("Key only")] KeyOnly,
        }

        private const string ThemePath = "SensorSystem/SensorRuntimeTheme";

        /// <summary>Decides whether overlays switch on. The default is the Editor and development builds. Replace it to change that.</summary>
        public static Func<bool> AvailabilityCheck { get; set; } = DefaultAvailability;

        [SerializeField, Tooltip("Off: the overlay runs in the Editor and in development builds only. On: it runs in release builds too, so anyone playing that build can open it.")]
        private bool _includeInReleaseBuilds;

        [SerializeField, Tooltip("Open the panel as soon as the game starts.")]
        private bool _startOpen;

        [SerializeField, Tooltip("Open and close the panel with the on-screen button, a keyboard key, or both. Key only hides the button.")]
        private OpenMode _openWith = OpenMode.ButtonAndKey;

        [SerializeField, Tooltip("The key that opens and closes the panel. Not used with Button only, and ignored while typing in one of the panel's fields.")]
        private KeyCode _toggleKey = KeyCode.F1;

        /// <summary>How the panel is opened. Can be changed while the game runs.</summary>
        public OpenMode OpenWith
        {
            get => _openWith;
            set
            {
                _openWith = value;
                ApplyOpenState();
            }
        }

        /// <summary>The key that opens and closes the panel. Can be changed while the game runs.</summary>
        public KeyCode ToggleKey
        {
            get => _toggleKey;
            set => _toggleKey = value;
        }

        /// <summary>
        /// True where visuals can be drawn in the game: in a build. In the Editor the visuals are gizmos only.
        /// Replace it to change that, such as in tests.
        /// </summary>
        public static Func<bool> GameVisualsAvailable { get; set; } = DefaultGameVisualsAvailable;

        private static bool DefaultGameVisualsAvailable() => !Application.isEditor;

        // Not serialized on purpose: it starts off in every run, and only the panel's switch turns it on.
        private bool _drawVisualsInGame;

        /// <summary>
        /// The panel's "Show visuals in game" switch: draw the sensors' visuals as lines in the game. Off at start.
        /// Has no effect where GameVisualsAvailable is false, as in the Editor.
        /// </summary>
        public bool DrawVisualsInGame
        {
            get => _drawVisualsInGame;
            set
            {
                _drawVisualsInGame = value;
                _panel?.ShowVisualsToggle.SetValueWithoutNotify(value);
                if (!value) _lines.Clear();
            }
        }

        /// <summary>How many lines of sensor visuals the game view gets this frame.</summary>
        public int VisualLineCount => _lines.Count;

        private bool UsesButton => _openWith != OpenMode.KeyOnly;
        private bool UsesKey => _openWith != OpenMode.ButtonOnly;

        private const float SensorSearchInterval = 1f;
        private readonly List<OverlayGizmoMask.Line> _lines = new List<OverlayGizmoMask.Line>();
        private Sensor[] _sensors = Array.Empty<Sensor>();
        private float _nextSensorSearch;
        private Material _lineMaterial;
        private bool _warnedAboutShader;

        [SerializeField, Min(0), Tooltip("Higher draws on top of other UI.")]
        private int _sortingOrder = 1000;

        private PanelSettings _settings;
        private GameObject _documentObject;
        private UIDocument _document;
        private SensorDebugPanel _panel;
        private Button _toggle;
        private UnityEngine.Object _pendingFocus;
        private bool _isOpen;

        /// <summary>Optional. Draw the overlay into this texture instead of the screen. Used for screenshots and tests.</summary>
        public RenderTexture Target { get; set; }

        public bool IsOpen => _isOpen;

        /// <summary>True when the overlay switched itself on. False in release builds.</summary>
        public bool IsRunning => _document != null;

        public SensorDebugPanel Panel => _panel;

        public VisualElement Root => _document != null ? _document.rootVisualElement : null;

        public Button ToggleButton => _toggle;

        private static bool DefaultAvailability() => Debug.isDebugBuild;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AvailabilityCheck = DefaultAvailability;
            GameVisualsAvailable = DefaultGameVisualsAvailable;
        }

        private void OnEnable()
        {
            bool available = _includeInReleaseBuilds || (AvailabilityCheck?.Invoke() ?? false);
            if (!available) return;

            SensorDebugEventSystem.EnsureExists();
            CreateDocument();
            SensorDebug.Register(this);
            _isOpen = _startOpen;
            _nextSensorSearch = 0f;

            // One of these fires, depending on the render pipeline.
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            Camera.onPostRender += OnPostRenderCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            Camera.onPostRender -= OnPostRenderCamera;
            _lines.Clear();
            _sensors = Array.Empty<Sensor>();
            if (_lineMaterial != null)
            {
                if (Application.isPlaying) Destroy(_lineMaterial); else DestroyImmediate(_lineMaterial);
                _lineMaterial = null;
            }

            SensorDebug.Unregister(this);
            OverlayGizmoMask.Withdraw(this);
            _panel?.SetActive(false);
            _panel = null;
            _toggle = null;

            if (_documentObject != null)
            {
                if (Application.isPlaying) Destroy(_documentObject); else DestroyImmediate(_documentObject);
            }
            if (_settings != null)
            {
                if (Application.isPlaying) Destroy(_settings); else DestroyImmediate(_settings);
            }
            _document = null;
            _documentObject = null;
            _settings = null;
        }

        void ISensorDebugReceiver.SetOpen(bool open) => SetOpen(open);

        public void SetOpen(bool open)
        {
            _isOpen = open;
            ApplyOpenState();
        }

        public void Focus(Sensor sensor) => FocusOn(sensor);

        public void Focus(Detector detector) => FocusOn(detector);

        public void ResetValues(Sensor sensor)
        {
            if (sensor != null)
            {
                sensor.ResetToSettings();
            }
        }

        private void FocusOn(UnityEngine.Object target)
        {
            if (_panel == null)
            {
                _pendingFocus = target;
                return;
            }
            _panel.Focus(target);
        }

        private void CreateDocument()
        {
            _settings = ScriptableObject.CreateInstance<PanelSettings>();
            _settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>(ThemePath);
            _settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _settings.referenceResolution = new Vector2Int(1280, 720);
            _settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _settings.match = 0.5f;
            _settings.sortingOrder = _sortingOrder;
            _settings.targetTexture = Target;

            // Created while playing and never saved, so it cannot dirty the scene.
            _documentObject = new GameObject("Sensor Debug UI") { hideFlags = HideFlags.HideAndDontSave };
            _documentObject.transform.SetParent(transform, false);
            _document = _documentObject.AddComponent<UIDocument>();
            _document.panelSettings = _settings;

            StartCoroutine(BuildUiWhenReady());
        }

        private IEnumerator BuildUiWhenReady()
        {
            while (_document != null && _document.rootVisualElement == null)
            {
                yield return null;
            }
            if (_document == null) yield break;

            VisualElement root = _document.rootVisualElement;
            SensorStyles.Apply(root, true);
            root.AddToClassList("sensor-overlay");
            // Only the button and the panel take the mouse. Everything else reaches the game.
            root.pickingMode = PickingMode.Ignore;

            _toggle = new Button(() => SensorDebug.Dispatch(new ToggleOverlayCommand())) { text = "Sensors" };
            _toggle.AddToClassList("sensor-overlay-toggle");
            root.Add(_toggle);

            _panel = new SensorDebugPanel();
            root.Add(_panel);

            // Only offered where gizmos are not: in a build.
            Toggle visuals = _panel.ShowVisualsToggle;
            visuals.style.display = (GameVisualsAvailable?.Invoke() ?? false) ? DisplayStyle.Flex : DisplayStyle.None;
            visuals.SetValueWithoutNotify(_drawVisualsInGame);
            visuals.RegisterValueChangedCallback(change => DrawVisualsInGame = change.newValue);

            ApplyOpenState();
            if (_pendingFocus != null)
            {
                _panel.Focus(_pendingFocus);
                _pendingFocus = null;
            }
        }

        private void Update()
        {
            if (_document == null || !UsesKey || IsTypingInPanel()) return;

            if (SensorDebugKeys.WasPressedThisFrame(_toggleKey))
            {
                SensorDebug.Dispatch(new ToggleOverlayCommand());
            }
        }

        // A key like S must still type into the search field rather than close the panel.
        private bool IsTypingInPanel()
        {
            VisualElement root = Root;
            if (root?.panel?.focusController?.focusedElement is not VisualElement focused) return false;

            for (VisualElement element = focused; element != null; element = element.parent)
            {
                if (element.ClassListContains(TextField.ussClassName) || element.ClassListContains("unity-base-text-field")) return true;
            }
            return false;
        }

#if UNITY_EDITOR
        // Changing the mode in the inspector while playing shows or hides the button right away.
        private void OnValidate()
        {
            ApplyOpenState();
        }
#endif

        private void LateUpdate()
        {
            if (_document == null) return;

            CollectVisuals();

            if (_toggle == null || _panel == null) return;

            VisualElement root = _document.rootVisualElement;
            if (root == null || root.layout.width <= 0f || root.layout.height <= 0f) return;

            // The panel's units are not pixels, so scale them to the screen. Unity's screen y starts at the bottom.
            float screenWidth = Target != null ? Target.width : Screen.width;
            float screenHeight = Target != null ? Target.height : Screen.height;
            float scaleX = screenWidth / root.layout.width;
            float scaleY = screenHeight / root.layout.height;

            Rect ToScreen(Rect r) => new Rect(r.xMin * scaleX, screenHeight - r.yMax * scaleY, r.width * scaleX, r.height * scaleY);

            // A hidden button covers nothing, so it does not mask the gizmos.
            if (UsesButton)
            {
                OverlayGizmoMask.Publish(this, _isOpen
                    ? new[] { ToScreen(_toggle.worldBound), ToScreen(_panel.worldBound) }
                    : new[] { ToScreen(_toggle.worldBound) });
            }
            else
            {
                OverlayGizmoMask.Publish(this, _isOpen ? new[] { ToScreen(_panel.worldBound) } : Array.Empty<Rect>());
            }
        }

        // ---------- Visuals in the game view ----------

        // Asks every running sensor for its lines once a frame, after the sensors' refreshes, and keeps them for the cameras.
        private void CollectVisuals()
        {
            _lines.Clear();
            if (!_drawVisualsInGame || !(GameVisualsAvailable?.Invoke() ?? false)) return;

            if (Time.unscaledTime >= _nextSensorSearch)
            {
                _nextSensorSearch = Time.unscaledTime + SensorSearchInterval;
                _sensors = FindObjectsByType<Sensor>(FindObjectsSortMode.None);
            }

            OverlayGizmoMask.BeginCapture(_lines);
            try
            {
                foreach (Sensor sensor in _sensors)
                {
                    // A sensor that is switched off shows nothing, like it detects nothing.
                    if (sensor != null && sensor.isActiveAndEnabled)
                    {
                        sensor.DrawVisuals();
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
            finally
            {
                OverlayGizmoMask.EndCapture();
            }
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera) => DrawLines(camera);

        private void OnPostRenderCamera(Camera camera) => DrawLines(camera);

        private void DrawLines(Camera camera)
        {
            // Game cameras only: the Scene view shows the same lines as gizmos.
            if (_lines.Count == 0 || camera == null || camera.cameraType != CameraType.Game) return;
            if (!EnsureLineMaterial()) return;

            _lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.LoadProjectionMatrix(camera.projectionMatrix);
            GL.modelview = camera.worldToCameraMatrix;
            GL.Begin(GL.LINES);
            foreach (OverlayGizmoMask.Line line in _lines)
            {
                GL.Color(line.Color);
                GL.Vertex(line.From);
                GL.Vertex(line.To);
            }
            GL.End();
            GL.PopMatrix();
        }

        private bool EnsureLineMaterial()
        {
            if (_lineMaterial != null) return true;

            // Unity's own shader for colored lines, which is in every build.
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
            {
                if (!_warnedAboutShader)
                {
                    _warnedAboutShader = true;
                    Debug.LogWarning("Sensor QA Overlay cannot draw the sensors' visuals: the shader Hidden/Internal-Colored is not in this build. Add it under Project Settings > Graphics > Always Included Shaders.", this);
                }
                return false;
            }

            _lineMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _lineMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _lineMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _lineMaterial.SetInt("_Cull", (int)CullMode.Off);
            _lineMaterial.SetInt("_ZWrite", 0);
            // Seen through walls, like gizmos: a tester needs to see a ray even when something is in front of it.
            _lineMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
            return true;
        }

        private void ApplyOpenState()
        {
            if (_panel == null || _toggle == null) return;

            _panel.style.display = _isOpen ? DisplayStyle.Flex : DisplayStyle.None;
            _panel.SetActive(_isOpen);
            _toggle.style.display = UsesButton ? DisplayStyle.Flex : DisplayStyle.None;
            _toggle.text = _isOpen ? "Sensors ✕" : "Sensors";
            _toggle.EnableInClassList("sensor-overlay-toggle--open", _isOpen);
        }
    }
}
