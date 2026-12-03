using UnityEngine;
using UnityEngine.InputSystem;
using Arkon.NPCs;
using Arkon.Dialogue;
using Arkon.Gathering;
using Arkon.Professions;
using Survival2D.Inventory;

#if ARKON_NGO
using Unity.Netcode;
#endif

namespace Arkon.Networking
{
    /// <summary>
    /// Modular multiplayer layer for ARKON Etapa 01 using Unity Netcode for GameObjects + Unity Transport.
    /// Automatically activates when com.unity.netcode.gameobjects is resolved (define ARKON_NGO).
    /// </summary>
#if ARKON_NGO
    public class ArkonNetworkPlayer : NetworkBehaviour
    {
        [SerializeField] private float moveSpeed = 5.5f;
        private Rigidbody2D rb2d;

        private void Awake()
        {
            rb2d = GetComponent<Rigidbody2D>();
        }

        private void Update()
        {
            if (!IsOwner) return;

            Vector2 move = Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) move.y += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) move.y -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) move.x += 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) move.x -= 1f;
            }
            if (move.sqrMagnitude > 1f) move.Normalize();
            MoveServerRpc(move);

            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                TryInteractNearest();
            }
        }

        [ServerRpc]
        private void MoveServerRpc(Vector2 input)
        {
            if (input.sqrMagnitude > 1.05f) input.Normalize();
            if (rb2d != null)
                rb2d.linearVelocity = input * moveSpeed;
            else
                transform.position += new Vector3(input.x, input.y, 0f) * (moveSpeed * Time.deltaTime);
        }

        private void TryInteractNearest()
        {
            var npcs = FindObjectsByType<ArkonNpcController>();
            for (int i = 0; i < npcs.Length; i++)
            {
                if (npcs[i].ValidateInteractionDistance(transform.position))
                {
                    RequestNpcInteractServerRpc(npcs[i].Definition.npcId);
                    return;
                }
            }

            var nodes = FindObjectsByType<ArkonResourceNode>();
            for (int i = 0; i < nodes.Length; i++)
            {
                if (Vector3.Distance(nodes[i].transform.position, transform.position) <= nodes[i].interactionDistance)
                {
                    RequestGatherServerRpc(nodes[i].nodeId);
                    return;
                }
            }
        }

        [ServerRpc]
        private void RequestNpcInteractServerRpc(string npcId)
        {
            var npcs = FindObjectsByType<ArkonNpcController>();
            for (int i = 0; i < npcs.Length; i++)
            {
                if (npcs[i].Definition != null && npcs[i].Definition.npcId == npcId &&
                    npcs[i].ValidateInteractionDistance(transform.position))
                {
                    OpenNpcDialogueClientRpc(npcId, new ClientRpcParams
                    {
                        Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } }
                    });
                    return;
                }
            }
        }

        [ClientRpc]
        private void OpenNpcDialogueClientRpc(string npcId, ClientRpcParams rpcParams = default)
        {
            var npcs = FindObjectsByType<ArkonNpcController>();
            for (int i = 0; i < npcs.Length; i++)
            {
                if (npcs[i].Definition != null && npcs[i].Definition.npcId == npcId)
                {
                    ArkonDialogueUI.OpenFor(npcs[i], transform);
                    return;
                }
            }
        }

        [ServerRpc]
        private void RequestGatherServerRpc(string nodeId)
        {
            var nodes = FindObjectsByType<ArkonResourceNode>();
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].nodeId == nodeId)
                {
                    nodes[i].ValidateAndGatherServer(
                        transform.position,
                        InventoryManager.Instance,
                        ArkonProfessionService.Instance,
                        out _);
                    return;
                }
            }
        }
    }
#else
    /// <summary>
    /// Local fallback controller for ARKON_Multiplayer_Test before Unity resolves Netcode for GameObjects.
    /// </summary>
    public class ArkonNetworkPlayer : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 5.5f;

        private void Update()
        {
            Vector2 move = Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) move.y += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) move.y -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) move.x += 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) move.x -= 1f;
            }
            if (move.sqrMagnitude > 1f) move.Normalize();
            transform.position += new Vector3(move.x, move.y, 0f) * (moveSpeed * Time.deltaTime);

            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                var npcs = FindObjectsByType<ArkonNpcController>();
                for (int i = 0; i < npcs.Length; i++)
                {
                    if (npcs[i].ValidateInteractionDistance(transform.position))
                    {
                        ArkonDialogueUI.OpenFor(npcs[i], transform);
                        return;
                    }
                }

                var nodes = FindObjectsByType<ArkonResourceNode>();
                for (int i = 0; i < nodes.Length; i++)
                {
                    if (nodes[i].ValidateAndGatherServer(transform.position, InventoryManager.Instance, ArkonProfessionService.Instance, out string msg))
                    {
                        Debug.Log($"[ARKON Coleta] {msg}");
                        return;
                    }
                }
            }
        }
    }
#endif
}
