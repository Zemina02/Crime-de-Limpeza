using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarterAssets
{
    public class PlayerInteraction : MonoBehaviour
    {
        public float interactionDistance = 3f;
        public LayerMask interactLayer;
        private StarterAssetsInputs _input;
        private bool interactWasPressed;


        private void Start()
        {
            _input = GetComponent<StarterAssetsInputs>();
        }

        private void Update()
        {
            HandleInteract();
        }

        void InteractWithMap(RaycastHit hit)
        {
            if (_input)
            {

                CabinetDoor cabinet =
                    hit.collider.GetComponentInParent<CabinetDoor>();

                if (cabinet != null)
                {
                    cabinet.ToggleDoor();
                }
                ToiletLid lid =
                    hit.collider.GetComponentInParent<ToiletLid>();

                if (lid != null)
                {
                    lid.ToggleLid();
                }
                CrateOpen crate =
                    hit.collider.GetComponentInParent<CrateOpen>();

                if (crate != null)
                {
                    crate.ToggleCrate();
                }
            }
        }
        public void HandleInteract()
        {
            if (_input == null)
                return;

            // Só interage no momento em que a tecla é pressionada.
            if (_input.interact && !interactWasPressed)
            {
                Camera cam = Camera.main;
                if (cam == null) return;

                Ray ray = cam.ScreenPointToRay(
                    new Vector3(Screen.width / 2f, Screen.height / 2f)
                );
                if (!Physics.Raycast(
                    ray, out RaycastHit hit, interactionDistance, interactLayer))
                    return;

                int hitLayer = hit.collider.gameObject.layer;

                if (hitLayer == LayerMask.NameToLayer("Inventory"))
                {
                    TryCollectItem(hit);
                }
                else if (hitLayer == LayerMask.NameToLayer("Item"))
                {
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
                PlayerInventory inventory =
                    gameObject.GetComponent<PlayerInventory>();

                pickup.TryCollect(inventory);
            }
        }

        
    }
}