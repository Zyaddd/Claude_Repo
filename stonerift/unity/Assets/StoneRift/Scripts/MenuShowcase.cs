using StoneRift.Core;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>
    /// The main menu's centrepiece: the lead creature of the chosen deck standing on a floating rock over a
    /// glowing rift, slowly turning. It is a small scene far below the arena, filmed by its own camera into a
    /// texture that the menu draws behind its buttons.
    /// </summary>
    public sealed class MenuShowcase : MonoBehaviour
    {
        static readonly Vector3 Origin = new Vector3(0, -200, 0);
        /// <summary>The showcase lives on its own layer: only its camera sees it, and the AR camera never does.</summary>
        public const int Layer = 30;

        Camera _cam;
        RenderTexture _rt;
        Transform _turntable;
        CreatureView _creature;
        string _shownId;
        Light _rim;

        public Texture Texture => _rt;

        public static MenuShowcase Create()
        {
            var go = new GameObject("Menu showcase");
            go.transform.position = Origin;
            return go.AddComponent<MenuShowcase>();
        }

        void Awake()
        {
            _turntable = new GameObject("Turntable").transform;
            _turntable.SetParent(transform, false);

            // Floating rock with a glowing crack around it.
            var rock = Materials.MeshObject("Rock", ProceduralMesh.Rock(0.11f, new Vector3(1.25f, 0.42f, 1.1f), 0.22f, new System.Random(7), 2),
                Materials.Lit(new Color(0.24f, 0.2f, 0.19f)), _turntable, new Vector3(0, -0.03f, 0), Vector3.zero);
            rock.name = "Rock";
            Materials.MeshObject("Rift", ProceduralMesh.FlatRing(0.82f), Materials.Unlit(new Color(1f, 0.62f, 0.2f)),
                transform, new Vector3(0, -0.045f, 0), Vector3.zero, Vector3.one * 0.2f);

            var camGo = new GameObject("Showcase camera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0, 0.1f, -0.36f);
            camGo.transform.localRotation = Quaternion.Euler(10f, 0, 0);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0, 0, 0, 0);
            _cam.fieldOfView = 34f;
            _cam.nearClipPlane = 0.02f;
            _cam.farClipPlane = 3f;
            _cam.depth = -10;
            _cam.cullingMask = 1 << Layer;

            _rim = new GameObject("Rim light").AddComponent<Light>();
            _rim.transform.SetParent(transform, false);
            _rim.transform.localPosition = new Vector3(0.15f, 0.25f, 0.25f);
            _rim.type = LightType.Point;
            _rim.range = 1.2f;
            _rim.intensity = 2.2f;
            _rim.color = UiSkin.Gold2;
            _rim.cullingMask = 1 << Layer;
            SetLayer(transform);
            enabled = false;
        }

        /// <summary>Shows <paramref name="def"/>; does nothing if it is already shown.</summary>
        public void Show(CardDefinition def)
        {
            enabled = true;
            if (def == null || def.Id == _shownId) return;
            _shownId = def.Id;
            if (_creature) Destroy(_creature.gameObject);
            _creature = CreatureView.Create(new CardInstance { InstanceId = -1, Def = def, Owner = 0 }, _turntable);
            _creature.transform.localPosition = new Vector3(0, 0.005f, 0);
            _creature.transform.localScale = Vector3.one * (0.2f / Mathf.Max(0.05f, _creature.Size));
            var label = _creature.transform.Find("Label");
            if (label) label.gameObject.SetActive(false);
            if (_creature.Audio) _creature.Audio.enabled = false;
            _rim.color = Color.Lerp(UiSkin.Gold2, UiSkin.FactionColor(def.Faction), 0.5f);
            SetLayer(transform);
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            foreach (Transform c in t) SetLayer(c);
        }

        void OnEnable()
        {
            if (_cam) _cam.enabled = true;
        }

        void OnDisable()
        {
            if (_cam) _cam.enabled = false;
        }

        public void Hide() => enabled = false;

        void Update()
        {
            int w = Mathf.Max(256, Screen.width), h = Mathf.Max(256, Screen.height / 2);
            if (_rt == null || _rt.width != w || _rt.height != h)
            {
                if (_rt) _rt.Release();
                _rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
                _cam.targetTexture = _rt;
                _cam.aspect = w / (float)h;
            }
            _turntable.localRotation = Quaternion.Euler(0, Time.time * 14f + 200f, 0);
            _turntable.localPosition = new Vector3(0, Mathf.Sin(Time.time * 0.9f) * 0.006f, 0);
        }
    }
}
