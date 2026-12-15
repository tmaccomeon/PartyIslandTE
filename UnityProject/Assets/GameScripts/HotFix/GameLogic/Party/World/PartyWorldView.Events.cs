using System.Collections.Generic;
using LobbySync.Physics;
using LobbySync.Unity;
using TEngine;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public sealed partial class PartyWorldView
    {
        void Play(string sound, Vector3 at, float volume, int variant)
        {
            if (MuteWorld) return;
            float distance = TryGetActorPosition(client.PlayerId, out Vector3 me) ? Vector3.Distance(me, at) : 0f;
            Audio.Play(sound, volume, distance, variant);
        }

        /// <summary>播放界面音效（点击、提示）。</summary>
        public void PlayUi(string sound) => Audio.Play(sound, 0.9f);

        float DistanceToLocal(Vector3 at) => TryGetActorPosition(client.PlayerId, out Vector3 me) ? Vector3.Distance(me, at) : 100f;

        void HandleEvents()
        {
            IReadOnlyList<PartyEvent> events = sim.Events;
            for (int i = 0; i < events.Count; i++)
            {
                PartyEvent e = events[i];
                Vector3 at = e.Position.ToVector3();
                actors.TryGetValue(e.A, out Actor actor);
                OnEvent?.Invoke(e, at);
                switch (e.Kind)
                {
                    case PartyEventKind.Jump:
                        if (actor != null)
                        {
                            bool dbl = e.B > 0;
                            actor.Squash = dbl ? -0.32f : -0.25f;
                            if (dbl)
                            {
                                actor.FlipDuration = 0.42f;
                                actor.FlipTimer = 0.42f;
                            }
                        }
                        Play("jump", at, 0.5f, e.A);
                        if (e.B > 0)
                        {
                            Play("spring", at, 0.35f, e.A + 17);
                            fx?.DoubleJump(at);
                        }
                        break;
                    case PartyEventKind.Land:
                        if (actor != null)
                        {
                            actor.Squash = 0.3f;
                            actor.FlipTimer = 0f;
                        }
                        fx.Dust(at, 6);
                        Play("land", at, 0.6f, sim.Frame);
                        break;
                    case PartyEventKind.Dash:
                        fx.DashBurst(at);
                        Play("whoosh", at, 0.8f, e.A);
                        if (e.A == client.PlayerId) Rig.AddShake(0.09f);
                        break;
                    case PartyEventKind.Hit:
                        fx.Hit(at);
                        Play("hit", at, 1f, sim.Frame);
                        // 顿帧：撞击双方的动作定格一瞬间；离得近时镜头震一下
                        if (actor != null) actor.Freeze = 0.09f;
                        if (actors.TryGetValue(e.B, out Actor victim))
                        {
                            victim.Freeze = 0.09f;
                            victim.Squash = 0.3f;
                            PartyPlayer victimPlayer = sim.GetPlayer(e.B);
                            if (victimPlayer != null && victimPlayer.State == PartyPlayerState.Stunned)
                            {
                                if (victim.Root != null) fx.Dizzy(victim.Root);
                                else fx.Dizzy(at + Vector3.up * 0.25f);
                            }
                        }
                        Rig.AddShake(Mathf.Clamp01(1.2f - DistanceToLocal(at) / 8f) * 0.7f);
                        break;
                    case PartyEventKind.Spring:
                        fx.Spring(at);
                        if (e.B >= 0 && e.B < springKick.Length) springKick[e.B] = 1f;
                        if (actor != null) actor.Squash = -0.3f;
                        Play("spring", at, 0.8f, e.B);
                        break;
                    case PartyEventKind.Grab:
                        Play("grab", at, 0.7f, e.A);
                        break;
                    case PartyEventKind.Throw:
                        fx.DashBurst(at + Vector3.up * 0.5f);
                        fx.Emit("spark", at + Vector3.up * 1.1f, 10);
                        Play("whoosh", at, 0.9f, e.A);
                        if (e.A == client.PlayerId) Rig.AddShake(0.08f);
                        break;
                    case PartyEventKind.Coin:
                        fx.Coin(at);
                        Play("coin", at, 0.9f, e.B);
                        break;
                    case PartyEventKind.Respawn:
                        fx.Respawn(at);
                        Play("respawn", at, 0.7f, e.A);
                        break;
                    case PartyEventKind.Emote:
                        Play("emote", at, 0.5f, e.B);
                        break;
                    case PartyEventKind.GameCountdown:
                        Audio.Play("start", 0.8f);
                        break;
                    case PartyEventKind.GameStart:
                        fx.Confetti(at);
                        Audio.Play("go", 1f);
                        break;
                    case PartyEventKind.GameEnd:
                        fx.Confetti(at);
                        fx.Confetti(at + new Vector3(3f, 0f, 2f));
                        fx.Confetti(at + new Vector3(-3f, 0f, -2f));
                        Audio.Play("end", 1f);
                        break;
                    case PartyEventKind.RideEnter:
                    {
                        var kind = (Rides.RideKind)e.B;
                        if (kind == Rides.RideKind.Slide) Play("park_slide_whoosh", at, 0.8f, e.A);
                        else if (kind == Rides.RideKind.WaterSlide)
                        {
                            fx.WaterSplash(at, 6);
                            Play("park_slide_whoosh", at, 0.85f, e.A);
                        }
                        else if (kind == Rides.RideKind.Seat) Play("park_sit", at, 0.6f, e.A);
                        else Play("grab", at, 0.65f, e.A);
                        break;
                    }
                    case PartyEventKind.RideExit:
                    {
                        var kind = (Rides.RideKind)e.B;
                        if (kind == Rides.RideKind.WaterSlide)
                        {
                            fx.WaterSplash(at, 26);
                            fx.FountainJet(at + Vector3.up * 0.15f, 12);
                            Play("park_water_splash", at, 1.0f, e.A);
                            if (e.A == client.PlayerId) Rig.AddShake(0.30f);
                        }
                        else if (kind == Rides.RideKind.Slide)
                        {
                            fx.Confetti(at + Vector3.up * 0.55f);
                            fx.Dust(at, 10);
                            Play("park_land_soft", at, 0.85f, e.A);
                            if (e.A == client.PlayerId) Rig.AddShake(0.12f);
                        }
                        else Play("jump", at, 0.45f, e.A);
                        break;
                    }
                    case PartyEventKind.Bounce:
                        if (e.B >= 0 && e.B < parkTrampolines.Count)
                        {
                            parkTrampolines[e.B].BounceTimer = 0.45f;
                            parkTrampolines[e.B].BounceStrength = Mathf.Clamp(e.C / 12000f, 0.45f, 1.4f);
                        }
                        fx.Spring(at);
                        if (actor != null)
                        {
                            actor.Squash = -0.35f;
                            if (e.C >= 11500)
                            {
                                actor.FlipDuration = 0.55f;
                                actor.FlipTimer = 0.55f;
                            }
                        }
                        if (e.C >= 11500)
                        {
                            fx.DoubleJump(at);
                            if (e.A == client.PlayerId) Rig.AddShake(0.24f);
                            Play("spring", at, 0.55f, e.A);
                        }
                        Play("park_trampoline_boing", at, Mathf.Clamp(e.C / 13500f, 0.75f, 1.0f), e.B);
                        break;
                    case PartyEventKind.Fountain:
                        fx.FountainJet(at, 8);
                        Play("park_water_splash", at, 0.75f, e.B);
                        break;
                    case PartyEventKind.WaterEnter:
                        fx.WaterSplash(at, e.B >= 2 ? 14 : 7);
                        Play("park_water_splash", at, e.B >= 2 ? 0.9f : 0.6f, e.A);
                        break;
                    case PartyEventKind.WaterExit:
                        fx.WaterSplash(at, 6);
                        break;
                    case PartyEventKind.WaterLeap:
                        fx.WaterSplash(at, 10);
                        Play("park_water_splash", at, 0.7f, e.A);
                        break;
                    case PartyEventKind.ItemGet:
                        Play(e.C / 100 == (int)Rides.CarryKind.Drink ? "park_coffee_machine" : "park_item_pop", at, 0.8f, e.B);
                        break;
                    case PartyEventKind.ItemCheckout:
                        fx.Coin(at + Vector3.up * 0.8f);
                        Play("park_cashier", at, 0.85f, e.B);
                        break;
                    case PartyEventKind.ItemDrop:
                        Play("park_item_pop", at, 0.6f, e.B);
                        break;
                    case PartyEventKind.ItemExpire:
                        fx.Dust(at + Vector3.up * 0.5f, 3);
                        break;
                    case PartyEventKind.SwingPush:
                        Play("park_swing_whoosh", at, 0.75f, e.B);
                        break;
                    case PartyEventKind.CoasterDepart:
                        Play("park_coaster_bell", at, 0.95f, e.A);
                        break;
                    case PartyEventKind.CoasterArrive:
                        Play("park_coaster_brake", at, 0.9f, e.A);
                        break;
                    case PartyEventKind.HomeTeleport:
                        fx.BalloonWarp(at + Vector3.up * 0.35f);
                        Play("spring", at, 0.85f, e.A);
                        break;
                    case PartyEventKind.ModeChanged:
                        Play("click", at, 0.7f, e.B);
                        break;
                    case PartyEventKind.CrownPickup:
                        fx.Confetti(at + Vector3.up * 0.4f);
                        Play("spring", at, 0.95f, e.A);
                        break;
                    case PartyEventKind.CrownPoint:
                        fx.Coin(at);
                        Play("coin", at, 0.8f, e.B);
                        break;
                    case PartyEventKind.TurfFlip:
                        TriggerTurfFlipVisual(e.B);
                        fx.Dust(at, 4);
                        Play("park_item_pop", at, 0.48f, e.B);
                        break;
                    case PartyEventKind.SpeedBoost:
                        fx.Spring(at);
                        if (actor != null) actor.Squash = -0.22f;
                        Play("race_boost", at, 0.85f, e.A);
                        break;
                }
            }
        }    }
}
