
using UnityEngine;

public class ToiletLid : MonoBehaviour
{
    public float rotationSpeed = 120f;

    [Header("Colisões")]
    [Tooltip("A tampa pára se houver uma parte do corpo (ou outro objeto com física) no caminho")]
    public bool blockWhenObstructed = true;
    [Tooltip("Profundidade (em metros) de sobreposição a partir da qual a tampa pára")]
    public float tolerance = 0.004f;

    private bool isOpen = false;
    private SafeMover mover;

    void Start()
    {
        // Abre -90 graus no eixo X, como antes
        mover = new SafeMover(transform, Vector3.zero, new Vector3(-90f, 0f, 0f),
                              rotationSpeed, 0f, blockWhenObstructed, tolerance);

        if (blockWhenObstructed && GetComponentsInChildren<Collider>().Length == 0)
            Debug.LogWarning("ToiletLid: a tampa não tem Collider (use um Box Collider), " +
                             "por isso não consegue detetar obstruções.", this);
    }

    void Update()
    {
        mover.Step(isOpen, Time.deltaTime);
    }

    public void ToggleLid()
    {
        isOpen = !isOpen;
    }
}

/*using UnityEngine;

public class ToiletLid : MonoBehaviour
{
    public float rotationSpeed = 120f;

    private bool isOpen = false;

    private Quaternion closedRotation;
    private Quaternion openRotation;

    void Start()
    {
        closedRotation = transform.localRotation;

        openRotation = closedRotation * Quaternion.Euler(-90f, 0f, 0f);
    }

    void Update()
    {
        Quaternion targetRotation =
            isOpen ? openRotation : closedRotation;

        transform.localRotation = Quaternion.RotateTowards(
            transform.localRotation,
            targetRotation,
            rotationSpeed * Time.deltaTime
        );
    }

    public void ToggleLid()
    {
        isOpen = !isOpen;
    }
}*/