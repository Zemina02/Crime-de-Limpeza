using UnityEngine;
using TMPro;

namespace StarterAssets
{
    public class PlayerInteraction : MonoBehaviour
    {
        public float interactionDistance = 3f;
        public LayerMask interactLayer;

        [Header("UI")]
        public TextMeshProUGUI promptUI;
        public string interactKeyLabel = "E";

        private StarterAssetsInputs _input;
        private bool interactWasPressed;
        private InteractionHighlight currentHighlight;

        private void Start()
        {
            _input = GetComponent<StarterAssetsInputs>();
            if (promptUI != null) promptUI.gameObject.SetActive(false);
        }

        private void Update()
        {
            UpdateTarget();
            HandleInteract();
        }

        // Raycast do centro do ecrã
        private bool TryGetHit(out RaycastHit hit)
        {
            hit = default;
            Camera cam = Camera.main;
            if (cam == null) return false;

            Ray ray = cam.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f));

            return Physics.Raycast(ray, out hit, interactionDistance, interactLayer);
        }

        // Descobre qual é o objeto interagível e o texto a mostrar
        private GameObject ResolveTarget(RaycastHit hit, out string prompt)
        {
            prompt = "Interact";
            int layer = hit.collider.gameObject.layer;

            if (layer == LayerMask.NameToLayer("Inventory"))
            {
                var item = hit.collider.GetComponentInParent<InventoryItem>();
                if (item != null)
                {
                    prompt = "Pick up";
                    return item.gameObject;
                }
            }
            else if (layer == LayerMask.NameToLayer("Item"))
            {
                var cabinet = hit.collider.GetComponentInParent<CabinetDoor>();
                if (cabinet != null) { prompt = "Open / Close"; return cabinet.gameObject; }

                var lid = hit.collider.GetComponentInParent<ToiletLid>();
                if (lid != null) { prompt = "Open / Close"; return lid.gameObject; }

                var crate = hit.collider.GetComponentInParent<CrateOpen>();
                if (crate != null) { prompt = "Open / Close"; return crate.gameObject; }
            }

            return null;
        }

        private void UpdateTarget()
        {
            InteractionHighlight found = null;
            string prompt = "";

            if (TryGetHit(out RaycastHit hit))
            {
                GameObject target = ResolveTarget(hit, out prompt);
                if (target != null)
                {
                    found = target.GetComponent<InteractionHighlight>();
                    if (found == null)
                    {
                        found = target.AddComponent<InteractionHighlight>();
                        found.promptText = prompt;
                    }
                }
            }

            if (found == currentHighlight) return;

            if (currentHighlight != null) currentHighlight.SetHighlight(false);
            currentHighlight = found;
            if (currentHighlight != null) currentHighlight.SetHighlight(true);

            if (promptUI != null)
            {
                promptUI.gameObject.SetActive(currentHighlight != null);
                if (currentHighlight != null)
                    promptUI.text = $"[{interactKeyLabel}] {currentHighlight.promptText}";
            }
        }

        void InteractWithMap(RaycastHit hit)
        {
            if (!_input) return;

            var cabinet = hit.collider.GetComponentInParent<CabinetDoor>();
            if (cabinet != null) cabinet.ToggleDoor();

            var lid = hit.collider.GetComponentInParent<ToiletLid>();
            if (lid != null) lid.ToggleLid();

            var crate = hit.collider.GetComponentInParent<CrateOpen>();
            if (crate != null) crate.ToggleCrate();
        }

        public void HandleInteract()
        {
            if (_input == null) return;
                if (hitLayer == LayerMask.NameToLayer("Inventory"))
                {
                    TryCollectItem(hit);
                }
                else
                {
                    InteractWithMap(hit);
                }

            // Só interage no momento em que a tecla é pressionada
            if (_input.interact && !interactWasPressed)
            {
                if (TryGetHit(out RaycastHit hit))
                {
                    int hitLayer = hit.collider.gameObject.layer;

                    if (hitLayer == LayerMask.NameToLayer("Inventory"))
                        TryCollectItem(hit);
                    else if (hitLayer == LayerMask.NameToLayer("Item"))
                        InteractWithMap(hit);
                }
            }

            interactWasPressed = _input.interact;
        }

        private void TryCollectItem(RaycastHit hit)
        {
            InventoryItem pickup = hit.collider.GetComponentInParent<InventoryItem>();
            if (pickup != null)
            {
                PlayerInventory inventory = GetComponent<PlayerInventory>();
                pickup.TryCollect(inventory);
            }
        }
    }
}