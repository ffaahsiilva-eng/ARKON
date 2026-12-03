using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arkon.Professions
{
    public enum ArkonProfessionId
    {
        Minerador,
        Lenhador,
        Agricultor,
        Pescador,
        Cacador,
        Ferreiro,
        Armeiro,
        Alfaiate,
        Alquimista,
        Carpinteiro
    }

    [Serializable]
    public class ProfessionProgress
    {
        public string professionId;
        public string displayName;
        public int level = 1;
        public int currentXp;
        public int xpToNextLevel = 100;
        public string futureSpecialization = "Nenhuma";
        public List<string> evolutionHistory = new List<string>();
    }

    [CreateAssetMenu(fileName = "ArkonProfession_", menuName = "ARKON/Profession Definition")]
    public class ArkonProfessionDefinition : ScriptableObject
    {
        public string professionId;
        public string displayName;
        [TextArea(2, 3)] public string description;
        public int baseXpPerLevel = 100;
        public string futureSpecialization;
        public bool enabledInEtapa01;
    }

    /// <summary>
    /// Server-authoritative profession progression supporting all 10 ARKON professions simultaneously.
    /// Etapa 01 actively awards XP for Lenhador (trees) and Minerador (ore veins).
    /// </summary>
    public class ArkonProfessionService : MonoBehaviour
    {
        public static ArkonProfessionService Instance { get; private set; }
        public static event Action<ProfessionProgress> OnProfessionUpdated;

        private readonly Dictionary<string, ProfessionProgress> professions = new Dictionary<string, ProfessionProgress>();

        public static readonly (string id, string name, string spec)[] CanonicalProfessions =
        {
            ("minerador", "Minerador", "Mestre Metalúrgico"),
            ("lenhador", "Lenhador", "Mestre Florestal"),
            ("agricultor", "Agricultor", "Agrônomo Real"),
            ("pescador", "Pescador", "Navegador dos Mares"),
            ("cacador", "Caçador", "Rastreador de Elite"),
            ("ferreiro", "Ferreiro", "Forjador Rúnico"),
            ("armeiro", "Armeiro", "Mestre de Lâminas"),
            ("alfaiate", "Alfaiate", "Tecelão Arcano"),
            ("alquimista", "Alquimista", "Grão-Alquimista"),
            ("carpinteiro", "Carpinteiro", "Construtor Real")
        };

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            InitializeAllProfessions();
        }

        private void InitializeAllProfessions()
        {
            professions.Clear();
            for (int i = 0; i < CanonicalProfessions.Length; i++)
            {
                var p = CanonicalProfessions[i];
                professions[p.id] = new ProfessionProgress
                {
                    professionId = p.id,
                    displayName = p.name,
                    level = 1,
                    currentXp = 0,
                    xpToNextLevel = 100,
                    futureSpecialization = p.spec
                };
            }
        }

        public IReadOnlyCollection<ProfessionProgress> GetAll() => professions.Values;

        public ProfessionProgress Get(string professionId)
        {
            professions.TryGetValue(professionId, out var p);
            return p;
        }

        /// <summary>
        /// Must only be invoked on the authoritative server after a valid gathering/crafting action.
        /// </summary>
        public bool GrantProfessionXpServer(string professionId, int xpAmount, string reason)
        {
            if (xpAmount <= 0 || !professions.TryGetValue(professionId, out var p)) return false;

            p.currentXp += xpAmount;
            while (p.currentXp >= p.xpToNextLevel)
            {
                p.currentXp -= p.xpToNextLevel;
                p.level++;
                p.xpToNextLevel = Mathf.RoundToInt(p.xpToNextLevel * 1.35f);
                p.evolutionHistory.Add($"Nível {p.level} alcançado ({reason})");
            }

            OnProfessionUpdated?.Invoke(p);
            return true;
        }

        public void ApplySyncedSnapshot(string professionId, int level, int currentXp, int xpToNext)
        {
            if (!professions.TryGetValue(professionId, out var p)) return;
            p.level = Mathf.Max(1, level);
            p.currentXp = Mathf.Max(0, currentXp);
            p.xpToNextLevel = Mathf.Max(50, xpToNext);
            OnProfessionUpdated?.Invoke(p);
        }
    }
}
