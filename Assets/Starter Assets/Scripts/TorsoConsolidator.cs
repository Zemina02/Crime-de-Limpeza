using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;

/// <summary>
/// Põe este script no objeto RAIZ do corpo (personagemPra), junto do DetectiveWinTarget.
///
/// PROBLEMA: o corpo é feito de vários ossos com Rigidbody ligados por joints. Quando só sobra o
/// tronco, ao levá-lo com o PickItemsScript os ossos puxam uns pelos outros e ele abana e roda.
/// As partes soltas têm UM só Rigidbody e por isso estão bem.
///
/// SOLUÇÃO: quando só sobra o tronco (todas as outras partes cortadas), este script junta o que
/// resta do corpo num ÚNICO corpo rígido: apaga as joints e os Rigidbody dos ossos e cria um
/// objeto "BodyCore" NO CENTRO do corpo, com um só Rigidbody, para onde passam todos os filhos.
/// (O Rigidbody tem de estar no centro: o PickItemsScript puxa a posição do Rigidbody para a mira,
/// e se estivesse na raiz, longe do corpo, o corpo ficava afastado do centro do ecrã.)
///
/// Só acontece uma vez e só nesse momento; antes disso o corpo não é tocado.
/// Para corpo + algumas partes por cortar, baixa 'Parts When Alone'.
/// </summary>
public class TorsoConsolidator : MonoBehaviour
{
    [Header("Quando juntar")]
    [Tooltip("Quantas partes desmembradas têm de existir para juntar o corpo. Cabeça + 2 braços + 2 pernas = 5 (só sobra o tronco). " +
             "Com 4, junta quando falta cortar uma parte; com 0, o corpo fica sempre rígido.")]
    [SerializeField] private int partsWhenAlone = 5;
    [Tooltip("Segundos de espera depois de a última parte ser cortada")]
    [SerializeField] private float delayAfterLastCut = 0.5f;

    [Header("O corpo rígido")]
    [Tooltip("Massa do corpo depois de juntar (kg). Baixo = a mola do PickItemsScript segura sem abanar.")]
    [SerializeField] private float mass = 3f;
    [SerializeField] private float linearDamping = 0.3f;
    [SerializeField] private float angularDamping = 4f;

    [Header("Depuração")]
    [SerializeField] private bool debugLog = true;

    private NetworkBodyDismember body;
    private bool done;
    private float aloneSince = -1f;

    private void Update()
    {
        // Só o servidor junta o corpo; os clientes recebem a pose pelo NetworkRagdollSync
        if (done || !NetworkServer.active) return;

        if (CutCount() < partsWhenAlone)
        {
            aloneSince = -1f;
            return;
        }

        if (aloneSince < 0f) aloneSince = Time.time;
        if (Time.time - aloneSince < delayAfterLastCut) return;

        done = true;
        StartCoroutine(Consolidate());
    }

    // Conta só os cortes: o tronco (6.ª parte) pode ter o seu TargetObjectPickupDetector sem contar
    private int CutCount()
    {
        if (body == null) body = GetComponent<NetworkBodyDismember>();
        if (body == null) return 0;

        int count = 0;
        foreach (bool cut in body.isPartCut)
            if (cut) count++;
        return count;
    }

    private IEnumerator Consolidate()
    {
        if (transform.Find("BodyCore") != null || GetComponent<Rigidbody>() != null)
        {
            if (debugLog) Debug.Log("TorsoConsolidator: o corpo já está junto, não faço nada.", this);
            yield break;
        }

        Rigidbody[] rbs = GetComponentsInChildren<Rigidbody>(false); // só os ossos ativos
        Joint[] joints = GetComponentsInChildren<Joint>(false);

        if (debugLog)
            Debug.Log("TorsoConsolidator: a juntar o corpo (" + rbs.Length + " ossos, " + joints.Length +
                      " joints, " + CutCount() + " partes cortadas).", this);

        // 1) Congela os ossos onde estão e apaga as joints
        foreach (Rigidbody rb in rbs)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        foreach (Joint j in joints)
            if (j != null) Destroy(j);

        yield return null;

        // 2) Apaga os Rigidbody dos ossos (os colliders ficam)
        foreach (Rigidbody rb in rbs)
            if (rb != null) Destroy(rb);

        yield return null;

        // Um Rigidbody dinâmico não pode ter Mesh Collider sem Convex
        foreach (MeshCollider mc in GetComponentsInChildren<MeshCollider>(false))
        {
            if (!mc.convex)
            {
                mc.convex = true;
                if (debugLog) Debug.Log("TorsoConsolidator: pus Convex no Mesh Collider '" + mc.name + "'.", mc);
            }
        }

        // 3) Centro do que resta do corpo (união dos colliders ativos)
        Bounds bounds = default;
        bool has = false;

        foreach (Collider c in GetComponentsInChildren<Collider>(false))
        {
            if (!c.enabled || c.isTrigger) continue;

            if (!has) { bounds = c.bounds; has = true; }
            else bounds.Encapsulate(c.bounds);
        }

        Vector3 center = has ? bounds.center : transform.position;

        // 4) BodyCore no centro, para onde passam todos os filhos (mantêm a posição no mundo)
        GameObject coreGo = new GameObject("BodyCore");
        Transform core = coreGo.transform;
        core.SetParent(transform, false);
        core.SetPositionAndRotation(center, transform.rotation);

        var kids = new List<Transform>();
        foreach (Transform t in transform)
            if (t != core) kids.Add(t);

        foreach (Transform t in kids)
            t.SetParent(core, true);

        // 5) Um só Rigidbody, no centro
        Rigidbody root = coreGo.AddComponent<Rigidbody>();
        root.mass = mass;
        root.linearDamping = linearDamping;
        root.angularDamping = angularDamping;
        root.useGravity = true;
        root.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Amortecimento, atrito, e anular a rotação ao largar (igual às outras partes)
        if (coreGo.GetComponent<PartRestSettings>() == null)
            coreGo.AddComponent<PartRestSettings>();

        if (debugLog)
            Debug.Log("TorsoConsolidator: pronto. O corpo é agora um único Rigidbody em 'BodyCore' (massa " + mass +
                      " kg, " + kids.Count + " filhos movidos).", this);
    }
}


/*using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Põe este script no objeto RAIZ do corpo (personagemPra), junto do DetectiveWinTarget.
///
/// PROBLEMA: o corpo é feito de vários ossos com Rigidbody ligados por joints. Quando só sobra o
/// tronco, ao levá-lo com o PickItemsScript os ossos puxam uns pelos outros e ele abana e roda.
/// As partes soltas têm UM só Rigidbody e por isso estão bem.
///
/// SOLUÇÃO: quando só sobra o tronco (todas as outras partes cortadas), este script junta o que
/// resta do corpo num ÚNICO corpo rígido: apaga as joints e os Rigidbody dos ossos e cria um
/// objeto "BodyCore" NO CENTRO do corpo, com um só Rigidbody, para onde passam todos os filhos.
/// (O Rigidbody tem de estar no centro: o PickItemsScript puxa a posição do Rigidbody para a mira,
/// e se estivesse na raiz, longe do corpo, o corpo ficava afastado do centro do ecrã.)
///
/// Só acontece uma vez e só nesse momento; antes disso o corpo não é tocado.
/// Para corpo + algumas partes por cortar, baixa 'Parts When Alone'.
/// </summary>
public class TorsoConsolidator : MonoBehaviour
{
    [Header("Quando juntar")]
    [Tooltip("Quantas partes desmembradas têm de existir para juntar o corpo. Cabeça + 2 braços + 2 pernas = 5 (só sobra o tronco). " +
             "Com 4, junta quando falta cortar uma parte; com 0, o corpo fica sempre rígido.")]
    [SerializeField] private int partsWhenAlone = 5;
    [Tooltip("Segundos de espera depois de a última parte ser cortada")]
    [SerializeField] private float delayAfterLastCut = 0.5f;

    [Header("O corpo rígido")]
    [Tooltip("Massa do corpo depois de juntar (kg). Baixo = a mola do PickItemsScript segura sem abanar.")]
    [SerializeField] private float mass = 3f;
    [SerializeField] private float linearDamping = 0.3f;
    [SerializeField] private float angularDamping = 4f;

    [Header("Depuração")]
    [SerializeField] private bool debugLog = true;

    private bool done;
    private float aloneSince = -1f;

    private void Update()
    {
        if (done) return;

        if (TargetObjectPickupDetector.All.Count < partsWhenAlone)
        {
            aloneSince = -1f;
            return;
        }

        if (aloneSince < 0f) aloneSince = Time.time;
        if (Time.time - aloneSince < delayAfterLastCut) return;

        done = true;
        StartCoroutine(Consolidate());
    }

    private IEnumerator Consolidate()
    {
        if (transform.Find("BodyCore") != null || GetComponent<Rigidbody>() != null)
        {
            if (debugLog) Debug.Log("TorsoConsolidator: o corpo já está junto, não faço nada.", this);
            yield break;
        }

        Rigidbody[] rbs = GetComponentsInChildren<Rigidbody>(false); // só os ossos ativos
        Joint[] joints = GetComponentsInChildren<Joint>(false);

        if (debugLog)
            Debug.Log("TorsoConsolidator: a juntar o corpo (" + rbs.Length + " ossos, " + joints.Length +
                      " joints, " + TargetObjectPickupDetector.All.Count + " partes cortadas).", this);

        // 1) Congela os ossos onde estão e apaga as joints
        foreach (Rigidbody rb in rbs)
        {
            if (rb == null) continue;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        foreach (Joint j in joints)
            if (j != null) Destroy(j);

        yield return null;

        // 2) Apaga os Rigidbody dos ossos (os colliders ficam)
        foreach (Rigidbody rb in rbs)
            if (rb != null) Destroy(rb);

        yield return null;

        // Um Rigidbody dinâmico não pode ter Mesh Collider sem Convex
        foreach (MeshCollider mc in GetComponentsInChildren<MeshCollider>(false))
        {
            if (!mc.convex)
            {
                mc.convex = true;
                if (debugLog) Debug.Log("TorsoConsolidator: pus Convex no Mesh Collider '" + mc.name + "'.", mc);
            }
        }

        // 3) Centro do que resta do corpo (união dos colliders ativos)
        Bounds bounds = default;
        bool has = false;

        foreach (Collider c in GetComponentsInChildren<Collider>(false))
        {
            if (!c.enabled || c.isTrigger) continue;

            if (!has) { bounds = c.bounds; has = true; }
            else bounds.Encapsulate(c.bounds);
        }

        Vector3 center = has ? bounds.center : transform.position;

        // 4) BodyCore no centro, para onde passam todos os filhos (mantêm a posição no mundo)
        GameObject coreGo = new GameObject("BodyCore");
        Transform core = coreGo.transform;
        core.SetParent(transform, false);
        core.SetPositionAndRotation(center, transform.rotation);

        var kids = new List<Transform>();
        foreach (Transform t in transform)
            if (t != core) kids.Add(t);

        foreach (Transform t in kids)
            t.SetParent(core, true);

        // 5) Um só Rigidbody, no centro
        Rigidbody root = coreGo.AddComponent<Rigidbody>();
        root.mass = mass;
        root.linearDamping = linearDamping;
        root.angularDamping = angularDamping;
        root.useGravity = true;
        root.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Amortecimento, atrito, e anular a rotação ao largar (igual às outras partes)
        if (coreGo.GetComponent<PartRestSettings>() == null)
            coreGo.AddComponent<PartRestSettings>();

        if (debugLog)
            Debug.Log("TorsoConsolidator: pronto. O corpo é agora um único Rigidbody em 'BodyCore' (massa " + mass +
                      " kg, " + kids.Count + " filhos movidos).", this);
    }
}*/