using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public static class MissingScriptCleaner
{
    [MenuItem("Tools/清理丢失脚本 (选中对象)", false, 200)]
    static void CleanSelectedObjects()
    {
        var targets = new List<GameObject>();

        foreach (var obj in Selection.objects)
        {
            if (obj is GameObject go)
            {
                CollectAll(go, targets);
            }
            else if (obj is SceneAsset)
            {
                continue;
            }
            else
            {
                string path = AssetDatabase.GetAssetPath(obj);
                if (!string.IsNullOrEmpty(path))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab != null)
                        CollectAll(prefab, targets);
                }
            }
        }

        if (targets.Count == 0)
        {
            EditorUtility.DisplayDialog("清理丢失脚本", "请先在 Hierarchy 或 Project 中选中 GameObject / Prefab。", "确定");
            return;
        }

        int totalMissing = 0;
        var affectedObjects = new List<string>();

        foreach (var go in targets)
        {
            int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (count > 0)
            {
                totalMissing += count;
                affectedObjects.Add($"  {GetFullPath(go)}  ({count} 个)");
            }
        }

        if (totalMissing == 0)
        {
            EditorUtility.DisplayDialog("清理丢失脚本", "选中的对象中没有发现丢失的脚本。", "确定");
            return;
        }

        string details = string.Join("\n", affectedObjects);
        if (affectedObjects.Count > 30)
            details = string.Join("\n", affectedObjects.GetRange(0, 30)) + $"\n  ... 还有 {affectedObjects.Count - 30} 个对象";

        bool confirm = EditorUtility.DisplayDialog(
            "清理丢失脚本",
            $"发现 {totalMissing} 个丢失脚本，分布在 {affectedObjects.Count} 个对象上：\n\n{details}\n\n确定删除？此操作可通过 Ctrl+Z 撤销。",
            "删除", "取消");

        if (!confirm) return;

        Undo.SetCurrentGroupName("清理丢失脚本");
        int undoGroup = Undo.GetCurrentGroup();
        int removed = 0;

        foreach (var go in targets)
        {
            int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (count > 0)
            {
                Undo.RegisterCompleteObjectUndo(go, "清理丢失脚本");
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                EditorUtility.SetDirty(go);
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        string prefabHint = HasPrefabInSelection() ? "\n\nPrefab 修改需要手动保存（Ctrl+S）。" : "";
        EditorUtility.DisplayDialog("清理完成", $"已删除 {removed} 个丢失脚本。{prefabHint}", "确定");
    }

    [MenuItem("Tools/清理丢失脚本 (选中对象)", true)]
    static bool ValidateClean()
    {
        return Selection.objects.Length > 0;
    }

    static void CollectAll(GameObject root, List<GameObject> result)
    {
        result.Add(root);
        foreach (Transform child in root.transform)
            CollectAll(child.gameObject, result);
    }

    static string GetFullPath(GameObject go)
    {
        if (!go.scene.IsValid())
            return AssetDatabase.GetAssetPath(go) + "/" + go.name;

        string path = go.name;
        Transform parent = go.transform.parent;
        while (parent != null)
        {
            path = parent.name + "/" + path;
            parent = parent.parent;
        }
        return path;
    }

    static bool HasPrefabInSelection()
    {
        foreach (var obj in Selection.objects)
        {
            string path = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".prefab"))
                return true;
        }
        return false;
    }
}
