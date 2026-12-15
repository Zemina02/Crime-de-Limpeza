using UnityEngine;

/// <summary>
/// Põe este script no objeto da LANTERNA (o pai da Light).
///
/// - A LANTERNA segue o osso da mão (posição e rotação), por isso acompanha a animação
///   de andar/respirar e o braço quando levanta. NÃO roda com a câmara.
/// - A LUZ (filha da lanterna) é a única que roda com o cameraroot: ao olhar para
///   baixo ou para cima, o feixe aponta para onde a câmara olha.
///
/// Deixa a lanterna na cena já posicionada junto à mão: o script guarda a posição e a
/// orientação iniciais e mantém-nas durante o jogo.
/// </summary>
public class FlashlightFollow : MonoBehaviour
{
    [Header("Lanterna (segue a mão)")]
    [Tooltip("Osso da mão. Se vazio, procura pelo nome dentro do jogador.")]
    [SerializeField] private Transform handBone;
    [Tooltip("Nome do osso (aceita 'mixamorig:RightHand'). Para a mão esquerda: LeftHand")]
    [SerializeField] private string handBoneName = "RightHand";
    [SerializeField] private bool followHandPosition = true;
    [SerializeField] private bool followHandRotation = true;

    [Header("Luz (aponta para onde a câmara olha)")]
    [Tooltip("A Light, filha da lanterna. Se vazio, usa a primeira Light que encontrar nos filhos.")]
    [SerializeField] private Transform lightTransform;
    [Tooltip("O cameraroot. Se vazio, procura 'cameraroot' / 'PlayerCameraRoot' dentro do jogador.")]
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private bool lightFollowsCamera = true;
    [Tooltip("Suavidade da rotação da luz (0 = instantânea)")]
    [SerializeField] private float lightSmoothing = 20f;
    [Tooltip("Correção extra se a luz não apontar bem para a frente")]
    [SerializeField] private Vector3 extraLightRotationEuler = Vector3.zero;

    [Header("Lanterna com o braço levantado")]
    [Tooltip("A orientação 'para a frente' ignora a inclinação da câmara (só acompanha para onde se olha na horizontal)")]
    [SerializeField] private bool raisedIgnoresPitch = true;
    [Tooltip("Correção extra da orientação da lanterna quando o braço está levantado")]
    [SerializeField] private Vector3 raisedLanternEuler = Vector3.zero;

    private Vector3 handLocalPosition;
    private Quaternion handLocalRotation = Quaternion.identity;
    private Quaternion lightCameraRelative = Quaternion.identity;
    private Quaternion lanternReferenceRelative = Quaternion.identity;
    private Quaternion lastYaw = Quaternion.identity;
    private bool initialized;

    private void Start()
    {
        ResolveReferences();

        if (handBone != null)
        {
            handLocalPosition = handBone.InverseTransformPoint(transform.position);
            handLocalRotation = Quaternion.Inverse(handBone.rotation) * transform.rotation;
        }
        else
        {
            Debug.LogWarning("FlashlightFollow: não encontrei o osso da mão ('" + handBoneName +
                             "'). Arrasta-o para o campo Hand Bone.", this);
        }

        if (lightTransform == null)
        {
            Light l = GetComponentInChildren<Light>(true);
            if (l != null) lightTransform = l.transform;
        }

        if (lightTransform == transform)
        {
            Debug.LogWarning("FlashlightFollow: a Light está no mesmo objeto da lanterna, por isso não dá " +
                             "para rodar só a luz. Põe a Light num objeto filho.", this);
            lightTransform = null;
        }

        if (lightTransform != null && cameraRoot != null)
            lightCameraRelative = Quaternion.Inverse(cameraRoot.rotation) * lightTransform.rotation;
        else if (lightFollowsCamera)
            Debug.LogWarning("FlashlightFollow: falta a Light (filha) ou o cameraroot.", this);

        // Guarda a orientação da lanterna em relação à câmara (tal como a puseste na cena).
        // É a orientação "para a frente" usada quando o braço levanta.
        if (cameraRoot != null)
            lanternReferenceRelative = Quaternion.Inverse(RaisedReference()) * transform.rotation;

        initialized = true;
    }

    /// <summary>Rotação local da lanterna em relação à mão (usada pelo FlashlightArmController).</summary>
    public Quaternion HandLocalRotation => handLocalRotation;

    /// <summary>Orientação que a lanterna deve ter para apontar para a frente com o braço levantado.</summary>
    public Quaternion GetRaisedLanternRotation()
    {
        if (cameraRoot == null) return transform.rotation;
        return RaisedReference() * lanternReferenceRelative * Quaternion.Euler(raisedLanternEuler);
    }

    private Quaternion RaisedReference()
    {
        if (cameraRoot == null) return Quaternion.identity;
        if (!raisedIgnoresPitch) return cameraRoot.rotation;

        Vector3 flat = cameraRoot.forward;
        flat.y = 0f;

        if (flat.sqrMagnitude > 1e-4f)
            lastYaw = Quaternion.LookRotation(flat.normalized, Vector3.up);

        return lastYaw;
    }

    /// <summary>0 = a lanterna segue a mão; 1 = aponta para a frente. Definido pelo FlashlightArmController.</summary>
    public float RaiseBlend { get; set; }

    /// <summary>O osso da mão que a lanterna segue (usado pelo FlashlightArmController).</summary>
    public Transform HandBone => handBone;

    // Corre mesmo antes de desenhar, depois de TODOS os LateUpdate (animação, IK dos braços,
    // câmara). Assim a lanterna segue sempre a mão na pose final, sem depender da ordem
    // de execução dos scripts.
    private void OnEnable()
    {
        Application.onBeforeRender += Follow;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= Follow;
    }

    private void Follow()
    {
        if (!initialized) return;

        // Lanterna: segue a mão
        if (handBone != null)
        {
            if (followHandPosition)
                transform.position = handBone.TransformPoint(handLocalPosition);

            if (followHandRotation)
            {
                Quaternion handRot = handBone.rotation * handLocalRotation;

                // Com o braço levantado, só a lanterna roda para apontar para a frente (a mão não muda)
                transform.rotation = RaiseBlend > 0.001f
                    ? Quaternion.Slerp(handRot, GetRaisedLanternRotation(), RaiseBlend)
                    : handRot;
            }
        }

        // Luz: segue a câmara
        if (lightFollowsCamera && lightTransform != null && cameraRoot != null)
        {
            Quaternion target = cameraRoot.rotation * lightCameraRelative * Quaternion.Euler(extraLightRotationEuler);

            lightTransform.rotation = lightSmoothing <= 0f
                ? target
                : Quaternion.Slerp(lightTransform.rotation, target, 1f - Mathf.Exp(-lightSmoothing * Time.deltaTime));
        }
    }

    // ---------------- PROCURAR REFERÊNCIAS ----------------

    private void ResolveReferences()
    {
        if (handBone == null)
            handBone = FindHand(transform.root);

        if (cameraRoot == null)
            cameraRoot = FindCameraRoot(transform.root);

        // Se a lanterna estiver solta na cena (fora do jogador), procura no Detetive
        if ((handBone == null || cameraRoot == null) &&
            RoundManager.Instance != null && RoundManager.Instance.detectivePlayer != null)
        {
            Transform player = RoundManager.Instance.detectivePlayer.transform;

            if (handBone == null) handBone = FindHand(player);
            if (cameraRoot == null) cameraRoot = FindCameraRoot(player);
        }
    }

    private Transform FindHand(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == handBoneName || t.name.EndsWith(":" + handBoneName))
                return t;
        }
        return null;
    }

    private static Transform FindCameraRoot(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLower();
            if (n == "cameraroot" || n == "playercameraroot")
                return t;
        }
        return null;
    }
}



/*using UnityEngine;

/// <summary>
/// Põe este script no objeto da LANTERNA (o pai da Light).
///
/// - A LANTERNA segue o osso da mão (posição e rotação), por isso acompanha a animação
///   de andar/respirar e o braço quando levanta. NÃO roda com a câmara.
/// - A LUZ (filha da lanterna) é a única que roda com o cameraroot: ao olhar para
///   baixo ou para cima, o feixe aponta para onde a câmara olha.
///
/// Deixa a lanterna na cena já posicionada junto à mão: o script guarda a posição e a
/// orientação iniciais e mantém-nas durante o jogo.
/// </summary>
public class FlashlightFollow : MonoBehaviour
{
    [Header("Lanterna (segue a mão)")]
    [Tooltip("Osso da mão. Se vazio, procura pelo nome dentro do jogador.")]
    [SerializeField] private Transform handBone;
    [Tooltip("Nome do osso (aceita 'mixamorig:RightHand'). Para a mão esquerda: LeftHand")]
    [SerializeField] private string handBoneName = "RightHand";
    [SerializeField] private bool followHandPosition = true;
    [SerializeField] private bool followHandRotation = true;

    [Header("Luz (aponta para onde a câmara olha)")]
    [Tooltip("A Light, filha da lanterna. Se vazio, usa a primeira Light que encontrar nos filhos.")]
    [SerializeField] private Transform lightTransform;
    [Tooltip("O cameraroot. Se vazio, procura 'cameraroot' / 'PlayerCameraRoot' dentro do jogador.")]
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private bool lightFollowsCamera = true;
    [Tooltip("Suavidade da rotação da luz (0 = instantânea)")]
    [SerializeField] private float lightSmoothing = 20f;
    [Tooltip("Correção extra se a luz não apontar bem para a frente")]
    [SerializeField] private Vector3 extraLightRotationEuler = Vector3.zero;

    [Header("Lanterna com o braço levantado")]
    [Tooltip("A orientação 'para a frente' ignora a inclinação da câmara (só acompanha para onde se olha na horizontal)")]
    [SerializeField] private bool raisedIgnoresPitch = true;
    [Tooltip("Correção extra da orientação da lanterna quando o braço está levantado")]
    [SerializeField] private Vector3 raisedLanternEuler = Vector3.zero;

    private Vector3 handLocalPosition;
    private Quaternion handLocalRotation = Quaternion.identity;
    private Quaternion lightCameraRelative = Quaternion.identity;
    private Quaternion lanternReferenceRelative = Quaternion.identity;
    private Quaternion lastYaw = Quaternion.identity;
    private bool initialized;

    private void Start()
    {
        ResolveReferences();

        if (handBone != null)
        {
            handLocalPosition = handBone.InverseTransformPoint(transform.position);
            handLocalRotation = Quaternion.Inverse(handBone.rotation) * transform.rotation;
        }
        else
        {
            Debug.LogWarning("FlashlightFollow: não encontrei o osso da mão ('" + handBoneName +
                             "'). Arrasta-o para o campo Hand Bone.", this);
        }

        if (lightTransform == null)
        {
            Light l = GetComponentInChildren<Light>(true);
            if (l != null) lightTransform = l.transform;
        }

        if (lightTransform == transform)
        {
            Debug.LogWarning("FlashlightFollow: a Light está no mesmo objeto da lanterna, por isso não dá " +
                             "para rodar só a luz. Põe a Light num objeto filho.", this);
            lightTransform = null;
        }

        if (lightTransform != null && cameraRoot != null)
            lightCameraRelative = Quaternion.Inverse(cameraRoot.rotation) * lightTransform.rotation;
        else if (lightFollowsCamera)
            Debug.LogWarning("FlashlightFollow: falta a Light (filha) ou o cameraroot.", this);

        // Guarda a orientação da lanterna em relação à câmara (tal como a puseste na cena).
        // É a orientação "para a frente" usada quando o braço levanta.
        if (cameraRoot != null)
            lanternReferenceRelative = Quaternion.Inverse(RaisedReference()) * transform.rotation;

        initialized = true;
    }

    /// <summary>Rotação local da lanterna em relação à mão (usada pelo FlashlightArmController).</summary>
    public Quaternion HandLocalRotation => handLocalRotation;

    /// <summary>Orientação que a lanterna deve ter para apontar para a frente com o braço levantado.</summary>
    public Quaternion GetRaisedLanternRotation()
    {
        if (cameraRoot == null) return transform.rotation;
        return RaisedReference() * lanternReferenceRelative * Quaternion.Euler(raisedLanternEuler);
    }

    private Quaternion RaisedReference()
    {
        if (cameraRoot == null) return Quaternion.identity;
        if (!raisedIgnoresPitch) return cameraRoot.rotation;

        Vector3 flat = cameraRoot.forward;
        flat.y = 0f;

        if (flat.sqrMagnitude > 1e-4f)
            lastYaw = Quaternion.LookRotation(flat.normalized, Vector3.up);

        return lastYaw;
    }

    /// <summary>O osso da mão que a lanterna segue (usado pelo ArmPoseController).</summary>
    public Transform HandBone => handBone;

    // Corre mesmo antes de desenhar, depois de TODOS os LateUpdate (animação, IK dos braços,
    // câmara). Assim a lanterna segue sempre a mão na pose final, sem depender da ordem
    // de execução dos scripts.
    private void OnEnable()
    {
        Application.onBeforeRender += Follow;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= Follow;
    }

    private void Follow()
    {
        if (!initialized) return;

        // Lanterna: segue a mão
        if (handBone != null)
        {
            if (followHandPosition)
                transform.position = handBone.TransformPoint(handLocalPosition);

            if (followHandRotation)
                transform.rotation = handBone.rotation * handLocalRotation;
        }

        // Luz: segue a câmara
        if (lightFollowsCamera && lightTransform != null && cameraRoot != null)
        {
            Quaternion target = cameraRoot.rotation * lightCameraRelative * Quaternion.Euler(extraLightRotationEuler);

            lightTransform.rotation = lightSmoothing <= 0f
                ? target
                : Quaternion.Slerp(lightTransform.rotation, target, 1f - Mathf.Exp(-lightSmoothing * Time.deltaTime));
        }
    }

    // ---------------- PROCURAR REFERÊNCIAS ----------------

    private void ResolveReferences()
    {
        if (handBone == null)
            handBone = FindHand(transform.root);

        if (cameraRoot == null)
            cameraRoot = FindCameraRoot(transform.root);

        // Se a lanterna estiver solta na cena (fora do jogador), procura no Detetive
        if ((handBone == null || cameraRoot == null) &&
            RoundManager.Instance != null && RoundManager.Instance.detectivePlayer != null)
        {
            Transform player = RoundManager.Instance.detectivePlayer.transform;

            if (handBone == null) handBone = FindHand(player);
            if (cameraRoot == null) cameraRoot = FindCameraRoot(player);
        }
    }

    private Transform FindHand(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == handBoneName || t.name.EndsWith(":" + handBoneName))
                return t;
        }
        return null;
    }

    private static Transform FindCameraRoot(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLower();
            if (n == "cameraroot" || n == "playercameraroot")
                return t;
        }
        return null;
    }
}*/

/*using UnityEngine;

/// <summary>
/// Põe este script no objeto da LANTERNA (o pai da Light).
///
/// - A LANTERNA segue o osso da mão (posição e rotação), por isso acompanha a animação
///   de andar/respirar e o braço quando levanta. NÃO roda com a câmara.
/// - A LUZ (filha da lanterna) é a única que roda com o cameraroot: ao olhar para
///   baixo ou para cima, o feixe aponta para onde a câmara olha.
///
/// Deixa a lanterna na cena já posicionada junto à mão: o script guarda a posição e a
/// orientação iniciais e mantém-nas durante o jogo.
/// </summary>
public class FlashlightFollow : MonoBehaviour
{
    [Header("Lanterna (segue a mão)")]
    [Tooltip("Osso da mão. Se vazio, procura pelo nome dentro do jogador.")]
    [SerializeField] private Transform handBone;
    [Tooltip("Nome do osso (aceita 'mixamorig:RightHand'). Para a mão esquerda: LeftHand")]
    [SerializeField] private string handBoneName = "RightHand";
    [SerializeField] private bool followHandPosition = true;
    [SerializeField] private bool followHandRotation = true;

    [Header("Luz (aponta para onde a câmara olha)")]
    [Tooltip("A Light, filha da lanterna. Se vazio, usa a primeira Light que encontrar nos filhos.")]
    [SerializeField] private Transform lightTransform;
    [Tooltip("O cameraroot. Se vazio, procura 'cameraroot' / 'PlayerCameraRoot' dentro do jogador.")]
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private bool lightFollowsCamera = true;
    [Tooltip("Suavidade da rotação da luz (0 = instantânea)")]
    [SerializeField] private float lightSmoothing = 20f;
    [Tooltip("Correção extra se a luz não apontar bem para a frente")]
    [SerializeField] private Vector3 extraLightRotationEuler = Vector3.zero;

    private Vector3 handLocalPosition;
    private Quaternion handLocalRotation = Quaternion.identity;
    private Quaternion lightCameraRelative = Quaternion.identity;
    private bool initialized;

    private void Start()
    {
        ResolveReferences();

        if (handBone != null)
        {
            handLocalPosition = handBone.InverseTransformPoint(transform.position);
            handLocalRotation = Quaternion.Inverse(handBone.rotation) * transform.rotation;
        }
        else
        {
            Debug.LogWarning("FlashlightFollow: não encontrei o osso da mão ('" + handBoneName +
                             "'). Arrasta-o para o campo Hand Bone.", this);
        }

        if (lightTransform == null)
        {
            Light l = GetComponentInChildren<Light>(true);
            if (l != null) lightTransform = l.transform;
        }

        if (lightTransform == transform)
        {
            Debug.LogWarning("FlashlightFollow: a Light está no mesmo objeto da lanterna, por isso não dá " +
                             "para rodar só a luz. Põe a Light num objeto filho.", this);
            lightTransform = null;
        }

        if (lightTransform != null && cameraRoot != null)
            lightCameraRelative = Quaternion.Inverse(cameraRoot.rotation) * lightTransform.rotation;
        else if (lightFollowsCamera)
            Debug.LogWarning("FlashlightFollow: falta a Light (filha) ou o cameraroot.", this);

        initialized = true;
    }

    /// <summary>O osso da mão que a lanterna segue (usado pelo ArmPoseController).</summary>
    public Transform HandBone => handBone;

    // Corre mesmo antes de desenhar, depois de TODOS os LateUpdate (animação, IK dos braços,
    // câmara). Assim a lanterna segue sempre a mão na pose final, sem depender da ordem
    // de execução dos scripts.
    private void OnEnable()
    {
        Application.onBeforeRender += Follow;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= Follow;
    }

    private void Follow()
    {
        if (!initialized) return;

        // Lanterna: segue a mão
        if (handBone != null)
        {
            if (followHandPosition)
                transform.position = handBone.TransformPoint(handLocalPosition);

            if (followHandRotation)
                transform.rotation = handBone.rotation * handLocalRotation;
        }

        // Luz: segue a câmara
        if (lightFollowsCamera && lightTransform != null && cameraRoot != null)
        {
            Quaternion target = cameraRoot.rotation * lightCameraRelative * Quaternion.Euler(extraLightRotationEuler);

            lightTransform.rotation = lightSmoothing <= 0f
                ? target
                : Quaternion.Slerp(lightTransform.rotation, target, 1f - Mathf.Exp(-lightSmoothing * Time.deltaTime));
        }
    }

    // ---------------- PROCURAR REFERÊNCIAS ----------------

    private void ResolveReferences()
    {
        if (handBone == null)
            handBone = FindHand(transform.root);

        if (cameraRoot == null)
            cameraRoot = FindCameraRoot(transform.root);

        // Se a lanterna estiver solta na cena (fora do jogador), procura no Cleaner
        if ((handBone == null || cameraRoot == null) &&
            RoundManager.Instance != null && RoundManager.Instance.cleanupPlayer != null)
        {
            Transform player = RoundManager.Instance.cleanupPlayer.transform;

            if (handBone == null) handBone = FindHand(player);
            if (cameraRoot == null) cameraRoot = FindCameraRoot(player);
        }
    }

    private Transform FindHand(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == handBoneName || t.name.EndsWith(":" + handBoneName))
                return t;
        }
        return null;
    }

    private static Transform FindCameraRoot(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLower();
            if (n == "cameraroot" || n == "playercameraroot")
                return t;
        }
        return null;
    }
}*/

