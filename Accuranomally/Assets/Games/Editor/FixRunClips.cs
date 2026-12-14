// Put this file in a folder named "Editor" inside Assets.
// Select your animation FBX files, then use: Tools > Fix Looping Clips
using UnityEditor;
using UnityEngine;

public static class FixRunClips
{
    [MenuItem("Tools/Fix Looping Clips")]
    static void Fix()
    {
        int count = 0;
        foreach (Object obj in Selection.objects)
        {
            string path = AssetDatabase.GetAssetPath(obj);
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) continue;

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips.Length == 0) clips = importer.defaultClipAnimations;

            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.loopTime = true;
                clip.lockRootRotation = true;      // Bake Into Pose: rotation on
                clip.lockRootHeightY = true;       // Bake Into Pose: Y on
                clip.lockRootPositionXZ = false;   // Bake Into Pose: XZ off
                count++;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            Debug.Log("Fixed: " + path);
        }
        Debug.Log(count + " clip(s) updated.");
    }
}
