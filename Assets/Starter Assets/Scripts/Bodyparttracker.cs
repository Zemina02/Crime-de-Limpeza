
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Um por cena (pode ficar no mesmo objeto do RoundManager).
/// Na fase do detetive mostra "Partes: x/y":
///   x = peças (e corpo) que já estão dentro de um caixote (PartsCrate)
///   y = total: peças desmembradas + o resto do corpo (no máximo maxParts)
/// Quando x == y, o detetive vence.
/// </summary>
public class BodyPartTracker : MonoBehaviour
{
    public static BodyPartTracker Instance;

    [Header("UI")]
    [SerializeField] private TMP_Text counterText;
    [SerializeField] private string label = "Partes";

    [Header("Corpo")]
    [Tooltip("Opcional. Se vazio, procura o objeto com DetectiveWinTarget (raiz do corpo).")]
    [SerializeField] private Transform bodyRoot;
    [Tooltip("Quantas peças existem no total quando o corpo está todo desmembrado")]
    [SerializeField] private int maxParts = 6;
    [Tooltip("Que fração dos ossos do corpo tem de estar no caixote para o corpo contar")]
    [Range(0.1f, 1f)]
    [SerializeField] private float bodyInCrateFraction = 0.5f;

    [Header("Depuração")]
    [Tooltip("Mostra no ecrã (fase do detetive) informação para perceber porque é que o contador não sobe. Desliga quando estiver tudo a funcionar.")]
    [SerializeField] private bool showDebugInfo = true;

    public int Collected { get; private set; }

    /// <summary>
    /// Peças entregues no caixote (cada peça desmembrada vale 1; o resto do corpo
    /// vale as peças que sobram). Fica guardado mesmo que a peça saia do caixote.
    /// O ScoreManager multiplica isto pelos pontos por peça.
    /// </summary>
    public int DeliveredPieces => deliveredParts.Count + (bodyDelivered ? bodyPieces : 0);
    public int Total { get; private set; }

    private Rigidbody[] bodyRigidbodies;
    private bool bodySearched;

    private bool warnedNoCrate;

    // Entregas guardadas para a pontuação
    private readonly HashSet<TargetObjectPickupDetector> deliveredParts = new HashSet<TargetObjectPickupDetector>();
    private bool bodyDelivered;
    private int bodyPieces;

    // Valores só para a informação de depuração
    private bool dbgBodyFound;
    private int dbgBodyInside;
    private int dbgBodyValid;
    private GUIStyle bigStyle;
    private GUIStyle smallStyle;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        EnsureCounterUI();
    }

    // Se não atribuíste nenhum texto, cria o contador sozinho (canto superior esquerdo)
    private void EnsureCounterUI()
    {
        if (counterText != null) return;

        GameObject canvasGO = new GameObject("PartsCounterCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = canvasGO.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject textGO = new GameObject("PartsCounter");
        textGO.transform.SetParent(canvasGO.transform, false);

        TextMeshProUGUI t = textGO.AddComponent<TextMeshProUGUI>();
        t.text = $"{label}: 0/0";
        t.fontSize = 48f;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.raycastTarget = false;

        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(40f, -40f);
        rt.sizeDelta = new Vector2(800f, 100f);

        counterText = t;
    }

    private void Update()
    {
        if (RoundManager.Instance == null) return;

        bool detectivePhase = RoundManager.Instance.currentState == RoundState.DetectivePhase;

        // O contador só aparece na fase do detetive
        if (counterText != null)
        {
            if (detectivePhase && !counterText.gameObject.activeSelf &&
                counterText.gameObject != gameObject)
                counterText.gameObject.SetActive(true);

            counterText.enabled = detectivePhase;
        }

        // Nova ronda: limpa as entregas anteriores
        if (RoundManager.Instance.currentState == RoundState.CleanupPhase &&
            (deliveredParts.Count > 0 || bodyDelivered))
        {
            deliveredParts.Clear();
            bodyDelivered = false;
            bodyPieces = 0;
        }

        if (!detectivePhase) return;

        Recount();

        if (!warnedNoCrate && PartsCrate.All.Count == 0)
        {
            warnedNoCrate = true;
            Debug.LogWarning("BodyPartTracker: não há nenhum PartsCrate na cena. " +
                             "Cria um filho no caixote com Box Collider + PartsCrate.");
        }

        if (counterText != null)
            counterText.text = $"{label}: {Collected}/{Total}";

        if (Total > 0 && Collected >= Total)
            RoundManager.Instance.DetectiveFoundObject();
    }

    private void Recount()
    {
        int spawned = TargetObjectPickupDetector.All.Count;

        // Se todas as peças foram cortadas, já não sobra "resto do corpo"
        bool bodyExists = spawned < maxParts;
        Total = Mathf.Min(spawned + 1, maxParts);

        int collected = 0;

        foreach (var part in TargetObjectPickupDetector.All)
        {
            if (part != null && InAnyCrate(part.GetCenter()))
            {
                collected++;
                deliveredParts.Add(part); // os pontos ficam guardados
            }
        }

        if (bodyExists && BodyInCrate())
        {
            collected++;

            if (!bodyDelivered)
            {
                bodyDelivered = true;
                bodyPieces = Mathf.Max(0, maxParts - spawned); // o resto do corpo vale o que falta
            }
        }

        Collected = Mathf.Min(collected, Total);
    }

    private bool InAnyCrate(Vector3 point)
    {
        foreach (var crate in PartsCrate.All)
            if (crate != null && crate.Contains(point))
                return true;

        return false;
    }

    private bool BodyInCrate()
    {
        if (PartsCrate.All.Count == 0) return false;

        if (bodyRoot == null && !bodySearched)
        {
            bodySearched = true;
            var marker = FindFirstObjectByType<DetectiveWinTarget>();
            if (marker != null) bodyRoot = marker.transform;
        }

        dbgBodyFound = bodyRoot != null;
        if (bodyRoot == null) return false;

        if (bodyRigidbodies == null)
            bodyRigidbodies = bodyRoot.GetComponentsInChildren<Rigidbody>();

        if (bodyRigidbodies.Length == 0)
            return InAnyCrate(bodyRoot.position);

        int inside = 0;
        int valid = 0;

        foreach (var rb in bodyRigidbodies)
        {
            if (rb == null) continue;
            valid++;
            if (InAnyCrate(rb.worldCenterOfMass)) inside++;
        }

        dbgBodyInside = inside;
        dbgBodyValid = valid;

        return valid > 0 && (float)inside / valid >= bodyInCrateFraction;
    }

    // ---------------- INFORMAÇÃO NO ECRÃ (independente do Canvas) ----------------

    private void OnGUI()
    {
        if (RoundManager.Instance == null ||
            RoundManager.Instance.currentState != RoundState.DetectivePhase)
            return;

        if (bigStyle == null)
        {
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold };
            bigStyle.normal.textColor = Color.white;

            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            smallStyle.normal.textColor = Color.yellow;
        }

        float y = 10f;

        // Se o texto do Canvas não estiver visível, desenha o contador aqui
        bool uiVisible = counterText != null && counterText.enabled &&
                         counterText.gameObject.activeInHierarchy &&
                         counterText.canvas != null && counterText.canvas.enabled;

        if (!uiVisible)
        {
            GUI.Label(new Rect(20f, y, 900f, 44f), $"{label}: {Collected}/{Total}", bigStyle);
            y += 48f;
        }

        if (showDebugInfo)
        {
            string body = dbgBodyFound
                ? $"corpo encontrado, ossos no caixote: {dbgBodyInside}/{dbgBodyValid}"
                : "corpo NÃO encontrado (falta o DetectiveWinTarget na raiz do corpo)";

            GUI.Label(new Rect(20f, y, 1200f, 60f),
                $"[debug] caixotes: {PartsCrate.All.Count} | peças desmembradas: " +
                $"{TargetObjectPickupDetector.All.Count} | {body}", smallStyle);
        }
    }
}

/*
using TMPro;
using UnityEngine;

/// <summary>
/// Um por cena (pode ficar no mesmo objeto do RoundManager).
/// Na fase do detetive mostra "Partes: x/y":
///   x = peças (e corpo) que já estão dentro de um caixote (PartsCrate)
///   y = total: peças desmembradas + o resto do corpo (no máximo maxParts)
/// Quando x == y, o detetive vence.
/// </summary>
public class BodyPartTracker : MonoBehaviour
{
    public static BodyPartTracker Instance;

    [Header("UI")]
    [SerializeField] private TMP_Text counterText;
    [SerializeField] private string label = "Partes";

    [Header("Corpo")]
    [Tooltip("Opcional. Se vazio, procura o objeto com DetectiveWinTarget (raiz do corpo).")]
    [SerializeField] private Transform bodyRoot;
    [Tooltip("Quantas peças existem no total quando o corpo está todo desmembrado")]
    [SerializeField] private int maxParts = 6;
    [Tooltip("Que fração dos ossos do corpo tem de estar no caixote para o corpo contar")]
    [Range(0.1f, 1f)]
    [SerializeField] private float bodyInCrateFraction = 0.5f;

    [Header("Depuração")]
    [Tooltip("Mostra no ecrã (fase do detetive) informação para perceber porque é que o contador não sobe. Desliga quando estiver tudo a funcionar.")]
    [SerializeField] private bool showDebugInfo = true;

    public int Collected { get; private set; }
    public int Total { get; private set; }

    private Rigidbody[] bodyRigidbodies;
    private bool bodySearched;

    private bool warnedNoCrate;

    // Valores só para a informação de depuração
    private bool dbgBodyFound;
    private int dbgBodyInside;
    private int dbgBodyValid;
    private GUIStyle bigStyle;
    private GUIStyle smallStyle;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        EnsureCounterUI();
    }

    // Se não atribuíste nenhum texto, cria o contador sozinho (canto superior esquerdo)
    private void EnsureCounterUI()
    {
        if (counterText != null) return;

        GameObject canvasGO = new GameObject("PartsCounterCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = canvasGO.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject textGO = new GameObject("PartsCounter");
        textGO.transform.SetParent(canvasGO.transform, false);

        TextMeshProUGUI t = textGO.AddComponent<TextMeshProUGUI>();
        t.text = $"{label}: 0/0";
        t.fontSize = 48f;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.raycastTarget = false;

        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(40f, -40f);
        rt.sizeDelta = new Vector2(800f, 100f);

        counterText = t;
    }

    private void Update()
    {
        if (RoundManager.Instance == null) return;

        bool detectivePhase = RoundManager.Instance.currentState == RoundState.DetectivePhase;

        // O contador só aparece na fase do detetive
        if (counterText != null)
        {
            if (detectivePhase && !counterText.gameObject.activeSelf &&
                counterText.gameObject != gameObject)
                counterText.gameObject.SetActive(true);

            counterText.enabled = detectivePhase;
        }

        if (!detectivePhase) return;

        Recount();

        if (!warnedNoCrate && PartsCrate.All.Count == 0)
        {
            warnedNoCrate = true;
            Debug.LogWarning("BodyPartTracker: não há nenhum PartsCrate na cena. " +
                             "Cria um filho no caixote com Box Collider + PartsCrate.");
        }

        if (counterText != null)
            counterText.text = $"{label}: {Collected}/{Total}";

        if (Total > 0 && Collected >= Total)
            RoundManager.Instance.DetectiveFoundObject();
    }

    private void Recount()
    {
        int spawned = TargetObjectPickupDetector.All.Count;

        // Se todas as peças foram cortadas, já não sobra "resto do corpo"
        bool bodyExists = spawned < maxParts;
        Total = Mathf.Min(spawned + 1, maxParts);

        int collected = 0;

        foreach (var part in TargetObjectPickupDetector.All)
        {
            if (part != null && InAnyCrate(part.GetCenter()))
                collected++;
        }

        if (bodyExists && BodyInCrate())
            collected++;

        Collected = Mathf.Min(collected, Total);
    }

    private bool InAnyCrate(Vector3 point)
    {
        foreach (var crate in PartsCrate.All)
            if (crate != null && crate.Contains(point))
                return true;

        return false;
    }

    private bool BodyInCrate()
    {
        if (PartsCrate.All.Count == 0) return false;

        if (bodyRoot == null && !bodySearched)
        {
            bodySearched = true;
            var marker = FindFirstObjectByType<DetectiveWinTarget>();
            if (marker != null) bodyRoot = marker.transform;
        }

        dbgBodyFound = bodyRoot != null;
        if (bodyRoot == null) return false;

        if (bodyRigidbodies == null)
            bodyRigidbodies = bodyRoot.GetComponentsInChildren<Rigidbody>();

        if (bodyRigidbodies.Length == 0)
            return InAnyCrate(bodyRoot.position);

        int inside = 0;
        int valid = 0;

        foreach (var rb in bodyRigidbodies)
        {
            if (rb == null) continue;
            valid++;
            if (InAnyCrate(rb.worldCenterOfMass)) inside++;
        }

        dbgBodyInside = inside;
        dbgBodyValid = valid;

        return valid > 0 && (float)inside / valid >= bodyInCrateFraction;
    }

    // ---------------- INFORMAÇÃO NO ECRÃ (independente do Canvas) ----------------

    private void OnGUI()
    {
        if (RoundManager.Instance == null ||
            RoundManager.Instance.currentState != RoundState.DetectivePhase)
            return;

        if (bigStyle == null)
        {
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold };
            bigStyle.normal.textColor = Color.white;

            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            smallStyle.normal.textColor = Color.yellow;
        }

        float y = 10f;

        // Se o texto do Canvas não estiver visível, desenha o contador aqui
        bool uiVisible = counterText != null && counterText.enabled &&
                         counterText.gameObject.activeInHierarchy &&
                         counterText.canvas != null && counterText.canvas.enabled;

        if (!uiVisible)
        {
            GUI.Label(new Rect(20f, y, 900f, 44f), $"{label}: {Collected}/{Total}", bigStyle);
            y += 48f;
        }

        if (showDebugInfo)
        {
            string body = dbgBodyFound
                ? $"corpo encontrado, ossos no caixote: {dbgBodyInside}/{dbgBodyValid}"
                : "corpo NÃO encontrado (falta o DetectiveWinTarget na raiz do corpo)";

            GUI.Label(new Rect(20f, y, 1200f, 60f),
                $"[debug] caixotes: {PartsCrate.All.Count} | peças desmembradas: " +
                $"{TargetObjectPickupDetector.All.Count} | {body}", smallStyle);
        }
    }
}*/

/*using TMPro;
using UnityEngine;

/// <summary>
/// Um por cena (pode ficar no mesmo objeto do RoundManager).
/// Na fase do detetive mostra "Partes: x/y":
///   x = peças (e corpo) que já estão dentro de um caixote (PartsCrate)
///   y = total: peças desmembradas + o resto do corpo (no máximo maxParts)
/// Quando x == y, o detetive vence.
/// </summary>
public class BodyPartTracker : MonoBehaviour
{
    public static BodyPartTracker Instance;

    [Header("UI")]
    [SerializeField] private TMP_Text counterText;
    [SerializeField] private string label = "Partes";

    [Header("Corpo")]
    [Tooltip("Opcional. Se vazio, procura o objeto com DetectiveWinTarget (raiz do corpo).")]
    [SerializeField] private Transform bodyRoot;
    [Tooltip("Quantas peças existem no total quando o corpo está todo desmembrado")]
    [SerializeField] private int maxParts = 6;
    [Tooltip("Que fração dos ossos do corpo tem de estar no caixote para o corpo contar")]
    [Range(0.1f, 1f)]
    [SerializeField] private float bodyInCrateFraction = 0.5f;

    public int Collected { get; private set; }
    public int Total { get; private set; }

    private Rigidbody[] bodyRigidbodies;
    private bool bodySearched;

    private void Awake()
    {
        Instance = this;
    }

    private void Update()
    {
        if (RoundManager.Instance == null) return;

        bool detectivePhase = RoundManager.Instance.currentState == RoundState.DetectivePhase;

        // O contador só aparece na fase do detetive
        if (counterText != null)
            counterText.gameObject.SetActive(detectivePhase);

        if (!detectivePhase) return;

        Recount();

        if (counterText != null)
            counterText.text = $"{label}: {Collected}/{Total}";

        if (Total > 0 && Collected >= Total)
            RoundManager.Instance.DetectiveFoundObject();
    }

    private void Recount()
    {
        int spawned = TargetObjectPickupDetector.All.Count;

        // Se todas as peças foram cortadas, já não sobra "resto do corpo"
        bool bodyExists = spawned < maxParts;
        Total = Mathf.Min(spawned + 1, maxParts);

        int collected = 0;

        foreach (var part in TargetObjectPickupDetector.All)
        {
            if (part != null && InAnyCrate(part.GetCenter()))
                collected++;
        }

        if (bodyExists && BodyInCrate())
            collected++;

        Collected = Mathf.Min(collected, Total);
    }

    private bool InAnyCrate(Vector3 point)
    {
        foreach (var crate in PartsCrate.All)
            if (crate != null && crate.Contains(point))
                return true;

        return false;
    }

    private bool BodyInCrate()
    {
        if (PartsCrate.All.Count == 0) return false;

        if (bodyRoot == null && !bodySearched)
        {
            bodySearched = true;
            var marker = FindFirstObjectByType<DetectiveWinTarget>();
            if (marker != null) bodyRoot = marker.transform;
        }

        if (bodyRoot == null) return false;

        if (bodyRigidbodies == null)
            bodyRigidbodies = bodyRoot.GetComponentsInChildren<Rigidbody>();

        if (bodyRigidbodies.Length == 0)
            return InAnyCrate(bodyRoot.position);

        int inside = 0;
        int valid = 0;

        foreach (var rb in bodyRigidbodies)
        {
            if (rb == null) continue;
            valid++;
            if (InAnyCrate(rb.worldCenterOfMass)) inside++;
        }

        return valid > 0 && (float)inside / valid >= bodyInCrateFraction;
    }
}*/

/*using TMPro;
using UnityEngine;

/// <summary>
/// Um por cena (pode ficar no mesmo objeto do RoundManager).
/// Conta as partes do corpo que existem na cena (TargetObjectPickupDetector) e,
/// quando o detetive já encontrou todas, chama RoundManager.DetectiveFoundObject().
/// </summary>
public class BodyPartTracker : MonoBehaviour
{
    public static BodyPartTracker Instance;

    [Header("UI (opcional)")]
    [SerializeField] private TMP_Text counterText;

    private void Awake()
    {
        Instance = this;
    }

    private void Update()
    {
        if (counterText == null || RoundManager.Instance == null) return;

        bool detectivePhase = RoundManager.Instance.currentState == RoundState.DetectivePhase;
        counterText.gameObject.SetActive(detectivePhase);

        if (detectivePhase)
            counterText.text = $"Partes: {CountFound()}/{TargetObjectPickupDetector.All.Count}";
    }

    public void CheckAllFound()
    {
        var all = TargetObjectPickupDetector.All;
        if (all.Count == 0) return;

        foreach (var p in all)
            if (p != null && !p.Found) return;

        if (RoundManager.Instance != null)
            RoundManager.Instance.DetectiveFoundObject();
    }

    private int CountFound()
    {
        int n = 0;
        foreach (var p in TargetObjectPickupDetector.All)
            if (p != null && p.Found) n++;
        return n;
    }
}*/