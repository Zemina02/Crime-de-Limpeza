using UnityEngine;

public class SeparableBodyPart : MonoBehaviour
{
    public enum BodyPartType
    {
        Head,
        Larm,
        Rarm,
        Lleg,
        Rleg
    }

    public BodyPartType partType;

    public void GetBodyParts()
    {
        GameObject myGameObject = gameObject;
        var MyGameObjectTag = myGameObject.tag;
        
        switch (MyGameObjectTag)
        {
            case "Head":
                Debug.Log("This is the head.");
                partType = BodyPartType.Head;
                break;
            case "Larm":
                Debug.Log("This is the left arm.");
                partType = BodyPartType.Larm;
                break;
            case "Rarm":
                Debug.Log("This is the right arm.");
                partType = BodyPartType.Rarm;
                break;
            case "Lleg":
                Debug.Log("This is the left leg.");
                partType = BodyPartType.Lleg;
                break;
            case "Rleg":
                Debug.Log("This is the right leg.");
                partType = BodyPartType.Rleg;
                break;
            default:
                break;
        }    
    }
}
