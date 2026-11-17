using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Acrescentado sozinho às peças desmembradas (TargetObjectPickupDetector). Evita que rebolem.
///
/// NÃO mexe na forma como a peça é levada: não altera massa, não torna nada cinemático e
/// NUNCA adormece a peça (era isso que a podia deixar suspensa no ar depois de largar).
///
///  - Amortecimento linear/angular e limite da rotação.
///  - Limite da velocidade com que a física afasta objetos sobrepostos (a peça não é "cuspida"
///    ao nascer dentro do corpo ou do chão).
///  - Atrito alto (só em colliders sem Physic Material).
///  - Ao nascer, ignora as colisões com o corpo durante um instante.
///  - Ao ser largada, anula a rotação e limita a velocidade de saída da mão.
/// </summary>
public class PartRestSettings : MonoBehaviour
{
    [Header("Repouso (evita rebolar)")]
    [SerializeField] private float restLinearDamping = 0.3f;
    [SerializeField] private float restAngularDamping = 4f;
    [SerializeField] private float restMaxAngularVelocity = 6f;
    [Tooltip("Velocidade máxima com que a física afasta objetos sobrepostos")]
    [SerializeField] private float maxDepenetrationVelocity = 1.5f;
    [Range(0f, 2f)]
    [Tooltip("Atrito (só se o collider não tiver já um Physic Material)")]
    [SerializeField] private float friction = 0.9f;
    [Tooltip("Segundos em que uma peça acabada de cortar ignora as colisões com o corpo (0 = desligado)")]
    [SerializeField] private float spawnIgnoreBodySeconds = 0.8f;

    [Header("Ao largar")]
    [Tooltip("Velocidade máxima (m/s) com que a peça sai da mão")]
    [SerializeField] private float releaseMaxSpeed = 2f;

    private static PhysicsMaterial restMaterial;

    private Rigidbody[] bodies;
    private Collider[] colliders;
    private bool wasHeld;

    private void Awake()
    {
        // Awake: as definições têm de estar aplicadas antes do primeiro passo da física
        Refresh();

        if (Time.timeSinceLevelLoad > 1f && spawnIgnoreBodySeconds > 0f)
            StartCoroutine(IgnoreBodyBriefly());
    }

    /// <summary>Volta a procurar os Rigidbody e Collider (usado pelo BendableLimb).</summary>
    public void Refresh()
    {
        bodies = GetComponentsInChildren<Rigidbody>(true);
        colliders = GetComponentsInChildren<Collider>(true);

        foreach (Rigidbody rb in bodies)
        {
            if (rb == null || rb.isKinematic) continue;

            rb.linearDamping = Mathf.Max(rb.linearDamping, restLinearDamping);
            rb.angularDamping = Mathf.Max(rb.angularDamping, restAngularDamping);
            rb.maxAngularVelocity = Mathf.Min(rb.maxAngularVelocity, restMaxAngularVelocity);
            rb.maxDepenetrationVelocity = maxDepenetrationVelocity;
        }

        foreach (Collider col in colliders)
        {
            if (col == null || col.isTrigger || col.sharedMaterial != null) continue;
            col.sharedMaterial = GetRestMaterial();
        }
    }

    private PhysicsMaterial GetRestMaterial()
    {
        if (restMaterial == null)
        {
            restMaterial = new PhysicsMaterial("PartRest")
            {
                dynamicFriction = friction,
                staticFriction = friction + 0.1f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Maximum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }
        return restMaterial;
    }

    private IEnumerator IgnoreBodyBriefly()
    {
        yield return null; // dá tempo a outros scripts (ex.: BendableLimb) de criarem os colliders

        DetectiveWinTarget body = FindFirstObjectByType<DetectiveWinTarget>();
        if (body == null || transform.IsChildOf(body.transform)) yield break; // não é uma peça solta

        Collider[] bodyCols = body.GetComponentsInChildren<Collider>(true);
        var pairs = new List<KeyValuePair<Collider, Collider>>();

        foreach (Collider a in colliders)
        {
            if (a == null || a.isTrigger || !a.enabled || !a.gameObject.activeInHierarchy) continue;

            foreach (Collider b in bodyCols)
            {
                if (b == null || b.isTrigger || !b.enabled || !b.gameObject.activeInHierarchy) continue;

                Physics.IgnoreCollision(a, b, true);
                pairs.Add(new KeyValuePair<Collider, Collider>(a, b));
            }
        }

        yield return new WaitForSeconds(spawnIgnoreBodySeconds);

        foreach (var p in pairs)
        {
            if (p.Key != null && p.Value != null)
                Physics.IgnoreCollision(p.Key, p.Value, false);
        }
    }

    private void Update()
    {
        if (bodies == null) return;

        bool held = false;
        foreach (Rigidbody rb in bodies)
        {
            if (rb != null && CarryDetector.IsHeld(rb))
            {
                held = true;
                break;
            }
        }

        if (wasHeld && !held)
            OnReleased();

        wasHeld = held;
    }

    // Ao largar: sem rotação e sem sair disparada da mão
    private void OnReleased()
    {
        foreach (Rigidbody rb in bodies)
        {
            if (rb == null || rb.isKinematic) continue;

            rb.angularVelocity = Vector3.zero;

            Vector3 v = rb.linearVelocity;
            if (v.magnitude > releaseMaxSpeed)
                rb.linearVelocity = v.normalized * releaseMaxSpeed;
        }
    }
}