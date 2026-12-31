using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>The game's own explosion with a flash of our colour. It hurts and throws the shooter too, as it should.</summary>
    internal sealed class Blast : MonoBehaviour
    {
        private const float Lasts = 0.3f;
        private float _age, _radius;
        private Transform _flash;

        internal static GameObject Prefab(Transform shelf, string name, float radius, float damage, float push, Color colour)
        {
            var blast = new GameObject(name);
            blast.transform.SetParent(shelf, false);
            var explosion = blast.AddComponent<Explosion>();
            explosion.auto = true;
            explosion.checkForOwner = true;
            explosion.radius = radius;
            explosion.damage = damage;
            explosion.force = 0f;
            explosion.unscalingForce = push;
            explosion.knockDownMultiplier = Mathf.Clamp(damage / 60f, 0.1f, 0.8f);
            var light = blast.AddComponent<Light>();
            light.color = colour;
            light.range = radius * 3f;
            light.intensity = 2.5f;
            blast.AddComponent<Blast>();
            return blast;
        }

        private void Start()
        {
            _radius = GetComponent<Explosion>().radius;
            if (Arsenal.Headless)
                return;
            Sounds.Boom(transform.position, _radius);
            _flash = new GameObject("Flash").transform;
            _flash.SetParent(transform, false);
            _flash.localScale = Vector3.zero;
            _flash.gameObject.AddComponent<MeshFilter>().sharedMesh = Ball();
            Color colour = GetComponent<Light>().color;
            colour.a = 0.45f;
            _flash.gameObject.AddComponent<MeshRenderer>().material = Glow();
            _flash.GetComponent<MeshRenderer>().material.color = colour;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_flash != null)
                _flash.localScale = Vector3.one * (_radius * 1.6f * Mathf.Sin(Mathf.Clamp01(_age / Lasts) * Mathf.PI));
            if (_age > Lasts)
                Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_flash != null)
                Destroy(_flash.GetComponent<MeshRenderer>().material);
        }

        private static Mesh _ball;
        private static Material _glow;

        internal static Mesh Ball()
        {
            if (_ball == null)
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _ball = sphere.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(sphere);
            }
            return _ball;
        }

        internal static Material Glow()
        {
            if (_glow == null)
            {
                _glow = new Material(Shader.Find("Sprites/Default") ?? Look.PaintBox().shader) { renderQueue = 3000 };
                DontDestroyOnLoad(_glow);
            }
            return _glow;
        }
    }
}
