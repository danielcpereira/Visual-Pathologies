using UnityEngine;
using UnityEngine.InputSystem;

namespace VisualPathologies.Menu
{
    // Controller rays for the menu (trigger = click) and mouse clicks in the editor.
    // Also creates "Left Controller" / "Right Controller" objects that follow the
    // controllers, which the metrics use for hand movement.
    [DefaultExecutionOrder(-200)]
    public class XRPointers : MonoBehaviour
    {
        public static XRPointers Instance { get; private set; }

        [SerializeField] private float maxDistance = 3f;
        [SerializeField] private Color rayColor = new Color(0.37f, 0.93f, 0.84f, 1f);
        [Tooltip("Show controller rays in the editor too (with the simulator). The mouse always works.")]
        [SerializeField] private bool raysInEditor = false;

        public bool RaysVisible { get; set; } = true;

        private class Hand
        {
            public Transform transform;
            public InputAction position, rotation, trigger;
            public LineRenderer line;
            public Transform dot;
        }

        private Hand left, right;
        private Camera cam;
        private Material rayMaterial;

        private void Awake()
        {
            Instance = this;
            cam = Camera.main;

            Shader shader = Shader.Find("Sprites/Default");
            rayMaterial = shader != null ? new Material(shader) : new Material(Canvas.GetDefaultCanvasMaterial());

            Transform origin = cam != null ? cam.transform.parent : null; // Camera Offset
            left = CreateHand("Left Controller", "LeftHand", origin);
            right = CreateHand("Right Controller", "RightHand", origin);
        }

        private Hand CreateHand(string name, string side, Transform parent)
        {
            Hand h = new Hand();

            GameObject existing = GameObject.Find(name);
            h.transform = existing != null ? existing.transform : new GameObject(name).transform;
            if (existing == null && parent != null)
                h.transform.SetParent(parent, false);

            h.position = new InputAction($"{side}Position", InputActionType.Value, $"<XRController>{{{side}}}/devicePosition");
            h.rotation = new InputAction($"{side}Rotation", InputActionType.Value, $"<XRController>{{{side}}}/deviceRotation");
            h.trigger = new InputAction($"{side}Trigger", InputActionType.Button);
            h.trigger.AddBinding($"<XRController>{{{side}}}/{{TriggerButton}}");
            h.trigger.AddBinding($"<XRController>{{{side}}}/triggerPressed");
            h.position.Enable();
            h.rotation.Enable();
            h.trigger.Enable();

            h.line = new GameObject("Ray").AddComponent<LineRenderer>();
            h.line.transform.SetParent(h.transform, false);
            h.line.useWorldSpace = true;
            h.line.positionCount = 2;
            h.line.widthMultiplier = 0.003f;
            h.line.sharedMaterial = rayMaterial;
            h.line.startColor = rayColor;
            h.line.endColor = new Color(rayColor.r, rayColor.g, rayColor.b, 0.15f);
            h.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.name = "RayDot";
            dot.transform.SetParent(h.transform, false);
            dot.transform.localScale = Vector3.one * 0.012f;
            Renderer dr = dot.GetComponent<Renderer>();
            dr.sharedMaterial = rayMaterial;
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            h.dot = dot.transform;

            return h;
        }

        private void Update()
        {
            bool usedByHand = UpdateHand(left) | UpdateHand(right);
            if (!usedByHand)
                UpdateMouse();
        }

        // returns true if this hand is pointing at a menu button
        private bool UpdateHand(Hand h)
        {
            bool tracked = h.position.controls.Count > 0;
            if (tracked)
            {
                h.transform.localPosition = h.position.ReadValue<Vector3>();
                h.transform.localRotation = h.rotation.ReadValue<Quaternion>();
            }

            bool show = tracked && RaysVisible && (raysInEditor || !Application.isEditor);
            h.line.enabled = show;
            h.dot.gameObject.SetActive(false);
            if (!show)
                return false;

            Ray ray = new Ray(h.transform.position, h.transform.forward);
            Vector3 end = ray.origin + ray.direction * 0.5f;
            MenuButton button = null;

            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            {
                button = hit.collider.GetComponentInParent<MenuButton>();
                if (button != null)
                {
                    end = hit.point;
                    h.dot.position = hit.point;
                    h.dot.gameObject.SetActive(true);
                    button.SetHovered();
                    if (h.trigger.WasPressedThisFrame())
                        button.Click();
                }
            }

            h.line.SetPosition(0, ray.origin);
            h.line.SetPosition(1, end);
            return button != null;
        }

        private void UpdateMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || cam == null || !RaysVisible)
                return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (!Physics.Raycast(ray, out RaycastHit hit, 10f))
                return;

            MenuButton button = hit.collider.GetComponentInParent<MenuButton>();
            if (button == null)
                return;

            button.SetHovered();
            if (mouse.leftButton.wasPressedThisFrame)
                button.Click();
        }

        private void OnDestroy()
        {
            foreach (Hand h in new[] { left, right })
            {
                if (h == null) continue;
                h.position.Dispose();
                h.rotation.Dispose();
                h.trigger.Dispose();
            }
            if (Instance == this)
                Instance = null;
        }
    }
}
