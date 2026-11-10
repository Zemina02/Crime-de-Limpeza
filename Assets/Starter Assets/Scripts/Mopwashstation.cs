using UnityEngine;

/// <summary>
/// Põe num objeto filho do balde, com um Collider a cobrir a ÁGUA dentro do balde
/// (fica automaticamente como Trigger). Varrer (tecla P) com a ponta da vassoura
/// dentro desta zona lava a vassoura.
///
/// Conta a posição no chão (X e Z) e a altura da ponta da vassoura, que tem de estar
/// perto da água (ver Height Tolerance).
/// </summary>
[RequireComponent(typeof(Collider))]
public class BroomWashStation : MonoBehaviour
{
    [Tooltip("Quanta sujidade (0 a 1) é lavada por segundo")]
    [SerializeField] private float washPerSecond = 0.35f;

    [Tooltip("Até que distância (em altura) da zona a ponta da vassoura conta como 'dentro da água'")]
    [SerializeField] private float heightTolerance = 0.6f;

    private Collider zone;

    private void Awake()
    {
        zone = GetComponent<Collider>();
        zone.isTrigger = true;
    }

    private void Update()
    {
        BroomDirt dirt = BroomDirt.Instance;
        if (dirt == null || !dirt.IsEquipped || !dirt.IsSweeping) return;
        if (dirt.Dirt <= 0f) return;

        Vector3 p = dirt.BroomPosition;
        Bounds b = zone.bounds;

        // A ponta tem de estar perto da altura da água
        if (p.y > b.max.y + heightTolerance || p.y < b.min.y - heightTolerance) return;

        // Dentro da zona (a altura já foi verificada acima)
        p.y = Mathf.Clamp(p.y, b.min.y, b.max.y);

        Vector3 closest = zone.ClosestPoint(p);
        if ((closest - p).sqrMagnitude > 0.0001f) return;

        dirt.Wash(washPerSecond * Time.deltaTime);
    }
}
