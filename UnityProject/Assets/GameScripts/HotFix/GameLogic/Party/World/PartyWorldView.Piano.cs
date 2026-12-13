using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 特色互动 1：主城东侧通道旁「彩虹钢琴步道」与「小星星点歌台」（纯表现/交互奖励层，零改动锁步规则）：
    /// 1. 8 个奶油糖果色发光琴键沿主城东侧开阔草坪（x = 12.2, z: 2.0..7.6）南北排开，完全避开萌宠小屋与杂物区；
    /// 2. 踩下时琴键下沉、点亮宝石柔光、升起发光彩色光柱与音符晶钻并飘出 ♪ Do..Do+；
    /// 3. 点歌台（12.2, 0, 1.15）带旋转金星，按金色提示环弹完 14 音符《小星星》放烟花 + 奖励 +15 枚海岛金币。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        sealed class PianoKeyView
        {
            public int Index;
            public Transform KeyTransform, BeamTransform, OrbTransform, GuideRingTransform;
            public Material KeyMat, BeamMat, OrbMat;
            public Color BaseColor;
            public Vector3 Center;
            public float BaseY;
            public float PressGlow;
        }

        const float PianoX = 12.20f;
        const float PianoStartZ = 2.00f;
        const float PianoStepZ = 0.80f;

        static readonly Color[] RainbowKeyColors =
        {
            new Color(1.00f, 0.36f, 0.48f), // Do  草莓红
            new Color(1.00f, 0.58f, 0.24f), // Re  蜜桃橙
            new Color(1.00f, 0.84f, 0.22f), // Mi  奶油黄
            new Color(0.28f, 0.82f, 0.48f), // Fa  薄荷绿
            new Color(0.22f, 0.78f, 0.96f), // Sol 晴空青
            new Color(0.36f, 0.56f, 1.00f), // La  蓝莓蓝
            new Color(0.68f, 0.42f, 0.98f), // Si  香芋紫
            new Color(0.98f, 0.44f, 0.78f)  // Do+ 樱花粉
        };

        static readonly string[] PianoNoteLabels =
        {
            "♪ Do", "♪ Re", "♪ Mi", "♪ Fa", "♪ Sol", "♪ La", "♪ Si", "♪ Do+"
        };

        static readonly int[] TwinkleMelody = { 0, 0, 4, 4, 5, 5, 4, 3, 3, 2, 2, 1, 1, 0 };

        readonly List<PianoKeyView> pianoKeys = new List<PianoKeyView>();
        readonly Dictionary<int, int> actorLastPianoKey = new Dictionary<int, int>();
        readonly Dictionary<int, float> actorPianoCooldown = new Dictionary<int, float>();
        readonly List<int> pianoClearIds = new List<int>();
        readonly float[] keyLastPopupTime = new float[8];
        readonly float[] keyLastAudioTime = new float[8];
        Transform pianoRoot;
        Transform pianoGuideStar;
        Mesh pianoBeamMesh, pianoOrbMesh;
        bool pianoGuideActive = true;
        int pianoMelodyStep;
        float pianoBeamPulseTimer;

        void BuildRainbowPiano()
        {
            DisposeRainbowPiano();
            for (int i = 0; i < keyLastPopupTime.Length; i++)
            {
                keyLastPopupTime[i] = -10f;
                keyLastAudioTime[i] = -10f;
            }
            pianoRoot = new GameObject("RainbowPiano").transform;
            pianoRoot.SetParent(root, false);

            const int keyCount = 8;
            float bedLength = (keyCount - 1) * PianoStepZ + 1.12f;
            float bedCenterZ = PianoStartZ + (keyCount - 1) * PianoStepZ * 0.5f;

            // 奶油浅木边框底座（贴地薄垫防止玩家脚踝与钢琴键穿模）
            GameObject bed = MeshObject("piano-bed", ParkMeshes.RoundedBox(new Vector3(1.86f, 0.020f, bedLength), 0.04f),
                new Vector3(PianoX, 0.010f, bedCenterZ), "path", false);
            bed.transform.SetParent(pianoRoot, false);

            Material glowSrc = assets.GetMaterial("night_glow") ?? assets.GetMaterial("white");
            Material beamSrc = assets.GetMaterial("light_beam");
            Mesh keyMesh = ParkMeshes.RoundedBox(new Vector3(1.54f, 0.032f, 0.68f), 0.025f);
            pianoBeamMesh = CreateBeamCone(0.30f, 0.48f, 2.85f, 18);
            pianoOrbMesh = ParkMeshes.Ball(0.18f, 4, 2);
            Mesh ringMesh = PartyMeshes.Ring(0.26f, 0.38f, 20);

            for (int i = 0; i < keyCount; i++)
            {
                float z = PianoStartZ + i * PianoStepZ;
                Color c = RainbowKeyColors[i];

                var keyGo = new GameObject("piano-key-" + i);
                keyGo.transform.SetParent(pianoRoot, false);
                keyGo.transform.localPosition = new Vector3(PianoX, 0.032f, z);
                keyGo.AddComponent<MeshFilter>().sharedMesh = keyMesh;
                var kr = keyGo.AddComponent<MeshRenderer>();
                var keyMat = new Material(glowSrc);
                if (keyMat.HasProperty("_Glow"))
                {
                    keyMat.SetColor("_Color", c * 0.90f);
                    keyMat.SetColor("_GlowColor", c);
                    keyMat.SetFloat("_Glow", 0.14f);
                    keyMat.SetFloat("_Boost", 1.12f);
                }
                else
                {
                    keyMat.color = c;
                }
                kr.sharedMaterial = keyMat;
                kr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                Transform beamTr = null;
                Material beamMat = null;
                if (beamSrc != null)
                {
                    var beamGo = new GameObject("piano-beam-" + i);
                    beamGo.transform.SetParent(pianoRoot, false);
                    beamGo.transform.localPosition = new Vector3(PianoX, 0.10f, z);
                    beamGo.transform.localScale = new Vector3(1f, 0.01f, 1f);
                    beamGo.AddComponent<MeshFilter>().sharedMesh = pianoBeamMesh;
                    var br = beamGo.AddComponent<MeshRenderer>();
                    beamMat = new Material(beamSrc);
                    beamMat.SetColor("_Color", new Color(c.r, c.g, c.b, 0f));
                    br.sharedMaterial = beamMat;
                    br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    br.receiveShadows = false;
                    beamGo.SetActive(false);
                    beamTr = beamGo.transform;
                }

                // 日夜皆清晰可见的上升荧光晶钻音符
                var orbGo = new GameObject("piano-orb-" + i);
                orbGo.transform.SetParent(pianoRoot, false);
                orbGo.transform.localPosition = new Vector3(PianoX, 0.55f, z);
                orbGo.AddComponent<MeshFilter>().sharedMesh = pianoOrbMesh;
                var or = orbGo.AddComponent<MeshRenderer>();
                var orbMat = new Material(glowSrc);
                if (orbMat.HasProperty("_Glow"))
                {
                    orbMat.SetColor("_Color", c);
                    orbMat.SetColor("_GlowColor", Color.Lerp(c, Color.white, 0.25f));
                    orbMat.SetFloat("_Glow", 0.92f);
                    orbMat.SetFloat("_Boost", 1.55f);
                }
                else
                {
                    orbMat.color = c;
                }
                or.sharedMaterial = orbMat;
                or.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                orbGo.SetActive(false);

                var ringGo = new GameObject("piano-guide-ring-" + i);
                ringGo.transform.SetParent(pianoRoot, false);
                ringGo.transform.localPosition = new Vector3(PianoX, 0.14f, z);
                ringGo.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                var rr = ringGo.AddComponent<MeshRenderer>();
                rr.sharedMaterial = assets.GetMaterial("gold") ?? glowSrc;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ringGo.SetActive(false);

                pianoKeys.Add(new PianoKeyView
                {
                    Index = i,
                    KeyTransform = keyGo.transform,
                    BeamTransform = beamTr,
                    OrbTransform = orbGo.transform,
                    GuideRingTransform = ringGo.transform,
                    KeyMat = keyMat,
                    BeamMat = beamMat,
                    OrbMat = orbMat,
                    BaseColor = c,
                    Center = new Vector3(PianoX, 0.045f, z),
                    BaseY = 0.032f
                });
            }

            // 点歌台（立在主城东路北侧起点旁 12.2, 0, 1.15）
            Vector3 standPos = new Vector3(PianoX, 0f, 1.15f);
            var standRoot = new GameObject("piano-guide-stand").transform;
            standRoot.SetParent(pianoRoot, false);
            standRoot.localPosition = standPos;

            var post = MeshObject("stand-post", ParkMeshes.RoundedBox(new Vector3(0.16f, 0.92f, 0.16f), 0.03f), new Vector3(0f, 0.46f, 0f), "white", true);
            post.transform.SetParent(standRoot, false);
            var desk = MeshObject("stand-desk", ParkMeshes.RoundedBox(new Vector3(0.68f, 0.46f, 0.08f), 0.03f), new Vector3(0f, 0.96f, 0f), "gold", true);
            desk.transform.SetParent(standRoot, false);
            desk.transform.localRotation = Quaternion.Euler(26f, 180f, 0f);
            pianoGuideStar = Spawn("star", new Vector3(PianoX, 1.38f, 1.15f), 0f, 1.25f);
            if (pianoGuideStar != null) pianoGuideStar.SetParent(pianoRoot, true);

            RegisterInteractiveProp(InteractKind.PropPianoGuide, "点歌小星星", "彩虹钢琴点歌台", standPos, standRoot, 2.35f, 1.95f);
            UpdatePianoGuideRings(0f);
        }

        public void TogglePianoGuide(PartyHud hud)
        {
            pianoGuideActive = !pianoGuideActive;
            pianoMelodyStep = 0;
            PlayUi(pianoGuideActive ? "start" : "click");
            if (pianoGuideActive)
            {
                fx.StarWish(new Vector3(PianoX, 0.6f, 1.15f));
                hud?.Toast("已开启「小星星」点歌指引！踩亮金色提示环演奏完整曲目吧♪");
            }
            else
            {
                hud?.Toast("已切回自由演奏模式，在彩虹琴键上尽情奔跑吧♪");
            }
            UpdatePianoGuideRings(0f);
        }

        public void TriggerPianoKeyVisual(int keyIndex, bool fromLocalPlayer = true, float audioVolume = 1.0f)
        {
            if (keyIndex < 0 || keyIndex >= pianoKeys.Count) return;
            PianoKeyView k = pianoKeys[keyIndex];
            k.PressGlow = 1f;
            ApplyKeyPose(k, 1f);
            if (!MuteWorld)
            {
                float now = Time.time;
                if (now - keyLastAudioTime[keyIndex] >= 0.10f)
                {
                    keyLastAudioTime[keyIndex] = now;
                    Audio?.PlayPianoNote(keyIndex, audioVolume);
                    fx?.MusicNote(k.Center + Vector3.up * 0.25f, k.BaseColor);
                }
                if (now - keyLastPopupTime[keyIndex] >= 0.48f)
                {
                    keyLastPopupTime[keyIndex] = now;
                    PartyHud.Current?.AddPetPopup(
                        k.Center + new Vector3(0.72f, 1.48f + (keyIndex % 2) * 0.36f, 0f),
                        PianoNoteLabels[keyIndex],
                        Color.Lerp(k.BaseColor, Color.white, 0.22f));
                }
            }
            if (fromLocalPlayer && pianoGuideActive && keyIndex == TwinkleMelody[pianoMelodyStep])
            {
                pianoMelodyStep++;
                if (pianoMelodyStep >= TwinkleMelody.Length)
                {
                    pianoMelodyStep = 0;
                    pianoBeamPulseTimer = 1.6f;
                    for (int i = 0; i < pianoKeys.Count; i++)
                    {
                        pianoKeys[i].PressGlow = 1f;
                        ApplyKeyPose(pianoKeys[i], 1f);
                    }
                    PartySettings.AddWalletCoins(15);
                    PartySettings.RecordQuestProgress(6, 1);
                    if (!MuteWorld)
                    {
                        Audio?.Play("go", 0.9f);
                        fx?.SkyFirework(k.Center + Vector3.up * 0.6f);
                        fx?.Confetti(k.Center + Vector3.up * 1.1f);
                        SendWorldAction(PartyWorldActionKind.PianoFinish, 0, k.Center);
                        PartyHud.Current?.SpawnCoinRewardEffect(k.Center + Vector3.up * 0.9f, 15);
                        PartyHud.Current?.Toast("演奏完整首《小星星》♪ 赢得奖励 +15 枚海岛金币！");
                    }
                }
            }
        }

        void UpdateRainbowPiano(float deltaTime)
        {
            if (pianoKeys.Count == 0) return;

            if (pianoGuideStar != null)
            {
                pianoGuideStar.Rotate(0f, (pianoGuideActive ? 75f : 22f) * deltaTime, 0f);
                pianoGuideStar.localPosition = new Vector3(PianoX, 1.38f + Mathf.Sin(Time.time * 2.8f) * 0.06f, 1.15f);
            }

            pianoClearIds.Clear();
            foreach (int aid in actorPianoCooldown.Keys) pianoClearIds.Add(aid);
            for (int i = 0; i < pianoClearIds.Count; i++)
            {
                int aid = pianoClearIds[i];
                float next = actorPianoCooldown[aid] - deltaTime;
                if (next <= 0f) actorPianoCooldown.Remove(aid);
                else actorPianoCooldown[aid] = next;
            }

            foreach (Actor actor in actors.Values)
            {
                if (!actor.IsPlayer || actor.Root == null || !actor.Root.gameObject.activeSelf) continue;
                int hitKey = FindPianoKeyAt(actor.Root.position);
                bool hadPrev = actorLastPianoKey.TryGetValue(actor.Id, out int prevKey);
                if (hitKey >= 0)
                {
                    bool cooling = actorPianoCooldown.ContainsKey(actor.Id);
                    if (!hadPrev || (hitKey != prevKey && !cooling))
                    {
                        actorLastPianoKey[actor.Id] = hitKey;
                        actorPianoCooldown[actor.Id] = 0.06f;
                        TriggerPianoKeyVisual(hitKey, actor.Id == client.PlayerId);
                    }
                }
                else
                {
                    actorLastPianoKey.Remove(actor.Id);
                }
            }

            foreach (PetActor pet in activePets.Values)
            {
                if (pet.Root == null || !pet.Root.gameObject.activeSelf) continue;
                int keyId = -1000 - Mathf.Abs(pet.OwnerId);
                int hitKey = FindPianoKeyAt(pet.Position);
                bool hadPrev = actorLastPianoKey.TryGetValue(keyId, out int prevKey);
                if (hitKey >= 0)
                {
                    if ((!hadPrev || hitKey != prevKey) && !actorPianoCooldown.ContainsKey(keyId))
                    {
                        actorLastPianoKey[keyId] = hitKey;
                        actorPianoCooldown[keyId] = 0.42f;
                        TriggerPianoKeyVisual(hitKey, false, 0.55f);
                    }
                }
                else
                {
                    actorLastPianoKey.Remove(keyId);
                }
            }

            if (pianoBeamPulseTimer > 0f) pianoBeamPulseTimer = Mathf.Max(0f, pianoBeamPulseTimer - deltaTime);
            for (int i = 0; i < pianoKeys.Count; i++)
            {
                PianoKeyView k = pianoKeys[i];
                if (k.PressGlow > 0f) k.PressGlow = Mathf.Max(0f, k.PressGlow - deltaTime * 1.45f);
                float g = Mathf.Max(k.PressGlow, pianoBeamPulseTimer > 0f ? 0.65f : 0f);
                ApplyKeyPose(k, g);
            }

            UpdatePianoGuideRings(Time.time);
        }

        void ApplyKeyPose(PianoKeyView k, float g)
        {
            if (k.KeyTransform != null)
                k.KeyTransform.localPosition = new Vector3(k.Center.x, k.BaseY - g * 0.032f, k.Center.z);

            if (k.KeyMat != null)
            {
                if (k.KeyMat.HasProperty("_Glow"))
                {
                    k.KeyMat.SetFloat("_Glow", Mathf.Lerp(0.14f, 0.94f, g));
                    k.KeyMat.SetFloat("_Boost", Mathf.Lerp(1.06f, 1.38f, g));
                }
                else
                {
                    k.KeyMat.color = Color.Lerp(k.BaseColor, Color.white, g * 0.25f);
                }
            }

            if (k.BeamTransform != null && k.BeamMat != null)
            {
                bool showBeam = g > 0.04f;
                if (k.BeamTransform.gameObject.activeSelf != showBeam)
                    k.BeamTransform.gameObject.SetActive(showBeam);
                if (showBeam)
                {
                    float hScale = 0.42f + g * 0.85f;
                    float xzScale = 0.88f + (1f - g) * 0.22f;
                    k.BeamTransform.localScale = new Vector3(xzScale, hScale, xzScale);
                    k.BeamMat.SetColor("_Color", new Color(k.BaseColor.r, k.BaseColor.g, k.BaseColor.b, Mathf.Clamp01(g * 0.88f)));
                }
            }

            if (k.OrbTransform != null)
            {
                bool showOrb = g > 0.05f;
                if (k.OrbTransform.gameObject.activeSelf != showOrb)
                    k.OrbTransform.gameObject.SetActive(showOrb);
                if (showOrb)
                {
                    float lift = 0.48f + (1f - g * 0.7f) * 1.45f;
                    k.OrbTransform.localPosition = new Vector3(k.Center.x, lift, k.Center.z);
                    k.OrbTransform.localRotation = Quaternion.Euler(0f, Time.time * 140f + k.Index * 35f, 0f);
                    k.OrbTransform.localScale = Vector3.one * (0.65f + g * 0.55f);
                }
            }
        }

        void UpdatePianoGuideRings(float time)
        {
            int targetIdx = pianoGuideActive ? TwinkleMelody[pianoMelodyStep % TwinkleMelody.Length] : -1;
            for (int i = 0; i < pianoKeys.Count; i++)
            {
                Transform ring = pianoKeys[i].GuideRingTransform;
                if (ring == null) continue;
                bool active = i == targetIdx;
                if (ring.gameObject.activeSelf != active) ring.gameObject.SetActive(active);
                if (active)
                {
                    float pulse = 1.0f + Mathf.Sin(time * 5.2f) * 0.14f;
                    ring.localScale = new Vector3(pulse, 1f, pulse);
                    ring.localPosition = new Vector3(pianoKeys[i].Center.x, 0.14f + Mathf.Sin(time * 4.2f) * 0.04f, pianoKeys[i].Center.z);
                }
            }
        }

        static int FindPianoKeyAt(Vector3 pos)
        {
            if (pos.y < -0.25f || pos.y > 0.55f) return -1;
            if (Mathf.Abs(pos.x - PianoX) > 0.84f) return -1;
            if (pos.z < PianoStartZ - 0.40f || pos.z > PianoStartZ + 7 * PianoStepZ + 0.40f) return -1;
            int idx = Mathf.RoundToInt((pos.z - PianoStartZ) / PianoStepZ);
            if (idx < 0 || idx >= 8) return -1;
            float keyCenterZ = PianoStartZ + idx * PianoStepZ;
            return Mathf.Abs(pos.z - keyCenterZ) <= 0.36f ? idx : -1;
        }

        void DisposeRainbowPiano()
        {
            for (int i = 0; i < pianoKeys.Count; i++)
            {
                if (pianoKeys[i].KeyMat != null) Object.Destroy(pianoKeys[i].KeyMat);
                if (pianoKeys[i].BeamMat != null) Object.Destroy(pianoKeys[i].BeamMat);
                if (pianoKeys[i].OrbMat != null) Object.Destroy(pianoKeys[i].OrbMat);
            }
            if (pianoBeamMesh != null) { Object.Destroy(pianoBeamMesh); pianoBeamMesh = null; }
            if (pianoOrbMesh != null) { Object.Destroy(pianoOrbMesh); pianoOrbMesh = null; }
            pianoKeys.Clear();
            actorLastPianoKey.Clear();
            actorPianoCooldown.Clear();
            if (pianoRoot != null) Object.Destroy(pianoRoot.gameObject);
            pianoRoot = null;
            pianoGuideStar = null;
        }
    }
}
