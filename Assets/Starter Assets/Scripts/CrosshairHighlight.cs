using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class CrosshairHighlight : MonoBehaviour
{
    [Header("Deteção")]
    [SerializeField] private LayerMask interactLayer = ~0;
    [SerializeField] private float range = 3f;

    [Header("Cores")]
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.6f);
    [SerializeField] private Color highlightColor = Color.green;
    private Image image;
    private void Awake()
    {
        image = GetComponent<Image>();
        image.color = normalColor;
    }
    private void Update()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
 
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        bool canGrab = false;
 
        if (Physics.Raycast(ray, out RaycastHit hit, range, interactLayer,
                            QueryTriggerInteraction.Ignore))
        {
            Rigidbody rb = hit.collider.GetComponentInParent<Rigidbody>();
            canGrab = rb != null && !rb.isKinematic;
        }
 
        image.color = canGrab ? highlightColor : normalColor;
    } 
}
