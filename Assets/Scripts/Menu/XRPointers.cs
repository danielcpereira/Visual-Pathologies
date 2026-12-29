using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.XR.PXR;
#endif

namespace VisualPathologies.Menu
{
    // Controller rays for the menu (trigger = click) and mouse clicks in the editor.
    // With PICO hand tracking (when the controllers are put down) the same "Left/Right Controller"
    // objects follow the hand ray, the index-finger pinch is the click and a pinch of the left
    // middle finger opens/closes the menu.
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

        // true while the hand menu is on the left hand: the right ray works even with the main menu closed
        // and the left one is switched off (it carries the menu)
        public bool HandMenuActive { get; set; }
        public Transform LeftTransform => left != null ? left.transform : null;
        public bool LeftTracked => left != null && left.tracked;

        // true while the headset is using the hands (no controllers)
        public bool UsingHands { get; private set; }

        // left-hand middle-finger pinch, the menu gesture (cleared every frame)
        public bool MenuGesturePressed { get; private set; }

        // index-finger pinch started this frame (only with hand tracking; controller triggers are read by the callers)
        public bool PinchedThisFrame(bool rightHand) => rightHand ? right.pinched : left.pinched;

        private const float PinchCooldown = 0.25f;

        private class Hand
        {
            public Transform transform;
            public InputAction position, rotation, trigger;
            public bool pinched, pinchHeld, middleHeld, tracked;
            public float lastPinch;
            public LineRenderer line;
            public Transform dot;
        }

        private Hand left, right;
        private Camera cam;
        private Transform origin;
        private Material rayMaterial;

        private void Awake()
        {
            Instance = this;
            cam = Camera.main;

            Shader shader = Shader.Find("Sprites/Default");
            rayMaterial = shader != null ? new Material(shader) : new Material(Canvas.GetDefaultCanvasMaterial());

            origin = cam != null ? cam.transform.parent : null; // Camera Offset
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
            UsingHands = ReadHandTracking();
            bool usedByHand = UpdateHand(left, false) | UpdateHand(right, true);
            if (!usedByHand)
                UpdateMouse();
        }

        // returns true if this hand is pointing at a menu button
        private bool UpdateHand(Hand h, bool isRight)
        {
            bool tracked;
            bool clicked = false;
            h.pinched = false;

            if (UsingHands)
            {
                tracked = ReadHandAim(h, isRight, out clicked);
            }
            else
            {
                tracked = h.position.controls.Count > 0;
                if (tracked)
                {
                    h.transform.localPosition = h.position.ReadValue<Vector3>();
                    h.transform.localRotation = h.rotation.ReadValue<Quaternion>();
                }
                clicked = h.trigger.WasPressedThisFrame();
                h.pinchHeld = h.middleHeld = false;
#if UNITY_EDITOR
                // test only: key P acts like an index-finger pinch of the right hand
                if (isRight && Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
                {
                    clicked = true;
                    h.pinched = true;
                }
#endif
            }

            h.tracked = tracked;

            if (!isRight && HandMenuActive)
            {
                h.line.enabled = false;
                h.dot.gameObject.SetActive(false);
                return false;
            }

            bool show = tracked && (RaysVisible || HandMenuActive) && (raysInEditor || !Application.isEditor);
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
                    // the dot grows while a pinch is detected, to see it on the headset
                    h.dot.localScale = Vector3.one * (h.pinchHeld ? 0.026f : 0.012f);
                    h.dot.gameObject.SetActive(true);
                    button.SetHovered();
                    if (clicked)
                        button.Click();
                }
            }

            h.line.SetPosition(0, ray.origin);
            h.line.SetPosition(1, end);
            return button != null;
        }

        // Palm of the left hand in world space: position and the direction the palm faces.
        // With hand tracking it comes from the joints (wrist, index and little finger base), with
        // controllers it is the left controller (its right side faces the palm when held).
        public bool TryGetLeftPalm(out Vector3 position, out Vector3 normal)
        {
            position = Vector3.zero;
            normal = Vector3.up;

            if (UsingHands)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    HandJointLocations j = new HandJointLocations();
                    j.jointLocations = new HandJointLocation[(int)HandJoint.JointMax];
                    if (!PXR_HandTracking.GetJointLocations(HandType.HandLeft, ref j)
                        || j.jointLocations == null || j.jointLocations.Length < (int)HandJoint.JointMax)
                        return false;

                    HandJointLocation palm = j.jointLocations[(int)HandJoint.JointPalm];
                    HandJointLocation wrist = j.jointLocations[(int)HandJoint.JointWrist];
                    HandJointLocation index = j.jointLocations[(int)HandJoint.JointIndexMetacarpal];
                    HandJointLocation little = j.jointLocations[(int)HandJoint.JointLittleMetacarpal];

                    HandLocationStatus ok = HandLocationStatus.PositionValid;
                    if ((palm.locationStatus & ok) == 0 || (wrist.locationStatus & ok) == 0
                        || (index.locationStatus & ok) == 0 || (little.locationStatus & ok) == 0)
                        return false;

                    Vector3 w = wrist.pose.Position.ToVector3();
                    Vector3 n = Vector3.Cross(index.pose.Position.ToVector3() - w, little.pose.Position.ToVector3() - w);
                    if (n.sqrMagnitude < 1e-8f)
                        return false;

                    Vector3 p = palm.pose.Position.ToVector3();
                    position = origin != null ? origin.TransformPoint(p) : p;
                    n = n.normalized;
                    normal = origin != null ? origin.TransformDirection(n) : n;
                    return true;
                }
                catch (System.Exception)
                {
                    return false;
                }
#else
                return false;
#endif
            }

            if (left != null && left.tracked)
            {
                position = left.transform.position;
                normal = left.transform.right;
                return true;
            }
            return false;
        }

        // true if PICO reports that the hands (not the controllers) are the active input
        private bool ReadHandTracking()
        {
            MenuGesturePressed = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                return PXR_HandTracking.GetSettingState()
                    && PXR_HandTracking.GetActiveInputDevice() == ActiveInputDevice.HandTrackingActive;
            }
            catch (System.Exception)
            {
                return false;
            }
#else
#if UNITY_EDITOR
            // test only: key O acts like the left middle-finger pinch (menu gesture)
            MenuGesturePressed = Keyboard.current != null && Keyboard.current.oKey.wasPressedThisFrame;
#endif
            return false;
#endif
        }

        // moves the hand object to the aim ray; returns whether the ray is valid.
        // clicked = index-finger pinch started (with a short cooldown against double clicks)
        private bool ReadHandAim(Hand h, bool isRight, out bool clicked)
        {
            clicked = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            HandAimState aim = new HandAimState();
            if (!PXR_HandTracking.GetAimState(isRight ? HandType.HandRight : HandType.HandLeft, ref aim)
                || (aim.aimStatus & HandAimStatus.AimRayValid) == 0)
            {
                h.pinchHeld = h.middleHeld = false;
                return false;
            }

            h.transform.localPosition = aim.aimRayPose.Position.ToVector3();
            h.transform.localRotation = aim.aimRayPose.Orientation.ToQuat();

            // the PICO sample (PXR_Hand) takes the ray touch as the pinch/click; the index flag and the
            // touch strength are kept as backups, with a lower threshold to let go (no flicker)
            bool pinch = (aim.aimStatus & HandAimStatus.AimRayTouched) != 0
                || (aim.aimStatus & HandAimStatus.AimIndexPinching) != 0
                || aim.touchStrengthRay > (h.pinchHeld ? 0.5f : 0.8f);
            if (pinch && !h.pinchHeld && Time.unscaledTime - h.lastPinch > PinchCooldown)
            {
                clicked = true;
                h.pinched = true;
                h.lastPinch = Time.unscaledTime;
            }
            h.pinchHeld = pinch;

            // menu gesture: left middle finger
            bool middle = (aim.aimStatus & HandAimStatus.AimMiddlePinching) != 0;
            if (!isRight && middle && !h.middleHeld && !pinch)
                MenuGesturePressed = true;
            h.middleHeld = middle;
            return true;
#else
            return false;
#endif
        }

        private void UpdateMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || cam == null || (!RaysVisible && !HandMenuActive))
                return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (!Physics.Raycast(ray, out RaycastHit hit, 10f))
                return;

            MenuButton button = hit.collider.GetComponentInParent<MenuButton>();
            if (button == null)
                return;

            button.SetHovered();
            bool click = mouse.leftButton.wasPressedThisFrame;
#if UNITY_EDITOR
            // test only: key P clicks the button under the mouse, like a pinch
            if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
                click = true;
#endif
            if (click)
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
