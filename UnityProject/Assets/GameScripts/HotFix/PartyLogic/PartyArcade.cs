using System;

namespace LobbySync.Demo.PartyIsland
{
    public enum ArcadeMoleKind : byte
    {
        None = 0,
        CutePet = 1,
        GoldenPet = 2,
        SleepyBee = 3
    }

    public struct ArcadeHoleState
    {
        public ArcadeMoleKind Kind;
        public float TimeLeft;
        public float MaxTime;
        public int Variant;
        public bool Whacked;
        public float FeedbackTimer;
        public string FeedbackText;
    }

    /// <summary>
    /// 嘉年华「萌宠打地鼠」纯 C# 玩法核心（不依赖 UnityEngine，前后端测试共用）：
    /// 9 个草坪洞穴随机冒出可爱萌宠（+10）、皇冠金宠（+25）与呼呼大睡的小蜜蜂（-5）；
    /// 连击 >= 3 次触发 +5 连击加分，每局 20 秒并按分数折算发放海岛金币（5~30 币）。
    /// </summary>
    public sealed class PartyArcadeGame
    {
        public const int HoleCount = 9;
        public const float RoundDuration = 20f;

        public static readonly string[] PetIcons = { "小狗", "小兔", "小猪", "小鸡", "企鹅", "熊猫", "金宠", "蜜蜂" };

        public readonly ArcadeHoleState[] Holes = new ArcadeHoleState[HoleCount];

        public bool Running { get; private set; }
        public bool Finished { get; private set; }
        public float TimeLeft { get; private set; }
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int Hits { get; private set; }

        uint rng = 2463534242u;
        float spawnTimer;

        public void Start(int seed = 1)
        {
            rng = (uint)(Math.Abs(seed) * 2654435761u + 97531u) | 1u;
            Running = true;
            Finished = false;
            TimeLeft = RoundDuration;
            Score = 0;
            Combo = 0;
            MaxCombo = 0;
            Hits = 0;
            spawnTimer = 0.25f;
            for (int i = 0; i < HoleCount; i++) Holes[i] = default;

            // 开局立刻冒出 2 只友好萌宠，让小朋友一打开就能直接上手拍
            TrySpawnOne(false);
            TrySpawnOne(false);
        }

        public void Tick(float deltaTime)
        {
            if (!Running || deltaTime <= 0f) return;

            TimeLeft -= deltaTime;
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                Running = false;
                Finished = true;
                for (int i = 0; i < HoleCount; i++)
                {
                    Holes[i].Kind = ArcadeMoleKind.None;
                    Holes[i].TimeLeft = 0f;
                    Holes[i].FeedbackTimer = 0f;
                }
                return;
            }

            for (int i = 0; i < HoleCount; i++)
            {
                if (Holes[i].FeedbackTimer > 0f)
                {
                    Holes[i].FeedbackTimer -= deltaTime;
                    if (Holes[i].FeedbackTimer <= 0f)
                    {
                        Holes[i].FeedbackTimer = 0f;
                        Holes[i].FeedbackText = null;
                    }
                }
                if (Holes[i].Kind == ArcadeMoleKind.None) continue;
                Holes[i].TimeLeft -= deltaTime;
                if (Holes[i].TimeLeft <= 0f)
                {
                    if (!Holes[i].Whacked && (Holes[i].Kind == ArcadeMoleKind.CutePet || Holes[i].Kind == ArcadeMoleKind.GoldenPet))
                        Combo = 0;
                    Holes[i].Kind = ArcadeMoleKind.None;
                    Holes[i].TimeLeft = 0f;
                    Holes[i].Whacked = false;
                }
            }

            int active = 0;
            for (int i = 0; i < HoleCount; i++)
                if (Holes[i].Kind != ArcadeMoleKind.None) active++;
            if (active <= 1 && spawnTimer > 0.24f) spawnTimer = 0.24f;

            spawnTimer -= deltaTime;
            if (spawnTimer <= 0f)
            {
                float progress = 1f - TimeLeft / RoundDuration;
                spawnTimer = 0.72f - progress * 0.26f;
                TrySpawnOne(true);
                if (progress > 0.35f && NextRange(100) < 42)
                    TrySpawnOne(true);
            }
        }

        public bool HitHole(int index, out ArcadeMoleKind hitKind, out int pointsDelta, out bool comboBonus)
        {
            hitKind = ArcadeMoleKind.None;
            pointsDelta = 0;
            comboBonus = false;
            if (!Running || index < 0 || index >= HoleCount) return false;

            ref ArcadeHoleState hole = ref Holes[index];
            if (hole.Kind == ArcadeMoleKind.None || hole.Whacked)
                return false;

            hitKind = hole.Kind;
            hole.Whacked = true;
            hole.TimeLeft = Math.Min(hole.TimeLeft, 0.22f);

            if (hitKind == ArcadeMoleKind.SleepyBee)
            {
                Combo = 0;
                int before = Score;
                Score = Math.Max(0, Score - 5);
                pointsDelta = Score - before;
                hole.FeedbackTimer = 0.65f;
                hole.FeedbackText = "嗡嗡 -5";
            }
            else
            {
                Combo++;
                if (Combo > MaxCombo) MaxCombo = Combo;
                Hits++;
                comboBonus = Combo >= 3;
                int basePts = hitKind == ArcadeMoleKind.GoldenPet ? 25 : 10;
                pointsDelta = basePts + (comboBonus ? 5 : 0);
                Score += pointsDelta;
                hole.FeedbackTimer = 0.65f;
                hole.FeedbackText = hitKind == ArcadeMoleKind.GoldenPet
                    ? (comboBonus ? "金宠连击 +" + pointsDelta : "金宠 +" + pointsDelta)
                    : (comboBonus ? "连击 +" + pointsDelta : "+" + pointsDelta);
            }
            return true;
        }

        public static int ComputeCoinReward(int score)
        {
            if (score <= 0) return 5;
            int coins = 5 + score / 15;
            if (coins > 30) coins = 30;
            return coins;
        }

        void TrySpawnOne(bool allowBee)
        {
            int activeCount = 0;
            int freeCount = 0;
            for (int i = 0; i < HoleCount; i++)
            {
                if (Holes[i].Kind != ArcadeMoleKind.None) activeCount++;
                else if (Holes[i].FeedbackTimer <= 0f) freeCount++;
            }
            if (activeCount >= 4 || freeCount <= 0) return;

            int pickOrder = NextRange(freeCount);
            int slot = -1;
            for (int i = 0; i < HoleCount; i++)
            {
                if (Holes[i].Kind != ArcadeMoleKind.None || Holes[i].FeedbackTimer > 0f) continue;
                if (pickOrder-- == 0) { slot = i; break; }
            }
            if (slot < 0) return;

            int roll = NextRange(100);
            ArcadeMoleKind kind = ArcadeMoleKind.CutePet;
            if (roll < 20) kind = ArcadeMoleKind.GoldenPet;
            else if (allowBee && roll >= 86) kind = ArcadeMoleKind.SleepyBee;

            float progress = 1f - TimeLeft / RoundDuration;
            float stay = (kind == ArcadeMoleKind.GoldenPet ? 1.15f : 1.55f) - progress * 0.32f;
            if (stay < 0.85f) stay = 0.85f;

            int variant = 6;
            if (kind == ArcadeMoleKind.SleepyBee)
            {
                variant = 7;
            }
            else if (kind == ArcadeMoleKind.CutePet)
            {
                int usedMask = 0;
                for (int i = 0; i < HoleCount; i++)
                    if (Holes[i].Kind == ArcadeMoleKind.CutePet)
                        usedMask |= 1 << (Math.Abs(Holes[i].Variant) % 6);
                variant = NextRange(6);
                for (int k = 0; k < 6 && (usedMask & (1 << variant)) != 0; k++)
                    variant = (variant + 1) % 6;
            }

            Holes[slot] = new ArcadeHoleState
            {
                Kind = kind,
                TimeLeft = stay,
                MaxTime = stay,
                Variant = variant,
                Whacked = false,
                FeedbackTimer = 0f,
                FeedbackText = null
            };
        }

        int NextRange(int maxExclusive)
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (int)(rng % (uint)maxExclusive);
        }
    }
}
