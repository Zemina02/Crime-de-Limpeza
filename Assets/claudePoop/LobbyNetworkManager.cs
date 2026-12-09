using System;
using Mirror;
using Mirror.Discovery;
using UnityEngine;

// Num GameObject próprio, na raiz da cena do menu (não dentro do Canvas).
[RequireComponent(typeof(NetworkDiscovery))]
public class LobbyNetworkManager : NetworkManager
{
    [Header("Jogo")]
    [SerializeField] private GameObject gamePlayerPrefab; // o teu jogador
    [SerializeField] private int minPlayers = 1;

    private string selectedMap;
    private bool gameStarted;
    private int nextPlayerNumber;

    public static LobbyNetworkManager Instance => (LobbyNetworkManager)singleton;
    public NetworkDiscovery Discovery => GetComponent<NetworkDiscovery>();

    public void CreateServer(string mapName)
    {
        selectedMap = mapName;
        gameStarted = false;
        nextPlayerNumber = 0;

        Discovery.StopDiscovery();
        StartHost();
        Discovery.AdvertiseServer();
    }

    public void JoinByAddress(string address)
    {
        Discovery.StopDiscovery();
        networkAddress = string.IsNullOrWhiteSpace(address) ? "localhost" : address.Trim();
        StartClient();
    }

    public void JoinDiscovered(Uri uri)
    {
        Discovery.StopDiscovery();
        StartClient(uri);
    }

    public void Leave()
    {
        Discovery.StopDiscovery();

        if (NetworkServer.active) StopHost();
        else if (NetworkClient.active) StopClient();
    }

    public bool CanStart()
    {
        if (!NetworkServer.active || gameStarted) return false;

        int ready = 0;
        foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
        {
            if (conn.identity == null || !conn.identity.TryGetComponent(out LobbyPlayer player) || !player.ready)
                return false;
            ready++;
        }
        return ready >= minPlayers;
    }

    public void StartGame()
    {
        if (!CanStart()) return;

        gameStarted = true;
        Discovery.StopDiscovery();
        ServerChangeScene(selectedMap); // os clientes mudam de cena automaticamente
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        NetworkClient.RegisterPrefab(gamePlayerPrefab);
    }

    public override void OnServerConnect(NetworkConnectionToClient conn)
    {
        // Não se entra a meio do jogo
        if (gameStarted) conn.Disconnect();
        else base.OnServerConnect(conn);
    }

    // Cria o jogador de lobby (o campo Player Prefab)
    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        GameObject lobbyObject = Instantiate(playerPrefab);
        LobbyPlayer player = lobbyObject.GetComponent<LobbyPlayer>();
        player.number = ++nextPlayerNumber;
        player.mapName = selectedMap;
        NetworkServer.AddPlayerForConnection(conn, lobbyObject);
    }

    // Chamado quando um cliente acaba de carregar o mapa
    public override void OnServerReady(NetworkConnectionToClient conn)
    {
        base.OnServerReady(conn);

        if (!gameStarted || conn.identity == null || !conn.identity.TryGetComponent(out LobbyPlayer _))
            return;

        // Troca o jogador de lobby pelo jogador do jogo
        Transform start = GetStartPosition();
        GameObject player = start != null
            ? Instantiate(gamePlayerPrefab, start.position, start.rotation)
            : Instantiate(gamePlayerPrefab);
        NetworkServer.ReplacePlayerForConnection(conn, player, ReplacePlayerOptions.Destroy);
    }
}
