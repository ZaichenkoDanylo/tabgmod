using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HungerGames.Weapons
{
    /// <summary>Everything that can be seen: models, colours, pictures.</summary>
    internal static class Look
    {
        private static Material _paint;

        /// <summary>One material for all models: a strip of colours, and every triangle picks one.</summary>
        internal static Material PaintBox()
        {
            if (_paint != null)
                return _paint;
            int count = (int)Paint.Count;
            var strip = new Texture2D(count, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "HungerGames.Weapons" };
            for (int i = 0; i < count; i++)
                strip.SetPixel(i, 0, new Color32(Shape.Colours[i, 0], Shape.Colours[i, 1], Shape.Colours[i, 2], 255));
            strip.Apply(false, true);
            Object.DontDestroyOnLoad(strip);
            _paint = new Material(PlainShader()) { name = "HungerGames.Weapons", mainTexture = strip };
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

        internal static Mesh MeshOf(Shape shape)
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
            var mesh = new Mesh { name = "HungerGames.Weapons", vertices = points, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Object.DontDestroyOnLoad(mesh);
            return mesh;
        }

        internal static GameObject Build(string name, Shape shape, Transform parent)
        {
            var thing = new GameObject(name) { layer = parent.gameObject.layer };
            thing.transform.SetParent(parent, false);
            thing.AddComponent<MeshFilter>().sharedMesh = MeshOf(shape);
            thing.AddComponent<MeshRenderer>().sharedMaterial = PaintBox();
            return thing;
        }

        internal static void Hide(GameObject thing)
        {
            foreach (Renderer renderer in thing.GetComponentsInChildren<Renderer>(true))
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                    renderer.enabled = false;
        }

        /// <summary>
        /// Our model in place of the weapon's own: its muzzle where shots leave the weapon, as long as from there to the right hand.
        /// Hands, sights and everything else keep working, because only what is drawn changes.
        /// </summary>
        internal static Transform Replace(GameObject weapon, Shape shape)
        {
            Transform root = weapon.transform;
            Transform muzzle = weapon.GetComponentInChildren<ShootPosition>(true).transform;
            var hand = weapon.GetComponentInChildren<RightHandPos>(true);
            var sight = weapon.GetComponentInChildren<ADS>(true);

            Vector3 at = root.InverseTransformPoint(muzzle.position);
            Vector3 forward = root.InverseTransformDirection(muzzle.forward);
            Vector3 up = sight != null ? root.InverseTransformDirection(sight.transform.up) : Vector3.up;
            Quaternion turn = Quaternion.LookRotation(forward, up);
            float size = 1f;
            if (hand != null)
            {
                float reach = Vector3.Dot(at - root.InverseTransformPoint(hand.transform.position), forward);
                if (reach > 0.05f)
                    size = Mathf.Clamp(reach / shape.Muzzle.Z, 0.5f, 2.5f);
            }
            var middle = new Vector3(shape.Muzzle.X, shape.Muzzle.Y, shape.Muzzle.Z);
            Vector3 origin = at - turn * (middle * size);

            Shape fitted = shape;
            float eye = float.NaN;
            if (sight != null)
            {
                Vector3 seen = Quaternion.Inverse(turn) * (root.InverseTransformPoint(sight.transform.position) - origin) / size;
                eye = seen.y;
                fitted = UnderSight(shape, seen.y);
            }
            Hide(weapon);
            Transform model = Build("Model", fitted, root).transform;
            model.localPosition = origin;
            model.localRotation = turn;
            model.localScale = Vector3.one * size;
            Plugin.Log.LogInfo(weapon.name + ": size " + size.ToString("0.00") + ", muzzle " + at + ", forward " + forward + ", sight at " + eye.ToString("0.000"));
            return model;
        }

        /// <summary>Presses what is above the barrel under the line of sight, and raises a bead at the front to aim with.</summary>
        private static Shape UnderSight(Shape shape, float eye)
        {
            float barrel = shape.Muzzle.Y, top = barrel;
            foreach (P3 p in shape.Points)
                top = Mathf.Max(top, p.Y);
            float room = eye - 0.012f - barrel;
            if (room <= 0.005f || eye > barrel + 0.5f)
                return shape;
            float press = top - barrel > room ? room / (top - barrel) : 1f;
            var fitted = new Shape { Muzzle = shape.Muzzle };
            foreach (P3 p in shape.Points)
                fitted.Points.Add(p.Y > barrel ? new P3(p.X, barrel + (p.Y - barrel) * press, p.Z) : p);
            fitted.Paints.AddRange(shape.Paints);
            float z = shape.Muzzle.Z - 0.03f;
            fitted.Box(-0.002f, barrel, z, 0.002f, eye - 0.001f, z + 0.006f, Paint.White);
            return fitted;
        }

        /// <summary>The weapon's own model in gold.</summary>
        internal static void Gild(GameObject weapon)
        {
            var made = new Dictionary<Material, Material>();
            foreach (Renderer renderer in weapon.GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
                    continue;
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material old = materials[i];
                    // Lenses and glass stay as they are.
                    if (old == null || !old.HasProperty("_Color") || old.renderQueue >= 2500 || old.HasProperty("_MainTex") && old.mainTexture is RenderTexture)
                        continue;
                    if (!made.TryGetValue(old, out Material gold))
                    {
                        // Dark parts take a tint badly, so the colour is lifted above white's level.
                        gold = new Material(old) { color = Color.Lerp(old.color, new Color(1f, 0.72f, 0.22f), 0.85f) * 1.25f };
                        if (gold.HasProperty("_Metallic"))
                            gold.SetFloat("_Metallic", 0.35f);
                        if (gold.HasProperty("_Glossiness"))
                            gold.SetFloat("_Glossiness", 0.6f);
                        Object.DontDestroyOnLoad(gold);
                        made[old] = gold;
                    }
                    materials[i] = gold;
                }
                renderer.sharedMaterials = materials;
            }
        }

        internal static void Trail(GameObject bullet, Color colour)
        {
            if (Arsenal.Headless)
                return;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(colour, 0f), new GradientColorKey(colour, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            foreach (BulletTrail trail in bullet.GetComponentsInChildren<BulletTrail>(true))
            {
                trail.gradient = gradient;
                trail.gradient2 = gradient;
                trail.mimicEndColorKey = false;
            }
            foreach (TrailRenderer trail in bullet.GetComponentsInChildren<TrailRenderer>(true))
                trail.colorGradient = gradient;
        }

        /// <summary>A picture for the inventory, in the proportions of the game's own.</summary>
        internal static Sprite Draw(KeyValuePair<Shape, P3>[] parts, Sprite like)
        {
            int width = 256, height = 128;
            if (like != null && like.rect.width > 0f)
                height = Mathf.Clamp(Mathf.RoundToInt(width * like.rect.height / like.rect.width), 64, 256);
            var shapes = new List<Shape>();
            var offsets = new List<P3>();
            foreach (KeyValuePair<Shape, P3> part in parts)
            {
                shapes.Add(part.Key);
                offsets.Add(part.Value);
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HungerGames.Weapons" };
            texture.LoadRawTextureData(Icon.Draw(shapes, offsets, width, height));
            texture.Apply(false, true);
            Object.DontDestroyOnLoad(texture);
            float unit = like != null && like.rect.width > 0f ? like.pixelsPerUnit * width / like.rect.width : 100f;
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), unit);
            Object.DontDestroyOnLoad(sprite);
            return sprite;
        }
    }
}
