using UnityEditor;
using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Inventory/Item")]
public class ItemData : ScriptableObject
{
    public string itemId;
    public string itemName;
    public Sprite icon;
    public GameObject heldPrefab;
    public GameObject prefab;
    public bool canBeEquipped = true;
    public int maxStack = 1;
    public ItemAction action;
}