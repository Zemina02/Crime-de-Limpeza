using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class DroneFlightController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float verticalSpeed = 3f;

    [Header("Rotation (FPS Style)")]
    // Ajustado para uma sensibilidade confortável de FPS
    [SerializeField] private float rotationSensitivity = 0.5f; 
    [SerializeField] private Transform yawPivot;
    [SerializeField] private Animator[] droneAnimators;
    
    private static readonly int IsFlyingHash = Animator.StringToHash("isFlying");

    [Header("Movement Audio")]
    [SerializeField] private AudioClip movementSound;
    [SerializeField, Range(0f, 1f)] private float movementSoundVolume = 0.5f;
    [SerializeField] private AudioSource movementAudio;

    private Rigidbody rb;
    private Vector2 moveInput;
    private float verticalInput;
    private float mouseXInput;
    private bool isControlled;

    [SerializeField] private Transform droneVisual;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (movementAudio == null)
            movementAudio = GetComponent<AudioSource>();
        if (movementAudio == null)
            movementAudio = gameObject.AddComponent<AudioSource>();

        movementAudio.clip = movementSound;
        movementAudio.loop = true;
        movementAudio.playOnAwake = false;
        movementAudio.volume = movementSoundVolume;
        movementAudio.spatialBlend = 1f;
        
        // Configuração Física FPS Perfeita:
        // 1. Bloqueamos apenas X e Z para o drone não tombar.
        // 2. Deixamos o Y LIVRE para a rotação física fluida de FPS.
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        
        //rb.useGravity = false; 

        // 3. Aplicamos um atrito angular alto para o drone PARAR de rodar assim que largas o rato
        // Isto impede que ele continue a girar sozinho após raspar numa parede
        //rb.angularDamping = 10f; 
        rb.linearDamping = 0.3f;

        Cursor.lockState = CursorLockMode.Locked;

        SetControlled(false);
    }

    private void OnDisable()
    {
        if (rb != null)
            SetControlled(false);
    }

    public void SetControlled(bool value)
    {
        isControlled = value;
        rb.useGravity = !value;

        foreach (var anim in droneAnimators)
            if (anim != null)
                anim.SetBool(IsFlyingHash, value);

        if (value)
        {
            if (movementSound != null && !movementAudio.isPlaying)
                movementAudio.Play();
        }
        else
        {
            moveInput = Vector2.zero;
            verticalInput = 0f;
            movementAudio.Stop();
        }


    }

    private void Update()
    {
        if (!isControlled) return;
        if (Keyboard.current == null || Mouse.current == null) return;

        moveInput = Vector2.zero;
        verticalInput = 0f;

        // Movimento Horizontal (W, A, S, D)
        if (Keyboard.current.wKey.isPressed) moveInput.y += 1f;
        if (Keyboard.current.sKey.isPressed) moveInput.y -= 1f;
        if (Keyboard.current.dKey.isPressed) moveInput.x += 1f;
        if (Keyboard.current.aKey.isPressed) moveInput.x -= 1f;
        moveInput = moveInput.normalized;

        // Movimento Vertical (Espaço = Subir, Shift = Descer)
        if (Keyboard.current.spaceKey.isPressed) verticalInput += 1f;
        if (Keyboard.current.leftShiftKey.isPressed) verticalInput -= 1f;

        // Captura o movimento do rato no eixo X
        //yawPivot.Rotate(0f, mouseXInput * rotationSensitivity, 0f, Space.Self);
        //mouseXInput = Mouse.current.delta.x.ReadValue();

        float yawDelta = Mouse.current.delta.x.ReadValue() * rotationSensitivity;
        yawPivot.Rotate(0f, yawDelta, 0f, Space.Self);
        //droneVisual.Rotate(0f, yawDelta, 0f, Space.Self);

        //mouseXInput = 0f;
    }

    private void FixedUpdate()
    {
        if (!isControlled) return;
        
        Vector3 movementHorizontal = yawPivot.right * moveInput.x + yawPivot.forward * moveInput.y;
        Vector3 movementVertical = transform.up * verticalInput;
        
        //Vector3 targetVelocity = (movementHorizontal * moveSpeed) + (movementVertical * verticalSpeed);

        // 3. Aplica a velocidade linear
        rb.linearVelocity = movementHorizontal * moveSpeed + movementVertical * verticalSpeed;
    }
}


