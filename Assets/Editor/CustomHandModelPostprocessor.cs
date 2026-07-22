using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Blender-exported skinned FBXs wrap the skeleton under an extra "Armature"
/// node (e.g. LeftGlove > Armature > L_Wrist), while the XR Hands sample hands
/// have the wrist directly under the root (LeftHand > L_Wrist). The hand-pose
/// animation clips address bones by the path "L_Wrist/..." (no "Armature/"
/// prefix), so on the Blender rig the clips fail to resolve and the fingers
/// never move.
///
/// This post-processor removes that redundant "Armature" node at import time by
/// re-parenting its children up to the model root, so the imported hierarchy
/// matches the sample and the shared grip animation drives the glove correctly.
///
/// Scoped to Assets/CustomHands so it only affects our custom hand meshes.
/// </summary>
public class CustomHandModelPostprocessor : AssetPostprocessor
{
    private const string TargetFolder = "Assets/CustomHands/";
    private const string ArmatureNodeName = "Armature";

    private void OnPostprocessModel(GameObject root)
    {
        if (!assetPath.StartsWith(TargetFolder))
            return;

        // Find a direct child named "Armature".
        Transform armature = null;
        foreach (Transform child in root.transform)
        {
            if (child.name == ArmatureNodeName)
            {
                armature = child;
                break;
            }
        }

        if (armature == null)
            return;

        // Blender exports the armature object at identity, so keeping local
        // transforms preserves both bone rest poses and skin bindposes.
        var children = new List<Transform>();
        foreach (Transform c in armature)
            children.Add(c);

        foreach (var c in children)
            c.SetParent(root.transform, worldPositionStays: false);

        Object.DestroyImmediate(armature.gameObject);

        Debug.Log($"[CustomHandModelPostprocessor] Flattened '{ArmatureNodeName}' " +
                  $"node in '{assetPath}' so bones sit directly under the root " +
                  "(matches XR Hands sample; grip animation paths now resolve).");
    }
}
