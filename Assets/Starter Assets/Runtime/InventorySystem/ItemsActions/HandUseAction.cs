using UnityEngine;

namespace StarterAssets
{
    
[CreateAssetMenu(
    fileName = "HandUseAction",
    menuName = "Inventory/Actions/Hand Use"
)]
public class HandUseAction : ItemAction
{
    public override void Use(GameObject user, ItemData data)
    {
        PickItemsScript pickup = user.GetComponent<PickItemsScript>();

        if (pickup != null)
            pickup.HandleHandUse();
        else
            Debug.LogWarning("PickItemsScript não encontrado.", user);
    }
}
}