using UnityEngine;
using StarterAssets;

/// <summary>
/// Põe este script no OBJETO PROCURADO (o que tem o Rigidbody).
/// Quando o detetive carrega no botão de agarrar a olhar para este objeto,
/// dentro do alcance do PickItemsScript dele, mostra o ecrã de vitória.
/// Não altera o PickItemsScript: só lê os seus campos públicos.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class TargetObjectPickupDetector : MonoBehaviour
{
    [Tooltip("O PickItemsScript que está no Detetive")]
    [SerializeField] private PickItemsScript detectivePickup;

    private Rigidbody rb;
    private StarterAssetsInputs detectiveInputs;
    private bool triggered;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        if (detectivePickup != null)
            detectiveInputs = detectivePickup.GetComponent<StarterAssetsInputs>();
    }

    private void Update()
    {
        if (triggered || detectivePickup == null || detectiveInputs == null) return;
        if (RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.DetectivePhase) return;

        // O detetive tem de estar ativo e a carregar no botão de agarrar
        if (!detectiveInputs.enabled || !detectiveInputs.use) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        // Mesmo raio e mesmos parâmetros que o PickItemsScript usa para agarrar
        Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));

        if (Physics.Raycast(ray, out RaycastHit hit,
                            detectivePickup.pickupRange, detectivePickup.interactLayer))
        {
            if (hit.collider.GetComponentInParent<Rigidbody>() == rb)
            {
                triggered = true;
                RoundManager.Instance.DetectiveFoundObject();
            }
        }
    }
}