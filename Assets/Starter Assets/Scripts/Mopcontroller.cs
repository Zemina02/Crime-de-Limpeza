using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

[RequireComponent(typeof(Rigidbody))]
public class BroomController : MonoBehaviour
{
    [Header("Equipar")]
    [Tooltip("Ponto na mão do Cleaner (filho do PlayerCameraRoot do Cleaner)")]
    [SerializeField] private Transform holder;
    [Tooltip("Opcional. Se vazio, usa o FirstPersonController do Cleaner (via RoundManager).")]
    [SerializeField] private Behaviour controllerToCheck;
    [SerializeField] private float pickupRange = 3f;
    [SerializeField] private float equipSmoothing = 15f;

    [Header("Pose da vassoura na mão (relativa ao Holder)")]
    [SerializeField] private Vector3 holdLocalPosition = Vector3.zero;
    [SerializeField] private Vector3 holdLocalEuler = Vector3.zero;

    [Header("Teclas")]
    [SerializeField] private Key equipKey = Key.E;   // equipar / largar
    [SerializeField] private Key sweepKey = Key.P;   // varrer (manter premida)

    [Header("Varrer")]
    [SerializeField] private float sweepDistance = 0.25f;   // frente/trás
    [SerializeField] private float sweepSide = 0.08f;       // ligeiro movimento lateral
    [SerializeField] private float sweepTilt = 10f;         // inclinação em graus
    [SerializeField] private float sweepSpeed = 6f;         // velocidade do vai-e-vem
    [SerializeField] private float blendSpeed = 10f;        // suavidade ao começar/parar

    [Header("Largar")]
    [SerializeField] private float dropForce = 1.5f;

    private Rigidbody rb;
    private Collider[] colliders;
    private bool equipped;
    private float sweepWeight;
    private float sweepPhase;

    // Lido pelo BroomCleaner: true quando está mesmo a varrer
    public bool IsSweeping => equipped && sweepWeight > 0.5f;

    // True quando a vassoura está na mão do jogador
    public bool IsEquipped => equipped;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();
    }

    private Behaviour autoController;

    // Usa o controlador atribuído; se estiver vazio, procura o FirstPersonController
    // do Cleaner através do RoundManager.
    private bool ControllerActive
    {
        get
        {
            if (controllerToCheck == null && autoController == null &&
                RoundManager.Instance != null && RoundManager.Instance.cleanupPlayer != null)
            {
                autoController = RoundManager.Instance.cleanupPlayer
                    .GetComponentInChildren<FirstPersonController>(true);
            }

            Behaviour c = controllerToCheck != null ? controllerToCheck : autoController;
            return c == null || c.enabled;
        }
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current[equipKey].wasPressedThisFrame && ControllerActive)
        {
            if (equipped) Drop();
            else TryEquip();
        }
    }

    private void LateUpdate()
    {
        if (!equipped) return;
        if (holder == null)
        {
            GameAudioManager.SetBroomSweeping(false);
            return;
        }

        bool sweeping = ControllerActive &&
                        Keyboard.current != null &&
                        Keyboard.current[sweepKey].isPressed;
        GameAudioManager.SetBroomSweeping(sweeping);

        // Mistura suave entre parado (0) e a varrer (1)
        sweepWeight = Mathf.MoveTowards(sweepWeight, sweeping ? 1f : 0f,
                                        blendSpeed * Time.deltaTime);

        if (sweeping)
            sweepPhase += sweepSpeed * Time.deltaTime;

        float wave = Mathf.Sin(sweepPhase) * sweepWeight;       // -1 .. 1
        float sideWave = Mathf.Cos(sweepPhase * 0.5f) * sweepWeight;

        Vector3 targetPos = holdLocalPosition
                          + new Vector3(sideWave * sweepSide, 0f, wave * sweepDistance);

        Quaternion targetRot = Quaternion.Euler(holdLocalEuler)
                             * Quaternion.Euler(wave * sweepTilt, 0f, 0f);

        float t = 1f - Mathf.Exp(-equipSmoothing * Time.deltaTime);
        transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, t);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, t);
    }

    private void TryEquip()
    {
        if (holder == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (Physics.Raycast(ray, out RaycastHit hit, pickupRange, ~0,
                            QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<BroomController>() == this)
        {
            Equip();
        }
    }

    private void Equip()
    {
        equipped = true;
        sweepWeight = 0f;
        sweepPhase = 0f;

        rb.isKinematic = true;
        foreach (var c in colliders) c.enabled = false;

        transform.SetParent(holder, true); // mantém a pose atual e desliza até à mão
    }

    private void Drop()
    {
        equipped = false;
        GameAudioManager.SetBroomSweeping(false);

        transform.SetParent(null, true);

        foreach (var c in colliders) c.enabled = true;
        rb.isKinematic = false;
        rb.linearVelocity = Camera.main != null
            ? Camera.main.transform.forward * dropForce
            : Vector3.zero;
    }
}

/*using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

[RequireComponent(typeof(Rigidbody))]
public class BroomController : MonoBehaviour
{
    [Header("Equipar")]
    [Tooltip("Ponto na mão do Cleaner (filho do PlayerCameraRoot do Cleaner)")]
    [SerializeField] private Transform holder;
    [Tooltip("Opcional. Se vazio, usa o FirstPersonController do Cleaner (via RoundManager).")]
    [SerializeField] private Behaviour controllerToCheck;
    [SerializeField] private float pickupRange = 3f;
    [SerializeField] private float equipSmoothing = 15f;

    [Header("Pose da vassoura na mão (relativa ao Holder)")]
    [SerializeField] private Vector3 holdLocalPosition = Vector3.zero;
    [SerializeField] private Vector3 holdLocalEuler = Vector3.zero;

    [Header("Teclas")]
    [SerializeField] private Key equipKey = Key.E;   // equipar / largar
    [SerializeField] private Key sweepKey = Key.P;   // varrer (manter premida)

    [Header("Varrer")]
    [SerializeField] private float sweepDistance = 0.25f;   // frente/trás
    [SerializeField] private float sweepSide = 0.08f;       // ligeiro movimento lateral
    [SerializeField] private float sweepTilt = 10f;         // inclinação em graus
    [SerializeField] private float sweepSpeed = 6f;         // velocidade do vai-e-vem
    [SerializeField] private float blendSpeed = 10f;        // suavidade ao começar/parar

    [Header("Largar")]
    [SerializeField] private float dropForce = 1.5f;

    private Rigidbody rb;
    private Collider[] colliders;
    private bool equipped;
    private float sweepWeight;
    private float sweepPhase;

    // Lido pelo BroomCleaner: true quando está mesmo a varrer
    public bool IsSweeping => equipped && sweepWeight > 0.5f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();
    }

    private Behaviour autoController;

    // Usa o controlador atribuído; se estiver vazio, procura o FirstPersonController
    // do Cleaner através do RoundManager.
    private bool ControllerActive
    {
        get
        {
            if (controllerToCheck == null && autoController == null &&
                RoundManager.Instance != null && RoundManager.Instance.cleanupPlayer != null)
            {
                autoController = RoundManager.Instance.cleanupPlayer
                    .GetComponentInChildren<FirstPersonController>(true);
            }

            Behaviour c = controllerToCheck != null ? controllerToCheck : autoController;
            return c == null || c.enabled;
        }
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current[equipKey].wasPressedThisFrame && ControllerActive)
        {
            if (equipped) Drop();
            else TryEquip();
        }
    }

    private void LateUpdate()
    {
        if (!equipped || holder == null) return;

        bool sweeping = ControllerActive &&
                        Keyboard.current != null &&
                        Keyboard.current[sweepKey].isPressed;

        // Mistura suave entre parado (0) e a varrer (1)
        sweepWeight = Mathf.MoveTowards(sweepWeight, sweeping ? 1f : 0f,
                                        blendSpeed * Time.deltaTime);

        if (sweeping)
            sweepPhase += sweepSpeed * Time.deltaTime;

        float wave = Mathf.Sin(sweepPhase) * sweepWeight;       // -1 .. 1
        float sideWave = Mathf.Cos(sweepPhase * 0.5f) * sweepWeight;

        Vector3 targetPos = holdLocalPosition
                          + new Vector3(sideWave * sweepSide, 0f, wave * sweepDistance);

        Quaternion targetRot = Quaternion.Euler(holdLocalEuler)
                             * Quaternion.Euler(wave * sweepTilt, 0f, 0f);

        float t = 1f - Mathf.Exp(-equipSmoothing * Time.deltaTime);
        transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, t);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, t);
    }

    private void TryEquip()
    {
        if (holder == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (Physics.Raycast(ray, out RaycastHit hit, pickupRange, ~0,
                            QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<BroomController>() == this)
        {
            Equip();
        }
    }

    private void Equip()
    {
        equipped = true;
        sweepWeight = 0f;
        sweepPhase = 0f;

        rb.isKinematic = true;
        foreach (var c in colliders) c.enabled = false;

        transform.SetParent(holder, true); // mantém a pose atual e desliza até à mão
    }

    private void Drop()
    {
        equipped = false;

        transform.SetParent(null, true);

        foreach (var c in colliders) c.enabled = true;
        rb.isKinematic = false;
        rb.linearVelocity = Camera.main != null
            ? Camera.main.transform.forward * dropForce
            : Vector3.zero;
    }
}*/

/*using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

[RequireComponent(typeof(Rigidbody))]
public class Mopcontroller : MonoBehaviour
{
    [Header("Equipar")]
    [Tooltip("Ponto na mão do Cleaner (filho do PlayerCameraRoot do Cleaner)")]
    [SerializeField] private Transform holder;
    [Tooltip("Opcional. Se vazio, usa o FirstPersonController do Cleaner (via RoundManager).")]
    [SerializeField] private Behaviour controllerToCheck;
    [SerializeField] private float pickupRange = 3f;
    [SerializeField] private float equipSmoothing = 15f;

    [Header("Pose da vassoura na mão (relativa ao Holder)")]
    [SerializeField] private Vector3 holdLocalPosition = Vector3.zero;
    [SerializeField] private Vector3 holdLocalEuler = Vector3.zero;

    [Header("Teclas")]
    [SerializeField] private Key equipKey = Key.E;   // equipar / largar
    [SerializeField] private Key sweepKey = Key.P;   // varrer (manter premida)

    [Header("Varrer")]
    [SerializeField] private float sweepDistance = 0.25f;   // frente/trás
    [SerializeField] private float sweepSide = 0.08f;       // ligeiro movimento lateral
    [SerializeField] private float sweepTilt = 10f;         // inclinação em graus
    [SerializeField] private float sweepSpeed = 6f;         // velocidade do vai-e-vem
    [SerializeField] private float blendSpeed = 10f;        // suavidade ao começar/parar

    [Header("Largar")]
    [SerializeField] private float dropForce = 1.5f;

    private Rigidbody rb;
    private Collider[] colliders;
    private bool equipped;
    private float sweepWeight;
    private float sweepPhase;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();
    }

    private Behaviour autoController;

    // Usa o controlador atribuído; se estiver vazio, procura o FirstPersonController
    // do Cleaner através do RoundManager.
    private bool ControllerActive
    {
        get
        {
            if (controllerToCheck == null && autoController == null &&
                RoundManager.Instance != null && RoundManager.Instance.cleanupPlayer != null)
            {
                autoController = RoundManager.Instance.cleanupPlayer
                    .GetComponentInChildren<FirstPersonController>(true);
            }

            Behaviour c = controllerToCheck != null ? controllerToCheck : autoController;
            return c == null || c.enabled;
        }
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current[equipKey].wasPressedThisFrame && ControllerActive)
        {
            if (equipped) Drop();
            else TryEquip();
        }
    }

    private void LateUpdate()
    {
        if (!equipped || holder == null) return;

        bool sweeping = ControllerActive &&
                        Keyboard.current != null &&
                        Keyboard.current[sweepKey].isPressed;

        // Mistura suave entre parado (0) e a varrer (1)
        sweepWeight = Mathf.MoveTowards(sweepWeight, sweeping ? 1f : 0f,
                                        blendSpeed * Time.deltaTime);

        if (sweeping)
            sweepPhase += sweepSpeed * Time.deltaTime;

        float wave = Mathf.Sin(sweepPhase) * sweepWeight;       // -1 .. 1
        float sideWave = Mathf.Cos(sweepPhase * 0.5f) * sweepWeight;

        Vector3 targetPos = holdLocalPosition
                          + new Vector3(sideWave * sweepSide, 0f, wave * sweepDistance);

        Quaternion targetRot = Quaternion.Euler(holdLocalEuler)
                             * Quaternion.Euler(wave * sweepTilt, 0f, 0f);

        float t = 1f - Mathf.Exp(-equipSmoothing * Time.deltaTime);
        transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, t);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, t);
    }

    private void TryEquip()
    {
        if (holder == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (Physics.Raycast(ray, out RaycastHit hit, pickupRange, ~0,
                            QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<Mopcontroller>() == this)
        {
            Equip();
        }
    }

    private void Equip()
    {
        equipped = true;
        sweepWeight = 0f;
        sweepPhase = 0f;

        rb.isKinematic = true;
        foreach (var c in colliders) c.enabled = false;

        transform.SetParent(holder, true); // mantém a pose atual e desliza até à mão
    }

    private void Drop()
    {
        equipped = false;

        transform.SetParent(null, true);

        foreach (var c in colliders) c.enabled = true;
        rb.isKinematic = false;
        rb.linearVelocity = Camera.main != null
            ? Camera.main.transform.forward * dropForce
            : Vector3.zero;
    }
}
*/