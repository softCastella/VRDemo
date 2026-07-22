using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 장갑 손모양(포즈)을 슬라이더로 직접 잡고 Open/Grip 클립으로 저장하는 툴.
///
/// - 레스트(펼친 손)는 LeftGlove.fbx 에셋에서 읽음 (씬 상태와 무관하게 정확)
/// - 굽힘 방향은 XR Hands 샘플 클립의 관절별 델타를 사용 (검증된 커브)
/// - 슬라이더 = 그 델타를 0~1(0~150%)로 스케일 → 씬에서 실시간 미리보기
/// - 저장 시 LeftGlove_Open/Grip.anim 생성 + XRGlove_L.controller 자동 구성/할당
///
/// 사용: Tools > CustomHands > Glove Pose Editor
/// </summary>
public class GlovePoseEditorWindow : EditorWindow
{
    private const string FbxPath = "Assets/CustomHands/LeftGlove.fbx";
    private const string SampleOpenPath = "Assets/Animations/XRHand/HandPose_Open_L.anim";
    private const string SampleGripPath = "Assets/Animations/XRHand/HandPose_Grip_L.anim";
    private const string OutFolder = "Assets/CustomHands";
    private const string OutOpenPath = OutFolder + "/LeftGlove_Open.anim";
    private const string OutGripPath = OutFolder + "/LeftGlove_Grip.anim";
    private const string OutControllerPath = OutFolder + "/XRGlove_L.controller";

    private static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };

    private Transform _root;
    private float _master = 0f;
    private readonly Dictionary<string, float> _curl = new Dictionary<string, float>();

    // path -> data
    private Dictionary<string, Quaternion> _rest;    // FBX 레스트 로컬 회전
    private Dictionary<string, Quaternion> _delta;   // 샘플 Open->Grip 델타
    private List<string> _paths;

    [MenuItem("Tools/CustomHands/Glove Pose Editor")]
    public static void Open()
    {
        var w = GetWindow<GlovePoseEditorWindow>("Glove Pose");
        w.minSize = new Vector2(300, 360);
    }

    private void OnEnable()
    {
        foreach (var f in Fingers)
            if (!_curl.ContainsKey(f)) _curl[f] = 0f;
        LoadData();
        if (_root == null)
            AutoFindRoot();
    }

    private void LoadData()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        var sampleOpen = AssetDatabase.LoadAssetAtPath<AnimationClip>(SampleOpenPath);
        var sampleGrip = AssetDatabase.LoadAssetAtPath<AnimationClip>(SampleGripPath);
        if (fbx == null || sampleOpen == null || sampleGrip == null)
        {
            Debug.LogError("[GlovePose] 필요한 에셋을 찾지 못했습니다: LeftGlove.fbx / HandPose_Open_L / HandPose_Grip_L");
            return;
        }

        var openR = ReadRotations(sampleOpen);
        var gripR = ReadRotations(sampleGrip);
        _paths = new List<string>(gripR.Keys);

        _rest = new Dictionary<string, Quaternion>();
        _delta = new Dictionary<string, Quaternion>();
        foreach (var p in _paths)
        {
            var t = fbx.transform.Find(p);
            if (t == null) continue;
            _rest[p] = t.localRotation;
            var d = openR.TryGetValue(p, out var so)
                ? Quaternion.Inverse(so) * gripR[p]
                : gripR[p];
            _delta[p] = d;
        }
        _paths = _paths.Where(p => _rest.ContainsKey(p)).ToList();
    }

    private void AutoFindRoot()
    {
        foreach (var animator in FindObjectsByType<Animator>(FindObjectsSortMode.None))
            if (animator.transform.Find("L_Wrist") != null &&
                animator.gameObject.name.ToLower().Contains("glove"))
            { _root = animator.transform; break; }
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("슬라이더로 손모양을 잡고, 마음에 들면 'Grip 클립으로 저장'.\n씬의 장갑에 실시간 미리보기됩니다.", MessageType.Info);

        _root = (Transform)EditorGUILayout.ObjectField("Glove Root (씬)", _root, typeof(Transform), true);
        if (_root == null)
        {
            if (GUILayout.Button("씬에서 자동 찾기")) AutoFindRoot();
            return;
        }
        if (_rest == null || _paths == null || _paths.Count == 0)
        {
            EditorGUILayout.HelpBox("에셋 로드 실패 — 콘솔 확인", MessageType.Error);
            if (GUILayout.Button("다시 로드")) LoadData();
            return;
        }

        EditorGUILayout.Space(6);
        EditorGUI.BeginChangeCheck();
        float newMaster = EditorGUILayout.Slider("전체 굽힘", _master, 0f, 1.5f);
        if (EditorGUI.EndChangeCheck())
        {
            _master = newMaster;
            foreach (var f in Fingers) _curl[f] = _master;
            ApplyPose();
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("손가락별 조절", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        foreach (var f in Fingers)
            _curl[f] = EditorGUILayout.Slider(f, _curl[f], 0f, 1.5f);
        if (EditorGUI.EndChangeCheck())
            ApplyPose();

        EditorGUILayout.Space(10);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("펼친 손으로 리셋"))
            {
                _master = 0f;
                foreach (var f in Fingers) _curl[f] = 0f;
                ApplyPose();
            }
        }
        EditorGUILayout.Space(4);
        if (GUILayout.Button("현재 포즈를 Grip 클립으로 저장", GUILayout.Height(32)))
            SaveClips(saveGrip: true);
        if (GUILayout.Button("현재 포즈를 Open 클립으로 저장"))
            SaveClips(saveGrip: false);

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox("저장하면 LeftGlove_Open/Grip.anim 갱신 + XRGlove_L.controller가 Animator에 할당됩니다. 저장 후 씬 저장(Ctrl+S) 필수.", MessageType.None);
    }

    private static string FingerOf(string path)
    {
        foreach (var f in Fingers)
            if (path.Contains("L_" + f)) return f;
        return null;
    }

    private Quaternion PosedRotation(string path)
    {
        var rest = _rest[path];
        var finger = FingerOf(path);
        if (finger == null) return rest;
        float t = _curl[finger];
        if (t <= 0f) return rest;
        return rest * Quaternion.SlerpUnclamped(Quaternion.identity, _delta[path], t);
    }

    private void ApplyPose()
    {
        if (_root == null) return;
        foreach (var p in _paths)
        {
            var t = _root.Find(p);
            if (t == null) continue;
            Undo.RecordObject(t, "Glove Pose");
            t.localRotation = PosedRotation(p);
        }
        SceneView.RepaintAll();
    }

    private void SaveClips(bool saveGrip)
    {
        var clip = new AnimationClip { legacy = false };
        foreach (var p in _paths)
            WriteRotation(clip, p, saveGrip ? PosedRotation(p) : PosedRotation(p));

        if (saveGrip)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(OutOpenPath) == null)
            {
                var open = new AnimationClip { legacy = false };
                foreach (var p in _paths) WriteRotation(open, p, _rest[p]);
                AssetDatabase.CreateAsset(open, OutOpenPath);
            }
            AssetDatabase.DeleteAsset(OutGripPath);
            AssetDatabase.CreateAsset(clip, OutGripPath);
        }
        else
        {
            AssetDatabase.DeleteAsset(OutOpenPath);
            AssetDatabase.CreateAsset(clip, OutOpenPath);
        }

        EnsureController();
        AssetDatabase.SaveAssets();
        Debug.Log($"[GlovePose] 저장 완료 → {(saveGrip ? OutGripPath : OutOpenPath)}  (씬 저장 잊지 마세요)");
    }

    private void EnsureController()
    {
        var openClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutOpenPath);
        var gripClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutGripPath);
        if (openClip == null || gripClip == null) return;

        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(OutControllerPath);
        if (ctrl == null)
        {
            ctrl = AnimatorController.CreateAnimatorControllerAtPath(OutControllerPath);
            ctrl.AddParameter("Grip", AnimatorControllerParameterType.Float);
            BlendTree tree;
            ctrl.CreateBlendTreeInController("Grip Blend", out tree);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Grip";
            tree.useAutomaticThresholds = false;
            tree.AddChild(openClip, 0f);
            tree.AddChild(gripClip, 1f);
        }

        var animator = _root != null ? _root.GetComponent<Animator>() : null;
        if (animator != null && animator.runtimeAnimatorController != ctrl)
        {
            Undo.RecordObject(animator, "Assign glove controller");
            animator.runtimeAnimatorController = ctrl;
            EditorUtility.SetDirty(animator);
        }
    }

    private static Dictionary<string, Quaternion> ReadRotations(AnimationClip clip)
    {
        var comps = new Dictionary<string, float[]>();
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.type != typeof(Transform)) continue;
            int idx;
            switch (b.propertyName)
            {
                case "m_LocalRotation.x": idx = 0; break;
                case "m_LocalRotation.y": idx = 1; break;
                case "m_LocalRotation.z": idx = 2; break;
                case "m_LocalRotation.w": idx = 3; break;
                default: continue;
            }
            if (!comps.TryGetValue(b.path, out var q)) { q = new float[] { 0, 0, 0, 1 }; comps[b.path] = q; }
            q[idx] = AnimationUtility.GetEditorCurve(clip, b).Evaluate(0f);
        }
        var result = new Dictionary<string, Quaternion>();
        foreach (var kv in comps)
        {
            var q = new Quaternion(kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3]);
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
        AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(new Keyframe(0f, v)));
    }
}
