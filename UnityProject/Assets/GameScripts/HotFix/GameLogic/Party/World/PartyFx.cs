using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>特效：用粒子系统加几张贴图拼出来的扬尘、撞击星星、金币闪光、弹跳圈、重生光、彩带。</summary>
    public sealed class PartyFx
    {
        sealed class PooledFx
        {
            public GameObject Go;
            public ParticleSystem[] Systems;
            public float ExpireTime;
            public bool Active;
        }

        readonly Transform root;
        readonly PartyCatalog assets;
        readonly Dictionary<string, ParticleSystem> systems = new Dictionary<string, ParticleSystem>();
        readonly Dictionary<string, List<PooledFx>> prefabPools = new Dictionary<string, List<PooledFx>>();
        readonly List<PooledFx> activePooled = new List<PooledFx>();
        const int MaxPoolPerPrefab = 4;

        public PartyFx(Transform parent, PartyCatalog assets)
        {
            this.assets = assets;
            root = new GameObject("Fx").transform;
            root.SetParent(parent, false);

            Make("dust", "fx_smoke", 0.55f, 1.6f, 0.9f, -0.05f, new Color(0.93f, 0.88f, 0.75f, 0.75f), new Color(0.93f, 0.88f, 0.75f, 0.75f), 0.25f);
            Make("dash", "fx_smoke", 0.4f, 0.6f, 1.1f, 0f, new Color(1f, 1f, 1f, 0.6f), new Color(1f, 1f, 1f, 0.6f), 0.15f);
            Make("hit", "fx_flash", 0.6f, 6f, 0.7f, 0.8f, new Color(1f, 0.92f, 0.25f), new Color(1f, 0.55f, 0.15f), 0.2f);
            Make("spark", "fx_glow", 0.35f, 7f, 0.5f, 0f, Color.white, new Color(1f, 0.9f, 0.5f), 0.1f);
            Make("coin", "fx_coin_sparkle", 0.7f, 3.5f, 0.45f, 0.4f, new Color(1f, 0.85f, 0.2f), new Color(1f, 1f, 0.7f), 0.15f);
            Make("ring", "fx_circle_rainbow", 0.5f, 0.2f, 2.4f, 0f, new Color(0.5f, 1f, 0.9f, 0.9f), new Color(1f, 1f, 1f, 0.9f), 0.05f);
            Make("magic", "fx_glow", 0.9f, 1.2f, 1.2f, -0.3f, new Color(0.6f, 0.8f, 1f), new Color(0.9f, 0.6f, 1f), 0.4f);
            Make("confetti", "fx_confetti", 2.6f, 9f, 0.28f, 1.1f, new Color(1f, 0.3f, 0.4f), new Color(0.3f, 0.8f, 1f), 1.5f);
            Make("confetti2", "fx_confetti", 2.6f, 9f, 0.28f, 1.1f, new Color(1f, 0.9f, 0.2f), new Color(0.5f, 1f, 0.4f), 1.5f);
            Make("splash", "fx_water_drop", 0.55f, 3.6f, 0.42f, 1.25f, new Color(0.95f, 0.99f, 1f, 0.92f), new Color(0.55f, 0.92f, 1f, 0.85f), 0.25f);
            Make("fountain", "fx_water_drop", 1.05f, 6.8f, 0.36f, 1.35f, new Color(0.96f, 0.995f, 1f, 0.96f), new Color(0.58f, 0.94f, 1f, 0.92f), 0.16f);
            Make("mall_fountain", "fx_water_drop", 0.72f, 3.1f, 0.18f, 1.15f, new Color(0.86f, 0.97f, 1f, 0.80f), new Color(0.45f, 0.88f, 1f, 0.65f), 0.08f);
            Make("water_ring", "fx_water_ring", 1.25f, 0.04f, 0.78f, 0f, new Color(0.95f, 0.99f, 1f, 0.92f), new Color(0.62f, 0.95f, 1f, 0.88f), 0.08f, true);
            Make("swim_foam", "fx_water_mist", 0.65f, 0.35f, 0.44f, 0f, new Color(0.94f, 0.99f, 1f, 0.82f), new Color(0.62f, 0.94f, 1f, 0.72f), 0.14f, true);
            Make("waterfall_mist", "fx_water_mist", 1.55f, 1.65f, 2.25f, -0.18f, new Color(0.95f, 0.99f, 1f, 0.78f), new Color(0.76f, 0.96f, 1f, 0.65f), 0.45f);
            Make("waterfall_foam", "fx_water_drop", 0.72f, 3.9f, 0.48f, 1.35f, new Color(0.97f, 0.995f, 1f, 0.96f), new Color(0.64f, 0.95f, 1f, 0.92f), 0.32f);
            Make("heart", "fx_heart", 1.25f, 1.35f, 0.34f, -0.35f, new Color(1f, 0.42f, 0.68f, 0.96f), new Color(1f, 0.72f, 0.84f, 0.96f), 0.28f);
            Make("dressup", "fx_dressup_star", 0.95f, 2.4f, 0.36f, -0.18f, new Color(1f, 0.92f, 0.42f, 0.95f), new Color(1f, 0.58f, 0.88f, 0.95f), 0.45f);
            Make("bubble_glow", "fx_glow", 1.7f, 1.45f, 0.46f, -0.26f, new Color(0.24f, 0.88f, 1f, 0.92f), new Color(1f, 0.42f, 0.86f, 0.92f), 0.42f);
            Make("bubble", "fx_water_ring", 1.65f, 1.55f, 0.42f, -0.24f, new Color(0.55f, 0.96f, 1f, 0.92f), new Color(1f, 0.66f, 0.95f, 0.92f), 0.42f);
            Make("firework", "fx_dressup_star", 1.25f, 6.2f, 0.44f, 0.78f, new Color(1f, 0.92f, 0.28f, 0.98f), new Color(1f, 0.44f, 0.84f, 0.98f), 0.20f);
            Make("step_grass", "fx_smoke", 0.45f, 0.9f, 0.28f, -0.18f, new Color(0.56f, 0.88f, 0.44f, 0.72f), new Color(0.76f, 0.94f, 0.56f, 0.50f), 0.14f);
            Make("step_sand", "fx_smoke", 0.45f, 0.95f, 0.30f, -0.15f, new Color(0.98f, 0.88f, 0.64f, 0.76f), new Color(0.95f, 0.80f, 0.52f, 0.52f), 0.14f);
            Make("music_note", "fx_dressup_star", 1.05f, 1.8f, 0.46f, -0.35f, new Color(1f, 0.85f, 0.35f, 0.98f), new Color(1f, 0.62f, 0.90f, 0.92f), 0.18f);
            Make("warp_ring", "fx_circle_rainbow", 0.85f, 0.4f, 1.15f, -0.15f, new Color(1f, 0.96f, 0.78f, 0.95f), new Color(0.62f, 0.92f, 1f, 0.85f), 0.22f, true);
        }

        void Make(string name, string material, float life, float speed, float size, float gravity, Color colorA, Color colorB, float radius, bool flatRipple = false)
        {
            var go = new GameObject("fx_" + name);
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = PlatformProfiles.Current.Quality.GetTier(PartySettings.Quality).MaxParticles;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            if (name == "fountain" || name == "mall_fountain")
            {
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = name == "mall_fountain" ? 14f : 11f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
            }
            else
            {
                shape.shapeType = name == "dust" || name == "ring" ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
                if (name == "dust" || name == "ring") shape.rotation = new Vector3(-90f, 0f, 0f);
            }
            shape.radius = radius;

            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            bool shrinks = name == "hit" || name == "coin" || name == "spark" || name.StartsWith("confetti");
            float endScale = flatRipple ? 2.4f : (name == "mall_fountain" ? 0.45f : (name == "fountain" ? 0.95f : (shrinks ? 0.3f : 1.5f)));
            float startScale = flatRipple ? 0.42f : (name == "mall_fountain" ? 0.85f : (name == "fountain" ? 0.65f : (shrinks ? 1f : 0.5f)));
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, startScale, 1f, endScale));

            if (name.StartsWith("confetti"))
            {
                ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
                ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.dampen = 0.08f;
                drag.limit = 3f;
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = assets.GetMaterial(material) ?? assets.GetMaterial("fx_star");
            if (flatRipple) renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            systems[name] = ps;
        }

        public void Emit(string name, Vector3 position, int count)
        {
            if (!systems.TryGetValue(name, out ParticleSystem ps)) return;
            ps.transform.position = position;
            ps.Emit(count);
        }

        public void Tick()
        {
            float now = Time.time;
            for (int i = activePooled.Count - 1; i >= 0; i--)
            {
                PooledFx item = activePooled[i];
                if (item.Go == null)
                {
                    activePooled.RemoveAt(i);
                    continue;
                }
                if (now >= item.ExpireTime)
                {
                    item.Active = false;
                    if (item.Go.activeSelf) item.Go.SetActive(false);
                    activePooled.RemoveAt(i);
                }
            }
        }

        bool PlayPrefab(string modelName, Vector3 position, float scale, float life)
        {
            GameObject prefab = assets.GetModel(modelName);
            if (prefab == null) return false;
            if (!prefabPools.TryGetValue(modelName, out List<PooledFx> pool))
            {
                pool = new List<PooledFx>(MaxPoolPerPrefab);
                prefabPools[modelName] = pool;
            }

            float now = Time.time;
            PooledFx chosen = null;
            PooledFx oldest = null;
            for (int i = 0; i < pool.Count; i++)
            {
                PooledFx p = pool[i];
                if (p.Go == null) continue;
                if (!p.Active || now >= p.ExpireTime) { chosen = p; break; }
                if (oldest == null || p.ExpireTime < oldest.ExpireTime) oldest = p;
            }

            if (chosen == null && pool.Count < MaxPoolPerPrefab)
            {
                GameObject effect = Object.Instantiate(prefab, root, false);
                effect.name = "pool_" + modelName;
                foreach (Collider collider in effect.GetComponentsInChildren<Collider>(true)) Object.Destroy(collider);
                ParticleSystem[] psList = effect.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < psList.Length; i++)
                {
                    ParticleSystem.MainModule main = psList[i].main;
                    main.playOnAwake = false;
                    main.loop = false;
                }
                chosen = new PooledFx { Go = effect, Systems = psList };
                pool.Add(chosen);
            }
            else if (chosen == null)
            {
                chosen = oldest;
            }

            if (chosen == null || chosen.Go == null) return false;
            chosen.Go.transform.position = position;
            chosen.Go.transform.localScale = Vector3.one * scale;
            chosen.ExpireTime = now + Mathf.Max(0.25f, life);
            if (!chosen.Active)
            {
                chosen.Active = true;
                activePooled.Add(chosen);
            }
            if (!chosen.Go.activeSelf) chosen.Go.SetActive(true);
            for (int i = 0; i < chosen.Systems.Length; i++)
            {
                ParticleSystem ps = chosen.Systems[i];
                if (ps == null) continue;
                ps.Clear(true);
                ps.Play(true);
            }
            return true;
        }

        public void Dust(Vector3 position, int count = 8) => Emit("dust", position + Vector3.up * 0.1f, count);

        public void DashBurst(Vector3 position)
        {
            Emit("dash", position + Vector3.up * 0.4f, 8);
            PlayPrefab("fxprefab_jumptrail", position + Vector3.up * 0.35f, 0.85f, 1.0f);
        }

        public void Hit(Vector3 position)
        {
            Emit("hit", position + Vector3.up * 0.6f, 14);
            Emit("spark", position + Vector3.up * 0.6f, 10);
            PlayPrefab("fxprefab_defeatedsmoke", position + Vector3.up * 0.45f, 0.85f, 1.35f);
        }

        public void Coin(Vector3 position)
        {
            if (!PlayPrefab("fxprefab_vfx_coinburstlittle", position, 1.25f, 2.0f))
            {
                Emit("coin", position, 14);
                Emit("spark", position + Vector3.up * 0.15f, 6);
            }
        }

        public void Spring(Vector3 position)
        {
            PlayPrefab("fxprefab_buff_spring", position + Vector3.up * 0.25f, 0.85f, 1.45f);
            Emit("ring", position + Vector3.up * 0.3f, 2);
            Emit("hit", position + Vector3.up * 0.35f, 6);
            Emit("dust", position + Vector3.up * 0.3f, 5);
        }

        public void Respawn(Vector3 position)
        {
            if (!PlayPrefab("fxprefab_vfx_spawn", position, 1.1f, 2.5f) && !PlayPrefab("fxprefab_teleporteffect", position, 1.1f, 2.5f))
            {
                Emit("magic", position + Vector3.up * 0.6f, 20);
                Emit("ring", position + Vector3.up * 0.2f, 4);
                Emit("spark", position + Vector3.up * 0.9f, 8);
            }
        }

        public void Confetti(Vector3 position)
        {
            if (!PlayPrefab("fxprefab_endfirework", position + Vector3.up * 0.8f, 1.25f, 4.5f))
            {
                Emit("confetti", position + Vector3.up * 1.5f, 90);
                Emit("confetti2", position + Vector3.up * 1.5f, 90);
            }
        }

        public void Dizzy(Vector3 position)
        {
            PlayPrefab("fxprefab_vfx_dizzy_stars", position + Vector3.up * 1.42f, 0.9f, 1.8f);
        }

        public void WaterSplash(Vector3 position, int count = 12)
        {
            Emit("water_ring", position + Vector3.up * 0.04f, 2);
            Emit("waterfall_foam", position + Vector3.up * 0.16f, count);
            Emit("splash", position + Vector3.up * 0.12f, Mathf.Max(2, count / 2));
        }

        public void WaterRipple(Vector3 position, int count = 1)
        {
            Emit("water_ring", position, count);
        }

        public void SwimWake(Vector3 position, Vector3 backDir)
        {
            Emit("water_ring", position, 1);
            Vector3 behind = position + backDir * 0.32f;
            Emit("swim_foam", behind + Vector3.up * 0.01f, 2);
        }

        public void WaterfallPlunge(Vector3 position, Vector3 tangent, float halfWidth)
        {
            Vector3 dir = tangent.sqrMagnitude > 0.001f ? tangent.normalized : Vector3.right;
            Vector3 at = position + dir * ((Random.value - 0.5f) * 2f * halfWidth);
            Emit("waterfall_mist", at + Vector3.up * 0.32f, 4);
            Emit("waterfall_foam", at + Vector3.up * 0.16f, 5);
            Emit("water_ring", at + Vector3.up * 0.04f, 2);
        }

        public void FountainJet(Vector3 position, int count = 6)
        {
            Emit("fountain", position + Vector3.up * 0.28f, count);
        }

        public void GentleFountainJet(Vector3 position, int count = 3) => Emit("mall_fountain", position + Vector3.up * 0.10f, count);

        public void Hearts(Vector3 position, int count = 10)
        {
            Emit("heart", position + Vector3.up * 0.35f, count);
            Emit("dressup", position + Vector3.up * 0.45f, Mathf.Max(4, count / 2));
        }

        public void DressUpMagic(Vector3 position)
        {
            PlayPrefab("fxprefab_poof_effect", position, 0.90f, 1.45f);
            Emit("dressup", position, 16);
            Emit("heart", position + Vector3.up * 0.15f, 6);
            Emit("ring", position - Vector3.up * 0.6f, 2);
        }

        public void Bubbles(Vector3 position, int count = 16)
        {
            if (count >= 12) PlayPrefab("fxprefab_bubbles", position, 0.85f, 2.2f);
            Emit("bubble_glow", position, Mathf.Max(6, count * 2 / 3));
            Emit("bubble", position, count);
            Emit("spark", position + Vector3.up * 0.1f, Mathf.Max(4, count / 3));
        }

        public void SkyFirework(Vector3 position)
        {
            Vector3 burst = position + Vector3.up * 2.9f;
            PlayPrefab("fxprefab_cfx_firework_trails_gravity", burst, 0.95f, 3.2f);
            Emit("firework", burst, 28);
            Emit("confetti", burst, 38);
            Emit("confetti2", burst, 38);
            Emit("spark", burst, 14);
        }

        public void StarWish(Vector3 position)
        {
            PlayPrefab("fxprefab_vfx_coinburst", position + Vector3.up * 0.8f, 1.0f, 2.2f);
            Emit("dressup", position + Vector3.up * 0.9f, 16);
            Emit("coin", position + Vector3.up * 1.1f, 8);
            Emit("magic", position + Vector3.up * 0.8f, 12);
        }

        public void StepSurface(Vector3 position, int surface, bool sprint)
        {
            int count = sprint ? 3 : 1;
            Vector3 at = position + Vector3.up * 0.08f;
            if (surface == 0) Emit("step_grass", at, count);
            else if (surface == 1) Emit("step_sand", at, count);
            else Emit("dust", at, count);
        }

        public void MusicNote(Vector3 position, Color keyColor)
        {
            if (!systems.TryGetValue("music_note", out ParticleSystem ps)) return;
            for (int i = 0; i < 5; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = position + new Vector3(Random.Range(-0.24f, 0.24f), Random.Range(0f, 0.22f), Random.Range(-0.24f, 0.24f)),
                    velocity = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(1.25f, 2.05f), Random.Range(-0.35f, 0.35f)),
                    startColor = Color.Lerp(keyColor, Color.white, i % 2 == 0 ? 0.18f : 0.45f)
                };
                ps.Emit(ep, 1);
            }
        }

        public void BalloonWarp(Vector3 position)
        {
            PlayPrefab("fxprefab_teleporteffect", position + Vector3.up * 0.2f, 1.05f, 2.2f);
            Emit("warp_ring", position + Vector3.up * 0.18f, 3);
            Emit("dressup", position + Vector3.up * 0.5f, 12);
            Emit("magic", position + Vector3.up * 0.6f, 8);
        }
    }
}
