using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically imports Anim_IdleLooking.fbx (Unarmed Idle Looking Ver. 2) as a looping Humanoid clip
    /// and assigns it to the Idle state in HeroAnimator.controller.
    /// </summary>
    [InitializeOnLoad]
    public static class IdleLookingAutoSetup
    {
        private const string IdleFbxPath = "Assets/_Game/Models/HeroFBX/Anim_IdleLooking.fbx";
        private const string HeroFbxPath = "Assets/_Game/Models/HeroFBX/Hero_Paladin_Rigged.fbx";
        private const string HeroCtrlPath = "Assets/_Game/Animations/HeroAnimator.controller";
        private const string PrefKey = "Survival2D_IdleLookingSetup_v1";

        static IdleLookingAutoSetup()
        {
            EditorApplication.delayCall += RunOnce;
        }

        private static void RunOnce()
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            if (!File.Exists(IdleFbxPath) || !File.Exists(HeroCtrlPath)) return;

            EditorPrefs.SetBool(PrefKey, true);
            ApplyIdleClip();
        }

        [MenuItem("Survival Game/14. Aplicar Animacao Idle Looking no Heroi")]
        public static void ApplyIdleClip()
        {
            if (!File.Exists(IdleFbxPath) || !File.Exists(HeroCtrlPath)) return;

            var imp = AssetImporter.GetAtPath(IdleFbxPath) as ModelImporter;
            if (imp != null)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

                // Try copying avatar from Hero_Paladin_Rigged if available for exact bone match
                var heroFbx = AssetDatabase.LoadAssetAtPath<GameObject>(HeroFbxPath);
                if (heroFbx != null)
                {
                    var heroImp = AssetImporter.GetAtPath(HeroFbxPath) as ModelImporter;
                    if (heroImp != null && heroImp.sourceAvatar != null)
                    {
                        imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                        imp.sourceAvatar = heroImp.sourceAvatar;
                    }
                }

                var clips = imp.defaultClipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        clips[i].loopTime = true;
                        clips[i].lockRootRotation = true;
                        clips[i].lockRootHeightY = true;
                        clips[i].keepOriginalOrientation = true;
                        clips[i].keepOriginalPositionY = true;
                        clips[i].keepOriginalPositionXZ = true;
                    }
                    imp.clipAnimations = clips;
                }

                imp.SaveAndReimport();
            }

            AnimationClip idleClip = null;
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(IdleFbxPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    idleClip = clip;
                    break;
                }
            }

            if (idleClip == null)
            {
                Debug.LogWarning("[IdleLookingAutoSetup] Nenhum AnimationClip encontrado em Anim_IdleLooking.fbx");
                return;
            }

            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(HeroCtrlPath);
            if (ctrl == null || ctrl.layers.Length == 0) return;

            var sm = ctrl.layers[0].stateMachine;
            foreach (var child in sm.states)
            {
                if (child.state != null && child.state.name == "Idle")
                {
                    child.state.motion = idleClip;
                    EditorUtility.SetDirty(ctrl);
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[IdleLookingAutoSetup] Idle atualizado com '{idleClip.name}' em HeroAnimator.controller!");
                    return;
                }
            }
        }
    }
}
