using System;
using System.Collections;
using StoneRift.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace StoneRift.App
{
    /// <summary>A full-screen colour flash, drawn by the HUD (lightning, impacts).</summary>
    public static class ScreenFx
    {
        public static Color Color = Color.white;
        public static float Alpha;
        public static void Flash(Color c, float alpha) { Color = c; Alpha = Mathf.Max(Alpha, alpha); }
    }

    /// <summary>
    /// The attack: the creature turns to its target, gathers power, strikes with its faction's attack
    /// (fire breath, water jet, chain lightning, crystal spikes or a gravity well), and the hit lands with
    /// bursts, shockwaves, a flash and a short slow-motion beat.
    /// Distances are in the web preview's units and converted with the creature's size.
    /// </summary>
    public static class AttackFx
    {
        const float ChargeEnd = 0.7f, StrikeEnd = 1.15f, SettleEnd = 1.7f, Total = 2.4f;

        public static IEnumerator Perform(MonoBehaviour host, CreatureView attacker, Vector3 targetWorld, CreatureView target)
        {
            var f = attacker.Def.Faction;
            Color c = FactionVisuals.Main(f);
            float u = attacker.Size * attacker.transform.lossyScale.x / 2.5f; // One preview unit in metres.
            var tr = attacker.transform;
            var startRot = tr.localRotation;
            var flat = targetWorld - tr.position;
            flat.y = 0;
            var faceTarget = flat.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flat.normalized, Vector3.up) : tr.rotation;
            var startWorldRot = tr.rotation;

            attacker.Attacking = true;
            attacker.Audio?.PlayAttack();
            SynthAudio.PlayAt(SynthAudio.FxCharge(f), attacker.CenterWorld, 0.8f);
            host.StartCoroutine(ChargeFx(attacker, c, u));

            bool struck = false, hit = false;
            float t = 0f;
            while (t < Total)
            {
                t += Time.deltaTime;
                tr.rotation = Quaternion.Slerp(startWorldRot, faceTarget, Mathf.SmoothStep(0, 1, Mathf.Min(1, t / 0.25f)) * (t < SettleEnd ? 1f : 1f - Mathf.Min(1, (t - SettleEnd) / 0.5f)));
                Pose(attacker, t, u);
                if (!struck && t >= ChargeEnd)
                {
                    struck = true;
                    SynthAudio.PlayAt(SynthAudio.FxStrike(f), attacker.CenterWorld, 0.9f);
                    host.StartCoroutine(StrikeFx(host, f, attacker.MouthWorld, targetWorld, c, u));
                }
                if (!hit && t >= StrikeEnd)
                {
                    hit = true;
                    SynthAudio.PlayAt(SynthAudio.FxImpact(), targetWorld, 1f);
                    Impact(host, f, targetWorld, c, u, target);
                    Time.timeScale = 0.2f;
                    yield return new WaitForSecondsRealtime(0.1f);
                    Time.timeScale = 1f;
                }
                yield return null;
            }
            attacker.AtkForward = attacker.AtkUp = attacker.AtkPitch = attacker.AtkYaw = attacker.AtkOpen = attacker.AtkGlow = attacker.ArmSwing = 0f;
            attacker.Attacking = false;
            tr.localRotation = startRot;
        }

        /// <summary>How the body moves, per creature style (same curves as the preview).</summary>
        static void Pose(CreatureView a, float t, float u)
        {
            float ch = Mathf.Min(1, t / ChargeEnd);
            float st = t < ChargeEnd ? 0 : t < StrikeEnd ? (t - ChargeEnd) / (StrikeEnd - ChargeEnd) : 1;
            float back = t < SettleEnd ? 0 : Mathf.Min(1, (t - SettleEnd) / (Total - SettleEnd));
            float E(float x) => x * x * (3 - 2 * x);
            float fwd = 0, up = 0, pitch = 0, yaw = 0, arms = 0;
            switch (a.Rig.Style)
            {
                case "rear":
                    pitch = -0.45f * E(ch) * (1 - st) + 0.18f * Mathf.Sin(st * Mathf.PI);
                    fwd = 0.5f * E(st) * (1 - back);
                    up = 0.15f * E(ch) * (1 - st);
                    break;
                case "leap":
                    fwd = t < ChargeEnd ? -0.2f * E(ch) : 1.6f * E(st) * (1 - back);
                    up = t < ChargeEnd ? 0 : Mathf.Sin(st * Mathf.PI) * 0.9f * (1 - back);
                    break;
                case "slam":
                    pitch = -0.15f * E(ch) + 0.3f * Mathf.Sin(st * Mathf.PI);
                    up = 0.25f * E(ch) * (1 - st);
                    arms = -2.3f * E(ch) * (1 - st) + 0.4f * Mathf.Sin(st * Mathf.PI);
                    break;
                case "dive":
                    up = 0.7f * E(ch) * (1 - st) - 0.15f * Mathf.Sin(st * Mathf.PI);
                    fwd = 1.3f * E(st) * (1 - back);
                    pitch = 0.35f * Mathf.Sin(st * Mathf.PI);
                    break;
                case "strike":
                    fwd = -0.25f * E(ch) + 1.2f * Mathf.Sin(st * Mathf.PI * 0.9f) * (1 - back);
                    up = 0.2f * E(ch);
                    break;
                case "spin":
                    yaw = ch * ch * 12f + st * 4f;
                    fwd = 1.4f * E(st) * (1 - back);
                    break;
                default: // charge
                    fwd = t < ChargeEnd ? -0.35f * E(ch) : (1.9f * E(st) - 0.35f * (1 - st)) * (1 - back);
                    break;
            }
            a.AtkForward = fwd * u;
            a.AtkUp = up * u;
            a.AtkPitch = pitch;
            a.AtkYaw = yaw;
            a.ArmSwing = arms;
            a.AtkOpen = t < ChargeEnd ? ch * 0.6f : t < 1.3f ? 1f : Mathf.Max(0, 1 - (t - 1.3f) / 0.4f);
            a.AtkGlow = t < ChargeEnd ? ch * 1.2f : t < 1.4f ? 1.6f : 0f;
        }

        // ------------------------------------------------------------------ helpers

        static Material Additive(Color c, float strength = 0.6f)
        {
            var m = new Material(FactionVisuals.Additive);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(c.r * strength, c.g * strength, c.b * strength, 1));
            return m;
        }

        static IEnumerator Over(float seconds, Action<float> step)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                step(t / seconds);
                yield return null;
            }
            step(1f);
        }

        static Transform Glow(Vector3 at, Color c, float size)
        {
            var g = FactionVisuals.Glow(null, Vector3.zero, c, size);
            g.position = at;
            return g;
        }

        static ParticleSystem Particles(Vector3 at, Color a, Color b, float size, float life, int max)
        {
            var go = new GameObject("Fx Particles");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = life;
            main.startSize = size;
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission;
            em.rateOverTime = 0;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = grad;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = FactionVisuals.Additive;
            return ps;
        }

        static IEnumerator Shockwave(Vector3 at, Color c, float radius, float life)
        {
            var go = Materials.MeshObject("Shockwave", ProceduralMesh.FlatRing(0.9f), Additive(c, 0.9f), null, at + Vector3.up * 0.002f, Vector3.zero);
            var mat = go.GetComponent<MeshRenderer>().sharedMaterial;
            yield return Over(life, k =>
            {
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, k) * radius;
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c * 0.9f * (1 - k));
            });
            UnityEngine.Object.Destroy(go);
        }

        // ------------------------------------------------------------------ phases

        static IEnumerator ChargeFx(CreatureView a, Color c, float u)
        {
            var core = Glow(a.MouthWorld, c, 0.2f * u);
            var ps = Particles(a.MouthWorld, c, Color.white, 0.12f * u, 0.5f, 120);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.2f * u;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.radial = new ParticleSystem.MinMaxCurve(-2.4f * u);
            var em = ps.emission;
            em.rateOverTime = 120;
            ps.Play();
            a.StartCoroutine(Shockwave(a.transform.position, c, 2.2f * u, 0.7f));
            yield return Over(ChargeEnd, k =>
            {
                if (!core || !a) return;
                core.position = a.MouthWorld;
                ps.transform.position = a.MouthWorld;
                core.localScale = Vector3.one * (0.2f + k * 1.6f) * u;
            });
            if (ps) ps.Stop();
            if (core) UnityEngine.Object.Destroy(core.gameObject);
        }

        static IEnumerator StrikeFx(MonoBehaviour host, Faction f, Vector3 from, Vector3 to, Color c, float u)
        {
            var dir = to - from;
            float len = dir.magnitude;
            var n = dir / Mathf.Max(0.0001f, len);
            switch (f)
            {
                case Faction.Magma:
                {
                    host.StartCoroutine(Beam(from, n, len, 0.1f * u, 0.7f * u, new Color(1f, 0.48f, 0.16f), 0.6f, 0.9f));
                    host.StartCoroutine(Beam(from, n, len, 0.04f * u, 0.3f * u, new Color(1f, 0.89f, 0.63f), 0.6f, 1f));
                    var fire = Particles(from, new Color(1f, 0.42f, 0.1f), new Color(1f, 0.88f, 0.5f), 0.35f * u, 0.45f, 300);
                    fire.transform.rotation = Quaternion.LookRotation(n);
                    var main = fire.main;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(len / 0.45f * 0.8f, len / 0.45f * 1.2f);
                    var sol = fire.sizeOverLifetime;
                    sol.enabled = true;
                    sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 3f));
                    var shape = fire.shape;
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle = 9f;
                    shape.radius = 0.05f * u;
                    var em = fire.emission;
                    em.rateOverTime = 450;
                    fire.Play();
                    yield return new WaitForSeconds(0.45f);
                    if (fire) fire.Stop();
                    break;
                }
                case Faction.Tide:
                {
                    host.StartCoroutine(Beam(from, n, len, 0.16f * u, 0.28f * u, new Color(0.5f, 0.86f, 1f), 0.55f, 0.8f));
                    var drops = Particles(from, new Color(0.62f, 0.9f, 1f), Color.white, 0.22f * u, 0.4f, 200);
                    drops.transform.rotation = Quaternion.LookRotation(n);
                    var main = drops.main;
                    main.startSpeed = len / 0.4f;
                    var vel = drops.velocityOverLifetime;
                    vel.enabled = true;
                    vel.space = ParticleSystemSimulationSpace.Local;
                    vel.orbitalZ = new ParticleSystem.MinMaxCurve(18f);
                    var shape = drops.shape;
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = 0.18f * u;
                    var em = drops.emission;
                    em.rateOverTime = 300;
                    drops.Play();
                    yield return new WaitForSeconds(0.4f);
                    if (drops) drops.Stop();
                    break;
                }
                case Faction.Volt:
                    for (int i = 0; i < 9; i++)
                    {
                        var src = from + new Vector3(0, (Random.value - 0.2f) * 0.4f, (Random.value - 0.5f) * 0.8f) * u * (i % 2);
                        var bolt = Lightning(src, to + Random.insideUnitSphere * 0.3f * u, c, (0.045f + Random.value * 0.03f) * u);
                        ScreenFx.Flash(new Color(1f, 0.98f, 0.88f), 0.45f);
                        yield return new WaitForSeconds(0.055f);
                        UnityEngine.Object.Destroy(bolt, 0.06f);
                    }
                    break;
                case Faction.Crystal:
                    for (int i = 0; i < 8; i++)
                    {
                        float k = (i + 1) / 8f;
                        var p = Vector3.Lerp(from, to, k);
                        p.y = Mathf.Min(from.y, to.y) - 0.25f * u;
                        host.StartCoroutine(Spike(p, (0.14f + k * 0.14f) * u, (0.5f + k * 1.1f) * u, i % 2 == 0 ? new Color(0.95f, 0.89f, 1f) : new Color(0.79f, 0.64f, 1f)));
                        yield return new WaitForSeconds(0.05f);
                    }
                    break;
                default: // Gravity: a well opens on the target and swallows light
                {
                    var hole = Materials.MeshObject("Gravity Well", ProceduralMesh.SmoothSphere(2), Materials.Unlit(Color.black), null, to, Vector3.zero);
                    var rim = Glow(to, c, 1.2f * u);
                    var pull = Particles(to, c, Color.white, 0.1f * u, 0.5f, 150);
                    var shape = pull.shape;
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = 2f * u;
                    var vel = pull.velocityOverLifetime;
                    vel.enabled = true;
                    vel.radial = new ParticleSystem.MinMaxCurve(-4f * u);
                    vel.orbitalY = new ParticleSystem.MinMaxCurve(6f);
                    var em = pull.emission;
                    em.rateOverTime = 260;
                    pull.Play();
                    yield return Over(0.5f, k =>
                    {
                        hole.transform.localScale = Vector3.one * (0.2f + k * 1.3f) * 0.4f * u;
                        rim.localScale = Vector3.one * (1f + k * 2.6f) * u;
                    });
                    if (pull) pull.Stop();
                    UnityEngine.Object.Destroy(hole);
                    UnityEngine.Object.Destroy(rim.gameObject);
                    break;
                }
            }
        }

        static IEnumerator Beam(Vector3 from, Vector3 dir, float len, float r0, float r1, Color c, float life, float strength)
        {
            var m = Additive(c, strength);
            var go = Materials.MeshObject("Beam", ProceduralMesh.Tube(r0, r1), m, null, from, Vector3.zero);
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
            yield return Over(life, k =>
            {
                float l = len * Mathf.Min(1, k * 3f);
                go.transform.localScale = new Vector3(1 + Mathf.Sin(k * 40) * 0.08f, l, 1 + Mathf.Cos(k * 37) * 0.08f);
                if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c * strength * (k < 0.7f ? 1f : (1 - k) / 0.3f));
            });
            UnityEngine.Object.Destroy(go);
        }

        static GameObject Lightning(Vector3 a, Vector3 b, Color c, float width)
        {
            var go = new GameObject("Lightning");
            var lr = go.AddComponent<LineRenderer>();
            const int points = 11;
            lr.positionCount = points;
            var side = Vector3.Cross((b - a).normalized, Vector3.up);
            float jag = (b - a).magnitude * 0.08f;
            for (int i = 0; i < points; i++)
            {
                var p = Vector3.Lerp(a, b, i / (points - 1f));
                if (i > 0 && i < points - 1) p += side * Random.Range(-jag, jag) + Vector3.up * Random.Range(-jag, jag);
                lr.SetPosition(i, p);
            }
            lr.widthMultiplier = width;
            lr.sharedMaterial = FactionVisuals.Additive;
            lr.startColor = Color.white;
            lr.endColor = c;
            Glow((a + b) / 2, c, width * 14f).SetParent(go.transform, true);
            return go;
        }

        static IEnumerator Spike(Vector3 basePos, float radius, float height, Color c)
        {
            var go = Materials.MeshObject("Crystal Spike", ProceduralMesh.Prism(radius, 1f), Materials.Unlit(c), null, basePos, new Vector3(Random.Range(-14f, 14f), Random.Range(0, 360f), Random.Range(-14f, 14f)));
            var tip = Glow(basePos, new Color(0.91f, 0.83f, 1f), radius * 6f);
            yield return Over(0.12f, k =>
            {
                go.transform.localScale = new Vector3(1, Mathf.Max(0.001f, height * k), 1);
                go.transform.position = basePos + Vector3.up * height * k / 2;
                tip.position = basePos + Vector3.up * height * k;
            });
            yield return new WaitForSeconds(0.6f);
            Fx.Burst(basePos + Vector3.up * height * 0.5f, c, radius * 8f, 12);
            UnityEngine.Object.Destroy(go);
            UnityEngine.Object.Destroy(tip.gameObject);
        }

        static void Impact(MonoBehaviour host, Faction f, Vector3 p, Color c, float u, CreatureView target)
        {
            ScreenFx.Flash(f == Faction.Gravity ? new Color(0.17f, 0.06f, 0.29f) : f == Faction.Volt ? new Color(1f, 0.98f, 0.88f) : c, f == Faction.Volt ? 0.55f : 0.4f);
            Fx.Burst(p, c, 2.2f * u * 10f, 90);
            Fx.Burst(p, Color.white, 1.4f * u * 10f, 35);
            host.StartCoroutine(Shockwave(new Vector3(p.x, p.y - 0.9f * u, p.z), c, 3.2f * u, 0.6f));
            host.StartCoroutine(Shockwave(new Vector3(p.x, p.y - 0.9f * u, p.z), Color.white, 2f * u, 0.35f));
            if (f == Faction.Gravity) host.StartCoroutine(Shockwave(new Vector3(p.x, p.y - 0.9f * u, p.z), Color.white, 4.5f * u, 0.8f));
            if (f == Faction.Tide)
                for (int i = 0; i < 14; i++) host.StartCoroutine(Shard(p, u));
            if (target != null) host.StartCoroutine(Knockback(target, u));
        }

        static IEnumerator Shard(Vector3 p, float u)
        {
            var go = Materials.MeshObject("Ice Shard", ProceduralMesh.Cone(0.06f * u, 0.45f * u), Materials.LitTransparent(new Color(0.9f, 0.97f, 1f, 0.95f)), null, p, Random.insideUnitSphere * 180f);
            var v = (new Vector3(Random.value - 0.5f, Random.value * 0.8f + 0.1f, Random.value - 0.5f)).normalized * (3f + Random.value * 2f) * u;
            yield return Over(0.9f, k =>
            {
                v += Vector3.down * 6f * u * Time.deltaTime;
                go.transform.position += v * Time.deltaTime;
                go.transform.Rotate(Vector3.right, 460f * Time.deltaTime);
                go.transform.localScale = Vector3.one * (1 - k);
            });
            UnityEngine.Object.Destroy(go);
        }

        /// <summary>The target is thrown back, shakes and flashes white.</summary>
        static IEnumerator Knockback(CreatureView target, float u)
        {
            target.Tint(Color.white, 0.8f);
            yield return Over(0.6f, k =>
            {
                if (!target) return;
                target.AtkForward = -Mathf.Sin(Mathf.Min(1, k * 3) * Mathf.PI) * 0.45f * u * (1 - k);
                target.AtkPitch = -Mathf.Sin(k * Mathf.PI * 4) * 0.25f * (1 - k);
                target.Tint(Color.white, 0.8f * (1 - k));
            });
            if (target)
            {
                target.AtkForward = 0;
                target.AtkPitch = 0;
                target.Tint(Color.white, 0);
            }
        }
    }
}
