using UnityEngine;

public class CrateOpen : MonoBehaviour
{
    public GameObject topFace;

    private bool open = false;

    public void ToggleCrate()
    {
        open = !open;

        topFace.SetActive(!open);
    }
}
