using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MaterialToolkit
{
    class TextureRenameTab
    {
        readonly SharedContext _ctx;
        Vector2 _scroll;

        public TextureRenameTab(SharedContext ctx) => _ctx = ctx;

        public void Draw()
        {
            if (!_ctx.scanDone)
            {
                EditorGUILayout.HelpBox("请先在「贴图扫描」标签页中扫描贴图", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("改名预览", EditorStyles.boldLabel);
            EditorGUILayout.Space(2);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var kv in _ctx.groups.OrderBy(g => g.Key))
            {
                EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
                EditorGUILayout.LabelField("■ " + kv.Key, EditorStyles.boldLabel);
                EditorGUILayout.EndHorizontal();

                foreach (var tex in kv.Value)
                {
                    string newName = GetNewName(tex);
                    bool changed = tex.nameNoExt != newName;

                    EditorGUILayout.BeginHorizontal();
                    tex.include = EditorGUILayout.Toggle(tex.include, GUILayout.Width(18));

                    if (tex.type == TexType.Unknown)
                        GUI.contentColor = new Color(1f, 0.7f, 0.2f);
                    else if (changed)
                        GUI.contentColor = new Color(0.5f, 1f, 0.5f);

                    string ext = Path.GetExtension(tex.assetPath);
                    EditorGUILayout.LabelField(tex.nameNoExt + ext, GUILayout.Width(230));
                    EditorGUILayout.LabelField("→", GUILayout.Width(18));
                    EditorGUILayout.LabelField(changed ? newName + ext : "(不变)");

                    GUI.contentColor = Color.white;
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.Space(2);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.Space(6);

            int renameCount = _ctx.textures.Count(t => t.include && t.type != TexType.Unknown && t.nameNoExt != GetNewName(t));
            EditorGUI.BeginDisabledGroup(renameCount == 0);
            if (GUILayout.Button($"执行改名（{renameCount} 个文件）", GUILayout.Height(30)))
                ExecuteRename();
            EditorGUI.EndDisabledGroup();
        }

        string GetNewName(TexInfo tex)
        {
            if (tex.type == TexType.Unknown) return tex.nameNoExt;
            if (!_ctx.outputSuffixes.TryGetValue(tex.type, out var outSuffix)) return tex.nameNoExt;
            if (string.IsNullOrEmpty(outSuffix)) return tex.baseName;
            return tex.baseName + "_" + outSuffix;
        }

        void ExecuteRename()
        {
            var renameTargets = new Dictionary<string, List<string>>();
            foreach (var tex in _ctx.textures)
            {
                if (!tex.include || tex.type == TexType.Unknown) continue;
                string newName = GetNewName(tex);
                if (newName == tex.nameNoExt) continue;

                string dir = Path.GetDirectoryName(tex.assetPath).Replace('\\', '/');
                string key = dir + "/" + newName + Path.GetExtension(tex.assetPath);
                if (!renameTargets.ContainsKey(key))
                    renameTargets[key] = new List<string>();
                renameTargets[key].Add(tex.nameNoExt);
            }

            var conflicts = renameTargets.Where(kv => kv.Value.Count > 1).ToList();
            if (conflicts.Count > 0)
            {
                string msg = "发现命名冲突，已取消改名：\n\n";
                foreach (var c in conflicts)
                {
                    string target = Path.GetFileName(c.Key);
                    msg += $"  {string.Join(", ", c.Value)} → {target}\n";
                }
                EditorUtility.DisplayDialog("命名冲突", msg, "知道了");
                return;
            }

            int count = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var tex in _ctx.textures)
                {
                    if (!tex.include || tex.type == TexType.Unknown) continue;
                    string newName = GetNewName(tex);
                    if (newName == tex.nameNoExt) continue;

                    string err = AssetDatabase.RenameAsset(tex.assetPath, newName);
                    if (string.IsNullOrEmpty(err))
                    {
                        string ext = Path.GetExtension(tex.assetPath);
                        string dir = Path.GetDirectoryName(tex.assetPath).Replace('\\', '/');
                        tex.assetPath = dir + "/" + newName + ext;
                        tex.nameNoExt = newName;
                        count++;
                    }
                    else
                        Debug.LogWarning($"[MaterialToolkit] 改名失败 {tex.nameNoExt}: {err}");
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            Debug.Log($"[MaterialToolkit] 已改名 {count} 个文件");
        }
    }
}
