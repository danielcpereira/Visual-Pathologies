using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VisualPathologies.Menu;
using VisualPathologies.Metrics;
using VisualPathologies.Table;

namespace VisualPathologies.Tasks
{
    // Task 1: prepare medication (aimed at the central-vision loss of macular degeneration: reading small print).
    // Five prescriptions, one after the other. Each one gives a drug and a dose in mg (e.g. "Omeprazol 40 mg") and a weekday.
    // Every drug has two open boxes, one with pills of half the strength of the other (20 mg and 40 mg); the pills run out as they are taken.
    // The participant picks up pills (they follow the pointer) and puts them in the compartment of the weekday of a weekly organiser
    // until they add up to the dose (the dose is 2, 3 or 4 times the small strength, so there is always a choice: 40 mg = 1 pill of 40 or 2 of 20). Nothing is checked when a pill is picked up; the right drug,
    // the right day and not going over the dose are checked when it is put down (a wrong one goes back to its box).
    // Pointing is done with the controller and trigger (mouse click in the editor).
    //
    // Hits = right pills put down, errors = wrong ones. Every run draws new prescriptions, boxes, colours and positions;
    // the seed is saved in events.csv ("layout"). Events: "pill_picked", "pill_returned", "hit" with detail "pill:<box>><DAY>|<seconds>".
    public class MedicationTask : TaskBase
    {
        [Header("Rules")]

        [Header("Table used when none is calibrated (editor)")]
        [SerializeField] private Vector3 fallbackCenter = new Vector3(0f, 0.725f, 0.8f);
        [SerializeField] private Vector2 fallbackSize = new Vector2(1.2f, 0.8f);

        // texts live in code (not in the scene), so changing them here always takes effect
        private const string progressText = "Receita {0} de {1}";
        private const string placePillText = "Põe os comprimidos no dia: {0}  ({1} de {2} mg)";

        private static readonly string[] Drugs = { "Paracetamol", "Ibuprofeno", "Omeprazol", "Metformina", "Atorvastatina" };
        private static readonly int[][] Doses = { new[] { 500, 1000 }, new[] { 200, 400 }, new[] { 20, 40 }, new[] { 250, 500 }, new[] { 10, 20 } };
        private static readonly string[] DayShort = { "SEG", "TER", "QUA", "QUI", "SEX", "SÁB", "DOM" };
        private static readonly string[] DayFull = { "segunda-feira", "terça-feira", "quarta-feira", "quinta-feira", "sexta-feira", "sábado", "domingo" };

        private static readonly Color[] BoxColors =
        {
            new Color(0.85f, 0.25f, 0.25f), new Color(0.2f, 0.5f, 0.85f), new Color(0.2f, 0.65f, 0.4f),
            new Color(0.9f, 0.6f, 0.15f), new Color(0.55f, 0.35f, 0.75f), new Color(0.15f, 0.7f, 0.75f),
            new Color(0.85f, 0.4f, 0.65f), new Color(0.6f, 0.75f, 0.2f), new Color(0.95f, 0.85f, 0.2f), new Color(0.25f, 0.35f, 0.6f)
        };

        private struct Rx
        {
            public int drug, totalMg, day;
        }

        private struct Placed
        {
            public Vector2 position;
            public float radius;
        }

        private const float TimeLimit = 420f;
        private const int Prescriptions = 5;

        private const float BoxW = 0.11f, BoxH = 0.045f, BoxD = 0.07f;
        private const float OrganiserRadius = 0.2f;

        private readonly List<Rx> rx = new List<Rx>();
        private readonly List<Placed> placed = new List<Placed>();
        private readonly List<MedicationSlot> boxes = new List<MedicationSlot>();
        private readonly List<MedicationSlot> days = new List<MedicationSlot>();
        private readonly List<System.Action> cleanups = new List<System.Action>();

        private Transform itemsRoot;
        private GameObject fallbackFrame;
        private float tableWidth, tableDepth;

        private Transform hudRoot;
        private Text hudProgress, hudDrug, hudStep;

        private Camera cam;
        private Transform rightHand, leftHand;
        private InputAction rightTrigger, leftTrigger;
        private MainMenu menu;

        private int round;
        private Transform held;
        private MedicationSlot heldSlot;
        private Transform heldHand;     // null = mouse
        private Transform heldHome;
        private Vector3 heldHomePosition;
        private Quaternion heldHomeRotation;
        private int pillsPlaced, mgPlaced;
        private float elapsed, stepShownAt, ignoreClicksUntil;

        protected override void OnBegin()
        {
            Cleanup();

            cam = Camera.main;
            menu = FindFirstObjectByType<MainMenu>();
            rightHand = GameObject.Find("Right Controller")?.transform;
            leftHand = GameObject.Find("Left Controller")?.transform;
            rightTrigger = MakeTrigger("RightHand");
            leftTrigger = MakeTrigger("LeftHand");

            elapsed = 0f;
            round = 0;
            pillsPlaced = 0;
            mgPlaced = 0;
            held = null;
            ignoreClicksUntil = Time.unscaledTime + 0.5f;

            Transform frame = GetTableFrame();
            int seed = System.Environment.TickCount;
            System.Random rng = new System.Random(seed);
            Spawn(frame, rng);
            BuildHud(frame);

            List<string> summary = new List<string>();
            foreach (Rx r in rx)
                summary.Add(RxName(r) + "@" + DayShort[r.day]);
            MetricsRecorder.Instance?.RecordEvent("layout", seed.ToString(CultureInfo.InvariantCulture) + "|" + string.Join(";", summary));
            ShowStep();
        }

        protected override void OnEnd() => Cleanup();

        // removes everything this task put in the scene, including leftovers of an earlier run that was not cleaned up
        private void Cleanup()
        {
            if (itemsRoot != null) Destroy(itemsRoot.gameObject);
            if (hudRoot != null) Destroy(hudRoot.gameObject);
            if (fallbackFrame != null) Destroy(fallbackFrame);
            foreach (Transform tr in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (tr != null && (tr.name == "MedicationItems" || tr.name == "MedicationHud" || tr.name == "FallbackTableFrame"))
                    Destroy(tr.gameObject);
            }

            itemsRoot = hudRoot = null;
            fallbackFrame = null;
            held = null;
            heldSlot = null;
            boxes.Clear();
            days.Clear();
            placed.Clear();
            cleanups.Clear();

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
            FollowPointer();

            if (menuOpen)
                return;

            elapsed += Time.deltaTime;
            if (elapsed >= TimeLimit)
            {
                MetricsRecorder.Instance?.RecordEvent("timeout", round + " of " + rx.Count);
                Fail();
                return;
            }

            if (Time.unscaledTime < ignoreClicksUntil)
                return;

            if (TryGetClickRay(out Ray ray, out Transform hand) && Physics.Raycast(ray, out RaycastHit hit, 5f))
            {
                MedicationSlot slot = hit.collider.GetComponentInParent<MedicationSlot>();
                if (slot != null)
                    OnSelected(slot, hand);
            }
        }

        // ---------- selecting ----------

        private void OnSelected(MedicationSlot slot, Transform hand)
        {
            Rx r = rx[round];

            // nothing in hand: pick up a pill from any box (what it is gets checked when it is put down)
            if (held == null)
            {
                if (slot.isPill)
                    PickPill(slot, hand);
                return;
            }

            // pill in hand: a box puts it back, a compartment takes it
            if (slot.isBox || slot.isPill)
            {
                ReturnPill();
                return;
            }

            MedicationSlot source = heldSlot.owner;
            string sourceName = BoxName(source.drug, source.doseIndex);
            int strength = StrengthOf(source);
            Color red = new Color(0.9f, 0.2f, 0.2f);

            if (source.drug != r.drug)
            {
                Error(sourceName + " instead of " + RxName(r));
                MarkBox(source, red, 0.6f);
                MarkLid(slot, red, 0.6f);
                ReturnPill();
                return;
            }

            if (slot.day != r.day)
            {
                Error(DayShort[slot.day] + " instead of " + DayShort[r.day]);
                MarkLid(slot, red, 0.6f);
                ReturnPill();
                return;
            }

            if (mgPlaced + strength > r.totalMg)
            {
                // right drug and day, but this pill would go over the prescribed dose
                Error(strength + " mg pill over the dose: " + (mgPlaced + strength) + " > " + r.totalMg + " mg");
                MarkBox(source, red, 0.6f);
                MarkLid(slot, red, 0.6f);
                ReturnPill();
                return;
            }

            string time = (Time.time - stepShownAt).ToString("0.00", CultureInfo.InvariantCulture);
            Hit("pill:" + sourceName + ">" + DayShort[r.day] + "|" + time);
            DropPill(slot, pillsPlaced);
            MarkLid(slot, new Color(0.2f, 0.85f, 0.4f), 0.35f);
            pillsPlaced++;
            mgPlaced += strength;

            if (mgPlaced < r.totalMg)
            {
                ShowStep();
                return;
            }

            round++;
            if (round >= rx.Count)
            {
                Complete();
                return;
            }
            pillsPlaced = 0;
            mgPlaced = 0;
            ShowStep();
        }

        // the pill follows the pointer (controller ray or mouse) until it is dropped
        private void PickPill(MedicationSlot pill, Transform hand)
        {
            held = pill.transform;
            heldSlot = pill;
            heldHand = hand;
            heldHome = held.parent;
            heldHomePosition = held.localPosition;
            heldHomeRotation = held.localRotation;

            foreach (Collider c in held.GetComponents<Collider>())
                c.enabled = false;
            held.SetParent(itemsRoot, true);

            MetricsRecorder.Instance?.RecordEvent("pill_picked", BoxName(pill.owner.drug, pill.owner.doseIndex));
            ShowStep();
        }

        private void ReturnPill()
        {
            if (held == null) return;

            held.SetParent(heldHome, false);
            held.localPosition = heldHomePosition;
            held.localRotation = heldHomeRotation;
            foreach (Collider c in held.GetComponents<Collider>())
                c.enabled = true;

            MetricsRecorder.Instance?.RecordEvent("pill_returned", BoxName(heldSlot.owner.drug, heldSlot.owner.doseIndex));
            held = null;
            heldSlot = null;
            ShowStep();
        }

        // the pill stays in the compartment, in front of the day label
        private void DropPill(MedicationSlot day, int index)
        {
            if (held == null) return;

            held.SetParent(itemsRoot, false);
            Vector3 lid = itemsRoot.InverseTransformPoint(day.transform.position);
            float dx = (index % 2 - 0.5f) * 0.021f;
            float dz = -0.003f - (index / 2) * 0.018f;
            held.localPosition = new Vector3(lid.x + dx, 0.0305f, lid.z + dz);
            held.localRotation = Quaternion.Euler(0f, index % 2 == 0 ? 8f : -8f, 90f);

            Destroy(heldSlot);
            held = null;
            heldSlot = null;
        }

        private void FollowPointer()
        {
            if (held == null)
                return;

            Ray ray;
            if (heldHand != null)
                ray = new Ray(heldHand.position, heldHand.forward);
            else if (Mouse.current != null && cam != null)
                ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            else
                return;

            Vector3 point = Physics.Raycast(ray, out RaycastHit hit, 2f) ? hit.point : ray.GetPoint(0.4f);
            held.position = point + Vector3.up * 0.012f;
        }

        // the pill of the stronger box is bigger
        private static GameObject MakePill(Color color, bool pickable = false, bool big = false)
        {
            GameObject pill = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(pill.GetComponent<Collider>());
            pill.transform.localScale = big ? new Vector3(0.0088f, 0.0098f, 0.0088f) : new Vector3(0.0066f, 0.0076f, 0.0066f);
            pill.GetComponent<Renderer>().sharedMaterial = TaskProps.GetMaterial(color, 0.75f);

            if (pickable)
            {
                // generous hit area, the pill itself is only 7 mm wide
                SphereCollider sc = pill.AddComponent<SphereCollider>();
                sc.radius = 1.6f;
            }
            return pill;
        }

        // coloured disc under a box: green stays until the next prescription, red disappears after a moment
        private void MarkBox(MedicationSlot slot, Color color, float lifetime)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(itemsRoot, false);
            disc.transform.localPosition = new Vector3(slot.transform.localPosition.x, 0.0006f, slot.transform.localPosition.z);
            disc.transform.localScale = new Vector3(0.17f, 0.0005f, 0.17f);
            disc.GetComponent<Renderer>().sharedMaterial = TaskProps.GetMaterial(color, 0.1f);

            Destroy(disc, lifetime > 0f ? lifetime : 0.6f);
        }

        private void MarkLid(MedicationSlot slot, Color color, float lifetime)
        {
            slot.paint.sharedMaterial = TaskProps.GetMaterial(color, 0.2f);
            if (lifetime > 0f)
                StartCoroutine(RestoreLid(slot, lifetime));
            else
                cleanups.Add(() => { if (slot != null) slot.paint.sharedMaterial = slot.baseMaterial; });
        }

        private IEnumerator RestoreLid(MedicationSlot slot, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (slot != null)
                slot.paint.sharedMaterial = slot.baseMaterial;
        }

        private void ClearMarks()
        {
            foreach (System.Action a in cleanups)
                a();
            cleanups.Clear();
        }

        private void ShowStep()
        {
            Rx r = rx[round];
            stepShownAt = Time.time; // each pick is timed from the previous one

            // the gaze is expected on the day while a pill is in hand, otherwise on a box that fits the dose
            MedicationSlot target = null;
            if (held != null)
            {
                target = days[r.day];
            }
            else
            {
                foreach (MedicationSlot b in boxes)
                    if (IsValidBox(b, r)) target = b;
            }
            MetricsRecorder.Instance?.SetGazeTarget(target != null ? target.transform : null);
            MetricsRecorder.Instance?.RecordEvent("target_shown", held != null ? "day:" + DayShort[r.day] : "box:" + RxName(r));

            hudProgress.text = string.Format(progressText, round + 1, rx.Count);
            hudDrug.text = RxName(r);
            hudStep.text = string.Format(placePillText, DayFull[r.day], mgPlaced, r.totalMg);
        }

        private static string BoxName(int drug, int doseIndex) => Drugs[drug] + " " + Doses[drug][doseIndex] + " mg";

        private static string RxName(Rx r) => Drugs[r.drug] + " " + r.totalMg + " mg";

        private static int StrengthOf(MedicationSlot box) => Doses[box.drug][box.doseIndex];

        // right drug, and a strength that makes up the dose with whole pills (never more than the dose)
        private static bool IsValidBox(MedicationSlot box, Rx r)
        {
            if (!box.isBox || box.drug != r.drug) return false;
            int strength = StrengthOf(box);
            return strength <= r.totalMg && r.totalMg % strength == 0;
        }

        // ---------- clicks ----------

        private bool TryGetClickRay(out Ray ray, out Transform hand)
        {
            ray = default;
            hand = null;

            Mouse mouse = Mouse.current;
            if (mouse != null && cam != null && mouse.leftButton.wasPressedThisFrame)
            {
                ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                return true;
            }

            if (rightHand != null && ((rightTrigger != null && rightTrigger.WasPressedThisFrame()) || (XRPointers.Instance != null && XRPointers.Instance.PinchedThisFrame(true))))
            {
                ray = new Ray(rightHand.position, rightHand.forward);
                hand = rightHand;
                return true;
            }

            if (leftHand != null && ((leftTrigger != null && leftTrigger.WasPressedThisFrame()) || (XRPointers.Instance != null && XRPointers.Instance.PinchedThisFrame(false))))
            {
                ray = new Ray(leftHand.position, leftHand.forward);
                hand = leftHand;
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

            fallbackFrame = new GameObject("FallbackTableFrame");
            fallbackFrame.transform.position = fallbackCenter;
            tableWidth = fallbackSize.x;
            tableDepth = fallbackSize.y;
            return fallbackFrame.transform;
        }

        private void Spawn(Transform frame, System.Random rng)
        {
            placed.Clear();
            boxes.Clear();
            days.Clear();
            rx.Clear();

            itemsRoot = new GameObject("MedicationItems").transform;
            itemsRoot.SetParent(frame, false);

            float hw = tableWidth * 0.5f;
            float hd = tableDepth * 0.5f;

            // prescriptions: different drugs, different days
            int count = Mathf.Clamp(Prescriptions, 1, Drugs.Length);
            int[] drugPool = { 0, 1, 2, 3, 4 };
            Shuffle(drugPool, rng);
            int[] dayPool = { 0, 1, 2, 3, 4, 5, 6 };
            Shuffle(dayPool, rng);
            for (int i = 0; i < count; i++)
                rx.Add(new Rx { drug = drugPool[i], totalMg = Doses[drugPool[i]][0] * (2 + rng.Next(3)), day = dayPool[i] });

            // the organiser is always in front of the participant, centred
            Vector2 organiserPos = new Vector2(0f, Mathf.Min(-hd + 0.11f, -0.05f));
            BuildOrganiser(organiserPos);

            // each prescribed box with its look-alike (same drug, other dose); colours are random so only the print tells them apart
            List<(int drug, int dose)> toPlace = new List<(int, int)>();
            foreach (Rx r in rx)
            {
                toPlace.Add((r.drug, 0));
                toPlace.Add((r.drug, 1));
            }
            int[] colorOrder = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
            Shuffle(colorOrder, rng);

            // the boxes swap places from run to run, but always stay close, in rows around the organiser (metres from it)
            float zOrg = organiserPos.y;
            Vector2[] anchors =
            {
                new Vector2(-0.32f, 0.02f), new Vector2(0.32f, 0.02f),
                new Vector2(-0.36f, 0.17f), new Vector2(-0.12f, 0.17f), new Vector2(0.12f, 0.17f), new Vector2(0.36f, 0.17f),
                // the last row sits in the gaps of the one in front, so every label can be read
                new Vector2(-0.48f, 0.33f), new Vector2(-0.24f, 0.33f), new Vector2(0.24f, 0.33f), new Vector2(0.48f, 0.33f)
            };
            Shuffle(anchors, rng);

            float xLimit = Mathf.Max(hw - 0.07f, 0.1f);
            float zLimit = Mathf.Max(hd - 0.06f, 0.1f);
            for (int i = 0; i < toPlace.Count && i < anchors.Length; i++)
            {
                Color color = BoxColors[colorOrder[toPlace[i].drug]]; // one colour per drug (new every run), pills included
                float jx = ((float)rng.NextDouble() * 2f - 1f) * 0.015f;
                float jz = ((float)rng.NextDouble() * 2f - 1f) * 0.015f;
                Vector2 pos = new Vector2(Mathf.Clamp(anchors[i].x + jx, -xLimit, xLimit), Mathf.Clamp(zOrg + anchors[i].y + jz, -zLimit, zLimit));
                PlaceBoxAt(toPlace[i].drug, toPlace[i].dose, color, pos, rng);
            }
        }

        private static Vector2 AnchorToTable(Vector2 anchor, float hw, float hd, System.Random rng, float jitter)
        {
            float jx = ((float)rng.NextDouble() * 2f - 1f) * jitter;
            float jz = ((float)rng.NextDouble() * 2f - 1f) * jitter;
            return new Vector2(anchor.x * Mathf.Max(hw - 0.09f, 0.05f) + jx, anchor.y * Mathf.Max(hd - 0.1f, 0.05f) + jz);
        }

        private void PlaceBoxAt(int drug, int doseIndex, Color color, Vector2 pos, System.Random rng)
        {
            GameObject go = BuildBox(drug, doseIndex, color);
            go.transform.SetParent(itemsRoot, false);
            go.transform.localPosition = new Vector3(pos.x, 0f, pos.y);
            // the front side (with the print) turns towards the participant, standing about a metre in front of the table
            float yaw = Mathf.Atan2(pos.x, 1f + pos.y) * Mathf.Rad2Deg + ((float)rng.NextDouble() * 2f - 1f) * 8f;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // something on the table that is not part of the task (not pickable)
        private void PlaceDecorationAt(PropKind kind, Vector2 pos, System.Random rng)
        {
            GameObject go = TaskProps.Create(kind);
            go.transform.SetParent(itemsRoot, false);
            go.transform.localPosition = new Vector3(pos.x, 0f, pos.y);
            go.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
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

        // ---------- objects ----------

        // open card box: the pills are always visible inside and the print is on the front side
        private GameObject BuildBox(int drug, int doseIndex, Color color)
        {
            GameObject root = new GameObject("Box " + BoxName(drug, doseIndex));
            Transform t = root.transform;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(t, false);
            body.transform.localPosition = new Vector3(0f, BoxH * 0.5f, 0f);
            body.transform.localScale = new Vector3(BoxW, BoxH, BoxD);
            body.GetComponent<Renderer>().sharedMaterial = TaskProps.GetMaterial(new Color(0.94f, 0.93f, 0.89f), 0.2f);

            // dark inside, edge of the box stays cream
            GameObject tray = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(tray.GetComponent<Collider>());
            tray.transform.SetParent(t, false);
            tray.transform.localPosition = new Vector3(0f, BoxH, 0f);
            tray.transform.localScale = new Vector3(BoxW - 0.014f, 0.002f, BoxD - 0.014f);
            tray.GetComponent<Renderer>().sharedMaterial = TaskProps.GetMaterial(new Color(0.16f, 0.17f, 0.2f), 0.2f);

            // print on the front side (the side facing the participant)
            float w = BoxW * 1000f, h = BoxH * 1000f;
            Transform canvas = MakeFrontCanvas(t, new Vector3(0f, BoxH * 0.5f, -BoxD * 0.5f - 0.0004f), BoxW, BoxH, out RectTransform root2d);

            RectTransform band = UiFactory.MakeRect("Band", root2d, 0f, 0f, w, 9f);
            UiFactory.MakeImage(band, null, color, false);
            Text name = UiFactory.MakeText(root2d, "Name", 5f, 11f, w - 10f, 19f, Drugs[drug], 15, new Color(0.1f, 0.1f, 0.12f), true, TextAnchor.MiddleLeft);
            FitText(name, 7, 15);
            Text dose = UiFactory.MakeText(root2d, "Dose", 5f, 30f, w - 10f, h - 32f, Doses[drug][doseIndex] + " mg", 13, new Color(0.15f, 0.15f, 0.18f), false, TextAnchor.MiddleLeft);
            FitText(dose, 7, 13);
            ClearOverlay(canvas);

            MedicationSlot slot = root.AddComponent<MedicationSlot>();
            slot.isBox = true;
            slot.drug = drug;
            slot.doseIndex = doseIndex;
            slot.day = -1;
            slot.pillColor = color;

            // four pills in the box, they run out as they are taken
            for (int row = 0; row < 2; row++)
            for (int col = 0; col < 2; col++)
            {
                int n = row * 2 + col;
                GameObject pill = MakePill(color, true, doseIndex == 1);
                pill.transform.SetParent(t, false);
                pill.transform.localPosition = new Vector3((col - 0.5f) * 0.036f, BoxH + 0.0045f, (row - 0.5f) * 0.026f);
                pill.transform.localRotation = Quaternion.Euler(0f, 37f * n + 10f, 90f);

                MedicationSlot ps = pill.AddComponent<MedicationSlot>();
                ps.isPill = true;
                ps.owner = slot;
                ps.day = -1;
            }

            boxes.Add(slot);
            return root;
        }

        // world-space canvas on a vertical face that looks towards -z (the participant)
        private static Transform MakeFrontCanvas(Transform parent, Vector3 localPosition, float widthMetres, float heightMetres, out RectTransform root2d)
        {
            GameObject go = new GameObject("Print", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;

            root2d = (RectTransform)go.transform;
            root2d.sizeDelta = new Vector2(widthMetres * 1000f, heightMetres * 1000f);
            root2d.localScale = Vector3.one * 0.001f;
            return go.transform;
        }

        // weekly pill organiser: seven lids in a row, Monday on the participant's left
        private void BuildOrganiser(Vector2 position)
        {
            GameObject root = new GameObject("PillOrganiser");
            root.transform.SetParent(itemsRoot, false);
            root.transform.localPosition = new Vector3(position.x, 0f, position.y);
            Transform t = root.transform;

            const float pitch = 0.052f, lidW = 0.046f, lidD = 0.066f, baseH = 0.02f, lidH = 0.007f;

            GameObject baseObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(baseObj.GetComponent<Collider>());
            baseObj.transform.SetParent(t, false);
            baseObj.transform.localPosition = new Vector3(0f, baseH * 0.5f, 0f);
            baseObj.transform.localScale = new Vector3(pitch * 7f + 0.01f, baseH, lidD + 0.01f);
            baseObj.GetComponent<Renderer>().sharedMaterial = TaskProps.GetMaterial(new Color(0.25f, 0.3f, 0.38f), 0.3f);

            for (int i = 0; i < 7; i++)
            {
                float x = (i - 3) * pitch;
                Material lidMat = TaskProps.GetMaterial(i % 2 == 0 ? new Color(0.93f, 0.93f, 0.95f) : new Color(0.82f, 0.86f, 0.92f), 0.35f);

                GameObject lid = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lid.transform.SetParent(t, false);
                lid.transform.localPosition = new Vector3(x, baseH + lidH * 0.5f, 0f);
                lid.transform.localScale = new Vector3(lidW, lidH, lidD);
                Renderer rend = lid.GetComponent<Renderer>();
                rend.sharedMaterial = lidMat;

                MedicationSlot slot = lid.AddComponent<MedicationSlot>();
                slot.isBox = false;
                slot.day = i;
                slot.paint = rend;
                slot.baseMaterial = lidMat;
                days.Add(slot);

                Transform canvas = MakeFlatCanvas(lid.transform, Vector3.zero, lidW, lidD, out RectTransform root2d);
                // canvas sits on the top face (lid is scaled, so undo the scale)
                canvas.localScale = new Vector3(1f / lidW * 0.001f, 1f / lidD * 0.001f, 1f);
                canvas.localPosition = new Vector3(0f, 0.5f + 0.06f, 0f);
                float w = lidW * 1000f, h = lidD * 1000f;
                UiFactory.MakeText(root2d, "Day", 0f, 4f, w, 22f, DayShort[i], 13, new Color(0.1f, 0.1f, 0.14f), true, TextAnchor.UpperCenter);
                ClearOverlay(canvas);
            }
        }

        // world-space canvas lying on a surface, readable by a participant standing at the front edge of the table
        private static Transform MakeFlatCanvas(Transform parent, Vector3 localPosition, float widthMetres, float depthMetres, out RectTransform root2d)
        {
            GameObject go = new GameObject("Print", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;

            root2d = (RectTransform)go.transform;
            root2d.sizeDelta = new Vector2(widthMetres * 1000f, depthMetres * 1000f);
            root2d.localScale = Vector3.one * 0.001f;
            return go.transform;
        }

        private static void FitText(Text t, int min, int max)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = max;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        // the menu material draws over everything; the print on a box must be hidden by whatever is in front of it
        private static void ClearOverlay(Transform canvas)
        {
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>())
                g.material = null;
        }

        // ---------- panel with the prescription ----------

        private void BuildHud(Transform frame)
        {
            hudRoot = new GameObject("MedicationHud").transform;
            hudRoot.position = frame.TransformPoint(new Vector3(0f, 0.22f, tableDepth * 0.5f + 0.05f));

            GameObject canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(hudRoot, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 90;
            canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 6f;

            RectTransform root = (RectTransform)canvasGo.transform;
            root.sizeDelta = new Vector2(520f, 170f);
            root.localScale = Vector3.one * 0.001f;

            RectTransform bg = UiFactory.MakeRect("Background", root, 0f, 0f, 520f, 170f);
            UiFactory.MakeImage(bg, UiFactory.Rounded, new Color(0.11f, 0.11f, 0.12f, 0.92f));

            hudProgress = UiFactory.MakeText(root, "Progress", 24f, 14f, 470f, 30f, "", 22, new Color(0.37f, 0.93f, 0.84f, 1f), true);
            hudDrug = UiFactory.MakeText(root, "Drug", 24f, 46f, 480f, 60f, "", 44, Color.white, true, TextAnchor.MiddleLeft);
            hudStep = UiFactory.MakeText(root, "Step", 24f, 112f, 480f, 40f, "", 28, new Color(0.9f, 0.9f, 0.9f), false, TextAnchor.MiddleLeft);

            foreach (Graphic g in canvasGo.GetComponentsInChildren<Graphic>())
                g.material = null;
        }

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
