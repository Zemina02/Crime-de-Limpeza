using TMPro;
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
}