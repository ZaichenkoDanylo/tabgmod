using System;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>A jar of glass, as wide as the tubes before the start of the Hunger Games. Every player's game builds the same one, so nobody gets in either.</summary>
    internal sealed class Jar : MonoBehaviour
    {
        private const float Width = 1.25f, High = 3.4f, Thick = 0.3f;
        private const int Sides = 12;
        private static Mesh _glass, _lid;
        private static Material _clear;
        private float _openAt;

        internal static void Put(Vector3 floor, float seconds)
        {
            if (Item.Headless)
                return;
            var root = new GameObject("HG_Jar") { layer = Mathf.Max(0, LayerMask.NameToLayer("Map")) };
            root.transform.position = floor;
            root.AddComponent<Jar>()._openAt = Time.time + seconds;
            float half = (Width + Thick) * Mathf.Tan(Mathf.PI / Sides) + 0.02f;
            for (int i = 0; i < Sides; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 360f * i / Sides, 0f);
                Wall(root, turn * new Vector3(0f, High / 2f, Width + Thick / 2f), turn, new Vector3(half * 2f, High + 0.6f, Thick));
            }
            float across = (Width + Thick) * 2f;
            Wall(root, new Vector3(0f, -0.25f, 0f), Quaternion.identity, new Vector3(across, 0.6f, across));
            Wall(root, new Vector3(0f, High + 0.25f, 0f), Quaternion.identity, new Vector3(across, 0.5f, across));
            // The walls hold even if it can't be drawn.
            try
            {
                Draw(root);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("The jar can't be seen: " + e.Message);
            }
            Noises.Glass(floor + Vector3.up);
        }

        private static void Wall(GameObject root, Vector3 at, Quaternion turn, Vector3 size)
        {
            var wall = new GameObject("Wall") { layer = root.layer };
            wall.transform.SetParent(root.transform, false);
            wall.transform.localPosition = at;
            wall.transform.localRotation = turn;
            wall.AddComponent<BoxCollider>().size = size;
        }

        private static void Draw(GameObject root)
        {
            if (_lid == null)
            {
                _lid = Look.MeshOf(JarModels.Lid(Width, High));
                _glass = Look.MeshOf(JarModels.Glass(Width, High));
            }
            if (_clear == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    _clear = new Material(shader) { color = new Color(0.65f, 0.88f, 1f, 0.2f), renderQueue = 3000 };
                    DontDestroyOnLoad(_clear);
                }
            }
            Part(root, "Lid", _lid, Look.PaintBox());
            if (_clear != null)
                Part(root, "Glass", _glass, _clear);
        }

        private static void Part(GameObject root, string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name) { layer = root.layer };
            part.transform.SetParent(root.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
            if (Time.time < _openAt)
                return;
            Flash.Show(transform.position + Vector3.up * 1.5f, 1.8f, new Color(0.7f, 0.9f, 1f, 0.35f));
            Noises.Glass(transform.position + Vector3.up);
            Destroy(gameObject);
        }
    }

    public static class JarModels
    {
        /// <summary>A screw lid and the thick bottom of the glass.</summary>
        public static Shape Lid(float width, float high)
        {
            var s = new Shape();
            s.Tube(new P3(0f, high, 0f), new P3(0f, high + 0.28f, 0f), width + 0.06f, width + 0.06f, Paint.Red, 24);
            s.Tube(new P3(0f, high + 0.28f, 0f), new P3(0f, high + 0.36f, 0f), width + 0.06f, width - 0.08f, Paint.Red, 24);
            s.Tube(new P3(0f, high - 0.10f, 0f), new P3(0f, high, 0f), width + 0.10f, width + 0.10f, Paint.White, 24);
            s.Tube(new P3(0f, -0.10f, 0f), new P3(0f, 0.045f, 0f), width + 0.04f, width + 0.04f, Paint.Cyan, 24);
            return s;
        }

        /// <summary>Straight walls that narrow under the lid. Without ends, or the glass would be milky from above.</summary>
        public static Shape Glass(float width, float high)
        {
            var s = new Shape();
            const int sides = 24;
            var rings = new[] { new[] { 0.045f, width }, new[] { high - 0.35f, width }, new[] { high - 0.10f, width - 0.10f } };
            for (int k = 0; k + 1 < rings.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    P3 a = On(rings[k], i, sides), b = On(rings[k], i + 1, sides), c = On(rings[k + 1], i + 1, sides), d = On(rings[k + 1], i, sides);
                    foreach (P3 p in new[] { a, d, c, a, c, b })
                        s.Points.Add(p);
                    s.Paints.Add(Paint.White);
                    s.Paints.Add(Paint.White);
                }
            return s;
        }

        private static P3 On(float[] ring, int i, int sides)
        {
            double a = 2 * Math.PI * i / sides;
            return new P3((float)Math.Sin(a) * ring[1], ring[0], (float)Math.Cos(a) * ring[1]);
        }
    }
}
