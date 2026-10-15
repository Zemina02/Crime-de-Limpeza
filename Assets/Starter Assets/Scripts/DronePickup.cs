using UnityEngine;
using UnityEngine.InputSystem;

public class DronePickup : MonoBehaviour
{
    [Header("Referências")]
    [Tooltip("O DroneFlightController. O pickup só funciona quando ele está ativo.")]
    [SerializeField] private DroneFlightController droneController;

    [Header("Pickup")]
    [SerializeField] private LayerMask interactLayer = ~0;
    [SerializeField] private float pickupRange = 3f;
    [SerializeField] private float leaveRange = 5f;

    [Header("Physics Hold")]
    [SerializeField] private float holdDistance = 2.5f;
    [SerializeField] private float springStrength = 80f;
    [SerializeField] private float damping = 15f;
    [SerializeField] private float maxForce = 300f;

    private Rigidbody targetRb;
    private Collider[] targetColliders;
    private Collider[] droneColliders;
    private Quaternion savedRotation;

    private void Awake()
    {
        if (droneController == null)
            droneController = GetComponent<DroneFlightController>();

        droneColliders = GetComponentsInChildren<Collider>();
    }

    private void Update()
    {
        // Se o drone deixou de ser controlado, larga o que tiver na mão
        if (droneController != null && !droneController.enabled)
        {
            if (targetRb != null) ReleaseObject();
            return;
        }

        if (Mouse.current == null) return;

        bool pressed = Mouse.current.leftButton.isPressed;

        if (pressed && targetRb == null)
            TryPickup();
        else if (!pressed && targetRb != null)
            ReleaseObject();
    }

    private void FixedUpdate()
    {
        if (targetRb != null)
            HoldObject();
    }

    private void TryPickup()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (!Physics.Raycast(ray, out RaycastHit hit, pickupRange, interactLayer,
                             QueryTriggerInteraction.Ignore))
            return;

        Rigidbody rb = hit.collider.GetComponentInParent<Rigidbody>();
        if (rb == null || rb.isKinematic) return;
        if (rb.gameObject == gameObject) return; // não agarra o próprio drone

        // Vitória do detetive ao agarrar o objeto procurado (só na DetectivePhase,
        // por isso o drone, que é usado na CleanupPhase, nunca a ativa)
        if (RoundManager.Instance != null &&
            RoundManager.Instance.currentState == RoundState.DetectivePhase &&
            rb.CompareTag("TargetObject"))
        {
            RoundManager.Instance.DetectiveFoundObject();
        }

        targetRb = rb;
        targetRb.useGravity = true;
        targetRb.linearVelocity = Vector3.zero;
        targetRb.angularVelocity = Vector3.zero;
        savedRotation = targetRb.rotation;

        // O objeto agarrado não empurra o drone (evita que o drone seja
        // atirado para trás ao puxar o objeto)
        targetColliders = targetRb.GetComponentsInChildren<Collider>();
        SetIgnoreCollisions(true);
    }

    private void HoldObject()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 targetPosition = cam.transform.position + cam.transform.forward * holdDistance;
        Vector3 positionError = targetPosition - targetRb.position;

        Vector3 force = positionError * springStrength - targetRb.linearVelocity * damping;
        force = Vector3.ClampMagnitude(force, maxForce);

        targetRb.AddForce(force, ForceMode.Force);
        targetRb.MoveRotation(savedRotation);

        // Distância ao quadrado comparada com leaveRange ao quadrado
        if ((targetRb.position - cam.transform.position).sqrMagnitude > leaveRange * leaveRange)
            ReleaseObject();
    }

    private void ReleaseObject()
    {
        SetIgnoreCollisions(false);
        targetRb = null;
        targetColliders = null;
    }

    private void SetIgnoreCollisions(bool ignore)
    {
        if (targetColliders == null || droneColliders == null) return;

        foreach (var t in targetColliders)
        {
            if (t == null) continue;
            foreach (var d in droneColliders)
                if (d != null)
                    Physics.IgnoreCollision(t, d, ignore);
        }
    }

    private void OnDisable()
    {
        if (targetRb != null) ReleaseObject();
    }
}
