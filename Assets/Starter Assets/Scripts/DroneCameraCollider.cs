using UnityEngine;

/// <summary>
/// Põe este script no objeto raiz do drone (CleanupDrone, o que tem o Rigidbody).
///
/// Cria uma esfera (collider) no ponto da câmara. Como faz parte do Rigidbody do drone, o drone
/// já não consegue empurrar a câmara para dentro do teto ou das paredes: pára quando a esfera toca.
/// Não é preciso criar nada à mão, nem mexer no DroneFlightController.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class DroneCameraCollider : MonoBehaviour
{
    [Tooltip("O PlayerCameraRoot do drone. Se vazio, procura por esse nome dentro do drone.")]
    [SerializeField] private Transform cameraRoot;

    [Header("Tamanho da esfera")]
    [Tooltip("Raio mínimo, em metros")]
    [SerializeField] private float minRadius = 0.3f;
    [Tooltip("Se ligado, o raio nunca é menor do que o near clip da câmara + a margem (evita ver através da parede)")]
    [SerializeField] private bool autoRadiusFromNearClip = true;
    [SerializeField] private float nearClipMargin = 0.08f;

    [Header("Posição")]
    [Tooltip("Liga se a câmara do Cinemachine tiver um afastamento em relação ao PlayerCameraRoot: a esfera segue a câmara real.")]
    [SerializeField] private bool followMainCamera = false;

    [Header("Física")]
    [Tooltip("Evita atravessar paredes finas quando o drone anda depressa")]
    [SerializeField] private bool continuousDetection = true;

    private SphereCollider sphere;
    private Transform sphereTransform;

    private void Awake()
    {
        Rigidbody rb = GetComponent<Rigidbody>();

        if (continuousDetection)
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        if (cameraRoot == null)
            cameraRoot = FindCameraRoot(transform);

        if (cameraRoot == null)
        {
            Debug.LogWarning("DroneCameraCollider: não encontrei o PlayerCameraRoot do drone. " +
                             "Arrasta-o para o campo Camera Root.", this);
            return;
        }

        GameObject go = new GameObject("CameraCollider");
        go.layer = gameObject.layer;
        go.transform.SetParent(cameraRoot, false);
        sphereTransform = go.transform;

        sphere = go.AddComponent<SphereCollider>();
        sphere.radius = ComputeRadius() / MaxScale(go.transform);

        // Sem atrito: a esfera desliza ao longo da parede em vez de ficar presa
        PhysicsMaterial slippery = new PhysicsMaterial("DroneCameraSlide")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        sphere.sharedMaterial = slippery;
    }

    private void LateUpdate()
    {
        if (!followMainCamera || sphereTransform == null) return;

        Camera cam = Camera.main;
        if (cam != null)
            sphereTransform.position = cam.transform.position;
    }

    private float ComputeRadius()
    {
        float radius = minRadius;

        if (autoRadiusFromNearClip)
        {
            Camera cam = Camera.main;
            float near = cam != null ? cam.nearClipPlane : 0.3f;
            radius = Mathf.Max(radius, near + nearClipMargin);
        }

        return radius;
    }

    private static float MaxScale(Transform t)
    {
        Vector3 s = t.lossyScale;
        return Mathf.Max(0.0001f, Mathf.Max(s.x, Mathf.Max(s.y, s.z)));
    }

    private static Transform FindCameraRoot(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLower();
            if (n == "playercameraroot" || n == "cameraroot")
                return t;
        }
        return null;
    }

    // Mostra a esfera no editor (com o drone selecionado)
    private void OnDrawGizmosSelected()
    {
        Transform root = cameraRoot != null ? cameraRoot : FindCameraRoot(transform);
        if (root == null) return;

        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.9f);
        Gizmos.DrawWireSphere(root.position, Mathf.Max(minRadius, 0.3f + nearClipMargin));
    }
}
