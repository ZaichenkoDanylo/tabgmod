using UnityEngine;

namespace HungerGames.Tablet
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
            var strip = new Texture2D(count, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "HungerGames.Tablet" };
            for (int i = 0; i < count; i++)
                strip.SetPixel(i, 0, new Color32(Shape.Colours[i, 0], Shape.Colours[i, 1], Shape.Colours[i, 2], 255));
            strip.Apply(false, true);
            Object.DontDestroyOnLoad(strip);
            _paint = new Material(PlainShader()) { name = "HungerGames.Tablet", mainTexture = strip };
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
            var mesh = new Mesh { name = "HungerGames.Tablet", vertices = points, uv = uv, triangles = triangles };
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

            Hide(weapon);
            Transform model = Build("Model", shape, root).transform;
            model.localPosition = origin;
            model.localRotation = turn;
            model.localScale = Vector3.one * size;
            return model;
        }

        /// <summary>A picture for the inventory, in the proportions of the game's own.</summary>
        internal static Sprite Draw(Shape shape, Sprite like)
        {
            int width = 256, height = 128;
            if (like != null && like.rect.width > 0f)
                height = Mathf.Clamp(Mathf.RoundToInt(width * like.rect.height / like.rect.width), 64, 256);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HungerGames.Tablet" };
            texture.LoadRawTextureData(Icon.Draw(new[] { shape }, new[] { new P3() }, width, height));
            texture.Apply(false, true);
            Object.DontDestroyOnLoad(texture);
            float unit = like != null && like.rect.width > 0f ? like.pixelsPerUnit * width / like.rect.width : 100f;
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), unit);
            Object.DontDestroyOnLoad(sprite);
            return sprite;
        }
    }
}
