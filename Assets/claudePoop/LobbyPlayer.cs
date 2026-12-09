using System.Collections.Generic;
using Mirror;

// Prefab com NetworkIdentity: representa um jogador enquanto está no lobby.
public class LobbyPlayer : NetworkBehaviour
{
    public static readonly List<LobbyPlayer> All = new List<LobbyPlayer>();

    [SyncVar] public int number;
    [SyncVar] public string mapName;
    [SyncVar] public bool ready;

    private void Start() => DontDestroyOnLoad(gameObject); // sobrevive à mudança de cena

    public override void OnStartClient() => All.Add(this);
    public override void OnStopClient() => All.Remove(this);

    [Command]
    public void CmdSetReady(bool value) => ready = value;
}
