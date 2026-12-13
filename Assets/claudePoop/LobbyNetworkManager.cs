using System;
using System.Collections.Generic;
using Mirror;
using Mirror.Discovery;
using UnityEngine;

[Serializable]
public class MapOption
{
    public string sceneName;   // nome da cena (tem de estar no Build Settings)
    public string displayName; // nome mostrado no lobby
}

// Num GameObject próprio, na raiz da cena do menu (não dentro do Canvas).
[RequireComponent(typeof(NetworkDiscovery))]
public class LobbyNetworkManager : NetworkManager
{
    [Header("Jogo")]
    [SerializeField] private GameObject gamePlayerPrefab; // o teu jogador
    [SerializeField] private int minPlayers = 1;

    [Header("Mapas votáveis")]
    [SerializeField] private MapOption[] maps;

    private string selectedMap;
    private bool gameStarted;
    private int nextPlayerNumber;

    public static LobbyNetworkManager Instance => (LobbyNetworkManager)singleton;
    public NetworkDiscovery Discovery => GetComponent<NetworkDiscovery>();
    public IReadOnlyList<MapOption> Maps => maps;

    public void CreateServer()
    {
        if (maps == null || maps.Length == 0)
        {
            Debug.LogError("LobbyNetworkManager: define pelo menos um mapa na lista 'Maps'.");
            return;
        }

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
        selectedMap = PickMap();
        Discovery.StopDiscovery();
        ServerChangeScene(selectedMap); // os clientes mudam de cena automaticamente
    }

    // Conta os votos no servidor. Empate (ou ninguém votou) = sorteio entre os mais votados.
    private string PickMap()
    {
        int[] counts = new int[maps.Length];

        foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
        {
            if (conn.identity != null && conn.identity.TryGetComponent(out LobbyPlayer player)
                && player.vote >= 0 && player.vote < maps.Length)
                counts[player.vote]++;
        }

        int best = 0;
        foreach (int count in counts) best = Mathf.Max(best, count);

        List<int> candidates = new List<int>();
        for (int i = 0; i < counts.Length; i++)
            if (counts[i] == best) candidates.Add(i);

        return maps[candidates[UnityEngine.Random.Range(0, candidates.Count)]].sceneName;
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
        lobbyObject.GetComponent<LobbyPlayer>().number = ++nextPlayerNumber;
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
