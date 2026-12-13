using System.Collections.Generic;
using Mirror;

// Prefab com NetworkIdentity: representa um jogador enquanto está no lobby.
public class LobbyPlayer : NetworkBehaviour
{
    public static readonly List<LobbyPlayer> All = new List<LobbyPlayer>();

    [SyncVar] public int number;
    [SyncVar] public bool ready;
    [SyncVar] public int vote = -1; // índice na lista de mapas; -1 = sem voto

    private void Start() => DontDestroyOnLoad(gameObject); // sobrevive à mudança de cena

    public override void OnStartClient() => All.Add(this);
    public override void OnStopClient() => All.Remove(this);

    [Command]
    public void CmdSetReady(bool value) => ready = value;

    [Command]
    public void CmdVote(int mapIndex)
    {
        // O servidor valida o que o cliente envia
        int mapCount = LobbyNetworkManager.Instance.Maps.Count;
        vote = (mapIndex >= 0 && mapIndex < mapCount) ? mapIndex : -1;
    }
}
