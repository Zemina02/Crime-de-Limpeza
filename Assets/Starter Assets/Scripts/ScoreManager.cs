using Mirror;
using StarterAssets;
using TMPro;
using UnityEngine;

public enum RoundWinner : byte { Detectives, Cleanup, Draw }

/// <summary>Resultado enviado de uma só vez, para os clientes nunca o verem incompleto.</summary>
public struct RoundResult
{
    public bool valid;
    public RoundWinner winner;
    public bool completedAll;
    public int detectiveScore;
    public int cleanupScore;
}

/// <summary>
/// Versão online. Põe no MESMO objeto do NetworkRoundManager.
/// O SERVIDOR calcula os pontos e o vencedor; os clientes mostram a UI.
/// </summary>
public class ScoreManager : NetworkBehaviour
{
    public static ScoreManager Instance;

    [Header("Pontos - Detetives")]
    [SerializeField] private int pointsPerPiece = 100;

    [Header("Pontos - Cleanup Crew")]
    [SerializeField] private int pointsPerStainCleaned = 10;
    [SerializeField] private float timeInterval = 20f;
    [SerializeField] private int pointsPerInterval = 50;
    [SerializeField] private bool timePointsInDetectivePhase = true;
    [SerializeField] private bool timePointsInCleanupPhase = false;

    [Header("UI dos pontos (opcional: se vazio, cria no canto superior direito)")]
    [SerializeField] private TMP_Text detectiveScoreText;
    [SerializeField] private TMP_Text cleanupScoreText;
    [SerializeField] private string detectiveLabel = "Detetives";
    [SerializeField] private string cleanupLabel = "Cleanup Crew";

    [Header("Ecrã de vitória (arrasta o do Canvas)")]
    [SerializeField] private GameObject winScreen;
    [SerializeField] private TMP_Text winText;
    [SerializeField] private string detectiveWinText = "Detetive venceu!";
    [SerializeField] private string cleanupWinText = "Cleanup Crew venceu!";
    [SerializeField] private string drawText = "Empate!";

    [SyncVar] private int detectiveScore;
    [SyncVar] private int cleanupScore;
    [SyncVar(hook = nameof(OnResultChanged))] private RoundResult result;

    // Só no servidor
    private float stainScore;
    private int timeScore;
    private float timeAccumulator;

    private void Awake()
    {
        Instance = this;
        if (winScreen != null) winScreen.SetActive(false);
    }

    public override void OnStartServer()
    {
        stainScore = 0f;
        timeScore = 0;
        timeAccumulator = 0f;
        detectiveScore = 0;
        cleanupScore = 0;
        result = default;

        BloodStain.OnCleaned += HandleStainCleaned;
    }

    public override void OnStopServer()
    {
        BloodStain.OnCleaned -= HandleStainCleaned;
    }

    public override void OnStartClient()
    {
        EnsureUI();
        ShowResult(result); // para quem entra depois de a ronda acabar
    }

    private void HandleStainCleaned(float fraction)
    {
        NetworkRoundManager rm = NetworkRoundManager.Instance;
        if (rm == null || rm.phase != OnlineRoundPhase.Cleanup) return;

        stainScore += fraction * pointsPerStainCleaned;
    }

    private void Update()
    {
        if (isServer) ServerTick();

        if (isClient && detectiveScoreText != null && cleanupScoreText != null)
        {
            detectiveScoreText.SetText(detectiveLabel + ": {0}", detectiveScore);
            cleanupScoreText.SetText(cleanupLabel + ": {0}", cleanupScore);
        }
    }

    [Server]
    private void ServerTick()
    {
        NetworkRoundManager rm = NetworkRoundManager.Instance;
        if (rm == null || result.valid) return; // depois do fim, os pontos ficam fixos

        bool countTime =
            (rm.phase == OnlineRoundPhase.Investigation && timePointsInDetectivePhase) ||
            (rm.phase == OnlineRoundPhase.Cleanup && timePointsInCleanupPhase);

        if (countTime && timeInterval > 0f)
        {
            timeAccumulator += Time.deltaTime;

            while (timeAccumulator >= timeInterval)
            {
                timeAccumulator -= timeInterval;
                timeScore += pointsPerInterval;
            }
        }

        UpdateScores();
    }

    [Server]
    private void UpdateScores()
    {
        if (BodyPartTracker.Instance != null)
            detectiveScore = BodyPartTracker.Instance.DeliveredPieces * pointsPerPiece;

        cleanupScore = Mathf.RoundToInt(stainScore) + timeScore;
    }

    /// <summary>Chamado pelo NetworkRoundManager quando a ronda acaba.</summary>
    [Server]
    public RoundWinner ServerFinishRound(bool completedAll)
    {
        UpdateScores();

        RoundWinner winner;
        if (completedAll || detectiveScore > cleanupScore) winner = RoundWinner.Detectives;
        else if (cleanupScore > detectiveScore) winner = RoundWinner.Cleanup;
        else winner = RoundWinner.Draw;

        result = new RoundResult
        {
            valid = true,
            winner = winner,
            completedAll = completedAll,
            detectiveScore = detectiveScore,
            cleanupScore = cleanupScore
        };

        return winner;
    }

    private void OnResultChanged(RoundResult oldValue, RoundResult newValue)
    {
        ShowResult(newValue);
    }

    private void ShowResult(RoundResult r)
    {
        if (!r.valid || winScreen == null || winText == null) return;

        string headline = r.winner == RoundWinner.Detectives ? detectiveWinText
                        : r.winner == RoundWinner.Cleanup ? cleanupWinText
                        : drawText;

        string reason = r.completedAll ? "todas as partes encontradas"
                      : r.winner == RoundWinner.Draw ? "pontuação igual"
                      : "por pontuação";

        winText.text = $"{headline}\n({reason})\n\n{detectiveLabel}: {r.detectiveScore}\n{cleanupLabel}: {r.cleanupScore}";
        winScreen.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>Liga ao botão "Sair" do ecrã de vitória.</summary>
    public void ExitToMainMenu()
    {
        // O NetworkManager carrega a Offline Scene definida no Inspector
        if (NetworkServer.active) NetworkManager.singleton.StopHost();
        else NetworkManager.singleton.StopClient();
    }

    private void EnsureUI()
    {
        if (detectiveScoreText != null && cleanupScoreText != null) return;

        GameObject canvasGO = new GameObject("ScoreCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;

        var scaler = canvasGO.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        if (detectiveScoreText == null)
            detectiveScoreText = CreateText(canvasGO.transform, "DetectiveScore", new Vector2(-40f, -40f));

        if (cleanupScoreText == null)
            cleanupScoreText = CreateText(canvasGO.transform, "CleanupScore", new Vector2(-40f, -100f));
    }

    private TMP_Text CreateText(Transform parent, string name, Vector2 position)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = 40f;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.TopRight;
        t.raycastTarget = false;

        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = position;
        rt.sizeDelta = new Vector2(700f, 60f);

        return t;
    }
}


/*using TMPro;
using UnityEngine;

/// <summary>
/// Um por cena (pode ficar no mesmo objeto do RoundManager).
///
/// DETETIVES: 100 pontos por cada peça entregue no caixote. O resto do corpo vale
///            as peças que sobram (ex.: braço cortado: braço = 100, resto = 500;
///            corpo inteiro = 600).
/// CLEANUP:   pontos por limpar sangue + pontos por cada intervalo de tempo que passa.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    [Header("Pontos - Detetives")]
    [SerializeField] private int pointsPerPiece = 100;

    [Header("Pontos - Cleanup Crew")]
    [Tooltip("Pontos por uma mancha limpa por completo (limpar metade dá metade)")]
    [SerializeField] private int pointsPerStainCleaned = 10;
    [Tooltip("De quantos em quantos segundos a Cleanup ganha pontos por tempo")]
    [SerializeField] private float timeInterval = 20f;
    [Tooltip("Pontos ganhos em cada intervalo")]
    [SerializeField] private int pointsPerInterval = 50;
    [Tooltip("Conta tempo enquanto os detetives procuram (o Cleaner está a 'sobreviver')")]
    [SerializeField] private bool timePointsInDetectivePhase = true;
    [Tooltip("Conta tempo também durante a fase de limpeza")]
    [SerializeField] private bool timePointsInCleanupPhase = false;

    [Header("UI (opcional: se vazio, cria no canto superior direito)")]
    [SerializeField] private TMP_Text detectiveScoreText;
    [SerializeField] private TMP_Text cleanupScoreText;
    [SerializeField] private string detectiveLabel = "Detetives";
    [SerializeField] private string cleanupLabel = "Cleanup Crew";

    [Header("Resultado final")]
    [SerializeField] private string detectiveWinText = "Detetive venceu!";
    [SerializeField] private string cleanupWinText = "Cleanup Crew venceu!";
    [SerializeField] private string drawText = "Empate!";

    public int DetectiveScore { get; private set; }
    public int CleanupScore => Mathf.RoundToInt(stainScore) + timeScore;

    private float stainScore;
    private int timeScore;
    private float timeAccumulator;
    private bool finalShown;

    private int lastDetective = -1;
    private int lastCleanup = -1;

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        BloodStain.OnCleaned += HandleStainCleaned;
    }

    private void OnDisable()
    {
        BloodStain.OnCleaned -= HandleStainCleaned;
    }

    private void Start()
    {
        EnsureUI();
    }

    private void HandleStainCleaned(float fraction)
    {
        if (RoundManager.Instance == null ||
            RoundManager.Instance.currentState != RoundState.CleanupPhase)
            return;

        stainScore += fraction * pointsPerStainCleaned;
    }

    private void Update()
    {
        RoundManager rm = RoundManager.Instance;
        if (rm == null) return;

        // ----- Pontos por tempo (Cleanup) -----
        bool countTime =
            (rm.currentState == RoundState.DetectivePhase && timePointsInDetectivePhase) ||
            (rm.currentState == RoundState.CleanupPhase && timePointsInCleanupPhase);

        if (countTime && timeInterval > 0f)
        {
            timeAccumulator += Time.deltaTime;

            while (timeAccumulator >= timeInterval)
            {
                timeAccumulator -= timeInterval;
                timeScore += pointsPerInterval;
            }
        }

        // ----- Pontos dos detetives -----
        if (BodyPartTracker.Instance != null)
            DetectiveScore = BodyPartTracker.Instance.DeliveredPieces * pointsPerPiece;

        // ----- UI -----
        int cleanup = CleanupScore;

        if (DetectiveScore != lastDetective && detectiveScoreText != null)
        {
            lastDetective = DetectiveScore;
            detectiveScoreText.text = $"{detectiveLabel}: {DetectiveScore}";
        }

        if (cleanup != lastCleanup && cleanupScoreText != null)
        {
            lastCleanup = cleanup;
            cleanupScoreText.text = $"{cleanupLabel}: {cleanup}";
        }

        // ----- No fim da ronda, define o vencedor e mostra a pontuação -----
        if (rm.currentState == RoundState.RoundEnd && !finalShown && rm.winText != null)
        {
            finalShown = true;

            // Se os detetives entregaram tudo, ganham sempre.
            // Caso contrário (acabou o tempo), ganha quem tiver mais pontos.
            bool completedAll = BodyPartTracker.Instance != null && BodyPartTracker.Instance.CompletedAll;

            string headline;
            string reason;

            if (completedAll)
            {
                headline = detectiveWinText;
                reason = "todas as partes encontradas";
            }
            else if (DetectiveScore > cleanup)
            {
                headline = detectiveWinText;
                reason = "por pontuação";
            }
            else if (cleanup > DetectiveScore)
            {
                headline = cleanupWinText;
                reason = "por pontuação";
            }
            else
            {
                headline = drawText;
                reason = "pontuação igual";
            }

            rm.winText.text = $"{headline}\n({reason})\n\n{detectiveLabel}: {DetectiveScore}\n{cleanupLabel}: {cleanup}";
        }
    }

    // ---------------- UI AUTOMÁTICA ----------------

    private void EnsureUI()
    {
        if (detectiveScoreText != null && cleanupScoreText != null) return;

        GameObject canvasGO = new GameObject("ScoreCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;

        var scaler = canvasGO.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        if (detectiveScoreText == null)
            detectiveScoreText = CreateText(canvasGO.transform, "DetectiveScore", new Vector2(-40f, -40f));

        if (cleanupScoreText == null)
            cleanupScoreText = CreateText(canvasGO.transform, "CleanupScore", new Vector2(-40f, -100f));

        detectiveScoreText.text = $"{detectiveLabel}: 0";
        cleanupScoreText.text = $"{cleanupLabel}: 0";
    }

    private TMP_Text CreateText(Transform parent, string name, Vector2 position)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = 40f;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.TopRight;
        t.raycastTarget = false;

        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = position;
        rt.sizeDelta = new Vector2(700f, 60f);

        return t;
    }
}*/

/*using TMPro;
using UnityEngine;

/// <summary>
/// Um por cena (pode ficar no mesmo objeto do RoundManager).
///
/// DETETIVES: 100 pontos por cada peça entregue no caixote. O resto do corpo vale
///            as peças que sobram (ex.: braço cortado: braço = 100, resto = 500;
///            corpo inteiro = 600).
/// CLEANUP:   pontos por limpar sangue + pontos por cada intervalo de tempo que passa.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    [Header("Pontos - Detetives")]
    [SerializeField] private int pointsPerPiece = 100;

    [Header("Pontos - Cleanup Crew")]
    [Tooltip("Pontos por uma mancha limpa por completo (limpar metade dá metade)")]
    [SerializeField] private int pointsPerStainCleaned = 10;
    [Tooltip("De quantos em quantos segundos a Cleanup ganha pontos por tempo")]
    [SerializeField] private float timeInterval = 20f;
    [Tooltip("Pontos ganhos em cada intervalo")]
    [SerializeField] private int pointsPerInterval = 50;
    [Tooltip("Conta tempo enquanto os detetives procuram (o Cleaner está a 'sobreviver')")]
    [SerializeField] private bool timePointsInDetectivePhase = true;
    [Tooltip("Conta tempo também durante a fase de limpeza")]
    [SerializeField] private bool timePointsInCleanupPhase = false;

    [Header("UI (opcional: se vazio, cria no canto superior direito)")]
    [SerializeField] private TMP_Text detectiveScoreText;
    [SerializeField] private TMP_Text cleanupScoreText;
    [SerializeField] private string detectiveLabel = "Detetives";
    [SerializeField] private string cleanupLabel = "Cleanup Crew";

    public int DetectiveScore { get; private set; }
    public int CleanupScore => Mathf.RoundToInt(stainScore) + timeScore;

    private float stainScore;
    private int timeScore;
    private float timeAccumulator;
    private bool finalShown;

    private int lastDetective = -1;
    private int lastCleanup = -1;

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        BloodStain.OnCleaned += HandleStainCleaned;
    }

    private void OnDisable()
    {
        BloodStain.OnCleaned -= HandleStainCleaned;
    }

    private void Start()
    {
        EnsureUI();
    }

    private void HandleStainCleaned(float fraction)
    {
        if (RoundManager.Instance == null ||
            RoundManager.Instance.currentState != RoundState.CleanupPhase)
            return;

        stainScore += fraction * pointsPerStainCleaned;
    }

    private void Update()
    {
        RoundManager rm = RoundManager.Instance;
        if (rm == null) return;

        // ----- Pontos por tempo (Cleanup) -----
        bool countTime =
            (rm.currentState == RoundState.DetectivePhase && timePointsInDetectivePhase) ||
            (rm.currentState == RoundState.CleanupPhase && timePointsInCleanupPhase);

        if (countTime && timeInterval > 0f)
        {
            timeAccumulator += Time.deltaTime;

            while (timeAccumulator >= timeInterval)
            {
                timeAccumulator -= timeInterval;
                timeScore += pointsPerInterval;
            }
        }

        // ----- Pontos dos detetives -----
        if (BodyPartTracker.Instance != null)
            DetectiveScore = BodyPartTracker.Instance.DeliveredPieces * pointsPerPiece;

        // ----- UI -----
        int cleanup = CleanupScore;

        if (DetectiveScore != lastDetective && detectiveScoreText != null)
        {
            lastDetective = DetectiveScore;
            detectiveScoreText.text = $"{detectiveLabel}: {DetectiveScore}";
        }

        if (cleanup != lastCleanup && cleanupScoreText != null)
        {
            lastCleanup = cleanup;
            cleanupScoreText.text = $"{cleanupLabel}: {cleanup}";
        }

        // ----- No fim da ronda, acrescenta a pontuação ao ecrã de vitória -----
        if (rm.currentState == RoundState.RoundEnd && !finalShown && rm.winText != null)
        {
            finalShown = true;
            rm.winText.text += $"\n\n{detectiveLabel}: {DetectiveScore}\n{cleanupLabel}: {cleanup}";
        }
    }

    // ---------------- UI AUTOMÁTICA ----------------

    private void EnsureUI()
    {
        if (detectiveScoreText != null && cleanupScoreText != null) return;

        GameObject canvasGO = new GameObject("ScoreCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;

        var scaler = canvasGO.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        if (detectiveScoreText == null)
            detectiveScoreText = CreateText(canvasGO.transform, "DetectiveScore", new Vector2(-40f, -40f));

        if (cleanupScoreText == null)
            cleanupScoreText = CreateText(canvasGO.transform, "CleanupScore", new Vector2(-40f, -100f));

        detectiveScoreText.text = $"{detectiveLabel}: 0";
        cleanupScoreText.text = $"{cleanupLabel}: 0";
    }

    private TMP_Text CreateText(Transform parent, string name, Vector2 position)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = 40f;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.TopRight;
        t.raycastTarget = false;

        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = position;
        rt.sizeDelta = new Vector2(700f, 60f);

        return t;
    }
}*/