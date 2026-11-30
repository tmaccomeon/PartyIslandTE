using System.Collections.Generic;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Samples.LobbyDemo
{
    /// <summary>
    /// 一个客户端的表现层：只读它自己那份逻辑世界，把每个玩家画成一个胶囊，并在逻辑帧之间插值。
    /// 这里不做任何会影响逻辑的事。
    /// </summary>
    public sealed class LobbyClientView
    {
        sealed class AvatarView
        {
            public GameObject Root;
            public InterpolatedVector3 Position;
            public Vector3 Facing = Vector3.forward;
            public bool Seen;
        }

        readonly LobbyDemoClient client;
        readonly Transform root;
        readonly Dictionary<int, AvatarView> avatars = new Dictionary<int, AvatarView>();
        readonly List<int> removeScratch = new List<int>();

        public LobbyClientView(LobbyDemoClient client, Vector3 worldOffset, Rect viewport, string label)
        {
            this.client = client;
            root = new GameObject("ClientView " + label).transform;
            root.position = worldOffset;

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(root, false);
            float size = client.Sim.Physics.Config.WorldHalfExtent.ToFloat() * 2f;
            ground.transform.localScale = new Vector3(size, 0.2f, size);
            ground.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            DemoMaterials.Paint(ground, new Color(0.55f, 0.75f, 0.55f));

            IReadOnlyList<FixBox> boxes = client.Sim.Physics.Boxes;
            for (int i = 0; i < boxes.Count; i++)
            {
                Vector3 min = boxes[i].Min.ToVector3(), max = boxes[i].Max.ToVector3();
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "Box " + i;
                box.transform.SetParent(root, false);
                box.transform.localScale = max - min;
                box.transform.localPosition = (min + max) * 0.5f;
                DemoMaterials.Paint(box, new Color(0.8f, 0.6f, 0.35f));
            }

            var cameraObject = new GameObject("Camera " + label);
            cameraObject.transform.SetParent(root, false);
            Camera = cameraObject.AddComponent<Camera>();
            Camera.rect = viewport;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.6f, 0.8f, 0.95f);
            Camera.transform.localPosition = new Vector3(0f, 14f, -16f);
            Camera.transform.localRotation = Quaternion.Euler(40f, 0f, 0f);

            client.Sync.OnFrameApplied += _ => Capture(false);
            client.Sync.OnSnapshotLoaded += () => Capture(true);
        }

        public Camera Camera { get; }
        public LobbyDemoClient Client => client;
        public int AvatarCount => avatars.Count;

        public bool TryGetAvatarPosition(int playerId, out Vector3 localPosition)
        {
            if (avatars.TryGetValue(playerId, out AvatarView view))
            {
                localPosition = view.Root.transform.localPosition;
                return true;
            }
            localPosition = default;
            return false;
        }

        void Capture(bool snap)
        {
            foreach (AvatarView view in avatars.Values) view.Seen = false;

            IReadOnlyList<FixBody> bodies = client.Sim.Physics.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody body = bodies[i];
                Vector3 position = body.Position.ToVector3();
                if (!avatars.TryGetValue(body.Id, out AvatarView view))
                {
                    view = new AvatarView { Root = CreateAvatar(body.Id, body.Radius.ToFloat(), body.Height.ToFloat()) };
                    view.Position.Reset(position);
                    avatars.Add(body.Id, view);
                }
                else if (snap) view.Position.Reset(position);
                else view.Position.Push(position);

                if (client.Sim.TryGetAvatar(body.Id, out LobbySim.Avatar avatar))
                    view.Facing = new Vector3(avatar.FacingX.ToFloat(), 0f, avatar.FacingZ.ToFloat());
                view.Seen = true;
            }

            removeScratch.Clear();
            foreach (KeyValuePair<int, AvatarView> pair in avatars)
                if (!pair.Value.Seen) removeScratch.Add(pair.Key);
            for (int i = 0; i < removeScratch.Count; i++)
            {
                Object.Destroy(avatars[removeScratch[i]].Root);
                avatars.Remove(removeScratch[i]);
            }
        }

        GameObject CreateAvatar(int playerId, float radius, float height)
        {
            var avatar = new GameObject("Player " + playerId);
            avatar.transform.SetParent(root, false);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(avatar.transform, false);
            body.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            body.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            bool isLocal = playerId == client.PlayerId;
            DemoMaterials.Paint(body, isLocal ? Color.white : Color.HSVToRGB(playerId * 0.173f % 1f, 0.7f, 0.95f));

            GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.transform.SetParent(avatar.transform, false);
            nose.transform.localScale = new Vector3(0.2f, 0.2f, 0.5f);
            nose.transform.localPosition = new Vector3(0f, height * 0.7f, radius);
            DemoMaterials.Paint(nose, Color.black);
            return avatar;
        }

        /// <summary>每个渲染帧调用：按插值比例摆放所有角色，相机跟随本地玩家。</summary>
        public void Render()
        {
            float alpha = client.Sync.InterpolationAlpha;
            foreach (KeyValuePair<int, AvatarView> pair in avatars)
            {
                Transform t = pair.Value.Root.transform;
                t.localPosition = pair.Value.Position.Sample(alpha);
                if (pair.Value.Facing.sqrMagnitude > 0.001f)
                    t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.LookRotation(pair.Value.Facing), 0.3f);
            }

            if (avatars.TryGetValue(client.PlayerId, out AvatarView mine))
            {
                Vector3 target = mine.Root.transform.localPosition + new Vector3(0f, 12f, -14f);
                Camera.transform.localPosition = Vector3.Lerp(Camera.transform.localPosition, target, 0.1f);
            }
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root.gameObject);
        }
    }
}
