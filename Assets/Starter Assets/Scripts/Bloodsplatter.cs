using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

/// <summary>
/// Põe este script num objeto vazio da cena (por exemplo, o do RoundManager).
/// Cria um jato de partículas de sangue e, quando cada gota bate no chão,
/// deixa uma mancha nesse ponto. Tudo por código (sem prefabs nem materiais).
///
/// Dois modos de ser ativado:
///  - Automático: sempre que aparece uma peça desmembrada (TargetObjectPickupDetector).
///  - Manual: BloodSplatter.Spawn(posição, direção) a partir do script Dismebrar.
/// </summary>
public class BloodSplatter : MonoBehaviour
{
    public static BloodSplatter Instance;

    [Header("Automático")]
    [Tooltip("Faz sangue sempre que uma peça desmembrada aparece na fase do Cleaner.")]
    [SerializeField] private bool autoOnPartSpawn = true;
    [SerializeField] private float heightOffset = 0.1f;

    [Header("Partículas")]
    [Tooltip("Opcional: um ParticleSystem teu. Se vazio, cria um por código. (Com um prefab teu, as manchas usam espalhamento aleatório.)")]
    [SerializeField] private ParticleSystem customParticlePrefab;
    [SerializeField] private int minParticles = 30;
    [SerializeField] private int maxParticles = 50;
    [SerializeField] private float sprayAngle = 50f;
    [SerializeField] private Vector2 particleSpeed = new Vector2(2f, 5f);
    [SerializeField] private Vector2 particleSize = new Vector2(0.05f, 0.12f);

    [Header("Manchas no chão")]
    [Tooltip("Layers do chão e paredes. NÃO incluas o corpo, jogadores ou o drone.")]
    [SerializeField] private LayerMask groundMask = ~0;
    [Tooltip("Mínimo de manchas por corte (se poucas gotas aterrarem, completa-se com manchas à volta)")]
    [SerializeField] private int minStains = 8;
    [Tooltip("Máximo de manchas por corte")]
    [SerializeField] private int maxStainsPerSplat = 14;
    [SerializeField] private float scatterRadius = 1.3f;
    [SerializeField] private Vector2 stainSize = new Vector2(0.25f, 0.8f);
    [SerializeField] private int maxStainsInScene = 250;
    [SerializeField] private Color stainColor = new Color(0.45f, 0.02f, 0.02f, 0.9f);

    private Sprite[] blobSprites;
    private Material particleMaterial;
    private readonly ParticleSystem.Particle[] particleBuffer = new ParticleSystem.Particle[256];

    private void Awake()
    {
        Instance = this;
        BuildSprites();
    }

    private void OnEnable()
    {
        TargetObjectPickupDetector.OnPartEnabled += HandlePartSpawned;
    }

    private void OnDisable()
    {
        TargetObjectPickupDetector.OnPartEnabled -= HandlePartSpawned;
    }

    // ---------------- API ----------------

    /// <summary>Chama isto do Dismebrar para sangue no ponto exato do corte.</summary>
    public static void Spawn(Vector3 position, Vector3 direction)
    {
        if (Instance != null)
            Instance.Splatter(position, direction);
    }

    public void Splatter(Vector3 position, Vector3 direction)
    {
        // Com partículas por código, as manchas nascem onde as gotas aterram.
        // Caso contrário, espalha-as ao acaso à volta do corte.
        bool tracked = SpawnParticles(position, direction);

        if (!tracked)
            StartCoroutine(SpawnScatteredStains(position, 0));
    }

    // ---------------- AUTOMÁTICO ----------------

    private void HandlePartSpawned(TargetObjectPickupDetector part)
    {
        if (!autoOnPartSpawn) return;

        if (RoundManager.Instance != null &&
            RoundManager.Instance.currentState != RoundState.CleanupPhase)
            return;

        StartCoroutine(SplatterNextFrame(part));
    }

    // Espera um frame para o Dismebrar ter tempo de posicionar a peça
    private IEnumerator SplatterNextFrame(TargetObjectPickupDetector part)
    {
        yield return null;
        if (part == null) yield break;

        Splatter(part.transform.position + Vector3.up * heightOffset, Vector3.up);
    }

    // ---------------- PARTÍCULAS ----------------

    // Devolve true se as manchas vão ser criadas pelas gotas ao aterrar
    private bool SpawnParticles(Vector3 position, Vector3 direction)
    {
        Quaternion rot = Quaternion.LookRotation(
            direction.sqrMagnitude > 0.001f ? direction : Vector3.up);

        if (customParticlePrefab != null)
        {
            ParticleSystem custom = Instantiate(customParticlePrefab, position, rot);
            custom.Play();
            Destroy(custom.gameObject, 5f);
            return false;
        }

        GameObject go = new GameObject("BloodBurst");
        go.transform.SetPositionAndRotation(position, rot);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(particleSpeed.x, particleSpeed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(particleSize.x, particleSize.y);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.4f, 0f, 0f, 1f), new Color(0.75f, 0.03f, 0.03f, 1f));
        main.gravityModifier = 1.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)minParticles, (short)maxParticles)
        });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = sprayAngle;
        shape.radius = 0.05f;

        // Sem colisões do Unity: as gotas são vigiadas por código (TrackLandings)
        var collision = ps.collision;
        collision.enabled = false;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = GetParticleMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        bool hasFloor = TryFindSurface(position + Vector3.up * 0.5f, out RaycastHit floorHit)
                        && position.y > floorHit.point.y + 0.02f;

        ps.Play();

        if (hasFloor)
        {
            StartCoroutine(TrackLandings(ps, floorHit));
            return true;
        }

        return false;
    }

    private Material GetParticleMaterial()
    {
        if (particleMaterial == null)
        {
            particleMaterial = new Material(Shader.Find("Sprites/Default"));
            particleMaterial.mainTexture = blobSprites[0].texture;
        }
        return particleMaterial;
    }

    // Vigia as gotas: quando uma chega à altura do chão, desaparece e deixa uma mancha ali
    private IEnumerator TrackLandings(ParticleSystem ps, RaycastHit centerHit)
    {
        float floorY = centerHit.point.y;
        int target = Random.Range(minStains, maxStainsPerSplat + 1);

        // A mancha maior fica mesmo por baixo do corte
        CreateStain(centerHit, stainSize.y);
        int spawned = 1;

        while (ps != null && ps.IsAlive(true))
        {
            int n = ps.GetParticles(particleBuffer);
            bool changed = false;

            for (int i = 0; i < n; i++)
            {
                Vector3 p = particleBuffer[i].position;
                if (p.y > floorY) continue;

                // A gota aterrou: remove-a
                particleBuffer[i].remainingLifetime = 0f;
                changed = true;

                if (spawned >= target) continue;

                Vector3 origin = new Vector3(p.x, floorY + 0.5f, p.z);
                if (TryFindSurface(origin, out RaycastHit hit))
                {
                    float dist = new Vector2(p.x - centerHit.point.x, p.z - centerHit.point.z).magnitude;
                    float t = Mathf.Clamp01(dist / Mathf.Max(0.01f, scatterRadius));
                    float size = Mathf.Lerp(stainSize.y * 0.7f, stainSize.x, t) * Random.Range(0.8f, 1.2f);
                    CreateStain(hit, size);
                    spawned++;
                }
            }

            if (changed)
                ps.SetParticles(particleBuffer, n);

            yield return null;
        }

        // Se poucas gotas aterraram, completa até ao mínimo com manchas à volta
        if (spawned < minStains)
            yield return SpawnScatteredStains(centerHit.point, spawned);
    }

    // ---------------- MANCHAS ESPALHADAS (modo alternativo) ----------------

    private IEnumerator SpawnScatteredStains(Vector3 center, int alreadySpawned)
    {
        int count = Random.Range(minStains, maxStainsPerSplat + 1);

        for (int i = alreadySpawned; i < count; i++)
        {
            // A primeira mancha (a maior) fica mesmo por baixo
            Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle * scatterRadius;
            Vector3 origin = center + new Vector3(offset.x, 0.5f, offset.y);

            if (TryFindSurface(origin, out RaycastHit hit))
            {
                float t = Mathf.Clamp01(offset.magnitude / Mathf.Max(0.01f, scatterRadius));
                float size = Mathf.Lerp(stainSize.y, stainSize.x, t) * Random.Range(0.8f, 1.2f);
                CreateStain(hit, size);
            }

            yield return new WaitForSeconds(Random.Range(0.02f, 0.08f));
        }
    }

    private bool TryFindSurface(Vector3 origin, out RaycastHit result)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 6f, groundMask,
                                               QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var h in hits)
        {
            // Ignora peças do corpo soltas, jogadores e o drone
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;
            if (h.collider.GetComponentInParent<CharacterController>() != null) continue;

            result = h;
            return true;
        }

        result = default;
        return false;
    }

    private BloodStain CreateStain(RaycastHit hit, float size, float alphaMultiplier = 1f)
    {
        // Limite de manchas na cena: apaga as mais antigas
        while (BloodStain.All.Count >= maxStainsInScene && BloodStain.All.Count > 0)
        {
            Destroy(BloodStain.All[0].gameObject);
            BloodStain.All.RemoveAt(0);
        }

        GameObject go = new GameObject("BloodStain");
        go.transform.position = hit.point + hit.normal * Random.Range(0.008f, 0.02f);

        Vector3 upRef = Mathf.Abs(hit.normal.y) > 0.9f ? Vector3.forward : Vector3.up;
        go.transform.rotation = Quaternion.LookRotation(-hit.normal, upRef)
                              * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        go.transform.localScale = Vector3.one * size;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = blobSprites[Random.Range(0, blobSprites.Length)];
        sr.color = new Color(stainColor.r, stainColor.g, stainColor.b, stainColor.a * alphaMultiplier);
        sr.shadowCastingMode = ShadowCastingMode.Off;
        sr.receiveShadows = false;

        return go.AddComponent<BloodStain>(); // depois da cor, para guardar a opacidade inicial
    }

    /// <summary>
    /// Mancha deixada pela vassoura suja. Não dá pontos ao ser limpa e fica protegida
    /// durante alguns segundos para a vassoura não a limpar logo a seguir.
    /// </summary>
    public bool Smear(Vector3 position, float size, float alpha, float graceSeconds)
    {
        if (!TryFindSurface(position + Vector3.up * 0.5f, out RaycastHit hit))
            return false;

        BloodStain stain = CreateStain(hit, size, alpha);
        stain.GivesPoints = false;
        stain.CleanableAfter = Time.time + graceSeconds;
        return true;
    }

    // ---------------- SPRITE DA MANCHA (gerado por código) ----------------

    private void BuildSprites()
    {
        blobSprites = new Sprite[4];
        for (int i = 0; i < blobSprites.Length; i++)
            blobSprites[i] = MakeBlob(64, Random.Range(0f, 100f));
    }

    private Sprite MakeBlob(int size, float seed)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f - half) / half;
                float ny = (y + 0.5f - half) / half;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float angle = Mathf.Atan2(ny, nx);

                float edge = 0.62f
                           + 0.12f * Mathf.Sin(angle * 3f + seed)
                           + 0.08f * Mathf.Sin(angle * 7f + seed * 1.7f)
                           + 0.05f * Mathf.Sin(angle * 13f + seed * 2.3f);

                float a = Mathf.Clamp01((edge - dist) / 0.1f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}

/*using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

/// <summary>
/// Põe este script num objeto vazio da cena (por exemplo, o do RoundManager).
/// Cria um jato de partículas de sangue e, quando cada gota bate no chão,
/// deixa uma mancha nesse ponto. Tudo por código (sem prefabs nem materiais).
///
/// Dois modos de ser ativado:
///  - Automático: sempre que aparece uma peça desmembrada (TargetObjectPickupDetector).
///  - Manual: BloodSplatter.Spawn(posição, direção) a partir do script Dismebrar.
/// </summary>
public class BloodSplatter : MonoBehaviour
{
    public static BloodSplatter Instance;

    [Header("Automático")]
    [Tooltip("Faz sangue sempre que uma peça desmembrada aparece na fase do Cleaner.")]
    [SerializeField] private bool autoOnPartSpawn = true;
    [SerializeField] private float heightOffset = 0.1f;

    [Header("Partículas")]
    [Tooltip("Opcional: um ParticleSystem teu. Se vazio, cria um por código. (Com um prefab teu, as manchas usam espalhamento aleatório.)")]
    [SerializeField] private ParticleSystem customParticlePrefab;
    [SerializeField] private int minParticles = 30;
    [SerializeField] private int maxParticles = 50;
    [SerializeField] private float sprayAngle = 50f;
    [SerializeField] private Vector2 particleSpeed = new Vector2(2f, 5f);
    [SerializeField] private Vector2 particleSize = new Vector2(0.05f, 0.12f);

    [Header("Manchas no chão")]
    [Tooltip("Layers do chão e paredes. NÃO incluas o corpo, jogadores ou o drone.")]
    [SerializeField] private LayerMask groundMask = ~0;
    [Tooltip("Mínimo de manchas por corte (se poucas gotas aterrarem, completa-se com manchas à volta)")]
    [SerializeField] private int minStains = 8;
    [Tooltip("Máximo de manchas por corte")]
    [SerializeField] private int maxStainsPerSplat = 14;
    [SerializeField] private float scatterRadius = 1.3f;
    [SerializeField] private Vector2 stainSize = new Vector2(0.25f, 0.8f);
    [SerializeField] private int maxStainsInScene = 250;
    [SerializeField] private Color stainColor = new Color(0.45f, 0.02f, 0.02f, 0.9f);

    private Sprite[] blobSprites;
    private Material particleMaterial;
    private readonly ParticleSystem.Particle[] particleBuffer = new ParticleSystem.Particle[256];

    private void Awake()
    {
        Instance = this;
        BuildSprites();
    }

    private void OnEnable()
    {
        TargetObjectPickupDetector.OnPartEnabled += HandlePartSpawned;
    }

    private void OnDisable()
    {
        TargetObjectPickupDetector.OnPartEnabled -= HandlePartSpawned;
    }

    // ---------------- API ----------------

    /// <summary>Chama isto do Dismebrar para sangue no ponto exato do corte.</summary>
    public static void Spawn(Vector3 position, Vector3 direction)
    {
        if (Instance != null)
            Instance.Splatter(position, direction);
    }

    public void Splatter(Vector3 position, Vector3 direction)
    {
        // Com partículas por código, as manchas nascem onde as gotas aterram.
        // Caso contrário, espalha-as ao acaso à volta do corte.
        bool tracked = SpawnParticles(position, direction);

        if (!tracked)
            StartCoroutine(SpawnScatteredStains(position, 0));
    }

    // ---------------- AUTOMÁTICO ----------------

    private void HandlePartSpawned(TargetObjectPickupDetector part)
    {
        if (!autoOnPartSpawn) return;

        if (RoundManager.Instance != null &&
            RoundManager.Instance.currentState != RoundState.CleanupPhase)
            return;

        StartCoroutine(SplatterNextFrame(part));
    }

    // Espera um frame para o Dismebrar ter tempo de posicionar a peça
    private IEnumerator SplatterNextFrame(TargetObjectPickupDetector part)
    {
        yield return null;
        if (part == null) yield break;

        Splatter(part.transform.position + Vector3.up * heightOffset, Vector3.up);
    }

    // ---------------- PARTÍCULAS ----------------

    // Devolve true se as manchas vão ser criadas pelas gotas ao aterrar
    private bool SpawnParticles(Vector3 position, Vector3 direction)
    {
        Quaternion rot = Quaternion.LookRotation(
            direction.sqrMagnitude > 0.001f ? direction : Vector3.up);

        if (customParticlePrefab != null)
        {
            ParticleSystem custom = Instantiate(customParticlePrefab, position, rot);
            custom.Play();
            Destroy(custom.gameObject, 5f);
            return false;
        }

        GameObject go = new GameObject("BloodBurst");
        go.transform.SetPositionAndRotation(position, rot);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(particleSpeed.x, particleSpeed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(particleSize.x, particleSize.y);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.4f, 0f, 0f, 1f), new Color(0.75f, 0.03f, 0.03f, 1f));
        main.gravityModifier = 1.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)minParticles, (short)maxParticles)
        });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = sprayAngle;
        shape.radius = 0.05f;

        // Sem colisões do Unity: as gotas são vigiadas por código (TrackLandings)
        var collision = ps.collision;
        collision.enabled = false;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = GetParticleMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        bool hasFloor = TryFindSurface(position + Vector3.up * 0.5f, out RaycastHit floorHit)
                        && position.y > floorHit.point.y + 0.02f;

        ps.Play();

        if (hasFloor)
        {
            StartCoroutine(TrackLandings(ps, floorHit));
            return true;
        }

        return false;
    }

    private Material GetParticleMaterial()
    {
        if (particleMaterial == null)
        {
            particleMaterial = new Material(Shader.Find("Sprites/Default"));
            particleMaterial.mainTexture = blobSprites[0].texture;
        }
        return particleMaterial;
    }

    // Vigia as gotas: quando uma chega à altura do chão, desaparece e deixa uma mancha ali
    private IEnumerator TrackLandings(ParticleSystem ps, RaycastHit centerHit)
    {
        float floorY = centerHit.point.y;
        int target = Random.Range(minStains, maxStainsPerSplat + 1);

        // A mancha maior fica mesmo por baixo do corte
        CreateStain(centerHit, stainSize.y);
        int spawned = 1;

        while (ps != null && ps.IsAlive(true))
        {
            int n = ps.GetParticles(particleBuffer);
            bool changed = false;

            for (int i = 0; i < n; i++)
            {
                Vector3 p = particleBuffer[i].position;
                if (p.y > floorY) continue;

                // A gota aterrou: remove-a
                particleBuffer[i].remainingLifetime = 0f;
                changed = true;

                if (spawned >= target) continue;

                Vector3 origin = new Vector3(p.x, floorY + 0.5f, p.z);
                if (TryFindSurface(origin, out RaycastHit hit))
                {
                    float dist = new Vector2(p.x - centerHit.point.x, p.z - centerHit.point.z).magnitude;
                    float t = Mathf.Clamp01(dist / Mathf.Max(0.01f, scatterRadius));
                    float size = Mathf.Lerp(stainSize.y * 0.7f, stainSize.x, t) * Random.Range(0.8f, 1.2f);
                    CreateStain(hit, size);
                    spawned++;
                }
            }

            if (changed)
                ps.SetParticles(particleBuffer, n);

            yield return null;
        }

        // Se poucas gotas aterraram, completa até ao mínimo com manchas à volta
        if (spawned < minStains)
            yield return SpawnScatteredStains(centerHit.point, spawned);
    }

    // ---------------- MANCHAS ESPALHADAS (modo alternativo) ----------------

    private IEnumerator SpawnScatteredStains(Vector3 center, int alreadySpawned)
    {
        int count = Random.Range(minStains, maxStainsPerSplat + 1);

        for (int i = alreadySpawned; i < count; i++)
        {
            // A primeira mancha (a maior) fica mesmo por baixo
            Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle * scatterRadius;
            Vector3 origin = center + new Vector3(offset.x, 0.5f, offset.y);

            if (TryFindSurface(origin, out RaycastHit hit))
            {
                float t = Mathf.Clamp01(offset.magnitude / Mathf.Max(0.01f, scatterRadius));
                float size = Mathf.Lerp(stainSize.y, stainSize.x, t) * Random.Range(0.8f, 1.2f);
                CreateStain(hit, size);
            }

            yield return new WaitForSeconds(Random.Range(0.02f, 0.08f));
        }
    }

    private bool TryFindSurface(Vector3 origin, out RaycastHit result)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 6f, groundMask,
                                               QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var h in hits)
        {
            // Ignora peças do corpo soltas, jogadores e o drone
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;
            if (h.collider.GetComponentInParent<CharacterController>() != null) continue;

            result = h;
            return true;
        }

        result = default;
        return false;
    }

    private void CreateStain(RaycastHit hit, float size)
    {
        // Limite de manchas na cena: apaga as mais antigas
        while (BloodStain.All.Count >= maxStainsInScene && BloodStain.All.Count > 0)
        {
            Destroy(BloodStain.All[0].gameObject);
            BloodStain.All.RemoveAt(0);
        }

        GameObject go = new GameObject("BloodStain");
        go.transform.position = hit.point + hit.normal * Random.Range(0.008f, 0.02f);

        Vector3 upRef = Mathf.Abs(hit.normal.y) > 0.9f ? Vector3.forward : Vector3.up;
        go.transform.rotation = Quaternion.LookRotation(-hit.normal, upRef)
                              * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        go.transform.localScale = Vector3.one * size;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = blobSprites[Random.Range(0, blobSprites.Length)];
        sr.color = stainColor;
        sr.shadowCastingMode = ShadowCastingMode.Off;
        sr.receiveShadows = false;

        go.AddComponent<BloodStain>(); // depois da cor, para guardar a opacidade inicial
    }

    // ---------------- SPRITE DA MANCHA (gerado por código) ----------------

    private void BuildSprites()
    {
        blobSprites = new Sprite[4];
        for (int i = 0; i < blobSprites.Length; i++)
            blobSprites[i] = MakeBlob(64, Random.Range(0f, 100f));
    }

    private Sprite MakeBlob(int size, float seed)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f - half) / half;
                float ny = (y + 0.5f - half) / half;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float angle = Mathf.Atan2(ny, nx);

                float edge = 0.62f
                           + 0.12f * Mathf.Sin(angle * 3f + seed)
                           + 0.08f * Mathf.Sin(angle * 7f + seed * 1.7f)
                           + 0.05f * Mathf.Sin(angle * 13f + seed * 2.3f);

                float a = Mathf.Clamp01((edge - dist) / 0.1f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}*/

/*
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

/// <summary>
/// Põe este script num objeto vazio da cena (por exemplo, o do RoundManager).
/// Cria um jato de partículas de sangue e manchas no chão, tudo por código
/// (não precisa de prefabs nem materiais).
///
/// Dois modos de ser ativado:
///  - Automático: sempre que aparece uma peça desmembrada (TargetObjectPickupDetector).
///  - Manual: BloodSplatter.Spawn(posição, direção) a partir do script Dismebrar.
/// </summary>
public class BloodSplatter : MonoBehaviour
{
    public static BloodSplatter Instance;

    [Header("Automático")]
    [Tooltip("Faz sangue sempre que uma peça desmembrada aparece na fase do Cleaner.")]
    [SerializeField] private bool autoOnPartSpawn = true;
    [SerializeField] private float heightOffset = 0.1f;

    [Header("Partículas")]
    [Tooltip("Opcional: um ParticleSystem teu. Se vazio, cria um por código.")]
    [SerializeField] private ParticleSystem customParticlePrefab;
    [SerializeField] private int minParticles = 30;
    [SerializeField] private int maxParticles = 50;
    [SerializeField] private float sprayAngle = 50f;
    [SerializeField] private Vector2 particleSpeed = new Vector2(2f, 5f);
    [SerializeField] private Vector2 particleSize = new Vector2(0.05f, 0.12f);

    [Header("Manchas no chão")]
    [Tooltip("Layers do chão e paredes. NÃO incluas o corpo, jogadores ou o drone.")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private int minStains = 8;
    [SerializeField] private int maxStainsPerSplat = 14;
    [SerializeField] private float scatterRadius = 1.3f;
    [SerializeField] private Vector2 stainSize = new Vector2(0.25f, 0.8f);
    [SerializeField] private int maxStainsInScene = 250;
    [SerializeField] private Color stainColor = new Color(0.45f, 0.02f, 0.02f, 0.9f);

    private Sprite[] blobSprites;
    private Material particleMaterial;

    private void Awake()
    {
        Instance = this;
        BuildSprites();
    }

    private void OnEnable()
    {
        TargetObjectPickupDetector.OnPartEnabled += HandlePartSpawned;
    }

    private void OnDisable()
    {
        TargetObjectPickupDetector.OnPartEnabled -= HandlePartSpawned;
    }

    // ---------------- API ----------------

    /// <summary>Chama isto do Dismebrar para sangue no ponto exato do corte.</summary>
    public static void Spawn(Vector3 position, Vector3 direction)
    {
        if (Instance != null)
            Instance.Splatter(position, direction);
    }

    public void Splatter(Vector3 position, Vector3 direction)
    {
        SpawnParticles(position, direction);
        StartCoroutine(SpawnStains(position));
    }

    // ---------------- AUTOMÁTICO ----------------

    private void HandlePartSpawned(TargetObjectPickupDetector part)
    {
        if (!autoOnPartSpawn) return;

        if (RoundManager.Instance != null &&
            RoundManager.Instance.currentState != RoundState.CleanupPhase)
            return;

        StartCoroutine(SplatterNextFrame(part));
    }

    // Espera um frame para o Dismebrar ter tempo de posicionar a peça
    private IEnumerator SplatterNextFrame(TargetObjectPickupDetector part)
    {
        yield return null;
        if (part == null) yield break;

        Splatter(part.transform.position + Vector3.up * heightOffset, Vector3.up);
    }

    // ---------------- PARTÍCULAS ----------------

    private void SpawnParticles(Vector3 position, Vector3 direction)
    {
        Quaternion rot = Quaternion.LookRotation(
            direction.sqrMagnitude > 0.001f ? direction : Vector3.up);

        if (customParticlePrefab != null)
        {
            ParticleSystem custom = Instantiate(customParticlePrefab, position, rot);
            custom.Play();
            Destroy(custom.gameObject, 5f);
            return;
        }

        GameObject go = new GameObject("BloodBurst");
        go.transform.SetPositionAndRotation(position, rot);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(particleSpeed.x, particleSpeed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(particleSize.x, particleSize.y);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.4f, 0f, 0f, 1f), new Color(0.75f, 0.03f, 0.03f, 1f));
        main.gravityModifier = 1.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)minParticles, (short)maxParticles)
        });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = sprayAngle;
        shape.radius = 0.05f;

        // As gotas desaparecem ao chegar a um plano invisível à altura do chão.
        // (Não usamos colliders do mundo: assim as gotas não morrem ao nascer
        // dentro do corpo ou da própria peça desmembrada.)
        if (TryFindSurface(position + Vector3.up * 0.5f, out RaycastHit floorHit)
            && position.y > floorHit.point.y)
        {
            GameObject plane = new GameObject("BloodFloorPlane");
            plane.transform.SetParent(go.transform, true);
            plane.transform.SetPositionAndRotation(floorHit.point, Quaternion.identity);

            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.AddPlane(plane.transform);
            collision.dampen = 1f;
            collision.bounce = 0f;
            collision.lifetimeLoss = 1f;
        }

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = GetParticleMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        ps.Play();
    }

    private Material GetParticleMaterial()
    {
        if (particleMaterial == null)
        {
            particleMaterial = new Material(Shader.Find("Sprites/Default"));
            particleMaterial.mainTexture = blobSprites[0].texture;
        }
        return particleMaterial;
    }

    // ---------------- MANCHAS ----------------

    private IEnumerator SpawnStains(Vector3 center)
    {
        int count = Random.Range(minStains, maxStainsPerSplat + 1);

        for (int i = 0; i < count; i++)
        {
            // A primeira mancha (a maior) fica mesmo por baixo
            Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle * scatterRadius;
            Vector3 origin = center + new Vector3(offset.x, 0.5f, offset.y);

            if (TryFindSurface(origin, out RaycastHit hit))
            {
                float t = Mathf.Clamp01(offset.magnitude / Mathf.Max(0.01f, scatterRadius));
                float size = Mathf.Lerp(stainSize.y, stainSize.x, t) * Random.Range(0.8f, 1.2f);
                CreateStain(hit, size);
            }

            // Pequeno atraso para parecer que as gotas vão caindo
            yield return new WaitForSeconds(Random.Range(0.02f, 0.08f));
        }
    }

    private bool TryFindSurface(Vector3 origin, out RaycastHit result)
    {
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 6f, groundMask,
                                               QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var h in hits)
        {
            // Ignora peças do corpo soltas, jogadores e o drone
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;
            if (h.collider.GetComponentInParent<CharacterController>() != null) continue;

            result = h;
            return true;
        }

        result = default;
        return false;
    }

    private void CreateStain(RaycastHit hit, float size)
    {
        // Limite de manchas na cena: apaga as mais antigas
        while (BloodStain.All.Count >= maxStainsInScene && BloodStain.All.Count > 0)
        {
            Destroy(BloodStain.All[0].gameObject);
            BloodStain.All.RemoveAt(0);
        }

        GameObject go = new GameObject("BloodStain");
        go.transform.position = hit.point + hit.normal * Random.Range(0.008f, 0.02f);

        Vector3 upRef = Mathf.Abs(hit.normal.y) > 0.9f ? Vector3.forward : Vector3.up;
        go.transform.rotation = Quaternion.LookRotation(-hit.normal, upRef)
                              * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        go.transform.localScale = Vector3.one * size;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = blobSprites[Random.Range(0, blobSprites.Length)];
        sr.color = stainColor;
        sr.shadowCastingMode = ShadowCastingMode.Off;
        sr.receiveShadows = false;

        go.AddComponent<BloodStain>(); // depois da cor, para guardar a opacidade inicial
    }

    // ---------------- SPRITE DA MANCHA (gerado por código) ----------------

    private void BuildSprites()
    {
        blobSprites = new Sprite[4];
        for (int i = 0; i < blobSprites.Length; i++)
            blobSprites[i] = MakeBlob(64, Random.Range(0f, 100f));
    }

    private Sprite MakeBlob(int size, float seed)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f - half) / half;
                float ny = (y + 0.5f - half) / half;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float angle = Mathf.Atan2(ny, nx);

                // Contorno irregular, para não parecer um círculo perfeito
                float edge = 0.62f
                           + 0.12f * Mathf.Sin(angle * 3f + seed)
                           + 0.08f * Mathf.Sin(angle * 7f + seed * 1.7f)
                           + 0.05f * Mathf.Sin(angle * 13f + seed * 2.3f);

                float a = Mathf.Clamp01((edge - dist) / 0.1f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
*/
