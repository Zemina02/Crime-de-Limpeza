using Mirror;
using UnityEngine;

public class NetworkBodyDismember : NetworkBehaviour
{
    [Tooltip("Arrasta para aqui os objetos das 5 partes cortáveis do corpo na cena.")]
    public SeparableBodyPart[] bodyParts;

    // Sincroniza o estado (cortado/não cortado) de cada parte pelo seu índice
    public readonly SyncList<bool> isPartCut = new SyncList<bool>();

    public override void OnStartServer()
    {
        base.OnStartServer();
        isPartCut.Clear();
        for (int i = 0; i < bodyParts.Length; i++)
            isPartCut.Add(false);
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        isPartCut.Callback += OnPartCutChanged;

        // Aplica o estado atual caso o cliente entre com partes já cortadas
        for (int i = 0; i < isPartCut.Count; i++)
        {
            if (isPartCut[i])
                HideBodyPart(i);
        }
    }

    private void OnPartCutChanged(SyncList<bool>.Operation op, int index, bool oldItem, bool newItem)
    {
        if (newItem)
            HideBodyPart(index);
    }

    [Server]
    public bool ServerMarkPartCut(SeparableBodyPart part)
    {
        int index = System.Array.IndexOf(bodyParts, part);
        if (index < 0 || index >= isPartCut.Count || isPartCut[index])
            return false;

        isPartCut[index] = true;
        HideBodyPart(index);
        return true;
    }

    private void HideBodyPart(int index)
    {
        if (index < 0 || index >= bodyParts.Length || bodyParts[index] == null)
            return;

        GameObject partObj = bodyParts[index].gameObject;
        partObj.transform.localScale = Vector3.zero;
        partObj.SetActive(false);
    }
}
