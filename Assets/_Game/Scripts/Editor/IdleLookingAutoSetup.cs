using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically imports Anim_IdleLooking.fbx, Anim_ArmStretching.fbx (CharSelectIdle),
    /// Anim_UnarmedCombo.fbx (UnarmedAttack), and Anim_SafeWalk.fbx (SafeWalk) as Humanoid clips
    /// and wires them into HeroAnimator.controller.
    /// </summary>
    [InitializeOnLoad]
    public static class IdleLookingAutoSetup
    {
        private const string IdleFbxPath = "Assets/_Game/Models/HeroFBX/Anim_IdleLooking.fbx";
        private const string CharSelectFbxPath = "Assets/_Game/Models/HeroFBX/Anim_ArmStretching.fbx";
        private const string UnarmedFbxPath = "Assets/_Game/Models/HeroFBX/Anim_UnarmedCombo.fbx";
        private const string SafeWalkFbxPath = "Assets/_Game/Models/HeroFBX/Anim_SafeWalk.fbx";
        private const string SwordSlashFbxPath = "Assets/_Game/Animations/Anim_SwordSlash.fbx";
        private const string OutSafeIdleFbxPath = "Assets/_Game/Models/HeroFBX/Anim_IdleOutSafe.fbx";
        private const string ArmedIdleOutSafeFbxPath = "Assets/_Game/Models/HeroFBX/Anim_ArmedIdleOutSafe.fbx";
        private const string ShieldImpactFbxPath = "Assets/_Game/Models/HeroFBX/Anim_ShieldImpact.fbx";
        private const string ShieldBlockIdleFbxPath = "Assets/_Game/Models/HeroFBX/Anim_ShieldBlockIdle.fbx";
        private const string VoandoFbxPath = "Assets/_Game/Animations/Voando.fbx";
        private const string HeroFbxPath = "Assets/_Game/Models/HeroFBX/Hero_Paladin_Rigged.fbx";
        private const string HeroCtrlPath = "Assets/_Game/Animations/HeroAnimator.controller";
        private const string EnemyBaseFbxPath = "Assets/_Game/Models/EnemyFBX/Enemy_BaseAttack.fbx";
        private const string EnemyDeathFbxPath = "Assets/_Game/Models/EnemyFBX/Enemy_Death.fbx";
        private const string EnemyCtrlPath = "Assets/_Game/Animations/EnemyAnimator.controller";
        private const string PrefKey = "Survival2D_IdleLookingSetup_v24";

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

        [MenuItem("Survival Game/14. Aplicar Animacoes Idle, SafeWalk e Unarmed no Heroi")]
        public static void ApplyIdleClip()
        {
            if (!File.Exists(HeroCtrlPath)) return;

            AnimationClip idleClip = ImportAndExtractClip(IdleFbxPath, loop: true, keepOriginalY: false);
            AnimationClip charSelectClip = ImportAndExtractClip(CharSelectFbxPath, loop: true, keepOriginalY: false);
            AnimationClip unarmedClip = ImportAndExtractClip(UnarmedFbxPath, loop: false, keepOriginalY: false);
            AnimationClip safeWalkClip = ImportAndExtractClip(SafeWalkFbxPath, loop: true, keepOriginalY: false);
            AnimationClip swordSlashClip = ImportAndExtractClip(SwordSlashFbxPath, loop: false, keepOriginalY: false);
            AnimationClip outSafeIdleClip = ImportAndExtractClip(OutSafeIdleFbxPath, loop: true, keepOriginalY: false);
            AnimationClip armedOutSafeIdleClip = ImportAndExtractClip(ArmedIdleOutSafeFbxPath, loop: true, keepOriginalY: false);
            AnimationClip shieldImpactClip = ImportAndExtractClip(ShieldImpactFbxPath, loop: false, keepOriginalY: false);
            AnimationClip shieldBlockIdleClip = ImportAndExtractClip(ShieldBlockIdleFbxPath, loop: true, keepOriginalY: false);
            AnimationClip voandoClip = ImportAndExtractClip(VoandoFbxPath, loop: true, keepOriginalY: false);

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
                EnsureParameter(ctrl, "UnarmedAttack", AnimatorControllerParameterType.Trigger);
                AnimatorState unarmedState = GetOrCreateState(sm, "UnarmedAttack", new Vector3(520f, -60f, 0f));
                unarmedState.motion = unarmedClip;
                unarmedState.speed = 2.45f;

                if (!HasAnyStateTransitionTo(sm, unarmedState))
                {
                    var t = sm.AddAnyStateTransition(unarmedState);
                    t.hasExitTime = false;
                    t.duration = 0.08f;
                    t.canTransitionToSelf = false;
                    t.AddCondition(AnimatorConditionMode.If, 0f, "UnarmedAttack");
                }

                AnimatorState idleState = FindState(sm, "Idle");
                if (idleState != null && !HasTransitionTo(unarmedState, idleState))
                {
                    var exitT = unarmedState.AddTransition(idleState);
                    exitT.hasExitTime = true;
                    exitT.exitTime = 0.88f;
                    exitT.duration = 0.12f;
                }
                dirty = true;
            }

            if (swordSlashClip != null)
            {
                EnsureParameter(ctrl, "Attack", AnimatorControllerParameterType.Trigger);
                AnimatorState slashState = GetOrCreateState(sm, "SlashAttack", new Vector3(560f, 40f, 0f));
                slashState.motion = swordSlashClip;
                slashState.speed = 1.65f;

                if (!HasAnyStateTransitionTo(sm, slashState))
                {
                    var t = sm.AddAnyStateTransition(slashState);
                    t.hasExitTime = false;
                    t.duration = 0.06f;
                    t.canTransitionToSelf = true;
                    t.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
                }

                AnimatorState idleState = FindState(sm, "Idle");
                if (idleState != null && !HasTransitionTo(slashState, idleState))
                {
                    var exitT = slashState.AddTransition(idleState);
                    exitT.hasExitTime = true;
                    exitT.exitTime = 0.88f;
                    exitT.duration = 0.10f;
                }
                dirty = true;
            }

            if (shieldImpactClip != null || shieldBlockIdleClip != null)
            {
                EnsureParameter(ctrl, "BlockImpact", AnimatorControllerParameterType.Trigger);
                EnsureParameter(ctrl, "IsBlocking", AnimatorControllerParameterType.Bool);

                AnimatorState idleState = FindState(sm, "Idle");
                AnimatorState impactState = null;
                AnimatorState blockIdleState = null;

                if (shieldImpactClip != null)
                {
                    impactState = GetOrCreateState(sm, "ShieldImpact", new Vector3(560f, 150f, 0f));
                    impactState.motion = shieldImpactClip;
                    impactState.speed = 1.25f;

                    if (!HasAnyStateTransitionTo(sm, impactState))
                    {
                        var t = sm.AddAnyStateTransition(impactState);
                        t.hasExitTime = false;
                        t.duration = 0.05f;
                        t.canTransitionToSelf = true;
                        t.AddCondition(AnimatorConditionMode.If, 0f, "BlockImpact");
                    }
                }

                if (shieldBlockIdleClip != null)
                {
                    blockIdleState = GetOrCreateState(sm, "ShieldBlockIdle", new Vector3(560f, 240f, 0f));
                    blockIdleState.motion = shieldBlockIdleClip;
                    blockIdleState.speed = 1.0f;

                    if (idleState != null && !HasTransitionTo(blockIdleState, idleState))
                    {
                        var exitHold = blockIdleState.AddTransition(idleState);
                        exitHold.hasExitTime = false;
                        exitHold.duration = 0.08f;
                        exitHold.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBlocking");
                    }

                    if (idleState != null && !HasTransitionTo(idleState, blockIdleState))
                    {
                        var enterHold = idleState.AddTransition(blockIdleState);
                        enterHold.hasExitTime = false;
                        enterHold.duration = 0.08f;
                        enterHold.AddCondition(AnimatorConditionMode.If, 0f, "IsBlocking");
                    }
                }

                if (impactState != null)
                {
                    if (blockIdleState != null && !HasTransitionTo(impactState, blockIdleState))
                    {
                        var toHold = impactState.AddTransition(blockIdleState);
                        toHold.hasExitTime = true;
                        toHold.exitTime = 0.78f;
                        toHold.duration = 0.08f;
                        toHold.AddCondition(AnimatorConditionMode.If, 0f, "IsBlocking");
                    }

                    if (idleState != null && !HasTransitionTo(impactState, idleState))
                    {
                        var toIdle = impactState.AddTransition(idleState);
                        toIdle.hasExitTime = true;
                        toIdle.exitTime = 0.88f;
                        toIdle.duration = 0.10f;
                        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBlocking");
                    }
                }

                dirty = true;
            }

            if (voandoClip != null)
            {
                EnsureParameter(ctrl, "HasWings", AnimatorControllerParameterType.Bool);
                AnimatorState flyingState = GetOrCreateState(sm, "Flying", new Vector3(40f, 240f, 0f));
                flyingState.motion = voandoClip;

                AnimatorState idleState = FindState(sm, "Idle");
                if (idleState != null && !HasTransitionTo(flyingState, idleState))
                {
                    var backToIdle = flyingState.AddTransition(idleState);
                    backToIdle.hasExitTime = false;
                    backToIdle.duration = 0.14f;
                    backToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "HasWings");
                }

                string[] groundStates = { "Idle", "SafeWalk", "Run", "CombatIdle", "ArmedCombatIdle" };
                for (int s = 0; s < groundStates.Length; s++)
                {
                    AnimatorState st = FindState(sm, groundStates[s]);
                    if (st == null || HasTransitionTo(st, flyingState)) continue;
                    var toFly = st.AddTransition(flyingState);
                    toFly.hasExitTime = false;
                    toFly.duration = 0.14f;
                    toFly.AddCondition(AnimatorConditionMode.If, 0f, "HasWings");
                }

                dirty = true;
            }

            if (safeWalkClip != null)
            {
                EnsureParameter(ctrl, "InSafe", AnimatorControllerParameterType.Bool);
                AnimatorState safeWalkState = GetOrCreateState(sm, "SafeWalk", new Vector3(260f, 150f, 0f));
                safeWalkState.motion = safeWalkClip;

                AnimatorState idleState = FindState(sm, "Idle");
                AnimatorState runState = FindRunState(sm);

                if (idleState != null)
                {
                    if (!HasTransitionTo(idleState, safeWalkState))
                    {
                        var t = idleState.AddTransition(safeWalkState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.If, 0f, "InSafe");
                        t.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
                    }
                    if (!HasTransitionTo(safeWalkState, idleState))
                    {
                        var t = safeWalkState.AddTransition(idleState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.Less, 0.25f, "Speed");
                    }

                    // Ensure Idle -> Run only triggers when NOT in Safe
                    foreach (var t in idleState.transitions)
                    {
                        if (t.destinationState == runState && !HasCondition(t, "InSafe"))
                        {
                            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "InSafe");
                        }
                    }
                }

                if (runState != null)
                {
                    if (!HasTransitionTo(runState, safeWalkState))
                    {
                        var t = runState.AddTransition(safeWalkState);
                        t.hasExitTime = false;
                        t.duration = 0.14f;
                        t.AddCondition(AnimatorConditionMode.If, 0f, "InSafe");
                    }
                    if (!HasTransitionTo(safeWalkState, runState))
                    {
                        var t = safeWalkState.AddTransition(runState);
                        t.hasExitTime = false;
                        t.duration = 0.14f;
                        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "InSafe");
                        t.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
                    }
                }

                dirty = true;
            }

            if (outSafeIdleClip != null)
            {
                EnsureParameter(ctrl, "InSafe", AnimatorControllerParameterType.Bool);
                AnimatorState idleState = FindState(sm, "Idle");
                AnimatorState runState = FindRunState(sm);
                AnimatorState combatIdleState = GetOrCreateState(sm, "CombatIdle", new Vector3(260f, -150f, 0f));
                combatIdleState.motion = outSafeIdleClip;

                if (idleState != null)
                {
                    if (!HasTransitionTo(idleState, combatIdleState))
                    {
                        var t = idleState.AddTransition(combatIdleState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "InSafe");
                    }
                    if (!HasTransitionTo(combatIdleState, idleState))
                    {
                        var t = combatIdleState.AddTransition(idleState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.If, 0f, "InSafe");
                    }
                }

                if (runState != null)
                {
                    foreach (var t in runState.transitions)
                    {
                        if (idleState != null && t.destinationState == idleState && !HasCondition(t, "InSafe"))
                        {
                            t.AddCondition(AnimatorConditionMode.If, 0f, "InSafe");
                        }
                    }

                    if (!HasTransitionTo(runState, combatIdleState))
                    {
                        var t = runState.AddTransition(combatIdleState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "InSafe");
                        t.AddCondition(AnimatorConditionMode.Less, 0.25f, "Speed");
                    }
                    if (!HasTransitionTo(combatIdleState, runState))
                    {
                        var t = combatIdleState.AddTransition(runState);
                        t.hasExitTime = false;
                        t.duration = 0.10f;
                        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "InSafe");
                        t.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
                    }
                }

                dirty = true;
            }

            if (armedOutSafeIdleClip != null)
            {
                EnsureParameter(ctrl, "InSafe", AnimatorControllerParameterType.Bool);
                EnsureParameter(ctrl, "HasWeapon", AnimatorControllerParameterType.Bool);
                AnimatorState idleState = FindState(sm, "Idle");
                AnimatorState runState = FindRunState(sm);
                AnimatorState combatIdleState = FindState(sm, "CombatIdle");
                AnimatorState armedCombatIdleState = GetOrCreateState(sm, "ArmedCombatIdle", new Vector3(260f, -240f, 0f));
                armedCombatIdleState.motion = armedOutSafeIdleClip;

                if (combatIdleState != null)
                {
                    if (!HasTransitionTo(combatIdleState, armedCombatIdleState))
                    {
                        var t = combatIdleState.AddTransition(armedCombatIdleState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.If, 0f, "HasWeapon");
                    }
                    if (!HasTransitionTo(armedCombatIdleState, combatIdleState))
                    {
                        var t = armedCombatIdleState.AddTransition(combatIdleState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "HasWeapon");
                    }
                }

                if (idleState != null)
                {
                    foreach (var t in idleState.transitions)
                    {
                        if (combatIdleState != null && t.destinationState == combatIdleState && !HasCondition(t, "HasWeapon"))
                        {
                            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "HasWeapon");
                        }
                    }

                    if (!HasTransitionTo(idleState, armedCombatIdleState))
                    {
                        var t = idleState.AddTransition(armedCombatIdleState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "InSafe");
                        t.AddCondition(AnimatorConditionMode.If, 0f, "HasWeapon");
                    }
                    if (!HasTransitionTo(armedCombatIdleState, idleState))
                    {
                        var t = armedCombatIdleState.AddTransition(idleState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.If, 0f, "InSafe");
                    }
                }

                if (runState != null)
                {
                    foreach (var t in runState.transitions)
                    {
                        if (combatIdleState != null && t.destinationState == combatIdleState && !HasCondition(t, "HasWeapon"))
                        {
                            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "HasWeapon");
                        }
                    }

                    if (!HasTransitionTo(runState, armedCombatIdleState))
                    {
                        var t = runState.AddTransition(armedCombatIdleState);
                        t.hasExitTime = false;
                        t.duration = 0.12f;
                        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "InSafe");
                        t.AddCondition(AnimatorConditionMode.Less, 0.25f, "Speed");
                        t.AddCondition(AnimatorConditionMode.If, 0f, "HasWeapon");
                    }
                    if (!HasTransitionTo(armedCombatIdleState, runState))
                    {
                        var t = armedCombatIdleState.AddTransition(runState);
                        t.hasExitTime = false;
                        t.duration = 0.10f;
                        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "InSafe");
                        t.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
                    }
                }

                dirty = true;
            }

            if (dirty)
            {
                EditorUtility.SetDirty(ctrl);
                AssetDatabase.SaveAssets();
                Debug.Log("[IdleLookingAutoSetup] Animacoes Idle, CharSelectIdle, SafeWalk e UnarmedAttack atualizadas no HeroAnimator.controller!");
            }

            ApplyEnemyDeathClip();
        }

        private static void ApplyEnemyDeathClip()
        {
            if (!File.Exists(EnemyCtrlPath) || !File.Exists(EnemyDeathFbxPath)) return;

            AnimationClip enemyDeathClip = ImportAndExtractClip(EnemyDeathFbxPath, loop: false, avatarSourceFbxPath: EnemyBaseFbxPath, keepOriginalY: false);
            if (enemyDeathClip == null) return;

            var enemyCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(EnemyCtrlPath);
            if (enemyCtrl == null || enemyCtrl.layers.Length == 0) return;

            var sm = enemyCtrl.layers[0].stateMachine;
            EnsureParameter(enemyCtrl, "Die", AnimatorControllerParameterType.Trigger);
            AnimatorState deathState = GetOrCreateState(sm, "Death", new Vector3(540f, 200f, 0f));
            deathState.motion = enemyDeathClip;
            deathState.speed = 1.0f;

            if (!HasAnyStateTransitionTo(sm, deathState))
            {
                var trans = sm.AddAnyStateTransition(deathState);
                trans.hasExitTime = false;
                trans.hasFixedDuration = true;
                trans.duration = 0.05f;
                trans.canTransitionToSelf = false;
                trans.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            }

            EditorUtility.SetDirty(enemyCtrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[IdleLookingAutoSetup] Animacao Death atualizada no EnemyAnimator.controller!");
        }

        private static AnimationClip ImportAndExtractClip(string fbxPath, bool loop, string avatarSourceFbxPath = HeroFbxPath, bool keepOriginalY = true)
        {
            if (!File.Exists(fbxPath)) return null;

            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp != null)
            {
                // Build Humanoid Avatar directly from this FBX's own mixamorig skeleton so root/eye hierarchy differences never cause Rig Errors
                bool needsSkeletonReset = imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || imp.sourceAvatar != null;
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.sourceAvatar = null;
                imp.autoGenerateAvatarMappingIfUnspecified = true;
                imp.importAnimation = true;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                if (needsSkeletonReset)
                {
                    var hd = imp.humanDescription;
                    hd.human = new HumanBone[0];
                    hd.skeleton = new SkeletonBone[0];
                    imp.humanDescription = hd;
                }
                imp.SaveAndReimport();

                var clips = imp.defaultClipAnimations;
                if (clips == null || clips.Length == 0) clips = imp.clipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        clips[i].loopTime = loop;
                        clips[i].loopPose = loop;
                        clips[i].lockRootRotation = true;
                        clips[i].lockRootHeightY = true;
                        clips[i].lockRootPositionXZ = false;
                        clips[i].keepOriginalOrientation = true;
                        clips[i].keepOriginalPositionY = keepOriginalY;
                        clips[i].keepOriginalPositionXZ = false;
                    }
                    imp.clipAnimations = clips;
                    imp.SaveAndReimport();
                }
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

        private static void EnsureParameter(AnimatorController ctrl, string paramName, AnimatorControllerParameterType type)
        {
            foreach (var p in ctrl.parameters)
            {
                if (p.name == paramName) return;
            }
            ctrl.AddParameter(paramName, type);
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string stateName)
        {
            foreach (var child in sm.states)
            {
                if (child.state != null && child.state.name == stateName) return child.state;
            }
            return null;
        }

        private static AnimatorState FindRunState(AnimatorStateMachine sm)
        {
            foreach (var child in sm.states)
            {
                if (child.state != null && (child.state.name == "Run" || child.state.name == "GreatSwordRun"))
                    return child.state;
            }
            return null;
        }

        private static bool HasAnyStateTransitionTo(AnimatorStateMachine sm, AnimatorState dst)
        {
            foreach (var t in sm.anyStateTransitions)
            {
                if (t.destinationState == dst) return true;
            }
            return false;
        }

        private static bool HasTransitionTo(AnimatorState src, AnimatorState dst)
        {
            foreach (var t in src.transitions)
            {
                if (t.destinationState == dst) return true;
            }
            return false;
        }

        private static bool HasCondition(AnimatorStateTransition t, string paramName)
        {
            foreach (var c in t.conditions)
            {
                if (c.parameter == paramName) return true;
            }
            return false;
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
