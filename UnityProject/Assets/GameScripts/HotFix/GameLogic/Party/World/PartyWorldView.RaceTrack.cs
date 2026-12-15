using System.Collections.Generic;
using LobbySync.Physics;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 7 号岛「赛跑田径岛」3D 跑道表现与双圈计时竞速系统：
    /// 1. 6 道红土塑胶闭合跑道（清晰白线、起跑线格子条、起跑器、4 处脉冲加速带、可跨越低栏、中场领奖台、东西看台、4 座夜间泛光灯塔）；
    /// 2. 交互式起跑发令台（[F] 开跑 -> 红黄绿三色信号灯 + 3-2-1-GO 倒计时 -> 3 名 AI 赛道对手同场竞速 -> 冲线断彩带 + 金币与最佳纪录）；
    /// 3. 通过 WorldAction (SprintRaceStart) 支持局域网多人同步开跑。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        const float SprintCx = -54f;
        const float SprintCz = -50f;
        const float SprintHalfLen = 10f; // Straight span x: -64..-44
        const int SprintTotalLaps = 2;

        sealed class SprintRunnerNpc
        {
            public Transform Root;
            public Animator Animator;
            public float LaneRadius;
            public float DistanceAlong;
            public float BaseSpeed;
            public float PhaseSeed;
            public bool Finished;
            public float FinishTime;
            public string CurrentClip;
        }

        enum SprintRacePhase : byte
        {
            Idle = 0,
            Countdown = 1,
            Running = 2,
            Finished = 3
        }

        Transform sprintRoot;
        Transform sprintFinishRibbon;
        Transform[] sprintBoostPads = System.Array.Empty<Transform>();
        readonly List<Material> sprintSignalMats = new List<Material>(3);
        readonly List<SprintRunnerNpc> sprintRunners = new List<SprintRunnerNpc>(3);

        SprintRacePhase sprintPhase;
        float sprintPhaseTimer;
        int sprintLastCountSec = -1;
        float sprintElapsed;
        int playerSprintLap = 1;
        int playerSprintSector; // 0: north-west half, 1: west curve, 2: south straight, 3: east curve
        float playerSprintProgress;
        bool sprintFinishCelebrated;
        int sprintLastPlace = 1;
        string sprintFinishHeadline = "";

        public bool SprintRaceActive => sprintPhase == SprintRacePhase.Countdown || sprintPhase == SprintRacePhase.Running;
        public bool SprintRaceRunning => SprintRaceActive;
        public bool SprintBannerVisible => SprintRaceActive || sprintPhase == SprintRacePhase.Finished;

        public void GetSprintTelemetry(out string main, out string sub, out float progress01)
        {
            progress01 = 0f;
            if (sprintPhase == SprintRacePhase.Countdown)
            {
                int sec = Mathf.Clamp(Mathf.CeilToInt(sprintPhaseTimer), 1, 3);
                main = "各就位 · 预备起跑！ " + sec;
                sub = "双圈 200 米田径赛 · 踩青色加速垫冲刺更快";
                progress01 = 1f - Mathf.Clamp01(sprintPhaseTimer / 3f);
                return;
            }
            if (sprintPhase == SprintRacePhase.Running)
            {
                int rank = ComputeLocalSprintRank();
                main = "第 " + Mathf.Clamp(playerSprintLap, 1, SprintTotalLaps) + "/" + SprintTotalLaps + " 圈 · 暂列第 " + rank + "/4 名 · " + sprintElapsed.ToString("00.00") + "s";
                string best = PartySettings.BestSprintSeconds > 0f ? ("最佳 " + PartySettings.BestSprintSeconds.ToString("0.00") + "s") : "首次挑战";
                sub = best + " · 过弯贴内道，踩加速垫冲刺！";
                float totalTrack = OvalPerimeter(9.6f) * SprintTotalLaps;
                progress01 = Mathf.Clamp01(playerSprintProgress / Mathf.Max(1f, totalTrack));
                return;
            }
            main = sprintFinishHeadline;
            sub = "F 再跑一轮 · 也可乘桥去西海滨或南商场";
            progress01 = 1f;
        }

        void BuildSprintTrackIsland()
        {
            sprintRoot = new GameObject("SprintTrackIsland").transform;
            sprintRoot.SetParent(archipelagoRoot, false);

            // 1. 中心草坪内场与白色边线（x -64..-44, r=5.92, y=0.022 零穿帮共面）
            Mesh infieldMesh = CreateOvalRingMesh(0f, 5.92f, 48, 0.024f);
            SprintMesh("sprint-infield", infieldMesh, Vector3.zero, "grass", false);
            Mesh infieldLine = CreateOvalRingMesh(5.88f, 6.02f, 64, 0.038f);
            SprintMesh("sprint-infield-line", infieldLine, Vector3.zero, "arena_line", false);

            // 2. 6 道 terracotta-red 闭合椭圆田径跑道 (r = 6.0 .. 13.2) 与 7 条清晰白线
            Mesh trackMesh = CreateOvalRingMesh(PartyArchipelagoLevel.SprintInnerR, PartyArchipelagoLevel.SprintOuterR, 72, 0.032f);
            SprintMesh("sprint-tartan", trackMesh, Vector3.zero, "track_tartan", false);
            for (int lane = 0; lane <= 6; lane++)
            {
                float r = PartyArchipelagoLevel.SprintInnerR + lane * 1.2f;
                Mesh lineMesh = CreateOvalRingMesh(r - 0.045f, r + 0.045f, 72, 0.043f);
                SprintMesh("sprint-lane-line-" + lane, lineMesh, Vector3.zero, "track_curb_white", false);
            }

            // 3. 北直道起跑/终点黑白格子线 (x = -54, z = -44..-36.8) 与 6 个起跑器
            GameObject checker = SprintMesh("sprint-finish-line", PartyMeshes.Box(new Vector3(1.1f, 0.02f, 7.2f)),
                new Vector3(SprintCx, 0.046f, SprintCz + 9.6f), "track_checkered", false);
            Material cMat = checker.GetComponent<Renderer>().material;
            cMat.mainTextureScale = new Vector2(1f, 4f);
            for (int lane = 0; lane < 6; lane++)
            {
                float lz = SprintCz + PartyArchipelagoLevel.SprintInnerR + 0.6f + lane * 1.2f;
                SprintMesh("sprint-block-" + lane, PartyMeshes.Box(new Vector3(0.42f, 0.14f, 0.36f)),
                    new Vector3(SprintCx + 1.0f, 0.07f, lz), lane % 2 == 0 ? "coral" : "gold");
            }

            // 4. 终点拱门 + 冲线彩带（外立柱落在 r<6.0 与 r>13.2 跑道外侧，高净空让角色无遮挡穿过）
            Transform arch = SpawnTrackSpanArch("prop_finish_arch", new Vector3(SprintCx, 0f, SprintCz + 9.6f), 8.6f, 4.4f);
            if (arch != null) arch.SetParent(sprintRoot, true);
            else
            {
                SprintMesh("sprint-arch-l", PartyMeshes.Box(new Vector3(0.55f, 3.6f, 0.55f)), new Vector3(SprintCx, 1.8f, SprintCz + 5.35f), "coral");
                SprintMesh("sprint-arch-r", PartyMeshes.Box(new Vector3(0.55f, 3.6f, 0.55f)), new Vector3(SprintCx, 1.8f, SprintCz + 13.85f), "coral");
                SprintMesh("sprint-arch-top", PartyMeshes.Box(new Vector3(0.75f, 0.65f, 9.2f)), new Vector3(SprintCx, 3.7f, SprintCz + 9.6f), "gold");
            }
            sprintFinishRibbon = SpawnTrackSpanArch("prop_finish_ribbon", new Vector3(SprintCx - 0.15f, 0.92f, SprintCz + 9.6f), 8.55f, 0.90f, false);
            if (sprintFinishRibbon != null) sprintFinishRibbon.SetParent(sprintRoot, true);
            else sprintFinishRibbon = SprintMesh("sprint-ribbon", PartyMeshes.Box(new Vector3(0.08f, 0.22f, 7.2f)), new Vector3(SprintCx - 0.15f, 0.95f, SprintCz + 9.6f), "coral", false).transform;

            // 5. 4 处赛道脉冲加速垫（与 PartyArchipelagoLevel.SprintBoostZones 完全一致）
            var pads = new List<Transform>(4);
            for (int bi = 0; bi < PartyArchipelagoLevel.SprintBoostZones.Length; bi++)
            {
                FixBox zb = PartyArchipelagoLevel.SprintBoostZones[bi];
                Vector3 center = new Vector3((zb.Min.X.ToFloat() + zb.Max.X.ToFloat()) * 0.5f, 0.048f, (zb.Min.Z.ToFloat() + zb.Max.Z.ToFloat()) * 0.5f);
                Vector3 sz = new Vector3(zb.Max.X.ToFloat() - zb.Min.X.ToFloat(), 0f, zb.Max.Z.ToFloat() - zb.Min.Z.ToFloat());
                GameObject pad = SprintMesh("sprint-boost-" + bi, PartyMeshes.Box(new Vector3(Mathf.Max(2.2f, sz.x * 0.88f), 0.028f, Mathf.Max(2.2f, sz.z * 0.88f))),
                    center, "track_boost_pad", false);
                pads.Add(pad.transform);
            }
            sprintBoostPads = pads.ToArray();

            // 6. 南直道外侧三道低跨栏 (lanes 4-6，避开 x∈[-55.5,-52.5] 加速垫)
            foreach (float hx in new[] { -61.5f, -58.0f, -48.5f })
            {
                SprintMesh("sprint-hurdle-leg-n", PartyMeshes.Box(new Vector3(0.08f, 0.42f, 0.08f)), new Vector3(hx, 0.21f, -59.9f), "white");
                SprintMesh("sprint-hurdle-leg-s", PartyMeshes.Box(new Vector3(0.08f, 0.42f, 0.08f)), new Vector3(hx, 0.21f, -62.5f), "white");
                SprintMesh("sprint-hurdle-bar", PartyMeshes.Box(new Vector3(0.12f, 0.14f, 2.7f)), new Vector3(hx, 0.40f, -61.2f), "coral");
            }

            // 7. 内场领奖台 + 东西南北看台 + 彩旗 + 通往西海滨和南商场木桥路牌
            Transform podium = SpawnFit("prop_podium", new Vector3(SprintCx, 0f, SprintCz), 0f, new Vector3(3.4f, 1.3f, 2.5f));
            if (podium != null)
            {
                podium.SetParent(sprintRoot, true);
                RegisterInteractiveProp(InteractKind.PropToy, "领奖", "田径领奖台", new Vector3(SprintCx, 0f, SprintCz), podium, 3.2f, 1.6f);
            }
            Transform rowSouth = SpawnFit("prop_stadium_rows", new Vector3(SprintCx, 0f, -68.2f), 0f, new Vector3(19f, 2.6f, 4.4f));
            if (rowSouth != null) rowSouth.SetParent(sprintRoot, true);
            Transform rowNW = SpawnFit("prop_stadium_rows", new Vector3(-70f, 0f, -32.0f), 180f, new Vector3(11.5f, 2.4f, 4.2f));
            if (rowNW != null) rowNW.SetParent(sprintRoot, true);

            Vector3[] flagPos = { new Vector3(-65.5f, 0f, -68.2f), new Vector3(-42.5f, 0f, -68.2f), new Vector3(-76.5f, 0f, -32.0f), new Vector3(-31.0f, 0f, -32.0f) };
            for (int i = 0; i < flagPos.Length; i++)
            {
                Transform fl = SpawnFit("prop_race_flag", flagPos[i], i * 45f, new Vector3(1.1f, 3.2f, 1.1f));
                if (fl != null) fl.SetParent(sprintRoot, true);
            }

            // 8. 起跑发令台（红/黄/绿信号灯柱）
            Vector3 consolePos = new Vector3(-50.5f, 0f, -35.0f);
            GameObject consoleHolder = new GameObject("sprint-starter-console");
            consoleHolder.transform.SetParent(sprintRoot, false);
            consoleHolder.transform.localPosition = consolePos;
            GameObject post = SprintMesh("console-post", PartyMeshes.Box(new Vector3(0.42f, 1.45f, 0.42f)), new Vector3(0f, 0.725f, 0f), "dark");
            post.transform.SetParent(consoleHolder.transform, false);
            GameObject cap = SprintMesh("console-head", PartyMeshes.Box(new Vector3(0.56f, 0.92f, 0.52f)), new Vector3(0f, 1.72f, 0f), "dark");
            cap.transform.SetParent(consoleHolder.transform, false);
            sprintSignalMats.Clear();
            Color[] sigOff = { new Color(0.45f, 0.14f, 0.14f), new Color(0.45f, 0.36f, 0.10f), new Color(0.14f, 0.42f, 0.18f) };
            for (int si = 0; si < 3; si++)
            {
                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(consoleHolder.transform, false);
                bulb.transform.localPosition = new Vector3(0f, 2.00f - si * 0.28f, -0.24f);
                bulb.transform.localScale = Vector3.one * 0.20f;
                var sm = new Material(assets.GetMaterial("night_glow") ?? assets.GetMaterial("white"));
                if (sm.HasProperty("_Color")) sm.SetColor("_Color", sigOff[si]);
                bulb.GetComponent<Renderer>().sharedMaterial = sm;
                sprintSignalMats.Add(sm);
            }
            RegisterInteractiveProp(InteractKind.PropSprintRaceStart, "开跑", "2圈田径赛跑", consolePos, consoleHolder.transform, 3.4f, 2.4f);

            // 9. 四角体育场泛光灯塔（接入 NightLights）
            float[,] floodPos = { { -78.2f, -69.2f }, { -30.2f, -69.2f }, { -78.2f, -30.8f }, { -30.2f, -30.8f } };
            for (int i = 0; i < floodPos.GetLength(0); i++)
            {
                float fx = floodPos[i, 0], fz = floodPos[i, 1];
                SprintMesh("sprint-tower-mast-" + i, PartyMeshes.Box(new Vector3(0.42f, 7.2f, 0.42f)), new Vector3(fx, 3.6f, fz), ParkAssetList.Metal);
                SprintMesh("sprint-tower-head-" + i, PartyMeshes.Box(new Vector3(1.8f, 0.72f, 0.9f)), new Vector3(fx, 7.45f, fz), "dark", Mathf.Atan2(SprintCx - fx, SprintCz - fz) * Mathf.Rad2Deg);
            }

            // 10. 预生成 3 名赛道陪跑 AI 对手（分占 2、4、5 道）
            BuildSprintAiRunners();
            UpdateSprintSignals(0);
        }

        void BuildSprintAiRunners()
        {
            sprintRunners.Clear();
            float[] lanes =
            {
                PartyArchipelagoLevel.SprintInnerR + 1.8f,
                PartyArchipelagoLevel.SprintInnerR + 4.2f,
                PartyArchipelagoLevel.SprintInnerR + 5.4f
            }; // lanes 2, 4, 5
            float[] speeds = { 4.35f, 4.05f, 4.62f };
            for (int i = 0; i < 3; i++)
            {
                GameObject prefab = assets.characters != null && assets.characters.Length > 0
                    ? assets.characters[(i * 3 + 2) % assets.characters.Length]
                    : null;
                if (prefab == null) continue;
                GameObject go = Object.Instantiate(prefab, sprintRoot, false);
                go.name = "SprintAiRunner_" + i;
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                Animator anim = go.GetComponentInChildren<Animator>(true);
                if (anim != null) anim.applyRootMotion = false;
                var runner = new SprintRunnerNpc
                {
                    Root = go.transform,
                    Animator = anim,
                    LaneRadius = lanes[i],
                    BaseSpeed = speeds[i],
                    PhaseSeed = i * 1.9f + 0.4f
                };
                EvalOvalPoint(runner.LaneRadius, 0f, out Vector3 p, out Vector3 fwd);
                runner.Root.localPosition = p;
                runner.Root.localRotation = Quaternion.LookRotation(fwd);
                SetRunnerClip(runner, "IdleLoop");
                sprintRunners.Add(runner);
            }
        }

        static void SetRunnerClip(SprintRunnerNpc r, string clip)
        {
            if (r == null || r.Animator == null || r.CurrentClip == clip) return;
            r.CurrentClip = clip;
            r.Animator.CrossFadeInFixedTime(clip, 0.14f, 0);
        }

        GameObject SprintMesh(string name, Mesh mesh, Vector3 pos, string matName, bool shadows = true)
            => SprintMesh(name, mesh, pos, matName, 0f, shadows);

        GameObject SprintMesh(string name, Mesh mesh, Vector3 pos, string matName, float yaw, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(sprintRoot, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = assets.GetMaterial(matName) ?? assets.GetMaterial("white");
            if (!shadows)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        static float OvalPerimeter(float r) => 4f * SprintHalfLen + 2f * Mathf.PI * Mathf.Max(0.2f, r);

        /// <summary>沿逆时针田径跑道取坐标（起点为北直道终点线 x=-54，向 -X 起跑）。</summary>
        static void EvalOvalPoint(float r, float distance, out Vector3 pos, out Vector3 forward)
        {
            float arcLen = Mathf.PI * r;
            float perim = 4f * SprintHalfLen + 2f * arcLen;
            float d = Mathf.Repeat(distance, perim);

            // Segment 0: North straight start -> west apex (length HalfLen: x from -54 to -64)
            if (d < SprintHalfLen)
            {
                pos = new Vector3(SprintCx - d, 0f, SprintCz + r);
                forward = Vector3.left;
                return;
            }
            d -= SprintHalfLen;

            // Segment 1: West semicircle (angle PI/2 -> 3*PI/2 around (-64, -50))
            if (d < arcLen)
            {
                float a = Mathf.PI * 0.5f + (d / arcLen) * Mathf.PI;
                pos = new Vector3((SprintCx - SprintHalfLen) + Mathf.Cos(a) * r, 0f, SprintCz + Mathf.Sin(a) * r);
                forward = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)).normalized;
                return;
            }
            d -= arcLen;

            // Segment 2: South straight (-64 -> -44, z = -50 - r)
            float southLen = 2f * SprintHalfLen;
            if (d < southLen)
            {
                pos = new Vector3((SprintCx - SprintHalfLen) + d, 0f, SprintCz - r);
                forward = Vector3.right;
                return;
            }
            d -= southLen;

            // Segment 3: East semicircle (angle -PI/2 -> +PI/2 around (-44, -50))
            if (d < arcLen)
            {
                float a = -Mathf.PI * 0.5f + (d / arcLen) * Mathf.PI;
                pos = new Vector3((SprintCx + SprintHalfLen) + Mathf.Cos(a) * r, 0f, SprintCz + Mathf.Sin(a) * r);
                forward = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)).normalized;
                return;
            }
            d -= arcLen;

            // Segment 4: North straight east half (-44 -> -54, z = -50 + r)
            pos = new Vector3((SprintCx + SprintHalfLen) - d, 0f, SprintCz + r);
            forward = Vector3.left;
        }

        static Mesh CreateOvalRingMesh(float rInner, float rOuter, int totalSegs, float y)
        {
            int curveSegs = Mathf.Max(8, totalSegs / 2);
            int vertsPerLoop = 2 * curveSegs + 4;
            var ptsInner = new List<Vector3>(vertsPerLoop);
            var ptsOuter = new List<Vector3>(vertsPerLoop);

            // Top straight (-44 .. -64)
            ptsInner.Add(new Vector3(SprintCx + SprintHalfLen, y, SprintCz + rInner));
            ptsOuter.Add(new Vector3(SprintCx + SprintHalfLen, y, SprintCz + rOuter));
            // West semicircle PI/2 .. 3PI/2
            for (int i = 0; i <= curveSegs; i++)
            {
                float a = Mathf.PI * 0.5f + (i / (float)curveSegs) * Mathf.PI;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                ptsInner.Add(new Vector3((SprintCx - SprintHalfLen) + ca * rInner, y, SprintCz + sa * rInner));
                ptsOuter.Add(new Vector3((SprintCx - SprintHalfLen) + ca * rOuter, y, SprintCz + sa * rOuter));
            }
            // Bottom straight (-64 .. -44) -> East semicircle -PI/2 .. PI/2
            for (int i = 0; i <= curveSegs; i++)
            {
                float a = -Mathf.PI * 0.5f + (i / (float)curveSegs) * Mathf.PI;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                ptsInner.Add(new Vector3((SprintCx + SprintHalfLen) + ca * rInner, y, SprintCz + sa * rInner));
                ptsOuter.Add(new Vector3((SprintCx + SprintHalfLen) + ca * rOuter, y, SprintCz + sa * rOuter));
            }

            int n = ptsInner.Count;
            var verts = new Vector3[n * 2];
            var norms = new Vector3[n * 2];
            var uvs = new Vector2[n * 2];
            var tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                verts[i * 2] = ptsInner[i];
                verts[i * 2 + 1] = ptsOuter[i];
                norms[i * 2] = Vector3.up;
                norms[i * 2 + 1] = Vector3.up;
                float u = i / (float)n * 6f;
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);

                int next = (i + 1) % n;
                int b = i * 6;
                tris[b + 0] = i * 2;
                tris[b + 1] = next * 2 + 1;
                tris[b + 2] = i * 2 + 1;
                tris[b + 3] = i * 2;
                tris[b + 4] = next * 2;
                tris[b + 5] = next * 2 + 1;
            }
            var mesh = new Mesh { name = "SprintOvalMesh" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        void UpdateSprintSignals(int stage)
        {
            // stage: 0 = idle (all dim), 1 = red, 2 = yellow, 3 = green
            Color[] onColors = { new Color(1f, 0.25f, 0.25f), new Color(1f, 0.85f, 0.18f), new Color(0.24f, 0.95f, 0.42f) };
            Color[] offColors = { new Color(0.40f, 0.14f, 0.14f), new Color(0.40f, 0.32f, 0.10f), new Color(0.14f, 0.36f, 0.18f) };
            for (int i = 0; i < sprintSignalMats.Count && i < 3; i++)
            {
                Material m = sprintSignalMats[i];
                if (m == null) continue;
                bool lit = stage > 0 && (i == stage - 1);
                if (m.HasProperty("_Glow"))
                {
                    m.SetColor("_Color", lit ? onColors[i] : offColors[i]);
                    m.SetColor("_GlowColor", onColors[i]);
                    m.SetFloat("_Glow", lit ? 1f : 0f);
                    m.SetFloat("_Boost", 2.2f);
                }
                else
                {
                    m.color = lit ? onColors[i] : offColors[i];
                }
            }
        }

        public void StartSprintRace(bool broadcast, PartyHud hud)
        {
            sprintPhase = SprintRacePhase.Countdown;
            sprintPhaseTimer = 2.6f;
            sprintLastCountSec = -1;
            sprintElapsed = 0f;
            playerSprintLap = 1;
            playerSprintSector = 0;
            playerSprintProgress = 0f;
            sprintFinishCelebrated = false;
            sprintFinishHeadline = "";
            if (sprintFinishRibbon != null && !sprintFinishRibbon.gameObject.activeSelf)
                sprintFinishRibbon.gameObject.SetActive(true);
            for (int i = 0; i < sprintRunners.Count; i++)
            {
                SprintRunnerNpc r = sprintRunners[i];
                r.DistanceAlong = 0.6f;
                r.Finished = false;
                r.FinishTime = 0f;
                EvalOvalPoint(r.LaneRadius, r.DistanceAlong, out Vector3 p, out Vector3 fwd);
                r.Root.localPosition = p;
                r.Root.localRotation = Quaternion.LookRotation(fwd);
                SetRunnerClip(r, "IdleLoop");
            }
            UpdateSprintSignals(1);
            PlayUi("race_countdown");
            if (broadcast) SendWorldAction(PartyWorldActionKind.SprintRaceStart, 1, new Vector3(SprintCx, 0f, SprintCz + 9.6f));
            hud?.Toast("各就位！请站在北侧起跑线准备向西冲刺（2 圈赛跑）！");
        }

        int ComputeLocalSprintRank()
        {
            int ahead = 0;
            float refRatio = playerSprintProgress / Mathf.Max(1f, OvalPerimeter(9.6f) * SprintTotalLaps);
            for (int i = 0; i < sprintRunners.Count; i++)
            {
                float rRatio = sprintRunners[i].DistanceAlong / Mathf.Max(1f, OvalPerimeter(sprintRunners[i].LaneRadius) * SprintTotalLaps);
                if (rRatio > refRatio) ahead++;
            }
            return ahead + 1;
        }

        void UpdateSprintTrack(float deltaTime, PartyHud hud = null)
        {
            // 脉冲动画（4 个赛道加速垫）
            for (int i = 0; i < sprintBoostPads.Length; i++)
            {
                if (sprintBoostPads[i] == null) continue;
                float s = 1f + Mathf.Sin(Time.time * 4.5f + i * 0.9f) * 0.04f;
                sprintBoostPads[i].localScale = new Vector3(s, 1f, s);
            }

            if (sprintPhase == SprintRacePhase.Idle) return;

            if (sprintPhase == SprintRacePhase.Countdown)
            {
                sprintPhaseTimer -= deltaTime;
                int sec = Mathf.Clamp(Mathf.CeilToInt(sprintPhaseTimer), 1, 3);
                if (sec != sprintLastCountSec)
                {
                    sprintLastCountSec = sec;
                    UpdateSprintSignals(sec == 3 ? 1 : (sec == 2 ? 2 : 2));
                }
                if (sprintPhaseTimer <= 0f)
                {
                    sprintPhase = SprintRacePhase.Running;
                    sprintElapsed = 0f;
                    UpdateSprintSignals(3);
                    PlayUi("go");
                    for (int i = 0; i < sprintRunners.Count; i++) SetRunnerClip(sprintRunners[i], "RunLoop");
                    hud?.Toast("GO! 发令枪响，向西冲刺跑满 2 圈！");
                }
                return;
            }

            if (sprintPhase == SprintRacePhase.Running)
            {
                sprintElapsed += deltaTime;

                // 推动 3 名 AI 选手沿跑道顺畅奔跑
                for (int i = 0; i < sprintRunners.Count; i++)
                {
                    SprintRunnerNpc r = sprintRunners[i];
                    if (r.Finished) continue;
                    float totalGoal = OvalPerimeter(r.LaneRadius) * SprintTotalLaps;
                    float paceWave = 1f + Mathf.Sin(sprintElapsed * 1.4f + r.PhaseSeed) * 0.10f;
                    r.DistanceAlong += r.BaseSpeed * paceWave * deltaTime;
                    EvalOvalPoint(r.LaneRadius, r.DistanceAlong, out Vector3 rp, out Vector3 rfwd);
                    r.Root.localPosition = rp;
                    r.Root.localRotation = Quaternion.Slerp(r.Root.localRotation, Quaternion.LookRotation(rfwd), 1f - Mathf.Exp(-12f * deltaTime));
                    if (r.Animator != null) r.Animator.speed = paceWave * 1.15f;
                    if (r.DistanceAlong >= totalGoal)
                    {
                        r.Finished = true;
                        r.FinishTime = sprintElapsed;
                        if (r.Animator != null) r.Animator.speed = 1f;
                        SetRunnerClip(r, "Cheer_loop");
                        if (sprintFinishRibbon != null && sprintFinishRibbon.gameObject.activeSelf && !sprintFinishCelebrated)
                        {
                            sprintFinishCelebrated = true;
                            sprintFinishRibbon.gameObject.SetActive(false);
                            fx?.Confetti(new Vector3(SprintCx, 1.3f, SprintCz + 9.6f));
                        }
                    }
                }

                // 跟踪本地玩家在 7 号岛跑道 4 扇区进度（North -> West -> South -> East -> Finish）
                if (TryGetActorPosition(client.PlayerId, out Vector3 me))
                {
                    if (Mathf.Abs(me.x - SprintCx) > 30f || Mathf.Abs(me.z - SprintCz) > 26f)
                    {
                        sprintPhase = SprintRacePhase.Idle;
                        sprintPhaseTimer = 0f;
                        UpdateSprintSignals(0);
                        return;
                    }
                    Vector2 rel = new Vector2(me.x - SprintCx, me.z - SprintCz);
                    int sector = DetermineOvalSector(rel);
                    if (sector == 1 && playerSprintSector == 0) playerSprintSector = 1;
                    else if (sector == 2 && playerSprintSector == 1) playerSprintSector = 2;
                    else if (sector == 3 && playerSprintSector == 2) playerSprintSector = 3;
                    else if (sector == 0 && playerSprintSector == 3 && me.x <= SprintCx + 0.6f)
                    {
                        playerSprintSector = 0;
                        if (playerSprintLap < SprintTotalLaps)
                        {
                            playerSprintLap++;
                            PlayUi("start");
                            fx?.Coin(me + Vector3.up * 1.2f);
                            hud?.Toast("完成第 1 圈！进入最后 1 圈冲刺！");
                        }
                        else
                        {
                            FinishLocalSprintRace(me, hud);
                            return;
                        }
                    }

                    float lapPerim = OvalPerimeter(9.6f);
                    float approxSectorDist = playerSprintSector == 0
                        ? Mathf.Clamp(SprintCx - me.x, 0f, SprintHalfLen)
                        : (playerSprintSector == 1 ? SprintHalfLen + lapPerim * 0.25f : (playerSprintSector == 2 ? lapPerim * 0.55f : lapPerim * 0.80f));
                    playerSprintProgress = (playerSprintLap - 1) * lapPerim + approxSectorDist;
                }
            }
            else if (sprintPhase == SprintRacePhase.Finished)
            {
                if (TryGetActorPosition(client.PlayerId, out Vector3 meFin) && (Mathf.Abs(meFin.x - SprintCx) > 30f || Mathf.Abs(meFin.z - SprintCz) > 26f))
                {
                    sprintPhase = SprintRacePhase.Idle;
                    sprintPhaseTimer = 0f;
                    UpdateSprintSignals(0);
                    return;
                }
                sprintPhaseTimer -= deltaTime;
                if (sprintPhaseTimer <= 0f)
                {
                    sprintPhase = SprintRacePhase.Idle;
                    UpdateSprintSignals(0);
                }
            }
        }

        Transform SpawnTrackSpanArch(string modelKey, Vector3 groundOrMidPos, float spanAlongZ, float targetHeight, bool alignBottom = true)
        {
            GameObject prefab = assets.GetModel(modelKey);
            if (prefab == null) return null;
            GameObject go = Object.Instantiate(prefab, root, false);
            go.name = modelKey;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            Bounds raw = PartyVehicleController.MeasureBounds(go.transform);
            if (raw.size.sqrMagnitude > 0.001f)
            {
                bool widerInX = raw.size.x >= raw.size.z;
                float wideSpan = widerInX ? raw.size.x : raw.size.z;
                float s = spanAlongZ / Mathf.Max(0.1f, wideSpan);
                if (targetHeight > 0.1f && raw.size.y * s < targetHeight * 0.72f)
                    s = Mathf.Clamp(s, 0.2f, 3.2f);
                if (targetHeight > 0.1f && raw.size.y * s > targetHeight * 1.65f)
                    s = (targetHeight * 1.65f) / Mathf.Max(0.1f, raw.size.y);
                go.transform.localScale *= s;
                go.transform.localRotation = Quaternion.Euler(0f, widerInX ? 90f : 0f, 0f);
                Bounds wb = PartyVehicleController.MeasureBounds(go.transform);
                Vector3 corr = groundOrMidPos - wb.center;
                if (alignBottom) corr.y = groundOrMidPos.y - wb.min.y;
                go.transform.position += corr;
            }
            else
            {
                go.transform.localPosition = groundOrMidPos;
            }
            return go.transform;
        }

        static int DetermineOvalSector(Vector2 rel)
        {
            if (rel.x < -SprintHalfLen - 1.5f) return 1; // West turn
            if (rel.x > SprintHalfLen + 1.5f) return 3;  // East turn
            return rel.y >= 0f ? 0 : 2;                  // 0 = North straight, 2 = South straight
        }

        void FinishLocalSprintRace(Vector3 atPos, PartyHud hud)
        {
            int finishedAi = 0;
            for (int i = 0; i < sprintRunners.Count; i++)
                if (sprintRunners[i].Finished) finishedAi++;
            sprintLastPlace = finishedAi + 1;
            int coins = sprintLastPlace == 1 ? 20 : (sprintLastPlace == 2 ? 12 : 8);
            bool newBest = PartySettings.BestSprintSeconds <= 0f || sprintElapsed < PartySettings.BestSprintSeconds;
            if (newBest)
            {
                PartySettings.BestSprintSeconds = sprintElapsed;
                PartySettings.Save();
            }
            PartySettings.AddWalletCoins(coins);
            sprintPhase = SprintRacePhase.Finished;
            sprintPhaseTimer = 6.5f;
            sprintFinishHeadline = "第 " + sprintLastPlace + " 名冲线！用时 " + sprintElapsed.ToString("0.00") + "s · +" + coins + " 金币" + (newBest ? " (新纪录!)" : "");
            if (sprintFinishRibbon != null && sprintFinishRibbon.gameObject.activeSelf)
                sprintFinishRibbon.gameObject.SetActive(false);
            fx?.Confetti(new Vector3(SprintCx, 1.4f, SprintCz + 9.6f));
            PlayUi("race_cheer");
            hud?.SpawnCoinRewardEffect(atPos + Vector3.up * 1.1f, coins);
            hud?.Toast("冲过终点线！" + sprintFinishHeadline);
            SendWorldAction(PartyWorldActionKind.SprintRaceFinish, sprintLastPlace, atPos);
        }
    }
}
