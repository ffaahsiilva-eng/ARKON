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
        private const string PrefKey = "Survival2D_CapitaoRowanSetup_v1";

        static CapitaoRowanAutoSetup()
        {
            EditorApplication.delayCall += RunOnce;
        }

        private static void RunOnce()
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            if (!File.Exists(RowanFbxPath) || !File.Exists(RowanIdleFbxPath)) return;

            EditorPrefs.SetBool(PrefKey, true);
            ApplySetup();
        }

        [MenuItem("Survival Game/15. Configurar NPC Capitao Rowan (Modelo + Idle)")]
        public static void ApplySetup()
        {
            if (!File.Exists(RowanFbxPath) || !File.Exists(RowanIdleFbxPath)) return;

            // 1. Configure Rowan FBX as Humanoid
            var modelImp = AssetImporter.GetAtPath(RowanFbxPath) as ModelImporter;
            if (modelImp != null)
            {
                bool needReimport = false;
                if (modelImp.animationType != ModelImporterAnimationType.Human)
                {
                    modelImp.animationType = ModelImporterAnimationType.Human;
                    modelImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    needReimport = true;
                }
                if (needReimport) modelImp.SaveAndReimport();
            }

            // 2. Import Offensive Idle as looping Humanoid clip
            var animImp = AssetImporter.GetAtPath(RowanIdleFbxPath) as ModelImporter;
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
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(RowanIdleFbxPath))
            {
                if (obj is AnimationClip ac && !ac.name.StartsWith("__preview__"))
                {
                    idleClip = ac;
                    break;
                }
            }
            if (idleClip == null) return;

            // 3. Build or update CapitaoRowanAnimator.controller
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(RowanCtrlPath);
            if (ctrl == null)
            {
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(RowanCtrlPath);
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
            AssetDatabase.SaveAssets();
        }
    }
}
