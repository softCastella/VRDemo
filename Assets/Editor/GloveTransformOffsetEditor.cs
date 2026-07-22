using System.Globalization;
using UnityEditor;
using UnityEngine;

/// <summary>
/// GloveTransformOffset 슬라이더 인스펙터.
/// - 로컬 회전/위치를 슬라이더로 실시간 조절
/// - "현재 값 복사" -> EditorPrefs + 클립보드 (Play 종료 후에도 유지)
/// - "복사한 값 적용" -> Play 종료 후 값 복원
/// </summary>
[CustomEditor(typeof(GloveTransformOffset))]
public class GloveTransformOffsetEditor : Editor
{
    private const string PrefKey = "GloveTransformOffset_copied";

    public override void OnInspectorGUI()
    {
        var c = (GloveTransformOffset)target;
        serializedObject.Update();
        var pos = serializedObject.FindProperty("positionOffset");
        var rot = serializedObject.FindProperty("rotationOffset");

        EditorGUILayout.LabelField("로컬 회전 (Local Rotation)", EditorStyles.boldLabel);
        Vector3 r = rot.vector3Value;
        r.x = EditorGUILayout.Slider("Rot X", r.x, -180f, 180f);
        r.y = EditorGUILayout.Slider("Rot Y", r.y, -180f, 180f);
        r.z = EditorGUILayout.Slider("Rot Z", r.z, -180f, 180f);
        rot.vector3Value = r;

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("로컬 위치 (Local Position)", EditorStyles.boldLabel);
        Vector3 p = pos.vector3Value;
        p.x = EditorGUILayout.Slider("Pos X", p.x, -0.2f, 0.2f);
        p.y = EditorGUILayout.Slider("Pos Y", p.y, -0.2f, 0.2f);
        p.z = EditorGUILayout.Slider("Pos Z", p.z, -0.2f, 0.2f);
        pos.vector3Value = p;

        bool changed = serializedObject.ApplyModifiedProperties();
        if (changed)
            c.ApplyNow();   // Play/Edit 모드 모두 즉시 반영

        EditorGUILayout.Space(10);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("현재 값 복사", GUILayout.Height(26)))
            {
                string s = string.Join(",",
                    p.x.ToString(CultureInfo.InvariantCulture), p.y.ToString(CultureInfo.InvariantCulture), p.z.ToString(CultureInfo.InvariantCulture),
                    r.x.ToString(CultureInfo.InvariantCulture), r.y.ToString(CultureInfo.InvariantCulture), r.z.ToString(CultureInfo.InvariantCulture));
                EditorPrefs.SetString(PrefKey, s);
                EditorGUIUtility.systemCopyBuffer = s;
                Debug.Log($"[GloveOffset] 값 복사됨 (Play 종료 후 '복사한 값 적용'으로 복원): {s}");
            }
            using (new EditorGUI.DisabledScope(!EditorPrefs.HasKey(PrefKey)))
            {
                if (GUILayout.Button("복사한 값 적용", GUILayout.Height(26)))
                {
                    var parts = EditorPrefs.GetString(PrefKey).Split(',');
                    if (parts.Length == 6)
                    {
                        Undo.RecordObject(c, "Paste glove offset");
                        c.positionOffset = new Vector3(
                            float.Parse(parts[0], CultureInfo.InvariantCulture),
                            float.Parse(parts[1], CultureInfo.InvariantCulture),
                            float.Parse(parts[2], CultureInfo.InvariantCulture));
                        c.rotationOffset = new Vector3(
                            float.Parse(parts[3], CultureInfo.InvariantCulture),
                            float.Parse(parts[4], CultureInfo.InvariantCulture),
                            float.Parse(parts[5], CultureInfo.InvariantCulture));
                        c.ApplyNow();
                        EditorUtility.SetDirty(c);
                        Debug.Log("[GloveOffset] 복사한 값 적용 완료");
                    }
                }
            }
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("현재 트랜스폼 캡처"))
            {
                Undo.RecordObject(c, "Capture glove offset");
                c.CaptureCurrent();
                EditorUtility.SetDirty(c);
            }
            if (GUILayout.Button("0으로 리셋"))
            {
                Undo.RecordObject(c, "Reset glove offset");
                c.positionOffset = Vector3.zero;
                c.rotationOffset = Vector3.zero;
                c.ApplyNow();
                EditorUtility.SetDirty(c);
            }
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox(
            "Play 모드에서 슬라이더로 실제 손과 정렬 → [현재 값 복사]\n" +
            "Play 종료 후 → [복사한 값 적용] → 씬 저장(Ctrl+S)",
            MessageType.Info);
    }
}
