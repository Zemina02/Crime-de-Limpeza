using UnityEngine;
using UnityEngine.InputSystem; // NOVO (Corta)

namespace StarterAssets
{
    public class Dismebrar : MonoBehaviour
    {
        [Header("Detecao")]
        public LayerMask interactLayer;
        public float dismemberRange = 5f;
        private Transform targetTransform;

        [Header("Fisica")]
        public float upwardForce = 2f;
        public float forwardForce = 3f;

        private StarterAssetsInputs _input;
        private Camera _mainCamera;
        private bool useWasPressed;

        public GameObject HeadPrefab;
        public GameObject LarmPrefab;
        public GameObject RarmPrefab;
        public GameObject LlegPrefab;
        public GameObject RlegPrefab;

        // NOVO (Corta)
        private PlayerInventory inventory;
        private PlayerInput playerInput;
        private SeparableBodyPart[] cuttableParts = new SeparableBodyPart[0];
        private bool showCutLabels;
        private float nextPartScan;
        private GUIStyle cutLabelStyle;

        private void Start()
        {
            _input = GetComponent<StarterAssetsInputs>();

            // NOVO (Corta)
            inventory = GetComponent<PlayerInventory>();
            playerInput = GetComponent<PlayerInput>();
        }

        // NOVO (Corta)
        private void Update()
        {
            _mainCamera = Camera.main;
            showCutLabels = IsAxeEquipped();

            if (!showCutLabels || Time.time < nextPartScan)
                return;

            cuttableParts =
                FindObjectsByType<SeparableBodyPart>(FindObjectsSortMode.None);

            nextPartScan = Time.time + 0.5f;
        }

        // NOVO (Corta)
        private bool IsAxeEquipped()
        {
            if (playerInput == null || !playerInput.enabled)
                return false;

            if (inventory == null || inventory.EquippedObject == null)
                return false;

            ItemData selectedItem = inventory.GetSelectedItem();

            return selectedItem != null &&
                   selectedItem.action is AxeDismemberAction;
        }

        // NOVO (Corta)
        private void OnGUI()
        {
            if (!showCutLabels || _mainCamera == null)
                return;

            if (cutLabelStyle == null)
            {
                cutLabelStyle = new GUIStyle(GUI.skin.label);
                cutLabelStyle.alignment = TextAnchor.MiddleCenter;
                cutLabelStyle.fontSize = 18;
                cutLabelStyle.normal.textColor = Color.white;
            }

            foreach (SeparableBodyPart part in cuttableParts)
            {
                if (part == null ||
                    !part.enabled ||
                    !part.gameObject.activeInHierarchy)
                {
                    continue;
                }

                // Sem collider ativo = parte já cortada, não mostra etiqueta.
                Collider partCollider = part.GetComponentInChildren<Collider>();

                if (partCollider == null || !partCollider.enabled)
                    continue;

                Bounds bounds = partCollider.bounds;

                Vector3 screenPosition = _mainCamera.WorldToScreenPoint(
                    new Vector3(bounds.center.x, bounds.max.y + 0.1f, bounds.center.z)
                );

                if (screenPosition.z <= 0f)
                    continue;

                Rect labelRect = new Rect(
                    screenPosition.x - 50f,
                    Screen.height - screenPosition.y - 16f,
                    100f,
                    32f
                );

                GUI.Label(labelRect, "Corta", cutLabelStyle);
            }
        }

        public void Dismember()
        {
            if (_input == null)
                return;

            if (_input.use)
            {
                TryDismember();
            }
        }

        private void TryDismember()
        {
            if (_mainCamera == null)
                _mainCamera = Camera.main;

            if (_mainCamera == null)
                return;

            Ray ray = _mainCamera.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f)
            );

            if (!Physics.Raycast(
                ray,
                out RaycastHit hit,
                dismemberRange,
                interactLayer,
                QueryTriggerInteraction.Ignore))
            {
                return;
            }

            // vERIFICAR se a parte é cortavel.
            SeparableBodyPart part =
                hit.collider.GetComponentInParent<SeparableBodyPart>();

            if (part == null)
            {
                Debug.Log("O objeto atingido nao e uma parte separavel.");
                return;
            }
            else
            {
                Debug.Log("Parte separavel atingida: " + part.name);
                GameAudioManager.PlayDismember();

                targetTransform = hit.collider.transform;
                hit.collider.gameObject.transform.localScale = Vector3.zero;
                hit.collider.gameObject.SetActive(false);

                part.GetBodyParts();
                switch (part.partType)
                {
                    case SeparableBodyPart.BodyPartType.Head:
                        Debug.Log("Cortando a cabeca.");
                        GameObject head = Instantiate(HeadPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Larm:
                        Debug.Log("Cortando o braco esquerdo.");
                        GameObject larm = Instantiate(LarmPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Rarm:
                        Debug.Log("Cortando o braco direito.");
                        GameObject rarm = Instantiate(RarmPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Lleg:
                        Debug.Log("Cortando a perna esquerda.");
                        //GameObject lleg = Instantiate(LlegPrefab, hit.point, part.transform.root.rotation);
                        GameObject lleg = Instantiate(LlegPrefab, hit.point, part.transform.root.rotation * Quaternion.Euler(180f, 0f, 0f));
                        break;
                    case SeparableBodyPart.BodyPartType.Rleg:
                        Debug.Log("Cortando a perna direita.");
                        GameObject rleg = Instantiate(RlegPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    default:
                        break;
                }
            }
        }
    }
}

/*using UnityEngine;
using UnityEngine.InputSystem;

namespace StarterAssets
{
    public class Dismebrar : MonoBehaviour
    {
        [Header("Detecao")]
        public LayerMask interactLayer;
        public float dismemberRange = 5f;
        private Transform targetTransform;

        [Header("Fisica")]
        public float upwardForce = 2f;
        public float forwardForce = 3f;

        private StarterAssetsInputs _input;
        private Camera _mainCamera;

        public GameObject HeadPrefab;
        public GameObject LarmPrefab;
        public GameObject RarmPrefab;
        public GameObject LlegPrefab;
        public GameObject RlegPrefab;

        private PlayerInventory inventory;
        private PlayerInput playerInput;
        private string cutPromptPart;
        private GUIStyle cutPromptStyle;


        private void Start()
        {
            _input = GetComponent<StarterAssetsInputs>();
            inventory = GetComponent<PlayerInventory>();
            playerInput = GetComponent<PlayerInput>();
        }

        private void Update()
        {
            UpdateCutPrompt();
        }

        private void UpdateCutPrompt()
        {
            cutPromptPart = null;

            // O PlayerInput do cleaner é desativado quando se controla o drone.
            if (playerInput != null && !playerInput.enabled)
                return;

            if (inventory == null || inventory.EquippedObject == null)
                return;

            ItemData selectedItem = inventory.GetSelectedItem();
            if (selectedItem == null ||
                !(selectedItem.action is AxeDismemberAction))
                return;

            if (_mainCamera == null)
                _mainCamera = Camera.main;

            if (_mainCamera == null)
                return;

            Ray ray = _mainCamera.ViewportPointToRay(
                new Vector3(0.5f, 0.5f, 0f)
            );

            if (!Physics.Raycast(
                ray,
                out RaycastHit hit,
                dismemberRange,
                interactLayer,
                QueryTriggerInteraction.Ignore))
            {
                return;
            }

            SeparableBodyPart part =
                hit.collider.GetComponentInParent<SeparableBodyPart>();

            if (part != null)
                cutPromptPart = GetCutPartName(part);
        }

        private string GetCutPartName(SeparableBodyPart part)
        {
            switch (part.tag)
            {
                case "Head":
                    return "cabeça";
                case "Larm":
                    return "braço esquerdo";
                case "Rarm":
                    return "braço direito";
                case "Lleg":
                    return "perna esquerda";
                case "Rleg":
                    return "perna direita";
                default:
                    return null;
            }
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(cutPromptPart))
                return;

            if (cutPromptStyle == null)
            {
                cutPromptStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 20
                };

                cutPromptStyle.normal.textColor = Color.white;
            }

            GUI.Label(
                new Rect(
                    Screen.width / 2f - 250f,
                    Screen.height / 2f + 50f,
                    500f,
                    32f
                ),
                $"Usa [Use] para cortar: {cutPromptPart}",
                cutPromptStyle
            );
        }

        public void Dismember()
        {
            if (_input == null)
                return;

            if (_input.use)
                TryDismember();
        }

        private void TryDismember()
        {
            if (_mainCamera == null)
                _mainCamera = Camera.main;

            if (_mainCamera == null)
                return;

            Ray ray = _mainCamera.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f)
            );

            if (!Physics.Raycast(
                ray,
                out RaycastHit hit,
                dismemberRange,
                interactLayer,
                QueryTriggerInteraction.Ignore))
            {
                return;
            }

            SeparableBodyPart part =
                hit.collider.GetComponentInParent<SeparableBodyPart>();

            if (part == null)
            {
                Debug.Log("O objeto atingido nao e uma parte separavel.");
                return;
            }

            Debug.Log("Parte separavel atingida: " + part.name);

            targetTransform = hit.collider.transform;
            hit.collider.gameObject.transform.localScale = Vector3.zero;
            hit.collider.gameObject.SetActive(false);

            part.GetBodyParts();

            switch (part.partType)
            {
                case SeparableBodyPart.BodyPartType.Head:
                    Debug.Log("Cortando a cabeca.");
                    Instantiate(
                        HeadPrefab,
                        targetTransform.position,
                        targetTransform.rotation
                    );
                    break;

                case SeparableBodyPart.BodyPartType.Larm:
                    Debug.Log("Cortando o braco esquerdo.");
                    Instantiate(
                        LarmPrefab,
                        targetTransform.position,
                        targetTransform.rotation
                    );
                    break;

                case SeparableBodyPart.BodyPartType.Rarm:
                    Debug.Log("Cortando o braco direito.");
                    Instantiate(
                        RarmPrefab,
                        targetTransform.position,
                        targetTransform.rotation
                    );
                    break;

                case SeparableBodyPart.BodyPartType.Lleg:
                    Debug.Log("Cortando a perna esquerda.");
                    Instantiate(
                        LlegPrefab,
                        targetTransform.position,
                        targetTransform.rotation
                    );
                    break;

                case SeparableBodyPart.BodyPartType.Rleg:
                    Debug.Log("Cortando a perna direita.");
                    Instantiate(
                        RlegPrefab,
                        targetTransform.position,
                        targetTransform.rotation
                    );
                    break;
            }
        }
    }
}*/





/*using UnityEngine;

namespace StarterAssets
{
public class Dismebrar : MonoBehaviour
{
    [Header("Detecao")]
        public LayerMask interactLayer;
        public float dismemberRange = 5f;
        private Transform targetTransform;

        [Header("Fisica")]
        public float upwardForce = 2f;
        public float forwardForce = 3f;

    private StarterAssetsInputs _input;
    private Camera _mainCamera;
    private bool useWasPressed;

    public GameObject HeadPrefab;
    public GameObject LarmPrefab;
    public GameObject RarmPrefab;
    public GameObject LlegPrefab;
    public GameObject RlegPrefab;



    private void Start()
    {
        _input = GetComponent<StarterAssetsInputs>();
    }


        public void Dismember()
        {
            if (_input == null)
                return;

            if (_input.use)
            {
                TryDismember();
            }

        }


        private void TryDismember()
        {
            if (_mainCamera == null)
                _mainCamera = Camera.main;

            if (_mainCamera == null)
                return;

            Ray ray = _mainCamera.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f)
            );

            if (!Physics.Raycast(
                ray,
                out RaycastHit hit,
                dismemberRange,
                interactLayer,
                QueryTriggerInteraction.Ignore))
            {
                return;
            }

            // vERIFICAR se a parte é cortavel.
            SeparableBodyPart part =
                hit.collider.GetComponentInParent<SeparableBodyPart>();

            if (part == null)
            {
                Debug.Log("O objeto atingido nao e uma parte separavel.");
                return;
            }
            else
            {
                    Debug.Log("Parte separavel atingida: " + part.name);


                targetTransform = hit.collider.transform;
                hit.collider.gameObject.transform.localScale = Vector3.zero;
                hit.collider.gameObject.SetActive(false);

                part.GetBodyParts();
                switch (part.partType)
                {
                    case SeparableBodyPart.BodyPartType.Head:

                        Debug.Log("Cortando a cabeca.");
                        GameObject head = Instantiate(HeadPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Larm:
                        Debug.Log("Cortando o braco esquerdo.");
                        GameObject larm = Instantiate(LarmPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Rarm:
                        Debug.Log("Cortando o braco direito.");
                        GameObject rarm = Instantiate(RarmPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Lleg:
                        Debug.Log("Cortando a perna esquerda.");
                        GameObject lleg = Instantiate(LlegPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Rleg:
                        Debug.Log("Cortando a perna direita.");
                        GameObject rleg = Instantiate(RlegPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    default:
                        break;
                }
            }


        }

    
}
}*/