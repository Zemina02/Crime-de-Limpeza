
using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

/// <summary>
/// DETETIVE. Põe este script no objeto do detetive que tem o Animator e o FirstPersonController
/// (o equivalente ao Orc Idle do Cleaner).
///
/// Enquanto carregas na tecla (R por defeito), levanta o braço que segura a lanterna (deteta
/// sozinho se é o direito ou o esquerdo) e roda a mão para que a lanterna aponte PARA A FRENTE,
/// na direção para onde o jogador olha na horizontal.
/// </summary>
[DefaultExecutionOrder(200)] // depois da animação e do FirstPersonController
public class FlashlightArmController : MonoBehaviour
{
    public enum RaiseArm { Auto, Right, Left }

    [Header("Referências (automáticas se ficarem vazias)")]
    [SerializeField] private Transform cameraRoot;
    [Tooltip("A lanterna (FlashlightFollow). Se vazio, procura primeiro dentro deste jogador.")]
    [SerializeField] private FlashlightFollow flashlight;
    [Tooltip("Só mexe no braço quando este controlador está ativo (o FirstPersonController do detetive)")]
    [SerializeField] private Behaviour controllerToCheck;

    [Header("Ossos (automático para Mixamo)")]
    [SerializeField] private Transform rightUpperArm;
    [SerializeField] private Transform rightForeArm;
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform leftUpperArm;
    [SerializeField] private Transform leftForeArm;
    [SerializeField] private Transform leftHand;

    [Header("Levantar a lanterna")]
    [SerializeField] private Key raiseKey = Key.R;
    [Tooltip("Se ligado, carregar alterna entre levantar e baixar. Se desligado, só levanta enquanto carregas.")]
    [SerializeField] private bool toggleInsteadOfHold = false;
    [Tooltip("Auto = o braço que tem a lanterna (a mão que o FlashlightFollow segue)")]
    [SerializeField] private RaiseArm raiseArm = RaiseArm.Auto;
    [Tooltip("Onde fica a mão, relativamente ao cameraroot (x = direita, y = cima, z = frente). Para o braço esquerdo o x é espelhado.")]
    [SerializeField] private Vector3 raisePositionLocal = new Vector3(0.25f, 0.1f, 0.55f);
    [Tooltip("Para onde aponta o cotovelo (relativo ao cameraroot). Baixo e para fora dobra o braço.")]
    [SerializeField] private Vector3 raisePoleLocal = new Vector3(0.45f, -0.35f, -0.1f);

    [Header("Orientação da lanterna (com o braço levantado)")]
    [Tooltip("Só a LANTERNA roda para apontar para a frente. A mão fica na pose do IK, sem rodar.")]
    [SerializeField] private bool rotateLanternWhenRaised = true;
    [Tooltip("Roda também a mão para acompanhar a lanterna (pode ficar com a mão estranha)")]
    [SerializeField] private bool alsoRotateHand = false;
    [Tooltip("Correção extra da rotação da mão (só se 'Also Rotate Hand' estiver ligado)")]
    [SerializeField] private Vector3 extraHandEuler = Vector3.zero;

    [Header("Transição")]
    [Tooltip("Velocidade para levantar/baixar o braço (5 = cerca de 0,2 s)")]
    [SerializeField] private float blendSpeed = 5f;

    private bool raised;
    private float weight;
    private bool raiseLeft;
    private bool raiseResolved;
    private int resolveAttempts;

    private void Start()
    {
        if (controllerToCheck == null)
            controllerToCheck = GetComponent<FirstPersonController>();

        if (cameraRoot == null)
            cameraRoot = ArmIK.FindCameraRoot(transform.root);

        if (flashlight == null)
            flashlight = transform.root.GetComponentInChildren<FlashlightFollow>(true);

        rightUpperArm = rightUpperArm != null ? rightUpperArm : ArmIK.FindBone(transform, transform.root, "RightArm");
        rightForeArm = rightForeArm != null ? rightForeArm : ArmIK.FindBone(transform, transform.root, "RightForeArm");
        rightHand = rightHand != null ? rightHand : ArmIK.FindBone(transform, transform.root, "RightHand");
        leftUpperArm = leftUpperArm != null ? leftUpperArm : ArmIK.FindBone(transform, transform.root, "LeftArm");
        leftForeArm = leftForeArm != null ? leftForeArm : ArmIK.FindBone(transform, transform.root, "LeftForeArm");
        leftHand = leftHand != null ? leftHand : ArmIK.FindBone(transform, transform.root, "LeftHand");

        if (rightUpperArm == null || rightForeArm == null || rightHand == null ||
            leftUpperArm == null || leftForeArm == null || leftHand == null)
            Debug.LogWarning("FlashlightArmController: não encontrei todos os ossos dos braços. Arrasta-os para os campos.", this);

        if (cameraRoot == null)
            Debug.LogWarning("FlashlightArmController: não encontrei o cameraroot. Arrasta-o para o campo.", this);
    }

    private void LateUpdate()
    {
        if (cameraRoot == null) return;

        ResolveRaiseArm();

        bool active = controllerToCheck == null || controllerToCheck.enabled;

        if (!active)
        {
            raised = false;
        }
        else if (Keyboard.current != null)
        {
            if (toggleInsteadOfHold)
            {
                if (Keyboard.current[raiseKey].wasPressedThisFrame) raised = !raised;
            }
            else
            {
                raised = Keyboard.current[raiseKey].isPressed;
            }
        }

        weight = Mathf.MoveTowards(weight, raised ? 1f : 0f, blendSpeed * Time.deltaTime);

        // Diz à lanterna o quanto deve rodar para a frente (0 = segue a mão)
        if (flashlight != null)
            flashlight.RaiseBlend = rotateLanternWhenRaised ? weight * weight * (3f - 2f * weight) : 0f;

        if (weight <= 0.001f) return;

        Transform upper = raiseLeft ? leftUpperArm : rightUpperArm;
        Transform fore = raiseLeft ? leftForeArm : rightForeArm;
        Transform hand = raiseLeft ? leftHand : rightHand;

        Vector3 target = cameraRoot.TransformPoint(ArmIK.Mirror(raisePositionLocal, raiseLeft));
        Vector3 pole = cameraRoot.TransformPoint(ArmIK.Mirror(raisePoleLocal, raiseLeft));

        // Roda a mão para que a LANTERNA fique a apontar para a frente:
        // lanterna = mão * rotaçãoLocalDaLanterna  =>  mão = lanternaDesejada * inversa(rotaçãoLocal)
        bool match = alsoRotateHand && flashlight != null;
        Quaternion handRot = Quaternion.identity;

        if (match)
        {
            handRot = flashlight.GetRaisedLanternRotation()
                      * Quaternion.Inverse(flashlight.HandLocalRotation)
                      * Quaternion.Euler(extraHandEuler);
        }

        ArmIK.Apply(upper, fore, hand, weight, target, pole, match, handRot);
    }

    // Descobre que braço segura a lanterna: o da mão que o FlashlightFollow segue
    private void ResolveRaiseArm()
    {
        if (raiseResolved) return;

        if (raiseArm != RaiseArm.Auto)
        {
            raiseLeft = raiseArm == RaiseArm.Left;
            raiseResolved = true;
            return;
        }

        if (resolveAttempts++ > 120) // desiste: fica o braço direito
        {
            raiseResolved = true;
            return;
        }

        if (flashlight == null || flashlight.HandBone == null) return; // tenta no frame seguinte

        Transform fh = flashlight.HandBone;
        raiseLeft = leftHand != null && (fh == leftHand || fh.IsChildOf(leftHand));
        raiseResolved = true;
    }
}

/*using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

/// <summary>
/// DETETIVE. Põe este script no objeto do detetive que tem o Animator e o FirstPersonController
/// (o equivalente ao Orc Idle do Cleaner).
///
/// Enquanto carregas na tecla (R por defeito), levanta o braço que segura a lanterna (deteta
/// sozinho se é o direito ou o esquerdo) e roda a mão para que a lanterna aponte PARA A FRENTE,
/// na direção para onde o jogador olha na horizontal.
/// </summary>
[DefaultExecutionOrder(200)] // depois da animação e do FirstPersonController
public class FlashlightArmController : MonoBehaviour
{
    public enum RaiseArm { Auto, Right, Left }

    [Header("Referências (automáticas se ficarem vazias)")]
    [SerializeField] private Transform cameraRoot;
    [Tooltip("A lanterna (FlashlightFollow). Se vazio, procura primeiro dentro deste jogador.")]
    [SerializeField] private FlashlightFollow flashlight;
    [Tooltip("Só mexe no braço quando este controlador está ativo (o FirstPersonController do detetive)")]
    [SerializeField] private Behaviour controllerToCheck;

    [Header("Ossos (automático para Mixamo)")]
    [SerializeField] private Transform rightUpperArm;
    [SerializeField] private Transform rightForeArm;
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform leftUpperArm;
    [SerializeField] private Transform leftForeArm;
    [SerializeField] private Transform leftHand;

    [Header("Levantar a lanterna")]
    [SerializeField] private Key raiseKey = Key.R;
    [Tooltip("Se ligado, carregar alterna entre levantar e baixar. Se desligado, só levanta enquanto carregas.")]
    [SerializeField] private bool toggleInsteadOfHold = false;
    [Tooltip("Auto = o braço que tem a lanterna (a mão que o FlashlightFollow segue)")]
    [SerializeField] private RaiseArm raiseArm = RaiseArm.Auto;
    [Tooltip("Onde fica a mão, relativamente ao cameraroot (x = direita, y = cima, z = frente). Para o braço esquerdo o x é espelhado.")]
    [SerializeField] private Vector3 raisePositionLocal = new Vector3(0.25f, 0.1f, 0.55f);
    [Tooltip("Para onde aponta o cotovelo (relativo ao cameraroot). Baixo e para fora dobra o braço.")]
    [SerializeField] private Vector3 raisePoleLocal = new Vector3(0.45f, -0.35f, -0.1f);

    [Header("Orientação da lanterna")]
    [Tooltip("Roda a mão para a lanterna apontar para a frente (usa a orientação que deste à lanterna na cena)")]
    [SerializeField] private bool orientLanternForward = true;
    [Tooltip("Correção extra da rotação da mão, se a lanterna ficar torta")]
    [SerializeField] private Vector3 extraHandEuler = Vector3.zero;

    [Header("Transição")]
    [Tooltip("Velocidade para levantar/baixar o braço (5 = cerca de 0,2 s)")]
    [SerializeField] private float blendSpeed = 5f;

    private bool raised;
    private float weight;
    private bool raiseLeft;
    private bool raiseResolved;
    private int resolveAttempts;

    private void Start()
    {
        if (controllerToCheck == null)
            controllerToCheck = GetComponent<FirstPersonController>();

        if (cameraRoot == null)
            cameraRoot = ArmIK.FindCameraRoot(transform.root);

        if (flashlight == null)
            flashlight = transform.root.GetComponentInChildren<FlashlightFollow>(true);

        rightUpperArm = rightUpperArm != null ? rightUpperArm : ArmIK.FindBone(transform, transform.root, "RightArm");
        rightForeArm = rightForeArm != null ? rightForeArm : ArmIK.FindBone(transform, transform.root, "RightForeArm");
        rightHand = rightHand != null ? rightHand : ArmIK.FindBone(transform, transform.root, "RightHand");
        leftUpperArm = leftUpperArm != null ? leftUpperArm : ArmIK.FindBone(transform, transform.root, "LeftArm");
        leftForeArm = leftForeArm != null ? leftForeArm : ArmIK.FindBone(transform, transform.root, "LeftForeArm");
        leftHand = leftHand != null ? leftHand : ArmIK.FindBone(transform, transform.root, "LeftHand");

        if (rightUpperArm == null || rightForeArm == null || rightHand == null ||
            leftUpperArm == null || leftForeArm == null || leftHand == null)
            Debug.LogWarning("FlashlightArmController: não encontrei todos os ossos dos braços. Arrasta-os para os campos.", this);

        if (cameraRoot == null)
            Debug.LogWarning("FlashlightArmController: não encontrei o cameraroot. Arrasta-o para o campo.", this);
    }

    private void LateUpdate()
    {
        if (cameraRoot == null) return;

        ResolveRaiseArm();

        bool active = controllerToCheck == null || controllerToCheck.enabled;

        if (!active)
        {
            raised = false;
        }
        else if (Keyboard.current != null)
        {
            if (toggleInsteadOfHold)
            {
                if (Keyboard.current[raiseKey].wasPressedThisFrame) raised = !raised;
            }
            else
            {
                raised = Keyboard.current[raiseKey].isPressed;
            }
        }

        weight = Mathf.MoveTowards(weight, raised ? 1f : 0f, blendSpeed * Time.deltaTime);
        if (weight <= 0.001f) return;

        Transform upper = raiseLeft ? leftUpperArm : rightUpperArm;
        Transform fore = raiseLeft ? leftForeArm : rightForeArm;
        Transform hand = raiseLeft ? leftHand : rightHand;

        Vector3 target = cameraRoot.TransformPoint(ArmIK.Mirror(raisePositionLocal, raiseLeft));
        Vector3 pole = cameraRoot.TransformPoint(ArmIK.Mirror(raisePoleLocal, raiseLeft));

        // Roda a mão para que a LANTERNA fique a apontar para a frente:
        // lanterna = mão * rotaçãoLocalDaLanterna  =>  mão = lanternaDesejada * inversa(rotaçãoLocal)
        bool match = orientLanternForward && flashlight != null;
        Quaternion handRot = Quaternion.identity;

        if (match)
        {
            handRot = flashlight.GetRaisedLanternRotation()
                      * Quaternion.Inverse(flashlight.HandLocalRotation)
                      * Quaternion.Euler(extraHandEuler);
        }

        ArmIK.Apply(upper, fore, hand, weight, target, pole, match, handRot);
    }

    // Descobre que braço segura a lanterna: o da mão que o FlashlightFollow segue
    private void ResolveRaiseArm()
    {
        if (raiseResolved) return;

        if (raiseArm != RaiseArm.Auto)
        {
            raiseLeft = raiseArm == RaiseArm.Left;
            raiseResolved = true;
            return;
        }

        if (resolveAttempts++ > 120) // desiste: fica o braço direito
        {
            raiseResolved = true;
            return;
        }

        if (flashlight == null || flashlight.HandBone == null) return; // tenta no frame seguinte

        Transform fh = flashlight.HandBone;
        raiseLeft = leftHand != null && (fh == leftHand || fh.IsChildOf(leftHand));
        raiseResolved = true;
    }
}*/