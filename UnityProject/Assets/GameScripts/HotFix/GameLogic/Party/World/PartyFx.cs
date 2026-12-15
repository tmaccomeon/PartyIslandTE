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
            public ParticleSystem[] RootSystems;
            public float ExpireTime;
            public bool Active;
            public bool Stopping;
            public Transform FollowTarget;
            public Vector3 FollowOffset;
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
            Make("ring", "fx_circle_rainbow", 0.5f, 0.2f, 0.95f, 0f, new Color(0.5f, 1f, 0.9f, 0.9f), new Color(1f, 1f, 1f, 0.9f), 0.05f, true);
            Make("magic", "fx_glow", 0.9f, 1.2f, 1.2f, -0.3f, new Color(0.6f, 0.8f, 1f), new Color(0.9f, 0.6f, 1f), 0.4f);
            Make("confetti", "fx_confetti", 2.4f, 5.8f, 0.18f, 1.1f, new Color(1f, 0.3f, 0.4f), new Color(0.3f, 0.8f, 1f), 0.85f);
            Make("confetti2", "fx_confetti", 2.4f, 5.8f, 0.18f, 1.1f, new Color(1f, 0.9f, 0.2f), new Color(0.5f, 1f, 0.4f), 0.85f);
            Make("splash", "fx_water_drop", 0.55f, 3.6f, 0.42f, 1.25f, new Color(0.95f, 0.99f, 1f, 0.92f), new Color(0.55f, 0.92f, 1f, 0.85f), 0.25f);
            Make("fountain", "fx_water_drop", 1.05f, 6.8f, 0.36f, 1.35f, new Color(0.96f, 0.995f, 1f, 0.96f), new Color(0.58f, 0.94f, 1f, 0.92f), 0.16f);
            Make("mall_fountain", "fx_water_drop", 0.72f, 3.1f, 0.18f, 1.15f, new Color(0.86f, 0.97f, 1f, 0.80f), new Color(0.45f, 0.88f, 1f, 0.65f), 0.08f);
            Make("water_ring", "fx_water_ring", 1.25f, 0.04f, 0.78f, 0f, new Color(0.95f, 0.99f, 1f, 0.92f), new Color(0.62f, 0.95f, 1f, 0.88f), 0.08f, true);
            Make("swim_foam", "fx_water_mist", 0.65f, 0.35f, 0.44f, 0f, new Color(0.94f, 0.99f, 1f, 0.82f), new Color(0.62f, 0.94f, 1f, 0.72f), 0.14f, true);
            Make("waterfall_mist", "fx_water_mist", 1.55f, 1.65f, 2.25f, -0.18f, new Color(0.95f, 0.99f, 1f, 0.78f), new Color(0.76f, 0.96f, 1f, 0.65f), 0.45f);
            Make("waterfall_foam", "fx_water_drop", 0.72f, 3.9f, 0.48f, 1.35f, new Color(0.97f, 0.995f, 1f, 0.96f), new Color(0.64f, 0.95f, 1f, 0.92f), 0.32f);
            Make("heart", "fx_heart", 1.25f, 1.35f, 0.34f, -0.35f, new Color(1f, 0.42f, 0.68f, 0.96f), new Color(1f, 0.72f, 0.84f, 0.96f), 0.28f);
            Make("dressup", "fx_dressup_star", 0.95f, 2.4f, 0.36f, -0.18f, new Color(1f, 0.92f, 0.42f, 0.95f), new Color(1f, 0.58f, 0.88f, 0.95f), 0.45f);
            Make("bubble_glow", "fx_glow", 1.35f, 1.35f, 0.22f, -0.22f, new Color(0.24f, 0.88f, 1f, 0.36f), new Color(1f, 0.42f, 0.86f, 0.36f), 0.36f);
            Make("bubble", "fx_water_ring", 1.65f, 1.55f, 0.42f, -0.24f, new Color(0.55f, 0.96f, 1f, 0.92f), new Color(1f, 0.66f, 0.95f, 0.92f), 0.42f);
            Make("firework", "fx_dressup_star", 1.25f, 6.2f, 0.44f, 0.78f, new Color(1f, 0.92f, 0.28f, 0.98f), new Color(1f, 0.44f, 0.84f, 0.98f), 0.20f);
            Make("fw_confetti", "fx_dressup_star", 1.85f, 4.6f, 0.20f, 0.95f, new Color(1f, 0.35f, 0.55f, 0.96f), new Color(0.32f, 0.88f, 1f, 0.96f), 0.35f);
            Make("fw_confetti2", "fx_coin_sparkle", 1.75f, 4.4f, 0.22f, 0.90f, new Color(1f, 0.92f, 0.25f, 0.98f), new Color(0.55f, 1f, 0.45f, 0.98f), 0.35f);
            Make("step_grass", "fx_smoke", 0.45f, 0.9f, 0.28f, -0.18f, new Color(0.56f, 0.88f, 0.44f, 0.72f), new Color(0.76f, 0.94f, 0.56f, 0.50f), 0.14f);
            Make("step_sand", "fx_smoke", 0.45f, 0.95f, 0.30f, -0.15f, new Color(0.98f, 0.88f, 0.64f, 0.76f), new Color(0.95f, 0.80f, 0.52f, 0.52f), 0.14f);
            Make("music_note", "fx_dressup_star", 1.05f, 1.8f, 0.46f, -0.35f, new Color(1f, 0.85f, 0.35f, 0.98f), new Color(1f, 0.62f, 0.90f, 0.92f), 0.18f);
            Make("warp_ring", "fx_circle_rainbow", 0.85f, 0.4f, 1.15f, -0.15f, new Color(1f, 0.96f, 0.78f, 0.95f), new Color(0.62f, 0.92f, 1f, 0.85f), 0.22f, true);
            Make("dj_ring", "fx_circle", 0.65f, 0.08f, 2.05f, 0f, new Color(0.10f, 0.82f, 1.00f, 0.98f), new Color(1.00f, 0.30f, 0.78f, 0.98f), 0.04f, true);
            Make("dj_ring_outer", "fx_circle_rainbow", 0.56f, 0.10f, 1.65f, 0f, new Color(0.38f, 0.95f, 1.00f, 0.96f), new Color(1.00f, 0.92f, 0.45f, 0.92f), 0.05f, true);
            Make("dj_star", "fx_star", 0.72f, 3.8f, 0.54f, 0.12f, new Color(1.00f, 0.76f, 0.06f, 1.00f), new Color(1.00f, 0.24f, 0.66f, 1.00f), 0.24f);
            Make("dash_ring", "fx_circle", 0.36f, 0.08f, 1.55f, 0f, new Color(0.28f, 0.94f, 1.00f, 0.96f), new Color(1.00f, 0.86f, 0.24f, 0.92f), 0.05f, true);
            Make("dash_spark", "fx_glow", 0.42f, 8.8f, 0.46f, 0.08f, new Color(0.32f, 0.96f, 1.00f, 1.00f), new Color(1.00f, 0.88f, 0.22f, 1.00f), 0.16f);
            Make("wind_streak", "fx_water_drop", 0.32f, 0.2f, 0.16f, 0f, new Color(0.95f, 0.99f, 1f, 0.55f), new Color(0.68f, 0.92f, 1f, 0.35f), 0.05f);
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
            bool shrinks = name == "hit" || name == "coin" || name == "spark" || name == "dash_spark" || name.Contains("confetti");
            float endScale = name == "ring" ? 1.20f : (name == "dj_ring" ? 1.75f : (name == "dj_ring_outer" ? 2.20f : (name == "dash_ring" ? 2.05f : (flatRipple ? 2.4f : (name == "mall_fountain" ? 0.45f : (name == "fountain" ? 0.95f : (shrinks ? 0.3f : 1.5f)))))));
            float startScale = name == "ring" ? 0.45f : (name == "dj_ring" ? 0.75f : (name == "dj_ring_outer" ? 0.60f : (name == "dash_ring" ? 0.55f : (flatRipple ? 0.42f : (name == "mall_fountain" ? 0.85f : (name == "fountain" ? 0.65f : (shrinks ? 1f : 0.5f)))))));
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, startScale, 1f, endScale));

            if (name.Contains("confetti"))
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
            else if (name == "wind_streak")
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 5.5f;
                renderer.velocityScale = 0.12f;
                renderer.cameraVelocityScale = 0f;
            }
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
                if (item.FollowTarget != null)
                    item.Go.transform.position = item.FollowTarget.position + item.FollowOffset;
                if (!item.Stopping && now >= item.ExpireTime - 0.35f && item.RootSystems != null)
                {
                    item.Stopping = true;
                    for (int s = 0; s < item.RootSystems.Length; s++)
                        if (item.RootSystems[s] != null) item.RootSystems[s].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                if (now >= item.ExpireTime)
                {
                    item.Active = false;
                    item.Stopping = false;
                    item.FollowTarget = null;
                    if (item.Go.activeSelf) item.Go.SetActive(false);
                    activePooled.RemoveAt(i);
                }
            }
        }

        bool PlayPrefab(string modelName, Vector3 position, float scale, float life, Transform followTarget = null, Vector3 followOffset = default)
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
                var subTargets = new HashSet<ParticleSystem>();
                for (int i = 0; i < psList.Length; i++)
                {
                    ParticleSystem.SubEmittersModule sub = psList[i].subEmitters;
                    if (!sub.enabled) continue;
                    for (int j = sub.subEmittersCount - 1; j >= 0; j--)
                    {
                        ParticleSystem childSub = sub.GetSubEmitterSystem(j);
                        if (childSub == null) sub.RemoveSubEmitter(j);
                        else subTargets.Add(childSub);
                    }
                }
                var roots = new List<ParticleSystem>(psList.Length);
                bool stayLoop = modelName == "fxprefab_vfx_dizzy_stars";
                for (int i = 0; i < psList.Length; i++)
                {
                    ParticleSystem ps = psList[i];
                    if (!subTargets.Contains(ps)) roots.Add(ps);
                    ParticleSystem.MainModule main = ps.main;
                    main.playOnAwake = false;
                    main.prewarm = false;
                    main.loop = stayLoop;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    ParticleSystem.CollisionModule col = ps.collision;
                    if (col.enabled && col.type == ParticleSystemCollisionType.World) col.enabled = false;
                }
                SanitizePrefabInstance(modelName, effect, psList, subTargets);
                chosen = new PooledFx { Go = effect, Systems = psList, RootSystems = roots.ToArray() };
                pool.Add(chosen);
            }
            else if (chosen == null)
            {
                chosen = oldest;
            }

            if (chosen == null || chosen.Go == null) return false;
            chosen.Go.transform.position = followTarget != null ? (followTarget.position + followOffset) : position;
            chosen.Go.transform.localScale = Vector3.one * scale;
            chosen.ExpireTime = now + Mathf.Max(0.35f, life);
            chosen.Stopping = false;
            chosen.FollowTarget = followTarget;
            chosen.FollowOffset = followOffset;
            if (!chosen.Active)
            {
                chosen.Active = true;
                activePooled.Add(chosen);
            }
            if (!chosen.Go.activeSelf) chosen.Go.SetActive(true);
            for (int i = 0; i < chosen.Systems.Length; i++)
                if (chosen.Systems[i] != null) chosen.Systems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (chosen.RootSystems != null)
            {
                for (int i = 0; i < chosen.RootSystems.Length; i++)
                    if (chosen.RootSystems[i] != null && chosen.RootSystems[i].gameObject.activeInHierarchy) chosen.RootSystems[i].Play(true);
            }
            return true;
        }

        static ParticleSystem.MinMaxCurve ClampCurve(ParticleSystem.MinMaxCurve curve, float minCap, float maxCap)
        {
            if (curve.mode == ParticleSystemCurveMode.Constant)
                curve.constant = Mathf.Min(curve.constant, maxCap);
            else if (curve.mode == ParticleSystemCurveMode.TwoConstants)
            {
                curve.constantMin = Mathf.Min(curve.constantMin, minCap);
                curve.constantMax = Mathf.Min(curve.constantMax, maxCap);
            }
            else
                curve.curveMultiplier = Mathf.Min(curve.curveMultiplier, maxCap);
            return curve;
        }

        static ParticleSystem.MinMaxGradient BoostAlpha(ParticleSystem.MinMaxGradient grad, float minA, float maxA)
        {
            if (grad.mode == ParticleSystemGradientMode.Color)
            {
                Color c = grad.color;
                c.a = Mathf.Clamp(Mathf.Max(c.a, maxA), 0f, 1f);
                return new ParticleSystem.MinMaxGradient(c);
            }
            if (grad.mode == ParticleSystemGradientMode.TwoColors)
            {
                Color a = grad.colorMin;
                Color b = grad.colorMax;
                a.a = Mathf.Clamp(Mathf.Max(a.a, minA), 0f, 1f);
                b.a = Mathf.Clamp(Mathf.Max(b.a, maxA), 0f, 1f);
                return new ParticleSystem.MinMaxGradient(a, b);
            }
            return grad;
        }

        static void ClearDepthFadeOnRenderer(Renderer r)
        {
            if (r == null) return;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Material[] shared = r.sharedMaterials;
            bool changed = false;
            for (int m = 0; m < shared.Length; m++)
            {
                Material mat = shared[m];
                if (mat != null && mat.HasProperty("_Usedepth") && mat.GetFloat("_Usedepth") > 0f)
                {
                    var clone = new Material(mat);
                    clone.SetFloat("_Usedepth", 0f);
                    shared[m] = clone;
                    changed = true;
                }
            }
            if (changed) r.sharedMaterials = shared;
        }

        static void SwitchShaderPreservingTex(Renderer r, string shaderName, Color? tintOverride = null)
        {
            if (r == null) return;
            Shader target = Shader.Find(shaderName);
            Material src = r.sharedMaterial;
            if (target == null || src == null) return;
            Texture tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
            var clone = new Material(src) { shader = target };
            if (tex != null && clone.HasProperty("_MainTex")) clone.SetTexture("_MainTex", tex);
            if (clone.HasProperty("_Usedepth")) clone.SetFloat("_Usedepth", 0f);
            if (tintOverride.HasValue && clone.HasProperty("_TintColor")) clone.SetColor("_TintColor", tintOverride.Value);
            r.sharedMaterial = clone;
        }

        void SanitizePrefabInstance(string modelName, GameObject go, ParticleSystem[] psList, HashSet<ParticleSystem> subTargets)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                ClearDepthFadeOnRenderer(r);

            switch (modelName)
            {
                case "fxprefab_bubbles":
                {
                    foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                        if (t != go.transform && t.name == "Smoke") t.gameObject.SetActive(false);
                    for (int i = 0; i < psList.Length; i++)
                    {
                        ParticleSystem ps = psList[i];
                        if (!ps.gameObject.activeInHierarchy) continue;
                        SwitchShaderPreservingTex(ps.GetComponent<ParticleSystemRenderer>(), "Mobile/Particles/Alpha Blended");
                        if (ps.gameObject.name.Contains("Explosion"))
                        {
                            ParticleSystem.MainModule main = ps.main;
                            main.startColor = BoostAlpha(main.startColor, 0.72f, 0.88f);
                        }
                    }
                    break;
                }
                case "fxprefab_endfirework":
                {
                    for (int i = 0; i < psList.Length; i++)
                    {
                        ParticleSystem ps = psList[i];
                        ParticleSystem.ForceOverLifetimeModule fol = ps.forceOverLifetime;
                        fol.enabled = false;
                        if (!subTargets.Contains(ps))
                        {
                            ParticleSystem.MainModule main = ps.main;
                            main.startSpeed = new ParticleSystem.MinMaxCurve(6.8f, 9.2f);
                            main.gravityModifier = 0.85f;
                            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.05f);
                        }
                    }
                    break;
                }
                case "fxprefab_defeatedsmoke":
                {
                    for (int i = 0; i < psList.Length; i++)
                    {
                        ParticleSystem.MainModule main = psList[i].main;
                        main.startSize = ClampCurve(main.startSize, 0.45f, 0.95f);
                        main.startSpeed = ClampCurve(main.startSpeed, 2.2f, 4.5f);
                        main.startLifetime = ClampCurve(main.startLifetime, 0.70f, 1.15f);
                    }
                    break;
                }
                case "fxprefab_poof_effect":
                {
                    Material smokeMat = assets.GetMaterial("fx_smoke");
                    Material circleMat = assets.GetMaterial("fx_circle");
                    for (int i = 0; i < psList.Length; i++)
                    {
                        ParticleSystem ps = psList[i];
                        ParticleSystem.MainModule main = ps.main;
                        main.startSpeed = ClampCurve(main.startSpeed, 2.4f, 4.8f);
                        main.startLifetime = ClampCurve(main.startLifetime, 0.55f, 0.85f);
                        var r = ps.GetComponent<ParticleSystemRenderer>();
                        if (r != null && r.sharedMaterial != null)
                        {
                            string mn = r.sharedMaterial.name.ToLowerInvariant();
                            if (mn.Contains("smoke") && smokeMat != null) r.sharedMaterial = smokeMat;
                            else if ((mn.Contains("circle") || mn.Contains("ring")) && circleMat != null) r.sharedMaterial = circleMat;
                        }
                    }
                    break;
                }
                case "fxprefab_teleporteffect":
                {
                    Material ringMat = assets.GetMaterial("fx_circle_rainbow");
                    Material glowMat = assets.GetMaterial("fx_glow");
                    Material starMat = assets.GetMaterial("fx_star_hovl");
                    foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "Parent" && t.localPosition.y < -0.5f)
                            t.localPosition = new Vector3(t.localPosition.x, 0.25f, t.localPosition.z);
                        else if (t.name.Contains("LightRay") && Mathf.Abs(t.localPosition.z) > 0.2f)
                            t.localPosition = new Vector3(t.localPosition.x, t.localPosition.y, 0f);
                    }
                    for (int i = 0; i < psList.Length; i++)
                    {
                        var r = psList[i].GetComponent<ParticleSystemRenderer>();
                        if (r == null) continue;
                        string gn = psList[i].gameObject.name.ToLowerInvariant();
                        Material m = r.sharedMaterial;
                        bool broken = m == null || m.shader == null || m.shader.name.Contains("AllIn1") || m.shader.name == "Standard" || m.mainTexture == null;
                        if (broken)
                        {
                            Material pick = (gn.Contains("ring") || gn.Contains("circle")) ? (ringMat ?? glowMat)
                                : ((gn.Contains("spark") || gn.Contains("star")) ? (starMat ?? glowMat) : glowMat);
                            if (pick != null) r.sharedMaterial = pick;
                        }
                    }
                    break;
                }
                case "fxprefab_vfx_coinburst":
                case "fxprefab_vfx_coinburstlittle":
                {
                    foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                        if (t != go.transform && t.localPosition.magnitude > 1.0f) t.localPosition = Vector3.zero;
                    Material sparkleMat = assets.GetMaterial("fx_coin_sparkle");
                    Material glowMat = assets.GetMaterial("fx_glow");
                    bool hasChildEmitters = false;
                    for (int i = 0; i < psList.Length; i++)
                        if (psList[i].gameObject != go) { hasChildEmitters = true; break; }
                    for (int i = 0; i < psList.Length; i++)
                    {
                        ParticleSystem ps = psList[i];
                        ParticleSystem.MainModule main = ps.main;
                        main.maxParticles = Mathf.Max(main.maxParticles, 20);
                        string gn = ps.gameObject.name.ToLowerInvariant();
                        var r = ps.GetComponent<ParticleSystemRenderer>();
                        if (gn.Contains("smoke") || gn.Contains("cloud"))
                        {
                            ParticleSystem.EmissionModule em = ps.emission;
                            em.enabled = false;
                            continue;
                        }
                        if (r != null && r.renderMode == ParticleSystemRenderMode.Mesh)
                            main.startSize = ClampCurve(main.startSize, 0.08f, 0.18f);
                        else if (gn.Contains("glow"))
                        {
                            main.startSize = ClampCurve(main.startSize, 0.35f, 0.58f);
                            main.startLifetime = ClampCurve(main.startLifetime, 0.20f, 0.38f);
                        }
                        else if (gn.Contains("sparkle"))
                            main.startSize = ClampCurve(main.startSize, 0.15f, 0.35f);
                        if (modelName == "fxprefab_vfx_coinburst" && ps.gameObject == go && hasChildEmitters)
                        {
                            ParticleSystem.EmissionModule em = ps.emission;
                            em.enabled = false;
                        }
                        if (r != null && r.sharedMaterial != null)
                        {
                            string sn = r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "";
                            string mn = r.sharedMaterial.name.ToLowerInvariant();
                            if ((mn.Contains("sparkle") || sn.Contains("Surface")) && sparkleMat != null) r.sharedMaterial = sparkleMat;
                            else if (gn.Contains("glow") && glowMat != null) r.sharedMaterial = glowMat;
                        }
                    }
                    break;
                }
                case "fxprefab_vfx_dizzy_stars":
                {
                    for (int i = 0; i < psList.Length; i++)
                    {
                        ParticleSystem ps = psList[i];
                        ParticleSystem.EmissionModule em = ps.emission;
                        if (em.enabled && em.burstCount == 0 && !subTargets.Contains(ps))
                            em.SetBurst(0, new ParticleSystem.Burst(0f, 3));
                    }
                    break;
                }
                case "fxprefab_vfx_spawn":
                {
                    Material glowMat = assets.GetMaterial("fx_glow");
                    for (int i = 0; i < psList.Length; i++)
                    {
                        ParticleSystem ps = psList[i];
                        string gn = ps.gameObject.name.ToLowerInvariant();
                        var r = ps.GetComponent<ParticleSystemRenderer>();
                        if (gn.Contains("glow"))
                        {
                            ParticleSystem.MainModule main = ps.main;
                            main.startSize = ClampCurve(main.startSize, 1.2f, 1.6f);
                        }
                        if (r != null && r.sharedMaterial != null)
                        {
                            string sn = r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "";
                            if (gn.Contains("wind") || sn.Contains("Multiply"))
                            {
                                if (glowMat != null) r.sharedMaterial = glowMat;
                                else SwitchShaderPreservingTex(r, "Legacy Shaders/Particles/Additive", new Color(0.38f, 0.48f, 0.50f, 0.45f));
                            }
                        }
                    }
                    break;
                }
            }
        }

        public void Dust(Vector3 position, int count = 8) => Emit("dust", position + Vector3.up * 0.1f, count);

        public void DashBurst(Vector3 position)
        {
            Emit("dash_ring", position + Vector3.up * 0.22f, 2);
            Emit("dash_spark", position + Vector3.up * 0.48f, 14);
            Emit("dash", position + Vector3.up * 0.42f, 12);
            Emit("dust", position + Vector3.up * 0.14f, 6);
        }

        public void Hit(Vector3 position)
        {
            Emit("hit", position + Vector3.up * 0.6f, 14);
            Emit("spark", position + Vector3.up * 0.6f, 10);
            PlayPrefab("fxprefab_defeatedsmoke", position + Vector3.up * 0.45f, 0.85f, 1.35f);
        }

        public void Coin(Vector3 position)
        {
            if (PlayPrefab("fxprefab_vfx_coinburstlittle", position + Vector3.up * 0.18f, 0.85f, 1.45f))
            {
                Emit("coin", position + Vector3.up * 0.24f, 8);
            }
            else
            {
                Emit("coin", position, 14);
                Emit("spark", position + Vector3.up * 0.15f, 6);
            }
        }

        public void Spring(Vector3 position)
        {
            Emit("ring", position + Vector3.up * 0.14f, 1);
            Emit("dressup", position + Vector3.up * 0.30f, 8);
            Emit("spark", position + Vector3.up * 0.32f, 6);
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

        public void Dizzy(Transform followTarget)
        {
            if (followTarget == null) return;
            var offset = new Vector3(0f, 1.45f, 0f);
            PlayPrefab("fxprefab_vfx_dizzy_stars", followTarget.position + offset, 0.9f, 1.8f, followTarget, offset);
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
            Emit("bubble_glow", position, Mathf.Max(3, count / 4));
            Emit("bubble", position, count);
            Emit("spark", position + Vector3.up * 0.1f, Mathf.Max(4, count / 3));
        }

        public void SkyFirework(Vector3 position)
        {
            Vector3 burst = position + Vector3.up * 3.4f;
            PlayPrefab("fxprefab_cfx_firework_trails_gravity", burst, 0.80f, 2.8f);
            Emit("firework", burst, 22);
            Emit("fw_confetti", burst, 24);
            Emit("fw_confetti2", burst, 20);
            Emit("spark", burst, 12);
        }

        public void StarWish(Vector3 position)
        {
            PlayPrefab("fxprefab_vfx_coinburst", position + Vector3.up * 0.8f, 0.75f, 2.0f);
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

        public void DoubleJump(Vector3 position)
        {
            Emit("dj_ring", position + Vector3.up * 0.16f, 2);
            Emit("dj_ring_outer", position + Vector3.up * 0.22f, 2);
            Emit("warp_ring", position + Vector3.up * 0.18f, 1);
            if (systems.TryGetValue("dj_star", out ParticleSystem starPs))
            {
                for (int i = 0; i < 16; i++)
                {
                    float angle = (i / 16f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                    float radial = Random.Range(1.6f, 3.4f);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = position + new Vector3(Mathf.Cos(angle) * 0.28f, 0.22f, Mathf.Sin(angle) * 0.28f),
                        velocity = new Vector3(Mathf.Cos(angle) * radial, Random.Range(2.4f, 4.8f), Mathf.Sin(angle) * radial),
                        startSize = Random.Range(0.36f, 0.62f),
                        startLifetime = Random.Range(0.42f, 0.72f)
                    };
                    starPs.Emit(ep, 1);
                }
            }
            Emit("dash_spark", position + Vector3.up * 0.28f, 10);
            Emit("confetti", position + Vector3.up * 0.30f, 8);
        }

        public void RideWindStreaks(Vector3 eyePos, Vector3 forward, Vector3 right, Vector3 up, int count, bool waterSpray)
        {
            string key = waterSpray ? "splash" : "wind_streak";
            if (!systems.TryGetValue(key, out ParticleSystem ps)) return;
            int emitCount = waterSpray ? count : Mathf.Max(count, 5);
            for (int i = 0; i < emitCount; i++)
            {
                float side = (i % 2 == 0 ? 1f : -1f) * (waterSpray ? Random.Range(0.95f, 1.85f) : Random.Range(0.65f, 1.45f));
                float vOff = Random.Range(-0.45f, 0.55f);
                float ahead = waterSpray ? Random.Range(2.8f, 5.2f) : Random.Range(2.2f, 4.6f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = eyePos + forward * ahead + right * side + up * vOff,
                    velocity = -forward * Random.Range(14f, 20f) + (waterSpray ? Vector3.up * Random.Range(0.2f, 1.0f) : Vector3.zero),
                    startSize = waterSpray ? Random.Range(0.14f, 0.24f) : Random.Range(0.14f, 0.22f),
                    startLifetime = Random.Range(0.24f, 0.36f),
                    startColor = waterSpray ? new Color(0.78f, 0.96f, 1f, 0.72f) : new Color(0.95f, 0.99f, 1f, 0.92f)
                };
                ps.Emit(ep, 1);
            }
        }
    }
}
