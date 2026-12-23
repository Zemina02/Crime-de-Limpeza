
using Mirror;

public class NetworkPlayerRole : NetworkBehaviour
{
    [SyncVar]
    public int team;

    // 0 = Detective
    // 1 = Cleanup
    // 2 = Drone

    [SyncVar]
    public bool canMove;

    [Server]
    public void SetRole(int newTeam)
    {
        team = newTeam;
        canMove = false;
    }

    [Server]
    public void SetMovement(bool enabled)
    {
        canMove = enabled;
    }
}
