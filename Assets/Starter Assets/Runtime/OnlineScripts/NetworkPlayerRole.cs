

using Mirror;

namespace StarterAssets
{
    public class NetworkPlayerRole : NetworkBehaviour
    {
        [SyncVar]
        public int team;

        [SyncVar(hook = nameof(OnCanMoveChanged))]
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

        private void OnCanMoveChanged(bool oldValue, bool newValue)
        {
            RefreshComponents();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            RefreshComponents();
        }

        private void RefreshComponents()
        {
            DroneOnlineController drone =
                GetComponent<DroneOnlineController>();

            if (drone != null)
                drone.RefreshControlState();

            FirstPersonController player =
                GetComponent<FirstPersonController>();

            if (player != null)
                player.RefreshControlState();
        }
    }
}