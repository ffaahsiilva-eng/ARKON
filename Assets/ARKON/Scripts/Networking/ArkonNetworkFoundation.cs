using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Arkon.NPCs;
using Arkon.Dialogue;
using Arkon.Gathering;
using Arkon.Professions;
using Survival2D.Inventory;

#if ARKON_NGO
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
#endif

namespace Arkon.Networking
{
#if ARKON_NGO
    /// <summary>
    /// Shared server-synchronized NPC wrapper (Gareth) so all clients see the exact same instance,
    /// position, budget, and purchase count.
    /// </summary>
    public class ArkonNetworkNpc : NetworkBehaviour
    {
        public readonly NetworkVariable<long> SyncedBudget = new NetworkVariable<long>(25000);
        public readonly NetworkVariable<int> SyncedStoredUnits = new NetworkVariable<int>(0);

        private ArkonNpcController npcController;

        private void Awake()
        {
            npcController = GetComponent<ArkonNpcController>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer && npcController != null)
            {
                SyncedBudget.Value = npcController.RemainingBudgetBetaCoin;
                SyncedStoredUnits.Value = npcController.CurrentStoredUnits;
            }
            SyncedBudget.OnValueChanged += (_, __) => SyncToController();
            SyncedStoredUnits.OnValueChanged += (_, __) => SyncToController();
            SyncToController();
        }

        public void PushServerState()
        {
            if (!IsServer || npcController == null) return;
            SyncedBudget.Value = npcController.RemainingBudgetBetaCoin;
            SyncedStoredUnits.Value = npcController.CurrentStoredUnits;
        }

        private void SyncToController()
        {
            npcController?.ApplySyncedState(SyncedBudget.Value, SyncedStoredUnits.Value);
        }
    }

    /// <summary>
    /// Shared server-synchronized 2D resource node (Tree / Ore) so depleted/regenerated visuals
    /// and available unit count match across all connected players.
    /// </summary>
    public class ArkonNetworkResourceNode : NetworkBehaviour
    {
        public readonly NetworkVariable<int> SyncedAvailable = new NetworkVariable<int>(3);
        private ArkonResourceNode node;

        private void Awake()
        {
            node = GetComponent<ArkonResourceNode>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer && node != null)
            {
                SyncedAvailable.Value = node.availableQuantity;
                node.OnQuantityChanged += q => { if (IsServer) SyncedAvailable.Value = q; };
            }
            SyncedAvailable.OnValueChanged += (_, val) => node?.ApplySyncedQuantity(val);
            if (node != null) node.ApplySyncedQuantity(SyncedAvailable.Value);
        }
    }

    /// <summary>
    /// Server-authoritative player controller in ARKON_Multiplayer_Test using Netcode for GameObjects.
    /// </summary>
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
                TryInteractNearest();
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

    /// <summary>
    /// Simple Host / Server / Client connection bar for ARKON_Multiplayer_Test.
    /// </summary>
    public class ArkonNetworkBootstrapUI : MonoBehaviour
    {
        private void Start()
        {
            var canvasGo = new GameObject("ArkonNetBootstrapCanvas");
            canvasGo.transform.SetParent(transform, false);
            var c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 950;
            canvasGo.AddComponent<GraphicRaycaster>();

            CreateNetBtn(canvasGo.transform, "Start Host", new Vector2(80f, -30f), () => NetworkManager.Singleton?.StartHost());
            CreateNetBtn(canvasGo.transform, "Start Client", new Vector2(210f, -30f), () => NetworkManager.Singleton?.StartClient());
            CreateNetBtn(canvasGo.transform, "Start Server", new Vector2(340f, -30f), () => NetworkManager.Singleton?.StartServer());
        }

        private static void CreateNetBtn(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(118f, 34f);

            var img = go.AddComponent<Image>();
            img.color = new Color(0.14f, 0.12f, 0.18f, 0.92f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var tGo = new GameObject("Label");
            tGo.transform.SetParent(go.transform, false);
            var tRt = tGo.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            var t = tGo.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = label;
            t.fontSize = 13;
            t.fontStyle = FontStyle.Bold;
            t.color = Color.white;
            t.alignment = TextAnchor.MiddleCenter;
        }
    }
#else
    /// <summary>
    /// Local controller for ARKON_Multiplayer_Test active while ARKON_NGO Scripting Define is not yet enabled.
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
