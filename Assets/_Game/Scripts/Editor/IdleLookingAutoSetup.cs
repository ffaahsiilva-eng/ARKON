using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically imports Anim_IdleLooking.fbx, Anim_ArmStretching.fbx (CharSelectIdle),
    /// and Anim_UnarmedCombo.fbx (UnarmedAttack) as Humanoid clips and wires them into HeroAnimator.controller.
    /// </summary>
    [InitializeOnLoad]
    public static class IdleLookingAutoSetup
    {
        private const string IdleFbxPath = "Assets/_Game/Models/HeroFBX/Anim_IdleLooking.fbx";
        private const string CharSelectFbxPath = "Assets/_Game/Models/HeroFBX/Anim_ArmStretching.fbx";
        private const string UnarmedFbxPath = "Assets/_Game/Models/HeroFBX/Anim_UnarmedCombo.fbx";
        private const string HeroFbxPath = "Assets/_Game/Models/HeroFBX/Hero_Paladin_Rigged.fbx";
        private const string HeroCtrlPath = "Assets/_Game/Animations/HeroAnimator.controller";
        private const string PrefKey = "Survival2D_IdleLookingSetup_v3";

        static IdleLookingAutoSetup()
        {
            EditorApplication.delayCall += RunOnce;
        }

        private static void RunOnce()
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            if (!File.Exists(HeroCtrlPath)) return;

            EditorPrefs.SetBool(PrefKey, true);
            ApplyIdleClip();
        }

        [MenuItem("Survival Game/14. Aplicar Animacoes Idle, CharSelect e Unarmed no Heroi")]
        public static void ApplyIdleClip()
        {
            if (!File.Exists(HeroCtrlPath)) return;

            AnimationClip idleClip = ImportAndExtractClip(IdleFbxPath, loop: true);
            AnimationClip charSelectClip = ImportAndExtractClip(CharSelectFbxPath, loop: true);
            AnimationClip unarmedClip = ImportAndExtractClip(UnarmedFbxPath, loop: false);

            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(HeroCtrlPath);
            if (ctrl == null || ctrl.layers.Length == 0) return;

            var sm = ctrl.layers[0].stateMachine;
            bool dirty = false;

            if (idleClip != null)
            {
                dirty |= SetOrAddStateMotion(sm, "Idle", idleClip, new Vector3(260f, 40f, 0f));
            }

            if (charSelectClip != null)
            {
                dirty |= SetOrAddStateMotion(sm, "CharSelectIdle", charSelectClip, new Vector3(260f, -60f, 0f));
            }

            if (unarmedClip != null)
            {
                EnsureTriggerParameter(ctrl, "UnarmedAttack");
                AnimatorState unarmedState = GetOrCreateState(sm, "UnarmedAttack", new Vector3(520f, -60f, 0f));
                unarmedState.motion = unarmedClip;

                // Ensure AnyState -> UnarmedAttack trigger transition
                bool hasAnyTrans = false;
                foreach (var t in sm.anyStateTransitions)
                {
                    if (t.destinationState == unarmedState) { hasAnyTrans = true; break; }
                }
                if (!hasAnyTrans)
                {
                    var t = sm.AddAnyStateTransition(unarmedState);
                    t.hasExitTime = false;
                    t.duration = 0.08f;
                    t.canTransitionToSelf = false;
                    t.AddCondition(AnimatorConditionMode.If, 0f, "UnarmedAttack");
                }

                // Ensure UnarmedAttack -> Idle exit transition
                AnimatorState idleState = FindState(sm, "Idle");
                if (idleState != null)
                {
                    bool hasExit = false;
                    foreach (var t in unarmedState.transitions)
                    {
                        if (t.destinationState == idleState) { hasExit = true; break; }
                    }
                    if (!hasExit)
                    {
                        var exitT = unarmedState.AddTransition(idleState);
                        exitT.hasExitTime = true;
                        exitT.exitTime = 0.88f;
                        exitT.duration = 0.12f;
                    }
                }

                dirty = true;
            }

            if (dirty)
            {
                EditorUtility.SetDirty(ctrl);
                AssetDatabase.SaveAssets();
                Debug.Log("[IdleLookingAutoSetup] Animacoes Idle, CharSelectIdle e UnarmedAttack atualizadas no HeroAnimator.controller!");
            }
        }

        private static AnimationClip ImportAndExtractClip(string fbxPath, bool loop)
        {
            if (!File.Exists(fbxPath)) return null;

            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp != null)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

                var heroImp = AssetImporter.GetAtPath(HeroFbxPath) as ModelImporter;
                if (heroImp != null && heroImp.sourceAvatar != null)
                {
                    imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    imp.sourceAvatar = heroImp.sourceAvatar;
                }

                var clips = imp.defaultClipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        clips[i].loopTime = loop;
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

            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static void EnsureTriggerParameter(AnimatorController ctrl, string paramName)
        {
            foreach (var p in ctrl.parameters)
            {
                if (p.name == paramName) return;
            }
            ctrl.AddParameter(paramName, AnimatorControllerParameterType.Trigger);
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string stateName)
        {
            foreach (var child in sm.states)
            {
                if (child.state != null && child.state.name == stateName) return child.state;
            }
            return null;
        }

        private static AnimatorState GetOrCreateState(AnimatorStateMachine sm, string stateName, Vector3 pos)
        {
            var existing = FindState(sm, stateName);
            return existing != null ? existing : sm.AddState(stateName, pos);
        }

        private static bool SetOrAddStateMotion(AnimatorStateMachine sm, string stateName, AnimationClip clip, Vector3 pos)
        {
            AnimatorState s = GetOrCreateState(sm, stateName, pos);
            s.motion = clip;
            return true;
        }
    }
}
