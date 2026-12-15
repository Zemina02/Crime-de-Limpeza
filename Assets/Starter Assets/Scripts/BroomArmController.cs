using UnityEngine;
using StarterAssets;

/// <summary>
/// CLEANER. Põe este script no Orc Idle do Cleaner (o objeto do Animator e do FirstPersonController).
///
/// Com a vassoura equipada, as duas mãos agarram o cabo (GripRight e GripLeft). Como esses
/// pontos são filhos da vassoura, os braços acompanham a animação de varrer.
///
/// Na vassoura, cria dois objetos vazios filhos chamados GripRight e GripLeft e põe-nos no cabo,
/// onde as mãos agarram.
/// </summary>
[DefaultExecutionOrder(200)] // depois da animação, do FirstPersonController e da BroomController
public class BroomArmController : MonoBehaviour
{
    [Header("Referências (automáticas se ficarem vazias)")]
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private BroomController broom;
    [Tooltip("Só mexe nos braços quando este controlador está ativo (o FirstPersonController do Cleaner)")]
    [SerializeField] private Behaviour controllerToCheck;

    [Header("Ossos (automático para Mixamo)")]
    [SerializeField] private Transform rightUpperArm;
    [SerializeField] private Transform rightForeArm;
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform leftUpperArm;
    [SerializeField] private Transform leftForeArm;
    [SerializeField] private Transform leftHand;

    [Header("Pontos de agarrar (filhos da vassoura)")]
    [SerializeField] private Transform broomGripRight;
    [SerializeField] private Transform broomGripLeft;
    [Tooltip("Para onde apontam os cotovelos (relativo ao cameraroot). Baixo e para fora.")]
    [SerializeField] private Vector3 rightElbowPoleLocal = new Vector3(0.45f, -0.45f, -0.15f);
    [SerializeField] private Vector3 leftElbowPoleLocal = new Vector3(-0.45f, -0.45f, -0.15f);

    [Header("Rotação das mãos")]
    [SerializeField] private bool matchGripRotation = false;
    [SerializeField] private Vector3 rightGripHandEuler = Vector3.zero;
    [SerializeField] private Vector3 leftGripHandEuler = Vector3.zero;

    [Header("Transição")]
    [Tooltip("Velocidade para agarrar/largar (5 = cerca de 0,2 s)")]
    [SerializeField] private float blendSpeed = 5f;

    private float weight;
    private bool warnedGrips;

    private void Start()
    {
        if (controllerToCheck == null)
            controllerToCheck = GetComponent<FirstPersonController>();

        if (cameraRoot == null)
            cameraRoot = ArmIK.FindCameraRoot(transform.root);

        if (broom == null)
            broom = FindFirstObjectByType<BroomController>();

        rightUpperArm = rightUpperArm != null ? rightUpperArm : ArmIK.FindBone(transform, transform.root, "RightArm");
        rightForeArm = rightForeArm != null ? rightForeArm : ArmIK.FindBone(transform, transform.root, "RightForeArm");
        rightHand = rightHand != null ? rightHand : ArmIK.FindBone(transform, transform.root, "RightHand");
        leftUpperArm = leftUpperArm != null ? leftUpperArm : ArmIK.FindBone(transform, transform.root, "LeftArm");
        leftForeArm = leftForeArm != null ? leftForeArm : ArmIK.FindBone(transform, transform.root, "LeftForeArm");
        leftHand = leftHand != null ? leftHand : ArmIK.FindBone(transform, transform.root, "LeftHand");

        if (rightUpperArm == null || rightForeArm == null || rightHand == null ||
            leftUpperArm == null || leftForeArm == null || leftHand == null)
            Debug.LogWarning("BroomArmController: não encontrei todos os ossos dos braços. Arrasta-os para os campos.", this);

        if (cameraRoot == null)
            Debug.LogWarning("BroomArmController: não encontrei o cameraroot. Arrasta-o para o campo.", this);

        if (broom != null)
        {
            if (broomGripRight == null) broomGripRight = FindChildByName(broom.transform, "GripRight");
            if (broomGripLeft == null) broomGripLeft = FindChildByName(broom.transform, "GripLeft");
        }
    }

    private void LateUpdate()
    {
        if (cameraRoot == null) return;

        bool active = controllerToCheck == null || controllerToCheck.enabled;
        bool grips = broomGripRight != null && broomGripLeft != null;
        bool held = active && broom != null && broom.IsEquipped && grips;

        if (active && broom != null && broom.IsEquipped && !grips && !warnedGrips)
        {
            warnedGrips = true;
            Debug.LogWarning("BroomArmController: faltam os pontos de agarrar da vassoura. Cria dois objetos vazios " +
                             "filhos da vassoura chamados GripRight e GripLeft, no cabo.", this);
        }

        weight = Mathf.MoveTowards(weight, held ? 1f : 0f, blendSpeed * Time.deltaTime);
        if (weight <= 0.001f || !grips) return;

        ArmIK.Apply(rightUpperArm, rightForeArm, rightHand, weight,
                    broomGripRight.position,
                    cameraRoot.TransformPoint(rightElbowPoleLocal),
                    matchGripRotation,
                    broomGripRight.rotation * Quaternion.Euler(rightGripHandEuler));

        ArmIK.Apply(leftUpperArm, leftForeArm, leftHand, weight,
                    broomGripLeft.position,
                    cameraRoot.TransformPoint(leftElbowPoleLocal),
                    matchGripRotation,
                    broomGripLeft.rotation * Quaternion.Euler(leftGripHandEuler));
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == childName)
                return t;
        }
        return null;
    }
}
