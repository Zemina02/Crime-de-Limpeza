
using UnityEngine;

/// <summary>
/// Põe este script no objeto da vassoura (o mesmo que tem o BroomController).
/// Enquanto a vassoura estiver a varrer, limpa as manchas de sangue que estão
/// por baixo dela (ou à volta do ponto das cerdas, se for atribuído).
/// </summary>
public class BroomCleaner : MonoBehaviour
{
    [SerializeField] private BroomController broom;

    [Tooltip("Opcional: um objeto vazio na ponta das cerdas. Se vazio, usa o centro da vassoura.")]
    [SerializeField] private Transform bristlePoint;

    [Header("Área de limpeza")]
    [SerializeField] private float cleanRadius = 0.8f;
    [Tooltip("Desloca o ponto de limpeza para a frente (+) ou para trás (-) em relação ao centro da vassoura")]
    [SerializeField] private float forwardOffset = 0f;
    [Tooltip("Diferença máxima de altura entre o ponto de limpeza e a mancha")]
    [SerializeField] private float verticalTolerance = 2f;

    [Header("Velocidade")]
    [Tooltip("Por segundo. 0.8 = uma mancha nova demora cerca de 1,25 s a desaparecer.")]
    [SerializeField] private float cleanSpeed = 0.8f;

    /// <summary>Multiplicador da velocidade de limpeza (a vassoura suja limpa pior).</summary>
    public float SpeedMultiplier { get; set; } = 1f;

    private Renderer[] renderers;

    private void Awake()
    {
        if (broom == null)
            broom = GetComponent<BroomController>();

        renderers = GetComponentsInChildren<Renderer>();
    }

    public Vector3 GetCleaningCenter()
    {
        if (bristlePoint != null)
            return bristlePoint.position;

        // Centro do modelo da vassoura: segue-a enquanto ela varre
        bool hasBounds = false;
        Bounds b = default;

        if (renderers != null)
        {
            foreach (Renderer r in renderers)
            {
                // Ignora a camada de sangue do BroomDirt (pode estar desligada)
                if (r == null || r.name == "BloodOverlay") continue;

                if (!hasBounds) { b = r.bounds; hasBounds = true; }
                else b.Encapsulate(r.bounds);
            }
        }

        if (hasBounds)
        {
            Vector3 c = b.center;

            if (forwardOffset != 0f && Camera.main != null)
            {
                Vector3 flat = Camera.main.transform.forward;
                flat.y = 0f;
                c += flat.normalized * forwardOffset;
            }
            return c;
        }

        return transform.position;
    }

    private void Update()
    {
        if (broom == null || !broom.IsSweeping) return;

        Vector3 center = GetCleaningCenter();

        float amount = cleanSpeed * SpeedMultiplier * Time.deltaTime;
        float radiusSqr = cleanRadius * cleanRadius;
        var stains = BloodStain.All;

        for (int i = stains.Count - 1; i >= 0; i--)
        {
            BloodStain s = stains[i];
            if (s == null) continue;

            Vector3 p = s.transform.position;
            float dx = p.x - center.x;
            float dz = p.z - center.z;

            if (dx * dx + dz * dz > radiusSqr) continue;
            if (Mathf.Abs(p.y - center.y) > verticalTolerance) continue;

            s.Clean(amount);
        }
    }
}

/*using UnityEngine;

/// <summary>
/// Põe este script no objeto da vassoura (o mesmo que tem o BroomController).
/// Enquanto a vassoura estiver a varrer, limpa as manchas de sangue que estão
/// por baixo dela (ou à volta do ponto das cerdas, se for atribuído).
/// </summary>
public class BroomCleaner : MonoBehaviour
{
    [SerializeField] private BroomController broom;

    [Tooltip("Opcional: um objeto vazio na ponta das cerdas. Se vazio, usa o centro da vassoura.")]
    [SerializeField] private Transform bristlePoint;

    [Header("Área de limpeza")]
    [SerializeField] private float cleanRadius = 0.8f;
    [Tooltip("Desloca o ponto de limpeza para a frente (+) ou para trás (-) em relação ao centro da vassoura")]
    [SerializeField] private float forwardOffset = 0f;
    [Tooltip("Diferença máxima de altura entre o ponto de limpeza e a mancha")]
    [SerializeField] private float verticalTolerance = 2f;

    [Header("Velocidade")]
    [Tooltip("Por segundo. 0.8 = uma mancha nova demora cerca de 1,25 s a desaparecer.")]
    [SerializeField] private float cleanSpeed = 0.8f;

    /// <summary>Multiplicador da velocidade de limpeza (a vassoura suja limpa pior).</summary>
    public float SpeedMultiplier { get; set; } = 1f;

    private Renderer[] renderers;

    private void Awake()
    {
        if (broom == null)
            broom = GetComponent<BroomController>();

        renderers = GetComponentsInChildren<Renderer>();
    }

    public Vector3 GetCleaningCenter()
    {
        if (bristlePoint != null)
            return bristlePoint.position;

        // Centro do modelo da vassoura: segue-a enquanto ela varre
        if (renderers != null && renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);

            Vector3 c = b.center;

            if (forwardOffset != 0f && Camera.main != null)
            {
                Vector3 flat = Camera.main.transform.forward;
                flat.y = 0f;
                c += flat.normalized * forwardOffset;
            }
            return c;
        }

        return transform.position;
    }

    private void Update()
    {
        if (broom == null || !broom.IsSweeping) return;

        Vector3 center = GetCleaningCenter();

        float amount = cleanSpeed * SpeedMultiplier * Time.deltaTime;
        float radiusSqr = cleanRadius * cleanRadius;
        var stains = BloodStain.All;

        for (int i = stains.Count - 1; i >= 0; i--)
        {
            BloodStain s = stains[i];
            if (s == null) continue;

            Vector3 p = s.transform.position;
            float dx = p.x - center.x;
            float dz = p.z - center.z;

            if (dx * dx + dz * dz > radiusSqr) continue;
            if (Mathf.Abs(p.y - center.y) > verticalTolerance) continue;

            s.Clean(amount);
        }
    }
}*/
