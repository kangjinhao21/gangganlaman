using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class UIEffectMigration
{
    private static int Configure(GameObject root)
    {
        int count = 0;
        foreach (var button in root.GetComponentsInChildren<Button>(true))
        {
            if (button.GetComponent<UIEffectProfile>() != null) continue;
            var profile = button.gameObject.AddComponent<UIEffectProfile>();
            bool circle = button.GetComponent<CloseButtonHoverRing>() != null;
            // The legacy ring used IgnoreUIEffects to escape the old global installer.
            // A Circle profile now expresses that intent and permits its press animation.
            if (circle && button.GetComponent<IgnoreUIEffects>() is IgnoreUIEffects legacy)
                Object.DestroyImmediate(legacy);
            profile.shape = UIEffectProfile.IsExcluded(button) ? UIEffectProfile.Shape.None
                : circle ? UIEffectProfile.Shape.Circle
                : button.targetGraphic != null && button.targetGraphic.color.a > 0f
                    ? UIEffectProfile.Shape.Rectangle : UIEffectProfile.Shape.None;
            profile.press = profile.shape != UIEffectProfile.Shape.None;
            EditorUtility.SetDirty(profile);
            count++;
        }
        return count;
    }

    [MenuItem("Tools/UI Effects/Migrate authored buttons")]
    public static string Migrate()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play Mode first.");
        for (int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
            if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                throw new System.InvalidOperationException("Save scene edits before migration.");
        var report = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[]{"Assets/Prefabs"}))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            try { int n=Configure(root); if(n>0) { PrefabUtility.SaveAsPrefabAsset(root,path); report.Add(path+": "+n); } }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[]{"Assets/Scenes"}))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            int count=0;
            foreach(var root in scene.GetRootGameObjects()) count+=Configure(root);
            if(count>0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); report.Add(path+": "+count); }
            if(!wasLoaded) EditorSceneManager.CloseScene(scene,true);
        }
        return string.Join("\n", report);
    }
}
