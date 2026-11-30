using UnityEditor;
using UnityEngine;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically applies the female hero model and Mixamo slash/run/dash/death animations on domain reload.
    /// </summary>
    [InitializeOnLoad]
    public static class ApplyFemaleHeroAutoSetup
    {
        private const string AutoSetupKey = "Survival2D_FemaleHeroAutoSetup_v3";

        static ApplyFemaleHeroAutoSetup()
        {
            EditorApplication.delayCall += RunAutoSetup;
        }

        private static void RunAutoSetup()
        {
            if (EditorPrefs.GetBool(AutoSetupKey, false)) return;
            EditorPrefs.SetBool(AutoSetupKey, true);

            Debug.Log("[Setup] Auto-configurando Heroína e Animação de Morte dos Monstros...");
            try
            {
                IsometricGameSetup.ApplyHeroFbxSetup(false);
                IsometricGameSetup.ApplyEnemyFbxSetup(false);
                Debug.Log("[Setup] Heroína e Monstros com animação de morte configurados com sucesso!");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Setup] Erro ao aplicar setup: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }
}
