using UnityEngine;

namespace HungerGames.Client
{
    /// <summary>Snow that falls around the player's camera. Roofs and floors stop it.</summary>
    internal sealed class Snowfall
    {
        private readonly GameObject _object;
        private readonly Texture2D _flake;
        private readonly Material _material;
        private Camera _camera;

        internal Snowfall(Transform parent, float amount, Shader shader)
        {
            const int size = 32;
            _flake = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Flake" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.25f, 1f, r))));
                }
            _flake.SetPixels32(pixels);
            _flake.Apply(true, true);
            _material = new Material(shader) { name = "Flake", mainTexture = _flake, renderQueue = 3100 };

            _object = new GameObject("Snowfall");
            // It must not start before it is set up.
            _object.SetActive(false);
            _object.transform.SetParent(parent, false);
            // The box lies flat above the camera, and its flakes leave it downwards.
            _object.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var snow = _object.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = snow.main;
            main.loop = true;
            main.prewarm = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 11f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.3f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.1f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.maxParticles = Mathf.RoundToInt(2600 * amount);

            ParticleSystem.EmissionModule emission = snow.emission;
            emission.rateOverTime = 230f * amount;

            ParticleSystem.ShapeModule shape = snow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 44f, 1f);

            ParticleSystem.NoiseModule noise = snow.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.25f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            ParticleSystem.CollisionModule collision = snow.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.voxelSize = 0.4f;
            collision.lifetimeLoss = 1f;
            collision.collidesWith = LayerMask.GetMask("Map", "Terrain");

            var renderer = _object.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Update()
        {
            if (_object == null)
                return;
            if (_camera == null || !_camera.isActiveAndEnabled)
                _camera = Camera.main;
            if (_camera == null)
                return;
            _object.transform.position = _camera.transform.position + Vector3.up * 13f;
            if (!_object.activeSelf)
            {
                _object.SetActive(true);
                _object.GetComponent<ParticleSystem>().Play();
            }
        }

        internal void Destroy()
        {
            // The object goes with the arena.
            Object.Destroy(_material);
            Object.Destroy(_flake);
        }
    }
}
