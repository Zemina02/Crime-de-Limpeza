using UnityEngine;

namespace StarterAssets
{
    [CreateAssetMenu(
        fileName = "BucketUseAction",
        menuName = "Inventory/Actions/Bucket Use"
    )]
    public class BucketUseAction : ItemAction
    {
        public override void Use(GameObject user, ItemData data)
        {
            if (user == null || data == null)
                return;

            // Get the player's inventory
            PlayerInventory inventory =
                user.GetComponent<PlayerInventory>();

            if (inventory == null)
            {
                Debug.LogError("PlayerInventory not found!");
                return;
            }

            GameObject equippedBucket = inventory.EquippedObject;

            if (equippedBucket == null)
                return;

            WATERlVL waterVisual =
                equippedBucket.GetComponentInChildren<WATERlVL>(true);

            if (waterVisual == null)
            {
                Debug.LogError("WATERlVL not found!");
                return;
            }

            BucketScript bucketScript = user.GetComponent<BucketScript>();

            if (bucketScript != null)
            {
                bucketScript.HandleBucketUse(waterVisual);
            }
        }
    }
}