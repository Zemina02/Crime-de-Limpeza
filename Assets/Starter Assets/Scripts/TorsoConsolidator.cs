using System.Collections;
using UnityEngine;

/// <summary>
/// Põe este script no objeto RAIZ do corpo (personagemPra), junto do DetectiveWinTarget.
///
/// PROBLEMA: o corpo é feito de vários ossos com Rigidbody ligados por joints. Quando só sobra o
/// tronco, ao levá-lo com o PickItemsScript os ossos puxam uns pelos outros e ele abana e roda.
/// As partes soltas têm UM só Rigidbody e por isso estão bem.
///
/// SOLUÇÃO: quando só sobra o tronco (todas as outras partes cortadas), este script junta o que
/// resta do corpo num ÚNICO corpo rígido: apaga as joints e os Rigidbody dos ossos e põe um
/// Rigidbody na raiz. Todos os colliders passam a fazer parte dele. Fica a comportar-se como
/// as outras partes. Só acontece uma vez e só nesse momento; antes disso o corpo não é tocado.
///
/// Para usar com o corpo + algumas partes ainda por cortar, baixa 'Parts When Alone'.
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
        if (GetComponent<Rigidbody>() != null)
        {
            if (debugLog) Debug.Log("TorsoConsolidator: a raiz já tem um Rigidbody, não faço nada.", this);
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

        // 3) Um só Rigidbody na raiz: todos os colliders passam a fazer parte dele
        Rigidbody root = gameObject.AddComponent<Rigidbody>();
        root.mass = mass;
        root.linearDamping = linearDamping;
        root.angularDamping = angularDamping;
        root.useGravity = true;
        root.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Amortecimento, atrito, e anular a rotação ao largar (igual às outras partes)
        if (GetComponent<PartRestSettings>() == null)
            gameObject.AddComponent<PartRestSettings>();

        if (debugLog)
            Debug.Log("TorsoConsolidator: pronto. O corpo é agora um único Rigidbody (massa " + mass + " kg).", this);
    }
}