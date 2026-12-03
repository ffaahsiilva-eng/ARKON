using UnityEngine;
using UnityEngine.UI;
using Survival2D.Inventory;

namespace Survival2D.UI
{
    /// <summary>
    /// Displays the player's real character name (FabregasZ) in crisp world-space text above their head.
    /// </summary>
    public class PlayerNameplateUI : MonoBehaviour
    {
        private Transform player;
        private Transform plateRoot;
        private Canvas plateCanvas;
        private Text nameText;
        private Camera mainCam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerNameplateUI>() != null) return;
            var go = new GameObject("ArkonPlayerNameplate");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayerNameplateUI>();
        }

        private void Awake()
        {
            BuildPlate();
        }

        private void BuildPlate()
        {
            var go = new GameObject("PlayerOverheadName");
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * 0.0085f;
            plateRoot = go.transform;

            plateCanvas = go.AddComponent<Canvas>();
            plateCanvas.renderMode = RenderMode.WorldSpace;
            plateCanvas.sortingOrder = 32;

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(420f, 80f);

            var txtGo = new GameObject("NameText");
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            nameText = txtGo.AddComponent<Text>();
            nameText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            nameText.text = ArkonCharacterSelectScreen.SelectedCharacterName;
            nameText.fontSize = 36;
            nameText.fontStyle = FontStyle.Bold;
            nameText.alignment = TextAnchor.MiddleCenter;
            nameText.color = Color.white;
            nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
            nameText.verticalOverflow = VerticalWrapMode.Overflow;
            nameText.raycastTarget = false;

            var outline = txtGo.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2.2f, -2.2f);

            var shadow = txtGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        private void LateUpdate()
        {
            if (plateRoot == null) return;

            bool hide = ArkonLoadingScreen.IsShowing || ArkonCharacterSelectScreen.IsShowing;
            if (plateRoot.gameObject.activeSelf == hide)
            {
                plateRoot.gameObject.SetActive(!hide);
            }
            if (hide) return;

            if (player == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null)
                {
                    player = p.transform;
                    plateRoot.SetParent(player, false);
                    plateRoot.localScale = Vector3.one * 0.0085f;
                }
                if (player == null) return;
            }

            if (mainCam == null) mainCam = Camera.main;
            if (plateCanvas != null && plateCanvas.worldCamera == null && mainCam != null)
            {
                plateCanvas.worldCamera = mainCam;
            }

            plateRoot.position = player.position + new Vector3(0f, 2.25f, 0f);
            if (mainCam != null)
            {
                plateRoot.rotation = mainCam.transform.rotation;
            }

            if (nameText != null)
            {
                string desired = CharacterStats.Instance != null
                    ? CharacterStats.Instance.GetHeroName()
                    : ArkonCharacterSelectScreen.SelectedCharacterName;
                if (nameText.text != desired) nameText.text = desired;
            }
        }
    }
}
