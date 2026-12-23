using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace StarterAssets
{
// Prefab com NetworkIdentity: representa um jogador enquanto está no lobby.
public class LobbyPlayer : NetworkBehaviour
{
    public static readonly List<LobbyPlayer> All = new List<LobbyPlayer>();

    [SyncVar] public int number;
    [SyncVar] public string playerName;
    [SyncVar] public int team; // 0 = detective, 1 = clean team
    [SyncVar] public bool ready;
    [SyncVar] public int vote = -1; // índice na lista de mapas; -1 = sem voto

    private void Start() => DontDestroyOnLoad(gameObject); // sobrevive à mudança de cena

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();

        // Envia o nome escolhido pelo jogador ao servidor
        CmdSetName(PlayerPrefs.GetString("PlayerName", "Player"));
    }

    public override void OnStartClient() => All.Add(this);
    public override void OnStopClient() => All.Remove(this);

    [Command]
    public void CmdSetReady(bool value) => ready = value;

    [Command]
    public void CmdSetTeam(int value) => team = value;

    [Command]
    public void CmdSetName(string name) => playerName = name;

    [Command]
    public void CmdVote(int mapIndex)
    {
        // O servidor valida o que o cliente envia
        int mapCount = LobbyNetworkManager.Instance.Maps.Count;
        vote = (mapIndex >= 0 && mapIndex < mapCount) ? mapIndex : -1;
    }
}
}