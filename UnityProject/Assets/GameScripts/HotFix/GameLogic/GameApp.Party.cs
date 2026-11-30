using LobbySync.Demo.PartyIsland;
using UnityEngine;

/// <summary>
/// 游戏App（派对小岛部分）：Entrance 之后启动派对小岛流程。
/// </summary>
public partial class GameApp
{
    static void StartParty()
    {
        var go = new GameObject("PartyGame");
        Object.DontDestroyOnLoad(go);
        var game = go.AddComponent<PartyGame>();
        game.StartFlow();
    }
}
