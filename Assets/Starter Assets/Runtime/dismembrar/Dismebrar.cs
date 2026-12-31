using Mirror;
using UnityEngine;
using UnityEngine.InputSystem; // NOVO (Corta)

namespace StarterAssets
{
    public class Dismebrar : NetworkBehaviour
    {
        [Header("Detecao")]
        public LayerMask interactLayer;
        public float dismemberRange = 5f;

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

        // Regista as peças no cliente, senão o spawn delas falha
        public override void OnStartClient()
        {
            GameObject[] prefabs =
                { HeadPrefab, LarmPrefab, RarmPrefab, LlegPrefab, RlegPrefab };

            foreach (GameObject prefab in prefabs)
            {
                if (prefab == null ||
                    !prefab.TryGetComponent(out NetworkIdentity identity))
                {
                    Debug.LogError("Peca em falta ou sem NetworkIdentity na raiz: " +
                                   (prefab != null ? prefab.name : "(vazio)"), this);
                    continue;
                }

                if (!NetworkClient.prefabs.ContainsKey(identity.assetId))
                    NetworkClient.RegisterPrefab(prefab);
            }
        }

        // NOVO (Corta)
        private void Update()
        {
            // Só o jogador deste computador mostra etiquetas
            if (!isLocalPlayer)
                return;

            _mainCamera = Camera.main;
            showCutLabels = IsCleaner() && IsAxeEquipped();

            if (!showCutLabels || Time.time < nextPartScan)
                return;

            cuttableParts =
                FindObjectsByType<SeparableBodyPart>(FindObjectsSortMode.None);

            nextPartScan = Time.time + 0.5f;
        }

        private bool IsCleaner()
        {
            NetworkPlayerRole role =
                GetComponentInChildren<NetworkPlayerRole>(true);

            return role != null && role.team == 1;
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
            if (!isLocalPlayer || _input == null || !IsCleaner())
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

            // Verificar se a parte é cortável.
            SeparableBodyPart part =
                hit.collider.GetComponentInParent<SeparableBodyPart>();

            if (part == null)
            {
                Debug.Log("O objeto atingido nao e uma parte separavel.");
                return;
            }

            NetworkBodyDismember body =
                part.GetComponentInParent<NetworkBodyDismember>();

            if (body == null)
            {
                Debug.LogWarning("Falta o NetworkBodyDismember na raiz do corpo.", part);
                return;
            }

            int index = System.Array.IndexOf(body.bodyParts, part);

            if (index < 0)
            {
                Debug.LogWarning("Esta parte nao esta na lista Body Parts.", part);
                return;
            }

            // O cliente só PEDE o corte; quem corta é o servidor.
            CmdCut(body, index, hit.point);
        }

        [Command]
        private void CmdCut(NetworkBodyDismember body, int index, Vector3 hitPoint)
        {
            // Só a equipa Cleaner pode cortar (validado no servidor)
            if (!IsCleaner())
                return;

            if (body == null || index < 0 || index >= body.bodyParts.Length)
                return;

            SeparableBodyPart part = body.bodyParts[index];

            if (part == null)
                return;

            // Validação simples: o jogador tem de estar perto
            if (Vector3.Distance(transform.position, hitPoint) > dismemberRange + 2f)
                return;

            // Guarda posição e rotação ANTES de esconder a parte
            Collider partCollider = part.GetComponentInChildren<Collider>();
            Transform source = partCollider != null ? partCollider.transform : part.transform;
            Vector3 position = source.position;
            Quaternion rotation = source.rotation;

            part.GetBodyParts();
            GameObject prefab = null;

            switch (part.partType)
            {
                case SeparableBodyPart.BodyPartType.Head: prefab = HeadPrefab; break;
                case SeparableBodyPart.BodyPartType.Larm: prefab = LarmPrefab; break;
                case SeparableBodyPart.BodyPartType.Rarm: prefab = RarmPrefab; break;
                case SeparableBodyPart.BodyPartType.Rleg: prefab = RlegPrefab; break;
                case SeparableBodyPart.BodyPartType.Lleg:
                    prefab = LlegPrefab;
                    position = hitPoint;
                    rotation = part.transform.root.rotation * Quaternion.Euler(180f, 0f, 0f);
                    break;
            }

            // Devolve false se esta parte já tinha sido cortada
            if (prefab == null || !body.ServerMarkPartCut(part))
                return;

            GameObject piece = Instantiate(prefab, position, rotation);
            NetworkServer.Spawn(piece);

            RpcPlayDismemberSound();
        }

        [ClientRpc]
        private void RpcPlayDismemberSound()
        {
            GameAudioManager.PlayDismember();
        }
    }
}

/*using Mirror;
using UnityEngine;
using UnityEngine.InputSystem; // NOVO (Corta)

namespace StarterAssets
{
    public class Dismebrar : NetworkBehaviour
    {
        [Header("Detecao")]
        public LayerMask interactLayer;
        public float dismemberRange = 5f;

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
            // Só o jogador deste computador mostra etiquetas
            if (!isLocalPlayer)
                return;

            _mainCamera = Camera.main;
            showCutLabels = IsCleaner() && IsAxeEquipped();

            if (!showCutLabels || Time.time < nextPartScan)
                return;

            cuttableParts =
                FindObjectsByType<SeparableBodyPart>(FindObjectsSortMode.None);

            nextPartScan = Time.time + 0.5f;
        }

        private bool IsCleaner()
        {
            NetworkPlayerRole role =
                GetComponentInChildren<NetworkPlayerRole>(true);

            return role != null && role.team == 1;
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
            if (!isLocalPlayer || _input == null || !IsCleaner())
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

            // Verificar se a parte é cortável.
            SeparableBodyPart part =
                hit.collider.GetComponentInParent<SeparableBodyPart>();

            if (part == null)
            {
                Debug.Log("O objeto atingido nao e uma parte separavel.");
                return;
            }

            NetworkBodyDismember body =
                part.GetComponentInParent<NetworkBodyDismember>();

            if (body == null)
            {
                Debug.LogWarning("Falta o NetworkBodyDismember na raiz do corpo.", part);
                return;
            }

            int index = System.Array.IndexOf(body.bodyParts, part);

            if (index < 0)
            {
                Debug.LogWarning("Esta parte nao esta na lista Body Parts.", part);
                return;
            }

            // O cliente só PEDE o corte; quem corta é o servidor.
            CmdCut(body, index, hit.point);
        }

        [Command]
        private void CmdCut(NetworkBodyDismember body, int index, Vector3 hitPoint)
        {
            // Só a equipa Cleaner pode cortar (validado no servidor)
            if (!IsCleaner())
                return;

            if (body == null || index < 0 || index >= body.bodyParts.Length)
                return;

            SeparableBodyPart part = body.bodyParts[index];

            if (part == null)
                return;

            // Validação simples: o jogador tem de estar perto
            if (Vector3.Distance(transform.position, hitPoint) > dismemberRange + 2f)
                return;

            // Guarda posição e rotação ANTES de esconder a parte
            Collider partCollider = part.GetComponentInChildren<Collider>();
            Transform source = partCollider != null ? partCollider.transform : part.transform;
            Vector3 position = source.position;
            Quaternion rotation = source.rotation;

            part.GetBodyParts();
            GameObject prefab = null;

            switch (part.partType)
            {
                case SeparableBodyPart.BodyPartType.Head: prefab = HeadPrefab; break;
                case SeparableBodyPart.BodyPartType.Larm: prefab = LarmPrefab; break;
                case SeparableBodyPart.BodyPartType.Rarm: prefab = RarmPrefab; break;
                case SeparableBodyPart.BodyPartType.Rleg: prefab = RlegPrefab; break;
                case SeparableBodyPart.BodyPartType.Lleg:
                    prefab = LlegPrefab;
                    position = hitPoint;
                    rotation = part.transform.root.rotation * Quaternion.Euler(180f, 0f, 0f);
                    break;
            }

            // Devolve false se esta parte já tinha sido cortada
            if (prefab == null || !body.ServerMarkPartCut(part))
                return;

            GameObject piece = Instantiate(prefab, position, rotation);
            NetworkServer.Spawn(piece);

            RpcPlayDismemberSound();
        }

        [ClientRpc]
        private void RpcPlayDismemberSound()
        {
            GameAudioManager.PlayDismember();
        }
    }
}*/


/*using UnityEngine;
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
}*/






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





