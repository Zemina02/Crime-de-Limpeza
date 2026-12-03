
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Acrescentado sozinho às peças desmembradas (TargetObjectPickupDetector) e ao corpo junto
/// (TorsoConsolidator). Evita que as peças rebolem, nasçam dentro do corpo, atravessem objetos
/// e fiquem presas neles.
///
/// NÃO mexe na forma como a peça é levada: não altera massa, não torna nada cinemático e
/// NUNCA adormece a peça.
///
/// IMPEDIR QUE ATRAVESSE (a cada passo da física, sem temporizadores):
///  - Testa a forma real dos colliders da peça (Box/Sphere/Capsule, encolhidos) contra tudo o que
///    a rodeia. Funciona com Mesh Collider SEM Convex (móveis, portas, paredes).
///  - Se a peça já entrou fundo em alguma coisa, volta NESSE MESMO PASSO ao último sítio onde estava
///    livre. Se esse sítio deixou de servir (o objeto avançou para cima dela), é empurrada para fora.
///  - Deteção contínua de colisões desde o início (não salta objetos finos, nem se for atirada).
/// </summary>
public class PartRestSettings : MonoBehaviour
{
    [Header("Impedir que atravesse objetos")]
    [SerializeField] private bool preventPenetration = true;
    [Tooltip("Sobreposição (m) a partir da qual a peça volta atrás. Testado em CADA passo da física.")]
    [SerializeField] private float penetrationTolerance = 0.02f;
    [Tooltip("Escreve na Console quando a peça é impedida de atravessar um objeto")]
    [SerializeField] private bool debugLog = false;

    [Header("Ao nascer: sair de dentro do corpo")]
    [SerializeField] private bool separateOnSpawn = true;
    [Tooltip("Folga (m) deixada entre a peça e o que estava a sobrepor")]
    [SerializeField] private float separationMargin = 0.02f;
    [SerializeField] private int separationIterations = 12;
    [Tooltip("Distância máxima (m) que a peça é empurrada de cada vez")]
    [SerializeField] private float maxPushPerIteration = 0.35f;

    [Header("Repouso (evita rebolar)")]
    [SerializeField] private float restLinearDamping = 0.05f;
    [SerializeField] private float restAngularDamping = 4f;
    [SerializeField] private float restMaxAngularVelocity = 6f;
    [Tooltip("Velocidade máxima com que a física afasta objetos sobrepostos")]
    [SerializeField] private float maxDepenetrationVelocity = 4f;
    [Tooltip("Iterações do solver: mais alto = a peça atravessa menos os objetos")]
    [SerializeField] private int solverIterations = 12;
    [Range(0f, 2f)]
    [Tooltip("Atrito (só se o collider não tiver já um Physic Material)")]
    [SerializeField] private float friction = 0.9f;

    [Header("Ao largar")]
    [Tooltip("Velocidade máxima (m/s) com que a peça pode sair da mão. Alto = dá para atirar.")]
    [SerializeField] private float releaseMaxSpeed = 15f;
    [Tooltip("Abaixo desta velocidade (m/s) a peça foi só pousada: anula-se a rotação para não rebolar. Acima, foi atirada e roda livremente.")]
    [SerializeField] private float putDownSpeed = 3f;

    private static PhysicsMaterial restMaterial;
    private static readonly Collider[] overlapBuffer = new Collider[64];
    private static readonly Collider[] queryBuffer = new Collider[64];

    private Rigidbody[] bodies;
    private Collider[] colliders;
    private Vector3[] safePos;
    private Quaternion[] safeRot;
    private bool hasSafe;
    private bool wasHeld;

    private void Awake()
    {
        // Awake: as definições têm de estar aplicadas antes do primeiro passo da física
        Refresh();

        if (Time.timeSinceLevelLoad > 1f)
            StartCoroutine(SpawnRoutine());
    }

    /// <summary>Volta a procurar os Rigidbody e Collider (usado pelo LimbRagdoll).</summary>
    public void Refresh()
    {
        bodies = GetComponentsInChildren<Rigidbody>(true);
        colliders = GetComponentsInChildren<Collider>(true);
        hasSafe = false;

        foreach (Rigidbody rb in bodies)
        {
            if (rb == null || rb.isKinematic) continue;

            rb.linearDamping = Mathf.Max(rb.linearDamping, restLinearDamping);
            rb.angularDamping = Mathf.Max(rb.angularDamping, restAngularDamping);
            rb.maxAngularVelocity = Mathf.Min(rb.maxAngularVelocity, restMaxAngularVelocity);
            rb.maxDepenetrationVelocity = maxDepenetrationVelocity;
            rb.solverIterations = Mathf.Max(rb.solverIterations, solverIterations);
            rb.solverVelocityIterations = Mathf.Max(rb.solverVelocityIterations, 4);

            // Deteção contínua desde o início: não atravessa objetos finos, mesmo se for atirada
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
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

    private static bool Usable(Collider c)
    {
        return c != null && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy;
    }

    // ---------------- AO NASCER ----------------

    private IEnumerator SpawnRoutine()
    {
        yield return null; // dá tempo a outros scripts (ex.: LimbRagdoll) de criarem os colliders

        colliders = GetComponentsInChildren<Collider>(true);

        if (separateOnSpawn)
            SeparateFromOthers();
    }

    // ---------------- IMPEDIR QUE ATRAVESSE ----------------

    private void FixedUpdate()
    {
        if (!preventPenetration || bodies == null || bodies.Length == 0) return;

        if (!IsPenetrating())
        {
            StoreSafePose(); // este é um sítio livre: guarda-o
            return;
        }

        // Entrou fundo em alguma coisa: volta já ao último sítio livre
        if (hasSafe)
        {
            RewindToSafePose();
            if (debugLog)
                Debug.Log("PartRestSettings: '" + name + "' ia atravessar um objeto. Voltou ao último sítio livre.", this);
        }
        else
        {
            SeparateFromOthers(); // nunca esteve livre (nasceu dentro de algo)
        }

        // Se o sítio antigo também ficou ocupado (o objeto avançou para cima da peça), empurra-a para fora
        if (IsPenetrating())
            SeparateFromOthers();
    }

    // Só reage a obstáculos que não são outras peças (essas resolvem-se entre si pela física)
    private static bool ShouldReactTo(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb != null && !rb.isKinematic && rb.GetComponentInParent<PartRestSettings>() != null)
            return false;

        return true;
    }

    // True se algum collider da peça está mais fundo do que 'penetrationTolerance' dentro de outro
    private bool IsPenetrating()
    {
        foreach (Collider mine in colliders)
        {
            if (!Usable(mine)) continue;

            int n = ShapeQuery.OverlapShrunk(mine, penetrationTolerance, queryBuffer);

            for (int i = 0; i < n; i++)
            {
                Collider other = queryBuffer[i];

                if (other == null || !other.enabled || other is CharacterController) continue;
                if (other.transform.IsChildOf(transform)) continue; // a própria peça
                if (!ShouldReactTo(other)) continue;

                return true;
            }
        }

        return false;
    }

    private void StoreSafePose()
    {
        if (safePos == null || safePos.Length != bodies.Length)
        {
            safePos = new Vector3[bodies.Length];
            safeRot = new Quaternion[bodies.Length];
        }

        for (int i = 0; i < bodies.Length; i++)
        {
            Rigidbody rb = bodies[i];
            if (rb == null) continue;

            safePos[i] = rb.position;
            safeRot[i] = rb.rotation;
        }

        hasSafe = true;
    }

    private void RewindToSafePose()
    {
        for (int i = 0; i < bodies.Length; i++)
        {
            Rigidbody rb = bodies[i];
            if (rb == null || rb.isKinematic || !rb.gameObject.activeInHierarchy) continue;

            rb.position = safePos[i];
            rb.rotation = safeRot[i];
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        Physics.SyncTransforms();
    }

    // Soma das translações necessárias para a peça sair de tudo o que sobrepõe
    private bool ComputePush(out Vector3 push)
    {
        push = Vector3.zero;
        int overlaps = 0;

        if (colliders == null) return false;

        foreach (Collider mine in colliders)
        {
            if (!Usable(mine)) continue;

            // ComputePenetration: a peça (Box, Sphere, Capsule ou Mesh convexo) tem de ser a primeira
            if (mine is MeshCollider mc && !mc.convex) continue;

            Bounds b = mine.bounds;
            int n = Physics.OverlapBoxNonAlloc(b.center, b.extents + Vector3.one * 0.02f, overlapBuffer,
                                               Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < n; i++)
            {
                Collider other = overlapBuffer[i];

                if (other == null || other.isTrigger || !other.enabled) continue;
                if (other is CharacterController) continue;
                if (other.transform.IsChildOf(transform)) continue;

                if (Physics.ComputePenetration(mine, mine.transform.position, mine.transform.rotation,
                                               other, other.transform.position, other.transform.rotation,
                                               out Vector3 dir, out float dist))
                {
                    push += dir * (dist + separationMargin);
                    overlaps++;
                }
            }
        }

        return overlaps > 0;
    }

    /// <summary>
    /// Empurra a peça (movendo o objeto raiz) para fora de tudo o que ela sobrepõe.
    /// Repete até deixar de haver sobreposição.
    /// </summary>
    public void SeparateFromOthers()
    {
        for (int it = 0; it < separationIterations; it++)
        {
            if (!ComputePush(out Vector3 push) || push.sqrMagnitude < 1e-6f)
                break;

            transform.position += Vector3.ClampMagnitude(push, maxPushPerIteration);
            Physics.SyncTransforms();
        }
    }

    // ---------------- AO LARGAR ----------------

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

    // Ao largar: se foi só pousada, sem rotação; se foi atirada, mantém a velocidade
    private void OnReleased()
    {
        foreach (Rigidbody rb in bodies)
        {
            if (rb == null || rb.isKinematic) continue;

            Vector3 v = rb.linearVelocity;

            if (v.magnitude < putDownSpeed)
                rb.angularVelocity = Vector3.zero;

            if (v.magnitude > releaseMaxSpeed)
                rb.linearVelocity = v.normalized * releaseMaxSpeed;
        }
    }
}