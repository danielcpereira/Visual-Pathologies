using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VisualPathologies.Core;

namespace VisualPathologies.Vision
{
    public enum VisionCondition { None, MacularDegeneration, Glaucoma }
    public enum Severity { Mild, Moderate, Severe }

    [Serializable]
    public struct MaskProfile
    {
        public float innerAngle;  // degrees from the gaze, full effect
        public float outerAngle;  // degrees, end of the soft edge
        [Range(0f, 1f)] public float maxOpacity;

        public MaskProfile(float inner, float outer, float opacity)
        {
            innerAngle = inner;
            outerAngle = outer;
            maxOpacity = opacity;
        }
    }

    // Puts a quad in front of the camera with the GazeMaskOverlay shader and keeps it
    // updated with the gaze, the condition and the severity.
    // Also handles the "normal view" button (hold to see without the effect).
    public class VisionEffectController : MonoBehaviour
    {
        public static VisionEffectController Instance { get; private set; }

        [SerializeField] private Shader maskShader;
        [SerializeField] private Transform head; // Main Camera, found automatically if empty
        [SerializeField] private float quadDistance = 0.3f;

        [Header("State")]
        [SerializeField] private VisionCondition condition = VisionCondition.MacularDegeneration;
        [SerializeField] private Severity severity = Severity.Moderate;

        [Header("Macular degeneration")]
        [SerializeField] private MaskProfile macularMild = new MaskProfile(2f, 8f, 0.75f);
        [SerializeField] private MaskProfile macularModerate = new MaskProfile(5f, 12f, 0.9f);
        [SerializeField] private MaskProfile macularSevere = new MaskProfile(9f, 18f, 1f);

        [Header("Glaucoma")]
        [SerializeField] private MaskProfile glaucomaMild = new MaskProfile(35f, 50f, 0.85f);
        [SerializeField] private MaskProfile glaucomaModerate = new MaskProfile(20f, 32f, 0.95f);
        [SerializeField] private MaskProfile glaucomaSevere = new MaskProfile(10f, 18f, 1f);

        [Header("Normal view (hold)")]
        [SerializeField] private InputAction normalViewAction = new InputAction("NormalView", InputActionType.Button);

        public int NormalViewCount { get; private set; }
        public bool IsNormalViewActive { get; private set; }

        // hides the effect without counting it as normal view (e.g. while the menu is open)
        public bool Suppressed { get; set; }
        public VisionCondition Condition => condition;
        public Severity CurrentSeverity => severity;

        // for the metrics later
        public event Action NormalViewStarted;
        public event Action<float> NormalViewEnded; // duration in seconds

        private static readonly int GazeDirId = Shader.PropertyToID("_GazeDir");
        private static readonly int InnerAngleId = Shader.PropertyToID("_InnerAngle");
        private static readonly int OuterAngleId = Shader.PropertyToID("_OuterAngle");
        private static readonly int MaxOpacityId = Shader.PropertyToID("_MaxOpacity");
        private static readonly int ModeId = Shader.PropertyToID("_Mode");

        private GameObject quad;
        private Material mat;
        private float normalViewStart;

        private void Awake()
        {
            Instance = this;
            if (head == null && Camera.main != null)
                head = Camera.main.transform;

            // default bindings: N in the editor, B on the right controller
            if (normalViewAction.bindings.Count == 0)
            {
                normalViewAction.AddBinding("<Keyboard>/n");
                normalViewAction.AddBinding("<XRController>{RightHand}/secondaryButton");
            }

            CreateQuad();
        }

        private void OnEnable()
        {
            normalViewAction.started += OnNormalViewStarted;
            normalViewAction.canceled += OnNormalViewEnded;
            normalViewAction.Enable();
        }

        private void OnDisable()
        {
            normalViewAction.started -= OnNormalViewStarted;
            normalViewAction.canceled -= OnNormalViewEnded;
            normalViewAction.Disable();
        }

        private void LateUpdate()
        {
            if (quad == null)
                return;

            bool show = condition != VisionCondition.None && !IsNormalViewActive && !Suppressed;
            quad.SetActive(show);
            if (!show)
                return;

            Vector3 gazeDir = head.forward;
            if (GazeProvider.Instance != null && GazeProvider.Instance.Source != GazeSource.None)
                gazeDir = GazeProvider.Instance.Direction;

            MaskProfile p = GetProfile();
            mat.SetVector(GazeDirId, gazeDir);
            mat.SetFloat(InnerAngleId, p.innerAngle);
            mat.SetFloat(OuterAngleId, Mathf.Max(p.outerAngle, p.innerAngle + 0.01f));
            mat.SetFloat(MaxOpacityId, p.maxOpacity);
            mat.SetFloat(ModeId, condition == VisionCondition.Glaucoma ? 1f : 0f);
        }

        public void SetCondition(VisionCondition c) => condition = c;
        public void SetSeverity(Severity s) => severity = s;
        public void ResetNormalViewCount() => NormalViewCount = 0;

        private MaskProfile GetProfile()
        {
            if (condition == VisionCondition.Glaucoma)
            {
                if (severity == Severity.Mild) return glaucomaMild;
                if (severity == Severity.Moderate) return glaucomaModerate;
                return glaucomaSevere;
            }

            if (severity == Severity.Mild) return macularMild;
            if (severity == Severity.Moderate) return macularModerate;
            return macularSevere;
        }

        private void CreateQuad()
        {
            if (maskShader == null || head == null)
            {
                Debug.LogError("VisionEffectController: mask shader or head missing");
                return;
            }

            mat = new Material(maskShader);

            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "GazeMaskQuad";
            Destroy(quad.GetComponent<Collider>()); // must not block raycasts

            quad.transform.SetParent(head, false);
            quad.transform.localPosition = new Vector3(0f, 0f, quadDistance);
            quad.transform.localRotation = Quaternion.identity;

            // big enough to cover the whole field of view
            float size = quadDistance * 8f;
            quad.transform.localScale = new Vector3(size, size, 1f);

            MeshRenderer r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void OnNormalViewStarted(InputAction.CallbackContext ctx)
        {
            IsNormalViewActive = true;
            NormalViewCount++;
            normalViewStart = Time.time;
            NormalViewStarted?.Invoke();
        }

        private void OnNormalViewEnded(InputAction.CallbackContext ctx)
        {
            if (!IsNormalViewActive)
                return;

            IsNormalViewActive = false;
            NormalViewEnded?.Invoke(Time.time - normalViewStart);
        }

        private void OnDestroy()
        {
            if (mat != null)
                Destroy(mat);
            if (Instance == this)
                Instance = null;
        }
    }
}
