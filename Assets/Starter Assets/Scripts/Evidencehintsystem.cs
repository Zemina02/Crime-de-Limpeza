
/*using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Põe este script no mesmo objeto do RoundManager.
///
/// Na fase do detetive:
///  1. O detetive tem de INTERAGIR com cada mancha: apontar a mira para ela (a menos de 3 m)
///     e manter premida a tecla (E por defeito) até a barra encher. A mancha fica "recolhida"
///     e muda de cor.
///  2. A cada 10 provas recolhidas, o jogo MARCA a peça mais próxima (ou o resto do corpo)
///     durante alguns segundos:
///       - um marcador pulsante no ecrã, visível através das paredes, com a distância;
///       - uma seta na borda do ecrã a apontar para ela quando está fora da vista;
///       - um aviso "PISTA!" no topo.
/// </summary>
public class EvidenceHintSystem : MonoBehaviour
{
    [Header("Recolher provas (interação)")]
    [SerializeField] private Key inspectKey = Key.E;
    [Tooltip("Distância máxima a que se pode recolher uma prova")]
    [SerializeField] private float inspectRange = 3f;
    [Tooltip("Segundos a manter a tecla premida sobre a mancha")]
    [SerializeField] private float inspectDuration = 1.5f;
    [Tooltip("Folga (em metros) à volta da mira. Quanto menor, mais preciso tens de ser.")]
    [SerializeField] private float aimLeeway = 0.03f;
    [SerializeField] private Color discoveredTint = new Color(1f, 0.35f, 0.1f);

    [Header("Pista")]
    [Tooltip("Quantas provas recolhidas são precisas para uma pista")]
    [SerializeField] private int stainsPerHint = 10;
    [Tooltip("Durante quantos segundos a peça fica marcada")]
    [SerializeField] private float hintDuration = 8f;
    [SerializeField] private Color hintColor = new Color(1f, 0.85f, 0.1f);

    [Header("Ecrã")]
    [SerializeField] private bool showCounter = true;
    [Tooltip("Margem das setas em relação à borda do ecrã (pixels)")]
    [SerializeField] private float edgeMargin = 70f;

    private int collectedSinceHint;

    private BloodStain inspectTarget;
    private float inspectProgress;

    private bool hintActive;
    private float hintEnd;
    private float bannerEnd;
    private TargetObjectPickupDetector hintPart;
    private bool hintIsBody;

    private Texture2D ringTex;
    private Texture2D arrowTex;
    private GUIStyle counterStyle;
    private GUIStyle labelStyle;
    private GUIStyle bannerStyle;

    private void Awake()
    {
        ringTex = MakeRing(64);
        arrowTex = MakeArrow(64);
    }

    private void Update()
    {
        RoundManager rm = RoundManager.Instance;
        if (rm == null) return;

        if (rm.currentState != RoundState.DetectivePhase)
        {
            if (hintActive) StopHint();
            inspectTarget = null;
            inspectProgress = 0f;
            if (rm.currentState == RoundState.CleanupPhase) collectedSinceHint = 0;
            return;
        }

        UpdateInspection();
        UpdateHint();
    }

    // ---------------- RECOLHER PROVAS ----------------

    private void UpdateInspection()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        BloodStain aimed = FindAimedStain(cam);

        if (aimed != inspectTarget)
        {
            inspectTarget = aimed;
            inspectProgress = 0f;
        }

        bool holding = Keyboard.current != null && Keyboard.current[inspectKey].isPressed;

        if (inspectTarget != null && holding)
        {
            inspectProgress += Time.deltaTime / Mathf.Max(0.1f, inspectDuration);

            if (inspectProgress >= 1f)
            {
                CollectEvidence(inspectTarget);
                inspectTarget = null;
                inspectProgress = 0f;
            }
        }
        else
        {
            inspectProgress = Mathf.Max(0f, inspectProgress - Time.deltaTime * 2f);
        }
    }

    // A mancha para onde a mira aponta (o raio do centro do ecrã tem de acertar nela)
    private BloodStain FindAimedStain(Camera cam)
    {
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (!Physics.Raycast(ray, out RaycastHit hit, inspectRange, ~0, QueryTriggerInteraction.Ignore))
            return null;

        BloodStain best = null;
        float bestSqr = float.MaxValue;

        var stains = BloodStain.All;
        for (int i = 0; i < stains.Count; i++)
        {
            BloodStain s = stains[i];
            if (s == null || s.Discovered) continue;

            // Tem de estar na mesma superfície que a mira está a ver
            Vector3 normal = -s.transform.forward;
            if (Vector3.Dot(normal, hit.normal) < 0.7f) continue;

            float sqr = (s.transform.position - hit.point).sqrMagnitude;
            if (sqr >= bestSqr || sqr > 1f) continue;

            // A mira tem de estar mesmo por cima da parte visível da mancha
            if (!s.ContainsWorldPoint(hit.point, aimLeeway)) continue;

            best = s;
            bestSqr = sqr;
        }

        return best;
    }

    private void CollectEvidence(BloodStain stain)
    {
        stain.MarkDiscovered(discoveredTint);
        GameAudioManager.PlayEvidenceReveal();
        collectedSinceHint++;

        if (collectedSinceHint >= stainsPerHint && TriggerHint())
            collectedSinceHint = 0;
    }

    // ---------------- PISTA ----------------

    private bool TriggerHint()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;

        BodyPartTracker tracker = BodyPartTracker.Instance;
        Vector3 from = cam.transform.position;

        TargetObjectPickupDetector bestPart = null;
        bool bestIsBody = false;
        float bestDist = float.MaxValue;

        // Peças desmembradas que ainda não estão no caixote
        foreach (var part in TargetObjectPickupDetector.All)
        {
            if (part == null) continue;

            Vector3 c = part.GetCenter();
            if (tracker != null && tracker.IsInAnyCrate(c)) continue;

            float d = (c - from).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                bestPart = part;
                bestIsBody = false;
            }
        }

        // O resto do corpo, se ainda sobra e não foi entregue
        if (tracker != null && tracker.BodyRemains && !tracker.BodyDelivered &&
            tracker.TryGetBodyCenter(out Vector3 bodyCenter))
        {
            float d = (bodyCenter - from).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                bestPart = null;
                bestIsBody = true;
            }
        }

        if (bestPart == null && !bestIsBody) return false;

        hintPart = bestPart;
        hintIsBody = bestIsBody;
        hintActive = true;
        hintEnd = Time.time + hintDuration;
        bannerEnd = Time.time + 3f;

        return true;
    }

    private bool TryGetHintPosition(out Vector3 pos)
    {
        pos = default;

        if (hintPart != null)
        {
            pos = hintPart.GetCenter();
            return true;
        }

        if (hintIsBody && BodyPartTracker.Instance != null)
            return BodyPartTracker.Instance.TryGetBodyCenter(out pos);

        return false;
    }

    private void UpdateHint()
    {
        if (!hintActive) return;

        if (Time.time >= hintEnd || !TryGetHintPosition(out Vector3 pos))
        {
            StopHint();
            return;
        }

        // Se a peça já foi entregue no caixote, a pista termina
        BodyPartTracker tracker = BodyPartTracker.Instance;
        if (hintPart != null && tracker != null && tracker.IsInAnyCrate(pos))
            StopHint();
    }

    private void StopHint()
    {
        hintActive = false;
        hintPart = null;
        hintIsBody = false;
    }

    // ---------------- ECRÃ ----------------

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

        RoundManager rm = RoundManager.Instance;
        if (rm == null || rm.currentState != RoundState.DetectivePhase) return;

        EnsureStyles();

        // Contador de provas
        if (showCounter)
        {
           GUI.Label(
           new Rect(20f, 50f, 300f, 36f),
           $"Provas: {collectedSinceHint}/{stainsPerHint}",
           counterStyle
           );
        }

        DrawInspectPrompt();

        if (!hintActive) return;

        // Aviso no topo
        if (Time.time < bannerEnd)
        {
            float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 8f);
            Color prev = GUI.color;
            GUI.color = new Color(hintColor.r, hintColor.g, hintColor.b, pulse);
            GUI.Label(new Rect(0f, 60f, Screen.width, 60f), "PISTA!  Uma peça foi marcada", bannerStyle);
            GUI.color = prev;
        }

        DrawMarker();
    }

    private void DrawInspectPrompt()
    {
        if (inspectTarget == null) return;

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;

        string text = inspectProgress > 0.02f
            ? "A recolher prova..."
            : $"Mantém [{inspectKey}] para recolher prova";

        GUI.Label(new Rect(cx - 250f, cy + 50f, 500f, 30f), text, labelStyle);

        // Barra de progresso
        float w = 220f, h = 12f;
        Rect bar = new Rect(cx - w * 0.5f, cy + 86f, w, h);

        Color prev = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), Texture2D.whiteTexture);

        GUI.color = hintColor;
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(inspectProgress), bar.height), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    private void DrawMarker()
    {
        Camera cam = Camera.main;
        if (cam == null || !TryGetHintPosition(out Vector3 world)) return;

        Vector3 sp = cam.WorldToScreenPoint(world + Vector3.up * 0.3f);
        float dist = Vector3.Distance(cam.transform.position, world);

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;

        bool onScreen = sp.z > 0f &&
                        sp.x > edgeMargin && sp.x < Screen.width - edgeMargin &&
                        sp.y > edgeMargin && sp.y < Screen.height - edgeMargin;

        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 7f);
        Color prevColor = GUI.color;
        GUI.color = new Color(hintColor.r, hintColor.g, hintColor.b, 0.85f + 0.15f * Mathf.Sin(Time.time * 7f));

        Vector2 pos;

        if (onScreen)
        {
            pos = new Vector2(sp.x, Screen.height - sp.y);
            float size = 64f * pulse;
            GUI.DrawTexture(new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size),
                            ringTex, ScaleMode.StretchToFill, true);
        }
        else
        {
            Vector2 dir = new Vector2(sp.x - cx, sp.y - cy);
            if (sp.z < 0f) dir = -dir; // atrás do jogador: inverte
            if (dir.sqrMagnitude < 1f) dir = Vector2.up;
            dir.Normalize();

            float halfW = cx - edgeMargin;
            float halfH = cy - edgeMargin;
            float scale = Mathf.Min(halfW / Mathf.Max(Mathf.Abs(dir.x), 0.0001f),
                                    halfH / Mathf.Max(Mathf.Abs(dir.y), 0.0001f));

            Vector2 edge = dir * scale;
            pos = new Vector2(cx + edge.x, cy - edge.y);

            float angle = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            float size = 56f * pulse;

            Matrix4x4 prevMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, pos);
            GUI.DrawTexture(new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size),
                            arrowTex, ScaleMode.StretchToFill, true);
            GUI.matrix = prevMatrix;
        }

        GUI.color = prevColor;

        GUI.Label(new Rect(pos.x - 80f, pos.y + 30f, 160f, 28f), $"{Mathf.RoundToInt(dist)} m", labelStyle);
    }

    private void EnsureStyles()
    {
        if (counterStyle != null) return;

        counterStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft
        };
        counterStyle.normal.textColor = Color.white;

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        labelStyle.normal.textColor = Color.white;

        bannerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 40,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        bannerStyle.normal.textColor = Color.white;
    }

    // ---------------- TEXTURAS (geradas por código) ----------------

    private static Texture2D MakeRing(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f - half) / half;
                float ny = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                float ring = Mathf.Clamp01((0.9f - r) / 0.06f) * Mathf.Clamp01((r - 0.62f) / 0.06f);
                float dot = Mathf.Clamp01((0.2f - r) / 0.06f);

                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Max(ring, dot));
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeArrow(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            float fy = (float)y / (size - 1);
            float t = Mathf.InverseLerp(0.95f, 0.15f, fy);
            float halfWidth = Mathf.Lerp(0f, 0.42f, t);

            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs((float)x / (size - 1) - 0.5f);
                float a = (fy > 0.15f && fy < 0.95f) ? Mathf.Clamp01((halfWidth - dx) / 0.04f) : 0f;
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}*/

/*using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Põe este script no mesmo objeto do RoundManager.
///
/// Na fase do detetive:
///  1. O detetive tem de INTERAGIR com cada mancha: apontar a mira para ela (a menos de 3 m)
///     e manter premida a tecla (E por defeito) até a barra encher. A mancha fica "recolhida"
///     e muda de cor.
///  2. A cada 10 provas recolhidas, o jogo MARCA a peça mais próxima (ou o resto do corpo)
///     durante alguns segundos:
///       - um marcador pulsante no ecrã, visível através das paredes, com a distância;
///       - uma seta na borda do ecrã a apontar para ela quando está fora da vista;
///       - um aviso "PISTA!" no topo.
/// </summary>
public class EvidenceHintSystem : MonoBehaviour
{
    [Header("Recolher provas (interação)")]
    [SerializeField] private Key inspectKey = Key.E;
    [Tooltip("Distância máxima a que se pode recolher uma prova")]
    [SerializeField] private float inspectRange = 3f;
    [Tooltip("Segundos a manter a tecla premida sobre a mancha")]
    [SerializeField] private float inspectDuration = 1.5f;
    [SerializeField] private Color discoveredTint = new Color(1f, 0.35f, 0.1f);

    [Header("Pista")]
    [Tooltip("Quantas provas recolhidas são precisas para uma pista")]
    [SerializeField] private int stainsPerHint = 10;
    [Tooltip("Durante quantos segundos a peça fica marcada")]
    [SerializeField] private float hintDuration = 8f;
    [SerializeField] private Color hintColor = new Color(1f, 0.85f, 0.1f);

    [Header("Ecrã")]
    [SerializeField] private bool showCounter = true;
    [Tooltip("Margem das setas em relação à borda do ecrã (pixels)")]
    [SerializeField] private float edgeMargin = 70f;

    private int collectedSinceHint;

    private BloodStain inspectTarget;
    private float inspectProgress;

    private bool hintActive;
    private float hintEnd;
    private float bannerEnd;
    private TargetObjectPickupDetector hintPart;
    private bool hintIsBody;

    private Texture2D ringTex;
    private Texture2D arrowTex;
    private GUIStyle counterStyle;
    private GUIStyle labelStyle;
    private GUIStyle bannerStyle;

    private void Awake()
    {
        ringTex = MakeRing(64);
        arrowTex = MakeArrow(64);
    }

    private void Update()
    {
        RoundManager rm = RoundManager.Instance;
        if (rm == null) return;

        if (rm.currentState != RoundState.DetectivePhase)
        {
            if (hintActive) StopHint();
            inspectTarget = null;
            inspectProgress = 0f;
            if (rm.currentState == RoundState.CleanupPhase) collectedSinceHint = 0;
            return;
        }

        UpdateInspection();
        UpdateHint();
    }

    // ---------------- RECOLHER PROVAS ----------------

    private void UpdateInspection()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        BloodStain aimed = FindAimedStain(cam);

        if (aimed != inspectTarget)
        {
            inspectTarget = aimed;
            inspectProgress = 0f;
        }

        bool holding = Keyboard.current != null && Keyboard.current[inspectKey].isPressed;

        if (inspectTarget != null && holding)
        {
            inspectProgress += Time.deltaTime / Mathf.Max(0.1f, inspectDuration);

            if (inspectProgress >= 1f)
            {
                CollectEvidence(inspectTarget);
                inspectTarget = null;
                inspectProgress = 0f;
            }
        }
        else
        {
            inspectProgress = Mathf.Max(0f, inspectProgress - Time.deltaTime * 2f);
        }
    }

    // A mancha para onde a mira aponta (o raio do centro do ecrã tem de acertar nela)
    private BloodStain FindAimedStain(Camera cam)
    {
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (!Physics.Raycast(ray, out RaycastHit hit, inspectRange, ~0, QueryTriggerInteraction.Ignore))
            return null;

        BloodStain best = null;
        float bestSqr = float.MaxValue;

        var stains = BloodStain.All;
        for (int i = 0; i < stains.Count; i++)
        {
            BloodStain s = stains[i];
            if (s == null || s.Discovered) continue;

            // Tem de estar na mesma superfície que a mira está a ver
            Vector3 normal = -s.transform.forward;
            if (Vector3.Dot(normal, hit.normal) < 0.7f) continue;

            float radius = Mathf.Max(0.2f, s.transform.lossyScale.x * 0.5f);
            float sqr = (s.transform.position - hit.point).sqrMagnitude;

            if (sqr > radius * radius || sqr >= bestSqr) continue;

            best = s;
            bestSqr = sqr;
        }

        return best;
    }

    private void CollectEvidence(BloodStain stain)
    {
        stain.MarkDiscovered(discoveredTint);
        collectedSinceHint++;

        if (collectedSinceHint >= stainsPerHint && TriggerHint())
            collectedSinceHint = 0;
    }

    // ---------------- PISTA ----------------

    private bool TriggerHint()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;

        BodyPartTracker tracker = BodyPartTracker.Instance;
        Vector3 from = cam.transform.position;

        TargetObjectPickupDetector bestPart = null;
        bool bestIsBody = false;
        float bestDist = float.MaxValue;

        // Peças desmembradas que ainda não estão no caixote
        foreach (var part in TargetObjectPickupDetector.All)
        {
            if (part == null) continue;

            Vector3 c = part.GetCenter();
            if (tracker != null && tracker.IsInAnyCrate(c)) continue;

            float d = (c - from).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                bestPart = part;
                bestIsBody = false;
            }
        }

        // O resto do corpo, se ainda sobra e não foi entregue
        if (tracker != null && tracker.BodyRemains && !tracker.BodyDelivered &&
            tracker.TryGetBodyCenter(out Vector3 bodyCenter))
        {
            float d = (bodyCenter - from).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                bestPart = null;
                bestIsBody = true;
            }
        }

        if (bestPart == null && !bestIsBody) return false;

        hintPart = bestPart;
        hintIsBody = bestIsBody;
        hintActive = true;
        hintEnd = Time.time + hintDuration;
        bannerEnd = Time.time + 3f;

        return true;
    }

    private bool TryGetHintPosition(out Vector3 pos)
    {
        pos = default;

        if (hintPart != null)
        {
            pos = hintPart.GetCenter();
            return true;
        }

        if (hintIsBody && BodyPartTracker.Instance != null)
            return BodyPartTracker.Instance.TryGetBodyCenter(out pos);

        return false;
    }

    private void UpdateHint()
    {
        if (!hintActive) return;

        if (Time.time >= hintEnd || !TryGetHintPosition(out Vector3 pos))
        {
            StopHint();
            return;
        }

        // Se a peça já foi entregue no caixote, a pista termina
        BodyPartTracker tracker = BodyPartTracker.Instance;
        if (hintPart != null && tracker != null && tracker.IsInAnyCrate(pos))
            StopHint();
    }

    private void StopHint()
    {
        hintActive = false;
        hintPart = null;
        hintIsBody = false;
    }

    // ---------------- ECRÃ ----------------

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

        RoundManager rm = RoundManager.Instance;
        if (rm == null || rm.currentState != RoundState.DetectivePhase) return;

        EnsureStyles();

        // Contador de provas
        if (showCounter)
        {
            GUI.Label(new Rect(Screen.width * 0.5f - 200f, 12f, 400f, 36f),
                      $"Provas: {collectedSinceHint}/{stainsPerHint}", counterStyle);
        }

        DrawInspectPrompt();

        if (!hintActive) return;

        // Aviso no topo
        if (Time.time < bannerEnd)
        {
            float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 8f);
            Color prev = GUI.color;
            GUI.color = new Color(hintColor.r, hintColor.g, hintColor.b, pulse);
            GUI.Label(new Rect(0f, 60f, Screen.width, 60f), "PISTA!  Uma peça foi marcada", bannerStyle);
            GUI.color = prev;
        }

        DrawMarker();
    }

    private void DrawInspectPrompt()
    {
        if (inspectTarget == null) return;

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;

        string text = inspectProgress > 0.02f
            ? "A recolher prova..."
            : $"Mantém [{inspectKey}] para recolher prova";

        GUI.Label(new Rect(cx - 250f, cy + 50f, 500f, 30f), text, labelStyle);

        // Barra de progresso
        float w = 220f, h = 12f;
        Rect bar = new Rect(cx - w * 0.5f, cy + 86f, w, h);

        Color prev = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), Texture2D.whiteTexture);

        GUI.color = hintColor;
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(inspectProgress), bar.height), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    private void DrawMarker()
    {
        Camera cam = Camera.main;
        if (cam == null || !TryGetHintPosition(out Vector3 world)) return;

        Vector3 sp = cam.WorldToScreenPoint(world + Vector3.up * 0.3f);
        float dist = Vector3.Distance(cam.transform.position, world);

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;

        bool onScreen = sp.z > 0f &&
                        sp.x > edgeMargin && sp.x < Screen.width - edgeMargin &&
                        sp.y > edgeMargin && sp.y < Screen.height - edgeMargin;

        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 7f);
        Color prevColor = GUI.color;
        GUI.color = new Color(hintColor.r, hintColor.g, hintColor.b, 0.85f + 0.15f * Mathf.Sin(Time.time * 7f));

        Vector2 pos;

        if (onScreen)
        {
            pos = new Vector2(sp.x, Screen.height - sp.y);
            float size = 64f * pulse;
            GUI.DrawTexture(new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size),
                            ringTex, ScaleMode.StretchToFill, true);
        }
        else
        {
            Vector2 dir = new Vector2(sp.x - cx, sp.y - cy);
            if (sp.z < 0f) dir = -dir; // atrás do jogador: inverte
            if (dir.sqrMagnitude < 1f) dir = Vector2.up;
            dir.Normalize();

            float halfW = cx - edgeMargin;
            float halfH = cy - edgeMargin;
            float scale = Mathf.Min(halfW / Mathf.Max(Mathf.Abs(dir.x), 0.0001f),
                                    halfH / Mathf.Max(Mathf.Abs(dir.y), 0.0001f));

            Vector2 edge = dir * scale;
            pos = new Vector2(cx + edge.x, cy - edge.y);

            float angle = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            float size = 56f * pulse;

            Matrix4x4 prevMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, pos);
            GUI.DrawTexture(new Rect(pos.x - size * 0.5f, pos.y - size * 0.5f, size, size),
                            arrowTex, ScaleMode.StretchToFill, true);
            GUI.matrix = prevMatrix;
        }

        GUI.color = prevColor;

        GUI.Label(new Rect(pos.x - 80f, pos.y + 30f, 160f, 28f), $"{Mathf.RoundToInt(dist)} m", labelStyle);
    }

    private void EnsureStyles()
    {
        if (counterStyle != null) return;

        counterStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        counterStyle.normal.textColor = Color.white;

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        labelStyle.normal.textColor = Color.white;

        bannerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 40,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        bannerStyle.normal.textColor = Color.white;
    }

    // ---------------- TEXTURAS (geradas por código) ----------------

    private static Texture2D MakeRing(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f - half) / half;
                float ny = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                float ring = Mathf.Clamp01((0.9f - r) / 0.06f) * Mathf.Clamp01((r - 0.62f) / 0.06f);
                float dot = Mathf.Clamp01((0.2f - r) / 0.06f);

                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Max(ring, dot));
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeArrow(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            float fy = (float)y / (size - 1);
            float t = Mathf.InverseLerp(0.95f, 0.15f, fy);
            float halfWidth = Mathf.Lerp(0f, 0.42f, t);

            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs((float)x / (size - 1) - 0.5f);
                float a = (fy > 0.15f && fy < 0.95f) ? Mathf.Clamp01((halfWidth - dx) / 0.04f) : 0f;
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}*/