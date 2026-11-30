using System.Collections;
using System.Collections.Generic;
using StoneRift.Core;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>
    /// A creature standing on its card: an animal built from its element (CreatureBuilder), or a real model
    /// from Resources/Models/{ModelId} when one exists. Handles idle motion, the guard pose and shield,
    /// attack poses driven by AttackFx, its sounds, and crumbling apart when destroyed.
    /// </summary>
    public sealed class CreatureView : MonoBehaviour
    {
        /// <summary>Which player this phone is, so our creatures get the friendly label colour.</summary>
        public static int LocalPlayer;

        public int InstanceId { get; private set; }
        public int Owner { get; private set; }
        public CardDefinition Def { get; private set; }
        /// <summary>Moved and tilted by the animation (position offsets, pitch, yaw).</summary>
        public Transform Model { get; private set; }
        public CreatureRig Rig { get; private set; }
        public float Height { get; private set; }
        public float Size { get; private set; }
        public CreatureAudio Audio { get; private set; }

        // Set by AttackFx while attacking; zero otherwise.
        [HideInInspector] public float AtkForward, AtkUp, AtkPitch, AtkYaw, AtkOpen, AtkGlow;
        [HideInInspector] public bool Attacking;

        Transform _body;
        float _bodyScale, _baseY;
        TextMesh _label;
        ParticleSystem _aura;
        Renderer[] _renderers;
        Color[] _baseColors;
        GameObject _ice, _ring;
        Transform _shield;
        Material _shieldLines, _shieldFill;
        float _phase, _guardMix, _ringSpin;
        bool _selected;
        Position _position = Position.Attack;
        readonly Dictionary<Transform, Quaternion> _baseRot = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<Transform, Vector3> _basePos = new Dictionary<Transform, Vector3>();

        public static Color FactionColor(Faction f) => FactionVisuals.Main(f);

        public static CreatureView Create(CardInstance card, Transform parent)
        {
            var go = new GameObject($"Creature {card.Def.NameEn}");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<CreatureView>();
            v.InstanceId = card.InstanceId;
            v.Owner = card.Owner;
            v.Def = card.Def;
            v.Build();
            return v;
        }

        /// <summary>Where breath, beams and bolts come out of, in world space.</summary>
        public Vector3 MouthWorld =>
            Rig?.Mouth != null ? Rig.Mouth.position : Model.position + Vector3.up * Height * 0.6f + transform.forward * Size * 0.4f;

        public Vector3 CenterWorld => Model.position + Vector3.up * Height * 0.5f;

        void Build()
        {
            Size = 0.07f + Def.Cost * 0.006f; // Five slots a side: a cost-6 creature still fits its slot.
            Model = new GameObject("Model").transform;
            Model.SetParent(transform, false);
            _body = new GameObject("Body").transform;
            _body.SetParent(Model, false);

            var prefab = string.IsNullOrEmpty(Def.ModelId) ? null : Resources.Load<GameObject>("Models/" + Def.ModelId);
            if (prefab != null)
            {
                Instantiate(prefab, _body);
                Rig = new CreatureRig { Root = _body, Faction = Def.Faction, GlowColor = FactionColor(Def.Faction) };
            }
            else
            {
                Rig = CreatureBuilder.Build(Def, _body);
            }

            // Scale the creature so its largest side fits the card, and stand it on the card.
            var b = LocalBounds(_body);
            float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            _bodyScale = Size / Mathf.Max(0.001f, largest);
            _body.localScale = Vector3.one * _bodyScale;
            _baseY = -b.min.y * _bodyScale + (Rig.Float ? 0.012f : 0f);
            _body.localPosition = new Vector3(0, _baseY, -b.center.z * _bodyScale);
            Height = b.size.y * _bodyScale + _baseY;

            foreach (var t in _body.GetComponentsInChildren<Transform>(true))
            {
                _baseRot[t] = t.localRotation;
                _basePos[t] = t.localPosition;
            }

            var col = gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(Size * 0.8f, Height, Size * 0.8f);
            col.center = new Vector3(0, Height * 0.5f, 0);

            _aura = FactionVisuals.AddAura(Def.Faction, Model, Height);
            BuildShield();

            _ice = Materials.Primitive(PrimitiveType.Sphere, transform, new Vector3(0, Height * 0.5f, 0),
                new Vector3(Size, Height * 1.15f, Size), Materials.Transparent(new Color(0.7f, 0.95f, 1f, 0.35f)));
            _ice.SetActive(false);
            _ring = Materials.Primitive(PrimitiveType.Cylinder, transform, new Vector3(0, 0.002f, 0),
                new Vector3(Size * 1.1f, 0.001f, Size * 1.1f), Materials.Transparent(new Color(1f, 0.9f, 0.3f, 0.6f)));
            _ring.SetActive(false);

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0, Height + 0.016f, 0);
            _label = labelGo.AddComponent<TextMesh>();
            _label.font = Fonts.Default;
            labelGo.GetComponent<MeshRenderer>().sharedMaterial = Fonts.Default.material;
            _label.fontSize = 48;
            _label.characterSize = 0.0022f;
            _label.anchor = TextAnchor.LowerCenter;
            _label.alignment = TextAlignment.Center;
            _label.richText = true;

            // Only solid lit parts get tinted (damage, death); glows keep their colour.
            _renderers = System.Array.FindAll(_body.GetComponentsInChildren<Renderer>(),
                r => r is MeshRenderer && r.sharedMaterial != null && r.sharedMaterial != Rig.Glow && r.sharedMaterial.HasProperty("_Color"));
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _baseColors[i] = _renderers[i].sharedMaterial.color;

            _phase = Random.value * 6f;
            Audio = gameObject.AddComponent<CreatureAudio>();
            Audio.Init(Def);
        }

        static Bounds LocalBounds(Transform root)
        {
            var mfs = root.GetComponentsInChildren<MeshFilter>();
            bool any = false;
            var b = new Bounds();
            foreach (var mf in mfs)
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return any ? b : new Bounds(Vector3.up * 0.5f, Vector3.one);
        }

        void BuildShield()
        {
            _shield = new GameObject("Shield").transform;
            _shield.SetParent(transform, false);
            _shield.localPosition = new Vector3(0, Height * 0.5f, 0);
            var c = FactionColor(Def.Faction);
            _shieldLines = new Material(FactionVisuals.Additive);
            if (_shieldLines.HasProperty("_TintColor")) _shieldLines.SetColor("_TintColor", c * 0.6f);
            _shieldFill = new Material(FactionVisuals.Additive) { mainTexture = null };
            if (_shieldFill.HasProperty("_TintColor")) _shieldFill.SetColor("_TintColor", c * 0.12f);
            Materials.MeshObject("Cage", ProceduralMesh.WireSphere(2), _shieldLines, _shield, Vector3.zero, Vector3.zero);
            Materials.MeshObject("Fill", ProceduralMesh.SmoothSphere(2), _shieldFill, _shield, Vector3.zero, Vector3.zero);
            _shield.localScale = Vector3.zero;
            _shield.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ state from the game

        public void Refresh(Game game)
        {
            var c = game.FindCreature(InstanceId);
            if (c == null) return;
            _position = c.Position;
            bool frozen = game.IsFrozen(c);
            _ice.SetActive(frozen);
            if (_aura != null)
            {
                var em = _aura.emission;
                em.rateOverTimeMultiplier = frozen ? 0.2f : c.Position == Position.Guard ? 0.6f : 1f;
            }
            int atk = game.EffectiveAttack(c), def = game.EffectiveDefense(c);
            // The stat that matters in the current position is bold and coloured.
            string stats = c.Position == Position.Attack
                ? $"<b><color=#ff9a5a>{atk}</color></b> / {def}"
                : $"{atk} / <b><color=#7ec8ff>{def}</color></b>";
            _label.text = ArabicShaper.Fix(Def.Name.Split('،')[0]) + "\n" + stats;
            _label.color = c.Owner == LocalPlayer ? new Color(0.85f, 1f, 0.85f) : new Color(1f, 0.85f, 0.85f);
        }

        /// <summary>Label for a creature shown outside a match (the card scanner): name and printed stats.</summary>
        public void ShowCardInfo()
        {
            _label.text = ArabicShaper.Fix(Def.Name.Split('،')[0]) + "\n" + $"<b><color=#ff9a5a>{Def.Attack}</color></b> / <color=#7ec8ff>{Def.Defense}</color>";
            _label.color = Color.white;
        }

        public void SetSelected(bool on)
        {
            _selected = on;
            _ring.SetActive(on);
        }

        /// <summary>Shows the guard pose and shield (the scanner and previews can call this directly).</summary>
        public void SetGuard(bool on) => _position = on ? Position.Guard : Position.Attack;

        public void Tint(Color c, float amount)
        {
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i]) _renderers[i].material.color = Color.Lerp(_baseColors[i], new Color(c.r, c.g, c.b, _baseColors[i].a), amount);
        }

        // ------------------------------------------------------------------ animation

        void SetRot(Transform t, Quaternion delta)
        {
            if (t != null && _baseRot.TryGetValue(t, out var b)) t.localRotation = b * delta;
        }

        void LateUpdate()
        {
            float t = Time.time + _phase;
            bool guard = _position == Position.Guard && !Attacking;
            _guardMix = Mathf.MoveTowards(_guardMix, guard ? 1f : 0f, Time.deltaTime * 4f);
            float g = _guardMix;

            // Whole body: hover for flyers, crouch in guard, attack lunges and tilts.
            float hover = Rig.Float ? Mathf.Sin(t * 1.2f) * 0.004f : 0f;
            Model.localPosition = new Vector3(0, hover + AtkUp - g * 0.004f + (_selected ? Mathf.Abs(Mathf.Sin(t * 4f)) * 0.006f : 0f), AtkForward);
            Model.localRotation = Quaternion.Euler(AtkPitch * Mathf.Rad2Deg, AtkYaw * Mathf.Rad2Deg, 0);
            _body.localScale = new Vector3(_bodyScale, _bodyScale * (1f - g * 0.12f + Mathf.Sin(t * 2f) * 0.012f), _bodyScale);

            float open = AtkOpen;
            SetRot(Rig.Head, Quaternion.Euler((-open * 0.3f + g * 0.3f) * Mathf.Rad2Deg, (Attacking || guard ? 0f : Mathf.Sin(t * 0.7f) * 0.18f) * Mathf.Rad2Deg, 0));
            SetRot(Rig.Jaw, Quaternion.Euler(open * 0.7f * Mathf.Rad2Deg, 0, 0));

            for (int i = 0; i < Rig.Tail.Count; i++)
                SetRot(Rig.Tail[i], Quaternion.Euler(0, Mathf.Sin(t * (Attacking ? 7f : 2f) - i * 0.6f) * (Attacking ? 0.25f : 0.12f) * Mathf.Rad2Deg, 0));

            bool fast = Rig.Float || Attacking;
            for (int i = 0; i < Rig.Wings.Count; i++)
            {
                float side = i == 0 ? 1f : -1f;
                float flap = (Mathf.Sin(t * (fast ? 7f : 1.4f)) * (fast ? 0.4f : 0.08f) + open * 0.5f) * (1f - g) - g * 0.9f;
                SetRot(Rig.Wings[i], Quaternion.Euler(0, 0, side * flap * Mathf.Rad2Deg));
            }

            bool striking = Attacking && AtkGlow > 1.2f;
            for (int i = 0; i < Rig.Legs.Count; i++)
                SetRot(Rig.Legs[i], Quaternion.Euler((striking ? Mathf.Sin(t * 22f + i * 1.6f) * 0.5f : Mathf.Sin(t * 1.5f + i) * 0.03f) * Mathf.Rad2Deg, 0, 0));
            for (int i = 0; i < Rig.Arms.Count; i++)
                SetRot(Rig.Arms[i], Quaternion.Euler(ArmSwing * Mathf.Rad2Deg, 0, 0));

            _ringSpin += Time.deltaTime * (Attacking ? 4f : 1f);
            for (int i = 0; i < Rig.Rings.Count; i++)
                SetRot(Rig.Rings[i], Quaternion.Euler(0, 0, _ringSpin * (0.4f + i * 0.25f) * Mathf.Rad2Deg));

            for (int i = 0; i < Rig.Coil.Count; i++)
                if (_basePos.TryGetValue(Rig.Coil[i], out var p)) Rig.Coil[i].localPosition = p + Vector3.up * Mathf.Sin(t * 2f - i * 0.5f) * 0.03f;

            foreach (var lr in Rig.Tentacles)
            {
                if (!lr) continue;
                float seed = lr.transform.localPosition.x * 7f + lr.transform.localPosition.z * 3f;
                for (int k = 0; k < lr.positionCount; k++)
                    lr.SetPosition(k, new Vector3(Mathf.Sin(t * (Attacking ? 7f : 2.5f) + k * 0.5f + seed) * 0.06f * k / 10f, -k * 0.09f, 0));
                lr.widthMultiplier = 0.02f * _body.lossyScale.x;
            }

            if (Rig.Glow != null)
            {
                float k = 1f + AtkGlow * 0.6f + Mathf.Sin(t * 3f) * 0.08f;
                Rig.Glow.color = new Color(Mathf.Min(1f, Rig.GlowColor.r * k), Mathf.Min(1f, Rig.GlowColor.g * k), Mathf.Min(1f, Rig.GlowColor.b * k));
            }

            // Shield grows in and turns slowly while guarding.
            if (g > 0.01f)
            {
                if (!_shield.gameObject.activeSelf) _shield.gameObject.SetActive(true);
                float r = Mathf.Max(Size, Height) * 0.62f;
                _shield.localScale = Vector3.one * r * g * (1f + Mathf.Sin(t * 3f) * 0.02f);
                _shield.Rotate(Vector3.up, 20f * Time.deltaTime, Space.Self);
            }
            else if (_shield.gameObject.activeSelf) _shield.gameObject.SetActive(false);

            var cam = Camera.main;
            if (cam != null && _label != null)
                _label.transform.rotation = Quaternion.LookRotation(_label.transform.position - cam.transform.position, cam.transform.up);
        }

        /// <summary>Gorilla-style arms: raised high while charging, slammed down on the strike.</summary>
        [HideInInspector] public float ArmSwing;

        // ------------------------------------------------------------------ destruction

        /// <summary>Breaks into its chunks, which fall and fade. Destroys this object at the end.</summary>
        public IEnumerator Crumble()
        {
            Attacking = false;
            if (_aura) _aura.Stop();
            _label.gameObject.SetActive(false);
            _shield.gameObject.SetActive(false);
            var pieces = new List<(Transform t, Vector3 v, Vector3 spin)>();
            foreach (var r in _body.GetComponentsInChildren<MeshRenderer>())
            {
                var tr = r.transform;
                var away = (tr.position - CenterWorld).normalized;
                if (away.sqrMagnitude < 0.01f) away = Random.onUnitSphere;
                pieces.Add((tr, (away + Vector3.up * 0.6f) * Random.Range(0.15f, 0.4f) * transform.lossyScale.x, Random.insideUnitSphere * 540f));
            }
            Tint(Color.black, 0.5f);
            float t0 = Time.time;
            while (Time.time - t0 < 0.9f)
            {
                float k = (Time.time - t0) / 0.9f;
                for (int i = 0; i < pieces.Count; i++)
                {
                    var p = pieces[i];
                    if (!p.t) continue;
                    var v = p.v + Vector3.down * 0.6f * transform.lossyScale.x * Time.deltaTime;
                    pieces[i] = (p.t, v, p.spin);
                    p.t.position += v * Time.deltaTime;
                    p.t.Rotate(p.spin * Time.deltaTime);
                    p.t.localScale *= 1f - Time.deltaTime * 1.4f * k;
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }

    public static class Fonts
    {
        static Font _default;
        static Font _regular;
        /// <summary>Noto Kufi Arabic (SIL Open Font License), the font of the printed cards; it has Arabic and Latin letters.</summary>
        public static Font Default => _default ? _default : _default = Resources.Load<Font>("Fonts/KufiSemiBold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        public static Font Regular => _regular ? _regular : _regular = Resources.Load<Font>("Fonts/KufiRegular") ?? Default;
    }
}
