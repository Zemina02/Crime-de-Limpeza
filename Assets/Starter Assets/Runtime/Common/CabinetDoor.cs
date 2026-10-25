using UnityEngine;

public class CabinetDoor : MonoBehaviour
{
    public GameObject door1;
    public GameObject door2;

    bool open = false;

    public void ToggleDoor()
    {
        open = !open;

        door1.SetActive(!open);
        door2.SetActive(!open);
    }
}