using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Põe este script no objeto RAIZ do prefab de um braço ou de uma perna (DL_arm, DR_arm, DL_leg, DR_leg).
///
/// Transforma a peça, que é um bloco rígido, num membro que DOBRA (cotovelo / joelho). Ao nascer:
///  1. parte o membro em dois segmentos (cima e baixo), cada um com Rigidbody e Capsule Collider;
///  2. liga-os com uma HingeJoint (dobradiça) com limites de ângulo;
///  3. converte a malha numa SkinnedMesh de dois ossos, por isso a malha dobra suavemente.
///
/// Não altera o prefab guardado no projeto: tudo é feito em runtime.
///
/// IMPORTANTE: no Project, seleciona o modelo (.fbx) do braço/perna e, no Inspector, marca
/// "Read/Write" (separador Model) e carrega em Apply. Sem isso a malha não pode ser alterada
/// e a Console mostra um erro.
///
/// TESTE RÁPIDO: com a peça na cena, carrega em B (Test Key). A dobradiça é forçada a dobrar para
/// um lado, depois para o outro, depois pára. Assim vês logo se a malha dobra e para que lado.
/// </summary>
public class BendableLimb : MonoBehaviour
{
    public enum AxisChoice { Auto, X, Y, Z }

    [Header("Malha (deixa vazio para procurar)")]
    [SerializeField] private MeshFilter sourceMesh;

    [Header("Onde dobra")]
    [Tooltip("Posição da articulação ao longo do membro, a partir da ponta que fica na raiz (0.5 = a meio)")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float jointFraction = 0.5f;
    [Tooltip("Eixo ao longo do membro (na malha). Auto = o eixo mais comprido.")]
    [SerializeField] private AxisChoice limbAxis = AxisChoice.Auto;
    [Tooltip("Liga se o segmento que fica ligado à raiz for a outra ponta do membro")]
    [SerializeField] private bool flipLimb = false;
    [Tooltip("Largura da zona onde a malha dobra suavemente (fração do comprimento)")]
    [Range(0.02f, 0.5f)]
    [SerializeField] private float blendWidth = 0.12f;

    [Header("Articulação (cotovelo / joelho)")]
    [Tooltip("Eixo da dobradiça (na malha). Auto = o eixo mais fino. Se dobrar para o lado errado ou não dobrar, experimenta outro.")]
    [SerializeField] private AxisChoice hingeAxis = AxisChoice.Auto;
    [Tooltip("Ângulo mínimo. Por defeito dobra para os dois lados; depois podes limitar (ex.: 0 a 140).")]
    [SerializeField] private float bendMin = -140f;
    [SerializeField] private float bendMax = 140f;
    [Tooltip("Inverte o sentido dos limites (útil quando limitas a um só lado)")]
    [SerializeField] private bool invertBend = false;
    [Tooltip("Amortecimento da dobradiça: mais alto = dobra mais devagar e abana menos")]
    [SerializeField] private float jointDamper = 2f;
    [Tooltip("Fração da massa que fica no segmento de baixo")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float lowerMassFraction = 0.5f;

    [Header("Colliders")]
    [Tooltip("Apaga os colliders que já tinha e cria um Capsule por segmento")]
    [SerializeField] private bool replaceExistingColliders = true;
    [Range(0.3f, 1.2f)]
    [SerializeField] private float colliderRadiusScale = 0.8f;

    [Header("Depuração")]
    [Tooltip("Escreve na Console o que foi criado (ou porque falhou)")]
    [SerializeField] private bool debugLog = true;
    [SerializeField] private bool testWithKey = true;
    [SerializeField] private Key testKey = Key.B;

    private HingeJoint hinge;
    private int testState; // 0 = desligado, 1 = dobra para um lado, 2 = para o outro

    private void Awake()
    {
        if (debugLog) Debug.Log("BendableLimb: a construir '" + name + "'...", this);
        Build();
    }

    private void Update()
    {
        if (!testWithKey || hinge == null || Keyboard.current == null) return;
        if (!Keyboard.current[testKey].wasPressedThisFrame) return;

        testState = (testState + 1) % 3;

        hinge.useMotor = testState != 0;
        JointMotor motor = hinge.motor;
        motor.targetVelocity = testState == 1 ? 150f : -150f;
        motor.force = 30f;
        motor.freeSpin = false;
        hinge.motor = motor;

        if (debugLog)
            Debug.Log("BendableLimb teste: " + (testState == 0 ? "desligado" : testState == 1 ? "dobra para o lado +" : "dobra para o lado -"), this);
    }

    private void Build()
    {
        if (sourceMesh == null)
            sourceMesh = GetComponentInChildren<MeshFilter>();

        if (sourceMesh == null || sourceMesh.sharedMesh == null)
        {
            if (GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                Debug.LogWarning("BendableLimb: '" + name + "' já usa um SkinnedMeshRenderer (esqueleto próprio). " +
                                 "Este script só funciona com malhas simples (MeshFilter).", this);
            else
                Debug.LogWarning("BendableLimb: não encontrei nenhuma malha (MeshFilter) em '" + name + "'.", this);
            return;
        }

        Mesh src = sourceMesh.sharedMesh;

        if (!src.isReadable)
        {
            Debug.LogError("BendableLimb: a malha '" + src.name + "' não é legível, por isso não dobra. No Project, " +
                           "seleciona o modelo (.fbx), no Inspector (separador Model) marca 'Read/Write' e carrega em Apply.", this);
            return;
        }

        Transform meshT = sourceMesh.transform;
        MeshRenderer oldRenderer = sourceMesh.GetComponent<MeshRenderer>();
        Material[] materials = oldRenderer != null ? oldRenderer.sharedMaterials : new Material[0];

        Bounds b = src.bounds;
        Vector3 ext = b.extents;

        int axis = ResolveLimbAxis(ext);
        int hingeIndex = ResolveHingeAxis(ext, axis);

        // O membro vai de rootEnd (ponta ligada à raiz) até farEnd
        float minT = b.min[axis];
        float maxT = b.max[axis];
        float rootEnd = flipLimb ? maxT : minT;
        float farEnd = flipLimb ? minT : maxT;
        float jointT = Mathf.Lerp(rootEnd, farEnd, jointFraction);

        Vector3 jointLocal = b.center;
        jointLocal[axis] = jointT;
        Vector3 jointWorld = meshT.TransformPoint(jointLocal);

        // ----- Rigidbodies -----
        Rigidbody rootRb = GetComponent<Rigidbody>();
        if (rootRb == null) rootRb = gameObject.AddComponent<Rigidbody>();

        if (replaceExistingColliders)
        {
            foreach (Collider c in GetComponentsInChildren<Collider>())
                Destroy(c);
        }

        GameObject lowerGo = new GameObject("LowerLimb");
        lowerGo.layer = gameObject.layer;
        lowerGo.transform.SetParent(transform, true);
        lowerGo.transform.SetPositionAndRotation(jointWorld, meshT.rotation);

        Rigidbody lowerRb = lowerGo.AddComponent<Rigidbody>();
        float total = rootRb.mass;
        rootRb.mass = total * (1f - lowerMassFraction);
        lowerRb.mass = total * lowerMassFraction;
        lowerRb.linearDamping = rootRb.linearDamping;
        lowerRb.angularDamping = rootRb.angularDamping;
        lowerRb.collisionDetectionMode = rootRb.collisionDetectionMode;
        lowerRb.interpolation = rootRb.interpolation;

        // ----- Colliders (um Capsule por segmento) -----
        if (replaceExistingColliders)
        {
            AddSegmentCollider(transform, meshT, b, axis, rootEnd, jointT);
            AddSegmentCollider(lowerGo.transform, meshT, b, axis, jointT, farEnd);
        }

        // ----- Dobradiça -----
        hinge = lowerGo.AddComponent<HingeJoint>();
        hinge.autoConfigureConnectedAnchor = false;
        hinge.anchor = Vector3.zero; // a origem do LowerLimb é a articulação
        hinge.connectedAnchor = transform.InverseTransformPoint(jointWorld);
        hinge.connectedBody = rootRb;

        Vector3 axisVec = Vector3.zero;
        axisVec[hingeIndex] = 1f;
        hinge.axis = axisVec;

        hinge.useLimits = true;
        JointLimits limits = new JointLimits();
        limits.min = invertBend ? -bendMax : bendMin;
        limits.max = invertBend ? -bendMin : bendMax;
        hinge.limits = limits;

        if (jointDamper > 0f)
        {
            hinge.useSpring = true;
            hinge.spring = new JointSpring { spring = 0f, damper = jointDamper, targetPosition = 0f };
        }

        hinge.enableCollision = false;

        // ----- Malha que dobra (SkinnedMesh com dois ossos) -----
        BuildSkin(src, meshT, materials, lowerGo.transform, axis, rootEnd, farEnd);

        if (oldRenderer != null)
            oldRenderer.enabled = false;

        // Rebolar / repouso (as definições de física já foram aplicadas; refaz a lista de corpos)
        PartRestSettings rest = GetComponent<PartRestSettings>();
        if (rest == null) rest = gameObject.AddComponent<PartRestSettings>();
        rest.Refresh();

        if (debugLog)
            Debug.Log("BendableLimb: '" + name + "' pronto. Malha '" + src.name + "', eixo do membro " + AxisName(axis) +
                      ", dobradiça no eixo " + AxisName(hingeIndex) + ", articulação a " + (jointFraction * 100f).ToString("0") +
                      "%, ângulos " + limits.min + " a " + limits.max + ". Carrega em " + testKey + " para testar.", this);
    }

    // ---------------- MALHA ----------------

    private void BuildSkin(Mesh src, Transform meshT, Material[] materials, Transform lowerBone,
                           int axis, float rootEnd, float farEnd)
    {
        Mesh mesh = Instantiate(src);
        mesh.name = src.name + "_bendable";

        Vector3[] verts = mesh.vertices;
        BoneWeight[] weights = new BoneWeight[verts.Length];
        float half = blendWidth * 0.5f;

        for (int i = 0; i < verts.Length; i++)
        {
            // s = 0 na ponta da raiz, 1 na ponta de baixo
            float s = Mathf.InverseLerp(rootEnd, farEnd, verts[i][axis]);
            float w1 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(jointFraction - half, jointFraction + half, s));

            weights[i] = new BoneWeight
            {
                boneIndex0 = 0,
                weight0 = 1f - w1,
                boneIndex1 = 1,
                weight1 = w1
            };
        }

        Transform[] bones = { transform, lowerBone };

        mesh.boneWeights = weights;
        mesh.bindposes = new[]
        {
            bones[0].worldToLocalMatrix * meshT.localToWorldMatrix,
            bones[1].worldToLocalMatrix * meshT.localToWorldMatrix
        };

        GameObject skinGo = new GameObject("LimbSkin");
        skinGo.layer = gameObject.layer;
        skinGo.transform.SetParent(transform, false);

        SkinnedMeshRenderer smr = skinGo.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.sharedMaterials = materials;
        smr.bones = bones;
        smr.rootBone = transform;
        smr.updateWhenOffscreen = true;
    }

    // ---------------- COLLIDERS ----------------

    private void AddSegmentCollider(Transform parent, Transform meshT, Bounds b, int axis, float tA, float tB)
    {
        int o1 = (axis + 1) % 3;
        int o2 = (axis + 2) % 3;

        Vector3 centerLocal = b.center;
        centerLocal[axis] = (tA + tB) * 0.5f;

        Vector3 lossy = meshT.lossyScale;
        float lengthWorld = Mathf.Abs(tB - tA) * Mathf.Abs(lossy[axis]);
        float crossHalf = (b.extents[o1] * Mathf.Abs(lossy[o1]) + b.extents[o2] * Mathf.Abs(lossy[o2])) * 0.5f;
        float radiusWorld = crossHalf * colliderRadiusScale;

        GameObject go = new GameObject("SegmentCollider");
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(meshT.TransformPoint(centerLocal), meshT.rotation);

        Vector3 gs = go.transform.lossyScale;
        float along = Mathf.Max(0.0001f, Mathf.Abs(gs[axis]));
        float across = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(gs[o1]), Mathf.Abs(gs[o2])));

        CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
        cap.direction = axis;
        cap.radius = radiusWorld / across;
        cap.height = Mathf.Max(lengthWorld / along, cap.radius * 2f);
    }

    // ---------------- EIXOS ----------------

    private int ResolveLimbAxis(Vector3 ext)
    {
        if (limbAxis != AxisChoice.Auto) return (int)limbAxis - 1;

        if (ext.x >= ext.y && ext.x >= ext.z) return 0;
        return ext.y >= ext.z ? 1 : 2;
    }

    private int ResolveHingeAxis(Vector3 ext, int limbAxisIndex)
    {
        if (hingeAxis != AxisChoice.Auto)
        {
            int chosen = (int)hingeAxis - 1;
            if (chosen != limbAxisIndex) return chosen;
        }

        int o1 = (limbAxisIndex + 1) % 3;
        int o2 = (limbAxisIndex + 2) % 3;
        return ext[o1] <= ext[o2] ? o1 : o2;
    }

    private static string AxisName(int i)
    {
        return i == 0 ? "X" : i == 1 ? "Y" : "Z";
    }
}
