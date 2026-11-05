
using System;
using UnityEngine;

namespace StarterAssets
{
    public class WATERlVL : MonoBehaviour
    {
        [Header("Water Visual")]
        [SerializeField] private float maxWaterHeight = 1.1f;
        [SerializeField] private float emptyYPosition = -1f;
        public float quantidade;
        [SerializeField] private Renderer rend;

        [SerializeField] private float capacity = 100f;
        [SerializeField] private float empty = 0f;
        [SerializeField] private float currentWater = 0f;
        public float fillSpeed = 20f;

        private Vector3 initialScale;
        private Vector3 initialPosition;

        private void Awake()
        {
            initialScale = transform.localScale;
            initialPosition = transform.localPosition;
        }

        public void UpdateWaterLevel(/* float water, float capacidade */)
        {
            currentWater += fillSpeed * Time.deltaTime;

            currentWater = Mathf.Clamp(
                currentWater,
                0f,
                capacity
            );

            float OldRange = capacity - empty;
            float NewRange = maxWaterHeight - emptyYPosition;

            quantidade = (currentWater * NewRange / OldRange) + emptyYPosition;

            rend = GetComponent<Renderer>();
            rend.material.SetFloat("_Levelofwater", quantidade);
        }
    }
}
