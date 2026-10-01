/*using UnityEngine;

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
                        //rb.useGravity = false; remover a gravidade faz o objeto voar perdendo o controlo dele
                        //rb.isKinematic = true; o objeto não pode ser afetado por forças físicas, como gravidade ou colisões, enquanto estiver sendo segurado.
                                           // útil para evitar que o objeto caia ou se mova de maneira indesejada enquanto está sendo manipulado pelo jogador.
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
                    rb.useGravity = true;
                }

                target.SetParent(null);
                target = null;
            }
        }
    }
} */
//------------------------------------------------------------------------------
using UnityEngine;

namespace StarterAssets
{
    public class PickItemsScript : MonoBehaviour
    {
        [Header("Pickup")]
        public Transform empty;
        [Tooltip("Space in front of the camera where the object can be held")]
        public LayerMask interactLayer;
        public float pickupRange = 3f;
        public float leaveRange = 5f;

        [Header("Physics Hold")]
        public float holdDistance = 2.5f;
        public float springStrength = 80f;
        public float damping = 15f;
        public float maxForce = 300f;


        private Rigidbody targetRb;
        private StarterAssetsInputs _input;
        private Quaternion savedRotation;

        private void Start()
        {
            _input = GetComponent<StarterAssetsInputs>();
        }

        public void PickUpItems()
        {
            // ------------------------------------------------
            // GRAB
            // ------------------------------------------------
            if (_input.use && targetRb == null)
            {
                TryPickup();
            }

            // ------------------------------------------------
            // HOLD
            // ------------------------------------------------
            if (_input.use && targetRb != null)
            {
                HoldObject();
            }

            // ------------------------------------------------
            // RELEASE
            // ------------------------------------------------
            if (!_input.use && targetRb != null)
            {
                ReleaseObject();
            }
        }

        private void TryPickup()
        {
            Camera cam = Camera.main;

            if (cam == null)
                return;

            // Centro do ecrã
            Ray ray = Camera.main.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));

            if (Physics.Raycast(ray, out RaycastHit hit, pickupRange, interactLayer))
            {
                Rigidbody rb = hit.collider.GetComponentInParent<Rigidbody>();

                if (rb != null)
                {
                    targetRb = rb;

                    // Mantemos as físicas ativas
                    targetRb.isKinematic = false;
                    targetRb.useGravity = true;

                    // Evita que o objeto comece com velocidade louca
                    targetRb.linearVelocity = Vector3.zero;
                    targetRb.angularVelocity = Vector3.zero;

                    // memoriza a rotação atual do objeto para manter a orientação
                    savedRotation = targetRb.rotation;

                }
            }
        }
        private void HoldObject()
        {
            Camera cam = Camera.main;

            if (cam == null || targetRb == null)
                return;

            // Ponto onde queremos que o objeto fique
            Vector3 targetPosition =
                cam.transform.position +
                cam.transform.forward * holdDistance;

            // Distância entre o objeto e o ponto desejado
            Vector3 positionError =
                targetPosition - targetRb.position;

            // Força tipo mola
            Vector3 springForce =
                positionError * springStrength;

            // Amortecimento baseado na velocidade atual
            Vector3 dampingForce =
                -targetRb.linearVelocity * damping;

            Vector3 force =
                springForce + dampingForce;

            // Evita forças absurdamente grandes
            force = Vector3.ClampMagnitude(force, maxForce);

            targetRb.AddForce(force, ForceMode.Force);
            targetRb.MoveRotation(savedRotation);

            if ((targetRb.position - cam.transform.position).sqrMagnitude > leaveRange)
            {
                ReleaseObject();
            }
        }

        private void ReleaseObject()
        {
            targetRb = null;
        }
    }
}