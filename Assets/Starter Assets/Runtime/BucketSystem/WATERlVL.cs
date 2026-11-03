
using UnityEngine;

namespace StarterAssets
{
    public class WATERlVL : MonoBehaviour
    {
        [Header("Water Visual")]
        [SerializeField] private float maxWaterHeight = 1f;
        [SerializeField] private float emptyYPosition = 0f;
        public float quantidade = 0f;


        private Vector3 initialScale;
        private Vector3 initialPosition;

        private void Awake()
        {
            initialScale = transform.localScale;
            initialPosition = transform.localPosition;
        }

        public void UpdateWaterLevel(float water, float capacity)
        {
            if (capacity <= 0f)
                return;

            float percentage = Mathf.Clamp01(water / capacity);

            Vector3 scale = initialScale;
            scale.y = initialScale.y * percentage;
            transform.localScale = scale;

            Vector3 position = initialPosition;
            position.y = emptyYPosition +
                         (maxWaterHeight * percentage * 0.5f);

            transform.localPosition = position;
        }
    }
}
