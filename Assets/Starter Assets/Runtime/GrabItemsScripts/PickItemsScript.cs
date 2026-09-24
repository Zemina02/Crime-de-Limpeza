using UnityEngine;

namespace StarterAssets
{
    public class PickItemsScript : MonoBehaviour
    {
        public Transform empty;
        public LayerMask interactLayer;

        private Transform target;
        private StarterAssetsInputs _input;

        private void Start()
        {
            _input = GetComponent<StarterAssetsInputs>();
        }

        public void PickUpItems()
        {
            // If we aren't holding anything, try to pick something up
            if (_input.use && target == null)
            {
                Ray ray = Camera.main.ScreenPointToRay(
                    new Vector3(Screen.width / 2f, Screen.height / 2f)
                );

                RaycastHit hit;

                if (Physics.Raycast(ray, out hit, 3f, interactLayer))
                {
                    Rigidbody rb = hit.collider.GetComponent<Rigidbody>();

                    if (rb != null)
                    {
                        target = hit.transform;

                        rb.isKinematic = true;
                        target.SetParent(empty);

                        target.position = empty.position;
                        target.rotation = empty.rotation;
                    }
                }
            }

            // If we are holding something, release it
            if (!_input.use && target != null)
            {
                Rigidbody rb = target.GetComponent<Rigidbody>();

                if (rb != null)
                {
                    rb.isKinematic = false;
                }

                target.SetParent(null);
                target = null;
            }
        }
    }
}