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
        if (currentState == RoundState.RoundEnd) return;

        timer -= Time.deltaTime;
        timerText.text = Mathf.Ceil(timer).ToString();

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
        detectivePlayer.SetActive(false);

        EnableMovement(cleanupPlayer);
        DisableMovement(detectivePlayer);

        vcam.Follow = cleanupPlayer.transform.Find("PlayerCameraRoot");
    }

    // ---------------- DETECTIVE PHASE ----------------

    public void StartDetectivePhase()
    {
        currentState = RoundState.DetectivePhase;
        timer = detectiveTime;

        cleanupPlayer.SetActive(true);   // fica visível
        detectivePlayer.SetActive(true); // detetive entra em jogo

        DisableMovement(cleanupPlayer);  // cleanup fica parado
        EnableMovement(detectivePlayer); // detetive anda

        vcam.Follow = detectivePlayer.transform.Find("PlayerCameraRoot");
    }

    // ---------------- MOVEMENT CONTROL ----------------

    void DisableMovement(GameObject player)
{
    var cc = player.GetComponent<CharacterController>();
    if (cc != null) cc.enabled = false;

    var fpc = player.GetComponent<FirstPersonController>();
    if (fpc != null) fpc.enabled = false;

    var inputs = player.GetComponent<StarterAssetsInputs>();
    if (inputs != null) inputs.enabled = false;

    var pi = player.GetComponent<PlayerInput>();
    if (pi != null) pi.enabled = false;
}


    void EnableMovement(GameObject player)
{
    var cc = player.GetComponent<CharacterController>();
    if (cc != null) cc.enabled = true;

    var fpc = player.GetComponent<FirstPersonController>();
    if (fpc != null) fpc.enabled = true;

    var inputs = player.GetComponent<StarterAssetsInputs>();
    if (inputs != null) inputs.enabled = true;

    var pi = player.GetComponent<PlayerInput>();
    if (pi != null) pi.enabled = true;
}

    // ---------------- END ROUND ----------------

    public void DetectiveFoundObject()
    {
        EndRound(true);
    }

    public void EndRound(bool detectiveWon)
    {
        currentState = RoundState.RoundEnd;

        winScreen.SetActive(true);
        winText.text = detectiveWon ? "Detetive venceu!" : "Cleanup Crew venceu!";
    }
}
