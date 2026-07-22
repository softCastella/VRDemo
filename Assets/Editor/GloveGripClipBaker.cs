using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// The XRHand_L animator clips (HandPose_Open_L / HandPose_Grip_L) store ABSOLUTE
/// local rotations authored for the XR Hands sample skeleton. The custom glove
/// skeleton has different bone rest orientations (bones were fitted to the glove
/// mesh), so playing those clips snaps the glove bones to the sample hand's
/// orientation - fingers splay and the thumb dislocates.
///
/// This tool bakes glove-specific clips:
///   Open = the glove's own rest local rotations
///   Grip = rest * (sampleOpen^-1 * sampleGrip)   (the curl DELTA re-applied
///          in each bone's local frame - valid because the glove bones' rolls
///          were aligned to the sample skeleton)
/// It then builds an AnimatorController with the same "Grip" float blend and
/// assigns it to the selected glove's Animator.
///
/// Usage: select the LeftGlove root (the object with the Animator) in the
/// Hierarchy, then run Tools > CustomHands > Bake LeftGlove Grip Clips.
/// </summary>
public static class GloveGripClipBaker
{
    private const string SampleOpenPath = "Assets/Animations/XRHand/HandPose_Open_L.anim";
    private const string SampleGripPath = "Assets/Animations/XRHand/HandPose_Grip_L.anim";
    private const string OutFolder = "Assets/CustomHands";
    private const string OutOpenPath = OutFolder + "/LeftGlove_Open.anim";
    private const string OutGripPath = OutFolder + "/LeftGlove_Grip.anim";
    private const string OutControllerPath = OutFolder + "/XRGlove_L.controller";

    [MenuItem("Tools/CustomHands/Bake LeftGlove Grip Clips")]
    public static void Bake()
    {
        var root = Selection.activeGameObject;
        if (root == null)
        {
            EditorUtility.DisplayDialog("Glove Clip Baker",
                "Hierarchy에서 LeftGlove 루트(Animator가 붙은 오브젝트)를 선택한 뒤 실행하세요.", "OK");
            return;
        }

        var sampleOpen = AssetDatabase.LoadAssetAtPath<AnimationClip>(SampleOpenPath);
        var sampleGrip = AssetDatabase.LoadAssetAtPath<AnimationClip>(SampleGripPath);
        if (sampleOpen == null || sampleGrip == null)
        {
            Debug.LogError($"[GloveClipBaker] sample clips not found:\n{SampleOpenPath}\n{SampleGripPath}");
            return;
        }

        var openRot = ReadRotations(sampleOpen);
        var gripRot = ReadRotations(sampleGrip);

        // Paths come from the grip clip (it animates every finger joint).
        var paths = new List<string>(gripRot.Keys);

        var newOpen = new AnimationClip { legacy = false };
        var newGrip = new AnimationClip { legacy = false };
        int baked = 0;
        var missing = new List<string>();

        foreach (var path in paths)
        {
            var t = root.transform.Find(path);
            if (t == null) { missing.Add(path); continue; }

            Quaternion rest = t.localRotation;

            // Curl delta in the bone's local frame, from the sample clips.
            Quaternion delta = Quaternion.identity;
            if (openRot.TryGetValue(path, out var so))
                delta = Quaternion.Inverse(so) * gripRot[path];
            else
                delta = gripRot[path]; // open clip may omit identity tracks

            Quaternion open = rest;
            Quaternion grip = rest * delta;

            WriteRotation(newOpen, path, open);
            WriteRotation(newGrip, path, grip);
            baked++;
        }

        if (missing.Count > 0)
            Debug.LogWarning("[GloveClipBaker] 본 경로를 찾지 못함 (선택한 루트 확인):\n" +
                             string.Join("\n", missing));
        if (baked == 0)
        {
            Debug.LogError("[GloveClipBaker] 아무 본도 처리하지 못했습니다. LeftGlove 루트를 선택했는지 확인하세요.");
            return;
        }

        AssetDatabase.DeleteAsset(OutOpenPath);
        AssetDatabase.DeleteAsset(OutGripPath);
        AssetDatabase.CreateAsset(newOpen, OutOpenPath);
        AssetDatabase.CreateAsset(newGrip, OutGripPath);

        // Animator controller: Grip float drives Open<->Grip 1D blend.
        AssetDatabase.DeleteAsset(OutControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(OutControllerPath);
        ctrl.AddParameter("Grip", AnimatorControllerParameterType.Float);
        BlendTree tree;
        var state = ctrl.CreateBlendTreeInController("Grip Blend", out tree);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Grip";
        tree.useAutomaticThresholds = false;
        tree.AddChild(newOpen, 0f);
        tree.AddChild(newGrip, 1f);

        var animator = root.GetComponent<Animator>();
        if (animator != null)
        {
            Undo.RecordObject(animator, "Assign glove controller");
            animator.runtimeAnimatorController = ctrl;
            EditorUtility.SetDirty(animator);
        }
        else
        {
            Debug.LogWarning("[GloveClipBaker] 선택한 오브젝트에 Animator가 없어 컨트롤러를 자동 할당하지 못했습니다. " +
                             OutControllerPath + " 를 수동으로 할당하세요.");
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[GloveClipBaker] 완료: {baked}개 본 베이크\n{OutOpenPath}\n{OutGripPath}\n{OutControllerPath}" +
                  (animator != null ? "\nAnimator에 컨트롤러 할당됨 - 씬을 저장하세요." : ""));
    }

    private static Dictionary<string, Quaternion> ReadRotations(AnimationClip clip)
    {
        var result = new Dictionary<string, Quaternion>();
        var comps = new Dictionary<string, float[]>();
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            if (binding.type != typeof(Transform)) continue;
            int idx;
            switch (binding.propertyName)
            {
                case "m_LocalRotation.x": idx = 0; break;
                case "m_LocalRotation.y": idx = 1; break;
                case "m_LocalRotation.z": idx = 2; break;
                case "m_LocalRotation.w": idx = 3; break;
                default: continue;
            }
            if (!comps.TryGetValue(binding.path, out var q))
            {
                q = new float[] { 0, 0, 0, 1 };
                comps[binding.path] = q;
            }
            var curve = AnimationUtility.GetEditorCurve(clip, binding);
            q[idx] = curve.Evaluate(0f);
        }
        foreach (var kv in comps)
        {
            var q = new Quaternion(kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3]);
            // Normalize to be safe.
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (m > 1e-6f) { q.x /= m; q.y /= m; q.z /= m; q.w /= m; }
            result[kv.Key] = q;
        }
        return result;
    }

    private static void WriteRotation(AnimationClip clip, string path, Quaternion q)
    {
        SetCurve(clip, path, "m_LocalRotation.x", q.x);
        SetCurve(clip, path, "m_LocalRotation.y", q.y);
        SetCurve(clip, path, "m_LocalRotation.z", q.z);
        SetCurve(clip, path, "m_LocalRotation.w", q.w);
    }

    private static void SetCurve(AnimationClip clip, string path, string prop, float v)
    {
        var binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), prop);
        var curve = new AnimationCurve(new Keyframe(0f, v));
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }
}
