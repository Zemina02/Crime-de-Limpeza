
using UnityEngine;

namespace StarterAssets
{
    public class PickItemsScript : MonoBehaviour
    {
        [Header("Pickup")]
        public LayerMask interactLayer;
        public float pickupRange = 3f;
        public float leaveRange = 5f;

        [Header("Normal Object Hold")]
        public float holdDistance = 2.5f;
        public float springStrength = 80f;
        public float damping = 15f;
        public float maxForce = 300f;

        [Header("Normal Object Rotation")]
        [Tooltip("Mantém a orientação do objeto ao agarrar com uma correção de velocidade angular, em vez de " +
                 "MoveRotation (que teletransporta a rotação e faz tremer ao colidir com mesh colliders). " +
                 "Desligado = comportamento antigo.")]
        public bool softRotation = true;
        [Range(0.05f, 1f)]
        [Tooltip("Fração do erro de rotação corrigida por passo. 1 = rígido como o MoveRotation antigo; " +
                 "valores menores cedem mais às colisões (menos tremores).")]
        public float rotationStiffness = 0.6f;
        [Tooltip("Velocidade angular máxima da correção (rad/s). Limita a força que pode fazer contra uma colisão.")]
        public float maxRotationSpeed = 10f;

        [Header("Ragdoll Hold")]
        [Tooltip("Top-level transform containing all ragdoll bones.")]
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

        private void Update()
        {
            if (_input == null)
                return;

            // Libertar o objeto quando o botão deixa de estar pressionado,
            // mesmo que as mãos já não sejam o item selecionado.
            if (targetRb != null && !_input.use)
            {
                ReleaseObject();
            }
        }
        
        public void HandleHandUse()
        {
            if (_input == null)
                return;

            if (_input.use && targetRb == null)
                TryPickup();

            if (_input.use && targetRb != null)
                HoldObject();

            if (!_input.use && targetRb != null)
                ReleaseObject();
        }
        

        private void TryPickup()
        {
            //mais tarde é necessario talvez mudar isto, problemas de camara para multijogador prob...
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
            Transform current;
            current = targetRb.transform;
            bool isRagdollPart = false;

            while (current != null)
            {
                if (current.GetComponentInParent<Bodypart>())
                {
                    isRagdollPart = true;
                    break;
                }
                else
                {
                    current = current.parent;
                }
            }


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
            HoldRotation();

            if ((targetRb.position - cam.transform.position)
                .sqrMagnitude > leaveRange * leaveRange)
            {
                ReleaseObject();
            }
        }

        // Mantém a orientação que o objeto tinha ao ser agarrado.
        // Antes: MoveRotation(savedRotation), que teletransporta a rotação e luta contra as colisões
        // (o objeto treme ao encostar a um mesh collider).
        // Agora: define a velocidade angular que leva o objeto à orientação guardada. É rígida como antes
        // (o segmento agarrado de um braço fica na orientação em que foi agarrado e o resto balança), mas
        // a correção é limitada em velocidade, por isso cede a uma colisão em vez de a "atropelar".
        private void HoldRotation()
        {
            if (!softRotation)
            {
                targetRb.MoveRotation(savedRotation);
                return;
            }

            Quaternion delta = savedRotation * Quaternion.Inverse(targetRb.rotation);
            delta.ToAngleAxis(out float angleDeg, out Vector3 axis);

            if (angleDeg > 180f) angleDeg -= 360f;

            if (float.IsNaN(axis.x) || float.IsInfinity(axis.x) || axis.sqrMagnitude < 1e-8f)
            {
                targetRb.angularVelocity = Vector3.zero; // já está na orientação certa
                return;
            }

            float dt = Mathf.Max(Time.deltaTime, 1e-4f);

            Vector3 desired = axis.normalized * (angleDeg * Mathf.Deg2Rad) / dt * rotationStiffness;
            targetRb.angularVelocity = Vector3.ClampMagnitude(desired, maxRotationSpeed);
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

        public void ReleaseObject()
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

/*using UnityEditor;
using UnityEngine;

namespace StarterAssets
{
    public class PickItemsScript : MonoBehaviour
    {
        [Header("Pickup")]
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

        private void Update()
        {
            if (_input == null)
                return;

            // Libertar o objeto quando o botão deixa de estar pressionado,
            // mesmo que as mãos já não sejam o item selecionado.
            if (targetRb != null && !_input.use)
            {
                ReleaseObject();
            }
        }
        
        public void HandleHandUse()
        {
            if (_input == null)
                return;

            if (_input.use && targetRb == null)
                TryPickup();

            if (_input.use && targetRb != null)
                HoldObject();

            if (!_input.use && targetRb != null)
                ReleaseObject();
        }
        

        private void TryPickup()
        {
            //mais tarde é necessario talvez mudar isto, problemas de camara para multijogador prob...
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
            Transform current;
            current = targetRb.transform;
            bool isRagdollPart = false;

            while (current != null)
            {
                if (current.GetComponentInParent<Bodypart>())
                {
                    isRagdollPart = true;
                    break;
                }
                else
                {
                    current = current.parent;
                }
            }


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

        public void ReleaseObject()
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
}*/
