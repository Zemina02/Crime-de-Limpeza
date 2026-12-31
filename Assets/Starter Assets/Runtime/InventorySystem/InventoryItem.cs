using Mirror;
using UnityEngine;

namespace StarterAssets
{
    // O servidor decide quem tem o item; cada cliente mostra-o de acordo com esse estado.
    // O objeto nunca é desativado nem mudado de pai, para o Mirror continuar a sincronizá-lo.
    [RequireComponent(typeof(NetworkIdentity))]
    public class InventoryItem : NetworkBehaviour
    {
        [SerializeField] public ItemData itemData;
        [SerializeField, Min(1)] private int quantity = 1;

        [SyncVar] private PlayerInventory holder;
        [SyncVar] private bool equipped;

        private Renderer[] _renderers;
        private Collider[] _colliders;
        private Rigidbody _body;
        private NetworkTransformBase _netTransform;

        private bool _stateApplied;
        private bool _wasHeld;
        private bool _wasVisible;

        public ItemData ItemData => itemData;
        public int Quantity => quantity;
        public PlayerInventory Holder => holder;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            _body = GetComponent<Rigidbody>();
            _netTransform = GetComponent<NetworkTransformBase>();
        }

        public override void OnStartClient()
        {
            // Só o servidor simula a física.
            if (!isServer && _body != null)
                _body.isKinematic = true;
        }

        public bool TryCollect(PlayerInventory inventory)
        {
            if (inventory == null || itemData == null)
                return false;

            return inventory.RequestPickup(this);
        }

        private void LateUpdate()
        {
            bool held = holder != null;
            bool visible = !held || equipped;

            if (!_stateApplied || held != _wasHeld || visible != _wasVisible)
                ApplyState(held, visible);

            // LateUpdate corre depois do NetworkTransform, por isso a mão tem prioridade.
            if (held && holder.ItemHolder != null)
            {
                Transform hand = holder.ItemHolder;
                transform.SetPositionAndRotation(hand.position, hand.rotation * hand.localRotation);
            }
        }

        private void ApplyState(bool held, bool visible)
        {
            _stateApplied = true;
            _wasHeld = held;
            _wasVisible = visible;

            foreach (Renderer r in _renderers)
                if (r != null) r.enabled = visible;

            foreach (Collider c in _colliders)
                if (c != null) c.enabled = !held;

            if (_body != null)
                _body.isKinematic = held || !isServer;
        }

        [Server]
        public void ServerPickUp(PlayerInventory newHolder)
        {
            holder = newHolder;
            equipped = false;
        }

        [Server]
        public void ServerSetEquipped(bool value)
        {
            equipped = value;
        }

        [Server]
        public void ServerDrop(Vector3 position)
        {
            holder = null;
            equipped = false;

            transform.position = position;

            if (_netTransform != null)
                _netTransform.ServerTeleport(position, transform.rotation);

            ApplyState(false, true);
        }
    }
}

/*using UnityEngine;

namespace StarterAssets
{
    public class InventoryItem : MonoBehaviour
    {
        [SerializeField] public ItemData itemData;
        [SerializeField, Min(1)] private int quantity = 1;

        public ItemData ItemData => itemData;
        public int Quantity => quantity;

        public bool TryCollect(PlayerInventory inventory)
        {
            if (inventory == null || itemData == null)
                return false;

            if (!inventory.AddItem(itemData, quantity, gameObject))
                return false;

            return true;
        }
    }
}*/