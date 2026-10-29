using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

/// <summary>
/// Põe este script no objeto RAIZ do prefab de cada parte do corpo.
/// Regista-se sozinho quando a parte aparece na cena (funciona com partes criadas
/// em runtime). Quando o detetive a agarra, fica marcada como encontrada.
/// Conta como "agarrada" qualquer collider que esteja neste objeto ou nos filhos.
/// Não altera o PickItemsScript: só lê os seus campos públicos.
/// </summary>
public class TargetObjectPickupDetector : MonoBehaviour
{
    // Todas as partes atualmente na cena
    public static readonly List<TargetObjectPickupDetector> All = new List<TargetObjectPickupDetector>();

    // Disparado quando uma peça aparece a meio do jogo (por exemplo, ao desmembrar)
    public static event System.Action<TargetObjectPickupDetector> OnPartEnabled;

    [Tooltip("Opcional. Se vazio, usa o PickItemsScript do detectivePlayer do RoundManager.")]
    [SerializeField] private PickItemsScript detectivePickup;

    public bool Found { get; private set; }

    private StarterAssetsInputs detectiveInputs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);

        // Ignora as peças que já existem quando a cena carrega
        if (Time.timeSinceLevelLoad > 1f)
            OnPartEnabled?.Invoke(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private bool ResolveDetective()
    {
        if (detectivePickup == null && RoundManager.Instance != null &&
            RoundManager.Instance.detectivePlayer != null)
        {
            detectivePickup = RoundManager.Instance.detectivePlayer
                .GetComponentInChildren<PickItemsScript>(true);
        }

        if (detectivePickup == null) return false;

        if (detectiveInputs == null)
            detectiveInputs = detectivePickup.GetComponent<StarterAssetsInputs>();

        return detectiveInputs != null;
    }

    private void Update()
    {
        if (Found) return;
        if (RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.DetectivePhase) return;
        if (!ResolveDetective()) return;

        if (!detectiveInputs.enabled || !detectiveInputs.use) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));

        if (Physics.Raycast(ray, out RaycastHit hit,
                            detectivePickup.pickupRange, detectivePickup.interactLayer))
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                Found = true;

                if (BodyPartTracker.Instance != null)
                    BodyPartTracker.Instance.CheckAllFound();
                else
                    RoundManager.Instance.DetectiveFoundObject(); // sem tracker: 1 parte basta
            }
        }
    }
}
/*using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

/// <summary>
/// Põe este script no PREFAB da parte do corpo (a que é instanciada ao desmembrar),
/// no objeto raiz do prefab que tem o Rigidbody.
/// Regista-se sozinho quando aparece na cena, por isso funciona com partes criadas
/// em runtime. Quando o detetive a agarra, fica marcada como encontrada.
/// Não altera o PickItemsScript: só lê os seus campos públicos.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class TargetObjectPickupDetector : MonoBehaviour
{
    // Todas as partes atualmente na cena
    public static readonly List<TargetObjectPickupDetector> All = new List<TargetObjectPickupDetector>();

    [Tooltip("Opcional. Se vazio, usa o PickItemsScript do detectivePlayer do RoundManager.")]
    [SerializeField] private PickItemsScript detectivePickup;

    public bool Found { get; private set; }

    private Rigidbody rb;
    private StarterAssetsInputs detectiveInputs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private bool ResolveDetective()
    {
        if (detectivePickup == null && RoundManager.Instance != null &&
            RoundManager.Instance.detectivePlayer != null)
        {
            detectivePickup = RoundManager.Instance.detectivePlayer
                .GetComponentInChildren<PickItemsScript>(true);
        }

        if (detectivePickup == null) return false;

        if (detectiveInputs == null)
            detectiveInputs = detectivePickup.GetComponent<StarterAssetsInputs>();

        return detectiveInputs != null;
    }

    private void Update()
    {
        if (Found) return;
        if (RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.DetectivePhase) return;
        if (!ResolveDetective()) return;

        if (!detectiveInputs.enabled || !detectiveInputs.use) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));

        if (Physics.Raycast(ray, out RaycastHit hit,
                            detectivePickup.pickupRange, detectivePickup.interactLayer))
        {
            if (hit.collider.GetComponentInParent<Rigidbody>() == rb)
            {
                Found = true;

                if (BodyPartTracker.Instance != null)
                    BodyPartTracker.Instance.CheckAllFound();
                else
                    RoundManager.Instance.DetectiveFoundObject(); // sem tracker: 1 parte basta
            }
        }
    }
}
*/