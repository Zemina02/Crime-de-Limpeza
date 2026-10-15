using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using Unity.Cinemachine;
using StarterAssets;

public enum RoundState
{
    CleanupPhase,
    DetectivePhase,
    RoundEnd
}

public class RoundManager : MonoBehaviour
{
    public static RoundManager Instance;

    [Header("Players")]
    public GameObject cleanupPlayer;
    public GameObject detectivePlayer;
    public GameObject dronePlayer;

    [Header("Camera")]
    public CinemachineCamera vcam;

    [Header("UI")]
    public TMP_Text timerText;
    public GameObject winScreen;
    public TMP_Text winText;

    [Header("Timers")]
    public float cleanupTime = 90f;
    public float detectiveTime = 90f;

    private float timer;
    public RoundState currentState;

    // false = Cleaner
    // true = Drone
    private bool controllingDrone = false;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        winScreen.SetActive(false);
        StartCleanupPhase();
    }

    void Update()
    {
        if (currentState == RoundState.RoundEnd)
            return;

        timer -= Time.deltaTime;
        timerText.text = Mathf.Ceil(timer).ToString();

        // Troca Cleaner <-> Drone
        // Apenas durante CleanupPhase
        if (currentState == RoundState.CleanupPhase &&
            Keyboard.current != null &&
            Keyboard.current.tabKey.wasPressedThisFrame)
        {
            SwitchCleanupPlayer();
        }

        if (timer <= 0)
        {
            if (currentState == RoundState.CleanupPhase)
                StartDetectivePhase();
            else if (currentState == RoundState.DetectivePhase)
                EndRound(false);
        }
    }

    // ---------------- CLEANUP PHASE ----------------

    public void StartCleanupPhase()
    {
        currentState = RoundState.CleanupPhase;
        timer = cleanupTime;

        cleanupPlayer.SetActive(true);
        dronePlayer.SetActive(true);
        detectivePlayer.SetActive(false);

        controllingDrone = false;

        EnableMovement(cleanupPlayer);
        DisableDroneMovement();
        DisableMovement(detectivePlayer);

        vcam.Follow = cleanupPlayer.transform.Find("PlayerCameraRoot");
    }

    // ---------------- SWITCH CLEANER / DRONE ----------------

    public void SwitchCleanupPlayer()
    {
        if (currentState != RoundState.CleanupPhase)
            return;

        controllingDrone = !controllingDrone;

        if (controllingDrone)
        {
            // Cleaner fica visível mas deixa de responder
            DisableMovement(cleanupPlayer);

            // Drone passa a responder
            EnableDroneMovement();

            Transform droneCameraRoot =
                dronePlayer.transform.Find("YawPivot/PlayerCameraRoot");

            if (droneCameraRoot != null)
                vcam.Follow = droneCameraRoot;
        }
        else
        {
            // Drone fica visível mas deixa de responder
            DisableDroneMovement();

            // Cleaner volta a responder
            EnableMovement(cleanupPlayer);

            Transform cleanupCameraRoot =
                cleanupPlayer.transform.Find("PlayerCameraRoot");

            if (cleanupCameraRoot != null)
                vcam.Follow = cleanupCameraRoot;
        }
    }

    // ---------------- DETECTIVE PHASE ----------------

    public void StartDetectivePhase()
    {
        currentState = RoundState.DetectivePhase;
        timer = detectiveTime;

        cleanupPlayer.SetActive(true);
        dronePlayer.SetActive(true);
        detectivePlayer.SetActive(true);

        DisableMovement(cleanupPlayer);
        DisableDroneMovement();

        EnableMovement(detectivePlayer);

        vcam.Follow =
            detectivePlayer.transform.Find("PlayerCameraRoot");
    }

    // ---------------- NORMAL PLAYER CONTROL ----------------

    void DisableMovement(GameObject player)
    {
        var cc = player.GetComponent<CharacterController>();
        if (cc != null)
            cc.enabled = false;

        var fpc = player.GetComponent<FirstPersonController>();
        if (fpc != null)
            fpc.enabled = false;

        var inputs = player.GetComponent<StarterAssetsInputs>();
        if (inputs != null)
            inputs.enabled = false;

        var pi = player.GetComponent<PlayerInput>();
        if (pi != null)
            pi.enabled = false;
    }

    void EnableMovement(GameObject player)
    {
        var cc = player.GetComponent<CharacterController>();
        if (cc != null)
            cc.enabled = true;

        var fpc = player.GetComponent<FirstPersonController>();
        if (fpc != null)
            fpc.enabled = true;

        var inputs = player.GetComponent<StarterAssetsInputs>();
        if (inputs != null)
            inputs.enabled = true;

        var pi = player.GetComponent<PlayerInput>();
        if (pi != null)
            pi.enabled = true;
    }

    // ---------------- DRONE CONTROL ----------------

    void DisableDroneMovement()
    {
        if (dronePlayer == null)
            return;

        var droneController =
            dronePlayer.GetComponent<DroneFlightController>();

        if (droneController != null)
            droneController.enabled = false;
    }

    void EnableDroneMovement()
    {
        if (dronePlayer == null)
            return;

        var droneController =
            dronePlayer.GetComponent<DroneFlightController>();

        if (droneController != null)
            droneController.enabled = true;
    }

    // ---------------- END ROUND ----------------

    public void DetectiveFoundObject()
    {
        EndRound(true);
    }

    public void EndRound(bool detectiveWon)
    {
        if (currentState == RoundState.RoundEnd) return;
        
        currentState = RoundState.RoundEnd;

        DisableMovement(cleanupPlayer);
        DisableDroneMovement();
        DisableMovement(detectivePlayer);

        winScreen.SetActive(true);

        winText.text = detectiveWon
            ? "Detetive venceu!"
            : "Cleanup Crew venceu!";
    }
}