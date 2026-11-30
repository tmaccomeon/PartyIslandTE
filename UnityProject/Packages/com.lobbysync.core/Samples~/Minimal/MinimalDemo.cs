using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LobbySync.Samples.Minimal
{
    /// <summary>
    /// 最小示例的表现层：挂到场景里任意物体上直接运行。
    /// 进程内起 1 个服务端和 2 个客户端（不占端口），上下两排方块分别是两个客户端各自看到的世界。
    /// A/D 控制玩家 1，左右方向键控制玩家 2。两排画面应当始终一样。
    /// </summary>
    public class MinimalDemo : MonoBehaviour
    {
        readonly MemoryNetwork network = new MemoryNetwork();
        readonly List<FrameSyncClient<StepInput>> clients = new List<FrameSyncClient<StepInput>>();
        readonly List<Dictionary<int, Transform>> rows = new List<Dictionary<int, Transform>>();
        FrameSyncServer<StepInput> server;

        public IReadOnlyList<FrameSyncClient<StepInput>> Clients => clients;

        void Start()
        {
            server = new FrameSyncServer<StepInput>(network.CreateServer(), () => new LineSim(), new StepInputCodec(), new PlainTickets());
            server.Start(7000);

            for (int id = 1; id <= 2; id++)
            {
                var client = new FrameSyncClient<StepInput>(network.CreateClient(40), new LineSim(), new StepInputCodec());
                client.Connect("memory", 7000, id.ToString());
                clients.Add(client);
                rows.Add(new Dictionary<int, Transform>());
            }

            if (Camera.main == null)
            {
                var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
                cameraObject.AddComponent<Camera>().orthographic = true;
                cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            }
        }

        static sbyte Axis(KeyCode negative, KeyCode positive)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return (sbyte)((Input.GetKey(positive) ? 1 : 0) - (Input.GetKey(negative) ? 1 : 0));
#else
            return 0;
#endif
        }

        void Update()
        {
            double dt = Time.unscaledDeltaTime;
            network.AdvanceSeconds(dt);
            server.Update(dt);

            clients[0].SetLocalInput(new StepInput { Direction = Axis(KeyCode.A, KeyCode.D) });
            clients[1].SetLocalInput(new StepInput { Direction = Axis(KeyCode.LeftArrow, KeyCode.RightArrow) });

            for (int i = 0; i < clients.Count; i++)
            {
                clients[i].Update(dt);
                var sim = (LineSim)clients[i].World.Simulation;
                foreach (KeyValuePair<int, Fix64> pair in sim.Positions)
                {
                    if (!rows[i].TryGetValue(pair.Key, out Transform cube))
                    {
                        cube = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                        cube.name = "客户端" + (i + 1) + " 看到的玩家" + pair.Key;
                        Paint(cube.gameObject, pair.Key == 1 ? Color.red : Color.blue);
                        rows[i].Add(pair.Key, cube);
                    }
                    cube.position = new Vector3(pair.Value.ToFloat(), 1.5f - i * 3f, pair.Key * 0.01f);
                }
            }
        }

        static void Paint(GameObject target, Color color)
        {
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            var material = pipeline != null && pipeline.defaultMaterial != null
                ? new Material(pipeline.defaultMaterial)
                : new Material(Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Sprites/Default"));
            material.color = color;
            target.GetComponent<Renderer>().sharedMaterial = material;
        }

        void OnGUI()
        {
            GUILayout.Label("最小示例：A/D 控制红色，左右方向键控制蓝色。上排是客户端 1 看到的，下排是客户端 2 看到的。");
            for (int i = 0; i < clients.Count; i++)
                GUILayout.Label("客户端 " + (i + 1) + "：" + clients[i].State + "  第 " + clients[i].World.Frame + " 帧  状态哈希 " + clients[i].World.ComputeHash().ToString("x8"));
        }

        void OnDestroy() => server?.Stop();
    }
}
