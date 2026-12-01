using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VisualPathologies.Tasks
{
    public enum PropKind
    {
        // objects the participant can be asked to find
        Keys, Glasses, Coin, Pen, Wallet, Phone, Cup,
        // everything else on the table
        Pencil, SilverCoin, Bottle, Dice, Ball, Battery, Eraser, Note, Book, Remote, Comb,
        // medication task
        PillBottle, Pill
    }

    // Everyday objects built in code from primitives and small generated meshes, so the tasks need no imported models.
    // Each object has its origin at the centre of its base and lies on the table (y up).
    public static class TaskProps
    {
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        // turns a mesh built along y so that it lies along x on the table
        private static readonly Quaternion AlongX = Quaternion.Euler(0f, 0f, -90f);

        // names shown to the participant (Portuguese, the menu language)
        public static string DisplayName(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Keys: return "Chaves";
                case PropKind.Glasses: return "Óculos";
                case PropKind.Coin: return "Moeda";
                case PropKind.Pen: return "Caneta";
                case PropKind.PillBottle: return "Frasco";
                case PropKind.Wallet: return "Carteira";
                case PropKind.Phone: return "Telemóvel";
                case PropKind.Cup: return "Chávena";
                default: return kind.ToString();
            }
        }

        // objects that look too much like another one: never on the table together
        public static PropKind? LookAlike(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Coin: return PropKind.SilverCoin;
                case PropKind.Pen: return PropKind.Pencil;
                case PropKind.Phone: return PropKind.Remote;
                default: return null;
            }
        }

        // about half of the footprint in metres, used to keep objects apart
        public static float Radius(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Keys: return 0.06f;
                case PropKind.Glasses: return 0.08f;
                case PropKind.Coin: return 0.015f;
                case PropKind.Pen: return 0.075f;
                case PropKind.Pencil: return 0.08f;
                case PropKind.SilverCoin: return 0.017f;
                case PropKind.Cup: return 0.06f;
                case PropKind.Bottle: return 0.035f;
                case PropKind.Dice: return 0.02f;
                case PropKind.Ball: return 0.032f;
                case PropKind.Battery: return 0.03f;
                case PropKind.Eraser: return 0.03f;
                case PropKind.Note: return 0.05f;
                case PropKind.Wallet: return 0.08f;
                case PropKind.Phone: return 0.085f;
                case PropKind.Book: return 0.12f;
                case PropKind.Remote: return 0.1f;
                case PropKind.Comb: return 0.065f;
                case PropKind.PillBottle: return 0.03f;
                case PropKind.Pill: return 0.015f;
                default: return 0.04f;
            }
        }

        // Assets/Resources/TaskProps/<kind name>: an imported model replaces the one built in code
        public static GameObject Create(PropKind kind)
        {
            GameObject prefab = Resources.Load<GameObject>("TaskProps/" + kind);
            if (prefab != null)
                return CreateFromModel(kind, prefab);

            GameObject root = new GameObject(kind.ToString());
            Transform t = root.transform;

            switch (kind)
            {
                case PropKind.Keys: BuildKeys(t); break;
                case PropKind.Glasses: BuildGlasses(t); break;
                case PropKind.Coin: BuildCoin(t, 0.026f, new Color(0.86f, 0.66f, 0.16f), new Color(0.78f, 0.58f, 0.1f)); break;
                case PropKind.SilverCoin: BuildCoin(t, 0.029f, new Color(0.82f, 0.83f, 0.86f), new Color(0.9f, 0.9f, 0.93f)); break;
                case PropKind.Pen: BuildPen(t); break;
                case PropKind.Pencil: BuildPencil(t); break;
                case PropKind.Cup: BuildCup(t); break;
                case PropKind.Bottle: BuildBottle(t); break;
                case PropKind.Dice: BuildDice(t); break;
                case PropKind.Ball: BuildBall(t); break;
                case PropKind.Battery: BuildBattery(t); break;
                case PropKind.Eraser: BuildEraser(t); break;
                case PropKind.Note: BuildNote(t); break;
                case PropKind.Wallet: BuildWallet(t); break;
                case PropKind.Phone: BuildPhone(t); break;
                case PropKind.Book: BuildBook(t); break;
                case PropKind.Remote: BuildRemote(t); break;
                case PropKind.Comb: BuildComb(t); break;
            }

            AddHitBox(root);
            return root;
        }

        // ---------- imported models ----------

        private static GameObject CreateFromModel(PropKind kind, GameObject prefab)
        {
            GameObject root = new GameObject(kind.ToString());
            Transform model = Object.Instantiate(prefab, root.transform).transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            model.localScale = Vector3.one;

            // lie on the table: thin things flat, long things along x
            Vector3 size = BoundsOf(root).size;
            if (IsLong(kind))
            {
                if (size.y >= size.x && size.y >= size.z) model.localRotation = Quaternion.Euler(0f, 0f, -90f);
                else if (size.z >= size.x) model.localRotation = Quaternion.Euler(0f, 90f, 0f);
            }
            else if (LiesFlat(kind))
            {
                if (size.x < size.y && size.x < size.z) model.localRotation = Quaternion.Euler(0f, 0f, 90f);
                else if (size.z < size.x && size.z < size.y) model.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // real-life size from the footprint of the object, base on the table, centred
            Bounds b = BoundsOf(root);
            float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (longest > 1e-5f)
                model.localScale = Vector3.one * (Radius(kind) * 2f * 0.85f / longest);

            b = BoundsOf(root);
            model.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);

            AddHitBox(root);
            return root;
        }

        private static Bounds BoundsOf(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(root.transform.position, Vector3.one * 0.05f);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static bool IsLong(PropKind kind) => kind == PropKind.Pen || kind == PropKind.Pencil || kind == PropKind.Battery;

        private static bool LiesFlat(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Phone:
                case PropKind.Wallet:
                case PropKind.Coin:
                case PropKind.SilverCoin:
                case PropKind.Keys:
                case PropKind.Comb:
                case PropKind.Note:
                case PropKind.Remote:
                    return true;
                default:
                    return false;
            }
        }

        // ---------- objects ----------

        private static void BuildKeys(Transform t)
        {
            Color steel = new Color(0.76f, 0.78f, 0.82f);
            Color brass = new Color(0.86f, 0.66f, 0.26f);

            MeshPart(t, Torus(0.016f, 0.0011f), new Vector3(0f, 0.0011f, -0.02f), Quaternion.identity, steel, 0.7f, 0.9f);
            BuildKey(t, new Vector3(0f, 0f, -0.006f), -14f, 0.04f, steel);
            BuildKey(t, new Vector3(0f, 0.0004f, -0.006f), 17f, 0.034f, brass);

            // rubber tag
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0028f, -0.05f), new Vector3(0.022f, 0.0056f, 0.03f), new Color(0.8f, 0.12f, 0.12f), 0f, 0.35f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0059f, -0.05f), new Vector3(0.014f, 0.0004f, 0.01f), new Color(0.95f, 0.95f, 0.95f), 0f, 0.2f);
        }

        private static void BuildKey(Transform t, Vector3 position, float yaw, float length, Color color)
        {
            Transform k = Child(t, position, Quaternion.Euler(0f, yaw, 0f));
            Color dark = color * 0.7f;

            MeshPart(k, Torus(0.0062f, 0.0017f), new Vector3(0f, 0.0017f, 0f), Quaternion.identity, color, 0.6f, 0.9f);
            Part(k, PrimitiveType.Cube, new Vector3(0f, 0.0011f, 0.0075f + length * 0.5f), new Vector3(0.0058f, 0.0022f, length), color, 0f, 0.6f, 0.9f);
            Part(k, PrimitiveType.Cube, new Vector3(-0.0008f, 0.0023f, 0.0075f + length * 0.5f), new Vector3(0.0012f, 0.0004f, length * 0.8f), dark, 0f, 0.4f, 0.8f);
            for (int i = 0; i < 4; i++)
            {
                float z = 0.0075f + length * (0.42f + 0.15f * i);
                Part(k, PrimitiveType.Cube, new Vector3(0.0043f, 0.0011f, z), new Vector3(0.0034f, 0.0022f, 0.0035f), color, 0f, 0.6f, 0.9f);
            }
        }

        private static void BuildGlasses(Transform t)
        {
            Color frame = new Color(0.3f, 0.14f, 0.07f);
            Color lens = new Color(0.55f, 0.65f, 0.72f);
            Mesh rim = Torus(0.0235f, 0.0017f);

            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 0.034f;
                MeshPart(t, rim, new Vector3(x, 0.0017f, 0f), Quaternion.identity, frame, 0.7f);
                Part(t, PrimitiveType.Cylinder, new Vector3(x, 0.0014f, 0f), new Vector3(0.047f, 0.0004f, 0.047f), lens, 0f, 0.95f, 0.1f);

                float hinge = s * 0.0585f;
                Part(t, PrimitiveType.Cube, new Vector3(hinge, 0.002f, -0.003f), new Vector3(0.004f, 0.004f, 0.007f), frame, 0f, 0.6f);
                Part(t, PrimitiveType.Cube, new Vector3(hinge, 0.002f, -0.058f), new Vector3(0.0028f, 0.0032f, 0.11f), frame, 0f, 0.6f);
                Part(t, PrimitiveType.Cube, new Vector3(s * 0.0558f, 0.0016f, -0.1205f), new Vector3(0.0028f, 0.003f, 0.016f), frame, s * 20f, 0.6f);
            }

            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0036f, 0.008f), new Vector3(0.022f, 0.0022f, 0.003f), frame, 0f, 0.7f);
        }

        private static void BuildCoin(Transform t, float diameter, Color outer, Color inner)
        {
            float r = diameter * 0.5f;
            Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.0007f, 0f), new Vector3(diameter, 0.0007f, diameter), outer, 0f, 0.65f, 0.9f);
            MeshPart(t, Torus(r - 0.0009f, 0.0009f), new Vector3(0f, 0.0013f, 0f), Quaternion.identity, outer, 0.65f, 0.9f);
            Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.0015f, 0f), new Vector3(diameter * 0.78f, 0.0001f, diameter * 0.78f), inner, 0f, 0.7f, 0.9f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0017f, 0f), new Vector3(diameter * 0.07f, 0.0003f, diameter * 0.36f), outer, 0f, 0.65f, 0.9f);
        }

        private static void BuildPen(Transform t)
        {
            // 14 cm long, built along y and laid down along x
            Transform a = Child(t, new Vector3(-0.07f, 0.0047f, 0f), AlongX);
            Color silver = new Color(0.82f, 0.82f, 0.85f);

            MeshPart(a, Frustum(0.0033f, 0f, 0.0033f, 0.006f), Vector3.zero, Quaternion.identity, silver, 0.7f, 0.9f);
            MeshPart(a, Frustum(0.0047f, 0.006f, 0.0047f, 0.095f), Vector3.zero, Quaternion.identity, new Color(0.08f, 0.25f, 0.8f), 0.8f);
            MeshPart(a, Frustum(0.0049f, 0.095f, 0.0049f, 0.099f), Vector3.zero, Quaternion.identity, silver, 0.7f, 0.9f);
            MeshPart(a, Frustum(0.0046f, 0.099f, 0.0042f, 0.12f), Vector3.zero, Quaternion.identity, new Color(0.07f, 0.07f, 0.08f), 0.3f);
            MeshPart(a, Frustum(0.0042f, 0.12f, 0.0012f, 0.135f), Vector3.zero, Quaternion.identity, new Color(0.85f, 0.85f, 0.88f), 0.5f);
            MeshPart(a, Frustum(0.0012f, 0.135f, 0.0004f, 0.14f), Vector3.zero, Quaternion.identity, new Color(0.3f, 0.3f, 0.32f), 0.7f, 0.9f);
            Part(a, PrimitiveType.Cube, new Vector3(-0.0053f, 0.045f, 0f), new Vector3(0.0008f, 0.05f, 0.0022f), silver, 0f, 0.7f, 0.9f);
        }

        private static void BuildPencil(Transform t)
        {
            // 15 cm long, hexagonal, with a face down
            Transform a = Child(t, new Vector3(-0.075f, 0.0048f, 0f), AlongX);
            Quaternion hex = Quaternion.Euler(0f, 30f, 0f);
            Color silver = new Color(0.78f, 0.79f, 0.82f);

            MeshPart(a, Frustum(0.0047f, 0f, 0.0047f, 0.007f), Vector3.zero, Quaternion.identity, new Color(0.95f, 0.55f, 0.6f), 0.2f);
            MeshPart(a, Frustum(0.0049f, 0.007f, 0.0049f, 0.02f), Vector3.zero, Quaternion.identity, silver, 0.6f, 0.9f);
            MeshPart(a, Frustum(0.005f, 0.011f, 0.005f, 0.0125f), Vector3.zero, Quaternion.identity, silver * 0.6f, 0.5f, 0.8f);
            MeshPart(a, Frustum(0.005f, 0.0145f, 0.005f, 0.016f), Vector3.zero, Quaternion.identity, silver * 0.6f, 0.5f, 0.8f);
            MeshPart(a, Frustum(0.0055f, 0.02f, 0.0055f, 0.12f, 6, true), Vector3.zero, hex, new Color(0.98f, 0.8f, 0.1f), 0.45f);
            MeshPart(a, Frustum(0.0048f, 0.12f, 0.0013f, 0.143f), Vector3.zero, Quaternion.identity, new Color(0.86f, 0.7f, 0.46f), 0.15f);
            MeshPart(a, Frustum(0.0013f, 0.143f, 0.0003f, 0.15f), Vector3.zero, Quaternion.identity, new Color(0.12f, 0.12f, 0.12f), 0.3f);
        }

        private static void BuildCup(Transform t)
        {
            Color ceramic = new Color(0.12f, 0.5f, 0.55f);
            Vector2[] profile =
            {
                new Vector2(0f, 0f), new Vector2(0.027f, 0f), new Vector2(0.0285f, 0.003f), new Vector2(0.037f, 0.082f),
                new Vector2(0.0375f, 0.0855f), new Vector2(0.0345f, 0.0855f), new Vector2(0.034f, 0.082f),
                new Vector2(0.0265f, 0.008f), new Vector2(0f, 0.006f)
            };
            MeshPart(t, Lathe("cup", profile, 32, 360f, 0f, false), Vector3.zero, Quaternion.identity, ceramic, 0.8f);
            Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.062f, 0f), new Vector3(0.0665f, 0.0004f, 0.0665f), new Color(0.16f, 0.09f, 0.05f), 0f, 0.9f);

            // handle: half a ring standing on its edge, on the +x side
            Mesh handle = Lathe("cupHandle", CircleProfile(0.019f, 0.0042f, 10), 12, 180f, -90f, false);
            MeshPart(t, handle, new Vector3(0.0365f, 0.046f, 0f), Quaternion.Euler(90f, 0f, 0f), ceramic, 0.8f);
        }

        private static void BuildBottle(Transform t)
        {
            Vector2[] profile =
            {
                new Vector2(0f, 0f), new Vector2(0.026f, 0f), new Vector2(0.0295f, 0.004f), new Vector2(0.0305f, 0.012f),
                new Vector2(0.0305f, 0.1f), new Vector2(0.029f, 0.112f), new Vector2(0.024f, 0.122f), new Vector2(0.016f, 0.13f),
                new Vector2(0.0125f, 0.136f), new Vector2(0.0125f, 0.148f), new Vector2(0f, 0.148f)
            };
            MeshPart(t, Lathe("bottle", profile, 32, 360f, 0f, false), Vector3.zero, Quaternion.identity, new Color(0.55f, 0.78f, 0.85f), 0.85f);
            MeshPart(t, Band(0.0312f, 0.04f, 0.085f), Vector3.zero, Quaternion.identity, new Color(0.92f, 0.92f, 0.94f), 0.3f);
            MeshPart(t, Band(0.0314f, 0.056f, 0.068f), Vector3.zero, Quaternion.identity, new Color(0.15f, 0.35f, 0.8f), 0.3f);
            MeshPart(t, Frustum(0.0145f, 0.148f, 0.0145f, 0.162f), Vector3.zero, Quaternion.identity, new Color(0.1f, 0.3f, 0.75f), 0.4f);
        }

        private static void BuildDice(Transform t)
        {
            const float half = 0.015f;
            Transform d = Child(t, new Vector3(0f, half, 0f), Quaternion.Euler(0f, 25f, 0f));
            Part(d, PrimitiveType.Cube, Vector3.zero, Vector3.one * (half * 2f), new Color(0.95f, 0.94f, 0.88f), 0f, 0.4f);

            Color pip = new Color(0.1f, 0.1f, 0.1f);
            AddPips(d, Vector3.up, Vector3.right, Vector3.forward, 6, half, pip);
            AddPips(d, Vector3.down, Vector3.right, Vector3.forward, 1, half, pip);
            AddPips(d, Vector3.right, Vector3.forward, Vector3.up, 3, half, pip);
            AddPips(d, Vector3.left, Vector3.forward, Vector3.up, 4, half, pip);
            AddPips(d, Vector3.forward, Vector3.right, Vector3.up, 2, half, pip);
            AddPips(d, Vector3.back, Vector3.right, Vector3.up, 5, half, pip);
        }

        private static void AddPips(Transform d, Vector3 normal, Vector3 u, Vector3 v, int value, float half, Color color)
        {
            float s = half * 0.5f;
            List<Vector2> spots = new List<Vector2>();
            if (value % 2 == 1) spots.Add(Vector2.zero);
            if (value >= 2) { spots.Add(new Vector2(-s, -s)); spots.Add(new Vector2(s, s)); }
            if (value >= 4) { spots.Add(new Vector2(-s, s)); spots.Add(new Vector2(s, -s)); }
            if (value == 6) { spots.Add(new Vector2(-s, 0f)); spots.Add(new Vector2(s, 0f)); }

            Quaternion rot = Quaternion.FromToRotation(Vector3.up, normal);
            foreach (Vector2 p in spots)
            {
                Vector3 pos = normal * (half + 0.0001f) + u * p.x + v * p.y;
                Part(d, PrimitiveType.Cylinder, pos, new Vector3(0.0046f, 0.0004f, 0.0046f), color, 0f, 0.3f, 0f, 0f, rot);
            }
        }

        private static void BuildBall(Transform t)
        {
            // small foam ball with seams, 6 cm
            Color orange = new Color(0.93f, 0.45f, 0.1f);
            Color seam = new Color(0.08f, 0.08f, 0.08f);
            Mesh ring = Torus(0.0302f, 0.0007f);

            Part(t, PrimitiveType.Sphere, new Vector3(0f, 0.03f, 0f), Vector3.one * 0.06f, orange, 0f, 0.5f);
            MeshPart(t, ring, new Vector3(0f, 0.03f, 0f), Quaternion.identity, seam, 0.3f);
            MeshPart(t, ring, new Vector3(0f, 0.03f, 0f), Quaternion.Euler(90f, 0f, 0f), seam, 0.3f);
            MeshPart(t, ring, new Vector3(0f, 0.03f, 0f), Quaternion.Euler(0f, 0f, 90f), seam, 0.3f);
        }

        private static void BuildBattery(Transform t)
        {
            // AA battery, 5 cm, laid along x
            Transform a = Child(t, new Vector3(-0.025f, 0.007f, 0f), AlongX);
            Color silver = new Color(0.82f, 0.82f, 0.85f);

            MeshPart(a, Frustum(0.007f, 0f, 0.007f, 0.046f), Vector3.zero, Quaternion.identity, new Color(0.08f, 0.08f, 0.09f), 0.5f);
            MeshPart(a, Frustum(0.0072f, 0.012f, 0.0072f, 0.034f), Vector3.zero, Quaternion.identity, new Color(0.86f, 0.5f, 0.2f), 0.6f, 0.6f);
            MeshPart(a, Frustum(0.0069f, -0.0005f, 0.0069f, 0.001f), Vector3.zero, Quaternion.identity, silver, 0.7f, 0.9f);
            MeshPart(a, Frustum(0.0065f, 0.046f, 0.0065f, 0.048f), Vector3.zero, Quaternion.identity, silver, 0.7f, 0.9f);
            MeshPart(a, Frustum(0.0024f, 0.048f, 0.0024f, 0.0505f, 16), Vector3.zero, Quaternion.identity, silver, 0.7f, 0.9f);
        }

        private static void BuildEraser(Transform t)
        {
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0065f, 0f), new Vector3(0.05f, 0.013f, 0.022f), new Color(0.96f, 0.96f, 0.97f), 0f, 0.2f);
            Part(t, PrimitiveType.Cube, new Vector3(0.004f, 0.0067f, 0f), new Vector3(0.026f, 0.0134f, 0.0224f), new Color(0.15f, 0.3f, 0.7f), 0f, 0.3f);
            Part(t, PrimitiveType.Cube, new Vector3(0.004f, 0.0136f, 0f), new Vector3(0.016f, 0.0003f, 0.006f), new Color(0.95f, 0.95f, 0.95f), 0f, 0.2f);
        }

        private static void BuildNote(Transform t)
        {
            Color yellow = new Color(0.97f, 0.88f, 0.32f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0015f, 0f), new Vector3(0.075f, 0.003f, 0.075f), yellow, 0f, 0.15f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0034f, 0f), new Vector3(0.074f, 0.0004f, 0.074f), new Color(0.98f, 0.92f, 0.4f), 2.5f, 0.15f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0037f, 0.033f), new Vector3(0.073f, 0.0002f, 0.008f), new Color(0.92f, 0.8f, 0.25f), 2.5f, 0.15f);

            Color ink = new Color(0.15f, 0.2f, 0.5f);
            for (int i = 0; i < 4; i++)
                Part(t, PrimitiveType.Cube, new Vector3(-0.004f, 0.0038f, 0.016f - 0.014f * i), new Vector3(0.05f - 0.008f * i, 0.0002f, 0.0016f), ink, 2.5f, 0.1f);
        }

        private static void BuildWallet(Transform t)
        {
            Color leather = new Color(0.36f, 0.2f, 0.1f);
            Color thread = new Color(0.78f, 0.62f, 0.4f);

            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.01f, 0f), new Vector3(0.11f, 0.02f, 0.09f), leather, 0f, 0.35f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0205f, 0f), new Vector3(0.108f, 0.001f, 0.088f), leather * 0.85f, 0f, 0.35f);

            // stitching along the edge
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0212f, 0.04f), new Vector3(0.1f, 0.0004f, 0.0012f), thread, 0f, 0.1f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0212f, -0.04f), new Vector3(0.1f, 0.0004f, 0.0012f), thread, 0f, 0.1f);
            Part(t, PrimitiveType.Cube, new Vector3(0.049f, 0.0212f, 0f), new Vector3(0.0012f, 0.0004f, 0.08f), thread, 0f, 0.1f);
            Part(t, PrimitiveType.Cube, new Vector3(-0.049f, 0.0212f, 0f), new Vector3(0.0012f, 0.0004f, 0.08f), thread, 0f, 0.1f);

            // snap and a card sticking out of the back
            Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.0218f, 0.036f), new Vector3(0.012f, 0.0007f, 0.012f), new Color(0.8f, 0.8f, 0.82f), 0f, 0.7f, 0.9f);
            Part(t, PrimitiveType.Cube, new Vector3(0.012f, 0.012f, -0.055f), new Vector3(0.075f, 0.0012f, 0.05f), new Color(0.2f, 0.45f, 0.8f), 0f, 0.3f);
            Part(t, PrimitiveType.Cube, new Vector3(0.012f, 0.0127f, -0.062f), new Vector3(0.075f, 0.0003f, 0.008f), new Color(0.95f, 0.95f, 0.95f), 0f, 0.3f);
        }

        private static void BuildPhone(Transform t)
        {
            Color caseColor = new Color(0.1f, 0.22f, 0.45f);

            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.004f, 0f), new Vector3(0.07f, 0.008f, 0.15f), caseColor, 0f, 0.5f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0082f, 0f), new Vector3(0.064f, 0.0006f, 0.144f), new Color(0.02f, 0.02f, 0.03f), 0f, 0.95f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0086f, 0.012f), new Vector3(0.058f, 0.0002f, 0.108f), new Color(0.1f, 0.25f, 0.5f), 0f, 0.95f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0088f, 0.04f), new Vector3(0.036f, 0.0002f, 0.012f), new Color(0.9f, 0.92f, 0.95f), 0f, 0.5f);
            Part(t, PrimitiveType.Cube, new Vector3(0.0358f, 0.006f, 0.03f), new Vector3(0.0012f, 0.003f, 0.02f), caseColor * 0.6f, 0f, 0.5f);
        }

        private static void BuildBook(Transform t)
        {
            Color cover = new Color(0.55f, 0.12f, 0.15f);
            Color gold = new Color(0.86f, 0.7f, 0.2f);

            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0015f, 0f), new Vector3(0.15f, 0.003f, 0.21f), cover, 0f, 0.3f);
            Part(t, PrimitiveType.Cube, new Vector3(0.003f, 0.0135f, 0f), new Vector3(0.14f, 0.021f, 0.202f), new Color(0.95f, 0.92f, 0.8f), 0f, 0.1f);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.0255f, 0f), new Vector3(0.15f, 0.003f, 0.21f), cover, 0f, 0.3f);
            Part(t, PrimitiveType.Cube, new Vector3(-0.0735f, 0.0135f, 0f), new Vector3(0.003f, 0.027f, 0.21f), cover * 0.9f, 0f, 0.3f);
            Part(t, PrimitiveType.Cube, new Vector3(0.005f, 0.0272f, 0.04f), new Vector3(0.09f, 0.0004f, 0.012f), gold, 0f, 0.6f, 0.6f);
            Part(t, PrimitiveType.Cube, new Vector3(0.005f, 0.0272f, 0.01f), new Vector3(0.06f, 0.0004f, 0.007f), gold, 0f, 0.6f, 0.6f);
        }

        private static void BuildRemote(Transform t)
        {
            Color body = new Color(0.14f, 0.14f, 0.16f);
            Color key = new Color(0.32f, 0.32f, 0.35f);

            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.009f, 0f), new Vector3(0.05f, 0.018f, 0.19f), body, 0f, 0.4f);
            Part(t, PrimitiveType.Cylinder, new Vector3(0.012f, 0.0185f, 0.075f), new Vector3(0.011f, 0.0006f, 0.011f), new Color(0.85f, 0.1f, 0.1f), 0f, 0.4f);

            Color[] colours = { new Color(0.8f, 0.15f, 0.15f), new Color(0.2f, 0.65f, 0.25f), new Color(0.9f, 0.8f, 0.2f), new Color(0.2f, 0.4f, 0.85f) };
            for (int i = 0; i < 4; i++)
                Part(t, PrimitiveType.Cube, new Vector3(-0.015f + 0.01f * i, 0.0187f, -0.07f), new Vector3(0.008f, 0.0014f, 0.006f), colours[i], 0f, 0.3f);

            for (int row = 0; row < 5; row++)
            {
                for (int col = 0; col < 3; col++)
                    Part(t, PrimitiveType.Cube, new Vector3(-0.0125f + 0.0125f * col, 0.0187f, 0.05f - 0.0225f * row), new Vector3(0.009f, 0.0014f, 0.012f), key, 0f, 0.3f);
            }
        }

        private static void BuildComb(Transform t)
        {
            Color plastic = new Color(0.85f, 0.25f, 0.15f);

            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.002f, 0.0075f), new Vector3(0.12f, 0.004f, 0.009f), plastic, 0f, 0.5f);
            Part(t, PrimitiveType.Cube, new Vector3(0.066f, 0.002f, 0.0035f), new Vector3(0.022f, 0.004f, 0.017f), plastic, 0f, 0.5f);
            for (int i = 0; i < 22; i++)
                Part(t, PrimitiveType.Cube, new Vector3(-0.0525f + 0.005f * i, 0.0015f, -0.004f), new Vector3(0.0022f, 0.003f, 0.016f), plastic, 0f, 0.5f);
        }

        // ---------- meshes ----------

        // surface of revolution around y; profile = (radius, height) points, going up the outside
        // (outer side first, bottom to top), which makes the faces point away from the axis
        private static Mesh Lathe(string key, Vector2[] profile, int segments, float sweepDegrees, float startDegrees, bool flat)
        {
            string full = key + "|" + segments + "|" + sweepDegrees + "|" + startDegrees + "|" + flat;
            if (meshes.TryGetValue(full, out Mesh cached) && cached != null)
                return cached;

            int count = profile.Length - 1;
            Vector2[] sn = new Vector2[count];
            for (int k = 0; k < count; k++)
            {
                Vector2 d = profile[k + 1] - profile[k];
                sn[k] = new Vector2(d.y, -d.x).normalized;
            }

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> norms = new List<Vector3>();
            List<int> tris = new List<int>();

            for (int k = 0; k < count; k++)
            {
                if (sn[k].sqrMagnitude < 0.5f)
                    continue;

                // smooth along gentle bends, hard edge on sharp corners
                Vector2 n0 = sn[k], n1 = sn[k];
                if (k > 0 && Vector2.Dot(sn[k - 1], sn[k]) > 0.7f) n0 = (sn[k - 1] + sn[k]).normalized;
                if (k < count - 1 && Vector2.Dot(sn[k + 1], sn[k]) > 0.7f) n1 = (sn[k] + sn[k + 1]).normalized;

                for (int j = 0; j < segments; j++)
                {
                    float a0 = (startDegrees + sweepDegrees * j / segments) * Mathf.Deg2Rad;
                    float a1 = (startDegrees + sweepDegrees * (j + 1) / segments) * Mathf.Deg2Rad;
                    float am = (a0 + a1) * 0.5f;

                    int b = verts.Count;
                    verts.Add(Ring(profile[k], a0));
                    verts.Add(Ring(profile[k + 1], a0));
                    verts.Add(Ring(profile[k + 1], a1));
                    verts.Add(Ring(profile[k], a1));

                    norms.Add(RingNormal(n0, flat ? am : a0));
                    norms.Add(RingNormal(n1, flat ? am : a0));
                    norms.Add(RingNormal(n1, flat ? am : a1));
                    norms.Add(RingNormal(n0, flat ? am : a1));

                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                    tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
                }
            }

            Mesh m = new Mesh { name = full };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            meshes[full] = m;
            return m;
        }

        private static Vector3 Ring(Vector2 p, float angle) => new Vector3(p.x * Mathf.Cos(angle), p.y, p.x * Mathf.Sin(angle));

        private static Vector3 RingNormal(Vector2 n, float angle) => new Vector3(n.x * Mathf.Cos(angle), n.y, n.x * Mathf.Sin(angle));

        // solid cylinder or cone between two heights (r0 at h0, r1 at h1), capped at both ends
        private static Mesh Frustum(float r0, float h0, float r1, float h1, int segments = 24, bool flat = false)
        {
            Vector2[] profile = { new Vector2(0f, h0), new Vector2(r0, h0), new Vector2(r1, h1), new Vector2(0f, h1) };
            string key = "f" + r0.ToString("F4") + h0.ToString("F4") + r1.ToString("F4") + h1.ToString("F4");
            return Lathe(key, profile, segments, 360f, 0f, flat);
        }

        // open tube wall, no end caps: labels and stripes wrapped around something else
        private static Mesh Band(float radius, float h0, float h1)
        {
            Vector2[] profile = { new Vector2(radius, h0), new Vector2(radius, h1) };
            return Lathe("band" + radius.ToString("F4") + h0.ToString("F4") + h1.ToString("F4"), profile, 32, 360f, 0f, false);
        }

        private static Vector2[] CircleProfile(float centreRadius, float tubeRadius, int points)
        {
            Vector2[] p = new Vector2[points + 1];
            for (int i = 0; i <= points; i++)
            {
                float a = 2f * Mathf.PI * i / points;
                p[i] = new Vector2(centreRadius + tubeRadius * Mathf.Cos(a), tubeRadius * Mathf.Sin(a));
            }
            return p;
        }

        // flat ring lying on the table
        private static Mesh Torus(float centreRadius, float tubeRadius)
        {
            return Lathe("torus" + centreRadius.ToString("F4") + tubeRadius.ToString("F4"), CircleProfile(centreRadius, tubeRadius, 10), 32, 360f, 0f, false);
        }

        // ---------- helpers ----------

        private static Transform Child(Transform parent, Vector3 position, Quaternion rotation)
        {
            GameObject g = new GameObject("part");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = position;
            g.transform.localRotation = rotation;
            return g.transform;
        }

        private static void MeshPart(Transform parent, Mesh mesh, Vector3 position, Quaternion rotation, Color color,
            float smoothness = 0.4f, float metallic = 0f)
        {
            GameObject g = new GameObject("part");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = position;
            g.transform.localRotation = rotation;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = GetMaterial(color, smoothness, metallic);
        }

        // yaw and roll in degrees; roll 90 turns a cylinder to lie along x. A given rotation replaces yaw and roll.
        private static void Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color,
            float yaw = 0f, float smoothness = 0.3f, float metallic = 0f, float roll = 0f, Quaternion? rotation = null)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            p.transform.SetParent(parent, false);
            p.transform.localPosition = position;
            p.transform.localScale = scale;
            p.transform.localRotation = rotation ?? Quaternion.Euler(0f, yaw, roll);
            p.GetComponent<Renderer>().sharedMaterial = GetMaterial(color, smoothness, metallic);
        }

        public static Material GetMaterial(Color color, float smoothness = 0.3f, float metallic = 0f)
        {
            string key = color.r.ToString("F2") + color.g.ToString("F2") + color.b.ToString("F2") + smoothness.ToString("F1") + metallic.ToString("F1");
            if (materials.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            // clone of the pipeline's default material: no shader lookup that a build could strip
            Material baseMat = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.defaultMaterial : null;
            if (baseMat == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit");
                if (s == null) s = Shader.Find("Sprites/Default");
                baseMat = new Material(s);
            }

            Material m = new Material(baseMat);
            m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            materials[key] = m;
            return m;
        }

        // one generous box around the whole object, so thin things like a coin are easy to point at
        private static void AddHitBox(GameObject root)
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>())
                Object.Destroy(c);

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return; // nothing to draw (model missing and no fallback built in code)

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);

            Vector3 size = b.size;
            size.x = Mathf.Max(size.x, 0.05f);
            size.y = Mathf.Max(size.y, 0.03f);
            size.z = Mathf.Max(size.z, 0.05f);

            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = b.center - root.transform.position;
            box.size = size;
        }
    }
}
