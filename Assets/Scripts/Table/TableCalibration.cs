using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VisualPathologies.Menu;
using VisualPathologies.Vision;

namespace VisualPathologies.Table
{
    // Manual table calibration: touch 3 corners of the real table with the tip of the
    // right controller (trigger), check the grid, then confirm or retry.
    // In the editor, click the corners of the test table with the mouse.
    // Result: TableFrame, a transform at the centre of the table top
    // (forward = away from the user, right = along the front edge), plus Width and Depth.
    // Tasks place their objects relative to TableFrame, so nothing floats.
    public class TableCalibration : MonoBehaviour
    {
        public static TableCalibration Instance { get; private set; }

        [Tooltip("Tip of the controller relative to its tracked pose (metres). Tune it with the grid.")]
        [SerializeField] private Vector3 tipOffset = new Vector3(0f, -0.02f, 0.06f);
        [SerializeField] private float gridSpacing = 0.1f;
        [SerializeField] private Color gridColor = new Color(0.37f, 0.93f, 0.84f, 0.9f);

        [Header("Texts")]
        [SerializeField] private string[] stepTexts =
        {
            "1/3  Toca com a ponta do comando direito no canto da FRENTE à ESQUERDA e carrega no gatilho.",
            "2/3  Agora o canto da FRENTE à DIREITA.",
            "3/3  Agora o canto do FUNDO à ESQUERDA."
        };
        [SerializeField] private string editorHint = "No editor: clica com o rato no canto da mesa.";
        [SerializeField] private string confirmText = "A grelha coincide com a mesa real?";
        [SerializeField] private string tooSmallText = "Pontos demasiado próximos. Repete.";
        [SerializeField] private string retryText = "Repetir";
        [SerializeField] private string confirmButtonText = "Confirmar";

        public bool IsCalibrated { get; private set; }
        public bool IsBusy => state != State.Idle;
        public Transform TableFrame { get; private set; }
        public float Width { get; private set; }
        public float Depth { get; private set; }

        public event Action Calibrated;

        private enum State { Idle, Collecting, Confirming }

        private State state;
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<GameObject> markers = new List<GameObject>();
        private Transform head, rightHand, tipMarker, grid;
        private BoxCollider surface;
        private InputAction trigger;
        private Material lineMat;
        private Canvas hud;
        private Text hudText;
        private GameObject hudButtons;
        private int beginFrame;

        private void Awake()
        {
            Instance = this;
            if (Camera.main != null) head = Camera.main.transform;

            trigger = new InputAction("CalibrationTrigger", InputActionType.Button);
            trigger.AddBinding("<XRController>{RightHand}/{TriggerButton}");
            trigger.AddBinding("<XRController>{RightHand}/triggerPressed");
            trigger.Enable();

            Shader shader = Shader.Find("Sprites/Default");
            lineMat = shader != null ? new Material(shader) : new Material(Canvas.GetDefaultCanvasMaterial());

            TableFrame = new GameObject("CalibratedTable").transform;
            surface = TableFrame.gameObject.AddComponent<BoxCollider>();
            surface.enabled = false;

            grid = new GameObject("TableGrid").transform;
            grid.SetParent(TableFrame, false);
            grid.gameObject.SetActive(false);

            tipMarker = MakeSphere("ControllerTip", 0.012f).transform;
            tipMarker.gameObject.SetActive(false);

            BuildHud();
            HideTestTable();
        }

        // the virtual test table is only for the editor; in the headset it would cover the real table
        private static void HideTestTable()
        {
            if (Application.isEditor)
                return;

            GameObject test = GameObject.Find("TestProps");
            if (test != null)
                test.SetActive(false);
        }

        // ---------- public API ----------

        public void BeginCalibration()
        {
            ClearMarkers();
            grid.gameObject.SetActive(false);
            state = State.Collecting;
            beginFrame = Time.frameCount; // ignore the click that opened the calibration

            SetSuppressed(true);
            SetRays(false);
            ShowHud(StepText(), false);
            PlaceHud(head.position + Flat(head.forward).normalized * 0.6f + Vector3.up * 0.05f);
        }

        public void Cancel()
        {
            state = State.Idle;
            ClearMarkers();
            tipMarker.gameObject.SetActive(false);
            grid.gameObject.SetActive(false);
            hud.gameObject.SetActive(false);
            SetSuppressed(false);
        }

        // ---------- collecting points ----------

        private void Update()
        {
            if (rightHand == null)
            {
                GameObject rh = GameObject.Find("Right Controller");
                if (rh != null) rightHand = rh.transform;
            }

            if (state != State.Collecting || Time.frameCount == beginFrame)
                return;

            bool hasHand = rightHand != null && !Application.isEditor;
            if (hasHand)
            {
                tipMarker.gameObject.SetActive(true);
                tipMarker.position = rightHand.TransformPoint(tipOffset);
                if (trigger.WasPressedThisFrame())
                    AddPoint(tipMarker.position);
            }

            // editor: click on the test table
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out RaycastHit hit, 10f) && hit.collider != surface)
                    AddPoint(hit.point);
            }
        }

        private void AddPoint(Vector3 p)
        {
            points.Add(p);
            GameObject m = MakeSphere("CalibrationPoint", 0.02f);
            m.transform.position = p;
            markers.Add(m);

            if (points.Count < 3)
            {
                ShowHud(StepText(), false);
                return;
            }

            tipMarker.gameObject.SetActive(false);
            if (!Compute())
            {
                ShowHud(tooSmallText, false);
                ClearMarkers();
                return;
            }

            state = State.Confirming;
            grid.gameObject.SetActive(true);
            SetRays(true);
            ShowHud(confirmText, true);
            PlaceHud(TableFrame.position + TableFrame.forward * (Depth * 0.5f) + Vector3.up * 0.3f);
        }

        private bool Compute()
        {
            Vector3 frontLeft = points[0], frontRight = points[1], backLeft = points[2];

            Vector3 right = Flat(frontRight - frontLeft);
            float width = right.magnitude;
            if (width < 0.15f) return false;
            right /= width;

            Vector3 forward = Vector3.Cross(right, Vector3.up);
            float depth = Vector3.Dot(Flat(backLeft - frontLeft), forward);
            if (depth < 0f) { forward = -forward; depth = -depth; }
            if (depth < 0.15f) return false;

            float height = (frontLeft.y + frontRight.y + backLeft.y) / 3f;
            Vector3 centre = frontLeft + right * (width * 0.5f) + forward * (depth * 0.5f);
            centre.y = height;

            TableFrame.SetPositionAndRotation(centre, Quaternion.LookRotation(forward, Vector3.up));
            Width = width;
            Depth = depth;

            surface.size = new Vector3(width, 0.02f, depth);
            surface.center = new Vector3(0f, -0.01f, 0f);
            BuildGrid();
            return true;
        }

        private void Confirm()
        {
            IsCalibrated = true;
            surface.enabled = true;
            state = State.Idle;
            ClearMarkers();
            grid.gameObject.SetActive(false);
            hud.gameObject.SetActive(false);
            SetSuppressed(false);
            Calibrated?.Invoke();
        }

        // ---------- visuals ----------

        private void BuildGrid()
        {
            foreach (Transform child in grid)
                Destroy(child.gameObject);

            float hw = Width * 0.5f, hd = Depth * 0.5f, y = 0.003f;
            Line(new[] { new Vector3(-hw, y, -hd), new Vector3(hw, y, -hd), new Vector3(hw, y, hd), new Vector3(-hw, y, hd) }, true, 0.004f);

            for (float x = -hw + gridSpacing; x < hw - 0.01f; x += gridSpacing)
                Line(new[] { new Vector3(x, y, -hd), new Vector3(x, y, hd) }, false, 0.0015f);
            for (float z = -hd + gridSpacing; z < hd - 0.01f; z += gridSpacing)
                Line(new[] { new Vector3(-hw, y, z), new Vector3(hw, y, z) }, false, 0.0015f);
        }

        private void Line(Vector3[] pts, bool loop, float width)
        {
            LineRenderer lr = new GameObject("GridLine").AddComponent<LineRenderer>();
            lr.transform.SetParent(grid, false);
            lr.useWorldSpace = false;
            lr.loop = loop;
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
            lr.widthMultiplier = width;
            lr.sharedMaterial = lineMat;
            lr.startColor = lr.endColor = gridColor;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private GameObject MakeSphere(string name, float size)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = name;
            Destroy(s.GetComponent<Collider>());
            s.transform.localScale = Vector3.one * size;
            Renderer r = s.GetComponent<Renderer>();
            r.sharedMaterial = lineMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return s;
        }

        private void ClearMarkers()
        {
            points.Clear();
            foreach (GameObject m in markers)
                Destroy(m);
            markers.Clear();
        }

        private void BuildHud()
        {
            GameObject go = new GameObject("CalibrationHud", typeof(RectTransform));
            hud = go.AddComponent<Canvas>();
            hud.renderMode = RenderMode.WorldSpace;
            hud.sortingOrder = 100;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 6f;

            RectTransform root = (RectTransform)go.transform;
            root.sizeDelta = new Vector2(560f, 210f);
            root.localScale = Vector3.one * 0.001f;

            RectTransform panel = UiFactory.MakeRect("Panel", root, 0, 0, 560, 210);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            UiFactory.MakeImage(panel, UiFactory.Rounded, new Color(0.11f, 0.11f, 0.12f, 0.95f));

            hudText = UiFactory.MakeText(panel, "Text", 30, 24, 500, 90, "", 22, Color.white, true);

            hudButtons = UiFactory.MakeRect("Buttons", panel, 0, 0, 560, 210).gameObject;
            MakeButton((RectTransform)hudButtons.transform, 30, 124, retryText, false).Clicked += BeginCalibration;
            MakeButton((RectTransform)hudButtons.transform, 290, 124, confirmButtonText, true).Clicked += Confirm;

            go.SetActive(false);
        }

        private MenuButton MakeButton(RectTransform parent, float x, float y, string text, bool primary)
        {
            Color teal = new Color(0.37f, 0.93f, 0.84f, 1f);
            RectTransform r = UiFactory.MakeRect(text, parent, x, y, 240, 64);
            Image bg = UiFactory.MakeImage(r, UiFactory.Rounded, Color.white);
            Text t = UiFactory.MakeText(r, "Label", 0, 0, 240, 64, text, 22, Color.white, true, TextAnchor.MiddleCenter);

            MenuButton b = r.gameObject.AddComponent<MenuButton>();
            b.background = bg;
            b.label = t;
            b.normalColor = primary ? teal : new Color(1f, 1f, 1f, 0.10f);
            b.hoverColor = primary ? new Color(0.62f, 1f, 0.93f, 1f) : new Color(teal.r, teal.g, teal.b, 0.22f);
            if (primary) b.labelColor = b.labelSelectedColor = new Color(0.05f, 0.09f, 0.09f, 1f);
            b.AddCollider();
            return b;
        }

        private void ShowHud(string text, bool buttons)
        {
            hud.gameObject.SetActive(true);
            hudText.text = buttons || !Application.isEditor ? text : text + "\n" + editorHint;
            hudButtons.SetActive(buttons);
        }

        private void PlaceHud(Vector3 pos)
        {
            hud.transform.position = pos;
            hud.transform.rotation = Quaternion.LookRotation(pos - head.position, Vector3.up);
        }

        private string StepText() => stepTexts[Mathf.Clamp(points.Count, 0, stepTexts.Length - 1)];

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private static void SetSuppressed(bool on)
        {
            if (VisionEffectController.Instance != null)
                VisionEffectController.Instance.Suppressed = on;
        }

        private static void SetRays(bool on)
        {
            if (XRPointers.Instance != null)
                XRPointers.Instance.RaysVisible = on;
        }

        private void OnDestroy()
        {
            trigger?.Dispose();
            if (Instance == this)
                Instance = null;
        }
    }
}
