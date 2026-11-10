using UnityEngine;

public class CabinetDoor : MonoBehaviour
{
    public GameObject door1;
    public GameObject door2;

    bool open = false;

    public void ToggleDoor()
    {
        open = !open;

        if (door1 != null)
        {
            door1.SetActive(!open);
        }

        if (door2 != null)
        {
            door2.SetActive(!open);
        }
    }
}