using UnityEngine;

namespace StarterAssets
{
    public class BucketScript : MonoBehaviour
    {
        [Header("Water Settings")]
        public float capacity = 100f;
        public float currentWater = 0f;
        public float fillSpeed = 20f;

        [Header("Interaction")]
        public float interactionDistance = 3f;


        public void HandleBucketUse(WATERlVL waterVisual)
        {
            if (waterVisual == null)
                return;

            if (waterVisual.quantidade >= capacity){
                Debug.Log("Is full");
                return;
            }
            Camera cam = Camera.main;

            if (cam == null)
                return;

            Ray ray = cam.ScreenPointToRay(
                new Vector2(Screen.width / 2f, Screen.height / 2f)
            );

            if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance))
                return;

            WaterScource source =
                hit.collider.GetComponentInParent<WaterScource>();

            if (source == null){
                Debug.Log("nao encontrado objeto com waterscorce");
                return;}

            waterVisual.quantidade += fillSpeed * Time.deltaTime;

            waterVisual.quantidade = Mathf.Clamp(
                waterVisual.quantidade,
                0f,
                capacity
            );

            currentWater = waterVisual.quantidade;
            Debug.Log("Current Water: " + waterVisual.quantidade);
        }



    }
}