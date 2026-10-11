
// using UnityEngine;

// namespace StarterAssets
// {
//     public class PickItemsScript : MonoBehaviour
//     {
//         [Header("Pickup")]
//         public Transform empty;
//         [Tooltip("Space in front of the camera where the object can be held")]
//         public LayerMask interactLayer;
//         public float pickupRange = 3f;
//         public float leaveRange = 5f;

//         [Header("Physics Hold")]
//         public float holdDistance = 2.5f;
//         public float springStrength = 80f;
//         public float damping = 15f;
//         public float maxForce = 300f;


//         private Rigidbody targetRb;
//         private StarterAssetsInputs _input;
//         private Quaternion savedRotation;

//         private void Start()
//         {
//             _input = GetComponent<StarterAssetsInputs>();
//         }

//         public void PickUpItems()
//         {
//             // ------------------------------------------------
//             // GRAB
//             // ------------------------------------------------
//             if (_input.use && targetRb == null)
//             {
//                 TryPickup();
//             }

//             // ------------------------------------------------
//             // HOLD
//             // ------------------------------------------------
//             if (_input.use && targetRb != null)
//             {
//                 HoldObject();
//             }

//             // ------------------------------------------------
//             // RELEASE
//             // ------------------------------------------------
//             if (!_input.use && targetRb != null)
//             {
//                 ReleaseObject();
//             }
//         }

//         private void TryPickup()
//         {
//             Camera cam = Camera.main;

//             if (cam == null)
//                 return;

//             // Centro do ecrã
//             Ray ray = Camera.main.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));

//             if (Physics.Raycast(ray, out RaycastHit hit, pickupRange, interactLayer))
//             {
//                 Rigidbody rb = hit.collider.GetComponentInParent<Rigidbody>();

//                 if (rb != null)
//                 {
//                     targetRb = rb;

//                     // Mantemos as físicas ativas
//                     targetRb.isKinematic = false;
//                     targetRb.useGravity = true;

//                     // Evita que o objeto comece com velocidade louca
//                     targetRb.linearVelocity = Vector3.zero;
//                     targetRb.angularVelocity = Vector3.zero;

//                     // memoriza a rotação atual do objeto para manter a orientação
//                     savedRotation = targetRb.rotation;

//                 }
//             }
//         }
//         private void HoldObject()
//         {
//             Camera cam = Camera.main;

//             if (cam == null || targetRb == null)
//                 return;

//             // Ponto onde queremos que o objeto fique
//             Vector3 targetPosition =
//                 cam.transform.position +
//                 cam.transform.forward * holdDistance;

//             // Distância entre o objeto e o ponto desejado
//             Vector3 positionError =
//                 targetPosition - targetRb.position;

//             // Força tipo mola
//             Vector3 springForce =
//                 positionError * springStrength;

//             // Amortecimento baseado na velocidade atual
//             Vector3 dampingForce =
//                 -targetRb.linearVelocity * damping;

//             Vector3 force =
//                 springForce + dampingForce;

//             // Evita forças absurdamente grandes
//             force = Vector3.ClampMagnitude(force, maxForce);

//             targetRb.AddForce(force, ForceMode.Force);
//             targetRb.MoveRotation(savedRotation);

//             if ((targetRb.position - cam.transform.position).sqrMagnitude > leaveRange)
//             {
//                 ReleaseObject();
//             }
//         }

//         private void ReleaseObject()
//         {
//             targetRb = null;
//         }
//     }
// }


using UnityEngine;

namespace StarterAssets
{
    public class PickItemsScript : MonoBehaviour
    {
        [Header("Pickup")]
        public Transform empty;
        public LayerMask interactLayer;
        public float pickupRange = 3f;
        public float leaveRange = 5f;

        [Header("Normal Object Hold")]
        public float holdDistance = 2.5f;
        public float springStrength = 80f;
        public float damping = 15f;
        public float maxForce = 300f;

        [Header("Ragdoll Hold")]
        [Tooltip("Top-level transform containing all ragdoll bones.")]
        public Transform ragdollRoot;

        public float ragdollSpring = 800f;
        public float ragdollDamper = 80f;
        public float ragdollMaxDistance = 0.01f;

        private Rigidbody targetRb;
        private StarterAssetsInputs _input;
        private Quaternion savedRotation;

        private bool holdingRagdoll;
        private SpringJoint grabJoint;
        private Rigidbody grabTargetRb;
        private GameObject grabTargetObject;

        private void Start()
        {
            _input = GetComponent<StarterAssetsInputs>();
        }

        public void PickUpItems()
        {
            if (_input.use && targetRb == null)
                TryPickup();

            if (_input.use && targetRb != null)
                HoldObject();

            if (!_input.use && targetRb != null)
                ReleaseObject();
        }

        private void TryPickup()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f)
            );

            if (!Physics.Raycast(
                ray, out RaycastHit hit, pickupRange, interactLayer))
                return;

            Rigidbody rb = hit.collider.GetComponentInParent<Rigidbody>();
            if (rb == null) return;

            targetRb = rb;

            bool isRagdollPart =
                ragdollRoot != null &&
                (rb.transform == ragdollRoot ||
                 rb.transform.IsChildOf(ragdollRoot));

            if (isRagdollPart)
            {
                BeginRagdollGrab(hit, cam);
                return;
            }

            // Normal object pickup
            holdingRagdoll = false;

            targetRb.isKinematic = false;
            targetRb.useGravity = true;
            targetRb.linearVelocity = Vector3.zero;
            targetRb.angularVelocity = Vector3.zero;

            savedRotation = targetRb.rotation;
        }

        private void BeginRagdollGrab(RaycastHit hit, Camera cam)
        {
            holdingRagdoll = true;

            // Create a physics target at the precise point clicked.
            grabTargetObject = new GameObject("RagdollGrabTarget");

            grabTargetRb = grabTargetObject.AddComponent<Rigidbody>();
            grabTargetRb.isKinematic = true;
            grabTargetRb.useGravity = false;
            grabTargetRb.interpolation = RigidbodyInterpolation.Interpolate;

            grabTargetObject.transform.position = hit.point;

            // Attach a spring to the grabbed bone.
            grabJoint = targetRb.gameObject.AddComponent<SpringJoint>();

            grabJoint.autoConfigureConnectedAnchor = false;
            grabJoint.connectedBody = grabTargetRb;

            // Keep the grabbed point attached to the spring,
            // rather than pulling from the bone's center.
            grabJoint.anchor =
                targetRb.transform.InverseTransformPoint(hit.point);

            grabJoint.connectedAnchor = Vector3.zero;

            grabJoint.spring = ragdollSpring;
            grabJoint.damper = ragdollDamper;
            grabJoint.minDistance = 0f;
            grabJoint.maxDistance = ragdollMaxDistance;
            grabJoint.tolerance = 0.01f;

            grabJoint.enableCollision = false;
            grabJoint.enablePreprocessing = true;
            grabJoint.breakForce = Mathf.Infinity;
            grabJoint.breakTorque = Mathf.Infinity;
        }

        private void HoldObject()
        {
            Camera cam = Camera.main;
            if (cam == null || targetRb == null) return;

            if (holdingRagdoll)
            {
                // The target itself is moved in FixedUpdate.
                if ((targetRb.position - cam.transform.position)
                    .sqrMagnitude > leaveRange * leaveRange)
                {
                    ReleaseObject();
                }

                return;
            }

            // Original spring-force system for normal objects.
            Vector3 targetPosition =
                cam.transform.position +
                cam.transform.forward * holdDistance;

            Vector3 positionError =
                targetPosition - targetRb.position;

            Vector3 springForce =
                positionError * springStrength;

            Vector3 dampingForce =
                -targetRb.linearVelocity * damping;

            Vector3 force = Vector3.ClampMagnitude(
                springForce + dampingForce, maxForce
            );

            targetRb.AddForce(force, ForceMode.Force);
            targetRb.MoveRotation(savedRotation);

            if ((targetRb.position - cam.transform.position)
                .sqrMagnitude > leaveRange * leaveRange)
            {
                ReleaseObject();
            }
        }

        private void FixedUpdate()
        {
            if (!holdingRagdoll || grabTargetRb == null)
                return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 desiredPosition =
                cam.transform.position +
                cam.transform.forward * holdDistance;

            grabTargetRb.MovePosition(desiredPosition);
        }

        private void ReleaseObject()
        {
            if (holdingRagdoll)
            {
                // Remove the temporary connection first.
                if (grabJoint != null)
                    Destroy(grabJoint);

                if (grabTargetObject != null)
                    Destroy(grabTargetObject);

                grabJoint = null;
                grabTargetRb = null;
                grabTargetObject = null;
                holdingRagdoll = false;
            }

            targetRb = null;
        }
    }
}
