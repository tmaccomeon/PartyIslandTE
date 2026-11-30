using System;
using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 可以用脚本编排的假触点源：事先排好“第几秒哪根手指从哪划到哪”，之后每帧 Refresh 按时间放出来。
    /// 不依赖 UnityEngine.Input 和 EventSystem，自动截图、EditMode 测试、命令行里都能用。
    ///
    /// 用法：
    ///   var touches = new ScriptedTouchSource { ScreenSize = new Vector2(1600, 900), Dpi = 160f };
    ///   touches.Drag(0, stickCenter, stickCenter + new Vector2(80, 0), 0.5f, 2f);   // 0.5 秒起推摇杆 2 秒
    ///   touches.Tap(1, jumpButtonCenter, 1.0f);                                      // 第 1 秒点一下跳
    ///   touches.Pinch(2, 3, new Vector2(1200, 450), 100f, 300f, 3f, 1f);             // 第 3 秒双指张开
    ///   var input = new TouchInput(touches);
    /// 同一个手指编号的两段笔画在时间上不能重叠。
    /// </summary>
    public sealed class ScriptedTouchSource : ITouchSource
    {
        /// <summary>一根手指从按下到抬起的整段轨迹。</summary>
        public sealed class Stroke
        {
            internal readonly int Id;
            internal readonly float StartTime;
            internal readonly List<float> Times = new List<float>();
            internal readonly List<Vector2> Positions = new List<Vector2>();
            /// <summary>0 还没开始，1 按着，2 已抬起。</summary>
            internal int State;

            internal Stroke(int id, float startTime, Vector2 position)
            {
                Id = id;
                StartTime = startTime;
                Times.Add(0f);
                Positions.Add(position);
            }

            /// <summary>从按下到抬起的总时长（秒）。</summary>
            public float Duration => Times[Times.Count - 1];

            /// <summary>用 duration 秒匀速移到 position。</summary>
            public Stroke MoveTo(Vector2 position, float duration)
            {
                Times.Add(Duration + Mathf.Max(0f, duration));
                Positions.Add(position);
                return this;
            }

            /// <summary>原地按住 duration 秒。</summary>
            public Stroke Hold(float duration)
            {
                return MoveTo(Positions[Positions.Count - 1], duration);
            }

            internal Vector2 Sample(float localTime)
            {
                if (localTime <= 0f) return Positions[0];
                for (int i = 1; i < Times.Count; i++)
                {
                    if (localTime <= Times[i])
                    {
                        float span = Times[i] - Times[i - 1];
                        float k = span > 0f ? (localTime - Times[i - 1]) / span : 1f;
                        return Vector2.Lerp(Positions[i - 1], Positions[i], k);
                    }
                }
                return Positions[Positions.Count - 1];
            }
        }

        readonly List<Stroke> strokes = new List<Stroke>();
        readonly List<TouchPoint> points = new List<TouchPoint>(10);
        float time;

        /// <summary>假装的屏幕大小。截图时用 UseRealScreen() 换成真实窗口大小。</summary>
        public Vector2 ScreenSize { get; set; } = new Vector2(1600f, 900f);

        /// <summary>假装的屏幕密度。</summary>
        public float Dpi { get; set; } = 160f;

        /// <summary>“这个位置有别的界面吗”的判定。不设就是都没有。</summary>
        public Func<Vector2, bool> UiHitTest;

        /// <summary>脚本已经走到第几秒。</summary>
        public float Elapsed => time;

        public int Count => points.Count;

        public TouchPoint Get(int index) => points[index];

        public bool IsOverUI(Vector2 screenPosition) => UiHitTest != null && UiHitTest(screenPosition);

        /// <summary>所有笔画都已经抬起。</summary>
        public bool IsDone
        {
            get
            {
                for (int i = 0; i < strokes.Count; i++)
                    if (strokes[i].State != 2) return false;
                return true;
            }
        }

        /// <summary>用真实窗口的大小和密度（自动截图时调用，这样假触点的坐标和画面对得上）。</summary>
        public void UseRealScreen()
        {
            ScreenSize = new Vector2(Screen.width, Screen.height);
            Dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
        }

        /// <summary>清空脚本，时间归零。</summary>
        public void Clear()
        {
            strokes.Clear();
            points.Clear();
            time = 0f;
        }

        /// <summary>新开一段笔画：第 startTime 秒手指 id 在 position 按下。之后用 MoveTo、Hold 接着排。</summary>
        public Stroke Begin(int id, Vector2 position, float startTime)
        {
            var stroke = new Stroke(id, startTime, position);
            strokes.Add(stroke);
            return stroke;
        }

        /// <summary>点一下：按住 hold 秒后抬起。</summary>
        public Stroke Tap(int id, Vector2 position, float startTime, float hold = 0.08f)
        {
            return Begin(id, position, startTime).Hold(hold);
        }

        /// <summary>拖动：用 duration 秒从 from 划到 to，然后抬起。</summary>
        public Stroke Drag(int id, Vector2 from, Vector2 to, float startTime, float duration)
        {
            return Begin(id, from, startTime).MoveTo(to, duration);
        }

        /// <summary>
        /// 双指捏合或张开：两根手指以 center 为中点，间距从 startSpread 变到 endSpread（像素）。
        /// angleDegrees 是两指连线和水平方向的夹角。
        /// </summary>
        public void Pinch(int idA, int idB, Vector2 center, float startSpread, float endSpread, float startTime, float duration, float angleDegrees = 0f)
        {
            float rad = angleDegrees * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            Begin(idA, center + direction * (startSpread * 0.5f), startTime).MoveTo(center + direction * (endSpread * 0.5f), duration);
            Begin(idB, center - direction * (startSpread * 0.5f), startTime).MoveTo(center - direction * (endSpread * 0.5f), duration);
        }

        /// <summary>
        /// 往前走 deltaTime 秒，生成这一帧的触点表。
        /// 每段笔画至少占两帧：第一帧报 Began（位置是起点），之后报 Held，到时间后报一帧 Ended（位置是终点）。
        /// </summary>
        public void Refresh(float deltaTime)
        {
            time += Mathf.Max(0f, deltaTime);
            points.Clear();
            for (int i = 0; i < strokes.Count; i++)
            {
                Stroke stroke = strokes[i];
                if (stroke.State == 2) continue;
                float local = time - stroke.StartTime;
                if (stroke.State == 0)
                {
                    if (local < 0f) continue;
                    stroke.State = 1;
                    points.Add(new TouchPoint { Id = stroke.Id, Position = stroke.Positions[0], Phase = TouchPointPhase.Began });
                }
                else if (local >= stroke.Duration)
                {
                    stroke.State = 2;
                    points.Add(new TouchPoint { Id = stroke.Id, Position = stroke.Positions[stroke.Positions.Count - 1], Phase = TouchPointPhase.Ended });
                }
                else
                {
                    points.Add(new TouchPoint { Id = stroke.Id, Position = stroke.Sample(local), Phase = TouchPointPhase.Held });
                }
            }
        }
    }
}
