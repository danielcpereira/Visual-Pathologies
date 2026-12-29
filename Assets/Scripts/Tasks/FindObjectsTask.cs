using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VisualPathologies.Menu;
using VisualPathologies.Metrics;
using VisualPathologies.Table;
using VisualPathologies.Vision;

namespace VisualPathologies.Tasks
{
    // Task 2: find everyday objects on a crowded table (aimed at the wide-field loss of glaucoma).
    // The participant has to find four objects one after the other (drawn from keys, glasses, coin, pen, wallet, phone, cup),
    // pointing at each one with the controller and pulling the trigger (mouse click in the editor).
    //
    // Hits = right objects found, errors = wrong objects picked. Time to find each object is in
    // events.csv ("hit", detail "kind|seconds"); where the participant looked is in samples.csv.
    // Every run draws a new random layout and a new set of four objects to find, so nothing can be
    // learned from one run to the next. The seed is saved in events.csv ("layout") to rebuild a layout.
    public class FindObjectsTask : TaskBase
    {
        [Header("Rules")]
        [SerializeField] private float timeLimit = 120f;
        [SerializeField] private int targetCount = 5;
        [SerializeField] private bool showTargetName = true;

        [Header("Table used when none is calibrated (editor)")]
        [SerializeField] private Vector3 fallbackCenter = new Vector3(0f, 0.725f, 0.8f);
        [SerializeField] private Vector2 fallbackSize = new Vector2(1.2f, 0.8f);

        [Header("Texts")]
        [SerializeField] private string findText = "Encontra";
        [SerializeField] private string progressText = "{0} de {1}";

        private static readonly PropKind[] TargetPool = { PropKind.Keys, PropKind.Glasses, PropKind.Coin, PropKind.Pen, PropKind.Wallet, PropKind.Phone, PropKind.Cup };

        private static readonly PropKind[] DistractorKinds =
        {
            PropKind.Pencil, PropKind.SilverCoin, PropKind.Bottle, PropKind.Dice, PropKind.Ball, PropKind.Battery,
            PropKind.Eraser, PropKind.Note, PropKind.Book, PropKind.Remote, PropKind.Comb, PropKind.PillBottle
        };

        private struct Placed
        {
            public Vector2 position;
            public float radius;
        }

        private readonly List<Placed> placed = new List<Placed>();
        private readonly List<TaskItem> items = new List<TaskItem>();
        private readonly List<PropKind> order = new List<PropKind>();

        private Transform itemsRoot;
        private GameObject fallbackFrame;
        private float tableWidth, tableDepth;

        private Transform hudRoot;
        private Transform reference;
        private Text hudName, hudProgress;

        private Camera cam;
        private Transform rightHand, leftHand;
        private InputAction rightTrigger, leftTrigger;
        private MainMenu menu;

        private int targetIndex;
        private TaskItem currentTarget;
        private float elapsed;
        private float targetShownAt;
        private float ignoreClicksUntil;

        protected override void OnBegin()
        {
            // leftovers of an earlier run that was not cleaned up
            foreach (Transform tr in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (tr != null && (tr.name == "FindObjectsItems" || tr.name == "FindObjectsHud" || tr.name == "FallbackTableFrame"))
                    Destroy(tr.gameObject);
            }

            cam = Camera.main;
            menu = FindFirstObjectByType<MainMenu>();
            rightHand = GameObject.Find("Right Controller")?.transform;
            leftHand = GameObject.Find("Left Controller")?.transform;
            rightTrigger = MakeTrigger("RightHand");
            leftTrigger = MakeTrigger("LeftHand");

            elapsed = 0f;
            targetIndex = 0;
            ignoreClicksUntil = Time.unscaledTime + 0.5f;

            Transform frame = GetTableFrame();
            int seed = System.Environment.TickCount;
            System.Random rng = new System.Random(seed);
            Spawn(frame, rng);
            BuildHud(frame);

            MetricsRecorder.Instance?.RecordEvent("layout", seed.ToString(CultureInfo.InvariantCulture) + "|" + string.Join(";", order));
            ShowTarget();
        }

        protected override void OnEnd()
        {
            if (itemsRoot != null) Destroy(itemsRoot.gameObject);
            if (hudRoot != null) Destroy(hudRoot.gameObject);
            if (fallbackFrame != null) Destroy(fallbackFrame);
            items.Clear();
            placed.Clear();
            currentTarget = null;

            rightTrigger?.Dispose();
            leftTrigger?.Dispose();
            rightTrigger = leftTrigger = null;
        }

        private void Update()
        {
            if (!IsRunning)
                return;

            bool menuOpen = menu != null && menu.IsOpen;
            if (menuOpen)
                ignoreClicksUntil = Time.unscaledTime + 0.3f;

            // the menu hides the rays when it closes, so show them during the task;
            // while the menu is open it manages the rays itself
            if (!menuOpen && XRPointers.Instance != null)
                XRPointers.Instance.RaysVisible = true;

            FaceHud();

            if (menuOpen)
                return;

            elapsed += Time.deltaTime;
            if (elapsed >= timeLimit)
            {
                MetricsRecorder.Instance?.RecordEvent("timeout", targetIndex + " of " + order.Count);
                Fail();
                return;
            }

            if (Time.unscaledTime < ignoreClicksUntil)
                return;

            if (TryGetClickRay(out Ray ray) && Physics.Raycast(ray, out RaycastHit hit, 5f))
            {
                TaskItem item = hit.collider.GetComponentInParent<TaskItem>();
                if (item != null && !item.Found)
                    OnItemSelected(item);
            }
        }

        // ---------- selecting ----------

        private void OnItemSelected(TaskItem item)
        {
            if (item == currentTarget)
            {
                float seconds = Time.time - targetShownAt;
                Hit(item.kind + "|" + seconds.ToString("0.00", CultureInfo.InvariantCulture));
                item.Found = true;
                Mark(item, new Color(0.2f, 0.85f, 0.4f), 0f);

                targetIndex++;
                if (targetIndex >= order.Count)
                {
                    Complete();
                    return;
                }
                ShowTarget();
            }
            else
            {
                Error(item.kind + " instead of " + currentTarget.kind);
                Mark(item, new Color(0.9f, 0.2f, 0.2f), 0.6f);
            }
        }

        // coloured disc under the object: green stays, red disappears after a moment
        private void Mark(TaskItem item, Color color, float lifetime)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(itemsRoot, false);

            float diameter = TaskProps.Radius(item.kind) * 2.6f;
            disc.transform.localPosition = new Vector3(item.transform.localPosition.x, 0.0006f, item.transform.localPosition.z);
            disc.transform.localScale = new Vector3(diameter, 0.0005f, diameter);
            disc.GetComponent<Renderer>().sharedMaterial = TaskProps.GetMaterial(color, 0.1f);

            if (lifetime > 0f)
                Destroy(disc, lifetime);
        }

        private void ShowTarget()
        {
            PropKind kind = order[targetIndex];
            currentTarget = null;
            foreach (TaskItem it in items)
            {
                if (it.isTarget && it.kind == kind)
                    currentTarget = it;
            }

            targetShownAt = Time.time;
            MetricsRecorder.Instance?.SetGazeTarget(currentTarget != null ? currentTarget.transform : null);
            MetricsRecorder.Instance?.RecordEvent("target_shown", kind.ToString());

            hudName.text = showTargetName ? TaskProps.DisplayName(kind) : "";
            hudProgress.text = findText + "  " + string.Format(progressText, targetIndex + 1, order.Count);

            if (reference != null)
                Destroy(reference.gameObject);
            GameObject copy = TaskProps.Create(kind);
            copy.transform.SetParent(hudRoot, false);
            Destroy(copy.GetComponent<Collider>()); // only a picture, must not be pickable
            reference = copy.transform;
            FitReference(copy.transform, kind);
        }

        // the example next to the text: top of the object towards the participant, scaled to fill the same
        // box for every object and centred in it (the objects lie flat and have very different sizes)
        private void FitReference(Transform copy, PropKind kind)
        {
            bool upright = kind == PropKind.Cup || kind == PropKind.Bottle || kind == PropKind.PillBottle;

            copy.localRotation = Quaternion.Euler(upright ? -20f : -65f, 0f, 0f);
            copy.localScale = Vector3.one;
            copy.localPosition = Vector3.zero;

            Bounds b = default;
            bool any = false;
            foreach (Renderer r in copy.GetComponentsInChildren<Renderer>())
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                    continue;

                Bounds lb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = hudRoot.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }

            if (!any)
            {
                copy.localPosition = new Vector3(-0.145f, 0f, -0.05f);
                return;
            }

            Vector3 size = b.size;
            float fit = Mathf.Min(ReferenceBoxWidth / Mathf.Max(size.x, 1e-4f), ReferenceBoxHeight / Mathf.Max(size.y, 1e-4f));
            fit = Mathf.Min(fit, 4f);

            copy.localScale = Vector3.one * fit;
            copy.localPosition = new Vector3(-0.145f, 0f, -0.05f) - b.center * fit;
        }

        private const float ReferenceBoxWidth = 0.115f;
        private const float ReferenceBoxHeight = 0.13f;

        // ---------- clicks ----------

        private bool TryGetClickRay(out Ray ray)
        {
            ray = default;

            Mouse mouse = Mouse.current;
            if (mouse != null && cam != null && mouse.leftButton.wasPressedThisFrame)
            {
                ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                return true;
            }

            if (rightHand != null && ((rightTrigger != null && rightTrigger.WasPressedThisFrame()) || (XRPointers.Instance != null && XRPointers.Instance.PinchedThisFrame(true))))
            {
                ray = new Ray(rightHand.position, rightHand.forward);
                return true;
            }

            if (leftHand != null && ((leftTrigger != null && leftTrigger.WasPressedThisFrame()) || (XRPointers.Instance != null && XRPointers.Instance.PinchedThisFrame(false))))
            {
                ray = new Ray(leftHand.position, leftHand.forward);
                return true;
            }

            return false;
        }

        private static InputAction MakeTrigger(string side)
        {
            InputAction a = new InputAction(side + "Pick", InputActionType.Button);
            a.AddBinding($"<XRController>{{{side}}}/{{TriggerButton}}");
            a.AddBinding($"<XRController>{{{side}}}/triggerPressed");
            a.Enable();
            return a;
        }

        // ---------- layout ----------

        private Transform GetTableFrame()
        {
            TableCalibration table = TableCalibration.Instance;
            if (table != null && table.IsCalibrated && table.TableFrame != null)
            {
                tableWidth = table.Width;
                tableDepth = table.Depth;
                return table.TableFrame;
            }

            // not calibrated: a table where the test table is
            fallbackFrame = new GameObject("FallbackTableFrame");
            fallbackFrame.transform.position = fallbackCenter;
            tableWidth = fallbackSize.x;
            tableDepth = fallbackSize.y;
            return fallbackFrame.transform;
        }

        private void Spawn(Transform frame, System.Random rng)
        {
            placed.Clear();
            items.Clear();

            itemsRoot = new GameObject("FindObjectsItems").transform;
            itemsRoot.SetParent(frame, false);

            float hw = tableWidth * 0.5f;
            float hd = tableDepth * 0.5f;

            // the objects to find, in random order, and what must stay off the table because it looks like them
            PropKind[] pool = (PropKind[])TargetPool.Clone();
            Shuffle(pool, rng);
            int count = Mathf.Clamp(targetCount, 1, 5);
            order.Clear();
            List<PropKind> excluded = new List<PropKind>();
            for (int i = 0; i < count; i++)
            {
                order.Add(pool[i]);
                PropKind? twin = TaskProps.LookAlike(pool[i]);
                if (twin.HasValue)
                    excluded.Add(twin.Value);
            }

            // the first four targets each in their own quarter of the table, so the search covers the whole field
            // (a fifth one goes to a random quarter; placement keeps objects from overlapping)
            int[] quarters = { 0, 1, 2, 3 };
            Shuffle(quarters, rng);

            for (int i = 0; i < count; i++)
            {
                float sx = (quarters[i % 4] & 1) == 0 ? -1f : 1f;
                float sz = (quarters[i % 4] & 2) == 0 ? -1f : 1f;
                PropKind kind = order[i];
                float r = TaskProps.Radius(kind);

                float xMax = Mathf.Max(hw - r - 0.03f, 0.05f);
                float zMax = Mathf.Max(hd - r - 0.03f, 0.05f);
                float xMin = Mathf.Min(0.2f * hw, xMax);
                float zMin = Mathf.Min(0.2f * hd, zMax);

                PlaceItem(kind, true, rng, () => new Vector2(
                    sx * Mathf.Lerp(xMin, xMax, (float)rng.NextDouble()),
                    sz * Mathf.Lerp(zMin, zMax, (float)rng.NextDouble())));
            }

            List<PropKind> allOthers = new List<PropKind>(DistractorKinds);
            allOthers.AddRange(TargetPool);
            PropKind[] others = allOthers.ToArray();
            Shuffle(others, rng);

            foreach (PropKind kind in others)
            {
                if (excluded.Contains(kind) || order.Contains(kind))
                    continue;

                float r = TaskProps.Radius(kind);
                float xMax = Mathf.Max(hw - r - 0.03f, 0.05f);
                float zMax = Mathf.Max(hd - r - 0.03f, 0.05f);
                PlaceItem(kind, false, rng, () => new Vector2(
                    Mathf.Lerp(-xMax, xMax, (float)rng.NextDouble()),
                    Mathf.Lerp(-zMax, zMax, (float)rng.NextDouble())));
            }
        }

        private void PlaceItem(PropKind kind, bool isTarget, System.Random rng, System.Func<Vector2> sample)
        {
            float r = TaskProps.Radius(kind);

            for (int attempt = 0; attempt < 300; attempt++)
            {
                // on a small table the spacing is relaxed after many failures
                float spacing = attempt < 150 ? 1f : 0.6f;
                Vector2 pos = sample();
                if (!IsFree(pos, r * spacing))
                    continue;

                GameObject go = TaskProps.Create(kind);
                go.transform.SetParent(itemsRoot, false);
                go.transform.localPosition = new Vector3(pos.x, 0f, pos.y);
                go.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);

                TaskItem item = go.AddComponent<TaskItem>();
                item.kind = kind;
                item.isTarget = isTarget;
                items.Add(item);
                placed.Add(new Placed { position = pos, radius = r * spacing });
                return;
            }

            Debug.LogWarning("FindObjectsTask: no room for " + kind + " on the table");
        }

        private bool IsFree(Vector2 pos, float radius)
        {
            foreach (Placed p in placed)
            {
                if (Vector2.Distance(pos, p.position) < radius + p.radius + 0.01f)
                    return false;
            }
            return true;
        }

        private static void Shuffle<T>(T[] array, System.Random rng)
        {
            for (int i = array.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = array[i];
                array[i] = array[j];
                array[j] = tmp;
            }
        }

        // ---------- panel with the object to find ----------

        private void BuildHud(Transform frame)
        {
            hudRoot = new GameObject("FindObjectsHud").transform;
            hudRoot.position = frame.TransformPoint(new Vector3(0f, 0.22f, tableDepth * 0.5f + 0.05f));

            GameObject canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(hudRoot, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 90;
            canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 6f;

            RectTransform root = (RectTransform)canvasGo.transform;
            root.sizeDelta = new Vector2(440f, 170f);
            root.localScale = Vector3.one * 0.001f;

            RectTransform bg = UiFactory.MakeRect("Background", root, 0f, 0f, 440f, 170f);
            UiFactory.MakeImage(bg, UiFactory.Rounded, new Color(0.11f, 0.11f, 0.12f, 0.92f));

            hudProgress = UiFactory.MakeText(root, "Progress", 150f, 18f, 270f, 34f, "", 22, new Color(0.37f, 0.93f, 0.84f, 1f), true);
            hudName = UiFactory.MakeText(root, "Name", 150f, 62f, 270f, 90f, "", 52, Color.white, true, TextAnchor.MiddleLeft);

            // the menu material draws over everything; here the object in front of the panel must stay visible
            foreach (Graphic g in canvasGo.GetComponentsInChildren<Graphic>())
                g.material = null;
        }

        // the panel turns towards the participant
        private void FaceHud()
        {
            if (hudRoot == null || cam == null)
                return;

            Vector3 away = hudRoot.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-4f)
                hudRoot.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
    }
}
