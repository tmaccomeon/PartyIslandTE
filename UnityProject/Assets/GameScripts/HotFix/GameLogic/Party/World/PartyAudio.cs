using System.Collections.Generic;
using TEngine;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public enum PartySfxGroup
    {
        Ui = 0,
        Step = 1,
        Action = 2,
        Impact = 3,
        Ambient = 4,
        Game = 5
    }

    /// <summary>
    /// 声音总管：三段背景音乐（主城、小游戏、结算）交叉淡入淡出；环境声循环；
    /// 音效按组混音、带随机音高、同一种声音短时间内不重复叠加、远处更小声。
    /// 音量读 PartySettings，窗口失去焦点时可静音。
    /// </summary>
    public sealed class PartyAudio
    {
        static readonly float[] GroupGain = { 0.8f, 0.4f, 0.75f, 1f, 0.55f, 1f };

        static readonly Dictionary<string, PartySfxGroup> Groups = new Dictionary<string, PartySfxGroup>
        {
            { "click", PartySfxGroup.Ui }, { "hover", PartySfxGroup.Ui }, { "chat", PartySfxGroup.Ui }, { "open", PartySfxGroup.Ui }, { "close", PartySfxGroup.Ui },
            { "toast", PartySfxGroup.Ui }, { "step", PartySfxGroup.Step },
            { "jump", PartySfxGroup.Action }, { "dash", PartySfxGroup.Action }, { "grab", PartySfxGroup.Action }, { "throw", PartySfxGroup.Action },
            { "emote", PartySfxGroup.Action }, { "respawn", PartySfxGroup.Action },
            { "land", PartySfxGroup.Impact }, { "hit", PartySfxGroup.Impact }, { "spring", PartySfxGroup.Impact }, { "boing", PartySfxGroup.Impact },
            { "scrape", PartySfxGroup.Impact }, { "thud", PartySfxGroup.Impact }, { "chime", PartySfxGroup.Ambient },
            { "coin", PartySfxGroup.Game }, { "countdown", PartySfxGroup.Game }, { "beep", PartySfxGroup.Game }, { "go", PartySfxGroup.Game },
            { "start", PartySfxGroup.Game }, { "end", PartySfxGroup.Game },
            { "park_slide_whoosh", PartySfxGroup.Action }, { "park_swing_whoosh", PartySfxGroup.Action }, { "park_coaster_dive_whee", PartySfxGroup.Action },
            { "park_door_open", PartySfxGroup.Action }, { "park_door_close", PartySfxGroup.Action }, { "park_sit", PartySfxGroup.Action }, { "park_item_pop", PartySfxGroup.Action },
            { "park_land_soft", PartySfxGroup.Impact }, { "park_trampoline_boing", PartySfxGroup.Impact }, { "park_water_splash", PartySfxGroup.Impact }, { "park_coaster_brake", PartySfxGroup.Impact },
            { "park_glass_step", PartySfxGroup.Step },
            { "park_coaster_bell", PartySfxGroup.Game }, { "park_coffee_machine", PartySfxGroup.Game }, { "park_cashier", PartySfxGroup.Game },
            { "pet_coo", PartySfxGroup.Action }, { "pet_eat", PartySfxGroup.Action }, { "pet_jump", PartySfxGroup.Action }, { "pet_poof", PartySfxGroup.Action }
        };

        readonly PartyCatalog assets;
        readonly GameObject root;
        readonly AudioSource[] music = new AudioSource[2];
        readonly AudioSource ambience, belt;
        // 天气：四个循环（小雨、大雨、鸟叫、风）按 WeatherView 给的目标音量淡入淡出，雷声单独一个通道
        readonly AudioSource rainLight, rainHeavy, birds, wind, thunder;
        // 游乐园设施循环音
        readonly AudioSource parkFountain, parkWaterslide, parkCoasterRoll, parkCoasterChain, parkSwingCreak, parkSwim;
        readonly AudioSource beachWaves, campfireLoop;
        float rainLightTarget, rainHeavyTarget, birdsTarget, windTarget, rainDuck;
        float fountainTarget, waterslideTarget, coasterRollTarget, coasterChainTarget, swingCreakTarget, swimTarget, beachWavesTarget, campfireTarget;
        readonly AudioSource[] voices = new AudioSource[10];
        readonly AudioSource[] pianoVoices = new AudioSource[8];
        readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        AudioClip pianoClip, shutterClip;
        int activeMusic = -1, nextVoice, nextPianoVoice, playedThisFrame, frame = -1;
        string currentTrack = "";
        float musicPitch = 1f, beltTarget, pianoDuckTimer;

        static readonly float[] MajorScaleSemitones = { 0f, 2f, 4f, 5f, 7f, 9f, 11f, 12f };

        public PartyAudio(Transform parent, PartyCatalog assets)
        {
            this.assets = assets;
            root = new GameObject("Audio");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < music.Length; i++) music[i] = Source(true);
            ambience = Source(true);
            ambience.clip = assets.GetSound("ambience", 0);
            if (ambience.clip != null) ambience.Play();
            belt = Source(true);
            belt.clip = assets.GetSound("belt", 0);
            belt.volume = 0f;
            if (belt.clip != null) belt.Play();
            for (int i = 0; i < voices.Length; i++) voices[i] = Source(false);
            for (int i = 0; i < pianoVoices.Length; i++) pianoVoices[i] = Source(false);
            beachWaves = WeatherLoop("sfx_beach_waves");
            campfireLoop = WeatherLoop("sfx_campfire_loop");
            rainLight = WeatherLoop("weather_rain_light");
            rainHeavy = WeatherLoop("weather_rain_heavy");
            birds = WeatherLoop("weather_birds");
            wind = WeatherLoop("weather_wind");
            thunder = Source(false);
            thunder.volume = 1f;
            parkFountain = WeatherLoop("park_fountain_loop");
            parkWaterslide = WeatherLoop("park_waterslide_flow_loop");
            parkCoasterRoll = WeatherLoop("park_coaster_roll_loop");
            parkCoasterChain = WeatherLoop("park_coaster_chain_loop");
            parkSwingCreak = WeatherLoop("park_swing_creak_loop");
            parkSwim = WeatherLoop("park_swim_loop");
        }

        public void SetParkAmbient(float fountain, float waterslide, float coasterRoll, float coasterChain, float swingCreak, float swim)
        {
            fountainTarget = Mathf.Clamp01(fountain);
            waterslideTarget = Mathf.Clamp01(waterslide);
            coasterRollTarget = Mathf.Clamp01(coasterRoll);
            coasterChainTarget = Mathf.Clamp01(coasterChain);
            swingCreakTarget = Mathf.Clamp01(swingCreak);
            swimTarget = Mathf.Clamp01(swim);
        }

        AudioSource WeatherLoop(string sound)
        {
            AudioClip clip = assets.GetSound(sound, 0);
            if (clip == null) return null;
            AudioSource source = Source(true);
            source.clip = clip;
            return source;
        }

        /// <summary>
        /// 天气环境声的目标音量（0~1，WeatherView 每帧按当前天气给）。rainAmount 是雨量，用来把原有的环境声压低，免得和雨声叠在一起。
        /// 实际音量 = 目标 × GameModule.Audio.SoundVolume × Master，在 Update 里渐变。
        /// </summary>
        public void SetWeather(float rainLightVolume, float rainHeavyVolume, float birdsVolume, float windVolume, float rainAmount)
        {
            rainLightTarget = rainLightVolume;
            rainHeavyTarget = rainHeavyVolume;
            birdsTarget = birdsVolume;
            windTarget = windVolume;
            rainDuck = Mathf.Clamp01(rainAmount);
        }

        /// <summary>雷声（variant：0 近、1 中、2 远）。由 WeatherView 在闪光之后延迟调用。</summary>
        public void PlayThunder(int variant, float volume)
        {
            float sfx = GameModule.Audio.SoundVolume * Master;
            if (sfx <= 0.001f) return;
            AudioClip clip = assets.GetSound("weather_thunder", variant);
            if (clip == null) return;
            thunder.PlayOneShot(clip, Mathf.Clamp01(volume) * sfx);
            ThunderCount++;
        }

        /// <summary>播过几次雷声（测试和截图日志用）。</summary>
        public int ThunderCount { get; private set; }

        /// <summary>音量向目标靠拢（每秒最多变 0.8）；音量为 0 的循环停掉不占混音通道，要响时再从头播。</summary>
        static void FadeLoop(AudioSource source, float target, float deltaTime)
        {
            if (source == null) return;
            float volume = Mathf.MoveTowards(source.volume, target, deltaTime * 0.8f);
            source.volume = volume;
            if (volume > 0.001f)
            {
                if (!source.isPlaying) source.Play();
            }
            else if (source.isPlaying && target <= 0.001f) source.Stop();
        }

        /// <summary>总开关：0 表示全部静音（登录前的预览画面用）。</summary>
        public float Master = 1f;
        public string CurrentTrack => currentTrack;
        public int PlayedCount { get; private set; }

        AudioSource Source(bool loop)
        {
            var source = root.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        /// <summary>切换背景音乐（"lobby"、"game"、"results"，空字符串表示淡出）。</summary>
        public void SetBeachWaves(float target) => beachWavesTarget = Mathf.Clamp01(target);
        public void SetCampfire(float target) => campfireTarget = Mathf.Clamp01(target);

        public void PlayPianoNote(int keyIndex, float volume = 1.0f)
        {
            float sfx = GameModule.Audio.SoundVolume * Master;
            if (sfx <= 0.001f) return;
            int idx = Mathf.Clamp(keyIndex, 0, MajorScaleSemitones.Length - 1);
            AudioSource src = pianoVoices[nextPianoVoice];
            nextPianoVoice = (nextPianoVoice + 1) % pianoVoices.Length;
            AudioClip clip = assets.GetSound("piano_note", idx);
            float gain = Mathf.Clamp01(volume) * sfx * GroupGain[(int)PartySfxGroup.Game];
            src.volume = 1f;
            if (clip != null)
            {
                src.pitch = 1f;
                src.PlayOneShot(clip, gain);
            }
            else
            {
                if (pianoClip == null) pianoClip = BuildPianoNoteClip();
                src.pitch = Mathf.Pow(2f, MajorScaleSemitones[idx] / 12f);
                src.PlayOneShot(pianoClip, gain);
            }
            pianoDuckTimer = 1.35f;
            PlayedCount++;
        }

        public void PlayShutter(float volume = 0.85f)
        {
            float sfx = GameModule.Audio.SoundVolume * Master;
            if (sfx <= 0.001f) return;
            if (shutterClip == null) shutterClip = BuildShutterClip();
            AudioSource src = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            src.pitch = 1f;
            src.volume = 1f;
            src.PlayOneShot(shutterClip, Mathf.Clamp01(volume) * sfx * GroupGain[(int)PartySfxGroup.Ui]);
            PlayedCount++;
        }

        static AudioClip BuildPianoNoteClip()
        {
            const int sampleRate = 44100;
            const float dur = 0.85f;
            int len = (int)(sampleRate * dur);
            float[] data = new float[len];
            const float f0 = 523.251f; // C5
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sampleRate;
                float attack = Mathf.Clamp01(t / 0.004f);
                float tail = t < dur - 0.015f ? 1f : Mathf.Clamp01((dur - t) / 0.015f);
                float wave = Mathf.Sin(2f * Mathf.PI * (f0 * 0.5f) * t) * 0.16f * Mathf.Exp(-t * 3.4f)
                           + Mathf.Sin(2f * Mathf.PI * f0 * t) * 0.78f * Mathf.Exp(-t * 2.8f)
                           + Mathf.Sin(2f * Mathf.PI * (f0 * 2f) * t) * 0.34f * Mathf.Exp(-t * 4.6f)
                           + Mathf.Sin(2f * Mathf.PI * (f0 * 3f) * t) * 0.18f * Mathf.Exp(-t * 6.8f)
                           + Mathf.Sin(2f * Mathf.PI * (f0 * 4f) * t) * 0.09f * Mathf.Exp(-t * 9.5f);
                data[i] = wave * attack * tail * 0.82f;
            }
            AudioClip clip = AudioClip.Create("party_piano_c5", len, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip BuildShutterClip()
        {
            const int sampleRate = 44100;
            int len = (int)(sampleRate * 0.14f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sampleRate;
                float clickA = t < 0.025f ? Mathf.Exp(-t * 160f) * Mathf.Sin(t * 2400f) : 0f;
                float clickB = t > 0.045f ? Mathf.Exp(-(t - 0.045f) * 140f) * Mathf.Sin((t - 0.045f) * 3200f) : 0f;
                data[i] = (clickA + clickB * 0.85f) * 0.45f;
            }
            AudioClip clip = AudioClip.Create("party_shutter", len, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Dispose()
        {
            if (pianoClip != null) { Object.Destroy(pianoClip); pianoClip = null; }
            if (shutterClip != null) { Object.Destroy(shutterClip); shutterClip = null; }
        }

        public void SetMusic(string track)
        {
            if (track == currentTrack) return;
            currentTrack = track;
            if (string.IsNullOrEmpty(track))
            {
                activeMusic = -1;
                return;
            }
            AudioClip clip = assets.GetSound("music_" + track, 0) ?? assets.GetSound("park_music_" + track, 0);
            if (clip == null) return;
            activeMusic = activeMusic == 0 ? 1 : 0;
            music[activeMusic].clip = clip;
            music[activeMusic].volume = 0f;
            music[activeMusic].Play();
        }

        /// <summary>音乐速度：最后 10 秒加快一点制造紧张感。</summary>
        public void SetMusicPitch(float pitch) => musicPitch = pitch;

        /// <summary>离传送带多近（0~1），决定传送带嗡嗡声的音量。</summary>
        public void SetBeltProximity(float value) => beltTarget = Mathf.Clamp01(value);

        public void Update(float deltaTime)
        {
            bool muted = PartySettings.MuteOnFocusLoss && !Application.isFocused;
            AudioListener.volume = muted ? 0f : 1f;
            if (pianoDuckTimer > 0f) pianoDuckTimer = Mathf.Max(0f, pianoDuckTimer - deltaTime);
            float pianoDuck = pianoDuckTimer > 0f ? Mathf.Lerp(1f, 0.52f, Mathf.Clamp01(pianoDuckTimer * 2.5f)) : 1f;
            float musicVolume = GameModule.Audio.MusicVolume * Master * 0.55f * pianoDuck;
            for (int i = 0; i < music.Length; i++)
            {
                float target = i == activeMusic ? musicVolume : 0f;
                music[i].volume = Mathf.MoveTowards(music[i].volume, target, deltaTime * 0.6f);
                music[i].pitch = Mathf.MoveTowards(music[i].pitch, musicPitch, deltaTime * 0.3f);
                if (i != activeMusic && music[i].volume <= 0.001f && music[i].isPlaying) music[i].Stop();
            }
            float sfx = GameModule.Audio.SoundVolume * Master;
            ambience.volume = Mathf.MoveTowards(ambience.volume, sfx * GroupGain[(int)PartySfxGroup.Ambient] * 0.7f * Mathf.Lerp(1f, 0.35f, rainDuck), deltaTime);
            FadeLoop(rainLight, rainLightTarget * sfx, deltaTime);
            FadeLoop(rainHeavy, rainHeavyTarget * sfx, deltaTime);
            FadeLoop(birds, birdsTarget * sfx, deltaTime);
            FadeLoop(wind, windTarget * sfx, deltaTime);
            FadeLoop(parkFountain, fountainTarget * sfx * 0.45f, deltaTime);
            FadeLoop(parkWaterslide, waterslideTarget * sfx * 0.45f, deltaTime);
            FadeLoop(parkCoasterRoll, coasterRollTarget * sfx * 0.5f, deltaTime);
            FadeLoop(parkCoasterChain, coasterChainTarget * sfx * 0.45f, deltaTime);
            FadeLoop(parkSwingCreak, swingCreakTarget * sfx * 0.3f, deltaTime);
            FadeLoop(parkSwim, swimTarget * sfx * 0.45f, deltaTime);
            FadeLoop(beachWaves, beachWavesTarget * sfx * 0.38f, deltaTime);
            FadeLoop(campfireLoop, campfireTarget * sfx * 0.55f, deltaTime);
            belt.volume = Mathf.MoveTowards(belt.volume, sfx * beltTarget * 0.35f, deltaTime * 1.5f);
        }

        /// <summary>播放一个音效。distance 是声源到自己角色的距离（界面音传 0）。</summary>
        public void Play(string name, float volume = 1f, float distance = 0f, int variant = 0)
        {
            PartySfxGroup group = Groups.TryGetValue(name, out PartySfxGroup g0) ? g0 : PartySfxGroup.Action;
            float sfx = (group == PartySfxGroup.Ui ? GameModule.Audio.UISoundVolume : GameModule.Audio.SoundVolume) * Master;
            if (sfx <= 0.001f) return;
            AudioClip clip = assets.GetSound(name, variant);
            if (clip == null) return;
            float falloff = Mathf.Clamp01(1f - distance / 26f);
            falloff *= falloff;
            if (falloff < 0.02f) return;

            // 同一种声音 60 毫秒内只响一次；一帧最多 5 个，避免一堆声音叠在一起刺耳
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(name, out float last) && now - last < 0.06f) return;
            if (frame != Time.frameCount)
            {
                frame = Time.frameCount;
                playedThisFrame = 0;
            }
            if (++playedThisFrame > 5) return;
            lastPlayed[name] = now;

            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            voice.pitch = group == PartySfxGroup.Ui || group == PartySfxGroup.Game ? 1f : Random.Range(0.92f, 1.08f);
            voice.volume = 1f;
            voice.PlayOneShot(clip, volume * falloff * sfx * GroupGain[(int)group]);
            PlayedCount++;
        }
    }
}
