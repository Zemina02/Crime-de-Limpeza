using System.Collections.Generic;
using Mirror;
using UnityEngine;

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

    public override void OnStartServer()
    {
        base.OnStartServer();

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
            conn.identity.GetComponent<NetworkPlayerRole>();

        if (role == null)
            return;

        if (registeredPlayers.Contains(conn.connectionId))
            return;

        registeredPlayers.Add(conn.connectionId);

        if (role.team == 1)
            cleanupConnections[conn.connectionId] = conn;

        Debug.Log("Jogador registado: " + conn.connectionId);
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
                conn.identity.GetComponent<NetworkPlayerRole>();

            if (role == null)
                continue;

            role.SetMovement(role.team == 1);
        }

        Debug.Log("Fase Cleanup iniciada.");
    }

    [ServerCallback]
    private void Update()
    {
        if (phase != OnlineRoundPhase.Cleanup &&
            phase != OnlineRoundPhase.Investigation)
            return;

        timer -= Time.deltaTime;

        if (timer > 0)
            return;

        timer = 0;

        if (phase == OnlineRoundPhase.Cleanup)
            StartInvestigation();
        else
            FinishRound(false);
    }

    [Server]
    private void StartInvestigation()
    {
        if (phase != OnlineRoundPhase.Cleanup)
            return;

        Debug.Log("A substituir jogadores Cleanup por Dr​ones.");

        // Primeiro bloquear os jogadores antigos.
        foreach (NetworkConnectionToClient conn
                 in cleanupConnections.Values)
        {
            if (conn == null || conn.identity == null)
                continue;

            NetworkPlayerRole role =
                conn.identity.GetComponent<NetworkPlayerRole>();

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
                conn.identity.GetComponent<NetworkPlayerRole>();

            if (role != null && role.team == 0)
                role.SetMovement(true);
        }

        phase = OnlineRoundPhase.Investigation;
        timer = investigationDuration;

        Debug.Log("Fase de investigação iniciada.");
    }

    [Server]
    public void DetectiveFoundObject(
        NetworkConnectionToClient conn)
    {
        if (phase != OnlineRoundPhase.Investigation)
            return;

        if (conn == null || conn.identity == null)
            return;

        NetworkPlayerRole role =
            conn.identity.GetComponent<NetworkPlayerRole>();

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
                conn.identity.GetComponent<NetworkPlayerRole>();

            if (role != null)
                role.SetMovement(false);
        }

        Debug.Log(
            detectiveVictory
            ? "Detectives venceram!"
            : "Cleanup Crew venceu!"
        );
    }

    private void OnPhaseChanged(
        OnlineRoundPhase oldPhase,
        OnlineRoundPhase newPhase)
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

        NetworkPlayerRole role =
            NetworkClient.localPlayer.GetComponent<NetworkPlayerRole>();

        if (role == null)
            return;

        bool canControl =
            role.canMove &&
            (phase == OnlineRoundPhase.Cleanup ||
             phase == OnlineRoundPhase.Investigation);

        var playerInput =
            NetworkClient.localPlayer.GetComponentInChildren<
                UnityEngine.InputSystem.PlayerInput>(true);

        var controller =
            NetworkClient.localPlayer.GetComponentInChildren<
                StarterAssets.FirstPersonController>(true);

        var characterController =
            NetworkClient.localPlayer.GetComponentInChildren<
                CharacterController>(true);

        if (playerInput != null)
            playerInput.enabled = canControl;

        if (controller != null)
            controller.enabled = canControl;

        if (characterController != null)
            characterController.enabled = canControl;
    }
}
