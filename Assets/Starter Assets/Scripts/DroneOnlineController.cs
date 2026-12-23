
using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

namespace StarterAssets
{
    [RequireComponent(typeof(Rigidbody))]
    public class DroneOnlineController : NetworkBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 3f;
        [SerializeField] private float verticalSpeed = 3f;

        [Header("Rotation (FPS Style)")]
        [SerializeField] private float rotationSensitivity = 0.5f;
        [SerializeField] private Transform yawPivot;

        [Header("Animation")]
        [SerializeField] private Animator[] droneAnimators;

        private static readonly int IsFlyingHash =
            Animator.StringToHash("isFlying");

        [Header("Movement Audio")]
        [SerializeField] private AudioClip movementSound;
        [SerializeField, Range(0f, 1f)]
        private float movementSoundVolume = 0.5f;
        [SerializeField] private AudioSource movementAudio;

        [Header("Visual")]
        [SerializeField] private Transform droneVisual;

        private Rigidbody rb;
        private NetworkPlayerRole playerRole;

        private Vector2 moveInput;
        private float verticalInput;

        private bool isControlled;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            playerRole = GetComponent<NetworkPlayerRole>();

            if (movementAudio == null)
                movementAudio = GetComponent<AudioSource>();

            if (movementAudio == null)
                movementAudio = gameObject.AddComponent<AudioSource>();

            movementAudio.clip = movementSound;
            movementAudio.loop = true;
            movementAudio.playOnAwake = false;
            movementAudio.volume = movementSoundVolume;
            movementAudio.spatialBlend = 1f;

            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.linearDamping = 0.3f;

            // Os drones começam sem controlo.
            rb.useGravity = false;
            rb.isKinematic = true;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            RefreshControlState();
        }

        public override void OnStartLocalPlayer()
        {
            base.OnStartLocalPlayer();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            RefreshControlState();
        }

        public override void OnStopLocalPlayer()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            base.OnStopLocalPlayer();
        }

        public void RefreshControlState()
        {
            bool canFly =
                playerRole != null && playerRole.canMove;

            // Só o proprietário pode controlar a física e o input.
            isControlled = isLocalPlayer && canFly;

            rb.isKinematic = !isLocalPlayer;
            rb.useGravity = isLocalPlayer && !canFly;

            if (!isControlled)
            {
                moveInput = Vector2.zero;
                verticalInput = 0f;

                if (isLocalPlayer && rb != null)
                    rb.linearVelocity = Vector3.zero;
            }

            // A animação deve ser atualizada em todas as cópias.
            foreach (Animator anim in droneAnimators)
            {
                if (anim != null)
                    anim.SetBool(IsFlyingHash, canFly);
            }

            if (movementAudio != null)
            {
                if (isControlled && movementSound != null)
                {
                    if (!movementAudio.isPlaying)
                        movementAudio.Play();
                }
                else
                {
                    movementAudio.Stop();
                }
            }
        }

        private void Update()
        {
            if (!isControlled)
                return;

            if (Keyboard.current == null ||
                Mouse.current == null)
                return;

            moveInput = Vector2.zero;
            verticalInput = 0f;

            // Movimento horizontal
            if (Keyboard.current.wKey.isPressed)
                moveInput.y += 1f;

            if (Keyboard.current.sKey.isPressed)
                moveInput.y -= 1f;

            if (Keyboard.current.dKey.isPressed)
                moveInput.x += 1f;

            if (Keyboard.current.aKey.isPressed)
                moveInput.x -= 1f;

            moveInput = Vector2.ClampMagnitude(moveInput, 1f);

            // Movimento vertical
            if (Keyboard.current.spaceKey.isPressed)
                verticalInput += 1f;

            if (Keyboard.current.leftShiftKey.isPressed)
                verticalInput -= 1f;

            // Rotação horizontal
            if (yawPivot != null)
            {
                float yawDelta =
                    Mouse.current.delta.x.ReadValue()
                    * rotationSensitivity;

                yawPivot.Rotate(
                    0f,
                    yawDelta,
                    0f,
                    Space.Self
                );
            }
        }

        private void FixedUpdate()
        {
            if (!isControlled || rb.isKinematic)
                return;

            if (yawPivot == null)
                return;

            Vector3 movementHorizontal =
                yawPivot.right * moveInput.x +
                yawPivot.forward * moveInput.y;

            Vector3 movementVertical =
                transform.up * verticalInput;

            rb.linearVelocity =
                movementHorizontal * moveSpeed +
                movementVertical * verticalSpeed;
        }

        private void OnDisable()
        {
            if (movementAudio != null)
                movementAudio.Stop();
        }
    }
}