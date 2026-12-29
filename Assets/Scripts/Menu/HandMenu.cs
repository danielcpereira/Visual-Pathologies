using UnityEngine;
using UnityEngine.UI;
using VisualPathologies.Metrics;
using VisualPathologies.Table;
using VisualPathologies.Vision;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace VisualPathologies.Menu
{
    // Small panel that floats above the LEFT hand when its palm faces the participant:
    //   "-"  level  "+"   changes the pathology intensity (Leve / Média / Forte)
    //   "Abrir menu"      opens the main menu
    // It is operated with the right controller / right hand ray (pinch or trigger).
    // Works during tasks and while exploring; every change is logged by MetricsRecorder.
    // Created by itself when the scene starts (nothing to add to the scene).
    // Editor test: key H shows/hides the panel in front of the camera (mouse + P to click).
    public class HandMenu : MonoBehaviour
    {
        [SerializeField] private bool allowSeverityChange = true;
        [Tooltip("Show the panel when the angle between the palm and the direction to the head is below this (degrees).")]
        [SerializeField] private float showAngle = 50f;
        [Tooltip("...and hide it again above this angle (avoids flicker).")]
        [SerializeField] private float hideAngle = 65f;
        [SerializeField] private float heightAbovePalm = 0.08f;
        [SerializeField] private float minDistance = 0.12f;
        [SerializeField] private float maxDistance = 0.75f;
        [SerializeField] private float smoothing = 18f;
        [Tooltip("Turn on if the panel shows when the back of the hand (not the palm) faces you.")]
        [SerializeField] private bool invertPalmNormal = false;

        [Header("Texts")]
        [SerializeField] private string openMenuText = "Abrir menu";

        private static readonly Color Teal = new Color(0.37f, 0.93f, 0.84f, 1f);

        private MainMenu menu;
        private Transform head;
        private Canvas canvas;
        private Text title, level;
        private MenuButton minus, plus, open;
        private bool shown;
        private float lastWanted;
        private bool placed;
#if UNITY_EDITOR
        private bool editorForce;
#endif

        public bool Visible => shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindFirstObjectByType<HandMenu>() != null || FindFirstObjectByType<MainMenu>() == null)
                return;

            new GameObject("HandMenu").AddComponent<HandMenu>();
        }

        private void Awake()
        {
            if (Camera.main != null)
                head = Camera.main.transform;
            menu = FindFirstObjectByType<MainMenu>();
            Build();
            canvas.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (MetricsRecorder.Instance != null)
                MetricsRecorder.Instance.SeverityAdjustable = allowSeverityChange;
        }

        private void Build()
        {
            GameObject go = new GameObject("HandMenuCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 110;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 8f;

            RectTransform root = (RectTransform)go.transform;
            root.sizeDelta = new Vector2(180f, 132f);
            root.localScale = Vector3.one * 0.001f;

            RectTransform panel = UiFactory.MakeRect("Panel", root, 0f, 0f, 180f, 132f);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            UiFactory.MakeImage(panel, UiFactory.Rounded, new Color(0.11f, 0.11f, 0.12f, 0.97f));

            title = UiFactory.MakeText(panel, "Title", 8, 9, 164, 22, "", 15, Teal, true, TextAnchor.MiddleCenter);

            minus = MakeButton(panel, "Minus", 10, 38, 50, 50, "−", 30);
            plus = MakeButton(panel, "Plus", 120, 38, 50, 50, "+", 30);
            level = UiFactory.MakeText(panel, "Level", 62, 38, 56, 50, "", 19, Color.white, true, TextAnchor.MiddleCenter);
            open = MakeButton(panel, "OpenMenu", 10, 96, 160, 28, openMenuText, 17);

            minus.Clicked += () => Step(-1);
            plus.Clicked += () => Step(+1);
            open.Clicked += () =>
            {
                if (menu != null)
                    menu.OpenFromHandMenu();
            };
        }

        private static MenuButton MakeButton(RectTransform parent, string name, float x, float y, float w, float h, string text, int size)
        {
            RectTransform r = UiFactory.MakeRect(name, parent, x, y, w, h);
            Image bg = UiFactory.MakeImage(r, UiFactory.Rounded, Color.white);
            Text t = UiFactory.MakeText(r, "Label", 0, 0, w, h, text, size, Color.white, true, TextAnchor.MiddleCenter);

            MenuButton b = r.gameObject.AddComponent<MenuButton>();
            b.background = bg;
            b.label = t;
            b.normalColor = new Color(1f, 1f, 1f, 0.10f);
            b.hoverColor = new Color(Teal.r, Teal.g, Teal.b, 0.30f);
            b.AddCollider();
            return b;
        }

        private void Step(int delta)
        {
            VisionEffectController v = VisionEffectController.Instance;
            if (!allowSeverityChange || v == null || v.Condition == VisionCondition.None)
                return;

            int next = Mathf.Clamp((int)v.CurrentSeverity + delta, 0, 2);
            v.SetSeverity((Severity)next);
        }

        private void Update()
        {
            bool want = Wanted(out Vector3 palmPos, out Vector3 normal);

            if (want)
            {
                lastWanted = Time.unscaledTime;
                if (!shown)
                {
                    shown = true;
                    placed = false;
                }
            }
            else if (shown && Time.unscaledTime - lastWanted > 0.15f)
                shown = false;

            if (XRPointers.Instance != null)
                XRPointers.Instance.HandMenuActive = shown;

            if (canvas.gameObject.activeSelf != shown)
                canvas.gameObject.SetActive(shown);

            if (!shown)
                return;

            Refresh();
            if (want)
                Place(palmPos, normal);
        }

        // true while the left palm faces the head (with hysteresis) and nothing else needs the hands
        private bool Wanted(out Vector3 palmPos, out Vector3 normal)
        {
            palmPos = Vector3.zero;
            normal = Vector3.up;

            if (head == null || menu == null || menu.IsOpen)
                return false;
            if (TableCalibration.Instance != null && TableCalibration.Instance.IsBusy)
                return false;

#if UNITY_EDITOR
            // test only: key H shows the panel in front of the camera (no hand in the editor)
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
                editorForce = !editorForce;
            if (editorForce)
            {
                palmPos = head.position + head.forward * 0.4f - head.right * 0.1f - head.up * 0.15f;
                normal = (head.position - palmPos).normalized;
                return true;
            }
#endif

            XRPointers xr = XRPointers.Instance;
            if (xr == null || !xr.TryGetLeftPalm(out palmPos, out normal))
                return false;

            if (invertPalmNormal)
                normal = -normal;

            Vector3 toHead = head.position - palmPos;
            float dist = toHead.magnitude;
            if (dist < minDistance || dist > maxDistance)
                return false;

            float angle = Vector3.Angle(normal, toHead);
            return angle < (shown ? hideAngle : showAngle);
        }

        private void Place(Vector3 palmPos, Vector3 normal)
        {
            Vector3 target = palmPos + normal * heightAbovePalm;
            Quaternion look = Quaternion.LookRotation(target - head.position, Vector3.up);

            Transform t = canvas.transform;
            if (!placed)
            {
                t.SetPositionAndRotation(target, look);
                placed = true;
                return;
            }

            float k = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
            t.position = Vector3.Lerp(t.position, target, k);
            t.rotation = Quaternion.Slerp(t.rotation, look, k);
        }

        private void Refresh()
        {
            VisionEffectController v = VisionEffectController.Instance;
            bool has = v != null && v.Condition != VisionCondition.None;

            title.text = menu.ConditionLabel();
            level.text = has ? menu.SeverityLabel(v.CurrentSeverity) : "—";

            minus.Interactable = allowSeverityChange && has && v.CurrentSeverity != Severity.Mild;
            plus.Interactable = allowSeverityChange && has && v.CurrentSeverity != Severity.Severe;
            minus.gameObject.SetActive(allowSeverityChange);
            plus.gameObject.SetActive(allowSeverityChange);
            level.gameObject.SetActive(allowSeverityChange);
        }

        private void OnDisable()
        {
            if (XRPointers.Instance != null)
                XRPointers.Instance.HandMenuActive = false;
        }
    }
}
