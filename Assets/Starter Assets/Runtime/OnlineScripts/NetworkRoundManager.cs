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
    [Tooltip("Altura a que o drone nasce acima do Cleaner, para nao ficar preso no chao.")]
    [SerializeField] private float droneSpawnHeight = 1f;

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

    private bool roundInitialized;
    public GameObject DronePrefab => dronePrefab;
    public float DroneSpawnHeight => droneSpawnHeight;

    private TMP_Text timerText;
    private int shownSeconds = -1;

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
        
        roundInitialized = false;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        Instance = this;

        // O drone tem de estar registado no cliente, senao o spawn falha.
        if (dronePrefab != null)
            NetworkClient.RegisterPrefab(dronePrefab);

        // Os valores iniciais podem ter chegado antes de Instance existir.
        RefreshTimerUI();
        ApplyLocalPlayerState();

        Debug.Log("NetworkRoundManager iniciado no cliente");
    }

    public override void OnStopClient()
    {
        if (Instance == this)
            Instance = null;

        base.OnStopClient();
    }

    public override void OnStopServer()
    {
        if (Instance == this)
            Instance = null;

        base.OnStopServer();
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

        // Calcula antes de atribuir, para o SyncVar nunca ficar negativo.
        timer = Mathf.Max(0f, timer - Time.deltaTime);

        if (timer > 0)
            return;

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
            return;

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

        timer = investigationDuration;
        phase = OnlineRoundPhase.Investigation;

        // Nesta fase mexem-se todos: Detective e Cleaner.
        foreach (NetworkConnectionToClient conn
                 in NetworkServer.connections.Values)
        {
            if (conn.identity == null)
                continue;

            NetworkPlayerRole role =
                GetPlayerRole(conn.identity);

            if (role != null)
                role.SetMovement(true);
        }

        Debug.Log("Fase de investigacao iniciada.");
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

    // Chamado pelo BodyPartTracker quando todas as partes estao no caixote.
    [Server]
    public void AllPartsDelivered()
    {
        if (phase == OnlineRoundPhase.Investigation)
            FinishRound(true);
    }

    [Server]
    private void FinishRound(bool detectiveVictory)
    {
        if (phase == OnlineRoundPhase.Finished)
            return;

        // Se nao entregaram tudo, o vencedor e decidido pela pontuacao.
        RoundWinner winner = detectiveVictory
            ? RoundWinner.Detectives
            : RoundWinner.Cleanup;

        if (ScoreManager.Instance != null)
            winner = ScoreManager.Instance.ServerFinishRound(detectiveVictory);

        detectivesWon = winner == RoundWinner.Detectives;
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

            // No fim da ronda o Cleaner sai do drone, que fica no mundo.
            var cleaner = conn.identity.GetComponentInChildren<
                FirstPersonController>(true);

            if (cleaner != null)
                cleaner.ParkDrone();
        }

        Debug.Log("Ronda terminada. Vencedor: " + winner);
    }

    private void OnPhaseChanged(OnlineRoundPhase oldPhase,OnlineRoundPhase newPhase)
    {
        Debug.Log("Fase alterada: " + newPhase);

        ApplyLocalPlayerState();
    }

    private void OnTimerChanged(float oldValue, float newValue)
    {
        // Corre em todos os clientes, incluindo o host.
        RefreshTimerUI();
    }

    private void RefreshTimerUI()
    {
        if (timerUI == null)
            return;

        if (timerText == null)
            timerText = timerUI.GetComponentInChildren<TMP_Text>(true);

        int seconds = Mathf.CeilToInt(timer);
        if (timerText == null || seconds == shownSeconds)
            return;

        shownSeconds = seconds;
        timerText.text = seconds.ToString("00");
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




/*using System;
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
    [Tooltip("Altura a que o drone nasce acima do Cleaner, para nao ficar preso no chao.")]
    [SerializeField] private float droneSpawnHeight = 1f;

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
    private TMP_Text timerText;
    private int shownSeconds = -1;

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

        Instance = this;

        // O drone tem de estar registado no cliente, senao o spawn falha.
        if (dronePrefab != null)
            NetworkClient.RegisterPrefab(dronePrefab);

        // Os valores iniciais podem ter chegado antes de Instance existir.
        RefreshTimerUI();
        ApplyLocalPlayerState();

        Debug.Log("NetworkRoundManager iniciado no cliente");
    }

    public override void OnStopClient()
    {
        if (Instance == this)
            Instance = null;

        base.OnStopClient();
    }

    public override void OnStopServer()
    {
        if (Instance == this)
            Instance = null;

        base.OnStopServer();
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

        // Calcula antes de atribuir, para o SyncVar nunca ficar negativo.
        timer = Mathf.Max(0f, timer - Time.deltaTime);

        if (timer > 0)
            return;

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
            return;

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

        // A fase muda primeiro: se algo falhar mais abaixo, o servidor nao
        // fica preso em Cleanup a repetir a transicao em todos os frames.
        timer = investigationDuration;
        phase = OnlineRoundPhase.Investigation;

        // Detectives ativados antes dos drones, para nao dependerem deles.
        foreach (NetworkConnectionToClient conn
                 in NetworkServer.connections.Values)
        {
            if (conn.identity == null)
                continue;

            NetworkPlayerRole role =
                GetPlayerRole(conn.identity);

            if (role != null)
                role.SetMovement(role.team == 0);
        }

        // Substituir cada Cleanup pelo seu proprio Drone.
        foreach (NetworkConnectionToClient conn
                 in cleanupConnections.Values)
        {
            // Um erro num jogador nao pode impedir os restantes.
            try
            {
                ReplaceWithDrone(conn);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        Debug.Log("Fase de investigacao iniciada.");
    }

    [Server]
    private void ReplaceWithDrone(NetworkConnectionToClient conn)
    {
        if (conn == null || conn.identity == null)
            return;

        if (dronePrefab == null ||
            !dronePrefab.TryGetComponent(out NetworkIdentity _) ||
            !dronePrefab.TryGetComponent(out NetworkPlayerRole _) ||
            !dronePrefab.TryGetComponent(out DroneOnlineController _))
        {
            Debug.LogError("Drone Prefab em falta ou incompleto: precisa de " +
                "NetworkIdentity, NetworkPlayerRole e DroneOnlineController na raiz.", this);
            return;
        }

        Transform oldTransform = conn.identity.transform;

        GameObject drone = Instantiate(
            dronePrefab,
            oldTransform.position + Vector3.up * droneSpawnHeight,
            oldTransform.rotation
        );

        NetworkPlayerRole role = drone.GetComponent<NetworkPlayerRole>();
        role.SetRole(2);
        role.SetMovement(true);

        if (!NetworkServer.ReplacePlayerForConnection(
                conn, drone, ReplacePlayerOptions.Destroy))
        {
            Destroy(drone);
            return;
        }

        Debug.Log("Drone atribuido a ligacao " + conn.connectionId);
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
        // Corre em todos os clientes, incluindo o host.
        RefreshTimerUI();
    }

    private void RefreshTimerUI()
    {
        if (timerUI == null)
            return;

        if (timerText == null)
            timerText = timerUI.GetComponentInChildren<TMP_Text>(true);

        int seconds = Mathf.CeilToInt(timer);
        if (timerText == null || seconds == shownSeconds)
            return;

        shownSeconds = seconds;
        timerText.text = seconds.ToString("00");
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
}*/


/*using System;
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
    [Tooltip("Altura a que o drone nasce acima do Cleaner, para nao ficar preso no chao.")]
    [SerializeField] private float droneSpawnHeight = 1f;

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
    private TMP_Text timerText;
    private int shownSeconds = -1;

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

        Instance = this;

        // O drone tem de estar registado no cliente, senao o spawn falha.
        if (dronePrefab != null)
            NetworkClient.RegisterPrefab(dronePrefab);

        // Os valores iniciais podem ter chegado antes de Instance existir.
        RefreshTimerUI();
        ApplyLocalPlayerState();

        Debug.Log("NetworkRoundManager iniciado no cliente");
    }

    public override void OnStopClient()
    {
        if (Instance == this)
            Instance = null;

        base.OnStopClient();
    }

    public override void OnStopServer()
    {
        if (Instance == this)
            Instance = null;

        base.OnStopServer();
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

        // Calcula antes de atribuir, para o SyncVar nunca ficar negativo.
        timer = Mathf.Max(0f, timer - Time.deltaTime);

        if (timer > 0)
            return;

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
            return;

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

        // A fase muda primeiro: se algo falhar mais abaixo, o servidor nao
        // fica preso em Cleanup a repetir a transicao em todos os frames.
        timer = investigationDuration;
        phase = OnlineRoundPhase.Investigation;

        // Detectives ativados antes dos drones, para nao dependerem deles.
        foreach (NetworkConnectionToClient conn
                 in NetworkServer.connections.Values)
        {
            if (conn.identity == null)
                continue;

            NetworkPlayerRole role =
                GetPlayerRole(conn.identity);

            if (role != null)
                role.SetMovement(role.team == 0);
        }

        // Substituir cada Cleanup pelo seu proprio Drone.
        foreach (NetworkConnectionToClient conn
                 in cleanupConnections.Values)
        {
            // Um erro num jogador nao pode impedir os restantes.
            try
            {
                ReplaceWithDrone(conn);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        Debug.Log("Fase de investigacao iniciada.");
    }

    [Server]
    private void ReplaceWithDrone(NetworkConnectionToClient conn)
    {
        if (conn == null || conn.identity == null)
            return;

        if (dronePrefab == null ||
            !dronePrefab.TryGetComponent(out NetworkIdentity _) ||
            !dronePrefab.TryGetComponent(out NetworkPlayerRole _) ||
            !dronePrefab.TryGetComponent(out DroneOnlineController _))
        {
            Debug.LogError("Drone Prefab em falta ou incompleto: precisa de " +
                "NetworkIdentity, NetworkPlayerRole e DroneOnlineController na raiz.", this);
            return;
        }

        Transform oldTransform = conn.identity.transform;

        GameObject drone = Instantiate(
            dronePrefab,
            oldTransform.position + Vector3.up * droneSpawnHeight,
            oldTransform.rotation
        );

        NetworkPlayerRole role = drone.GetComponent<NetworkPlayerRole>();
        role.SetRole(2);
        role.SetMovement(true);

        if (!NetworkServer.ReplacePlayerForConnection(
                conn, drone, ReplacePlayerOptions.Destroy))
        {
            Destroy(drone);
            return;
        }

        Debug.Log("Drone atribuido a ligacao " + conn.connectionId);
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
        // Corre em todos os clientes, incluindo o host.
        RefreshTimerUI();
    }

    private void RefreshTimerUI()
    {
        if (timerUI == null)
            return;

        if (timerText == null)
            timerText = timerUI.GetComponentInChildren<TMP_Text>(true);

        int seconds = Mathf.CeilToInt(timer);
        if (timerText == null || seconds == shownSeconds)
            return;

        shownSeconds = seconds;
        timerText.text = seconds.ToString("00");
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
}*/


