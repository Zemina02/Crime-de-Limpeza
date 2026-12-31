using System.Collections.Generic;
using UnityEngine;
using Mirror;

/// <summary>
/// Põe este script no objeto RAIZ do prefab de um braço ou de uma perna (DL_arm, DR_arm, DL_leg, DR_leg).
/// Serve para peças que já têm um SkinnedMeshRenderer com esqueleto.
///
/// Usa o esqueleto da própria peça para fazer um RAGDOLL NO COTOVELO / JOELHO:
///  - encontra sozinho a cadeia de ossos (ombro/anca -> cotovelo/joelho -> mão/pé);
///  - o segmento de cima fica no Rigidbody da raiz; o osso do cotovelo/joelho ganha outro Rigidbody;
///  - os dois são ligados por uma dobradiça (HingeJoint) com limites;
///  - cada segmento ganha um Capsule Collider.
/// Assim, quando a peça bate num móvel, ou é agarrada por uma ponta, o resto dobra e balança.
///
/// Também corrige a posição e a orientação com que a peça nasce (Make Upright, Align Top To Spawn Point)
/// e põe o Rigidbody principal no CENTRO do membro (objeto "LimbCore"), para que, ao agarrar a peça,
/// ela fique centrada na mira.
/// Não altera o prefab guardado no projeto: tudo é feito em runtime.
/// </summary>
public class LimbRagdoll : MonoBehaviour
{
    public enum AxisChoice { Auto, X, Y, Z }

    [Header("Esqueleto (automático)")]
    [SerializeField] private SkinnedMeshRenderer skin;
    [Tooltip("Osso de cima (ombro/anca). Vazio = automático.")]
    [SerializeField] private Transform topBone;
    [Tooltip("Osso do cotovelo/joelho (o osso do ANTEBRAÇO / CANELA). Vazio = automático.")]
    [SerializeField] private Transform jointBone;
    [Tooltip("Onde fica a articulação ao longo do membro (só no modo automático)")]
    [Range(0.2f, 0.8f)]
    [SerializeField] private float jointFraction = 0.5f;

    [Header("Ao nascer")]
    [Tooltip("Roda a peça 180° se a ponta (pé/mão) nascer mais alta do que o início (anca/ombro)")]
    [SerializeField] private bool makeUpright = true;
    [Tooltip("Rotação extra, em torno do ponto onde a peça nasce (eixos do mundo). Ex.: 0,180,0 se nascer virada para o lado contrário.")]
    [SerializeField] private Vector3 extraSpawnEuler = Vector3.zero;
    [Tooltip("Põe o osso de cima (anca/ombro) exatamente no ponto onde a peça nasce. LIGA NAS PERNAS: assim a perna nasce a pender da anca, e não a meio do tronco.")]
    [SerializeField] private bool alignTopToSpawnPoint = false;
    [Tooltip("Desvio final da posição (eixos do mundo, em metros). Ex.: 0,-0.2,0 para a peça nascer mais baixo.")]
    [SerializeField] private Vector3 spawnOffset = Vector3.zero;

    [Header("Articulação (cotovelo / joelho)")]
    [Tooltip("Eixo da dobradiça, nos eixos do osso. Auto = estima a partir da pose da peça.")]
    [SerializeField] private AxisChoice hingeAxis = AxisChoice.Auto;
    [SerializeField] private bool invertAxis = false;
    [Tooltip("Ângulos limite. Por defeito dobra para os dois lados; depois podes limitar (ex.: 0 a 140).")]
    [SerializeField] private float minAngle = -140f;
    [SerializeField] private float maxAngle = 140f;
    [Tooltip("Amortecimento: mais alto = dobra mais devagar e balança menos")]
    [SerializeField] private float jointDamper = 1f;
    [Tooltip("Fração da massa que fica no segmento de baixo")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float lowerMassFraction = 0.5f;

    [Header("Colliders")]
    [Tooltip("Raio dos segmentos, como fração do comprimento do membro")]
    [Range(0.03f, 0.2f)]
    [SerializeField] private float radiusFraction = 0.09f;

    [Header("Depuração")]
    [Tooltip("Escreve na Console o que foi criado (ou porque falhou)")]
    [SerializeField] private bool debugLog = true;

    private void Awake()
    {
        Build();
    }

    private void Build()
    {
        if (skin == null)
            skin = GetComponentInChildren<SkinnedMeshRenderer>(true);

        if (skin == null || skin.bones == null || skin.bones.Length == 0)
        {
            Debug.LogError("LimbRagdoll: '" + name + "' não tem um SkinnedMeshRenderer com ossos. " +
                           "Este script é para peças com esqueleto.", this);
            return;
        }

        // Um Animator voltaria a pôr os ossos na pose original a cada frame
        foreach (Animator a in GetComponentsInChildren<Animator>(true))
            a.enabled = false;

        skin.updateWhenOffscreen = true;

        // ----- 1) Ossos -----
        if (!ResolveBones(out Transform top, out Transform joint, out Transform end, out List<Transform> chain))
            return;

        // ----- 2) Orientação e posição ao nascer -----
        Vector3 spawnPoint = transform.position; // onde o Dismebrar pôs a peça (o osso cortado)

        bool flipped = false;
        if (makeUpright)
        {
            Vector3 dir = end.position - top.position;
            if (dir.sqrMagnitude > 1e-8f && dir.normalized.y > 0.3f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, dir.normalized);
                if (axis.sqrMagnitude < 1e-4f) axis = transform.right;
                RotateAroundPoint(spawnPoint, Quaternion.AngleAxis(180f, axis.normalized));
                flipped = true;
            }
        }

        if (extraSpawnEuler != Vector3.zero)
            RotateAroundPoint(spawnPoint, Quaternion.Euler(extraSpawnEuler));

        if (alignTopToSpawnPoint)
            transform.position += spawnPoint - top.position;

        transform.position += spawnOffset;

        Physics.SyncTransforms();

        Vector3 pTop = top.position;
        Vector3 pJoint = joint.position;
        Vector3 pEnd = end.position;

        // ----- 3) Rigidbody principal no CENTRO do membro -----
        // O PickItemsScript puxa a posição do Rigidbody para o centro da mira. Se o Rigidbody
        // estiver na raiz (longe do centro da peça), a peça fica descentrada.
        Rigidbody oldRb = GetComponent<Rigidbody>();
        float total = oldRb != null ? oldRb.mass : 1f;
        float linDamp = oldRb != null ? oldRb.linearDamping : 0f;
        float angDamp = oldRb != null ? oldRb.angularDamping : 0.05f;
        CollisionDetectionMode detection = oldRb != null ? oldRb.collisionDetectionMode : CollisionDetectionMode.Discrete;
        RigidbodyInterpolation interpolation = oldRb != null ? oldRb.interpolation : RigidbodyInterpolation.None;

        if (oldRb != null) Destroy(oldRb);

        // Os colliders antigos são apagados: vamos criar um Capsule por segmento
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            Destroy(c);

        GameObject coreGo = new GameObject("LimbCore");
        coreGo.layer = gameObject.layer;
        Transform core = coreGo.transform;
        core.SetParent(transform, false);
        core.SetPositionAndRotation((pTop + pEnd) * 0.5f, transform.rotation);

        var kids = new List<Transform>();
        foreach (Transform t in transform)
            if (t != core) kids.Add(t);
        foreach (Transform t in kids)
            t.SetParent(core, true);

        Rigidbody coreRb = coreGo.AddComponent<Rigidbody>();
        coreRb.mass = total * (1f - lowerMassFraction);
        coreRb.linearDamping = linDamp;
        coreRb.angularDamping = angDamp;
        coreRb.collisionDetectionMode = detection;
        coreRb.interpolation = interpolation;

        Rigidbody lowerRb = joint.GetComponent<Rigidbody>();
        if (lowerRb == null) lowerRb = joint.gameObject.AddComponent<Rigidbody>();
        lowerRb.mass = total * lowerMassFraction;
        lowerRb.linearDamping = linDamp;
        lowerRb.angularDamping = angDamp;
        lowerRb.collisionDetectionMode = detection;
        lowerRb.interpolation = interpolation;

        // ----- 4) Colliders (um Capsule por segmento) -----
        float length = Mathf.Max(0.01f, (pEnd - pTop).magnitude);
        float radius = length * radiusFraction;

        Vector3 A = (pEnd - pTop).normalized;
        ProjectBounds(skin.bounds, pTop, A, out float minAlong, out float maxAlong);

        float startExtra = Mathf.Clamp(-minAlong, 0f, 0.25f * length);
        float endExtra = Mathf.Clamp(maxAlong - length, 0f, 0.9f * length);

        AddCapsule(top, pTop - A * startExtra, pJoint, radius);
        AddCapsule(joint, pJoint, pEnd + A * endExtra, radius);

        // ----- 5) Dobradiça -----
        HingeJoint hinge = joint.gameObject.AddComponent<HingeJoint>();
        hinge.autoConfigureConnectedAnchor = false;
        hinge.anchor = Vector3.zero; // a origem do osso é o cotovelo / joelho
        hinge.connectedAnchor = core.InverseTransformPoint(pJoint);
        hinge.connectedBody = coreRb;

        Vector3 axisLocal = ResolveHingeAxis(joint, pTop, pJoint, pEnd);
        hinge.axis = axisLocal;

        hinge.useLimits = true;
        hinge.limits = new JointLimits { min = minAngle, max = maxAngle };

        if (jointDamper > 0f)
        {
            hinge.useSpring = true;
            hinge.spring = new JointSpring { spring = 0f, damper = jointDamper, targetPosition = 0f };
        }

        hinge.enableCollision = false;
        hinge.enablePreprocessing = false; // mais estável quando a peça é esticada contra objetos

        // ----- 6) Física de repouso (anti-rebolar) -----
        PartRestSettings rest = GetComponent<PartRestSettings>();
        if (rest == null) rest = gameObject.AddComponent<PartRestSettings>();
        rest.Refresh();

        //PartLightweight lightweight = GetComponent<PartLightweight>();
        //if (lightweight != null) lightweight.Apply();

        NetworkTransformReliable[] netTransforms = GetComponents<NetworkTransformReliable>();
        if (netTransforms.Length > 1)
        {
            netTransforms[0].target = core;  // Rigidbody principal (LimbCore)
            netTransforms[1].target = joint; // cotovelo / joelho
        }
        else
        {
            Debug.LogError("LimbRagdoll: '" + name + "' precisa de 2 NetworkTransformReliable na raiz.", this);
        }

        if (!NetworkServer.active)
        {
            coreRb.isKinematic = true;
            coreRb.useGravity = false;

            lowerRb.isKinematic = true;
            lowerRb.useGravity = false;
        }

        if (debugLog)
        {
            var names = new List<string>();
            foreach (Transform t in chain) names.Add(t.name);

            Debug.Log("LimbRagdoll '" + name + "': cadeia de ossos [" + string.Join(" > ", names) + "]. " +
                      "Articulação (cotovelo/joelho) = '" + joint.name + "'. Eixo da dobradiça (local) = " + axisLocal +
                      ". Comprimento " + length.ToString("0.00") + " m. " +
                      (flipped ? "Estava de pernas para o ar: rodei 180°. " : "Orientação mantida. ") +
                      "Rigidbody principal em 'LimbCore' (centro do membro).", this);
        }
    }

    // ---------------- ORIENTAÇÃO ----------------

    private void RotateAroundPoint(Vector3 pivot, Quaternion rotation)
    {
        transform.rotation = rotation * transform.rotation;
        transform.position = pivot + rotation * (transform.position - pivot);
    }

    // ---------------- OSSOS ----------------

    private bool ResolveBones(out Transform top, out Transform joint, out Transform end, out List<Transform> chain)
    {
        top = null;
        joint = null;
        end = null;
        chain = new List<Transform>();

        List<Transform> set = BonesNearMesh();
        chain = BuildChain(set);

        if (topBone != null)
        {
            // Osso de cima escolhido à mão: a cadeia começa nele
            int i = chain.IndexOf(topBone);
            if (i > 0) chain.RemoveRange(0, i);
            else if (i < 0) chain.Insert(0, topBone);
        }

        if (chain.Count < 2)
        {
            Debug.LogError("LimbRagdoll: não consegui encontrar uma cadeia de pelo menos 2 ossos em '" + name +
                           "'. Preenche 'Top Bone' e 'Joint Bone' à mão.", this);
            return false;
        }

        top = chain[0];
        end = chain[chain.Count - 1];

        if (jointBone != null)
        {
            joint = jointBone;
            if (!chain.Contains(joint))
            {
                // O osso escolhido não está na cadeia automática: a ponta é o osso mais longe dele
                end = FarthestDescendant(joint) ?? joint;
            }
        }
        else if (chain.Count == 2)
        {
            joint = chain[1];
        }
        else
        {
            // O osso (entre o primeiro e o último) mais perto da fração escolhida do comprimento
            float[] d = new float[chain.Count];
            for (int i = 1; i < chain.Count; i++)
                d[i] = d[i - 1] + Vector3.Distance(chain[i - 1].position, chain[i].position);

            float totalLen = Mathf.Max(1e-5f, d[chain.Count - 1]);
            float bestDiff = float.MaxValue;

            for (int i = 1; i < chain.Count - 1; i++)
            {
                float diff = Mathf.Abs(d[i] / totalLen - jointFraction);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    joint = chain[i];
                }
            }
        }

        if (joint == top || joint == null)
        {
            Debug.LogError("LimbRagdoll: não consegui escolher o osso do cotovelo/joelho em '" + name +
                           "'. Preenche 'Joint Bone' à mão.", this);
            return false;
        }

        return true;
    }

    // Os ossos do esqueleto que estão dentro (ou junto) da malha: ignora ossos de uma armação maior
    private List<Transform> BonesNearMesh()
    {
        Bounds b = skin.bounds;
        b.Expand(Mathf.Max(0.05f, b.size.magnitude * 0.1f));

        var list = new List<Transform>();
        foreach (Transform t in skin.bones)
        {
            if (t != null && b.Contains(t.position) && !list.Contains(t))
                list.Add(t);
        }

        if (list.Count < 2)
        {
            list.Clear();
            foreach (Transform t in skin.bones)
                if (t != null && !list.Contains(t)) list.Add(t);

            if (debugLog)
                Debug.LogWarning("LimbRagdoll: poucos ossos dentro da malha; uso todos os ossos (" + list.Count + ").", this);
        }

        return list;
    }

    // A cadeia mais comprida a partir do osso de cima; pára onde ramifica (dedos / dedos do pé)
    private static List<Transform> BuildChain(List<Transform> set)
    {
        var inSet = new HashSet<Transform>(set);
        var parentOf = new Dictionary<Transform, Transform>();
        var children = new Dictionary<Transform, List<Transform>>();

        foreach (Transform b in set) children[b] = new List<Transform>();

        foreach (Transform b in set)
        {
            Transform p = b.parent;
            while (p != null && !inSet.Contains(p)) p = p.parent;

            parentOf[b] = p;
            if (p != null) children[p].Add(b);
        }

        var memo = new Dictionary<Transform, int>();
        Transform top = null;
        int bestDepth = -1;

        foreach (Transform b in set)
        {
            if (parentOf[b] != null) continue;

            int depth = Depth(b, children, memo);
            if (depth > bestDepth)
            {
                bestDepth = depth;
                top = b;
            }
        }

        var chain = new List<Transform>();
        Transform cur = top;

        while (cur != null)
        {
            chain.Add(cur);

            List<Transform> kids = children[cur];
            if (kids.Count == 0) break;
            if (kids.Count > 1 && chain.Count >= 3) break; // ramifica: a mão / o pé acaba aqui

            Transform next = null;
            int nextDepth = -1;

            foreach (Transform k in kids)
            {
                int d = Depth(k, children, memo);
                if (d > nextDepth)
                {
                    nextDepth = d;
                    next = k;
                }
            }

            cur = next;
        }

        return chain;
    }

    private static int Depth(Transform t, Dictionary<Transform, List<Transform>> children, Dictionary<Transform, int> memo)
    {
        if (memo.TryGetValue(t, out int cached)) return cached;

        int best = 0;
        foreach (Transform k in children[t])
            best = Mathf.Max(best, Depth(k, children, memo));

        memo[t] = best + 1;
        return best + 1;
    }

    private Transform FarthestDescendant(Transform from)
    {
        Transform best = null;
        float bestDist = 0f;

        foreach (Transform t in skin.bones)
        {
            if (t == null || t == from || !t.IsChildOf(from)) continue;

            float d = Vector3.Distance(from.position, t.position);
            if (d > bestDist)
            {
                bestDist = d;
                best = t;
            }
        }

        return best;
    }

    // ---------------- COLLIDERS ----------------

    private static void ProjectBounds(Bounds b, Vector3 origin, Vector3 axis, out float min, out float max)
    {
        min = float.MaxValue;
        max = float.MinValue;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3(
                (i & 1) == 0 ? -1f : 1f,
                (i & 2) == 0 ? -1f : 1f,
                (i & 4) == 0 ? -1f : 1f));

            float along = Vector3.Dot(corner - origin, axis);
            if (along < min) min = along;
            if (along > max) max = along;
        }
    }

    // Capsule entre dois pontos do mundo, como filho de 'parent' (o osso que tem o Rigidbody)
    private void AddCapsule(Transform parent, Vector3 p0, Vector3 p1, float radius)
    {
        Vector3 d = p1 - p0;
        float len = d.magnitude;
        if (len < 1e-4f) return;

        GameObject go = new GameObject("SegmentCollider");
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation((p0 + p1) * 0.5f, Quaternion.FromToRotation(Vector3.up, d / len));

        // Converte as medidas do mundo para o espaço local (os ossos podem ter escala)
        Vector3 s = go.transform.lossyScale;
        float k = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z))));

        CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
        cap.direction = 1; // eixo Y
        cap.radius = radius / k;
        cap.height = Mathf.Max(len / k, cap.radius * 2f);
    }

    // ---------------- DOBRADIÇA ----------------

    // Eixo da dobradiça nos eixos locais do osso da articulação
    private Vector3 ResolveHingeAxis(Transform joint, Vector3 pTop, Vector3 pJoint, Vector3 pEnd)
    {
        Vector3 v;

        if (hingeAxis == AxisChoice.X) v = Vector3.right;
        else if (hingeAxis == AxisChoice.Y) v = Vector3.up;
        else if (hingeAxis == AxisChoice.Z) v = Vector3.forward;
        else
        {
            Vector3 a = pJoint - pTop;
            Vector3 b = pEnd - pJoint;
            Vector3 n = Vector3.Cross(a, b);
            float denom = a.magnitude * b.magnitude;

            if (denom > 1e-6f && n.magnitude / denom > 0.05f)
            {
                // A peça está visivelmente dobrada: a dobradiça é perpendicular ao plano da dobra
                v = joint.InverseTransformDirection(n.normalized);
            }
            else
            {
                // Reta: o eixo do osso mais perpendicular ao membro (X em caso de empate)
                Vector3 limbLocal = joint.InverseTransformDirection((pEnd - pTop).normalized);
                float dx = Mathf.Abs(limbLocal.x);
                float dy = Mathf.Abs(limbLocal.y);
                float dz = Mathf.Abs(limbLocal.z);

                if (dx <= dy && dx <= dz) v = Vector3.right;
                else if (dz <= dy) v = Vector3.forward;
                else v = Vector3.up;
            }
        }

        return invertAxis ? -v : v;
    }
}


/*using System.Collections.Generic;
using UnityEngine;
using Mirror;

/// <summary>
/// Põe este script no objeto RAIZ do prefab de um braço ou de uma perna (DL_arm, DR_arm, DL_leg, DR_leg).
/// Serve para peças que já têm um SkinnedMeshRenderer com esqueleto.
///
/// Usa o esqueleto da própria peça para fazer um RAGDOLL NO COTOVELO / JOELHO:
///  - encontra sozinho a cadeia de ossos (ombro/anca -> cotovelo/joelho -> mão/pé);
///  - o segmento de cima fica no Rigidbody da raiz; o osso do cotovelo/joelho ganha outro Rigidbody;
///  - os dois são ligados por uma dobradiça (HingeJoint) com limites;
///  - cada segmento ganha um Capsule Collider.
/// Assim, quando a peça bate num móvel, ou é agarrada por uma ponta, o resto dobra e balança.
///
/// Também corrige a posição e a orientação com que a peça nasce (Make Upright, Align Top To Spawn Point)
/// e põe o Rigidbody principal no CENTRO do membro (objeto "LimbCore"), para que, ao agarrar a peça,
/// ela fique centrada na mira.
/// Não altera o prefab guardado no projeto: tudo é feito em runtime.
/// </summary>
public class LimbRagdoll : MonoBehaviour
{
    public enum AxisChoice { Auto, X, Y, Z }

    [Header("Esqueleto (automático)")]
    [SerializeField] private SkinnedMeshRenderer skin;
    [Tooltip("Osso de cima (ombro/anca). Vazio = automático.")]
    [SerializeField] private Transform topBone;
    [Tooltip("Osso do cotovelo/joelho (o osso do ANTEBRAÇO / CANELA). Vazio = automático.")]
    [SerializeField] private Transform jointBone;
    [Tooltip("Onde fica a articulação ao longo do membro (só no modo automático)")]
    [Range(0.2f, 0.8f)]
    [SerializeField] private float jointFraction = 0.5f;

    [Header("Ao nascer")]
    [Tooltip("Roda a peça 180° se a ponta (pé/mão) nascer mais alta do que o início (anca/ombro)")]
    [SerializeField] private bool makeUpright = true;
    [Tooltip("Rotação extra, em torno do ponto onde a peça nasce (eixos do mundo). Ex.: 0,180,0 se nascer virada para o lado contrário.")]
    [SerializeField] private Vector3 extraSpawnEuler = Vector3.zero;
    [Tooltip("Põe o osso de cima (anca/ombro) exatamente no ponto onde a peça nasce. LIGA NAS PERNAS: assim a perna nasce a pender da anca, e não a meio do tronco.")]
    [SerializeField] private bool alignTopToSpawnPoint = false;
    [Tooltip("Desvio final da posição (eixos do mundo, em metros). Ex.: 0,-0.2,0 para a peça nascer mais baixo.")]
    [SerializeField] private Vector3 spawnOffset = Vector3.zero;

    [Header("Articulação (cotovelo / joelho)")]
    [Tooltip("Eixo da dobradiça, nos eixos do osso. Auto = estima a partir da pose da peça.")]
    [SerializeField] private AxisChoice hingeAxis = AxisChoice.Auto;
    [SerializeField] private bool invertAxis = false;
    [Tooltip("Ângulos limite. Por defeito dobra para os dois lados; depois podes limitar (ex.: 0 a 140).")]
    [SerializeField] private float minAngle = -140f;
    [SerializeField] private float maxAngle = 140f;
    [Tooltip("Amortecimento: mais alto = dobra mais devagar e balança menos")]
    [SerializeField] private float jointDamper = 1f;
    [Tooltip("Fração da massa que fica no segmento de baixo")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float lowerMassFraction = 0.5f;

    [Header("Colliders")]
    [Tooltip("Raio dos segmentos, como fração do comprimento do membro")]
    [Range(0.03f, 0.2f)]
    [SerializeField] private float radiusFraction = 0.09f;

    [Header("Depuração")]
    [Tooltip("Escreve na Console o que foi criado (ou porque falhou)")]
    [SerializeField] private bool debugLog = true;

    private void Awake()
    {
        Build();
    }

    private void Build()
    {
        if (skin == null)
            skin = GetComponentInChildren<SkinnedMeshRenderer>(true);

        if (skin == null || skin.bones == null || skin.bones.Length == 0)
        {
            Debug.LogError("LimbRagdoll: '" + name + "' não tem um SkinnedMeshRenderer com ossos. " +
                           "Este script é para peças com esqueleto.", this);
            return;
        }

        // Um Animator voltaria a pôr os ossos na pose original a cada frame
        foreach (Animator a in GetComponentsInChildren<Animator>(true))
            a.enabled = false;

        skin.updateWhenOffscreen = true;

        // ----- 1) Ossos -----
        if (!ResolveBones(out Transform top, out Transform joint, out Transform end, out List<Transform> chain))
            return;

        // ----- 2) Orientação e posição ao nascer -----
        Vector3 spawnPoint = transform.position; // onde o Dismebrar pôs a peça (o osso cortado)

        bool flipped = false;
        if (makeUpright)
        {
            Vector3 dir = end.position - top.position;
            if (dir.sqrMagnitude > 1e-8f && dir.normalized.y > 0.3f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, dir.normalized);
                if (axis.sqrMagnitude < 1e-4f) axis = transform.right;
                RotateAroundPoint(spawnPoint, Quaternion.AngleAxis(180f, axis.normalized));
                flipped = true;
            }
        }

        if (extraSpawnEuler != Vector3.zero)
            RotateAroundPoint(spawnPoint, Quaternion.Euler(extraSpawnEuler));

        if (alignTopToSpawnPoint)
            transform.position += spawnPoint - top.position;

        transform.position += spawnOffset;

        Physics.SyncTransforms();

        Vector3 pTop = top.position;
        Vector3 pJoint = joint.position;
        Vector3 pEnd = end.position;

        // ----- 3) Rigidbody principal no CENTRO do membro -----
        // O PickItemsScript puxa a posição do Rigidbody para o centro da mira. Se o Rigidbody
        // estiver na raiz (longe do centro da peça), a peça fica descentrada.
        Rigidbody oldRb = GetComponent<Rigidbody>();
        float total = oldRb != null ? oldRb.mass : 1f;
        float linDamp = oldRb != null ? oldRb.linearDamping : 0f;
        float angDamp = oldRb != null ? oldRb.angularDamping : 0.05f;
        CollisionDetectionMode detection = oldRb != null ? oldRb.collisionDetectionMode : CollisionDetectionMode.Discrete;
        RigidbodyInterpolation interpolation = oldRb != null ? oldRb.interpolation : RigidbodyInterpolation.None;

        if (oldRb != null) Destroy(oldRb);

        // Os colliders antigos são apagados: vamos criar um Capsule por segmento
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            Destroy(c);

        GameObject coreGo = new GameObject("LimbCore");
        coreGo.layer = gameObject.layer;
        Transform core = coreGo.transform;
        core.SetParent(transform, false);
        core.SetPositionAndRotation((pTop + pEnd) * 0.5f, transform.rotation);

        var kids = new List<Transform>();
        foreach (Transform t in transform)
            if (t != core) kids.Add(t);
        foreach (Transform t in kids)
            t.SetParent(core, true);

        Rigidbody coreRb = coreGo.AddComponent<Rigidbody>();
        coreRb.mass = total * (1f - lowerMassFraction);
        coreRb.linearDamping = linDamp;
        coreRb.angularDamping = angDamp;
        coreRb.collisionDetectionMode = detection;
        coreRb.interpolation = interpolation;

        Rigidbody lowerRb = joint.GetComponent<Rigidbody>();
        if (lowerRb == null) lowerRb = joint.gameObject.AddComponent<Rigidbody>();
        lowerRb.mass = total * lowerMassFraction;
        lowerRb.linearDamping = linDamp;
        lowerRb.angularDamping = angDamp;
        lowerRb.collisionDetectionMode = detection;
        lowerRb.interpolation = interpolation;

        // ----- 4) Colliders (um Capsule por segmento) -----
        float length = Mathf.Max(0.01f, (pEnd - pTop).magnitude);
        float radius = length * radiusFraction;

        Vector3 A = (pEnd - pTop).normalized;
        ProjectBounds(skin.bounds, pTop, A, out float minAlong, out float maxAlong);

        float startExtra = Mathf.Clamp(-minAlong, 0f, 0.25f * length);
        float endExtra = Mathf.Clamp(maxAlong - length, 0f, 0.9f * length);

        AddCapsule(top, pTop - A * startExtra, pJoint, radius);
        AddCapsule(joint, pJoint, pEnd + A * endExtra, radius);

        // ----- 5) Dobradiça -----
        HingeJoint hinge = joint.gameObject.AddComponent<HingeJoint>();
        hinge.autoConfigureConnectedAnchor = false;
        hinge.anchor = Vector3.zero; // a origem do osso é o cotovelo / joelho
        hinge.connectedAnchor = core.InverseTransformPoint(pJoint);
        hinge.connectedBody = coreRb;

        Vector3 axisLocal = ResolveHingeAxis(joint, pTop, pJoint, pEnd);
        hinge.axis = axisLocal;

        hinge.useLimits = true;
        hinge.limits = new JointLimits { min = minAngle, max = maxAngle };

        if (jointDamper > 0f)
        {
            hinge.useSpring = true;
            hinge.spring = new JointSpring { spring = 0f, damper = jointDamper, targetPosition = 0f };
        }

        hinge.enableCollision = false;
        hinge.enablePreprocessing = false; // mais estável quando a peça é esticada contra objetos

        // ----- 6) Física de repouso (anti-rebolar) -----
        PartRestSettings rest = GetComponent<PartRestSettings>();
        if (rest == null) rest = gameObject.AddComponent<PartRestSettings>();
        rest.Refresh();

        //PartLightweight lightweight = GetComponent<PartLightweight>();
        //if (lightweight != null) lightweight.Apply();

        NetworkTransformReliable[] netTransforms = GetComponents<NetworkTransformReliable>();
        if (netTransforms.Length > 1)
        {
            netTransforms[1].target = joint;
        }

        if (!NetworkServer.active)
        {
            coreRb.isKinematic = true;
            coreRb.useGravity = false;

            lowerRb.isKinematic = true;
            lowerRb.useGravity = false;
        }

        if (debugLog)
        {
            var names = new List<string>();
            foreach (Transform t in chain) names.Add(t.name);

            Debug.Log("LimbRagdoll '" + name + "': cadeia de ossos [" + string.Join(" > ", names) + "]. " +
                      "Articulação (cotovelo/joelho) = '" + joint.name + "'. Eixo da dobradiça (local) = " + axisLocal +
                      ". Comprimento " + length.ToString("0.00") + " m. " +
                      (flipped ? "Estava de pernas para o ar: rodei 180°. " : "Orientação mantida. ") +
                      "Rigidbody principal em 'LimbCore' (centro do membro).", this);
        }
    }

    // ---------------- ORIENTAÇÃO ----------------

    private void RotateAroundPoint(Vector3 pivot, Quaternion rotation)
    {
        transform.rotation = rotation * transform.rotation;
        transform.position = pivot + rotation * (transform.position - pivot);
    }

    // ---------------- OSSOS ----------------

    private bool ResolveBones(out Transform top, out Transform joint, out Transform end, out List<Transform> chain)
    {
        top = null;
        joint = null;
        end = null;
        chain = new List<Transform>();

        List<Transform> set = BonesNearMesh();
        chain = BuildChain(set);

        if (topBone != null)
        {
            // Osso de cima escolhido à mão: a cadeia começa nele
            int i = chain.IndexOf(topBone);
            if (i > 0) chain.RemoveRange(0, i);
            else if (i < 0) chain.Insert(0, topBone);
        }

        if (chain.Count < 2)
        {
            Debug.LogError("LimbRagdoll: não consegui encontrar uma cadeia de pelo menos 2 ossos em '" + name +
                           "'. Preenche 'Top Bone' e 'Joint Bone' à mão.", this);
            return false;
        }

        top = chain[0];
        end = chain[chain.Count - 1];

        if (jointBone != null)
        {
            joint = jointBone;
            if (!chain.Contains(joint))
            {
                // O osso escolhido não está na cadeia automática: a ponta é o osso mais longe dele
                end = FarthestDescendant(joint) ?? joint;
            }
        }
        else if (chain.Count == 2)
        {
            joint = chain[1];
        }
        else
        {
            // O osso (entre o primeiro e o último) mais perto da fração escolhida do comprimento
            float[] d = new float[chain.Count];
            for (int i = 1; i < chain.Count; i++)
                d[i] = d[i - 1] + Vector3.Distance(chain[i - 1].position, chain[i].position);

            float totalLen = Mathf.Max(1e-5f, d[chain.Count - 1]);
            float bestDiff = float.MaxValue;

            for (int i = 1; i < chain.Count - 1; i++)
            {
                float diff = Mathf.Abs(d[i] / totalLen - jointFraction);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    joint = chain[i];
                }
            }
        }

        if (joint == top || joint == null)
        {
            Debug.LogError("LimbRagdoll: não consegui escolher o osso do cotovelo/joelho em '" + name +
                           "'. Preenche 'Joint Bone' à mão.", this);
            return false;
        }

        return true;
    }

    // Os ossos do esqueleto que estão dentro (ou junto) da malha: ignora ossos de uma armação maior
    private List<Transform> BonesNearMesh()
    {
        Bounds b = skin.bounds;
        b.Expand(Mathf.Max(0.05f, b.size.magnitude * 0.1f));

        var list = new List<Transform>();
        foreach (Transform t in skin.bones)
        {
            if (t != null && b.Contains(t.position) && !list.Contains(t))
                list.Add(t);
        }

        if (list.Count < 2)
        {
            list.Clear();
            foreach (Transform t in skin.bones)
                if (t != null && !list.Contains(t)) list.Add(t);

            if (debugLog)
                Debug.LogWarning("LimbRagdoll: poucos ossos dentro da malha; uso todos os ossos (" + list.Count + ").", this);
        }

        return list;
    }

    // A cadeia mais comprida a partir do osso de cima; pára onde ramifica (dedos / dedos do pé)
    private static List<Transform> BuildChain(List<Transform> set)
    {
        var inSet = new HashSet<Transform>(set);
        var parentOf = new Dictionary<Transform, Transform>();
        var children = new Dictionary<Transform, List<Transform>>();

        foreach (Transform b in set) children[b] = new List<Transform>();

        foreach (Transform b in set)
        {
            Transform p = b.parent;
            while (p != null && !inSet.Contains(p)) p = p.parent;

            parentOf[b] = p;
            if (p != null) children[p].Add(b);
        }

        var memo = new Dictionary<Transform, int>();
        Transform top = null;
        int bestDepth = -1;

        foreach (Transform b in set)
        {
            if (parentOf[b] != null) continue;

            int depth = Depth(b, children, memo);
            if (depth > bestDepth)
            {
                bestDepth = depth;
                top = b;
            }
        }

        var chain = new List<Transform>();
        Transform cur = top;

        while (cur != null)
        {
            chain.Add(cur);

            List<Transform> kids = children[cur];
            if (kids.Count == 0) break;
            if (kids.Count > 1 && chain.Count >= 3) break; // ramifica: a mão / o pé acaba aqui

            Transform next = null;
            int nextDepth = -1;

            foreach (Transform k in kids)
            {
                int d = Depth(k, children, memo);
                if (d > nextDepth)
                {
                    nextDepth = d;
                    next = k;
                }
            }

            cur = next;
        }

        return chain;
    }

    private static int Depth(Transform t, Dictionary<Transform, List<Transform>> children, Dictionary<Transform, int> memo)
    {
        if (memo.TryGetValue(t, out int cached)) return cached;

        int best = 0;
        foreach (Transform k in children[t])
            best = Mathf.Max(best, Depth(k, children, memo));

        memo[t] = best + 1;
        return best + 1;
    }

    private Transform FarthestDescendant(Transform from)
    {
        Transform best = null;
        float bestDist = 0f;

        foreach (Transform t in skin.bones)
        {
            if (t == null || t == from || !t.IsChildOf(from)) continue;

            float d = Vector3.Distance(from.position, t.position);
            if (d > bestDist)
            {
                bestDist = d;
                best = t;
            }
        }

        return best;
    }

    // ---------------- COLLIDERS ----------------

    private static void ProjectBounds(Bounds b, Vector3 origin, Vector3 axis, out float min, out float max)
    {
        min = float.MaxValue;
        max = float.MinValue;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3(
                (i & 1) == 0 ? -1f : 1f,
                (i & 2) == 0 ? -1f : 1f,
                (i & 4) == 0 ? -1f : 1f));

            float along = Vector3.Dot(corner - origin, axis);
            if (along < min) min = along;
            if (along > max) max = along;
        }
    }

    // Capsule entre dois pontos do mundo, como filho de 'parent' (o osso que tem o Rigidbody)
    private void AddCapsule(Transform parent, Vector3 p0, Vector3 p1, float radius)
    {
        Vector3 d = p1 - p0;
        float len = d.magnitude;
        if (len < 1e-4f) return;

        GameObject go = new GameObject("SegmentCollider");
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation((p0 + p1) * 0.5f, Quaternion.FromToRotation(Vector3.up, d / len));

        // Converte as medidas do mundo para o espaço local (os ossos podem ter escala)
        Vector3 s = go.transform.lossyScale;
        float k = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z))));

        CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
        cap.direction = 1; // eixo Y
        cap.radius = radius / k;
        cap.height = Mathf.Max(len / k, cap.radius * 2f);
    }

    // ---------------- DOBRADIÇA ----------------

    // Eixo da dobradiça nos eixos locais do osso da articulação
    private Vector3 ResolveHingeAxis(Transform joint, Vector3 pTop, Vector3 pJoint, Vector3 pEnd)
    {
        Vector3 v;

        if (hingeAxis == AxisChoice.X) v = Vector3.right;
        else if (hingeAxis == AxisChoice.Y) v = Vector3.up;
        else if (hingeAxis == AxisChoice.Z) v = Vector3.forward;
        else
        {
            Vector3 a = pJoint - pTop;
            Vector3 b = pEnd - pJoint;
            Vector3 n = Vector3.Cross(a, b);
            float denom = a.magnitude * b.magnitude;

            if (denom > 1e-6f && n.magnitude / denom > 0.05f)
            {
                // A peça está visivelmente dobrada: a dobradiça é perpendicular ao plano da dobra
                v = joint.InverseTransformDirection(n.normalized);
            }
            else
            {
                // Reta: o eixo do osso mais perpendicular ao membro (X em caso de empate)
                Vector3 limbLocal = joint.InverseTransformDirection((pEnd - pTop).normalized);
                float dx = Mathf.Abs(limbLocal.x);
                float dy = Mathf.Abs(limbLocal.y);
                float dz = Mathf.Abs(limbLocal.z);

                if (dx <= dy && dx <= dz) v = Vector3.right;
                else if (dz <= dy) v = Vector3.forward;
                else v = Vector3.up;
            }
        }

        return invertAxis ? -v : v;
    }
}*/