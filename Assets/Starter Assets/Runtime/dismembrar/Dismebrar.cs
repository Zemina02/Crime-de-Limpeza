using UnityEngine;

namespace StarterAssets
{
public class Dismebrar : MonoBehaviour
{
    [Header("Detecao")]
        public LayerMask interactLayer;
        public float dismemberRange = 5f;
        private Transform targetTransform;

        [Header("Fisica")]
        public float upwardForce = 2f;
        public float forwardForce = 3f;

    private StarterAssetsInputs _input;
    private Camera _mainCamera;
    private bool useWasPressed;

    public GameObject HeadPrefab;
    public GameObject LarmPrefab;
    public GameObject RarmPrefab;
    public GameObject LlegPrefab;
    public GameObject RlegPrefab;



    private void Start()
    {
        _input = GetComponent<StarterAssetsInputs>();
    }


        public void Dismember()
        {
            if (_input == null)
                return;

            if (_input.use && !useWasPressed)
            {
                TryDismember();
            }

            useWasPressed = _input.use;
        }


        private void TryDismember()
        {
            if (_mainCamera == null)
                _mainCamera = Camera.main;

            if (_mainCamera == null)
                return;

            Ray ray = _mainCamera.ScreenPointToRay(
                new Vector3(Screen.width / 2f, Screen.height / 2f)
            );

            if (!Physics.Raycast(
                ray,
                out RaycastHit hit,
                dismemberRange,
                interactLayer,
                QueryTriggerInteraction.Ignore))
            {
                return;
            }

            // vERIFICAR se a parte é cortavel.
            SeparableBodyPart part =
                hit.collider.GetComponentInParent<SeparableBodyPart>();

            if (part == null)
            {
                Debug.Log("O objeto atingido nao e uma parte separavel.");
                return;
            }
            else
            {
                    Debug.Log("Parte separavel atingida: " + part.name);


                targetTransform = hit.collider.transform;
                hit.collider.gameObject.transform.localScale = Vector3.zero;
                hit.collider.gameObject.SetActive(false);

                part.GetBodyParts();
                switch (part.partType)
                {
                    case SeparableBodyPart.BodyPartType.Head:

                        Debug.Log("Cortando a cabeca.");
                        GameObject head = Instantiate(HeadPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Larm:
                        Debug.Log("Cortando o braco esquerdo.");
                        GameObject larm = Instantiate(LarmPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Rarm:
                        Debug.Log("Cortando o braco direito.");
                        GameObject rarm = Instantiate(RarmPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Lleg:
                        Debug.Log("Cortando a perna esquerda.");
                        GameObject lleg = Instantiate(LlegPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    case SeparableBodyPart.BodyPartType.Rleg:
                        Debug.Log("Cortando a perna direita.");
                        GameObject rleg = Instantiate(RlegPrefab, targetTransform.position, targetTransform.rotation);
                        break;
                    default:
                        break;
                }
            }


        }

    
}
}