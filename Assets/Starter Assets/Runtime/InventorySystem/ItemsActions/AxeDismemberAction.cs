using UnityEngine;

namespace StarterAssets
{
    
[CreateAssetMenu(
    fileName = "AxeDismemberAction",
    menuName = "Inventory/Actions/Axe Dismember"
)]
public class AxeDismemberAction : ItemAction
{
    public override void Use(GameObject user, ItemData data)
    {
        Dismebrar dismember = user.GetComponent<Dismebrar>();

        if (dismember != null)
            dismember.Dismember();
        else
            Debug.Log("Dismebrar não encontrado.", user);
    }
}
}