#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using FMODUnity;

public static class FmodGuidRepairTool
{
    [MenuItem("FMOD/Repair Scrambled Event GUIDs (Sync by Path)")]
    public static void RepairAllEventGuids()
    {
        EventManager.RefreshBanks();

        int fixedCount = 0;
        int missingCount = 0;

        // 1. Quét toàn bộ component trong các Scene đang mở
        MonoBehaviour[] sceneBehaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sceneBehaviours.Length; i++)
        {
            if (sceneBehaviours[i] != null)
                ProcessUnityObject(sceneBehaviours[i], null, ref fixedCount, ref missingCount);
        }

        // 2. Quét toàn bộ Prefab trong thư mục Assets (Boss, HitZone, Enemy...)
        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        for (int i = 0; i < prefabGuids.Length; i++)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) continue;

            MonoBehaviour[] components = prefab.GetComponentsInChildren<MonoBehaviour>(true);
            for (int c = 0; c < components.Length; c++)
            {
                if (components[c] != null)
                    ProcessUnityObject(components[c], prefab, ref fixedCount, ref missingCount);
            }
        }

        // 3. Quét toàn bộ ScriptableObject (Stage_1..7 Boss Data, v.v.)
        string[] soGuids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" });
        for (int i = 0; i < soGuids.Length; i++)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(soGuids[i]);
            ScriptableObject soAsset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(assetPath);
            if (soAsset != null)
                ProcessUnityObject(soAsset, soAsset, ref fixedCount, ref missingCount);
        }

        EditorSceneManager.MarkAllScenesDirty();
        AssetDatabase.SaveAssets();

        Debug.Log($"[FMOD Repair] Hoàn tất! Đã sửa lại {fixedCount} GUID bị tráo. Số đường dẫn không tồn tại trong Bank: {missingCount}.");
    }

    private static void ProcessUnityObject(Object target, Object rootAssetToDirty, ref int fixedCount, ref int missingCount)
    {
        SerializedObject serializedObject = new SerializedObject(target);
        SerializedProperty prop = serializedObject.GetIterator();
        bool modified = false;

        bool enterChildren = true;
        while (prop.Next(enterChildren))
        {
            enterChildren = true;

            if (prop.type == "EventReference")
            {
                enterChildren = false;

                SerializedProperty pathProp = prop.FindPropertyRelative("Path");
                SerializedProperty guidProp = prop.FindPropertyRelative("Guid");
                if (pathProp == null || guidProp == null) continue;

                string eventPath = pathProp.stringValue;
                if (string.IsNullOrEmpty(eventPath)) continue;

                EditorEventRef editorEvent = EventManager.EventFromPath(eventPath);
                if (editorEvent == null)
                {
                    missingCount++;
                    Debug.LogWarning($"[FMOD Repair] Không tìm thấy '{eventPath}' trên '{target.name}' (field: {prop.name}). Hãy bấm vào dòng này để chọn lại bằng kính lúp.", target);
                    continue;
                }

                SerializedProperty d1 = guidProp.FindPropertyRelative("Data1");
                SerializedProperty d2 = guidProp.FindPropertyRelative("Data2");
                SerializedProperty d3 = guidProp.FindPropertyRelative("Data3");
                SerializedProperty d4 = guidProp.FindPropertyRelative("Data4");

                if (d1 != null && d2 != null && d3 != null && d4 != null)
                {
                    if (d1.intValue != editorEvent.Guid.Data1 ||
                        d2.intValue != editorEvent.Guid.Data2 ||
                        d3.intValue != editorEvent.Guid.Data3 ||
                        d4.intValue != editorEvent.Guid.Data4)
                    {
                        d1.intValue = editorEvent.Guid.Data1;
                        d2.intValue = editorEvent.Guid.Data2;
                        d3.intValue = editorEvent.Guid.Data3;
                        d4.intValue = editorEvent.Guid.Data4;
                        modified = true;
                        fixedCount++;
                    }
                }
            }
        }

        if (modified)
        {
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
            if (rootAssetToDirty != null)
                EditorUtility.SetDirty(rootAssetToDirty);
        }
    }
}
#endif