
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;

/// <summary>
/// Põe este script no objeto RAIZ do prefab de cada parte do corpo.
/// - Regista-se sozinho quando a parte aparece na cena (funciona com partes criadas em runtime).
///   O BodyPartTracker usa esta lista para contar as peças e ver se estão no caixote.
/// - Evita que a peça recém-criada atravesse o chão (ver "Anti-queda").
/// </summary>
public class TargetObjectPickupDetector : MonoBehaviour
{
    // Todas as partes atualmente na cena
    public static readonly List<TargetObjectPickupDetector> All = new List<TargetObjectPickupDetector>();

    // Disparado quando uma peça aparece a meio do jogo (por exemplo, ao desmembrar)
    public static event System.Action<TargetObjectPickupDetector> OnPartEnabled;

    [Header("Anti-queda (peças criadas ao desmembrar)")]
    [SerializeField] private bool preventFallThroughFloor = true;
    [SerializeField] private LayerMask floorMask = ~0;
    [Tooltip("Durante quantos segundos após aparecer a peça é vigiada")]
    [SerializeField] private float watchSeconds = 3f;
    [Tooltip("Se cair mais do que isto abaixo de onde ficou, volta para cima")]
    [SerializeField] private float maxFallDistance = 1.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    private void Awake()
    {
        // Evita que a peça rebole (ver PartRestSettings)
        if (GetComponent<PartRestSettings>() == null)
            gameObject.AddComponent<PartRestSettings>();
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);

        // Ignora as peças que já existem quando a cena carrega
        if (Time.timeSinceLevelLoad > 1f)
        {
            OnPartEnabled?.Invoke(this);

            if (preventFallThroughFloor && NetworkServer.active)
                StartCoroutine(SettleAfterSpawn());
        }
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    /// <summary>Centro da peça (usado para ver se está dentro do caixote).</summary>
    public Vector3 GetCenter()
    {
        return TryGetBounds(out Bounds b) ? b.center : transform.position;
    }

    // ---------------- ANTI-QUEDA ----------------

    private IEnumerator SettleAfterSpawn()
    {
        yield return null; // espera que o Dismebrar (e o LimbRagdoll) tenham posicionado e construído a peça

        Rigidbody[] rbs = GetComponentsInChildren<Rigidbody>();

        foreach (Rigidbody r in rbs)
            if (r != null && !r.isKinematic)
                r.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        LiftAboveFloor();

        // Usa o CENTRO da peça (e não a raiz): nas peças articuladas o Rigidbody está noutro objeto
        Vector3 safeCenter = GetCenter();

        float t = 0f;
        while (t < watchSeconds)
        {
            t += Time.deltaTime;

            Vector3 c = GetCenter();
            if (c.y < safeCenter.y - maxFallDistance)
            {
                // Atravessou o chão: volta para cima
                transform.position += Vector3.up * (safeCenter.y - c.y + 0.1f);

                foreach (Rigidbody r in rbs)
                {
                    if (r == null || r.isKinematic) continue;
                    r.linearVelocity = Vector3.zero;
                    r.angularVelocity = Vector3.zero;
                }

                Physics.SyncTransforms();
            }

            yield return null;
        }
    }

    // Se a peça nasceu parcialmente (ou totalmente) dentro do chão, sobe-a
    private void LiftAboveFloor()
    {
        if (!TryGetBounds(out Bounds b)) return;

        Vector3 origin = new Vector3(b.center.x, b.max.y + 1f, b.center.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, b.size.y + 6f, floorMask,
                                               QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));

        foreach (var h in hits)
        {
            Transform ht = h.collider.transform;

            if (ht.IsChildOf(transform)) continue;                                               // a própria peça
            if (h.collider.GetComponentInParent<TargetObjectPickupDetector>() != null) continue; // outras peças
            if (h.collider.GetComponentInParent<DetectiveWinTarget>() != null) continue;         // o corpo
            if (h.collider.GetComponentInParent<CharacterController>() != null) continue;        // jogadores
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;                       // corpos dinâmicos

            float floorY = h.point.y;
            float lowest = b.min.y;

            if (lowest < floorY + 0.02f)
            {
                transform.position += Vector3.up * (floorY + 0.03f - lowest);
                Physics.SyncTransforms();
            }
            return;
        }
    }

    private bool TryGetBounds(out Bounds bounds)
    {
        bounds = default;
        bool has = false;

        foreach (var c in GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || c.isTrigger) continue; // um collider desligado tem bounds vazios na origem

            if (!has) { bounds = c.bounds; has = true; }
            else bounds.Encapsulate(c.bounds);
        }

        if (!has)
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
        }

        return has;
    }
}


/*using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Põe este script no objeto RAIZ do prefab de cada parte do corpo.
/// - Regista-se sozinho quando a parte aparece na cena (funciona com partes criadas em runtime).
///   O BodyPartTracker usa esta lista para contar as peças e ver se estão no caixote.
/// - Evita que a peça recém-criada atravesse o chão (ver "Anti-queda").
/// </summary>
public class TargetObjectPickupDetector : MonoBehaviour
{
    // Todas as partes atualmente na cena
    public static readonly List<TargetObjectPickupDetector> All = new List<TargetObjectPickupDetector>();

    // Disparado quando uma peça aparece a meio do jogo (por exemplo, ao desmembrar)
    public static event System.Action<TargetObjectPickupDetector> OnPartEnabled;

    [Header("Anti-queda (peças criadas ao desmembrar)")]
    [SerializeField] private bool preventFallThroughFloor = true;
    [SerializeField] private LayerMask floorMask = ~0;
    [Tooltip("Durante quantos segundos após aparecer a peça é vigiada")]
    [SerializeField] private float watchSeconds = 3f;
    [Tooltip("Se cair mais do que isto abaixo de onde ficou, volta para cima")]
    [SerializeField] private float maxFallDistance = 1.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);

        // Ignora as peças que já existem quando a cena carrega
        if (Time.timeSinceLevelLoad > 1f)
        {
            OnPartEnabled?.Invoke(this);

            if (preventFallThroughFloor)
                StartCoroutine(SettleAfterSpawn());
        }
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    /// <summary>Centro da peça (usado para ver se está dentro do caixote).</summary>
    public Vector3 GetCenter()
    {
        return TryGetBounds(out Bounds b) ? b.center : transform.position;
    }

    // ---------------- ANTI-QUEDA ----------------

    private IEnumerator SettleAfterSpawn()
    {
        yield return null; // espera que o Dismebrar tenha posicionado a peça

        Rigidbody rb = GetComponentInChildren<Rigidbody>();

        if (rb != null && !rb.isKinematic)
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        LiftAboveFloor();
        Vector3 safePos = transform.position;

        float t = 0f;
        while (t < watchSeconds)
        {
            t += Time.deltaTime;

            if (transform.position.y < safePos.y - maxFallDistance)
            {
                // Atravessou o chão: volta para cima
                transform.position = safePos + Vector3.up * 0.1f;
                if (rb != null && !rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                Physics.SyncTransforms();
            }

            yield return null;
        }
    }

    // Se a peça nasceu parcialmente (ou totalmente) dentro do chão, sobe-a
    private void LiftAboveFloor()
    {
        if (!TryGetBounds(out Bounds b)) return;

        Vector3 origin = new Vector3(b.center.x, b.max.y + 1f, b.center.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, b.size.y + 6f, floorMask,
                                               QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));

        foreach (var h in hits)
        {
            Transform ht = h.collider.transform;

            if (ht.IsChildOf(transform)) continue;                                               // a própria peça
            if (h.collider.GetComponentInParent<TargetObjectPickupDetector>() != null) continue; // outras peças
            if (h.collider.GetComponentInParent<DetectiveWinTarget>() != null) continue;         // o corpo
            if (h.collider.GetComponentInParent<CharacterController>() != null) continue;        // jogadores
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;                       // corpos dinâmicos

            float floorY = h.point.y;
            float lowest = b.min.y;

            if (lowest < floorY + 0.02f)
            {
                transform.position += Vector3.up * (floorY + 0.03f - lowest);
                Physics.SyncTransforms();
            }
            return;
        }
    }

    private bool TryGetBounds(out Bounds bounds)
    {
        bounds = default;
        bool has = false;

        foreach (var c in GetComponentsInChildren<Collider>())
        {
            if (!has) { bounds = c.bounds; has = true; }
            else bounds.Encapsulate(c.bounds);
        }

        if (!has)
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
        }

        return has;
    }
}*/









/*using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

/// <summary>
/// Põe este script no objeto RAIZ do prefab de cada parte do corpo.
/// - Regista-se sozinho quando a parte aparece na cena (funciona com partes criadas em runtime).
/// - Quando o detetive a agarra, fica marcada como encontrada.
/// - Evita que a peça recém-criada atravesse o chão (ver "Anti-queda").
/// Não altera o PickItemsScript: só lê os seus campos públicos.
/// </summary>
public class TargetObjectPickupDetector : MonoBehaviour
{
    // Todas as partes atualmente na cena
    public static readonly List<TargetObjectPickupDetector> All = new List<TargetObjectPickupDetector>();

    // Disparado quando uma peça aparece a meio do jogo (por exemplo, ao desmembrar)
    public static event System.Action<TargetObjectPickupDetector> OnPartEnabled;

    [Tooltip("Opcional. Se vazio, usa o PickItemsScript do detectivePlayer do RoundManager.")]
    [SerializeField] private PickItemsScript detectivePickup;

    [Header("Anti-queda (peças criadas ao desmembrar)")]
    [SerializeField] private bool preventFallThroughFloor = true;
    [SerializeField] private LayerMask floorMask = ~0;
    [Tooltip("Durante quantos segundos após aparecer a peça é vigiada")]
    [SerializeField] private float watchSeconds = 3f;
    [Tooltip("Se cair mais do que isto abaixo de onde ficou, volta para cima")]
    [SerializeField] private float maxFallDistance = 1.5f;

    public bool Found { get; private set; }

    private StarterAssetsInputs detectiveInputs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);

        // Ignora as peças que já existem quando a cena carrega
        if (Time.timeSinceLevelLoad > 1f)
        {
            OnPartEnabled?.Invoke(this);

            if (preventFallThroughFloor)
                StartCoroutine(SettleAfterSpawn());
        }
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    // ---------------- ANTI-QUEDA ----------------

    private IEnumerator SettleAfterSpawn()
    {
        yield return null; // espera que o Dismebrar tenha posicionado a peça

        Rigidbody rb = GetComponentInChildren<Rigidbody>();

        if (rb != null && !rb.isKinematic)
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        LiftAboveFloor();
        Vector3 safePos = transform.position;

        float t = 0f;
        while (t < watchSeconds)
        {
            t += Time.deltaTime;

            if (transform.position.y < safePos.y - maxFallDistance)
            {
                // Atravessou o chão: volta para cima
                transform.position = safePos + Vector3.up * 0.1f;
                if (rb != null && !rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                Physics.SyncTransforms();
            }

            yield return null;
        }
    }

    // Se a peça nasceu parcialmente (ou totalmente) dentro do chão, sobe-a
    private void LiftAboveFloor()
    {
        if (!TryGetBounds(out Bounds b)) return;

        Vector3 origin = new Vector3(b.center.x, b.max.y + 1f, b.center.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, b.size.y + 6f, floorMask,
                                               QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));

        foreach (var h in hits)
        {
            Transform ht = h.collider.transform;

            if (ht.IsChildOf(transform)) continue;                                  // a própria peça
            if (h.collider.GetComponentInParent<TargetObjectPickupDetector>() != null) continue; // outras peças
            if (h.collider.GetComponentInParent<DetectiveWinTarget>() != null) continue;         // o corpo
            if (h.collider.GetComponentInParent<CharacterController>() != null) continue;        // jogadores
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;          // corpos dinâmicos

            float floorY = h.point.y;
            float lowest = b.min.y;

            if (lowest < floorY + 0.02f)
            {
                transform.position += Vector3.up * (floorY + 0.03f - lowest);
                Physics.SyncTransforms();
            }
            return;
        }
    }

    private bool TryGetBounds(out Bounds bounds)
    {
        bounds = default;
        bool has = false;

        foreach (var c in GetComponentsInChildren<Collider>())
        {
            if (!has) { bounds = c.bounds; has = true; }
            else bounds.Encapsulate(c.bounds);
        }

        if (!has)
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
        }

        return has;
    }

    // ---------------- DETETIVE AGARRA A PEÇA ----------------

    private bool ResolveDetective()
    {
        if (detectivePickup == null && RoundManager.Instance != null &&
            RoundManager.Instance.detectivePlayer != null)
        {
            detectivePickup = RoundManager.Instance.detectivePlayer
                .GetComponentInChildren<PickItemsScript>(true);
        }

        if (detectivePickup == null) return false;

        if (detectiveInputs == null)
            detectiveInputs = detectivePickup.GetComponent<StarterAssetsInputs>();

        return detectiveInputs != null;
    }

    private void Update()
    {
        if (Found) return;
        if (RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.DetectivePhase) return;
        if (!ResolveDetective()) return;

        if (!detectiveInputs.enabled || !detectiveInputs.use) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));

        if (Physics.Raycast(ray, out RaycastHit hit,
                            detectivePickup.pickupRange, detectivePickup.interactLayer))
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                Found = true;

                if (BodyPartTracker.Instance != null)
                    BodyPartTracker.Instance.CheckAllFound();
                else
                    RoundManager.Instance.DetectiveFoundObject(); // sem tracker: 1 parte basta
            }
        }
    }
} */

/*using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

/// <summary>
/// Põe este script no objeto RAIZ do prefab de cada parte do corpo.
/// Regista-se sozinho quando a parte aparece na cena (funciona com partes criadas
/// em runtime). Quando o detetive a agarra, fica marcada como encontrada.
/// Conta como "agarrada" qualquer collider que esteja neste objeto ou nos filhos.
/// Não altera o PickItemsScript: só lê os seus campos públicos.
/// </summary>
public class TargetObjectPickupDetector : MonoBehaviour
{
    // Todas as partes atualmente na cena
    public static readonly List<TargetObjectPickupDetector> All = new List<TargetObjectPickupDetector>();

    // Disparado quando uma peça aparece a meio do jogo (por exemplo, ao desmembrar)
    public static event System.Action<TargetObjectPickupDetector> OnPartEnabled;

    [Tooltip("Opcional. Se vazio, usa o PickItemsScript do detectivePlayer do RoundManager.")]
    [SerializeField] private PickItemsScript detectivePickup;

    public bool Found { get; private set; }

    private StarterAssetsInputs detectiveInputs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);

        // Ignora as peças que já existem quando a cena carrega
        if (Time.timeSinceLevelLoad > 1f)
            OnPartEnabled?.Invoke(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private bool ResolveDetective()
    {
        if (detectivePickup == null && RoundManager.Instance != null &&
            RoundManager.Instance.detectivePlayer != null)
        {
            detectivePickup = RoundManager.Instance.detectivePlayer
                .GetComponentInChildren<PickItemsScript>(true);
        }

        if (detectivePickup == null) return false;

        if (detectiveInputs == null)
            detectiveInputs = detectivePickup.GetComponent<StarterAssetsInputs>();

        return detectiveInputs != null;
    }

    private void Update()
    {
        if (Found) return;
        if (RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.DetectivePhase) return;
        if (!ResolveDetective()) return;

        if (!detectiveInputs.enabled || !detectiveInputs.use) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));

        if (Physics.Raycast(ray, out RaycastHit hit,
                            detectivePickup.pickupRange, detectivePickup.interactLayer))
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                Found = true;

                if (BodyPartTracker.Instance != null)
                    BodyPartTracker.Instance.CheckAllFound();
                else
                    RoundManager.Instance.DetectiveFoundObject(); // sem tracker: 1 parte basta
            }
        }
    }
}*/


