using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VisualPathologies.Metrics;
using VisualPathologies.Table;
using VisualPathologies.Tasks;
using VisualPathologies.Vision;

namespace VisualPathologies.Menu
{
    // Step-by-step menu, one decision per screen:
    //   1. Condition  (none / macular / glaucoma)
    //   2. Severity   (skipped for "none")
    //   3. Action     (a task, or just explore)
    // While a task runs, the menu only offers Continue / Cancel.
    // When a task ends (by itself, cancelled, or F8) the result opens automatically.
    // Left controller Menu button or Tab opens/closes it. Debug keys keep working.
    public class MainMenu : MonoBehaviour
    {
        private enum Page { Condition, Severity, Action, Running, Result, Name }

        private class Entry
        {
            public string id, name;
            public TaskBase task; // null for placeholders
        }

        [Header("Placement")]
        [SerializeField] private float distance = 0.7f;
        [SerializeField] private float heightOffset = -0.05f;
        [Tooltip("The open menu turns with the head: it stays still while you look within the dead zone and follows when you turn further.")]
        [SerializeField] private bool followHead = true;
        [SerializeField] private float followDeadZone = 12f; // degrees
        [SerializeField] private float followSpeed = 5f;
        [SerializeField] private bool openOnStart = true;
        [SerializeField] private bool hideEffectWhileOpen = true;

        [Header("Placeholder tasks (used while no TaskBase exists in the scene)")]
        [SerializeField] private string[] taskIds = { "Task1", "Task2", "Task3", "Task4" };
        [SerializeField] private string[] taskNames = { "Tarefa 1", "Tarefa 2", "Tarefa 3", "Tarefa 4" };

        [Header("Texts")]
        [SerializeField] private string kicker = "SIMULADOR DE PATOLOGIAS DA VISÃO";
        [SerializeField] private string conditionHeading = "Escolhe a patologia";
        [SerializeField] private string severityHeading = "Escolhe a gravidade";
        [SerializeField] private string actionHeading = "O que queres fazer?";
        [SerializeField] private string noneTitle = "Sem patologia";
        [SerializeField] private string noneText = "Visão normal.";
        [SerializeField] private string macularTitle = "Degenerescência macular";
        [SerializeField] private string macularText = "Mancha escura no centro da visão.";
        [SerializeField] private string glaucomaTitle = "Glaucoma";
        [SerializeField] private string glaucomaText = "Perda da visão periférica, como um túnel.";
        [SerializeField] private string mildText = "Leve";
        [SerializeField] private string moderateText = "Média";
        [SerializeField] private string severeText = "Forte";
        [SerializeField] private string exploreText = "Só explorar";
        [SerializeField] private string backText = "Voltar";
        [SerializeField] private string runningSuffix = "em curso";
        [SerializeField] private string runningHint = "A tarefa termina sozinha quando a completares.";
        [SerializeField] private string continueText = "Continuar";
        [SerializeField] private string endTaskText = "Terminar tarefa";
        [SerializeField] private string doneHeading = "Tarefa concluída";
        [SerializeField] private string cancelledHeading = "Tarefa cancelada";
        [SerializeField] private string homeText = "Voltar ao início";
        [SerializeField] private string calibrateText = "Calibrar mesa";
        [SerializeField] private string tableOkText = "Mesa calibrada";
        [SerializeField] private string tableMissingText = "Mesa por calibrar";
        [SerializeField] private string participantLabel = "Participante";
        [SerializeField] private string changeNameText = "Mudar nome";
        [SerializeField] private string nameHeading = "Nome do participante";
        [SerializeField] private string eraseText = "Apagar";
        [SerializeField] private string spaceText = "Espaço";
        [SerializeField] private string cancelNameText = "Cancelar";
        [SerializeField] private string okText = "OK";
        [SerializeField] private string exitText = "Sair da aplicação";
        [SerializeField] private string confirmExitText = "Confirmar saída?";
        [SerializeField] private string hintText = "Botão Menu (comando esquerdo) ou Tab abre e fecha este menu.";

        public bool IsOpen { get; private set; }

        private static readonly Color Teal = new Color(0.37f, 0.93f, 0.84f, 1f);
        private static readonly Color Dark = new Color(0.05f, 0.09f, 0.09f, 1f);
        private static readonly Color Muted = new Color(1f, 1f, 1f, 0.7f);

        private Transform head;
        private Canvas canvas;
        private InputAction toggleAction;
        private Page page;
        private readonly List<Entry> entries = new List<Entry>();
        private MenuButton changeNameButton;
        private Text nameField;
        private string editName = "";
        private MenuButton exitButton;
        private float confirmExitUntil;
        private Entry running;

        private readonly Dictionary<Page, RectTransform> pages = new Dictionary<Page, RectTransform>();
        private Text severityInfo, actionInfo, runningTitle, runningInfo, resultTitle, resultInfo, participantText, tableStatus;

        private void Awake()
        {
            if (Camera.main != null)
                head = Camera.main.transform;

            toggleAction = new InputAction("ToggleMenu", InputActionType.Button);
            toggleAction.AddBinding("<XRController>{LeftHand}/{MenuButton}");
            toggleAction.AddBinding("<XRController>{LeftHand}/menuButton");
            toggleAction.AddBinding("<Keyboard>/tab");
            toggleAction.Enable();

            CollectTasks();
            Build();
        }

        private void Start()
        {
            if (MetricsRecorder.Instance != null)
                MetricsRecorder.Instance.TaskEnded += OnTaskEnded;
            if (TableCalibration.Instance != null)
                TableCalibration.Instance.Calibrated += OnTableCalibrated;

            ShowPage(Page.Condition);
            SetOpen(openOnStart);
        }

        private void Update()
        {
            // blinking caret in the name field
            if (IsOpen && page == Page.Name)
                RefreshNameField();

            // confirmation of "exit" expired
            if (confirmExitUntil > 0f && Time.unscaledTime > confirmExitUntil)
            {
                confirmExitUntil = 0f;
                exitButton.label.text = exitText;
            }

            bool handGesture = XRPointers.Instance != null && XRPointers.Instance.MenuGesturePressed;
            if (!toggleAction.WasPressedThisFrame() && !handGesture)
                return;

            // menu button during calibration = cancel it and go back to the menu
            if (TableCalibration.Instance != null && TableCalibration.Instance.IsBusy)
            {
                TableCalibration.Instance.Cancel();
                ShowPage(Page.Condition);
                SetOpen(true);
                return;
            }

            if (!IsOpen)
            {
                bool taskRunning = MetricsRecorder.Instance != null && MetricsRecorder.Instance.IsTaskRunning;
                if (taskRunning) ShowPage(Page.Running);
                else if (page != Page.Result) ShowPage(Page.Condition);
            }
            SetOpen(!IsOpen);
        }

        public void SetOpen(bool open)
        {
            IsOpen = open;
            RefreshParticipant();
            RefreshTable();
            canvas.gameObject.SetActive(open);
            if (open)
                PlaceInFront();

            if (XRPointers.Instance != null)
                XRPointers.Instance.RaysVisible = open;

            if (VisionEffectController.Instance != null)
                VisionEffectController.Instance.Suppressed = open && hideEffectWhileOpen;
        }

        private void ShowPage(Page p)
        {
            page = p;
            foreach (KeyValuePair<Page, RectTransform> kv in pages)
                kv.Value.gameObject.SetActive(kv.Key == p);

            if (p == Page.Severity) severityInfo.text = ConditionName();
            if (p == Page.Action) actionInfo.text = Summary();
            if (p == Page.Running)
            {
                string name = running != null ? running.name : "Tarefa";
                runningTitle.text = $"{name} {runningSuffix}";
                runningInfo.text = Summary() + "\n\n" + runningHint;
            }
        }

        private void RefreshParticipant()
        {
            string id = SessionManager.Instance != null ? SessionManager.Instance.ParticipantId : "-";
            participantText.text = $"{participantLabel}: {id}";
        }

        // ---------- participant name (on-screen keyboard) ----------

        private void OpenNameEditor()
        {
            string current = SessionManager.Instance != null ? SessionManager.Instance.ParticipantId : "";
            editName = current == SessionManager.DefaultName ? "" : current;
            ShowPage(Page.Name);
        }

        // first letter of every word in capitals, the rest in small letters
        private void TypeChar(char c)
        {
            if (editName.Length >= SessionManager.MaxNameLength)
                return;

            bool start = editName.Length == 0 || editName[editName.Length - 1] == ' ';
            if (c == ' ' && start)
                return;

            editName += c == ' ' ? ' ' : (start ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
        }

        private void EraseChar()
        {
            if (editName.Length > 0)
                editName = editName.Substring(0, editName.Length - 1);
        }

        private void ConfirmName()
        {
            if (SessionManager.Instance != null)
                SessionManager.Instance.SetParticipantName(editName); // empty = "default"
            RefreshParticipant();
            ShowPage(Page.Condition);
        }

        private void RefreshNameField()
        {
            if (nameField == null)
                return;

            if (editName.Length == 0)
            {
                nameField.color = new Color(1f, 1f, 1f, 0.35f);
                nameField.text = SessionManager.DefaultName;
            }
            else
            {
                bool caret = Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0;
                nameField.color = Color.white;
                nameField.text = editName + (caret ? "|" : " ");
            }
        }

        // two clicks within 3 s, so the app is not closed by accident
        private void OnExitClicked()
        {
            if (Time.unscaledTime > confirmExitUntil)
            {
                exitButton.label.text = confirmExitText;
                confirmExitUntil = Time.unscaledTime + 3f;
                return;
            }

            confirmExitUntil = 0f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshTable()
        {
            bool ok = TableCalibration.Instance != null && TableCalibration.Instance.IsCalibrated;
            tableStatus.text = ok ? tableOkText : tableMissingText;
            tableStatus.color = ok ? Teal : new Color(1f, 0.75f, 0.35f, 1f);
        }

        private void StartCalibration()
        {
            if (TableCalibration.Instance == null)
            {
                Debug.LogWarning("MainMenu: no TableCalibration in the scene");
                return;
            }
            SetOpen(false);
            TableCalibration.Instance.BeginCalibration();
        }

        private void OnTableCalibrated()
        {
            ShowPage(Page.Condition);
            SetOpen(true);
        }

        private Vector3 followForward = Vector3.forward;

        // where the head looks, flattened to the horizontal plane
        private Vector3 HeadForwardFlat()
        {
            Vector3 forward = head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.forward;
            return forward.normalized;
        }

        private void PlaceInFront()
        {
            if (head == null)
                return;

            followForward = HeadForwardFlat();
            ApplyPlacement();
        }

        private void ApplyPlacement()
        {
            Vector3 pos = head.position + followForward * distance + Vector3.up * heightOffset;
            canvas.transform.position = pos;
            canvas.transform.rotation = Quaternion.LookRotation(pos - head.position, Vector3.up);
        }

        // the open menu follows the head: still inside the dead zone, then it catches up smoothly
        private void LateUpdate()
        {
            if (!IsOpen || !followHead || head == null || canvas == null)
                return;

            float angle = Vector3.SignedAngle(followForward, HeadForwardFlat(), Vector3.up);
            float excess = Mathf.Max(0f, Mathf.Abs(angle) - followDeadZone);
            float step = excess * (1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime));
            followForward = Quaternion.AngleAxis(Mathf.Sign(angle) * step, Vector3.up) * followForward;

            ApplyPlacement();
        }

        // ---------- actions ----------

        private void ChooseCondition(VisionCondition c)
        {
            VisionEffectController.Instance?.SetCondition(c);
            ShowPage(c == VisionCondition.None ? Page.Action : Page.Severity);
        }

        private void ChooseSeverity(Severity s)
        {
            VisionEffectController.Instance?.SetSeverity(s);
            ShowPage(Page.Action);
        }

        private void GoBackFromAction()
        {
            bool none = VisionEffectController.Instance == null ||
                        VisionEffectController.Instance.Condition == VisionCondition.None;
            ShowPage(none ? Page.Condition : Page.Severity);
        }

        private void StartTask(Entry e)
        {
            if (MetricsRecorder.Instance == null)
            {
                Debug.LogWarning("MainMenu: no MetricsRecorder in the scene");
                return;
            }

            running = e;
            MetricsRecorder.Instance.StartTask(e.id);
            e.task?.Begin();
            SetOpen(false);
        }

        // any end of a task (completed by the task, cancelled, or F8) shows the result
        private void OnTaskEnded(TaskResult r)
        {
            running?.task?.End();
            string name = running != null ? running.name : r.taskId;
            running = null;

            resultTitle.text = r.completed ? doneHeading : cancelledHeading;
            resultInfo.text =
                $"{name} · {participantText.text}\n{Summary()}\n\n" +
                $"Tempo: {r.duration:0.0} s\n" +
                $"Acertos: {r.hits}     Erros: {r.errors}\n" +
                $"Ver visão normal: {r.normalViewCount} vez(es)";

            ShowPage(Page.Result);
            SetOpen(true);
        }

        // ---------- used by the hand menu ----------

        public string ConditionLabel() => ConditionName();

        public string SeverityLabel(Severity s) => s == Severity.Mild ? mildText : s == Severity.Moderate ? moderateText : severeText;

        // same as the menu button: open on the running task or on the start page
        public void OpenFromHandMenu()
        {
            if (IsOpen) return;

            bool taskRunning = MetricsRecorder.Instance != null && MetricsRecorder.Instance.IsTaskRunning;
            if (taskRunning) ShowPage(Page.Running);
            else if (page != Page.Result) ShowPage(Page.Condition);
            SetOpen(true);
        }

        private string ConditionName()
        {
            VisionEffectController v = VisionEffectController.Instance;
            if (v == null || v.Condition == VisionCondition.None) return noneTitle;
            return v.Condition == VisionCondition.Glaucoma ? glaucomaTitle : macularTitle;
        }

        private string Summary()
        {
            VisionEffectController v = VisionEffectController.Instance;
            if (v == null || v.Condition == VisionCondition.None) return noneTitle;
            string s = v.CurrentSeverity == Severity.Mild ? mildText : v.CurrentSeverity == Severity.Moderate ? moderateText : severeText;
            return $"{ConditionName()} · {s}";
        }

        private void CollectTasks()
        {
            TaskBase[] found = FindObjectsByType<TaskBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (TaskBase t in found.OrderBy(t => t.TaskId))
            {
                t.gameObject.SetActive(false); // tasks stay hidden until started
                entries.Add(new Entry { id = t.TaskId, name = t.DisplayName, task = t });
            }

            if (entries.Count == 0)
            {
                int n = Mathf.Min(taskIds.Length, taskNames.Length);
                for (int i = 0; i < n; i++)
                    entries.Add(new Entry { id = taskIds[i], name = taskNames[i] });
            }
        }

        // ---------- layout (canvas units = millimetres) ----------

        private void Build()
        {
            GameObject go = new GameObject("MainMenuCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 6f;

            RectTransform root = (RectTransform)go.transform;
            root.sizeDelta = new Vector2(900f, 630f);
            root.localScale = Vector3.one * 0.001f;

            RectTransform panel = UiFactory.MakeRect("Panel", root, 0f, 0f, 900f, 630f);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            UiFactory.MakeImage(panel, UiFactory.Rounded, new Color(0.11f, 0.11f, 0.12f, 0.97f));

            UiFactory.MakeText(panel, "Kicker", 50, 44, 800, 30, kicker, 17, Muted, true);
            UiFactory.MakeText(panel, "Hint", 50, 592, 800, 26, hintText, 15, Muted);
            participantText = UiFactory.MakeText(panel, "Participant", 450, 44, 400, 30, "", 17, Teal, true, TextAnchor.UpperRight);

            BuildCondition(NewPage(panel, Page.Condition));
            BuildSeverity(NewPage(panel, Page.Severity));
            BuildAction(NewPage(panel, Page.Action));
            BuildRunning(NewPage(panel, Page.Running));
            BuildResult(NewPage(panel, Page.Result));
            BuildName(NewPage(panel, Page.Name));
        }

        private RectTransform NewPage(RectTransform panel, Page p)
        {
            RectTransform r = UiFactory.MakeRect(p + "Page", panel, 0, 0, 900, 630);
            pages[p] = r;
            return r;
        }

        private void BuildCondition(RectTransform p)
        {
            Heading(p, conditionHeading);
            Card(p, "None", 50, UiFactory.NormalIcon, noneTitle, noneText).Clicked += () => ChooseCondition(VisionCondition.None);
            Card(p, "Macular", 323, UiFactory.MacularIcon, macularTitle, macularText).Clicked += () => ChooseCondition(VisionCondition.MacularDegeneration);
            changeNameButton = MakeButton(p, "ChangeName", 650, 84, 200, 48, changeNameText, false);
            changeNameButton.label.fontSize = 17;
            changeNameButton.Clicked += OpenNameEditor;

            MakeButton(p, "Calibrate", 50, 500, 240, 72, calibrateText, false).Clicked += StartCalibration;
            tableStatus = UiFactory.MakeText(p, "TableStatus", 310, 500, 270, 72, "", 20, Muted, true, TextAnchor.MiddleLeft);

            exitButton = MakeButton(p, "Exit", 600, 500, 250, 72, exitText, false);
            exitButton.Clicked += OnExitClicked;

            Card(p, "Glaucoma", 597, UiFactory.GlaucomaIcon, glaucomaTitle, glaucomaText).Clicked += () => ChooseCondition(VisionCondition.Glaucoma);
        }

        private void BuildSeverity(RectTransform p)
        {
            Heading(p, severityHeading);
            severityInfo = UiFactory.MakeText(p, "Info", 50, 140, 800, 32, "", 22, Teal, true);

            Big(p, "Mild", 50, 200, mildText).Clicked += () => ChooseSeverity(Severity.Mild);
            Big(p, "Moderate", 323, 200, moderateText).Clicked += () => ChooseSeverity(Severity.Moderate);
            Big(p, "Severe", 597, 200, severeText).Clicked += () => ChooseSeverity(Severity.Severe);

            MakeButton(p, "Back", 50, 500, 200, 72, backText, false).Clicked += () => ShowPage(Page.Condition);
        }

        private void BuildAction(RectTransform p)
        {
            Heading(p, actionHeading);
            actionInfo = UiFactory.MakeText(p, "Info", 50, 140, 800, 32, "", 22, Teal, true);

            for (int i = 0; i < Mathf.Min(4, entries.Count); i++)
            {
                Entry e = entries[i];
                float x = i % 2 == 0 ? 50 : 460;
                float y = i < 2 ? 190 : 295;
                MenuButton b = MakeButton(p, e.id, x, y, 390, 90, e.name, false);
                b.label.fontSize = 28;
                b.Clicked += () => StartTask(e);
            }

            MakeButton(p, "Back", 50, 500, 200, 72, backText, false).Clicked += GoBackFromAction;
            MakeButton(p, "Explore", 610, 500, 240, 72, exploreText, true).Clicked += () => SetOpen(false);
        }

        private void BuildRunning(RectTransform p)
        {
            runningTitle = Heading(p, "");
            runningInfo = UiFactory.MakeText(p, "Info", 50, 160, 800, 200, "", 22, Muted);

            MakeButton(p, "EndTask", 50, 500, 240, 72, endTaskText, false).Clicked += () => MetricsRecorder.Instance?.EndTask(false);
            MakeButton(p, "Continue", 610, 500, 240, 72, continueText, true).Clicked += () => SetOpen(false);
        }

        private void BuildResult(RectTransform p)
        {
            resultTitle = Heading(p, doneHeading);
            resultInfo = UiFactory.MakeText(p, "Info", 50, 160, 800, 300, "", 24, Color.white);

            MakeButton(p, "Home", 600, 500, 250, 72, homeText, true).Clicked += () => ShowPage(Page.Condition);
        }

        private void BuildName(RectTransform p)
        {
            Heading(p, nameHeading);

            RectTransform field = UiFactory.MakeRect("NameField", p, 50, 150, 800, 64);
            UiFactory.MakeImage(field, UiFactory.Rounded, new Color(1f, 1f, 1f, 0.08f));
            nameField = UiFactory.MakeText(field, "Name", 24, 0, 760, 64, "", 36, Color.white, true, TextAnchor.MiddleLeft);

            string[] letterRows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
            float y = 232f;
            foreach (string row in letterRows)
            {
                KeyRow(p, row, y, 64f, 72f, 28);
                y += 66f;
            }
            KeyRow(p, "ÁÀÂÃÉÊÍÓÔÕÚÇ", y, 56f, 62f, 26);

            MakeButton(p, "Cancel", 50, 500, 190, 72, cancelNameText, false).Clicked += () => ShowPage(Page.Condition);
            MakeButton(p, "Erase", 250, 500, 160, 72, eraseText, false).Clicked += EraseChar;
            MakeButton(p, "Space", 420, 500, 230, 72, spaceText, false).Clicked += () => TypeChar(' ');
            MakeButton(p, "Ok", 660, 500, 190, 72, okText, true).Clicked += ConfirmName;
        }

        // a centred row of keys, one button per character
        private void KeyRow(RectTransform p, string chars, float y, float keyW, float pitch, int fontSize)
        {
            float x = (900f - ((chars.Length - 1) * pitch + keyW)) * 0.5f;
            foreach (char ch in chars)
            {
                char c = ch;
                MenuButton key = MakeButton(p, "Key" + c, x, y, keyW, 58f, c.ToString(), false);
                key.label.fontSize = fontSize;
                key.Clicked += () => TypeChar(c);
                x += pitch;
            }
        }

        // ---------- widgets ----------

        private Text Heading(RectTransform p, string text)
        {
            return UiFactory.MakeText(p, "Heading", 50, 76, 800, 64, text, 44, Color.white, true);
        }

        private MenuButton Card(RectTransform parent, string name, float x, Sprite icon, string title, string text)
        {
            RectTransform r = UiFactory.MakeRect(name, parent, x, 160, 253, 300);
            Image bg = UiFactory.MakeImage(r, UiFactory.Rounded, Color.white);

            UiFactory.MakeImage(UiFactory.MakeRect("Icon", r, 24, 24, 76, 76), icon, Color.white, false);
            UiFactory.MakeText(r, "Title", 24, 120, 210, 64, title, 24, Color.white, true);
            UiFactory.MakeText(r, "Text", 24, 190, 210, 90, text, 18, Muted);

            MenuButton b = r.gameObject.AddComponent<MenuButton>();
            b.background = bg;
            b.normalColor = new Color(1f, 1f, 1f, 0.07f);
            b.hoverColor = new Color(Teal.r, Teal.g, Teal.b, 0.22f);
            b.AddCollider();
            return b;
        }

        private MenuButton Big(RectTransform parent, string name, float x, float y, string text)
        {
            MenuButton b = MakeButton(parent, name, x, y, 253, 200, text, false);
            b.label.fontSize = 34;
            b.hoverColor = new Color(Teal.r, Teal.g, Teal.b, 0.22f);
            return b;
        }

        private MenuButton MakeButton(RectTransform parent, string name, float x, float y, float w, float h, string text, bool primary)
        {
            RectTransform r = UiFactory.MakeRect(name, parent, x, y, w, h);
            Image bg = UiFactory.MakeImage(r, UiFactory.Rounded, Color.white);
            Text t = UiFactory.MakeText(r, "Label", 0, 0, w, h, text, 22, Color.white, true, TextAnchor.MiddleCenter);

            MenuButton b = r.gameObject.AddComponent<MenuButton>();
            b.background = bg;
            b.label = t;
            if (primary)
            {
                b.normalColor = Teal;
                b.hoverColor = new Color(0.62f, 1f, 0.93f, 1f);
                b.labelColor = b.labelSelectedColor = Dark;
            }
            else
            {
                b.normalColor = new Color(1f, 1f, 1f, 0.10f);
                b.hoverColor = new Color(Teal.r, Teal.g, Teal.b, 0.22f);
            }
            b.AddCollider();
            return b;
        }

        private void OnDestroy()
        {
            if (MetricsRecorder.Instance != null)
                MetricsRecorder.Instance.TaskEnded -= OnTaskEnded;
            if (TableCalibration.Instance != null)
                TableCalibration.Instance.Calibrated -= OnTableCalibrated;
            toggleAction?.Dispose();
        }
    }
}
