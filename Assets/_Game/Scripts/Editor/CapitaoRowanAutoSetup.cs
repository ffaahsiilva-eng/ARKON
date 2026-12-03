using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically configures Npc_CapitaoRowan.fbx as Humanoid and wires
    /// Anim_CapitaoRowan_Idle.fbx (Offensive Idle) into Resources/NPCs/CapitaoRowanAnimator.controller.
    /// </summary>
    [InitializeOnLoad]
    public static class CapitaoRowanAutoSetup
    {
        private const string RowanFbxPath = "Assets/_Game/Resources/NPCs/Npc_CapitaoRowan.fbx";
        private const string RowanIdleFbxPath = "Assets/_Game/Models/HeroFBX/Anim_CapitaoRowan_Idle.fbx";
        private const string RowanCtrlPath = "Assets/_Game/Resources/NPCs/CapitaoRowanAnimator.controller";

        private const string ElaraFbxPath = "Assets/_Game/Resources/NPCs/Npc_MercadoraElara.fbx";
        private const string ElaraIdleFbxPath = "Assets/_Game/Models/HeroFBX/Anim_MercadoraElara_Idle.fbx";
        private const string ElaraCtrlPath = "Assets/_Game/Resources/NPCs/MercadoraElaraAnimator.controller";

        private const string PrefKey = "Survival2D_CapitaoRowanSetup_v3";

        static CapitaoRowanAutoSetup()
        {
            EditorApplication.delayCall += RunOnce;
        }

        private static void RunOnce()
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            if (!File.Exists(RowanFbxPath) && !File.Exists(ElaraFbxPath)) return;

            EditorPrefs.SetBool(PrefKey, true);
            ApplySetup();
        }

        [MenuItem("Survival Game/15. Configurar NPCs de Pedra-Clara (Modelos + Idle)")]
        public static void ApplySetup()
        {
            ConfigureHumanoidNpc(RowanFbxPath, RowanIdleFbxPath, RowanCtrlPath);
            ConfigureHumanoidNpc(ElaraFbxPath, ElaraIdleFbxPath, ElaraCtrlPath);
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureHumanoidNpc(string fbxPath, string idleFbxPath, string ctrlPath)
        {
            if (!File.Exists(fbxPath) || !File.Exists(idleFbxPath)) return;

            var modelImp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (modelImp != null)
            {
                const string texDir = "Assets/_Game/Textures/NPCs";
                System.IO.Directory.CreateDirectory(texDir);

                modelImp.animationType = ModelImporterAnimationType.Human;
                modelImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                modelImp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                modelImp.SaveAndReimport();

                modelImp.ExtractTextures(texDir);
                AssetDatabase.Refresh();
                AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            }

            var animImp = AssetImporter.GetAtPath(idleFbxPath) as ModelImporter;
            if (animImp != null)
            {
                animImp.animationType = ModelImporterAnimationType.Human;
                animImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

                var clips = animImp.clipAnimations;
                if (clips == null || clips.Length == 0) clips = animImp.defaultClipAnimations;
                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].loopTime = true;
                    clips[i].loopPose = true;
                    clips[i].lockRootRotation = true;
                    clips[i].keepOriginalOrientation = true;
                    clips[i].lockRootHeightY = true;
                    clips[i].keepOriginalPositionY = false;
                    clips[i].lockRootPositionXZ = true;
                }
                animImp.clipAnimations = clips;
                animImp.SaveAndReimport();
            }

            AnimationClip idleClip = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(idleFbxPath))
            {
                if (obj is AnimationClip ac && !ac.name.StartsWith("__preview__"))
                {
                    idleClip = ac;
                    break;
                }
            }
            if (idleClip == null) return;

            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ctrl == null)
            {
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            }

            var sm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = null;
            foreach (var cs in sm.states)
            {
                if (cs.state.name == "Idle")
                {
                    idleState = cs.state;
                    break;
                }
            }
            if (idleState == null)
            {
                idleState = sm.AddState("Idle", new Vector3(260f, 60f, 0f));
                sm.defaultState = idleState;
            }
            idleState.motion = idleClip;
            idleState.speed = 1f;

            EditorUtility.SetDirty(ctrl);
        }
    }
}
