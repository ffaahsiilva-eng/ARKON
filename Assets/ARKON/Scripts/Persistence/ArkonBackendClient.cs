using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Arkon.Persistence
{
    /// <summary>
    /// Secure HTTP+JSON client for communicating with the external ARKON PostgreSQL Backend.
    /// Unity NEVER connects directly to PostgreSQL and NEVER stores database credentials.
    /// </summary>
    public class ArkonBackendClient : MonoBehaviour
    {
        public static ArkonBackendClient Instance { get; private set; }

        [Header("Backend Endpoint (Sem credenciais de DB no cliente)")]
        [SerializeField] private string baseUrl = "http://localhost:5080/api";
        private string authToken;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void SetAuthToken(string token) => authToken = token;

        public void SaveWalletAndTransaction(string characterId, long betaCoinBalance, string txJson, Action<bool, string> callback = null)
        {
            string payload = $"{{\"characterId\":\"{characterId}\",\"betaCoinBalance\":{betaCoinBalance},\"transaction\":{txJson}}}";
            StartCoroutine(PostJson($"{baseUrl}/economy/transaction", payload, callback));
        }

        public void SaveProfessionProgress(string characterId, string professionId, int level, int currentXp, Action<bool, string> callback = null)
        {
            string payload = $"{{\"characterId\":\"{characterId}\",\"professionId\":\"{professionId}\",\"level\":{level},\"currentXp\":{currentXp}}}";
            StartCoroutine(PostJson($"{baseUrl}/professions/progress", payload, callback));
        }

        private IEnumerator PostJson(string url, string jsonBody, Action<bool, string> callback)
        {
            using (var req = new UnityWebRequest(url, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
                req.uploadHandler = new UploadHandlerRaw(bodyRaw);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(authToken))
                    req.SetRequestHeader("Authorization", $"Bearer {authToken}");

                yield return req.SendWebRequest();

                bool ok = req.result == UnityWebRequest.Result.Success;
                callback?.Invoke(ok, ok ? req.downloadHandler.text : req.error);
            }
        }
    }
}
