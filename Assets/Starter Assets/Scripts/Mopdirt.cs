
using UnityEngine;

/// <summary>
/// Põe este script no objeto da vassoura (junto do BroomController e do BroomCleaner).
///
/// Equilíbrio entre limpar e sujar:
///  - Ao limpar sangue, a vassoura vai ficando suja.
///  - Suja, limpa pior (menos eficiência).
///  - Muito suja, deixa manchas novas no chão enquanto varre.
///  - A única forma de a limpar é lavá-la na água do balde (BroomWashStation).
/// </summary>
public class BroomDirt : MonoBehaviour
{
    public static BroomDirt Instance;

    [SerializeField] private BroomController broom;
    [SerializeField] private BroomCleaner cleaner;

    [Header("Ficar suja")]
    [Range(0f, 1f)]
    [SerializeField] private float dirt = 0f;
    [Tooltip("Quanto suja fica ao limpar uma mancha inteira (0.06 = cerca de 16 manchas para ficar toda suja)")]
    [SerializeField] private float dirtPerStain = 0.06f;
    [Tooltip("Quanto seca sozinha por segundo (0 = não seca)")]
    [SerializeField] private float passiveDryPerSecond = 0f;

    [Header("Largar manchas (quando muito suja)")]
    [Range(0f, 1f)]
    [Tooltip("A partir deste nível de sujidade começa a deixar manchas")]
    [SerializeField] private float smearThreshold = 0.5f;
    [Tooltip("X = tempo entre manchas no limiar, Y = tempo entre manchas quando está toda suja")]
    [SerializeField] private Vector2 smearInterval = new Vector2(1.2f, 0.35f);
    [Tooltip("Tamanho das manchas (limiar -> toda suja)")]
    [SerializeField] private Vector2 smearSize = new Vector2(0.2f, 0.45f);
    [Tooltip("Opacidade das manchas (limiar -> toda suja)")]
    [SerializeField] private Vector2 smearAlpha = new Vector2(0.35f, 0.8f);
    [SerializeField] private float smearScatter = 0.3f;
    [Tooltip("Segundos em que a mancha nova não pode ser limpa")]
    [SerializeField] private float smearGraceSeconds = 2f;

    [Header("Eficiência")]
    [Range(0.1f, 1f)]
    [Tooltip("Eficiência de limpeza quando está toda suja (1 = igual a limpa)")]
    [SerializeField] private float minCleanEfficiency = 0.4f;

    [Header("Aspeto")]
    [Tooltip("As cerdas da vassoura (para ficarem avermelhadas). Se vazio, não muda de cor.")]
    [SerializeField] private Renderer[] bristleRenderers;
    [SerializeField] private Color dirtyColor = new Color(0.35f, 0.02f, 0.02f, 1f);
    [SerializeField] private bool showBar = true;

    [Header("Camada de sangue nas cerdas")]
    [Tooltip("Cria uma 'camada' vermelha por cima das cerdas. É muito mais visível do que mudar a cor do material.")]
    [SerializeField] private bool useBloodOverlay = true;
    [SerializeField] private Color overlayColor = new Color(0.55f, 0.02f, 0.02f, 1f);
    [Range(0f, 1f)]
    [SerializeField] private float overlayMaxAlpha = 0.85f;
    [Tooltip("Tamanho da camada em relação às cerdas. Aumenta se não cobrir bem (ex.: 1.08).")]
    [SerializeField] private float overlayScale = 1.05f;

    [Header("Cerdas")]
    [SerializeField] private MeshFilter bristleMeshFilter;

    public float Dirt => dirt;
    public bool IsEquipped => broom != null && broom.IsEquipped;
    public bool IsSweeping => broom != null && broom.IsSweeping;
    public Vector3 BroomPosition => cleaner != null ? cleaner.GetCleaningCenter() : transform.position;

    private float smearTimer;
    private float lastTinted = -1f;
    private MaterialPropertyBlock block;
    private Color[] originalColors;
    private Material overlayMaterial;
    private readonly System.Collections.Generic.List<Renderer> overlayRenderers = new System.Collections.Generic.List<Renderer>();

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        Instance = this;

        if (broom == null) broom = GetComponent<BroomController>();
        if (cleaner == null) cleaner = GetComponent<BroomCleaner>();

        block = new MaterialPropertyBlock();
        CacheOriginalColors();

        if (useBloodOverlay)
            BuildOverlays();
    }

    private void OnEnable()
    {
        BloodStain.OnCleanedAny += HandleCleaned;
    }

    private void OnDisable()
    {
        BloodStain.OnCleanedAny -= HandleCleaned;
    }

    private void HandleCleaned(float fraction)
    {
        // Só a vassoura limpa manchas, mas confirma que está mesmo a varrer
        if (!IsSweeping) return;

        dirt = Mathf.Clamp01(dirt + fraction * dirtPerStain);
    }

    /// <summary>Usado pela BroomWashStation.</summary>
    public void Wash(float amount)
    {
        dirt = Mathf.Clamp01(dirt - amount);
    }

    private void Update()
    {
        if (passiveDryPerSecond > 0f)
            dirt = Mathf.Max(0f, dirt - passiveDryPerSecond * Time.deltaTime);

        // Suja = limpa pior
        if (cleaner != null)
            cleaner.SpeedMultiplier = Mathf.Lerp(1f, minCleanEfficiency, dirt);

        HandleSmearing();
        UpdateTint();
        UpdateOverlay();
    }

    private void HandleSmearing()
    {
        if (!IsSweeping || dirt < smearThreshold)
        {
            smearTimer = 0f;
            return;
        }

        float t = Mathf.InverseLerp(smearThreshold, 1f, dirt);
        float interval = Mathf.Lerp(smearInterval.x, smearInterval.y, t);

        smearTimer += Time.deltaTime;
        if (smearTimer < interval) return;
        smearTimer = 0f;

        if (BloodSplatter.Instance == null) return;

        Vector2 scatter = Random.insideUnitCircle * smearScatter;
        Vector3 pos = BroomPosition + new Vector3(scatter.x, 0f, scatter.y);

        float size = Mathf.Lerp(smearSize.x, smearSize.y, t) * Random.Range(0.8f, 1.2f);
        float alpha = Mathf.Lerp(smearAlpha.x, smearAlpha.y, t);

        // Largar manchas NÃO tira sujidade: só se limpa a vassoura no balde
        BloodSplatter.Instance.Smear(pos, size, alpha, smearGraceSeconds);
    }

    // ---------------- ASPETO ----------------

    private void CacheOriginalColors()
    {
        if (bristleRenderers == null) return;

        originalColors = new Color[bristleRenderers.Length];

        for (int i = 0; i < bristleRenderers.Length; i++)
        {
            Renderer r = bristleRenderers[i];
            Color c = Color.white;

            if (r != null && r.sharedMaterial != null)
            {
                Material m = r.sharedMaterial;
                if (m.HasProperty(BaseColorId)) c = m.GetColor(BaseColorId);
                else if (m.HasProperty(ColorId)) c = m.GetColor(ColorId);
            }

            originalColors[i] = c;
        }
    }

    private void UpdateTint()
    {
        if (bristleRenderers == null || originalColors == null) return;
        if (Mathf.Abs(dirt - lastTinted) < 0.01f) return;

        lastTinted = dirt;

        for (int i = 0; i < bristleRenderers.Length; i++)
        {
            Renderer r = bristleRenderers[i];
            if (r == null) continue;

            Color c = Color.Lerp(originalColors[i], dirtyColor, dirt * 0.9f);

            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }
    }

    // ---------------- CAMADA DE SANGUE ----------------

    // Duplica a malha das cerdas, um pouco maior, com um material vermelho transparente.
    // A opacidade acompanha a sujidade.
    private void BuildOverlays()
{
         if (bristleMeshFilter == null)
    {
        Debug.LogWarning("BroomDirt: Bristle Mesh Filter não atribuído.");
        return;
    }

    overlayMaterial = new Material(Shader.Find("Sprites/Default"));
    overlayMaterial.color = new Color(
        overlayColor.r,
        overlayColor.g,
        overlayColor.b,
        0f);

    GameObject shell = new GameObject("BloodOverlay");
    shell.transform.SetParent(bristleMeshFilter.transform, false);
    shell.transform.localScale = Vector3.one * overlayScale;

    MeshFilter smf = shell.AddComponent<MeshFilter>();
    smf.sharedMesh = bristleMeshFilter.sharedMesh;

    MeshRenderer smr = shell.AddComponent<MeshRenderer>();
    smr.sharedMaterial = overlayMaterial;

    smr.shadowCastingMode =
        UnityEngine.Rendering.ShadowCastingMode.Off;
    smr.receiveShadows = false;
    smr.enabled = false;

    overlayRenderers.Add(smr);
        
}

    private void UpdateOverlay()
    {
        if (overlayMaterial == null) return;

        // Fica totalmente visível a partir de ~60% de sujidade
        float alpha = Mathf.Clamp01(dirt / 0.6f) * overlayMaxAlpha;
        overlayMaterial.color = new Color(overlayColor.r, overlayColor.g, overlayColor.b, alpha);

        bool visible = alpha > 0.02f;
        foreach (Renderer r in overlayRenderers)
            if (r != null && r.enabled != visible)
                r.enabled = visible;
    }

    // ---------------- BARRA NO ECRÃ ----------------

    private void OnGUI()
    {
        if (!showBar || !IsEquipped) return;

        float w = 240f, h = 16f;
        float x = Screen.width * 0.5f - w * 0.5f;
        float y = Screen.height - 50f;

        Color prev = GUI.color;

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, h + 4f), Texture2D.whiteTexture);

        GUI.color = Color.Lerp(new Color(0.2f, 0.8f, 0.2f), new Color(0.8f, 0.1f, 0.1f), dirt);
        GUI.DrawTexture(new Rect(x, y, w * dirt, h), Texture2D.whiteTexture);

        GUI.color = Color.white;
        string hint = dirt >= smearThreshold ? " - lava no balde!" : "";
        GUI.Label(new Rect(x, y - 24f, w + 120f, 22f), $"Vassoura suja: {Mathf.RoundToInt(dirt * 100f)}%{hint}");

        GUI.color = prev;
    }
}



/*using UnityEngine;

/// <summary>
/// Põe este script no objeto da vassoura (junto do BroomController e do BroomCleaner).
///
/// Equilíbrio entre limpar e sujar:
///  - Ao limpar sangue, a vassoura vai ficando suja.
///  - Suja, limpa pior (menos eficiência).
///  - Muito suja, deixa manchas novas no chão enquanto varre.
///  - A única forma de a limpar é lavá-la na água do balde (BroomWashStation).
/// </summary>
public class BroomDirt : MonoBehaviour
{
    public static BroomDirt Instance;

    [SerializeField] private BroomController broom;
    [SerializeField] private BroomCleaner cleaner;

    [Header("Ficar suja")]
    [Range(0f, 1f)]
    [SerializeField] private float dirt = 0f;
    [Tooltip("Quanto suja fica ao limpar uma mancha inteira (0.06 = cerca de 16 manchas para ficar toda suja)")]
    [SerializeField] private float dirtPerStain = 0.06f;
    [Tooltip("Quanto seca sozinha por segundo (0 = não seca)")]
    [SerializeField] private float passiveDryPerSecond = 0f;

    [Header("Largar manchas (quando muito suja)")]
    [Range(0f, 1f)]
    [Tooltip("A partir deste nível de sujidade começa a deixar manchas")]
    [SerializeField] private float smearThreshold = 0.5f;
    [Tooltip("X = tempo entre manchas no limiar, Y = tempo entre manchas quando está toda suja")]
    [SerializeField] private Vector2 smearInterval = new Vector2(1.2f, 0.35f);
    [Tooltip("Tamanho das manchas (limiar -> toda suja)")]
    [SerializeField] private Vector2 smearSize = new Vector2(0.2f, 0.45f);
    [Tooltip("Opacidade das manchas (limiar -> toda suja)")]
    [SerializeField] private Vector2 smearAlpha = new Vector2(0.35f, 0.8f);
    [SerializeField] private float smearScatter = 0.3f;
    [Tooltip("Segundos em que a mancha nova não pode ser limpa")]
    [SerializeField] private float smearGraceSeconds = 2f;

    [Header("Eficiência")]
    [Range(0.1f, 1f)]
    [Tooltip("Eficiência de limpeza quando está toda suja (1 = igual a limpa)")]
    [SerializeField] private float minCleanEfficiency = 0.4f;

    [Header("Aspeto")]
    [Tooltip("As cerdas da vassoura (para ficarem avermelhadas). Se vazio, não muda de cor.")]
    [SerializeField] private Renderer[] bristleRenderers;
    [SerializeField] private Color dirtyColor = new Color(0.35f, 0.02f, 0.02f, 1f);
    [SerializeField] private bool showBar = true;

    [Header("Camada de sangue nas cerdas")]
    [Tooltip("Cria uma 'camada' vermelha por cima das cerdas. É muito mais visível do que mudar a cor do material.")]
    [SerializeField] private bool useBloodOverlay = true;
    [SerializeField] private Color overlayColor = new Color(0.55f, 0.02f, 0.02f, 1f);
    [Range(0f, 1f)]
    [SerializeField] private float overlayMaxAlpha = 0.85f;
    [Tooltip("Tamanho da camada em relação às cerdas. Aumenta se não cobrir bem (ex.: 1.08).")]
    [SerializeField] private float overlayScale = 1.05f;

    public float Dirt => dirt;
    public bool IsEquipped => broom != null && broom.IsEquipped;
    public bool IsSweeping => broom != null && broom.IsSweeping;
    public Vector3 BroomPosition => cleaner != null ? cleaner.GetCleaningCenter() : transform.position;

    private float smearTimer;
    private float lastTinted = -1f;
    private MaterialPropertyBlock block;
    private Color[] originalColors;
    private Material overlayMaterial;
    private readonly System.Collections.Generic.List<Renderer> overlayRenderers = new System.Collections.Generic.List<Renderer>();

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        Instance = this;

        if (broom == null) broom = GetComponent<BroomController>();
        if (cleaner == null) cleaner = GetComponent<BroomCleaner>();

        block = new MaterialPropertyBlock();
        CacheOriginalColors();

        if (useBloodOverlay)
            BuildOverlays();
    }

    private void OnEnable()
    {
        BloodStain.OnCleanedAny += HandleCleaned;
    }

    private void OnDisable()
    {
        BloodStain.OnCleanedAny -= HandleCleaned;
    }

    private void HandleCleaned(float fraction)
    {
        // Só a vassoura limpa manchas, mas confirma que está mesmo a varrer
        if (!IsSweeping) return;

        dirt = Mathf.Clamp01(dirt + fraction * dirtPerStain);
    }

    /// <summary>Usado pela BroomWashStation.</summary>
    public void Wash(float amount)
    {
        dirt = Mathf.Clamp01(dirt - amount);
    }

    private void Update()
    {
        if (passiveDryPerSecond > 0f)
            dirt = Mathf.Max(0f, dirt - passiveDryPerSecond * Time.deltaTime);

        // Suja = limpa pior
        if (cleaner != null)
            cleaner.SpeedMultiplier = Mathf.Lerp(1f, minCleanEfficiency, dirt);

        HandleSmearing();
        UpdateTint();
        UpdateOverlay();
    }

    private void HandleSmearing()
    {
        if (!IsSweeping || dirt < smearThreshold)
        {
            smearTimer = 0f;
            return;
        }

        float t = Mathf.InverseLerp(smearThreshold, 1f, dirt);
        float interval = Mathf.Lerp(smearInterval.x, smearInterval.y, t);

        smearTimer += Time.deltaTime;
        if (smearTimer < interval) return;
        smearTimer = 0f;

        if (BloodSplatter.Instance == null) return;

        Vector2 scatter = Random.insideUnitCircle * smearScatter;
        Vector3 pos = BroomPosition + new Vector3(scatter.x, 0f, scatter.y);

        float size = Mathf.Lerp(smearSize.x, smearSize.y, t) * Random.Range(0.8f, 1.2f);
        float alpha = Mathf.Lerp(smearAlpha.x, smearAlpha.y, t);

        // Largar manchas NÃO tira sujidade: só se limpa a vassoura no balde
        BloodSplatter.Instance.Smear(pos, size, alpha, smearGraceSeconds);
    }

    // ---------------- ASPETO ----------------

    private void CacheOriginalColors()
    {
        if (bristleRenderers == null) return;

        originalColors = new Color[bristleRenderers.Length];

        for (int i = 0; i < bristleRenderers.Length; i++)
        {
            Renderer r = bristleRenderers[i];
            Color c = Color.white;

            if (r != null && r.sharedMaterial != null)
            {
                Material m = r.sharedMaterial;
                if (m.HasProperty(BaseColorId)) c = m.GetColor(BaseColorId);
                else if (m.HasProperty(ColorId)) c = m.GetColor(ColorId);
            }

            originalColors[i] = c;
        }
    }

    private void UpdateTint()
    {
        if (bristleRenderers == null || originalColors == null) return;
        if (Mathf.Abs(dirt - lastTinted) < 0.01f) return;

        lastTinted = dirt;

        for (int i = 0; i < bristleRenderers.Length; i++)
        {
            Renderer r = bristleRenderers[i];
            if (r == null) continue;

            Color c = Color.Lerp(originalColors[i], dirtyColor, dirt * 0.9f);

            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }
    }

    // ---------------- CAMADA DE SANGUE ----------------

    // Duplica a malha das cerdas, um pouco maior, com um material vermelho transparente.
    // A opacidade acompanha a sujidade.
    private void BuildOverlays()
    {
        Renderer[] targets = bristleRenderers;

        if (targets == null || targets.Length == 0)
        {
            targets = GetComponentsInChildren<Renderer>();
            Debug.LogWarning("BroomDirt: 'Bristle Renderers' está vazio. A pôr sangue em TODA a vassoura. " +
                             "Arrasta o Mesh Renderer das cerdas para esse campo.");
        }

        overlayMaterial = new Material(Shader.Find("Sprites/Default"));
        overlayMaterial.color = new Color(overlayColor.r, overlayColor.g, overlayColor.b, 0f);

        foreach (Renderer r in targets)
        {
            if (r == null) continue;

            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
            {
                Debug.LogWarning("BroomDirt: '" + r.name + "' não tem MeshFilter, não dá para pôr a camada de sangue.");
                continue;
            }

            GameObject shell = new GameObject("BloodOverlay");
            shell.transform.SetParent(r.transform, false);
            shell.transform.localScale = Vector3.one * overlayScale;

            MeshFilter smf = shell.AddComponent<MeshFilter>();
            smf.sharedMesh = mf.sharedMesh;

            MeshRenderer smr = shell.AddComponent<MeshRenderer>();
            Material[] mats = new Material[mf.sharedMesh.subMeshCount];
            for (int i = 0; i < mats.Length; i++) mats[i] = overlayMaterial;
            smr.sharedMaterials = mats;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            smr.receiveShadows = false;
            smr.enabled = false;

            overlayRenderers.Add(smr);
        }
    }

    private void UpdateOverlay()
    {
        if (overlayMaterial == null) return;

        // Fica totalmente visível a partir de ~60% de sujidade
        float alpha = Mathf.Clamp01(dirt / 0.6f) * overlayMaxAlpha;
        overlayMaterial.color = new Color(overlayColor.r, overlayColor.g, overlayColor.b, alpha);

        bool visible = alpha > 0.02f;
        foreach (Renderer r in overlayRenderers)
            if (r != null && r.enabled != visible)
                r.enabled = visible;
    }

    // ---------------- BARRA NO ECRÃ ----------------

    private void OnGUI()
    {
        if (!showBar || !IsEquipped) return;

        float w = 240f, h = 16f;
        float x = Screen.width * 0.5f - w * 0.5f;
        float y = Screen.height - 50f;

        Color prev = GUI.color;

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, h + 4f), Texture2D.whiteTexture);

        GUI.color = Color.Lerp(new Color(0.2f, 0.8f, 0.2f), new Color(0.8f, 0.1f, 0.1f), dirt);
        GUI.DrawTexture(new Rect(x, y, w * dirt, h), Texture2D.whiteTexture);

        GUI.color = Color.white;
        string hint = dirt >= smearThreshold ? " - lava no balde!" : "";
        GUI.Label(new Rect(x, y - 24f, w + 120f, 22f), $"Vassoura suja: {Mathf.RoundToInt(dirt * 100f)}%{hint}");

        GUI.color = prev;
    }
}*/






/*using UnityEngine;

/// <summary>
/// Põe este script no objeto da vassoura (junto do BroomController e do BroomCleaner).
///
/// Equilíbrio entre limpar e sujar:
///  - Ao limpar sangue, a vassoura vai ficando suja.
///  - Suja, limpa pior (menos eficiência).
///  - Muito suja, deixa manchas novas no chão enquanto varre.
///  - A única forma de a limpar é lavá-la na água do balde (BroomWashStation).
/// </summary>
public class BroomDirt : MonoBehaviour
{
    public static BroomDirt Instance;

    [SerializeField] private BroomController broom;
    [SerializeField] private BroomCleaner cleaner;

    [Header("Ficar suja")]
    [Range(0f, 1f)]
    [SerializeField] private float dirt = 0f;
    [Tooltip("Quanto suja fica ao limpar uma mancha inteira (0.06 = cerca de 16 manchas para ficar toda suja)")]
    [SerializeField] private float dirtPerStain = 0.06f;
    [Tooltip("Quanto seca sozinha por segundo (0 = não seca)")]
    [SerializeField] private float passiveDryPerSecond = 0f;

    [Header("Largar manchas (quando muito suja)")]
    [Range(0f, 1f)]
    [Tooltip("A partir deste nível de sujidade começa a deixar manchas")]
    [SerializeField] private float smearThreshold = 0.5f;
    [Tooltip("X = tempo entre manchas no limiar, Y = tempo entre manchas quando está toda suja")]
    [SerializeField] private Vector2 smearInterval = new Vector2(1.2f, 0.35f);
    [Tooltip("Tamanho das manchas (limiar -> toda suja)")]
    [SerializeField] private Vector2 smearSize = new Vector2(0.2f, 0.45f);
    [Tooltip("Opacidade das manchas (limiar -> toda suja)")]
    [SerializeField] private Vector2 smearAlpha = new Vector2(0.35f, 0.8f);
    [SerializeField] private float smearScatter = 0.3f;
    [Tooltip("Segundos em que a mancha nova não pode ser limpa")]
    [SerializeField] private float smearGraceSeconds = 2f;

    [Header("Eficiência")]
    [Range(0.1f, 1f)]
    [Tooltip("Eficiência de limpeza quando está toda suja (1 = igual a limpa)")]
    [SerializeField] private float minCleanEfficiency = 0.4f;

    [Header("Aspeto")]
    [Tooltip("As cerdas da vassoura (para ficarem avermelhadas). Se vazio, não muda de cor.")]
    [SerializeField] private Renderer[] bristleRenderers;
    [SerializeField] private Color dirtyColor = new Color(0.35f, 0.02f, 0.02f, 1f);
    [SerializeField] private bool showBar = true;

    public float Dirt => dirt;
    public bool IsEquipped => broom != null && broom.IsEquipped;
    public bool IsSweeping => broom != null && broom.IsSweeping;
    public Vector3 BroomPosition => cleaner != null ? cleaner.GetCleaningCenter() : transform.position;

    private float smearTimer;
    private float lastTinted = -1f;
    private MaterialPropertyBlock block;
    private Color[] originalColors;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        Instance = this;

        if (broom == null) broom = GetComponent<BroomController>();
        if (cleaner == null) cleaner = GetComponent<BroomCleaner>();

        block = new MaterialPropertyBlock();
        CacheOriginalColors();
    }

    private void OnEnable()
    {
        BloodStain.OnCleanedAny += HandleCleaned;
    }

    private void OnDisable()
    {
        BloodStain.OnCleanedAny -= HandleCleaned;
    }

    private void HandleCleaned(float fraction)
    {
        // Só a vassoura limpa manchas, mas confirma que está mesmo a varrer
        if (!IsSweeping) return;

        dirt = Mathf.Clamp01(dirt + fraction * dirtPerStain);
    }

    /// <summary>Usado pela BroomWashStation.</summary>
    public void Wash(float amount)
    {
        dirt = Mathf.Clamp01(dirt - amount);
    }

    private void Update()
    {
        if (passiveDryPerSecond > 0f)
            dirt = Mathf.Max(0f, dirt - passiveDryPerSecond * Time.deltaTime);

        // Suja = limpa pior
        if (cleaner != null)
            cleaner.SpeedMultiplier = Mathf.Lerp(1f, minCleanEfficiency, dirt);

        HandleSmearing();
        UpdateTint();
    }

    private void HandleSmearing()
    {
        if (!IsSweeping || dirt < smearThreshold)
        {
            smearTimer = 0f;
            return;
        }

        float t = Mathf.InverseLerp(smearThreshold, 1f, dirt);
        float interval = Mathf.Lerp(smearInterval.x, smearInterval.y, t);

        smearTimer += Time.deltaTime;
        if (smearTimer < interval) return;
        smearTimer = 0f;

        if (BloodSplatter.Instance == null) return;

        Vector2 scatter = Random.insideUnitCircle * smearScatter;
        Vector3 pos = BroomPosition + new Vector3(scatter.x, 0f, scatter.y);

        float size = Mathf.Lerp(smearSize.x, smearSize.y, t) * Random.Range(0.8f, 1.2f);
        float alpha = Mathf.Lerp(smearAlpha.x, smearAlpha.y, t);

        // Largar manchas NÃO tira sujidade: só se limpa a vassoura no balde
        BloodSplatter.Instance.Smear(pos, size, alpha, smearGraceSeconds);
    }

    // ---------------- ASPETO ----------------

    private void CacheOriginalColors()
    {
        if (bristleRenderers == null) return;

        originalColors = new Color[bristleRenderers.Length];

        for (int i = 0; i < bristleRenderers.Length; i++)
        {
            Renderer r = bristleRenderers[i];
            Color c = Color.white;

            if (r != null && r.sharedMaterial != null)
            {
                Material m = r.sharedMaterial;
                if (m.HasProperty(BaseColorId)) c = m.GetColor(BaseColorId);
                else if (m.HasProperty(ColorId)) c = m.GetColor(ColorId);
            }

            originalColors[i] = c;
        }
    }

    private void UpdateTint()
    {
        if (bristleRenderers == null || originalColors == null) return;
        if (Mathf.Abs(dirt - lastTinted) < 0.01f) return;

        lastTinted = dirt;

        for (int i = 0; i < bristleRenderers.Length; i++)
        {
            Renderer r = bristleRenderers[i];
            if (r == null) continue;

            Color c = Color.Lerp(originalColors[i], dirtyColor, dirt * 0.9f);

            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }
    }

    // ---------------- BARRA NO ECRÃ ----------------

    private void OnGUI()
    {
        if (!showBar || !IsEquipped) return;

        float w = 240f, h = 16f;
        float x = Screen.width * 0.5f - w * 0.5f;
        float y = Screen.height - 50f;

        Color prev = GUI.color;

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, h + 4f), Texture2D.whiteTexture);

        GUI.color = Color.Lerp(new Color(0.2f, 0.8f, 0.2f), new Color(0.8f, 0.1f, 0.1f), dirt);
        GUI.DrawTexture(new Rect(x, y, w * dirt, h), Texture2D.whiteTexture);

        GUI.color = Color.white;
        string hint = dirt >= smearThreshold ? " - lava no balde!" : "";
        GUI.Label(new Rect(x, y - 24f, w + 120f, 22f), $"Vassoura suja: {Mathf.RoundToInt(dirt * 100f)}%{hint}");

        GUI.color = prev;
    }
}*/
