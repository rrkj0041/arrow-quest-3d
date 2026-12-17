using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArrowQuest.Visuals
{
    /// <summary>
    /// Pooled particle effects: sparkle bursts (arrow exits, unlocks), confetti
    /// (level cleared) and a rising-star fountain. Systems are created once and reused,
    /// so there are no runtime allocations or Instantiate spikes during play.
    /// </summary>
    public sealed class EffectsManager : MonoBehaviour
    {
        private readonly List<ParticleSystem> _sparkles = new List<ParticleSystem>();
        private readonly List<ParticleSystem> _confetti = new List<ParticleSystem>();
        private MaterialLibrary _materials;
        private Material _sparkleMat;
        private Material _confettiMat;

        public void Initialize(MaterialLibrary materials)
        {
            _materials = materials;
            _sparkleMat = materials.Transparent(Color.white, TextureFactory.Sparkle, "fx_sparkle");
            _confettiMat = materials.Transparent(Color.white, TextureFactory.Confetti, "fx_confetti");
            for (int i = 0; i < 6; i++) _sparkles.Add(CreateSparkleSystem());
            for (int i = 0; i < 2; i++) _confetti.Add(CreateConfettiSystem());
        }

        private ParticleSystem CreateBase(string name, Material mat, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateSparkleSystem()
        {
            ParticleSystem ps = CreateBase("Sparkles", _sparkleMat, 40);
            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.35f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            return ps;
        }

        private ParticleSystem CreateConfettiSystem()
        {
            ParticleSystem ps = CreateBase("Confetti", _confettiMat, 160);
            ParticleSystem.MainModule main = ps.main;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.9f;
            main.startColor = new ParticleSystem.MinMaxGradient(RainbowGradient()) { mode = ParticleSystemGradientMode.RandomColor };
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.4f;
            ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1f, 1f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
            return ps;
        }

        private static Gradient RainbowGradient()
        {
            var g = new Gradient();
            g.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.5f, 0.1f), 0f),
                new GradientColorKey(new Color(1f, 0.85f, 0.15f), 0.2f),
                new GradientColorKey(new Color(0.2f, 0.85f, 0.3f), 0.4f),
                new GradientColorKey(new Color(0.2f, 0.5f, 1f), 0.6f),
                new GradientColorKey(new Color(0.65f, 0.3f, 1f), 0.8f),
                new GradientColorKey(new Color(1f, 0.4f, 0.75f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        private static ParticleSystem NextFree(List<ParticleSystem> pool)
        {
            foreach (ParticleSystem ps in pool)
                if (!ps.IsAlive(true)) return ps;
            return pool[0]; // all busy: recycle the oldest
        }

        public void Sparkle(Vector3 position, Color color, int count = 14)
        {
            if (_sparkles.Count == 0) return;
            ParticleSystem ps = NextFree(_sparkles);
            ps.transform.position = position;
            var emit = new ParticleSystem.EmitParams
            {
                startColor = Color.Lerp(color, Color.white, 0.45f),
                applyShapeToPosition = true
            };
            if (!ps.isPlaying) ps.Play();
            ps.Emit(emit, count);
        }

        public void Confetti(Vector3 position)
        {
            if (_confetti.Count == 0) return;
            ParticleSystem ps = NextFree(_confetti);
            ps.transform.position = position;
            ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            if (!ps.isPlaying) ps.Play();
            ps.Emit(90);
        }
    }
}
