using UnityEngine;

namespace HungerGames.Vehicles
{
    /// <summary>Everything that can be seen: colours, meshes, a flash, texts.</summary>
    internal static class Look
    {
        private static Material _paint;

        /// <summary>One material for all models: a strip of colours, and every triangle picks one.</summary>
        internal static Material PaintBox()
        {
            if (_paint != null)
                return _paint;
            int count = (int)Paint.Count;
            var strip = new Texture2D(count, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "HungerGames.Vehicles" };
            for (int i = 0; i < count; i++)
                strip.SetPixel(i, 0, new Color32(Shape.Colours[i, 0], Shape.Colours[i, 1], Shape.Colours[i, 2], 255));
            strip.Apply(false, true);
            Object.DontDestroyOnLoad(strip);
            _paint = new Material(PlainShader()) { name = "HungerGames.Vehicles", mainTexture = strip };
            if (_paint.HasProperty("_Glossiness"))
                _paint.SetFloat("_Glossiness", 0.25f);
            Object.DontDestroyOnLoad(_paint);
            return _paint;
        }

        /// <summary>The shader of the engine's own cube, which the arena has shown to work in the game.</summary>
        private static Shader PlainShader()
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material material = cube.GetComponent<MeshRenderer>().sharedMaterial;
            Shader own = material != null ? material.shader : null;
            Object.Destroy(cube);
            if (own != null && own.isSupported && own.name != "Hidden/InternalErrorShader")
                return own;
            return Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Sprites/Default");
        }

        private static readonly System.Collections.Generic.Dictionary<string, Mesh> Meshes = new System.Collections.Generic.Dictionary<string, Mesh>();

        /// <summary>The model's mesh is made once and used by all.</summary>
        internal static Transform Build(string name, System.Func<Shape> shape, Transform parent, Vector3 at = default(Vector3))
        {
            var thing = new GameObject("HG_" + name) { layer = parent != null ? parent.gameObject.layer : 0 };
            thing.transform.SetParent(parent, false);
            thing.transform.localPosition = at;
            if (!Meshes.TryGetValue(name, out Mesh mesh) || mesh == null)
                Meshes[name] = mesh = MeshOf(name, shape());
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            thing.AddComponent<MeshRenderer>().sharedMaterial = PaintBox();
            return thing.transform;
        }

        private static Mesh MeshOf(string name, Shape shape)
        {
            var points = new Vector3[shape.Points.Count];
            var uv = new Vector2[points.Length];
            var triangles = new int[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                P3 p = shape.Points[i];
                points[i] = new Vector3(p.X, p.Y, p.Z);
                uv[i] = new Vector2(((int)shape.Paints[i / 3] + 0.5f) / (int)Paint.Count, 0.5f);
                triangles[i] = i;
            }
            var mesh = new Mesh { name = "HungerGames." + name, vertices = points, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Object.DontDestroyOnLoad(mesh);
            return mesh;
        }
    }

    /// <summary>A ball of light that swells and is gone.</summary>
    internal sealed class Flash : MonoBehaviour
    {
        private const float Lasts = 0.5f;
        private float _age, _radius;

        internal static void Show(Vector3 at, float radius, Color colour)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                return;
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ball.GetComponent<Collider>());
            ball.name = "HG_Flash";
            ball.transform.position = at;
            ball.transform.localScale = Vector3.zero;
            ball.GetComponent<MeshRenderer>().material = new Material(shader) { color = colour, renderQueue = 3000 };
            ball.AddComponent<Flash>()._radius = radius;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            transform.localScale = Vector3.one * (2f * _radius * Mathf.Sin(Mathf.Clamp01(_age / Lasts) * Mathf.PI));
            if (_age > Lasts)
                Destroy(gameObject);
        }

        private void OnDestroy() => Destroy(GetComponent<MeshRenderer>().material);
    }

    internal static class Pen
    {
        private static GUIStyle _style;

        internal static void Box(Rect where, Color colour)
        {
            Color before = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(where, Texture2D.whiteTexture);
            GUI.color = before;
        }

        /// <summary>Readable on anything. Sizes are for a screen 1080 high.</summary>
        internal static void Text(string text, Vector2 middle, int size, Color colour)
        {
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { wordWrap = false, richText = false, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float scale = Screen.height / 1080f;
            _style.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * scale));
            var where = new Rect(middle.x - Screen.width * 0.4f, middle.y - size * scale, Screen.width * 0.8f, size * scale * 2f);
            _style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(where.x + 2f * scale, where.y + 2f * scale, where.width, where.height), text, _style);
            _style.normal.textColor = colour;
            GUI.Label(where, text, _style);
        }

        internal static void Text(string text, float height, int size, Color colour) => Text(text, new Vector2(Screen.width * 0.5f, Screen.height * height), size, colour);
    }
}
