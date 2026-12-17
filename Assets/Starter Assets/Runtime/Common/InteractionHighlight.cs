using UnityEngine;

public class InteractionHighlight : MonoBehaviour
{
    public string promptText = "Interagir";

    [Header("Glow")]
    public Color glowColor = Color.white;

    [Range(0f, 1f)]
    [Tooltip("Valores baixos = glow subtil. 0.03 a 0.1 costuma chegar.")]
    public float glowIntensity = 0.05f;

    private Renderer[] renderers;
    private Color[][] originalEmission;
    private bool[][] originalKeyword;

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>();
        originalEmission = new Color[renderers.Length][];
        originalKeyword = new bool[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].materials; // instâncias próprias
            originalEmission[i] = new Color[mats.Length];
            originalKeyword[i] = new bool[mats.Length];

            for (int j = 0; j < mats.Length; j++)
            {
                if (!mats[j].HasProperty("_EmissionColor")) continue;
                originalEmission[i][j] = mats[j].GetColor("_EmissionColor");
                originalKeyword[i][j] = mats[j].IsKeywordEnabled("_EMISSION");
            }
        }
    }

    public void SetHighlight(bool on)
    {
        Color finalGlow = glowColor * glowIntensity;

        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].materials;
            for (int j = 0; j < mats.Length; j++)
            {
                if (!mats[j].HasProperty("_EmissionColor")) continue;

                if (on)
                {
                    mats[j].EnableKeyword("_EMISSION");
                    mats[j].SetColor("_EmissionColor", originalEmission[i][j] + finalGlow);
                }
                else
                {
                    mats[j].SetColor("_EmissionColor", originalEmission[i][j]);
                    if (!originalKeyword[i][j])
                        mats[j].DisableKeyword("_EMISSION");
                }
            }
        }
    }

    private void OnDisable() => SetHighlight(false);
}