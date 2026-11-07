using UnityEngine;

namespace StarterAssets
{
    public class BucketScript : MonoBehaviour
    {
        [Header("Water Settings")]
        /* public float capacity = 100f;
        public float empty = 0f;
        public float currentWater = 0f;
        public float fillSpeed = 20f;
 */
        [Header("Interaction")]
        public float interactionDistance = 3f;


        public void HandleBucketUse(WATERlVL waterVisual)
        {
            if (waterVisual == null)
                return;

            /* if (currentWater >= capacity){
                Debug.Log("Is full");
                return;
            } */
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

            /* currentWater += fillSpeed * Time.deltaTime;

            currentWater = Mathf.Clamp(
                currentWater,
                0f,
                capacity
            );

             waterVisual.quantidade = currentWater; */
            waterVisual.UpdateWaterLevel(/* waterVisual.quantidade,capacity */);
        }



    }
}