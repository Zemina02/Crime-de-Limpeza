using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using Unity.Cinemachine;
using StarterAssets;
using UnityEngine.SceneManagement;

public enum RoundState
{
    WaitingForCleanupReady,
    CleanupPhase,
    WaitingForDetectiveReady,
    DetectivePhase,
    RoundEnd,
    Paused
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
    public GameObject ReadyScreen;
    public TMP_Text ReadyText;

    [Header("Timers")]
    public float cleanupTime = 90f;
    public float detectiveTime = 90f;

    [Header("Pause Menu")]
    public GameObject pauseMenu;
    public GameObject controlsMenu;

    private RoundState previousState;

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
        Time.timeScale = 1f;

        pauseMenu.SetActive(false);
        controlsMenu.SetActive(false);
        
        winScreen.SetActive(false);
        ReadyScreen.SetActive(false);

        ShowCleanupReady();
    }

    void Update()
    {
        // Detect ESC during gameplay
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (currentState == RoundState.CleanupPhase ||
                currentState == RoundState.DetectivePhase)
            {
                PauseGame();
            }
            else if (currentState == RoundState.Paused)
            {
                // ESC closes controls or resumes the game
                if (controlsMenu.activeSelf)
                    HideControls();
                else
                    ResumeGame();
            }
        }
        if (currentState == RoundState.RoundEnd ||
            currentState == RoundState.WaitingForCleanupReady ||
            currentState == RoundState.Paused ||
            currentState == RoundState.WaitingForDetectiveReady)
            return;

        timer -= Time.deltaTime;
        timerText.text = Mathf.Ceil(Mathf.Max(timer, 0)).ToString();

        if (currentState == RoundState.CleanupPhase &&
            Keyboard.current != null &&
            Keyboard.current.tabKey.wasPressedThisFrame)
        {
            SwitchCleanupPlayer();
        }

        if (timer <= 0)
        {
            if (currentState == RoundState.CleanupPhase)
                ShowDetectiveReady();

            else if (currentState == RoundState.DetectivePhase)
                EndRound(false);
        }
    }
    // ---------------- READY CHECK ----------------

    void ShowCleanupReady()
    {
        currentState = RoundState.WaitingForCleanupReady;

        timer = 0;

        cleanupPlayer.SetActive(true);
        dronePlayer.SetActive(true);
        detectivePlayer.SetActive(false);

        DisableMovement(cleanupPlayer);
        DisableDroneMovement();
        DisableMovement(detectivePlayer);

        ReadyText.text = "Is the Cleanup Crew ready?";

        ReadyScreen.SetActive(true);

        // Allow the player to click the button
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }


    void ShowDetectiveReady()
    {
        currentState = RoundState.WaitingForDetectiveReady;

        timer = 0;

        cleanupPlayer.SetActive(true);
        dronePlayer.SetActive(true);
        detectivePlayer.SetActive(true);

        DisableMovement(cleanupPlayer);
        DisableDroneMovement();
        DisableMovement(detectivePlayer);

        ReadyText.text = "Are the Detectives ready?";

        ReadyScreen.SetActive(true);

        // Allow the player to click the button
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }


    // Called when the Ready button is pressed
    public void OnReadyButtonPressed()
    {
        ReadyScreen.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (currentState == RoundState.WaitingForCleanupReady)
        {
            StartCleanupPhase();
        }
        else if (currentState == RoundState.WaitingForDetectiveReady)
        {
            StartDetectivePhase();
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

        SetCameraTarget(cleanupPlayer, "cameraroot");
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

            SetCameraTarget(dronePlayer, "PlayerCameraRoot");
        }
        else
        {
            // Drone fica visível mas deixa de responder
            DisableDroneMovement();

            // Cleaner volta a responder
            EnableMovement(cleanupPlayer);

            SetCameraTarget(cleanupPlayer, "cameraroot");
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

        SetCameraTarget(detectivePlayer, "detetivecameraroot");
    }

    // ---------------- NORMAL PLAYER CONTROL ----------------

    void DisableMovement(GameObject player)
    {

        var cc = player.GetComponentInChildren<CharacterController>(true);
        if (cc != null)
            cc.enabled = false;

        var fpc = player.GetComponentInChildren<FirstPersonController>(true);
        if (fpc != null)
            fpc.enabled = false;

        var inputs = player.GetComponentInChildren<StarterAssetsInputs>(true);
        if (inputs != null)
            inputs.enabled = false;

        var pi = player.GetComponentInChildren<PlayerInput>(true);
        if (pi != null)
            pi.enabled = false;
    }

    void EnableMovement(GameObject player)
    {
        if (player == null)
        {
            Debug.LogError("RoundManager: jogador não atribuído ao ativar movimento.");
            return;
        }

        var cc = player.GetComponentInChildren<CharacterController>(true);
        if (cc != null)
            cc.enabled = true;

        var fpc = player.GetComponentInChildren<FirstPersonController>(true);
        if (fpc != null)
            fpc.enabled = true;

        var inputs = player.GetComponentInChildren<StarterAssetsInputs>(true);
        if (inputs != null)
            inputs.enabled = true;

        var pi = player.GetComponentInChildren<PlayerInput>(true);
        if (pi != null)
            pi.enabled = true;
    }

    void SetCameraTarget(GameObject player, string targetName)
    {
        if (vcam == null || player == null)
        {
            Debug.LogError("RoundManager: câmara ou jogador não atribuídos.");
            return;
        }

        foreach (Transform child in player.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == targetName)
            {
                vcam.Follow = child;
                return;
            }
        }

        Debug.LogWarning("RoundManager: não encontrei '" + targetName + "' em " + player.name + ".");
    }

    // ---------------- DRONE CONTROL ----------------

    void DisableDroneMovement()
    {
        if (dronePlayer == null)
            return;

        var droneController =
            dronePlayer.GetComponent<DroneFlightController>();

        if (droneController != null)
        {
            droneController.SetControlled(false);
            droneController.enabled = false;
        }
    }

    void EnableDroneMovement()
    {
        if (dronePlayer == null)
            return;

        var droneController =
            dronePlayer.GetComponent<DroneFlightController>();

        if (droneController != null)
        {
            droneController.enabled = true;
            droneController.SetControlled(true);
        }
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

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        
        winScreen.SetActive(true);

        winText.text = detectiveWon
            ? "Detetive venceu!"
            : "Cleanup Crew venceu!";
    }


// ---------------- PAUSE MENU ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

public void PauseGame()
{
    // Only pause during active gameplay
    if (currentState != RoundState.CleanupPhase &&
        currentState != RoundState.DetectivePhase)
        return;

    // Remember the current round phase
    previousState = currentState;

    currentState = RoundState.Paused;

    // Disable all player movement
    DisableMovement(cleanupPlayer);
    DisableDroneMovement();
    DisableMovement(detectivePlayer);

    // Show pause menu
    pauseMenu.SetActive(true);
    controlsMenu.SetActive(false);

    // Show mouse cursor
    Cursor.lockState = CursorLockMode.None;
    Cursor.visible = true;

    // Freeze physics and time-based gameplay
    Time.timeScale = 0f;
}

public void ResumeGame()
{
    if (currentState != RoundState.Paused)
        return;

    // Restore normal time
    Time.timeScale = 1f;

    // Hide menus
    pauseMenu.SetActive(false);
    controlsMenu.SetActive(false);

    // Restore previous phase
    currentState = previousState;

    if (currentState == RoundState.CleanupPhase)
    {
        // Restore whichever character was being controlled
        if (controllingDrone)
        {
            EnableDroneMovement();
        }
        else
        {
            EnableMovement(cleanupPlayer);
        }
    }
    else if (currentState == RoundState.DetectivePhase)
    {
        EnableMovement(detectivePlayer);
    }

    // Lock cursor again
    Cursor.lockState = CursorLockMode.Locked;
    Cursor.visible = false;
}

public void ShowControls()
{
    pauseMenu.SetActive(false);
    controlsMenu.SetActive(true);
}

public void HideControls()
{
    controlsMenu.SetActive(false);
    pauseMenu.SetActive(true);
}

public void ExitToMainMenu()
{
    // Always restore time before changing scenes
    Time.timeScale = 1f;

    SceneManager.LoadScene("MainMenu");
}

}

/*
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

        SetCameraTarget(cleanupPlayer, "cameraroot");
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

            SetCameraTarget(dronePlayer, "PlayerCameraRoot");
        }
        else
        {
            // Drone fica visível mas deixa de responder
            DisableDroneMovement();

            // Cleaner volta a responder
            EnableMovement(cleanupPlayer);

            SetCameraTarget(cleanupPlayer, "cameraroot");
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

        SetCameraTarget(detectivePlayer, "detetivecameraroot");
    }

    // ---------------- NORMAL PLAYER CONTROL ----------------

    void DisableMovement(GameObject player)
    {

        var cc = player.GetComponentInChildren<CharacterController>(true);
        if (cc != null)
            cc.enabled = false;

        var fpc = player.GetComponentInChildren<FirstPersonController>(true);
        if (fpc != null)
            fpc.enabled = false;

        var inputs = player.GetComponentInChildren<StarterAssetsInputs>(true);
        if (inputs != null)
            inputs.enabled = false;

        var pi = player.GetComponentInChildren<PlayerInput>(true);
        if (pi != null)
            pi.enabled = false;
    }

    void EnableMovement(GameObject player)
    {
        if (player == null)
        {
            Debug.LogError("RoundManager: jogador não atribuído ao ativar movimento.");
            return;
        }

        var cc = player.GetComponentInChildren<CharacterController>(true);
        if (cc != null)
            cc.enabled = true;

        var fpc = player.GetComponentInChildren<FirstPersonController>(true);
        if (fpc != null)
            fpc.enabled = true;

        var inputs = player.GetComponentInChildren<StarterAssetsInputs>(true);
        if (inputs != null)
            inputs.enabled = true;

        var pi = player.GetComponentInChildren<PlayerInput>(true);
        if (pi != null)
            pi.enabled = true;
    }

    void SetCameraTarget(GameObject player, string targetName)
    {
        if (vcam == null || player == null)
        {
            Debug.LogError("RoundManager: câmara ou jogador não atribuídos.");
            return;
        }

        foreach (Transform child in player.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == targetName)
            {
                vcam.Follow = child;
                return;
            }
        }

        Debug.LogWarning("RoundManager: não encontrei '" + targetName + "' em " + player.name + ".");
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
*/









/*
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

    [Header("Camera Roots (opcional: se vazio, procura por nome)")]
    public Transform cleanupCameraRoot;
    public Transform detectiveCameraRoot;
    public Transform droneCameraRoot;

    [Header("Scripts extra (ex.: Dismebrar, PlayerInteraction)")]
    public Behaviour[] cleanupExtraScripts;
    public Behaviour[] detectiveExtraScripts;

    [Header("UI")]
    public TMP_Text timerText;
    public GameObject winScreen;
    public TMP_Text winText;

    [Header("Timers")]
    public float cleanupTime = 90f;
    public float detectiveTime = 90f;

    private float timer;
    public RoundState currentState;

    // false = Cleaner, true = Drone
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
        timerText.text = Mathf.Ceil(Mathf.Max(timer, 0f)).ToString();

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
        SetExtras(cleanupExtraScripts, true);

        DisableDroneMovement();

        DisableMovement(detectivePlayer);
        SetExtras(detectiveExtraScripts, false);

        vcam.Follow = ResolveRoot(cleanupCameraRoot, cleanupPlayer);
    }

    // ---------------- SWITCH CLEANER / DRONE ----------------

    public void SwitchCleanupPlayer()
    {
        if (currentState != RoundState.CleanupPhase)
            return;

        controllingDrone = !controllingDrone;

        if (controllingDrone)
        {
            DisableMovement(cleanupPlayer);
            SetExtras(cleanupExtraScripts, false);

            EnableDroneMovement();

            Transform root = ResolveRoot(droneCameraRoot, dronePlayer);
            if (root != null) vcam.Follow = root;
        }
        else
        {
            DisableDroneMovement();

            EnableMovement(cleanupPlayer);
            SetExtras(cleanupExtraScripts, true);

            Transform root = ResolveRoot(cleanupCameraRoot, cleanupPlayer);
            if (root != null) vcam.Follow = root;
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
        SetExtras(cleanupExtraScripts, false);
        DisableDroneMovement();

        EnableMovement(detectivePlayer);
        SetExtras(detectiveExtraScripts, true);

        vcam.Follow = ResolveRoot(detectiveCameraRoot, detectivePlayer);
    }

    // ---------------- HELPERS ----------------

    // Usa o root atribuído; se estiver vazio, procura "PlayerCameraRoot" / "cameraroot"
    // em qualquer filho do jogador.
    Transform ResolveRoot(Transform assigned, GameObject player)
    {
        if (assigned != null)
            return assigned;

        if (player == null)
            return null;

        foreach (var t in player.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLower();
            if (n == "playercameraroot" || n == "cameraroot")
                return t;
        }

        Debug.LogWarning("RoundManager: não encontrei o camera root de " + player.name);
        return null;
    }

    void SetExtras(Behaviour[] list, bool on)
    {
        if (list == null) return;
        foreach (var b in list)
            if (b != null) b.enabled = on;
    }

    // ---------------- NORMAL PLAYER CONTROL ----------------
    // GetComponentInChildren também apanha o próprio objeto, por isso funciona
    // quer o jogador seja a raiz (personagem) quer o filho (Orc Idle).

    void DisableMovement(GameObject player)
    {
        var cc = player.GetComponentInChildren<CharacterController>(true);
        if (cc != null) cc.enabled = false;

        var fpc = player.GetComponentInChildren<FirstPersonController>(true);
        if (fpc != null) fpc.enabled = false;

        var inputs = player.GetComponentInChildren<StarterAssetsInputs>(true);
        if (inputs != null) inputs.enabled = false;

        var pi = player.GetComponentInChildren<PlayerInput>(true);
        if (pi != null) pi.enabled = false;
    }

    void EnableMovement(GameObject player)
    {
        var cc = player.GetComponentInChildren<CharacterController>(true);
        if (cc != null) cc.enabled = true;

        var fpc = player.GetComponentInChildren<FirstPersonController>(true);
        if (fpc != null) fpc.enabled = true;

        var inputs = player.GetComponentInChildren<StarterAssetsInputs>(true);
        if (inputs != null) inputs.enabled = true;

        var pi = player.GetComponentInChildren<PlayerInput>(true);
        if (pi != null) pi.enabled = true;
    }

    // ---------------- DRONE CONTROL ----------------

    void DisableDroneMovement()
    {
        if (dronePlayer == null) return;

        var d = dronePlayer.GetComponentInChildren<DroneFlightController>(true);
        if (d != null) d.enabled = false;
    }

    void EnableDroneMovement()
    {
        if (dronePlayer == null) return;

        var d = dronePlayer.GetComponentInChildren<DroneFlightController>(true);
        if (d != null) d.enabled = true;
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
        SetExtras(cleanupExtraScripts, false);
        DisableDroneMovement();
        DisableMovement(detectivePlayer);
        SetExtras(detectiveExtraScripts, false);

        // Liberta o rato para se poder clicar em botões do ecrã de vitória
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        winScreen.SetActive(true);

        winText.text = detectiveWon
            ? "Detetive venceu!"
            : "Cleanup Crew venceu!";
    }
}
*/