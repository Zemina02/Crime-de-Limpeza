using System.Collections.Generic;
using Mirror;
using UnityEngine;
using TMPro;

namespace StarterAssets
{
public enum OnlineRoundPhase
{
    Waiting,
    Cleanup,
    Investigation,
    Finished
}

public class NetworkRoundManager : NetworkBehaviour
{
    public static NetworkRoundManager Instance;

    [Header("Prefabs")]
    [SerializeField] private GameObject dronePrefab;
    [SerializeField] private GameObject timerUI;

    [Header("Timers")]
    [SerializeField] private float cleanupDuration = 90f;
    [SerializeField] private float investigationDuration = 90f;

    [SyncVar(hook = nameof(OnPhaseChanged))]
    public OnlineRoundPhase phase;

    [SyncVar(hook = nameof(OnTimerChanged))]
    public float timer;

    [SyncVar]
    public bool detectivesWon;

    private readonly HashSet<int> registeredPlayers = new();

    private readonly Dictionary<int, NetworkConnectionToClient>
        cleanupConnections = new();

    private bool roundInitialized;

    private void Awake()
    {
        Debug.Log("NetworkRoundManager Awake: " + gameObject.name);
    }

    public override void OnStartServer()
    {
        base.OnStartServer();

        // Tambem no servidor: antes so era definido no OnStartClient, e o
        // NetworkPlayerRole podia chamar Instance.RegisterPlayer antes disso.
        Instance = this;

        Debug.Log("NetworkRoundManager iniciado no servidor: ");

        phase = OnlineRoundPhase.Waiting;
        timer = 0;
        
        registeredPlayers.Clear();
        cleanupConnections.Clear();
        
        roundInitialized = false;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        if(Instance == null)
        {
            Instance = this;
        }

        Debug.Log("NetworkRoundManager iniciado no cliente");
    }

    public override void OnStopClient()
    {
        if (Instance == this)
            Instance = null;

        base.OnStopClient();
    }

    [Server]
    public void RegisterPlayer(NetworkConnectionToClient conn)
    {
        if (conn == null || conn.identity == null)
            return;

        NetworkPlayerRole role =
            GetPlayerRole(conn.identity);

        if (role == null)
            return;

        if (registeredPlayers.Contains(conn.connectionId))
            return;

        registeredPlayers.Add(conn.connectionId);

        if (role.team == 1)
            cleanupConnections[conn.connectionId] = conn;

        Debug.Log("Jogador registado: " + conn.connectionId);
    }

    private NetworkPlayerRole GetPlayerRole(NetworkIdentity identity)
    {
        if (identity == null)
            return null;

        return identity.GetComponentInChildren<NetworkPlayerRole>(true);
    }

    [Server]
    public void StartRound()
    {
        if (roundInitialized)
            return;

        if (registeredPlayers.Count == 0)
            return;

        roundInitialized = true;

        phase = OnlineRoundPhase.Cleanup;
        timer = cleanupDuration;

        foreach (NetworkConnectionToClient conn
                 in NetworkServer.connections.Values)
        {
            if (conn.identity == null)
                continue;

            NetworkPlayerRole role =
                GetPlayerRole(conn.identity);

            if (role == null)
                continue;

            role.SetMovement(role.team == 1);
        }

        Debug.Log("Fase Cleanup iniciada.");
    }

    [ServerCallback]
    private void Update()
    {
        // Enquanto espera, verifica se todos os jogadores ja entraram no mapa
        if (phase == OnlineRoundPhase.Waiting)
        {
            TryStartRound();
            return;
        }

        if (phase != OnlineRoundPhase.Cleanup &&
            phase != OnlineRoundPhase.Investigation)
            return;

        timer -= Time.deltaTime;
        if (timerUI != null)
            timerUI.GetComponent<TMP_Text>().text = Mathf.CeilToInt(timer).ToString();

        if (timer > 0)
            return;

        timer = 0;

        if (phase == OnlineRoundPhase.Cleanup)
            StartInvestigation();
        else
            FinishRound(false);
    }

    // Comeca a ronda quando TODAS as ligacoes ja tem o jogador do jogo
    // (com NetworkPlayerRole). Ate la, alguem pode ainda estar no lobby
    // ou a carregar o mapa.
    [Server]
    private void TryStartRound()
    {
        if (roundInitialized || NetworkServer.connections.Count == 0)
            {
                Debug.Log("Ronda nao iniciada: " + NetworkServer.connections.Count + " ligacoes.");
              return;  
            }
            

        foreach (NetworkConnectionToClient conn
                 in NetworkServer.connections.Values)
        {
            if (conn.identity == null ||
                GetPlayerRole(conn.identity) == null)
                return;
        }

        foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
            {
                RegisterPlayer(conn);
                Debug.Log("player registered: " + conn.connectionId);
            }

        StartRound();
    }

    [Server]
    private void StartInvestigation()
    {
        if (phase != OnlineRoundPhase.Cleanup)
            return;

        Debug.Log("A substituir jogadores Cleanup por Drones.");

        // Primeiro bloquear os jogadores antigos.
        foreach (NetworkConnectionToClient conn
                 in cleanupConnections.Values)
        {
            if (conn == null || conn.identity == null)
                continue;

            NetworkPlayerRole role =
                GetPlayerRole(conn.identity);

            if (role != null)
                role.SetMovement(false);
        }

        // Substituir cada Cleanup pelo seu próprio Drone.
        foreach (NetworkConnectionToClient conn
                 in cleanupConnections.Values)
        {
            if (conn == null || conn.identity == null)
                continue;

            Transform oldTransform = conn.identity.transform;

            GameObject drone = Instantiate(
                dronePrefab,
                oldTransform.position,
                oldTransform.rotation
            );

            NetworkPlayerRole role =
                drone.GetComponent<NetworkPlayerRole>();

            if (role == null)
            {
                Debug.LogError(
                    "DronePrefab não tem NetworkPlayerRole."
                );

                Destroy(drone);
                continue;
            }

            role.SetRole(2);
            role.SetMovement(true);

            NetworkServer.ReplacePlayerForConnection(
                conn,
                drone,
                ReplacePlayerOptions.Destroy
            );
        }

        // Ativar todos os Detectives.
        foreach (NetworkConnectionToClient conn
                 in NetworkServer.connections.Values)
        {
            if (conn.identity == null)
                continue;

            NetworkPlayerRole role =
                GetPlayerRole(conn.identity);

            if (role != null && role.team == 0)
                role.SetMovement(true);
        }

        phase = OnlineRoundPhase.Investigation;
        timer = investigationDuration;

        Debug.Log("Fase de investigação iniciada.");
    }

    [Server]
    public void DetectiveFoundObject(NetworkConnectionToClient conn)
    {
        if (phase != OnlineRoundPhase.Investigation)
            return;

        if (conn == null || conn.identity == null)
            return;

        NetworkPlayerRole role =
            GetPlayerRole(conn.identity);

        if (role == null || role.team != 0)
            return;

        FinishRound(true);
    }

    [Server]
    private void FinishRound(bool detectiveVictory)
    {
        if (phase == OnlineRoundPhase.Finished)
            return;

        detectivesWon = detectiveVictory;
        phase = OnlineRoundPhase.Finished;
        timer = 0;

        foreach (NetworkConnectionToClient conn
                 in NetworkServer.connections.Values)
        {
            if (conn.identity == null)
                continue;

            NetworkPlayerRole role =
                GetPlayerRole(conn.identity);

            if (role != null)
                role.SetMovement(false);
        }

        Debug.Log(
            detectiveVictory
            ? "Detectives venceram!"
            : "Cleanup Crew venceu!"
        );
    }

    private void OnPhaseChanged(OnlineRoundPhase oldPhase,OnlineRoundPhase newPhase)
    {
        Debug.Log("Fase alterada: " + newPhase);

        ApplyLocalPlayerState();
    }

    private void OnTimerChanged(float oldValue, float newValue)
    {
        // Atualizar aqui o TMP_Text do temporizador local.
    }

    private void ApplyLocalPlayerState()
    {
        if (NetworkClient.localPlayer == null)
            return;

        // Quem decide se o jogador pode mexer-se e o FirstPersonController
        // (ApplyControlState). Antes havia duas partes a decidir ao mesmo
        // tempo e podiam ficar em desacordo.
        var controller =
            NetworkClient.localPlayer.GetComponentInChildren<
                FirstPersonController>(true);

        if (controller != null)
            controller.RefreshControlState();
    }
}
}